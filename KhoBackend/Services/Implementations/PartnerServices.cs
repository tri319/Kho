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
