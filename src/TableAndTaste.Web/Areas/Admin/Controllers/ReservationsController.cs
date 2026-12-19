using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = Permissions.Reservations.Read)]
public class ReservationsController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;
    private readonly IEmailSender _emailSender;

    public ReservationsController(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        IAuthorizationService authorizationService,
        AuditLogService auditLog,
        IEmailSender emailSender)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _authorizationService = authorizationService;
        _auditLog = auditLog;
        _emailSender = emailSender;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? status, string? q, DateTime? from, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var branchId = workspace.Branch.Id;
        var tz = workspace.Organization.TimeZone;
        var query = _dbContext.Reservations
            .AsNoTracking()
            .Where(r => r.BranchId == branchId);

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ReservationStatus>(status, true, out var statusFilter))
        {
            query = query.Where(r => r.Status == statusFilter);
        }

        if (from.HasValue)
        {
            var fromUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(from.Value.Date, DateTimeKind.Unspecified), RestaurantTime.ResolveTimeZone(tz));
            query = query.Where(r => r.RequestedAtUtc >= fromUtc);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(r =>
                r.GuestName.Contains(term) ||
                r.GuestEmail.Contains(term) ||
                (r.GuestPhone != null && r.GuestPhone.Contains(term)));
        }

        var reservations = await query
            .OrderBy(r => r.Status == ReservationStatus.Pending ? 0 : 1)
            .ThenBy(r => r.RequestedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken);

        var localNow = RestaurantTime.LocalNow(tz);
        var today = localNow.Date;
        var canManage = (await _authorizationService.AuthorizeAsync(User, Permissions.Reservations.Manage)).Succeeded;

        var model = new ReservationIndexViewModel
        {
            BranchName = workspace.Branch.Name,
            CanManage = canManage,
            StatusFilter = status,
            Search = q,
            FromDate = from,
            NewCount = reservations.Count(r => r.Status == ReservationStatus.Pending),
            ActiveCount = reservations.Count(r => r.Status == ReservationStatus.Pending),
            TodayCount = reservations.Count(r => RestaurantTime.ToLocal(r.RequestedAtUtc, tz).Date == today && r.Status == ReservationStatus.Pending),
            Reservations = reservations.Select(r => MapRow(r, tz)).ToList(),
            StatusOptions = BuildStatusOptions(status)
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var isOwner = User.IsInRole(Roles.RestaurantOwnerAdmin);
        var reservation = await _dbContext.Reservations
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id && (isOwner ? r.OrganizationId == workspace.Organization.Id : r.BranchId == workspace.Branch.Id), cancellationToken);

        if (reservation is null)
        {
            return NotFound();
        }

        var canManage = (await _authorizationService.AuthorizeAsync(User, Permissions.Reservations.Manage)).Succeeded;

        return View(new ReservationDetailsViewModel
        {
            Reservation = MapRow(reservation, workspace.Organization.TimeZone),
            Occasion = reservation.Occasion,
            Notes = reservation.Notes,
            LastEmailType = reservation.LastEmailType,
            LastEmailSentLocal = reservation.LastEmailSentAtUtc is null ? null : RestaurantTime.ToLocal(reservation.LastEmailSentAtUtc.Value, workspace.Organization.TimeZone).ToString("MMMM d, yyyy h:mm tt"),
            CanManage = canManage,
            Manage = new ReservationManageInput { Id = reservation.Id }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Reservations.Manage)]
    public async Task<IActionResult> MarkContacted(Guid id, CancellationToken cancellationToken)
    {
        var (workspace, reservation) = await LoadEditableAsync(id, cancellationToken);
        if (workspace is null || reservation is null) return Forbid();

        if (!ReservationWorkflow.CanContact(reservation.Status))
        {
            TempData["ReservationError"] = "This reservation is already marked as contacted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        reservation.Status = ReservationStatus.Contacted;
        reservation.RespondedAtUtc = DateTime.UtcNow;
        reservation.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _auditLog.LogAsync(HttpContext, "reservation.contacted", nameof(Reservation), reservation.Id.ToString(), organizationId: workspace.Organization.Id, branchId: reservation.BranchId, detailsJson: AuditDetails.Serialize(new { status = reservation.Status.ToString() }), cancellationToken: cancellationToken);

        TempData["ReservationNotice"] = "Reservation marked as contacted.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Reservations.Manage)]
    public async Task<IActionResult> SendReply(ReservationManageInput input, CancellationToken cancellationToken)
    {
        var (workspace, reservation) = await LoadEditableAsync(input.Id, cancellationToken);
        if (workspace is null || reservation is null) return Forbid();
        if (string.IsNullOrWhiteSpace(input.ReplyMessage))
        {
            TempData["ReservationError"] = "Write a reply message before sending.";
            return RedirectToAction(nameof(Details), new { id = input.Id });
        }

        try
        {
            await _emailSender.SendAsync(new EmailMessage
            {
                To = reservation.GuestEmail,
                Subject = "Update on your reservation - Table & Taste",
                HtmlBody = ReservationEmailTemplates.Reply(reservation, workspace.Branch.Name, "An update about your reservation request:", input.ReplyMessage.Trim())
            }, cancellationToken);
            reservation.LastEmailSentAtUtc = DateTime.UtcNow;
            reservation.LastEmailType = "reply";
            reservation.RespondedAtUtc = DateTime.UtcNow;
            reservation.UpdatedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            await _auditLog.LogAsync(HttpContext, "reservation.reply_sent", nameof(Reservation), reservation.Id.ToString(), organizationId: workspace.Organization.Id, branchId: workspace.Branch.Id, cancellationToken: cancellationToken);
            TempData["ReservationNotice"] = "Reply email sent.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            TempData["ReservationError"] = "The reply could not be sent. Check email settings and try again.";
            await _auditLog.LogAsync(HttpContext, "reservation.reply_failed", nameof(Reservation), reservation.Id.ToString(), organizationId: workspace.Organization.Id, branchId: workspace.Branch.Id, outcome: "Failure", detailsJson: AuditDetails.Serialize(new { error = ex.Message }), cancellationToken: cancellationToken);
        }

        return RedirectToAction(nameof(Details), new { id = input.Id });
    }

    private async Task<(StaffWorkspace.Workspace? Workspace, Reservation? Reservation)> LoadEditableAsync(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null) return (null, null);
        var isOwner = User.IsInRole(Roles.RestaurantOwnerAdmin);
        var reservation = await _dbContext.Reservations
            .FirstOrDefaultAsync(r => r.Id == id && (isOwner ? r.OrganizationId == workspace.Organization.Id : r.BranchId == workspace.Branch.Id), cancellationToken);
        return (workspace, reservation);
    }

    private static ReservationRowViewModel MapRow(Reservation reservation, string? timeZoneId)
    {
        var requestedLocal = RestaurantTime.ToLocal(reservation.RequestedAtUtc, timeZoneId);
        return new ReservationRowViewModel
        {
            Id = reservation.Id,
            Status = reservation.Status,
            StatusLabel = ReservationWorkflow.StatusLabel(reservation.Status),
            StatusTone = ReservationWorkflow.StatusTone(reservation.Status),
            GuestName = reservation.GuestName,
            GuestEmail = reservation.GuestEmail,
            GuestPhone = reservation.GuestPhone,
            PartySize = reservation.PartySize,
            RequestedAtUtc = reservation.RequestedAtUtc,
            RequestedLocal = requestedLocal.ToString("ddd, MMM d - h:mm tt"),
            CreatedLocal = RestaurantTime.ToLocal(reservation.CreatedAtUtc, timeZoneId).ToString("MMM d, h:mm tt"),
            AgeLabel = RestaurantTime.Relative(reservation.CreatedAtUtc),
            SourceLabel = reservation.Source.ToString(),
            NeedsAttention = ReservationWorkflow.NeedsAttention(reservation.Status)
        };
    }

    private static IReadOnlyList<SelectListItem> BuildStatusOptions(string? selected)
    {
        var items = new List<SelectListItem>
        {
            new("All statuses", string.Empty),
            new(ReservationWorkflow.StatusLabel(ReservationStatus.Pending), ReservationStatus.Pending.ToString()),
            new(ReservationWorkflow.StatusLabel(ReservationStatus.Contacted), ReservationStatus.Contacted.ToString())
        };
        foreach (var item in items) item.Selected = string.Equals(item.Value, selected ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        return items;
    }
}
