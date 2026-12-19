namespace TableAndTaste.Web.Data.MasterData;

public sealed class MasterDataFile
{
    public string? BranchCode { get; set; }
    public List<MasterCategory> Categories { get; set; } = new();
    public List<MasterIngredient> Ingredients { get; set; } = new();
    public List<MasterTable> Tables { get; set; } = new();
}

public sealed class MasterCategory
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public List<MasterItem> Items { get; set; } = new();
}

public sealed class MasterItem
{
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal? Cost { get; set; }
    public string? ImagePath { get; set; }
    public bool IsVegetarian { get; set; }
    public bool IsFeatured { get; set; }
    public int SortOrder { get; set; }
    public List<MasterModifierGroup> ModifierGroups { get; set; } = new();
}

public sealed class MasterModifierGroup
{
    public string Name { get; set; } = string.Empty;
    public int MinSelect { get; set; }
    public int MaxSelect { get; set; } = 1;
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
    public List<MasterModifierOption> Options { get; set; } = new();
}

public sealed class MasterModifierOption
{
    public string Name { get; set; } = string.Empty;
    public decimal PriceDelta { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
}

public sealed class MasterIngredient
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = "kg";
    public decimal OpeningStock { get; set; }
    public decimal ReorderLevel { get; set; }
    public decimal CostPerUnit { get; set; }
    public string? Category { get; set; }
}

public sealed class MasterTable
{
    public string Label { get; set; } = string.Empty;
    public string Zone { get; set; } = "Ground Floor";
    public int Seats { get; set; } = 4;
}

