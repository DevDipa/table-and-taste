using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Admin;

public sealed class ReservationIndexViewModel
{
    public string BranchName { get; set; } = string.Empty;
    public bool CanManage { get; set; }
    public string? StatusFilter { get; set; }
    public string? Search { get; set; }
    public DateTime? FromDate { get; set; }
    public int NewCount { get; set; }
    public int ActiveCount { get; set; }
    public int TodayCount { get; set; }
    public List<ReservationRowViewModel> Reservations { get; set; } = new();
    public IReadOnlyList<SelectListItem> StatusOptions { get; set; } = Array.Empty<SelectListItem>();
}

public sealed class ReservationRowViewModel
{
    public Guid Id { get; set; }
    public ReservationStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public string GuestName { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string? GuestPhone { get; set; }
    public int PartySize { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public string RequestedLocal { get; set; } = string.Empty;
    public string CreatedLocal { get; set; } = string.Empty;
    public string AgeLabel { get; set; } = string.Empty;
    public string SourceLabel { get; set; } = string.Empty;
    public bool NeedsAttention { get; set; }
}

public sealed class ReservationDetailsViewModel
{
    public ReservationRowViewModel Reservation { get; set; } = new();
    public string? Occasion { get; set; }
    public string? Notes { get; set; }
    public string? LastEmailType { get; set; }
    public string? LastEmailSentLocal { get; set; }
    public bool CanManage { get; set; }
    public ReservationManageInput Manage { get; set; } = new();
}

public sealed class ReservationManageInput
{
    public Guid Id { get; set; }

    [StringLength(2000)]
    [Display(Name = "Reply message")]
    public string? ReplyMessage { get; set; }
}

