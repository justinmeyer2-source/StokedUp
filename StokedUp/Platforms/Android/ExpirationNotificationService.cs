using Android.App;
using Android.Content;
using AndroidX.Core.App;
using Android.OS;
using StokedUp.Services.Contracts;
using Permissions = Microsoft.Maui.ApplicationModel.Permissions;
using PermissionStatus = Microsoft.Maui.ApplicationModel.PermissionStatus;
using StokedUp.Services.Interfaces;
using System.Runtime.Versioning;

namespace StokedUp.Platforms.Android;

[SupportedOSPlatform("android")]
public sealed class ExpirationNotificationService : IExpirationNotificationService
{
    private const string ChannelId = "stokedup_badge";
    private const string ReminderChannelId = "stokedup_expiration_reminders";
    private const int NotificationId = 4201;
    private readonly Context _context = global::Android.App.Application.Context;

    public ExpirationNotificationService()
    {
        // Make the channel available in Android settings before the first alert.
        CreateNotificationChannel();
    }

    public void SetReminderScheduleEnabled(bool enabled) =>
        ExpirationReminderJob.SetEnabled(enabled);

    private bool CanPostNotifications(string channelId = ReminderChannelId)
    {
        if (NotificationManagerCompat.From(_context)?.AreNotificationsEnabled() != true)
            return false;

        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return true;

        var manager = (NotificationManager?)_context.GetSystemService(Context.NotificationService);
        var channel = manager?.GetNotificationChannel(channelId);
        return channel != null && channel.Importance != NotificationImportance.None;
    }

    public async Task<bool> RequestPermissionAsync()
    {
        // Android versions before 13 do not require runtime permission.
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return CanPostNotifications();

        var status = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
        if (status != PermissionStatus.Granted)
        {
            status = await MainThread.InvokeOnMainThreadAsync(
                () => Permissions.RequestAsync<Permissions.PostNotifications>());
        }

        // ExpirationAlertService records the request state in SQLite.
        return status == PermissionStatus.Granted && CanPostNotifications();
    }

    public Task<bool> AreNotificationsEnabledAsync() => Task.FromResult(CanPostNotifications());

    public Task OpenNotificationSettingsAsync()
    {
        return Microsoft.Maui.ApplicationModel.MainThread.InvokeOnMainThreadAsync(() =>
            {
                Intent intent;

                if (OperatingSystem.IsAndroidVersionAtLeast(26))
                {
                    intent = new Intent(
                        global::Android.Provider.Settings.ActionAppNotificationSettings);

                    intent.PutExtra(
                        global::Android.Provider.Settings.ExtraAppPackage,
                        _context.PackageName);
                }
                else
                {
                    intent = new Intent(
                        global::Android.Provider.Settings.ActionApplicationDetailsSettings);

                    intent.SetData(
                        global::Android.Net.Uri.Parse(
                            $"package:{_context.PackageName}"));
                }

                intent.AddFlags(ActivityFlags.NewTask);
                _context.StartActivity(intent);
            });
    }

    private static string ReminderTag(ExpirationNotificationType type)
    {
        return type switch
        {
            ExpirationNotificationType.PreferredReminder =>
                "preferred-reminder",

            ExpirationNotificationType.DayBeforeExpiration =>
                "day-before-expiration",

            ExpirationNotificationType.ExpirationDay =>
                "expiration-day",

            ExpirationNotificationType.DayAfterExpiration =>
                "day-after-expiration",

            _ => "expiration-reminder"
        };
    }

    private PendingIntent? OpenAlertsIntent()
    {
        var intent = new Intent(_context, typeof(MainActivity));
        intent.SetAction(MainActivity.OpenExpirationAlerts);
        intent.SetFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        return PendingIntent.GetActivity(_context, 178, intent, PendingIntentFlags.Immutable);
    }

    public IReadOnlyDictionary<(int Id, ExpirationNotificationType Type), string> GetActiveReminders()
    {
        var manager = (NotificationManager?)_context.GetSystemService(Context.NotificationService);
        var result = new Dictionary<(int, ExpirationNotificationType), string>();
        foreach (var entry in manager?.GetActiveNotifications() ?? [])
        {
            foreach (var type in Enum.GetValues<ExpirationNotificationType>())
            {
                if (entry.Tag == ReminderTag(type))
                    result[(entry.Id, type)] = entry.Notification?.Extras?.GetString("android.text") ?? "";
            }
        }
        return result;
    }

    public void CancelReminder(int itemId, ExpirationNotificationType type) =>
        NotificationManagerCompat.From(_context)?.Cancel(ReminderTag(type), itemId);

    public Task<bool> ShowReminderAsync(int itemId, string message, ExpirationNotificationType type)
    {
        var manager = NotificationManagerCompat.From(_context);
        if (manager == null || !CanPostNotifications())
            return Task.FromResult(false);

        var builder = new NotificationCompat.Builder(_context, ReminderChannelId);
        if (MainActivity.IsForeground)
            builder.SetSilent(true);
        else if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            builder.SetPriority(NotificationCompat.PriorityHigh);
            builder.SetDefaults(NotificationCompat.DefaultSound | NotificationCompat.DefaultVibrate);
        }
        builder.SetSmallIcon(Resource.Drawable.stokedup_notification);
        builder.SetContentTitle("Stokpile Expiration Reminder");
        builder.SetContentIntent(OpenAlertsIntent());
        builder.SetContentText(message);
        builder.SetStyle(new NotificationCompat.BigTextStyle().BigText(message));
        builder.SetAutoCancel(true);
        builder.SetOnlyAlertOnce(true);
        builder.SetTimeoutAfter((long)(DateTime.Today.AddDays(1) - DateTime.Now).TotalMilliseconds);
        manager.Notify(ReminderTag(type), itemId, builder.Build());
        return Task.FromResult(true);
    }

    public async Task<bool> ShowOrUpdateNotificationAsync(int unreadCount)
    {
        if (unreadCount <= 0)
        {
            await CancelNotificationAsync();
            return false;
        }

        if (!CanPostNotifications(ChannelId))
        {
            await CancelNotificationAsync();
            return false;
        }

        var builder = new NotificationCompat.Builder(_context, ChannelId);

        builder.SetSmallIcon(Resource.Drawable.stokedup_notification);
        builder.SetContentTitle("StokedUp Expiration Alerts");
        builder.SetContentIntent(OpenAlertsIntent());
        builder.SetContentText(unreadCount == 1
                ? "You have 1 unread expiration alert."
                : $"You have {unreadCount} unread expiration alerts.");
        builder.SetNumber(unreadCount);
        builder.SetOnlyAlertOnce(true);
        builder.SetOngoing(true);
        builder.SetAutoCancel(false);
        builder.SetShowWhen(false);

        var notification = builder.Build();
        var notificationManager = NotificationManagerCompat.From(_context);

        if (notificationManager == null)
            return false;

        notificationManager.Notify(NotificationId, notification);
        return true;
    }

    public Task CancelNotificationAsync()
    {

        NotificationManagerCompat.From(_context)?.Cancel(NotificationId);
        return Task.CompletedTask;
    }

    private void CreateNotificationChannel()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;

        var manager =(NotificationManager?)_context.GetSystemService(Context.NotificationService);

        if (manager == null)
            return;

        if (manager.GetNotificationChannel(ReminderChannelId) == null)
        {
            var reminders = new NotificationChannel(ReminderChannelId,
                "Expiration Reminders", NotificationImportance.High);
            reminders.EnableVibration(true);
            manager.CreateNotificationChannel(reminders);
        }

        if (manager.GetNotificationChannel(ChannelId) != null)
            return;

        var channel = new NotificationChannel(
            ChannelId,
            "Expiration Alerts",
            NotificationImportance.Low)
        {
            Description = "Displays notifications for unread StokedUp expiration alerts."
        };

        channel.SetShowBadge(true);
        channel.SetSound(null, null);
        channel.EnableVibration(false);

        manager.CreateNotificationChannel(channel);
    }
}
