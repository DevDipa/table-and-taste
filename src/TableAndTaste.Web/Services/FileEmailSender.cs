using System.Text;
using Microsoft.Extensions.Options;

namespace TableAndTaste.Web.Services;

public sealed class FileEmailSender : IEmailSender
{
    private readonly string _pickupDirectory;
    private readonly EmailOptions _options;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(
        IWebHostEnvironment environment,
        IOptions<EmailOptions> options,
        ILogger<FileEmailSender> logger)
    {
        _options = options.Value;
        _pickupDirectory = string.IsNullOrWhiteSpace(_options.PickupDirectory)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "emails")
            : _options.PickupDirectory;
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
        if (string.IsNullOrWhiteSpace(message.To))
        {
            throw new ArgumentException("A recipient is required.", nameof(message));
        }

        Directory.CreateDirectory(_pickupDirectory);

        var fileName = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.html";
        var filePath = Path.Combine(_pickupDirectory, fileName);

        var builder = new StringBuilder()
            .AppendLine("<!DOCTYPE html>")
            .AppendLine("<html><body>")
            .AppendLine("<dl>")
            .Append("<dt>From</dt><dd>")
            .Append(System.Net.WebUtility.HtmlEncode($"{_options.FromName} <{_options.FromAddress}>"))
            .AppendLine("</dd>")
            .Append("<dt>To</dt><dd>").Append(System.Net.WebUtility.HtmlEncode(message.To)).AppendLine("</dd>");

        if (!string.IsNullOrWhiteSpace(message.ReplyTo))
        {
            var replyTo = string.IsNullOrWhiteSpace(message.ReplyToName)
                ? message.ReplyTo
                : $"{message.ReplyToName} <{message.ReplyTo}>";
            builder.Append("<dt>Reply-To</dt><dd>")
                .Append(System.Net.WebUtility.HtmlEncode(replyTo))
                .AppendLine("</dd>");
        }

        builder
            .Append("<dt>Subject</dt><dd>").Append(System.Net.WebUtility.HtmlEncode(message.Subject)).AppendLine("</dd>")
            .AppendLine("</dl><hr />")
            .AppendLine(message.HtmlBody)
            .AppendLine("</body></html>");

        await File.WriteAllTextAsync(filePath, builder.ToString(), cancellationToken);

        _logger.LogInformation("Development email written to pickup directory. Subject={Subject}", message.Subject);
    }
}

