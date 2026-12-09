using KhoBackend.DTOs.Social;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("api/facebook")]
    [ApiController]
    public class FacebookPostsController : BaseApiController
    {
        private readonly IAiFacebookPostService _facebookPostService;

        public FacebookPostsController(IAiFacebookPostService facebookPostService)
        {
            _facebookPostService = facebookPostService;
        }

        [HttpGet("config")]
        public async Task<IActionResult> GetConfig(CancellationToken cancellationToken)
        {
            var dto = await _facebookPostService.GetConfigAsync(User.IsInRole("Admin"), cancellationToken);
            return Ok(dto);
        }

        [HttpPut("config")]
        public async Task<IActionResult> UpdateConfig(
            [FromBody] UpdateFacebookPageConfigRequestDto request,
            CancellationToken cancellationToken)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Admin") : actorEmail;
            var result = await _facebookPostService.UpdateConfigAsync(
                request,
                actorLabel,
                GetActorName("Admin"),
                User.IsInRole("Admin"),
                cancellationToken);

            return FromServiceResult(result);
        }

        [HttpPost("verify-connection")]
        public async Task<IActionResult> VerifyConnection(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] VerifyFacebookConnectionRequestDto? request = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _facebookPostService.VerifyConnectionAsync(
                request,
                User.IsInRole("Admin"),
                cancellationToken);

            return FromServiceResult(result);
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("generate-draft")]
        public async Task<IActionResult> GenerateDraft(
            [FromBody] GenerateFacebookDraftRequestDto request,
            CancellationToken cancellationToken)
        {
            var result = await _facebookPostService.GenerateDraftCaptionAsync(request, cancellationToken);
            return FromServiceResult(result);
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("publish")]
        public async Task<IActionResult> Publish(
            [FromBody] PublishFacebookPostRequestDto request,
            CancellationToken cancellationToken)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Manager") : actorEmail;
            var result = await _facebookPostService.PublishProductPostAsync(
                request,
                actorLabel,
                GetActorName("Manager"),
                cancellationToken);

            return FromServiceResult(result);
        }

        [HttpGet("logs")]
        public async Task<IActionResult> GetLogs([FromQuery] int limit = 10, CancellationToken cancellationToken = default)
        {
            var logs = await _facebookPostService.GetLogsAsync(limit, cancellationToken);
            return Ok(logs);
        }
    }
}
