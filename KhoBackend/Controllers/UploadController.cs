using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class UploadController : BaseApiController
    {
        private readonly IFileUploadService _fileUploadService;

        public UploadController(IFileUploadService fileUploadService)
        {
            _fileUploadService = fileUploadService;
        }

        [HttpPost]
        [EnableRateLimiting("upload_quota")]
        [RequestSizeLimit(6_291_456)]
        [RequestFormLimits(MultipartBodyLengthLimit = 6_291_456)]
        public async Task<IActionResult> UploadImage(IFormFile? file, [FromQuery] string? folder = null)
        {
            return FromServiceResult(await _fileUploadService.UploadImageAsync(file, folder));
        }
    }
}
