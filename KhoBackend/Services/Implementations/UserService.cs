using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class UserService : IUserService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;
        private const string PrimaryAdminEmail = "trin99832@gmail.com";

        public UserService(AppDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<ServiceResult<UserActionResponseDto>> CreateUserAsync(
            RegisterOrCreateUserDto request,
            string actorEmail,
            string actorName)
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            if (await _context.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
            {
                return ServiceResult<UserActionResponseDto>.Fail(400, "Email này đã tồn tại trong hệ thống.");
            }

            var newUser = new User
            {
                Name = request.Name.Trim(),
                Email = normalizedEmail,
                PasswordHash = PasswordHelper.HashPassword(request.Password),
                Role = string.IsNullOrWhiteSpace(request.Role) ? "Employee" : request.Role,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            await _auditLogService.AddLogAsync(
                actorEmail,
                actorName,
                "CREATE_USER",
                "User",
                newUser.Id,
                $"Tạo tài khoản {newUser.Email} (Vai trò: {newUser.Role})");

            return ServiceResult<UserActionResponseDto>.Ok(new UserActionResponseDto
            {
                Message = $"Đã tạo tài khoản {newUser.Email} thành công.",
                User = DtoMapper.ToUserDto(newUser)
            });
        }

        public async Task<List<UserResponseDto>> GetUsersAsync()
        {
            return await _context.Users
                .AsNoTracking()
                .OrderBy(u => u.Id)
                .Select(u => new UserResponseDto
                {
                    Id = u.Id,
                    Email = u.Email,
                    Name = u.Name,
                    Role = u.Role,
                    PictureUrl = u.PictureUrl,
                    HasPassword = !string.IsNullOrEmpty(u.PasswordHash),
                    CreatedAt = u.CreatedAt
                })
                .ToListAsync();
        }

        public async Task<ServiceResult<UserActionResponseDto>> UpdateUserRoleAsync(
            int id,
            UpdateUserRoleDto request,
            int? currentUserId,
            string actorEmail,
            string actorName)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return ServiceResult<UserActionResponseDto>.Fail(404, "Người dùng không tồn tại.");
            }

            if (user.Email.ToLower() == PrimaryAdminEmail && request.Role != "Admin")
            {
                return ServiceResult<UserActionResponseDto>.Fail(400, "Không thể hạ quyền của Quản trị viên chính thức hệ thống.");
            }

            if (currentUserId.HasValue && currentUserId.Value == user.Id && request.Role != "Admin")
            {
                return ServiceResult<UserActionResponseDto>.Fail(400, "Bạn không thể tự hạ quyền Admin của chính mình.");
            }

            var prevRole = user.Role;
            user.Role = request.Role;
            _auditLogService.AddLog(
                actorEmail,
                actorName,
                "UPDATE_USER_ROLE",
                "User",
                user.Id,
                $"Đổi quyền {user.Email}: {prevRole} -> {user.Role}");

            await _context.SaveChangesAsync();

            return ServiceResult<UserActionResponseDto>.Ok(new UserActionResponseDto
            {
                Message = $"Đã cập nhật quyền của {user.Email} thành {user.Role}.",
                User = DtoMapper.ToUserDto(user)
            });
        }

        public async Task<ServiceResult<ApiMessageDto>> DeleteUserAsync(
            int id,
            int? currentUserId,
            string actorEmail,
            string actorName)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return ServiceResult<ApiMessageDto>.Fail(404, "Người dùng không tồn tại.");
            }

            if (user.Email.ToLower() == PrimaryAdminEmail)
            {
                return ServiceResult<ApiMessageDto>.Fail(400, "Không thể xóa Quản trị viên chính thức hệ thống.");
            }

            if (currentUserId.HasValue && currentUserId.Value == user.Id)
            {
                return ServiceResult<ApiMessageDto>.Fail(400, "Bạn không thể tự xóa tài khoản của chính mình.");
            }

            var removedEmail = user.Email;
            _context.Users.Remove(user);
            _auditLogService.AddLog(actorEmail, actorName, "DELETE_USER", "User", id, $"Xóa tài khoản {removedEmail}");
            await _context.SaveChangesAsync();

            return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
            {
                Message = $"Đã xóa tài khoản {removedEmail} thành công."
            });
        }
    }
}
