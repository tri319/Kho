using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace KhoBackend.Filters
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class IdempotentEndpointAttribute : TypeFilterAttribute
    {
        public IdempotentEndpointAttribute() : base(typeof(IdempotentEndpointFilter))
        {
        }
    }

    public sealed class IdempotentEndpointFilter : IAsyncActionFilter
    {
        public const string HeaderName = "Idempotency-Key";
        private static readonly TimeSpan RecordLifetime = TimeSpan.FromHours(24);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly JsonSerializerOptions _jsonOptions;
        private readonly ILogger<IdempotentEndpointFilter> _logger;

        public IdempotentEndpointFilter(
            IServiceScopeFactory scopeFactory,
            IOptions<JsonOptions> jsonOptions,
            ILogger<IdempotentEndpointFilter> logger)
        {
            _scopeFactory = scopeFactory;
            _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var httpContext = context.HttpContext;
            if (!httpContext.Request.Headers.TryGetValue(HeaderName, out var rawHeader) ||
                string.IsNullOrWhiteSpace(rawHeader))
            {
                await next();
                return;
            }

            var idempotencyKey = rawHeader.ToString().Trim();
            if (idempotencyKey.Length > 100)
            {
                context.Result = new BadRequestObjectResult(new ApiMessageDto
                {
                    Message = "Header Idempotency-Key không được vượt quá 100 ký tự."
                });
                return;
            }

            var userIdRaw = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdRaw, out var userId);

            var requestMethod = httpContext.Request.Method.ToUpperInvariant();
            var requestPath = (httpContext.Request.Path.Value ?? string.Empty).Trim().ToLowerInvariant();
            if (requestPath.Length > 256)
            {
                requestPath = requestPath[..256];
            }

            var payloadHash = ComputePayloadHash(context.ActionArguments, _jsonOptions);
            var now = DateTime.UtcNow;

            using var lockScope = _scopeFactory.CreateScope();
            var idempDb = lockScope.ServiceProvider.GetRequiredService<AppDbContext>();

            var record = new IdempotencyRecord
            {
                IdempotencyKey = idempotencyKey,
                UserId = userId,
                RequestMethod = requestMethod,
                RequestPath = requestPath,
                RequestPayloadHash = payloadHash,
                IsCompleted = false,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.Add(RecordLifetime)
            };

            var acquiredLock = await TryAcquireLockAsync(idempDb, record, now, httpContext.RequestAborted);
            if (!acquiredLock)
            {
                idempDb.ChangeTracker.Clear();
                var existing = await idempDb.IdempotencyRecords
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        r => r.UserId == userId
                             && r.RequestMethod == requestMethod
                             && r.IdempotencyKey == idempotencyKey
                             && r.RequestPath == requestPath,
                        httpContext.RequestAborted);

                if (existing != null)
                {
                    KhoTelemetry.RecordIdempotencyHit();
                    if (!existing.IsCompleted)
                    {
                        context.Result = new ObjectResult(new ApiMessageDto
                        {
                            Message = "Yêu cầu đang được xử lý, vui lòng không bấm lặp lại."
                        })
                        {
                            StatusCode = StatusCodes.Status409Conflict
                        };
                        return;
                    }

                    if (!string.Equals(existing.RequestPayloadHash, payloadHash, StringComparison.Ordinal))
                    {
                        context.Result = new ObjectResult(new ApiMessageDto
                        {
                            Message = "Idempotency-Key đã được sử dụng cho một nội dung giao dịch khác."
                        })
                        {
                            StatusCode = StatusCodes.Status422UnprocessableEntity
                        };
                        return;
                    }

                    httpContext.Response.Headers["X-Idempotency-Replayed"] = "true";
                    context.Result = new ContentResult
                    {
                        StatusCode = existing.StatusCode ?? StatusCodes.Status200OK,
                        Content = existing.ResponseBody ?? string.Empty,
                        ContentType = "application/json; charset=utf-8"
                    };
                    return;
                }

                KhoTelemetry.RecordIdempotencyHit();
                context.Result = new ObjectResult(new ApiMessageDto
                {
                    Message = "Yêu cầu đang được xử lý, vui lòng không bấm lặp lại."
                })
                {
                    StatusCode = StatusCodes.Status409Conflict
                };
                return;
            }

            ActionExecutedContext executed;
            try
            {
                executed = await next();
            }
            catch
            {
                await DeleteLockBestEffortAsync(record.Id);
                throw;
            }

            if (executed.Exception != null && !executed.ExceptionHandled)
            {
                await DeleteLockBestEffortAsync(record.Id);
                return;
            }

            var (statusCode, serializedBody) = ExtractResponse(executed.Result, _jsonOptions);
            if (statusCode >= 500 || statusCode == StatusCodes.Status409Conflict || statusCode == StatusCodes.Status429TooManyRequests || statusCode == StatusCodes.Status400BadRequest || statusCode == StatusCodes.Status422UnprocessableEntity)
            {
                await DeleteLockBestEffortAsync(record.Id);
                return;
            }

            try
            {
                using var completeScope = _scopeFactory.CreateScope();
                var completeDb = completeScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tracked = await completeDb.IdempotencyRecords.FirstOrDefaultAsync(r => r.Id == record.Id);
                if (tracked != null)
                {
                    tracked.StatusCode = statusCode;
                    tracked.ResponseBody = serializedBody;
                    tracked.IsCompleted = true;
                    await completeDb.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to finalize idempotency record {RecordId} for key {Key}", record.Id, idempotencyKey);
            }
        }

        private static async Task<bool> TryAcquireLockAsync(
            AppDbContext db,
            IdempotencyRecord newRecord,
            DateTime now,
            CancellationToken ct)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    db.IdempotencyRecords.Add(newRecord);
                    await db.SaveChangesAsync(ct);
                    return true;
                }
                catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
                {
                    db.ChangeTracker.Clear();
                    var existing = await db.IdempotencyRecords.FirstOrDefaultAsync(
                        r => r.UserId == newRecord.UserId
                             && r.RequestMethod == newRecord.RequestMethod
                             && r.IdempotencyKey == newRecord.IdempotencyKey
                             && r.RequestPath == newRecord.RequestPath,
                        ct);

                    if (existing != null && existing.ExpiresAtUtc <= now && attempt == 0)
                    {
                        db.IdempotencyRecords.Remove(existing);
                        await db.SaveChangesAsync(ct);
                        newRecord.Id = 0;
                        continue;
                    }

                    return false;
                }
            }

            return false;
        }

        private async Task DeleteLockBestEffortAsync(int recordId)
        {
            if (recordId <= 0) return;
            try
            {
                using var cleanupScope = _scopeFactory.CreateScope();
                var cleanupDb = cleanupScope.ServiceProvider.GetRequiredService<AppDbContext>();
                await cleanupDb.IdempotencyRecords
                    .Where(r => r.Id == recordId)
                    .ExecuteDeleteAsync();
            }
            catch
            {
                // Non-fatal cleanup failure
            }
        }

        private static bool IsUniqueConstraintViolation(DbUpdateException ex)
        {
            if (ex.InnerException is SqlException sqlEx)
            {
                return sqlEx.Number == 2601 || sqlEx.Number == 2627;
            }
            return false;
        }

        private static string ComputePayloadHash(IDictionary<string, object?> actionArguments, JsonSerializerOptions jsonOptions)
        {
            var normalized = new SortedDictionary<string, object?>(StringComparer.Ordinal);
            foreach (var kvp in actionArguments)
            {
                if (kvp.Value is CancellationToken) continue;
                normalized[kvp.Key] = kvp.Value;
            }

            var json = JsonSerializer.Serialize(normalized, jsonOptions);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static (int statusCode, string? responseBody) ExtractResponse(IActionResult? result, JsonSerializerOptions jsonOptions)
        {
            switch (result)
            {
                case ObjectResult objResult:
                    var objStatus = objResult.StatusCode ?? StatusCodes.Status200OK;
                    var objJson = objResult.Value == null
                        ? null
                        : JsonSerializer.Serialize(objResult.Value, jsonOptions);
                    return (objStatus, objJson);

                case JsonResult jsonResult:
                    var jStatus = jsonResult.StatusCode ?? StatusCodes.Status200OK;
                    var jBody = jsonResult.Value == null
                        ? null
                        : JsonSerializer.Serialize(jsonResult.Value, jsonOptions);
                    return (jStatus, jBody);

                case ContentResult contentResult:
                    return (contentResult.StatusCode ?? StatusCodes.Status200OK, contentResult.Content);

                case StatusCodeResult statusResult:
                    return (statusResult.StatusCode, null);

                default:
                    return (StatusCodes.Status200OK, null);
            }
        }
    }
}
