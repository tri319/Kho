using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class InventoryService : IInventoryService
    {
        private readonly AppDbContext _context;

        public InventoryService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<InventoryTransactionDto>> GetTransactionsAsync()
        {
            var list = await _context.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Product)
                .Include(t => t.Supplier)
                .OrderByDescending(t => t.TransactionDate)
                .ToListAsync();

            return list.Select(DtoMapper.ToInventoryTransactionDto).ToList();
        }

        public async Task<ServiceResult<InventoryTransactionDto>> GetTransactionByIdAsync(int id)
        {
            var transaction = await _context.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Product)
                .Include(t => t.Supplier)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (transaction == null)
            {
                return ServiceResult<InventoryTransactionDto>.Fail(404, "Phiếu kho không tồn tại.");
            }

            return ServiceResult<InventoryTransactionDto>.Ok(DtoMapper.ToInventoryTransactionDto(transaction));
        }

        public async Task<ServiceResult<InventoryTransactionDto>> CreateTransactionAsync(
            CreateInventoryTransactionDto request,
            string actorName)
        {
            var typeUpper = (request.Type ?? string.Empty).Trim().ToUpperInvariant();
            if (typeUpper != "IN" && typeUpper != "OUT" && typeUpper != "ADJUST")
            {
                return ServiceResult<InventoryTransactionDto>.Fail(400, $"Loại phiếu '{request.Type}' không hợp lệ. Chỉ chấp nhận 'IN', 'OUT' hoặc 'ADJUST'.");
            }
            if (request.Quantity <= 0 && typeUpper != "ADJUST")
            {
                return ServiceResult<InventoryTransactionDto>.Fail(400, "Số lượng phải lớn hơn 0.");
            }
            if (request.Quantity == 0)
            {
                return ServiceResult<InventoryTransactionDto>.Fail(400, "Số lượng điều chỉnh phải khác 0.");
            }
            if (request.UnitPrice < 0m)
            {
                return ServiceResult<InventoryTransactionDto>.Fail(400, "Đơn giá không được âm.");
            }
            if (request.ProductId <= 0)
            {
                return ServiceResult<InventoryTransactionDto>.Fail(400, "Sản phẩm không hợp lệ.");
            }

            var partnerName = request.PartnerName;
            if (string.IsNullOrWhiteSpace(partnerName) && request.SupplierId.HasValue)
            {
                var sup = await _context.Suppliers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == request.SupplierId.Value);
                partnerName = sup?.Name;
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, new[] { request.ProductId });
                    if (!lockedProducts.TryGetValue(request.ProductId, out var product))
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<InventoryTransactionDto>.Fail(400, "Sản phẩm không tồn tại trong hệ thống.");
                    }

                    var stockError = ApplyStockChange(product, typeUpper, request.Quantity);
                    if (stockError != null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<InventoryTransactionDto>.Fail(400, stockError);
                    }

                    var txDate = DateTime.UtcNow;
                    var createdBy = string.IsNullOrWhiteSpace(request.CreatedByName) ? actorName : request.CreatedByName.Trim();
                    var unit = string.IsNullOrWhiteSpace(request.Unit) ? "Cái" : request.Unit.Trim();
                    var unitPrice = ResolveUnitPrice(request.UnitPrice, typeUpper, product);
                    var lineTotal = Math.Abs(request.Quantity) * unitPrice;
                    var warehouseName = string.IsNullOrWhiteSpace(request.WarehouseName) ? "Kho chính" : request.WarehouseName.Trim();

                    int? voucherId = request.VoucherId;
                    string? voucherNumber = request.VoucherNumber;

                    if (voucherId == null)
                    {
                        var voucher = new InventoryVoucher
                        {
                            VoucherNumber = voucherNumber ?? string.Empty,
                            Type = typeUpper,
                            VoucherDate = txDate,
                            WarehouseName = warehouseName,
                            SupplierId = typeUpper == "IN" ? request.SupplierId : null,
                            PartnerName = partnerName,
                            DelivererName = request.DelivererName,
                            WarehouseKeeperName = string.IsNullOrWhiteSpace(request.WarehouseKeeperName)
                                ? createdBy
                                : request.WarehouseKeeperName,
                            ReceiverName = request.ReceiverName,
                            AccountantName = request.AccountantName,
                            ManagerName = request.ManagerName,
                            CreatedByName = createdBy,
                            Note = request.Note,
                            TotalQuantity = request.Quantity,
                            TotalAmount = lineTotal
                        };
                        _context.InventoryVouchers.Add(voucher);
                        await _context.SaveChangesAsync();

                        if (string.IsNullOrWhiteSpace(voucher.VoucherNumber))
                        {
                            voucher.VoucherNumber = voucher.Id.ToString("D7");
                        }
                        voucherId = voucher.Id;
                        voucherNumber = voucher.VoucherNumber;
                    }

                    var entity = new InventoryTransaction
                    {
                        ProductId = request.ProductId,
                        Type = typeUpper,
                        Quantity = request.Quantity,
                        TransactionDate = txDate,
                        ReferenceId = request.ReferenceId,
                        SupplierId = request.SupplierId,
                        Note = request.Note,
                        CreatedByName = createdBy,
                        VoucherId = voucherId,
                        VoucherNumber = voucherNumber,
                        Unit = unit,
                        UnitPrice = unitPrice,
                        LineTotal = lineTotal,
                        WarehouseName = warehouseName,
                        PartnerName = partnerName,
                        DelivererName = request.DelivererName,
                        WarehouseKeeperName = string.IsNullOrWhiteSpace(request.WarehouseKeeperName)
                            ? createdBy
                            : request.WarehouseKeeperName,
                        ReceiverName = request.ReceiverName,
                        AccountantName = request.AccountantName,
                        ManagerName = request.ManagerName
                    };

                    _context.InventoryTransactions.Add(entity);
                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    var created = await _context.InventoryTransactions
                        .AsNoTracking()
                        .Include(t => t.Product)
                        .Include(t => t.Supplier)
                        .FirstAsync(t => t.Id == entity.Id);

                    return ServiceResult<InventoryTransactionDto>.Created(DtoMapper.ToInventoryTransactionDto(created));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<InventoryTransactionDto>.Fail(400, "Không thể xử lý giao dịch kho do vi phạm ràng buộc tồn kho hoặc dữ liệu.");
                }
                catch (Exception ex)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<InventoryTransactionDto>.Fail(500, $"Lỗi khi xử lý giao dịch kho: {ex.Message}");
                }
            });
        }

        public async Task<List<InventoryVoucherDto>> GetVouchersAsync(InventoryFilterDto filter)
        {
            IQueryable<InventoryVoucher> query = _context.InventoryVouchers
                .AsNoTracking()
                .Include(v => v.Supplier)
                .Include(v => v.Customer)
                .Include(v => v.Items)
                    .ThenInclude(i => i.Product);

            if (!string.IsNullOrWhiteSpace(filter.Type))
            {
                var t = filter.Type.Trim().ToUpperInvariant();
                query = query.Where(v => v.Type == t);
            }

            query = query
                .OrderByDescending(v => v.VoucherDate)
                .ThenByDescending(v => v.Id);

            if (filter.PageSize.HasValue && filter.PageSize.Value > 0)
            {
                var p = Math.Max(1, filter.Page ?? 1);
                var s = Math.Clamp(filter.PageSize.Value, 1, 200);
                query = query.Skip((p - 1) * s).Take(s);
            }

            var list = await query.ToListAsync();
            return list.Select(DtoMapper.ToInventoryVoucherDto).ToList();
        }

        public async Task<NextVoucherNumberDto> GetNextVoucherNumberAsync()
        {
            var lastId = await _context.InventoryVouchers.MaxAsync(v => (int?)v.Id) ?? 0;
            return new NextVoucherNumberDto
            {
                VoucherNumber = (lastId + 1).ToString("D7")
            };
        }

        public async Task<ServiceResult<InventoryVoucherDto>> GetVoucherByIdAsync(int id)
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
                return ServiceResult<InventoryVoucherDto>.Fail(404, "Phiếu kho không tồn tại.");
            }

            return ServiceResult<InventoryVoucherDto>.Ok(DtoMapper.ToInventoryVoucherDto(voucher));
        }

        public async Task<ServiceResult<InventoryVoucherDto>> CreateVoucherAsync(
            CreateVoucherRequestDto request,
            string actorName)
        {
            if (request.Items == null || !request.Items.Any())
            {
                return ServiceResult<InventoryVoucherDto>.Fail(400, "Phiếu kho phải có ít nhất 1 mặt hàng.");
            }

            var typeUpper = (request.Type ?? string.Empty).Trim().ToUpperInvariant();
            if (typeUpper != "IN" && typeUpper != "OUT" && typeUpper != "ADJUST")
            {
                return ServiceResult<InventoryVoucherDto>.Fail(400, $"Loại phiếu '{request.Type}' không hợp lệ. Chỉ chấp nhận 'IN', 'OUT' hoặc 'ADJUST'.");
            }

            foreach (var itemReq in request.Items)
            {
                if (itemReq.ProductId <= 0)
                {
                    return ServiceResult<InventoryVoucherDto>.Fail(400, $"Sản phẩm ID {itemReq.ProductId} không tồn tại.");
                }
                if (itemReq.Quantity <= 0 && typeUpper != "ADJUST")
                {
                    return ServiceResult<InventoryVoucherDto>.Fail(400, "Số lượng từng mặt hàng phải lớn hơn 0.");
                }
                if (itemReq.Quantity == 0)
                {
                    return ServiceResult<InventoryVoucherDto>.Fail(400, "Số lượng điều chỉnh phải khác 0.");
                }
                if (itemReq.UnitPrice < 0m)
                {
                    return ServiceResult<InventoryVoucherDto>.Fail(400, "Đơn giá từng mặt hàng không được âm.");
                }
            }

            // Cộng dồn số lượng biến động theo từng ProductId để kiểm tra chính xác trước khi ghi
            var aggregatedQuantities = StockLockHelper.AggregateQuantitiesByProduct(
                request.Items.Select(i => (i.ProductId, i.Quantity)));

            string? resolvedPartner = request.PartnerName?.Trim();
            if (string.IsNullOrWhiteSpace(resolvedPartner))
            {
                if (request.SupplierId.HasValue)
                {
                    var sup = await _context.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SupplierId.Value);
                    resolvedPartner = sup?.Name;
                }
                else if (request.CustomerId.HasValue)
                {
                    var cust = await _context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value);
                    resolvedPartner = cust?.Name;
                }
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    // Khóa tuần tự các Product theo Id tăng dần bằng WITH (UPDLOCK, ROWLOCK)
                    var lockedProducts = await StockLockHelper.LockProductsAsync(_context, aggregatedQuantities.Keys);

                    foreach (var (productId, aggregatedQty) in aggregatedQuantities)
                    {
                        if (!lockedProducts.TryGetValue(productId, out var product))
                        {
                            await dbTransaction.RollbackAsync();
                            return ServiceResult<InventoryVoucherDto>.Fail(400, $"Sản phẩm ID {productId} không tồn tại.");
                        }

                        var stockError = ApplyStockChange(product, typeUpper, aggregatedQty, forVoucherItem: true);
                        if (stockError != null)
                        {
                            await dbTransaction.RollbackAsync();
                            return ServiceResult<InventoryVoucherDto>.Fail(400, stockError);
                        }
                    }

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
                            ? actorName
                            : request.WarehouseKeeperName.Trim(),
                        ReceiverName = request.ReceiverName?.Trim(),
                        AccountantName = request.AccountantName?.Trim(),
                        ManagerName = request.ManagerName?.Trim(),
                        CreatedByName = actorName,
                        Note = request.Note?.Trim()
                    };

                    int totalQty = 0;
                    decimal totalAmt = 0m;
                    var itemEntities = new List<InventoryTransaction>(request.Items.Count);

                    foreach (var itemReq in request.Items)
                    {
                        var product = lockedProducts[itemReq.ProductId];
                        var unitPrice = ResolveUnitPrice(itemReq.UnitPrice, typeUpper, product);
                        var lineTotal = Math.Abs(itemReq.Quantity) * unitPrice;
                        totalQty += itemReq.Quantity;
                        totalAmt += lineTotal;

                        itemEntities.Add(new InventoryTransaction
                        {
                            ProductId = product.Id,
                            Type = typeUpper,
                            Quantity = itemReq.Quantity,
                            TransactionDate = voucherDate,
                            SupplierId = typeUpper == "IN" ? request.SupplierId : null,
                            Note = string.IsNullOrWhiteSpace(itemReq.Note) ? voucher.Note : itemReq.Note.Trim(),
                            CreatedByName = actorName,
                            Unit = string.IsNullOrWhiteSpace(itemReq.Unit) ? "Cái" : itemReq.Unit.Trim(),
                            UnitPrice = unitPrice,
                            LineTotal = lineTotal,
                            WarehouseName = voucher.WarehouseName,
                            PartnerName = voucher.PartnerName,
                            DelivererName = voucher.DelivererName,
                            WarehouseKeeperName = voucher.WarehouseKeeperName,
                            ReceiverName = voucher.ReceiverName,
                            AccountantName = voucher.AccountantName,
                            ManagerName = voucher.ManagerName
                        });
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

                    var created = await _context.InventoryVouchers
                        .AsNoTracking()
                        .Include(v => v.Supplier)
                        .Include(v => v.Customer)
                        .Include(v => v.Items)
                            .ThenInclude(i => i.Product)
                        .FirstAsync(v => v.Id == voucher.Id);

                    return ServiceResult<InventoryVoucherDto>.Created(DtoMapper.ToInventoryVoucherDto(created));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<InventoryVoucherDto>.Fail(400, "Không thể lập phiếu kho do vi phạm ràng buộc tồn kho hoặc dữ liệu.");
                }
                catch (Exception ex)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<InventoryVoucherDto>.Fail(500, $"Lỗi khi lập phiếu kho: {ex.Message}");
                }
            });
        }

        private static string? ApplyStockChange(Product product, string typeUpper, int quantity, bool forVoucherItem = false)
        {
            switch (typeUpper)
            {
                case "IN":
                    product.StockQuantity += quantity;
                    return null;

                case "OUT":
                    if (product.StockQuantity < quantity)
                    {
                        return forVoucherItem
                            ? $"Sản phẩm '{product.Name}' không đủ tồn kho (Hiện còn: {product.StockQuantity}, Cần xuất: {quantity})."
                            : $"Số lượng tồn kho không đủ để xuất kho (Hiện tại còn: {product.StockQuantity}, Cần xuất: {quantity}).";
                    }
                    product.StockQuantity -= quantity;
                    return null;

                case "ADJUST":
                    if (product.StockQuantity + quantity < 0)
                    {
                        return forVoucherItem
                            ? $"Tồn kho của '{product.Name}' sau điều chỉnh không thể âm (Hiện tại: {product.StockQuantity}, Điều chỉnh: {quantity})."
                            : $"Số lượng tồn kho sau điều chỉnh không thể âm (Hiện tại: {product.StockQuantity}, Điều chỉnh: {quantity}).";
                    }
                    product.StockQuantity += quantity;
                    return null;

                default:
                    return $"Loại phiếu '{typeUpper}' không hợp lệ. Chỉ chấp nhận 'IN', 'OUT' hoặc 'ADJUST'.";
            }
        }

        private static decimal ResolveUnitPrice(decimal requestedPrice, string typeUpper, Product product)
        {
            if (requestedPrice > 0m) return requestedPrice;
            return typeUpper == "IN"
                ? (product.CostPrice > 0m ? product.CostPrice : product.Price)
                : product.Price;
        }
    }
}
