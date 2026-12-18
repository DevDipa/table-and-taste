using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed class CurrentRestaurant
{
    public const string ActiveBranchCookieName = "tt.active_branch";

    private readonly ApplicationDbContext _dbContext;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentRestaurant(ApplicationDbContext dbContext, IHttpContextAccessor httpContextAccessor)
    {
        _dbContext = dbContext;
        _httpContextAccessor = httpContextAccessor;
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

    public async Task<Branch?> GetActiveBranchAsync(
        ClaimsPrincipal user,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var cookieValue = _httpContextAccessor.HttpContext?.Request.Cookies[ActiveBranchCookieName];
        if (Guid.TryParse(cookieValue, out var branchId) && branchId != Guid.Empty)
        {
            var selected = await _dbContext.Branches
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    branch => branch.Id == branchId && branch.OrganizationId == organizationId,
                    cancellationToken);

            if (selected is not null && CanAccessSelectedBranch(user, selected.Id))
            {
                return selected;
            }
        }

        return await GetDefaultBranchAsync(organizationId, cancellationToken);
    }

    public async Task<IReadOnlyList<Branch>> GetAccessibleBranchesAsync(
        ClaimsPrincipal user,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var branches = await _dbContext.Branches
            .AsNoTracking()
            .Where(branch => branch.OrganizationId == organizationId)
            .OrderBy(branch => branch.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        if (user.IsInRole(Roles.PlatformSuperAdmin) || user.IsInRole(Roles.RestaurantOwnerAdmin))
        {
            return branches;
        }

        var assigned = user.FindAll(AppClaimTypes.BranchId)
            .Select(claim => Guid.TryParse(claim.Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToHashSet();

        return branches.Where(branch => assigned.Contains(branch.Id)).ToList();
    }

    private static bool CanAccessSelectedBranch(ClaimsPrincipal user, Guid branchId)
    {
        if (user.IsInRole(Roles.PlatformSuperAdmin) || user.IsInRole(Roles.RestaurantOwnerAdmin))
        {
            return true;
        }

        return user.HasClaim(AppClaimTypes.BranchId, branchId.ToString());
    }
}
