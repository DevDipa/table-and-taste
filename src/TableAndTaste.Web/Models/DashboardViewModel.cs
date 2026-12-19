using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models;

public sealed class DashboardViewModel
{
    public string GreetingName { get; set; } = string.Empty;
    public string ServiceDate { get; set; } = string.Empty;
    public string ServiceNote { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string LocalTime { get; set; } = string.Empty;
    public bool CanCreateOrder { get; set; }
    public bool CanViewOrders { get; set; }
    public bool CanViewKitchen { get; set; }
    public bool CanViewFloor { get; set; }
    public bool CanViewServiceRequests { get; set; }
    public bool CanViewReservations { get; set; }
    public int NewReservationCount { get; set; }
    public int ActiveReservationCount { get; set; }
    public IReadOnlyList<DashboardStatViewModel> Stats { get; set; } = [];
    public IReadOnlyList<DashboardOrderRowViewModel> ActiveOrders { get; set; } = [];
    public IReadOnlyList<KitchenItemViewModel> KitchenQueue { get; set; } = [];
    public DashboardFloorViewModel Floor { get; set; } = new();
    public IReadOnlyList<ServiceRequestRowViewModel> ServiceRequests { get; set; } = [];
    public IReadOnlyList<DashboardReservationRowViewModel> PendingReservations { get; set; } = [];
    public IReadOnlyList<DashboardActivityViewModel> Activity { get; set; } = [];
}

public sealed record DashboardReservationRowViewModel(
    Guid Id,
    string GuestName,
    int PartySize,
    string RequestedLocal,
    string StatusLabel,
    string StatusTone,
    string AgeLabel,
    bool IsNew);

public sealed record DashboardStatViewModel(
    string Label,
    string Value,
    string Note,
    string Icon,
    string Tone);

public sealed record DashboardOrderRowViewModel(
    Guid Id,
    int OrderNumber,
    string StatusLabel,
    string StatusTone,
    string Where,
    int ItemCount,
    decimal Total,
    string CreatedRelative);

public sealed class DashboardFloorViewModel
{
    public int Total { get; set; }
    public int Seats { get; set; }
    public int Available { get; set; }
    public int Occupied { get; set; }
    public int Reserved { get; set; }
    public int Inactive { get; set; }
    public IReadOnlyList<DashboardTableViewModel> Tables { get; set; } = [];
}

public sealed record DashboardTableViewModel(
    Guid Id,
    string Label,
    string Zone,
    int Seats,
    DiningTableStatus Status,
    int? ActiveOrderNumber);

public sealed record DashboardActivityViewModel(
    string Title,
    string Meta,
    string Icon,
    string Tone);

