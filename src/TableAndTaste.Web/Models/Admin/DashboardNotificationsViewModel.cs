namespace TableAndTaste.Web.Models.Admin;

public sealed class DashboardNotification
{
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Icon { get; set; } = "bell";
    public string Tone { get; set; } = "secondary";
    public string Url { get; set; } = "#";
    public string TimeLabel { get; set; } = string.Empty;
}

public sealed class DashboardNotificationsViewModel
{
    public int Count { get; set; }
    public IReadOnlyList<DashboardNotification> Items { get; set; } = [];
    public bool HasNotifications => Count > 0;
}

