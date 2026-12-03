using StokedUp.Controls;
using StokedUp.Services;
using StokedUp.ViewModels;

namespace StokedUp.Views;

public abstract class MainDestinationPage : ContentPage
{
    protected MainDestinationPage(INavigationService navigationService, string title, string selectedTab)
    {
        Title = title;
        var viewModel = new MainPagesViewModel(navigationService);
        BindingContext = viewModel;

        var heading = new Label
        {
            Text = title,
            FontSize = 26,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.Black,
            Margin = new Thickness(20, 16)
        };
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);

        var navigationBar = new NavigationBar
        {
            SelectedTab = selectedTab,
            NavigateCommand = viewModel.NavigateCommand
        };

        var layout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        layout.Add(heading, 0, 0);
        layout.Add(navigationBar, 0, 2);

        BackgroundColor = Colors.White;
        Content = layout;
    }
}

public sealed class ShoppingListPage(INavigationService navigationService)
    : MainDestinationPage(navigationService, "Shopping List", "ShoppingList")
{ }

public sealed class ExpirationAlertsPage(INavigationService navigationService)
    : MainDestinationPage(navigationService, "Expiration Alerts", "ExpirationAlerts")
{ }

public sealed class SettingsPage(INavigationService navigationService)
    : MainDestinationPage(navigationService, "Settings", "Settings")
{ }
