namespace TableAndTaste.Web.Services;

public static class ReservationWorkflow
{
    public static string StatusLabel(Models.Domain.ReservationStatus status)
    {
        return status switch
        {
            Models.Domain.ReservationStatus.Pending => "New",
            Models.Domain.ReservationStatus.Contacted => "Contacted",
            _ => status.ToString()
        };
    }

    public static string StatusTone(Models.Domain.ReservationStatus status)
    {
        return status switch
        {
            Models.Domain.ReservationStatus.Pending => "bg-orange-lt",
            Models.Domain.ReservationStatus.Contacted => "bg-azure-lt",
            _ => "bg-secondary-lt"
        };
    }

    public static bool NeedsAttention(Models.Domain.ReservationStatus status) => status == Models.Domain.ReservationStatus.Pending;
    public static bool CanContact(Models.Domain.ReservationStatus status) => status == Models.Domain.ReservationStatus.Pending;
}

