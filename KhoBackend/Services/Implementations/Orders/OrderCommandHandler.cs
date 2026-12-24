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
    internal sealed class OrderCommandHandler
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;
        private readonly OrderQueryHandler _queryHandler;
        private readonly int _pendingHoldHours;

        public OrderCommandHandler(
            AppDbContext context,
            IAuditLogService auditLogService,
            OrderQueryHandler queryHandler,
            int pendingHoldHours)
        {
            _context = context;
            _auditLogService = auditLogService;
            _queryHandler = queryHandler;
            _pendingHoldHours = pendingHoldHours;
        }

        public async Task<ServiceResult<OrderDto>> CreateOrderAsync(
            CreateOrderDto request,
            string actorEmail,
            string actorName,
            int? actorUserId)
        {
            if (request.OrderItems == null || !request.OrderItems.Any())
                return ServiceResult<OrderDto>.Fail(400, "Đơn hàng phải có ít nhất một sản phẩm.");

            var effectiveInitialPaid = request.InitialPaidAmount ?? request.PaidAmount;
            if (effectiveInitialPaid < 0m)
                return ServiceResult<OrderDto>.Fail(400, "Số tiền thanh toán ban đầu không được âm.");

            var normalizedStatus = string.IsNullOrWhiteSpace(request.Status)
                ? "COMPLETED"
                : OrderStateMachine.Normalize(request.Status);

            if (normalizedStatus == "CANCELLED")
                return ServiceResult<OrderDto>.Fail(400, "Không thể tạo đơn hàng mới ở trạng thái Đã hủy.");

            if (!OrderStateMachine.ValidStatuses.Contains(normalizedStatus))
                return ServiceResult<OrderDto>.Fail(400, $"Trạng thái đơn '{request.Status}' không hợp lệ.");

            foreach (var itemReq in request.OrderItems)
            {
                if (itemReq.ProductId <= 0)
                    return ServiceResult<OrderDto>.Fail(400, $"Sản phẩm ID {itemReq.ProductId} không hợp lệ.");
                if (itemReq.Quantity <= 0)
                    return ServiceResult<OrderDto>.Fail(400, "Số lượng đặt mua phải lớn hơn 0.");
            }

            var aggregatedQuantities = StockLockHelper.AggregateQuantitiesByProduct(
                request.OrderItems.Select(i => (i.ProductId, i.Quantity)));

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var customer = await StockLockHelper.LockCustomerAsync(_context, request.CustomerId);
                    if (customer == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Khách hàng không tồn tại trong hệ thống.");
                    }

                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, aggregatedQuantities.Keys);
                    foreach (var (productId, totalRequestedQty) in aggregatedQuantities)
                    {
                        if (!lockedProducts.TryGetValue(productId, out var product))
                        {
                            await dbTransaction.RollbackAsync();
                            return ServiceResult<OrderDto>.Fail(400, $"Sản phẩm ID {productId} không tồn tại.");
                        }
                        if (product.StockQuantity < totalRequestedQty)
                        {
                            await dbTransaction.RollbackAsync();
                            KhoTelemetry.RecordStockLockConflict();
                            return ServiceResult<OrderDto>.Fail(400,
                                $"Sản phẩm '{product.Name}' không đủ số lượng tồn kho (Tồn kho: {product.StockQuantity}, Cần bán: {totalRequestedQty}).");
                        }
                        product.StockQuantity -= totalRequestedQty;
                        await ProductBatchHelper.DeductFefoBatchesAsync(_context, product, totalRequestedQty);
                    }

                    decimal calculatedTotal = 0m;
                    var orderItems = new List<OrderItem>(request.OrderItems.Count);
                    foreach (var itemReq in request.OrderItems)
                    {
                        var product = lockedProducts[itemReq.ProductId];
                        var unitPrice = product.Price;
                        var costPrice = product.CostPrice > 0m ? product.CostPrice : Math.Round(unitPrice * 0.78m, 2);
                        calculatedTotal += unitPrice * itemReq.Quantity;

                        orderItems.Add(new OrderItem
                        {
                            ProductId = itemReq.ProductId,
                            Quantity = itemReq.Quantity,
                            Price = unitPrice,
                            CostPrice = costPrice
                        });
                    }

                    var orderNow = DateTime.UtcNow;
                    if (effectiveInitialPaid > calculatedTotal)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400,
                            $"Số tiền thanh toán ban đầu ({effectiveInitialPaid:N0}đ) không được vượt quá tổng giá trị đơn hàng ({calculatedTotal:N0}đ).");
                    }

                    DateTime? resolvedHoldExpiresAt = null;
                    if (normalizedStatus == "PENDING" && effectiveInitialPaid <= 0m)
                    {
                        if (request.HoldExpiresAtUtc.HasValue)
                        {
                            var minHold = orderNow.AddMinutes(5);
                            var maxHold = orderNow.AddDays(30);
                            if (request.HoldExpiresAtUtc.Value < minHold || request.HoldExpiresAtUtc.Value > maxHold)
                            {
                                await dbTransaction.RollbackAsync();
                                return ServiceResult<OrderDto>.Fail(400,
                                    "Thời hạn giữ tồn kho (HoldExpiresAtUtc) phải nằm trong khoảng từ 5 phút đến 30 ngày kể từ hiện tại.");
                            }
                            resolvedHoldExpiresAt = request.HoldExpiresAtUtc.Value;
                        }
                        else
                        {
                            resolvedHoldExpiresAt = orderNow.AddHours(_pendingHoldHours);
                        }
                    }

                    var initialPaid = effectiveInitialPaid;
                    var createdBy = string.IsNullOrWhiteSpace(request.CreatedByName) ? actorName : request.CreatedByName.Trim();

                    var order = new Order
                    {
                        CustomerId = request.CustomerId,
                        OrderDate = orderNow,
                        Status = normalizedStatus,
                        TotalAmount = calculatedTotal,
                        PaidAmount = initialPaid,
                        HoldExpiresAt = resolvedHoldExpiresAt,
                        ShippingAddress = request.ShippingAddress,
                        CreatedByName = createdBy,
                        OrderItems = orderItems
                    };

                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();

                    if (initialPaid > 0m)
                    {
                        _context.OrderPayments.Add(new OrderPayment
                        {
                            OrderId = order.Id,
                            Amount = initialPaid,
                            PaymentMethod = OrderPaymentService.NormalizePaymentMethod(request.PaymentMethod),
                            ReferenceCode = string.IsNullOrWhiteSpace(request.PaymentReferenceCode) ? null : request.PaymentReferenceCode.Trim(),
                            Note = "Thanh toán ban đầu khi tạo đơn",
                            CollectedByUserId = actorUserId,
                            CollectedByUsername = createdBy,
                            CreatedAt = orderNow
                        });
                        await _context.SaveChangesAsync();
                        order.PaidAmount = await _context.OrderPayments
                            .Where(p => p.OrderId == order.Id)
                            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                    }

                    await OrderVoucherHelper.CreateExportVoucherForOrderAsync(_context, order, customer.Id, customer.Name, createdBy,
                        $"Xuất kho bán hàng - Đơn hàng #{order.Id} (Khách: {customer.Name})");

                    if (normalizedStatus != "PENDING")
                        customer.TotalPurchased += order.TotalAmount;

                    var stockSummary = string.Join(", ", aggregatedQuantities.Select(kv =>
                        $"[{lockedProducts[kv.Key].Sku}: -{kv.Value}, tồn còn {lockedProducts[kv.Key].StockQuantity}]"));

                    _auditLogService.AddLog(actorEmail, actorName, "CREATE_ORDER", "Order", order.Id,
                        $"Tạo đơn #{order.Id} ({order.Status}) - Khách: {customer.Name} - Tổng: {order.TotalAmount:N0}đ | Kho: {stockSummary}");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();
                    KhoTelemetry.RecordOrderCreated();

                    var created = await _queryHandler.LoadFullOrderAsync(order.Id);
                    return ServiceResult<OrderDto>.Created(DtoMapper.ToOrderDto(created!));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    KhoTelemetry.RecordStockLockConflict();
                    return ServiceResult<OrderDto>.Fail(400, "Không thể tạo đơn hàng do vi phạm ràng buộc tồn kho hoặc dữ liệu không hợp lệ.");
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
        }

        public async Task<ServiceResult<OrderDto>> UpdateOrderPaymentAsync(
            int id,
            UpdateOrderPaymentDto request,
            string actorEmail,
            string actorName,
            string actorRole)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var order = await StockLockHelper.LockOrderWithItemsAsync(_context, id);
                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    var prevStatus = OrderStateMachine.Normalize(order.Status);
                    var newStatus = string.IsNullOrWhiteSpace(request.Status) ? prevStatus : OrderStateMachine.Normalize(request.Status);

                    var ledgerPaid = await _context.OrderPayments
                        .Where(p => p.OrderId == order.Id)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                    order.PaidAmount = ledgerPaid;

                    if (newStatus != "CANCELLED" && request.PaidAmount.HasValue && Math.Abs(request.PaidAmount.Value - ledgerPaid) > 0.001m)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400,
                            "Không được phép ghi đè trực tiếp số tiền đã thu (PaidAmount). Vui lòng ghi nhận giao dịch qua sổ cái thanh toán (POST /api/orders/{id}/payments).");
                    }

                    try
                    {
                        OrderStateMachine.ValidateTransition(prevStatus, newStatus, actorRole);
                    }
                    catch (AppException ex)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(ex.StatusCode, ex.PublicMessage);
                    }

                    var customer = await StockLockHelper.LockCustomerAsync(_context, order.CustomerId);
                    var aggregatedItems = StockLockHelper.AggregateQuantitiesByProduct(order.OrderItems.Select(i => (i.ProductId, i.Quantity)));
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, aggregatedItems.Keys);

                    bool hasExportTx = await _context.InventoryTransactions
                        .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "OUT" && (t.ReferenceType == null || t.ReferenceType == "ORDER"));

                    if (prevStatus == "PENDING" && newStatus != "PENDING" && newStatus != "CANCELLED")
                    {
                        if (!hasExportTx)
                        {
                            foreach (var (productId, totalQty) in aggregatedItems)
                            {
                                if (!lockedProducts.TryGetValue(productId, out var prod))
                                {
                                    await dbTransaction.RollbackAsync();
                                    return ServiceResult<OrderDto>.Fail(400, $"Sản phẩm ID {productId} không tồn tại.");
                                }
                                if (prod.StockQuantity < totalQty)
                                {
                                    await dbTransaction.RollbackAsync();
                                    return ServiceResult<OrderDto>.Fail(400,
                                        $"Sản phẩm '{prod.Name}' không đủ tồn kho để xuất (Tồn: {prod.StockQuantity}, Cần: {totalQty}).");
                                }
                                prod.StockQuantity -= totalQty;
                                await ProductBatchHelper.DeductFefoBatchesAsync(_context, prod, totalQty);
                            }

                            await OrderVoucherHelper.CreateExportVoucherForOrderAsync(_context, order, order.CustomerId, customer?.Name, actorName,
                                $"Xuất kho xử lý Đơn hàng #{order.Id}");
                        }

                        if (customer != null) customer.TotalPurchased += order.TotalAmount;
                    }
                    else if (newStatus == "CANCELLED")
                    {
                        bool hasRestoreTx = await _context.InventoryTransactions
                            .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "IN" &&
                                (t.ReferenceType == null || t.ReferenceType == "ORDER" || t.ReferenceType == "EXPIRED_HOLD"));

                        var returnedByProduct = await LoadReturnedQuantitiesByProductAsync(order.Id);
                        var cumulativeReturnedAmount = await LoadCumulativeReturnedAmountAsync(order.Id);

                        if ((hasExportTx || prevStatus != "PENDING") && !hasRestoreTx)
                        {
                            await OrderVoucherHelper.CreateRestoreVoucherForOrderAsync(
                                _context,
                                order,
                                customer?.Name,
                                lockedProducts,
                                actorName,
                                $"Hoàn kho do hủy Đơn hàng #{order.Id}",
                                "ORDER",
                                returnedByProduct);
                        }

                        if (prevStatus != "PENDING" && customer != null)
                        {
                            var remainingOrderAmount = Math.Max(0m, order.TotalAmount - cumulativeReturnedAmount);
                            customer.TotalPurchased = Math.Max(0m, customer.TotalPurchased - remainingOrderAmount);
                        }
                    }

                    order.Status = newStatus;
                    if (newStatus != "PENDING" || order.PaidAmount > 0m)
                        order.HoldExpiresAt = null;

                    if (!string.IsNullOrWhiteSpace(request.DeliveryProofImageUrl) && !IsSafePodImageUrl(request.DeliveryProofImageUrl))
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Đường dẫn ảnh xác thực giao hàng (POD) không hợp lệ.");
                    }

                    ApplyPodFields(order, request, newStatus, actorName);

                    var podSummary = (order.DeliveryLatitude.HasValue && order.DeliveryLongitude.HasValue)
                        ? $" | POD GPS: {order.DeliveryLatitude:F5},{order.DeliveryLongitude:F5}"
                        : string.Empty;

                    _auditLogService.AddLog(actorEmail, actorName, newStatus == "CANCELLED" ? "CANCEL_ORDER" : "UPDATE_ORDER", "Order", order.Id,
                        $"Đơn #{order.Id}: {prevStatus} -> {newStatus}, Đã thu: {order.PaidAmount:N0}/{order.TotalAmount:N0}đ{podSummary}");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();
                    return ServiceResult<OrderDto>.Ok(DtoMapper.ToOrderDto(order));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    KhoTelemetry.RecordStockLockConflict();
                    return ServiceResult<OrderDto>.Fail(400, "Không thể cập nhật đơn hàng do vi phạm ràng buộc tồn kho.");
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
        }

        public async Task<ServiceResult<ApiMessageDto>> DeleteOrderAsync(int id, string actorEmail, string actorName)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var order = await StockLockHelper.LockOrderWithItemsAsync(_context, id);
                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<ApiMessageDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    var normalizedOrderStatus = OrderStateMachine.Normalize(order.Status);
                    bool hasPayments = await _context.OrderPayments.AnyAsync(p => p.OrderId == order.Id);
                    bool hasReturns = await _context.OrderReturns.AnyAsync(r => r.OrderId == order.Id);
                    if (normalizedOrderStatus == "COMPLETED" || normalizedOrderStatus == "SHIPPED" || hasPayments || hasReturns)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<ApiMessageDto>.Fail(400,
                            "Không thể xóa cứng đơn hàng đang giao, đã hoàn thành hoặc đã phát sinh thanh toán/hoàn trả. Vui lòng chuyển sang trạng thái Đã hủy để bảo toàn sổ cái.");
                    }

                    var customer = await StockLockHelper.LockCustomerAsync(_context, order.CustomerId);
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, order.OrderItems.Select(i => i.ProductId));

                    bool hasExportTx = await _context.InventoryTransactions
                        .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "OUT" && (t.ReferenceType == null || t.ReferenceType == "ORDER"));
                    bool hasRestoreTx = await _context.InventoryTransactions
                        .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "IN" &&
                            (t.ReferenceType == null || t.ReferenceType == "ORDER" || t.ReferenceType == "EXPIRED_HOLD"));

                    if (order.Status != "CANCELLED" && !hasRestoreTx && (hasExportTx || order.Status != "PENDING"))
                    {
                        var returnedByProduct = await LoadReturnedQuantitiesByProductAsync(order.Id);
                        var cumulativeReturnedAmount = await LoadCumulativeReturnedAmountAsync(order.Id);

                        await OrderVoucherHelper.CreateRestoreVoucherForOrderAsync(
                            _context,
                            order,
                            customer?.Name,
                            lockedProducts,
                            actorName,
                            $"Hoàn kho do xóa Đơn hàng #{order.Id}",
                            "ORDER",
                            returnedByProduct);

                        if (order.Status != "PENDING" && customer != null)
                        {
                            var remainingOrderAmount = Math.Max(0m, order.TotalAmount - cumulativeReturnedAmount);
                            customer.TotalPurchased = Math.Max(0m, customer.TotalPurchased - remainingOrderAmount);
                        }
                    }

                    _auditLogService.AddLog(actorEmail, actorName, "DELETE_ORDER", "Order", order.Id,
                        $"Xóa đơn #{order.Id} ({order.Status}) - Tổng: {order.TotalAmount:N0}đ");

                    _context.Orders.Remove(order);
                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
                    {
                        Message = $"Đã hủy đơn hàng #{id} và tự động hoàn trả tồn kho thành công."
                    });
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
        }

        private async Task<Dictionary<int, int>> LoadReturnedQuantitiesByProductAsync(int orderId)
        {
            var rows = await _context.OrderReturnItems
                .Where(ri => ri.OrderReturn!.OrderId == orderId)
                .GroupBy(ri => ri.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToListAsync();

            return rows.ToDictionary(x => x.ProductId, x => x.Qty);
        }

        private async Task<decimal> LoadCumulativeReturnedAmountAsync(int orderId)
        {
            return await _context.OrderReturns
                .Where(r => r.OrderId == orderId)
                .SumAsync(r => (decimal?)r.TotalRefundAmount) ?? 0m;
        }

        private static bool IsSafePodImageUrl(string rawUrl)
        {
            var trimmed = rawUrl.Trim();
            if (trimmed.StartsWith("/", StringComparison.Ordinal) && !trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                return true;
            }
            return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        private static void ApplyPodFields(Order order, UpdateOrderPaymentDto request, string newStatus, string actorName)
        {
            bool hasPodPayload =
                !string.IsNullOrWhiteSpace(request.DeliveryProofImageUrl) ||
                (request.DeliveryLatitude.HasValue && request.DeliveryLongitude.HasValue) ||
                !string.IsNullOrWhiteSpace(request.DeliveryAddressNote);

            if (!string.IsNullOrWhiteSpace(request.DeliveryProofImageUrl))
                order.DeliveryProofImageUrl = request.DeliveryProofImageUrl.Trim();
            if (request.DeliveryLatitude.HasValue && request.DeliveryLongitude.HasValue)
            {
                order.DeliveryLatitude = request.DeliveryLatitude;
                order.DeliveryLongitude = request.DeliveryLongitude;
                order.DeliveryAccuracyMeters = request.DeliveryAccuracyMeters;
            }
            if (!string.IsNullOrWhiteSpace(request.DeliveryAddressNote))
                order.DeliveryAddressNote = request.DeliveryAddressNote.Trim();

            if (hasPodPayload || (newStatus == "COMPLETED" && order.DeliveredAt == null))
            {
                order.DeliveredAt = DateTime.UtcNow;
                order.DeliveredByName = actorName;
            }
        }
    }
}
