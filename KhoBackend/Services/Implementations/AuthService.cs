using Google.Apis.Auth;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace KhoBackend.Services.Implementations
{
    public class AuthService : IAuthService
    {
        private const int MaxFailedLoginAttempts = 5;
        private const int LockoutDurationMinutes = 15;
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAuditLogService _auditLogService;
        private readonly IMemoryCache? _memoryCache;
        private readonly ILogger<AuthService>? _logger;
        private const string GoogleClientId = "859134073878-kr4krund30dmhbv4q5oaepjegvt3fgu7.apps.googleusercontent.com";

        public AuthService(
            AppDbContext context,
            IConfiguration config,
            IAuditLogService auditLogService,
            IMemoryCache? memoryCache = null,
            ILogger<AuthService>? logger = null)
        {
            _context = context;
            _config = config;
            _auditLogService = auditLogService;
            _memoryCache = memoryCache;
            _logger = logger;
        }

        public async Task<ServiceResult<LoginResponseDto>> LoginAsync(LoginRequestDto request)
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            if (user == null)
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > DateTime.UtcNow)
            {
                return ServiceResult<LoginResponseDto>.Fail(
                    429,
                    $"Tài khoản đã tạm thời bị khóa trong {LockoutDurationMinutes} phút do nhập sai mật khẩu quá {MaxFailedLoginAttempts} lần. Vui lòng thử lại sau.");
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Tài khoản này được đăng ký qua Google. Vui lòng chọn 'Đăng nhập bằng Google'.");
            }

            if (!PasswordHelper.VerifyPassword(request.Password, user.PasswordHash))
            {
                if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value <= DateTime.UtcNow)
                {
                    user.FailedLoginCount = 0;
                    user.LockoutEndUtc = null;
                }

                user.FailedLoginCount++;
                if (user.FailedLoginCount >= MaxFailedLoginAttempts)
                {
                    user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(LockoutDurationMinutes);
                    await _context.SaveChangesAsync();
                    return ServiceResult<LoginResponseDto>.Fail(
                        429,
                        $"Tài khoản đã tạm thời bị khóa trong {LockoutDurationMinutes} phút do nhập sai mật khẩu quá {MaxFailedLoginAttempts} lần. Vui lòng thử lại sau.");
                }

                await _context.SaveChangesAsync();
                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            if (!user.IsActive)
            {
                return ServiceResult<LoginResponseDto>.Fail(403, "Tài khoản này đã bị vô hiệu hóa bởi Quản trị viên.");
            }

            if (user.FailedLoginCount != 0 || user.LockoutEndUtc != null)
            {
                user.FailedLoginCount = 0;
                user.LockoutEndUtc = null;
                await _context.SaveChangesAsync();
            }

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = GenerateJwtToken(user),
                User = DtoMapper.ToUserDto(user),
                Message = "Đăng nhập thành công"
            });
        }

        public async Task<ServiceResult<LoginResponseDto>> RegisterAsync(RegisterOrCreateUserDto request)
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            if (existingUser != null)
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Email này đã được sử dụng.");
            }

            bool isFirstUser = !await _context.Users.AnyAsync();

            var user = new User
            {
                Email = normalizedEmail,
                Name = request.Name.Trim(),
                PasswordHash = PasswordHelper.HashPassword(request.Password),
                Role = isFirstUser ? "Admin" : "Employee",
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = GenerateJwtToken(user),
                User = DtoMapper.ToUserDto(user),
                Message = "Đăng ký tài khoản thành công"
            });
        }

        public async Task<ServiceResult<LoginResponseDto>> GoogleLoginAsync(GoogleLoginRequestDto request)
        {
            GoogleJsonWebSignature.Payload payload;
            try
            {
                var settings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new List<string> { GoogleClientId }
                };

                payload = await VerifyGoogleTokenAsync(request.IdToken, settings);
            }
            catch (Exception ex) when (
                ex is InvalidJwtException ||
                ex is Newtonsoft.Json.JsonException ||
                ex is ArgumentException ||
                ex is FormatException)
            {
                _logger?.LogWarning(ex, "Google ID token validation failed.");
                return ServiceResult<LoginResponseDto>.Fail(401, "Google token không hợp lệ hoặc đã hết hạn.");
            }

            if (payload == null)
            {
                return ServiceResult<LoginResponseDto>.Fail(401, "Google token không hợp lệ.");
            }

            if (payload.EmailVerified != true || string.IsNullOrWhiteSpace(payload.Email))
            {
                return ServiceResult<LoginResponseDto>.Fail(401, "Email Google chưa được xác minh. Không thể đăng nhập.");
            }

            var normalizedEmail = payload.Email.Trim().ToLower();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            if (user == null)
            {
                return ServiceResult<LoginResponseDto>.Fail(
                    403,
                    "Tài khoản chưa được cấp quyền trong hệ thống. Vui lòng liên hệ Quản trị viên.");
            }

            if (!user.IsActive)
            {
                return ServiceResult<LoginResponseDto>.Fail(403, "Tài khoản này đã bị vô hiệu hóa bởi Quản trị viên.");
            }

            bool updated = false;
            if (!string.IsNullOrEmpty(payload.Picture) &&
                (string.IsNullOrEmpty(user.PictureUrl) || user.PictureUrl.Contains("googleusercontent.com")))
            {
                user.PictureUrl = payload.Picture;
                updated = true;
            }

            if (!string.IsNullOrEmpty(payload.Name) && (string.IsNullOrEmpty(user.Name) || user.Name == "Google User"))
            {
                user.Name = payload.Name;
                updated = true;
            }

            if (updated)
            {
                await _context.SaveChangesAsync();
            }

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = GenerateJwtToken(user),
                User = DtoMapper.ToUserDto(user),
                Message = "Đăng nhập Google thành công"
            });
        }

        protected virtual Task<GoogleJsonWebSignature.Payload> VerifyGoogleTokenAsync(
            string idToken,
            GoogleJsonWebSignature.ValidationSettings settings)
        {
            return GoogleJsonWebSignature.ValidateAsync(idToken, settings);
        }

        public async Task<ServiceResult<CurrentUserResponseDto>> GetCurrentUserAsync(int userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return ServiceResult<CurrentUserResponseDto>.Fail(404, "Người dùng không tồn tại.");
            }

            return ServiceResult<CurrentUserResponseDto>.Ok(new CurrentUserResponseDto
            {
                User = DtoMapper.ToUserDto(user)
            });
        }

        public async Task<ServiceResult<LoginResponseDto>> UpdateProfileAsync(int userId, UpdateProfileDto request)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return ServiceResult<LoginResponseDto>.Fail(404, "Người dùng không tồn tại.");
            }

            user.Name = request.Name.Trim();
            if (request.PictureUrl != null)
            {
                user.PictureUrl = string.IsNullOrWhiteSpace(request.PictureUrl)
                    ? null
                    : request.PictureUrl.Trim();
            }

            await _context.SaveChangesAsync();

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = GenerateJwtToken(user),
                User = DtoMapper.ToUserDto(user),
                Message = "Đã cập nhật thông tin tài khoản cá nhân."
            });
        }

        public async Task<ServiceResult<UserActionResponseDto>> UpdatePasswordAsync(int userId, ChangePasswordDto request)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return ServiceResult<UserActionResponseDto>.Fail(404, "Người dùng không tồn tại.");
            }

            if (!string.IsNullOrEmpty(user.PasswordHash))
            {
                if (string.IsNullOrEmpty(request.CurrentPassword) ||
                    !PasswordHelper.VerifyPassword(request.CurrentPassword, user.PasswordHash))
                {
                    return ServiceResult<UserActionResponseDto>.Fail(400, "Mật khẩu hiện tại không chính xác.");
                }
            }

            user.PasswordHash = PasswordHelper.HashPassword(request.NewPassword);
            user.TokenVersion++;
            user.FailedLoginCount = 0;
            user.LockoutEndUtc = null;

            _auditLogService.AddLog(
                user.Email,
                user.Name,
                "UPDATE_PASSWORD",
                "User",
                user.Id,
                $"Tài khoản {user.Email} cập nhật mật khẩu cá nhân");

            await _context.SaveChangesAsync();
            _memoryCache?.Remove(UserAuthCacheHelper.GetCacheKey(user.Id));

            return ServiceResult<UserActionResponseDto>.Ok(new UserActionResponseDto
            {
                User = DtoMapper.ToUserDto(user),
                Message = "Đã cập nhật mật khẩu thành công."
            });
        }

        public async Task<ServiceResult<ApiMessageDto>> LogoutAllAsync(int userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return ServiceResult<ApiMessageDto>.Fail(404, "Người dùng không tồn tại.");
            }

            user.TokenVersion++;
            _auditLogService.AddLog(
                user.Email,
                user.Name,
                "LOGOUT_ALL",
                "User",
                user.Id,
                $"Tài khoản {user.Email} đăng xuất khỏi tất cả thiết bị");

            await _context.SaveChangesAsync();
            _memoryCache?.Remove(UserAuthCacheHelper.GetCacheKey(user.Id));

            return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
            {
                Message = "Đã đăng xuất khỏi tất cả phiên đăng nhập trên mọi thiết bị."
            });
        }

        private string GenerateJwtToken(User user)
        {
            var jwtSettings = _config.GetSection("Jwt");
            var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                ?? _config["JWT_SECRET_KEY"];
            if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
            {
                throw new InvalidOperationException("Biến môi trường JWT_SECRET_KEY chưa được cấu hình hợp lệ (>= 32 ký tự).");
            }
            var key = Encoding.UTF8.GetBytes(jwtSecret);
            var expiryHours = Math.Clamp(_config.GetValue<int?>("Jwt:ExpiryHours") ?? 12, 1, 168);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Email, user.Email),
                new(ClaimTypes.Name, user.Name ?? ""),
                new(ClaimTypes.Role, user.Role),
                new("tv", user.TokenVersion.ToString())
            };

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddHours(expiryHours),
                Issuer = jwtSettings["Issuer"],
                Audience = jwtSettings["Audience"],
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }
    }
}
