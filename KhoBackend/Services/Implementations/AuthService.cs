using Google.Apis.Auth;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace KhoBackend.Services.Implementations
{
    public class AuthService : IAuthService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAuditLogService _auditLogService;
        private const string GoogleClientId = "859134073878-kr4krund30dmhbv4q5oaepjegvt3fgu7.apps.googleusercontent.com";
        private const string PrimaryAdminEmail = "trin99832@gmail.com";

        public AuthService(AppDbContext context, IConfiguration config, IAuditLogService auditLogService)
        {
            _context = context;
            _config = config;
            _auditLogService = auditLogService;
        }

        public async Task<ServiceResult<LoginResponseDto>> LoginAsync(LoginRequestDto request)
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null)
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Tài khoản này được đăng ký qua Google. Vui lòng chọn 'Đăng nhập bằng Google'.");
            }

            if (!PasswordHelper.VerifyPassword(request.Password, user.PasswordHash))
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            if (!user.IsActive)
            {
                return ServiceResult<LoginResponseDto>.Fail(403, "Tài khoản này đã bị vô hiệu hóa bởi Quản trị viên.");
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
            var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (existingUser != null)
            {
                return ServiceResult<LoginResponseDto>.Fail(400, "Email này đã được sử dụng.");
            }

            bool isFirstUser = !await _context.Users.AnyAsync();
            bool isPrimaryAdmin = normalizedEmail == PrimaryAdminEmail;

            var user = new User
            {
                Email = normalizedEmail,
                Name = request.Name.Trim(),
                PasswordHash = PasswordHelper.HashPassword(request.Password),
                Role = (isPrimaryAdmin || isFirstUser) ? "Admin" : "Employee",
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
            try
            {
                var settings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new List<string> { GoogleClientId }
                };

                var payload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken, settings);
                if (payload == null)
                {
                    return ServiceResult<LoginResponseDto>.Fail(400, "Google token không hợp lệ.");
                }

                var normalizedEmail = payload.Email.Trim().ToLower();
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);
                bool isPrimaryAdmin = normalizedEmail == PrimaryAdminEmail;

                if (user == null)
                {
                    bool isFirstUser = !await _context.Users.AnyAsync();
                    user = new User
                    {
                        Email = normalizedEmail,
                        Name = payload.Name ?? "Google User",
                        PictureUrl = payload.Picture,
                        Role = (isPrimaryAdmin || isFirstUser) ? "Admin" : "Employee",
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.Users.Add(user);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    bool updated = false;
                    if (isPrimaryAdmin && user.Role != "Admin")
                    {
                        user.Role = "Admin";
                        updated = true;
                    }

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
                }

                if (!user.IsActive)
                {
                    return ServiceResult<LoginResponseDto>.Fail(403, "Tài khoản này đã bị vô hiệu hóa bởi Quản trị viên.");
                }

                return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
                {
                    Token = GenerateJwtToken(user),
                    User = DtoMapper.ToUserDto(user),
                    Message = "Đăng nhập Google thành công"
                });
            }
            catch (Exception ex)
            {
                return ServiceResult<LoginResponseDto>.Fail(400, $"Lỗi xác thực Google: {ex.Message}");
            }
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
            _auditLogService.AddLog(
                user.Email,
                user.Name,
                "UPDATE_PASSWORD",
                "User",
                user.Id,
                $"Tài khoản {user.Email} cập nhật mật khẩu cá nhân");

            await _context.SaveChangesAsync();

            return ServiceResult<UserActionResponseDto>.Ok(new UserActionResponseDto
            {
                User = DtoMapper.ToUserDto(user),
                Message = "Đã cập nhật mật khẩu thành công."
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

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Email, user.Email),
                new(ClaimTypes.Name, user.Name ?? ""),
                new(ClaimTypes.Role, user.Role)
            };

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddDays(7),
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
