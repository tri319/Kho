using KhoBackend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class DbInitializerTests
    {
        private sealed class TestHostEnvironment : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = Environments.Development;
            public string ApplicationName { get; set; } = "KhoBackend.Tests";
            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        [Fact]
        public async Task InitializeAsync_OnFreshSqlServerDb_SeedsJsonWithoutIdentityErrors()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "bootstrap@kho.test");
                Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "Bootstrap@2026!");
                await DbInitializer.InitializeAsync(
                    db.Context,
                    new TestHostEnvironment(),
                    SqlServerTestDb.CreateTestConfiguration());

                Assert.True(await db.Context.Users.AnyAsync(u => u.Email == "bootstrap@kho.test" && u.Role == "Admin"));
                Assert.Equal(12, await db.Context.Categories.CountAsync());
                Assert.Equal(16, await db.Context.Suppliers.CountAsync());
                Assert.Equal(35, await db.Context.Customers.CountAsync());
                Assert.Equal(125, await db.Context.Products.CountAsync());
                Assert.Equal(72, await db.Context.Orders.CountAsync());
                Assert.True(await db.Context.InventoryVouchers.AnyAsync());

                // Running a second time must be idempotent
                await DbInitializer.InitializeAsync(
                    db.Context,
                    new TestHostEnvironment(),
                    SqlServerTestDb.CreateTestConfiguration());
                Assert.Equal(125, await db.Context.Products.CountAsync());
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
