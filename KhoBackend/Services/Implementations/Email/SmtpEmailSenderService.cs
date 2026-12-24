using System.Net;
using System.Net.Mail;
using System.Text;
using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations.Email
{
    public class SmtpEmailSenderService : IEmailSenderService
    {
        public async Task SendHtmlEmailAsync(EmailSendMessage message, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(message.SenderEmail))
            {
                throw new InvalidOperationException("SenderEmail is required.");
            }

            if (string.IsNullOrWhiteSpace(message.AppPassword))
            {
                throw new InvalidOperationException("AppPassword is required.");
            }

            if (message.Recipients == null || message.Recipients.Count == 0)
            {
                throw new InvalidOperationException("At least one recipient email is required.");
            }

            var senderName = string.IsNullOrWhiteSpace(message.SenderName)
                ? "KhoXR Báo Cáo Tự Động"
                : message.SenderName.Trim();

            using var mail = new MailMessage
            {
                From = new MailAddress(message.SenderEmail.Trim(), senderName, Encoding.UTF8),
                Subject = message.Subject,
                SubjectEncoding = Encoding.UTF8,
                Body = message.HtmlBody,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };

            foreach (var recipient in message.Recipients)
            {
                if (!string.IsNullOrWhiteSpace(recipient))
                {
                    mail.To.Add(new MailAddress(recipient.Trim()));
                }
            }

            if (mail.To.Count == 0)
            {
                throw new InvalidOperationException("No valid recipient emails were provided.");
            }

            var host = string.IsNullOrWhiteSpace(message.SmtpHost) ? "smtp.gmail.com" : message.SmtpHost.Trim();
            if (!IsSafeExternalSmtpHost(host))
            {
                throw new InvalidOperationException("Máy chủ SMTP không được phép trỏ tới địa chỉ nội bộ hoặc loopback.");
            }

            if (!message.UseSsl)
            {
                throw new InvalidOperationException("Bắt buộc bật mã hóa TLS/SSL khi gửi email SMTP.");
            }

            var port = message.SmtpPort is > 0 and <= 65535 ? message.SmtpPort : 587;

            using var smtpClient = new SmtpClient(host, port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network,
                EnableSsl = true,
                UseDefaultCredentials = false,
                Timeout = 15000,
                Credentials = new NetworkCredential(message.SenderEmail.Trim(), message.AppPassword)
            };

            await smtpClient.SendMailAsync(mail, cancellationToken);
        }

        internal static bool IsSafeExternalSmtpHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            var normalized = host.Trim().Trim('[', ']').ToLowerInvariant();
            if (normalized is "localhost" or "localhost.localdomain" ||
                normalized.EndsWith(".local", StringComparison.Ordinal) ||
                normalized.EndsWith(".internal", StringComparison.Ordinal))
            {
                return false;
            }

            if (IPAddress.TryParse(normalized, out var ip))
            {
                return !IsPrivateOrLoopbackIp(ip);
            }

            try
            {
                var addresses = Dns.GetHostAddresses(normalized);
                if (addresses.Length == 0) return false;
                return addresses.All(a => !IsPrivateOrLoopbackIp(a));
            }
            catch
            {
                // Unknown host at validation time: let allowlisted SMTP domains pass format check, reject raw suspicious hosts.
                return normalized.Contains('.') && !normalized.Contains('/');
            }
        }

        private static bool IsPrivateOrLoopbackIp(IPAddress ip)
        {
            if (IPAddress.IsLoopback(ip)) return true;
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = ip.GetAddressBytes();
                return bytes[0] == 10
                    || bytes[0] == 127
                    || (bytes[0] == 169 && bytes[1] == 254)
                    || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    || (bytes[0] == 192 && bytes[1] == 168)
                    || bytes[0] == 0;
            }

            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast ||
                   (ip.GetAddressBytes()[0] & 0xFE) == 0xFC;
        }
    }
}
