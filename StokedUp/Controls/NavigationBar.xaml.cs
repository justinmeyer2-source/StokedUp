using System.Windows.Input;

namespace StokedUp.Controls;

public partial class NavigationBar : ContentView
{
    public static readonly BindableProperty SelectedTabProperty =
        BindableProperty.Create(
            nameof(SelectedTab),
            typeof(string),
            typeof(NavigationBar),
            defaultValue: "Stokpile",
            propertyChanged: OnSelectedTabChanged);

    public static readonly BindableProperty NavigateCommandProperty =
        BindableProperty.Create(
            nameof(NavigateCommand),
            typeof(ICommand),
            typeof(NavigationBar));

    public string SelectedTab
    {
        get => (string)GetValue(SelectedTabProperty);
        set => SetValue(SelectedTabProperty, value);
    }

    public ICommand NavigateCommand
    {
        get => (ICommand)GetValue(NavigateCommandProperty);
        set => SetValue(NavigateCommandProperty, value);
    }

    public NavigationBar()
    {
        InitializeComponent();

        UpdateSelectedState(SelectedTab);
        Loaded += OnNavigationBarLoaded;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        var metrics = Services.LayoutMetrics.For(width, Window?.Height ?? 0, GetFontScale());
        LblShoppingList.Text = metrics.ShortTabLabels ? "List" : "Shopping List";
        LblExpirationAlerts.Text = metrics.ShortTabLabels ? "Alerts" : "Expiration Alerts";
        TabGrid.Padding = new Thickness(metrics.Gutter, 5, metrics.Gutter, metrics.Gutter + 4);
        TabGrid.ColumnSpacing = Math.Round(metrics.Gutter / 3);
        foreach (var child in TabGrid.Children)
        {
            if (child is Border { Content: Label label } tab)
            {
                tab.MinimumHeightRequest = metrics.TabHeight;
                label.FontSize = metrics.TabFont;
            }
        }
    }

    private static double GetFontScale()
    {
#if ANDROID
        return Platform.CurrentActivity?.Resources?.Configuration?.FontScale ?? 1;
#else
        return 1;
#endif
    }

    private void OnNavigationBarLoaded(object? sender, EventArgs e)
    {
        UpdateSelectedState(SelectedTab ?? "Stokpile");
    }

    protected override void OnParentChanged()
    {
        base.OnParentChanged();

        if (Parent != null)
        {
            UpdateSelectedState(SelectedTab ?? "Stokpile");
        }
    }

    private static void OnSelectedTabChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is NavigationBar navBar && newValue is string tab)
        {
            navBar.UpdateSelectedState(tab);
        }
    }

    private void UpdateSelectedState(string selected)
    {
        if (BtnStokpile == null || BtnShopping == null ||
            BtnExpirationAlerts == null || BtnSettings == null)
            return;

        // Reset all
        SetButtonState(BtnStokpile, LblStokpile, false);
        SetButtonState(BtnShopping, LblShoppingList, false);
        SetButtonState(BtnExpirationAlerts, LblExpirationAlerts, false);
        SetButtonState(BtnSettings, LblSettings, false);

        // Highlight selected tab/page
        switch (selected)
        {
            case "Stokpile":
                SetButtonState(BtnStokpile, LblStokpile, true);
                break;
            case "ShoppingList":
                SetButtonState(BtnShopping, LblShoppingList, true);
                break;
            case "ExpirationAlerts":
                SetButtonState(BtnExpirationAlerts, LblExpirationAlerts, true);
                break;
            case "Settings":
                SetButtonState(BtnSettings, LblSettings, true);
                break;
        }
    }

    private void SetButtonState(Border border, Label label, bool isSelected)
    {
        border.BackgroundColor = isSelected ? Colors.LightGray : Colors.Transparent;
        label.FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None;
    }
}
