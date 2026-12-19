using System.Net;

namespace TableAndTaste.Web.Services;

public static class EmailTemplates
{
    public static string PasswordReset(string resetLink)
    {
        var encodedLink = WebUtility.HtmlEncode(resetLink);
        return $"""
            <p>Hello,</p>
            <p>A password reset was requested for your Table &amp; Taste staff account.</p>
            <p><a href="{encodedLink}">Reset your password</a></p>
            <p>If you did not request this, you can ignore this email.</p>
            <p>Table &amp; Taste</p>
            """;
    }

    public static string StaffInvitation(
        string inviterName,
        string email,
        string roleName,
        IReadOnlyList<string> branchNames,
        string acceptLink,
        DateTime expiresAtUtc)
    {
        var encodedLink = WebUtility.HtmlEncode(acceptLink);
        var encodedInviter = WebUtility.HtmlEncode(inviterName);
        var encodedRole = WebUtility.HtmlEncode(roleName);
        var branchText = branchNames.Count > 0
            ? WebUtility.HtmlEncode(string.Join(", ", branchNames))
            : "all branches";

        return $"""
            <p>Hello,</p>
            <p>{encodedInviter} has invited you to join Table &amp; Taste as <strong>{encodedRole}</strong> for {branchText}.</p>
            <p><a href="{encodedLink}">Accept your invitation</a></p>
            <p>This invitation is for {WebUtility.HtmlEncode(email)} and expires on {expiresAtUtc:MMMM d, yyyy} (UTC).</p>
            <p>If you were not expecting this invitation, you can ignore this email.</p>
            <p>Table &amp; Taste</p>
            """;
    }

    public static string ReservationInquiry(ReservationInquiry inquiry)
    {
        return $"""
            <p>A new table reservation request was submitted from the website.</p>
            <dl>
              <dt>Branch</dt><dd>{Enc(inquiry.BranchName)}</dd>
              <dt>Name</dt><dd>{Enc(inquiry.Name)}</dd>
              <dt>Email</dt><dd>{Enc(inquiry.Email)}</dd>
              <dt>Phone</dt><dd>{Enc(inquiry.Phone)}</dd>
              <dt>Party size</dt><dd>{inquiry.PartySize?.ToString() ?? "-"}</dd>
              <dt>Preferred date/time</dt><dd>{Enc(inquiry.PreferredTime)}</dd>
              <dt>Occasion</dt><dd>{Enc(inquiry.Occasion)}</dd>
              <dt>Notes</dt><dd>{Enc(inquiry.Message).Replace("\n", "<br />", StringComparison.Ordinal)}</dd>
            </dl>
            <p>Review this request in the admin reservations queue and confirm or follow up with the guest.</p>
            """;
    }

    public static string ContactMessage(ContactInquiry inquiry)
    {
        return $"""
            <p>A new contact message was submitted from the website.</p>
            <dl>
              <dt>Name</dt><dd>{Enc(inquiry.Name)}</dd>
              <dt>Email</dt><dd>{Enc(inquiry.Email)}</dd>
              <dt>Phone</dt><dd>{Enc(inquiry.Phone)}</dd>
              <dt>Message</dt><dd>{Enc(inquiry.Message).Replace("\n", "<br />", StringComparison.Ordinal)}</dd>
            </dl>
            <p>Reply directly to this email to respond to the customer.</p>
            """;
    }

    private static string Enc(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}

public sealed record ReservationInquiry(
    string Name,
    string Email,
    string? Phone,
    int? PartySize,
    string? PreferredTime,
    string? Message,
    string? BranchName = null,
    int HoldDurationMinutes = 90,
    bool HoldRequested = false,
    string? Occasion = null);

public sealed record ContactInquiry(
    string Name,
    string Email,
    string? Phone,
    string Message);

