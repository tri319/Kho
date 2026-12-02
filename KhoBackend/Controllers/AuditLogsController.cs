using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class AuditLogsController : BaseApiController
    {
        private readonly IAuditLogService _auditLogService;

        public AuditLogsController(IAuditLogService auditLogService)
        {
            _auditLogService = auditLogService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAuditLogs([FromQuery] int limit = 100, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            var logs = await _auditLogService.GetLogsAsync(limit, fromDate, toDate);
            return Ok(logs);
        }

        [HttpGet("paged")]
        public async Task<IActionResult> GetAuditLogsPaged([FromQuery] KhoBackend.DTOs.Common.AuditLogPagedQueryDto query)
        {
            return Ok(await _auditLogService.GetLogsPagedAsync(query));
        }
    }
}
