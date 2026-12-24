using KhoBackend.DTOs.Inventory;
using KhoBackend.Filters;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class InventoryVouchersController : BaseApiController
    {
        private readonly IInventoryService _inventoryService;

        public InventoryVouchersController(IInventoryService inventoryService)
        {
            _inventoryService = inventoryService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryVoucherDto>>> GetVouchers(
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null,
            [FromQuery] string? type = null)
        {
            var filter = new InventoryFilterDto
            {
                Page = page,
                PageSize = pageSize,
                Type = type
            };
            return Ok(await _inventoryService.GetVouchersAsync(filter));
        }

        [HttpGet("paged")]
        public async Task<ActionResult<KhoBackend.DTOs.Common.PagedResultDto<InventoryVoucherDto>>> GetVouchersPaged([FromQuery] InventoryPagedQueryDto query)
        {
            return Ok(await _inventoryService.GetVouchersPagedAsync(query));
        }

        [HttpGet("NextNumber")]
        public async Task<ActionResult<NextVoucherNumberDto>> GetNextVoucherNumber()
        {
            return Ok(await _inventoryService.GetNextVoucherNumberAsync());
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetVoucher(int id)
        {
            return FromServiceResult(await _inventoryService.GetVoucherByIdAsync(id));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        [IdempotentEndpoint]
        public async Task<IActionResult> CreateVoucher([FromBody] CreateVoucherRequestDto request)
        {
            var result = await _inventoryService.CreateVoucherAsync(request, GetActorName());
            return FromServiceResult(result, nameof(GetVoucher), v => new { id = v.Id });
        }
    }
}
