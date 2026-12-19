namespace TableAndTaste.Web.Authorization;

public static class Permissions
{
    public static class Platform
    {
        public const string OrganizationsManage = "platform.organizations.manage";
        public const string SettingsManage = "platform.settings.manage";
        public const string AuditRead = "platform.audit.read";
    }

    public static class Organization
    {
        public const string Read = "org.read";
        public const string SettingsManage = "org.settings.manage";
        public const string BranchesManage = "org.branches.manage";
        public const string UsersRead = "org.users.read";
        public const string UsersManage = "org.users.manage";
        public const string RolesRead = "org.roles.read";
        public const string RolesManage = "org.roles.manage";
    }

    public static class Branch
    {
        public const string Read = "branch.read";
        public const string SettingsManage = "branch.settings.manage";
        public const string UsersRead = "branch.users.read";
        public const string UsersManage = "branch.users.manage";
    }

    public static class Reservations
    {
        public const string Read = "reservations.read";
        public const string Manage = "reservations.manage";
    }

    public static class Floor
    {
        public const string Read = "floor.read";
        public const string Manage = "floor.manage";
    }

    public static class Orders
    {
        public const string Read = "orders.read";
        public const string Create = "orders.create";
        public const string Update = "orders.update";
    }

    public static class Kitchen
    {
        public const string Read = "kitchen.read";
        public const string Update = "kitchen.update";
    }

    public static class Menu
    {
        public const string Read = "menu.read";
        public const string Manage = "menu.manage";
    }

    public static class Payments
    {
        public const string Read = "payments.read";
        public const string Manage = "payments.manage";
        public const string Refund = "payments.refund";
    }

    public static class Guests
    {
        public const string Read = "guests.read";
        public const string Manage = "guests.manage";
    }

    public static class Reports
    {
        public const string Read = "reports.read";
        public const string FinancialRead = "reports.financial.read";
    }

    public static class Audit
    {
        public const string Read = "audit.read";
    }

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Platform.OrganizationsManage, "Platform", "Create, suspend, or manage restaurant organizations."),
        new(Platform.SettingsManage, "Platform", "Manage platform-level technical settings."),
        new(Platform.AuditRead, "Platform", "Read platform-wide audit records."),

        new(Organization.Read, "Organization", "Read restaurant organization details."),
        new(Organization.SettingsManage, "Organization", "Manage restaurant organization settings."),
        new(Organization.BranchesManage, "Organization", "Create and manage restaurant branches."),
        new(Organization.UsersRead, "Organization", "Read organization staff accounts."),
        new(Organization.UsersManage, "Organization", "Create, invite, deactivate, and manage organization staff accounts."),
        new(Organization.RolesRead, "Organization", "Read organization roles and assignments."),
        new(Organization.RolesManage, "Organization", "Manage organization roles and permission assignments."),

        new(Branch.Read, "Branch", "Read branch details."),
        new(Branch.SettingsManage, "Branch", "Manage branch settings."),
        new(Branch.UsersRead, "Branch", "Read staff assigned to a branch."),
        new(Branch.UsersManage, "Branch", "Manage staff assigned to a branch."),

        new(Reservations.Read, "Reservations", "Read reservations."),
        new(Reservations.Manage, "Reservations", "Create, update, and cancel reservations."),

        new(Floor.Read, "Floor", "Read floor and table status."),
        new(Floor.Manage, "Floor", "Seat guests and manage table status."),

        new(Orders.Read, "Orders", "Read orders."),
        new(Orders.Create, "Orders", "Create orders."),
        new(Orders.Update, "Orders", "Update existing orders."),

        new(Kitchen.Read, "Kitchen", "Read the kitchen queue."),
        new(Kitchen.Update, "Kitchen", "Update kitchen preparation status."),

        new(Menu.Read, "Menu", "Read menu items and prices."),
        new(Menu.Manage, "Menu", "Create and manage menu items and prices."),

        new(Payments.Read, "Payments", "Read payment records."),
        new(Payments.Manage, "Payments", "Take payments and settle bills."),
        new(Payments.Refund, "Payments", "Issue refunds."),

        new(Guests.Read, "Guests", "Read guest and booking contact records."),
        new(Guests.Manage, "Guests", "Create and update guest and booking contact records."),

        new(Reports.Read, "Reports", "Read operational reports."),
        new(Reports.FinancialRead, "Reports", "Read financial reports and exports."),

        new(Audit.Read, "Audit", "Read audit records within the permitted scope.")
    ];
}

public sealed record PermissionDefinition(string Key, string Module, string Description);

