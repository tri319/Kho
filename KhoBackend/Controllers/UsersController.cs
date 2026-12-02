using KhoBackend.DTOs.Auth;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : BaseApiController
    {
        private readonly IUserService _userService;

        public UsersController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] RegisterOrCreateUserDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _userService.CreateUserAsync(request, GetActorEmail(), GetActorName("Admin"));
            return FromServiceResult(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            return Ok(await _userService.GetUsersAsync());
        }

        [HttpPut("{id}/role")]
        public async Task<IActionResult> UpdateUserRole(int id, [FromBody] UpdateUserRoleDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            var result = await _userService.UpdateUserRoleAsync(id, request, GetCurrentUserId(), GetActorEmail(), GetActorName("Admin"));
            return FromServiceResult(result);
        }

        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateUserStatus(int id, [FromBody] UpdateUserStatusDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _userService.UpdateUserStatusAsync(id, request.IsActive, GetCurrentUserId(), GetActorEmail(), GetActorName("Admin"));
            return FromServiceResult(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var result = await _userService.DeleteUserAsync(id, GetCurrentUserId(), GetActorEmail(), GetActorName("Admin"));
            return FromServiceResult(result);
        }
    }
}
