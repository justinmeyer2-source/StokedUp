namespace StokedUp.Services.Contracts;

public enum ExpirationNotificationType
{
    PreferredReminder,
    DayBeforeExpiration,
    ExpirationDay,
    DayAfterExpiration
}

public sealed record ExpirationNotificationSchedule(DateOnly? PreferredReminderDate,
                                                    DateOnly DayBeforeExpirationDate,
                                                    DateOnly ExpirationDate,
                                                    DateOnly DayAfterExpirationDate)
{
    public static ExpirationNotificationSchedule? Calculate(DateTime expiration, int daysBefore)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(daysBefore);

        if (expiration == default)
            return null;

        DateOnly expirationDate = DateOnly.FromDateTime(expiration);

        DateOnly? preferredReminderDate = daysBefore > 0
            ? expirationDate.AddDays(-daysBefore)
            : null;

        return new ExpirationNotificationSchedule(
            preferredReminderDate,
            expirationDate.AddDays(-1),
            expirationDate,
            expirationDate.AddDays(1));
    }

    // Return the scheduled date for a notification type.
    public DateOnly? GetDate(ExpirationNotificationType type)
    {
        return type switch
        {
            ExpirationNotificationType.PreferredReminder =>
                PreferredReminderDate,

            ExpirationNotificationType.DayBeforeExpiration =>
                DayBeforeExpirationDate,

            ExpirationNotificationType.ExpirationDay =>
                ExpirationDate,

            ExpirationNotificationType.DayAfterExpiration =>
                DayAfterExpirationDate,

            _ => null
        };
    }

    // Determine whether an occurrence is due.
    // A missed occurrence remains due until it has been delivered.
    public bool IsDue(ExpirationNotificationType type, DateOnly today)
    {
        DateOnly? scheduledDate = GetDate(type);

        return scheduledDate.HasValue && scheduledDate.Value <= today;
    }
}