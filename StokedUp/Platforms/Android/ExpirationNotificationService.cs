
using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using StokedUp.Services.Interfaces;
using System.Runtime.Versioning;

namespace StokedUp.Platforms.Android;

[SupportedOSPlatform("android")]
public sealed class ExpirationNotificationService
    : IExpirationNotificationService
{
    private const string ChannelId = "stokedup_badge";
    private const int NotificationId = 4201;

    private readonly Context _context =
        global::Android.App.Application.Context;

    public async Task<bool> RequestPermissionAsync()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            var status =
                await Microsoft.Maui.ApplicationModel.Permissions
                    .CheckStatusAsync<
                        Microsoft.Maui.ApplicationModel.Permissions.PostNotifications>();

            if (status != Microsoft.Maui.ApplicationModel.PermissionStatus.Granted)
            {
                await Microsoft.Maui.ApplicationModel.Permissions
                    .RequestAsync<
                        Microsoft.Maui.ApplicationModel.Permissions.PostNotifications>();
            }
        }

        return await AreNotificationsEnabledAsync();
    }

    // STOK-299: Check whether Android allows StokedUp
    // to display device notifications.
    public Task<bool> AreNotificationsEnabledAsync()
    {
        var notificationManager =
            NotificationManagerCompat.From(_context);

        bool enabled =
            notificationManager?.AreNotificationsEnabled() ?? false;

        return Task.FromResult(enabled);
    }

    public Task OpenNotificationSettingsAsync()
    {
        return Microsoft.Maui.ApplicationModel.MainThread
            .InvokeOnMainThreadAsync(() =>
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

    public async Task ShowOrUpdateNotificationAsync(int unreadCount)
    {
        if (unreadCount <= 0)
        {
            await CancelNotificationAsync();
            return;
        }

        // Check permission only on Android 13 and later.
        if (!await AreNotificationsEnabledAsync())
        {
            await CancelNotificationAsync();
            return;
        }

        // Android 8+ requires a notification channel.
        CreateNotificationChannel();

        var builder = new NotificationCompat.Builder(_context, ChannelId);

        builder.SetSmallIcon(Resource.Drawable.stokedup_notification);
        builder.SetContentTitle("StokedUp Expiration Alerts");
        builder.SetContentText(unreadCount == 1
                ? "You have 1 unread expiration alert."
                : $"You have {unreadCount} unread expiration alerts.");
        builder.SetNumber(unreadCount);
        builder.SetOnlyAlertOnce(true);
        builder.SetAutoCancel(false);
        builder.SetShowWhen(false);

        var notification = builder.Build();

        var notificationManager = NotificationManagerCompat.From(_context);

        notificationManager?.Notify(NotificationId, notification);
    }

    public Task CancelNotificationAsync()
    {
        var notificationManager = NotificationManagerCompat.From(_context);

        notificationManager?.Cancel(NotificationId);

        return Task.CompletedTask;
    }

    private void CreateNotificationChannel()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;

        var manager =
            (NotificationManager?)_context.GetSystemService(
                Context.NotificationService);

        if (manager == null)
            return;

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
