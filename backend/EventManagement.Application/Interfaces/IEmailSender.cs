namespace EventManagement.Application.Interfaces;

public interface IEmailSender
{
    Task SendEmailAsync(
        string recipient,
        string subject,
        string textBody,
        CancellationToken cancellationToken = default);
}
