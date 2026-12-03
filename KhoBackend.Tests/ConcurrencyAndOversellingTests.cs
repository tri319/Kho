using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;
using KhoBackend.DTOs.Orders;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Tests
{
    public class ConcurrencyAndOversellingTests
    {
        private static async Task<(Customer customer, Product product)> SeedSingleProductAsync(
            SqlServerTestDb db,
            int initialStock,
            string sku = "CONC-SKU-01")
        {
            var category = new Category { Name = "Danh mục Đồng thời", Description = "Test concurrency" };
            var customer = new Customer { Name = "Khách Đồng Thời", Phone = "0909888777", Address = "Quận 1, TP.HCM" };
            db.Context.Categories.Add(category);
            db.Context.Customers.Add(customer);
            await db.Context.SaveChangesAsync();

            var product = new Product
            {
                Sku = sku,
                Name = $"Sản phẩm Test {sku}",
                CategoryId = category.Id,
                Price = 100000m,
                CostPrice = 70000m,
                StockQuantity = initialStock,
                MinStockLevel = 2
            };
            db.Context.Products.Add(product);
            await db.Context.SaveChangesAsync();

            return (customer, product);
        }

        [Fact]
        public async Task ConcurrentOrders_ShouldNeverOversell_OrGoNegative()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedSingleProductAsync(db, initialStock: 5, sku: "OVERSELL-01");

                // Phần A: Bắn 12 luồng song song cùng đặt mua Quantity = 1 trên kho chỉ có 5
                var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var tasks = Enumerable.Range(0, 12).Select(idx => Task.Run(async () =>
                {
                    await startGate.Task;
                    await using var ctx = db.CreateNewContext();
                    var orderService = new OrderService(ctx, new AuditLogService(ctx));
                    return await orderService.CreateOrderAsync(new CreateOrderDto
                    {
                        CustomerId = customer.Id,
                        Status = idx % 3 == 0 ? "PENDING" : "COMPLETED",
                        PaidAmount = 100000m,
                        OrderItems = new List<CreateOrderItemDto>
                        {
                            new() { ProductId = product.Id, Quantity = 1, Price = 100000m }
                        }
                    }, actorEmail: $"staff{idx}@kho.vn", actorName: $"Nhân viên {idx}");
                })).ToArray();

                startGate.SetResult();
                var results = await Task.WhenAll(tasks);

                Assert.Equal(5, results.Count(r => r.Success));
                Assert.Equal(7, results.Count(r => !r.Success && r.StatusCode == 400));
                Assert.DoesNotContain(results, r => r.StatusCode >= 500);

                db.Context.ChangeTracker.Clear();
                var reloaded = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
                Assert.Equal(0, reloaded.StockQuantity);

                // Phần B: Gửi 1 đơn tách 2 dòng trùng ProductId với tổng 3 + 3 = 6 > 5 -> phải chặn
                var (_, splitTarget) = await SeedSingleProductAsync(db, initialStock: 5, sku: "SPLIT-LINE-02");
                await using (var splitCtx = db.CreateNewContext())
                {
                    var splitOrderService = new OrderService(splitCtx, new AuditLogService(splitCtx));
                    var splitResult = await splitOrderService.CreateOrderAsync(new CreateOrderDto
                    {
                        CustomerId = customer.Id,
                        Status = "COMPLETED",
                        PaidAmount = 600000m,
                        OrderItems = new List<CreateOrderItemDto>
                        {
                            new() { ProductId = splitTarget.Id, Quantity = 3, Price = 100000m },
                            new() { ProductId = splitTarget.Id, Quantity = 3, Price = 100000m }
                        }
                    }, actorEmail: "split@kho.vn", actorName: "Tester Split");

                    Assert.False(splitResult.Success);
                    Assert.Equal(400, splitResult.StatusCode);
                }

                db.Context.ChangeTracker.Clear();
                var untouchedSplit = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == splitTarget.Id);
                Assert.Equal(5, untouchedSplit.StockQuantity);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task ConcurrentImportAndExport_ShouldNeverLoseUpdates()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedSingleProductAsync(db, initialStock: 20, sku: "LOST-UPD-01");
                var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                var importTasks = Enumerable.Range(0, 5).Select(idx => Task.Run(async () =>
                {
                    await startGate.Task;
                    await using var ctx = db.CreateNewContext();
                    var invService = new InventoryService(ctx);
                    var res = await invService.CreateVoucherAsync(new CreateVoucherRequestDto
                    {
                        Type = "IN",
                        Note = $"Nhập đồng thời #{idx}",
                        Items = new List<VoucherItemRequestDto>
                        {
                            new() { ProductId = product.Id, Quantity = 10, UnitPrice = 70000m }
                        }
                    }, actorName: $"Thủ kho {idx}");
                    return (res.Success, res.StatusCode, res.ErrorMessage);
                }));

                var exportTasks = Enumerable.Range(0, 5).Select(idx => Task.Run(async () =>
                {
                    await startGate.Task;
                    await using var ctx = db.CreateNewContext();
                    var ordService = new OrderService(ctx, new AuditLogService(ctx));
                    var res = await ordService.CreateOrderAsync(new CreateOrderDto
                    {
                        CustomerId = customer.Id,
                        Status = "COMPLETED",
                        PaidAmount = 300000m,
                        OrderItems = new List<CreateOrderItemDto>
                        {
                            new() { ProductId = product.Id, Quantity = 3, Price = 100000m }
                        }
                    }, actorEmail: $"sale{idx}@kho.vn", actorName: $"Sale {idx}");
                    return (res.Success, res.StatusCode, res.ErrorMessage);
                }));

                var allTasks = importTasks.Concat(exportTasks).ToArray();
                startGate.SetResult();
                var results = await Task.WhenAll(allTasks);

                Assert.All(results, r => Assert.True(r.Success, r.ErrorMessage));

                db.Context.ChangeTracker.Clear();
                var reloaded = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
                // 20 + (5 * 10) - (5 * 3) = 55
                Assert.Equal(55, reloaded.StockQuantity);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task CrossOrderMultiItem_OppositeOrder_ShouldNotDeadlock()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var category = new Category { Name = "Chống Deadlock", Description = "Test AB-BA" };
                var customer = new Customer { Name = "Khách AB-BA", Phone = "0911222333", Address = "HN" };
                db.Context.Categories.Add(category);
                db.Context.Customers.Add(customer);
                await db.Context.SaveChangesAsync();

                var prodA = new Product
                {
                    Sku = "DEADLOCK-A",
                    Name = "Sản phẩm A",
                    CategoryId = category.Id,
                    Price = 50000m,
                    CostPrice = 35000m,
                    StockQuantity = 50,
                    MinStockLevel = 5
                };
                var prodB = new Product
                {
                    Sku = "DEADLOCK-B",
                    Name = "Sản phẩm B",
                    CategoryId = category.Id,
                    Price = 80000m,
                    CostPrice = 55000m,
                    StockQuantity = 50,
                    MinStockLevel = 5
                };
                db.Context.Products.AddRange(prodA, prodB);
                await db.Context.SaveChangesAsync();

                var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var tasks = Enumerable.Range(0, 10).Select(idx => Task.Run(async () =>
                {
                    await startGate.Task;
                    await using var ctx = db.CreateNewContext();
                    var ordService = new OrderService(ctx, new AuditLogService(ctx));

                    var items = idx % 2 == 0
                        ? new List<CreateOrderItemDto>
                        {
                            new() { ProductId = prodA.Id, Quantity = 1 },
                            new() { ProductId = prodB.Id, Quantity = 1 }
                        }
                        : new List<CreateOrderItemDto>
                        {
                            new() { ProductId = prodB.Id, Quantity = 1 },
                            new() { ProductId = prodA.Id, Quantity = 1 }
                        };

                    return await ordService.CreateOrderAsync(new CreateOrderDto
                    {
                        CustomerId = customer.Id,
                        Status = "COMPLETED",
                        PaidAmount = 130000m,
                        OrderItems = items
                    }, actorEmail: $"cross{idx}@kho.vn", actorName: $"Cross {idx}");
                })).ToArray();

                startGate.SetResult();
                var results = await Task.WhenAll(tasks);

                Assert.All(results, r => Assert.True(r.Success, r.ErrorMessage));

                db.Context.ChangeTracker.Clear();
                var finalA = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == prodA.Id);
                var finalB = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == prodB.Id);
                Assert.Equal(40, finalA.StockQuantity);
                Assert.Equal(40, finalB.StockQuantity);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task ConcurrentCancelSameOrder_ShouldRestoreStockOnlyOnce()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedSingleProductAsync(db, initialStock: 10, sku: "CANCEL-RACE-01");

                int orderId;
                await using (var setupCtx = db.CreateNewContext())
                {
                    var setupService = new OrderService(setupCtx, new AuditLogService(setupCtx));
                    var createRes = await setupService.CreateOrderAsync(new CreateOrderDto
                    {
                        CustomerId = customer.Id,
                        Status = "PROCESSING",
                        PaidAmount = 500000m,
                        OrderItems = new List<CreateOrderItemDto>
                        {
                            new() { ProductId = product.Id, Quantity = 5, Price = 100000m }
                        }
                    }, actorEmail: "creator@kho.vn", actorName: "Creator");

                    Assert.True(createRes.Success);
                    orderId = createRes.Data!.Id;
                }

                db.Context.ChangeTracker.Clear();
                var midStock = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
                Assert.Equal(5, midStock.StockQuantity);

                var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var cancelTasks = Enumerable.Range(0, 5).Select(idx => Task.Run(async () =>
                {
                    await startGate.Task;
                    await using var ctx = db.CreateNewContext();
                    var ordService = new OrderService(ctx, new AuditLogService(ctx));
                    return await ordService.UpdateOrderPaymentAsync(
                        orderId,
                        new UpdateOrderPaymentDto { Status = "CANCELLED", PaidAmount = 0m },
                        actorEmail: $"canceller{idx}@kho.vn",
                        actorName: $"Canceller {idx}");
                })).ToArray();

                startGate.SetResult();
                var results = await Task.WhenAll(cancelTasks);

                Assert.Equal(1, results.Count(r => r.Success));
                Assert.Equal(4, results.Count(r => !r.Success && r.StatusCode == 400));
                Assert.DoesNotContain(results, r => r.StatusCode >= 500);

                db.Context.ChangeTracker.Clear();
                var finalProduct = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
                Assert.Equal(10, finalProduct.StockQuantity);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task SchemaConstraints_AndRowVersion_EnforceNonNegativeStockAndOptimisticConcurrency()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (_, product) = await SeedSingleProductAsync(db, initialStock: 5, sku: "SCHEMA-GUARD-01");

                // 1. CHECK Constraint CK_Products_Stock_NonNegative chặn tuyệt đối mọi cập nhật tồn kho < 0 ở tầng DB
                await using (var negCtx = db.CreateNewContext())
                {
                    var tracked = await negCtx.Products.FirstAsync(p => p.Id == product.Id);
                    tracked.StockQuantity = -1;
                    await Assert.ThrowsAsync<DbUpdateException>(() => negCtx.SaveChangesAsync());
                }

                // 2. RowVersion phát hiện xung đột ghi đè đồng thời ở tầng EF Core
                await using var ctx1 = db.CreateNewContext();
                await using var ctx2 = db.CreateNewContext();

                var p1 = await ctx1.Products.FirstAsync(p => p.Id == product.Id);
                var p2 = await ctx2.Products.FirstAsync(p => p.Id == product.Id);

                p1.StockQuantity = 8;
                await ctx1.SaveChangesAsync();

                p2.Name = "Tên bị ghi đè muộn";
                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctx2.SaveChangesAsync());
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
