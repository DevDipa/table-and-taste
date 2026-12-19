using System.ComponentModel.DataAnnotations;

namespace TableAndTaste.Web.Models.Admin;

public sealed class StaffIndexViewModel
{
    public IReadOnlyList<StaffMemberViewModel> Members { get; init; } = [];

    public IReadOnlyList<PendingInvitationViewModel> PendingInvitations { get; init; } = [];

    public int BranchCount { get; init; }

    public bool CanManage { get; init; }
}

public sealed class StaffMemberViewModel
{
    public Guid Id { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string RoleName { get; init; } = string.Empty;

    public string BranchNames { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public bool IsSelf { get; init; }

    public DateTime? LastLoginAtUtc { get; init; }

    public DateTime CreatedAtUtc { get; init; }
}

public sealed class PendingInvitationViewModel
{
    public Guid Id { get; init; }

    public string Email { get; init; } = string.Empty;

    public string RoleName { get; init; } = string.Empty;

    public string BranchNames { get; init; } = string.Empty;

    public DateTime ExpiresAtUtc { get; init; }
}

public sealed class InviteStaffViewModel
{
    [Required(ErrorMessage = "Enter the staff member's email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(320)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a role.")]
    [Display(Name = "Role")]
    public Guid RoleId { get; set; }

    [Display(Name = "Branches")]
    public List<Guid> BranchIds { get; set; } = [];

    public IReadOnlyList<RoleOption> Roles { get; set; } = [];

    public IReadOnlyList<BranchOption> Branches { get; set; } = [];
}

public sealed record RoleOption(Guid Id, string Name);

public sealed record BranchOption(Guid Id, string Name, string Code);

