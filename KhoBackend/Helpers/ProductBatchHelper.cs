using System.Data;
using KhoBackend.Data;
using KhoBackend.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Helpers
{
    /// <summary>
    /// Helper quản lý tồn kho theo Lô & Hạn sử dụng (ProductBatches) chuẩn FEFO (First-Expired, First-Out).
    /// Tương thích ngược hoàn toàn với các sản phẩm cũ chưa chia lô (chỉ trừ/cộng trên bảng Products).
    /// </summary>
    public static class ProductBatchHelper
    {
        public static async Task ImportToBatchAsync(
            AppDbContext context,
            Product product,
            int quantity,
            decimal unitCost,
            string? batchNumber,
            DateTime? manufacturingDate,
            DateTime? expiryDate,
            DateTime txDate,
            CancellationToken cancellationToken = default)
        {
            if (quantity <= 0) return;

            var lotCode = string.IsNullOrWhiteSpace(batchNumber)
                ? $"LOT-{txDate:yyyyMMdd}"
                : batchNumber.Trim();
            if (lotCode.Length > 64) lotCode = lotCode[..64];

            var normalizedExpiry = expiryDate?.Date;
            var normalizedMfg = manufacturingDate?.Date;

            var batches = await LockProductBatchesAsync(context, product.Id, cancellationToken);
            var matching = batches.FirstOrDefault(b =>
                string.Equals(b.BatchNumber, lotCode, StringComparison.OrdinalIgnoreCase) &&
                b.ExpiryDate?.Date == normalizedExpiry);

            if (matching != null)
            {
                matching.Quantity += quantity;
                matching.InitialQuantity += quantity;
                if (unitCost > 0m) matching.UnitCost = unitCost;
                if (normalizedMfg.HasValue && !matching.ManufacturingDate.HasValue)
                {
                    matching.ManufacturingDate = normalizedMfg;
                }
            }
            else
            {
                var createdBatch = new ProductBatch
                {
                    ProductId = product.Id,
                    BatchNumber = lotCode,
                    ManufacturingDate = normalizedMfg,
                    ExpiryDate = normalizedExpiry,
                    Quantity = quantity,
                    InitialQuantity = quantity,
                    UnitCost = unitCost > 0m ? unitCost : product.CostPrice,
                    CreatedAt = txDate
                };
                context.ProductBatches.Add(createdBatch);
                batches.Add(createdBatch);
            }

            SyncProductEarliestExpiry(product, batches);
        }

        public static async Task DeductFefoBatchesAsync(
            AppDbContext context,
            Product product,
            int quantity,
            CancellationToken cancellationToken = default)
        {
            if (quantity <= 0) return;

            var batches = await LockProductBatchesAsync(context, product.Id, cancellationToken);
            if (batches.Count == 0)
            {
                return;
            }

            var activeFefo = batches
                .Where(b => b.Quantity > 0)
                .OrderBy(b => b.ExpiryDate.HasValue ? 0 : 1)
                .ThenBy(b => b.ExpiryDate)
                .ThenBy(b => b.CreatedAt)
                .ThenBy(b => b.Id)
                .ToList();

            if (activeFefo.Count == 0)
            {
                return;
            }

            int remaining = quantity;
            foreach (var batch in activeFefo)
            {
                if (remaining <= 0) break;
                int take = Math.Min(batch.Quantity, remaining);
                batch.Quantity -= take;
                remaining -= take;
            }

            SyncProductEarliestExpiry(product, batches);
        }

        public static async Task RestockToBatchesAsync(
            AppDbContext context,
            Product product,
            int quantity,
            DateTime txDate,
            CancellationToken cancellationToken = default)
        {
            if (quantity <= 0) return;

            var batches = await LockProductBatchesAsync(context, product.Id, cancellationToken);
            if (batches.Count == 0)
            {
                return;
            }

            int remaining = quantity;

            // Hoàn vào các lô đã xuất trước đó (Quantity < InitialQuantity) theo thứ tự mới xuất gần nhất / hết hạn sớm
            var deficitBatches = batches
                .Where(b => b.Quantity < b.InitialQuantity)
                .OrderBy(b => b.ExpiryDate.HasValue ? 0 : 1)
                .ThenBy(b => b.ExpiryDate)
                .ThenBy(b => b.Id)
                .ToList();

            foreach (var batch in deficitBatches)
            {
                if (remaining <= 0) break;
                int capacity = batch.InitialQuantity - batch.Quantity;
                int restore = Math.Min(capacity, remaining);
                batch.Quantity += restore;
                remaining -= restore;
            }

            if (remaining > 0)
            {
                // Nếu vẫn còn dư, cộng vào lô mới nhất của sản phẩm
                var latest = batches
                    .OrderByDescending(b => b.CreatedAt)
                    .ThenByDescending(b => b.Id)
                    .First();
                latest.Quantity += remaining;
                latest.InitialQuantity += remaining;
            }

            SyncProductEarliestExpiry(product, batches);
        }

        private static async Task<List<ProductBatch>> LockProductBatchesAsync(
            AppDbContext context,
            int productId,
            CancellationToken cancellationToken)
        {
            foreach (var entry in context.ChangeTracker.Entries<ProductBatch>().ToList())
            {
                if (entry.Entity.ProductId == productId && entry.State != EntityState.Added)
                {
                    entry.State = EntityState.Detached;
                }
            }

            var param = new SqlParameter("@p0", SqlDbType.Int) { Value = productId };
            var trackedFromDb = await context.ProductBatches
                .FromSqlRaw("SELECT * FROM [ProductBatches] WITH (UPDLOCK, ROWLOCK) WHERE [ProductId] = @p0 ORDER BY [Id] ASC", param)
                .AsTracking()
                .ToListAsync(cancellationToken);

            // Include any Added (unsaved within current transaction) batches for this product
            var pendingAdded = context.ChangeTracker.Entries<ProductBatch>()
                .Where(e => e.State == EntityState.Added && e.Entity.ProductId == productId)
                .Select(e => e.Entity)
                .ToList();

            if (pendingAdded.Count > 0)
            {
                trackedFromDb.AddRange(pendingAdded);
            }

            return trackedFromDb;
        }

        private static void SyncProductEarliestExpiry(Product product, List<ProductBatch> allProductBatches)
        {
            var earliestActiveExpiry = allProductBatches
                .Where(b => b.Quantity > 0 && b.ExpiryDate.HasValue)
                .OrderBy(b => b.ExpiryDate!.Value)
                .Select(b => b.ExpiryDate)
                .FirstOrDefault();

            if (earliestActiveExpiry.HasValue)
            {
                product.ExpiryDate = earliestActiveExpiry.Value;
                return;
            }

            bool hasActiveBatches = allProductBatches.Any(b => b.Quantity > 0);
            bool everHadDatedBatches = allProductBatches.Any(b => b.ExpiryDate.HasValue);

            if (hasActiveBatches && everHadDatedBatches)
            {
                // Tất cả lô có hạn dùng đã bán hết, chỉ còn lô không hạn dùng
                product.ExpiryDate = null;
            }
            else if (!hasActiveBatches && everHadDatedBatches)
            {
                // Toàn bộ lô đã xuất hết (tồn = 0), xóa nhãn hạn dùng cũ để tránh báo hết hạn giả
                product.ExpiryDate = null;
            }
        }
    }
}
