using StokedUp.Models;
using Microsoft.Extensions.DependencyInjection;
using StokedUp.Views;

namespace StokedUp.Services
{
    public class NavigationService(IServiceProvider serviceProvider) : INavigationService
    {
        private readonly IServiceProvider _serviceProvider = serviceProvider;

        private static NavigationPage? CurrentNavigationPage =>
            Application.Current?.Windows.Count > 0
                ? Application.Current.Windows[0].Page as NavigationPage
                : null;

        public async Task NavigateToAsync(MainDestination destination)
        {
            var navigation = CurrentNavigationPage?.Navigation;
            if (navigation?.NavigationStack.FirstOrDefault() is not Page root)
                return;

            Page? page = destination switch
            {
                MainDestination.Stokpile when root is not StokpilePage =>
                    _serviceProvider.GetRequiredService<StokpilePage>(),
                MainDestination.ShoppingList when root is not ShoppingListPage =>
                    _serviceProvider.GetRequiredService<ShoppingListPage>(),
                MainDestination.ExpirationAlerts when root is not ExpirationAlertsPage =>
                    _serviceProvider.GetRequiredService<ExpirationAlertsPage>(),
                MainDestination.Settings when root is not SettingsPage =>
                    _serviceProvider.GetRequiredService<SettingsPage>(),
                _ => null
            };

            if (page is null)
                return;

            NavigationPage.SetHasNavigationBar(page, false);
            navigation.InsertPageBefore(page, root);
            await navigation.PopToRootAsync();
        }

        public async Task OpenStokpileEditorAsync(StokpileItemTable? item = null)
        {
            var page = _serviceProvider.GetRequiredService<AddEditStokpileItemPage>();
            await page.InitializeAsync(item);
            await PushAsync(page);
        }

        public async Task OpenShoppingListEditorAsync(ShoppingListItemTable? item = null)
        {
            var page = _serviceProvider.GetRequiredService<AddEditShoppingListItemPage>();
            await page.InitializeAsync(item);
            await PushAsync(page);
        }

        private static async Task PushAsync(Page page)
        {
            if (CurrentNavigationPage is not { } navigationPage)
                return;

            NavigationPage.SetHasNavigationBar(page, false);
            await navigationPage.Navigation.PushAsync(page);
        }

        public async Task CloseEditorAsync(IItemEditor editor)
        {
            var navigationPage = CurrentNavigationPage;
            // A delayed save must never dismiss a newer editor or the root page.
            if (navigationPage?.CurrentPage is (AddEditStokpileItemPage or AddEditShoppingListItemPage) &&
                ReferenceEquals(navigationPage.CurrentPage.BindingContext, editor) &&
                navigationPage.Navigation.NavigationStack.Count > 1)
            {
                await navigationPage.PopAsync();
            }
        }
    }
}
