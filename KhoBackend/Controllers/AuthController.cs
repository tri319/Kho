using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KhoBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : BaseApiController
    {
        private const string AuthCookieName = "kho_jwt";
        private const string RefreshCookieName = "kho_refresh";
        private readonly IAuthService _authService;
        private readonly IConfiguration _config;

        public AuthController(IAuthService authService, IConfiguration config)
        {
            _authService = authService;
            _config = config;
        }

        [HttpPost("Login")]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _authService.LoginAsync(request, BuildClientContext());
            if (result.Success && result.Data != null)
            {
                AppendSessionCookies(result.Data);
            }
            return FromServiceResult(result);
        }

        [HttpPost("Register")]
        public IActionResult Register([FromBody] RegisterOrCreateUserDto request)
        {
            return StatusCode(403, new ApiMessageDto
            {
                Message = "Chức năng đăng ký công khai đã bị khóa. Vui lòng liên hệ Quản trị viên để được cấp tài khoản."
            });
        }

        [HttpPost("GoogleLogin")]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequestDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _authService.GoogleLoginAsync(request, BuildClientContext());
            if (result.Success && result.Data != null)
            {
                AppendSessionCookies(result.Data);
            }
            return FromServiceResult(result);
        }

        [HttpPost("refresh")]
        [AllowAnonymous]
        [EnableRateLimiting("refresh_quota")]
        public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequestDto? request = null)
        {
            var rawRefresh = !string.IsNullOrWhiteSpace(request?.RefreshToken)
                ? request!.RefreshToken
                : (Request.Cookies.TryGetValue(RefreshCookieName, out var cookieRefresh) ? cookieRefresh : null);

            var result = await _authService.RefreshTokenAsync(rawRefresh, BuildClientContext());
            if (result.Success && result.Data != null)
            {
                AppendSessionCookies(result.Data);
            }
            else if (result.StatusCode == 401)
            {
                DeleteSessionCookies();
            }

            return FromServiceResult(result);
        }

        [HttpGet("sessions")]
        [Authorize]
        public async Task<IActionResult> GetSessions()
        {
            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new ApiMessageDto { Message = "Không xác định được tài khoản." });
            }

            var currentRefresh = Request.Cookies.TryGetValue(RefreshCookieName, out var cookieRefresh)
                ? cookieRefresh
                : Request.Headers["X-Refresh-Token"].FirstOrDefault();

            return FromServiceResult(await _authService.GetActiveSessionsAsync(userId.Value, currentRefresh));
        }

        [HttpDelete("sessions/{sessionId:int}")]
        [Authorize]
        public async Task<IActionResult> RevokeSession(int sessionId)
        {
            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new ApiMessageDto { Message = "Không xác định được tài khoản." });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            return FromServiceResult(await _authService.RevokeSessionAsync(userId.Value, sessionId, ip));
        }

        [HttpPost("Logout")]
        public async Task<IActionResult> Logout([FromBody] RefreshTokenRequestDto? request = null)
        {
            var rawRefresh = !string.IsNullOrWhiteSpace(request?.RefreshToken)
                ? request!.RefreshToken
                : (Request.Cookies.TryGetValue(RefreshCookieName, out var cookieRefresh) ? cookieRefresh : null);

            await _authService.LogoutSessionAsync(rawRefresh, GetCurrentUserId());
            DeleteSessionCookies();
            return Ok(new ApiMessageDto { Message = "Đã đăng xuất thành công." });
        }

        [HttpPost("logout-all")]
        [Authorize]
        public async Task<IActionResult> LogoutAll()
        {
            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new ApiMessageDto { Message = "Không xác định được tài khoản." });
            }

            var result = await _authService.LogoutAllAsync(userId.Value);
            DeleteSessionCookies();
            return FromServiceResult(result);
        }

        [HttpGet("Me")]
        [Authorize]
        public async Task<IActionResult> GetCurrentUser()
        {
            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new ApiMessageDto { Message = "Không xác định được danh tính người dùng." });
            }
            return FromServiceResult(await _authService.GetCurrentUserAsync(userId.Value));
        }

        [HttpPut("Profile")]
        [Authorize]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new ApiMessageDto { Message = "Không xác định được tài khoản." });
            }
            var result = await _authService.UpdateProfileAsync(userId.Value, request);
            if (result.Success && result.Data != null)
            {
                AppendSessionCookies(result.Data);
            }
            return FromServiceResult(result);
        }

        [HttpPut("Password")]
        [Authorize]
        public async Task<IActionResult> UpdatePassword([FromBody] ChangePasswordDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new ApiMessageDto { Message = "Không xác định được tài khoản." });
            }
            var result = await _authService.UpdatePasswordAsync(userId.Value, request);
            if (result.Success)
            {
                DeleteSessionCookies();
            }
            return FromServiceResult(result);
        }

        private AuthClientContext BuildClientContext() => new()
        {
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            DeviceInfo = Request.Headers.UserAgent.ToString()
        };

        private void AppendSessionCookies(LoginResponseDto data)
        {
            if (!string.IsNullOrEmpty(data.Token))
            {
                var accessExpires = data.AccessTokenExpiresAt.HasValue
                    ? new DateTimeOffset(DateTime.SpecifyKind(data.AccessTokenExpiresAt.Value, DateTimeKind.Utc))
                    : DateTimeOffset.UtcNow.AddMinutes(30);

                Response.Cookies.Append(AuthCookieName, data.Token, new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Strict,
                    Secure = Request.IsHttps,
                    Expires = accessExpires,
                    Path = "/"
                });
            }

            if (!string.IsNullOrEmpty(data.RefreshToken))
            {
                var refreshDays = Math.Clamp(_config.GetValue<int?>("Jwt:RefreshExpiryDays") ?? 14, 1, 90);
                Response.Cookies.Append(RefreshCookieName, data.RefreshToken, new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Strict,
                    Secure = Request.IsHttps,
                    Expires = DateTimeOffset.UtcNow.AddDays(refreshDays),
                    Path = "/"
                });
            }
        }

        private void DeleteSessionCookies()
        {
            var opts = new CookieOptions
            {
                Path = "/",
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = Request.IsHttps
            };
            Response.Cookies.Delete(AuthCookieName, opts);
            Response.Cookies.Delete(RefreshCookieName, opts);
        }
    }
}
