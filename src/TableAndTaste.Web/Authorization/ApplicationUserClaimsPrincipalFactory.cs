using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Authorization;

public class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    private readonly ApplicationDbContext _dbContext;

    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor,
        ApplicationDbContext dbContext)
        : base(userManager, roleManager, optionsAccessor)
    {
        _dbContext = dbContext;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));
        identity.AddClaim(new Claim(
            AppClaimTypes.OrganizationId,
            user.OrganizationId?.ToString() ?? string.Empty));

        var permissionKeys = await (
            from rolePermission in _dbContext.RolePermissions
            join userRole in _dbContext.UserRoles on rolePermission.RoleId equals userRole.RoleId
            join permission in _dbContext.Permissions on rolePermission.PermissionId equals permission.Id
            where userRole.UserId == user.Id
            select permission.Key)
            .Distinct()
            .ToListAsync();

        foreach (var permissionKey in permissionKeys)
        {
            identity.AddClaim(new Claim(AppClaimTypes.Permission, permissionKey));
        }

        return identity;
    }
}
