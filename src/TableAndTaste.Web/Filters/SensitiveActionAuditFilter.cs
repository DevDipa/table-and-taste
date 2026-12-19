using Microsoft.AspNetCore.Mvc.Filters;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Filters;

public sealed class SensitiveActionAuditFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get,
        HttpMethods.Head,
        HttpMethods.Options
    };

    private readonly AuditLogService _auditLog;
    private readonly ILogger<SensitiveActionAuditFilter> _logger;

    public SensitiveActionAuditFilter(
        AuditLogService auditLog,
        ILogger<SensitiveActionAuditFilter> logger)
    {
        _auditLog = auditLog;
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        ActionExecutedContext executed;
        try
        {
            executed = await next();
        }
        catch
        {
            await TryAuditAsync(context, "Failure");
            throw;
        }

        await TryAuditAsync(context, executed.Exception is null ? "Success" : "Failure");
    }

    private async Task TryAuditAsync(ActionExecutingContext context, string outcome)
    {
        var httpContext = context.HttpContext;

        if (httpContext.User.Identity?.IsAuthenticated != true ||
            !httpContext.User.IsInRole(Roles.RestaurantOwnerAdmin) ||
            SafeMethods.Contains(httpContext.Request.Method))
        {
            return;
        }

        try
        {
            context.ActionDescriptor.RouteValues.TryGetValue("controller", out var controller);
            context.ActionDescriptor.RouteValues.TryGetValue("action", out var action);

            await _auditLog.LogAsync(
                httpContext,
                "platform.action",
                "MvcAction",
                context.ActionDescriptor.Id,
                outcome: outcome,
                detailsJson: AuditDetails.Serialize(new
                {
                    controller,
                    action,
                    method = httpContext.Request.Method,
                    path = httpContext.Request.Path.Value
                }),
                cancellationToken: CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not write the platform action audit record.");
        }
    }
}

