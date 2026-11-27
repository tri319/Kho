using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : BaseApiController
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("Login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            return FromServiceResult(await _authService.LoginAsync(request));
        }

        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody] RegisterOrCreateUserDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            return FromServiceResult(await _authService.RegisterAsync(request));
        }

        [HttpPost("GoogleLogin")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequestDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            return FromServiceResult(await _authService.GoogleLoginAsync(request));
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
