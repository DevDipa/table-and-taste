using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Models.Identity;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = Permissions.Organization.UsersRead)]
public class StaffController : Controller
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly AuditLogService _auditLog;
    private readonly IAuthorizationService _authorizationService;
    private readonly ILogger<StaffController> _logger;

    public StaffController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender,
        AuditLogService auditLog,
        IAuthorizationService authorizationService,
        ILogger<StaffController> logger)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _emailSender = emailSender;
        _auditLog = auditLog;
        _authorizationService = authorizationService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var organizationId = await GetOrganizationIdAsync();
        if (organizationId is null)
        {
            return Forbid();
        }

        var members = await LoadMembersAsync(organizationId.Value, cancellationToken);
        var invitations = await LoadPendingInvitationsAsync(organizationId.Value, cancellationToken);
        var canManage = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Organization.UsersManage)).Succeeded;

        return View(new StaffIndexViewModel
        {
            Members = members,
            PendingInvitations = invitations,
            BranchCount = await _dbContext.Branches.CountAsync(
                branch => branch.OrganizationId == organizationId.Value,
                cancellationToken),
            CanManage = canManage
        });
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Organization.UsersManage)]
    public async Task<IActionResult> Invite(CancellationToken cancellationToken)
    {
        var model = new InviteStaffViewModel();
        await PopulateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Organization.UsersManage)]
    public async Task<IActionResult> Invite(
        InviteStaffViewModel model,
        CancellationToken cancellationToken)
    {
        var organizationId = await GetOrganizationIdAsync();
        if (organizationId is null)
        {
            return Forbid();
        }

        var inviter = await _userManager.GetUserAsync(User);
        if (inviter is null)
        {
            return Challenge();
        }

        var email = model.Email.Trim();

        var role = await _dbContext.Roles
            .OfType<ApplicationRole>()
            .FirstOrDefaultAsync(
                candidate => candidate.Id == model.RoleId &&
                             candidate.Name != Roles.PlatformSuperAdmin,
                cancellationToken);

        if (role is null)
        {
            ModelState.AddModelError(nameof(model.RoleId), "Choose a valid role.");
        }

        var requestedBranchIds = model.BranchIds.Distinct().ToList();
        var validBranchIds = await _dbContext.Branches
            .Where(branch => branch.OrganizationId == organizationId.Value &&
                             requestedBranchIds.Contains(branch.Id))
            .Select(branch => branch.Id)
            .ToListAsync(cancellationToken);

        if (validBranchIds.Count != requestedBranchIds.Count)
        {
            ModelState.AddModelError(nameof(model.BranchIds), "Choose only branches from this restaurant.");
        }

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "A staff account already exists for this email.");
        }

        var normalizedEmail = email.ToLower();
        var hasPendingInvitation = await _dbContext.StaffInvitations.AnyAsync(
            invitation => invitation.OrganizationId == organizationId.Value &&
                          invitation.Email.ToLower() == normalizedEmail &&
                          invitation.Status == "Pending" &&
                          invitation.ExpiresAtUtc > DateTime.UtcNow,
            cancellationToken);

        if (hasPendingInvitation)
        {
            ModelState.AddModelError(nameof(model.Email), "An invitation is already pending for this email.");
        }

        if (!ModelState.IsValid || role is null)
        {
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        var token = StaffInvitationTokens.CreateToken();
        var now = DateTime.UtcNow;

        var invitation = new StaffInvitation
        {
            OrganizationId = organizationId.Value,
            Email = email,
            RoleId = role.Id,
            TokenHash = StaffInvitationTokens.Hash(token),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(InvitationLifetime),
            InvitedByUserId = inviter.Id,
            Status = "Pending"
        };

        foreach (var branchId in validBranchIds)
        {
            invitation.Branches.Add(new StaffInvitationBranch { BranchId = branchId });
        }

        _dbContext.StaffInvitations.Add(invitation);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var acceptLink = Url.Action(
            "Accept",
            "Invitation",
            new { area = string.Empty, token },
            protocol: Request.Scheme);

        if (!string.IsNullOrWhiteSpace(acceptLink))
        {
            var branchNames = await _dbContext.Branches
                .Where(branch => validBranchIds.Contains(branch.Id))
                .OrderBy(branch => branch.Name)
                .Select(branch => branch.Name)
                .ToListAsync(cancellationToken);

            await _emailSender.SendAsync(
                email,
                "You are invited to Table & Taste",
                BuildInvitationEmail(inviter.FullName, email, role.Name!, branchNames, acceptLink, invitation.ExpiresAtUtc),
                cancellationToken);
        }

        await _auditLog.LogAsync(
            HttpContext,
            "staff.invitation.sent",
            nameof(StaffInvitation),
            invitation.Id.ToString(),
            organizationId: organizationId.Value,
            detailsJson: AuditDetails.Serialize(new { email, role = role.Name }),
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Staff invitation sent to {Email} for role {Role}.",
            email,
            role.Name);

        TempData["StaffSuccess"] = $"Invitation sent to {email}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Organization.UsersManage)]
    public async Task<IActionResult> RevokeInvitation(Guid id, CancellationToken cancellationToken)
    {
        var organizationId = await GetOrganizationIdAsync();
        if (organizationId is null)
        {
            return Forbid();
        }

        var invitation = await _dbContext.StaffInvitations.FirstOrDefaultAsync(
            candidate => candidate.Id == id && candidate.OrganizationId == organizationId.Value,
            cancellationToken);

        if (invitation is null)
        {
            TempData["StaffError"] = "That invitation could not be found.";
            return RedirectToAction(nameof(Index));
        }

        if (invitation.Status != "Pending")
        {
            TempData["StaffError"] = "Only pending invitations can be revoked.";
            return RedirectToAction(nameof(Index));
        }

        invitation.Status = "Revoked";
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "staff.invitation.revoked",
            nameof(StaffInvitation),
            invitation.Id.ToString(),
            organizationId: organizationId.Value,
            cancellationToken: cancellationToken);

        TempData["StaffSuccess"] = $"Invitation for {invitation.Email} revoked.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Organization.UsersManage)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var organizationId = await GetOrganizationIdAsync();
        if (organizationId is null)
        {
            return Forbid();
        }

        var user = await FindOrganizationUserAsync(id, organizationId.Value, cancellationToken);
        if (user is null)
        {
            TempData["StaffError"] = "That staff member could not be found.";
            return RedirectToAction(nameof(Index));
        }

        if (string.Equals(user.Id.ToString(), _userManager.GetUserId(User), StringComparison.Ordinal))
        {
            TempData["StaffError"] = "You cannot deactivate your own account.";
            return RedirectToAction(nameof(Index));
        }

        if (!user.IsActive)
        {
            TempData["StaffError"] = "That staff member is already inactive.";
            return RedirectToAction(nameof(Index));
        }

        user.IsActive = false;
        user.DeactivatedAtUtc = DateTime.UtcNow;
        user.DeactivatedByUserId = Guid.TryParse(_userManager.GetUserId(User), out var actorId)
            ? actorId
            : null;

        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);

        await _auditLog.LogAsync(
            HttpContext,
            "staff.account.deactivated",
            nameof(ApplicationUser),
            user.Id.ToString(),
            organizationId: organizationId.Value,
            cancellationToken: cancellationToken);

        TempData["StaffSuccess"] = $"{user.FullName} has been deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Organization.UsersManage)]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken)
    {
        var organizationId = await GetOrganizationIdAsync();
        if (organizationId is null)
        {
            return Forbid();
        }

        var user = await FindOrganizationUserAsync(id, organizationId.Value, cancellationToken);
        if (user is null)
        {
            TempData["StaffError"] = "That staff member could not be found.";
            return RedirectToAction(nameof(Index));
        }

        if (user.IsActive)
        {
            TempData["StaffError"] = "That staff member is already active.";
            return RedirectToAction(nameof(Index));
        }

        user.IsActive = true;
        user.DeactivatedAtUtc = null;
        user.DeactivatedByUserId = null;

        await _userManager.UpdateAsync(user);

        await _auditLog.LogAsync(
            HttpContext,
            "staff.account.reactivated",
            nameof(ApplicationUser),
            user.Id.ToString(),
            organizationId: organizationId.Value,
            cancellationToken: cancellationToken);

        TempData["StaffSuccess"] = $"{user.FullName} has been reactivated.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<List<StaffMemberViewModel>> LoadMembersAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var users = await _dbContext.Users
            .Where(user => user.OrganizationId == organizationId)
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(user => user.Id).ToList();

        var rolesByUser = await (
                from userRole in _dbContext.UserRoles
                join role in _dbContext.Roles on userRole.RoleId equals role.Id
                where userIds.Contains(userRole.UserId)
                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken);

        var branchesByUser = await (
                from assignment in _dbContext.UserBranchAssignments
                join branch in _dbContext.Branches on assignment.BranchId equals branch.Id
                where userIds.Contains(assignment.UserId)
                select new { assignment.UserId, branch.Name })
            .ToListAsync(cancellationToken);

        var roleLookup = rolesByUser
            .GroupBy(entry => entry.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => entry.Name).Where(name => name is not null).ToArray());

        var branchLookup = branchesByUser
            .GroupBy(entry => entry.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => entry.Name).ToArray());

        var currentUserId = _userManager.GetUserId(User);

        return users.Select(user => new StaffMemberViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            RoleName = roleLookup.TryGetValue(user.Id, out var roles)
                ? string.Join(", ", roles)
                : "No role",
            BranchNames = branchLookup.TryGetValue(user.Id, out var branches) && branches.Length > 0
                ? string.Join(", ", branches)
                : "No branch",
            IsActive = user.IsActive,
            IsSelf = string.Equals(currentUserId, user.Id.ToString(), StringComparison.Ordinal),
            LastLoginAtUtc = user.LastLoginAtUtc,
            CreatedAtUtc = user.CreatedAtUtc
        }).ToList();
    }

    private async Task<List<PendingInvitationViewModel>> LoadPendingInvitationsAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var invitations = await _dbContext.StaffInvitations
            .Include(invitation => invitation.Branches)
                .ThenInclude(invitationBranch => invitationBranch.Branch)
            .Where(invitation => invitation.OrganizationId == organizationId &&
                                 invitation.Status == "Pending" &&
                                 invitation.ExpiresAtUtc > DateTime.UtcNow)
            .OrderBy(invitation => invitation.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var roleIds = invitations.Select(invitation => invitation.RoleId).Distinct().ToList();
        var roleNames = await _dbContext.Roles
            .Where(role => roleIds.Contains(role.Id))
            .ToDictionaryAsync(role => role.Id, role => role.Name ?? "Unknown role", cancellationToken);

        return invitations.Select(invitation => new PendingInvitationViewModel
        {
            Id = invitation.Id,
            Email = invitation.Email,
            RoleName = roleNames.TryGetValue(invitation.RoleId, out var roleName)
                ? roleName
                : "Unknown role",
            BranchNames = invitation.Branches.Count > 0
                ? string.Join(", ", invitation.Branches
                    .Select(branch => branch.Branch.Name)
                    .OrderBy(name => name))
                : "No branch",
            ExpiresAtUtc = invitation.ExpiresAtUtc
        }).ToList();
    }

    private async Task PopulateOptionsAsync(
        InviteStaffViewModel model,
        CancellationToken cancellationToken)
    {
        model.Roles = await _dbContext.Roles
            .OfType<ApplicationRole>()
            .Where(role => role.Name != Roles.PlatformSuperAdmin)
            .OrderBy(role => role.Name)
            .Select(role => new RoleOption(role.Id, role.Name!))
            .ToListAsync(cancellationToken);

        var organizationId = await GetOrganizationIdAsync();
        if (organizationId is null)
        {
            model.Branches = [];
            return;
        }

        model.Branches = await _dbContext.Branches
            .Where(branch => branch.OrganizationId == organizationId.Value)
            .OrderBy(branch => branch.Name)
            .Select(branch => new BranchOption(branch.Id, branch.Name, branch.Code))
            .ToListAsync(cancellationToken);
    }

    private async Task<ApplicationUser?> FindOrganizationUserAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Users.FirstOrDefaultAsync(
            user => user.Id == userId && user.OrganizationId == organizationId,
            cancellationToken);
    }

    private async Task<Guid?> GetOrganizationIdAsync()
    {
        if (Guid.TryParse(User.FindFirstValue(AppClaimTypes.OrganizationId), out var organizationId) &&
            organizationId != Guid.Empty)
        {
            return organizationId;
        }

        var user = await _userManager.GetUserAsync(User);
        return user?.OrganizationId;
    }

    private static string BuildInvitationEmail(
        string inviterName,
        string email,
        string roleName,
        IReadOnlyList<string> branchNames,
        string acceptLink,
        DateTime expiresAtUtc)
    {
        var encodedLink = System.Net.WebUtility.HtmlEncode(acceptLink);
        var encodedInviter = System.Net.WebUtility.HtmlEncode(inviterName);
        var encodedRole = System.Net.WebUtility.HtmlEncode(roleName);
        var branchText = branchNames.Count > 0
            ? System.Net.WebUtility.HtmlEncode(string.Join(", ", branchNames))
            : "all branches";

        return $"""
            <p>Hello,</p>
            <p>{encodedInviter} has invited you to join Table &amp; Taste as <strong>{encodedRole}</strong> for {branchText}.</p>
            <p><a href="{encodedLink}">Accept your invitation</a></p>
            <p>This invitation is for {System.Net.WebUtility.HtmlEncode(email)} and expires on {expiresAtUtc:MMMM d, yyyy} (UTC).</p>
            <p>If you were not expecting this invitation, you can ignore this email.</p>
            <p>Table &amp; Taste</p>
            """;
    }
}
