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
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("Login")]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _authService.LoginAsync(request);
            if (result.Success && result.Data != null && !string.IsNullOrEmpty(result.Data.Token))
            {
                AppendAuthCookie(result.Data.Token);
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
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequestDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _authService.GoogleLoginAsync(request);
            if (result.Success && result.Data != null && !string.IsNullOrEmpty(result.Data.Token))
            {
                AppendAuthCookie(result.Data.Token);
            }
            return FromServiceResult(result);
        }

        [HttpPost("Logout")]
        public IActionResult Logout()
        {
            Response.Cookies.Delete(AuthCookieName, new CookieOptions
            {
                Path = "/",
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = Request.IsHttps
            });
            return Ok(new ApiMessageDto { Message = "Đã đăng xuất thành công." });
        }

        private void AppendAuthCookie(string token)
        {
            Response.Cookies.Append(AuthCookieName, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(7),
                Path = "/"
            });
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
            return FromServiceResult(await _authService.UpdateProfileAsync(userId.Value, request));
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
            return FromServiceResult(await _authService.UpdatePasswordAsync(userId.Value, request));
        }
    }
}
