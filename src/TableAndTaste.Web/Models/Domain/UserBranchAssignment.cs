using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class UserBranchAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public BranchAssignmentType AssignmentType { get; set; } = BranchAssignmentType.Operator;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? CreatedByUserId { get; set; }
}

