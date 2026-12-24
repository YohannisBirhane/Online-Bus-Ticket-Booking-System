using System.Net;
using System.Net.Mail;

namespace BusTicketBooking.API.Services;

public sealed class SmtpEmailSender(IConfiguration configuration) : IEmailSender
{
    public async Task SendAsync(
        string toEmail,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        var smtp = configuration.GetSection("Smtp");
        var host = smtp["Host"]?.Trim();
        var port = int.TryParse(smtp["Port"], out var parsedPort) ? parsedPort : 587;
        var fromEmail = smtp["FromEmail"]?.Trim();
        var fromName = smtp["FromName"]?.Trim() is { Length: > 0 } name ? name : "Debre Berhan Bus Booking";
        var username = smtp["Username"]?.Trim();
        var password = smtp["Password"];
        var enableSsl = !bool.TryParse(smtp["EnableSsl"], out var ssl) || ssl;

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(fromEmail) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "SMTP email is not configured. Set Smtp:FromEmail, Smtp:Username, and Smtp:Password in user-secrets.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        message.To.Add(new MailAddress(toEmail));

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, password)
        };

        await client.SendMailAsync(message, cancellationToken);
    }
}
