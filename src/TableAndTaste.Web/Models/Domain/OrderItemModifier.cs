namespace TableAndTaste.Web.Models.Domain;

public class OrderItemModifier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderItemId { get; set; }
    public OrderItem OrderItem { get; set; } = null!;
    public string GroupName { get; set; } = string.Empty;
    public string OptionName { get; set; } = string.Empty;
    public decimal PriceDelta { get; set; }
}

