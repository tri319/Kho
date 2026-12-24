using System.Text;
using System.Text.Json;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Social;
using KhoBackend.Services.Implementations.Social;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("api/messenger")]
    [ApiController]
    public class MessengerController : BaseApiController
    {
        private readonly IMessengerSalesService _messengerService;
        private readonly IMessengerWebhookQueue _webhookQueue;
        private readonly ILogger<MessengerController> _logger;

        public MessengerController(
            IMessengerSalesService messengerService,
            IMessengerWebhookQueue webhookQueue,
            ILogger<MessengerController> logger)
        {
            _messengerService = messengerService;
            _webhookQueue = webhookQueue;
            _logger = logger;
        }

        [AllowAnonymous]
        [EnableRateLimiting("messenger_webhook")]
        [HttpGet("webhook")]
        public async Task<IActionResult> VerifyWebhook(
            [FromQuery(Name = "hub.mode")] string? mode,
            [FromQuery(Name = "hub.verify_token")] string? verifyToken,
            [FromQuery(Name = "hub.challenge")] string? challenge,
            CancellationToken cancellationToken)
        {
            var isValid = await _messengerService.VerifyWebhookChallengeAsync(mode, verifyToken, cancellationToken);
            if (!isValid)
            {
                return StatusCode(StatusCodes.Status403Forbidden, "Invalid webhook verify token.");
            }

            return Content(challenge ?? string.Empty, "text/plain", Encoding.UTF8);
        }

        [AllowAnonymous]
        [EnableRateLimiting("messenger_webhook")]
        [RequestSizeLimit(1_048_576)]
        [HttpPost("webhook")]
        public async Task<IActionResult> ReceiveWebhook(CancellationToken cancellationToken)
        {
            using var ms = new MemoryStream();
            await Request.Body.CopyToAsync(ms, cancellationToken);
            var rawBody = ms.ToArray();

            var signatureHeader = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
            var isSignatureValid = await _messengerService.ValidateSignatureAsync(signatureHeader, rawBody, cancellationToken);
            if (!isSignatureValid)
            {
                _logger.LogWarning("Rejected Messenger webhook request due to invalid X-Hub-Signature-256.");
                return Unauthorized(new ApiMessageDto { Message = "Chữ ký webhook Meta không hợp lệ." });
            }

            if (rawBody.Length == 0)
            {
                return Ok("EVENT_RECEIVED");
            }

            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                var root = doc.RootElement;
                var objType = root.TryGetProperty("object", out var objEl) && objEl.ValueKind == JsonValueKind.String
                    ? objEl.GetString()
                    : null;

                if (!string.Equals(objType, "page", StringComparison.OrdinalIgnoreCase))
                {
                    return Ok("EVENT_RECEIVED");
                }

                if (!root.TryGetProperty("entry", out var entriesEl) || entriesEl.ValueKind != JsonValueKind.Array)
                {
                    return Ok("EVENT_RECEIVED");
                }

                var workItems = new List<MessengerWebhookWorkItem>();
                foreach (var entry in entriesEl.EnumerateArray())
                {
                    if (!entry.TryGetProperty("messaging", out var messagingEl) || messagingEl.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var evt in messagingEl.EnumerateArray())
                    {
                        var workItem = ExtractWebhookWorkItem(evt);
                        if (workItem != null)
                        {
                            workItems.Add(workItem);
                        }
                    }
                }

                if (workItems.Count > 0)
                {
                    await _webhookQueue.EnqueueBatchAsync(workItems, cancellationToken);
                }
            }
            catch (JsonException)
            {
                return BadRequest(new ApiMessageDto { Message = "Payload webhook không hợp lệ." });
            }

            return Ok("EVENT_RECEIVED");
        }

        [HttpGet("conversations")]
        public async Task<IActionResult> GetConversations(
            [FromQuery] int limit = 20,
            CancellationToken cancellationToken = default)
        {
            return Ok(await _messengerService.GetConversationsAsync(limit, cancellationToken));
        }

        [HttpGet("conversations/{id:int}/messages")]
        public async Task<IActionResult> GetConversationMessages(
            int id,
            [FromQuery] int limit = 50,
            CancellationToken cancellationToken = default)
        {
            return FromServiceResult(await _messengerService.GetConversationMessagesAsync(id, limit, cancellationToken));
        }

        [HttpPost("conversations/{id:int}/toggle-bot")]
        public async Task<IActionResult> ToggleBot(
            int id,
            [FromBody] ToggleMessengerBotRequestDto? request,
            CancellationToken cancellationToken = default)
        {
            return FromServiceResult(await _messengerService.ToggleBotForConversationAsync(
                id,
                request?.IsPaused,
                GetActorEmail(),
                GetActorName("Quản lý"),
                cancellationToken));
        }

        [Authorize(Roles = "Admin")]
        [EnableRateLimiting("ai_quota")]
        [HttpPost("simulate")]
        public async Task<IActionResult> SimulateConversation(
            [FromBody] SimulateMessengerRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.MessageText))
            {
                return BadRequest(new ApiMessageDto { Message = "Nội dung tin nhắn test không được để trống." });
            }

            var psid = string.IsNullOrWhiteSpace(request.SenderPsid)
                ? "sim-local-customer"
                : request.SenderPsid.Trim();

            var result = await _messengerService.HandleIncomingMessageAsync(
                senderPsid: psid,
                facebookMid: null,
                text: request.MessageText,
                isEcho: false,
                echoAppId: null,
                sendToFacebook: false,
                senderNameOverride: request.SenderName,
                bypassBotEnabledCheck: true,
                cancellationToken: cancellationToken);

            return Ok(result);
        }

        private static MessengerWebhookWorkItem? ExtractWebhookWorkItem(JsonElement evt)
        {
            if (!evt.TryGetProperty("message", out var msgEl) || msgEl.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var senderId = evt.TryGetProperty("sender", out var senderEl) &&
                           senderEl.TryGetProperty("id", out var sIdEl) &&
                           sIdEl.ValueKind == JsonValueKind.String
                ? sIdEl.GetString()
                : null;

            var recipientId = evt.TryGetProperty("recipient", out var recipEl) &&
                              recipEl.TryGetProperty("id", out var rIdEl) &&
                              rIdEl.ValueKind == JsonValueKind.String
                ? rIdEl.GetString()
                : null;

            bool isEcho = msgEl.TryGetProperty("is_echo", out var echoEl) &&
                          echoEl.ValueKind == JsonValueKind.True;

            string? echoAppId = null;
            if (msgEl.TryGetProperty("app_id", out var appIdEl))
            {
                echoAppId = appIdEl.ValueKind switch
                {
                    JsonValueKind.String => appIdEl.GetString(),
                    JsonValueKind.Number => appIdEl.GetRawText(),
                    _ => null
                };
            }

            var mid = msgEl.TryGetProperty("mid", out var midEl) && midEl.ValueKind == JsonValueKind.String
                ? midEl.GetString()
                : null;

            var text = msgEl.TryGetProperty("text", out var textEl) && textEl.ValueKind == JsonValueKind.String
                ? textEl.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(text) &&
                !isEcho &&
                msgEl.TryGetProperty("attachments", out var attachEl) &&
                attachEl.ValueKind == JsonValueKind.Array &&
                attachEl.GetArrayLength() > 0)
            {
                text = "[Khách gửi hình ảnh/tệp đính kèm]";
            }

            var customerPsid = isEcho ? recipientId : senderId;
            if (string.IsNullOrWhiteSpace(customerPsid) || string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            return new MessengerWebhookWorkItem(
                SenderPsid: customerPsid.Trim(),
                FacebookMid: string.IsNullOrWhiteSpace(mid) ? null : mid.Trim(),
                MessageText: text.Trim(),
                IsEcho: isEcho,
                EchoAppId: string.IsNullOrWhiteSpace(echoAppId) ? null : echoAppId.Trim());
        }
    }
}
