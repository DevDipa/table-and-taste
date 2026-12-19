namespace TableAndTaste.Web.Models.Domain;

public class OrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid? MenuItemId { get; set; }
    public MenuItem? MenuItem { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal ModifierTotal { get; set; }
    public decimal LineTotal { get; set; }
    public OrderItemStatus Status { get; set; } = OrderItemStatus.Pending;
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public ICollection<OrderItemModifier> Modifiers { get; set; } = new List<OrderItemModifier>();
}

