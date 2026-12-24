using KhoBackend.DTOs.Catalog;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : BaseApiController
    {
        private readonly ICategoryService _categoryService;

        public CategoriesController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<CategoryDto>>> GetCategories()
        {
            return Ok(await _categoryService.GetAllAsync());
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetCategory(int id)
        {
            return FromServiceResult(await _categoryService.GetByIdAsync(id));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        public async Task<IActionResult> PostCategory(CreateCategoryDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _categoryService.CreateAsync(request);
            return FromServiceResult(result, nameof(GetCategory), c => new { id = c.Id });
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,Manager,WarehouseStaff")]
        public async Task<IActionResult> PutCategory(int id, UpdateCategoryDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            return FromServiceResult(await _categoryService.UpdateAsync(id, request));
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            return FromServiceResult(await _categoryService.DeleteAsync(id));
        }
    }
}
