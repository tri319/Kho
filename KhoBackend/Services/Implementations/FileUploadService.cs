using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations.Storage;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace KhoBackend.Services.Implementations
{
    public class FileUploadService : IFileUploadService
    {
        private readonly IFileStorageProvider _storageProvider;
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxFileSizeBytes = 5 * 1024 * 1024;

        public FileUploadService(
            IWebHostEnvironment environment,
            IFileStorageProvider? storageProvider = null)
        {
            _storageProvider = storageProvider ?? new LocalFileStorageProvider(environment);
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

            await using var memoryBuffer = new MemoryStream((int)Math.Min(file.Length, MaxFileSizeBytes));
            await using (var uploadStream = file.OpenReadStream())
            {
                var buffer = new byte[81920];
                long totalRead = 0;
                int bytesRead;
                while ((bytesRead = await uploadStream.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
                {
                    totalRead += bytesRead;
                    if (totalRead > MaxFileSizeBytes)
                    {
                        return ServiceResult<UploadResponseDto>.Fail(400, "Dung lượng ảnh vượt quá giới hạn 5MB.");
                    }
                    await memoryBuffer.WriteAsync(buffer.AsMemory(0, bytesRead));
                }
            }

            var dimensionCheck = InspectMemoryStream(memoryBuffer, extension);
            if (!dimensionCheck.IsValid)
            {
                return ServiceResult<UploadResponseDto>.Fail(
                    400,
                    dimensionCheck.ErrorMessage ?? "Nội dung tệp không khớp với định dạng ảnh hợp lệ.");
            }

            var folderLower = folder?.Trim().ToLowerInvariant();
            var safeFolder = folderLower == "deliveries"
                ? "deliveries"
                : (folderLower == "avatars" ? "avatars" : "products");

            var uniqueFileName = $"{Guid.NewGuid():N}{extension}";
            var relativePath = $"{safeFolder}/{uniqueFileName}";
            var contentType = extension switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };

            memoryBuffer.Position = 0;
            var saved = await _storageProvider.SaveAsync(memoryBuffer, relativePath, contentType);

            return ServiceResult<UploadResponseDto>.Ok(new UploadResponseDto
            {
                Url = saved.PublicUrl,
                FileName = uniqueFileName,
                Size = saved.SavedBytes > 0 ? saved.SavedBytes : file.Length,
                Message = "Tải ảnh lên thành công!"
            });
        }

        private static ImageDimensionCheckResult InspectMemoryStream(MemoryStream memoryBuffer, string extension)
        {
            var fileBytes = memoryBuffer.GetBuffer().AsSpan(0, (int)memoryBuffer.Length);
            return ImageHeaderInspector.Inspect(fileBytes, extension);
        }
    }
}
