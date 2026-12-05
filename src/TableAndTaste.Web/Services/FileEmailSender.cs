using System.Text;

namespace TableAndTaste.Web.Services;

public sealed class FileEmailSender : IEmailSender
{
    private readonly string _pickupDirectory;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<FileEmailSender> logger)
    {
        _pickupDirectory = configuration["Email:PickupDirectory"]
            ?? Path.Combine(environment.ContentRootPath, "App_Data", "emails");
        _logger = logger;
    }

    public async Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_pickupDirectory);

        var fileName = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.html";
        var filePath = Path.Combine(_pickupDirectory, fileName);

        var message = new StringBuilder()
            .AppendLine("<!DOCTYPE html>")
            .AppendLine("<html><body>")
            .AppendLine("<dl>")
            .Append("<dt>To</dt><dd>").Append(System.Net.WebUtility.HtmlEncode(to)).AppendLine("</dd>")
            .Append("<dt>Subject</dt><dd>").Append(System.Net.WebUtility.HtmlEncode(subject)).AppendLine("</dd>")
            .AppendLine("</dl><hr />")
            .AppendLine(htmlBody)
            .AppendLine("</body></html>")
            .ToString();

        await File.WriteAllTextAsync(filePath, message, cancellationToken);

        _logger.LogInformation("Development email written to {FilePath}.", filePath);
    }
}
