using StokedUp.ViewModels;

namespace StokedUp.Views
{
    public partial class AddStokpileItemPage : ContentPage
    {
        public AddStokpileItemPage(AddStokpileItemViewModel viewModel)
        {
            InitializeComponent();

            BindingContext = viewModel;
        }
    }
}