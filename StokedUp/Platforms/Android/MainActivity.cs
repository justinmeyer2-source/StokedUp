#if ANDROID
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.View;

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
    public bool FullScreen
    {
        get => Preferences.Default.Get(nameof(FullScreen), true);
        set
        {
            Preferences.Default.Set(nameof(FullScreen), value);
            ApplyFullScreen();
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        ApplyFullScreen();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);

        // Dialogs can reveal the system bars without pausing the activity.
        if (hasFocus && FullScreen)
            ApplyFullScreen();
    }

    private void ApplyFullScreen()
    {
        if (Window is not { } window)
            return;

        var controller = WindowCompat.GetInsetsController(window, window.DecorView);
        if (controller is null)
            return;

        int bars = WindowInsetsCompat.Type.SystemBars();
        if (FullScreen)
        {
            controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
            controller.Hide(bars);
        }
        else
        {
            controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorDefault;
            controller.Show(bars);
        }
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Ensure content never goes under the top bar or navigation bar.
        // Eliminates occasional header/nav cut-off on the emulator.
        var rootView = Window?.DecorView.FindViewById(global::Android.Resource.Id.Content);
        if (rootView is not null)
        {
            ViewCompat.SetOnApplyWindowInsetsListener(rootView, new SystemBarPaddingListener());
        }
    }

    private sealed class SystemBarPaddingListener : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? v, WindowInsetsCompat? insets)
        {
            if (v is null || insets is null)
                return insets;

            var bars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout());
            if (bars is not null)
            {
                v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            }

            return insets;
        }
    }
}
#endif
