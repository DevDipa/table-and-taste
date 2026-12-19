using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Account;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Models.Identity;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Controllers;

[AllowAnonymous]
public class InvitationController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<InvitationController> _logger;

    public InvitationController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        AuditLogService auditLog,
        ILogger<InvitationController> logger)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _signInManager = signInManager;
        _auditLog = auditLog;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Accept(string? token, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            await _signInManager.SignOutAsync();
        }

        var lookup = await LoadInvitationAsync(token, cancellationToken);
        if (!lookup.IsValid)
        {
            return View("Invalid", lookup.Error);
        }

        return View(BuildModel(lookup, token!));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(
        AcceptInvitationViewModel model,
        CancellationToken cancellationToken)
    {
        var lookup = await LoadInvitationAsync(model.Token, cancellationToken);
        if (!lookup.IsValid)
        {
            return View("Invalid", lookup.Error);
        }

        var invitation = lookup.Invitation!;
        var role = lookup.Role!;
        var email = invitation.Email.Trim();

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return View("Invalid", "An account already exists for this email address. Please sign in instead.");
        }

        if (!ModelState.IsValid)
        {
            var viewModel = BuildModel(lookup, model.Token);
            viewModel.FullName = model.FullName;
            viewModel.Password = model.Password;
            viewModel.ConfirmPassword = model.ConfirmPassword;
            return View(viewModel);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = model.FullName.Trim(),
            OrganizationId = invitation.OrganizationId,
            IsActive = true,
            MustChangePassword = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            AddErrors(createResult);
            var viewModel = BuildModel(lookup, model.Token);
            viewModel.FullName = model.FullName;
            viewModel.Password = model.Password;
            viewModel.ConfirmPassword = model.ConfirmPassword;
            return View(viewModel);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, role.Name!);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            AddErrors(roleResult);
            var viewModel = BuildModel(lookup, model.Token);
            viewModel.FullName = model.FullName;
            return View(viewModel);
        }

        foreach (var invitationBranch in invitation.Branches)
        {
            _dbContext.UserBranchAssignments.Add(new UserBranchAssignment
            {
                UserId = user.Id,
                BranchId = invitationBranch.BranchId,
                AssignmentType = BranchAssignmentType.Operator,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = invitation.InvitedByUserId
            });
        }

        invitation.Status = "Accepted";
        invitation.AcceptedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "staff.invitation.accepted",
            nameof(StaffInvitation),
            invitation.Id.ToString(),
            organizationId: invitation.OrganizationId,
            detailsJson: AuditDetails.Serialize(new { userId = user.Id, role = role.Name }),
            cancellationToken: cancellationToken);

        await _signInManager.SignInAsync(user, isPersistent: false);

        _logger.LogInformation(
            "Invitation accepted and account {UserId} created for {Email}.",
            user.Id,
            email);

        TempData["StaffSuccess"] = "Your staff account is ready. Welcome to Table & Taste.";
        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    private async Task<InvitationLookup> LoadInvitationAsync(
        string? token,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return InvitationLookup.Invalid("This invitation link is invalid.");
        }

        var tokenHash = StaffInvitationTokens.Hash(token);
        var invitation = await _dbContext.StaffInvitations
            .Include(candidate => candidate.Organization)
            .Include(candidate => candidate.Branches)
                .ThenInclude(invitationBranch => invitationBranch.Branch)
            .FirstOrDefaultAsync(candidate => candidate.TokenHash == tokenHash, cancellationToken);

        if (invitation is null)
        {
            return InvitationLookup.Invalid("This invitation link is invalid.");
        }

        if (invitation.Status == "Accepted")
        {
            return InvitationLookup.Invalid("This invitation has already been used. Please sign in instead.");
        }

        if (invitation.Status != "Pending")
        {
            return InvitationLookup.Invalid("This invitation is no longer active.");
        }

        if (invitation.ExpiresAtUtc <= DateTime.UtcNow)
        {
            return InvitationLookup.Invalid("This invitation has expired. Ask your administrator for a new one.");
        }

        if (!string.Equals(invitation.Organization.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            return InvitationLookup.Invalid("This restaurant is not currently accepting new staff.");
        }

        var role = await _dbContext.Roles
            .OfType<ApplicationRole>()
            .FirstOrDefaultAsync(candidate => candidate.Id == invitation.RoleId, cancellationToken);

        if (role?.Name is null)
        {
            return InvitationLookup.Invalid("The role for this invitation no longer exists.");
        }

        return new InvitationLookup(invitation, role, null);
    }

    private static AcceptInvitationViewModel BuildModel(InvitationLookup lookup, string token)
    {
        var invitation = lookup.Invitation!;

        return new AcceptInvitationViewModel
        {
            Token = token,
            Email = invitation.Email,
            RoleName = lookup.Role!.Name!,
            BranchNames = invitation.Branches.Count > 0
                ? string.Join(", ", invitation.Branches
                    .Select(branch => branch.Branch.Name)
                    .OrderBy(name => name))
                : "All branches",
            OrganizationName = invitation.Organization.Name
        };
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private sealed record InvitationLookup(
        StaffInvitation? Invitation,
        ApplicationRole? Role,
        string? Error)
    {
        public bool IsValid => Invitation is not null && Role is not null && Error is null;

        public static InvitationLookup Invalid(string error) => new(null, null, error);
    }
}

