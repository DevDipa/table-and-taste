namespace TableAndTaste.Web.Models.Domain;

public class MenuItemModifierOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public MenuItemModifierGroup Group { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public decimal PriceDelta { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

