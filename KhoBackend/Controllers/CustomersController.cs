using KhoBackend.DTOs.Partners;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class CustomersController : BaseApiController
    {
        private readonly ICustomerService _customerService;

        public CustomersController(ICustomerService customerService)
        {
            _customerService = customerService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<CustomerDto>>> GetCustomers()
        {
            return Ok(await _customerService.GetAllAsync());
        }

        [HttpGet("paged")]
        public async Task<ActionResult<KhoBackend.DTOs.Common.PagedResultDto<CustomerDto>>> GetCustomersPaged([FromQuery] CustomerPagedQueryDto query)
        {
            return Ok(await _customerService.GetPagedAsync(query));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetCustomer(int id)
        {
            return FromServiceResult(await _customerService.GetByIdAsync(id));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager,SalesStaff")]
        public async Task<IActionResult> PostCustomer(CreateCustomerDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            var result = await _customerService.CreateAsync(request);
            return FromServiceResult(result, nameof(GetCustomer), c => new { id = c.Id });
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,Manager,SalesStaff")]
        public async Task<IActionResult> PutCustomer(int id, UpdateCustomerDto request)
        {
            if (!ModelState.IsValid) return ModelStateBadRequest();
            return FromServiceResult(await _customerService.UpdateAsync(id, request));
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            return FromServiceResult(await _customerService.DeleteAsync(id));
        }
    }
}
