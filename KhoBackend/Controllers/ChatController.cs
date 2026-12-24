using KhoBackend.DTOs.Chat;
using KhoBackend.Services.Implementations.Copilot;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ChatController : BaseApiController
    {
        private readonly IAiChatService _aiChatService;
        private readonly IAiCopilotService _aiCopilotService;

        public ChatController(IAiChatService aiChatService, IAiCopilotService aiCopilotService)
        {
            _aiChatService = aiChatService;
            _aiCopilotService = aiCopilotService;
        }

        [HttpGet("Config")]
        public async Task<IActionResult> GetConfig()
        {
            var isAdmin = User.IsInRole("Admin");
            var canViewDetails = isAdmin || User.IsInRole("Manager");
            return Ok(await _aiChatService.GetConfigAsync(isAdmin, canViewDetails));
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("Config")]
        public async Task<IActionResult> UpdateConfig([FromBody] UpdateAiConfigRequestDto request)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Admin") : actorEmail;
            return Ok(await _aiChatService.UpdateConfigAsync(request, actorLabel, GetActorName("Admin")));
        }

        [Authorize(Roles = "Admin")]
        [EnableRateLimiting("ai_quota")]
        [HttpPost("TestConnection")]
        public async Task<IActionResult> TestConnection([FromBody] TestAiConnectionRequestDto? request)
        {
            var result = await _aiChatService.TestConnectionAsync(request);
            if (!result.Success)
            {
                return BadRequest(new { ok = false, message = result.ErrorMessage });
            }
            return Ok(result.Data);
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("Ask")]
        public async Task<IActionResult> Ask([FromBody] ChatAskRequestDto request)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Admin") : actorEmail;
            bool isPrivileged = User.IsInRole("Admin") || User.IsInRole("Manager");
            return FromServiceResult(await _aiChatService.AskAsync(request, actorLabel, isPrivileged));
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("product-advisor")]
        public async Task<IActionResult> ProductAdvisor([FromBody] ProductAiAdvisorRequestDto request)
        {
            var actorEmail = GetActorEmail();
            var actorLabel = string.IsNullOrEmpty(actorEmail) ? GetActorName("Nhân viên") : actorEmail;
            bool isPrivileged = User.IsInRole("Admin") || User.IsInRole("Manager");
            return FromServiceResult(await _aiChatService.AdviseProductsAsync(request, actorLabel, isPrivileged));
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("copilot")]
        public async Task<IActionResult> Copilot([FromBody] ModuleCopilotRequestDto request)
        {
            return FromServiceResult(await _aiCopilotService.AnalyzeModuleAsync(request, User));
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("autofill-product")]
        public async Task<IActionResult> AutoFillProduct([FromBody] ProductAutoFillRequestDto request)
        {
            return FromServiceResult(await _aiCopilotService.AutoFillProductAsync(request));
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("suggest-restock-draft")]
        public async Task<IActionResult> SuggestRestockDraft([FromBody] RestockDraftRequestDto? request)
        {
            bool isPrivileged = User.IsInRole("Admin") || User.IsInRole("Manager");
            return FromServiceResult(await _aiCopilotService.SuggestRestockDraftAsync(request, isPrivileged));
        }

        [EnableRateLimiting("ai_quota")]
        [HttpPost("suggest-order-upsell")]
        public async Task<IActionResult> SuggestOrderUpsell([FromBody] OrderUpsellRequestDto request)
        {
            return FromServiceResult(await _aiCopilotService.SuggestOrderUpsellAsync(request));
        }
    }
}
