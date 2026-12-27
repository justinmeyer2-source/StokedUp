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

    public static readonly BindableProperty HeaderTextAlignmentProperty =
    BindableProperty.Create(nameof(HeaderTextAlignment), typeof(TextAlignment), typeof(AppHeader), TextAlignment.Center); 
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

    public TextAlignment HeaderTextAlignment
    {
        get => (TextAlignment)GetValue(HeaderTextAlignmentProperty);
        set => SetValue(HeaderTextAlignmentProperty, value);
    }
    public AppHeader()
    {
        InitializeComponent();
    }
}
