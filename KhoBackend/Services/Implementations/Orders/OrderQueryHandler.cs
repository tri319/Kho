using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Orders
{
    internal sealed class OrderQueryHandler
    {
        private readonly AppDbContext _context;
        private readonly int _maxUnpagedItems;

        public OrderQueryHandler(AppDbContext context, int maxUnpagedItems)
        {
            _context = context;
            _maxUnpagedItems = maxUnpagedItems;
        }

        public async Task<List<OrderDto>> GetOrdersAsync(int? page, int? pageSize)
        {
            IQueryable<Order> query = _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .Include(o => o.Returns)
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
                var fromUtc = VnTimeHelper.ToUtcStartOfDay(query.FromDate.Value);
                baseQuery = baseQuery.Where(o => o.OrderDate >= fromUtc);
            }

            if (query.ToDate.HasValue)
            {
                var toUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(query.ToDate.Value);
                baseQuery = baseQuery.Where(o => o.OrderDate < toUtc);
            }

            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                var st = query.Status.Trim().ToUpperInvariant();
                if (st == "DEBT")
                {
                    baseQuery = baseQuery.Where(o =>
                        o.Status != "CANCELLED" &&
                        ((o.TotalAmount - (o.Returns.Sum(r => (decimal?)r.TotalRefundAmount) ?? 0m)) - o.PaidAmount) > 0.01m);
                }
                else if (st != "ALL")
                {
                    baseQuery = baseQuery.Where(o => o.Status == st);
                }
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim();
                var normalizedIdText = q.TrimStart('#').Replace("hd-", "", StringComparison.OrdinalIgnoreCase);
                if (int.TryParse(normalizedIdText, out var parsedId))
                {
                    baseQuery = baseQuery.Where(o =>
                        o.Id == parsedId ||
                        (o.Customer != null && (o.Customer.Phone.StartsWith(q) || o.Customer.Name.Contains(q))));
                }
                else
                {
                    baseQuery = baseQuery.Where(o =>
                        o.Customer != null && (o.Customer.Phone.StartsWith(q) || o.Customer.Name.Contains(q)));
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

            var totalRevenue = agg?.TotalRevenue ?? 0m;
            var totalPaidAmount = agg?.TotalPaidAmount ?? 0m;
            var totalDebtAmount = agg?.TotalDebtAmount ?? 0m;

            if ((agg?.TotalCount ?? 0) > 0)
            {
                var returnedByOrder = await (
                    from r in _context.OrderReturns.AsNoTracking()
                    join o in baseQuery on r.OrderId equals o.Id
                    where o.Status != "CANCELLED"
                    group r by new { r.OrderId, o.TotalAmount, o.PaidAmount } into g
                    select new
                    {
                        g.Key.TotalAmount,
                        g.Key.PaidAmount,
                        ReturnedAmount = g.Sum(x => x.TotalRefundAmount)
                    })
                    .ToListAsync();

                foreach (var row in returnedByOrder)
                {
                    var netTotal = Math.Max(0m, row.TotalAmount - row.ReturnedAmount);
                    totalRevenue -= Math.Max(0m, row.TotalAmount - netTotal);

                    var grossDebt = Math.Max(0m, row.TotalAmount - row.PaidAmount);
                    var netDebt = Math.Max(0m, netTotal - row.PaidAmount);
                    totalDebtAmount -= Math.Max(0m, grossDebt - netDebt);
                }

                totalRevenue = Math.Max(0m, totalRevenue);
                totalDebtAmount = Math.Max(0m, totalDebtAmount);
            }

            var totalCount = agg?.TotalCount ?? 0;

            var sortBy = (query.SortBy ?? "newest").Trim().ToLowerInvariant();
            List<Order> orders;
            bool? hasNextOverride = null;

            if (totalCount == 0)
            {
                orders = new List<Order>();
            }
            else if (query.AfterId.HasValue && query.AfterId.Value > 0 && (string.IsNullOrEmpty(sortBy) || sortBy == "newest"))
            {
                var afterId = query.AfterId.Value;
                var cursorDate = query.CursorDate ?? await _context.Orders
                    .AsNoTracking()
                    .Where(o => o.Id == afterId)
                    .Select(o => (DateTime?)o.OrderDate)
                    .FirstOrDefaultAsync();

                var keysetBase = cursorDate.HasValue
                    ? baseQuery.Where(o => o.OrderDate < cursorDate.Value || (o.OrderDate == cursorDate.Value && o.Id < afterId))
                    : baseQuery.Where(o => o.Id < afterId);

                var fetched = await keysetBase
                    .OrderByDescending(o => o.OrderDate)
                    .ThenByDescending(o => o.Id)
                    .Take(safePageSize + 1)
                    .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.Product)
                    .Include(o => o.Customer)
                    .Include(o => o.Returns)
                    .AsSplitQuery()
                    .ToListAsync();

                hasNextOverride = fetched.Count > safePageSize;
                orders = hasNextOverride.Value ? fetched.Take(safePageSize).ToList() : fetched;
            }
            else
            {
                IQueryable<Order> orderedQuery = sortBy switch
                {
                    "oldest" => baseQuery.OrderBy(o => o.OrderDate).ThenBy(o => o.Id),
                    "amount_desc" => baseQuery.OrderByDescending(o => o.TotalAmount).ThenByDescending(o => o.Id),
                    "amount_asc" => baseQuery.OrderBy(o => o.TotalAmount).ThenBy(o => o.Id),
                    _ => baseQuery.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id)
                };

                orders = await orderedQuery
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.Product)
                    .Include(o => o.Customer)
                    .Include(o => o.Returns)
                    .AsSplitQuery()
                    .ToListAsync();
            }

            var lastOrder = orders.Count > 0 ? orders[^1] : null;

            return PagedResultDto<OrderDto>.Create(
                orders.Select(DtoMapper.ToOrderDto).ToList(),
                safePage,
                safePageSize,
                totalCount,
                new PagedSummaryDto
                {
                    TotalRevenue = totalRevenue,
                    TotalPaidAmount = totalPaidAmount,
                    TotalDebtAmount = totalDebtAmount,
                    PendingCount = agg?.PendingCount ?? 0
                },
                hasNextOverride: hasNextOverride,
                nextCursorId: lastOrder?.Id,
                nextCursorDate: lastOrder?.OrderDate);
        }

        public async Task<ServiceResult<OrderDto>> GetOrderByIdAsync(int id)
        {
            var order = await LoadFullOrderAsync(id);
            if (order == null)
            {
                return ServiceResult<OrderDto>.Fail(404, "Đơn hàng không tồn tại.");
            }

            return ServiceResult<OrderDto>.Ok(DtoMapper.ToOrderDto(order));
        }

        public Task<Order?> LoadFullOrderAsync(int id)
        {
            return _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.Customer)
                .Include(o => o.Returns)
                .FirstOrDefaultAsync(o => o.Id == id);
        }
    }
}
