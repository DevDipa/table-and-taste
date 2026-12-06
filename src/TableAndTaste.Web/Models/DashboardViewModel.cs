namespace TableAndTaste.Web.Models;

public sealed record DashboardViewModel(
    string GreetingName,
    string ServiceDate,
    string ServiceNote,
    IReadOnlyList<StatCard> Stats,
    RevenueOverview Revenue,
    IReadOnlyList<ReservationRow> Reservations,
    IReadOnlyList<PopularDish> PopularDishes,
    FloorOverview Floor,
    OrderPipeline Orders,
    IReadOnlyList<AttentionItem> Attention,
    StaffActivityOverview StaffActivity,
    IReadOnlyList<QuickAction> QuickActions);

public sealed record StatCard(
    string Label,
    string Value,
    string Note,
    string Icon,
    string Trend = "",
    bool IsDown = false);

public sealed record RevenueOverview(
    IReadOnlyList<RevenueBar> Bars,
    string Change,
    string WeekToDate,
    string Target);

public sealed record RevenueBar(
    string Day,
    string Revenue,
    int CurrentPercent,
    int PreviousPercent);

public sealed record ReservationRow(
    string Guest,
    string Initials,
    int PartySize,
    string Time,
    string Table,
    string Note,
    string Status,
    string StatusClass);

public sealed record PopularDish(
    string Name,
    string Category,
    int Orders,
    string Revenue,
    string Image);

public sealed record FloorOverview(
    int Available,
    int Occupied,
    int Reserved,
    int PaymentPending,
    IReadOnlyList<FloorZone> Zones)
{
    public int Total => Available + Occupied + Reserved + PaymentPending;
}

public sealed record FloorZone(
    string Name,
    int Occupied,
    int Total,
    string Tone);

public sealed record OrderPipeline(
    IReadOnlyList<OrderStage> Stages,
    int Delayed,
    int NeedsAttention);

public sealed record OrderStage(
    string Label,
    int Count,
    string Tone,
    string Icon);

public sealed record AttentionItem(
    string Severity,
    string SeverityClass,
    string Icon,
    string Title,
    string Detail,
    string Meta,
    string Url);

public sealed record StaffActivityOverview(
    IReadOnlyList<StaffMember> Staff,
    IReadOnlyList<ActivityItem> Activity);

public sealed record StaffMember(
    string Name,
    string Initials,
    string Role,
    string Shift,
    string Status,
    string StatusClass);

public sealed record ActivityItem(
    string Icon,
    string Text,
    string Time);

public sealed record QuickAction(
    string Label,
    string Icon,
    string Url);
