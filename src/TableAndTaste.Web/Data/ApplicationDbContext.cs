using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<RestaurantOrganization> RestaurantOrganizations => Set<RestaurantOrganization>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<UserBranchAssignment> UserBranchAssignments => Set<UserBranchAssignment>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<StaffInvitation> StaffInvitations => Set<StaffInvitation>();
    public DbSet<StaffInvitationBranch> StaffInvitationBranches => Set<StaffInvitationBranch>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.FullName).HasMaxLength(200).IsRequired();
            entity.HasIndex(user => user.OrganizationId);
            entity.HasOne(user => user.Organization)
                .WithMany(organization => organization.Users)
                .HasForeignKey(user => user.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ApplicationRole>(entity =>
        {
            entity.Property(role => role.Description).HasMaxLength(400);
        });

        builder.Entity<RestaurantOrganization>(entity =>
        {
            entity.Property(organization => organization.Name).HasMaxLength(200).IsRequired();
            entity.Property(organization => organization.LegalName).HasMaxLength(200);
            entity.Property(organization => organization.TimeZone).HasMaxLength(100).IsRequired();
            entity.Property(organization => organization.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(organization => organization.Name).IsUnique();
        });

        builder.Entity<Branch>(entity =>
        {
            entity.Property(branch => branch.Name).HasMaxLength(200).IsRequired();
            entity.Property(branch => branch.Code).HasMaxLength(32).IsRequired();
            entity.Property(branch => branch.Address).HasMaxLength(400);
            entity.Property(branch => branch.TimeZone).HasMaxLength(100).IsRequired();
            entity.Property(branch => branch.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(branch => new { branch.OrganizationId, branch.Code }).IsUnique();
            entity.HasOne(branch => branch.Organization)
                .WithMany(organization => organization.Branches)
                .HasForeignKey(branch => branch.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserBranchAssignment>(entity =>
        {
            entity.HasIndex(assignment => new { assignment.UserId, assignment.BranchId }).IsUnique();
            entity.HasOne(assignment => assignment.User)
                .WithMany(user => user.BranchAssignments)
                .HasForeignKey(assignment => assignment.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(assignment => assignment.Branch)
                .WithMany(branch => branch.UserAssignments)
                .HasForeignKey(assignment => assignment.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Permission>(entity =>
        {
            entity.Property(permission => permission.Key).HasMaxLength(150).IsRequired();
            entity.Property(permission => permission.Module).HasMaxLength(100).IsRequired();
            entity.Property(permission => permission.Description).HasMaxLength(400).IsRequired();
            entity.HasIndex(permission => permission.Key).IsUnique();
        });

        builder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(rolePermission => new { rolePermission.RoleId, rolePermission.PermissionId });
            entity.HasOne(rolePermission => rolePermission.Role)
                .WithMany()
                .HasForeignKey(rolePermission => rolePermission.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(rolePermission => rolePermission.Permission)
                .WithMany(permission => permission.RolePermissions)
                .HasForeignKey(rolePermission => rolePermission.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StaffInvitation>(entity =>
        {
            entity.Property(invitation => invitation.Email).HasMaxLength(320).IsRequired();
            entity.Property(invitation => invitation.TokenHash).HasMaxLength(128).IsRequired();
            entity.Property(invitation => invitation.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(invitation => invitation.TokenHash).IsUnique();
            entity.HasIndex(invitation => invitation.Email);
            entity.HasOne(invitation => invitation.Organization)
                .WithMany(organization => organization.StaffInvitations)
                .HasForeignKey(invitation => invitation.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StaffInvitationBranch>(entity =>
        {
            entity.HasKey(invitationBranch => new
            {
                invitationBranch.StaffInvitationId,
                invitationBranch.BranchId
            });
            entity.HasOne(invitationBranch => invitationBranch.StaffInvitation)
                .WithMany(invitation => invitation.Branches)
                .HasForeignKey(invitationBranch => invitationBranch.StaffInvitationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(invitationBranch => invitationBranch.Branch)
                .WithMany(branch => branch.InvitationBranches)
                .HasForeignKey(invitationBranch => invitationBranch.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.Property(log => log.Action).HasMaxLength(150).IsRequired();
            entity.Property(log => log.EntityType).HasMaxLength(150).IsRequired();
            entity.Property(log => log.EntityId).HasMaxLength(100);
            entity.Property(log => log.IpAddress).HasMaxLength(64);
            entity.Property(log => log.UserAgent).HasMaxLength(512);
            entity.Property(log => log.Outcome).HasMaxLength(32).IsRequired();
            entity.HasIndex(log => log.OccurredAtUtc);
            entity.HasIndex(log => new { log.OrganizationId, log.BranchId });
            entity.HasIndex(log => log.ActorUserId);
        });
    }
}
