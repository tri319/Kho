using Google.Apis.Auth;
using KhoBackend.Data;
using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace KhoBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly string _googleClientId;
        private const string PrimaryAdminEmail = "trin99832@gmail.com";

        public AuthController(AppDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
            _googleClientId = "859134073878-kr4krund30dmhbv4q5oaepjegvt3fgu7.apps.googleusercontent.com";
        }

        public class GoogleLoginRequest
        {
            [Required]
            public string IdToken { get; set; } = string.Empty;
        }

        public class LoginRequest
        {
            [Required(ErrorMessage = "Email không được để trống")]
            [EmailAddress(ErrorMessage = "Email không hợp lệ")]
            public string Email { get; set; } = string.Empty;

            [Required(ErrorMessage = "Mật khẩu không được để trống")]
            public string Password { get; set; } = string.Empty;
        }

        public class RegisterRequest
        {
            [Required(ErrorMessage = "Họ tên không được để trống")]
            public string Name { get; set; } = string.Empty;

            [Required(ErrorMessage = "Email không được để trống")]
            [EmailAddress(ErrorMessage = "Email không hợp lệ")]
            public string Email { get; set; } = string.Empty;

            [Required(ErrorMessage = "Mật khẩu không được để trống")]
            [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự")]
            public string Password { get; set; } = string.Empty;
        }

        public class UpdateProfileRequest
        {
            [Required(ErrorMessage = "Họ tên không được để trống")]
            public string Name { get; set; } = string.Empty;

            public string? PictureUrl { get; set; }
        }

        public class UpdatePasswordRequest
        {
            public string? CurrentPassword { get; set; }

            [Required(ErrorMessage = "Mật khẩu mới không được để trống")]
            [MinLength(6, ErrorMessage = "Mật khẩu mới phải có ít nhất 6 ký tự")]
            public string NewPassword { get; set; } = string.Empty;
        }

        private static object BuildUserDto(User user) => new
        {
            user.Id,
            user.Email,
            user.Name,
            user.Role,
            user.PictureUrl,
            hasPassword = !string.IsNullOrEmpty(user.PasswordHash)
        };

        /// <summary>
        /// Đăng nhập bằng Email và Mật khẩu
        /// </summary>
        [HttpPost("Login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = string.Join("; ", errors) });
            }

            var normalizedEmail = request.Email.Trim().ToLower();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null)
            {
                return BadRequest(new { message = "Email hoặc mật khẩu không chính xác." });
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                return BadRequest(new { message = "Tài khoản này được đăng ký qua Google. Vui lòng chọn 'Đăng nhập bằng Google'." });
            }

            if (!PasswordHelper.VerifyPassword(request.Password, user.PasswordHash))
            {
                return BadRequest(new { message = "Email hoặc mật khẩu không chính xác." });
            }

            var token = GenerateJwtToken(user);
            return Ok(new
            {
                token,
                user = BuildUserDto(user),
                message = "Đăng nhập thành công"
            });
        }

        /// <summary>
        /// Đăng ký tài khoản mới bằng Email và Mật khẩu
        /// </summary>
        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = string.Join("; ", errors) });
            }

            var normalizedEmail = request.Email.Trim().ToLower();
            var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (existingUser != null)
            {
                return BadRequest(new { message = "Email này đã được sử dụng." });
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

            var token = GenerateJwtToken(user);
            return Ok(new
            {
                token,
                user = BuildUserDto(user),
                message = "Đăng ký tài khoản thành công"
            });
        }

        /// <summary>
        /// Đăng nhập bằng Google Sign-In IdToken
        /// </summary>
        [HttpPost("GoogleLogin")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequest request)
        {
            try
            {
                var settings = new GoogleJsonWebSignature.ValidationSettings()
                {
                    Audience = new List<string>() { _googleClientId }
                };

                // Xác thực token từ Google
                var payload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken, settings);
                
                if (payload == null)
                    return BadRequest(new { message = "Google token không hợp lệ." });

                var normalizedEmail = payload.Email.Trim().ToLower();
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

                // Kiểm tra xem có phải email Admin chính thức không (trin99832@gmail.com)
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

                    // Luôn đảm bảo tài khoản trin99832@gmail.com có vai trò Admin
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

                var token = GenerateJwtToken(user);

                return Ok(new
                {
                    token,
                    user = BuildUserDto(user),
                    message = "Đăng nhập Google thành công"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"Lỗi xác thực Google: {ex.Message}" });
            }
        }

        /// <summary>
        /// Lấy thông tin người dùng hiện tại từ JWT token
        /// </summary>
        [HttpGet("Me")]
        [Authorize]
        public async Task<IActionResult> GetCurrentUser()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                           ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { message = "Không xác định được danh tính người dùng." });
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "Người dùng không tồn tại." });
            }

            return Ok(new
            {
                user = BuildUserDto(user)
            });
        }

        /// <summary>
        /// Cập nhật thông tin tài khoản cá nhân (Tên, Ảnh đại diện)
        /// </summary>
        [HttpPut("Profile")]
        [Authorize]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = string.Join("; ", errors) });
            }

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { message = "Không xác định được tài khoản." });
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "Người dùng không tồn tại." });
            }

            user.Name = request.Name.Trim();
            if (request.PictureUrl != null)
            {
                user.PictureUrl = string.IsNullOrWhiteSpace(request.PictureUrl)
                    ? null
                    : request.PictureUrl.Trim();
            }

            await _context.SaveChangesAsync();

            var refreshedToken = GenerateJwtToken(user);
            return Ok(new
            {
                token = refreshedToken,
                user = BuildUserDto(user),
                message = "Đã cập nhật thông tin tài khoản cá nhân."
            });
        }

        /// <summary>
        /// Đổi mật khẩu hoặc tạo mật khẩu mới (hỗ trợ cả tài khoản đăng nhập Google)
        /// </summary>
        [HttpPut("Password")]
        [Authorize]
        public async Task<IActionResult> UpdatePassword([FromBody] UpdatePasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = string.Join("; ", errors) });
            }

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { message = "Không xác định được tài khoản." });
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "Người dùng không tồn tại." });
            }

            if (!string.IsNullOrEmpty(user.PasswordHash))
            {
                if (string.IsNullOrEmpty(request.CurrentPassword) ||
                    !PasswordHelper.VerifyPassword(request.CurrentPassword, user.PasswordHash))
                {
                    return BadRequest(new { message = "Mật khẩu hiện tại không chính xác." });
                }
            }

            user.PasswordHash = PasswordHelper.HashPassword(request.NewPassword);
            _context.AuditLogs.Add(new AuditLog
            {
                ActorEmail = user.Email,
                ActorName = user.Name,
                Action = "UPDATE_PASSWORD",
                EntityType = "User",
                EntityId = user.Id,
                Details = $"Tài khoản {user.Email} cập nhật mật khẩu cá nhân",
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return Ok(new
            {
                user = BuildUserDto(user),
                message = "Đã cập nhật mật khẩu thành công."
            });
        }

        private string GenerateJwtToken(User user)
        {
            var jwtSettings = _config.GetSection("Jwt");
            var key = Encoding.UTF8.GetBytes(jwtSettings["Key"]!);

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(ClaimTypes.Name, user.Name ?? ""),
                new Claim(ClaimTypes.Role, user.Role)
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
