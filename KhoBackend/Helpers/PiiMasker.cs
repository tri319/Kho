using System.Text.RegularExpressions;

namespace KhoBackend.Helpers
{
    public static partial class PiiMasker
    {
        [GeneratedRegex(@"(?<![a-zA-Z0-9._%+-])([a-zA-Z0-9._%+-]{1,2})[a-zA-Z0-9._%+-]*@([a-zA-Z0-9.-]+\.[a-zA-Z]{2,})", RegexOptions.Compiled)]
        private static partial Regex EmailRegex();

        [GeneratedRegex(@"(?<!\d)(0|\+84)(\d{2})[\s.\-]?(\d{3,4})[\s.\-]?(\d{3})(?!\d)", RegexOptions.Compiled)]
        private static partial Regex PhoneRegex();

        public static string MaskPhone(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return "--";
            var trimmed = phone.Trim();
            var digits = new string(trimmed.Where(char.IsDigit).ToArray());
            if (digits.Length >= 7)
            {
                return $"{digits[..3]}***{digits[^3..]}";
            }
            if (digits.Length >= 4)
            {
                return $"{digits[..2]}***{digits[^1..]}";
            }
            return "***";
        }

        public static string MaskEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return "--";
            var trimmed = email.Trim();
            var atIndex = trimmed.IndexOf('@');
            if (atIndex <= 0 || atIndex == trimmed.Length - 1) return "***";

            var local = trimmed[..atIndex];
            var domain = trimmed[(atIndex + 1)..];
            var visible = local.Length >= 2 ? local[..2] : local[..1];
            return $"{visible}***@{domain}";
        }

        public static string MaskPiiInText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var masked = EmailRegex().Replace(text, "$1***@$2");
            masked = PhoneRegex().Replace(masked, "$1$2***$4");
            return masked;
        }
    }
}
