using KhoBackend.DTOs.Orders;
using KhoBackend.Filters;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class OrdersController : BaseApiController
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<OrderDto>>> GetOrders(
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null)
        {
            return Ok(await _orderService.GetOrdersAsync(page, pageSize));
        }

        [HttpGet("paged")]
        public async Task<ActionResult<KhoBackend.DTOs.Common.PagedResultDto<OrderDto>>> GetOrdersPaged([FromQuery] OrderPagedQueryDto query)
        {
            return Ok(await _orderService.GetOrdersPagedAsync(query));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetOrder(int id)
        {
            return FromServiceResult(await _orderService.GetOrderByIdAsync(id));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,SalesStaff")]
        [IdempotentEndpoint]
        public async Task<IActionResult> PostOrder(CreateOrderDto request)
        {
            var result = await _orderService.CreateOrderAsync(request, GetActorEmail(), GetActorName(), GetCurrentUserId());
            return FromServiceResult(result, nameof(GetOrder), o => new { id = o.Id });
        }

        [HttpPut("{id}/Payment")]
        [Authorize(Roles = "Admin,Manager,SalesStaff")]
        public async Task<IActionResult> UpdateOrderPayment(int id, [FromBody] UpdateOrderPaymentDto request)
        {
            var result = await _orderService.UpdateOrderPaymentAsync(id, request, GetActorEmail(), GetActorName(), GetActorRole());
            return FromServiceResult(result);
        }

        [HttpGet("{id}/payments")]
        public async Task<IActionResult> GetOrderPayments(int id)
        {
            return FromServiceResult(await _orderService.GetOrderPaymentsAsync(id));
        }

        [HttpPost("{id}/payments")]
        [Authorize(Roles = "Admin,Manager,SalesStaff")]
        [IdempotentEndpoint]
        public async Task<IActionResult> AddOrderPayment(int id, [FromBody] CreateOrderPaymentDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _orderService.AddOrderPaymentAsync(
                id,
                request,
                GetCurrentUserId(),
                GetActorEmail(),
                GetActorName(),
                GetActorRole());
            return FromServiceResult(result, nameof(GetOrderPayments), p => new { id = p.OrderId });
        }

        [HttpGet("{id}/returns")]
        public async Task<IActionResult> GetOrderReturns(int id)
        {
            return FromServiceResult(await _orderService.GetOrderReturnsAsync(id));
        }

        [HttpPost("{id}/returns")]
        [Authorize(Roles = "Admin,Manager,SalesStaff")]
        [IdempotentEndpoint]
        public async Task<IActionResult> CreateOrderReturn(int id, [FromBody] CreateOrderReturnDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _orderService.CreateOrderReturnAsync(
                id,
                request,
                GetCurrentUserId(),
                GetActorEmail(),
                GetActorName());
            return FromServiceResult(result, nameof(GetOrderReturns), r => new { id = r.OrderId });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin,Manager")]
        public async Task<IActionResult> DeleteOrder(int id)
        {
            var result = await _orderService.DeleteOrderAsync(id, GetActorEmail(), GetActorName("Admin"));
            return FromServiceResult(result);
        }
    }
}
