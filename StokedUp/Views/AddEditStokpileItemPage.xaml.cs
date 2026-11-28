using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class AddEditStokpileItemPage : ContentPage
{
    public AddEditStokpileItemPage(AddEditStokpileItemPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}