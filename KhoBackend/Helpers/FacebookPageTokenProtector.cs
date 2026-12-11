using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace KhoBackend.Helpers
{
    public interface IFacebookPageTokenProtector
    {
        string ProtectPageToken(string? rawToken);
        string UnprotectPageToken(string? storedValue);
        string ProtectWebhookVerifyToken(string? rawToken);
        string UnprotectWebhookVerifyToken(string? storedValue);
        string ProtectAppSecret(string? rawSecret);
        string UnprotectAppSecret(string? storedValue);
        bool IsProtected(string? value);
    }

    public sealed class FacebookPageTokenProtectorService : IFacebookPageTokenProtector
    {
        private readonly IDataProtectionProvider? _provider;

        public FacebookPageTokenProtectorService(IDataProtectionProvider? provider = null)
        {
            _provider = provider;
        }

        public string ProtectPageToken(string? rawToken)
            => FacebookPageTokenProtector.ProtectWithPurpose(_provider, rawToken, FacebookPageTokenProtector.Purpose);

        public string UnprotectPageToken(string? storedValue)
            => FacebookPageTokenProtector.UnprotectWithPurpose(_provider, storedValue, FacebookPageTokenProtector.Purpose);

        public string ProtectWebhookVerifyToken(string? rawToken)
            => FacebookPageTokenProtector.ProtectWithPurpose(_provider, rawToken, FacebookPageTokenProtector.WebhookVerifyTokenPurpose);

        public string UnprotectWebhookVerifyToken(string? storedValue)
            => FacebookPageTokenProtector.UnprotectWithPurpose(_provider, storedValue, FacebookPageTokenProtector.WebhookVerifyTokenPurpose);

        public string ProtectAppSecret(string? rawSecret)
            => FacebookPageTokenProtector.ProtectWithPurpose(_provider, rawSecret, FacebookPageTokenProtector.AppSecretPurpose);

        public string UnprotectAppSecret(string? storedValue)
            => FacebookPageTokenProtector.UnprotectWithPurpose(_provider, storedValue, FacebookPageTokenProtector.AppSecretPurpose);

        public bool IsProtected(string? value)
            => FacebookPageTokenProtector.IsProtected(value);
    }

    public static class FacebookPageTokenProtector
    {
        public const string Purpose = "KhoXR.Facebook.PageAccessToken.v1";
        public const string WebhookVerifyTokenPurpose = "KhoXR.Facebook.WebhookVerifyToken.v1";
        public const string AppSecretPurpose = "KhoXR.Facebook.AppSecret.v1";
        public const string EncryptedPrefix = "DP1:";

        public static bool IsProtected(string? value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value.TrimStart().StartsWith(EncryptedPrefix, StringComparison.Ordinal);
        }

        public static string Protect(IDataProtectionProvider? provider, string? rawToken)
            => ProtectWithPurpose(provider, rawToken, Purpose);

        public static string Unprotect(IDataProtectionProvider? provider, string? storedValue)
            => UnprotectWithPurpose(provider, storedValue, Purpose);

        public static string ProtectWithPurpose(IDataProtectionProvider? provider, string? rawValue, string purpose)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return string.Empty;
            }

            var trimmed = rawValue.Trim();
            if (trimmed.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
                return trimmed;
            }

            if (provider == null)
            {
                return trimmed;
            }

            var protector = provider.CreateProtector(purpose);
            return $"{EncryptedPrefix}{protector.Protect(trimmed)}";
        }

        public static string UnprotectWithPurpose(IDataProtectionProvider? provider, string? storedValue, string purpose)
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
                var protector = provider.CreateProtector(purpose);
                return protector.Unprotect(cipherText).Trim();
            }
            catch (CryptographicException)
            {
                return string.Empty;
            }
        }
    }
}
