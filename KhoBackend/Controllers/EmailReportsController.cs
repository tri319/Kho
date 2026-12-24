using KhoBackend.DTOs.Reports;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("api/email-reports")]
    [ApiController]
    public class EmailReportsController : BaseApiController
    {
        private readonly IAiEmailReportService _emailReportService;

        public EmailReportsController(IAiEmailReportService emailReportService)
        {
            _emailReportService = emailReportService;
        }

        [HttpGet("config")]
        public async Task<IActionResult> GetConfig(CancellationToken cancellationToken)
        {
            var dto = await _emailReportService.GetConfigAsync(User.IsInRole("Admin"), cancellationToken);
            return Ok(dto);
        }

        [HttpPut("config")]
        public async Task<IActionResult> UpdateConfig(
            [FromBody] UpdateEmailReportConfigRequestDto request,
            CancellationToken cancellationToken)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Admin") : actorEmail;
            var result = await _emailReportService.UpdateConfigAsync(
                request,
                actorLabel,
                GetActorName("Admin"),
                User.IsInRole("Admin"),
                cancellationToken);

            return FromServiceResult(result);
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("send-now")]
        public async Task<IActionResult> SendNow(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SendEmailReportNowRequestDto? request = null,
            CancellationToken cancellationToken = default)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Admin") : actorEmail;
            var result = await _emailReportService.SendReportNowAsync(
                request,
                actorLabel,
                GetActorName("Admin"),
                cancellationToken,
                User.IsInRole("Admin"));

            return FromServiceResult(result);
        }

        [HttpGet("logs")]
        public async Task<IActionResult> GetLogs([FromQuery] int limit = 20, CancellationToken cancellationToken = default)
        {
            var logs = await _emailReportService.GetLogsAsync(limit, cancellationToken);
            return Ok(logs);
        }
    }
}
