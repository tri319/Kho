using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;
using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Inventory
{
    internal sealed class InventoryQueryHandler
    {
        private readonly AppDbContext _context;
        private readonly int _maxUnpagedItems;

        public InventoryQueryHandler(AppDbContext context, int maxUnpagedItems)
        {
            _context = context;
            _maxUnpagedItems = maxUnpagedItems;
        }

        public async Task<List<InventoryTransactionDto>> GetTransactionsAsync()
        {
            var list = await _context.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Product)
                .Include(t => t.Supplier)
                .OrderByDescending(t => t.TransactionDate)
                .ThenByDescending(t => t.Id)
                .Take(_maxUnpagedItems)
                .ToListAsync();

            return list.Select(DtoMapper.ToInventoryTransactionDto).ToList();
        }

        public async Task<PagedResultDto<InventoryTransactionDto>> GetTransactionsPagedAsync(InventoryPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);

            IQueryable<InventoryTransaction> baseQuery = _context.InventoryTransactions.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(query.Type) && query.Type.Trim().ToUpperInvariant() != "ALL")
            {
                var t = query.Type.Trim().ToUpperInvariant();
                baseQuery = baseQuery.Where(x => x.Type == t);
            }
            if (query.ProductId.HasValue && query.ProductId.Value > 0)
                baseQuery = baseQuery.Where(x => x.ProductId == query.ProductId.Value);
            if (query.SupplierId.HasValue && query.SupplierId.Value > 0)
                baseQuery = baseQuery.Where(x => x.SupplierId == query.SupplierId.Value);
            if (query.FromDate.HasValue)
            {
                var fromUtc = VnTimeHelper.ToUtcStartOfDay(query.FromDate.Value);
                baseQuery = baseQuery.Where(x => x.TransactionDate >= fromUtc);
            }
            if (query.ToDate.HasValue)
            {
                var toUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(query.ToDate.Value);
                baseQuery = baseQuery.Where(x => x.TransactionDate < toUtc);
            }
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim();
                baseQuery = baseQuery.Where(x =>
                    (x.VoucherNumber != null && x.VoucherNumber.StartsWith(q)) ||
                    (x.PartnerName != null && x.PartnerName.Contains(q)) ||
                    (x.Note != null && x.Note.Contains(q)) ||
                    (x.Product != null && (x.Product.Sku.StartsWith(q) || x.Product.Name.Contains(q))));
            }

            var agg = await baseQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalAmount = g.Sum(x => (decimal?)x.LineTotal) ?? 0m,
                    TotalQuantity = g.Sum(x => (int?)x.Quantity) ?? 0
                })
                .FirstOrDefaultAsync();

            var totalCount = agg?.TotalCount ?? 0;
            var list = totalCount == 0
                ? new List<InventoryTransaction>()
                : await baseQuery
                    .OrderByDescending(x => x.TransactionDate)
                    .ThenByDescending(x => x.Id)
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Include(x => x.Product)
                    .Include(x => x.Supplier)
                    .ToListAsync();

            return PagedResultDto<InventoryTransactionDto>.Create(
                list.Select(DtoMapper.ToInventoryTransactionDto).ToList(),
                safePage,
                safePageSize,
                totalCount,
                new PagedSummaryDto
                {
                    TotalAmount = agg?.TotalAmount ?? 0m,
                    TotalQuantity = agg?.TotalQuantity ?? 0
                });
        }

        public async Task<ServiceResult<InventoryTransactionDto>> GetTransactionByIdAsync(int id)
        {
            var transaction = await _context.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Product)
                .Include(t => t.Supplier)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (transaction == null)
                return ServiceResult<InventoryTransactionDto>.Fail(404, "Phiếu kho không tồn tại.");

            return ServiceResult<InventoryTransactionDto>.Ok(DtoMapper.ToInventoryTransactionDto(transaction));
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

            query = query.OrderByDescending(v => v.VoucherDate).ThenByDescending(v => v.Id);

            if (filter.PageSize.HasValue && filter.PageSize.Value > 0)
            {
                var p = Math.Max(1, filter.Page ?? 1);
                var s = Math.Clamp(filter.PageSize.Value, 1, 200);
                query = query.Skip((p - 1) * s).Take(s);
            }
            else
            {
                query = query.Take(_maxUnpagedItems);
            }

            var list = await query.ToListAsync();
            return list.Select(DtoMapper.ToInventoryVoucherDto).ToList();
        }

        public async Task<PagedResultDto<InventoryVoucherDto>> GetVouchersPagedAsync(InventoryPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);

            IQueryable<InventoryVoucher> baseQuery = _context.InventoryVouchers.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(query.Type) && query.Type.Trim().ToUpperInvariant() != "ALL")
            {
                var t = query.Type.Trim().ToUpperInvariant();
                baseQuery = baseQuery.Where(v => v.Type == t);
            }
            if (query.SupplierId.HasValue && query.SupplierId.Value > 0)
                baseQuery = baseQuery.Where(v => v.SupplierId == query.SupplierId.Value);
            if (query.ProductId.HasValue && query.ProductId.Value > 0)
                baseQuery = baseQuery.Where(v => v.Items.Any(i => i.ProductId == query.ProductId.Value));
            if (query.FromDate.HasValue)
            {
                var fromUtc = VnTimeHelper.ToUtcStartOfDay(query.FromDate.Value);
                baseQuery = baseQuery.Where(v => v.VoucherDate >= fromUtc);
            }
            if (query.ToDate.HasValue)
            {
                var toUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(query.ToDate.Value);
                baseQuery = baseQuery.Where(v => v.VoucherDate < toUtc);
            }
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim();
                baseQuery = baseQuery.Where(v =>
                    v.VoucherNumber.StartsWith(q) ||
                    (v.PartnerName != null && v.PartnerName.Contains(q)) ||
                    (v.WarehouseName != null && v.WarehouseName.Contains(q)) ||
                    (v.WarehouseKeeperName != null && v.WarehouseKeeperName.Contains(q)) ||
                    (v.ReceiverName != null && v.ReceiverName.Contains(q)) ||
                    (v.Note != null && v.Note.Contains(q)) ||
                    v.Items.Any(i => i.Product != null && (i.Product.Sku.StartsWith(q) || i.Product.Name.Contains(q))));
            }

            var agg = await baseQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalAmount = g.Sum(v => (decimal?)v.TotalAmount) ?? 0m,
                    TotalQuantity = g.Sum(v => (int?)v.TotalQuantity) ?? 0
                })
                .FirstOrDefaultAsync();

            var totalCount = agg?.TotalCount ?? 0;
            var list = totalCount == 0
                ? new List<InventoryVoucher>()
                : await baseQuery
                    .OrderByDescending(v => v.VoucherDate)
                    .ThenByDescending(v => v.Id)
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Include(v => v.Supplier)
                    .Include(v => v.Customer)
                    .Include(v => v.Items)
                        .ThenInclude(i => i.Product)
                    .AsSplitQuery()
                    .ToListAsync();

            return PagedResultDto<InventoryVoucherDto>.Create(
                list.Select(DtoMapper.ToInventoryVoucherDto).ToList(),
                safePage,
                safePageSize,
                totalCount,
                new PagedSummaryDto
                {
                    TotalAmount = agg?.TotalAmount ?? 0m,
                    TotalQuantity = agg?.TotalQuantity ?? 0
                });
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
                return ServiceResult<InventoryVoucherDto>.Fail(404, "Phiếu kho không tồn tại.");

            return ServiceResult<InventoryVoucherDto>.Ok(DtoMapper.ToInventoryVoucherDto(voucher));
        }
    }
}
