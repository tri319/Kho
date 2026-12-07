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

        public static async Task CreateRestoreVoucherForOrderAsync(
            AppDbContext context,
            Order order,
            string? customerName,
            IReadOnlyDictionary<int, Product> lockedProducts,
            string actorName,
            string note,
            string referenceType = "ORDER")
        {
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
                TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                TotalAmount = order.OrderItems.Sum(i => i.Price * i.Quantity)
            };
            context.InventoryVouchers.Add(restoreVoucher);
            await context.SaveChangesAsync();
            restoreVoucher.VoucherNumber = restoreVoucher.Id.ToString("D7");

            foreach (var item in order.OrderItems)
            {
                if (lockedProducts.TryGetValue(item.ProductId, out var prod))
                {
                    prod.StockQuantity += item.Quantity;
                    await KhoBackend.Helpers.ProductBatchHelper.RestockToBatchesAsync(context, prod, item.Quantity, restoreVoucher.VoucherDate);
                }

                context.InventoryTransactions.Add(new InventoryTransaction
                {
                    ProductId = item.ProductId,
                    Type = "IN",
                    Quantity = item.Quantity,
                    TransactionDate = restoreVoucher.VoucherDate,
                    ReferenceId = order.Id,
                    ReferenceType = referenceType,
                    VoucherId = restoreVoucher.Id,
                    VoucherNumber = restoreVoucher.VoucherNumber,
                    Unit = "Cái",
                    UnitPrice = item.Price,
                    LineTotal = item.Price * item.Quantity,
                    WarehouseName = restoreVoucher.WarehouseName,
                    PartnerName = restoreVoucher.PartnerName,
                    CreatedByName = actorName,
                    Note = note
                });
            }
        }
    }
}
