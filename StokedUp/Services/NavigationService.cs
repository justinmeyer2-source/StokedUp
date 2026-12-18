using StokedUp.Models;
using Microsoft.Extensions.DependencyInjection;
using StokedUp.ViewModels;
using StokedUp.Views;

namespace StokedUp.Services
{
    public interface INavigationService
    {
        Task NavigateToAsync(string pageName);
        Task PushAsync(Page page);
        Task PushAddEditStokpileItemPageAsync(StokpileItemTable? stokpileItemToEdit = null);
        Task PopAddEditStokpileItemPageAsync(AddEditStokpileItemPageViewModel viewModel);
        Task PushAddEditShoppingListItemPageAsync(ShoppingListItemTable? shoppingListItemToEdit = null);
        Task PopAddEditShoppingListItemPageAsync(AddEditShoppingListItemPageViewModel viewModel);
    }

    public class NavigationService(IServiceProvider serviceProvider) : INavigationService
    {
        private readonly IServiceProvider _serviceProvider = serviceProvider;

        private static NavigationPage? CurrentNavigationPage =>
            Application.Current?.Windows.Count > 0
                ? Application.Current.Windows[0].Page as NavigationPage
                : null;

        public async Task NavigateToAsync(string pageName)
        {
            if (CurrentNavigationPage == null)
                return;

            Page rootPage = CurrentNavigationPage.Navigation.NavigationStack[0];

            //do not navigate to page if already selected
            if (rootPage.GetType().Name == $"{pageName}Page")
                return;

            Page? page = pageName switch
            {
                "Stokpile" =>
                    _serviceProvider.GetRequiredService<StokpilePage>(),

                "ShoppingList" =>
                    _serviceProvider.GetRequiredService<ShoppingListPage>(),

                "ExpirationAlerts" =>
                    _serviceProvider.GetRequiredService<ExpirationAlertsPage>(),

                "Settings" =>
                    _serviceProvider.GetRequiredService<SettingsPage>(),

                _ => null
            };

            if (page == null)
                return;

            //replace root page instead of stacking main pages
            NavigationPage.SetHasNavigationBar(page, false);

            CurrentNavigationPage.Navigation.InsertPageBefore(page, rootPage);

            await CurrentNavigationPage.Navigation.PopToRootAsync();
        }

        //push secondary pages onto navigation stack
        public async Task PushAsync(Page page)
        {
            if (CurrentNavigationPage == null)
                return;

            NavigationPage.SetHasNavigationBar(page, false);

            await CurrentNavigationPage.Navigation.PushAsync(page);
        }

        public async Task PushAddEditStokpileItemPageAsync(StokpileItemTable? stokpileItemToEdit = null)
        {

            var page = _serviceProvider.GetRequiredService<AddEditStokpileItemPage>();

            await page.InitializeAsync(stokpileItemToEdit);

            await PushAsync(page);
        }

        public async Task PopAddEditStokpileItemPageAsync(AddEditStokpileItemPageViewModel viewModel)
        {
            var navigationPage = CurrentNavigationPage;
            if (navigationPage?.CurrentPage is AddEditStokpileItemPage page &&
                ReferenceEquals(page.BindingContext, viewModel) &&
                navigationPage.Navigation.NavigationStack.Count > 1)
            {
                await navigationPage.PopAsync();
            }
        }

        public async Task PushAddEditShoppingListItemPageAsync(ShoppingListItemTable? shoppingListItemToEdit = null)
        {

            var page = _serviceProvider.GetRequiredService<AddEditShoppingListItemPage>();

            await page.InitializeAsync(shoppingListItemToEdit);

            await PushAsync(page);
        }

        public async Task PopAddEditShoppingListItemPageAsync(AddEditShoppingListItemPageViewModel viewModel)
        {
            var navigationPage = CurrentNavigationPage;
            if (navigationPage?.CurrentPage is AddEditShoppingListItemPage page &&
                ReferenceEquals(page.BindingContext, viewModel) &&
                navigationPage.Navigation.NavigationStack.Count > 1)
            {
                await navigationPage.PopAsync();
            }
        }
    }
}
