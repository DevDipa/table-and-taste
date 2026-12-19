namespace TableAndTaste.Web.Models.Domain;

public class BillLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public Guid? OrderItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal ModifierTotal { get; set; }
    public string? ModifierDetails { get; set; }
    public string? Notes { get; set; }
    public decimal LineTotal { get; set; }
}
