using Microsoft.AspNetCore.Identity;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public Guid? OrganizationId { get; set; }
    public RestaurantOrganization? Organization { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAtUtc { get; set; }
    public DateTime? DeactivatedAtUtc { get; set; }
    public Guid? DeactivatedByUserId { get; set; }
    public ICollection<UserBranchAssignment> BranchAssignments { get; set; } = new List<UserBranchAssignment>();
}

