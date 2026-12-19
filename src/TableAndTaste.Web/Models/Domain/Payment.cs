using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public decimal Amount { get; set; }
    public decimal? CashReceived { get; set; }
    public decimal? ChangeReturned { get; set; }
    public string? Provider { get; set; }
    public string? ProviderDetail { get; set; }
    public string? TransactionReference { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? Notes { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }
    public DateTime? VoidedAtUtc { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
    public uint RowVersion { get; set; }
    public Guid ReceivedByUserId { get; set; }
    public ApplicationUser ReceivedByUser { get; set; } = null!;
    public Guid? VerifiedByUserId { get; set; }
    public ApplicationUser? VerifiedByUser { get; set; }
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}
