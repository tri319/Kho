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
    public class InventoryVouchersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public InventoryVouchersController(AppDbContext context)
        {
            _context = context;
        }

        public class VoucherItemRequest
        {
            public int ProductId { get; set; }
            public int Quantity { get; set; }
            public string? Unit { get; set; }
            public double UnitPrice { get; set; }
            public string? Note { get; set; }
        }

        public class CreateVoucherRequest
        {
            public string? VoucherNumber { get; set; }
            public required string Type { get; set; } // 'IN', 'OUT', 'ADJUST'
            public DateTime? VoucherDate { get; set; }
            public string? WarehouseName { get; set; }
            public int? SupplierId { get; set; }
            public int? CustomerId { get; set; }
            public string? PartnerName { get; set; }
            public string? DelivererName { get; set; }
            public string? WarehouseKeeperName { get; set; }
            public string? ReceiverName { get; set; }
            public string? AccountantName { get; set; }
            public string? ManagerName { get; set; }
            public string? Note { get; set; }
            public List<VoucherItemRequest> Items { get; set; } = new();
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryVoucher>>> GetVouchers(
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null)
        {
            IQueryable<InventoryVoucher> query = _context.InventoryVouchers
                .AsNoTracking()
                .Include(v => v.Supplier)
                .Include(v => v.Customer)
                .Include(v => v.Items)
                    .ThenInclude(i => i.Product)
                .OrderByDescending(v => v.VoucherDate)
                .ThenByDescending(v => v.Id);

            if (pageSize.HasValue && pageSize.Value > 0)
            {
                var p = Math.Max(1, page ?? 1);
                var s = Math.Clamp(pageSize.Value, 1, 200);
                query = query.Skip((p - 1) * s).Take(s);
            }

            return await query.ToListAsync();
        }

        [HttpGet("NextNumber")]
        public async Task<ActionResult<object>> GetNextVoucherNumber()
        {
            var lastId = await _context.InventoryVouchers.MaxAsync(v => (int?)v.Id) ?? 0;
            var nextNum = (lastId + 1).ToString("D7");
            return Ok(new { voucherNumber = nextNum });
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<InventoryVoucher>> GetVoucher(int id)
        {
            var voucher = await _context.InventoryVouchers
                .AsNoTracking()
                .Include(v => v.Supplier)
                .Include(v => v.Customer)
                .Include(v => v.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (voucher == null)
            {
                return NotFound(new { message = "Phiếu kho không tồn tại." });
            }

            return voucher;
        }

        [HttpPost]
        public async Task<IActionResult> CreateVoucher([FromBody] CreateVoucherRequest request)
        {
            if (request.Items == null || !request.Items.Any())
            {
                return BadRequest(new { message = "Phiếu kho phải có ít nhất 1 mặt hàng." });
            }

            var typeUpper = (request.Type ?? "").Trim().ToUpper();
            if (typeUpper != "IN" && typeUpper != "OUT" && typeUpper != "ADJUST")
            {
                return BadRequest(new { message = $"Loại phiếu '{request.Type}' không hợp lệ. Chỉ chấp nhận 'IN', 'OUT' hoặc 'ADJUST'." });
            }

            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string? resolvedPartner = request.PartnerName?.Trim();
                if (string.IsNullOrWhiteSpace(resolvedPartner))
                {
                    if (request.SupplierId.HasValue)
                    {
                        var sup = await _context.Suppliers.FindAsync(request.SupplierId.Value);
                        resolvedPartner = sup?.Name;
                    }
                    else if (request.CustomerId.HasValue)
                    {
                        var cust = await _context.Customers.FindAsync(request.CustomerId.Value);
                        resolvedPartner = cust?.Name;
                    }
                }

                var currentUserName = User.FindFirst(ClaimTypes.Name)?.Value
                                   ?? User.FindFirst(ClaimTypes.Email)?.Value
                                   ?? "Nhân viên kho";

                var voucherDate = request.VoucherDate ?? DateTime.UtcNow;
                var warehouseName = string.IsNullOrWhiteSpace(request.WarehouseName)
                    ? "Kho chính"
                    : request.WarehouseName.Trim();

                var voucher = new InventoryVoucher
                {
                    VoucherNumber = request.VoucherNumber?.Trim() ?? string.Empty,
                    Type = typeUpper,
                    VoucherDate = voucherDate,
                    WarehouseName = warehouseName,
                    SupplierId = typeUpper == "IN" ? request.SupplierId : null,
                    CustomerId = typeUpper == "OUT" ? request.CustomerId : null,
                    PartnerName = resolvedPartner,
                    DelivererName = request.DelivererName?.Trim(),
                    WarehouseKeeperName = string.IsNullOrWhiteSpace(request.WarehouseKeeperName)
                        ? currentUserName
                        : request.WarehouseKeeperName.Trim(),
                    ReceiverName = request.ReceiverName?.Trim(),
                    AccountantName = request.AccountantName?.Trim(),
                    ManagerName = request.ManagerName?.Trim(),
                    CreatedByName = currentUserName,
                    Note = request.Note?.Trim(),
                };

                int totalQty = 0;
                double totalAmt = 0;
                var itemEntities = new List<InventoryTransaction>();

                foreach (var itemReq in request.Items)
                {
                    if (itemReq.Quantity <= 0 && typeUpper != "ADJUST")
                    {
                        return BadRequest(new { message = "Số lượng từng mặt hàng phải lớn hơn 0." });
                    }
                    if (itemReq.Quantity == 0)
                    {
                        return BadRequest(new { message = "Số lượng điều chỉnh phải khác 0." });
                    }

                    var product = await _context.Products.FindAsync(itemReq.ProductId);
                    if (product == null)
                    {
                        return BadRequest(new { message = $"Sản phẩm ID {itemReq.ProductId} không tồn tại." });
                    }

                    if (typeUpper == "IN")
                    {
                        product.StockQuantity += itemReq.Quantity;
                    }
                    else if (typeUpper == "OUT")
                    {
                        if (product.StockQuantity < itemReq.Quantity)
                        {
                            return BadRequest(new
                            {
                                message = $"Sản phẩm '{product.Name}' không đủ tồn kho (Hiện còn: {product.StockQuantity}, Cần xuất: {itemReq.Quantity})."
                            });
                        }
                        product.StockQuantity -= itemReq.Quantity;
                    }
                    else
                    {
                        if (product.StockQuantity + itemReq.Quantity < 0)
                        {
                            return BadRequest(new
                            {
                                message = $"Tồn kho của '{product.Name}' sau điều chỉnh không thể âm (Hiện tại: {product.StockQuantity}, Điều chỉnh: {itemReq.Quantity})."
                            });
                        }
                        product.StockQuantity += itemReq.Quantity;
                    }

                    double unitPrice = itemReq.UnitPrice;
                    if (unitPrice <= 0)
                    {
                        unitPrice = typeUpper == "IN"
                            ? (product.CostPrice > 0 ? product.CostPrice : product.Price)
                            : product.Price;
                    }

                    double lineTotal = Math.Abs(itemReq.Quantity) * unitPrice;
                    totalQty += itemReq.Quantity;
                    totalAmt += lineTotal;

                    var tx = new InventoryTransaction
                    {
                        ProductId = product.Id,
                        Type = typeUpper,
                        Quantity = itemReq.Quantity,
                        TransactionDate = voucherDate,
                        SupplierId = typeUpper == "IN" ? request.SupplierId : null,
                        Note = string.IsNullOrWhiteSpace(itemReq.Note) ? voucher.Note : itemReq.Note.Trim(),
                        CreatedByName = currentUserName,
                        Unit = string.IsNullOrWhiteSpace(itemReq.Unit) ? "Cái" : itemReq.Unit.Trim(),
                        UnitPrice = unitPrice,
                        LineTotal = lineTotal,
                        WarehouseName = voucher.WarehouseName,
                        PartnerName = voucher.PartnerName,
                        DelivererName = voucher.DelivererName,
                        WarehouseKeeperName = voucher.WarehouseKeeperName,
                        ReceiverName = voucher.ReceiverName,
                        AccountantName = voucher.AccountantName,
                        ManagerName = voucher.ManagerName,
                    };

                    itemEntities.Add(tx);
                }

                voucher.TotalQuantity = totalQty;
                voucher.TotalAmount = totalAmt;

                _context.InventoryVouchers.Add(voucher);
                await _context.SaveChangesAsync();

                if (string.IsNullOrWhiteSpace(voucher.VoucherNumber))
                {
                    voucher.VoucherNumber = voucher.Id.ToString("D7");
                }

                foreach (var tx in itemEntities)
                {
                    tx.VoucherId = voucher.Id;
                    tx.VoucherNumber = voucher.VoucherNumber;
                    _context.InventoryTransactions.Add(tx);
                }

                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                // Load full details for response
                var created = await _context.InventoryVouchers
                    .AsNoTracking()
                    .Include(v => v.Supplier)
                    .Include(v => v.Customer)
                    .Include(v => v.Items)
                        .ThenInclude(i => i.Product)
                    .FirstOrDefaultAsync(v => v.Id == voucher.Id);

                return CreatedAtAction(nameof(GetVoucher), new { id = voucher.Id }, created);
            }
            catch (Exception ex)
            {
                await dbTransaction.RollbackAsync();
                return StatusCode(500, new { message = $"Lỗi khi lập phiếu kho: {ex.Message}" });
            }
        }
    }
}
