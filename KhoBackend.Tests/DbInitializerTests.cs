using KhoBackend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace KhoBackend.Tests
{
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
            var db = new SqlServerTestDb();
            await db.InitializeAsync();
            try
            {
                await DbInitializer.InitializeAsync(
                    db.Context,
                    new TestHostEnvironment(),
                    SqlServerTestDb.CreateTestConfiguration());

                Assert.True(await db.Context.Users.CountAsync() >= 7);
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
