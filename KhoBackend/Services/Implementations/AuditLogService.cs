using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KhoBackend.Services.Implementations
{
    public class AuditLogService : IAuditLogService
    {
        private readonly AppDbContext _context;
        private readonly int _maxUnpagedItems;

        public AuditLogService(AppDbContext context, IConfiguration? configuration = null)
        {
            _context = context;
            _maxUnpagedItems = Math.Clamp(configuration?.GetValue<int?>("Pagination:MaxUnpagedItems") ?? 1000, 1, 5000);
        }

        public void AddLog(string actorEmail, string actorName, string action, string entityType, int? entityId, string details)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                ActorEmail = actorEmail,
                ActorName = actorName,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                CreatedAt = DateTime.UtcNow
            });
        }

        public async Task AddLogAsync(string actorEmail, string actorName, string action, string entityType, int? entityId, string details)
        {
            AddLog(actorEmail, actorName, action, entityType, entityId, details);
            await _context.SaveChangesAsync();
        }

        public Task<List<AuditLogDto>> GetLogsAsync(int limit = 100)
            => GetLogsAsync(limit, null, null);

        public async Task<List<AuditLogDto>> GetLogsAsync(int limit, DateTime? fromDate, DateTime? toDate)
        {
            var clampedLimit = Math.Clamp(limit, 1, _maxUnpagedItems);
            var query = _context.AuditLogs.AsNoTracking().AsQueryable();
            if (fromDate.HasValue)
            {
                var fromUtc = VnTimeHelper.ToUtcStartOfDay(fromDate.Value);
                query = query.Where(l => l.CreatedAt >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(toDate.Value);
                query = query.Where(l => l.CreatedAt < toUtc);
            }
            return await query
                .OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.Id)
                .Take(clampedLimit)
                .Select(l => new AuditLogDto
                {
                    Id = l.Id,
                    ActorEmail = l.ActorEmail,
                    ActorName = l.ActorName,
                    Action = l.Action,
                    EntityType = l.EntityType,
                    EntityId = l.EntityId,
                    Details = l.Details,
                    CreatedAt = l.CreatedAt
                })
                .ToListAsync();
        }

        public async Task<PagedResultDto<AuditLogDto>> GetLogsPagedAsync(AuditLogPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);

            var baseQuery = _context.AuditLogs.AsNoTracking().AsQueryable();

            if (query.FromDate.HasValue)
            {
                var fromUtc = VnTimeHelper.ToUtcStartOfDay(query.FromDate.Value);
                baseQuery = baseQuery.Where(l => l.CreatedAt >= fromUtc);
            }

            if (query.ToDate.HasValue)
            {
                var toUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(query.ToDate.Value);
                baseQuery = baseQuery.Where(l => l.CreatedAt < toUtc);
            }

            if (!string.IsNullOrWhiteSpace(query.Action) && query.Action.Trim().ToUpperInvariant() != "ALL")
            {
                var act = query.Action.Trim().ToUpperInvariant();
                baseQuery = baseQuery.Where(l => l.Action == act);
            }

            if (query.UserId.HasValue && query.UserId.Value > 0)
            {
                var userEmail = await _context.Users.AsNoTracking()
                    .Where(u => u.Id == query.UserId.Value)
                    .Select(u => u.Email)
                    .FirstOrDefaultAsync();
                if (!string.IsNullOrWhiteSpace(userEmail))
                {
                    var normalizedEmail = userEmail.Trim();
                    baseQuery = baseQuery.Where(l => l.ActorEmail == normalizedEmail);
                }
                else
                {
                    return PagedResultDto<AuditLogDto>.Create(Array.Empty<AuditLogDto>(), safePage, safePageSize, 0);
                }
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim();
                baseQuery = baseQuery.Where(l =>
                    l.ActorEmail.StartsWith(q) ||
                    l.ActorName.Contains(q) ||
                    l.Action.StartsWith(q) ||
                    l.EntityType.StartsWith(q) ||
                    l.Details.Contains(q));
            }

            var totalCount = await baseQuery.CountAsync();
            var items = totalCount == 0
                ? new List<AuditLogDto>()
                : await baseQuery
                    .OrderByDescending(l => l.CreatedAt)
                    .ThenByDescending(l => l.Id)
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Select(l => new AuditLogDto
                    {
                        Id = l.Id,
                        ActorEmail = l.ActorEmail,
                        ActorName = l.ActorName,
                        Action = l.Action,
                        EntityType = l.EntityType,
                        EntityId = l.EntityId,
                        Details = l.Details,
                        CreatedAt = l.CreatedAt
                    })
                    .ToListAsync();

            return PagedResultDto<AuditLogDto>.Create(items, safePage, safePageSize, totalCount);
        }
    }
}
