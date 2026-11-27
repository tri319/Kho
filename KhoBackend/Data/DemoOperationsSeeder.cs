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

            var customers = await context.Customers.ToListAsync();
            var suppliers = await context.Suppliers.ToListAsync();
            var products = await context.Products.ToListAsync();
            if (customers.Count == 0 || suppliers.Count == 0 || products.Count == 0) return;

            var now = DateTime.UtcNow;
            var pDict = products.ToDictionary(p => p.Sku);
            var transactions = new List<InventoryTransaction>();

            foreach (var p in products)
            {
                var sup = ResolveSupplier(p.Sku, suppliers);
                int qty = ResolveInitialImportQty(p.Sku);
                transactions.Add(BuildTx(p.Id, "IN", qty, p.CreatedAt, sup.Id, p.CostPrice > 0 ? p.CostPrice : p.Price,
                    "Nguyễn Văn Kho (Thủ kho)", $"Nhập kho ban đầu - Sản phẩm {p.Name} từ {sup.Name}", sup.Name));
                p.StockQuantity += qty;
            }

            foreach (var r in ops.RestockImports)
            {
                if (!pDict.TryGetValue(r.Sku, out var p)) continue;
                var sup = ResolveSupplier(r.Sku, suppliers);
                transactions.Add(BuildTx(p.Id, "IN", r.Quantity, now.AddDays(-r.DaysAgo), sup.Id, p.CostPrice > 0 ? p.CostPrice : p.Price,
                    "Nguyễn Văn Kho (Thủ kho)", $"Nhập bổ sung đợt 2 theo nhu cầu dự án - Sản phẩm {p.Name}", sup.Name));
                p.StockQuantity += r.Quantity;
            }

            var staffList = new[] { "Lê Thị Lan (Kinh doanh)", "Trần Ngọc Trí", "Trần Minh Quân (Kinh doanh 2)", "Quản trị viên hệ thống" };
            var orders = new List<Order>();
            for (int i = 0; i < ops.Orders.Count; i++)
            {
                var cfg = ops.Orders[i];
                var cust = customers[cfg.CustomerIndex % customers.Count];
                var order = new Order
                {
                    CustomerId = cust.Id,
                    OrderDate = now.AddDays(-cfg.DaysAgo).AddHours(-cfg.HoursAgo),
                    Status = cfg.Status,
                    ShippingAddress = cust.Address,
                    CreatedByName = staffList[i % staffList.Length],
                    OrderItems = new List<OrderItem>()
                };

                decimal total = 0m;
                foreach (var item in cfg.Items)
                {
                    if (!pDict.TryGetValue(item.Sku, out var p)) continue;
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = p.Id, Quantity = item.Quantity, Price = p.Price,
                        CostPrice = p.CostPrice > 0m ? p.CostPrice : Math.Round(p.Price * 0.76m, 2)
                    });
                    total += p.Price * item.Quantity;
                }
                order.TotalAmount = total;
                order.PaidAmount = cfg.Status == "CANCELLED" ? 0m
                    : (cfg.Status is "PENDING" or "PROCESSING") ? Math.Round((total * 0.3m) / 1000m) * 1000m
                    : (cfg.CustomerIndex is 2 or 8 or 9 or 14) ? Math.Round((total * 0.6m) / 1000m) * 1000m
                    : total;
                orders.Add(order);
            }

            context.Orders.AddRange(orders);
            await context.SaveChangesAsync();

            var productById = products.ToDictionary(p => p.Id);
            foreach (var o in orders.Where(o => o.Status is "COMPLETED" or "SHIPPED"))
            {
                var custName = customers.FirstOrDefault(c => c.Id == o.CustomerId)?.Name ?? "Khách hàng";
                foreach (var item in o.OrderItems)
                {
                    if (!productById.TryGetValue(item.ProductId, out var prod)) continue;
                    transactions.Add(BuildTx(item.ProductId, "OUT", item.Quantity, o.OrderDate, null, prod.Price,
                        o.CreatedByName ?? "Lê Thị Lan (Kinh doanh)", $"Xuất kho bán hàng - Đơn hàng #{o.Id} (Khách: {custName})", custName, o.Id));
                    prod.StockQuantity -= item.Quantity;
                }
            }

            foreach (var adj in ops.Adjustments)
            {
                if (!pDict.TryGetValue(adj.Sku, out var p)) continue;
                transactions.Add(BuildTx(p.Id, "ADJUST", adj.DiffQuantity, now.AddDays(-adj.DaysAgo), null, p.CostPrice > 0 ? p.CostPrice : p.Price,
                    "Nguyễn Văn Kho (Thủ kho)", adj.Note));
                p.StockQuantity += adj.DiffQuantity;
            }

            context.InventoryTransactions.AddRange(transactions);
            foreach (var cust in customers)
            {
                cust.TotalPurchased = orders.Where(o => o.CustomerId == cust.Id && (o.Status is "COMPLETED" or "SHIPPED")).Sum(o => o.TotalAmount);
            }
            await context.SaveChangesAsync();
            await BackfillUnlinkedVouchersAsync(context, orders, customers);
        }

        private static async Task BackfillUnlinkedVouchersAsync(AppDbContext context, List<Order> orders, List<Customer> customers)
        {
            var unlinked = await context.InventoryTransactions.Where(t => t.VoucherId == null)
                .OrderBy(t => t.TransactionDate).ThenBy(t => t.Id).ToListAsync();
            if (unlinked.Count == 0) return;

            var custMap = customers.ToDictionary(c => c.Id);
            foreach (var grp in unlinked.Where(t => t.ReferenceId != null).GroupBy(t => new { t.ReferenceId, t.Type }))
            {
                var first = grp.First();
                var ord = orders.FirstOrDefault(o => o.Id == grp.Key.ReferenceId);
                var cust = ord != null && custMap.TryGetValue(ord.CustomerId, out var c) ? c : null;
                var voucher = new InventoryVoucher
                {
                    Type = grp.Key.Type, VoucherDate = first.TransactionDate, WarehouseName = first.WarehouseName ?? "Kho chính",
                    CustomerId = cust?.Id, PartnerName = cust?.Name ?? first.PartnerName,
                    DelivererName = first.CreatedByName ?? "Nhân viên kho", WarehouseKeeperName = "Nguyễn Văn Kho",
                    ReceiverName = cust?.Name ?? first.ReceiverName, AccountantName = "Trần Kế Toán",
                    ManagerName = "Trần Ngọc Trí", CreatedByName = first.CreatedByName ?? "Hệ thống",
                    Note = first.Note, TotalQuantity = grp.Sum(x => x.Quantity), TotalAmount = grp.Sum(x => x.LineTotal)
                };
                context.InventoryVouchers.Add(voucher);
                await context.SaveChangesAsync();
                voucher.VoucherNumber = voucher.Id.ToString("D7");
                foreach (var tx in grp) { tx.VoucherId = voucher.Id; tx.VoucherNumber = voucher.VoucherNumber; }
            }

            foreach (var tx in unlinked.Where(t => t.ReferenceId == null))
            {
                var voucher = new InventoryVoucher
                {
                    Type = tx.Type, VoucherDate = tx.TransactionDate, WarehouseName = tx.WarehouseName ?? "Kho chính",
                    SupplierId = tx.SupplierId, PartnerName = tx.PartnerName,
                    DelivererName = tx.Type == "IN" ? (tx.PartnerName ?? "Nhà cung cấp") : (tx.CreatedByName ?? "Thủ kho"),
                    WarehouseKeeperName = "Nguyễn Văn Kho",
                    ReceiverName = tx.Type == "IN" ? (tx.CreatedByName ?? "Thủ kho") : (tx.PartnerName ?? "Người nhận"),
                    AccountantName = "Trần Kế Toán", ManagerName = "Trần Ngọc Trí",
                    CreatedByName = tx.CreatedByName ?? "Hệ thống", Note = tx.Note,
                    TotalQuantity = tx.Quantity, TotalAmount = tx.LineTotal
                };
                context.InventoryVouchers.Add(voucher);
                await context.SaveChangesAsync();
                voucher.VoucherNumber = voucher.Id.ToString("D7");
                tx.VoucherId = voucher.Id;
                tx.VoucherNumber = voucher.VoucherNumber;
            }
            await context.SaveChangesAsync();
        }

        private static InventoryTransaction BuildTx(int productId, string type, int qty, DateTime date, int? supplierId,
            decimal unitPrice, string createdBy, string note, string? partnerName = null, int? refId = null) => new()
        {
            ProductId = productId, Type = type, Quantity = qty, TransactionDate = date, ReferenceId = refId,
            SupplierId = supplierId, Unit = "Cái", UnitPrice = unitPrice, LineTotal = Math.Abs(qty) * unitPrice,
            WarehouseName = "Kho chính", PartnerName = partnerName, CreatedByName = createdBy, Note = note
        };

        private static Supplier ResolveSupplier(string sku, List<Supplier> s) =>
            sku.StartsWith("TECH-") ? s[0] : sku.StartsWith("AUD-") ? s[1] : sku.StartsWith("HOME-") ? s[2]
            : sku.StartsWith("KIT-") ? s[3] : sku.StartsWith("MAT-") ? (sku.Contains("SIKA") && s.Count > 13 ? s[13] : s[4])
            : sku.StartsWith("TOOL-") ? (sku.Contains("BOSCH") && s.Count > 12 ? s[12] : s[5])
            : sku.StartsWith("ELEC-") ? (sku.Contains("PHILIPS") && s.Count > 14 ? s[14] : s[6])
            : sku.StartsWith("NET-") ? s[7] : sku.StartsWith("SEC-") ? s[8] : sku.StartsWith("FUR-") ? s[9]
            : sku.StartsWith("FOOD-") ? s[10] : sku.StartsWith("STA-") ? s[11] : s[0];

        private static int ResolveInitialImportQty(string sku) => sku switch
        {
            "AUD-DALTON-15G" or "KIT-VITAMIX-E310" => 2,
            "AUD-JBL-CHG5" => 8,
            "HOME-DYSON-HP09" => 3,
            "TECH-MAC-M3" => 5,
            "SEC-HIK-4K" => 12,
            "TOOL-MAKITA-DHP" => 7,
            _ when sku.StartsWith("MAT-XMHATIEN") => 600,
            _ when sku.StartsWith("MAT-") => 120,
            _ when sku.StartsWith("ELEC-RANGDONG") || sku.StartsWith("ELEC-BINHMINH") => 300,
            _ when sku.StartsWith("ELEC-CADIVI") => 40,
            _ when sku.StartsWith("ELEC-") => 80,
            _ when sku.StartsWith("STA-DOUBLEA") || sku.StartsWith("STA-TLONG") => 150,
            _ when sku.StartsWith("STA-") => 100,
            _ when sku.StartsWith("FOOD-") => 80,
            _ when sku.StartsWith("FUR-PLASTIC") => 120,
            _ when sku.StartsWith("FUR-") => 25,
            _ when sku.StartsWith("TOOL-") => 40,
            _ when sku.StartsWith("SEC-") => 35,
            _ when sku.StartsWith("NET-AMP") || sku.StartsWith("NET-RJ45") => 80,
            _ when sku.StartsWith("NET-") => 30,
            _ when sku.StartsWith("KIT-") => 25,
            _ when sku.StartsWith("HOME-") => 20,
            _ when sku.StartsWith("AUD-") => 30,
            _ when sku.StartsWith("TECH-IP") || sku.StartsWith("TECH-MAC") => 25,
            _ => 40
        };
    }
}
