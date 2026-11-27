using KhoBackend.DTOs.Common;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace KhoBackend.Services.Implementations
{
    public class FileUploadService : IFileUploadService
    {
        private readonly IWebHostEnvironment _environment;
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        private const long MaxFileSizeBytes = 10 * 1024 * 1024;

        public FileUploadService(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        public async Task<ServiceResult<UploadResponseDto>> UploadImageAsync(IFormFile? file, string? folder)
        {
            if (file == null || file.Length == 0)
            {
                return ServiceResult<UploadResponseDto>.Fail(400, "Không tìm thấy tệp tải lên hoặc tệp rỗng.");
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
            {
                return ServiceResult<UploadResponseDto>.Fail(400, "Định dạng ảnh không hợp lệ. Chỉ chấp nhận JPG, PNG, WEBP, GIF.");
            }

            if (file.Length > MaxFileSizeBytes)
            {
                return ServiceResult<UploadResponseDto>.Fail(400, "Dung lượng ảnh vượt quá giới hạn 10MB.");
            }

            var folderLower = folder?.Trim().ToLowerInvariant();
            var safeFolder = folderLower == "deliveries"
                ? "deliveries"
                : (folderLower == "avatars" ? "avatars" : "products");

            var webRoot = _environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsDir = Path.Combine(webRoot, "uploads", safeFolder);
            if (!Directory.Exists(uploadsDir))
            {
                Directory.CreateDirectory(uploadsDir);
            }

            var safeName = Path.GetFileNameWithoutExtension(file.FileName);
            safeName = string.Join("_", safeName.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            if (safeName.Length > 30) safeName = safeName[..30];

            var guidPrefix = Guid.NewGuid().ToString("N")[..6];
            var uniqueFileName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{guidPrefix}_{safeName}{extension}";
            var filePath = Path.Combine(uploadsDir, uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var relativeUrl = $"/uploads/{safeFolder}/{uniqueFileName}";
            return ServiceResult<UploadResponseDto>.Ok(new UploadResponseDto
            {
                Url = relativeUrl,
                FileName = uniqueFileName,
                Size = file.Length,
                Message = "Tải ảnh lên thành công!"
            });
        }
    }
}
