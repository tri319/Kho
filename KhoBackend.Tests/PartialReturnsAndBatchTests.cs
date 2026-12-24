using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Orders;
using KhoBackend.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class PartialReturnsAndBatchTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "ret-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "RetAdmin@2026!");

            connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            var capturedConnStr = connStr;
            var webRoot = Path.Combine(tempRoot, "wwwroot");
            Directory.CreateDirectory(webRoot);

            return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            {
                host.UseEnvironment("Production");
                host.UseWebRoot(webRoot);
                host.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = capturedConnStr,
                        ["SeedDemoData"] = "false",
                        ["Jwt:Issuer"] = "KhoAppBackend",
                        ["Jwt:Audience"] = "KhoAppClients",
                        ["Jwt:ExpiryMinutes"] = "30",
                        ["Jwt:RefreshExpiryDays"] = "14",
                        ["DataProtection:KeysDirectory"] = Path.Combine(tempRoot, "keys"),
                        ["Logging:RollingFile:Directory"] = Path.Combine(tempRoot, "logs")
                    });
                });
            });
        }

        private static async Task CleanupAsync(string? connStr, string tempRoot)
        {
            if (!string.IsNullOrWhiteSpace(connStr))
            {
                await SqlServerTestDb.DropDatabaseForceAsync(connStr);
            }
            try
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
            }
            catch { }
        }

        private static async Task<LoginResponseDto> LoginAdminAsync(HttpClient client)
        {
            var resp = await client.PostAsJsonAsync("/api/Auth/Login", new
            {
                email = "ret-admin@kho.test",
                password = "RetAdmin@2026!"
            });
            var body = await resp.Content.ReadAsStringAsync();
            Assert.True(resp.StatusCode == HttpStatusCode.OK, $"Login failed ({resp.StatusCode}): {body}");
            return JsonSerializer.Deserialize<LoginResponseDto>(body, JsonOpts)!;
        }

        private static HttpRequestMessage AuthedJson(HttpMethod method, string url, string token, object? body = null)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body != null) req.Content = JsonContent.Create(body);
            return req;
        }

        [Fact]
        public async Task OrderReturn_PartialReturn_RestocksGood_SkipsDamaged_AutoRefundsLedger_AndBlocksOverReturn()
        {
            var dbName = $"KhoDb_Test_Ret1_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoRet1_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var login = await LoginAdminAsync(client);

                int customerId, prodAId, prodBId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "RetCat", Description = "Test" };
                    var cust = new Customer { Name = "Khách Hoàn Trả", Phone = "0908887776", Address = "HCM" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var prodA = new Product { Sku = "RET-A", Name = "Hàng Lành", CategoryId = cat.Id, Price = 100000m, CostPrice = 60000m, StockQuantity = 10, MinStockLevel = 1 };
                    var prodB = new Product { Sku = "RET-B", Name = "Hàng Vỡ", CategoryId = cat.Id, Price = 50000m, CostPrice = 30000m, StockQuantity = 10, MinStockLevel = 1 };
                    db.Products.AddRange(prodA, prodB);
                    await db.SaveChangesAsync();

                    customerId = cust.Id;
                    prodAId = prodA.Id;
                    prodBId = prodB.Id;
                }

                // Completed order: 2x A (200k) + 1x B (50k) = 250k, fully paid 250k -> stock becomes A=8, B=9
                var createResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "COMPLETED",
                    paidAmount = 250000,
                    orderItems = new[]
                    {
                        new { productId = prodAId, quantity = 2, price = 100000 },
                        new { productId = prodBId, quantity = 1, price = 50000 }
                    }
                }));
                Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
                var order = JsonSerializer.Deserialize<OrderDto>(await createResp.Content.ReadAsStringAsync(), JsonOpts)!;

                // Partial return: 1x A (restock=true) + 1x B (restock=false damaged)
                var retResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{order.Id}/returns", login.Token, new
                {
                    reason = "A còn nguyên seal, B móp vỏ không bán lại được",
                    items = new[]
                    {
                        new { productId = prodAId, quantity = 1, restockToInventory = true },
                        new { productId = prodBId, quantity = 1, restockToInventory = false }
                    }
                }));
                Assert.Equal(HttpStatusCode.Created, retResp.StatusCode);
                var retDto = JsonSerializer.Deserialize<OrderReturnDto>(await retResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.StartsWith("RET-", retDto.ReturnCode);
                Assert.Equal(150000m, retDto.TotalRefundAmount);
                Assert.Equal(150000m, retDto.RefundedCashAmount);
                Assert.Equal(2, retDto.Items.Count);

                // Check stock: A restored to 9, B stays 9; InventoryTransaction ORDER_RETURN exists only for A
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var pA = await db.Products.AsNoTracking().FirstAsync(p => p.Id == prodAId);
                    var pB = await db.Products.AsNoTracking().FirstAsync(p => p.Id == prodBId);
                    Assert.Equal(9, pA.StockQuantity);
                    Assert.Equal(9, pB.StockQuantity);

                    var retTx = await db.InventoryTransactions.AsNoTracking()
                        .Where(t => t.ReferenceId == order.Id && t.ReferenceType == "ORDER_RETURN")
                        .ToListAsync();
                    Assert.Single(retTx);
                    Assert.Equal(prodAId, retTx[0].ProductId);
                    Assert.Equal(1, retTx[0].Quantity);

                    var refundPayment = await db.OrderPayments.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.OrderId == order.Id && p.PaymentMethod == "Refund");
                    Assert.NotNull(refundPayment);
                    Assert.Equal(-150000m, refundPayment!.Amount);

                    var orderEntity = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
                    Assert.Equal(100000m, orderEntity.PaidAmount);

                    var audit = await db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Action == "RETURN_ORDER_PARTIAL");
                    Assert.NotNull(audit);
                }

                // Attempt over-returning A (ordered 2, already returned 1, asking 2 -> 3 > 2 -> 400 Bad Request)
                var overRetResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{order.Id}/returns", login.Token, new
                {
                    reason = "Cố tình trả lố",
                    items = new[] { new { productId = prodAId, quantity = 2, restockToInventory = true } }
                }));
                Assert.Equal(HttpStatusCode.BadRequest, overRetResp.StatusCode);

                // GET /api/Orders/{id}/returns returns created return
                var listRetResp = await client.SendAsync(AuthedJson(HttpMethod.Get, $"/api/Orders/{order.Id}/returns", login.Token));
                Assert.Equal(HttpStatusCode.OK, listRetResp.StatusCode);
                var returnsList = JsonSerializer.Deserialize<List<OrderReturnDto>>(await listRetResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Single(returnsList);

                // PENDING order cannot be returned -> 400
                var pendingResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "PENDING",
                    paidAmount = 0,
                    orderItems = new[] { new { productId = prodAId, quantity = 1, price = 100000 } }
                }));
                var pendingOrder = JsonSerializer.Deserialize<OrderDto>(await pendingResp.Content.ReadAsStringAsync(), JsonOpts)!;
                var pendingRetResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{pendingOrder.Id}/returns", login.Token, new
                {
                    reason = "Trả đơn chưa giao",
                    items = new[] { new { productId = prodAId, quantity = 1, restockToInventory = true } }
                }));
                Assert.Equal(HttpStatusCode.BadRequest, pendingRetResp.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task OrderReturn_PartiallyPaidOrder_AdjustsNetPayableCapWithoutOverpay()
        {
            var dbName = $"KhoDb_Test_Ret2_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoRet2_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var login = await LoginAdminAsync(client);

                int customerId, prodId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "RetCat2", Description = "Test" };
                    var cust = new Customer { Name = "Khách Công Nợ", Phone = "0907776665", Address = "DN" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var prod = new Product { Sku = "RET-C", Name = "SP Net Debt", CategoryId = cat.Id, Price = 100000m, CostPrice = 70000m, StockQuantity = 10, MinStockLevel = 1 };
                    db.Products.Add(prod);
                    await db.SaveChangesAsync();
                    customerId = cust.Id;
                    prodId = prod.Id;
                }

                // SHIPPED order total 200k, paid 50k (debt 150k)
                var createResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "SHIPPED",
                    paidAmount = 50000,
                    orderItems = new[] { new { productId = prodId, quantity = 2, price = 100000 } }
                }));
                var order = JsonSerializer.Deserialize<OrderDto>(await createResp.Content.ReadAsStringAsync(), JsonOpts)!;

                // Return 1 item (100k) -> NetTotal becomes 100k; Paid 50k <= NetTotal 100k -> RefundedCashAmount == 0, net debt == 50k
                var retResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{order.Id}/returns", login.Token, new
                {
                    reason = "Khách nhận 1, trả lại 1",
                    items = new[] { new { productId = prodId, quantity = 1, restockToInventory = true } }
                }));
                Assert.Equal(HttpStatusCode.Created, retResp.StatusCode);
                var retDto = JsonSerializer.Deserialize<OrderReturnDto>(await retResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(0m, retDto.RefundedCashAmount);

                // Paying 60k exceeds remaining net debt (50k) -> 400 BadRequest
                var overpayResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{order.Id}/payments", login.Token, new
                {
                    amount = 60000,
                    paymentMethod = "Cash"
                }));
                Assert.Equal(HttpStatusCode.BadRequest, overpayResp.StatusCode);

                // Paying remaining 50k succeeds -> 201 Created
                var exactPayResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{order.Id}/payments", login.Token, new
                {
                    amount = 50000,
                    paymentMethod = "BankTransfer"
                }));
                Assert.Equal(HttpStatusCode.Created, exactPayResp.StatusCode);

                var orderGetResp = await client.SendAsync(AuthedJson(HttpMethod.Get, $"/api/Orders/{order.Id}", login.Token));
                var refreshed = JsonSerializer.Deserialize<OrderDto>(await orderGetResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(100000m, refreshed.ReturnedAmount);
                Assert.Equal(100000m, refreshed.PaidAmount);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task ProductBatches_ImportTracksLots_DeductsStrictlyFEFO_AndSyncsProductExpiry()
        {
            var dbName = $"KhoDb_Test_Bat1_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoBat1_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var login = await LoginAdminAsync(client);

                int customerId, prodId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "BatchCat", Description = "Test" };
                    var cust = new Customer { Name = "Khách FEFO", Phone = "0906665554", Address = "CT" };
                    var sup = new Supplier { Name = "NCC FEFO", Phone = "0901112223" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    db.Suppliers.Add(sup);
                    await db.SaveChangesAsync();

                    var prod = new Product { Sku = "FEFO-MILK", Name = "Sữa Tươi FEFO", CategoryId = cat.Id, Price = 30000m, CostPrice = 20000m, StockQuantity = 0, MinStockLevel = 2 };
                    db.Products.Add(prod);
                    await db.SaveChangesAsync();
                    customerId = cust.Id;
                    prodId = prod.Id;
                }

                // Import 3 batches:
                // 1) LOT-FEB (5 units, exp 2027-02-01)
                // 2) LOT-JAN (5 units, exp 2027-01-01) -> earliest!
                // 3) Undated lot (batchNumber null, 5 units, exp null) -> auto LOT-yyyyMMdd
                var v1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/InventoryVouchers", login.Token, new
                {
                    type = "IN",
                    warehouseName = "Kho Lạnh",
                    items = new object[]
                    {
                        new { productId = prodId, quantity = 5, unitPrice = 20000, batchNumber = "LOT-FEB", expiryDate = "2027-02-01" },
                        new { productId = prodId, quantity = 5, unitPrice = 21000, batchNumber = "LOT-JAN", expiryDate = "2027-01-01" },
                        new { productId = prodId, quantity = 5, unitPrice = 19000 }
                    }
                }));
                Assert.Equal(HttpStatusCode.Created, v1Resp.StatusCode);

                // Product ExpiryDate must be synced to earliest active batch (2027-01-01) & stock == 15
                var prodResp1 = await client.SendAsync(AuthedJson(HttpMethod.Get, $"/api/Products/{prodId}", login.Token));
                var prodDto1 = JsonSerializer.Deserialize<ProductDto>(await prodResp1.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(15, prodDto1.StockQuantity);
                Assert.Equal(new DateTime(2027, 1, 1), prodDto1.ExpiryDate?.Date);

                // GET /api/Products/{id}/batches returns FEFO order: LOT-JAN -> LOT-FEB -> LOT-yyyyMMdd
                var batchesResp1 = await client.SendAsync(AuthedJson(HttpMethod.Get, $"/api/Products/{prodId}/batches", login.Token));
                Assert.Equal(HttpStatusCode.OK, batchesResp1.StatusCode);
                var batches1 = JsonSerializer.Deserialize<List<ProductBatchDto>>(await batchesResp1.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(3, batches1.Count);
                Assert.Equal("LOT-JAN", batches1[0].BatchNumber);
                Assert.Equal("LOT-FEB", batches1[1].BatchNumber);
                Assert.StartsWith("LOT-", batches1[2].BatchNumber);
                Assert.Null(batches1[2].ExpiryDate);

                // Sell 7 units -> FEFO MUST consume all 5 from LOT-JAN (0 left) and 2 from LOT-FEB (3 left), undated stays 5!
                var ordResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "COMPLETED",
                    paidAmount = 210000,
                    orderItems = new[] { new { productId = prodId, quantity = 7, price = 30000 } }
                }));
                Assert.Equal(HttpStatusCode.Created, ordResp.StatusCode);
                var order = JsonSerializer.Deserialize<OrderDto>(await ordResp.Content.ReadAsStringAsync(), JsonOpts)!;

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var p = await db.Products.AsNoTracking().FirstAsync(x => x.Id == prodId);
                    Assert.Equal(8, p.StockQuantity);
                    // LOT-JAN depleted -> earliest active expiry must advance to 2027-02-01!
                    Assert.Equal(new DateTime(2027, 2, 1), p.ExpiryDate?.Date);

                    var janBatch = await db.ProductBatches.AsNoTracking().FirstAsync(b => b.ProductId == prodId && b.BatchNumber == "LOT-JAN");
                    var febBatch = await db.ProductBatches.AsNoTracking().FirstAsync(b => b.ProductId == prodId && b.BatchNumber == "LOT-FEB");
                    var undatedBatch = await db.ProductBatches.AsNoTracking().FirstAsync(b => b.ProductId == prodId && b.ExpiryDate == null);

                    Assert.Equal(0, janBatch.Quantity);
                    Assert.Equal(3, febBatch.Quantity);
                    Assert.Equal(5, undatedBatch.Quantity);
                }

                // Returning 2 units restores into depleted batches and keeps Product.ExpiryDate accurate
                var retResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{order.Id}/returns", login.Token, new
                {
                    reason = "Hoàn trả 2 hộp còn nguyên",
                    items = new[] { new { productId = prodId, quantity = 2, restockToInventory = true } }
                }));
                Assert.Equal(HttpStatusCode.Created, retResp.StatusCode);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var p = await db.Products.AsNoTracking().FirstAsync(x => x.Id == prodId);
                    Assert.Equal(10, p.StockQuantity);
                    Assert.Equal(new DateTime(2027, 1, 1), p.ExpiryDate?.Date);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task CancelAndDelete_AfterPartialOrFullReturn_ShouldNotDoubleRestock_OrDoubleSubtractCustomerTotal()
        {
            var dbName = $"KhoDb_Test_RetP0_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoRetP0_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var login = await LoginAdminAsync(client);

                int customerId, prodAId, prodBId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "RetP0Cat", Description = "Test" };
                    var cust = new Customer { Name = "Khách Test P0-01", Phone = "0905554443", Address = "HCM" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var prodA = new Product { Sku = "P0-A", Name = "Sản phẩm A", CategoryId = cat.Id, Price = 100000m, CostPrice = 60000m, StockQuantity = 12, MinStockLevel = 1 };
                    var prodB = new Product { Sku = "P0-B", Name = "Sản phẩm B", CategoryId = cat.Id, Price = 50000m, CostPrice = 30000m, StockQuantity = 10, MinStockLevel = 1 };
                    db.Products.AddRange(prodA, prodB);
                    await db.SaveChangesAsync();

                    customerId = cust.Id;
                    prodAId = prodA.Id;
                    prodBId = prodB.Id;
                }

                // Baseline COMPLETED order: 2x A = 200k -> A: 10, B: 10, TotalPurchased: 200k
                var baseResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "COMPLETED",
                    paidAmount = 200000,
                    orderItems = new[] { new { productId = prodAId, quantity = 2, price = 100000 } }
                }));
                Assert.Equal(HttpStatusCode.Created, baseResp.StatusCode);

                // Scenario 1: SHIPPED order 3x A + 1x B = 350k -> A: 7, B: 9, TotalPurchased: 550k
                var ord1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "SHIPPED",
                    paidAmount = 0,
                    orderItems = new[]
                    {
                        new { productId = prodAId, quantity = 3, price = 100000 },
                        new { productId = prodBId, quantity = 1, price = 50000 }
                    }
                }));
                Assert.Equal(HttpStatusCode.Created, ord1Resp.StatusCode);
                var ord1 = JsonSerializer.Deserialize<OrderDto>(await ord1Resp.Content.ReadAsStringAsync(), JsonOpts)!;

                // Return 1x A (good, restock=true) + 1x B (damaged, restock=false) = 150k -> A: 8, B: 9, TotalPurchased: 400k
                var ret1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{ord1.Id}/returns", login.Token, new
                {
                    reason = "Trả 1 A lành, 1 B vỡ",
                    items = new[]
                    {
                        new { productId = prodAId, quantity = 1, restockToInventory = true },
                        new { productId = prodBId, quantity = 1, restockToInventory = false }
                    }
                }));
                Assert.Equal(HttpStatusCode.Created, ret1Resp.StatusCode);

                // Cancel ord1 -> MUST restore only 2x A (NOT 3x A, NOT damaged 1x B) and subtract only 200k
                var cancelResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{ord1.Id}/Payment", login.Token, new
                {
                    status = "CANCELLED"
                }));
                Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(10, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == prodAId)).StockQuantity);
                    Assert.Equal(9, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == prodBId)).StockQuantity);
                    Assert.Equal(200000m, (await db.Customers.AsNoTracking().FirstAsync(c => c.Id == customerId)).TotalPurchased);
                }

                // Scenario 2: DELETE SHIPPED order after partial return -> 2x A (200k), return 1x A (100k), then delete
                var ord2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "SHIPPED",
                    paidAmount = 0,
                    orderItems = new[] { new { productId = prodAId, quantity = 2, price = 100000 } }
                }));
                Assert.Equal(HttpStatusCode.Created, ord2Resp.StatusCode);
                var ord2 = JsonSerializer.Deserialize<OrderDto>(await ord2Resp.Content.ReadAsStringAsync(), JsonOpts)!;

                var ret2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{ord2.Id}/returns", login.Token, new
                {
                    reason = "Trả 1 A",
                    items = new[] { new { productId = prodAId, quantity = 1, restockToInventory = true } }
                }));
                Assert.Equal(HttpStatusCode.Created, ret2Resp.StatusCode);

                // [P2-11]: Hard-deleting a SHIPPED order that already has returns must be blocked (400) to preserve ledger integrity.
                var delResp = await client.SendAsync(AuthedJson(HttpMethod.Delete, $"/api/Orders/{ord2.Id}", login.Token));
                Assert.Equal(HttpStatusCode.BadRequest, delResp.StatusCode);

                // Cancel ord2 cleanly via state machine -> restores only remaining 1x A and subtracts remaining 100k
                var cancel2Resp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{ord2.Id}/Payment", login.Token, new
                {
                    status = "CANCELLED"
                }));
                Assert.Equal(HttpStatusCode.OK, cancel2Resp.StatusCode);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(10, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == prodAId)).StockQuantity);
                    Assert.Equal(200000m, (await db.Customers.AsNoTracking().FirstAsync(c => c.Id == customerId)).TotalPurchased);
                }

                // Scenario 3: Cancel after FULL return -> zero restore voucher & zero extra subtraction
                var ord3Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, new
                {
                    customerId,
                    status = "SHIPPED",
                    paidAmount = 0,
                    orderItems = new[] { new { productId = prodAId, quantity = 1, price = 100000 } }
                }));
                Assert.Equal(HttpStatusCode.Created, ord3Resp.StatusCode);
                var ord3 = JsonSerializer.Deserialize<OrderDto>(await ord3Resp.Content.ReadAsStringAsync(), JsonOpts)!;

                var ret3Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{ord3.Id}/returns", login.Token, new
                {
                    reason = "Trả toàn bộ",
                    items = new[] { new { productId = prodAId, quantity = 1, restockToInventory = true } }
                }));
                Assert.Equal(HttpStatusCode.Created, ret3Resp.StatusCode);

                var cancel3Resp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{ord3.Id}/Payment", login.Token, new
                {
                    status = "CANCELLED"
                }));
                Assert.Equal(HttpStatusCode.OK, cancel3Resp.StatusCode);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(10, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == prodAId)).StockQuantity);
                    Assert.Equal(200000m, (await db.Customers.AsNoTracking().FirstAsync(c => c.Id == customerId)).TotalPurchased);
                    var cancelRestoreTx = await db.InventoryTransactions.AsNoTracking()
                        .Where(t => t.ReferenceId == ord3.Id && t.Type == "IN" && t.ReferenceType == "ORDER")
                        .ToListAsync();
                    Assert.Empty(cancelRestoreTx);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }
    }
}
