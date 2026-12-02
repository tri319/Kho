using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KhoBackend.Services.Implementations
{
    public class OrderService : IOrderService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;
        private readonly int _maxUnpagedItems;

        public OrderService(
            AppDbContext context,
            IAuditLogService auditLogService,
            IConfiguration? configuration = null)
        {
            _context = context;
            _auditLogService = auditLogService;
            _maxUnpagedItems = Math.Clamp(configuration?.GetValue<int?>("Pagination:MaxUnpagedItems") ?? 1000, 1, 5000);
        }

        public async Task<List<OrderDto>> GetOrdersAsync(int? page, int? pageSize)
        {
            IQueryable<Order> query = _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.Id);

            if (pageSize.HasValue && pageSize.Value > 0)
            {
                var p = Math.Max(1, page ?? 1);
                var s = Math.Clamp(pageSize.Value, 1, 200);
                query = query.Skip((p - 1) * s).Take(s);
            }
            else
            {
                query = query.Take(_maxUnpagedItems);
            }

            var orders = await query.ToListAsync();
            return orders.Select(DtoMapper.ToOrderDto).ToList();
        }

        public async Task<PagedResultDto<OrderDto>> GetOrdersPagedAsync(OrderPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);

            IQueryable<Order> baseQuery = _context.Orders.AsNoTracking();

            if (query.CustomerId.HasValue && query.CustomerId.Value > 0)
            {
                baseQuery = baseQuery.Where(o => o.CustomerId == query.CustomerId.Value);
            }

            if (query.FromDate.HasValue)
            {
                var fromUtc = query.FromDate.Value.Date;
                baseQuery = baseQuery.Where(o => o.OrderDate >= fromUtc);
            }

            if (query.ToDate.HasValue)
            {
                var toUtc = query.ToDate.Value.Date.AddDays(1);
                baseQuery = baseQuery.Where(o => o.OrderDate < toUtc);
            }

            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                var st = query.Status.Trim().ToUpperInvariant();
                if (st == "DEBT")
                {
                    baseQuery = baseQuery.Where(o => o.Status != "CANCELLED" && (o.TotalAmount - o.PaidAmount) > 0.01m);
                }
                else if (st != "ALL")
                {
                    baseQuery = baseQuery.Where(o => o.Status == st);
                }
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim().ToLower();
                var normalizedIdText = q.TrimStart('#').Replace("hd-", "");
                if (int.TryParse(normalizedIdText, out var parsedId))
                {
                    baseQuery = baseQuery.Where(o =>
                        o.Id == parsedId ||
                        o.Id.ToString().Contains(normalizedIdText) ||
                        (o.Customer != null && (o.Customer.Name.ToLower().Contains(q) || o.Customer.Phone.ToLower().Contains(q))));
                }
                else
                {
                    baseQuery = baseQuery.Where(o =>
                        o.Id.ToString().Contains(q) ||
                        (o.Customer != null && (o.Customer.Name.ToLower().Contains(q) || o.Customer.Phone.ToLower().Contains(q))));
                }
            }

            var agg = await baseQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalRevenue = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.TotalAmount : 0m) ?? 0m,
                    TotalPaidAmount = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.PaidAmount : 0m) ?? 0m,
                    TotalDebtAmount = g.Sum(o =>
                        o.Status != "CANCELLED" && o.TotalAmount > o.PaidAmount
                            ? (decimal?)(o.TotalAmount - o.PaidAmount)
                            : 0m) ?? 0m,
                    PendingCount = g.Count(o => o.Status == "PENDING")
                })
                .FirstOrDefaultAsync();

            var totalCount = agg?.TotalCount ?? 0;

            var sortBy = (query.SortBy ?? "newest").Trim().ToLowerInvariant();
            IQueryable<Order> orderedQuery = sortBy switch
            {
                "oldest" => baseQuery.OrderBy(o => o.OrderDate).ThenBy(o => o.Id),
                "amount_desc" => baseQuery.OrderByDescending(o => o.TotalAmount).ThenByDescending(o => o.Id),
                "amount_asc" => baseQuery.OrderBy(o => o.TotalAmount).ThenBy(o => o.Id),
                _ => baseQuery.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id)
            };

            var orders = totalCount == 0
                ? new List<Order>()
                : await orderedQuery
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.Product)
                    .Include(o => o.Customer)
                    .AsSplitQuery()
                    .ToListAsync();

            var items = orders.Select(DtoMapper.ToOrderDto).ToList();

            return PagedResultDto<OrderDto>.Create(
                items,
                safePage,
                safePageSize,
                totalCount,
                new PagedSummaryDto
                {
                    TotalRevenue = agg?.TotalRevenue ?? 0m,
                    TotalPaidAmount = agg?.TotalPaidAmount ?? 0m,
                    TotalDebtAmount = agg?.TotalDebtAmount ?? 0m,
                    PendingCount = agg?.PendingCount ?? 0
                });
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

            var normalizedStatus = string.IsNullOrWhiteSpace(request.Status)
                ? "COMPLETED"
                : request.Status.Trim().ToUpperInvariant();

            if (normalizedStatus == "CANCELLED")
            {
                return ServiceResult<OrderDto>.Fail(400, "Không thể tạo đơn hàng mới ở trạng thái Đã hủy.");
            }

            if (normalizedStatus != "PENDING" &&
                normalizedStatus != "PROCESSING" &&
                normalizedStatus != "SHIPPED" &&
                normalizedStatus != "COMPLETED")
            {
                return ServiceResult<OrderDto>.Fail(400, $"Trạng thái đơn '{request.Status}' không hợp lệ.");
            }

            foreach (var itemReq in request.OrderItems)
            {
                if (itemReq.ProductId <= 0)
                {
                    return ServiceResult<OrderDto>.Fail(400, $"Sản phẩm ID {itemReq.ProductId} không hợp lệ.");
                }
                if (itemReq.Quantity <= 0)
                {
                    return ServiceResult<OrderDto>.Fail(400, "Số lượng đặt mua phải lớn hơn 0.");
                }
            }

            // Cộng dồn số lượng đặt theo từng ProductId để chống tách nhiều dòng cùng mã nhằm lách kiểm tra tồn kho
            var aggregatedQuantities = StockLockHelper.AggregateQuantitiesByProduct(
                request.OrderItems.Select(i => (i.ProductId, i.Quantity)));

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    // Thứ tự khóa nhất quán: Customer -> Products (Id tăng dần)
                    var customer = await StockLockHelper.LockCustomerAsync(_context, request.CustomerId);
                    if (customer == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderDto>.Fail(400, "Khách hàng không tồn tại trong hệ thống.");
                    }

                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, aggregatedQuantities.Keys);

                    // Kiểm tra tồn khả dụng thực tế trên toàn bộ tổng đặt của từng mã và trừ tồn cứng ngay trong transaction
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
                            return ServiceResult<OrderDto>.Fail(400,
                                $"Sản phẩm '{product.Name}' không đủ số lượng tồn kho (Tồn kho: {product.StockQuantity}, Cần bán: {totalRequestedQty}).");
                        }

                        product.StockQuantity -= totalRequestedQty;
                    }

                    decimal calculatedTotal = 0m;
                    var orderItems = new List<OrderItem>(request.OrderItems.Count);
                    foreach (var itemReq in request.OrderItems)
                    {
                        var product = lockedProducts[itemReq.ProductId];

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

                    // Ghi phiếu xuất kho & biến động giao dịch ngay khi tạo đơn (kể cả PENDING - không kiểm tra tồn mềm)
                    await CreateExportVoucherForOrderAsync(
                        order,
                        customer.Id,
                        customer.Name,
                        createdBy,
                        $"Xuất kho bán hàng - Đơn hàng #{order.Id} (Khách: {customer.Name})");

                    if (normalizedStatus != "PENDING")
                    {
                        customer.TotalPurchased += order.TotalAmount;
                    }

                    var stockSummary = string.Join(", ", aggregatedQuantities.Select(kv =>
                        $"[{lockedProducts[kv.Key].Sku}: -{kv.Value}, tồn còn {lockedProducts[kv.Key].StockQuantity}]"));

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        "CREATE_ORDER",
                        "Order",
                        order.Id,
                        $"Tạo đơn #{order.Id} ({order.Status}) - Khách: {customer.Name} - Tổng: {order.TotalAmount:N0}đ | Kho: {stockSummary}");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    var created = await LoadFullOrderAsync(order.Id);
                    return ServiceResult<OrderDto>.Created(DtoMapper.ToOrderDto(created!));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<OrderDto>.Fail(400, "Không thể tạo đơn hàng do vi phạm ràng buộc tồn kho hoặc dữ liệu không hợp lệ.");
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
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    // Khóa dòng Order trước ngay đầu Transaction để chống hoàn kho kép (Double-Refund Race)
                    var order = await StockLockHelper.LockOrderWithItemsAsync(_context, id);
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

                    // Thứ tự khóa tiếp theo: Customer -> Products (Id tăng dần)
                    var customer = await StockLockHelper.LockCustomerAsync(_context, order.CustomerId);
                    var aggregatedItems = StockLockHelper.AggregateQuantitiesByProduct(
                        order.OrderItems.Select(i => (i.ProductId, i.Quantity)));
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, aggregatedItems.Keys);

                    bool hasExportTx = await _context.InventoryTransactions
                        .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "OUT");

                    if (prevStatus == "PENDING" && newStatus != "PENDING" && newStatus != "CANCELLED")
                    {
                        // Hỗ trợ tương thích các đơn PENDING cũ (chưa trừ tồn lúc tạo) lẫn đơn PENDING mới (đã trừ tồn cứng)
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
                            }

                            await CreateExportVoucherForOrderAsync(
                                order,
                                order.CustomerId,
                                customer?.Name,
                                actorName,
                                $"Xuất kho xử lý Đơn hàng #{order.Id}");
                        }

                        if (customer != null)
                        {
                            customer.TotalPurchased += order.TotalAmount;
                        }
                    }
                    else if (newStatus == "CANCELLED")
                    {
                        bool hasRestoreTx = await _context.InventoryTransactions
                            .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "IN");

                        if ((hasExportTx || prevStatus != "PENDING") && !hasRestoreTx)
                        {
                            await CreateRestoreVoucherForOrderAsync(
                                order,
                                customer?.Name,
                                lockedProducts,
                                actorName,
                                $"Hoàn kho do hủy Đơn hàng #{order.Id}");
                        }

                        if (prevStatus != "PENDING" && customer != null)
                        {
                            customer.TotalPurchased = Math.Max(0, customer.TotalPurchased - order.TotalAmount);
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
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<OrderDto>.Fail(400, "Không thể cập nhật đơn hàng do vi phạm ràng buộc tồn kho.");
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
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    // Khóa Order -> Customer -> Products để đảm bảo xóa/hoàn kho chỉ xảy ra đúng 1 lần
                    var order = await StockLockHelper.LockOrderWithItemsAsync(_context, id);
                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<ApiMessageDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    var customer = await StockLockHelper.LockCustomerAsync(_context, order.CustomerId);
                    var productIds = order.OrderItems.Select(i => i.ProductId).ToList();
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, productIds);

                    bool hasExportTx = await _context.InventoryTransactions
                        .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "OUT");
                    bool hasRestoreTx = await _context.InventoryTransactions
                        .AnyAsync(t => t.ReferenceId == order.Id && t.Type == "IN");

                    bool shouldRestoreStock = order.Status != "CANCELLED" &&
                                              !hasRestoreTx &&
                                              (hasExportTx || order.Status != "PENDING");
                    if (shouldRestoreStock)
                    {
                        await CreateRestoreVoucherForOrderAsync(
                            order,
                            customer?.Name,
                            lockedProducts,
                            actorName,
                            $"Hoàn kho do xóa Đơn hàng #{order.Id}");

                        if (order.Status != "PENDING" && customer != null)
                        {
                            customer.TotalPurchased = Math.Max(0, customer.TotalPurchased - order.TotalAmount);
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

        private async Task CreateRestoreVoucherForOrderAsync(
            Order order,
            string? customerName,
            IReadOnlyDictionary<int, Product> lockedProducts,
            string actorName,
            string note)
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
            _context.InventoryVouchers.Add(restoreVoucher);
            await _context.SaveChangesAsync();
            restoreVoucher.VoucherNumber = restoreVoucher.Id.ToString("D7");

            foreach (var item in order.OrderItems)
            {
                if (lockedProducts.TryGetValue(item.ProductId, out var prod))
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
