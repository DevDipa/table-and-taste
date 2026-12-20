using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Data;

public static class DbSeeder
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        if (environment.IsDevelopment())
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        await SeedRolesAsync(scope.ServiceProvider, logger, cancellationToken);
        await SeedPermissionsAsync(dbContext, cancellationToken);
        await EnsureFoundationAsync(dbContext, configuration, logger, cancellationToken);

        if (environment.IsDevelopment())
        {
            await SeedDevelopmentOwnerAsync(scope.ServiceProvider, dbContext, configuration, logger, cancellationToken);
        }
    }

    private static async Task SeedRolesAsync(IServiceProvider services, ILogger logger, CancellationToken cancellationToken)
    {
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var definition in Roles.All)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var role = await roleManager.FindByNameAsync(definition.Name);
            if (role is null)
            {
                role = new ApplicationRole(definition.Name) { Description = definition.Description, IsSystemRole = true };
                var createResult = await roleManager.CreateAsync(role);
                if (!createResult.Succeeded)
                    throw new InvalidOperationException($"Could not create role '{definition.Name}': {DescribeErrors(createResult)}");
                logger.LogInformation("Created system role {Role}.", definition.Name);
                continue;
            }

            var requiresUpdate = false;
            if (!string.Equals(role.Description, definition.Description, StringComparison.Ordinal)) { role.Description = definition.Description; requiresUpdate = true; }
            if (!role.IsSystemRole) { role.IsSystemRole = true; requiresUpdate = true; }
            if (!requiresUpdate) continue;
            var updateResult = await roleManager.UpdateAsync(role);
            if (!updateResult.Succeeded)
                throw new InvalidOperationException($"Could not update role '{definition.Name}': {DescribeErrors(updateResult)}");
        }
    }

    private static async Task SeedPermissionsAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var existingPermissions = await dbContext.Permissions.ToListAsync(cancellationToken);
        var permissionsByKey = existingPermissions.ToDictionary(permission => permission.Key, StringComparer.Ordinal);

        foreach (var definition in Permissions.All)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!permissionsByKey.TryGetValue(definition.Key, out var permission))
            {
                permission = new Permission { Key = definition.Key, Module = definition.Module, Description = definition.Description };
                dbContext.Permissions.Add(permission);
                permissionsByKey[definition.Key] = permission;
                continue;
            }
            if (!string.Equals(permission.Module, definition.Module, StringComparison.Ordinal)) permission.Module = definition.Module;
            if (!string.Equals(permission.Description, definition.Description, StringComparison.Ordinal)) permission.Description = definition.Description;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var rolesByName = (await dbContext.Roles.OfType<ApplicationRole>().ToListAsync(cancellationToken))
            .ToDictionary(role => role.Name!, StringComparer.Ordinal);
        var existingRolePermissions = await dbContext.RolePermissions.ToListAsync(cancellationToken);
        var existingPairs = existingRolePermissions.Select(rp => (rp.RoleId, rp.PermissionId)).ToHashSet();
        var desiredPairs = new HashSet<(Guid RoleId, Guid PermissionId)>();

        foreach (var (roleName, permissionKeys) in RolePermissionMap.All)
        {
            if (!rolesByName.TryGetValue(roleName, out var role))
                throw new InvalidOperationException($"Role '{roleName}' is required by the permission map but does not exist.");
            foreach (var permissionKey in permissionKeys)
            {
                if (!permissionsByKey.TryGetValue(permissionKey, out var permission))
                    throw new InvalidOperationException($"Permission '{permissionKey}' is required by role '{roleName}' but is not defined.");
                var pair = (role.Id, permission.Id);
                desiredPairs.Add(pair);
                if (!existingPairs.Contains(pair))
                    dbContext.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
            }
        }

        var systemRoleIds = rolesByName.Values.Where(role => role.IsSystemRole).Select(role => role.Id).ToHashSet();
        foreach (var rolePermission in existingRolePermissions)
        {
            var pair = (rolePermission.RoleId, rolePermission.PermissionId);
            if (systemRoleIds.Contains(rolePermission.RoleId) && !desiredPairs.Contains(pair))
                dbContext.RolePermissions.Remove(rolePermission);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureFoundationAsync(ApplicationDbContext dbContext, IConfiguration configuration, ILogger logger, CancellationToken cancellationToken)
    {
        var organizationName = configuration["Bootstrap:OrganizationName"] ?? "Table & Taste";
        var brandName = configuration["Bootstrap:BrandName"] ?? "Table & Taste";

        var organization = await dbContext.RestaurantOrganizations.OrderBy(candidate => candidate.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (organization is null)
        {
            organization = new RestaurantOrganization
            {
                Name = organizationName,
                LegalName = organizationName,
                BrandName = brandName,
                Address = "Mechi Highway, Birtamode-05, Jhapa 57204, Nepal",
                Phone = "9749211035",
                Email = "tableandtaste.local@gmail.com",
                Currency = "NPR",
                TimeZone = "Asia/Kathmandu",
                Status = "Active"
            };
            dbContext.RestaurantOrganizations.Add(organization);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Created restaurant organization {Name}.", organization.Name);
        }
        else
        {
            organization.Name = string.IsNullOrWhiteSpace(organization.Name) ? organizationName : organization.Name;
            organization.LegalName ??= organizationName;
            organization.BrandName = string.IsNullOrWhiteSpace(organization.BrandName) ? brandName : organization.BrandName;
            organization.Address ??= "Mechi Highway, Birtamode-05, Jhapa 57204, Nepal";
            organization.Phone ??= "9749211035";
            organization.Email ??= "tableandtaste.local@gmail.com";
            organization.Currency = string.IsNullOrWhiteSpace(organization.Currency) ? "NPR" : organization.Currency;
            organization.TimeZone = string.IsNullOrWhiteSpace(organization.TimeZone) ? "Asia/Kathmandu" : organization.TimeZone;
            organization.Status = string.IsNullOrWhiteSpace(organization.Status) ? "Active" : organization.Status;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var desiredBranches = new (string Name, string Code)[]
        {
            ("Birtamode", "BTT-01"),
            ("Kakkarvitta", "BTT-02"),
            ("Laxmipur", "BTT-03"),
            ("Mangalbare", "BTT-04")
        };

        var existingBranches = await dbContext.Branches.Where(candidate => candidate.OrganizationId == organization.Id).ToListAsync(cancellationToken);
        foreach (var desired in desiredBranches)
        {
            var branch = existingBranches.FirstOrDefault(candidate =>
                string.Equals(candidate.Code, desired.Code, StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate.Name, desired.Name, StringComparison.OrdinalIgnoreCase));
            if (branch is null)
            {
                dbContext.Branches.Add(new Branch
                {
                    OrganizationId = organization.Id,
                    Name = desired.Name,
                    Code = desired.Code,
                    Address = desired.Name == "Birtamode" ? "Mechi Highway, Birtamode-05, Jhapa 57204, Nepal" : null,
                    TimeZone = "Asia/Kathmandu",
                    Status = "Active"
                });
                logger.LogInformation("Created branch {Code} ({Name}).", desired.Code, desired.Name);
            }
            else
            {
                branch.Name = desired.Name;
                branch.Code = desired.Code;
                branch.Status = string.IsNullOrWhiteSpace(branch.Status) ? "Active" : branch.Status;
            }
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        var billingPolicy = await dbContext.BillingPolicies
            .FirstOrDefaultAsync(policy => policy.OrganizationId == organization.Id, cancellationToken);
        if (billingPolicy is null)
        {
            dbContext.BillingPolicies.Add(new BillingPolicy
            {
                OrganizationId = organization.Id,
                TaxRate = 0m,
                ServiceChargeRate = 0m,
                TaxLabel = string.Empty,
                ServiceChargeLabel = string.Empty,
                PanVatNumber = null,
                VatOffice = null,
                ReceiptFooter = "Thank you for dining with us.",
                IsActive = true
            });
        }
        else
        {
            billingPolicy.IsActive = true;
            billingPolicy.TaxRate = 0m;
            billingPolicy.ServiceChargeRate = 0m;
            billingPolicy.TaxLabel = string.Empty;
            billingPolicy.ServiceChargeLabel = string.Empty;
            billingPolicy.PanVatNumber = null;
            billingPolicy.VatOffice = null;
            billingPolicy.ReceiptFooter = string.IsNullOrWhiteSpace(billingPolicy.ReceiptFooter)
                ? "Thank you for dining with us."
                : billingPolicy.ReceiptFooter;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedDevelopmentOwnerAsync(IServiceProvider services, ApplicationDbContext dbContext, IConfiguration configuration, ILogger logger, CancellationToken cancellationToken)
    {
        var email = configuration["Bootstrap:OwnerEmail"];
        var password = configuration["Bootstrap:OwnerPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("Development bootstrap owner is not configured. Set Bootstrap:OwnerEmail and Bootstrap:OwnerPassword with user-secrets to create it.");
            return;
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
       
        var existingUser = await userManager.FindByEmailAsync(email.Trim());

        if (existingUser is not null)
        {
            // Ensure existing bootstrap owner has Owner role.
            if (!await userManager.IsInRoleAsync(existingUser, Roles.RestaurantOwnerAdmin))
            {
                var addRole = await userManager.AddToRoleAsync(
                    existingUser,
                    Roles.RestaurantOwnerAdmin);

                if (!addRole.Succeeded)
                {
                    logger.LogError(
                        "Could not assign Owner role to existing bootstrap user: {Errors}",
                        DescribeErrors(addRole));
                }
            }

            // Reset password for the existing development bootstrap owner.
            var resetToken = await userManager.GeneratePasswordResetTokenAsync(existingUser);

            var resetResult = await userManager.ResetPasswordAsync(
                existingUser,
                resetToken,
                password);

            if (!resetResult.Succeeded)
            {
                logger.LogError(
                    "Could not reset development bootstrap owner password: {Errors}",
                    DescribeErrors(resetResult));
            }
            else
            {
                logger.LogInformation(
                    "Development bootstrap owner password was reset successfully.");
            }

            return;
        }


        var organization = await dbContext.RestaurantOrganizations.OrderBy(candidate => candidate.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (organization is null)
        {
            logger.LogWarning("No organization exists; cannot create bootstrap owner.");
            return;
        }

        var ownerFullName = configuration["Bootstrap:OwnerFullName"] ?? "Table & Taste Owner";
        var owner = new ApplicationUser
        {
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            FullName = ownerFullName,
            OrganizationId = organization.Id,
            IsActive = true,
            MustChangePassword = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await userManager.CreateAsync(owner, password);
        if (!createResult.Succeeded)
        {
            logger.LogError("Development bootstrap owner could not be created: {Errors}", DescribeErrors(createResult));
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(owner, Roles.RestaurantOwnerAdmin);
        if (!roleResult.Succeeded)
        {
            logger.LogError("Development bootstrap owner role could not be assigned: {Errors}", DescribeErrors(roleResult));
            return;
        }

        logger.LogInformation("Development bootstrap owner was created.");
    }

    private static string DescribeErrors(IdentityResult result) => string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
}

