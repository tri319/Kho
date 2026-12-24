using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using KhoBackend.Data;
using KhoBackend.Helpers;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Extensions
{
    public static class ObservabilityAndWebExtensions
    {
        private static readonly Regex SafeCorrelationIdRegex = new("^[a-zA-Z0-9_\\-\\.]{1,64}$", RegexOptions.Compiled);

        public static IServiceCollection AddKhoObservability(this IServiceCollection services)
        {
            services.AddSingleton<ILoggerProvider>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var env = sp.GetRequiredService<IHostEnvironment>();
                var logDir = config["Logging:RollingFile:Directory"]
                    ?? Path.Combine(env.ContentRootPath, "logs");
                var retentionDays = config.GetValue<int?>("Logging:RollingFile:RetentionDays") ?? 14;
                return new RollingFileLoggerProvider(logDir, retentionDays);
            });

            services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();
                options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
                {
                    "application/json",
                    "text/javascript",
                    "application/javascript",
                    "text/css",
                    "text/html",
                    "image/svg+xml"
                });
            });
            services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
            services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);

            return services;
        }

        public static WebApplication UseKhoObservabilityAndWeb(this WebApplication app)
        {
            app.UseForwardedHeaders();

            app.Use(async (context, next) =>
            {
                var incomingId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
                var corrId = (!string.IsNullOrWhiteSpace(incomingId) && SafeCorrelationIdRegex.IsMatch(incomingId))
                    ? incomingId
                    : Guid.NewGuid().ToString("N");

                CorrelationContext.CorrelationId = corrId;
                context.TraceIdentifier = corrId;
                context.Response.Headers["X-Correlation-ID"] = corrId;
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers["X-Correlation-ID"] = corrId;
                    return Task.CompletedTask;
                });

                using var activity = KhoTelemetry.TracingSource.StartActivity($"{context.Request.Method} {context.Request.Path}", ActivityKind.Server);
                activity?.SetTag("correlation.id", corrId);
                var sw = Stopwatch.StartNew();

                try
                {
                    await next();
                }
                finally
                {
                    sw.Stop();
                    KhoTelemetry.RecordHttpDurationMs(sw.Elapsed.TotalMilliseconds, context.Request.Method, context.Response.StatusCode);
                    CorrelationContext.CorrelationId = null;
                }
            });

            app.UseExceptionHandler(errorApp =>
            {
                errorApp.Run(async context =>
                {
                    var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
                    var exception = exceptionFeature?.Error;
                    var corrId = CorrelationContext.CorrelationId ?? context.TraceIdentifier;
                    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

                    context.Response.ContentType = "application/json; charset=utf-8";
                    context.Response.Headers["X-Correlation-ID"] = corrId;

                    if (exception is AppException appEx)
                    {
                        logger.LogWarning(appEx, "Handled AppException ({StatusCode}) on {Method} {Path}", appEx.StatusCode, context.Request.Method, context.Request.Path);
                        context.Response.StatusCode = appEx.StatusCode;
                        await context.Response.WriteAsJsonAsync(new
                        {
                            message = appEx.PublicMessage,
                            correlationId = corrId
                        });
                        return;
                    }

                    if (exception != null)
                    {
                        logger.LogError(exception, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
                    }

                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        message = "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.",
                        correlationId = corrId
                    });
                });
            });

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseCors("DefaultCorsPolicy");
            app.UseResponseCompression();

            app.Use(async (ctx, next) =>
            {
                var headers = ctx.Response.Headers;
                headers.TryAdd("X-Content-Type-Options", "nosniff");
                headers.TryAdd("X-Frame-Options", "DENY");
                var referrerPolicy = app.Environment.IsDevelopment() &&
                    !ctx.Request.Path.StartsWithSegments("/api")
                    ? "no-referrer-when-downgrade"
                    : "strict-origin-when-cross-origin";
                headers.TryAdd("Referrer-Policy", referrerPolicy);
                await next();
            });

            if (!app.Environment.IsDevelopment() &&
                app.Configuration.GetValue<bool>("Networking:EnableHttpsRedirection"))
            {
                app.UseHsts();
                app.UseHttpsRedirection();
            }

            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = ctx =>
                {
                    var reqPath = ctx.Context.Request.Path.Value ?? string.Empty;
                    var ext = Path.GetExtension(ctx.File.Name).ToLowerInvariant();
                    var headers = ctx.Context.Response.Headers;

                    if (reqPath.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) ||
                        reqPath.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
                        reqPath.Equals("/favicon.png", StringComparison.OrdinalIgnoreCase) ||
                        reqPath.Equals("/js/chart.min.js", StringComparison.OrdinalIgnoreCase))
                    {
                        headers["Cache-Control"] = "public, max-age=604800";
                    }
                    else if (reqPath.StartsWith("/views/", StringComparison.OrdinalIgnoreCase) ||
                        ext is ".html" or ".js" or ".css")
                    {
                        headers["Cache-Control"] = "no-cache, must-revalidate";
                    }
                }
            });

            return app;
        }

        public static WebApplication MapKhoOperationalEndpoints(this WebApplication app)
        {
            app.MapGet("/health", () => Results.Ok(new
            {
                status = "Healthy",
                service = "KhoBackend",
                timestampUtc = DateTime.UtcNow
            }))
            .AllowAnonymous()
            .DisableRateLimiting();

            app.MapGet("/health/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
            {
                try
                {
                    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
                    if (!canConnect)
                    {
                        return Results.Json(new
                        {
                            status = "Unready",
                            database = "Disconnected",
                            timestampUtc = DateTime.UtcNow
                        }, statusCode: StatusCodes.Status503ServiceUnavailable);
                    }

                    var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
                    if (pendingMigrations.Count > 0)
                    {
                        return Results.Json(new
                        {
                            status = "Unready",
                            database = "PendingMigrations",
                            pendingMigrationsCount = pendingMigrations.Count,
                            timestampUtc = DateTime.UtcNow
                        }, statusCode: StatusCodes.Status503ServiceUnavailable);
                    }

                    _ = await db.Users
                        .AsNoTracking()
                        .Select(u => new { u.Id, u.IsActive, u.TokenVersion })
                        .Take(1)
                        .ToListAsync(cancellationToken);

                    return Results.Ok(new
                    {
                        status = "Ready",
                        database = "Connected",
                        timestampUtc = DateTime.UtcNow
                    });
                }
                catch
                {
                    return Results.Json(new
                    {
                        status = "Unready",
                        database = "SchemaOrConnectionError",
                        timestampUtc = DateTime.UtcNow
                    }, statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            })
            .AllowAnonymous()
            .DisableRateLimiting();

            app.MapGet("/metrics", (HttpContext httpContext, IConfiguration config) =>
            {
                var configuredScrapeKey = (config["Metrics:ScrapeApiKey"] ?? string.Empty).Trim();
                bool keyAuthorized = false;

                if (!string.IsNullOrEmpty(configuredScrapeKey))
                {
                    var headerKey = httpContext.Request.Headers["X-Metrics-Key"].FirstOrDefault();
                    if (string.IsNullOrWhiteSpace(headerKey))
                    {
                        var authHeader = httpContext.Request.Headers.Authorization.FirstOrDefault();
                        if (!string.IsNullOrWhiteSpace(authHeader) &&
                            authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                        {
                            headerKey = authHeader["Bearer ".Length..].Trim();
                        }
                    }

                    if (!string.IsNullOrEmpty(headerKey))
                    {
                        var expectedBytes = Encoding.UTF8.GetBytes(configuredScrapeKey);
                        var providedBytes = Encoding.UTF8.GetBytes(headerKey);
                        keyAuthorized = expectedBytes.Length == providedBytes.Length &&
                            CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
                    }
                }

                if (!keyAuthorized)
                {
                    if (httpContext.User?.Identity?.IsAuthenticated != true)
                    {
                        return Results.StatusCode(StatusCodes.Status401Unauthorized);
                    }

                    if (!httpContext.User.IsInRole("Admin"))
                    {
                        return Results.StatusCode(StatusCodes.Status403Forbidden);
                    }
                }

                return Results.Text(
                    KhoTelemetry.RenderPrometheusMetrics(),
                    "text/plain; version=0.0.4; charset=utf-8");
            })
            .AllowAnonymous()
            .DisableRateLimiting();

            return app;
        }
    }
}
