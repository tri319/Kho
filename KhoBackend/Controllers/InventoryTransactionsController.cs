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
    public class InventoryTransactionsController : BaseApiController
    {
        private readonly IInventoryService _inventoryService;

        public InventoryTransactionsController(IInventoryService inventoryService)
        {
            _inventoryService = inventoryService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryTransactionDto>>> GetInventoryTransactions()
        {
            return Ok(await _inventoryService.GetTransactionsAsync());
        }

        [HttpGet("paged")]
        public async Task<ActionResult<KhoBackend.DTOs.Common.PagedResultDto<InventoryTransactionDto>>> GetInventoryTransactionsPaged([FromQuery] InventoryPagedQueryDto query)
        {
            return Ok(await _inventoryService.GetTransactionsPagedAsync(query));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetInventoryTransaction(int id)
        {
            return FromServiceResult(await _inventoryService.GetTransactionByIdAsync(id));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        [IdempotentEndpoint]
        public async Task<IActionResult> PostInventoryTransaction(CreateInventoryTransactionDto request)
        {
            var result = await _inventoryService.CreateTransactionAsync(request, GetActorName());
            return FromServiceResult(result, nameof(GetInventoryTransaction), tx => new { id = tx.Id });
        }
    }
}
