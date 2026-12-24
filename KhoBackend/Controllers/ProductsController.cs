using KhoBackend.DTOs.Catalog;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : BaseApiController
    {
        private readonly IProductService _productService;

        public ProductsController(IProductService productService)
        {
            _productService = productService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProductDto>>> GetProducts([FromQuery] ProductFilterQueryDto? filter)
        {
            return Ok(await _productService.GetAllAsync(filter));
        }

        [HttpGet("paged")]
        public async Task<ActionResult<KhoBackend.DTOs.Common.PagedResultDto<ProductDto>>> GetProductsPaged([FromQuery] ProductPagedQueryDto query)
        {
            return Ok(await _productService.GetPagedAsync(query));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetProduct(int id)
        {
            return FromServiceResult(await _productService.GetByIdAsync(id));
        }

        [HttpGet("{id}/batches")]
        public async Task<IActionResult> GetProductBatches(int id)
        {
            return FromServiceResult(await _productService.GetBatchesAsync(id));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        public async Task<IActionResult> PutProduct(int id, UpdateProductDto request)
        {
            return FromServiceResult(await _productService.UpdateAsync(id, request, GetActorEmail(), GetActorName("Nhân viên")));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        public async Task<IActionResult> PostProduct(CreateProductDto request)
        {
            var result = await _productService.CreateAsync(request, GetActorEmail(), GetActorName("Nhân viên"));
            return FromServiceResult(result, nameof(GetProduct), p => new { id = p.Id });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            return FromServiceResult(await _productService.DeleteAsync(id, GetActorEmail(), GetActorName("Admin")));
        }
    }
}
