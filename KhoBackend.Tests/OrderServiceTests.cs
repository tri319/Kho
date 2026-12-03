using KhoBackend.DTOs.Orders;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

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
        public async Task UpdateOrderPaymentAsync_CancelProcessingOrder_RestoresStock()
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
                    Status = "PROCESSING",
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
                    new UpdateOrderPaymentDto { Status = "CANCELLED" },
                    actorEmail: "admin@kho.vn",
                    actorName: "Quản trị viên",
                    actorRole: "Admin");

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

        [Fact]
        public async Task PaymentLedger_StrictStateMachine_AndManualPaidAmountOverrideBlocked()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 10);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                // 1. Create PENDING order with InitialPaidAmount = 100k (Total = 600k)
                var createRes = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "PENDING",
                    InitialPaidAmount = 100000m,
                    PaymentMethod = "BankTransfer",
                    PaymentReferenceCode = "VCB-123456",
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 3 }
                    }
                }, actorEmail: "sales@kho.vn", actorName: "Sales Staff", actorUserId: 7);

                Assert.True(createRes.Success);
                var orderId = createRes.Data!.Id;
                Assert.Equal(100000m, createRes.Data.PaidAmount);
                Assert.Null(createRes.Data.HoldExpiresAt); // Paid > 0 clears HoldExpiresAt

                // 2. Direct PaidAmount override via UpdateOrderPaymentAsync must be rejected (400)
                var overrideRes = await service.UpdateOrderPaymentAsync(
                    orderId,
                    new UpdateOrderPaymentDto { Status = "PROCESSING", PaidAmount = 600000m },
                    "sales@kho.vn",
                    "Sales Staff",
                    "SalesStaff");
                Assert.False(overrideRes.Success);
                Assert.Equal(400, overrideRes.StatusCode);

                // 3. Add payment via Ledger -> total PaidAmount = 400k; overpayment (> 600k) blocked
                var pay2 = await service.AddOrderPaymentAsync(
                    orderId,
                    new CreateOrderPaymentDto { Amount = 300000m, PaymentMethod = "Cash", Note = "Thu đợt 2" },
                    7, "sales@kho.vn", "Sales Staff", "SalesStaff");
                Assert.True(pay2.Success);

                var overPay = await service.AddOrderPaymentAsync(
                    orderId,
                    new CreateOrderPaymentDto { Amount = 250000m, PaymentMethod = "Cash" },
                    7, "sales@kho.vn", "Sales Staff", "SalesStaff");
                Assert.False(overPay.Success);
                Assert.Equal(400, overPay.StatusCode);

                // 4. Negative refund blocked for SalesStaff (403), requires Note (400), allowed for Manager with Note
                var staffRefund = await service.AddOrderPaymentAsync(
                    orderId,
                    new CreateOrderPaymentDto { Amount = -50000m, Note = "Hoàn tiền" },
                    7, "sales@kho.vn", "Sales Staff", "SalesStaff");
                Assert.False(staffRefund.Success);
                Assert.Equal(403, staffRefund.StatusCode);

                var noReasonRefund = await service.AddOrderPaymentAsync(
                    orderId,
                    new CreateOrderPaymentDto { Amount = -50000m, Note = "" },
                    2, "mgr@kho.vn", "Manager", "Manager");
                Assert.False(noReasonRefund.Success);
                Assert.Equal(400, noReasonRefund.StatusCode);

                var mgrRefund = await service.AddOrderPaymentAsync(
                    orderId,
                    new CreateOrderPaymentDto { Amount = -50000m, PaymentMethod = "BankTransfer", Note = "Giảm giá bù hàng lỗi" },
                    2, "mgr@kho.vn", "Manager", "Manager");
                Assert.True(mgrRefund.Success);

                var ledgerRes = await service.GetOrderPaymentsAsync(orderId);
                Assert.True(ledgerRes.Success);
                Assert.Equal(3, ledgerRes.Data!.Count);

                db.Context.ChangeTracker.Clear();
                var refreshedOrder = await db.Context.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId);
                Assert.Equal(350000m, refreshedOrder.PaidAmount);

                // 5. State machine transitions: PENDING -> PROCESSING -> SHIPPED
                var toProc = await service.UpdateOrderPaymentAsync(orderId, new UpdateOrderPaymentDto { Status = "PROCESSING" }, "wh@kho.vn", "WH", "WarehouseStaff");
                Assert.True(toProc.Success);

                // Backward transition PROCESSING -> PENDING blocked
                var backToPending = await service.UpdateOrderPaymentAsync(orderId, new UpdateOrderPaymentDto { Status = "PENDING" }, "wh@kho.vn", "WH", "WarehouseStaff");
                Assert.False(backToPending.Success);
                Assert.Equal(400, backToPending.StatusCode);

                var toShipped = await service.UpdateOrderPaymentAsync(orderId, new UpdateOrderPaymentDto { Status = "SHIPPED" }, "wh@kho.vn", "WH", "WarehouseStaff");
                Assert.True(toShipped.Success);

                // Employee cannot cancel SHIPPED order (403)
                var empCancelShipped = await service.UpdateOrderPaymentAsync(orderId, new UpdateOrderPaymentDto { Status = "CANCELLED" }, "emp@kho.vn", "Emp", "Employee");
                Assert.False(empCancelShipped.Success);
                Assert.Equal(403, empCancelShipped.StatusCode);

                // Complete order -> Terminal State blocks CANCELLED and any backward status
                var toCompleted = await service.UpdateOrderPaymentAsync(orderId, new UpdateOrderPaymentDto { Status = "COMPLETED" }, "mgr@kho.vn", "Manager", "Manager");
                Assert.True(toCompleted.Success);

                foreach (var forbiddenTarget in new[] { "PENDING", "PROCESSING", "SHIPPED", "CANCELLED" })
                {
                    var termFail = await service.UpdateOrderPaymentAsync(orderId, new UpdateOrderPaymentDto { Status = forbiddenTarget }, "admin@kho.vn", "Admin", "Admin");
                    Assert.False(termFail.Success);
                    Assert.Equal(400, termFail.StatusCode);
                }

                // Direct OrderStateMachine throws AppException
                Assert.Throws<AppException>(() => OrderStateMachine.ValidateTransition("COMPLETED", "PENDING", "Admin"));
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task ExpiredOrderHoldReleaseWorker_ReleasesOnlyExpiredUnpaidPendingOrders_WithExpiredHoldReferenceType()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var (customer, product) = await SeedDataAsync(db, initialStock: 10);
                var service = new OrderService(db.Context, new AuditLogService(db.Context));

                // Order 1: PENDING unpaid -> expired
                var expiredRes = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "PENDING",
                    PaidAmount = 0m,
                    OrderItems = new List<CreateOrderItemDto> { new() { ProductId = product.Id, Quantity = 3 } }
                }, "s@kho.vn", "Sales");
                Assert.True(expiredRes.Success);
                Assert.NotNull(expiredRes.Data!.HoldExpiresAt);

                // Order 2: PENDING unpaid -> not expired yet
                var activeRes = await service.CreateOrderAsync(new CreateOrderDto
                {
                    CustomerId = customer.Id,
                    Status = "PENDING",
                    PaidAmount = 0m,
                    OrderItems = new List<CreateOrderItemDto> { new() { ProductId = product.Id, Quantity = 2 } }
                }, "s@kho.vn", "Sales");
                Assert.True(activeRes.Success);

                // Expire Order 1 manually
                var order1 = await db.Context.Orders.FirstAsync(o => o.Id == expiredRes.Data.Id);
                order1.HoldExpiresAt = DateTime.UtcNow.AddMinutes(-5);
                await db.Context.SaveChangesAsync();

                var services = new ServiceCollection();
                services.AddDbContext<KhoBackend.Data.AppDbContext>(opt => opt.UseSqlServer(db.ConnectionString));
                services.AddScoped<IAuditLogService, AuditLogService>();
                await using var sp = services.BuildServiceProvider();

                var worker = new ExpiredOrderHoldReleaseWorker(
                    sp.GetRequiredService<IServiceScopeFactory>(),
                    NullLogger<ExpiredOrderHoldReleaseWorker>.Instance);

                var released = await worker.ReleaseExpiredHoldsAsync();
                Assert.Equal(1, released);

                db.Context.ChangeTracker.Clear();
                var o1After = await db.Context.Orders.AsNoTracking().FirstAsync(o => o.Id == expiredRes.Data.Id);
                var o2After = await db.Context.Orders.AsNoTracking().FirstAsync(o => o.Id == activeRes.Data!.Id);
                var prodAfter = await db.Context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);

                Assert.Equal("CANCELLED", o1After.Status);
                Assert.Null(o1After.HoldExpiresAt);
                Assert.Equal("PENDING", o2After.Status);
                Assert.Equal(8, prodAfter.StockQuantity); // 10 - 3 - 2 + 3 = 8

                var releaseTx = await db.Context.InventoryTransactions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.ReferenceId == o1After.Id && t.Type == "IN");
                Assert.NotNull(releaseTx);
                Assert.Equal("EXPIRED_HOLD", releaseTx!.ReferenceType);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
