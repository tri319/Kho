using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Partners;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class CustomerService : ICustomerService
    {
        private readonly AppDbContext _context;

        public CustomerService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<CustomerDto>> GetAllAsync()
        {
            var customers = await _context.Customers.AsNoTracking().ToListAsync();
            return customers.Select(DtoMapper.ToCustomerDto).ToList();
        }

        public async Task<PagedResultDto<CustomerDto>> GetPagedAsync(CustomerPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);

            var baseQuery = _context.Customers.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim().ToLower();
                baseQuery = baseQuery.Where(c =>
                    c.Name.ToLower().Contains(q) ||
                    c.Phone.ToLower().Contains(q) ||
                    (c.Email != null && c.Email.ToLower().Contains(q)) ||
                    (c.Address != null && c.Address.ToLower().Contains(q)));
            }

            if (!string.IsNullOrWhiteSpace(query.Segment))
            {
                var seg = query.Segment.Trim().ToLowerInvariant();
                var cutoff30d = DateTime.UtcNow.AddDays(-30);
                baseQuery = seg switch
                {
                    "vip" => baseQuery.Where(c => c.TotalPurchased >= 5000000m),
                    "regular" => baseQuery.Where(c => c.TotalPurchased > 0m && c.TotalPurchased < 5000000m),
                    "new" => baseQuery.Where(c => c.TotalPurchased <= 0m),
                    "active_30d" => baseQuery.Where(c =>
                        _context.Orders.Any(o => o.CustomerId == c.Id && o.Status != "CANCELLED" && o.OrderDate >= cutoff30d)),
                    "dormant_30d" => baseQuery.Where(c =>
                        _context.Orders.Any(o => o.CustomerId == c.Id && o.Status != "CANCELLED") &&
                        !_context.Orders.Any(o => o.CustomerId == c.Id && o.Status != "CANCELLED" && o.OrderDate >= cutoff30d)),
                    "no_orders" => baseQuery.Where(c =>
                        !_context.Orders.Any(o => o.CustomerId == c.Id && o.Status != "CANCELLED")),
                    _ => baseQuery
                };
            }

            if (query.FromDate.HasValue || query.ToDate.HasValue)
            {
                var fromDate = query.FromDate;
                var toDate = query.ToDate;
                baseQuery = baseQuery.Where(c => _context.Orders.Any(o =>
                    o.CustomerId == c.Id &&
                    o.Status != "CANCELLED" &&
                    (!fromDate.HasValue || o.OrderDate >= fromDate.Value) &&
                    (!toDate.HasValue || o.OrderDate <= toDate.Value)));
            }

            var agg = await baseQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalRevenue = g.Sum(c => (decimal?)c.TotalPurchased) ?? 0m
                })
                .FirstOrDefaultAsync();

            var totalCount = agg?.TotalCount ?? 0;
            var sortBy = (query.SortBy ?? "default").Trim().ToLowerInvariant();
            var orderedQuery = sortBy switch
            {
                "spent_desc" => baseQuery.OrderByDescending(c => c.TotalPurchased).ThenByDescending(c => c.Id),
                "name_asc" => baseQuery.OrderBy(c => c.Name).ThenBy(c => c.Id),
                _ => baseQuery.OrderByDescending(c => c.Id)
            };

            var items = totalCount == 0
                ? new List<CustomerDto>()
                : await orderedQuery
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Select(c => new CustomerDto
                    {
                        Id = c.Id,
                        Name = c.Name,
                        Phone = c.Phone,
                        Address = c.Address,
                        Email = c.Email,
                        TotalPurchased = c.TotalPurchased
                    })
                    .ToListAsync();

            return PagedResultDto<CustomerDto>.Create(
                items,
                safePage,
                safePageSize,
                totalCount,
                new PagedSummaryDto
                {
                    TotalRevenue = agg?.TotalRevenue ?? 0m
                });
        }

        public async Task<ServiceResult<CustomerDto>> GetByIdAsync(int id)
        {
            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return ServiceResult<CustomerDto>.Fail(404, "Khách hàng không tồn tại.");
            }

            return ServiceResult<CustomerDto>.Ok(DtoMapper.ToCustomerDto(customer));
        }

        public async Task<ServiceResult<CustomerDto>> CreateAsync(CreateCustomerDto request)
        {
            var customer = new Customer
            {
                Name = request.Name.Trim(),
                Phone = request.Phone.Trim(),
                Address = request.Address?.Trim(),
                Email = request.Email?.Trim(),
                TotalPurchased = request.TotalPurchased
            };

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            return ServiceResult<CustomerDto>.Created(DtoMapper.ToCustomerDto(customer));
        }

        public async Task<ServiceResult> UpdateAsync(int id, UpdateCustomerDto request)
        {
            if (id != request.Id)
            {
                return ServiceResult.Fail(400, "ID khách hàng không khớp.");
            }

            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return ServiceResult.Fail(404, "Khách hàng không tồn tại.");
            }

            customer.Name = request.Name.Trim();
            customer.Phone = request.Phone.Trim();
            customer.Address = request.Address?.Trim();
            customer.Email = request.Email?.Trim();
            customer.TotalPurchased = request.TotalPurchased;

            await _context.SaveChangesAsync();
            return ServiceResult.NoContent();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return ServiceResult.Fail(404, "Khách hàng không tồn tại.");
            }

            if (await _context.Orders.AnyAsync(o => o.CustomerId == id) ||
                await _context.InventoryVouchers.AnyAsync(v => v.CustomerId == id))
            {
                return ServiceResult.Fail(400, $"Không thể xóa khách hàng '{customer.Name}' vì đã có lịch sử đơn hàng hoặc phiếu kho.");
            }

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();
            return ServiceResult.NoContent();
        }
    }

    public class SupplierService : ISupplierService
    {
        private readonly AppDbContext _context;

        public SupplierService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<SupplierDto>> GetAllAsync()
        {
            var suppliers = await _context.Suppliers.AsNoTracking().ToListAsync();
            return suppliers.Select(DtoMapper.ToSupplierDto).ToList();
        }

        public async Task<PagedResultDto<SupplierDto>> GetPagedAsync(SupplierPagedQueryDto query)
        {
            var safePage = Math.Max(1, query.Page);
            var safePageSize = Math.Clamp(query.PageSize, 1, 100);

            var baseQuery = _context.Suppliers.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var q = query.Search.Trim().ToLower();
                baseQuery = baseQuery.Where(s =>
                    s.Name.ToLower().Contains(q) ||
                    s.Phone.ToLower().Contains(q) ||
                    (s.Email != null && s.Email.ToLower().Contains(q)) ||
                    (s.Address != null && s.Address.ToLower().Contains(q)));
            }

            if (query.FromDate.HasValue || query.ToDate.HasValue)
            {
                var fromDate = query.FromDate;
                var toDate = query.ToDate;
                baseQuery = baseQuery.Where(s => _context.InventoryVouchers.Any(v =>
                    v.SupplierId == s.Id &&
                    v.Type == "IN" &&
                    (!fromDate.HasValue || v.VoucherDate >= fromDate.Value) &&
                    (!toDate.HasValue || v.VoucherDate <= toDate.Value)));
            }

            var totalCount = await baseQuery.CountAsync();
            var sortBy = (query.SortBy ?? "default").Trim().ToLowerInvariant();
            var orderedQuery = sortBy switch
            {
                "name_asc" => baseQuery.OrderBy(s => s.Name).ThenBy(s => s.Id),
                _ => baseQuery.OrderByDescending(s => s.Id)
            };

            var items = totalCount == 0
                ? new List<SupplierDto>()
                : await orderedQuery
                    .Skip((safePage - 1) * safePageSize)
                    .Take(safePageSize)
                    .Select(s => new SupplierDto
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Phone = s.Phone,
                        Address = s.Address,
                        Email = s.Email
                    })
                    .ToListAsync();

            return PagedResultDto<SupplierDto>.Create(items, safePage, safePageSize, totalCount);
        }

        public async Task<ServiceResult<SupplierDto>> GetByIdAsync(int id)
        {
            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
            {
                return ServiceResult<SupplierDto>.Fail(404, "Nhà cung cấp không tồn tại.");
            }

            return ServiceResult<SupplierDto>.Ok(DtoMapper.ToSupplierDto(supplier));
        }

        public async Task<ServiceResult<SupplierDto>> CreateAsync(CreateSupplierDto request)
        {
            var supplier = new Supplier
            {
                Name = request.Name.Trim(),
                Phone = request.Phone.Trim(),
                Address = request.Address?.Trim(),
                Email = request.Email?.Trim()
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            return ServiceResult<SupplierDto>.Created(DtoMapper.ToSupplierDto(supplier));
        }

        public async Task<ServiceResult> UpdateAsync(int id, UpdateSupplierDto request)
        {
            if (id != request.Id)
            {
                return ServiceResult.Fail(400, "ID nhà cung cấp không khớp.");
            }

            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
            {
                return ServiceResult.Fail(404, "Nhà cung cấp không tồn tại.");
            }

            supplier.Name = request.Name.Trim();
            supplier.Phone = request.Phone.Trim();
            supplier.Address = request.Address?.Trim();
            supplier.Email = request.Email?.Trim();

            await _context.SaveChangesAsync();
            return ServiceResult.NoContent();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
            {
                return ServiceResult.Fail(404, "Nhà cung cấp không tồn tại.");
            }

            if (await _context.InventoryTransactions.AnyAsync(t => t.SupplierId == id) ||
                await _context.InventoryVouchers.AnyAsync(v => v.SupplierId == id))
            {
                return ServiceResult.Fail(400, $"Không thể xóa nhà cung cấp '{supplier.Name}' vì đã phát sinh phiếu nhập kho.");
            }

            _context.Suppliers.Remove(supplier);
            await _context.SaveChangesAsync();
            return ServiceResult.NoContent();
        }
    }
}
