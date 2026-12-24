using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using KhoBackend.Helpers;
using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations.Storage
{
    /// <summary>
    /// Lưu trữ file lên AWS S3 / Cloudflare R2 / MinIO qua REST API với chữ ký AWS Signature V4 (không phụ thuộc SDK nặng).
    /// </summary>
    public sealed class S3CompatibleStorageProvider : IFileStorageProvider
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string _endpoint;
        private readonly string _bucket;
        private readonly string _region;
        private readonly string _accessKey;
        private readonly string _secretKey;
        private readonly string? _publicBaseUrl;

        public S3CompatibleStorageProvider(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            var section = configuration.GetSection("Storage:S3");
            _endpoint = (section["Endpoint"] ?? string.Empty).Trim().TrimEnd('/');
            _bucket = (section["Bucket"] ?? string.Empty).Trim().Trim('/');
            _region = string.IsNullOrWhiteSpace(section["Region"]) ? "auto" : section["Region"]!.Trim();
            _accessKey = (section["AccessKey"] ?? string.Empty).Trim();
            _secretKey = (section["SecretKey"] ?? string.Empty).Trim();
            _publicBaseUrl = string.IsNullOrWhiteSpace(section["PublicBaseUrl"])
                ? null
                : section["PublicBaseUrl"]!.Trim().TrimEnd('/');
        }

        public async Task<FileStorageSaveResult> SaveAsync(
            Stream content,
            string relativePath,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_endpoint) ||
                string.IsNullOrWhiteSpace(_bucket) ||
                string.IsNullOrWhiteSpace(_accessKey) ||
                string.IsNullOrWhiteSpace(_secretKey))
            {
                throw new AppException(500, "Cấu hình Storage:S3 (Endpoint, Bucket, AccessKey, SecretKey) chưa đầy đủ.");
            }

            if (content.CanSeek)
            {
                content.Position = 0;
            }

            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, cancellationToken);
            var bytes = ms.ToArray();

            var normalizedKey = $"uploads/{relativePath.Replace('\\', '/').TrimStart('/')}";
            var targetUri = new Uri($"{_endpoint}/{_bucket}/{normalizedKey}");

            var utcNow = DateTime.UtcNow;
            var amzDate = utcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
            var dateStamp = utcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            var payloadHash = ToHexLower(SHA256.HashData(bytes));
            var hostHeader = targetUri.IsDefaultPort
                ? targetUri.Host
                : $"{targetUri.Host}:{targetUri.Port}";

            var canonicalHeaders =
                $"content-type:{contentType}\n" +
                $"host:{hostHeader}\n" +
                $"x-amz-content-sha256:{payloadHash}\n" +
                $"x-amz-date:{amzDate}\n";
            const string signedHeaders = "content-type;host;x-amz-content-sha256;x-amz-date";

            var canonicalRequest = string.Join('\n',
                "PUT",
                targetUri.AbsolutePath,
                string.Empty,
                canonicalHeaders,
                signedHeaders,
                payloadHash);

            var credentialScope = $"{dateStamp}/{_region}/s3/aws4_request";
            var stringToSign = string.Join('\n',
                "AWS4-HMAC-SHA256",
                amzDate,
                credentialScope,
                ToHexLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest))));

            var signingKey = DeriveSigningKey(_secretKey, dateStamp, _region, "s3");
            var signature = ToHexLower(HmacSha256(signingKey, stringToSign));
            var authHeader =
                $"AWS4-HMAC-SHA256 Credential={_accessKey}/{credentialScope}, SignedHeaders={signedHeaders}, Signature={signature}";

            using var request = new HttpRequestMessage(HttpMethod.Put, targetUri)
            {
                Content = new ByteArrayContent(bytes)
            };
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            request.Headers.TryAddWithoutValidation("Host", hostHeader);
            request.Headers.TryAddWithoutValidation("x-amz-date", amzDate);
            request.Headers.TryAddWithoutValidation("x-amz-content-sha256", payloadHash);
            request.Headers.TryAddWithoutValidation("Authorization", authHeader);

            var client = _httpClientFactory.CreateClient("S3Storage");
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new AppException(502, $"Không thể lưu ảnh lên S3/R2/MinIO (HTTP {(int)response.StatusCode}).");
            }

            var publicUrl = _publicBaseUrl != null
                ? $"{_publicBaseUrl}/{normalizedKey}"
                : targetUri.ToString();

            return new FileStorageSaveResult
            {
                PublicUrl = publicUrl,
                SavedBytes = bytes.LongLength
            };
        }

        public async Task<FileStorageOpenResult?> OpenReadAsync(
            string publicUrlOrRelativePath,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(publicUrlOrRelativePath))
            {
                return null;
            }

            var trimmed = publicUrlOrRelativePath.Trim();
            Uri? targetUri = null;
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var abs) &&
                (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
            {
                if (!IsAllowedStorageUri(abs))
                {
                    return null;
                }
                targetUri = abs;
            }
            else if (!string.IsNullOrWhiteSpace(_publicBaseUrl))
            {
                var rel = trimmed.Replace('\\', '/').TrimStart('/');
                if (!rel.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
                {
                    rel = $"uploads/{rel}";
                }
                if (Uri.TryCreate($"{_publicBaseUrl}/{rel}", UriKind.Absolute, out var resolved) &&
                    IsAllowedStorageUri(resolved))
                {
                    targetUri = resolved;
                }
            }

            if (targetUri == null)
            {
                return null;
            }

            const int maxBytes = 10 * 1024 * 1024;
            var client = _httpClientFactory.CreateClient("S3Storage");
            using var response = await client.GetAsync(targetUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var finalUri = response.RequestMessage?.RequestUri ?? targetUri;
            if (!IsAllowedStorageUri(finalUri))
            {
                return null;
            }

            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength.HasValue && contentLength.Value > maxBytes)
            {
                return null;
            }

            await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var bufferStream = new MemoryStream();
            var chunk = new byte[81920];
            long totalRead = 0;
            int bytesRead;
            while ((bytesRead = await responseStream.ReadAsync(chunk, cancellationToken)) > 0)
            {
                totalRead += bytesRead;
                if (totalRead > maxBytes)
                {
                    await bufferStream.DisposeAsync();
                    return null;
                }
                bufferStream.Write(chunk, 0, bytesRead);
            }

            if (bufferStream.Length == 0)
            {
                await bufferStream.DisposeAsync();
                return null;
            }

            bufferStream.Position = 0;
            var fileName = Path.GetFileName(finalUri.AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "product.jpg";
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
            return new FileStorageOpenResult
            {
                Stream = bufferStream,
                FileName = fileName,
                ContentType = mediaType
            };
        }

        private bool IsAllowedStorageUri(Uri candidate)
        {
            if (candidate.Scheme != Uri.UriSchemeHttp && candidate.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(_publicBaseUrl) &&
                Uri.TryCreate(_publicBaseUrl, UriKind.Absolute, out var pubUri) &&
                MatchesOriginAndPathPrefix(candidate, pubUri, pubUri.AbsolutePath))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(_endpoint) &&
                !string.IsNullOrWhiteSpace(_bucket) &&
                Uri.TryCreate(_endpoint, UriKind.Absolute, out var endUri) &&
                MatchesOriginAndPathPrefix(candidate, endUri, $"{endUri.AbsolutePath.TrimEnd('/')}/{_bucket}"))
            {
                return true;
            }

            return false;
        }

        private static bool MatchesOriginAndPathPrefix(Uri candidate, Uri allowedBase, string rawPrefix)
        {
            if (!string.Equals(candidate.Scheme, allowedBase.Scheme, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(candidate.Host, allowedBase.Host, StringComparison.OrdinalIgnoreCase) ||
                candidate.Port != allowedBase.Port)
            {
                return false;
            }

            var normalizedPrefix = rawPrefix.TrimEnd('/');
            if (string.IsNullOrEmpty(normalizedPrefix))
            {
                return candidate.AbsolutePath.StartsWith('/');
            }

            return candidate.AbsolutePath.StartsWith(normalizedPrefix + "/", StringComparison.Ordinal);
        }

        private static byte[] DeriveSigningKey(string secretKey, string dateStamp, string region, string service)
        {
            var kDate = HmacSha256(Encoding.UTF8.GetBytes($"AWS4{secretKey}"), dateStamp);
            var kRegion = HmacSha256(kDate, region);
            var kService = HmacSha256(kRegion, service);
            return HmacSha256(kService, "aws4_request");
        }

        private static byte[] HmacSha256(byte[] key, string data)
            => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(data));

        private static string ToHexLower(byte[] bytes)
            => Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
