namespace StokedUp.Controls;

public partial class AppHeader : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(AppHeader), string.Empty);

    public static readonly BindableProperty TopRightContentProperty =
        BindableProperty.Create(nameof(TrailingContent), typeof(View), typeof(AppHeader));

    // default
    public static readonly BindableProperty TitleMarginProperty =
    BindableProperty.Create(nameof(TitleMargin), typeof(Thickness), typeof(AppHeader), new Thickness(0, 0, 0, 0)); 

    public Thickness TitleMargin
    {
        get => (Thickness)GetValue(TitleMarginProperty);
        set => SetValue(TitleMarginProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public View? TrailingContent
    {
        get => (View?)GetValue(TopRightContentProperty);
        set => SetValue(TopRightContentProperty, value);
    }

    public AppHeader()
    {
        InitializeComponent();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0)
            return;

        var metrics = Services.LayoutMetrics.For(width, Window?.Height ?? 0);
        Logo.WidthRequest = Logo.HeightRequest = metrics.Logo;
        Heading.FontSize = metrics.Title;
        Heading.Margin = width >= 600 ? TitleMargin : Thickness.Zero;
        HeaderGrid.Padding = new Thickness(metrics.Gutter, metrics.Gutter / 2);
    }
}
