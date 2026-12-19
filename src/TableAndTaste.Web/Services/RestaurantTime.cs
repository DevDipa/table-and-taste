namespace TableAndTaste.Web.Services;

public static class RestaurantTime
{
    private static readonly TimeSpan NepalOffset = TimeSpan.FromMinutes(345);

    public static DateTime LocalNow(string? timeZoneId)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Resolve(timeZoneId));
    }

    public static DateTime ToLocal(DateTime utc, string? timeZoneId)
    {
        var normalized = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(normalized, Resolve(timeZoneId));
    }

    public static (DateTime StartUtc, DateTime EndUtc) TodayRangeUtc(string? timeZoneId)
    {
        var zone = Resolve(timeZoneId);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        var startLocal = localNow.Date;
        var endLocal = startLocal.AddDays(1);

        return (
            TimeZoneInfo.ConvertTimeToUtc(startLocal, zone),
            TimeZoneInfo.ConvertTimeToUtc(endLocal, zone));
    }

    public static string Relative(DateTime utc)
    {
        var elapsed = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);

        if (elapsed.TotalSeconds < 45)
        {
            return "just now";
        }

        if (elapsed.TotalMinutes < 60)
        {
            var minutes = Math.Max(1, (int)Math.Round(elapsed.TotalMinutes));
            return $"{minutes} min ago";
        }

        if (elapsed.TotalHours < 24)
        {
            var hours = (int)Math.Round(elapsed.TotalHours);
            return $"{hours} hr ago";
        }

        var days = (int)Math.Round(elapsed.TotalDays);
        return $"{days} day{(days == 1 ? string.Empty : "s")} ago";
    }

    public static string FormatTime(DateTime utc, string? timeZoneId)
    {
        return ToLocal(utc, timeZoneId).ToString("h:mm tt");
    }

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        return Resolve(timeZoneId);
    }

    private static TimeZoneInfo Resolve(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "NPT",
            NepalOffset,
            "Nepal Time",
            "Nepal Time");
    }
}

