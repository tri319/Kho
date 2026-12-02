using KhoBackend.DTOs.Common;

namespace KhoBackend.Services.Interfaces
{
    public interface IAuditLogService
    {
        void AddLog(string actorEmail, string actorName, string action, string entityType, int? entityId, string details);
        Task AddLogAsync(string actorEmail, string actorName, string action, string entityType, int? entityId, string details);
        Task<List<AuditLogDto>> GetLogsAsync(int limit = 100);
        Task<List<AuditLogDto>> GetLogsAsync(int limit, DateTime? fromDate, DateTime? toDate);
        Task<PagedResultDto<AuditLogDto>> GetLogsPagedAsync(AuditLogPagedQueryDto query);
    }
}
