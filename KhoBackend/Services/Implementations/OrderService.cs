using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class OrderService : IOrderService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;

        public OrderService(AppDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<List<OrderDto>> GetOrdersAsync(int? page, int? pageSize)
        {
            IQueryable<Order> query = _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .OrderByDescending(o => o.OrderDate);

            if (pageSize.HasValue && pageSize.Value > 0)
            {
                var p = Math.Max(1, page ?? 1);
                var s = Math.Clamp(pageSize.Value, 1, 200);
                query = query.Skip((p - 1) * s).Take(s);
            }

            var orders = await query.ToListAsync();
            return orders.Select(DtoMapper.ToOrderDto).ToList();
        }

        public async Task<ServiceResult<OrderDto>> GetOrderByIdAsync(int id)
        {
            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return ServiceResult<OrderDto>.Fail(404, "Đơn hàng không tồn tại.");
            }

            return ServiceResult<OrderDto>.Ok(DtoMapper.ToOrderDto(order));
        }

        public async Task<ServiceResult<OrderDto>> CreateOrderAsync(
            CreateOrderDto request,
            string actorEmail,
            string actorName)
        {
            if (request.OrderItems == null || !request.OrderItems.Any())
            {
                return ServiceResult<OrderDto>.Fail(400, "Đơn hàng phải có ít nhất một sản phẩm.");
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
                try
                {
                    var customer = await _context.Customers.FindAsync(request.CustomerId);
                    if (customer == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Khách hàng không tồn tại trong hệ thống.");
                    }

                    var normalizedStatus = string.IsNullOrWhiteSpace(request.Status)
                        ? "COMPLETED"
                        : request.Status.Trim().ToUpperInvariant();

                    if (normalizedStatus == "CANCELLED")
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Không thể tạo đơn hàng mới ở trạng thái Đã hủy.");
                    }

                    if (normalizedStatus != "PENDING" &&
                        normalizedStatus != "PROCESSING" &&
                        normalizedStatus != "SHIPPED" &&
                        normalizedStatus != "COMPLETED")
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, $"Trạng thái đơn '{request.Status}' không hợp lệ.");
                    }

                    bool deductStockNow = normalizedStatus != "PENDING";
                    decimal calculatedTotal = 0m;
                    var orderItems = new List<OrderItem>();

                    foreach (var itemReq in request.OrderItems)
                    {
                        if (itemReq.Quantity <= 0)
                        {
                            await dbTransaction.RollbackAsync();
                            return ServiceResult<OrderDto>.Fail(400, "Số lượng đặt mua phải lớn hơn 0.");
                        }

                        var product = await _context.Products.FindAsync(itemReq.ProductId);
                        if (product == null)
                        {
                            await dbTransaction.RollbackAsync();
                            return ServiceResult<OrderDto>.Fail(400, $"Sản phẩm ID {itemReq.ProductId} không tồn tại.");
                        }

                        if (product.StockQuantity < itemReq.Quantity)
                        {
                            await dbTransaction.RollbackAsync();
                            return ServiceResult<OrderDto>.Fail(400,
                                $"Sản phẩm '{product.Name}' không đủ số lượng tồn kho (Tồn kho: {product.StockQuantity}, Cần bán: {itemReq.Quantity}).");
                        }

                        if (deductStockNow)
                        {
                            product.StockQuantity -= itemReq.Quantity;
                        }

                        // Luôn lấy đơn giá bán chuẩn từ bảng Products trong SQL Server (bỏ qua giá/tổng tiền client gửi)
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

                    var totalAmount = calculatedTotal;
                    var paidAmount = Math.Clamp(request.PaidAmount, 0m, totalAmount);
                    var createdBy = string.IsNullOrWhiteSpace(request.CreatedByName) ? actorName : request.CreatedByName.Trim();

                    var order = new Order
                    {
                        CustomerId = request.CustomerId,
                        OrderDate = DateTime.UtcNow,
                        Status = normalizedStatus,
                        TotalAmount = totalAmount,
                        PaidAmount = paidAmount,
                        ShippingAddress = request.ShippingAddress,
                        CreatedByName = createdBy,
                        OrderItems = orderItems
                    };

                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();

                    if (deductStockNow)
                    {
                        await CreateExportVoucherForOrderAsync(
                            order,
                            customer.Id,
                            customer.Name,
                            createdBy,
                            $"Xuất kho bán hàng - Đơn hàng #{order.Id} (Khách: {customer.Name})");
                        customer.TotalPurchased += order.TotalAmount;
                    }

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        "CREATE_ORDER",
                        "Order",
                        order.Id,
                        $"Tạo đơn #{order.Id} ({order.Status}) - Khách: {customer.Name} - Tổng: {order.TotalAmount:N0}đ");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    var created = await LoadFullOrderAsync(order.Id);
                    return ServiceResult<OrderDto>.Created(DtoMapper.ToOrderDto(created!));
                }
                catch (Exception ex)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<OrderDto>.Fail(500, $"Lỗi khi xử lý đơn hàng: {ex.Message}");
                }
            });
        }

        public async Task<ServiceResult<OrderDto>> UpdateOrderPaymentAsync(
            int id,
            UpdateOrderPaymentDto request,
            string actorEmail,
            string actorName)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
                try
                {
                    var order = await _context.Orders
                        .Include(o => o.OrderItems)
                            .ThenInclude(oi => oi.Product)
                        .Include(o => o.Customer)
                        .FirstOrDefaultAsync(o => o.Id == id);

                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    if (order.Status == "CANCELLED")
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Đơn hàng đã hủy không thể chỉnh sửa trạng thái hoặc thanh toán.");
                    }

                    var prevStatus = order.Status;
                    var newStatus = string.IsNullOrWhiteSpace(request.Status)
                        ? prevStatus
                        : request.Status.Trim().ToUpperInvariant();

                    if (newStatus != "PENDING" &&
                        newStatus != "PROCESSING" &&
                        newStatus != "SHIPPED" &&
                        newStatus != "COMPLETED" &&
                        newStatus != "CANCELLED")
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, $"Trạng thái '{request.Status}' không hợp lệ.");
                    }

                    order.PaidAmount = Math.Clamp(request.PaidAmount, 0, order.TotalAmount);
                    if (string.IsNullOrWhiteSpace(request.Status) &&
                        order.PaidAmount >= order.TotalAmount &&
                        prevStatus == "PENDING")
                    {
                        newStatus = "COMPLETED";
                    }

                    if (prevStatus != "PENDING" && newStatus == "PENDING")
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Đơn hàng đã xuất kho không thể chuyển ngược về Chờ xử lý.");
                    }

                    if (prevStatus == "PENDING" && newStatus != "PENDING" && newStatus != "CANCELLED")
                    {
                        foreach (var item in order.OrderItems)
                        {
                            var prod = await _context.Products.FindAsync(item.ProductId);
                            if (prod == null)
                            {
                                await dbTransaction.RollbackAsync();
                                return ServiceResult<OrderDto>.Fail(400, $"Sản phẩm ID {item.ProductId} không tồn tại.");
                            }
                            if (prod.StockQuantity < item.Quantity)
                            {
                                await dbTransaction.RollbackAsync();
                                return ServiceResult<OrderDto>.Fail(400,
                                    $"Sản phẩm '{prod.Name}' không đủ tồn kho để xuất (Tồn: {prod.StockQuantity}, Cần: {item.Quantity}).");
                            }
                            prod.StockQuantity -= item.Quantity;
                        }

                        await CreateExportVoucherForOrderAsync(
                            order,
                            order.CustomerId,
                            order.Customer?.Name,
                            actorName,
                            $"Xuất kho xử lý Đơn hàng #{order.Id}");

                        if (order.Customer != null)
                        {
                            order.Customer.TotalPurchased += order.TotalAmount;
                        }
                    }
                    else if (newStatus == "CANCELLED" && prevStatus != "PENDING")
                    {
                        await CreateRestoreVoucherForOrderAsync(
                            order,
                            actorName,
                            $"Hoàn kho do hủy Đơn hàng #{order.Id}");

                        if (order.Customer != null)
                        {
                            order.Customer.TotalPurchased = Math.Max(0, order.Customer.TotalPurchased - order.TotalAmount);
                        }
                    }

                    order.Status = newStatus;

                    bool hasPodPayload =
                        !string.IsNullOrWhiteSpace(request.DeliveryProofImageUrl) ||
                        (request.DeliveryLatitude.HasValue && request.DeliveryLongitude.HasValue) ||
                        !string.IsNullOrWhiteSpace(request.DeliveryAddressNote);

                    if (!string.IsNullOrWhiteSpace(request.DeliveryProofImageUrl))
                    {
                        order.DeliveryProofImageUrl = request.DeliveryProofImageUrl.Trim();
                    }
                    if (request.DeliveryLatitude.HasValue && request.DeliveryLongitude.HasValue)
                    {
                        order.DeliveryLatitude = request.DeliveryLatitude;
                        order.DeliveryLongitude = request.DeliveryLongitude;
                        order.DeliveryAccuracyMeters = request.DeliveryAccuracyMeters;
                    }
                    if (!string.IsNullOrWhiteSpace(request.DeliveryAddressNote))
                    {
                        order.DeliveryAddressNote = request.DeliveryAddressNote.Trim();
                    }

                    if (hasPodPayload || (newStatus == "COMPLETED" && order.DeliveredAt == null))
                    {
                        order.DeliveredAt = DateTime.UtcNow;
                        order.DeliveredByName = actorName;
                    }

                    var podSummary = (order.DeliveryLatitude.HasValue && order.DeliveryLongitude.HasValue)
                        ? $" | POD GPS: {order.DeliveryLatitude:F5},{order.DeliveryLongitude:F5}"
                        : string.Empty;

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        newStatus == "CANCELLED" ? "CANCEL_ORDER" : "UPDATE_ORDER",
                        "Order",
                        order.Id,
                        $"Đơn #{order.Id}: {prevStatus} -> {newStatus}, Đã thu: {order.PaidAmount:N0}/{order.TotalAmount:N0}đ{podSummary}");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    return ServiceResult<OrderDto>.Ok(DtoMapper.ToOrderDto(order));
                }
                catch (Exception ex)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<OrderDto>.Fail(500, $"Lỗi cập nhật đơn hàng: {ex.Message}");
                }
            });
        }

        public async Task<ServiceResult<ApiMessageDto>> DeleteOrderAsync(int id, string actorEmail, string actorName)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
                try
                {
                    var order = await _context.Orders
                        .Include(o => o.OrderItems)
                        .Include(o => o.Customer)
                        .FirstOrDefaultAsync(o => o.Id == id);

                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<ApiMessageDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    bool shouldRestoreStock = order.Status != "PENDING" && order.Status != "CANCELLED";
                    if (shouldRestoreStock)
                    {
                        await CreateRestoreVoucherForOrderAsync(
                            order,
                            actorName,
                            $"Hoàn kho do xóa Đơn hàng #{order.Id}");

                        if (order.Customer != null)
                        {
                            order.Customer.TotalPurchased = Math.Max(0, order.Customer.TotalPurchased - order.TotalAmount);
                        }
                    }

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        "DELETE_ORDER",
                        "Order",
                        order.Id,
                        $"Xóa đơn #{order.Id} ({order.Status}) - Tổng: {order.TotalAmount:N0}đ");

                    _context.Orders.Remove(order);
                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    return ServiceResult<ApiMessageDto>.Ok(new ApiMessageDto
                    {
                        Message = $"Đã hủy đơn hàng #{id} và tự động hoàn trả tồn kho thành công."
                    });
                }
                catch (Exception ex)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<ApiMessageDto>.Fail(500, $"Lỗi khi hủy đơn hàng: {ex.Message}");
                }
            });
        }

        private async Task CreateExportVoucherForOrderAsync(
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
            _context.InventoryVouchers.Add(exportVoucher);
            await _context.SaveChangesAsync();
            exportVoucher.VoucherNumber = exportVoucher.Id.ToString("D7");

            foreach (var item in order.OrderItems)
            {
                _context.InventoryTransactions.Add(new InventoryTransaction
                {
                    ProductId = item.ProductId,
                    Type = "OUT",
                    Quantity = item.Quantity,
                    TransactionDate = exportVoucher.VoucherDate,
                    ReferenceId = order.Id,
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

        private async Task CreateRestoreVoucherForOrderAsync(Order order, string actorName, string note)
        {
            var restoreVoucher = new InventoryVoucher
            {
                Type = "IN",
                VoucherDate = DateTime.UtcNow,
                WarehouseName = "Kho chính",
                PartnerName = order.Customer?.Name,
                DelivererName = order.Customer?.Name ?? "Khách hàng",
                WarehouseKeeperName = actorName,
                CreatedByName = actorName,
                Note = note,
                TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                TotalAmount = order.OrderItems.Sum(i => i.Price * i.Quantity)
            };
            _context.InventoryVouchers.Add(restoreVoucher);
            await _context.SaveChangesAsync();
            restoreVoucher.VoucherNumber = restoreVoucher.Id.ToString("D7");

            foreach (var item in order.OrderItems)
            {
                var prod = await _context.Products.FindAsync(item.ProductId);
                if (prod != null)
                {
                    prod.StockQuantity += item.Quantity;
                }

                _context.InventoryTransactions.Add(new InventoryTransaction
                {
                    ProductId = item.ProductId,
                    Type = "IN",
                    Quantity = item.Quantity,
                    TransactionDate = restoreVoucher.VoucherDate,
                    ReferenceId = order.Id,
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

        private async Task<Order?> LoadFullOrderAsync(int id)
        {
            return await _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == id);
        }
    }
}
