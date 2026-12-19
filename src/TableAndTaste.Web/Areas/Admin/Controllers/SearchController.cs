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
[Authorize]
public class SearchController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;

    public SearchController(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        IAuthorizationService authorizationService)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _authorizationService = authorizationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? q, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var query = (q ?? string.Empty).Trim();
        var model = new SearchViewModel
        {
            Query = query,
            BranchName = workspace.Branch.Name
        };

        if (string.IsNullOrWhiteSpace(query))
        {
            return View(model);
        }

        var groups = new List<SearchResultGroup>();
        var branchId = workspace.Branch.Id;
        var orgId = workspace.Organization.Id;
        var timeZone = workspace.Organization.TimeZone;
        var pattern = $"%{query}%";
        var hasNumber = int.TryParse(query.TrimStart('#'), out var orderNumber);

        var canViewOrders = (await _authorizationService.AuthorizeAsync(User, Permissions.Orders.Read)).Succeeded;
        if (canViewOrders)
        {
            var orders = await _dbContext.Orders
                .AsNoTracking()
                .Include(o => o.DiningTable)
                .Where(o => o.BranchId == branchId &&
                            ((hasNumber && o.OrderNumber == orderNumber) ||
                             (o.GuestName != null && EF.Functions.ILike(o.GuestName, pattern)) ||
                             (o.GuestPhone != null && EF.Functions.ILike(o.GuestPhone, pattern)) ||
                             (o.DiningTable != null && EF.Functions.ILike(o.DiningTable.Label, pattern))))
                .OrderByDescending(o => o.CreatedAtUtc)
                .Take(10)
                .ToListAsync(cancellationToken);

            if (orders.Count > 0)
            {
                groups.Add(new SearchResultGroup
                {
                    Title = "Orders",
                    Items = orders.Select(o => new SearchResultItem
                    {
                        Title = $"Order #{o.OrderNumber}",
                        Description = string.Join(", ", new[]
                        {
                            o.DiningTable?.Label ?? (o.Type == OrderType.DineIn ? "Dine-in" : "Takeaway"),
                            string.IsNullOrWhiteSpace(o.GuestName) ? null : o.GuestName,
                            !string.IsNullOrWhiteSpace(o.GuestPhone) ? o.GuestPhone : null
                        }.Where(s => !string.IsNullOrWhiteSpace(s))),
                        Badge = OrderWorkflow.StatusLabel(o.Status),
                        BadgeTone = OrderWorkflow.StatusTone(o.Status),
                        Url = Url.Action("Details", "Orders", new { area = "Admin", id = o.Id }) ?? "#",
                        Icon = "shopping-bag",
                        Meta = RestaurantTime.Relative(o.CreatedAtUtc)
                    }).ToList()
                });
            }
        }

        var canViewFloor = (await _authorizationService.AuthorizeAsync(User, Permissions.Floor.Read)).Succeeded;
        if (canViewFloor)
        {
            var tables = await _dbContext.DiningTables
                .AsNoTracking()
                .Where(t => t.BranchId == branchId &&
                            (EF.Functions.ILike(t.Label, pattern) || EF.Functions.ILike(t.Zone, pattern)))
                .OrderBy(t => t.Zone).ThenBy(t => t.Label)
                .Take(8)
                .ToListAsync(cancellationToken);

            if (tables.Count > 0)
            {
                groups.Add(new SearchResultGroup
                {
                    Title = "Tables",
                    Items = tables.Select(t => new SearchResultItem
                    {
                        Title = t.Label,
                        Description = $"{t.Zone}, {t.Seats} seats",
                        Badge = t.Status.ToString(),
                        BadgeTone = t.Status switch
                        {
                            DiningTableStatus.Available => "bg-success-lt",
                            DiningTableStatus.Occupied => "bg-orange-lt",
                            DiningTableStatus.Reserved => "bg-blue-lt",
                            _ => "bg-secondary-lt"
                        },
                        Url = Url.Action("Index", "Tables", new { area = "Admin" }) ?? "#",
                        Icon = "armchair",
                        Meta = ""
                    }).ToList()
                });
            }
        }

        var canViewMenu = (await _authorizationService.AuthorizeAsync(User, Permissions.Menu.Read)).Succeeded;
        if (canViewMenu)
        {
            var menuItems = await _dbContext.MenuItems
                .AsNoTracking()
                .Include(m => m.Category)
                .Where(m => m.OrganizationId == orgId &&
                            (EF.Functions.ILike(m.Name, pattern) ||
                             (m.Description != null && EF.Functions.ILike(m.Description, pattern))))
                .OrderBy(m => m.Name)
                .Take(8)
                .ToListAsync(cancellationToken);

            if (menuItems.Count > 0)
            {
                groups.Add(new SearchResultGroup
                {
                    Title = "Menu items",
                    Items = menuItems.Select(m => new SearchResultItem
                    {
                        Title = m.Name,
                        Description = m.Category?.Name ?? "Menu",
                        Badge = m.IsAvailable ? "Available" : "Unavailable",
                        BadgeTone = m.IsAvailable ? "bg-success-lt" : "bg-secondary-lt",
                        Url = Url.Action("Edit", "Menu", new { area = "Admin", id = m.Id }) ?? "#",
                        Icon = "tools-kitchen-2",
                        Meta = $"Rs. {m.Price:N2}"
                    }).ToList()
                });
            }
        }

        model.Groups = groups;
        return View(model);
    }
}

