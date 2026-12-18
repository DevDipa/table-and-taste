using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using TableAndTaste.Web.Models.Contact;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Controllers;

[AllowAnonymous]
public sealed class ContactController : Controller
{
    private readonly IEmailSender _emailSender;
    private readonly EmailOptions _emailOptions;
    private readonly ILogger<ContactController> _logger;

    public ContactController(
        IEmailSender emailSender,
        IOptions<EmailOptions> emailOptions,
        ILogger<ContactController> logger)
    {
        _emailSender = emailSender;
        _emailOptions = emailOptions.Value;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Reserve()
    {
        return View(new ReservationInquiryInput());
    }

    
[HttpPost]
[ValidateAntiForgeryToken]
[EnableRateLimiting("contact")]
public async Task<IActionResult> Reserve(
    ReservationInquiryInput model,
    CancellationToken cancellationToken)
{
    if (!ModelState.IsValid)
    {
        return View(model);
    }

    if (!string.IsNullOrWhiteSpace(model.Website))
    {
        return View(model);
    }

    if (!EmailOptions.IsValidAddress(model.Email) ||
        ContainsHeaderInjection(model.Email))
    {
        ModelState.AddModelError(
            nameof(model.Email),
            "Enter a valid email address.");

        return View(model);
    }

    if (ContainsHeaderInjection(model.Name) ||
        ContainsHeaderInjection(model.Phone) ||
        ContainsHeaderInjection(model.Message))
    {
        ModelState.AddModelError(
            string.Empty,
            "The message contains invalid characters. Please try again.");

        return View(model);
    }

    var preferredDateTime =
        $"{model.PreferredDate!.Value:dd MMM yyyy} at " +
        model.PreferredTime!.Value.ToString("hh:mm tt");

    var inquiry = new ReservationInquiry(
        model.Name.Trim(),
        model.Email.Trim(),
        model.Phone?.Trim(),
        model.PartySize,
        preferredDateTime,
        model.Message?.Trim());

    try
    {
        await _emailSender.SendAsync(new EmailMessage
        {
            To = _emailOptions.EffectiveRestaurantInbox(),
            Subject = $"Table reservation inquiry from {inquiry.Name}",
            HtmlBody = EmailTemplates.ReservationInquiry(inquiry),
            ReplyTo = inquiry.Email,
            ReplyToName = inquiry.Name
        }, cancellationToken);

        return RedirectToAction(nameof(Sent));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        _logger.LogError(
            ex,
            "Reservation inquiry delivery failed.");

        ModelState.AddModelError(
            string.Empty,
            "We could not send your request right now. Please call us or try again later.");

        return View(model);
    }
}


    [HttpGet]
    public IActionResult Message()
    {
        return View(new ContactInquiryInput());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("contact")]
    public async Task<IActionResult> Message(ContactInquiryInput model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            return View(model);
        }

        if (!EmailOptions.IsValidAddress(model.Email) || ContainsHeaderInjection(model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Enter a valid email address.");
            return View(model);
        }

        if (ContainsHeaderInjection(model.Name) || ContainsHeaderInjection(model.Phone) || ContainsHeaderInjection(model.Message))
        {
            ModelState.AddModelError(string.Empty, "The message contains invalid characters. Please try again.");
            return View(model);
        }

        var inquiry = new ContactInquiry(
            model.Name.Trim(),
            model.Email.Trim(),
            model.Phone?.Trim(),
            model.Message.Trim());

        try
        {
            await _emailSender.SendAsync(new EmailMessage
            {
                To = _emailOptions.EffectiveRestaurantInbox(),
                Subject = $"Website message from {inquiry.Name}",
                HtmlBody = EmailTemplates.ContactMessage(inquiry),
                ReplyTo = inquiry.Email,
                ReplyToName = inquiry.Name
            }, cancellationToken);

            return RedirectToAction(nameof(Sent));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Contact message delivery failed.");
            ModelState.AddModelError(string.Empty, "We could not send your message right now. Please call us or try again later.");
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult Sent()
    {
        return View();
    }

    private static bool ContainsHeaderInjection(string? value)
    {
        return !string.IsNullOrEmpty(value) && value.AsSpan().ContainsAny('\r', '\n');
    }
}
