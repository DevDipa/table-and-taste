using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.ViewComponents;

public sealed class DashboardNotificationsViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;

    public DashboardNotificationsViewComponent(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        IAuthorizationService authorizationService)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _authorizationService = authorizationService;
    }

    public async Task<IViewComponentResult> InvokeAsync(CancellationToken cancellationToken = default)
    {
        var model = new DashboardNotificationsViewModel();
        if (HttpContext.User?.Identity?.IsAuthenticated != true)
        {
            return View(model);
        }

        var workspace = await _workspace.ResolveAsync(HttpContext.User, cancellationToken);
        if (workspace is null)
        {
            return View(model);
        }

        var items = new List<DashboardNotification>();
        var branchId = workspace.Branch.Id;
        var timeZone = workspace.Organization.TimeZone;
        var isOwner = HttpContext.User.IsInRole(Roles.RestaurantOwnerAdmin);

        var canViewReservations = (await _authorizationService.AuthorizeAsync(HttpContext.User, Permissions.Reservations.Read)).Succeeded;
        if (canViewReservations)
        {
            var reservationQuery = _dbContext.Reservations
                .AsNoTracking()
                .Include(r => r.Branch)
                .Where(r => r.OrganizationId == workspace.Organization.Id && r.Status == ReservationStatus.Pending);

            reservationQuery = isOwner ? reservationQuery : reservationQuery.Where(r => r.BranchId == branchId);

            var reservations = await reservationQuery
                .OrderBy(r => r.RequestedAtUtc)
                .Take(5)
                .ToListAsync(cancellationToken);

            foreach (var reservation in reservations)
            {
                var requestedLocal = RestaurantTime.ToLocal(reservation.RequestedAtUtc, timeZone).ToString("MMM d, h:mm tt");
                var branchLabel = isOwner && reservation.BranchId != branchId ? $" ({reservation.Branch.Name})" : string.Empty;
                items.Add(new DashboardNotification
                {
                    Title = "New reservation",
                    Detail = $"{reservation.GuestName}{branchLabel} - {reservation.PartySize} guests - {requestedLocal}",
                    Icon = "calendar-event",
                    Tone = "red",
                    Url = Url.Action("Details", "Reservations", new { area = "Admin", id = reservation.Id }) ?? "#",
                    TimeLabel = RestaurantTime.Relative(reservation.CreatedAtUtc)
                });
            }
        }

        var canViewService = (await _authorizationService.AuthorizeAsync(HttpContext.User, Permissions.Floor.Read)).Succeeded;
        if (canViewService)
        {
            var requests = await _dbContext.ServiceRequests
                .AsNoTracking()
                .Include(r => r.DiningTable)
                .Where(r => r.BranchId == branchId &&
                            (r.Status == ServiceRequestStatus.Open || r.Status == ServiceRequestStatus.Acknowledged))
                .OrderBy(r => r.CreatedAtUtc)
                .Take(5)
                .ToListAsync(cancellationToken);

            foreach (var request in requests)
            {
                var where = string.IsNullOrWhiteSpace(request.DiningTable?.Label)
                    ? "Guest request"
                    : $"Table {request.DiningTable.Label}";
                items.Add(new DashboardNotification
                {
                    Title = OrderWorkflow.ServiceTypeLabel(request.Type),
                    Detail = where,
                    Icon = "bell",
                    Tone = request.Status == ServiceRequestStatus.Open ? "red" : "blue",
                    Url = Url.Action("Index", "ServiceRequests", new { area = "Admin" }) ?? "#",
                    TimeLabel = RestaurantTime.Relative(request.CreatedAtUtc)
                });
            }
        }

        var canViewKitchen = (await _authorizationService.AuthorizeAsync(HttpContext.User, Permissions.Kitchen.Read)).Succeeded;
        if (canViewKitchen)
        {
            var readyItems = await _dbContext.OrderItems
                .AsNoTracking()
                .Include(i => i.Order)
                    .ThenInclude(o => o.DiningTable)
                .Where(i => i.Order.BranchId == branchId &&
                            i.Status == OrderItemStatus.Ready &&
                            i.Order.Status != OrderStatus.Completed &&
                            i.Order.Status != OrderStatus.Cancelled)
                .OrderBy(i => i.CreatedAtUtc)
                .Take(4)
                .ToListAsync(cancellationToken);

            foreach (var item in readyItems)
            {
                var table = item.Order.DiningTable?.Label ?? "Takeaway";
                items.Add(new DashboardNotification
                {
                    Title = "Ready to serve",
                    Detail = $"#{item.Order.OrderNumber}, {table}, {item.Quantity}x {item.Name}",
                    Icon = "chef-hat",
                    Tone = "orange",
                    Url = Url.Action("Details", "Orders", new { area = "Admin", id = item.OrderId }) ?? "#",
                    TimeLabel = RestaurantTime.Relative(item.CreatedAtUtc)
                });
            }
        }

        model.Items = items.Take(8).ToList();

        var reservationCountQuery = _dbContext.Reservations.Where(r => r.OrganizationId == workspace.Organization.Id && r.Status == ReservationStatus.Pending);
        reservationCountQuery = isOwner ? reservationCountQuery : reservationCountQuery.Where(r => r.BranchId == branchId);
        var reservationCount = canViewReservations ? await reservationCountQuery.CountAsync(cancellationToken) : 0;
        var openServiceCount = canViewService
            ? await _dbContext.ServiceRequests.CountAsync(r => r.BranchId == branchId &&
                                                             (r.Status == ServiceRequestStatus.Open || r.Status == ServiceRequestStatus.Acknowledged), cancellationToken)
            : 0;
        var readyCount = canViewKitchen
            ? await _dbContext.OrderItems.CountAsync(i => i.Order.BranchId == branchId &&
                                                         i.Status == OrderItemStatus.Ready &&
                                                         i.Order.Status != OrderStatus.Completed &&
                                                         i.Order.Status != OrderStatus.Cancelled, cancellationToken)
            : 0;
        model.Count = reservationCount + openServiceCount + readyCount;

        return View(model);
    }
}
