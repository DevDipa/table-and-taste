using System.Security.Claims;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed class AuditLogService
{
    private readonly ApplicationDbContext _dbContext;

    public AuditLogService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task LogAsync(
        HttpContext httpContext,
        string action,
        string entityType,
        string? entityId,
        string outcome = "Success",
        Guid? organizationId = null,
        Guid? branchId = null,
        string? detailsJson = null,
        CancellationToken cancellationToken = default)
    {
        StageLog(
            httpContext,
            action,
            entityType,
            entityId,
            outcome,
            organizationId,
            branchId,
            detailsJson);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public void StageLog(
        HttpContext httpContext,
        string action,
        string entityType,
        string? entityId,
        string outcome = "Success",
        Guid? organizationId = null,
        Guid? branchId = null,
        string? detailsJson = null)
    {
        _dbContext.AuditLogs.Add(new AuditLog
        {
            OccurredAtUtc = DateTime.UtcNow,
            ActorUserId = GetUserId(httpContext),
            OrganizationId = organizationId,
            BranchId = branchId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Truncate(httpContext.Request.Headers.UserAgent.ToString(), 512),
            Outcome = outcome,
            DetailsJson = detailsJson
        });
    }

    private static Guid? GetUserId(HttpContext httpContext)
    {
        var value = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}

