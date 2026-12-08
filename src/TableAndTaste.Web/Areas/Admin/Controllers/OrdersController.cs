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
[Authorize(Policy = Permissions.Orders.Read)]
public class OrdersController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        IAuthorizationService authorizationService,
        AuditLogService auditLog,
        ILogger<OrdersController> logger)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _authorizationService = authorizationService;
        _auditLog = auditLog;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var branch = workspace.Branch;
        var organization = workspace.Organization;
        var (startUtc, endUtc) = RestaurantTime.TodayRangeUtc(organization.TimeZone);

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

        var recentOrders = await _dbContext.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(order => order.DiningTable)
            .Include(order => order.Items)
            .Where(order => order.BranchId == branch.Id &&
                            (order.Status == OrderStatus.Completed ||
                             order.Status == OrderStatus.Cancelled))
            .OrderByDescending(order => order.CreatedAtUtc)
            .Take(12)
            .ToListAsync(cancellationToken);

        var todayCount = await _dbContext.Orders
            .CountAsync(
                order => order.BranchId == branch.Id &&
                         order.CreatedAtUtc >= startUtc &&
                         order.CreatedAtUtc < endUtc,
                cancellationToken);

        var canCreate = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Orders.Create)).Succeeded;
        var canViewKitchen = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Kitchen.Read)).Succeeded;
        var canViewServiceRequests = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Floor.Read)).Succeeded;

        var kitchenQueueCount = activeOrders
            .SelectMany(order => order.Items)
            .Count(item => item.Status is OrderItemStatus.Pending or OrderItemStatus.Preparing);

        return View(new OrderIndexViewModel
        {
            ActiveOrders = activeOrders.Select(order => MapRow(order, organization.TimeZone)).ToList(),
            RecentOrders = recentOrders.Select(order => MapRow(order, organization.TimeZone)).ToList(),
            CanCreate = canCreate,
            CanViewKitchen = canViewKitchen,
            CanViewServiceRequests = canViewServiceRequests,
            BranchName = branch.Name,
            TodayCount = todayCount,
            OpenCount = activeOrders.Count,
            KitchenQueueCount = kitchenQueueCount
        });
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Orders.Create)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var model = new OrderCreateViewModel();
        await PopulateTablesAsync(model, workspace.Branch.Id, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Create)]
    public async Task<IActionResult> Create(
        OrderCreateViewModel model,
        CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var branch = workspace.Branch;
        DiningTable? table = null;

        if (model.Type == OrderType.DineIn)
        {
            if (model.DiningTableId is null)
            {
                ModelState.AddModelError(nameof(model.DiningTableId), "Choose a table for a dine-in order.");
            }
            else
            {
                table = await _dbContext.DiningTables.FirstOrDefaultAsync(
                    candidate => candidate.Id == model.DiningTableId &&
                                 candidate.BranchId == branch.Id &&
                                 candidate.Status != DiningTableStatus.Inactive,
                    cancellationToken);

                if (table is null)
                {
                    ModelState.AddModelError(nameof(model.DiningTableId), "Choose a valid table.");
                }
                else
                {
                    var tableInUse = await _dbContext.Orders.AnyAsync(
                        order => order.DiningTableId == table.Id &&
                                 order.Status != OrderStatus.Completed &&
                                 order.Status != OrderStatus.Cancelled,
                        cancellationToken);

                    if (tableInUse)
                    {
                        ModelState.AddModelError(
                            nameof(model.DiningTableId),
                            $"{table.Label} already has an open order. Add items to that order instead.");
                    }
                }
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateTablesAsync(model, branch.Id, cancellationToken);
            return View(model);
        }

        var order = new Order
        {
            OrganizationId = workspace.Organization.Id,
            BranchId = branch.Id,
            DiningTableId = model.Type == OrderType.DineIn ? table?.Id : null,
            Type = model.Type,
            Status = OrderStatus.Open,
            GuestName = TrimOrNull(model.GuestName),
            GuestPhone = TrimOrNull(model.GuestPhone),
            Notes = TrimOrNull(model.Notes),
            CreatedByUserId = CurrentUserId(),
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Orders.Add(order);

        if (table is not null && table.Status != DiningTableStatus.Occupied)
        {
            table.Status = DiningTableStatus.Occupied;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.order.created",
            nameof(Order),
            order.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: branch.Id,
            detailsJson: AuditDetails.Serialize(new
            {
                order.OrderNumber,
                type = order.Type.ToString(),
                table = table?.Label,
                order.GuestName
            }),
            cancellationToken: cancellationToken);

        _logger.LogInformation("Order {OrderNumber} created by {User}.", order.OrderNumber, User.Identity?.Name);
        TempData["OrderSuccess"] = $"Order #{order.OrderNumber} opened.";
        return RedirectToAction(nameof(Details), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(candidate => candidate.DiningTable)
            .Include(candidate => candidate.CreatedByUser)
            .Include(candidate => candidate.Items)
                .ThenInclude(item => item.Modifiers)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        var canUpdate = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Orders.Update)).Succeeded;

        var model = MapDetails(order, workspace.Organization.TimeZone, canUpdate);
        model.BranchName = workspace.Branch.Name;

        if (model.CanEditItems || canUpdate)
        {
            model.Menu = await LoadMenuPickerAsync(workspace.Organization.Id, cancellationToken);
        }

        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> AddItem(Guid id, Guid? menuItemId, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .AsNoTracking()
            .Include(candidate => candidate.DiningTable)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        if (!OrderWorkflow.CanEditItems(order))
        {
            TempData["OrderError"] = "This order can no longer be edited.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (menuItemId is null)
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        var menuItem = await _dbContext.MenuItems
            .AsNoTracking()
            .Include(item => item.ModifierGroups)
                .ThenInclude(group => group.Options)
            .FirstOrDefaultAsync(
                item => item.Id == menuItemId &&
                        item.OrganizationId == workspace.Organization.Id &&
                        item.IsActive &&
                        item.IsAvailable,
                cancellationToken);

        if (menuItem is null)
        {
            TempData["OrderError"] = "That menu item is not available.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var model = new AddOrderItemViewModel
        {
            OrderId = order.Id,
            OrderNumber = order.OrderNumber,
            MenuItemId = menuItem.Id,
            ItemName = menuItem.Name,
            Description = menuItem.Description,
            Price = menuItem.Price,
            TableLabel = order.DiningTable?.Label,
            Groups = menuItem.ModifierGroups
                .OrderBy(group => group.SortOrder)
                .Select(group => new ModifierGroupViewModel
                {
                    Id = group.Id,
                    Name = group.Name,
                    MinSelect = group.MinSelect,
                    MaxSelect = group.MaxSelect,
                    IsRequired = group.IsRequired,
                    Options = group.Options
                        .Where(option => option.IsActive)
                        .OrderBy(option => option.SortOrder)
                        .Select(option => new ModifierOptionViewModel(
                            option.Id,
                            option.Name,
                            option.PriceDelta,
                            option.IsDefault,
                            option.IsActive))
                        .ToList()
                })
                .ToList()
        };

        model.SelectedOptionIds = model.Groups
            .SelectMany(group => group.Options)
            .Where(option => option.IsDefault)
            .Select(option => option.Id)
            .ToList();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> AddItem(
        AddOrderItemViewModel model,
        CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .Include(candidate => candidate.DiningTable)
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == model.OrderId &&
                             candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        if (!OrderWorkflow.CanEditItems(order))
        {
            TempData["OrderError"] = "This order can no longer be edited.";
            return RedirectToAction(nameof(Details), new { id = order.Id });
        }

        var menuItem = await _dbContext.MenuItems
            .AsNoTracking()
            .Include(item => item.ModifierGroups)
                .ThenInclude(group => group.Options)
            .FirstOrDefaultAsync(
                item => item.Id == model.MenuItemId &&
                        item.OrganizationId == workspace.Organization.Id &&
                        item.IsActive &&
                        item.IsAvailable,
                cancellationToken);

        if (menuItem is null)
        {
            TempData["OrderError"] = "That menu item is not available.";
            return RedirectToAction(nameof(Details), new { id = order.Id });
        }

        model.ItemName = menuItem.Name;
        model.Price = menuItem.Price;
        model.Description = menuItem.Description;
        model.OrderNumber = order.OrderNumber;
        model.TableLabel = order.DiningTable?.Label;
        model.Groups = BuildModifierGroups(menuItem);

        var selectedOptionIds = model.SelectedOptionIds.Distinct().ToHashSet();
        var selection = new List<(string GroupName, MenuItemModifierOption Option)>();
        var validOptionIds = new HashSet<Guid>();

        foreach (var group in menuItem.ModifierGroups.OrderBy(group => group.SortOrder))
        {
            var activeOptions = group.Options.Where(option => option.IsActive).ToList();
            foreach (var option in activeOptions)
            {
                validOptionIds.Add(option.Id);
            }

            var chosen = activeOptions.Where(option => selectedOptionIds.Contains(option.Id)).ToList();
            var minimum = group.IsRequired && group.MinSelect == 0 ? 1 : group.MinSelect;

            if (chosen.Count < minimum)
            {
                ModelState.AddModelError(
                    nameof(model.SelectedOptionIds),
                    $"{group.Name} requires at least {minimum} selection(s).");
            }

            if (group.MaxSelect > 0 && chosen.Count > group.MaxSelect)
            {
                ModelState.AddModelError(
                    nameof(model.SelectedOptionIds),
                    $"{group.Name} allows at most {group.MaxSelect} selection(s).");
            }

            selection.AddRange(chosen.Select(option => (group.Name, option)));
        }

        if (selectedOptionIds.Any(optionId => !validOptionIds.Contains(optionId)))
        {
            ModelState.AddModelError(nameof(model.SelectedOptionIds), "One or more modifiers are no longer available.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var orderItem = new OrderItem
        {
            OrderId = order.Id,
            MenuItemId = menuItem.Id,
            Name = menuItem.Name,
            UnitPrice = menuItem.Price,
            Quantity = model.Quantity,
            Notes = TrimOrNull(model.Notes),
            Status = OrderItemStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        orderItem.ModifierTotal = Math.Round(selection.Sum(entry => entry.Option.PriceDelta), 2);
        orderItem.LineTotal = OrderWorkflow.CalculateLineTotal(orderItem);

        _dbContext.OrderItems.Add(orderItem);

        foreach (var (groupName, option) in selection)
        {
            _dbContext.OrderItemModifiers.Add(new OrderItemModifier
            {
                OrderItemId = orderItem.Id,
                GroupName = groupName,
                OptionName = option.Name,
                PriceDelta = option.PriceDelta
            });
        }

        if (!order.Items.Contains(orderItem))
        {
            order.Items.Add(orderItem);
        }

        OrderWorkflow.RecalculateTotals(order);
        OrderWorkflow.RefreshStatus(order);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.item.added",
            nameof(OrderItem),
            orderItem.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new
            {
                order.OrderNumber,
                orderItem.Name,
                orderItem.Quantity,
                orderItem.LineTotal
            }),
            cancellationToken: cancellationToken);

        TempData["OrderSuccess"] = $"{orderItem.Quantity} × {orderItem.Name} added to order #{order.OrderNumber}.";
        return RedirectToAction(nameof(Details), new { id = order.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> UpdateQuantity(
        Guid itemId,
        int quantity,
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
                candidate => candidate.Id == itemId &&
                             candidate.Order.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (item is null)
        {
            return NotFound();
        }

        if (item.Order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            TempData["OrderError"] = "This order can no longer be edited.";
            return RedirectToAction(nameof(Details), new { id = item.OrderId });
        }

        if (item.Status != OrderItemStatus.Pending)
        {
            TempData["OrderError"] = "Only items still waiting for the kitchen can change quantity.";
            return RedirectToAction(nameof(Details), new { id = item.OrderId });
        }

        if (quantity is < 1 or > 50)
        {
            TempData["OrderError"] = "Quantity must be between 1 and 50.";
            return RedirectToAction(nameof(Details), new { id = item.OrderId });
        }

        item.Quantity = quantity;
        item.UpdatedAtUtc = DateTime.UtcNow;
        OrderWorkflow.RecalculateTotals(item.Order);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.item.quantity",
            nameof(OrderItem),
            item.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new { item.Order.OrderNumber, item.Name, item.Quantity }),
            cancellationToken: cancellationToken);

        return RedirectToAction(nameof(Details), new { id = item.OrderId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> RemoveItem(Guid itemId, CancellationToken cancellationToken)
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
                candidate => candidate.Id == itemId &&
                             candidate.Order.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (item is null)
        {
            return NotFound();
        }

        if (item.Order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            TempData["OrderError"] = "This order can no longer be edited.";
            return RedirectToAction(nameof(Details), new { id = item.OrderId });
        }

        if (item.Status != OrderItemStatus.Pending)
        {
            TempData["OrderError"] = "Only items still waiting for the kitchen can be removed.";
            return RedirectToAction(nameof(Details), new { id = item.OrderId });
        }

        var orderId = item.OrderId;
        var orderNumber = item.Order.OrderNumber;
        var itemName = item.Name;

        item.Order.Items.Remove(item);
        _dbContext.OrderItems.Remove(item);
        OrderWorkflow.RecalculateTotals(item.Order);
        OrderWorkflow.RefreshStatus(item.Order);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.item.removed",
            nameof(OrderItem),
            item.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new { orderNumber, itemName }),
            cancellationToken: cancellationToken);

        TempData["OrderSuccess"] = $"{itemName} removed from order #{orderNumber}.";
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> SendToKitchen(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id &&
                             candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        if (!OrderWorkflow.CanEditItems(order))
        {
            TempData["OrderError"] = "This order can no longer be sent to the kitchen.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (order.Items.All(item => item.Status != OrderItemStatus.Pending))
        {
            TempData["OrderError"] = "There are no new items to send to the kitchen.";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.SentToKitchenAtUtc = DateTime.UtcNow;
        OrderWorkflow.RefreshStatus(order);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.order.sent-to-kitchen",
            nameof(Order),
            order.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new { order.OrderNumber }),
            cancellationToken: cancellationToken);

        TempData["OrderSuccess"] = $"Order #{order.OrderNumber} sent to the kitchen.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> Serve(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id &&
                             candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        if (order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            TempData["OrderError"] = "This order is closed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var readyItems = order.Items
            .Where(item => item.Status == OrderItemStatus.Ready)
            .ToList();

        if (readyItems.Count == 0)
        {
            TempData["OrderError"] = "There are no kitchen-ready items to serve yet.";
            return RedirectToAction(nameof(Details), new { id });
        }

        foreach (var item in readyItems)
        {
            item.Status = OrderItemStatus.Served;
            item.UpdatedAtUtc = DateTime.UtcNow;
        }

        OrderWorkflow.RefreshStatus(order);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.order.served",
            nameof(Order),
            order.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new { order.OrderNumber, served = readyItems.Count }),
            cancellationToken: cancellationToken);

        TempData["OrderSuccess"] = $"Marked {readyItems.Count} item(s) served on order #{order.OrderNumber}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id &&
                             candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        if (order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            TempData["OrderError"] = "This order is already closed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var billableItems = order.Items
            .Where(item => item.Status != OrderItemStatus.Cancelled)
            .ToList();

        if (billableItems.Count == 0 || billableItems.Any(item => item.Status != OrderItemStatus.Served))
        {
            TempData["OrderError"] = "Serve every item before closing the order.";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = OrderStatus.Completed;
        order.CompletedAtUtc = DateTime.UtcNow;
        order.UpdatedAtUtc = DateTime.UtcNow;

        await ReleaseTableIfIdleAsync(order, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.order.completed",
            nameof(Order),
            order.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new { order.OrderNumber, order.TotalAmount }),
            cancellationToken: cancellationToken);

        TempData["OrderSuccess"] = $"Order #{order.OrderNumber} completed.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Orders.Update)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var workspace = await _workspace.ResolveAsync(User, cancellationToken);
        if (workspace is null)
        {
            return Forbid();
        }

        var order = await _dbContext.Orders
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id &&
                             candidate.BranchId == workspace.Branch.Id,
                cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        if (order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            TempData["OrderError"] = "This order is already closed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = OrderStatus.Cancelled;
        order.CancelledAtUtc = DateTime.UtcNow;
        order.UpdatedAtUtc = DateTime.UtcNow;

        foreach (var item in order.Items.Where(item => item.Status != OrderItemStatus.Cancelled))
        {
            item.Status = OrderItemStatus.Cancelled;
            item.UpdatedAtUtc = DateTime.UtcNow;
        }

        order.Subtotal = 0m;
        order.TotalAmount = 0m;

        await ReleaseTableIfIdleAsync(order, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "orders.order.cancelled",
            nameof(Order),
            order.Id.ToString(),
            organizationId: workspace.Organization.Id,
            branchId: workspace.Branch.Id,
            detailsJson: AuditDetails.Serialize(new { order.OrderNumber }),
            cancellationToken: cancellationToken);

        TempData["OrderSuccess"] = $"Order #{order.OrderNumber} cancelled.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task ReleaseTableIfIdleAsync(Order order, CancellationToken cancellationToken)
    {
        if (order.DiningTableId is null)
        {
            return;
        }

        var tableId = order.DiningTableId.Value;
        var anotherActiveOrder = await _dbContext.Orders.AnyAsync(
            candidate => candidate.DiningTableId == tableId &&
                         candidate.Id != order.Id &&
                         candidate.Status != OrderStatus.Completed &&
                         candidate.Status != OrderStatus.Cancelled,
            cancellationToken);

        if (anotherActiveOrder)
        {
            return;
        }

        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.Id == tableId,
            cancellationToken);

        if (table is not null && table.Status == DiningTableStatus.Occupied)
        {
            table.Status = DiningTableStatus.Available;
        }
    }

    private async Task PopulateTablesAsync(
        OrderCreateViewModel model,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var activeTableIds = await _dbContext.Orders
            .Where(order => order.BranchId == branchId &&
                            order.DiningTableId != null &&
                            order.Status != OrderStatus.Completed &&
                            order.Status != OrderStatus.Cancelled)
            .Select(order => order.DiningTableId!.Value)
            .ToListAsync(cancellationToken);

        var activeSet = activeTableIds.ToHashSet();

        var tables = await _dbContext.DiningTables
            .AsNoTracking()
            .Where(table => table.BranchId == branchId && table.Status != DiningTableStatus.Inactive)
            .OrderBy(table => table.Zone)
            .ThenBy(table => table.Label)
            .ToListAsync(cancellationToken);

        model.Tables = tables
            .Select(table => new TableOptionViewModel(
                table.Id,
                table.Label,
                table.Zone,
                table.Seats,
                table.Status,
                activeSet.Contains(table.Id)))
            .ToList();
    }

    private async Task<List<MenuCategoryPickerViewModel>> LoadMenuPickerAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var categories = await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(category => category.OrganizationId == organizationId && category.IsActive)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new MenuCategoryPickerViewModel
            {
                Name = category.Name,
                Items = category.Items
                    .Where(item => item.IsActive && item.IsAvailable)
                    .OrderBy(item => item.SortOrder)
                    .ThenBy(item => item.Name)
                    .Select(item => new MenuItemPickerViewModel(
                        item.Id,
                        item.Name,
                        item.Price,
                        item.ImagePath,
                        item.ModifierGroups.Any()))
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return categories.Where(category => category.Items.Count > 0).ToList();
    }

    private static List<ModifierGroupViewModel> BuildModifierGroups(MenuItem menuItem)
    {
        return menuItem.ModifierGroups
            .OrderBy(group => group.SortOrder)
            .Select(group => new ModifierGroupViewModel
            {
                Id = group.Id,
                Name = group.Name,
                MinSelect = group.MinSelect,
                MaxSelect = group.MaxSelect,
                IsRequired = group.IsRequired,
                Options = group.Options
                    .Where(option => option.IsActive)
                    .OrderBy(option => option.SortOrder)
                    .Select(option => new ModifierOptionViewModel(
                        option.Id,
                        option.Name,
                        option.PriceDelta,
                        option.IsDefault,
                        option.IsActive))
                    .ToList()
            })
            .ToList();
    }

    private static OrderRowViewModel MapRow(Order order, string? timeZoneId)
    {
        var activeItems = order.Items.Where(item => item.Status != OrderItemStatus.Cancelled).ToList();

        return new OrderRowViewModel
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            Type = order.Type,
            Status = order.Status,
            StatusLabel = OrderWorkflow.StatusLabel(order.Status),
            StatusTone = OrderWorkflow.StatusTone(order.Status),
            TypeLabel = order.Type == OrderType.DineIn ? "Dine-in" : "Takeaway",
            TableLabel = order.DiningTable?.Label,
            GuestName = order.GuestName,
            ItemCount = activeItems.Sum(item => item.Quantity),
            Total = order.TotalAmount,
            CreatedAtUtc = order.CreatedAtUtc,
            CreatedLocal = RestaurantTime.FormatTime(order.CreatedAtUtc, timeZoneId),
            CreatedRelative = RestaurantTime.Relative(order.CreatedAtUtc)
        };
    }

    private static OrderDetailsViewModel MapDetails(
        Order order,
        string? timeZoneId,
        bool canUpdate)
    {
        var items = order.Items
            .OrderBy(item => item.CreatedAtUtc)
            .Select(item => new OrderItemViewModel
            {
                Id = item.Id,
                Name = item.Name,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                ModifierTotal = item.ModifierTotal,
                LineTotal = item.LineTotal,
                Status = item.Status,
                StatusLabel = OrderWorkflow.ItemStatusLabel(item.Status),
                StatusTone = OrderWorkflow.ItemStatusTone(item.Status),
                Notes = item.Notes,
                Modifiers = item.Modifiers
                    .Select(modifier => $"{modifier.GroupName}: {modifier.OptionName}")
                    .ToList(),
                CanChangeQuantity = canUpdate &&
                                    item.Status == OrderItemStatus.Pending &&
                                    order.Status is not (OrderStatus.Completed or OrderStatus.Cancelled)
            })
            .ToList();

        var editable = canUpdate && OrderWorkflow.CanEditItems(order);
        var activeItems = order.Items.Where(item => item.Status != OrderItemStatus.Cancelled).ToList();

        return new OrderDetailsViewModel
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            Type = order.Type,
            TypeLabel = order.Type == OrderType.DineIn ? "Dine-in" : "Takeaway",
            Status = order.Status,
            StatusLabel = OrderWorkflow.StatusLabel(order.Status),
            StatusTone = OrderWorkflow.StatusTone(order.Status),
            TableLabel = order.DiningTable?.Label,
            Zone = order.DiningTable?.Zone,
            GuestName = order.GuestName,
            GuestPhone = order.GuestPhone,
            Notes = order.Notes,
            CreatedByName = order.CreatedByUser?.FullName
                ?? order.CreatedByUser?.Email
                ?? (order.CreatedByUserId is null ? "Guest (QR)" : "Staff"),
            CreatedAtUtc = order.CreatedAtUtc,
            CreatedLocal = RestaurantTime.ToLocal(order.CreatedAtUtc, timeZoneId).ToString("ddd, dd MMM yyyy · h:mm tt"),
            SentToKitchenAtUtc = order.SentToKitchenAtUtc,
            SentToKitchenLocal = order.SentToKitchenAtUtc is null
                ? null
                : RestaurantTime.ToLocal(order.SentToKitchenAtUtc.Value, timeZoneId).ToString("h:mm tt"),
            Items = items,
            Subtotal = order.Subtotal,
            TaxAmount = order.TaxAmount,
            TotalAmount = order.TotalAmount,
            CanEditItems = editable,
            CanSendToKitchen = editable && order.Items.Any(item => item.Status == OrderItemStatus.Pending),
            CanMarkServed = canUpdate &&
                            order.Status is not (OrderStatus.Completed or OrderStatus.Cancelled) &&
                            order.Items.Any(item => item.Status == OrderItemStatus.Ready),
            CanComplete = canUpdate &&
                          order.Status is not (OrderStatus.Completed or OrderStatus.Cancelled) &&
                          activeItems.Count > 0 &&
                          activeItems.All(item => item.Status == OrderItemStatus.Served),
            CanCancel = canUpdate && OrderWorkflow.CanEditItems(order)
        };
    }

    private Guid CurrentUserId()
    {
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;
    }

    private static string? TrimOrNull(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
