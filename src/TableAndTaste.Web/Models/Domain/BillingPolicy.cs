using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class BillingPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public decimal TaxRate { get; set; }
    public decimal ServiceChargeRate { get; set; }
    public string TaxLabel { get; set; } = "Tax";
    public string ServiceChargeLabel { get; set; } = "Service charge";
    public string? PanVatNumber { get; set; }
    public string? VatOffice { get; set; }
    public string ReceiptFooter { get; set; } = "Thank you for dining with us.";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public ApplicationUser? UpdatedByUser { get; set; }
}
