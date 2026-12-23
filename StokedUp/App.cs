using StokedUp.Views;

namespace StokedUp
{
    public sealed partial class App(StokpilePage stokpilePage) : Application
    {
        protected override Window CreateWindow(IActivationState? activationState)
        {
            var navigation = new NavigationPage(stokpilePage);
#if ANDROID
            static void DismissKeyboard(object? sender, NavigationEventArgs args) =>
                (Platform.CurrentActivity as Platforms.Android.MainActivity)?.DismissKeyboard();
            navigation.Pushed += DismissKeyboard;
            navigation.Popped += DismissKeyboard;
            navigation.PoppedToRoot += DismissKeyboard;
#endif
            return new Window(navigation);
        }
    }
}
