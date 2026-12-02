using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Partners;

namespace KhoBackend.Services.Interfaces
{
    public interface ICustomerService
    {
        Task<List<CustomerDto>> GetAllAsync();
        Task<PagedResultDto<CustomerDto>> GetPagedAsync(CustomerPagedQueryDto query);
        Task<ServiceResult<CustomerDto>> GetByIdAsync(int id);
        Task<ServiceResult<CustomerDto>> CreateAsync(CreateCustomerDto request);
        Task<ServiceResult> UpdateAsync(int id, UpdateCustomerDto request);
        Task<ServiceResult> DeleteAsync(int id);
    }

    public interface ISupplierService
    {
        Task<List<SupplierDto>> GetAllAsync();
        Task<PagedResultDto<SupplierDto>> GetPagedAsync(SupplierPagedQueryDto query);
        Task<ServiceResult<SupplierDto>> GetByIdAsync(int id);
        Task<ServiceResult<SupplierDto>> CreateAsync(CreateSupplierDto request);
        Task<ServiceResult> UpdateAsync(int id, UpdateSupplierDto request);
        Task<ServiceResult> DeleteAsync(int id);
    }
}
