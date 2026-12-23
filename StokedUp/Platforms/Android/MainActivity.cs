#if ANDROID
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using EditText = Android.Widget.EditText;
using AndroidX.Core.View;
using StokedUp.Services;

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
    private ISettingsService Settings =>
        IPlatformApplication.Current!.Services.GetRequiredService<ISettingsService>();

    protected override void OnResume()
    {
        base.OnResume();
        if (Window is { } window)
            AndroidDisplayService.ApplyFullScreen(window, Settings.FullScreen && !_keyboardVisible);
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);

        // Dialogs can reveal the system bars without pausing the activity.
        if (hasFocus && Window is { } window && Settings.FullScreen)
            AndroidDisplayService.ApplyFullScreen(window, !_keyboardVisible);
    }

    private float _downX, _downY;
    private bool _tap;
    private int _touchSlop;

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e?.ActionMasked == MotionEventActions.Down)
        {
            _downX = e.RawX;
            _downY = e.RawY;
            _tap = true;
        }
        else if (e != null && (Math.Abs(e.RawX - _downX) > _touchSlop ||
                 Math.Abs(e.RawY - _downY) > _touchSlop || e.PointerCount > 1))
            _tap = false;

        // Let Android move focus to another editor before deciding to dismiss.
        if (!_tap || e?.ActionMasked != MotionEventActions.Up || CurrentFocus is not EditText editor)
            return base.DispatchTouchEvent(e);

        using var bounds = new global::Android.Graphics.Rect();
        var outside = editor.GetGlobalVisibleRect(bounds) &&
            !bounds.Contains((int)e.RawX, (int)e.RawY);
        var handled = base.DispatchTouchEvent(e);
        if (outside && CurrentFocus == editor)
            DismissKeyboard();
        return handled;
    }

    internal void DismissKeyboard()
    {
        if (CurrentFocus is not EditText editor || Window is not { } window)
            return;

        WindowCompat.GetInsetsController(window, editor)?.Hide(WindowInsetsCompat.Type.Ime());
        editor.ClearFocus();
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _touchSlop = ViewConfiguration.Get(this)!.ScaledTouchSlop;

        // Ensure content never goes under the top bar or navigation bar.
        // Eliminates occasional header/nav cut-off on the emulator.
        var rootView = Window?.DecorView.FindViewById(global::Android.Resource.Id.Content);
        if (rootView is not null)
        {
            ViewCompat.SetOnApplyWindowInsetsListener(rootView, new SystemBarPaddingListener(this));
            rootView.LayoutChange += (_, _) =>
            {
                if (_keyboardVisible && CurrentFocus is EditText editor)
                {
                    using var rect = new global::Android.Graphics.Rect(0, 0, editor.Width, editor.Height);
                    editor.RequestRectangleOnScreen(rect, true);
                }
            };
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
                rootView.SetWindowInsetsAnimationCallback(new KeyboardAnimation(this));
            else
                ObserveKeyboard(Window!.DecorView);
        }
    }

    private bool _keyboardVisible;

    [System.Runtime.Versioning.SupportedOSPlatform("android30.0")]
    private sealed class KeyboardAnimation(MainActivity activity)
        : WindowInsetsAnimation.Callback((int)WindowInsetsAnimationDispatchMode.ContinueOnSubtree)
    {
        public override WindowInsets OnProgress(WindowInsets insets, IList<WindowInsetsAnimation> runningAnimations)
            => insets;

        public override void OnEnd(WindowInsetsAnimation animation)
        {
            base.OnEnd(animation);
            if ((animation.TypeMask & WindowInsets.Type.Ime()) == 0)
                return;

            // Predictive Back can finish after the initial inset change.
            activity.Window?.DecorView.Post(() =>
            {
                if (activity.IsDestroyed || activity.Window is not { } window || !activity.Settings.FullScreen)
                    return;
                var current = window.DecorView.RootWindowInsets;
                if (current?.IsVisible(WindowInsets.Type.Ime()) == false && !activity._keyboardVisible)
                    AndroidDisplayService.ApplyFullScreen(window, true);
            });
        }
    }

    private void ObserveKeyboard(global::Android.Views.View decor)
    {
        // Older immersive Android windows can report zero IME insets.
        var frame = new global::Android.Graphics.Rect();
        var threshold = 100 * Resources!.DisplayMetrics!.Density;
        decor.ViewTreeObserver!.GlobalLayout += (_, _) =>
        {
            decor.GetWindowVisibleDisplayFrame(frame);
            var visible = decor.Height - frame.Bottom > threshold ||
                ViewCompat.GetRootWindowInsets(decor)?.IsVisible(WindowInsetsCompat.Type.Ime()) == true;
            SetKeyboardVisible(visible);
        };
    }

    private void SetKeyboardVisible(bool visible)
    {
        if (visible == _keyboardVisible)
            return;

        _keyboardVisible = visible;
        // Apply after the current insets dispatch, including gesture-driven hides.
        Window?.DecorView.Post(() =>
        {
            if (!IsDestroyed && Window is { } window && Settings.FullScreen)
                AndroidDisplayService.ApplyFullScreen(window, !_keyboardVisible);
        });
    }

    private sealed class SystemBarPaddingListener(MainActivity activity) : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? v, WindowInsetsCompat? insets)
        {
            if (v is null || insets is null)
                return insets;

            if (OperatingSystem.IsAndroidVersionAtLeast(30))
                activity.SetKeyboardVisible(insets.IsVisible(WindowInsetsCompat.Type.Ime()));

            // On edge-to-edge windows reserve the larger of the IME and navigation
            // insets. Older Android already resizes the content via AdjustResize.
            var types = WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout();
            if (OperatingSystem.IsAndroidVersionAtLeast(35))
                types |= WindowInsetsCompat.Type.Ime();
            var bars = insets.GetInsets(types);
            if (bars is not null)
            {
                v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            }

            return insets;
        }
    }
}
#endif
