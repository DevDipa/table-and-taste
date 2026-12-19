using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace TableAndTaste.Web.Services;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _options.ValidateForSmtp();
        _logger = logger;
    }

    public Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        return SendAsync(new EmailMessage
        {
            To = to,
            Subject = subject,
            HtmlBody = htmlBody
        }, cancellationToken);
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ValidateMessage(message);

        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To.Trim()));
        if (!string.IsNullOrWhiteSpace(message.ReplyTo))
        {
            mime.ReplyTo.Add(new MailboxAddress(message.ReplyToName?.Trim() ?? string.Empty, message.ReplyTo.Trim()));
        }

        mime.Subject = SanitizeHeaderValue(message.Subject);
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody ?? string.Empty }.ToMessageBody();

        using var client = new SmtpClient();
        try
        {
            var secureSocketOptions = _options.Smtp.UseStartTls
                ? SecureSocketOptions.StartTls
                : SecureSocketOptions.Auto;

            await client.ConnectAsync(_options.Smtp.Host, _options.Smtp.Port, secureSocketOptions, cancellationToken);
            await client.AuthenticateAsync(_options.Smtp.UserName, _options.Smtp.Password, cancellationToken);
            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger.LogInformation("Email sent via SMTP. Subject={Subject}", mime.Subject);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "SMTP email delivery failed. Subject={Subject}", mime.Subject);
            throw new EmailDeliveryException("The email could not be delivered. Please try again later.", ex);
        }
    }

    private static void ValidateMessage(EmailMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.To) || !EmailOptions.IsValidAddress(message.To))
        {
            throw new ArgumentException("A valid recipient email address is required.", nameof(message));
        }

        if (string.IsNullOrWhiteSpace(message.Subject))
        {
            throw new ArgumentException("A subject is required.", nameof(message));
        }

        if (ContainsHeaderInjection(message.Subject))
        {
            throw new ArgumentException("Subject contains invalid characters.", nameof(message));
        }

        if (!string.IsNullOrWhiteSpace(message.ReplyTo))
        {
            if (!EmailOptions.IsValidAddress(message.ReplyTo) || ContainsHeaderInjection(message.ReplyTo))
            {
                throw new ArgumentException("A valid reply-to email address is required.", nameof(message));
            }
        }

        if (!string.IsNullOrWhiteSpace(message.ReplyToName) && ContainsHeaderInjection(message.ReplyToName))
        {
            throw new ArgumentException("Reply-to name contains invalid characters.", nameof(message));
        }
    }

    private static bool ContainsHeaderInjection(string? value)
    {
        return !string.IsNullOrEmpty(value) && value.AsSpan().ContainsAny('\r', '\n');
    }

    private static string SanitizeHeaderValue(string value)
    {
        return value.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal)
            .Trim();
    }
}

public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

