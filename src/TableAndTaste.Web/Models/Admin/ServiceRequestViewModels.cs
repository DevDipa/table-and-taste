using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Admin;

public class ServiceRequestIndexViewModel
{
    public List<ServiceRequestRowViewModel> OpenRequests { get; set; } = new();
    public List<ServiceRequestRowViewModel> RecentRequests { get; set; } = new();
    public bool CanManage { get; set; }
    public string BranchName { get; set; } = string.Empty;
}

public class ServiceRequestRowViewModel
{
    public Guid Id { get; set; }
    public ServiceRequestType Type { get; set; }
    public string TypeLabel { get; set; } = string.Empty;
    public ServiceRequestStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public string? TableLabel { get; set; }
    public int? OrderNumber { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedLocal { get; set; } = string.Empty;
    public string AgeLabel { get; set; } = string.Empty;
    public string? ResolvedBy { get; set; }
    public string? ResolvedLocal { get; set; }
}

