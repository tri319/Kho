using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;

namespace KhoBackend.Services.Interfaces
{
    public interface IOrderService
    {
        Task<List<OrderDto>> GetOrdersAsync(int? page, int? pageSize);
        Task<PagedResultDto<OrderDto>> GetOrdersPagedAsync(OrderPagedQueryDto query);
        Task<ServiceResult<OrderDto>> GetOrderByIdAsync(int id);
        Task<ServiceResult<OrderDto>> CreateOrderAsync(CreateOrderDto request, string actorEmail, string actorName);
        Task<ServiceResult<OrderDto>> UpdateOrderPaymentAsync(int id, UpdateOrderPaymentDto request, string actorEmail, string actorName);
        Task<ServiceResult<ApiMessageDto>> DeleteOrderAsync(int id, string actorEmail, string actorName);
    }
}
