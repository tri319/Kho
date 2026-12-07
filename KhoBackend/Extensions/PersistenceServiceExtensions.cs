using KhoBackend.Data;
using KhoBackend.Services.Implementations.Storage;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Extensions
{
    public static class PersistenceServiceExtensions
    {
        public static IServiceCollection AddKhoPersistence(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddMemoryCache();

            var redisConn = configuration.GetConnectionString("Redis");
            if (!string.IsNullOrWhiteSpace(redisConn))
            {
                services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConn;
                    options.InstanceName = "KhoXR:";
                });
            }
            else
            {
                services.AddDistributedMemoryCache();
            }

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

            var storageProvider = (configuration["Storage:Provider"] ?? "Local").Trim();
            if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
            {
                services.AddScoped<IFileStorageProvider, S3CompatibleStorageProvider>();
            }
            else
            {
                services.AddScoped<IFileStorageProvider, LocalFileStorageProvider>();
            }

            return services;
        }
    }
}
