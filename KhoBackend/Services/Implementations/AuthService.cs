using Google.Apis.Auth;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace KhoBackend.Services.Implementations
{
    public class AuthService : IAuthService
    {
        private const int MaxFailedLoginAttempts = 5;
        private const int LockoutDurationMinutes = 15;
        private const int DefaultAccessExpiryMinutes = 30;
        private const int DefaultRefreshExpiryDays = 14;
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAuditLogService _auditLogService;
        private readonly IMemoryCache? _memoryCache;
        private readonly IDistributedCache? _distributedCache;
        private readonly ILogger<AuthService>? _logger;
        private const string GoogleClientId = "859134073878-kr4krund30dmhbv4q5oaepjegvt3fgu7.apps.googleusercontent.com";
        private static readonly Lazy<string> DummyPasswordHash =
            new(() => PasswordHelper.HashPassword("KhoXR-Timing-Equalization-Dummy-Secret-2026!"));

        public AuthService(
            AppDbContext context,
            IConfiguration config,
            IAuditLogService auditLogService,
            IMemoryCache? memoryCache = null,
            ILogger<AuthService>? logger = null,
            IDistributedCache? distributedCache = null)
        {
            _context = context;
            _config = config;
            _auditLogService = auditLogService;
            _memoryCache = memoryCache;
            _logger = logger;
            _distributedCache = distributedCache;
        }

        public async Task<ServiceResult<LoginResponseDto>> LoginAsync(
            LoginRequestDto request,
            AuthClientContext? clientContext = null)
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            if (user == null)
            {
                _ = PasswordHelper.VerifyPassword(request.Password, DummyPasswordHash.Value);
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            var nowUtc = DateTime.UtcNow;
            if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > nowUtc)
            {
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(
                    429,
                    $"Tài khoản đã tạm thời bị khóa trong {LockoutDurationMinutes} phút do nhập sai mật khẩu quá {MaxFailedLoginAttempts} lần. Vui lòng thử lại sau.");
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                _ = PasswordHelper.VerifyPassword(request.Password, DummyPasswordHash.Value);
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            if (!PasswordHelper.VerifyPassword(request.Password, user.PasswordHash))
            {
                KhoTelemetry.RecordAuthFailure();
                var lockUntil = nowUtc.AddMinutes(LockoutDurationMinutes);

                // Atomic SQL increment prevents concurrent wrong-password bursts from bypassing lockout threshold.
                await _context.Users
                    .Where(u => u.Id == user.Id)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            u => u.FailedLoginCount,
                            u => (u.LockoutEndUtc != null && u.LockoutEndUtc <= nowUtc) ? 1 : u.FailedLoginCount + 1)
                        .SetProperty(
                            u => u.LockoutEndUtc,
                            u => ((u.LockoutEndUtc != null && u.LockoutEndUtc <= nowUtc) ? 1 : u.FailedLoginCount + 1) >= MaxFailedLoginAttempts
                                ? (DateTime?)lockUntil
                                : null));

                await _context.Entry(user).ReloadAsync();
                if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > nowUtc)
                {
                    return ServiceResult<LoginResponseDto>.Fail(
                        429,
                        $"Tài khoản đã tạm thời bị khóa trong {LockoutDurationMinutes} phút do nhập sai mật khẩu quá {MaxFailedLoginAttempts} lần. Vui lòng thử lại sau.");
                }

                return ServiceResult<LoginResponseDto>.Fail(400, "Email hoặc mật khẩu không chính xác.");
            }

            if (!user.IsActive)
            {
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(403, "Tài khoản này đã bị vô hiệu hóa bởi Quản trị viên.");
            }

            if (user.FailedLoginCount != 0 || user.LockoutEndUtc != null)
            {
                user.FailedLoginCount = 0;
                user.LockoutEndUtc = null;
            }

            var (accessToken, refreshToken, expiresAtUtc) = await CreateRefreshSessionAsync(user, clientContext);
            await _context.SaveChangesAsync();

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = accessToken,
                RefreshToken = refreshToken,
                AccessTokenExpiresAt = expiresAtUtc,
                User = DtoMapper.ToUserDto(user),
                Message = "Đăng nhập thành công"
            });
        }

        public async Task<ServiceResult<LoginResponseDto>> RegisterAsync(
            RegisterOrCreateUserDto request,
            AuthClientContext? clientContext = null)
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

            var (accessToken, refreshToken, expiresAtUtc) = await CreateRefreshSessionAsync(user, clientContext);
            await _context.SaveChangesAsync();

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = accessToken,
                RefreshToken = refreshToken,
                AccessTokenExpiresAt = expiresAtUtc,
                User = DtoMapper.ToUserDto(user),
                Message = "Đăng ký tài khoản thành công"
            });
        }

        public async Task<ServiceResult<LoginResponseDto>> GoogleLoginAsync(
            GoogleLoginRequestDto request,
            AuthClientContext? clientContext = null)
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
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(401, "Google token không hợp lệ hoặc đã hết hạn.");
            }

            if (payload == null)
            {
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(401, "Google token không hợp lệ.");
            }

            if (payload.EmailVerified != true || string.IsNullOrWhiteSpace(payload.Email))
            {
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(401, "Email Google chưa được xác minh. Không thể đăng nhập.");
            }

            var normalizedEmail = payload.Email.Trim().ToLower();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            if (user == null)
            {
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(
                    403,
                    "Tài khoản chưa được cấp quyền trong hệ thống. Vui lòng liên hệ Quản trị viên.");
            }

            if (!user.IsActive)
            {
                KhoTelemetry.RecordAuthFailure();
                return ServiceResult<LoginResponseDto>.Fail(403, "Tài khoản này đã bị vô hiệu hóa bởi Quản trị viên.");
            }

            if (!string.IsNullOrEmpty(payload.Picture) &&
                (string.IsNullOrEmpty(user.PictureUrl) || user.PictureUrl.Contains("googleusercontent.com")))
            {
                user.PictureUrl = payload.Picture;
            }

            if (!string.IsNullOrEmpty(payload.Name) && (string.IsNullOrEmpty(user.Name) || user.Name == "Google User"))
            {
                user.Name = payload.Name;
            }

            var (accessToken, refreshToken, expiresAtUtc) = await CreateRefreshSessionAsync(user, clientContext);
            await _context.SaveChangesAsync();

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = accessToken,
                RefreshToken = refreshToken,
                AccessTokenExpiresAt = expiresAtUtc,
                User = DtoMapper.ToUserDto(user),
                Message = "Đăng nhập Google thành công"
            });
        }

        public async Task<ServiceResult<LoginResponseDto>> RefreshTokenAsync(
            string? rawRefreshToken,
            AuthClientContext? clientContext = null)
        {
            if (string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                return ServiceResult<LoginResponseDto>.Fail(401, "Thiếu Refresh Token.");
            }

            var tokenHash = HashRefreshToken(rawRefreshToken.Trim());
            var strategy = _context.Database.CreateExecutionStrategy();
            var invalidateUserId = 0;

            var result = await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var tokenRow = await _context.RefreshTokens
                        .FromSqlInterpolated($"SELECT * FROM [RefreshTokens] WITH (UPDLOCK, ROWLOCK) WHERE [TokenHash] = {tokenHash}")
                        .FirstOrDefaultAsync();

                    if (tokenRow == null)
                    {
                        await dbTransaction.RollbackAsync();
                        KhoTelemetry.RecordAuthFailure();
                        return ServiceResult<LoginResponseDto>.Fail(401, "Refresh token không hợp lệ hoặc không tồn tại.");
                    }

                    var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == tokenRow.UserId);
                    var now = DateTime.UtcNow;

                    if (tokenRow.RevokedAtUtc != null)
                    {
                        // Reuse Detection: revoked refresh token replayed -> revoke entire family & bump TokenVersion
                        var familyTokens = await _context.RefreshTokens
                            .Where(t => t.FamilyId == tokenRow.FamilyId && t.RevokedAtUtc == null)
                            .ToListAsync();

                        foreach (var ft in familyTokens)
                        {
                            ft.RevokedAtUtc = now;
                            ft.RevokeReason = "ReuseDetected";
                        }

                        if (user != null)
                        {
                            user.TokenVersion++;
                            invalidateUserId = user.Id;
                        }

                        _auditLogService.AddLog(
                            user?.Email ?? $"user:{tokenRow.UserId}",
                            user?.Name ?? "System Security",
                            "TOKEN_REUSE_DETECTED",
                            "RefreshToken",
                            tokenRow.UserId,
                            $"CẢNH BÁO BẢO MẬT CAO: Phát hiện tái sử dụng Refresh Token đã thu hồi (Family: {tokenRow.FamilyId}, IP: {clientContext?.IpAddress ?? "unknown"}). Đã thu hồi {familyTokens.Count} phiên liên quan và tăng TokenVersion.");

                        await _context.SaveChangesAsync();
                        await dbTransaction.CommitAsync();
                        KhoTelemetry.RecordTokenReuseAlert();
                        KhoTelemetry.RecordAuthFailure();

                        return ServiceResult<LoginResponseDto>.Fail(
                            401,
                            "Phát hiện tái sử dụng Refresh Token bất thường. Toàn bộ phiên đăng nhập liên quan đã bị thu hồi để bảo vệ tài khoản.");
                    }

                    if (tokenRow.ExpiresAtUtc <= now)
                    {
                        tokenRow.RevokedAtUtc = now;
                        tokenRow.RevokeReason = "Expired";
                        await _context.SaveChangesAsync();
                        await dbTransaction.CommitAsync();
                        KhoTelemetry.RecordAuthFailure();
                        return ServiceResult<LoginResponseDto>.Fail(401, "Refresh token đã hết hạn. Vui lòng đăng nhập lại.");
                    }

                    if (user == null || !user.IsActive)
                    {
                        tokenRow.RevokedAtUtc = now;
                        tokenRow.RevokeReason = "UserInactive";
                        await _context.SaveChangesAsync();
                        await dbTransaction.CommitAsync();
                        KhoTelemetry.RecordAuthFailure();
                        return ServiceResult<LoginResponseDto>.Fail(401, "Tài khoản đã bị vô hiệu hóa hoặc không còn tồn tại.");
                    }

                    // Rotate token within same FamilyId
                    var (newAccessToken, newRawRefresh, accessExpiresAt) = await CreateRefreshSessionAsync(
                        user,
                        clientContext,
                        familyId: tokenRow.FamilyId);

                    tokenRow.RevokedAtUtc = now;
                    tokenRow.RevokeReason = "Rotated";
                    tokenRow.ReplacedByTokenHash = HashRefreshToken(newRawRefresh);

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
                    {
                        Token = newAccessToken,
                        RefreshToken = newRawRefresh,
                        AccessTokenExpiresAt = accessExpiresAt,
                        User = DtoMapper.ToUserDto(user),
                        Message = "Làm mới phiên đăng nhập thành công"
                    });
                }
                catch
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });

            if (invalidateUserId > 0)
            {
                await UserAuthCacheHelper.InvalidateUserAsync(_distributedCache, _memoryCache, invalidateUserId);
            }

            return result;
        }

        public async Task<ServiceResult<ApiMessageDto>> LogoutSessionAsync(string? rawRefreshToken, int? userId = null)
        {
            if (!string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                var tokenHash = HashRefreshToken(rawRefreshToken.Trim());
                var query = _context.RefreshTokens.Where(rt => rt.TokenHash == tokenHash && rt.RevokedAtUtc == null);
                if (userId.HasValue)
                {
                    query = query.Where(rt => rt.UserId == userId.Value);
                }

                var row = await query.FirstOrDefaultAsync();
                if (row != null)
                {
                    row.RevokedAtUtc = DateTime.UtcNow;
                    row.RevokeReason = "UserLogout";
                    await _context.SaveChangesAsync();
                }
            }

            return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
            {
                Message = "Đã đăng xuất thành công."
            });
        }

        public async Task<ServiceResult<List<UserSessionDto>>> GetActiveSessionsAsync(
            int userId,
            string? currentRawRefreshToken = null)
        {
            var now = DateTime.UtcNow;
            var currentHash = string.IsNullOrWhiteSpace(currentRawRefreshToken)
                ? null
                : HashRefreshToken(currentRawRefreshToken.Trim());

            var sessions = await _context.RefreshTokens
                .AsNoTracking()
                .Where(rt => rt.UserId == userId && rt.RevokedAtUtc == null && rt.ExpiresAtUtc > now)
                .OrderByDescending(rt => rt.CreatedAtUtc)
                .Select(rt => new UserSessionDto
                {
                    Id = rt.Id,
                    FamilyId = rt.FamilyId,
                    DeviceInfo = rt.DeviceInfo,
                    CreatedByIp = rt.CreatedByIp,
                    CreatedAtUtc = rt.CreatedAtUtc,
                    ExpiresAtUtc = rt.ExpiresAtUtc,
                    IsCurrentSession = currentHash != null && rt.TokenHash == currentHash
                })
                .ToListAsync();

            return ServiceResult<List<UserSessionDto>>.Ok(sessions);
        }

        public async Task<ServiceResult<ApiMessageDto>> RevokeSessionAsync(
            int userId,
            int sessionId,
            string? actorIp = null)
        {
            var session = await _context.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.Id == sessionId && rt.UserId == userId);

            if (session == null)
            {
                return ServiceResult<ApiMessageDto>.Fail(404, "Phiên đăng nhập không tồn tại hoặc bạn không có quyền thu hồi.");
            }

            if (session.RevokedAtUtc == null)
            {
                session.RevokedAtUtc = DateTime.UtcNow;
                session.RevokeReason = "SessionRevoked";

                var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
                _auditLogService.AddLog(
                    user?.Email ?? $"user:{userId}",
                    user?.Name ?? "User",
                    "REVOKE_SESSION",
                    "RefreshToken",
                    session.Id,
                    $"Thu hồi phiên thiết bị #{session.Id} ({session.DeviceInfo ?? "Unknown"}, Family: {session.FamilyId}, IP yêu cầu: {actorIp ?? "unknown"})");

                await _context.SaveChangesAsync();
            }

            return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
            {
                Message = "Đã thu hồi phiên thiết bị thành công."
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
            var (accessToken, expiresAtUtc) = GenerateJwtTokenWithExpiry(user);

            return ServiceResult<LoginResponseDto>.Ok(new LoginResponseDto
            {
                Token = accessToken,
                AccessTokenExpiresAt = expiresAtUtc,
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

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                return ServiceResult<UserActionResponseDto>.Fail(400, "Tài khoản đăng nhập bằng Google chưa hỗ trợ tự đặt mật khẩu không qua xác thực lại. Vui lòng liên hệ Quản trị viên.");
            }

            if (string.IsNullOrEmpty(request.CurrentPassword) ||
                !PasswordHelper.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                return ServiceResult<UserActionResponseDto>.Fail(400, "Mật khẩu hiện tại không chính xác.");
            }

            var now = DateTime.UtcNow;
            user.PasswordHash = PasswordHelper.HashPassword(request.NewPassword);
            user.TokenVersion++;
            user.FailedLoginCount = 0;
            user.LockoutEndUtc = null;

            var activeTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == user.Id && rt.RevokedAtUtc == null)
                .ToListAsync();
            foreach (var rt in activeTokens)
            {
                rt.RevokedAtUtc = now;
                rt.RevokeReason = "PasswordChanged";
            }

            _auditLogService.AddLog(
                user.Email,
                user.Name,
                "UPDATE_PASSWORD",
                "User",
                user.Id,
                $"Tài khoản {user.Email} cập nhật mật khẩu cá nhân");

            await _context.SaveChangesAsync();
            await UserAuthCacheHelper.InvalidateUserAsync(_distributedCache, _memoryCache, user.Id);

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

            var now = DateTime.UtcNow;
            user.TokenVersion++;

            var activeTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == user.Id && rt.RevokedAtUtc == null)
                .ToListAsync();
            foreach (var rt in activeTokens)
            {
                rt.RevokedAtUtc = now;
                rt.RevokeReason = "LogoutAll";
            }

            _auditLogService.AddLog(
                user.Email,
                user.Name,
                "LOGOUT_ALL",
                "User",
                user.Id,
                $"Tài khoản {user.Email} đăng xuất khỏi tất cả thiết bị");

            await _context.SaveChangesAsync();
            await UserAuthCacheHelper.InvalidateUserAsync(_distributedCache, _memoryCache, user.Id);

            return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
            {
                Message = "Đã đăng xuất khỏi tất cả phiên đăng nhập trên mọi thiết bị."
            });
        }

        private Task<(string accessToken, string rawRefreshToken, DateTime accessExpiresAtUtc)> CreateRefreshSessionAsync(
            User user,
            AuthClientContext? clientContext,
            string? familyId = null)
        {
            var now = DateTime.UtcNow;
            var rawRefreshToken = GenerateCryptographicRefreshToken();
            var refreshDays = Math.Clamp(_config.GetValue<int?>("Jwt:RefreshExpiryDays") ?? DefaultRefreshExpiryDays, 1, 90);

            var deviceInfo = string.IsNullOrWhiteSpace(clientContext?.DeviceInfo)
                ? null
                : clientContext!.DeviceInfo!.Trim();
            if (deviceInfo is { Length: > 256 })
            {
                deviceInfo = deviceInfo[..256];
            }

            var createdIp = string.IsNullOrWhiteSpace(clientContext?.IpAddress)
                ? null
                : clientContext!.IpAddress!.Trim();
            if (createdIp is { Length: > 64 })
            {
                createdIp = createdIp[..64];
            }

            var refreshEntity = new RefreshToken
            {
                UserId = user.Id,
                TokenHash = HashRefreshToken(rawRefreshToken),
                FamilyId = string.IsNullOrWhiteSpace(familyId) ? Guid.NewGuid().ToString("N") : familyId,
                DeviceInfo = deviceInfo,
                CreatedByIp = createdIp,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddDays(refreshDays)
            };

            _context.RefreshTokens.Add(refreshEntity);
            var (accessToken, expiresAtUtc) = GenerateJwtTokenWithExpiry(user);
            return Task.FromResult((accessToken, rawRefreshToken, expiresAtUtc));
        }

        private (string token, DateTime expiresAtUtc) GenerateJwtTokenWithExpiry(User user)
        {
            var jwtSettings = _config.GetSection("Jwt");
            var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                ?? _config["JWT_SECRET_KEY"];
            if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
            {
                throw new InvalidOperationException("Biến môi trường JWT_SECRET_KEY chưa được cấu hình hợp lệ (>= 32 ký tự).");
            }
            var key = Encoding.UTF8.GetBytes(jwtSecret);
            var lifetime = ResolveAccessTokenLifetime();
            var expiresAtUtc = DateTime.UtcNow.Add(lifetime);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Email, user.Email),
                new(ClaimTypes.Name, user.Name ?? ""),
                new(ClaimTypes.Role, user.Role),
                new("tv", user.TokenVersion.ToString()),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
            };

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = expiresAtUtc,
                Issuer = jwtSettings["Issuer"],
                Audience = jwtSettings["Audience"],
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var token = tokenHandler.CreateToken(tokenDescriptor);
            return (tokenHandler.WriteToken(token), expiresAtUtc);
        }

        private TimeSpan ResolveAccessTokenLifetime()
        {
            var expiryMinutes = _config.GetValue<int?>("Jwt:ExpiryMinutes");
            if (expiryMinutes.HasValue)
            {
                return TimeSpan.FromMinutes(Math.Clamp(expiryMinutes.Value, 1, 10080));
            }

            var legacyHours = _config.GetValue<int?>("Jwt:ExpiryHours");
            if (legacyHours.HasValue)
            {
                return TimeSpan.FromHours(Math.Clamp(legacyHours.Value, 1, 168));
            }

            return TimeSpan.FromMinutes(DefaultAccessExpiryMinutes);
        }

        private static string GenerateCryptographicRefreshToken()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

        public static string HashRefreshToken(string rawToken)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
