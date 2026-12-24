using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace KhoBackend.Services.Implementations
{
    public class UserService : IUserService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;
        private readonly IMemoryCache? _memoryCache;
        private readonly IDistributedCache? _distributedCache;

        public UserService(
            AppDbContext context,
            IAuditLogService auditLogService,
            IMemoryCache? memoryCache = null,
            IDistributedCache? distributedCache = null)
        {
            _context = context;
            _auditLogService = auditLogService;
            _memoryCache = memoryCache;
            _distributedCache = distributedCache;
        }

        public async Task<ServiceResult<UserActionResponseDto>> CreateUserAsync(
            RegisterOrCreateUserDto request,
            string actorEmail,
            string actorName)
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            if (await _context.Users.AnyAsync(u => u.Email == normalizedEmail))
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
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                return ServiceResult<UserActionResponseDto>.Fail(400, "Email này đã tồn tại trong hệ thống.");
            }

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
                    IsActive = u.IsActive,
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
            var strategy = _context.Database.CreateExecutionStrategy();
            var result = await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var user = await _context.Users.FindAsync(id);
                if (user == null)
                {
                    await tx.RollbackAsync();
                    return ServiceResult<UserActionResponseDto>.Fail(404, "Người dùng không tồn tại.");
                }

                if (currentUserId.HasValue && currentUserId.Value == user.Id && request.Role != "Admin")
                {
                    await tx.RollbackAsync();
                    return ServiceResult<UserActionResponseDto>.Fail(400, "Bạn không thể tự hạ quyền Admin của chính mình.");
                }

                if (user.Role == "Admin" && user.IsActive && request.Role != "Admin")
                {
                    var otherActiveAdmins = await _context.Users
                        .CountAsync(u => u.Role == "Admin" && u.IsActive && u.Id != user.Id);
                    if (otherActiveAdmins == 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<UserActionResponseDto>.Fail(400, "Không thể hạ quyền Quản trị viên đang hoạt động cuối cùng trong hệ thống.");
                    }
                }

                var prevRole = user.Role;
                if (!string.Equals(prevRole, request.Role, StringComparison.OrdinalIgnoreCase))
                {
                    user.TokenVersion++;
                }
                user.Role = request.Role;
                _auditLogService.AddLog(
                    actorEmail,
                    actorName,
                    "UPDATE_USER_ROLE",
                    "User",
                    user.Id,
                    $"Đổi quyền {user.Email}: {prevRole} -> {user.Role}");

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return ServiceResult<UserActionResponseDto>.Ok(new UserActionResponseDto
                {
                    Message = $"Đã cập nhật quyền của {user.Email} thành {user.Role}.",
                    User = DtoMapper.ToUserDto(user)
                });
            });

            if (result.Success)
            {
                await UserAuthCacheHelper.InvalidateUserAsync(_distributedCache, _memoryCache, id);
            }

            return result;
        }

        public async Task<ServiceResult<UserActionResponseDto>> UpdateUserStatusAsync(
            int id,
            bool isActive,
            int? currentUserId,
            string actorEmail,
            string actorName)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            var result = await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var user = await _context.Users.FindAsync(id);
                if (user == null)
                {
                    await tx.RollbackAsync();
                    return ServiceResult<UserActionResponseDto>.Fail(404, "Người dùng không tồn tại.");
                }

                if (currentUserId.HasValue && currentUserId.Value == user.Id && !isActive)
                {
                    await tx.RollbackAsync();
                    return ServiceResult<UserActionResponseDto>.Fail(400, "Bạn không thể tự khóa tài khoản của chính mình.");
                }

                if (!isActive && user.Role == "Admin" && user.IsActive)
                {
                    var otherActiveAdmins = await _context.Users
                        .CountAsync(u => u.Role == "Admin" && u.IsActive && u.Id != user.Id);
                    if (otherActiveAdmins == 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<UserActionResponseDto>.Fail(400, "Không thể khóa Quản trị viên đang hoạt động cuối cùng trong hệ thống.");
                    }
                }

                user.IsActive = isActive;
                if (!isActive)
                {
                    user.TokenVersion++;
                    var now = DateTime.UtcNow;
                    var activeTokens = await _context.RefreshTokens
                        .Where(rt => rt.UserId == user.Id && rt.RevokedAtUtc == null)
                        .ToListAsync();
                    foreach (var rt in activeTokens)
                    {
                        rt.RevokedAtUtc = now;
                        rt.RevokeReason = "UserLocked";
                    }
                }
                _auditLogService.AddLog(
                    actorEmail,
                    actorName,
                    "UPDATE_USER_STATUS",
                    "User",
                    user.Id,
                    $"{(isActive ? "Mở khóa" : "Khóa")} tài khoản {user.Email}");

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return ServiceResult<UserActionResponseDto>.Ok(new UserActionResponseDto
                {
                    Message = isActive
                        ? $"Đã mở khóa tài khoản {user.Email}."
                        : $"Đã khóa tài khoản {user.Email} và thu hồi phiên truy cập.",
                    User = DtoMapper.ToUserDto(user)
                });
            });

            if (result.Success)
            {
                await UserAuthCacheHelper.InvalidateUserAsync(_distributedCache, _memoryCache, id);
            }

            return result;
        }

        public async Task<ServiceResult<ApiMessageDto>> DeleteUserAsync(
            int id,
            int? currentUserId,
            string actorEmail,
            string actorName)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            var result = await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var user = await _context.Users.FindAsync(id);
                if (user == null)
                {
                    await tx.RollbackAsync();
                    return ServiceResult<ApiMessageDto>.Fail(404, "Người dùng không tồn tại.");
                }

                if (currentUserId.HasValue && currentUserId.Value == user.Id)
                {
                    await tx.RollbackAsync();
                    return ServiceResult<ApiMessageDto>.Fail(400, "Bạn không thể tự xóa tài khoản của chính mình.");
                }

                if (user.Role == "Admin" && user.IsActive)
                {
                    var otherActiveAdmins = await _context.Users
                        .CountAsync(u => u.Role == "Admin" && u.IsActive && u.Id != user.Id);
                    if (otherActiveAdmins == 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<ApiMessageDto>.Fail(400, "Không thể xóa Quản trị viên đang hoạt động cuối cùng trong hệ thống.");
                    }
                }

                var removedEmail = user.Email;
                _context.Users.Remove(user);
                _auditLogService.AddLog(actorEmail, actorName, "DELETE_USER", "User", id, $"Xóa tài khoản {removedEmail}");
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
                {
                    Message = $"Đã xóa tài khoản {removedEmail} thành công."
                });
            });

            if (result.Success)
            {
                await UserAuthCacheHelper.InvalidateUserAsync(_distributedCache, _memoryCache, id);
            }

            return result;
        }

        private static bool IsUniqueConstraintViolation(DbUpdateException ex)
        {
            for (Exception? current = ex; current != null; current = current.InnerException)
            {
                if (current is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
