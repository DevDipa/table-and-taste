using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = Permissions.Floor.Read)]
public class ServiceRequestsController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;

    public ServiceRequestsController(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        IAuthorizationService authorizationService,
        AuditLogService auditLog)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _authorizationService = authorizationService;
        _auditLog = auditLog;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var branchId = workspace.Branch.Id;
        var timeZoneId = workspace.Organization.TimeZone;

        var requests = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Include(request => request.DiningTable)
            .Include(request => request.Order)
            .Include(request => request.ResolvedByUser)
            .Where(request => request.BranchId == branchId)
            .OrderByDescending(request => request.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var open = requests
            .Where(request => request.Status is ServiceRequestStatus.Open or ServiceRequestStatus.Acknowledged)
            .OrderBy(request => request.CreatedAtUtc)
            .Select(request => MapRow(request, timeZoneId))
            .ToList();

        var recent = requests
            .Where(request => request.Status is ServiceRequestStatus.Resolved or ServiceRequestStatus.Cancelled)
            .Take(15)
            .Select(request => MapRow(request, timeZoneId))
            .ToList();

        var canManage =
            (await _authorizationService.AuthorizeAsync(User, Permissions.Floor.Manage)).Succeeded ||
            (await _authorizationService.AuthorizeAsync(User, Permissions.Orders.Update)).Succeeded;

        return View(new ServiceRequestIndexViewModel
        {
            OpenRequests = open,
            RecentRequests = recent,
            CanManage = canManage,
            BranchName = workspace.Branch.Name
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
    {
        return await UpdateStatusAsync(
            id,
            request =>
            {
                if (request.Status != ServiceRequestStatus.Open)
                {
                    return false;
                }

                request.Status = ServiceRequestStatus.Acknowledged;
                request.AcknowledgedAtUtc = DateTime.UtcNow;
                return true;
            },
            "service.request.acknowledged",
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(Guid id, CancellationToken cancellationToken)
    {
        return await UpdateStatusAsync(
            id,
            request =>
            {
                if (request.Status is ServiceRequestStatus.Resolved or ServiceRequestStatus.Cancelled)
                {
                    return false;
                }

                request.Status = ServiceRequestStatus.Resolved;
                request.ResolvedAtUtc = DateTime.UtcNow;
                request.ResolvedByUserId = CurrentUserId();
                return true;
            },
            "service.request.resolved",
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        return await UpdateStatusAsync(
            id,
            request =>
            {
                if (request.Status is ServiceRequestStatus.Resolved or ServiceRequestStatus.Cancelled)
                {
                    return false;
                }

                request.Status = ServiceRequestStatus.Cancelled;
                request.ResolvedAtUtc = DateTime.UtcNow;
                request.ResolvedByUserId = CurrentUserId();
                return true;
            },
            "service.request.cancelled",
            cancellationToken);
    }

    private async Task<IActionResult> UpdateStatusAsync(
        Guid id,
        Func<ServiceRequest, bool> update,
        string auditAction,
        CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var canManage =
            (await _authorizationService.AuthorizeAsync(User, Permissions.Floor.Manage)).Succeeded ||
            (await _authorizationService.AuthorizeAsync(User, Permissions.Orders.Update)).Succeeded;

        if (!canManage)
        {
            return Forbid();
        }

        var request = await _dbContext.ServiceRequests.FirstOrDefaultAsync(
            candidate => candidate.Id == id && candidate.BranchId == workspace.Branch.Id,
            cancellationToken);

        if (request is null)
        {
            return NotFound();
        }

        if (!update(request))
        {
            TempData["ServiceError"] = "That request has already been closed.";
            return RedirectToAction(nameof(Index));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            auditAction,
            nameof(ServiceRequest),
            request.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new
            {
                type = request.Type.ToString(),
                status = request.Status.ToString()
            }),
            cancellationToken: cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    private static ServiceRequestRowViewModel MapRow(ServiceRequest request, string? timeZoneId)
    {
        return new ServiceRequestRowViewModel
        {
            Id = request.Id,
            Type = request.Type,
            TypeLabel = OrderWorkflow.ServiceTypeLabel(request.Type),
            Status = request.Status,
            StatusLabel = OrderWorkflow.ServiceStatusLabel(request.Status),
            StatusTone = OrderWorkflow.ServiceStatusTone(request.Status),
            TableLabel = request.DiningTable?.Label,
            OrderNumber = request.Order?.OrderNumber,
            Notes = request.Notes,
            CreatedAtUtc = request.CreatedAtUtc,
            CreatedLocal = RestaurantTime.ToLocal(request.CreatedAtUtc, timeZoneId).ToString("h:mm tt"),
            AgeLabel = RestaurantTime.Relative(request.CreatedAtUtc),
            ResolvedBy = request.ResolvedByUser?.FullName ?? request.ResolvedByUser?.Email,
            ResolvedLocal = request.ResolvedAtUtc is null
                ? null
                : RestaurantTime.ToLocal(request.ResolvedAtUtc.Value, timeZoneId).ToString("h:mm tt")
        };
    }

    private Guid CurrentUserId()
    {
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;
    }
}

