using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;

namespace KhoBackend.Services.Interfaces
{
    public interface IOrderService
    {
        Task<List<OrderDto>> GetOrdersAsync(int? page, int? pageSize);
        Task<PagedResultDto<OrderDto>> GetOrdersPagedAsync(OrderPagedQueryDto query);
        Task<ServiceResult<OrderDto>> GetOrderByIdAsync(int id);
        Task<ServiceResult<OrderDto>> CreateOrderAsync(CreateOrderDto request, string actorEmail, string actorName, int? actorUserId = null);
        Task<ServiceResult<OrderDto>> UpdateOrderPaymentAsync(int id, UpdateOrderPaymentDto request, string actorEmail, string actorName, string actorRole = "Employee");
        Task<ServiceResult<List<OrderPaymentDto>>> GetOrderPaymentsAsync(int orderId);
        Task<ServiceResult<OrderPaymentDto>> AddOrderPaymentAsync(int orderId, CreateOrderPaymentDto request, int? actorUserId, string actorEmail, string actorName, string actorRole);
        Task<ServiceResult<List<OrderReturnDto>>> GetOrderReturnsAsync(int orderId);
        Task<ServiceResult<OrderReturnDto>> CreateOrderReturnAsync(int orderId, CreateOrderReturnDto request, int? actorUserId, string actorEmail, string actorName);
        Task<ServiceResult<ApiMessageDto>> DeleteOrderAsync(int id, string actorEmail, string actorName);
    }
}
