using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class Refund
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;
    public decimal Amount { get; set; }
    public RefundMethod Method { get; set; } = RefundMethod.OriginalPayment;
    public RefundStatus Status { get; set; } = RefundStatus.Completed;
    public string Reason { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime InitiatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public Guid InitiatedByUserId { get; set; }
    public ApplicationUser InitiatedByUser { get; set; } = null!;
    public Guid? AuthorizedByUserId { get; set; }
    public ApplicationUser? AuthorizedByUser { get; set; }
}
