using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;

namespace KhoBackend.Services.Interfaces
{
    public interface IInventoryService
    {
        Task<List<InventoryTransactionDto>> GetTransactionsAsync();
        Task<ServiceResult<InventoryTransactionDto>> GetTransactionByIdAsync(int id);
        Task<ServiceResult<InventoryTransactionDto>> CreateTransactionAsync(CreateInventoryTransactionDto request, string actorName);

        Task<List<InventoryVoucherDto>> GetVouchersAsync(InventoryFilterDto filter);
        Task<NextVoucherNumberDto> GetNextVoucherNumberAsync();
        Task<ServiceResult<InventoryVoucherDto>> GetVoucherByIdAsync(int id);
        Task<ServiceResult<InventoryVoucherDto>> CreateVoucherAsync(CreateVoucherRequestDto request, string actorName);
    }
}
