using Microsoft.AspNetCore.Identity;

namespace TableAndTaste.Web.Models.Identity;

public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole()
    {
    }

    public ApplicationRole(string roleName)
        : base(roleName)
    {
    }

    public string? Description { get; set; }
    public bool IsSystemRole { get; set; }
}

