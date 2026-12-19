using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class StaffInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public string Email { get; set; } = string.Empty;
    public Guid RoleId { get; set; }
    public ApplicationRole Role { get; set; } = null!;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? AcceptedAtUtc { get; set; }
    public Guid InvitedByUserId { get; set; }
    public ApplicationUser InvitedByUser { get; set; } = null!;
    public string Status { get; set; } = "Pending";
    public ICollection<StaffInvitationBranch> Branches { get; set; } = new List<StaffInvitationBranch>();
}

