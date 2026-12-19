using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Models.Account;

namespace TableAndTaste.Tests;

public sealed class PasswordRulesTests
{
    [Theory]
    [InlineData("Abc1!", false)]
    [InlineData("Abc1!x", true)]
    public void PasswordFields_UseSixCharacterMinimum(string password, bool expected)
    {
        AssertPasswordValid(new AcceptInvitationViewModel(), nameof(AcceptInvitationViewModel.Password), password, expected);
        AssertPasswordValid(new ChangePasswordViewModel(), nameof(ChangePasswordViewModel.NewPassword), password, expected);
        AssertPasswordValid(new ResetPasswordViewModel(), nameof(ResetPasswordViewModel.Password), password, expected);
    }

    private static void AssertPasswordValid(object model, string propertyName, string password, bool expected)
    {
        var context = new ValidationContext(model) { MemberName = propertyName };
        var result = Validator.TryValidateProperty(password, context, []);
        Assert.Equal(expected, result);
    }
}

public sealed class PersistentLoginCookieTests
{
    [Fact]
    public async Task ApplyLifetimeAsync_ExtendsRememberMeSession()
    {
        var issuedUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var properties = CreateProperties(issuedUtc, isPersistent: true);
        var context = CreateContext(properties);

        await PersistentLoginCookie.ApplyLifetimeAsync(context);

        Assert.Equal(issuedUtc.Add(PersistentLoginCookie.Lifetime), properties.ExpiresUtc);
    }

    [Fact]
    public async Task ApplyLifetimeAsync_LeavesNormalSessionUnchanged()
    {
        var issuedUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var properties = CreateProperties(issuedUtc, isPersistent: false);
        var context = CreateContext(properties);
        var originalExpiry = properties.ExpiresUtc;

        await PersistentLoginCookie.ApplyLifetimeAsync(context);

        Assert.Equal(originalExpiry, properties.ExpiresUtc);
    }

    private static AuthenticationProperties CreateProperties(DateTimeOffset issuedUtc, bool isPersistent)
    {
        return new AuthenticationProperties
        {
            IsPersistent = isPersistent,
            IssuedUtc = issuedUtc,
            ExpiresUtc = issuedUtc.AddMinutes(60)
        };
    }

    private static CookieSigningInContext CreateContext(AuthenticationProperties properties)
    {
        var httpContext = new DefaultHttpContext();
        var scheme = new AuthenticationScheme("Test", "Test", typeof(CookieAuthenticationHandler));
        var principal = new ClaimsPrincipal();
        return new CookieSigningInContext(
            httpContext,
            scheme,
            new CookieAuthenticationOptions(),
            principal,
            properties,
            new CookieOptions());
    }
}
