namespace TableAndTaste.Web.Authorization;

public static class RolePermissionMap
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [Roles.PlatformSuperAdmin] =
            [
                Permissions.Platform.OrganizationsManage,
                Permissions.Platform.SettingsManage,
                Permissions.Platform.AuditRead,
                Permissions.Organization.Read,
                Permissions.Organization.UsersRead,
                Permissions.Organization.RolesRead,
                Permissions.Branch.Read,
                Permissions.Branch.UsersRead,
                Permissions.Menu.Read,
                Permissions.Reports.Read,
                Permissions.Audit.Read
            ],

            [Roles.RestaurantOwnerAdmin] =
            [
                Permissions.Organization.Read,
                Permissions.Organization.SettingsManage,
                Permissions.Organization.BranchesManage,
                Permissions.Organization.UsersRead,
                Permissions.Organization.UsersManage,
                Permissions.Organization.RolesRead,
                Permissions.Organization.RolesManage,
                Permissions.Branch.Read,
                Permissions.Branch.SettingsManage,
                Permissions.Branch.UsersRead,
                Permissions.Branch.UsersManage,
                Permissions.Reservations.Read,
                Permissions.Reservations.Manage,
                Permissions.Floor.Read,
                Permissions.Floor.Manage,
                Permissions.Orders.Read,
                Permissions.Orders.Create,
                Permissions.Orders.Update,
                Permissions.Kitchen.Read,
                Permissions.Kitchen.Update,
                Permissions.Menu.Read,
                Permissions.Menu.Manage,
                Permissions.Payments.Read,
                Permissions.Payments.Manage,
                Permissions.Payments.Refund,
                Permissions.Guests.Read,
                Permissions.Guests.Manage,
                Permissions.Reports.Read,
                Permissions.Reports.FinancialRead,
                Permissions.Audit.Read
            ],

            [Roles.RegionalManager] =
            [
                Permissions.Organization.Read,
                Permissions.Organization.UsersRead,
                Permissions.Organization.RolesRead,
                Permissions.Branch.Read,
                Permissions.Branch.SettingsManage,
                Permissions.Branch.UsersRead,
                Permissions.Branch.UsersManage,
                Permissions.Reservations.Read,
                Permissions.Reservations.Manage,
                Permissions.Floor.Read,
                Permissions.Floor.Manage,
                Permissions.Orders.Read,
                Permissions.Orders.Create,
                Permissions.Orders.Update,
                Permissions.Kitchen.Read,
                Permissions.Kitchen.Update,
                Permissions.Menu.Read,
                Permissions.Menu.Manage,
                Permissions.Payments.Read,
                Permissions.Payments.Manage,
                Permissions.Guests.Read,
                Permissions.Guests.Manage,
                Permissions.Reports.Read,
                Permissions.Audit.Read
            ],

            [Roles.BranchManager] =
            [
                Permissions.Organization.Read,
                Permissions.Organization.UsersRead,
                Permissions.Organization.RolesRead,
                Permissions.Branch.Read,
                Permissions.Branch.SettingsManage,
                Permissions.Branch.UsersRead,
                Permissions.Branch.UsersManage,
                Permissions.Reservations.Read,
                Permissions.Reservations.Manage,
                Permissions.Floor.Read,
                Permissions.Floor.Manage,
                Permissions.Orders.Read,
                Permissions.Orders.Create,
                Permissions.Orders.Update,
                Permissions.Kitchen.Read,
                Permissions.Kitchen.Update,
                Permissions.Menu.Read,
                Permissions.Menu.Manage,
                Permissions.Payments.Read,
                Permissions.Payments.Manage,
                Permissions.Guests.Read,
                Permissions.Guests.Manage,
                Permissions.Reports.Read,
                Permissions.Audit.Read
            ],

            [Roles.KitchenStaff] =
            [
                Permissions.Orders.Read,
                Permissions.Kitchen.Read,
                Permissions.Kitchen.Update,
                Permissions.Menu.Read
            ],

            [Roles.Receptionist] =
            [
                Permissions.Reservations.Read,
                Permissions.Reservations.Manage,
                Permissions.Floor.Read,
                Permissions.Floor.Manage,
                Permissions.Orders.Read,
                Permissions.Orders.Create,
                Permissions.Guests.Read,
                Permissions.Guests.Manage,
                Permissions.Menu.Read,
                Permissions.Payments.Read
            ],

            [Roles.Waiter] =
            [
                Permissions.Reservations.Read,
                Permissions.Floor.Read,
                Permissions.Orders.Read,
                Permissions.Orders.Create,
                Permissions.Orders.Update,
                Permissions.Menu.Read,
                Permissions.Guests.Read
            ],

            [Roles.Cashier] =
            [
                Permissions.Reservations.Read,
                Permissions.Orders.Read,
                Permissions.Menu.Read,
                Permissions.Payments.Read,
                Permissions.Payments.Manage,
                Permissions.Payments.Refund,
                Permissions.Reports.Read,
                Permissions.Guests.Read
            ],

            [Roles.Accountant] =
            [
                Permissions.Organization.Read,
                Permissions.Branch.Read,
                Permissions.Reservations.Read,
                Permissions.Orders.Read,
                Permissions.Menu.Read,
                Permissions.Payments.Read,
                Permissions.Reports.Read,
                Permissions.Reports.FinancialRead,
                Permissions.Audit.Read
            ],

            [Roles.Auditor] =
            [
                Permissions.Organization.Read,
                Permissions.Organization.UsersRead,
                Permissions.Organization.RolesRead,
                Permissions.Branch.Read,
                Permissions.Branch.UsersRead,
                Permissions.Reservations.Read,
                Permissions.Floor.Read,
                Permissions.Orders.Read,
                Permissions.Kitchen.Read,
                Permissions.Menu.Read,
                Permissions.Payments.Read,
                Permissions.Guests.Read,
                Permissions.Reports.Read,
                Permissions.Reports.FinancialRead,
                Permissions.Audit.Read
            ]
        };
}
