using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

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
        private readonly int _maxUnpagedItems;

        public ProductService(
            AppDbContext context,
            IAuditLogService auditLogService,
            IConfiguration? configuration = null)
        {
            _context = context;
            _auditLogService = auditLogService;
            _maxUnpagedItems = Math.Clamp(configuration?.GetValue<int?>("Pagination:MaxUnpagedItems") ?? 1000, 1, 5000);
        }

        public Task<List<ProductDto>> GetAllAsync()
            => GetAllAsync(null);

        public async Task<List<ProductDto>> GetAllAsync(ProductFilterQueryDto? filter)
        {
            var query = BuildFilteredQuery(filter, applyDefaultOrdering: true)
                .Take(_maxUnpagedItems);
            var products = await query.ToListAsync();
            return products.Select(DtoMapper.ToProductDto).ToList();
        }

        public async Task<PagedResultDto<ProductDto>> GetPagedAsync(ProductPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);
            var todayUtc = DateTime.UtcNow.Date;
            var expiry30Limit = todayUtc.AddDays(31);

            var filteredQuery = BuildFilteredQuery(query, applyDefaultOrdering: true);

            var agg = await filteredQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalStockUnits = g.Sum(p => (int?)p.StockQuantity) ?? 0,
                    TotalStockValue = g.Sum(p => (decimal?)(p.CostPrice * p.StockQuantity)) ?? 0m,
                    TotalStockRetailValue = g.Sum(p => (decimal?)(p.Price * p.StockQuantity)) ?? 0m,
                    LowStockCount = g.Count(p => p.StockQuantity <= p.MinStockLevel),
                    ExpiringCount = g.Count(p => p.ExpiryDate != null && p.ExpiryDate < expiry30Limit)
                })
                .FirstOrDefaultAsync();

            var totalCount = agg?.TotalCount ?? 0;
            List<ProductDto> items;
            bool? hasNextOverride = null;

            var sortNorm = (query.SortBy ?? "default").Trim().ToLowerInvariant();
            if (totalCount == 0)
            {
                items = new List<ProductDto>();
            }
            else if (query.AfterId.HasValue && query.AfterId.Value > 0 && (sortNorm is "" or "default" or "newest"))
            {
                var afterId = query.AfterId.Value;
                var cursorDate = query.CursorDate ?? await _context.Products
                    .AsNoTracking()
                    .Where(p => p.Id == afterId)
                    .Select(p => (DateTime?)p.CreatedAt)
                    .FirstOrDefaultAsync();

                var keysetQuery = BuildFilteredQuery(query, applyDefaultOrdering: false);
                if (cursorDate.HasValue)
                {
                    var cd = cursorDate.Value;
                    keysetQuery = keysetQuery.Where(p => p.CreatedAt < cd || (p.CreatedAt == cd && p.Id < afterId));
                }
                else
                {
                    keysetQuery = keysetQuery.Where(p => p.Id < afterId);
                }

                var fetched = await keysetQuery
                    .OrderByDescending(p => p.CreatedAt)
                    .ThenByDescending(p => p.Id)
                    .Take(safePageSize + 1)
                    .Select(p => new ProductDto
                    {
                        Id = p.Id,
                        Sku = p.Sku,
                        Name = p.Name,
                        CategoryId = p.CategoryId,
                        Price = p.Price,
                        CostPrice = p.CostPrice,
                        ImageUrl = p.ImageUrl,
                        StockQuantity = p.StockQuantity,
                        MinStockLevel = p.MinStockLevel,
                        ExpiryDate = p.ExpiryDate,
                        ManufacturingDate = p.ManufacturingDate,
                        CreatedAt = p.CreatedAt
                    })
                    .ToListAsync();

                hasNextOverride = fetched.Count > safePageSize;
                items = hasNextOverride.Value ? fetched.Take(safePageSize).ToList() : fetched;
            }
            else
            {
                items = await filteredQuery
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Select(p => new ProductDto
                    {
                        Id = p.Id,
                        Sku = p.Sku,
                        Name = p.Name,
                        CategoryId = p.CategoryId,
                        Price = p.Price,
                        CostPrice = p.CostPrice,
                        ImageUrl = p.ImageUrl,
                        StockQuantity = p.StockQuantity,
                        MinStockLevel = p.MinStockLevel,
                        ExpiryDate = p.ExpiryDate,
                        ManufacturingDate = p.ManufacturingDate,
                        CreatedAt = p.CreatedAt
                    })
                    .ToListAsync();
            }

            var lastItem = items.Count > 0 ? items[^1] : null;

            return PagedResultDto<ProductDto>.Create(
                items,
                safePage,
                safePageSize,
                totalCount,
                new PagedSummaryDto
                {
                    TotalStockUnits = agg?.TotalStockUnits ?? 0,
                    TotalStockValue = agg?.TotalStockValue ?? 0m,
                    TotalStockRetailValue = agg?.TotalStockRetailValue ?? 0m,
                    LowStockCount = agg?.LowStockCount ?? 0,
                    ExpiringCount = agg?.ExpiringCount ?? 0
                },
                hasNextOverride: hasNextOverride,
                nextCursorId: lastItem?.Id,
                nextCursorDate: lastItem?.CreatedAt);
        }

        private IQueryable<Product> BuildFilteredQuery(ProductFilterQueryDto? filter, bool applyDefaultOrdering)
        {
            var query = _context.Products.AsNoTracking().AsQueryable();

            if (filter != null)
            {
                var todayUtc = DateTime.UtcNow.Date;
                var nowUtc = DateTime.UtcNow;

                if (!string.IsNullOrWhiteSpace(filter.Search))
                {
                    var q = filter.Search.Trim();
                    query = query.Where(p => p.Sku.StartsWith(q) || p.Name.Contains(q));
                }

                if (filter.CategoryId.HasValue && filter.CategoryId.Value > 0)
                {
                    query = query.Where(p => p.CategoryId == filter.CategoryId.Value);
                }

                if (filter.ExpiryWithinDays.HasValue)
                {
                    var days = Math.Max(0, filter.ExpiryWithinDays.Value);
                    var limitDate = todayUtc.AddDays(days + 1);
                    query = query.Where(p => p.ExpiryDate != null && p.ExpiryDate >= todayUtc && p.ExpiryDate < limitDate);
                }

                if (filter.StockAgeOverDays.HasValue)
                {
                    var ageDays = Math.Max(0, filter.StockAgeOverDays.Value);
                    var cutoffDate = nowUtc.AddDays(-ageDays);
                    query = query.Where(p => p.ExpiryDate == null && p.CreatedAt < cutoffDate);
                }

                if (filter.ExpiryFrom.HasValue)
                {
                    var ef = filter.ExpiryFrom.Value.Date;
                    query = query.Where(p => p.ExpiryDate != null && p.ExpiryDate >= ef);
                }

                if (filter.ExpiryTo.HasValue)
                {
                    var et = filter.ExpiryTo.Value.Date.AddDays(1);
                    query = query.Where(p => p.ExpiryDate != null && p.ExpiryDate < et);
                }

                if (filter.CreatedFrom.HasValue)
                {
                    var cf = filter.CreatedFrom.Value.Date;
                    query = query.Where(p => p.CreatedAt >= cf);
                }

                if (filter.CreatedTo.HasValue)
                {
                    var ct = filter.CreatedTo.Value.Date.AddDays(1);
                    query = query.Where(p => p.CreatedAt < ct);
                }

                var stockStatus = (filter.StockStatus ?? "all").Trim().ToLowerInvariant();
                query = stockStatus switch
                {
                    "in_stock" => query.Where(p => p.StockQuantity > p.MinStockLevel),
                    "low_stock" => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.MinStockLevel),
                    "low_stock_all" => query.Where(p => p.StockQuantity <= p.MinStockLevel),
                    "out_of_stock" => query.Where(p => p.StockQuantity <= 0),
                    "sellable" => query.Where(p => p.StockQuantity > 0),
                    "expired" => query.Where(p => p.ExpiryDate != null && p.ExpiryDate < todayUtc),
                    "expiring" => query.Where(p => p.ExpiryDate != null && p.ExpiryDate < todayUtc.AddDays(31)),
                    "old_stock" => query.Where(p => p.ExpiryDate == null && p.CreatedAt < nowUtc.AddDays(-60)),
                    _ => query
                };

                var sortBy = (filter.SortBy ?? "default").Trim().ToLowerInvariant();
                query = sortBy switch
                {
                    "fefo_asc" => query.OrderBy(p => p.ExpiryDate == null ? 1 : 0).ThenBy(p => p.ExpiryDate).ThenBy(p => p.Id),
                    "aging_desc" => query.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id),
                    "stock_value_desc" => query.OrderByDescending(p => p.CostPrice * p.StockQuantity).ThenBy(p => p.Id),
                    "price_asc" => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
                    "price_desc" => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
                    "stock_asc" => query.OrderBy(p => p.StockQuantity).ThenBy(p => p.Id),
                    "name_asc" => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
                    _ => applyDefaultOrdering ? query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id) : query
                };
            }
            else if (applyDefaultOrdering)
            {
                query = query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id);
            }

            return query;
        }

        public async Task<ServiceResult<ProductDto>> GetByIdAsync(int id)
        {
            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
            {
                return ServiceResult<ProductDto>.Fail(404, "Sản phẩm không tồn tại.");
            }

            return ServiceResult<ProductDto>.Ok(DtoMapper.ToProductDto(product));
        }

        public async Task<ServiceResult<List<ProductBatchDto>>> GetBatchesAsync(int productId)
        {
            var exists = await _context.Products.AsNoTracking().AnyAsync(p => p.Id == productId);
            if (!exists)
            {
                return ServiceResult<List<ProductBatchDto>>.Fail(404, "Sản phẩm không tồn tại.");
            }

            var batches = await _context.ProductBatches
                .AsNoTracking()
                .Where(b => b.ProductId == productId)
                .OrderBy(b => b.Quantity > 0 ? 0 : 1)
                .ThenBy(b => b.ExpiryDate.HasValue ? 0 : 1)
                .ThenBy(b => b.ExpiryDate)
                .ThenBy(b => b.CreatedAt)
                .ThenBy(b => b.Id)
                .ToListAsync();

            return ServiceResult<List<ProductBatchDto>>.Ok(batches.Select(DtoMapper.ToProductBatchDto).ToList());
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

            if (await _context.Products.AnyAsync(p => p.Sku == sku))
            {
                return ServiceResult<ProductDto>.Fail(400, $"Mã SKU '{sku}' đã tồn tại trong hệ thống.");
            }
            if (!await _context.Categories.AsNoTracking().AnyAsync(c => c.Id == request.CategoryId))
            {
                return ServiceResult<ProductDto>.Fail(400, $"Danh mục ID {request.CategoryId} không tồn tại.");
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var nowUtc = DateTime.UtcNow;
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
                        CreatedAt = nowUtc
                    };

                    _context.Products.Add(product);
                    await _context.SaveChangesAsync();

                    if (product.StockQuantity > 0)
                    {
                        var openingUnitCost = product.CostPrice > 0m ? product.CostPrice : product.Price;
                        var openingNote = $"Tồn kho đầu kỳ khi tạo sản phẩm [{product.Sku}]";

                        var openingVoucher = new InventoryVoucher
                        {
                            Type = "IN",
                            VoucherDate = nowUtc,
                            WarehouseName = "Kho chính",
                            WarehouseKeeperName = actorName,
                            CreatedByName = actorName,
                            Note = openingNote,
                            TotalQuantity = product.StockQuantity,
                            TotalAmount = openingUnitCost * product.StockQuantity
                        };
                        _context.InventoryVouchers.Add(openingVoucher);
                        await _context.SaveChangesAsync();
                        openingVoucher.VoucherNumber = openingVoucher.Id.ToString("D7");

                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            ProductId = product.Id,
                            Type = "IN",
                            Quantity = product.StockQuantity,
                            TransactionDate = nowUtc,
                            ReferenceId = product.Id,
                            ReferenceType = "OPENING_STOCK",
                            VoucherId = openingVoucher.Id,
                            VoucherNumber = openingVoucher.VoucherNumber,
                            Unit = "Cái",
                            UnitPrice = openingUnitCost,
                            LineTotal = openingUnitCost * product.StockQuantity,
                            WarehouseName = openingVoucher.WarehouseName,
                            WarehouseKeeperName = actorName,
                            CreatedByName = actorName,
                            Note = openingNote
                        });

                        await ProductBatchHelper.ImportToBatchAsync(
                            _context,
                            product,
                            product.StockQuantity,
                            openingUnitCost,
                            batchNumber: null,
                            product.ManufacturingDate,
                            product.ExpiryDate,
                            nowUtc);
                    }

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        "CREATE_PRODUCT",
                        "Product",
                        product.Id,
                        $"Thêm mới [{product.Sku}] {product.Name} | Bán: {product.Price:N0}đ | Tồn: {product.StockQuantity}");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();
                    return ServiceResult<ProductDto>.Created(DtoMapper.ToProductDto(product));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<ProductDto>.Fail(400, "Không thể tạo sản phẩm do mã SKU trùng hoặc danh mục không hợp lệ.");
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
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

            if (await _context.Products.AsNoTracking().AnyAsync(p => p.Id != id && p.Sku == sku))
            {
                return ServiceResult.Fail(400, $"Mã SKU '{sku}' đã được sử dụng cho sản phẩm khác.");
            }
            if (!await _context.Categories.AsNoTracking().AnyAsync(c => c.Id == request.CategoryId))
            {
                return ServiceResult.Fail(400, $"Danh mục ID {request.CategoryId} không tồn tại.");
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var locked = await StockLockHelper.LockProductsAsync(_context, new[] { id });
                    if (!locked.TryGetValue(id, out var product))
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult.Fail(404, "Sản phẩm không tồn tại.");
                    }

                    if (request.StockQuantity != product.StockQuantity)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult.Fail(400,
                            "Không được phép chỉnh sửa trực tiếp số lượng tồn kho trên thông tin sản phẩm. Vui lòng lập phiếu kiểm kê/nhập/xuất kho (ADJUST/IN/OUT) để đồng bộ sổ kho và lô hàng.");
                    }

                    product.Sku = sku;
                    product.Name = name;
                    product.CategoryId = request.CategoryId;
                    product.Price = request.Price;
                    product.CostPrice = request.CostPrice;
                    product.ImageUrl = request.ImageUrl;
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
                    await dbTransaction.CommitAsync();
                    return ServiceResult.NoContent();
                }
                catch (DbUpdateConcurrencyException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult.Fail(409, "Thông tin sản phẩm vừa thay đổi bởi giao dịch khác (RowVersion không khớp). Vui lòng tải lại dữ liệu và thử lại.");
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult.Fail(400, "Không thể cập nhật sản phẩm do vi phạm ràng buộc tồn kho hoặc dữ liệu.");
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
        }

        public async Task<ServiceResult> DeleteAsync(int id, string actorEmail, string actorName)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var locked = await StockLockHelper.LockProductsAsync(_context, new[] { id });
                    if (!locked.TryGetValue(id, out var product))
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult.Fail(404, "Sản phẩm không tồn tại.");
                    }

                    bool usedInOrders = await _context.OrderItems.AnyAsync(oi => oi.ProductId == id);
                    bool usedInTx = await _context.InventoryTransactions.AnyAsync(tx => tx.ProductId == id);
                    if (usedInOrders || usedInTx)
                    {
                        await dbTransaction.RollbackAsync();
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
                    await dbTransaction.CommitAsync();

                    return ServiceResult.NoContent();
                }
                catch (DbUpdateConcurrencyException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult.Fail(409, "Sản phẩm vừa thay đổi bởi giao dịch khác. Vui lòng thử lại.");
                }
            });
        }
    }
}
