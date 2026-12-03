using KhoBackend.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace KhoBackend.Controllers
{
    public abstract class BaseApiController : ControllerBase
    {
        protected int? GetCurrentUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return int.TryParse(raw, out int id) ? id : null;
        }

        protected string GetActorEmail() =>
            User.FindFirstValue(ClaimTypes.Email)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Email)
            ?? string.Empty;

        protected string GetActorName(string fallback = "Nhân viên kho") =>
            User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue(ClaimTypes.Email)
            ?? fallback;

        protected string GetActorRole() =>
            User.FindFirstValue(ClaimTypes.Role)
            ?? "Employee";

        protected IActionResult ModelStateBadRequest()
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            return BadRequest(new ApiMessageDto { Message = string.Join("; ", errors) });
        }

        protected IActionResult FromServiceResult(ServiceResult result)
        {
            if (result.Success)
            {
                return result.StatusCode == 204 ? NoContent() : Ok();
            }

            return StatusCode(result.StatusCode, new ApiMessageDto { Message = result.ErrorMessage ?? "Đã xảy ra lỗi." });
        }

        protected IActionResult FromServiceResult<T>(ServiceResult<T> result, string? createdActionName = null, Func<T, object>? routeValues = null)
        {
            if (result.Success)
            {
                if (result.StatusCode == 201 && createdActionName != null && result.Data != null && routeValues != null)
                {
                    return CreatedAtAction(createdActionName, routeValues(result.Data), result.Data);
                }
                return Ok(result.Data);
            }

            return StatusCode(result.StatusCode, new ApiMessageDto { Message = result.ErrorMessage ?? "Đã xảy ra lỗi." });
        }
    }
}
