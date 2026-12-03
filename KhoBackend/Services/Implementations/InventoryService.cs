using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;
using KhoBackend.Services.Implementations.Inventory;
using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations
{
    public class InventoryService : IInventoryService
    {
        private readonly InventoryQueryHandler _queryHandler;
        private readonly InventoryCommandHandler _commandHandler;

        public InventoryService(AppDbContext context, IConfiguration? configuration = null)
        {
            var maxUnpagedItems = Math.Clamp(configuration?.GetValue<int?>("Pagination:MaxUnpagedItems") ?? 1000, 1, 5000);
            _queryHandler = new InventoryQueryHandler(context, maxUnpagedItems);
            _commandHandler = new InventoryCommandHandler(context);
        }

        public Task<List<InventoryTransactionDto>> GetTransactionsAsync()
            => _queryHandler.GetTransactionsAsync();

        public Task<PagedResultDto<InventoryTransactionDto>> GetTransactionsPagedAsync(InventoryPagedQueryDto query)
            => _queryHandler.GetTransactionsPagedAsync(query);

        public Task<ServiceResult<InventoryTransactionDto>> GetTransactionByIdAsync(int id)
            => _queryHandler.GetTransactionByIdAsync(id);

        public Task<ServiceResult<InventoryTransactionDto>> CreateTransactionAsync(CreateInventoryTransactionDto request, string actorName)
            => _commandHandler.CreateTransactionAsync(request, actorName);

        public Task<List<InventoryVoucherDto>> GetVouchersAsync(InventoryFilterDto filter)
            => _queryHandler.GetVouchersAsync(filter);

        public Task<PagedResultDto<InventoryVoucherDto>> GetVouchersPagedAsync(InventoryPagedQueryDto query)
            => _queryHandler.GetVouchersPagedAsync(query);

        public Task<NextVoucherNumberDto> GetNextVoucherNumberAsync()
            => _queryHandler.GetNextVoucherNumberAsync();

        public Task<ServiceResult<InventoryVoucherDto>> GetVoucherByIdAsync(int id)
            => _queryHandler.GetVoucherByIdAsync(id);

        public Task<ServiceResult<InventoryVoucherDto>> CreateVoucherAsync(CreateVoucherRequestDto request, string actorName)
            => _commandHandler.CreateVoucherAsync(request, actorName);
    }
}
