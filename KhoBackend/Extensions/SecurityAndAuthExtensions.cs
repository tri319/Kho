using System.Net;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.RateLimiting;
using KhoBackend.Data;
using KhoBackend.Helpers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace KhoBackend.Extensions
{
    public static class SecurityAndAuthExtensions
    {
        public static IServiceCollection AddKhoSecurityAndAuth(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            var dataProtectionBuilder = services.AddDataProtection()
                .SetApplicationName("KhoXR");

            var certPath = configuration["DataProtection:CertificatePath"];
            if (!string.IsNullOrWhiteSpace(certPath) && File.Exists(certPath))
            {
                var certPassword = configuration["DataProtection:CertificatePassword"];
                var certificate = string.IsNullOrEmpty(certPassword)
                    ? new X509Certificate2(certPath)
                    : new X509Certificate2(certPath, certPassword);
                dataProtectionBuilder.ProtectKeysWithCertificate(certificate);
            }

            services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var env = sp.GetRequiredService<IHostEnvironment>();
                var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
                var keysDir = config["DataProtection:KeysDirectory"]
                    ?? Path.Combine(env.ContentRootPath, "keys");
                Directory.CreateDirectory(keysDir);

                if (env.IsProduction() && string.IsNullOrWhiteSpace(config["DataProtection:CertificatePath"]))
                {
                    loggerFactory.CreateLogger("KhoBackend.DataProtection").LogWarning(
                        "DataProtection key ring at '{KeysDir}' is stored without certificate encryption. Configure DataProtection:CertificatePath in Production.",
                        keysDir);
                }

                return new ConfigureOptions<KeyManagementOptions>(opts =>
                {
                    opts.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(keysDir), loggerFactory);
                });
            });

            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;

                var trustedProxies = configuration.GetSection("Networking:TrustedProxies").Get<string[]>();
                if (trustedProxies != null)
                {
                    foreach (var proxyRaw in trustedProxies)
                    {
                        if (IPAddress.TryParse(proxyRaw?.Trim(), out var proxyIp))
                        {
                            options.KnownProxies.Add(proxyIp);
                        }
                    }
                }

                var trustedNetworks = configuration.GetSection("Networking:TrustedNetworks").Get<string[]>();
                if (trustedNetworks != null)
                {
                    foreach (var cidrRaw in trustedNetworks)
                    {
                        var parts = cidrRaw?.Trim().Split('/', StringSplitOptions.RemoveEmptyEntries);
                        if (parts is { Length: 2 } &&
                            IPAddress.TryParse(parts[0].Trim(), out var prefixIp) &&
                            int.TryParse(parts[1].Trim(), out var prefixLength))
                        {
                            var maxPrefix = prefixIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128;
                            if (prefixLength >= 0 && prefixLength <= maxPrefix)
                            {
                                options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefixIp, prefixLength));
                            }
                        }
                    }
                }
            });

            var allowedOrigins = (configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
                .Select(o => o?.Trim().TrimEnd('/'))
                .Where(o => !string.IsNullOrWhiteSpace(o))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            services.AddCors(options =>
            {
                options.AddPolicy("DefaultCorsPolicy", policy =>
                {
                    if (allowedOrigins.Length > 0)
                    {
                        policy.WithOrigins(allowedOrigins)
                              .AllowAnyMethod()
                              .AllowAnyHeader()
                              .AllowCredentials();
                    }
                    else if (environment.IsDevelopment())
                    {
                        policy.SetIsOriginAllowed(origin =>
                                Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                                (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)))
                              .AllowAnyMethod()
                              .AllowAnyHeader()
                              .AllowCredentials();
                    }
                    else
                    {
                        policy.WithOrigins(Array.Empty<string>());
                    }
                });
            });

            var jwtSettings = configuration.GetSection("Jwt");
            var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                ?? configuration["JWT_SECRET_KEY"];
            if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
            {
                throw new InvalidOperationException(
                    "Biến môi trường JWT_SECRET_KEY chưa được cấu hình hoặc ngắn hơn 32 ký tự. Vui lòng thiết lập JWT_SECRET_KEY trước khi khởi động.");
            }
            var key = Encoding.UTF8.GetBytes(jwtSecret);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (string.IsNullOrEmpty(context.Token) &&
                            context.Request.Cookies.TryGetValue("kho_jwt", out var cookieToken))
                        {
                            context.Token = cookieToken;
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var userIdRaw = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        if (!int.TryParse(userIdRaw, out var userId) || userId <= 0)
                        {
                            return;
                        }

                        var distributedCache = context.HttpContext.RequestServices.GetService<IDistributedCache>();
                        var memoryCache = context.HttpContext.RequestServices.GetService<IMemoryCache>();
                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();

                        var authState = await UserAuthCacheHelper.GetOrCreateUserAuthStateAsync(
                            distributedCache,
                            memoryCache,
                            db,
                            userId,
                            context.HttpContext.RequestAborted);

                        if (authState == null || !authState.Exists || !authState.IsActive)
                        {
                            context.Fail("Tài khoản đã bị vô hiệu hóa hoặc không còn tồn tại.");
                            return;
                        }

                        var tokenRole = context.Principal?.FindFirstValue(ClaimTypes.Role);
                        if (string.IsNullOrWhiteSpace(tokenRole) ||
                            !string.Equals(tokenRole, authState.Role, StringComparison.OrdinalIgnoreCase))
                        {
                            context.Fail("Quyền truy cập của tài khoản không hợp lệ hoặc đã thay đổi. Vui lòng đăng nhập lại.");
                            return;
                        }

                        var tokenVersionRaw = context.Principal?.FindFirstValue("tv");
                        if (string.IsNullOrWhiteSpace(tokenVersionRaw) ||
                            !int.TryParse(tokenVersionRaw, out var tokenVersion) ||
                            tokenVersion != authState.TokenVersion)
                        {
                            context.Fail("Phiên đăng nhập không hợp lệ hoặc đã bị thu hồi. Vui lòng đăng nhập lại.");
                            return;
                        }
                    }
                };
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings["Issuer"],
                    ValidAudience = jwtSettings["Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, cancellationToken) =>
                {
                    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
                    var policyName = context.HttpContext.GetEndpoint()?.Metadata
                        .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;

                    var rejectMessage = policyName?.ToLowerInvariant() switch
                    {
                        "login" => "Bạn đã thử đăng nhập quá nhiều lần. Vui lòng thử lại sau 1 phút.",
                        "ai_quota" => "Bạn đã vượt quá giới hạn lượt sử dụng AI trong phút. Vui lòng thử lại sau ít phút.",
                        "upload_quota" => "Bạn đã vượt quá giới hạn tải ảnh lên (15 ảnh/phút). Vui lòng thử lại sau.",
                        "messenger_webhook" => "Quá nhiều yêu cầu webhook Messenger từ địa chỉ IP này. Vui lòng thử lại sau.",
                        "refresh_quota" => "Bạn đã làm mới phiên quá nhiều lần. Vui lòng thử lại sau 1 phút.",
                        _ => "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau ít phút."
                    };

                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        message = rejectMessage
                    }, cancellationToken);
                };

                options.AddPolicy("login", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 5,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));

                options.AddPolicy("upload_quota", httpContext =>
                {
                    var uploadPermitLimit = Math.Clamp(
                        configuration.GetValue<int?>("RateLimiting:UploadRequestsPerMinute") ?? 15,
                        1,
                        500);

                    var userKey = httpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? httpContext.User?.Identity?.Name
                        ?? httpContext.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"upload:{userKey}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = uploadPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        });
                });

                options.AddPolicy("ai_quota", httpContext =>
                {
                    var aiPermitLimit = Math.Clamp(
                        configuration.GetValue<int?>("RateLimiting:AiRequestsPerMinute") ?? 25,
                        1,
                        1000);

                    var userKey = httpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? httpContext.User?.Identity?.Name
                        ?? httpContext.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"ai:{userKey}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = aiPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        });
                });

                options.AddPolicy("messenger_webhook", httpContext =>
                {
                    var webhookPermitLimit = Math.Clamp(
                        configuration.GetValue<int?>("RateLimiting:MessengerWebhookRequestsPerMinute") ?? 120,
                        10,
                        2000);

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"messenger_webhook:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = webhookPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        });
                });

                options.AddPolicy("refresh_quota", httpContext =>
                {
                    var refreshPermitLimit = Math.Clamp(
                        configuration.GetValue<int?>("RateLimiting:RefreshRequestsPerMinute") ?? 30,
                        5,
                        500);

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"refresh:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = refreshPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        });
                });
            });

            return services;
        }
    }
}
