using KhoBackend.Helpers;
using KhoBackend.Services.Implementations;
using KhoBackend.Services.Implementations.Copilot;
using KhoBackend.Services.Implementations.Email;
using KhoBackend.Services.Implementations.Social;
using KhoBackend.Services.Interfaces;
using Microsoft.OpenApi.Models;

namespace KhoBackend.Extensions
{
    public static class ApplicationServicesExtensions
    {
        public static IServiceCollection AddKhoApplicationServices(this IServiceCollection services)
        {
            services.AddHttpClient();
            services.AddHttpClient("FacebookGraph", client => client.Timeout = TimeSpan.FromSeconds(25));
            services.AddHttpClient("S3Storage", client => client.Timeout = TimeSpan.FromSeconds(30));
            services.AddSingleton<AiTokenBudgetTracker>();

            services.AddScoped<IAuditLogService, AuditLogService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<ICategoryService, CategoryService>();
            services.AddScoped<IProductService, ProductService>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<ISupplierService, SupplierService>();
            services.AddScoped<IInventoryService, InventoryService>();
            services.AddScoped<IOrderService, OrderService>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<ILlmGatewayService, LlmGatewayService>();
            services.AddScoped<IAiChatService, AiChatService>();
            services.AddScoped<IAiCopilotService, AiCopilotService>();
            services.AddScoped<IEmailSenderService, SmtpEmailSenderService>();
            services.AddScoped<IAiEmailReportService, AiEmailReportService>();
            services.AddScoped<IFacebookGraphClient, FacebookGraphClient>();
            services.AddSingleton<IFacebookPageTokenProtector, FacebookPageTokenProtectorService>();
            services.AddScoped<IAiFacebookPostService, AiFacebookPostService>();
            services.AddScoped<IMessengerSalesService, AiMessengerSalesService>();
            services.AddSingleton<MessengerWebhookSignal>();
            services.AddScoped<IMessengerWebhookQueue, SqlMessengerWebhookQueue>();
            services.AddScoped<IFileUploadService, FileUploadService>();

            services.AddHostedService<ExpiredOrderHoldReleaseWorker>();
            services.AddHostedService<IdempotencyCleanupWorker>();
            services.AddHostedService<ScheduledEmailReportWorker>();
            services.AddHostedService<MessengerWebhookWorker>();

            services.AddControllers()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
                });

            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(c =>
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
                c.AddSecurityRequirement(new OpenApiSecurityRequirement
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

            return services;
        }
    }
}
