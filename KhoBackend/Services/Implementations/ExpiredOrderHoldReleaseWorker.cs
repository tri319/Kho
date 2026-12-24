using System.Data;
using KhoBackend.Data;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class ExpiredOrderHoldReleaseWorker : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(30);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ExpiredOrderHoldReleaseWorker> _logger;

        public ExpiredOrderHoldReleaseWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<ExpiredOrderHoldReleaseWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.Delay(InitialDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            using var timer = new PeriodicTimer(CheckInterval);
            do
            {
                try
                {
                    var released = await ReleaseExpiredHoldsAsync(stoppingToken);
                    if (released > 0)
                    {
                        _logger.LogInformation("ExpiredOrderHoldReleaseWorker released {Count} expired PENDING orders.", released);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error while releasing expired PENDING order holds.");
                }
            }
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken));
        }

        public async Task<int> ReleaseExpiredHoldsAsync(CancellationToken cancellationToken = default)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auditLogService = scope.ServiceProvider.GetRequiredService<IAuditLogService>();

            var nowUtc = DateTime.UtcNow;
            var expiredOrderIds = await db.Orders
                .AsNoTracking()
                .Where(o => o.Status == "PENDING"
                            && o.PaidAmount == 0m
                            && o.HoldExpiresAt != null
                            && o.HoldExpiresAt <= nowUtc)
                .OrderBy(o => o.Id)
                .Select(o => o.Id)
                .Take(100)
                .ToListAsync(cancellationToken);

            if (expiredOrderIds.Count == 0)
            {
                return 0;
            }

            int releasedCount = 0;

            foreach (var orderId in expiredOrderIds)
            {
                try
                {
                    var strategy = db.Database.CreateExecutionStrategy();
                    var released = await strategy.ExecuteAsync(async () =>
                    {
                        db.ChangeTracker.Clear();
                        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
                        try
                        {
                            var order = await StockLockHelper.LockOrderWithItemsAsync(db, orderId, cancellationToken);
                            if (order == null ||
                                !string.Equals(order.Status, "PENDING", StringComparison.OrdinalIgnoreCase) ||
                                order.PaidAmount > 0m ||
                                !order.HoldExpiresAt.HasValue ||
                                order.HoldExpiresAt.Value > DateTime.UtcNow)
                            {
                                await tx.RollbackAsync(cancellationToken);
                                return false;
                            }

                            var customer = await StockLockHelper.LockCustomerAsync(db, order.CustomerId, cancellationToken);
                            var productIds = order.OrderItems.Select(i => i.ProductId).ToList();
                            var lockedProducts = await StockLockHelper.LockProductsAsync(db, productIds, cancellationToken);

                            bool hasExportTx = await db.InventoryTransactions
                                .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "OUT" &&
                                               (t.ReferenceType == null || t.ReferenceType == "ORDER"), cancellationToken);
                            bool hasRestoreTx = await db.InventoryTransactions
                                .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "IN" &&
                                               (t.ReferenceType == null || t.ReferenceType == "ORDER" || t.ReferenceType == "EXPIRED_HOLD"), cancellationToken);

                            if (hasExportTx && !hasRestoreTx && order.OrderItems.Count > 0)
                            {
                                var restoreVoucher = new InventoryVoucher
                                {
                                    Type = "IN",
                                    VoucherDate = DateTime.UtcNow,
                                    WarehouseName = "Kho chính",
                                    PartnerName = customer?.Name,
                                    DelivererName = customer?.Name ?? "Khách hàng",
                                    WarehouseKeeperName = "Hệ thống tự động",
                                    CreatedByName = "Hệ thống tự động",
                                    Note = $"Tự động nhả giữ tồn do đơn hàng #{order.Id} quá hạn xử lý",
                                    TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                                    TotalAmount = order.OrderItems.Sum(i => i.Price * i.Quantity)
                                };
                                db.InventoryVouchers.Add(restoreVoucher);
                                await db.SaveChangesAsync(cancellationToken);
                                restoreVoucher.VoucherNumber = restoreVoucher.Id.ToString("D7");

                                foreach (var item in order.OrderItems)
                                {
                                    if (lockedProducts.TryGetValue(item.ProductId, out var prod))
                                    {
                                        prod.StockQuantity += item.Quantity;
                                        await ProductBatchHelper.RestockToBatchesAsync(db, prod, item.Quantity, restoreVoucher.VoucherDate, cancellationToken);
                                    }

                                    db.InventoryTransactions.Add(new InventoryTransaction
                                    {
                                        ProductId = item.ProductId,
                                        Type = "IN",
                                        Quantity = item.Quantity,
                                        TransactionDate = restoreVoucher.VoucherDate,
                                        ReferenceId = order.Id,
                                        ReferenceType = "EXPIRED_HOLD",
                                        VoucherId = restoreVoucher.Id,
                                        VoucherNumber = restoreVoucher.VoucherNumber,
                                        Unit = "Cái",
                                        UnitPrice = item.Price,
                                        LineTotal = item.Price * item.Quantity,
                                        WarehouseName = restoreVoucher.WarehouseName,
                                        PartnerName = restoreVoucher.PartnerName,
                                        CreatedByName = "Hệ thống tự động",
                                        Note = restoreVoucher.Note
                                    });
                                }
                            }

                            order.Status = "CANCELLED";
                            order.HoldExpiresAt = null;

                            auditLogService.AddLog(
                                "system@khoxr.local",
                                "Hệ thống tự động",
                                "EXPIRE_ORDER_HOLD",
                                "Order",
                                order.Id,
                                $"Tự động hủy đơn PENDING #{order.Id} quá hạn giữ tồn và hoàn trả tồn kho (ReferenceType=EXPIRED_HOLD).");

                            await db.SaveChangesAsync(cancellationToken);
                            await tx.CommitAsync(cancellationToken);
                            return true;
                        }
                        catch
                        {
                            await tx.RollbackAsync(cancellationToken);
                            throw;
                        }
                    });

                    if (released)
                    {
                        releasedCount++;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "ExpiredOrderHoldReleaseWorker failed releasing order #{OrderId}; continuing batch.", orderId);
                }
            }

            return releasedCount;
        }
    }
}
