using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KhoBackend.Data;
using KhoBackend.Models;
using System.Security.Claims;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class OrdersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OrdersController(AppDbContext context)
        {
            _context = context;
        }

        public class UpdatePaymentRequest
        {
            public double PaidAmount { get; set; }
            public string? Status { get; set; }
            public string? DeliveryProofImageUrl { get; set; }
            public double? DeliveryLatitude { get; set; }
            public double? DeliveryLongitude { get; set; }
            public double? DeliveryAccuracyMeters { get; set; }
            public string? DeliveryAddressNote { get; set; }
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Order>>> GetOrders(
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null)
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

            return await query.ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Order>> GetOrder(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound(new { message = "Đơn hàng không tồn tại." });
            }

            return order;
        }

        /// <summary>
        /// Tạo đơn hàng mới với tính toàn vẹn dữ liệu: Tự động trừ tồn kho, kiểm tra tồn kho, tạo phiếu xuất kho và cập nhật khách hàng
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> PostOrder(Order order)
        {
            if (order.OrderItems == null || !order.OrderItems.Any())
            {
                return BadRequest(new { message = "Đơn hàng phải có ít nhất một sản phẩm." });
            }

            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var customer = await _context.Customers.FindAsync(order.CustomerId);
                if (customer == null)
                {
                    return BadRequest(new { message = "Khách hàng không tồn tại trong hệ thống." });
                }

                var normalizedStatus = string.IsNullOrWhiteSpace(order.Status)
                    ? "COMPLETED"
                    : order.Status.Trim().ToUpperInvariant();

                if (normalizedStatus == "CANCELLED")
                {
                    return BadRequest(new { message = "Không thể tạo đơn hàng mới ở trạng thái Đã hủy." });
                }

                if (normalizedStatus != "PENDING" &&
                    normalizedStatus != "PROCESSING" &&
                    normalizedStatus != "SHIPPED" &&
                    normalizedStatus != "COMPLETED")
                {
                    return BadRequest(new { message = $"Trạng thái đơn '{order.Status}' không hợp lệ." });
                }

                order.Status = normalizedStatus;
                bool deductStockNow = normalizedStatus != "PENDING";

                double calculatedTotal = 0;

                // 1. Kiểm tra tồn kho của tất cả sản phẩm trước khi tạo đơn
                foreach (var item in order.OrderItems)
                {
                    if (item.Quantity <= 0)
                    {
                        return BadRequest(new { message = "Số lượng đặt mua phải lớn hơn 0." });
                    }

                    var product = await _context.Products.FindAsync(item.ProductId);
                    if (product == null)
                    {
                        return BadRequest(new { message = $"Sản phẩm ID {item.ProductId} không tồn tại." });
                    }

                    if (product.StockQuantity < item.Quantity)
                    {
                        return BadRequest(new
                        {
                            message = $"Sản phẩm '{product.Name}' không đủ số lượng tồn kho (Tồn kho: {product.StockQuantity}, Cần bán: {item.Quantity})."
                        });
                    }

                    if (deductStockNow)
                    {
                        product.StockQuantity -= item.Quantity;
                    }

                    // Sử dụng giá của sản phẩm nếu chưa có
                    if (item.Price <= 0)
                    {
                        item.Price = product.Price;
                    }

                    // Lưu lại giá vốn tại thời điểm bán để tính lợi nhuận chính xác
                    item.CostPrice = product.CostPrice > 0 ? product.CostPrice : Math.Round(item.Price * 0.78);

                    calculatedTotal += item.Price * item.Quantity;
                }

                if (order.TotalAmount <= 0)
                {
                    order.TotalAmount = calculatedTotal;
                }

                order.OrderDate = DateTime.UtcNow;

                // Xử lý số tiền đã thanh toán (PaidAmount)
                if (order.PaidAmount < 0)
                {
                    order.PaidAmount = 0;
                }
                else if (order.PaidAmount > order.TotalAmount)
                {
                    order.PaidAmount = order.TotalAmount;
                }

                // Tự động lấy tên nhân viên lập đơn từ JWT Token nếu chưa truyền lên
                var currentUserName = User.FindFirst(ClaimTypes.Name)?.Value
                                   ?? User.FindFirst(ClaimTypes.Email)?.Value
                                   ?? "Nhân viên kho";
                var currentUserEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "";
                if (string.IsNullOrWhiteSpace(order.CreatedByName))
                {
                    order.CreatedByName = currentUserName;
                }

                // 2. Lưu đơn hàng vào CSDL
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // 3. Nếu đơn đã xuất kho (không phải PENDING) -> tạo phiếu xuất kho & cộng doanh số khách hàng
                if (deductStockNow)
                {
                    var exportVoucher = new InventoryVoucher
                    {
                        Type = "OUT",
                        VoucherDate = DateTime.UtcNow,
                        WarehouseName = "Kho chính",
                        CustomerId = customer.Id,
                        PartnerName = customer.Name,
                        DelivererName = order.CreatedByName,
                        WarehouseKeeperName = order.CreatedByName,
                        ReceiverName = customer.Name,
                        CreatedByName = order.CreatedByName,
                        Note = $"Xuất kho bán hàng - Đơn hàng #{order.Id} (Khách: {customer.Name})",
                        TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                        TotalAmount = order.TotalAmount
                    };
                    _context.InventoryVouchers.Add(exportVoucher);
                    await _context.SaveChangesAsync();
                    exportVoucher.VoucherNumber = exportVoucher.Id.ToString("D7");

                    foreach (var item in order.OrderItems)
                    {
                        var invTx = new InventoryTransaction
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
                            PartnerName = customer.Name,
                            DelivererName = order.CreatedByName,
                            WarehouseKeeperName = order.CreatedByName,
                            ReceiverName = customer.Name,
                            CreatedByName = order.CreatedByName,
                            Note = $"Xuất kho bán hàng - Đơn hàng #{order.Id} (Khách: {customer.Name})"
                        };
                        _context.InventoryTransactions.Add(invTx);
                    }

                    customer.TotalPurchased += order.TotalAmount;
                }

                _context.AuditLogs.Add(new AuditLog
                {
                    ActorEmail = currentUserEmail,
                    ActorName = currentUserName,
                    Action = "CREATE_ORDER",
                    EntityType = "Order",
                    EntityId = order.Id,
                    Details = $"Tạo đơn #{order.Id} ({order.Status}) - Khách: {customer.Name} - Tổng: {order.TotalAmount:N0}đ",
                    CreatedAt = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                return CreatedAtAction("GetOrder", new { id = order.Id }, order);
            }
            catch (Exception ex)
            {
                await dbTransaction.RollbackAsync();
                return StatusCode(500, new { message = $"Lỗi khi xử lý đơn hàng: {ex.Message}" });
            }
        }

        /// <summary>
        /// Cập nhật thanh toán / Thu nợ & trạng thái đơn hàng (đồng bộ xuất/hoàn kho nguyên tử)
        /// </summary>
        [HttpPut("{id}/Payment")]
        public async Task<IActionResult> UpdateOrderPayment(int id, [FromBody] UpdatePaymentRequest request)
        {
            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var order = await _context.Orders
                    .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.Product)
                    .Include(o => o.Customer)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    return NotFound(new { message = "Đơn hàng không tồn tại." });
                }

                if (order.Status == "CANCELLED")
                {
                    return BadRequest(new { message = "Đơn hàng đã hủy không thể chỉnh sửa trạng thái hoặc thanh toán." });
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
                    return BadRequest(new { message = $"Trạng thái '{request.Status}' không hợp lệ." });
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
                    return BadRequest(new { message = "Đơn hàng đã xuất kho không thể chuyển ngược về Chờ xử lý." });
                }

                var actorName = User.FindFirst(ClaimTypes.Name)?.Value
                             ?? User.FindFirst(ClaimTypes.Email)?.Value
                             ?? "Nhân viên kho";
                var actorEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "";

                // Chuyển từ PENDING sang trạng thái xuất kho -> Trừ tồn kho & lập phiếu xuất
                if (prevStatus == "PENDING" && newStatus != "PENDING" && newStatus != "CANCELLED")
                {
                    foreach (var item in order.OrderItems)
                    {
                        var prod = await _context.Products.FindAsync(item.ProductId);
                        if (prod == null)
                        {
                            return BadRequest(new { message = $"Sản phẩm ID {item.ProductId} không tồn tại." });
                        }
                        if (prod.StockQuantity < item.Quantity)
                        {
                            return BadRequest(new
                            {
                                message = $"Sản phẩm '{prod.Name}' không đủ tồn kho để xuất (Tồn: {prod.StockQuantity}, Cần: {item.Quantity})."
                            });
                        }
                        prod.StockQuantity -= item.Quantity;
                    }

                    var exportVoucher = new InventoryVoucher
                    {
                        Type = "OUT",
                        VoucherDate = DateTime.UtcNow,
                        WarehouseName = "Kho chính",
                        CustomerId = order.CustomerId,
                        PartnerName = order.Customer?.Name,
                        DelivererName = actorName,
                        WarehouseKeeperName = actorName,
                        ReceiverName = order.Customer?.Name,
                        CreatedByName = actorName,
                        Note = $"Xuất kho xử lý Đơn hàng #{order.Id}",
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
                            PartnerName = exportVoucher.PartnerName,
                            DelivererName = actorName,
                            WarehouseKeeperName = actorName,
                            ReceiverName = exportVoucher.PartnerName,
                            CreatedByName = actorName,
                            Note = $"Xuất kho xử lý Đơn hàng #{order.Id}"
                        });
                    }

                    if (order.Customer != null)
                    {
                        order.Customer.TotalPurchased += order.TotalAmount;
                    }
                }
                // Chuyển sang Đã hủy -> Hoàn kho nếu trước đó đã xuất kho
                else if (newStatus == "CANCELLED" && prevStatus != "PENDING")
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
                        Note = $"Hoàn kho do hủy Đơn hàng #{order.Id}",
                        TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                        TotalAmount = order.TotalAmount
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
                            Note = $"Hoàn kho do hủy Đơn hàng #{order.Id}"
                        });
                    }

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
                    : "";

                _context.AuditLogs.Add(new AuditLog
                {
                    ActorEmail = actorEmail,
                    ActorName = actorName,
                    Action = newStatus == "CANCELLED" ? "CANCEL_ORDER" : "UPDATE_ORDER",
                    EntityType = "Order",
                    EntityId = order.Id,
                    Details = $"Đơn #{order.Id}: {prevStatus} -> {newStatus}, Đã thu: {order.PaidAmount:N0}/{order.TotalAmount:N0}đ{podSummary}",
                    CreatedAt = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();
                return Ok(order);
            }
            catch (Exception ex)
            {
                await dbTransaction.RollbackAsync();
                return StatusCode(500, new { message = $"Lỗi cập nhật đơn hàng: {ex.Message}" });
            }
        }

        /// <summary>
        /// Hủy đơn hàng và tự động hoàn trả tồn kho (Chỉ dành cho Admin)
        /// </summary>
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteOrder(int id)
        {
            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var order = await _context.Orders
                    .Include(o => o.OrderItems)
                    .Include(o => o.Customer)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    return NotFound(new { message = "Đơn hàng không tồn tại." });
                }

                bool shouldRestoreStock = order.Status != "PENDING" && order.Status != "CANCELLED";

                if (shouldRestoreStock)
                {
                    // 1. Hoàn lại số lượng tồn kho cho các sản phẩm và lập phiếu nhập hoàn kho
                    var restoreVoucher = new InventoryVoucher
                    {
                        Type = "IN",
                        VoucherDate = DateTime.UtcNow,
                        WarehouseName = "Kho chính",
                        PartnerName = order.Customer?.Name,
                        DelivererName = order.Customer?.Name ?? "Khách hàng",
                        WarehouseKeeperName = "Thủ kho",
                        CreatedByName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Hệ thống",
                        Note = $"Hoàn kho do xóa Đơn hàng #{order.Id}",
                        TotalQuantity = order.OrderItems.Sum(i => i.Quantity),
                        TotalAmount = order.OrderItems.Sum(i => i.Price * i.Quantity)
                    };
                    _context.InventoryVouchers.Add(restoreVoucher);
                    await _context.SaveChangesAsync();
                    restoreVoucher.VoucherNumber = restoreVoucher.Id.ToString("D7");

                    foreach (var item in order.OrderItems)
                    {
                        var product = await _context.Products.FindAsync(item.ProductId);
                        if (product != null)
                        {
                            product.StockQuantity += item.Quantity;

                            var restoreTx = new InventoryTransaction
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
                                Note = $"Hoàn kho do xóa Đơn hàng #{order.Id}"
                            };
                            _context.InventoryTransactions.Add(restoreTx);
                        }
                    }

                    // 2. Giảm lại tổng tiền mua của khách hàng
                    if (order.Customer != null)
                    {
                        order.Customer.TotalPurchased = Math.Max(0, order.Customer.TotalPurchased - order.TotalAmount);
                    }
                }

                _context.AuditLogs.Add(new AuditLog
                {
                    ActorEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "",
                    ActorName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Admin",
                    Action = "DELETE_ORDER",
                    EntityType = "Order",
                    EntityId = order.Id,
                    Details = $"Xóa đơn #{order.Id} ({order.Status}) - Tổng: {order.TotalAmount:N0}đ",
                    CreatedAt = DateTime.UtcNow
                });

                _context.Orders.Remove(order);
                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                return Ok(new { message = $"Đã hủy đơn hàng #{id} và tự động hoàn trả tồn kho thành công." });
            }
            catch (Exception ex)
            {
                await dbTransaction.RollbackAsync();
                return StatusCode(500, new { message = $"Lỗi khi hủy đơn hàng: {ex.Message}" });
            }
        }
    }
}
