using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("api/[controller]")]
    [ApiController]
    public class ReportsController : BaseApiController
    {
        private readonly IReportService _reportService;

        public ReportsController(IReportService reportService)
        {
            _reportService = reportService;
        }

        [HttpGet("Overview")]
        public async Task<IActionResult> GetOverviewReport([FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            return Ok(await _reportService.GetOverviewReportAsync(fromDate, toDate));
        }
    }
}
