using KhoBackend.DTOs.Orders;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Tests
{
    public class OrderServiceTests
    {
        private static async Task<(Customer customer, Product product)> SeedDataAsync(SqlServerTestDb db, int initialStock)
        {
            var category = new Category { Name = "Công nghệ", Description = "Test" };
            var customer = new Customer { Name = "Khách Test", Phone = "0901234567", Address = "123 Lê Lợi" };
            db.Context.Categories.Add(category);
            db.Context.Customers.Add(customer);
            await db.Context.SaveChangesAsync();

            var product = new Product
            {
                Sku = "ORD-SKU-01",
                Name = "Sản phẩm đơn hàng",
                CategoryId = category.Id,
                Price = 200000,
                CostPrice = 140000,
                StockQuantity = initialStock,
                MinStockLevel = 2
            };
            db.Context.Products.Add(product);
            await db.Context.SaveChangesAsync();

            return (customer, product);
        }

        [Fact]
        public async Task CreateOrderAsync_ValidOrder_DecrementsStockAndLogsTransactionAndAudit()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 10);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                var result = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "COMPLETED",
                    PaidAmount = 600000,
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 3, Price = 200000 }
                    }
                }, actorEmail: "sales@kho.vn", actorName: "Nhân viên Bán hàng");

                Assert.True(result.Success);
                Assert.NotNull(result.Data);
                Assert.Equal(600000, result.Data!.TotalAmount);

                db.Context.ChangeTracker.Clear();
                var updatedProduct = await db.Context.Products.FindAsync(product.Id);
                Assert.Equal(7, updatedProduct!.StockQuantity);

                var outTx = await db.Context.InventoryTransactions.FirstOrDefaultAsync(t => t.ProductId == product.Id && t.Type == "OUT");
                Assert.NotNull(outTx);
                Assert.Equal(3, outTx!.Quantity);

                var audit = await db.Context.AuditLogs.FirstOrDefaultAsync(a => a.EntityType == "Order");
                Assert.NotNull(audit);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task CreateOrderAsync_ExceedingStock_FailsRollsBackAndKeepsStockUnchanged()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 2);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                var result = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "COMPLETED",
                    PaidAmount = 1000000,
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 5, Price = 200000 }
                    }
                }, actorEmail: "sales@kho.vn", actorName: "Nhân viên Bán hàng");

                Assert.False(result.Success);
                Assert.Equal(400, result.StatusCode);

                db.Context.ChangeTracker.Clear();
                var unchangedProduct = await db.Context.Products.FindAsync(product.Id);
                Assert.Equal(2, unchangedProduct!.StockQuantity);
                Assert.Empty(db.Context.Orders);
                Assert.Empty(db.Context.InventoryTransactions);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task UpdateOrderPaymentAsync_CancelCompletedOrder_RestoresStock()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 10);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                var createResult = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "COMPLETED",
                    PaidAmount = 800000,
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 4, Price = 200000 }
                    }
                }, actorEmail: "sales@kho.vn", actorName: "Nhân viên Bán hàng");

                Assert.True(createResult.Success);
                var orderId = createResult.Data!.Id;

                var cancelResult = await service.UpdateOrderPaymentAsync(
                    orderId,
                    new UpdateOrderPaymentDto { Status = "CANCELLED", PaidAmount = 0 },
                    actorEmail: "admin@kho.vn",
                    actorName: "Quản trị viên");

                Assert.True(cancelResult.Success);
                Assert.Equal("CANCELLED", cancelResult.Data!.Status);

                db.Context.ChangeTracker.Clear();
                var restoredProduct = await db.Context.Products.FindAsync(product.Id);
                Assert.Equal(10, restoredProduct!.StockQuantity);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task CreateOrderAsync_TamperedClientPriceAndTotal_RecalculatesUsingSqlServerProductPrice()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 10);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                var result = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "COMPLETED",
                    TotalAmount = 1m,
                    PaidAmount = 600000m,
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 3, Price = 1m }
                    }
                }, actorEmail: "sales@kho.vn", actorName: "Nhân viên Bán hàng");

                Assert.True(result.Success);
                Assert.Equal(600000m, result.Data!.TotalAmount);
                Assert.Equal(200000m, result.Data.OrderItems.Single().Price);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task CreateOrderAsync_NegativeQuantity_Returns400AndRollsBack()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 10);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                var result = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "COMPLETED",
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = -2, Price = 200000m }
                    }
                }, actorEmail: "sales@kho.vn", actorName: "Nhân viên Bán hàng");

                Assert.False(result.Success);
                Assert.Equal(400, result.StatusCode);
                Assert.Empty(db.Context.Orders);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
