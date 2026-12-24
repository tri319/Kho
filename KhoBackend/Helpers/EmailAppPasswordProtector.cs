using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace KhoBackend.Helpers
{
    public static class EmailAppPasswordProtector
    {
        public const string Purpose = "KhoXR.EmailSmtp.AppPassword.v1";
        public const string EncryptedPrefix = "DP1:";

        public static bool IsProtected(string? value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value.TrimStart().StartsWith(EncryptedPrefix, StringComparison.Ordinal);
        }

        public static string NormalizeRawPassword(string? rawPassword)
        {
            if (string.IsNullOrWhiteSpace(rawPassword))
            {
                return string.Empty;
            }

            return rawPassword.Replace(" ", string.Empty).Trim();
        }

        public static string Protect(IDataProtectionProvider? provider, string? rawPassword)
        {
            if (string.IsNullOrWhiteSpace(rawPassword))
            {
                return string.Empty;
            }

            var trimmed = rawPassword.Trim();
            if (trimmed.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
                return trimmed;
            }

            var cleaned = NormalizeRawPassword(trimmed);
            if (string.IsNullOrEmpty(cleaned))
            {
                return string.Empty;
            }

            if (provider == null)
            {
                return cleaned;
            }

            var protector = provider.CreateProtector(Purpose);
            return $"{EncryptedPrefix}{protector.Protect(cleaned)}";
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
                return NormalizeRawPassword(trimmed);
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
                return NormalizeRawPassword(protector.Unprotect(cipherText));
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
