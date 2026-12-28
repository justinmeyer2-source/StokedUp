using StokedUp.Services;
using StokedUp.Views;

namespace StokedUp
{
    public sealed partial class App : Application
    {
        private readonly IThemeService _themeService;
        private readonly StokpilePage _stokpilePage;

        public App(StokpilePage stokpilePage, IThemeService themeService)
        {
            _stokpilePage = stokpilePage;
            _themeService = themeService;
            _themeService.SetTheme(_themeService.CurrentTheme, force:true);
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new NavigationPage(_stokpilePage));
        }
    }
}
