using KhoBackend.Helpers;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;

namespace KhoBackend.Services.Implementations.Storage
{
    public sealed class LocalFileStorageProvider : IFileStorageProvider
    {
        private readonly IWebHostEnvironment _environment;
        private readonly long _maxTotalLocalBytes;

        public LocalFileStorageProvider(
            IWebHostEnvironment environment,
            IConfiguration? configuration = null)
        {
            _environment = environment;
            var maxMb = Math.Clamp(configuration?.GetValue<int?>("Storage:MaxTotalLocalMegabytes") ?? 2048, 10, 1024 * 1024);
            _maxTotalLocalBytes = (long)maxMb * 1024L * 1024L;
        }

        public async Task<FileStorageSaveResult> SaveAsync(
            Stream content,
            string relativePath,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            var normalizedRel = relativePath.Replace('\\', '/').TrimStart('/');
            var webRoot = _environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsRoot = Path.Combine(webRoot, "uploads");
            if (!Directory.Exists(uploadsRoot))
            {
                Directory.CreateDirectory(uploadsRoot);
            }

            long incomingLength = content.CanSeek ? content.Length : 0L;
            long currentTotalBytes = CalculateDirectorySizeSafe(uploadsRoot);
            if (currentTotalBytes + incomingLength > _maxTotalLocalBytes)
            {
                throw new AppException(507, "Dung lượng thư mục lưu trữ nội bộ đã đạt ngưỡng tối đa cho phép.");
            }

            var targetPath = Path.Combine(uploadsRoot, normalizedRel.Replace('/', Path.DirectorySeparatorChar));
            var fullUploadsRoot = Path.GetFullPath(uploadsRoot);
            var fullTargetPath = Path.GetFullPath(targetPath);
            if (!fullTargetPath.StartsWith(fullUploadsRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new AppException(400, "Đường dẫn lưu trữ tệp không hợp lệ.");
            }

            var targetDir = Path.GetDirectoryName(fullTargetPath)!;
            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            if (content.CanSeek)
            {
                content.Position = 0;
            }

            await using (var fs = new FileStream(fullTargetPath, FileMode.Create))
            {
                await content.CopyToAsync(fs, cancellationToken);
            }

            var fileInfo = new FileInfo(fullTargetPath);
            return new FileStorageSaveResult
            {
                PublicUrl = $"/uploads/{normalizedRel}",
                SavedBytes = fileInfo.Exists ? fileInfo.Length : incomingLength
            };
        }

        private static long CalculateDirectorySizeSafe(string rootDir)
        {
            try
            {
                long total = 0;
                foreach (var file in Directory.EnumerateFiles(rootDir, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        total += new FileInfo(file).Length;
                    }
                    catch
                    {
                        // Ignore files being deleted/rotated concurrently
                    }
                }
                return total;
            }
            catch
            {
                return 0;
            }
        }
    }
}
