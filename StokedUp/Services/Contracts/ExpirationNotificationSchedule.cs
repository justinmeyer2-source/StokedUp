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

    // A late check and a newly added item both qualify throughout the window.
    public ExpirationNotificationType? DueOn(DateOnly day)
    {
        if (day == ExpirationDate)
            return ExpirationNotificationType.ExpirationDay;

        if (ReminderDate is not DateOnly reminder || day < reminder || day > ExpirationDate)
            return null;

        return ExpirationNotificationType.Approaching;
    }
}
