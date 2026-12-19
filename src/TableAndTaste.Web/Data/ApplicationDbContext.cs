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
    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<MenuItemModifierGroup> MenuItemModifierGroups => Set<MenuItemModifierGroup>();
    public DbSet<MenuItemModifierOption> MenuItemModifierOptions => Set<MenuItemModifierOption>();
    public DbSet<DiningTable> DiningTables => Set<DiningTable>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderItemModifier> OrderItemModifiers => Set<OrderItemModifier>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<BillingPolicy> BillingPolicies => Set<BillingPolicy>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillLine> BillLines => Set<BillLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();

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
            entity.Property(organization => organization.BrandName).HasMaxLength(200);
            entity.Property(organization => organization.Address).HasMaxLength(400);
            entity.Property(organization => organization.Phone).HasMaxLength(40);
            entity.Property(organization => organization.Email).HasMaxLength(320);
            entity.Property(organization => organization.Currency).HasMaxLength(8).IsRequired().HasDefaultValue("NPR");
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
            entity.HasIndex(invitation => new
            {
                invitation.OrganizationId,
                invitation.Status,
                invitation.ExpiresAtUtc
            });
            entity.HasOne(invitation => invitation.Organization)
                .WithMany(organization => organization.StaffInvitations)
                .HasForeignKey(invitation => invitation.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(invitation => invitation.Role)
                .WithMany()
                .HasForeignKey(invitation => invitation.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(invitation => invitation.InvitedByUser)
                .WithMany()
                .HasForeignKey(invitation => invitation.InvitedByUserId)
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

        builder.Entity<MenuCategory>(entity =>
        {
            entity.Property(category => category.Name).HasMaxLength(120).IsRequired();
            entity.Property(category => category.Description).HasMaxLength(600);
            entity.HasIndex(category => new { category.OrganizationId, category.Name }).IsUnique();
            entity.HasOne(category => category.Organization)
                .WithMany()
                .HasForeignKey(category => category.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MenuItem>(entity =>
        {
            entity.Property(item => item.Sku).HasMaxLength(48).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(150).IsRequired();
            entity.Property(item => item.Description).HasMaxLength(1000);
            entity.Property(item => item.Price).HasPrecision(12, 2);
            entity.Property(item => item.Cost).HasPrecision(12, 2);
            entity.Property(item => item.ImagePath).HasMaxLength(400);
            entity.HasIndex(item => new { item.OrganizationId, item.Sku }).IsUnique();
            entity.HasIndex(item => new { item.OrganizationId, item.IsActive, item.IsFeatured });
            entity.HasOne(item => item.Organization)
                .WithMany()
                .HasForeignKey(item => item.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Category)
                .WithMany(category => category.Items)
                .HasForeignKey(item => item.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MenuItemModifierGroup>(entity =>
        {
            entity.Property(group => group.Name).HasMaxLength(120).IsRequired();
            entity.HasOne(group => group.MenuItem)
                .WithMany(item => item.ModifierGroups)
                .HasForeignKey(group => group.MenuItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MenuItemModifierOption>(entity =>
        {
            entity.Property(option => option.Name).HasMaxLength(120).IsRequired();
            entity.Property(option => option.PriceDelta).HasPrecision(12, 2);
            entity.HasOne(option => option.Group)
                .WithMany(group => group.Options)
                .HasForeignKey(option => option.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DiningTable>(entity =>
        {
            entity.Property(table => table.Label).HasMaxLength(40).IsRequired();
            entity.Property(table => table.Zone).HasMaxLength(80).IsRequired();
            entity.Property(table => table.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(table => table.QrTokenHash).HasMaxLength(128);
            entity.Property(table => table.QrTokenEncrypted).HasMaxLength(512);
            entity.HasIndex(table => new { table.BranchId, table.Label }).IsUnique();
            entity.HasIndex(table => table.QrTokenHash).IsUnique();
            entity.Property(table => table.RowVersion).ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(table => table.Branch)
                .WithMany()
                .HasForeignKey(table => table.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Order>(entity =>
        {
            entity.Property(order => order.Type)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(order => order.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(order => order.GuestName).HasMaxLength(200);
            entity.Property(order => order.GuestPhone).HasMaxLength(40);
            entity.Property(order => order.Notes).HasMaxLength(1000);
            entity.Property(order => order.Subtotal).HasPrecision(12, 2);
            entity.Property(order => order.TaxAmount).HasPrecision(12, 2);
            entity.Property(order => order.TotalAmount).HasPrecision(12, 2);
            entity.Property(order => order.OrderNumber).UseIdentityColumn();
            entity.HasIndex(order => order.OrderNumber).IsUnique();
            entity.HasIndex(order => new { order.OrganizationId, order.BranchId, order.Status, order.CreatedAtUtc });
            entity.HasIndex(order => new { order.BranchId, order.CreatedAtUtc });
            entity.HasIndex(order => new { order.OrganizationId, order.BranchId, order.Status, order.SentToBillingAtUtc });
            entity.Property(order => order.RowVersion).ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(order => order.Organization)
                .WithMany()
                .HasForeignKey(order => order.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.Branch)
                .WithMany()
                .HasForeignKey(order => order.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.DiningTable)
                .WithMany()
                .HasForeignKey(order => order.DiningTableId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.CreatedByUser)
                .WithMany()
                .HasForeignKey(order => order.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.SentToBillingByUser)
                .WithMany()
                .HasForeignKey(order => order.SentToBillingByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrderItem>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.UnitPrice).HasPrecision(12, 2);
            entity.Property(item => item.ModifierTotal).HasPrecision(12, 2);
            entity.Property(item => item.LineTotal).HasPrecision(12, 2);
            entity.Property(item => item.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(item => item.Notes).HasMaxLength(500);
            entity.HasIndex(item => new { item.OrderId, item.Status });
            entity.HasOne(item => item.Order)
                .WithMany(order => order.Items)
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.MenuItem)
                .WithMany()
                .HasForeignKey(item => item.MenuItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrderItemModifier>(entity =>
        {
            entity.Property(modifier => modifier.GroupName).HasMaxLength(120).IsRequired();
            entity.Property(modifier => modifier.OptionName).HasMaxLength(120).IsRequired();
            entity.Property(modifier => modifier.PriceDelta).HasPrecision(12, 2);
            entity.HasOne(modifier => modifier.OrderItem)
                .WithMany(item => item.Modifiers)
                .HasForeignKey(modifier => modifier.OrderItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ServiceRequest>(entity =>
        {
            entity.Property(request => request.Type)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(request => request.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(request => request.Notes).HasMaxLength(1000);
            entity.HasIndex(request => new { request.BranchId, request.Status, request.CreatedAtUtc });
            entity.HasOne(request => request.Organization)
                .WithMany()
                .HasForeignKey(request => request.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(request => request.Branch)
                .WithMany()
                .HasForeignKey(request => request.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(request => request.DiningTable)
                .WithMany()
                .HasForeignKey(request => request.DiningTableId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(request => request.Order)
                .WithMany()
                .HasForeignKey(request => request.OrderId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(request => request.ResolvedByUser)
                .WithMany()
                .HasForeignKey(request => request.ResolvedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Reservation>(entity =>
        {
            entity.Property(reservation => reservation.Source)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(reservation => reservation.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(reservation => reservation.GuestName).HasMaxLength(200).IsRequired();
            entity.Property(reservation => reservation.GuestEmail).HasMaxLength(320).IsRequired();
            entity.Property(reservation => reservation.GuestPhone).HasMaxLength(40);
            entity.Property(reservation => reservation.Occasion).HasMaxLength(120);
            entity.Property(reservation => reservation.Notes).HasMaxLength(2000);
            entity.Property(reservation => reservation.StaffNotes).HasMaxLength(2000);
            entity.Property(reservation => reservation.CloseReason).HasMaxLength(500);
            entity.Property(reservation => reservation.LastEmailType).HasMaxLength(80);
            entity.HasIndex(reservation => new { reservation.OrganizationId, reservation.BranchId, reservation.Status, reservation.RequestedAtUtc });
            entity.HasIndex(reservation => new { reservation.BranchId, reservation.CreatedAtUtc });
            entity.HasIndex(reservation => reservation.GuestEmail);
            entity.HasOne(reservation => reservation.Organization)
                .WithMany()
                .HasForeignKey(reservation => reservation.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reservation => reservation.Branch)
                .WithMany()
                .HasForeignKey(reservation => reservation.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reservation => reservation.DiningTable)
                .WithMany()
                .HasForeignKey(reservation => reservation.DiningTableId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(reservation => reservation.AcknowledgedByUser)
                .WithMany()
                .HasForeignKey(reservation => reservation.AcknowledgedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reservation => reservation.ConfirmedByUser)
                .WithMany()
                .HasForeignKey(reservation => reservation.ConfirmedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reservation => reservation.ClosedByUser)
                .WithMany()
                .HasForeignKey(reservation => reservation.ClosedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<BillingPolicy>(entity =>
        {
            entity.Property(policy => policy.TaxRate).HasPrecision(5, 4);
            entity.Property(policy => policy.ServiceChargeRate).HasPrecision(5, 4);
            entity.Property(policy => policy.TaxLabel).HasMaxLength(80).IsRequired();
            entity.Property(policy => policy.ServiceChargeLabel).HasMaxLength(80).IsRequired();
            entity.Property(policy => policy.PanVatNumber).HasMaxLength(80);
            entity.Property(policy => policy.VatOffice).HasMaxLength(160);
            entity.Property(policy => policy.ReceiptFooter).HasMaxLength(300).IsRequired();
            entity.HasIndex(policy => policy.OrganizationId).IsUnique();
            entity.HasOne(policy => policy.Organization)
                .WithMany()
                .HasForeignKey(policy => policy.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(policy => policy.UpdatedByUser)
                .WithMany()
                .HasForeignKey(policy => policy.UpdatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Bill>(entity =>
        {
            entity.Property(bill => bill.BillNumber).HasMaxLength(64).IsRequired();
            entity.Property(bill => bill.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(bill => bill.Currency).HasMaxLength(8).IsRequired();
            entity.Property(bill => bill.Subtotal).HasPrecision(12, 2);
            entity.Property(bill => bill.DiscountAmount).HasPrecision(12, 2);
            entity.Property(bill => bill.TaxableAmount).HasPrecision(12, 2);
            entity.Property(bill => bill.TaxRate).HasPrecision(5, 4);
            entity.Property(bill => bill.TaxAmount).HasPrecision(12, 2);
            entity.Property(bill => bill.ServiceCharge).HasPrecision(12, 2);
            entity.Property(bill => bill.GrandTotal).HasPrecision(12, 2);
            entity.Property(bill => bill.TaxLabel).HasMaxLength(80).IsRequired();
            entity.Property(bill => bill.ServiceChargeLabel).HasMaxLength(80).IsRequired();
            entity.Property(bill => bill.PanVatNumber).HasMaxLength(80);
            entity.Property(bill => bill.VatOffice).HasMaxLength(160);
            entity.Property(bill => bill.ReceiptFooter).HasMaxLength(300).IsRequired();
            entity.Property(bill => bill.Notes).HasMaxLength(1000);
            entity.Property(bill => bill.VoidReason).HasMaxLength(500);
            entity.HasIndex(bill => new { bill.OrganizationId, bill.OrderId }).IsUnique();
            entity.HasIndex(bill => new { bill.OrganizationId, bill.BranchId, bill.BillNumber }).IsUnique();
            entity.HasIndex(bill => new { bill.OrganizationId, bill.BranchId, bill.Sequence }).IsUnique();
            entity.HasIndex(bill => new { bill.OrganizationId, bill.BranchId, bill.Status, bill.CreatedAtUtc });
            entity.HasIndex(bill => new { bill.BranchId, bill.SettledAtUtc });
            entity.Property(bill => bill.RowVersion).ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(bill => bill.Organization)
                .WithMany()
                .HasForeignKey(bill => bill.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(bill => bill.Branch)
                .WithMany()
                .HasForeignKey(bill => bill.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(bill => bill.Order)
                .WithOne(order => order.Bill)
                .HasForeignKey<Bill>(bill => bill.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(bill => bill.CreatedByUser)
                .WithMany()
                .HasForeignKey(bill => bill.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(bill => bill.SettledByUser)
                .WithMany()
                .HasForeignKey(bill => bill.SettledByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(bill => bill.VoidedByUser)
                .WithMany()
                .HasForeignKey(bill => bill.VoidedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<BillLine>(entity =>
        {
            entity.Property(line => line.Name).HasMaxLength(200).IsRequired();
            entity.Property(line => line.UnitPrice).HasPrecision(12, 2);
            entity.Property(line => line.ModifierTotal).HasPrecision(12, 2);
            entity.Property(line => line.LineTotal).HasPrecision(12, 2);
            entity.Property(line => line.ModifierDetails).HasMaxLength(1000);
            entity.Property(line => line.Notes).HasMaxLength(500);
            entity.HasIndex(line => line.BillId);
            entity.HasOne(line => line.Bill)
                .WithMany(bill => bill.Lines)
                .HasForeignKey(line => line.BillId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<OrderItem>()
                .WithMany()
                .HasForeignKey(line => line.OrderItemId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Payment>(entity =>
        {
            entity.Property(payment => payment.Method)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(payment => payment.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(payment => payment.Amount).HasPrecision(12, 2);
            entity.Property(payment => payment.CashReceived).HasPrecision(12, 2);
            entity.Property(payment => payment.ChangeReturned).HasPrecision(12, 2);
            entity.Property(payment => payment.Provider).HasMaxLength(64);
            entity.Property(payment => payment.ProviderDetail).HasMaxLength(120);
            entity.Property(payment => payment.TransactionReference).HasMaxLength(128);
            entity.Property(payment => payment.IdempotencyKey).HasMaxLength(128);
            entity.Property(payment => payment.Notes).HasMaxLength(500);
            entity.HasIndex(payment => new { payment.BillId, payment.Status });
            entity.HasIndex(payment => new { payment.OrganizationId, payment.BranchId, payment.Status, payment.ReceivedAtUtc });
            entity.HasIndex(payment => new { payment.OrganizationId, payment.BranchId, payment.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
            entity.HasIndex(payment => new
                {
                    payment.OrganizationId,
                    payment.BranchId,
                    payment.Provider,
                    payment.TransactionReference
                })
                .IsUnique()
                .HasFilter("\"Provider\" IS NOT NULL AND \"TransactionReference\" IS NOT NULL");
            entity.Property(payment => payment.RowVersion).ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(payment => payment.Bill)
                .WithMany(bill => bill.Payments)
                .HasForeignKey(payment => payment.BillId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.Organization)
                .WithMany()
                .HasForeignKey(payment => payment.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.Branch)
                .WithMany()
                .HasForeignKey(payment => payment.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.ReceivedByUser)
                .WithMany()
                .HasForeignKey(payment => payment.ReceivedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.VerifiedByUser)
                .WithMany()
                .HasForeignKey(payment => payment.VerifiedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Refund>(entity =>
        {
            entity.Property(refund => refund.Amount).HasPrecision(12, 2);
            entity.Property(refund => refund.Method)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(refund => refund.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();
            entity.Property(refund => refund.Reason).HasMaxLength(500).IsRequired();
            entity.Property(refund => refund.Reference).HasMaxLength(128);
            entity.Property(refund => refund.IdempotencyKey).HasMaxLength(128);
            entity.HasIndex(refund => refund.BillId);
            entity.HasIndex(refund => refund.PaymentId);
            entity.HasIndex(refund => new { refund.OrganizationId, refund.BranchId, refund.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
            entity.HasIndex(refund => new { refund.OrganizationId, refund.BranchId, refund.CompletedAtUtc });
            entity.HasOne(refund => refund.Organization)
                .WithMany()
                .HasForeignKey(refund => refund.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(refund => refund.Branch)
                .WithMany()
                .HasForeignKey(refund => refund.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(refund => refund.Bill)
                .WithMany(bill => bill.Refunds)
                .HasForeignKey(refund => refund.BillId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(refund => refund.Payment)
                .WithMany(payment => payment.Refunds)
                .HasForeignKey(refund => refund.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(refund => refund.InitiatedByUser)
                .WithMany()
                .HasForeignKey(refund => refund.InitiatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(refund => refund.AuthorizedByUser)
                .WithMany()
                .HasForeignKey(refund => refund.AuthorizedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

