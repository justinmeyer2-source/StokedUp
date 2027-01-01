#if ANDROID
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.View;
using StokedUp.Services.Interfaces;

namespace StokedUp.Platforms.Android;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, Exported = true, WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges =
        ConfigChanges.ScreenSize |
        ConfigChanges.Orientation |
        ConfigChanges.UiMode |
        ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize |
        ConfigChanges.Density)]

public sealed class MainActivity : MauiAppCompatActivity
{
    internal const string OpenExpirationAlerts = "com.example.stokedup.OPEN_EXPIRATION_ALERTS";
    private bool _openAlerts;
    private static int _resumedActivities;
    internal static bool IsForeground => Volatile.Read(ref _resumedActivities) > 0;

    protected override void OnResume()
    {
        Interlocked.Increment(ref _resumedActivities);
        base.OnResume();
    }

    protected override void OnPause()
    {
        Interlocked.Decrement(ref _resumedActivities);
        base.OnPause();
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _openAlerts = savedInstanceState == null && Intent?.Action == OpenExpirationAlerts &&
            !Intent.Flags.HasFlag(ActivityFlags.LaunchedFromHistory);

        // Ensure content never goes under the top bar or navigation bar.
        // Eliminates occasional header/nav cut-off on the emulator.
        var rootView = Window?.DecorView.FindViewById(global::Android.Resource.Id.Content);
        if (rootView is not null)
        {
            ViewCompat.SetOnApplyWindowInsetsListener(rootView, new SystemBarPaddingListener());
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        _openAlerts = intent?.Action == OpenExpirationAlerts;
    }

    protected override async void OnPostResume()
    {
        base.OnPostResume();
        // Wait for the MAUI window on cold start and consume each tap just once.
        if (!_openAlerts)
            return;
        _openAlerts = false;
        try
        {
            var navigation = IPlatformApplication.Current!.Services.GetRequiredService<INavigationService>();
            await navigation.NavigateToAsync("ExpirationAlerts");
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("StokedUp", ex.ToString());
        }
    }

    private sealed class SystemBarPaddingListener : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? v, WindowInsetsCompat? insets)
        {
            if (v is null || insets is null)
                return insets;

            var bars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars());
            if (bars is not null)
            {
                v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            }

            return insets;
        }
    }
}
#endif
