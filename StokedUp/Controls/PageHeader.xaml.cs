namespace StokedUp.Controls;

public partial class AppHeader : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(AppHeader), string.Empty);

    public static readonly BindableProperty TopRightContentProperty =
        BindableProperty.Create(nameof(TrailingContent), typeof(View), typeof(AppHeader));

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
}