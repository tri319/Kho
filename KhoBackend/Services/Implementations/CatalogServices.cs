using KhoBackend.Data;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Common;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class CategoryService : ICategoryService
    {
        private readonly AppDbContext _context;

        public CategoryService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<CategoryDto>> GetAllAsync()
        {
            return await _context.Categories
                .AsNoTracking()
                .Select(c => new CategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description
                })
                .ToListAsync();
        }

        public async Task<ServiceResult<CategoryDto>> GetByIdAsync(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return ServiceResult<CategoryDto>.Fail(404, "Danh mục không tồn tại.");
            }

            return ServiceResult<CategoryDto>.Ok(DtoMapper.ToCategoryDto(category));
        }

        public async Task<ServiceResult<CategoryDto>> CreateAsync(CreateCategoryDto request)
        {
            var category = new Category
            {
                Name = request.Name.Trim(),
                Description = request.Description?.Trim()
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            return ServiceResult<CategoryDto>.Created(DtoMapper.ToCategoryDto(category));
        }

        public async Task<ServiceResult> UpdateAsync(int id, UpdateCategoryDto request)
        {
            if (id != request.Id)
            {
                return ServiceResult.Fail(400, "ID danh mục không khớp.");
            }

            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return ServiceResult.Fail(404, "Danh mục không tồn tại.");
            }

            category.Name = request.Name.Trim();
            category.Description = request.Description?.Trim();
            await _context.SaveChangesAsync();

            return ServiceResult.NoContent();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return ServiceResult.Fail(404, "Danh mục không tồn tại.");
            }

            var prodCount = await _context.Products.CountAsync(p => p.CategoryId == id);
            if (prodCount > 0)
            {
                return ServiceResult.Fail(400, $"Không thể xóa danh mục '{category.Name}' vì đang có {prodCount} sản phẩm.");
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            return ServiceResult.NoContent();
        }
    }

    public class ProductService : IProductService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;

        public ProductService(AppDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<List<ProductDto>> GetAllAsync()
        {
            var products = await _context.Products.AsNoTracking().ToListAsync();
            return products.Select(DtoMapper.ToProductDto).ToList();
        }

        public async Task<ServiceResult<ProductDto>> GetByIdAsync(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return ServiceResult<ProductDto>.Fail(404, "Sản phẩm không tồn tại.");
            }

            return ServiceResult<ProductDto>.Ok(DtoMapper.ToProductDto(product));
        }

        public async Task<ServiceResult<ProductDto>> CreateAsync(CreateProductDto request, string actorEmail, string actorName)
        {
            var sku = (request.Sku ?? string.Empty).Trim();
            var name = (request.Name ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(name))
            {
                return ServiceResult<ProductDto>.Fail(400, "Mã SKU và tên sản phẩm không được để trống.");
            }
            if (request.Price < 0 || request.CostPrice < 0 || request.StockQuantity < 0 || request.MinStockLevel < 0)
            {
                return ServiceResult<ProductDto>.Fail(400, "Giá bán, giá vốn và tồn kho không được âm.");
            }

            var skuLower = sku.ToLower();
            if (await _context.Products.AnyAsync(p => p.Sku.ToLower() == skuLower))
            {
                return ServiceResult<ProductDto>.Fail(400, $"Mã SKU '{sku}' đã tồn tại trong hệ thống.");
            }

            var product = new Product
            {
                Sku = sku,
                Name = name,
                CategoryId = request.CategoryId,
                Price = request.Price,
                CostPrice = request.CostPrice,
                ImageUrl = request.ImageUrl,
                StockQuantity = request.StockQuantity,
                MinStockLevel = request.MinStockLevel,
                ExpiryDate = request.ExpiryDate,
                ManufacturingDate = request.ManufacturingDate,
                CreatedAt = DateTime.UtcNow
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            await _auditLogService.AddLogAsync(
                actorEmail,
                actorName,
                "CREATE_PRODUCT",
                "Product",
                product.Id,
                $"Thêm mới [{product.Sku}] {product.Name} | Bán: {product.Price:N0}đ | Tồn: {product.StockQuantity}");

            return ServiceResult<ProductDto>.Created(DtoMapper.ToProductDto(product));
        }

        public async Task<ServiceResult> UpdateAsync(int id, UpdateProductDto request, string actorEmail, string actorName)
        {
            if (id != request.Id)
            {
                return ServiceResult.Fail(400, "ID sản phẩm không khớp.");
            }

            var sku = (request.Sku ?? string.Empty).Trim();
            var name = (request.Name ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(name))
            {
                return ServiceResult.Fail(400, "Mã SKU và tên sản phẩm không được để trống.");
            }
            if (request.Price < 0 || request.CostPrice < 0 || request.StockQuantity < 0 || request.MinStockLevel < 0)
            {
                return ServiceResult.Fail(400, "Giá bán, giá vốn và tồn kho không được âm.");
            }

            var skuLower = sku.ToLower();
            if (await _context.Products.AnyAsync(p => p.Id != id && p.Sku.ToLower() == skuLower))
            {
                return ServiceResult.Fail(400, $"Mã SKU '{sku}' đã được sử dụng cho sản phẩm khác.");
            }

            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return ServiceResult.Fail(404, "Sản phẩm không tồn tại.");
            }

            product.Sku = sku;
            product.Name = name;
            product.CategoryId = request.CategoryId;
            product.Price = request.Price;
            product.CostPrice = request.CostPrice;
            product.ImageUrl = request.ImageUrl;
            product.StockQuantity = request.StockQuantity;
            product.MinStockLevel = request.MinStockLevel;
            product.ExpiryDate = request.ExpiryDate;
            product.ManufacturingDate = request.ManufacturingDate;

            _auditLogService.AddLog(
                actorEmail,
                actorName,
                "UPDATE_PRODUCT",
                "Product",
                id,
                $"Cập nhật [{product.Sku}] {product.Name} | Bán: {product.Price:N0}đ | Vốn: {product.CostPrice:N0}đ | Tồn: {product.StockQuantity}");

            await _context.SaveChangesAsync();
            return ServiceResult.NoContent();
        }

        public async Task<ServiceResult> DeleteAsync(int id, string actorEmail, string actorName)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return ServiceResult.Fail(404, "Sản phẩm không tồn tại.");
            }

            bool usedInOrders = await _context.OrderItems.AnyAsync(oi => oi.ProductId == id);
            bool usedInTx = await _context.InventoryTransactions.AnyAsync(tx => tx.ProductId == id);
            if (usedInOrders || usedInTx)
            {
                return ServiceResult.Fail(400, $"Không thể xóa '{product.Name}' vì đã phát sinh giao dịch đơn hàng hoặc phiếu kho.");
            }

            _context.Products.Remove(product);
            _auditLogService.AddLog(
                actorEmail,
                actorName,
                "DELETE_PRODUCT",
                "Product",
                id,
                $"Xóa sản phẩm [{product.Sku}] {product.Name}");
            await _context.SaveChangesAsync();

            return ServiceResult.NoContent();
        }
    }
}
