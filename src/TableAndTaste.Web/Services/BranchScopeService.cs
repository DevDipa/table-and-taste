using System.Security.Claims;
using TableAndTaste.Web.Authorization;

namespace TableAndTaste.Web.Services;

public sealed class BranchScopeService
{
    public bool CanAccessBranch(ClaimsPrincipal user, Guid branchId)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        if (user.IsInRole(Roles.RestaurantOwnerAdmin) || user.IsInRole(Roles.RestaurantOwnerAdmin))
        {
            return true;
        }

        return user.HasClaim(AppClaimTypes.BranchId, branchId.ToString());
    }

    public IReadOnlyCollection<Guid> GetAssignedBranchIds(ClaimsPrincipal user)
    {
        return user.FindAll(AppClaimTypes.BranchId)
            .Select(claim => Guid.TryParse(claim.Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
    }

    public bool HasAnyBranchAccess(ClaimsPrincipal user)
    {
        return user.IsInRole(Roles.RestaurantOwnerAdmin)
            || user.IsInRole(Roles.RestaurantOwnerAdmin)
            || user.HasClaim(claim => claim.Type == AppClaimTypes.BranchId);
    }
}

