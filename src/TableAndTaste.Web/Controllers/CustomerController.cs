using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Customer;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Controllers;

[AllowAnonymous]
public class CustomerController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly TableQrService _qrService;
    private readonly TableStatusService _tableStatusService;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<CustomerController> _logger;

    public CustomerController(
        ApplicationDbContext dbContext,
        TableQrService qrService,
        TableStatusService tableStatusService,
        AuditLogService auditLog,
        ILogger<CustomerController> logger)
    {
        _dbContext = dbContext;
        _qrService = qrService;
        _tableStatusService = tableStatusService;
        _auditLog = auditLog;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Menu(string? table, CancellationToken cancellationToken)
    {
        var resolved = await ResolveTableAsync(table, cancellationToken);
        if (resolved.Error is not null)
        {
            return View(new CustomerMenuViewModel { Error = resolved.Error });
        }

        var model = await BuildMenuAsync(resolved.Table!, table!, cancellationToken);
        model.Message = TempData["CustomerMessage"] as string;
        model.Error = TempData["CustomerError"] as string;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("customer")]
    public async Task<IActionResult> PlaceOrder(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        var resolved = await ResolveTableAsync(request.Token, cancellationToken);
        if (resolved.Error is not null)
        {
            TempData["CustomerError"] = resolved.Error;
            return RedirectToAction(nameof(Menu), new { table = request.Token });
        }

        var table = resolved.Table!;
        if (request.Items is null || request.Items.Count == 0)
        {
            TempData["CustomerError"] = "Add at least one item before placing your order.";
            return RedirectToAction(nameof(Menu), new { table = request.Token });
        }

        var normalizedItems = request.Items
            .Where(item => item.MenuItemId != Guid.Empty && item.Quantity > 0)
            .Select(item => new
            {
                item.MenuItemId,
                Quantity = Math.Clamp(item.Quantity, 1, 20),
                Notes = TrimOrNull(item.Notes),
                SelectedOptionIds = (item.SelectedOptionIds ?? new List<Guid>())
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .ToList()
            })
            .ToList();

        if (normalizedItems.Count == 0)
        {
            TempData["CustomerError"] = "Add at least one item before placing your order.";
            return RedirectToAction(nameof(Menu), new { table = request.Token });
        }

        var menuItemIds = normalizedItems.Select(item => item.MenuItemId).Distinct().ToList();
        var menuItems = await _dbContext.MenuItems
            .Include(item => item.ModifierGroups)
                .ThenInclude(group => group.Options)
            .Where(item => menuItemIds.Contains(item.Id) &&
                           item.OrganizationId == table.Branch.OrganizationId &&
                           item.IsActive &&
                           item.IsAvailable &&
                           item.Category.IsActive)
            .ToListAsync(cancellationToken);

        if (menuItems.Count != menuItemIds.Count)
        {
            TempData["CustomerError"] = "Some items are no longer available. Please review the menu and try again.";
            return RedirectToAction(nameof(Menu), new { table = request.Token });
        }

        var order = await _dbContext.Orders
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(candidate =>
                candidate.DiningTableId == table.Id &&
                candidate.BranchId == table.BranchId &&
                candidate.Status != OrderStatus.Completed &&
                candidate.Status != OrderStatus.Cancelled,
                cancellationToken);

        var createdNewOrder = false;
        if (order is null)
        {
            order = new Order
            {
                OrganizationId = table.Branch.OrganizationId,
                BranchId = table.BranchId,
                DiningTableId = table.Id,
                Type = OrderType.DineIn,
                Status = OrderStatus.Open,
                GuestName = TrimOrNull(request.GuestName),
                Notes = TrimOrNull(request.Notes),
                CreatedByUserId = null,
                CreatedAtUtc = DateTime.UtcNow
            };
            _dbContext.Orders.Add(order);
            createdNewOrder = true;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(order.GuestName) && !string.IsNullOrWhiteSpace(request.GuestName))
            {
                order.GuestName = TrimOrNull(request.GuestName);
            }

            if (!string.IsNullOrWhiteSpace(request.Notes))
            {
                order.Notes = AppendNote(order.Notes, request.Notes);
            }
        }

        foreach (var line in normalizedItems)
        {
            var menuItem = menuItems.First(item => item.Id == line.MenuItemId);
            var selectedOptions = ResolveSelectedOptions(menuItem, line.SelectedOptionIds);
            if (selectedOptions.Error is not null)
            {
                TempData["CustomerError"] = $"{menuItem.Name}: {selectedOptions.Error}";
                return RedirectToAction(nameof(Menu), new { table = request.Token });
            }

            var orderItem = new OrderItem
            {
                Order = order,
                MenuItemId = menuItem.Id,
                Name = menuItem.Name,
                UnitPrice = menuItem.Price,
                Quantity = line.Quantity,
                Notes = line.Notes,
                Status = OrderItemStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };

            foreach (var option in selectedOptions.Options)
            {
                orderItem.Modifiers.Add(new OrderItemModifier
                {
                    GroupName = option.GroupName,
                    OptionName = option.OptionName,
                    PriceDelta = option.PriceDelta
                });
            }

            orderItem.ModifierTotal = Math.Round(orderItem.Modifiers.Sum(modifier => modifier.PriceDelta), 2);
            orderItem.LineTotal = OrderWorkflow.CalculateLineTotal(orderItem);
            order.Items.Add(orderItem);
        }

        var statusResult = await _tableStatusService.MarkOccupiedAsync(table.Id, table.BranchId, cancellationToken);

        OrderWorkflow.RecalculateTotals(order);
        OrderWorkflow.RefreshStatus(order);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            createdNewOrder ? "customer.order.created" : "customer.order.items-added",
            nameof(Order),
            order.Id.ToString(),
            organizationId: table.Branch.OrganizationId,
            branchId: table.BranchId,
            detailsJson: AuditDetails.Serialize(new
            {
                order.OrderNumber,
                table = table.Label,
                itemCount = normalizedItems.Sum(item => item.Quantity),
                source = "qr"
            }),
            cancellationToken: cancellationToken);

        if (statusResult.Changed)
        {
            await _auditLog.LogAsync(
                HttpContext,
                "floor.table.status",
                nameof(DiningTable),
                table.Id.ToString(),
                organizationId: table.Branch.OrganizationId,
                branchId: table.BranchId,
                detailsJson: AuditDetails.Serialize(new
                {
                    table.Label,
                    status = DiningTableStatus.Occupied.ToString(),
                    source = "qr"
                }),
                cancellationToken: cancellationToken);
        }

        TempData["CustomerMessage"] = createdNewOrder
            ? $"Order #{order.OrderNumber} placed. The kitchen will see it when staff sends it."
            : $"Items added to order #{order.OrderNumber}.";
        return RedirectToAction(nameof(TrackOrder), new { table = request.Token, orderId = order.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("customer")]
    public async Task<IActionResult> RequestService(ServiceRequestInput input, CancellationToken cancellationToken)
    {
        var resolved = await ResolveTableAsync(input.Token, cancellationToken);
        if (resolved.Error is not null)
        {
            TempData["CustomerError"] = resolved.Error;
            return RedirectToAction(nameof(Menu), new { table = input.Token });
        }

        if (!Enum.TryParse<ServiceRequestType>(input.Type, ignoreCase: true, out var type))
        {
            TempData["CustomerError"] = "Choose a valid service request.";
            return RedirectToAction(nameof(Menu), new { table = input.Token });
        }

        var table = resolved.Table!;
        var openOrder = await _dbContext.Orders
            .AsNoTracking()
            .Where(order => order.DiningTableId == table.Id &&
                            order.BranchId == table.BranchId &&
                            order.Status != OrderStatus.Completed &&
                            order.Status != OrderStatus.Cancelled)
            .OrderByDescending(order => order.CreatedAtUtc)
            .Select(order => new { order.Id })
            .FirstOrDefaultAsync(cancellationToken);

        var existingOpen = await _dbContext.ServiceRequests.AnyAsync(
            request => request.DiningTableId == table.Id &&
                       request.BranchId == table.BranchId &&
                       request.Type == type &&
                       (request.Status == ServiceRequestStatus.Open || request.Status == ServiceRequestStatus.Acknowledged),
            cancellationToken);

        if (existingOpen)
        {
            TempData["CustomerMessage"] = $"{OrderWorkflow.ServiceTypeLabel(type)} request is already with staff.";
            return RedirectToAction(nameof(TrackOrder), new { table = input.Token });
        }

        var request = new ServiceRequest
        {
            OrganizationId = table.Branch.OrganizationId,
            BranchId = table.BranchId,
            DiningTableId = table.Id,
            OrderId = openOrder?.Id,
            Type = type,
            Status = ServiceRequestStatus.Open,
            Notes = TrimOrNull(input.Notes),
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.ServiceRequests.Add(request);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "customer.service-request.created",
            nameof(ServiceRequest),
            request.Id.ToString(),
            organizationId: table.Branch.OrganizationId,
            branchId: table.BranchId,
            detailsJson: AuditDetails.Serialize(new { table = table.Label, type = type.ToString(), source = "qr" }),
            cancellationToken: cancellationToken);

        TempData["CustomerMessage"] = $"{OrderWorkflow.ServiceTypeLabel(type)} request sent to staff.";
        return RedirectToAction(nameof(TrackOrder), new { table = input.Token, orderId = openOrder?.Id });
    }

    [HttpGet]
    public async Task<IActionResult> TrackOrder(string? table, Guid? orderId, CancellationToken cancellationToken)
    {
        var resolved = await ResolveTableAsync(table, cancellationToken);
        if (resolved.Error is not null)
        {
            return View(new CustomerOrderStatusViewModel
            {
                Token = table ?? string.Empty,
                Error = resolved.Error
            });
        }

        var diningTable = resolved.Table!;
        var organization = diningTable.Branch.Organization;
        var timeZone = organization.TimeZone;

        var ordersQuery = _dbContext.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(candidate => candidate.Items)
                .ThenInclude(item => item.Modifiers)
            .Where(candidate =>
                candidate.DiningTableId == diningTable.Id &&
                candidate.BranchId == diningTable.BranchId);

        Order? order = orderId is not null
            ? await ordersQuery.FirstOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            : await ordersQuery
                .OrderByDescending(candidate => candidate.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

        var requests = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Where(request =>
                request.DiningTableId == diningTable.Id &&
                request.BranchId == diningTable.BranchId)
            .OrderByDescending(request => request.CreatedAtUtc)
            .Take(8)
            .ToListAsync(cancellationToken);

        var model = new CustomerOrderStatusViewModel
        {
            Token = table ?? string.Empty,
            BrandName = organization.BrandName ?? organization.Name,
            BranchName = diningTable.Branch.Name,
            TableLabel = diningTable.Label,
            Zone = diningTable.Zone,
            Currency = string.IsNullOrWhiteSpace(organization.Currency) ? "Rs." : organization.Currency,
            Message = TempData["CustomerMessage"] as string,
            ServiceRequests = requests
                .Select(request => new CustomerServiceRequestViewModel
                {
                    TypeLabel = OrderWorkflow.ServiceTypeLabel(request.Type),
                    StatusLabel = OrderWorkflow.ServiceStatusLabel(request.Status),
                    StatusKey = request.Status.ToString().ToLowerInvariant(),
                    CreatedLocal = RestaurantTime.FormatTime(request.CreatedAtUtc, timeZone)
                })
                .ToList()
        };

        if (order is not null)
        {
            model.HasOrder = true;
            model.OrderId = order.Id;
            model.OrderNumber = order.OrderNumber;
            model.GuestName = order.GuestName;
            model.StatusLabel = OrderWorkflow.StatusLabel(order.Status);
            model.StatusKey = order.Status.ToString().ToLowerInvariant();
            model.SentToKitchen = order.SentToKitchenAtUtc is not null;
            model.PlacedLocal = RestaurantTime.FormatTime(order.CreatedAtUtc, timeZone);
            model.SentToKitchenLocal = order.SentToKitchenAtUtc is null
                ? null
                : RestaurantTime.FormatTime(order.SentToKitchenAtUtc.Value, timeZone);
            model.Items = order.Items
                .Where(item => item.Status != OrderItemStatus.Cancelled)
                .OrderBy(item => item.CreatedAtUtc)
                .Select(item => new CustomerOrderItemViewModel
                {
                    Name = item.Name,
                    Quantity = item.Quantity,
                    LineTotal = item.LineTotal,
                    StatusLabel = OrderWorkflow.ItemStatusLabel(item.Status),
                    StatusKey = item.Status.ToString().ToLowerInvariant(),
                    Notes = item.Notes,
                    Modifiers = item.Modifiers
                        .Select(modifier => $"{modifier.GroupName}: {modifier.OptionName}")
                        .ToList()
                })
                .ToList();
            model.Subtotal = order.Subtotal;
            model.Total = order.TotalAmount;
        }

        return View(model);
    }

    private async Task<(DiningTable? Table, string? Error)> ResolveTableAsync(string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return (null, "This table QR code is missing or invalid. Please ask staff for help.");
        }

        var hash = _qrService.Hash(token.Trim());
        var table = await _dbContext.DiningTables
            .AsNoTracking()
            .Include(candidate => candidate.Branch)
                .ThenInclude(branch => branch.Organization)
            .FirstOrDefaultAsync(candidate => candidate.QrTokenHash == hash, cancellationToken);

        if (table is null)
        {
            _logger.LogWarning("Invalid customer QR token presented.");
            return (null, "This table QR code is not recognized. Please ask staff for a new QR code.");
        }

        if (table.Status == DiningTableStatus.Inactive)
        {
            return (null, "This table is not active right now. Please ask staff for assistance.");
        }

        return (table, null);
    }

    private async Task<CustomerMenuViewModel> BuildMenuAsync(DiningTable table, string token, CancellationToken cancellationToken)
    {
        var organization = table.Branch.Organization;
        var categories = await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(category => category.OrganizationId == organization.Id && category.IsActive)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new CustomerMenuCategoryViewModel
            {
                Name = category.Name,
                Description = category.Description,
                Items = category.Items
                    .Where(item => item.IsActive && item.IsAvailable)
                    .OrderBy(item => item.SortOrder)
                    .ThenBy(item => item.Name)
                    .Select(item => new CustomerMenuItemViewModel
                    {
                        Id = item.Id,
                        Name = item.Name,
                        Description = item.Description,
                        Price = item.Price,
                        ImagePath = item.ImagePath,
                        IsVegetarian = item.IsVegetarian,
                        ModifierGroups = item.ModifierGroups
                            .OrderBy(group => group.SortOrder)
                            .ThenBy(group => group.Name)
                            .Select(group => new CustomerModifierGroupViewModel
                            {
                                Id = group.Id,
                                Name = group.Name,
                                MinSelect = group.MinSelect,
                                MaxSelect = group.MaxSelect,
                                IsRequired = group.IsRequired,
                                Options = group.Options
                                    .Where(option => option.IsActive)
                                    .OrderBy(option => option.SortOrder)
                                    .ThenBy(option => option.Name)
                                    .Select(option => new CustomerModifierOptionViewModel
                                    {
                                        Id = option.Id,
                                        Name = option.Name,
                                        PriceDelta = option.PriceDelta,
                                        IsDefault = option.IsDefault
                                    })
                                    .ToList()
                            })
                            .Where(group => group.Options.Count > 0)
                            .ToList()
                    })
                    .ToList()
            })
            .Where(category => category.Items.Count > 0)
            .ToListAsync(cancellationToken);

        var openOrder = await _dbContext.Orders
            .AsNoTracking()
            .Where(order => order.DiningTableId == table.Id &&
                            order.BranchId == table.BranchId &&
                            order.Status != OrderStatus.Completed &&
                            order.Status != OrderStatus.Cancelled)
            .OrderByDescending(order => order.CreatedAtUtc)
            .Select(order => new { order.Id, order.OrderNumber })
            .FirstOrDefaultAsync(cancellationToken);

        return new CustomerMenuViewModel
        {
            Token = token,
            BrandName = organization.BrandName ?? organization.Name,
            BranchName = table.Branch.Name,
            TableLabel = table.Label,
            Zone = table.Zone,
            Currency = string.IsNullOrWhiteSpace(organization.Currency) ? "Rs." : organization.Currency,
            OpenOrderId = openOrder?.Id,
            OpenOrderNumber = openOrder?.OrderNumber,
            Categories = categories
        };
    }

    private static (List<(string GroupName, string OptionName, decimal PriceDelta)> Options, string? Error) ResolveSelectedOptions(
        MenuItem menuItem,
        IReadOnlyCollection<Guid> selectedOptionIds)
    {
        var selected = selectedOptionIds.ToHashSet();
        var resolved = new List<(string GroupName, string OptionName, decimal PriceDelta)>();

        foreach (var group in menuItem.ModifierGroups.OrderBy(group => group.SortOrder))
        {
            var activeOptions = group.Options.Where(option => option.IsActive).ToList();
            var chosen = activeOptions.Where(option => selected.Contains(option.Id)).ToList();

            if (chosen.Count < group.MinSelect)
            {
                return (resolved, $"select at least {group.MinSelect} option(s) for {group.Name}.");
            }

            if (group.MaxSelect > 0 && chosen.Count > group.MaxSelect)
            {
                return (resolved, $"select no more than {group.MaxSelect} option(s) for {group.Name}.");
            }

            if (group.IsRequired && chosen.Count == 0)
            {
                return (resolved, $"{group.Name} is required.");
            }

            foreach (var option in chosen)
            {
                resolved.Add((group.Name, option.Name, option.PriceDelta));
            }
        }

        var allowedOptionIds = menuItem.ModifierGroups
            .SelectMany(group => group.Options)
            .Where(option => option.IsActive)
            .Select(option => option.Id)
            .ToHashSet();
        if (selected.Any(id => !allowedOptionIds.Contains(id)))
        {
            return (resolved, "contains an invalid option selection.");
        }

        return (resolved, null);
    }

    private static string? TrimOrNull(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string AppendNote(string? existing, string addition)
    {
        var clean = addition.Trim();
        if (string.IsNullOrWhiteSpace(existing))
        {
            return clean;
        }

        return existing.Contains(clean, StringComparison.OrdinalIgnoreCase)
            ? existing
            : $"{existing}\n{clean}";
    }
}

