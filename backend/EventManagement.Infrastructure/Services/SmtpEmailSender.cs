using EventManagement.Application.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace EventManagement.Infrastructure.Services;

public sealed class SmtpEmailSender : IEmailSender
{
    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string textBody,
        CancellationToken cancellationToken = default)
    {
        var host = GetRequiredSetting("SMTP_HOST");
        var port = GetRequiredPort();
        var username = GetRequiredSetting("SMTP_USERNAME");
        var password = GetRequiredSetting("SMTP_PASSWORD");
        var fromEmail = GetRequiredSetting("SMTP_FROM_EMAIL");
        var fromName = GetRequiredSetting("SMTP_FROM_NAME");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, MailboxAddress.Parse(fromEmail).Address));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = textBody };

        using var client = new SmtpClient { Timeout = 30000 };
        await client.ConnectAsync(host, port, SecureSocketOptions.StartTls, cancellationToken);
        await client.AuthenticateAsync(username, password, cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    private static string GetRequiredSetting(string key)
    {
        var value = Environment.GetEnvironmentVariable(key);
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"{key} must be configured in the environment.");
    }

    private int GetRequiredPort()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var port) || port != 587)
        {
            throw new InvalidOperationException("SMTP_PORT must be 587 for STARTTLS.");
        }

        return port;
    }
}
