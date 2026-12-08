using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed class CurrentRestaurant
{
    private readonly ApplicationDbContext _dbContext;

    public CurrentRestaurant(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Guid? GetOrganizationId(ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(AppClaimTypes.OrganizationId);
        return Guid.TryParse(value, out var organizationId) && organizationId != Guid.Empty
            ? organizationId
            : null;
    }

    public async Task<Guid?> ResolveOrganizationIdAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId(user);
        if (organizationId is not null)
        {
            return organizationId;
        }

        if (user.IsInRole(Roles.PlatformSuperAdmin))
        {
            return await _dbContext.RestaurantOrganizations
                .OrderBy(organization => organization.CreatedAtUtc)
                .Select(organization => (Guid?)organization.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return null;
    }

    public async Task<RestaurantOrganization?> GetOrganizationAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var organizationId = await ResolveOrganizationIdAsync(user, cancellationToken);
        if (organizationId is null)
        {
            return null;
        }

        return await _dbContext.RestaurantOrganizations
            .AsNoTracking()
            .FirstOrDefaultAsync(organization => organization.Id == organizationId, cancellationToken);
    }

    public async Task<Branch?> GetDefaultBranchAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Branches
            .AsNoTracking()
            .Where(branch => branch.OrganizationId == organizationId)
            .OrderBy(branch => branch.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
