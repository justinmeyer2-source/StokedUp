using StokedUp.Models;
using StokedUp.ViewModels;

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

    private void OnCategoryBorderTapped(object? sender, TappedEventArgs e)
    {
        if (CategoryPicker.IsEnabled && !CategoryPicker.IsFocused)
            CategoryPicker.Focus();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_vm.BackToCancelCommand.CanExecute(null))
            _vm.BackToCancelCommand.Execute(null);

        return true;
    }

    public Task InitializeAsync(StokpileItemTable? item = null)
        => _vm.InitializeAsync(item);
}