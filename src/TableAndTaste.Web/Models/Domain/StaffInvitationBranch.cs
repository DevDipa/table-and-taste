namespace TableAndTaste.Web.Models.Domain;

public class StaffInvitationBranch
{
    public Guid StaffInvitationId { get; set; }
    public StaffInvitation StaffInvitation { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
}

