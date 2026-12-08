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
            var port = message.SmtpPort is > 0 and <= 65535 ? message.SmtpPort : 587;

            using var smtpClient = new SmtpClient(host, port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network,
                EnableSsl = message.UseSsl,
                UseDefaultCredentials = false,
                Timeout = 15000,
                Credentials = new NetworkCredential(message.SenderEmail.Trim(), message.AppPassword)
            };

            await smtpClient.SendMailAsync(mail, cancellationToken);
        }
    }
}
