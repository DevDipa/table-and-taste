namespace TableAndTaste.Web.Models.Domain;

public class MenuItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public Guid CategoryId { get; set; }
    public MenuCategory Category { get; set; } = null!;
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal? Cost { get; set; }
    public string? ImagePath { get; set; }
    public bool IsVegetarian { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsAvailable { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public ICollection<MenuItemModifierGroup> ModifierGroups { get; set; } =
        new List<MenuItemModifierGroup>();
}

