using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TableAndTaste.Web.Authorization;

namespace TableAndTaste.Web.Filters;

public sealed class MustChangePasswordFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;

        if (httpContext.User.Identity?.IsAuthenticated == true &&
            httpContext.User.HasClaim(AppClaimTypes.MustChangePassword, "true") &&
            !IsExempt(context))
        {
            var returnUrl = httpContext.Request.Path + httpContext.Request.QueryString;
            context.Result = new RedirectToActionResult(
                "ChangePassword",
                "Account",
                new { area = string.Empty, returnUrl = returnUrl.ToString() });
            return;
        }

        await next();
    }

    private static bool IsExempt(ActionExecutingContext context)
    {
        var controller = context.RouteData.Values["controller"]?.ToString();
        var action = context.RouteData.Values["action"]?.ToString();

        if (!string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.Equals(action, "ChangePassword", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "Logout", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "SwitchBranch", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "AccessDenied", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "Login", StringComparison.OrdinalIgnoreCase);
    }
}

