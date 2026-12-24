using KhoBackend.DTOs.Partners;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class SuppliersController : BaseApiController
    {
        private readonly ISupplierService _supplierService;

        public SuppliersController(ISupplierService supplierService)
        {
            _supplierService = supplierService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<SupplierDto>>> GetSuppliers()
        {
            return Ok(await _supplierService.GetAllAsync());
        }

        [HttpGet("paged")]
        public async Task<ActionResult<KhoBackend.DTOs.Common.PagedResultDto<SupplierDto>>> GetSuppliersPaged([FromQuery] SupplierPagedQueryDto query)
        {
            return Ok(await _supplierService.GetPagedAsync(query));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetSupplier(int id)
        {
            return FromServiceResult(await _supplierService.GetByIdAsync(id));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        public async Task<IActionResult> PutSupplier(int id, UpdateSupplierDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            return FromServiceResult(await _supplierService.UpdateAsync(id, request));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        public async Task<IActionResult> PostSupplier(CreateSupplierDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _supplierService.CreateAsync(request);
            return FromServiceResult(result, nameof(GetSupplier), s => new { id = s.Id });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteSupplier(int id)
        {
            return FromServiceResult(await _supplierService.DeleteAsync(id));
        }
    }
}
