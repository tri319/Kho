using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(
            AppDbContext context,
            IHostEnvironment environment,
            IConfiguration configuration,
            bool forceRecreate = false,
            IDataProtectionProvider? dataProtectionProvider = null)
        {
            await context.Database.MigrateAsync();

            if (forceRecreate)
            {
                await ResetDemoTablesAsync(context);
            }

            var seedUsers = await SeedDataLoader.LoadAsync<List<SeedUserItem>>("users.json") ?? new();
            await EnsureBootstrapAdminAsync(context);

            bool shouldSeedDemo = forceRecreate
                || environment.IsDevelopment()
                || configuration.GetValue<bool>("SeedDemoData");

            if (!shouldSeedDemo)
            {
                return;
            }

            if (seedUsers.Count > 0)
            {
                await SeedUsersAsync(context, seedUsers);
            }
            var categoryMap = await SeedCategoriesAsync(context);
            await SeedSuppliersAsync(context);
            await SeedCustomersAsync(context);
            await SeedProductsAsync(context, categoryMap);
            await DemoOperationsSeeder.SeedAsync(context);
            await SeedAiApiConfigAsync(context, configuration, dataProtectionProvider);
        }

        private static async Task ResetDemoTablesAsync(AppDbContext context)
        {
            context.MessengerMessageLogs.RemoveRange(context.MessengerMessageLogs);
            context.MessengerConversations.RemoveRange(context.MessengerConversations);
            context.FacebookPostLogs.RemoveRange(context.FacebookPostLogs);
            context.EmailReportLogs.RemoveRange(context.EmailReportLogs);
            context.AuditLogs.RemoveRange(context.AuditLogs);
            context.IdempotencyRecords.RemoveRange(context.IdempotencyRecords);
            context.OrderReturnItems.RemoveRange(context.OrderReturnItems);
            context.OrderReturns.RemoveRange(context.OrderReturns);
            context.OrderPayments.RemoveRange(context.OrderPayments);
            context.ProductBatches.RemoveRange(context.ProductBatches);
            context.InventoryTransactions.RemoveRange(context.InventoryTransactions);
            context.InventoryVouchers.RemoveRange(context.InventoryVouchers);
            context.OrderItems.RemoveRange(context.OrderItems);
            context.Orders.RemoveRange(context.Orders);
            context.Products.RemoveRange(context.Products);
            context.Customers.RemoveRange(context.Customers);
            context.Suppliers.RemoveRange(context.Suppliers);
            context.Categories.RemoveRange(context.Categories);
            await context.SaveChangesAsync();

            if (context.Database.IsRelational())
            {
                var tablesToReseed = new[]
                {
                    "MessengerMessageLogs", "MessengerConversations", "FacebookPostLogs",
                    "EmailReportLogs", "AuditLogs", "IdempotencyRecords",
                    "OrderReturnItems", "OrderReturns", "OrderPayments", "ProductBatches",
                    "InventoryTransactions", "InventoryVouchers", "OrderItems", "Orders",
                    "Products", "Customers", "Suppliers", "Categories"
                };

                foreach (var tbl in tablesToReseed)
                {
                    var sql = $@"
IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'dbo.{tbl}') AND last_value IS NOT NULL)
    DBCC CHECKIDENT (N'dbo.{tbl}', RESEED, 0);";
                    await context.Database.ExecuteSqlRawAsync(sql);
                }
            }
        }

        private static async Task EnsureBootstrapAdminAsync(AppDbContext context)
        {
            if (await context.Users.AnyAsync()) return;

            var adminEmail = Environment.GetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER")?.Trim().ToLowerInvariant();
            var adminPassword = Environment.GetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD");

            if (string.IsNullOrWhiteSpace(adminEmail) ||
                string.IsNullOrWhiteSpace(adminPassword) ||
                adminPassword.Length < 8)
            {
                Console.WriteLine("[DbInitializer] Bảng Users đang trống. Đặt KHO_BOOTSTRAP_ADMIN_USER và KHO_BOOTSTRAP_ADMIN_PASSWORD (>= 8 ký tự) để khởi tạo Admin đầu tiên.");
                return;
            }

            context.Users.Add(new User
            {
                Email = adminEmail,
                Name = "Quản trị viên hệ thống",
                Role = "Admin",
                PasswordHash = PasswordHelper.HashPassword(adminPassword),
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedUsersAsync(AppDbContext context, List<SeedUserItem> seedUsers)
        {
            var existingEmails = new HashSet<string>(
                await context.Users.AsNoTracking().Select(u => u.Email).ToListAsync(),
                StringComparer.OrdinalIgnoreCase);
            foreach (var item in seedUsers)
            {
                if (existingEmails.Contains(item.Email)) continue;
                context.Users.Add(new User
                {
                    Email = item.Email,
                    Name = item.Name,
                    Role = item.Role,
                    PasswordHash = string.IsNullOrEmpty(item.Password) ? null : PasswordHelper.HashPassword(item.Password),
                    CreatedAt = DateTime.UtcNow.AddDays(-item.CreatedDaysAgo)
                });
            }
            await context.SaveChangesAsync();
        }

        private static async Task<Dictionary<string, int>> SeedCategoriesAsync(AppDbContext context)
        {
            var items = await SeedDataLoader.LoadAsync<List<SeedCategoryItem>>("categories.json") ?? new();
            if (!await context.Categories.AnyAsync() && items.Count > 0)
            {
                context.Categories.AddRange(items.Select(c => new Category { Name = c.Name, Description = c.Description }));
                await context.SaveChangesAsync();
            }

            var cats = await context.Categories.ToListAsync();
            return items
                .Select(i => new { i.Key, Match = cats.FirstOrDefault(c => c.Name == i.Name) })
                .Where(x => x.Match != null)
                .ToDictionary(x => x.Key, x => x.Match!.Id);
        }

        private static async Task SeedSuppliersAsync(AppDbContext context)
        {
            if (await context.Suppliers.AnyAsync()) return;
            var items = await SeedDataLoader.LoadAsync<List<SeedPartnerItem>>("suppliers.json") ?? new();
            context.Suppliers.AddRange(items.Select(s => new Supplier
            {
                Name = s.Name, Phone = s.Phone, Email = s.Email, Address = s.Address
            }));
            await context.SaveChangesAsync();
        }

        private static async Task SeedCustomersAsync(AppDbContext context)
        {
            if (await context.Customers.AnyAsync()) return;
            var items = await SeedDataLoader.LoadAsync<List<SeedPartnerItem>>("customers.json") ?? new();
            context.Customers.AddRange(items.Select(c => new Customer
            {
                Name = c.Name, Phone = c.Phone, Email = c.Email, Address = c.Address
            }));
            await context.SaveChangesAsync();
        }

        private static async Task SeedProductsAsync(AppDbContext context, Dictionary<string, int> categoryMap)
        {
            if (await context.Products.AnyAsync()) return;
            var fallbackCatId = await context.Categories.Select(c => c.Id).FirstOrDefaultAsync();
            if (fallbackCatId == 0) return;

            var items = await SeedDataLoader.LoadAsync<List<SeedProductItem>>("products.json") ?? new();
            var now = DateTime.UtcNow;
            context.Products.AddRange(items.Select(p => new Product
            {
                Sku = p.Sku,
                Name = p.Name,
                CategoryId = categoryMap.GetValueOrDefault(p.CategoryKey, fallbackCatId),
                Price = p.Price,
                CostPrice = p.CostPrice,
                MinStockLevel = p.MinStockLevel,
                ImageUrl = p.ImageUrl,
                ManufacturingDate = p.ManufacturingOffsetDays.HasValue ? now.AddDays(p.ManufacturingOffsetDays.Value) : null,
                ExpiryDate = p.ExpiryOffsetDays.HasValue ? now.AddDays(p.ExpiryOffsetDays.Value) : null,
                CreatedAt = now.AddDays(p.CreatedOffsetDays)
            }));
            await context.SaveChangesAsync();
        }

        private static async Task SeedAiApiConfigAsync(
            AppDbContext context,
            IConfiguration configuration,
            IDataProtectionProvider? dataProtectionProvider)
        {
            var envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            if (await context.AiApiConfigs.AnyAsync() || string.IsNullOrWhiteSpace(envKey)) return;

            var defaultModel = configuration["Gemini:DefaultModel"];
            if (string.IsNullOrWhiteSpace(defaultModel))
            {
                defaultModel = "gemini-2.5-flash";
            }

            context.AiApiConfigs.Add(new AiApiConfig
            {
                ProviderName = "Gemini",
                ApiKey = AiApiKeyProtector.Protect(dataProtectionProvider, envKey),
                ModelName = defaultModel.Trim(),
                IsEnabled = true,
                SystemPrompt = "Bạn là Trợ lý AI KhoXR chuyên nghiệp. Hãy trả lời ngắn gọn, chính xác bằng tiếng Việt dựa trên dữ liệu thực tế của kho hàng, đơn hàng, công nợ, khách hàng và nhà cung cấp được cung cấp.",
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = "System Seed"
            });
            await context.SaveChangesAsync();
        }
    }
}
