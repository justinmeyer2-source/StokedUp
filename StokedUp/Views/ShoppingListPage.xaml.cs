using StokedUp.Services;
using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class ShoppingListPage : ContentPage
{
    public ShoppingListPage(MainPagesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}