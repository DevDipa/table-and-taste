using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class ServiceRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid? DiningTableId { get; set; }
    public DiningTable? DiningTable { get; set; }
    public Guid? OrderId { get; set; }
    public Order? Order { get; set; }
    public ServiceRequestType Type { get; set; } = ServiceRequestType.CallWaiter;
    public ServiceRequestStatus Status { get; set; } = ServiceRequestStatus.Open;
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? AcknowledgedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public ApplicationUser? ResolvedByUser { get; set; }
}

