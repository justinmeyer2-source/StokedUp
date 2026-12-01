using StokedUp.ViewModels;
using StokedUp.Models;

namespace StokedUp.Views;

public partial class AddEditStokpileItemPage : ContentPage
{
    private readonly AddEditStokpileItemPageViewModel _vm;

    public AddEditStokpileItemPage(AddEditStokpileItemPageViewModel viewModel)
    {
        InitializeComponent();

        _vm = viewModel;
        BindingContext = _vm;
    }

    public Task InitializeAsync(StokpileItemTable? item = null)
        => _vm.InitializeAsync(item);
}