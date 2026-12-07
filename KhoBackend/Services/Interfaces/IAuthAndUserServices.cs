using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;

namespace KhoBackend.Services.Interfaces
{
    public interface IAuthService
    {
        Task<ServiceResult<LoginResponseDto>> LoginAsync(LoginRequestDto request, AuthClientContext? clientContext = null);
        Task<ServiceResult<LoginResponseDto>> RegisterAsync(RegisterOrCreateUserDto request, AuthClientContext? clientContext = null);
        Task<ServiceResult<LoginResponseDto>> GoogleLoginAsync(GoogleLoginRequestDto request, AuthClientContext? clientContext = null);
        Task<ServiceResult<LoginResponseDto>> RefreshTokenAsync(string? rawRefreshToken, AuthClientContext? clientContext = null);
        Task<ServiceResult<ApiMessageDto>> LogoutSessionAsync(string? rawRefreshToken, int? userId = null);
        Task<ServiceResult<List<UserSessionDto>>> GetActiveSessionsAsync(int userId, string? currentRawRefreshToken = null);
        Task<ServiceResult<ApiMessageDto>> RevokeSessionAsync(int userId, int sessionId, string? actorIp = null);
        Task<ServiceResult<CurrentUserResponseDto>> GetCurrentUserAsync(int userId);
        Task<ServiceResult<LoginResponseDto>> UpdateProfileAsync(int userId, UpdateProfileDto request);
        Task<ServiceResult<UserActionResponseDto>> UpdatePasswordAsync(int userId, ChangePasswordDto request);
        Task<ServiceResult<ApiMessageDto>> LogoutAllAsync(int userId);
    }

    public interface IUserService
    {
        Task<ServiceResult<UserActionResponseDto>> CreateUserAsync(RegisterOrCreateUserDto request, string actorEmail, string actorName);
        Task<List<UserResponseDto>> GetUsersAsync();
        Task<ServiceResult<UserActionResponseDto>> UpdateUserRoleAsync(int id, UpdateUserRoleDto request, int? currentUserId, string actorEmail, string actorName);
        Task<ServiceResult<UserActionResponseDto>> UpdateUserStatusAsync(int id, bool isActive, int? currentUserId, string actorEmail, string actorName);
        Task<ServiceResult<ApiMessageDto>> DeleteUserAsync(int id, int? currentUserId, string actorEmail, string actorName);
    }
}
