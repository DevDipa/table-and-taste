
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc.Rendering;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Contact;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Controllers;

[AllowAnonymous]
public sealed class ContactController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IEmailSender _emailSender;
    private readonly EmailOptions _emailOptions;
    private readonly ILogger<ContactController> _logger;
    private readonly AuditLogService _auditLog;

    public ContactController(
        ApplicationDbContext dbContext,
        IEmailSender emailSender,
        IOptions<EmailOptions> emailOptions,
        ILogger<ContactController> logger,
        AuditLogService auditLog)
    {
        _dbContext = dbContext;
        _emailSender = emailSender;
        _emailOptions = emailOptions.Value;
        _logger = logger;
        _auditLog = auditLog;
    }

    [HttpGet]
    public async Task<IActionResult> Reserve(CancellationToken cancellationToken)
    {
        var model = new ReservationInquiryInput();

        await PopulateBranchesAsync(model, cancellationToken);

        return View(model);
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
            await PopulateBranchesAsync(model, cancellationToken);
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            return View(model);
        }

        try
        {
            model.Name = model.Name.Trim();
            model.Email = model.Email.Trim();
            model.Phone = string.IsNullOrWhiteSpace(model.Phone)
                ? null
                : model.Phone.Trim();

            model.Occasion = string.IsNullOrWhiteSpace(model.Occasion)
                ? null
                : model.Occasion.Trim();

            model.Message = string.IsNullOrWhiteSpace(model.Message)
                ? null
                : model.Message.Trim();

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
                ContainsHeaderInjection(model.Occasion) ||
                ContainsHeaderInjection(model.Message))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "The message contains invalid characters. Please try again.");

                return View(model);
            }

            var branch = await _dbContext.Branches
                .AsNoTracking()
                .Include(candidate => candidate.Organization)
                .FirstOrDefaultAsync(candidate =>
                    candidate.Id == model.BranchId &&
                    candidate.Status == "Active" &&
                    candidate.Organization.Status == "Active",
                    cancellationToken);

            if (branch is null)
            {
                ModelState.AddModelError(
                    nameof(model.BranchId),
                    "Please select a branch.");

                return View(model);
            }

            if (model.PreferredDate is null)
            {
                ModelState.AddModelError(
                    nameof(model.PreferredDate),
                    "Please choose a preferred date.");

                return View(model);
            }

            if (model.PreferredTime is null)
            {
                ModelState.AddModelError(
                    nameof(model.PreferredTime),
                    "Please choose a preferred time.");

                return View(model);
            }

            var requestedLocal = DateTime.SpecifyKind(
                model.PreferredDate.Value.ToDateTime(model.PreferredTime.Value),
                DateTimeKind.Unspecified);

            var requestedUtc = TimeZoneInfo.ConvertTimeToUtc(
                requestedLocal,
                RestaurantTime.ResolveTimeZone(branch.TimeZone));

            if (requestedUtc < DateTime.UtcNow.AddMinutes(-5))
            {
                ModelState.AddModelError(
                    nameof(model.PreferredTime),
                    "Please choose a time in the future.");

                return View(model);
            }

            var reservation = new Reservation
            {
                OrganizationId = branch.OrganizationId,
                BranchId = branch.Id,
                Source = ReservationSource.Website,
                Status = ReservationStatus.Pending,
                GuestName = model.Name,
                GuestEmail = model.Email,
                GuestPhone = model.Phone,
                PartySize = model.PartySize ?? 1,
                RequestedAtUtc = requestedUtc,
                HoldDurationMinutes = 90,
                Occasion = model.Occasion,
                Notes = model.Message,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };

            _dbContext.Reservations.Add(reservation);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                HttpContext,
                "reservation.inquiry.created",
                nameof(Reservation),
                reservation.Id.ToString(),
                organizationId: reservation.OrganizationId,
                branchId: reservation.BranchId,
                detailsJson: AuditDetails.Serialize(new
                {
                    source = reservation.Source.ToString(),
                    status = reservation.Status.ToString(),
                    partySize = reservation.PartySize,
                    requestedAtUtc = reservation.RequestedAtUtc
                }),
                cancellationToken: cancellationToken);

            var requestedLocalLabel = RestaurantTime
                .ToLocal(reservation.RequestedAtUtc, branch.TimeZone)
                .ToString("MMMM d, yyyy h:mm tt");

            var inquiry = new ReservationInquiry(
                reservation.GuestName,
                reservation.GuestEmail,
                reservation.GuestPhone,
                reservation.PartySize,
                requestedLocalLabel,
                reservation.Notes,
                branch.Name,
                reservation.HoldDurationMinutes,
                false,
                reservation.Occasion);

            try
            {
                await _emailSender.SendAsync(new EmailMessage
                {
                    To = _emailOptions.EffectiveRestaurantInbox(),
                    Subject = $"New reservation request: {inquiry.Name} ({reservation.PartySize}) - {branch.Name}",
                    HtmlBody = EmailTemplates.ReservationInquiry(inquiry),
                    ReplyTo = inquiry.Email,
                    ReplyToName = inquiry.Name
                }, cancellationToken);

                await _emailSender.SendAsync(new EmailMessage
                {
                    To = reservation.GuestEmail,
                    Subject = "We received your reservation request - Table & Taste",
                    HtmlBody = ReservationEmailTemplates.Received(
                        reservation,
                        branch.Name,
                        requestedLocalLabel)
                }, cancellationToken);

                reservation.LastEmailSentAtUtc = DateTime.UtcNow;
                reservation.LastEmailType = "inquiry.received";
                reservation.UpdatedAtUtc = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(
                    ex,
                    "Reservation inquiry delivery failed for reservation {ReservationId}.",
                    reservation.Id);

                await _auditLog.LogAsync(
                    HttpContext,
                    "reservation.inquiry.email_failed",
                    nameof(Reservation),
                    reservation.Id.ToString(),
                    organizationId: reservation.OrganizationId,
                    branchId: reservation.BranchId,
                    outcome: "Failure",
                    detailsJson: AuditDetails.Serialize(new { error = ex.Message }),
                    cancellationToken: cancellationToken);

                TempData["ContactNotice"] =
                    "Your request was saved, but we could not send the confirmation email right now. Our team can still review it from the dashboard.";

                return RedirectToAction(nameof(Sent));
            }

            TempData["ContactNotice"] =
                "Your reservation request was sent. We will confirm by email or phone.";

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
    public async Task<IActionResult> Message(
        ContactInquiryInput model,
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

            TempData["ContactNotice"] =
                "Your message was sent. We will get back to you soon.";

            return RedirectToAction(nameof(Sent));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Contact message delivery failed.");

            ModelState.AddModelError(
                string.Empty,
                "We could not send your message right now. Please call us or try again later.");

            return View(model);
        }
    }

    [HttpGet]
    public IActionResult Sent()
    {
        return View();
    }

    private async Task PopulateBranchesAsync(
        ReservationInquiryInput model,
        CancellationToken cancellationToken)
    {
        var branches = await _dbContext.Branches
            .AsNoTracking()
            .Where(branch =>
                branch.Status == "Active" &&
                branch.Organization.Status == "Active")
            .OrderBy(branch => branch.Organization.Name)
            .ThenBy(branch => branch.CreatedAtUtc)
            .Select(branch => new
            {
                branch.Id,
                branch.Name,
                Organization = branch.Organization.BrandName ?? branch.Organization.Name
            })
            .ToListAsync(cancellationToken);

        model.BranchOptions = branches
            .Select(branch => new SelectListItem
            {
                Value = branch.Id.ToString(),
                Text = branches.Count > 1 &&
                       !string.Equals(
                           branch.Name,
                           branch.Organization,
                           StringComparison.OrdinalIgnoreCase)
                    ? $"{branch.Organization} - {branch.Name}"
                    : branch.Name
            })
            .ToList();

        if (model.BranchId is null && model.BranchOptions.Count == 1)
        {
            model.BranchId = Guid.Parse(model.BranchOptions[0].Value);
        }
    }

    private static bool ContainsHeaderInjection(string? value)
    {
        return !string.IsNullOrEmpty(value) &&
               value.AsSpan().ContainsAny('\r', '\n');
    }
}
