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

        var canViewService = (await _authorizationService.AuthorizeAsync(HttpContext.User, Permissions.Floor.Read)).Succeeded;
        if (canViewService)
        {
            var requests = await _dbContext.ServiceRequests
                .AsNoTracking()
                .Include(r => r.DiningTable)
                .Where(r => r.BranchId == branchId &&
                            (r.Status == ServiceRequestStatus.Open || r.Status == ServiceRequestStatus.Acknowledged))
                .OrderBy(r => r.CreatedAtUtc)
                .Take(6)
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
                .Take(5)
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

        var canViewOrders = (await _authorizationService.AuthorizeAsync(HttpContext.User, Permissions.Orders.Read)).Succeeded;
        if (canViewOrders && !canViewService)
        {
            // lightweight fallback: show count context only via items already collected; nothing extra
        }

        // Sort newest-feeling by recency label is not reliable; keep service-then-kitchen, cap.
        model.Items = items.Take(8).ToList();
        model.Count = model.Items.Count;

        // Also include total open request count for dot meaning when we capped the list.
        if (canViewService)
        {
            var openCount = await _dbContext.ServiceRequests
                .CountAsync(r => r.BranchId == branchId &&
                                 (r.Status == ServiceRequestStatus.Open || r.Status == ServiceRequestStatus.Acknowledged),
                    cancellationToken);
            var readyCount = canViewKitchen
                ? await _dbContext.OrderItems.CountAsync(i => i.Order.BranchId == branchId &&
                                                             i.Status == OrderItemStatus.Ready &&
                                                             i.Order.Status != OrderStatus.Completed &&
                                                             i.Order.Status != OrderStatus.Cancelled, cancellationToken)
                : 0;
            model.Count = openCount + readyCount;
        }
        else if (canViewKitchen)
        {
            model.Count = await _dbContext.OrderItems.CountAsync(i => i.Order.BranchId == branchId &&
                                                                      i.Status == OrderItemStatus.Ready &&
                                                                      i.Order.Status != OrderStatus.Completed &&
                                                                      i.Order.Status != OrderStatus.Cancelled, cancellationToken);
        }

        return View(model);
    }
}
