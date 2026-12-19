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
[Authorize(Policy = Permissions.Kitchen.Read)]
public class KitchenController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;

    public KitchenController(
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

        var items = await _dbContext.OrderItems
            .AsNoTracking()
            .AsSplitQuery()
            .Include(item => item.Modifiers)
            .Include(item => item.Order)
                .ThenInclude(order => order.DiningTable)
            .Where(item =>
                item.Order.BranchId == branchId &&
                item.Order.Status != OrderStatus.Completed &&
                item.Order.Status != OrderStatus.Cancelled &&
                (item.Status == OrderItemStatus.Pending ||
                 item.Status == OrderItemStatus.Preparing ||
                 item.Status == OrderItemStatus.Ready) &&
                (item.Status != OrderItemStatus.Pending || item.Order.SentToKitchenAtUtc != null))
            .OrderBy(item => item.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var canUpdate = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Kitchen.Update)).Succeeded;

        var rows = items
            .Select(item => new KitchenItemViewModel
            {
                Id = item.Id,
                OrderId = item.OrderId,
                OrderNumber = item.Order.OrderNumber,
                TableLabel = item.Order.DiningTable?.Label ?? "Takeaway",
                ItemName = item.Name,
                Quantity = item.Quantity,
                Notes = item.Notes,
                Modifiers = item.Modifiers
                    .Select(modifier => $"{modifier.GroupName}: {modifier.OptionName}")
                    .ToList(),
                Status = item.Status,
                CreatedAtUtc = item.CreatedAtUtc,
                AgeLabel = RestaurantTime.Relative(item.CreatedAtUtc)
            })
            .ToList();

        return View(new KitchenBoardViewModel
        {
            NewItems = rows.Where(item => item.Status == OrderItemStatus.Pending).ToList(),
            PreparingItems = rows.Where(item => item.Status == OrderItemStatus.Preparing).ToList(),
            ReadyItems = rows.Where(item => item.Status == OrderItemStatus.Ready).ToList(),
            CanUpdate = canUpdate,
            BranchName = workspace.Branch.Name,
            GeneratedLocal = RestaurantTime.LocalNow(timeZoneId).ToString("h:mm tt")
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Kitchen.Update)]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken)
    {
        return await MoveItemAsync(
            id,
            allowed: static status => status == OrderItemStatus.Pending,
            target: OrderItemStatus.Preparing,
            auditAction: "kitchen.item.started",
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Kitchen.Update)]
    public async Task<IActionResult> Ready(Guid id, CancellationToken cancellationToken)
    {
        return await MoveItemAsync(
            id,
            allowed: static status => status == OrderItemStatus.Preparing,
            target: OrderItemStatus.Ready,
            auditAction: "kitchen.item.ready",
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Kitchen.Update)]
    public async Task<IActionResult> Recall(Guid id, CancellationToken cancellationToken)
    {
        return await MoveItemAsync(
            id,
            allowed: static status => status == OrderItemStatus.Ready,
            target: OrderItemStatus.Preparing,
            auditAction: "kitchen.item.recalled",
            cancellationToken);
    }

    private async Task<IActionResult> MoveItemAsync(
        Guid id,
        Func<OrderItemStatus, bool> allowed,
        OrderItemStatus target,
        string auditAction,
        CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var item = await _dbContext.OrderItems
            .Include(candidate => candidate.Order)
                .ThenInclude(order => order.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id &&
                             candidate.Order.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (item is null)
        {
            return NotFound();
        }

        if (item.Order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            TempData["KitchenError"] = "That order is closed.";
            return RedirectToAction(nameof(Index));
        }

        if (!allowed(item.Status))
        {
            TempData["KitchenError"] = "That item has already moved on.";
            return RedirectToAction(nameof(Index));
        }

        item.Status = target;
        item.UpdatedAtUtc = DateTime.UtcNow;
        OrderWorkflow.RefreshStatus(item.Order);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            auditAction,
            nameof(OrderItem),
            item.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new
            {
                item.Order.OrderNumber,
                item.Name,
                status = item.Status.ToString()
            }),
            cancellationToken: cancellationToken);

        return RedirectToAction(nameof(Index));
    }
}

