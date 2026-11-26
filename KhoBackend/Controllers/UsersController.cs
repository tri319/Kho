using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KhoBackend.Data;
using KhoBackend.Helpers;
using KhoBackend.Models;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private const string PrimaryAdminEmail = "trin99832@gmail.com";

        public UsersController(AppDbContext context)
        {
            _context = context;
        }

        public class UpdateRoleRequest
        {
            [Required]
            [RegularExpression("^(Admin|Employee)$", ErrorMessage = "Role phải là 'Admin' hoặc 'Employee'")]
            public string Role { get; set; } = string.Empty;
        }

        public class CreateUserRequest
        {
            [Required(ErrorMessage = "Họ tên không được để trống")]
            public string Name { get; set; } = string.Empty;

            [Required(ErrorMessage = "Email không được để trống")]
            [EmailAddress(ErrorMessage = "Email không hợp lệ")]
            public string Email { get; set; } = string.Empty;

            [Required(ErrorMessage = "Mật khẩu không được để trống")]
            [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự")]
            public string Password { get; set; } = string.Empty;

            [Required]
            [RegularExpression("^(Admin|Employee)$", ErrorMessage = "Role phải là 'Admin' hoặc 'Employee'")]
            public string Role { get; set; } = "Employee";
        }

        private void AddAudit(string action, int? entityId, string details)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                ActorEmail = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue(JwtRegisteredClaimNames.Email) ?? "",
                ActorName = User.FindFirstValue(ClaimTypes.Name) ?? "Admin",
                Action = action,
                EntityType = "User",
                EntityId = entityId,
                Details = details,
                CreatedAt = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Tạo tài khoản người dùng mới (Chỉ dành cho Admin)
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = string.Join("; ", errors) });
            }

            var normalizedEmail = request.Email.Trim().ToLower();
            if (await _context.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
            {
                return BadRequest(new { message = "Email này đã tồn tại trong hệ thống." });
            }

            var newUser = new User
            {
                Name = request.Name.Trim(),
                Email = normalizedEmail,
                PasswordHash = PasswordHelper.HashPassword(request.Password),
                Role = request.Role,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            AddAudit("CREATE_USER", newUser.Id, $"Tạo tài khoản {newUser.Email} (Vai trò: {newUser.Role})");
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"Đã tạo tài khoản {newUser.Email} thành công.",
                user = new
                {
                    newUser.Id,
                    newUser.Email,
                    newUser.Name,
                    newUser.Role,
                    newUser.CreatedAt
                }
            });
        }

        /// <summary>
        /// Lấy danh sách tất cả người dùng (Chỉ dành cho Admin)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .OrderBy(u => u.Id)
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.Name,
                    u.Role,
                    u.PictureUrl,
                    u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        /// <summary>
        /// Thay đổi vai trò của người dùng (Admin <-> Employee)
        /// </summary>
        [HttpPut("{id}/role")]
        public async Task<IActionResult> UpdateUserRole(int id, [FromBody] UpdateRoleRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound(new { message = "Người dùng không tồn tại." });
            }

            // Không cho phép hạ quyền của tài khoản Admin gốc
            if (user.Email.ToLower() == PrimaryAdminEmail && request.Role != "Admin")
            {
                return BadRequest(new { message = "Không thể hạ quyền của Quản trị viên chính thức hệ thống." });
            }

            // Lấy ID của người dùng hiện tại đang gọi API
            var currentUserIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                                ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (int.TryParse(currentUserIdStr, out int currentUserId) && currentUserId == user.Id && request.Role != "Admin")
            {
                return BadRequest(new { message = "Bạn không thể tự hạ quyền Admin của chính mình." });
            }

            var prevRole = user.Role;
            user.Role = request.Role;
            AddAudit("UPDATE_USER_ROLE", user.Id, $"Đổi quyền {user.Email}: {prevRole} -> {user.Role}");
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"Đã cập nhật quyền của {user.Email} thành {user.Role}.",
                user = new { user.Id, user.Email, user.Name, user.Role }
            });
        }

        /// <summary>
        /// Xóa người dùng khỏi hệ thống (Chỉ dành cho Admin)
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound(new { message = "Người dùng không tồn tại." });
            }

            if (user.Email.ToLower() == PrimaryAdminEmail)
            {
                return BadRequest(new { message = "Không thể xóa Quản trị viên chính thức hệ thống." });
            }

            var currentUserIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                                ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (int.TryParse(currentUserIdStr, out int currentUserId) && currentUserId == user.Id)
            {
                return BadRequest(new { message = "Bạn không thể tự xóa tài khoản của chính mình." });
            }

            var removedEmail = user.Email;
            _context.Users.Remove(user);
            AddAudit("DELETE_USER", id, $"Xóa tài khoản {removedEmail}");
            await _context.SaveChangesAsync();

            return Ok(new { message = $"Đã xóa tài khoản {user.Email} thành công." });
        }
    }
}
