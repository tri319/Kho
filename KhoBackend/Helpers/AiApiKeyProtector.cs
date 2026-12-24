using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace KhoBackend.Helpers
{
    public static class AiApiKeyProtector
    {
        public const string Purpose = "KhoXR.AiApiConfig.ApiKey.v1";
        public const string EncryptedPrefix = "DP1:";

        public static bool IsProtected(string? value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value.TrimStart().StartsWith(EncryptedPrefix, StringComparison.Ordinal);
        }

        public static string Protect(IDataProtectionProvider? provider, string? rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey))
            {
                return string.Empty;
            }

            var trimmed = rawKey.Trim();
            if (trimmed.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
                return trimmed;
            }

            if (provider == null)
            {
                return trimmed;
            }

            var protector = provider.CreateProtector(Purpose);
            return $"{EncryptedPrefix}{protector.Protect(trimmed)}";
        }

        public static string Unprotect(IDataProtectionProvider? provider, string? storedValue, ILogger? logger = null)
        {
            if (string.IsNullOrWhiteSpace(storedValue))
            {
                return string.Empty;
            }

            var trimmed = storedValue.Trim();
            if (!trimmed.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
                // Tương thích ngược với bản ghi cũ chưa mã hóa dưới SQL Server
                return trimmed;
            }

            if (provider == null)
            {
                return string.Empty;
            }

            var cipherText = trimmed[EncryptedPrefix.Length..];
            if (string.IsNullOrWhiteSpace(cipherText))
            {
                return string.Empty;
            }

            try
            {
                var protector = provider.CreateProtector(Purpose);
                return protector.Unprotect(cipherText).Trim();
            }
            catch (CryptographicException ex)
            {
                logger?.LogCritical(ex, "CRITICAL: Failed to decrypt DataProtection secret for purpose {Purpose}. Key ring may be missing or corrupted.", Purpose);
                System.Diagnostics.Trace.TraceError($"[CRITICAL] Failed to decrypt secret ({Purpose}): {ex.GetType().Name}");
                return string.Empty;
            }
        }
    }
}
