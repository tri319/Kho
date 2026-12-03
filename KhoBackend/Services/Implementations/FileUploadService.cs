using KhoBackend.DTOs.Common;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace KhoBackend.Services.Implementations
{
    public class FileUploadService : IFileUploadService
    {
        private readonly IWebHostEnvironment _environment;
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxFileSizeBytes = 5 * 1024 * 1024;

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
                return ServiceResult<UploadResponseDto>.Fail(400, "Định dạng ảnh không hợp lệ. Chỉ chấp nhận JPG, JPEG, PNG, WEBP.");
            }

            if (file.Length > MaxFileSizeBytes)
            {
                return ServiceResult<UploadResponseDto>.Fail(400, "Dung lượng ảnh vượt quá giới hạn 5MB.");
            }

            if (!await HasValidImageMagicBytesAsync(file, extension))
            {
                return ServiceResult<UploadResponseDto>.Fail(400, "Nội dung tệp không khớp với định dạng ảnh hợp lệ (JPG, PNG, WEBP).");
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

            var uniqueFileName = $"{Guid.NewGuid():N}{extension}";
            var filePath = Path.Combine(uploadsDir, uniqueFileName);

            await using (var stream = new FileStream(filePath, FileMode.Create))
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

        private static async Task<bool> HasValidImageMagicBytesAsync(IFormFile file, string extension)
        {
            var header = new byte[12];
            int totalRead = 0;

            await using var stream = file.OpenReadStream();
            while (totalRead < header.Length)
            {
                var bytesRead = await stream.ReadAsync(header.AsMemory(totalRead, header.Length - totalRead));
                if (bytesRead == 0)
                {
                    break;
                }
                totalRead += bytesRead;
            }

            return extension switch
            {
                ".jpg" or ".jpeg" => totalRead >= 3 &&
                    header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => totalRead >= 8 &&
                    header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                    header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                ".webp" => totalRead >= 12 &&
                    header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
                    header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P',
                _ => false
            };
        }
    }
}
