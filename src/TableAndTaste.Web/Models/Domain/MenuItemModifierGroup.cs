namespace TableAndTaste.Web.Models.Domain;

public class MenuItemModifierGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public int MinSelect { get; set; }
    public int MaxSelect { get; set; } = 1;
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
    public ICollection<MenuItemModifierOption> Options { get; set; } =
        new List<MenuItemModifierOption>();
}

