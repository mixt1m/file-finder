using FileFinderHttpServer.Options;
using System.IO;
using System.Net;
using System.Net.Mail;

namespace FileFinderHttpServer.Services;

public sealed class EmailService(EmailOptions options)
{
    private readonly EmailOptions _options = options;

    public async Task SendFileAsync(string to, string subject, string body, Stream attachment, string attachmentName, string contentType, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.Host))
            throw new InvalidOperationException("SMTP host is not configured.");

        using var message = new MailMessage
        {
            Subject = subject,
            Body = body,
            From = new MailAddress(_options.FromAddress, _options.FromName),
            IsBodyHtml = false
        };
        message.To.Add(to);
        attachment.Position = 0;
        var mediaType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;
        message.Attachments.Add(new Attachment(attachment, attachmentName, mediaType));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.UseSsl
        };

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }

        using var registration = ct.Register(static state => ((SmtpClient)state!).SendAsyncCancel(), client);
        await client.SendMailAsync(message);
    }
}
