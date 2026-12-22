using AndroidX.Core.View;
using StokedUp.Services;

namespace StokedUp.Platforms.Android;

public sealed class AndroidDisplayService : IDisplayService
{
    public void ApplyFullScreen(bool enabled)
    {
        if (Platform.CurrentActivity?.Window is { } window)
            ApplyFullScreen(window, enabled);
    }

    internal static void ApplyFullScreen(global::Android.Views.Window window, bool enabled)
    {
        var controller = WindowCompat.GetInsetsController(window, window.DecorView);
        if (controller is null)
            return;

        // Edge-to-edge draws the navigation bar over the app's white pages.
        // Older Android versions keep their opaque system bar and theme icons.
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            window.NavigationBarContrastEnforced = true;
            controller.AppearanceLightNavigationBars = true;
        }

        int bars = WindowInsetsCompat.Type.SystemBars();
        if (enabled)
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
}
