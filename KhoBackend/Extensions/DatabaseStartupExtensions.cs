using KhoBackend.Data;
using KhoBackend.Helpers;
using Microsoft.AspNetCore.DataProtection;

namespace KhoBackend.Extensions
{
    public static class DatabaseStartupExtensions
    {
        public static async Task<bool> InitializeKhoDatabaseAsync(this WebApplication app, string[] args)
        {
            using var scope = app.Services.CreateScope();
            var services = scope.ServiceProvider;
            var logger = services.GetRequiredService<ILogger<Program>>();

            try
            {
                var context = services.GetRequiredService<AppDbContext>();
                var dpProvider = services.GetService<IDataProtectionProvider>();
                var connStr = app.Configuration.GetConnectionString("DefaultConnection");
                bool forceSeed = args.Contains("--reseed") || args.Contains("--seed");

                await MigrationLockHelper.ExecuteWithMigrationLockAsync(
                    connStr,
                    logger,
                    () => DbInitializer.InitializeAsync(context, app.Environment, app.Configuration, forceSeed, dpProvider));

                if (args.Contains("--seed-only"))
                {
                    Console.WriteLine("Database re-seeded successfully!");
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                logger.LogCritical(ex, "Database migration/initialization failed critically. Application cannot start safely.");
                throw;
            }
        }
    }
}
