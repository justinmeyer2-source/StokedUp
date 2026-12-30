namespace StokedUp.Services.Contracts;

public enum ExpirationNotificationType
{
    Approaching,
    ExpirationDay
}

public sealed record ExpirationNotificationSchedule(DateOnly? ReminderDate, DateOnly ExpirationDate)
{
    public static ExpirationNotificationSchedule? Calculate(DateTime expiration, int daysBefore)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(daysBefore);
        if (expiration == default)
            return null;

        var date = DateOnly.FromDateTime(expiration);
        DateOnly? reminder = daysBefore > 0 && daysBefore <= date.DayNumber
            ? date.AddDays(-daysBefore)
            : null;
        return new(reminder, date);
    }

    // Notifications are due only on their exact scheduled trigger dates.
    public ExpirationNotificationType? DueOn(DateOnly day)
    {
        if (ReminderDate is DateOnly reminder && day == reminder)
            return ExpirationNotificationType.Approaching;

        if (day == ExpirationDate.AddDays(-1) || day == ExpirationDate || day == ExpirationDate.AddDays(2))
            return ExpirationNotificationType.ExpirationDay;

        return null;
    }
}
