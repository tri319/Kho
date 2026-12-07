using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using KhoBackend.Data;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations;
using KhoBackend.Services.Implementations.Copilot;
using KhoBackend.Services.Implementations.Storage;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace KhoBackend
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Configure rolling daily file logs + persistent DataProtection key ring via final DI IConfiguration
            builder.Services.AddSingleton<ILoggerProvider>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var env = sp.GetRequiredService<IHostEnvironment>();
                var logDir = config["Logging:RollingFile:Directory"]
                    ?? Path.Combine(env.ContentRootPath, "logs");
                var retentionDays = config.GetValue<int?>("Logging:RollingFile:RetentionDays") ?? 14;
                return new RollingFileLoggerProvider(logDir, retentionDays);
            });

            builder.Services.AddDataProtection()
                .SetApplicationName("KhoXR");
            builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var env = sp.GetRequiredService<IHostEnvironment>();
                var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
                var keysDir = config["DataProtection:KeysDirectory"]
                    ?? Path.Combine(env.ContentRootPath, "keys");
                Directory.CreateDirectory(keysDir);
                return new ConfigureOptions<KeyManagementOptions>(opts =>
                {
                    opts.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(keysDir), loggerFactory);
                });
            });

            builder.Services.AddMemoryCache();
            var redisConn = builder.Configuration.GetConnectionString("Redis");
            if (!string.IsNullOrWhiteSpace(redisConn))
            {
                builder.Services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConn;
                    options.InstanceName = "KhoXR:";
                });
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
            }

            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;

                var trustedProxies = builder.Configuration.GetSection("Networking:TrustedProxies").Get<string[]>();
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

                var trustedNetworks = builder.Configuration.GetSection("Networking:TrustedNetworks").Get<string[]>();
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

            // Add services to the container.
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            // Configure CORS
            var allowedOrigins = (builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
                .Select(o => o?.Trim().TrimEnd('/'))
                .Where(o => !string.IsNullOrWhiteSpace(o))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            builder.Services.AddCors(options =>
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
                    else if (builder.Environment.IsDevelopment())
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

            // Configure JWT Authentication
            var jwtSettings = builder.Configuration.GetSection("Jwt");
            var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                ?? builder.Configuration["JWT_SECRET_KEY"];
            if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
            {
                throw new InvalidOperationException(
                    "Biến môi trường JWT_SECRET_KEY chưa được cấu hình hoặc ngắn hơn 32 ký tự. Vui lòng thiết lập JWT_SECRET_KEY trước khi khởi động.");
            }
            var key = Encoding.UTF8.GetBytes(jwtSecret);

            builder.Services.AddAuthentication(options =>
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
                        if (!string.IsNullOrWhiteSpace(tokenRole) &&
                            !string.Equals(tokenRole, authState.Role, StringComparison.OrdinalIgnoreCase))
                        {
                            context.Fail("Quyền truy cập của tài khoản đã thay đổi. Vui lòng đăng nhập lại.");
                            return;
                        }

                        var tokenVersionRaw = context.Principal?.FindFirstValue("tv");
                        if (!string.IsNullOrWhiteSpace(tokenVersionRaw))
                        {
                            if (!int.TryParse(tokenVersionRaw, out var tokenVersion) || tokenVersion != authState.TokenVersion)
                            {
                                context.Fail("Phiên đăng nhập đã bị thu hồi. Vui lòng đăng nhập lại.");
                                return;
                            }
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
                    IssuerSigningKey = new SymmetricSecurityKey(key)
                };
            });

            builder.Services.AddRateLimiter(options =>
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
                        "ai_quota" => "Bạn đã vượt quá giới hạn lượt sử dụng AI trong phút. Vui lòng thử lại sau ít phút.",
                        "upload_quota" => "Bạn đã vượt quá giới hạn tải ảnh lên (15 ảnh/phút). Vui lòng thử lại sau.",
                        _ => "Bạn đã thử đăng nhập quá nhiều lần. Vui lòng thử lại sau 1 phút."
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
                        builder.Configuration.GetValue<int?>("RateLimiting:UploadRequestsPerMinute") ?? 15,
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
                        builder.Configuration.GetValue<int?>("RateLimiting:AiRequestsPerMinute") ?? 25,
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
            });

            builder.Services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();
                options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
                {
                    "application/json",
                    "text/javascript",
                    "application/javascript",
                    "text/css",
                    "text/html",
                    "image/svg+xml"
                });
            });
            builder.Services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
            builder.Services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
            builder.Services.AddHttpClient();
            builder.Services.AddScoped<IAuditLogService, AuditLogService>();
            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();
            builder.Services.AddScoped<IProductService, ProductService>();
            builder.Services.AddScoped<ICustomerService, CustomerService>();
            builder.Services.AddScoped<ISupplierService, SupplierService>();
            builder.Services.AddScoped<IInventoryService, InventoryService>();
            builder.Services.AddScoped<IOrderService, OrderService>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddScoped<IReportService, ReportService>();
            builder.Services.AddScoped<IAiChatService, AiChatService>();
            builder.Services.AddScoped<ILlmGatewayService, LlmGatewayService>();
            builder.Services.AddScoped<IAiCopilotService, AiCopilotService>();
            var storageProvider = (builder.Configuration["Storage:Provider"] ?? "Local").Trim();
            if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
            {
                builder.Services.AddScoped<IFileStorageProvider, S3CompatibleStorageProvider>();
            }
            else
            {
                builder.Services.AddScoped<IFileStorageProvider, LocalFileStorageProvider>();
            }
            builder.Services.AddScoped<IFileUploadService, FileUploadService>();
            builder.Services.AddHostedService<ExpiredOrderHoldReleaseWorker>();

            builder.Services.AddControllers()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
                });
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "Kho API", Version = "v1" });
                c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token.",
                    Name = "Authorization",
                    In = ParameterLocation.Header,
                    Type = SecuritySchemeType.ApiKey,
                    Scheme = "Bearer"
                });
                c.AddSecurityRequirement(new OpenApiSecurityRequirement()
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference
                            {
                                Type = ReferenceType.SecurityScheme,
                                Id = "Bearer"
                            },
                            Scheme = "oauth2",
                            Name = "Bearer",
                            In = ParameterLocation.Header,
                        },
                        new List<string>()
                    }
                });
            });

            var app = builder.Build();

            // Seed initial data (default admin)
            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;
                try
                {
                    var context = services.GetRequiredService<AppDbContext>();
                    var logger = services.GetRequiredService<ILogger<Program>>();
                    var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
                    bool forceSeed = args.Contains("--reseed") || args.Contains("--seed");

                    await MigrationLockHelper.ExecuteWithMigrationLockAsync(
                        connStr,
                        logger,
                        () => DbInitializer.InitializeAsync(context, app.Environment, builder.Configuration, forceSeed));

                    if (args.Contains("--seed-only"))
                    {
                        Console.WriteLine("Database re-seeded successfully!");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    var logger = services.GetRequiredService<ILogger<Program>>();
                    logger.LogCritical(ex, "Database migration/initialization failed critically. Application cannot start safely.");
                    throw;
                }
            }

            // Configure the HTTP request pipeline.
            app.UseForwardedHeaders();

            // Attach X-Correlation-ID to every request/response and rolling log context
            var safeCorrIdRegex = new Regex("^[a-zA-Z0-9_\\-\\.]{1,64}$", RegexOptions.Compiled);
            app.Use(async (context, next) =>
            {
                var incomingId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
                var corrId = (!string.IsNullOrWhiteSpace(incomingId) && safeCorrIdRegex.IsMatch(incomingId))
                    ? incomingId
                    : Guid.NewGuid().ToString("N");

                CorrelationContext.CorrelationId = corrId;
                context.TraceIdentifier = corrId;
                context.Response.Headers["X-Correlation-ID"] = corrId;
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers["X-Correlation-ID"] = corrId;
                    return Task.CompletedTask;
                });

                using var activity = KhoTelemetry.TracingSource.StartActivity($"{context.Request.Method} {context.Request.Path}", ActivityKind.Server);
                activity?.SetTag("correlation.id", corrId);
                var sw = Stopwatch.StartNew();

                try
                {
                    await next();
                }
                finally
                {
                    sw.Stop();
                    KhoTelemetry.RecordHttpDurationMs(sw.Elapsed.TotalMilliseconds, context.Request.Method, context.Response.StatusCode);
                    CorrelationContext.CorrelationId = null;
                }
            });

            app.UseExceptionHandler(errorApp =>
            {
                errorApp.Run(async context =>
                {
                    var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
                    var exception = exceptionFeature?.Error;
                    var corrId = CorrelationContext.CorrelationId ?? context.TraceIdentifier;
                    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

                    context.Response.ContentType = "application/json; charset=utf-8";
                    context.Response.Headers["X-Correlation-ID"] = corrId;

                    if (exception is AppException appEx)
                    {
                        logger.LogWarning(appEx, "Handled AppException ({StatusCode}) on {Method} {Path}", appEx.StatusCode, context.Request.Method, context.Request.Path);
                        context.Response.StatusCode = appEx.StatusCode;
                        await context.Response.WriteAsJsonAsync(new
                        {
                            message = appEx.PublicMessage,
                            correlationId = corrId
                        });
                        return;
                    }

                    if (exception != null)
                    {
                        logger.LogError(exception, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
                    }

                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        message = "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.",
                        correlationId = corrId
                    });
                });
            });

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseCors("DefaultCorsPolicy");
            app.UseResponseCompression();

            // Chỉ chuyển hướng HTTPS nếu không phải Development (giúp client mobile/emulator kết nối qua HTTP suôn sẻ)
            if (!app.Environment.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }

            // Serve Web Admin Dashboard from wwwroot with smart ETag/revalidation headers
            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = ctx =>
                {
                    var reqPath = ctx.Context.Request.Path.Value ?? string.Empty;
                    var ext = Path.GetExtension(ctx.File.Name).ToLowerInvariant();
                    var headers = ctx.Context.Response.Headers;

                    if (reqPath.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) ||
                        reqPath.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
                        reqPath.Equals("/favicon.png", StringComparison.OrdinalIgnoreCase) ||
                        reqPath.Equals("/js/chart.min.js", StringComparison.OrdinalIgnoreCase))
                    {
                        headers["Cache-Control"] = "public, max-age=604800";
                    }
                    else if (ext is ".html" or ".js" or ".css")
                    {
                        headers["Cache-Control"] = "no-cache, must-revalidate";
                    }
                }
            });

            app.UseRouting();
            app.UseAuthentication();
            app.UseRateLimiter();
            app.UseAuthorization();

            // Lightweight Health Check Endpoints (anonymous, exempt from rate limiting)
            app.MapGet("/health", () => Results.Ok(new
            {
                status = "Healthy",
                service = "KhoBackend",
                timestampUtc = DateTime.UtcNow
            }))
            .AllowAnonymous()
            .DisableRateLimiting();

            app.MapGet("/health/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
            {
                try
                {
                    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
                    if (!canConnect)
                    {
                        return Results.Json(new
                        {
                            status = "Unready",
                            database = "Disconnected",
                            timestampUtc = DateTime.UtcNow
                        }, statusCode: StatusCodes.Status503ServiceUnavailable);
                    }

                    var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
                    if (pendingMigrations.Count > 0)
                    {
                        return Results.Json(new
                        {
                            status = "Unready",
                            database = "PendingMigrations",
                            pendingMigrationsCount = pendingMigrations.Count,
                            timestampUtc = DateTime.UtcNow
                        }, statusCode: StatusCodes.Status503ServiceUnavailable);
                    }

                    _ = await db.Users
                        .AsNoTracking()
                        .Select(u => new { u.Id, u.IsActive, u.TokenVersion })
                        .Take(1)
                        .ToListAsync(cancellationToken);

                    return Results.Ok(new
                    {
                        status = "Ready",
                        database = "Connected",
                        timestampUtc = DateTime.UtcNow
                    });
                }
                catch
                {
                    return Results.Json(new
                    {
                        status = "Unready",
                        database = "SchemaOrConnectionError",
                        timestampUtc = DateTime.UtcNow
                    }, statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            })
            .AllowAnonymous()
            .DisableRateLimiting();

            app.MapGet("/metrics", (HttpContext httpContext, IConfiguration config) =>
            {
                var configuredScrapeKey = (config["Metrics:ScrapeApiKey"] ?? string.Empty).Trim();
                bool keyAuthorized = false;

                if (!string.IsNullOrEmpty(configuredScrapeKey))
                {
                    var headerKey = httpContext.Request.Headers["X-Metrics-Key"].FirstOrDefault();
                    if (string.IsNullOrWhiteSpace(headerKey))
                    {
                        var authHeader = httpContext.Request.Headers.Authorization.FirstOrDefault();
                        if (!string.IsNullOrWhiteSpace(authHeader) &&
                            authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                        {
                            headerKey = authHeader["Bearer ".Length..].Trim();
                        }
                    }

                    if (!string.IsNullOrEmpty(headerKey))
                    {
                        var expectedBytes = Encoding.UTF8.GetBytes(configuredScrapeKey);
                        var providedBytes = Encoding.UTF8.GetBytes(headerKey);
                        keyAuthorized = expectedBytes.Length == providedBytes.Length &&
                            CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
                    }
                }

                if (!keyAuthorized)
                {
                    if (httpContext.User?.Identity?.IsAuthenticated != true)
                    {
                        return Results.StatusCode(StatusCodes.Status401Unauthorized);
                    }

                    if (!httpContext.User.IsInRole("Admin"))
                    {
                        return Results.StatusCode(StatusCodes.Status403Forbidden);
                    }
                }

                return Results.Text(
                    KhoTelemetry.RenderPrometheusMetrics(),
                    "text/plain; version=0.0.4; charset=utf-8");
            })
            .AllowAnonymous()
            .DisableRateLimiting();

            app.MapControllers();

            app.Run();
        }
    }
}
