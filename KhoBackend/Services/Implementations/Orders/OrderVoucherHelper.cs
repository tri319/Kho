using KhoBackend.Data;
using KhoBackend.Models;

namespace KhoBackend.Services.Implementations.Orders
{
    internal static class OrderVoucherHelper
    {
        public static async Task CreateExportVoucherForOrderAsync(
            AppDbContext context,
            Order order,
            int customerId,
            string? partnerName,
            string actorName,
            string note)
        {
            var exportVoucher = new InventoryVoucher
            {
                Type = "OUT",
                VoucherDate = DateTime.UtcNow,
                WarehouseName = "Kho chính",
                CustomerId = customerId,
                PartnerName = partnerName,
                DelivererName = actorName,
                WarehouseKeeperName = actorName,
                ReceiverName = partnerName,
                CreatedByName = actorName,
                Note = note,
                TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                TotalAmount = order.TotalAmount
            };
            context.InventoryVouchers.Add(exportVoucher);
            await context.SaveChangesAsync();
            exportVoucher.VoucherNumber = exportVoucher.Id.ToString("D7");

            foreach (var item in order.OrderItems)
            {
                context.InventoryTransactions.Add(new InventoryTransaction
                {
                    ProductId = item.ProductId,
                    Type = "OUT",
                    Quantity = item.Quantity,
                    TransactionDate = exportVoucher.VoucherDate,
                    ReferenceId = order.Id,
                    ReferenceType = "ORDER",
                    VoucherId = exportVoucher.Id,
                    VoucherNumber = exportVoucher.VoucherNumber,
                    Unit = "Cái",
                    UnitPrice = item.Price,
                    LineTotal = item.Price * item.Quantity,
                    WarehouseName = exportVoucher.WarehouseName,
                    PartnerName = partnerName,
                    DelivererName = actorName,
                    WarehouseKeeperName = actorName,
                    ReceiverName = partnerName,
                    CreatedByName = actorName,
                    Note = note
                });
            }
        }

        public static async Task<int> CreateRestoreVoucherForOrderAsync(
            AppDbContext context,
            Order order,
            string? customerName,
            IReadOnlyDictionary<int, Product> lockedProducts,
            string actorName,
            string note,
            string referenceType = "ORDER",
            IReadOnlyDictionary<int, int>? alreadyReturnedByProduct = null)
        {
            var remainingToSkip = alreadyReturnedByProduct != null
                ? new Dictionary<int, int>(alreadyReturnedByProduct)
                : new Dictionary<int, int>();

            var restoreLines = new List<(int ProductId, int Quantity, decimal Price)>();
            foreach (var item in order.OrderItems)
            {
                var skipQty = remainingToSkip.GetValueOrDefault(item.ProductId, 0);
                var deductedSkip = Math.Min(skipQty, item.Quantity);
                if (deductedSkip > 0)
                {
                    remainingToSkip[item.ProductId] = skipQty - deductedSkip;
                }

                var qtyToRestore = item.Quantity - deductedSkip;
                if (qtyToRestore > 0)
                {
                    restoreLines.Add((item.ProductId, qtyToRestore, item.Price));
                }
            }

            if (restoreLines.Count == 0)
            {
                return 0;
            }

            var totalQty = restoreLines.Sum(l => l.Quantity);
            var totalAmount = restoreLines.Sum(l => l.Price * l.Quantity);

            var restoreVoucher = new InventoryVoucher
            {
                Type = "IN",
                VoucherDate = DateTime.UtcNow,
                WarehouseName = "Kho chính",
                PartnerName = customerName,
                DelivererName = customerName ?? "Khách hàng",
                WarehouseKeeperName = actorName,
                CreatedByName = actorName,
                Note = note,
                TotalQuantity = totalQty,
                TotalAmount = totalAmount
            };
            context.InventoryVouchers.Add(restoreVoucher);
            await context.SaveChangesAsync();
            restoreVoucher.VoucherNumber = restoreVoucher.Id.ToString("D7");

            foreach (var line in restoreLines)
            {
                if (lockedProducts.TryGetValue(line.ProductId, out var prod))
                {
                    prod.StockQuantity += line.Quantity;
                    await KhoBackend.Helpers.ProductBatchHelper.RestockToBatchesAsync(context, prod, line.Quantity, restoreVoucher.VoucherDate);
                }

                context.InventoryTransactions.Add(new InventoryTransaction
                {
                    ProductId = line.ProductId,
                    Type = "IN",
                    Quantity = line.Quantity,
                    TransactionDate = restoreVoucher.VoucherDate,
                    ReferenceId = order.Id,
                    ReferenceType = referenceType,
                    VoucherId = restoreVoucher.Id,
                    VoucherNumber = restoreVoucher.VoucherNumber,
                    Unit = "Cái",
                    UnitPrice = line.Price,
                    LineTotal = line.Price * line.Quantity,
                    WarehouseName = restoreVoucher.WarehouseName,
                    PartnerName = restoreVoucher.PartnerName,
                    CreatedByName = actorName,
                    Note = note
                });
            }

            return totalQty;
        }
    }
}
