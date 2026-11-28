using StokedUp.Views;

namespace StokedUp;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(nameof(AddEditStokpileItemPage), typeof(AddEditStokpileItemPage));
    }
}