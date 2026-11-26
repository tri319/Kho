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
    public class InventoryTransactionsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public InventoryTransactionsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryTransaction>>> GetInventoryTransactions()
        {
            return await _context.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Product)
                .Include(t => t.Supplier)
                .OrderByDescending(t => t.TransactionDate)
                .ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<InventoryTransaction>> GetInventoryTransaction(int id)
        {
            var transaction = await _context.InventoryTransactions
                .Include(t => t.Product)
                .Include(t => t.Supplier)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (transaction == null)
            {
                return NotFound(new { message = "Phiếu kho không tồn tại." });
            }

            return transaction;
        }

        /// <summary>
        /// Tạo giao dịch xuất/nhập/điều chỉnh kho với tính toàn vẹn dữ liệu (Atomic Transaction)
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> PostInventoryTransaction(InventoryTransaction transaction)
        {
            if (transaction.Quantity <= 0 && transaction.Type?.ToUpper() != "ADJUST")
            {
                return BadRequest(new { message = "Số lượng phải lớn hơn 0." });
            }

            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var product = await _context.Products.FindAsync(transaction.ProductId);
                if (product == null)
                {
                    return BadRequest(new { message = "Sản phẩm không tồn tại trong hệ thống." });
                }

                var typeUpper = (transaction.Type ?? "").Trim().ToUpper();

                if (typeUpper == "IN")
                {
                    // Nhập kho -> Cộng tồn kho
                    product.StockQuantity += transaction.Quantity;
                }
                else if (typeUpper == "OUT")
                {
                    // Xuất kho -> Kiểm tra tồn kho trước khi trừ
                    if (product.StockQuantity < transaction.Quantity)
                    {
                        return BadRequest(new { 
                            message = $"Số lượng tồn kho không đủ để xuất kho (Hiện tại còn: {product.StockQuantity}, Cần xuất: {transaction.Quantity})." 
                        });
                    }
                    product.StockQuantity -= transaction.Quantity;
                }
                else if (typeUpper == "ADJUST")
                {
                    // Điều chỉnh kho (có thể tăng hoặc giảm)
                    if (product.StockQuantity + transaction.Quantity < 0)
                    {
                        return BadRequest(new { 
                            message = $"Số lượng tồn kho sau điều chỉnh không thể âm (Hiện tại: {product.StockQuantity}, Điều chỉnh: {transaction.Quantity})." 
                        });
                    }
                    product.StockQuantity += transaction.Quantity;
                }
                else
                {
                    return BadRequest(new { message = $"Loại phiếu '{transaction.Type}' không hợp lệ. Chỉ chấp nhận 'IN', 'OUT' hoặc 'ADJUST'." });
                }

                transaction.Type = typeUpper;
                transaction.TransactionDate = DateTime.UtcNow;
                if (string.IsNullOrWhiteSpace(transaction.CreatedByName))
                {
                    transaction.CreatedByName = User.FindFirst(ClaimTypes.Name)?.Value
                                             ?? User.FindFirst(ClaimTypes.Email)?.Value
                                             ?? "Nhân viên kho";
                }
                if (string.IsNullOrWhiteSpace(transaction.Unit))
                {
                    transaction.Unit = "Cái";
                }
                if (transaction.UnitPrice <= 0)
                {
                    transaction.UnitPrice = typeUpper == "IN"
                        ? (product.CostPrice > 0 ? product.CostPrice : product.Price)
                        : product.Price;
                }
                transaction.LineTotal = Math.Abs(transaction.Quantity) * transaction.UnitPrice;
                if (string.IsNullOrWhiteSpace(transaction.WarehouseName))
                {
                    transaction.WarehouseName = "Kho chính";
                }
                if (string.IsNullOrWhiteSpace(transaction.PartnerName) && transaction.SupplierId.HasValue)
                {
                    var sup = await _context.Suppliers.FindAsync(transaction.SupplierId.Value);
                    transaction.PartnerName = sup?.Name;
                }

                // Tự động tạo Phiếu kho (InventoryVoucher) tương ứng nếu chưa gắn VoucherId
                if (transaction.VoucherId == null)
                {
                    var voucher = new InventoryVoucher
                    {
                        VoucherNumber = transaction.VoucherNumber ?? string.Empty,
                        Type = typeUpper,
                        VoucherDate = transaction.TransactionDate,
                        WarehouseName = transaction.WarehouseName,
                        SupplierId = typeUpper == "IN" ? transaction.SupplierId : null,
                        PartnerName = transaction.PartnerName,
                        DelivererName = transaction.DelivererName,
                        WarehouseKeeperName = string.IsNullOrWhiteSpace(transaction.WarehouseKeeperName)
                            ? transaction.CreatedByName
                            : transaction.WarehouseKeeperName,
                        ReceiverName = transaction.ReceiverName,
                        AccountantName = transaction.AccountantName,
                        ManagerName = transaction.ManagerName,
                        CreatedByName = transaction.CreatedByName,
                        Note = transaction.Note,
                        TotalQuantity = transaction.Quantity,
                        TotalAmount = transaction.LineTotal
                    };
                    _context.InventoryVouchers.Add(voucher);
                    await _context.SaveChangesAsync();

                    if (string.IsNullOrWhiteSpace(voucher.VoucherNumber))
                    {
                        voucher.VoucherNumber = voucher.Id.ToString("D7");
                    }
                    transaction.VoucherId = voucher.Id;
                    transaction.VoucherNumber = voucher.VoucherNumber;
                }

                _context.InventoryTransactions.Add(transaction);
                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                return CreatedAtAction("GetInventoryTransaction", new { id = transaction.Id }, transaction);
            }
            catch (Exception ex)
            {
                await dbTransaction.RollbackAsync();
                return StatusCode(500, new { message = $"Lỗi khi xử lý giao dịch kho: {ex.Message}" });
            }
        }
    }
}
