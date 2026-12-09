using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace KhoBackend.Helpers
{
    public static class FacebookPageTokenProtector
    {
        public const string Purpose = "KhoXR.Facebook.PageAccessToken.v1";
        public const string EncryptedPrefix = "DP1:";

        public static bool IsProtected(string? value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value.TrimStart().StartsWith(EncryptedPrefix, StringComparison.Ordinal);
        }

        public static string Protect(IDataProtectionProvider? provider, string? rawToken)
        {
            if (string.IsNullOrWhiteSpace(rawToken))
            {
                return string.Empty;
            }

            var trimmed = rawToken.Trim();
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

        public static string Unprotect(IDataProtectionProvider? provider, string? storedValue)
        {
            if (string.IsNullOrWhiteSpace(storedValue))
            {
                return string.Empty;
            }

            var trimmed = storedValue.Trim();
            if (!trimmed.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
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
            catch (CryptographicException)
            {
                return string.Empty;
            }
        }
    }
}
