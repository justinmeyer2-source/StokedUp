using StokedUp.Views;

namespace StokedUp
{
    public sealed partial class App(StokpilePage stokpilePage) : Application
    {
        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new NavigationPage(stokpilePage));
        }
    }
}
