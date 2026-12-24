using System.Collections.Concurrent;
using KhoBackend.Helpers;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;

namespace KhoBackend.Services.Implementations.Storage
{
    public sealed class LocalFileStorageProvider : IFileStorageProvider
    {
        private sealed class CachedDirSize
        {
            public long Bytes;
            public long ExpiresAtTicks;
        }

        private static readonly ConcurrentDictionary<string, CachedDirSize> DirSizeCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan DirSizeCacheTtl = TimeSpan.FromSeconds(60);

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
            long currentTotalBytes = GetCachedDirectorySize(uploadsRoot);
            if (currentTotalBytes + incomingLength > _maxTotalLocalBytes)
            {
                throw new AppException(507, "Dung lượng thư mục lưu trữ nội bộ đã đạt ngưỡng tối đa cho phép.");
            }

            var targetPath = Path.Combine(uploadsRoot, normalizedRel.Replace('/', Path.DirectorySeparatorChar));
            var fullUploadsRoot = EnsureTrailingSeparator(Path.GetFullPath(uploadsRoot));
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
            var savedBytes = fileInfo.Exists ? fileInfo.Length : incomingLength;
            AdjustCachedDirectorySize(uploadsRoot, savedBytes);
            return new FileStorageSaveResult
            {
                PublicUrl = $"/uploads/{normalizedRel}",
                SavedBytes = savedBytes
            };
        }

        public Task<FileStorageOpenResult?> OpenReadAsync(
            string publicUrlOrRelativePath,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(publicUrlOrRelativePath))
            {
                return Task.FromResult<FileStorageOpenResult?>(null);
            }

            var raw = publicUrlOrRelativePath.Trim();
            if (Uri.TryCreate(raw, UriKind.Absolute, out var absUri) &&
                (absUri.Scheme == Uri.UriSchemeHttp || absUri.Scheme == Uri.UriSchemeHttps))
            {
                raw = absUri.AbsolutePath;
            }

            var queryIdx = raw.IndexOfAny(new[] { '?', '#' });
            if (queryIdx >= 0)
            {
                raw = raw[..queryIdx];
            }

            var normalized = raw.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return Task.FromResult<FileStorageOpenResult?>(null);
            }

            if (!normalized.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase) &&
                !normalized.StartsWith("images/", StringComparison.OrdinalIgnoreCase))
            {
                normalized = $"uploads/{normalized}";
            }

            var webRoot = _environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var allowedBase = normalized.StartsWith("images/", StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(webRoot, "images")
                : Path.Combine(webRoot, "uploads");

            var fullAllowedBase = EnsureTrailingSeparator(Path.GetFullPath(allowedBase));
            var fullTargetPath = Path.GetFullPath(Path.Combine(webRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));

            if (!fullTargetPath.StartsWith(fullAllowedBase, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(fullTargetPath))
            {
                return Task.FromResult<FileStorageOpenResult?>(null);
            }

            var ext = Path.GetExtension(fullTargetPath).ToLowerInvariant();
            var contentType = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".jpg" or ".jpeg" => "image/jpeg",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(contentType))
            {
                return Task.FromResult<FileStorageOpenResult?>(null);
            }

            var stream = new FileStream(
                fullTargetPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 65536,
                useAsync: true);

            return Task.FromResult<FileStorageOpenResult?>(new FileStorageOpenResult
            {
                Stream = stream,
                FileName = Path.GetFileName(fullTargetPath),
                ContentType = contentType
            });
        }

        private static long GetCachedDirectorySize(string rootDir)
        {
            var fullKey = Path.GetFullPath(rootDir);
            var nowTicks = DateTime.UtcNow.Ticks;
            if (DirSizeCache.TryGetValue(fullKey, out var cached) && Interlocked.Read(ref cached.ExpiresAtTicks) > nowTicks)
            {
                return Math.Max(0L, Interlocked.Read(ref cached.Bytes));
            }

            var measured = CalculateDirectorySizeSafe(fullKey);
            var expiresTicks = DateTime.UtcNow.Add(DirSizeCacheTtl).Ticks;
            DirSizeCache[fullKey] = new CachedDirSize { Bytes = measured, ExpiresAtTicks = expiresTicks };
            return measured;
        }

        private static void AdjustCachedDirectorySize(string rootDir, long deltaBytes)
        {
            var fullKey = Path.GetFullPath(rootDir);
            if (DirSizeCache.TryGetValue(fullKey, out var cached) && deltaBytes != 0)
            {
                Interlocked.Add(ref cached.Bytes, deltaBytes);
            }
        }

        private static string EnsureTrailingSeparator(string fullPath)
            => Path.TrimEndingDirectorySeparator(fullPath) + Path.DirectorySeparatorChar;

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
