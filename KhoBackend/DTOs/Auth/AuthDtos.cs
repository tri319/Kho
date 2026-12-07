using System.ComponentModel.DataAnnotations;

namespace KhoBackend.DTOs.Auth
{
    public class GoogleLoginRequestDto
    {
        [Required]
        public string IdToken { get; set; } = string.Empty;
    }

    public class LoginRequestDto
    {
        [Required(ErrorMessage = "Email không được để trống")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu không được để trống")]
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterOrCreateUserDto
    {
        [Required(ErrorMessage = "Họ tên không được để trống")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email không được để trống")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu không được để trống")]
        [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự")]
        public string Password { get; set; } = string.Empty;

        [RegularExpression("^(Admin|Manager|WarehouseStaff|SalesStaff|Employee)$", ErrorMessage = "Role phải là Admin, Manager, WarehouseStaff, SalesStaff hoặc Employee")]
        public string Role { get; set; } = "Employee";
    }

    public class UpdateProfileDto
    {
        [Required(ErrorMessage = "Họ tên không được để trống")]
        public string Name { get; set; } = string.Empty;

        public string? PictureUrl { get; set; }
    }

    public class ChangePasswordDto
    {
        public string? CurrentPassword { get; set; }

        [Required(ErrorMessage = "Mật khẩu mới không được để trống")]
        [MinLength(6, ErrorMessage = "Mật khẩu mới phải có ít nhất 6 ký tự")]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class UpdateUserRoleDto
    {
        [Required]
        [RegularExpression("^(Admin|Manager|WarehouseStaff|SalesStaff|Employee)$", ErrorMessage = "Role phải là Admin, Manager, WarehouseStaff, SalesStaff hoặc Employee")]
        public string Role { get; set; } = string.Empty;
    }

    public class UpdateUserStatusDto
    {
        public bool IsActive { get; set; }
    }

    public class UserResponseDto
    {
        public int Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string? PictureUrl { get; set; }
        public bool HasPassword { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
    }

    public class LoginResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public string? RefreshToken { get; set; }
        public DateTime? AccessTokenExpiresAt { get; set; }
        public UserResponseDto User { get; set; } = null!;
        public string Message { get; set; } = string.Empty;
    }

    public class AuthClientContext
    {
        public string? IpAddress { get; set; }
        public string? DeviceInfo { get; set; }
    }

    public class RefreshTokenRequestDto
    {
        public string? RefreshToken { get; set; }
    }

    public class UserSessionDto
    {
        public int Id { get; set; }
        public string FamilyId { get; set; } = string.Empty;
        public string? DeviceInfo { get; set; }
        public string? CreatedByIp { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
        public bool IsCurrentSession { get; set; }
    }

    public class CurrentUserResponseDto
    {
        public UserResponseDto User { get; set; } = null!;
    }

    public class UserActionResponseDto
    {
        public string Message { get; set; } = string.Empty;
        public UserResponseDto User { get; set; } = null!;
    }
}
