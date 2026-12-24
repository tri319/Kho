using System.ComponentModel.DataAnnotations;

namespace KhoBackend.DTOs.Auth
{
    public class GoogleLoginRequestDto
    {
        [Required]
        [MaxLength(4096, ErrorMessage = "Google token không hợp lệ.")]
        public string IdToken { get; set; } = string.Empty;
    }

    public class LoginRequestDto
    {
        [Required(ErrorMessage = "Email không được để trống")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        [MaxLength(256, ErrorMessage = "Email tối đa 256 ký tự")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu không được để trống")]
        [MaxLength(128, ErrorMessage = "Mật khẩu tối đa 128 ký tự")]
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterOrCreateUserDto
    {
        [Required(ErrorMessage = "Họ tên không được để trống")]
        [MaxLength(128, ErrorMessage = "Họ tên tối đa 128 ký tự")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email không được để trống")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        [MaxLength(256, ErrorMessage = "Email tối đa 256 ký tự")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu không được để trống")]
        [MinLength(8, ErrorMessage = "Mật khẩu phải có ít nhất 8 ký tự")]
        [MaxLength(128, ErrorMessage = "Mật khẩu tối đa 128 ký tự")]
        public string Password { get; set; } = string.Empty;

        [RegularExpression("^(Admin|Manager|WarehouseStaff|SalesStaff|Employee)$", ErrorMessage = "Role phải là Admin, Manager, WarehouseStaff, SalesStaff hoặc Employee")]
        public string Role { get; set; } = "Employee";
    }

    public class UpdateProfileDto : IValidatableObject
    {
        [Required(ErrorMessage = "Họ tên không được để trống")]
        [MaxLength(128, ErrorMessage = "Họ tên tối đa 128 ký tự")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000, ErrorMessage = "Đường dẫn ảnh đại diện tối đa 1000 ký tự")]
        public string? PictureUrl { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (string.IsNullOrWhiteSpace(PictureUrl))
            {
                yield break;
            }

            var url = PictureUrl.Trim();
            bool isSafeRelative = url.StartsWith("/", StringComparison.Ordinal) && !url.StartsWith("//", StringComparison.Ordinal);
            bool isSafeAbsolute = Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                                  (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

            if (!isSafeRelative && !isSafeAbsolute)
            {
                yield return new ValidationResult(
                    "Đường dẫn ảnh đại diện chỉ chấp nhận http://, https:// hoặc đường dẫn nội bộ hợp lệ.",
                    new[] { nameof(PictureUrl) });
            }
        }
    }

    public class ChangePasswordDto
    {
        [MaxLength(128, ErrorMessage = "Mật khẩu hiện tại tối đa 128 ký tự")]
        public string? CurrentPassword { get; set; }

        [Required(ErrorMessage = "Mật khẩu mới không được để trống")]
        [MinLength(8, ErrorMessage = "Mật khẩu mới phải có ít nhất 8 ký tự")]
        [MaxLength(128, ErrorMessage = "Mật khẩu mới tối đa 128 ký tự")]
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
        [MaxLength(512, ErrorMessage = "Refresh token không hợp lệ.")]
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
