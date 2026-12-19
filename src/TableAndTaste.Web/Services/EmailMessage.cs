namespace TableAndTaste.Web.Services;

public sealed class EmailMessage
{
    public required string To { get; init; }
    public required string Subject { get; init; }
    public required string HtmlBody { get; init; }
    public string? ReplyTo { get; init; }
    public string? ReplyToName { get; init; }
}

