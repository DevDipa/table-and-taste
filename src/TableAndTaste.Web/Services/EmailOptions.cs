using System.ComponentModel.DataAnnotations;
using System.Net.Mail;

namespace TableAndTaste.Web.Services;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "File";

    public string? PickupDirectory { get; set; }

    public string FromAddress { get; set; } = "tableandtaste.local@gmail.com";

    public string FromName { get; set; } = "Table & Taste";

    public string? RestaurantInbox { get; set; }

    public SmtpEmailOptions Smtp { get; set; } = new();

    public string EffectiveRestaurantInbox()
    {
        return string.IsNullOrWhiteSpace(RestaurantInbox) ? FromAddress : RestaurantInbox;
    }

    public void ValidateForSmtp()
    {
        if (string.IsNullOrWhiteSpace(FromAddress) || !IsValidAddress(FromAddress))
        {
            throw new InvalidOperationException("Email:FromAddress must be a valid email address when Email:Provider is Smtp.");
        }

        if (string.IsNullOrWhiteSpace(Smtp.Host))
        {
            throw new InvalidOperationException("Email:Smtp:Host is required when Email:Provider is Smtp.");
        }

        if (Smtp.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Email:Smtp:Port must be a valid TCP port when Email:Provider is Smtp.");
        }

        if (string.IsNullOrWhiteSpace(Smtp.UserName))
        {
            throw new InvalidOperationException("Email:Smtp:UserName is required when Email:Provider is Smtp.");
        }

        if (string.IsNullOrWhiteSpace(Smtp.Password))
        {
            throw new InvalidOperationException("Email:Smtp:Password is required when Email:Provider is Smtp.");
        }
    }

    public static bool IsValidAddress(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        value = value.Trim();
        if (value.Length > 320 || value.AsSpan().ContainsAny('\r', '\n'))
        {
            return false;
        }

        if (!new EmailAddressAttribute().IsValid(value))
        {
            return false;
        }

        try
        {
            var address = new MailAddress(value);
            return string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class SmtpEmailOptions
{
    public string Host { get; set; } = "smtp.gmail.com";

    public int Port { get; set; } = 587;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public bool UseStartTls { get; set; } = true;
}

