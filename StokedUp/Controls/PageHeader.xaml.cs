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

        bool spacious = width >= 600 && Window?.Height >= 480;
        Logo.IsVisible = width >= 400;
        Logo.WidthRequest = Logo.HeightRequest = spacious ? 96 : 44;
        Heading.FontSize = spacious ? 34 : 20;
        Heading.Margin = spacious ? TitleMargin : Thickness.Zero;
        HeaderGrid.Padding = spacious ? new Thickness(20, 10, 20, 12) : new Thickness(8, 4);
    }
}
