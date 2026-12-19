using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class Bill
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int Sequence { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public BillStatus Status { get; set; } = BillStatus.Open;
    public string Currency { get; set; } = "NPR";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxRate { get; set; }
    public string TaxLabel { get; set; } = "Tax";
    public decimal TaxAmount { get; set; }
    public decimal ServiceCharge { get; set; }
    public string ServiceChargeLabel { get; set; } = "Service charge";
    public decimal GrandTotal { get; set; }
    public uint RowVersion { get; set; }
    public string? PanVatNumber { get; set; }
    public string? VatOffice { get; set; }
    public string ReceiptFooter { get; set; } = "Thank you for dining with us.";
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? IssuedAtUtc { get; set; }
    public DateTime? SettledAtUtc { get; set; }
    public DateTime? VoidedAtUtc { get; set; }
    public string? VoidReason { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public ApplicationUser CreatedByUser { get; set; } = null!;
    public Guid? SettledByUserId { get; set; }
    public ApplicationUser? SettledByUser { get; set; }
    public Guid? VoidedByUserId { get; set; }
    public ApplicationUser? VoidedByUser { get; set; }
    public ICollection<BillLine> Lines { get; set; } = new List<BillLine>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}
