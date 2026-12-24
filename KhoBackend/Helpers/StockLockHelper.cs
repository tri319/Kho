using System.Data;
using KhoBackend.Data;
using KhoBackend.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Helpers
{
    /// <summary>
    /// Helper khóa dòng chủ động (Pessimistic Locking) bằng SQL Server UPDLOCK, ROWLOCK
    /// theo thứ tự khóa xác định (Deterministic Lock Ordering) nhằm chống Overselling,
    /// Lost Update và Deadlock AB-BA trong giao dịch đồng thời.
    /// </summary>
    public static class StockLockHelper
    {
        private const int SqlParamBatchSize = 1000;
        public const int MaxAggregatedAbsoluteQuantity = 1_000_000;

        /// <summary>
        /// Cộng dồn tổng số lượng biến động theo từng ProductId bằng số nguyên 64-bit có kiểm soát tràn số
        /// và giới hạn nghiệp vụ nhằm ngăn lỗi integer overflow khi client gửi nhiều dòng trùng mã hàng.
        /// </summary>
        public static SortedDictionary<int, int> AggregateQuantitiesByProduct(IEnumerable<(int ProductId, int Quantity)> lines)
        {
            var totals = new SortedDictionary<int, long>();
            foreach (var (productId, quantity) in lines)
            {
                if (quantity == int.MinValue)
                {
                    throw new AppException(400, $"Số lượng của sản phẩm ID {productId} vượt quá giới hạn cho phép.");
                }

                long next = totals.TryGetValue(productId, out var current)
                    ? checked(current + quantity)
                    : quantity;

                if (next > MaxAggregatedAbsoluteQuantity || next < -MaxAggregatedAbsoluteQuantity)
                {
                    throw new AppException(400, $"Tổng số lượng của sản phẩm ID {productId} vượt quá giới hạn cho phép (±{MaxAggregatedAbsoluteQuantity:N0}).");
                }

                totals[productId] = next;
            }

            var aggregated = new SortedDictionary<int, int>();
            foreach (var (productId, total) in totals)
            {
                aggregated[productId] = (int)total;
            }
            return aggregated;
        }

        /// <summary>
        /// Khóa bản ghi Product theo thứ tự Id tăng dần bằng gợi ý SQL Server WITH (UPDLOCK, ROWLOCK)
        /// trong transaction ReadCommitted đang mở và đảm bảo EF Core track bản ghi mới nhất từ DB.
        /// </summary>
        public static async Task<Dictionary<int, Product>> LockProductsAsync(
            AppDbContext context,
            IEnumerable<int> productIds,
            CancellationToken cancellationToken = default)
        {
            var sortedIds = productIds
                .Where(id => id > 0)
                .Distinct()
                .OrderBy(id => id)
                .ToList();

            var locked = new Dictionary<int, Product>(sortedIds.Count);
            if (sortedIds.Count == 0)
            {
                return locked;
            }

            // Gỡ các thực thể Product cũ đang cached ở ChangeTracker để FromSqlRaw nạp lại
            // đúng StockQuantity và RowVersion mới nhất sau khi nhận khóa UPDLOCK từ SQL Server.
            var sortedIdSet = sortedIds.ToHashSet();
            foreach (var entry in context.ChangeTracker.Entries<Product>().ToList())
            {
                if (sortedIdSet.Contains(entry.Entity.Id))
                {
                    entry.State = EntityState.Detached;
                }
            }

            for (int offset = 0; offset < sortedIds.Count; offset += SqlParamBatchSize)
            {
                var batch = sortedIds.Skip(offset).Take(SqlParamBatchSize).ToList();
                var placeholders = new string[batch.Count];
                var parameters = new object[batch.Count];

                for (int i = 0; i < batch.Count; i++)
                {
                    var paramName = $"@p{i}";
                    placeholders[i] = paramName;
                    parameters[i] = new SqlParameter(paramName, SqlDbType.Int) { Value = batch[i] };
                }

                var sql = $"SELECT * FROM [Products] WITH (UPDLOCK, ROWLOCK) WHERE [Id] IN ({string.Join(", ", placeholders)}) ORDER BY [Id] ASC";

                var products = await context.Products
                    .FromSqlRaw(sql, parameters)
                    .AsTracking()
                    .ToListAsync(cancellationToken);

                foreach (var product in products)
                {
                    locked[product.Id] = product;
                }
            }

            return locked;
        }

        /// <summary>
        /// Khóa dòng Order bằng WITH (UPDLOCK, ROWLOCK) trước khi kiểm tra trạng thái
        /// và thực hiện chuyển trạng thái / hoàn kho, chống hoàn kho kép (Double-Refund Race).
        /// </summary>
        public static async Task<Order?> LockOrderWithItemsAsync(
            AppDbContext context,
            int orderId,
            CancellationToken cancellationToken = default)
        {
            foreach (var entry in context.ChangeTracker.Entries<Order>().ToList())
            {
                if (entry.Entity.Id == orderId)
                {
                    entry.State = EntityState.Detached;
                }
            }

            var param = new SqlParameter("@p0", SqlDbType.Int) { Value = orderId };
            var order = await context.Orders
                .FromSqlRaw("SELECT * FROM [Orders] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = @p0", param)
                .AsTracking()
                .FirstOrDefaultAsync(cancellationToken);

            if (order == null)
            {
                return null;
            }

            await context.Entry(order)
                .Collection(o => o.OrderItems)
                .LoadAsync(cancellationToken);

            return order;
        }

        /// <summary>
        /// Khóa dòng Customer bằng WITH (UPDLOCK, ROWLOCK) để cộng/trừ TotalPurchased an toàn đồng thời.
        /// Luôn gọi trước LockProductsAsync để duy trì thứ tự khóa nhất quán (Customer -> Product).
        /// </summary>
        public static async Task<Customer?> LockCustomerAsync(
            AppDbContext context,
            int customerId,
            CancellationToken cancellationToken = default)
        {
            foreach (var entry in context.ChangeTracker.Entries<Customer>().ToList())
            {
                if (entry.Entity.Id == customerId)
                {
                    entry.State = EntityState.Detached;
                }
            }

            var param = new SqlParameter("@p0", SqlDbType.Int) { Value = customerId };
            return await context.Customers
                .FromSqlRaw("SELECT * FROM [Customers] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = @p0", param)
                .AsTracking()
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}
