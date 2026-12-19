using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;

    public DashboardController(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        IAuthorizationService authorizationService)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _authorizationService = authorizationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var organization = workspace.Organization;
        var branch = workspace.Branch;
        var timeZoneId = organization.TimeZone;
        var (startUtc, endUtc) = RestaurantTime.TodayRangeUtc(timeZoneId);
        var localNow = RestaurantTime.LocalNow(timeZoneId);

        var activeOrders = await _dbContext.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(order => order.DiningTable)
            .Include(order => order.Items)
            .Where(order => order.BranchId == branch.Id &&
                            order.Status != OrderStatus.Completed &&
                            order.Status != OrderStatus.Cancelled)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var todayOrders = await _dbContext.Orders
            .AsNoTracking()
            .CountAsync(
                order => order.BranchId == branch.Id &&
                         order.CreatedAtUtc >= startUtc &&
                         order.CreatedAtUtc < endUtc &&
                         order.Status != OrderStatus.Cancelled,
                cancellationToken);

        var todaySales = await _dbContext.Orders
            .AsNoTracking()
            .Where(order => order.BranchId == branch.Id &&
                            order.CreatedAtUtc >= startUtc &&
                            order.CreatedAtUtc < endUtc &&
                            order.Status == OrderStatus.Completed)
            .Select(order => new { order.TotalAmount })
            .ToListAsync(cancellationToken);

        var kitchenItems = await _dbContext.OrderItems
            .AsNoTracking()
            .AsSplitQuery()
            .Include(item => item.Modifiers)
            .Include(item => item.Order)
                .ThenInclude(order => order.DiningTable)
            .Where(item =>
                item.Order.BranchId == branch.Id &&
                item.Order.Status != OrderStatus.Completed &&
                item.Order.Status != OrderStatus.Cancelled &&
                item.Order.SentToKitchenAtUtc != null &&
                (item.Status == OrderItemStatus.Pending ||
                 item.Status == OrderItemStatus.Preparing))
            .OrderBy(item => item.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var tables = await _dbContext.DiningTables
            .AsNoTracking()
            .Where(table => table.BranchId == branch.Id)
            .OrderBy(table => table.Zone)
            .ThenBy(table => table.Label)
            .ToListAsync(cancellationToken);

        var serviceRequests = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Include(request => request.DiningTable)
            .Include(request => request.Order)
            .Include(request => request.ResolvedByUser)
            .Where(request => request.BranchId == branch.Id &&
                              (request.Status == ServiceRequestStatus.Open ||
                               request.Status == ServiceRequestStatus.Acknowledged))
            .OrderBy(request => request.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var auditLogs = await _dbContext.AuditLogs
            .AsNoTracking()
            .Where(log => log.BranchId == branch.Id ||
                          (log.BranchId == null && log.OrganizationId == organization.Id))
            .OrderByDescending(log => log.OccurredAtUtc)
            .Take(8)
            .ToListAsync(cancellationToken);

        var actorIds = auditLogs
            .Where(log => log.ActorUserId != null)
            .Select(log => log.ActorUserId!.Value)
            .Distinct()
            .ToList();

        var actors = await _dbContext.Users
            .AsNoTracking()
            .Where(user => actorIds.Contains(user.Id))
            .Select(user => new { user.Id, user.FullName, user.Email })
            .ToDictionaryAsync(user => user.Id, cancellationToken);

        var activeOrderNumbers = activeOrders
            .Where(order => order.DiningTableId != null)
            .GroupBy(order => order.DiningTableId!.Value)
            .ToDictionary(group => group.Key, group => group.First().OrderNumber);

        var floor = new DashboardFloorViewModel
        {
            Total = tables.Count,
            Seats = tables.Sum(table => table.Seats),
            Available = tables.Count(table => table.Status == DiningTableStatus.Available),
            Occupied = tables.Count(table => table.Status == DiningTableStatus.Occupied),
            Reserved = tables.Count(table => table.Status == DiningTableStatus.Reserved),
            Inactive = tables.Count(table => table.Status == DiningTableStatus.Inactive),
            Tables = tables
                .Select(table => new DashboardTableViewModel(
                    table.Id,
                    table.Label,
                    table.Zone,
                    table.Seats,
                    table.Status,
                    activeOrderNumbers.TryGetValue(table.Id, out var orderNumber) ? orderNumber : null))
                .ToList()
        };

        var pendingCount = kitchenItems.Count(item => item.Status == OrderItemStatus.Pending);
        var preparingCount = kitchenItems.Count(item => item.Status == OrderItemStatus.Preparing);
        var oldestRequest = serviceRequests.FirstOrDefault();
        var todaySalesTotal = todaySales.Sum(s => s.TotalAmount);
        var todayCompletedCount = todaySales.Count;

        var canViewReservations = (await _authorizationService.AuthorizeAsync(User, Permissions.Reservations.Read)).Succeeded;
        var pendingReservations = new List<Reservation>();
        if (canViewReservations)
        {
            pendingReservations = await _dbContext.Reservations
                .AsNoTracking()
                .Where(r => r.BranchId == branch.Id && r.Status == ReservationStatus.Pending)
                .OrderBy(r => r.RequestedAtUtc)
                .Take(6)
                .ToListAsync(cancellationToken);
        }

        var newReservationCount = pendingReservations.Count;
        var activeReservationCount = newReservationCount;

        var model = new DashboardViewModel
        {
            GreetingName = User.FindFirstValue(AppClaimTypes.FullName)
                ?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? "there",
            ServiceDate = localNow.ToString("dddd, dd MMMM yyyy"),
            ServiceNote = newReservationCount > 0
                ? $"{newReservationCount} reservation request(s) need contact for {branch.Name}."
                : activeOrders.Count == 0
                    ? "No open orders right now. Open the first order of the day when a guest arrives."
                    : $"{activeOrders.Count} order(s) open, {kitchenItems.Count} item(s) in the kitchen queue.",
            BranchName = branch.Name,
            LocalTime = localNow.ToString("h:mm tt"),
            CanCreateOrder = (await _authorizationService.AuthorizeAsync(User, Permissions.Orders.Create)).Succeeded,
            CanViewOrders = (await _authorizationService.AuthorizeAsync(User, Permissions.Orders.Read)).Succeeded,
            CanViewKitchen = (await _authorizationService.AuthorizeAsync(User, Permissions.Kitchen.Read)).Succeeded,
            CanViewFloor = (await _authorizationService.AuthorizeAsync(User, Permissions.Floor.Read)).Succeeded,
            CanViewServiceRequests = (await _authorizationService.AuthorizeAsync(User, Permissions.Floor.Read)).Succeeded,
            CanViewReservations = canViewReservations,
            NewReservationCount = newReservationCount,
            ActiveReservationCount = activeReservationCount,
            Stats =
            [
                new DashboardStatViewModel(
                    "New reservations",
                    newReservationCount.ToString(),
                    $"Need contact for {branch.Name}",
                    "calendar-event",
                    newReservationCount > 0 ? "red" : "green"),
                new DashboardStatViewModel(
                    "Orders today",
                    todayOrders.ToString(),
                    $"{activeOrders.Count} open now",
                    "shopping-bag",
                    "blue"),
                new DashboardStatViewModel(
                    "Sales today",
                    $"Rs. {todaySalesTotal:N0}",
                    todayCompletedCount == 1 ? "1 completed order" : $"{todayCompletedCount} completed orders",
                    "cash-banknote",
                    "green"),
                new DashboardStatViewModel(
                    "Kitchen queue",
                    kitchenItems.Count.ToString(),
                    $"{pendingCount} new, {preparingCount} preparing",
                    "chef-hat",
                    "orange"),
                new DashboardStatViewModel(
                    "Service requests",
                    serviceRequests.Count.ToString(),
                    oldestRequest is null
                        ? "All clear"
                        : $"oldest {RestaurantTime.Relative(oldestRequest.CreatedAtUtc)}",
                    "bell",
                    serviceRequests.Count == 0 ? "green" : "red")
            ],
            PendingReservations = pendingReservations.Select(r =>
            {
                var requestedLocal = RestaurantTime.ToLocal(r.RequestedAtUtc, timeZoneId).ToString("MMM d, h:mm tt");
                return new DashboardReservationRowViewModel(
                    r.Id,
                    r.GuestName,
                    r.PartySize,
                    requestedLocal,
                    ReservationWorkflow.StatusLabel(r.Status),
                    ReservationWorkflow.StatusTone(r.Status),
                    RestaurantTime.Relative(r.CreatedAtUtc),
                    r.Status == ReservationStatus.Pending);
            }).ToList(),
            ActiveOrders = activeOrders
                .Take(8)
                .Select(order => new DashboardOrderRowViewModel(
                    order.Id,
                    order.OrderNumber,
                    OrderWorkflow.StatusLabel(order.Status),
                    OrderWorkflow.StatusTone(order.Status),
                    order.DiningTable?.Label ?? "Takeaway",
                    order.Items
                        .Where(item => item.Status != OrderItemStatus.Cancelled)
                        .Sum(item => item.Quantity),
                    order.TotalAmount,
                    RestaurantTime.Relative(order.CreatedAtUtc)))
                .ToList(),
            KitchenQueue = kitchenItems
                .Take(6)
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
                .ToList(),
            Floor = floor,
            ServiceRequests = serviceRequests
                .Take(5)
                .Select(request => new ServiceRequestRowViewModel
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
                    AgeLabel = RestaurantTime.Relative(request.CreatedAtUtc)
                })
                .ToList(),
            Activity = auditLogs
                .Select(log =>
                {
                    var (title, icon, tone) = DescribeAudit(log.Action);
                    var actor = log.ActorUserId is not null &&
                                actors.TryGetValue(log.ActorUserId.Value, out var found)
                        ? found.FullName ?? found.Email ?? "Staff"
                        : "System";
                    return new DashboardActivityViewModel(
                        title,
                        $"{actor}, {RestaurantTime.Relative(log.OccurredAtUtc)}",
                        icon,
                        tone);
                })
                .ToList()
        };

        return View(model);
    }

    private static (string Title, string Icon, string Tone) DescribeAudit(string action)
    {
        if (action.StartsWith("orders.order.created", StringComparison.Ordinal))
        {
            return ("Order opened", "shopping-bag", "blue");
        }

        if (action.StartsWith("orders.order.sent-to-kitchen", StringComparison.Ordinal))
        {
            return ("Order sent to kitchen", "chef-hat", "orange");
        }

        if (action.StartsWith("orders.order.served", StringComparison.Ordinal))
        {
            return ("Order items served", "clipboard-list", "teal");
        }

        if (action.StartsWith("orders.order.completed", StringComparison.Ordinal))
        {
            return ("Order completed", "circle-check", "green");
        }

        if (action.StartsWith("orders.order.cancelled", StringComparison.Ordinal))
        {
            return ("Order cancelled", "ban", "red");
        }

        if (action.StartsWith("orders.item.added", StringComparison.Ordinal))
        {
            return ("Item added to order", "plus", "blue");
        }

        if (action.StartsWith("orders.item.quantity", StringComparison.Ordinal))
        {
            return ("Item quantity changed", "refresh", "secondary");
        }

        if (action.StartsWith("orders.item.removed", StringComparison.Ordinal))
        {
            return ("Item removed from order", "minus", "secondary");
        }

        if (action.StartsWith("kitchen.item.started", StringComparison.Ordinal))
        {
            return ("Kitchen started an item", "flame", "orange");
        }

        if (action.StartsWith("kitchen.item.ready", StringComparison.Ordinal))
        {
            return ("Kitchen marked an item ready", "bell", "yellow");
        }

        if (action.StartsWith("kitchen.item.recalled", StringComparison.Ordinal))
        {
            return ("Kitchen recalled an item", "refresh", "secondary");
        }

        if (action.StartsWith("service.request.acknowledged", StringComparison.Ordinal))
        {
            return ("Service request acknowledged", "bell", "blue");
        }

        if (action.StartsWith("service.request.resolved", StringComparison.Ordinal))
        {
            return ("Service request resolved", "circle-check", "green");
        }

        if (action.StartsWith("service.request.cancelled", StringComparison.Ordinal))
        {
            return ("Service request cancelled", "ban", "secondary");
        }

        if (action.StartsWith("menu.", StringComparison.Ordinal))
        {
            return ("Menu updated", "tools-kitchen-2", "secondary");
        }

        if (action.StartsWith("floor.table.qr", StringComparison.Ordinal))
        {
            return ("Table QR updated", "qrcode", "secondary");
        }

        if (action.StartsWith("floor.table", StringComparison.Ordinal))
        {
            return ("Dining floor updated", "armchair", "secondary");
        }

        return ("Activity", "notes", "secondary");
    }
}

