using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.Services.Implementations.Orders;
using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations
{
    public class OrderService : IOrderService
    {
        private readonly OrderQueryHandler _queryHandler;
        private readonly OrderCommandHandler _commandHandler;
        private readonly OrderPaymentService _paymentService;
        private readonly OrderReturnService _returnService;

        public OrderService(
            AppDbContext context,
            IAuditLogService auditLogService,
            IConfiguration? configuration = null)
        {
            var maxUnpagedItems = Math.Clamp(configuration?.GetValue<int?>("Pagination:MaxUnpagedItems") ?? 1000, 1, 5000);
            var pendingHoldHours = Math.Clamp(configuration?.GetValue<int?>("Orders:PendingHoldHours") ?? 24, 1, 720);

            _queryHandler = new OrderQueryHandler(context, maxUnpagedItems);
            _commandHandler = new OrderCommandHandler(context, auditLogService, _queryHandler, pendingHoldHours);
            _paymentService = new OrderPaymentService(context, auditLogService);
            _returnService = new OrderReturnService(context, auditLogService);
        }

        public Task<List<OrderDto>> GetOrdersAsync(int? page, int? pageSize)
            => _queryHandler.GetOrdersAsync(page, pageSize);

        public Task<PagedResultDto<OrderDto>> GetOrdersPagedAsync(OrderPagedQueryDto query)
            => _queryHandler.GetOrdersPagedAsync(query);

        public Task<ServiceResult<OrderDto>> GetOrderByIdAsync(int id)
            => _queryHandler.GetOrderByIdAsync(id);

        public Task<ServiceResult<OrderDto>> CreateOrderAsync(
            CreateOrderDto request,
            string actorEmail,
            string actorName,
            int? actorUserId = null)
            => _commandHandler.CreateOrderAsync(request, actorEmail, actorName, actorUserId);

        public Task<ServiceResult<OrderDto>> UpdateOrderPaymentAsync(
            int id,
            UpdateOrderPaymentDto request,
            string actorEmail,
            string actorName,
            string actorRole = "Employee")
            => _commandHandler.UpdateOrderPaymentAsync(id, request, actorEmail, actorName, actorRole);

        public Task<ServiceResult<List<OrderPaymentDto>>> GetOrderPaymentsAsync(int orderId)
            => _paymentService.GetOrderPaymentsAsync(orderId);

        public Task<ServiceResult<OrderPaymentDto>> AddOrderPaymentAsync(
            int orderId,
            CreateOrderPaymentDto request,
            int? actorUserId,
            string actorEmail,
            string actorName,
            string actorRole)
            => _paymentService.AddOrderPaymentAsync(orderId, request, actorUserId, actorEmail, actorName, actorRole);

        public Task<ServiceResult<List<OrderReturnDto>>> GetOrderReturnsAsync(int orderId)
            => _returnService.GetOrderReturnsAsync(orderId);

        public Task<ServiceResult<OrderReturnDto>> CreateOrderReturnAsync(
            int orderId,
            CreateOrderReturnDto request,
            int? actorUserId,
            string actorEmail,
            string actorName)
            => _returnService.CreateOrderReturnAsync(orderId, request, actorUserId, actorEmail, actorName);

        public Task<ServiceResult<ApiMessageDto>> DeleteOrderAsync(int id, string actorEmail, string actorName)
            => _commandHandler.DeleteOrderAsync(id, actorEmail, actorName);
    }
}
