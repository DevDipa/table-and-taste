using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TableAndTaste.Web.Models.Account;
using TableAndTaste.Web.Models.Identity;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Controllers;

public class AccountController : Controller
{
    private const string GenericLoginError = "Invalid email or password.";
    private const string GenericResetError = "This password reset link is no longer valid.";

    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly AuditLogService _auditLog;
    private readonly CurrentRestaurant _restaurant;
    private readonly BranchScopeService _branchScope;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender,
        AuditLogService auditLog,
        CurrentRestaurant restaurant,
        BranchScopeService branchScope,
        ILogger<AccountController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _emailSender = emailSender;
        _auditLog = auditLog;
        _restaurant = restaurant;
        _branchScope = branchScope;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);

        if (user is null)
        {
            _logger.LogWarning("Sign-in failed because the email was not found.");
            await LogAuthAsync("auth.signin.failed", null, "UnknownEmail", new { email });
            ModelState.AddModelError(string.Empty, GenericLoginError);
            return View(model);
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("Sign-in blocked for inactive account {UserId}.", user.Id);
            await LogAuthAsync("auth.signin.blocked", user, "InactiveAccount", new { email });
            ModelState.AddModelError(string.Empty, GenericLoginError);
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            string reason;
            if (result.IsLockedOut)
            {
                reason = "LockedOut";
                _logger.LogWarning("Sign-in blocked because account {UserId} is locked out.", user.Id);
            }
            else if (result.IsNotAllowed)
            {
                reason = "NotAllowed";
                _logger.LogWarning("Sign-in blocked because account {UserId} is not confirmed or not allowed.", user.Id);
            }
            else
            {
                reason = "InvalidPassword";
                _logger.LogWarning("Sign-in failed because the password was invalid for account {UserId}.", user.Id);
            }

            await LogAuthAsync("auth.signin.failed", user, reason, new { email });
            ModelState.AddModelError(string.Empty, GenericLoginError);
            return View(model);
        }

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        await LogAuthAsync("auth.signin.succeeded", user, "Success", new { email });
        _logger.LogInformation("Account {UserId} signed in.", user.Id);
        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var user = await _userManager.GetUserAsync(User);
        await _signInManager.SignOutAsync();

        if (user is not null)
        {
            await LogAuthAsync("auth.signout", user, "Success", new { });
        }

        _logger.LogInformation("Account signed out.");
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchBranch(
        Guid branchId,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null || !_branchScope.CanAccessBranch(User, branchId))
        {
            return Forbid();
        }

        var branch = await _restaurant.GetAccessibleBranchesAsync(User, organizationId.Value, cancellationToken);
        if (!branch.Any(candidate => candidate.Id == branchId))
        {
            return Forbid();
        }

        Response.Cookies.Append(
            CurrentRestaurant.ActiveBranchCookieName,
            branchId.ToString(),
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(30),
                IsEssential = true
            });

        await _auditLog.LogAsync(
            HttpContext,
            "staff.branch.switched",
            "Branch",
            branchId.ToString(),
            outcome: "Success",
            organizationId: organizationId,
            detailsJson: AuditDetails.Serialize(new { branchId }));

        TempData["StaffSuccess"] = "Active branch updated.";
        return RedirectToLocal(returnUrl);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;

        if (User.Identity?.IsAuthenticated == true)
        {
            await _auditLog.LogAsync(
                HttpContext,
                "auth.access.denied",
                "MvcRequest",
                null,
                detailsJson: AuditDetails.Serialize(new
                {
                    path = Request.Path.Value,
                    method = Request.Method
                }));
        }

        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && user.IsActive && user.EmailConfirmed && !string.IsNullOrWhiteSpace(user.Email))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetLink = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { email = user.Email, token },
                protocol: Request.Scheme);

            if (!string.IsNullOrWhiteSpace(resetLink))
            {
                await _emailSender.SendAsync(
                    user.Email,
                    "Reset your Table & Taste password",
                    BuildResetEmail(resetLink),
                    cancellationToken);
            }

            await LogAuthAsync("auth.password.reset.requested", user, "Success", new { });
        }

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            return BadRequest("A valid password reset link is required.");
        }

        return View(new ResetPasswordViewModel { Email = email, Token = token });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, GenericResetError);
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        await LogAuthAsync("auth.password.reset.completed", user, "Success", new { });
        _logger.LogInformation("Password reset completed for account {UserId}.", user.Id);
        return RedirectToAction(nameof(ResetPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPasswordConfirmation()
    {
        return View();
    }

    [HttpGet]
    [Authorize]
    public IActionResult ChangePassword(string? returnUrl = null)
    {
        return View(new ChangePasswordViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _userManager.ChangePasswordAsync(
            user,
            model.CurrentPassword,
            model.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        user.MustChangePassword = false;
        await _userManager.UpdateAsync(user);

        await _signInManager.RefreshSignInAsync(user);
        await LogAuthAsync("auth.password.changed", user, "Success", new { });
        _logger.LogInformation("Password changed for account {UserId}.", user.Id);

        TempData["StaffSuccess"] = "Your password has been updated.";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    private async Task LogAuthAsync(
        string action,
        ApplicationUser? user,
        string reason,
        object details)
    {
        var outcome = action.EndsWith(".failed", StringComparison.Ordinal) ||
                      action.EndsWith(".blocked", StringComparison.Ordinal)
            ? "Failure"
            : "Success";

        await _auditLog.LogAsync(
            HttpContext,
            action,
            nameof(ApplicationUser),
            user?.Id.ToString(),
            outcome: outcome,
            organizationId: user?.OrganizationId,
            detailsJson: AuditDetails.Serialize(new { reason, details }));
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    private static string BuildResetEmail(string resetLink)
    {
        return $"""
            <p>Hello,</p>
            <p>A password reset was requested for your Table &amp; Taste staff account.</p>
            <p><a href="{System.Net.WebUtility.HtmlEncode(resetLink)}">Reset your password</a></p>
            <p>If you did not request this, you can ignore this email.</p>
            <p>Table &amp; Taste</p>
            """;
    }
}
