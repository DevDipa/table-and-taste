using TableAndTaste.Web.Models.Identity;

namespace TableAndTaste.Web.Models.Domain;

public class Reservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public RestaurantOrganization Organization { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public ReservationSource Source { get; set; } = ReservationSource.Website;
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;

    public string GuestName { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string? GuestPhone { get; set; }
    public int PartySize { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public int HoldDurationMinutes { get; set; } = 90;
    public string? Occasion { get; set; }
    public string? Notes { get; set; }
    public string? StaffNotes { get; set; }

    public Guid? DiningTableId { get; set; }
    public DiningTable? DiningTable { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? AcknowledgedAtUtc { get; set; }
    public Guid? AcknowledgedByUserId { get; set; }
    public ApplicationUser? AcknowledgedByUser { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public ApplicationUser? ConfirmedByUser { get; set; }
    public DateTime? RespondedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public ApplicationUser? ClosedByUser { get; set; }
    public string? CloseReason { get; set; }
    public DateTime? LastEmailSentAtUtc { get; set; }
    public string? LastEmailType { get; set; }
}

