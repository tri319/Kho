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
    public class ProductsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ProductsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Product>>> GetProducts()
        {
            return await _context.Products.AsNoTracking().ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Product>> GetProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);

            if (product == null)
            {
                return NotFound(new { message = "Sản phẩm không tồn tại." });
            }

            return product;
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutProduct(int id, Product product)
        {
            if (id != product.Id)
            {
                return BadRequest(new { message = "ID sản phẩm không khớp." });
            }

            product.Sku = product.Sku.Trim();
            product.Name = product.Name.Trim();

            if (string.IsNullOrWhiteSpace(product.Sku) || string.IsNullOrWhiteSpace(product.Name))
            {
                return BadRequest(new { message = "Mã SKU và tên sản phẩm không được để trống." });
            }
            if (product.Price < 0 || product.CostPrice < 0 || product.StockQuantity < 0 || product.MinStockLevel < 0)
            {
                return BadRequest(new { message = "Giá bán, giá vốn và tồn kho không được âm." });
            }

            var skuLower = product.Sku.ToLower();
            if (await _context.Products.AnyAsync(p => p.Id != id && p.Sku.ToLower() == skuLower))
            {
                return BadRequest(new { message = $"Mã SKU '{product.Sku}' đã được sử dụng cho sản phẩm khác." });
            }

            _context.Entry(product).State = EntityState.Modified;

            try
            {
                _context.AuditLogs.Add(new AuditLog
                {
                    ActorEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "",
                    ActorName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Nhân viên",
                    Action = "UPDATE_PRODUCT",
                    EntityType = "Product",
                    EntityId = id,
                    Details = $"Cập nhật [{product.Sku}] {product.Name} | Bán: {product.Price:N0}đ | Vốn: {product.CostPrice:N0}đ | Tồn: {product.StockQuantity}",
                    CreatedAt = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ProductExists(id))
                {
                    return NotFound(new { message = "Sản phẩm không tồn tại." });
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        [HttpPost]
        public async Task<ActionResult<Product>> PostProduct(Product product)
        {
            product.Sku = product.Sku.Trim();
            product.Name = product.Name.Trim();

            if (string.IsNullOrWhiteSpace(product.Sku) || string.IsNullOrWhiteSpace(product.Name))
            {
                return BadRequest(new { message = "Mã SKU và tên sản phẩm không được để trống." });
            }
            if (product.Price < 0 || product.CostPrice < 0 || product.StockQuantity < 0 || product.MinStockLevel < 0)
            {
                return BadRequest(new { message = "Giá bán, giá vốn và tồn kho không được âm." });
            }

            var skuLower = product.Sku.ToLower();
            if (await _context.Products.AnyAsync(p => p.Sku.ToLower() == skuLower))
            {
                return BadRequest(new { message = $"Mã SKU '{product.Sku}' đã tồn tại trong hệ thống." });
            }

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            _context.AuditLogs.Add(new AuditLog
            {
                ActorEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "",
                ActorName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Nhân viên",
                Action = "CREATE_PRODUCT",
                EntityType = "Product",
                EntityId = product.Id,
                Details = $"Thêm mới [{product.Sku}] {product.Name} | Bán: {product.Price:N0}đ | Tồn: {product.StockQuantity}",
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetProduct", new { id = product.Id }, product);
        }

        // Chỉ Admin mới có quyền xóa sản phẩm
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound(new { message = "Sản phẩm không tồn tại." });
            }

            bool usedInOrders = await _context.OrderItems.AnyAsync(oi => oi.ProductId == id);
            bool usedInTx = await _context.InventoryTransactions.AnyAsync(tx => tx.ProductId == id);
            if (usedInOrders || usedInTx)
            {
                return BadRequest(new { message = $"Không thể xóa '{product.Name}' vì đã phát sinh giao dịch đơn hàng hoặc phiếu kho." });
            }

            _context.Products.Remove(product);
            _context.AuditLogs.Add(new AuditLog
            {
                ActorEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "",
                ActorName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Admin",
                Action = "DELETE_PRODUCT",
                EntityType = "Product",
                EntityId = id,
                Details = $"Xóa sản phẩm [{product.Sku}] {product.Name}",
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.Id == id);
        }
    }
}
