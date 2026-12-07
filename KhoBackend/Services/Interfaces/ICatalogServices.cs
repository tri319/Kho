using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Common;

namespace KhoBackend.Services.Interfaces
{
    public interface ICategoryService
    {
        Task<List<CategoryDto>> GetAllAsync();
        Task<ServiceResult<CategoryDto>> GetByIdAsync(int id);
        Task<ServiceResult<CategoryDto>> CreateAsync(CreateCategoryDto request);
        Task<ServiceResult> UpdateAsync(int id, UpdateCategoryDto request);
        Task<ServiceResult> DeleteAsync(int id);
    }

    public interface IProductService
    {
        Task<List<ProductDto>> GetAllAsync();
        Task<List<ProductDto>> GetAllAsync(ProductFilterQueryDto? filter);
        Task<PagedResultDto<ProductDto>> GetPagedAsync(ProductPagedQueryDto query);
        Task<ServiceResult<ProductDto>> GetByIdAsync(int id);
        Task<ServiceResult<List<ProductBatchDto>>> GetBatchesAsync(int productId);
        Task<ServiceResult<ProductDto>> CreateAsync(CreateProductDto request, string actorEmail, string actorName);
        Task<ServiceResult> UpdateAsync(int id, UpdateProductDto request, string actorEmail, string actorName);
        Task<ServiceResult> DeleteAsync(int id, string actorEmail, string actorName);
    }
}
