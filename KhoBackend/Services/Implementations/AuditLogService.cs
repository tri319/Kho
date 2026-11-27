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

        public async Task<List<AuditLogDto>> GetLogsAsync(int limit = 100)
        {
            var clampedLimit = Math.Clamp(limit, 1, 500);
            return await _context.AuditLogs
                .AsNoTracking()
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
