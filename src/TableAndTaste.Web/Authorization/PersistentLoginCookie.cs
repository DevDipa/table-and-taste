using Microsoft.AspNetCore.Authentication.Cookies;

namespace TableAndTaste.Web.Authorization;

public static class PersistentLoginCookie
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    public static Task ApplyLifetimeAsync(CookieSigningInContext context)
    {
        if (context.Properties.IsPersistent)
        {
            var issuedUtc = context.Properties.IssuedUtc ?? TimeProvider.System.GetUtcNow();
            context.Properties.IssuedUtc = issuedUtc;
            context.Properties.ExpiresUtc = issuedUtc.Add(Lifetime);
        }

        return Task.CompletedTask;
    }
}

