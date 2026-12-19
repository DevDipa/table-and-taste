namespace TableAndTaste.Web.Models.Domain;

public enum ReservationSource
{
    Website,
    Phone,
    WalkIn
}

public enum ReservationStatus
{
    Pending,
    Acknowledged,
    TableHeld,
    Confirmed,
    Contacted,
    Completed,
    Cancelled,
    Declined,
    NoShow
}

