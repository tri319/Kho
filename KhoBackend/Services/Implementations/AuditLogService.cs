using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class AuditLogService : IAuditLogService
    {
        private readonly AppDbContext _context;

        public AuditLogService(AppDbContext context)
        {
            _context = context;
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
            var clampedLimit = Math.Clamp(limit, 1, 500);
            var query = _context.AuditLogs.AsNoTracking().AsQueryable();
            if (fromDate.HasValue)
            {
                var fromUtc = fromDate.Value.Date;
                query = query.Where(l => l.CreatedAt >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = toDate.Value.Date.AddDays(1);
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
    }
}
