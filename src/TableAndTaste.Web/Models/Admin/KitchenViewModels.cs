using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Admin;

public class KitchenBoardViewModel
{
    public List<KitchenItemViewModel> NewItems { get; set; } = new();
    public List<KitchenItemViewModel> PreparingItems { get; set; } = new();
    public List<KitchenItemViewModel> ReadyItems { get; set; } = new();
    public bool CanUpdate { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string GeneratedLocal { get; set; } = string.Empty;
    public int TotalActive => NewItems.Count + PreparingItems.Count + ReadyItems.Count;
}

public class KitchenItemViewModel
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public int OrderNumber { get; set; }
    public string? TableLabel { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string? Notes { get; set; }
    public List<string> Modifiers { get; set; } = new();
    public OrderItemStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string AgeLabel { get; set; } = string.Empty;
}

