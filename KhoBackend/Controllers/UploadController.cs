using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class UploadController : ControllerBase
    {
        private readonly IWebHostEnvironment _environment;

        public UploadController(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        [HttpPost]
        public async Task<IActionResult> UploadImage(IFormFile? file, [FromQuery] string? folder = null)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { message = "Không tìm thấy tệp tải lên hoặc tệp rỗng." });
            }

            // Validate file extension
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                return BadRequest(new { message = "Định dạng ảnh không hợp lệ. Chỉ chấp nhận JPG, PNG, WEBP, GIF." });
            }

            // Max 10MB
            if (file.Length > 10 * 1024 * 1024)
            {
                return BadRequest(new { message = "Dung lượng ảnh vượt quá giới hạn 10MB." });
            }

            var folderLower = folder?.Trim().ToLowerInvariant();
            var safeFolder = folderLower == "deliveries"
                ? "deliveries"
                : (folderLower == "avatars" ? "avatars" : "products");

            // Ensure directory exists
            var webRoot = _environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsDir = Path.Combine(webRoot, "uploads", safeFolder);
            if (!Directory.Exists(uploadsDir))
            {
                Directory.CreateDirectory(uploadsDir);
            }

            // Generate clean unique filename
            var safeName = Path.GetFileNameWithoutExtension(file.FileName);
            safeName = string.Join("_", safeName.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            if (safeName.Length > 30) safeName = safeName.Substring(0, 30);
            var guidPrefix = Guid.NewGuid().ToString("N")[..6];
            var uniqueFileName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{guidPrefix}_{safeName}{extension}";
            var filePath = Path.Combine(uploadsDir, uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var relativeUrl = $"/uploads/{safeFolder}/{uniqueFileName}";
            return Ok(new
            {
                url = relativeUrl,
                fileName = uniqueFileName,
                size = file.Length,
                message = "Tải ảnh lên thành công!"
            });
        }
    }
}
