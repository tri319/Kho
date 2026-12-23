using KhoBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Data
{
    internal static class DemoOperationsSeeder
    {
        public static async Task SeedAsync(AppDbContext context)
        {
            if (await context.Orders.AnyAsync()) return;
            var ops = await SeedDataLoader.LoadAsync<SeedDemoOperations>("demo_operations.json");
            if (ops == null) return;

            var seedProducts = await SeedDataLoader.LoadAsync<List<SeedProductItem>>("products.json") ?? new();
            var initialQtyBySku = seedProducts
                .Where(sp => !string.IsNullOrWhiteSpace(sp.Sku) && sp.InitialImportQty.HasValue)
                .ToDictionary(sp => sp.Sku, sp => sp.InitialImportQty!.Value, StringComparer.OrdinalIgnoreCase);

            var customers = await context.Customers.ToListAsync();
            var suppliers = await context.Suppliers.ToListAsync();
            var products = await context.Products.ToListAsync();
            if (customers.Count == 0 || suppliers.Count == 0 || products.Count == 0) return;

            var now = DateTime.UtcNow;
            var pDict = products.ToDictionary(p => p.Sku, StringComparer.OrdinalIgnoreCase);
            var transactions = new List<InventoryTransaction>();
            var batchesByProductId = new Dictionary<int, List<ProductBatch>>();

            foreach (var p in products)
            {
                var sup = ResolveSupplier(p.Sku, suppliers);
                int qty = initialQtyBySku.TryGetValue(p.Sku, out var configuredQty) && configuredQty > 0
                    ? configuredQty
                    : ResolveInitialImportQty(p.Sku);
                decimal unitCost = p.CostPrice > 0m ? p.CostPrice : p.Price;

                transactions.Add(BuildTx(p.Id, "IN", qty, p.CreatedAt, sup.Id, unitCost,
                    "Nguyễn Văn Kho (Thủ kho)", $"Nhập kho lô đầu kỳ - {p.Name} từ {sup.Name}", sup.Name));
                p.StockQuantity += qty;

                if (p.ExpiryDate.HasValue)
                {
                    var batch = new ProductBatch
                    {
                        ProductId = p.Id,
                        BatchNumber = $"LOT-{p.CreatedAt:yyyyMM}-{p.Id:D2}",
                        ManufacturingDate = p.ManufacturingDate,
                        ExpiryDate = p.ExpiryDate,
                        InitialQuantity = qty,
                        Quantity = qty,
                        UnitCost = unitCost,
                        CreatedAt = p.CreatedAt
                    };
                    context.ProductBatches.Add(batch);
                    batchesByProductId[p.Id] = new List<ProductBatch> { batch };
                }
            }

            foreach (var r in ops.RestockImports)
            {
                if (!pDict.TryGetValue(r.Sku, out var p) || r.Quantity <= 0) continue;
                var sup = ResolveSupplier(r.Sku, suppliers);
                var importDate = now.AddDays(-r.DaysAgo);
                decimal unitCost = p.CostPrice > 0m ? p.CostPrice : p.Price;

                transactions.Add(BuildTx(p.Id, "IN", r.Quantity, importDate, sup.Id, unitCost,
                    "Nguyễn Văn Kho (Thủ kho)", $"Nhập bổ sung hàng bán chạy - {p.Name}", sup.Name));
                p.StockQuantity += r.Quantity;

                if (p.ExpiryDate.HasValue)
                {
                    var restockBatch = new ProductBatch
                    {
                        ProductId = p.Id,
                        BatchNumber = $"LOT-{importDate:yyyyMM}-R{p.Id:D2}",
                        ManufacturingDate = importDate.AddDays(-5),
                        ExpiryDate = p.ExpiryDate.Value.AddDays(30),
                        InitialQuantity = r.Quantity,
                        Quantity = r.Quantity,
                        UnitCost = unitCost,
                        CreatedAt = importDate
                    };
                    context.ProductBatches.Add(restockBatch);
                    if (!batchesByProductId.TryGetValue(p.Id, out var list))
                    {
                        list = new List<ProductBatch>();
                        batchesByProductId[p.Id] = list;
                    }
                    list.Add(restockBatch);
                }
            }

            var staffList = new[]
            {
                "Lê Thị Lan (Kinh doanh)",
                "Nguyễn Trọng Trí",
                "Trần Minh Quân (Kinh doanh)",
                "Quản trị viên hệ thống"
            };
            var orders = new List<Order>();

            for (int i = 0; i < ops.Orders.Count; i++)
            {
                var cfg = ops.Orders[i];
                var cust = customers[cfg.CustomerIndex % customers.Count];
                var orderDate = now.AddDays(-cfg.DaysAgo).AddHours(-cfg.HoursAgo);
                var status = string.IsNullOrWhiteSpace(cfg.Status)
                    ? "COMPLETED"
                    : cfg.Status.Trim().ToUpperInvariant();

                var order = new Order
                {
                    CustomerId = cust.Id,
                    OrderDate = orderDate,
                    Status = status,
                    ShippingAddress = cust.Address,
                    CreatedByName = staffList[i % staffList.Length],
                    OrderItems = new List<OrderItem>()
                };

                decimal total = 0m;
                foreach (var item in cfg.Items)
                {
                    if (!pDict.TryGetValue(item.Sku, out var p) || item.Quantity <= 0) continue;
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = p.Id,
                        Quantity = item.Quantity,
                        Price = p.Price,
                        CostPrice = p.CostPrice > 0m ? p.CostPrice : Math.Round(p.Price * 0.78m, 2)
                    });
                    total += p.Price * item.Quantity;
                }

                if (order.OrderItems.Count == 0) continue;

                order.TotalAmount = total;
                if (status == "CANCELLED")
                {
                    order.PaidAmount = 0m;
                }
                else if (status == "PENDING")
                {
                    order.PaidAmount = 0m;
                    order.HoldExpiresAt = now.AddHours(24);
                }
                else if (status == "PROCESSING")
                {
                    order.PaidAmount = Math.Round((total * 0.5m) / 1000m) * 1000m;
                }
                else if ((cfg.CustomerIndex is 2 or 7 or 9) && (i % 3 == 1))
                {
                    order.PaidAmount = Math.Round((total * 0.6m) / 1000m) * 1000m;
                }
                else
                {
                    order.PaidAmount = total;
                }

                orders.Add(order);
            }

            context.Orders.AddRange(orders);
            await context.SaveChangesAsync();

            var payments = new List<OrderPayment>();
            var productById = products.ToDictionary(p => p.Id);

            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                if (o.PaidAmount > 0m)
                {
                    bool isTransfer = i % 2 == 0;
                    payments.Add(new OrderPayment
                    {
                        OrderId = o.Id,
                        Amount = o.PaidAmount,
                        PaymentMethod = isTransfer ? "BankTransfer" : "Cash",
                        ReferenceCode = isTransfer ? $"VCB{o.OrderDate:MMdd}{o.Id:D4}" : null,
                        Note = o.PaidAmount >= o.TotalAmount
                            ? "Thanh toán đủ khi xác nhận đơn hàng"
                            : "Thanh toán tạm ứng / đợt 1 theo hợp đồng",
                        CollectedByUsername = o.CreatedByName ?? "Quản trị viên hệ thống",
                        CreatedAt = o.OrderDate
                    });
                }

                if (o.Status != "CANCELLED")
                {
                    var custName = customers.FirstOrDefault(c => c.Id == o.CustomerId)?.Name ?? "Khách hàng";
                    foreach (var item in o.OrderItems)
                    {
                        if (!productById.TryGetValue(item.ProductId, out var prod)) continue;
                        transactions.Add(BuildTx(
                            item.ProductId,
                            "OUT",
                            item.Quantity,
                            o.OrderDate,
                            null,
                            prod.Price,
                            o.CreatedByName ?? "Lê Thị Lan (Kinh doanh)",
                            $"Xuất kho bán hàng - Đơn hàng #{o.Id} (Khách: {custName})",
                            custName,
                            o.Id));

                        prod.StockQuantity = Math.Max(0, prod.StockQuantity - item.Quantity);
                        DeductFromSeededBatchesFefo(batchesByProductId, prod.Id, item.Quantity);
                    }
                }
            }

            if (payments.Count > 0)
            {
                context.OrderPayments.AddRange(payments);
            }

            foreach (var adj in ops.Adjustments)
            {
                if (!pDict.TryGetValue(adj.Sku, out var p) || adj.DiffQuantity == 0) continue;
                if (p.StockQuantity + adj.DiffQuantity < 0) continue;

                transactions.Add(BuildTx(
                    p.Id,
                    "ADJUST",
                    adj.DiffQuantity,
                    now.AddDays(-adj.DaysAgo),
                    null,
                    p.CostPrice > 0m ? p.CostPrice : p.Price,
                    "Nguyễn Văn Kho (Thủ kho)",
                    adj.Note));

                p.StockQuantity += adj.DiffQuantity;
                if (adj.DiffQuantity < 0)
                {
                    DeductFromSeededBatchesFefo(batchesByProductId, p.Id, Math.Abs(adj.DiffQuantity));
                }
                else if (batchesByProductId.TryGetValue(p.Id, out var pBatches) && pBatches.Count > 0)
                {
                    var latest = pBatches.OrderByDescending(b => b.ExpiryDate).First();
                    latest.Quantity += adj.DiffQuantity;
                    latest.InitialQuantity += adj.DiffQuantity;
                }
            }

            context.InventoryTransactions.AddRange(transactions);

            foreach (var cust in customers)
            {
                cust.TotalPurchased = orders
                    .Where(o => o.CustomerId == cust.Id && o.Status != "CANCELLED" && o.Status != "PENDING")
                    .Sum(o => o.TotalAmount);
            }

            await context.SaveChangesAsync();
            await BackfillUnlinkedVouchersAsync(context, orders, customers);
        }

        private static void DeductFromSeededBatchesFefo(
            Dictionary<int, List<ProductBatch>> batchesByProductId,
            int productId,
            int quantityToDeduct)
        {
            if (!batchesByProductId.TryGetValue(productId, out var batches) || batches.Count == 0)
                return;

            int remaining = quantityToDeduct;
            foreach (var batch in batches.Where(b => b.Quantity > 0).OrderBy(b => b.ExpiryDate ?? DateTime.MaxValue))
            {
                if (remaining <= 0) break;
                int take = Math.Min(batch.Quantity, remaining);
                batch.Quantity -= take;
                remaining -= take;
            }
        }

        private static async Task BackfillUnlinkedVouchersAsync(
            AppDbContext context,
            List<Order> orders,
            List<Customer> customers)
        {
            var unlinked = await context.InventoryTransactions
                .Where(t => t.VoucherId == null)
                .OrderBy(t => t.TransactionDate)
                .ThenBy(t => t.Id)
                .ToListAsync();
            if (unlinked.Count == 0) return;

            var custMap = customers.ToDictionary(c => c.Id);
            foreach (var grp in unlinked.Where(t => t.ReferenceId != null).GroupBy(t => new { t.ReferenceId, t.Type }))
            {
                var first = grp.First();
                var ord = orders.FirstOrDefault(o => o.Id == grp.Key.ReferenceId);
                var cust = ord != null && custMap.TryGetValue(ord.CustomerId, out var c) ? c : null;
                var voucher = new InventoryVoucher
                {
                    Type = grp.Key.Type,
                    VoucherDate = first.TransactionDate,
                    WarehouseName = first.WarehouseName ?? "Kho chính",
                    CustomerId = cust?.Id,
                    PartnerName = cust?.Name ?? first.PartnerName,
                    DelivererName = first.CreatedByName ?? "Nhân viên kho",
                    WarehouseKeeperName = "Nguyễn Văn Kho",
                    ReceiverName = cust?.Name ?? first.ReceiverName,
                    AccountantName = "Trần Kế Toán",
                    ManagerName = "Nguyễn Trọng Trí",
                    CreatedByName = first.CreatedByName ?? "Hệ thống",
                    Note = first.Note,
                    TotalQuantity = grp.Sum(x => x.Quantity),
                    TotalAmount = grp.Sum(x => x.LineTotal)
                };
                context.InventoryVouchers.Add(voucher);
                await context.SaveChangesAsync();
                voucher.VoucherNumber = voucher.Id.ToString("D7");
                foreach (var tx in grp)
                {
                    tx.VoucherId = voucher.Id;
                    tx.VoucherNumber = voucher.VoucherNumber;
                }
            }

            foreach (var tx in unlinked.Where(t => t.ReferenceId == null))
            {
                var voucher = new InventoryVoucher
                {
                    Type = tx.Type,
                    VoucherDate = tx.TransactionDate,
                    WarehouseName = tx.WarehouseName ?? "Kho chính",
                    SupplierId = tx.SupplierId,
                    PartnerName = tx.PartnerName,
                    DelivererName = tx.Type == "IN" ? (tx.PartnerName ?? "Nhà cung cấp") : (tx.CreatedByName ?? "Thủ kho"),
                    WarehouseKeeperName = "Nguyễn Văn Kho",
                    ReceiverName = tx.Type == "IN" ? (tx.CreatedByName ?? "Thủ kho") : (tx.PartnerName ?? "Người nhận"),
                    AccountantName = "Trần Kế Toán",
                    ManagerName = "Nguyễn Trọng Trí",
                    CreatedByName = tx.CreatedByName ?? "Hệ thống",
                    Note = tx.Note,
                    TotalQuantity = tx.Quantity,
                    TotalAmount = tx.LineTotal
                };
                context.InventoryVouchers.Add(voucher);
                await context.SaveChangesAsync();
                voucher.VoucherNumber = voucher.Id.ToString("D7");
                tx.VoucherId = voucher.Id;
                tx.VoucherNumber = voucher.VoucherNumber;
            }

            await context.SaveChangesAsync();
        }

        private static InventoryTransaction BuildTx(
            int productId,
            string type,
            int qty,
            DateTime date,
            int? supplierId,
            decimal unitPrice,
            string createdBy,
            string note,
            string? partnerName = null,
            int? refId = null) => new()
        {
            ProductId = productId,
            Type = type,
            Quantity = qty,
            TransactionDate = date,
            ReferenceId = refId,
            ReferenceType = refId.HasValue ? "ORDER" : null,
            SupplierId = supplierId,
            Unit = "Cái",
            UnitPrice = unitPrice,
            LineTotal = Math.Abs(qty) * unitPrice,
            WarehouseName = "Kho chính",
            PartnerName = partnerName,
            CreatedByName = createdBy,
            Note = note
        };

        private static Supplier ResolveSupplier(string sku, List<Supplier> s)
        {
            int idx = sku switch
            {
                _ when sku.StartsWith("TECH-LOGI", StringComparison.OrdinalIgnoreCase)
                    || sku.StartsWith("TECH-KEYCHRON", StringComparison.OrdinalIgnoreCase)
                    || sku.StartsWith("AUD-", StringComparison.OrdinalIgnoreCase) => 1,
                _ when sku.StartsWith("TECH-", StringComparison.OrdinalIgnoreCase) => 0,
                _ when sku.StartsWith("HOME-", StringComparison.OrdinalIgnoreCase) => 2,
                _ when sku.StartsWith("KIT-", StringComparison.OrdinalIgnoreCase) => 3,
                _ when sku.StartsWith("NET-", StringComparison.OrdinalIgnoreCase)
                    || sku.StartsWith("SEC-", StringComparison.OrdinalIgnoreCase) => 4,
                _ when sku.StartsWith("TOOL-", StringComparison.OrdinalIgnoreCase) => 5,
                _ when sku.StartsWith("ELEC-", StringComparison.OrdinalIgnoreCase) => 6,
                _ when sku.StartsWith("FUR-", StringComparison.OrdinalIgnoreCase) => 7,
                _ when sku.StartsWith("FOOD-", StringComparison.OrdinalIgnoreCase) => 8,
                _ when sku.StartsWith("STA-", StringComparison.OrdinalIgnoreCase) => 9,
                _ => 0
            };
            return s[idx % s.Count];
        }

        private static int ResolveInitialImportQty(string sku) => sku switch
        {
            _ when sku.StartsWith("ELEC-", StringComparison.OrdinalIgnoreCase) => 120,
            _ when sku.StartsWith("STA-", StringComparison.OrdinalIgnoreCase) => 70,
            _ when sku.StartsWith("FOOD-", StringComparison.OrdinalIgnoreCase) => 45,
            _ => 20
        };
    }
}
