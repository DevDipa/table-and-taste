using System.Security.Claims;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed class StaffWorkspace
{
    private readonly CurrentRestaurant _restaurant;
    private readonly BranchScopeService _branchScope;

    public StaffWorkspace(CurrentRestaurant restaurant, BranchScopeService branchScope)
    {
        _restaurant = restaurant;
        _branchScope = branchScope;
    }

    public async Task<Workspace?> ResolveAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var organization = await _restaurant.GetOrganizationAsync(user, cancellationToken);
        if (organization is null)
        {
            return null;
        }

        var branch = await _restaurant.GetActiveBranchAsync(user, organization.Id, cancellationToken);
        if (branch is null || !_branchScope.CanAccessBranch(user, branch.Id))
        {
            return null;
        }

        return new Workspace(organization, branch);
    }

    public sealed record Workspace(RestaurantOrganization Organization, Branch Branch);
}

