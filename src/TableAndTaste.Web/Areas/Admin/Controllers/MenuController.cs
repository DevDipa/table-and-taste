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
[Authorize(Policy = Permissions.Menu.Read)]
public class MenuController : Controller
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly ApplicationDbContext _dbContext;
    private readonly CurrentRestaurant _restaurant;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<MenuController> _logger;

    public MenuController(
        ApplicationDbContext dbContext,
        CurrentRestaurant restaurant,
        IAuthorizationService authorizationService,
        AuditLogService auditLog,
        IWebHostEnvironment environment,
        ILogger<MenuController> logger)
    {
        _dbContext = dbContext;
        _restaurant = restaurant;
        _authorizationService = authorizationService;
        _auditLog = auditLog;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var categories = await _dbContext.MenuCategories
            .Where(category => category.OrganizationId == organizationId)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new MenuCategoryViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                IsActive = category.IsActive,
                Items = category.Items
                    .OrderBy(item => item.SortOrder)
                    .ThenBy(item => item.Name)
                    .Select(item => new MenuItemRowViewModel
                    {
                        Id = item.Id,
                        Sku = item.Sku,
                        Name = item.Name,
                        Description = item.Description,
                        Price = item.Price,
                        ImagePath = item.ImagePath,
                        IsVegetarian = item.IsVegetarian,
                        IsFeatured = item.IsFeatured,
                        IsActive = item.IsActive,
                        IsAvailable = item.IsAvailable,
                        SortOrder = item.SortOrder
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var canManage = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Menu.Manage)).Succeeded;

        var items = categories.SelectMany(category => category.Items).ToList();

        return View(new MenuIndexViewModel
        {
            Categories = categories,
            ItemCount = items.Count,
            UnavailableCount = items.Count(item => !item.IsAvailable || !item.IsActive),
            FeaturedCount = items.Count(item => item.IsFeatured),
            CanManage = canManage
        });
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> Edit(Guid? id, CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var model = new MenuItemEditViewModel();

        if (id is not null)
        {
            var item = await _dbContext.MenuItems
                .AsNoTracking()
                .Include(candidate => candidate.ModifierGroups)
                    .ThenInclude(group => group.Options)
                .FirstOrDefaultAsync(
                    candidate => candidate.Id == id && candidate.OrganizationId == organizationId,
                    cancellationToken);

            if (item is null)
            {
                return NotFound();
            }

            model.Id = item.Id;
            model.CategoryId = item.CategoryId;
            model.Sku = item.Sku;
            model.Name = item.Name;
            model.Description = item.Description;
            model.Price = item.Price;
            model.Cost = item.Cost;
            model.ImagePath = item.ImagePath;
            model.IsVegetarian = item.IsVegetarian;
            model.IsFeatured = item.IsFeatured;
            model.IsAvailable = item.IsAvailable;
            model.IsActive = item.IsActive;
            model.SortOrder = item.SortOrder;
            model.ModifierGroups = item.ModifierGroups
                .OrderBy(group => group.SortOrder)
                .ThenBy(group => group.Name)
                .Select(group => new ModifierGroupEditModel
                {
                    Id = group.Id,
                    Name = group.Name,
                    MinSelect = group.MinSelect,
                    MaxSelect = group.MaxSelect,
                    IsRequired = group.IsRequired,
                    SortOrder = group.SortOrder,
                    Options = group.Options
                        .OrderBy(option => option.SortOrder)
                        .ThenBy(option => option.Name)
                        .Select(option => new ModifierOptionEditModel
                        {
                            Id = option.Id,
                            Name = option.Name,
                            PriceDelta = option.PriceDelta,
                            IsDefault = option.IsDefault,
                            IsActive = option.IsActive,
                            SortOrder = option.SortOrder
                        })
                        .ToList()
                })
                .ToList();
        }

        PadModifierGroups(model);
        await PopulateCategoriesAsync(model, organizationId.Value, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> Edit(
        MenuItemEditViewModel model,
        CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var categoryExists = await _dbContext.MenuCategories.AnyAsync(
            category => category.Id == model.CategoryId &&
                        category.OrganizationId == organizationId,
            cancellationToken);

        if (!categoryExists)
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Choose a valid category.");
        }

        var sku = model.Sku.Trim().ToUpperInvariant();
        var duplicateSku = await _dbContext.MenuItems.AnyAsync(
            item => item.OrganizationId == organizationId &&
                    item.Sku == sku &&
                    item.Id != (model.Id ?? Guid.Empty),
            cancellationToken);

        if (duplicateSku)
        {
            ModelState.AddModelError(nameof(model.Sku), "Another item already uses this SKU.");
        }

        ValidateModifierGroups(model);
        var savedImagePath = await TrySaveMenuImageAsync(model, cancellationToken);

        if (!ModelState.IsValid)
        {
            PadModifierGroups(model);
            await PopulateCategoriesAsync(model, organizationId.Value, cancellationToken);
            return View(model);
        }

        MenuItem item;
        string auditAction;

        if (model.Id is null)
        {
            item = new MenuItem
            {
                OrganizationId = organizationId.Value,
                Sku = sku
            };
            _dbContext.MenuItems.Add(item);
            auditAction = "menu.item.created";
        }
        else
        {
            var existing = await _dbContext.MenuItems
                .Include(candidate => candidate.ModifierGroups)
                    .ThenInclude(group => group.Options)
                .FirstOrDefaultAsync(
                    candidate => candidate.Id == model.Id && candidate.OrganizationId == organizationId,
                    cancellationToken);

            if (existing is null)
            {
                return NotFound();
            }

            item = existing;
            auditAction = "menu.item.updated";
        }

        item.CategoryId = model.CategoryId;
        item.Sku = sku;
        item.Name = model.Name.Trim();
        item.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        item.Price = model.Price;
        item.Cost = model.Cost;
        item.ImagePath = savedImagePath;
        item.IsVegetarian = model.IsVegetarian;
        item.IsFeatured = model.IsFeatured;
        item.IsAvailable = model.IsAvailable;
        item.IsActive = model.IsActive;
        item.SortOrder = model.SortOrder;
        item.UpdatedAtUtc = DateTime.UtcNow;
        ApplyModifierGroups(item, model.ModifierGroups);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            auditAction,
            nameof(MenuItem),
            item.Id.ToString(),
            organizationId: organizationId,
            detailsJson: AuditDetails.Serialize(new { item.Sku, item.Name, item.Price }),
            cancellationToken: cancellationToken);

        _logger.LogInformation("Menu item {Sku} saved by {UserId}.", item.Sku, User.Identity?.Name);
        TempData["MenuSuccess"] = $"{item.Name} saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> ToggleAvailability(Guid id, CancellationToken cancellationToken)
    {
        return await ToggleItemAsync(
            id,
            item => item.IsAvailable = !item.IsAvailable,
            "menu.item.availability",
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> ToggleFeatured(Guid id, CancellationToken cancellationToken)
    {
        return await ToggleItemAsync(
            id,
            item => item.IsFeatured = !item.IsFeatured,
            "menu.item.featured",
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> CreateCategory(
        CreateMenuCategoryViewModel model,
        CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var name = model.Name.Trim();
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(name))
        {
            TempData["MenuError"] = "Enter a category name.";
            return RedirectToAction(nameof(Index));
        }

        var exists = await _dbContext.MenuCategories.AnyAsync(
            category => category.OrganizationId == organizationId && category.Name == name,
            cancellationToken);

        if (exists)
        {
            TempData["MenuError"] = "A category with that name already exists.";
            return RedirectToAction(nameof(Index));
        }

        var nextSortOrder = await _dbContext.MenuCategories
            .Where(category => category.OrganizationId == organizationId)
            .Select(category => (int?)category.SortOrder)
            .MaxAsync(cancellationToken) ?? 0;

        var category = new MenuCategory
        {
            OrganizationId = organizationId.Value,
            Name = name,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            SortOrder = nextSortOrder + 1
        };

        _dbContext.MenuCategories.Add(category);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "menu.category.created",
            nameof(MenuCategory),
            category.Id.ToString(),
            organizationId: organizationId,
            detailsJson: AuditDetails.Serialize(new { category.Name }),
            cancellationToken: cancellationToken);

        TempData["MenuSuccess"] = $"Category {category.Name} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> EditCategory(Guid id, CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var category = await _dbContext.MenuCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.OrganizationId == organizationId,
                cancellationToken);

        if (category is null)
        {
            return NotFound();
        }

        return View(new MenuCategoryEditViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            SortOrder = category.SortOrder,
            IsActive = category.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> EditCategory(
        MenuCategoryEditViewModel model,
        CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var category = await _dbContext.MenuCategories.FirstOrDefaultAsync(
            candidate => candidate.Id == model.Id && candidate.OrganizationId == organizationId,
            cancellationToken);

        if (category is null)
        {
            return NotFound();
        }

        var name = model.Name.Trim();
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var duplicate = await _dbContext.MenuCategories.AnyAsync(
            candidate => candidate.OrganizationId == organizationId &&
                         candidate.Name == name &&
                         candidate.Id != category.Id,
            cancellationToken);

        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.Name), "A category with that name already exists.");
            return View(model);
        }

        category.Name = name;
        category.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        category.SortOrder = model.SortOrder;
        category.IsActive = model.IsActive;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "menu.category.updated",
            nameof(MenuCategory),
            category.Id.ToString(),
            organizationId: organizationId,
            detailsJson: AuditDetails.Serialize(new { category.Name, category.IsActive, category.SortOrder }),
            cancellationToken: cancellationToken);

        TempData["MenuSuccess"] = $"Category {category.Name} saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Menu.Manage)]
    public async Task<IActionResult> ToggleCategoryActive(Guid id, CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var category = await _dbContext.MenuCategories.FirstOrDefaultAsync(
            candidate => candidate.Id == id && candidate.OrganizationId == organizationId,
            cancellationToken);

        if (category is null)
        {
            return NotFound();
        }

        category.IsActive = !category.IsActive;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "menu.category.active",
            nameof(MenuCategory),
            category.Id.ToString(),
            organizationId: organizationId,
            detailsJson: AuditDetails.Serialize(new { category.Name, category.IsActive }),
            cancellationToken: cancellationToken);

        TempData["MenuSuccess"] = category.IsActive
            ? $"Category {category.Name} is now active."
            : $"Category {category.Name} is now hidden from the menu.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ToggleItemAsync(
        Guid id,
        Action<MenuItem> toggle,
        string auditAction,
        CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        var item = await _dbContext.MenuItems.FirstOrDefaultAsync(
            candidate => candidate.Id == id && candidate.OrganizationId == organizationId,
            cancellationToken);

        if (item is null)
        {
            return NotFound();
        }

        toggle(item);
        item.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            auditAction,
            nameof(MenuItem),
            item.Id.ToString(),
            organizationId: organizationId,
            detailsJson: AuditDetails.Serialize(new
            {
                item.Sku,
                item.IsAvailable,
                item.IsFeatured
            }),
            cancellationToken: cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCategoriesAsync(
        MenuItemEditViewModel model,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        model.Categories = await _dbContext.MenuCategories
            .Where(category => category.OrganizationId == organizationId)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new MenuCategoryOption(category.Id, category.Name))
            .ToListAsync(cancellationToken);
    }

    private static void PadModifierGroups(MenuItemEditViewModel model)
    {
        model.ModifierGroups ??= new List<ModifierGroupEditModel>();

        foreach (var group in model.ModifierGroups)
        {
            group.Options ??= new List<ModifierOptionEditModel>();
            while (group.Options.Count < 2)
            {
                group.Options.Add(new ModifierOptionEditModel { IsActive = true });
            }

            if (group.Options.Count == 0 || group.Options.Any(option => !string.IsNullOrWhiteSpace(option.Name)))
            {
                group.Options.Add(new ModifierOptionEditModel { IsActive = true });
            }
        }

        if (model.ModifierGroups.Count == 0 ||
            model.ModifierGroups.Any(group => !string.IsNullOrWhiteSpace(group.Name)))
        {
            model.ModifierGroups.Add(new ModifierGroupEditModel
            {
                MaxSelect = 1,
                SortOrder = model.ModifierGroups.Count,
                Options =
                [
                    new ModifierOptionEditModel { IsActive = true, SortOrder = 0 },
                    new ModifierOptionEditModel { IsActive = true, SortOrder = 1 }
                ]
            });
        }
    }

    private async Task<string?> TrySaveMenuImageAsync(
        MenuItemEditViewModel model,
        CancellationToken cancellationToken)
    {
        var existingPath = string.IsNullOrWhiteSpace(model.ImagePath) ? null : model.ImagePath.Trim();
        var removeRequested = model.RemoveImage;

        if (model.ImageUpload is null || model.ImageUpload.Length == 0)
        {
            return removeRequested ? null : existingPath;
        }

        var extension = Path.GetExtension(model.ImageUpload.FileName);
        if (!AllowedImageExtensions.Contains(extension))
        {
            ModelState.AddModelError(nameof(model.ImageUpload), "Use a JPG, PNG, or WEBP image.");
            return existingPath;
        }

        if (model.ImageUpload.Length > 2 * 1024 * 1024)
        {
            ModelState.AddModelError(nameof(model.ImageUpload), "Image must be 2 MB or smaller.");
            return existingPath;
        }

        var uploadFolder = Path.Combine(_environment.WebRootPath, "images", "menu");
        Directory.CreateDirectory(uploadFolder);

        var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadFolder, fileName);

        await using (var stream = System.IO.File.Create(fullPath))
        {
            await model.ImageUpload.CopyToAsync(stream, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(existingPath) &&
            existingPath.StartsWith("/images/menu/", StringComparison.OrdinalIgnoreCase))
        {
            var oldPath = Path.Combine(
                _environment.WebRootPath,
                existingPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (System.IO.File.Exists(oldPath))
            {
                System.IO.File.Delete(oldPath);
            }
        }

        return $"/images/menu/{fileName}";
    }

    private void ValidateModifierGroups(MenuItemEditViewModel model)
    {
        model.ModifierGroups ??= new List<ModifierGroupEditModel>();

        for (var groupIndex = 0; groupIndex < model.ModifierGroups.Count; groupIndex++)
        {
            var group = model.ModifierGroups[groupIndex];
            group.Options ??= new List<ModifierOptionEditModel>();
            var groupName = group.Name?.Trim() ?? string.Empty;
            var hasAnyOption = group.Options.Any(option => !string.IsNullOrWhiteSpace(option.Name));
            if (string.IsNullOrWhiteSpace(groupName))
            {
                if (hasAnyOption)
                {
                    ModelState.AddModelError($"ModifierGroups[{groupIndex}].Name", "Enter a group name or clear its options.");
                }

                continue;
            }

            if (group.IsRequired && group.MinSelect < 1)
            {
                group.MinSelect = 1;
            }

            if (group.MaxSelect > 0 && group.MaxSelect < group.MinSelect)
            {
                ModelState.AddModelError($"ModifierGroups[{groupIndex}].MaxSelect", "Max must be greater than or equal to min.");
            }

            var keptOptions = group.Options
                .Where(option => !string.IsNullOrWhiteSpace(option.Name))
                .ToList();

            if (keptOptions.Count == 0)
            {
                ModelState.AddModelError($"ModifierGroups[{groupIndex}].Name", "Add at least one option or remove this group.");
                continue;
            }

            var duplicate = keptOptions
                .GroupBy(option => option.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(candidate => candidate.Count() > 1);
            if (duplicate is not null)
            {
                ModelState.AddModelError($"ModifierGroups[{groupIndex}].Name", $"Option names must be unique in \"{groupName}\".");
            }

            var defaultCount = keptOptions.Count(option => option.IsDefault);
            if (group.MaxSelect > 0 && defaultCount > group.MaxSelect)
            {
                ModelState.AddModelError($"ModifierGroups[{groupIndex}].Name", $"\"{groupName}\" has more default options than its max selection.");
            }
        }
    }

    private static void ApplyModifierGroups(MenuItem item, List<ModifierGroupEditModel> postedGroups)
    {
        var incomingGroups = (postedGroups ?? new List<ModifierGroupEditModel>())
            .Where(group => !string.IsNullOrWhiteSpace(group.Name))
            .Select((group, groupIndex) => new
            {
                Model = group,
                Name = group.Name.Trim(),
                SortOrder = group.SortOrder == 0 ? groupIndex : group.SortOrder,
                Options = (group.Options ?? new List<ModifierOptionEditModel>())
                    .Where(option => !string.IsNullOrWhiteSpace(option.Name))
                    .Select((option, optionIndex) => new
                    {
                        Model = option,
                        Name = option.Name.Trim(),
                        SortOrder = option.SortOrder == 0 ? optionIndex : option.SortOrder
                    })
                    .ToList()
            })
            .ToList();

        var groupsToRemove = item.ModifierGroups
            .Where(group => incomingGroups.All(incoming => incoming.Model.Id != group.Id))
            .ToList();
        foreach (var group in groupsToRemove)
        {
            item.ModifierGroups.Remove(group);
        }

        foreach (var incoming in incomingGroups)
        {
            var group = item.ModifierGroups.FirstOrDefault(candidate => candidate.Id == incoming.Model.Id);
            if (group is null)
            {
                group = new MenuItemModifierGroup
                {
                    MenuItemId = item.Id,
                    Name = incoming.Name
                };
                item.ModifierGroups.Add(group);
            }

            group.Name = incoming.Name;
            group.MinSelect = incoming.Model.IsRequired && incoming.Model.MinSelect < 1 ? 1 : incoming.Model.MinSelect;
            group.MaxSelect = incoming.Model.MaxSelect < 0 ? 0 : incoming.Model.MaxSelect;
            group.IsRequired = incoming.Model.IsRequired;
            group.SortOrder = incoming.SortOrder;

            var optionsToRemove = group.Options
                .Where(option => incoming.Options.All(incomingOption => incomingOption.Model.Id != option.Id))
                .ToList();
            foreach (var option in optionsToRemove)
            {
                group.Options.Remove(option);
            }

            foreach (var incomingOption in incoming.Options)
            {
                var option = group.Options.FirstOrDefault(candidate => candidate.Id == incomingOption.Model.Id);
                if (option is null)
                {
                    option = new MenuItemModifierOption
                    {
                        GroupId = group.Id,
                        Name = incomingOption.Name
                    };
                    group.Options.Add(option);
                }

                option.Name = incomingOption.Name;
                option.PriceDelta = incomingOption.Model.PriceDelta;
                option.IsDefault = incomingOption.Model.IsDefault;
                option.IsActive = incomingOption.Model.IsActive;
                option.SortOrder = incomingOption.SortOrder;
            }
        }
    }
}
