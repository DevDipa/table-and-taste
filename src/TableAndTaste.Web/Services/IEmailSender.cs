namespace TableAndTaste.Web.Services;

public interface IEmailSender
{
    Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default);

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

