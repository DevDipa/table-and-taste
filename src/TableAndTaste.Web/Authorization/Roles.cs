namespace TableAndTaste.Web.Authorization;

public static class Roles
{
    public const string RestaurantOwnerAdmin = "RestaurantOwnerAdmin";
    public const string RegionalManager = "RegionalManager";
    public const string BranchManager = "BranchManager";
    public const string KitchenStaff = "KitchenStaff";
    public const string Receptionist = "Receptionist";
    public const string Waiter = "Waiter";
    public const string Cashier = "Cashier";
    public const string Accountant = "Accountant";
    public const string Auditor = "Auditor";

    public static IReadOnlyList<RoleDefinition> All { get; } =
    [
        new(RestaurantOwnerAdmin, "Owner with full root access across all branches and settings."),
        new(RegionalManager, "Manages multiple explicitly assigned branches."),
        new(BranchManager, "Manages assigned branch operations and staff."),
        new(KitchenStaff, "Works the kitchen queue and preparation status."),
        new(Receptionist, "Handles reservations, reception, seating, and order intake."),
        new(Waiter, "Serves tables and updates orders."),
        new(Cashier, "Takes payments, settles bills, and issues approved refunds."),
        new(Accountant, "Reads and exports financial records and reports."),
        new(Auditor, "Read-only access to permitted records and audit trails.")
    ];
}

public sealed record RoleDefinition(string Name, string Description);

