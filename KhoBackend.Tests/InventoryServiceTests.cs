using KhoBackend.DTOs.Inventory;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;

namespace KhoBackend.Tests
{
    public class InventoryServiceTests
    {
        private static async Task<Product> SeedProductAsync(SqlServerTestDb db, int initialStock)
        {
            var category = new Category { Name = "Điện tử", Description = "Test" };
            db.Context.Categories.Add(category);
            await db.Context.SaveChangesAsync();

            var product = new Product
            {
                Sku = "SKU-INV-01",
                Name = "Sản phẩm kho test",
                CategoryId = category.Id,
                Price = 150000,
                CostPrice = 100000,
                StockQuantity = initialStock,
                MinStockLevel = 2
            };
            db.Context.Products.Add(product);
            await db.Context.SaveChangesAsync();
            return product;
        }

        [Fact]
        public async Task CreateVoucherAsync_InVoucher_IncreasesProductStock()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var product = await SeedProductAsync(db, initialStock: 10);
                var service = new InventoryService(db.Context);

                var result = await service.CreateVoucherAsync(new CreateVoucherRequestDto
                {
                    Type = "IN",
                    Note = "Nhập hàng bổ sung",
                    Items = new List<VoucherItemRequestDto>
                    {
                        new() { ProductId = product.Id, Quantity = 5, UnitPrice = 100000 }
                    }
                }, actorName: "Thủ kho Test");

                Assert.True(result.Success);
                Assert.NotNull(result.Data);
                Assert.Equal(5, result.Data!.TotalQuantity);

                db.Context.ChangeTracker.Clear();
                var updated = await db.Context.Products.FindAsync(product.Id);
                Assert.Equal(15, updated!.StockQuantity);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task CreateVoucherAsync_OutVoucherExceedingStock_FailsAndRollsBack()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var product = await SeedProductAsync(db, initialStock: 5);
                var service = new InventoryService(db.Context);

                var result = await service.CreateVoucherAsync(new CreateVoucherRequestDto
                {
                    Type = "OUT",
                    Note = "Xuất vượt tồn",
                    Items = new List<VoucherItemRequestDto>
                    {
                        new() { ProductId = product.Id, Quantity = 12, UnitPrice = 150000 }
                    }
                }, actorName: "Thủ kho Test");

                Assert.False(result.Success);
                Assert.Equal(400, result.StatusCode);

                db.Context.ChangeTracker.Clear();
                var unchanged = await db.Context.Products.FindAsync(product.Id);
                Assert.Equal(5, unchanged!.StockQuantity);
                Assert.Empty(db.Context.InventoryVouchers);
                Assert.Empty(db.Context.InventoryTransactions);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task CreateVoucherAsync_NegativeUnitPrice_Returns400()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var product = await SeedProductAsync(db, initialStock: 10);
                var service = new InventoryService(db.Context);

                var result = await service.CreateVoucherAsync(new CreateVoucherRequestDto
                {
                    Type = "IN",
                    Items = new List<VoucherItemRequestDto>
                    {
                        new() { ProductId = product.Id, Quantity = 2, UnitPrice = -5000m }
                    }
                }, actorName: "Thủ kho Test");

                Assert.False(result.Success);
                Assert.Equal(400, result.StatusCode);
                Assert.Empty(db.Context.InventoryVouchers);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
