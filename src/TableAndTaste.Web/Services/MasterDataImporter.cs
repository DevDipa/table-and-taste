using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Data.MasterData;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed class MasterDataImporter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly ApplicationDbContext _dbContext;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<MasterDataImporter> _logger;

    public MasterDataImporter(
        ApplicationDbContext dbContext,
        IWebHostEnvironment environment,
        ILogger<MasterDataImporter> logger)
    {
        _dbContext = dbContext;
        _environment = environment;
        _logger = logger;
    }

    public string MasterDataPath =>
        Path.Combine(_environment.ContentRootPath, "Data", "MasterData", "master-data.json");

    public async Task<MasterDataImportResult> PreviewAsync(CancellationToken cancellationToken = default)
        => await ProcessAsync(save: false, cancellationToken);

    public async Task<MasterDataImportResult> ImportAsync(CancellationToken cancellationToken = default)
        => await ProcessAsync(save: true, cancellationToken);

    private async Task<MasterDataImportResult> ProcessAsync(
        bool save,
        CancellationToken cancellationToken)
    {
        var data = await LoadAsync(cancellationToken);

        var organization = await _dbContext.RestaurantOrganizations
            .OrderBy(candidate => candidate.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException(
                "No restaurant organization exists yet. Create the organization before importing master data.");

        var branchQuery = _dbContext.Branches
            .Where(branch => branch.OrganizationId == organization.Id);

        if (!string.IsNullOrWhiteSpace(data.BranchCode))
        {
            branchQuery = branchQuery.Where(branch => branch.Code == data.BranchCode);
        }

        var branch = await branchQuery
            .OrderBy(candidate => candidate.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var result = new MasterDataImportResult();

        foreach (var masterCategory in data.Categories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ImportCategoryAsync(organization.Id, masterCategory, result, cancellationToken);
        }

        if (data.Tables.Count > 0)
        {
            if (branch is null)
            {
                throw new InvalidOperationException(
                    "No branch exists yet. Create the branch before importing tables.");
            }

            foreach (var masterTable in data.Tables)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ImportTableAsync(branch.Id, masterTable, result, cancellationToken);
            }
        }

        if (save)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Master data imported for organization {OrganizationId}: {Summary}",
                organization.Id,
                result);
        }

        return result;
    }

    private async Task ImportCategoryAsync(
        Guid organizationId,
        MasterCategory masterCategory,
        MasterDataImportResult result,
        CancellationToken cancellationToken)
    {
        var name = masterCategory.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var category = await _dbContext.MenuCategories.FirstOrDefaultAsync(
            candidate => candidate.OrganizationId == organizationId && candidate.Name == name,
            cancellationToken);

        if (category is null)
        {
            category = new MenuCategory
            {
                OrganizationId = organizationId,
                Name = name,
                Description = masterCategory.Description,
                SortOrder = masterCategory.SortOrder
            };
            _dbContext.MenuCategories.Add(category);
            result.CategoriesCreated++;
        }
        else
        {
            category.Description = masterCategory.Description;
            category.SortOrder = masterCategory.SortOrder;
            result.CategoriesUpdated++;
        }

        foreach (var masterItem in masterCategory.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ImportItemAsync(organizationId, category, masterItem, result, cancellationToken);
        }
    }

    private async Task ImportItemAsync(
        Guid organizationId,
        MenuCategory category,
        MasterItem masterItem,
        MasterDataImportResult result,
        CancellationToken cancellationToken)
    {
        var sku = masterItem.Sku.Trim();
        if (string.IsNullOrWhiteSpace(sku))
        {
            return;
        }

        var item = await _dbContext.MenuItems
            .Include(candidate => candidate.ModifierGroups)
                .ThenInclude(group => group.Options)
            .FirstOrDefaultAsync(
                candidate => candidate.OrganizationId == organizationId && candidate.Sku == sku,
                cancellationToken);

        if (item is null)
        {
            item = new MenuItem
            {
                OrganizationId = organizationId,
                CategoryId = category.Id,
                Sku = sku,
                Name = masterItem.Name.Trim(),
                Description = masterItem.Description,
                Price = masterItem.Price,
                Cost = masterItem.Cost,
                ImagePath = masterItem.ImagePath,
                IsVegetarian = masterItem.IsVegetarian,
                IsFeatured = masterItem.IsFeatured,
                SortOrder = masterItem.SortOrder,
                IsActive = true,
                IsAvailable = true
            };
            _dbContext.MenuItems.Add(item);
            result.ItemsCreated++;
        }
        else
        {
            item.CategoryId = category.Id;
            item.Name = masterItem.Name.Trim();
            item.Description = masterItem.Description;
            item.Price = masterItem.Price;
            item.Cost = masterItem.Cost;
            item.ImagePath = masterItem.ImagePath ?? item.ImagePath;
            item.IsVegetarian = masterItem.IsVegetarian;
            item.IsFeatured = masterItem.IsFeatured;
            item.SortOrder = masterItem.SortOrder;
            item.UpdatedAtUtc = DateTime.UtcNow;
            result.ItemsUpdated++;
        }

        await ImportModifiersAsync(item, masterItem, result, cancellationToken);
    }

    private async Task ImportModifiersAsync(
        MenuItem item,
        MasterItem masterItem,
        MasterDataImportResult result,
        CancellationToken cancellationToken)
    {
        foreach (var masterGroup in masterItem.ModifierGroups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var groupName = masterGroup.Name.Trim();
            if (string.IsNullOrWhiteSpace(groupName))
            {
                continue;
            }

            var group = item.ModifierGroups.FirstOrDefault(
                candidate => string.Equals(candidate.Name, groupName, StringComparison.OrdinalIgnoreCase));

            if (group is null)
            {
                group = new MenuItemModifierGroup
                {
                    MenuItemId = item.Id,
                    Name = groupName
                };
                item.ModifierGroups.Add(group);
                result.ModifierGroupsCreated++;
            }
            else
            {
                result.ModifierGroupsUpdated++;
            }

            group.MinSelect = masterGroup.MinSelect;
            group.MaxSelect = masterGroup.MaxSelect;
            group.IsRequired = masterGroup.IsRequired;
            group.SortOrder = masterGroup.SortOrder;

            foreach (var masterOption in masterGroup.Options)
            {
                var optionName = masterOption.Name.Trim();
                if (string.IsNullOrWhiteSpace(optionName))
                {
                    continue;
                }

                var option = group.Options.FirstOrDefault(
                    candidate => string.Equals(candidate.Name, optionName, StringComparison.OrdinalIgnoreCase));

                if (option is null)
                {
                    option = new MenuItemModifierOption
                    {
                        GroupId = group.Id,
                        Name = optionName
                    };
                    group.Options.Add(option);
                }

                option.PriceDelta = masterOption.PriceDelta;
                option.IsDefault = masterOption.IsDefault;
                option.SortOrder = masterOption.SortOrder;
            }
        }
    }

    private async Task ImportTableAsync(
        Guid branchId,
        MasterTable masterTable,
        MasterDataImportResult result,
        CancellationToken cancellationToken)
    {
        var label = masterTable.Label.Trim();
        if (string.IsNullOrWhiteSpace(label))
        {
            return;
        }

        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.BranchId == branchId && candidate.Label == label,
            cancellationToken);

        if (table is null)
        {
            table = new DiningTable
            {
                BranchId = branchId,
                Label = label,
                Zone = string.IsNullOrWhiteSpace(masterTable.Zone) ? "Ground Floor" : masterTable.Zone.Trim(),
                Seats = masterTable.Seats <= 0 ? 4 : masterTable.Seats,
                Status = DiningTableStatus.Available
            };
            _dbContext.DiningTables.Add(table);
            result.TablesCreated++;
        }
        else
        {
            table.Zone = string.IsNullOrWhiteSpace(masterTable.Zone) ? table.Zone : masterTable.Zone.Trim();
            table.Seats = masterTable.Seats <= 0 ? table.Seats : masterTable.Seats;
            result.TablesUpdated++;
        }
    }

    private async Task<MasterDataFile> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(MasterDataPath))
        {
            throw new FileNotFoundException(
                "The master data file could not be found.",
                MasterDataPath);
        }

        await using var stream = File.OpenRead(MasterDataPath);
        var data = await JsonSerializer.DeserializeAsync<MasterDataFile>(
            stream,
            JsonOptions,
            cancellationToken);

        return data ?? throw new InvalidOperationException("The master data file could not be read.");
    }
}

public sealed class MasterDataImportResult
{
    public int CategoriesCreated { get; set; }
    public int CategoriesUpdated { get; set; }
    public int ItemsCreated { get; set; }
    public int ItemsUpdated { get; set; }
    public int TablesCreated { get; set; }
    public int TablesUpdated { get; set; }
    public int ModifierGroupsCreated { get; set; }
    public int ModifierGroupsUpdated { get; set; }

    public override string ToString() =>
        $"categories +{CategoriesCreated}/~{CategoriesUpdated}, " +
        $"items +{ItemsCreated}/~{ItemsUpdated}, " +
        $"tables +{TablesCreated}/~{TablesUpdated}, " +
        $"modifier groups +{ModifierGroupsCreated}/~{ModifierGroupsUpdated}";
}

