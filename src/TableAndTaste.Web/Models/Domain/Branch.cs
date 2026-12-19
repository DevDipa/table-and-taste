namespace TableAndTaste.Web.Models.Domain;

public class Branch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string TimeZone { get; set; } = "Asia/Kathmandu";
    public string Status { get; set; } = "Active";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<UserBranchAssignment> UserAssignments { get; set; } = new List<UserBranchAssignment>();
    public ICollection<StaffInvitationBranch> InvitationBranches { get; set; } = new List<StaffInvitationBranch>();
}

