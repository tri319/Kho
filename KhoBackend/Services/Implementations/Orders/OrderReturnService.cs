using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Orders
{
    public sealed class OrderReturnService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;

        public OrderReturnService(AppDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<ServiceResult<List<OrderReturnDto>>> GetOrderReturnsAsync(int orderId)
        {
            var exists = await _context.Orders.AsNoTracking().AnyAsync(o => o.Id == orderId);
            if (!exists)
            {
                return ServiceResult<List<OrderReturnDto>>.Fail(404, "Đơn hàng không tồn tại.");
            }

            var returns = await _context.OrderReturns
                .AsNoTracking()
                .Include(r => r.Items)
                    .ThenInclude(i => i.Product)
                .Where(r => r.OrderId == orderId)
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .ToListAsync();

            return ServiceResult<List<OrderReturnDto>>.Ok(returns.Select(DtoMapper.ToOrderReturnDto).ToList());
        }

        public async Task<ServiceResult<OrderReturnDto>> CreateOrderReturnAsync(
            int orderId,
            CreateOrderReturnDto request,
            int? actorUserId,
            string actorEmail,
            string actorName)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Reason))
            {
                return ServiceResult<OrderReturnDto>.Fail(400, "Lý do hoàn trả hàng không được để trống.");
            }

            var reason = request.Reason.Trim();
            if (reason.Length > 500)
            {
                reason = reason[..500];
            }

            if (request.Items == null || request.Items.Count == 0)
            {
                return ServiceResult<OrderReturnDto>.Fail(400, "Phiếu hoàn trả phải chọn ít nhất 1 mặt hàng.");
            }

            foreach (var reqItem in request.Items)
            {
                if (reqItem.ProductId <= 0)
                    return ServiceResult<OrderReturnDto>.Fail(400, "Sản phẩm hoàn trả không hợp lệ.");
                if (reqItem.Quantity <= 0)
                    return ServiceResult<OrderReturnDto>.Fail(400, "Số lượng hoàn trả phải lớn hơn 0.");
            }

            var requestedByProduct = StockLockHelper.AggregateQuantitiesByProduct(
                request.Items.Select(i => (i.ProductId, i.Quantity)));

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var order = await StockLockHelper.LockOrderWithItemsAsync(_context, orderId);
                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderReturnDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    var currentStatus = OrderStateMachine.Normalize(order.Status);
                    if (currentStatus != "COMPLETED" && currentStatus != "SHIPPED")
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderReturnDto>.Fail(
                            400,
                            "Chỉ cho phép tạo phiếu hoàn trả khi đơn hàng đang ở trạng thái Đang giao (SHIPPED) hoặc Hoàn thành (COMPLETED).");
                    }

                    var customer = await StockLockHelper.LockCustomerAsync(_context, order.CustomerId);
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, requestedByProduct.Keys);

                    var orderedByProduct = new Dictionary<int, (int Qty, decimal UnitPrice)>();
                    foreach (var oi in order.OrderItems)
                    {
                        if (orderedByProduct.TryGetValue(oi.ProductId, out var curr))
                        {
                            var newQty = curr.Qty + oi.Quantity;
                            var weightedPrice = Math.Round((curr.UnitPrice * curr.Qty + oi.Price * oi.Quantity) / newQty, 2);
                            orderedByProduct[oi.ProductId] = (newQty, weightedPrice);
                        }
                        else
                        {
                            orderedByProduct[oi.ProductId] = (oi.Quantity, oi.Price);
                        }
                    }

                    var prevReturnedList = await _context.OrderReturnItems
                        .Where(ri => ri.OrderReturn!.OrderId == order.Id)
                        .GroupBy(ri => ri.ProductId)
                        .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                        .ToListAsync();
                    var prevReturnedByProduct = prevReturnedList.ToDictionary(x => x.ProductId, x => x.Qty);

                    foreach (var (productId, reqQty) in requestedByProduct)
                    {
                        if (!orderedByProduct.TryGetValue(productId, out var orderedInfo))
                        {
                            throw new AppException(400, $"Sản phẩm ID {productId} không nằm trong đơn hàng gốc #{order.Id}.");
                        }

                        var alreadyReturned = prevReturnedByProduct.GetValueOrDefault(productId, 0);
                        if (alreadyReturned + reqQty > orderedInfo.Qty)
                        {
                            var prodName = lockedProducts.TryGetValue(productId, out var p) ? p.Name : $"#{productId}";
                            throw new AppException(
                                400,
                                $"Số lượng hoàn trả cho '{prodName}' vượt quá số lượng đã mua (Đã đặt: {orderedInfo.Qty}, Đã hoàn trước: {alreadyReturned}, Yêu cầu hoàn: {reqQty}).");
                        }
                    }

                    var now = DateTime.UtcNow;
                    var processorName = string.IsNullOrWhiteSpace(actorName) ? actorEmail : actorName.Trim();
                    if (processorName.Length > 150) processorName = processorName[..150];

                    var returnCode = $"RET-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

                    var returnItems = new List<OrderReturnItem>(request.Items.Count);
                    decimal totalRefundAmount = 0m;
                    var restockByProduct = new SortedDictionary<int, int>();
                    var unitPriceByProduct = new Dictionary<int, decimal>();

                    foreach (var reqItem in request.Items)
                    {
                        var unitPrice = orderedByProduct[reqItem.ProductId].UnitPrice;
                        totalRefundAmount += unitPrice * reqItem.Quantity;
                        unitPriceByProduct[reqItem.ProductId] = unitPrice;

                        returnItems.Add(new OrderReturnItem
                        {
                            ProductId = reqItem.ProductId,
                            Quantity = reqItem.Quantity,
                            UnitPrice = unitPrice,
                            RestockToInventory = reqItem.RestockToInventory
                        });

                        if (reqItem.RestockToInventory)
                        {
                            restockByProduct[reqItem.ProductId] =
                                restockByProduct.GetValueOrDefault(reqItem.ProductId, 0) + reqItem.Quantity;
                        }
                    }

                    var orderReturn = new OrderReturn
                    {
                        ReturnCode = returnCode,
                        OrderId = order.Id,
                        Reason = reason,
                        TotalRefundAmount = totalRefundAmount,
                        RefundedCashAmount = 0m,
                        ProcessedByUserId = actorUserId,
                        ProcessedByUsername = processorName,
                        CreatedAt = now,
                        Items = returnItems
                    };

                    _context.OrderReturns.Add(orderReturn);
                    await _context.SaveChangesAsync();

                    if (restockByProduct.Count > 0)
                    {
                        var restockVoucher = new InventoryVoucher
                        {
                            Type = "IN",
                            VoucherDate = now,
                            WarehouseName = "Kho chính",
                            PartnerName = customer?.Name,
                            DelivererName = customer?.Name ?? "Khách hàng",
                            WarehouseKeeperName = processorName,
                            CreatedByName = processorName,
                            Note = $"Nhập kho hoàn trả {returnCode} (Đơn #{order.Id}): {reason}",
                            TotalQuantity = restockByProduct.Values.Sum(),
                            TotalAmount = restockByProduct.Sum(kv => unitPriceByProduct[kv.Key] * kv.Value)
                        };
                        _context.InventoryVouchers.Add(restockVoucher);
                        await _context.SaveChangesAsync();
                        restockVoucher.VoucherNumber = restockVoucher.Id.ToString("D7");

                        foreach (var (productId, restockQty) in restockByProduct)
                        {
                            var prod = lockedProducts[productId];
                            prod.StockQuantity += restockQty;
                            await ProductBatchHelper.RestockToBatchesAsync(_context, prod, restockQty, now);

                            _context.InventoryTransactions.Add(new InventoryTransaction
                            {
                                ProductId = productId,
                                Type = "IN",
                                Quantity = restockQty,
                                TransactionDate = now,
                                ReferenceId = order.Id,
                                ReferenceType = "ORDER_RETURN",
                                VoucherId = restockVoucher.Id,
                                VoucherNumber = restockVoucher.VoucherNumber,
                                Unit = "Cái",
                                UnitPrice = unitPriceByProduct[productId],
                                LineTotal = unitPriceByProduct[productId] * restockQty,
                                WarehouseName = restockVoucher.WarehouseName,
                                PartnerName = restockVoucher.PartnerName,
                                DelivererName = restockVoucher.DelivererName,
                                WarehouseKeeperName = processorName,
                                CreatedByName = processorName,
                                Note = $"Hoàn trả hàng ({returnCode}): {reason}"
                            });
                        }
                    }

                    // Kiểm tra & tự động kết chuyển hoàn tiền âm vào Sổ cái OrderPayments nếu PaidAmount > NetTotal
                    var cumulativeReturns = await _context.OrderReturns
                        .Where(r => r.OrderId == order.Id)
                        .SumAsync(r => (decimal?)r.TotalRefundAmount) ?? 0m;

                    var netTotal = Math.Max(0m, order.TotalAmount - cumulativeReturns);
                    var currentPaid = await _context.OrderPayments
                        .Where(p => p.OrderId == order.Id)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0m;

                    decimal refundedCashAmount = 0m;
                    if (currentPaid > netTotal)
                    {
                        refundedCashAmount = currentPaid - netTotal;
                        orderReturn.RefundedCashAmount = refundedCashAmount;

                        _context.OrderPayments.Add(new OrderPayment
                        {
                            OrderId = order.Id,
                            Amount = -refundedCashAmount,
                            PaymentMethod = "Refund",
                            ReferenceCode = returnCode,
                            Note = $"Hoàn tiền tự động do hoàn trả {returnCode}: {reason}",
                            CollectedByUserId = actorUserId,
                            CollectedByUsername = processorName,
                            CreatedAt = now
                        });
                        await _context.SaveChangesAsync();

                        order.PaidAmount = await _context.OrderPayments
                            .Where(p => p.OrderId == order.Id)
                            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                    }
                    else
                    {
                        order.PaidAmount = currentPaid;
                    }

                    if (customer != null)
                    {
                        customer.TotalPurchased = Math.Max(0m, customer.TotalPurchased - totalRefundAmount);
                    }

                    var itemSummary = string.Join(", ", requestedByProduct.Select(kv =>
                    {
                        var sku = lockedProducts.TryGetValue(kv.Key, out var p) ? p.Sku : $"#{kv.Key}";
                        var restocked = restockByProduct.GetValueOrDefault(kv.Key, 0);
                        return $"[{sku}: trả {kv.Value} (nhập kho {restocked})]";
                    }));

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        "RETURN_ORDER_PARTIAL",
                        "Order",
                        order.Id,
                        $"Hoàn trả {returnCode} (Đơn #{order.Id}): {itemSummary} | Giảm trừ đơn: {totalRefundAmount:N0}đ | Hoàn tiền sổ cái: {refundedCashAmount:N0}đ | Lý do: {reason}");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();
                    KhoTelemetry.RecordOrderReturned();

                    var saved = await _context.OrderReturns
                        .AsNoTracking()
                        .Include(r => r.Items)
                            .ThenInclude(i => i.Product)
                        .FirstAsync(r => r.Id == orderReturn.Id);

                    return ServiceResult<OrderReturnDto>.Created(DtoMapper.ToOrderReturnDto(saved));
                }
                catch (AppException ex)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<OrderReturnDto>.Fail(ex.StatusCode, ex.PublicMessage);
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    KhoTelemetry.RecordStockLockConflict();
                    return ServiceResult<OrderReturnDto>.Fail(400, "Không thể tạo phiếu hoàn trả do vi phạm ràng buộc dữ liệu.");
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
        }
    }
}
