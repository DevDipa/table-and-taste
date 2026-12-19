using System.Net;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public static class ReservationEmailTemplates
{
    public static string Received(Reservation reservation, string branchName, string requestedLocalLabel)
    {
        return $"""
            <p>Hello {Enc(reservation.GuestName)},</p>
            <p>Thank you for contacting Table &amp; Taste. We received your reservation request. Our team will review availability and confirm by email or phone.</p>
            <dl>
              <dt>Branch</dt><dd>{Enc(branchName)}</dd>
              <dt>Party size</dt><dd>{reservation.PartySize}</dd>
              <dt>Requested time</dt><dd>{Enc(requestedLocalLabel)}</dd>
              <dt>Status</dt><dd>Pending confirmation</dd>
            </dl>
            <p>This request is not confirmed until you receive a confirmation from us. If you need to make changes, just reply to this email.</p>
            <p>Table &amp; Taste</p>
            """;
    }

    public static string Confirmed(Reservation reservation, string branchName, string? message)
    {
        return $"""
            <p>Hello {Enc(reservation.GuestName)},</p>
            <p>Your reservation with Table &amp; Taste is confirmed.</p>
            <dl>
              <dt>Branch</dt><dd>{Enc(branchName)}</dd>
              <dt>Party size</dt><dd>{reservation.PartySize}</dd>
              <dt>Reserved time</dt><dd>{reservation.RequestedAtUtc:MMMM d, yyyy h:mm tt} (UTC)</dd>
              <dt>Table</dt><dd>{Enc(reservation.DiningTable?.Label ?? "Assigned on arrival")}</dd>
              <dt>Table hold</dt><dd>{reservation.HoldDurationMinutes} minutes</dd>
            </dl>
            {(string.IsNullOrWhiteSpace(message) ? "" : $"<p>{Enc(message).Replace("\n", "<br />", StringComparison.Ordinal)}</p>")}
            <p>We look forward to hosting you.</p>
            <p>Table &amp; Taste</p>
            """;
    }

    public static string Declined(Reservation reservation, string branchName, string? message)
    {
        return $"""
            <p>Hello {Enc(reservation.GuestName)},</p>
            <p>Thank you for your reservation request at Table &amp; Taste ({Enc(branchName)}).</p>
            <p>We are unable to confirm this request for the requested time.</p>
            {(string.IsNullOrWhiteSpace(message) ? "" : $"<p>{Enc(message).Replace("\n", "<br />", StringComparison.Ordinal)}</p>")}
            <p>Please reply to this email if you would like us to suggest another time.</p>
            <p>Table &amp; Taste</p>
            """;
    }

    public static string Reply(Reservation reservation, string branchName, string subject, string message)
    {
        return $"""
            <p>Hello {Enc(reservation.GuestName)},</p>
            <p>{Enc(subject)}</p>
            <p>{Enc(message).Replace("\n", "<br />", StringComparison.Ordinal)}</p>
            <p><small>Branch: {Enc(branchName)} | Requested: {reservation.RequestedAtUtc:MMMM d, yyyy h:mm tt} (UTC) | Party: {reservation.PartySize}</small></p>
            <p>Table &amp; Taste</p>
            """;
    }

    private static string Enc(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}

