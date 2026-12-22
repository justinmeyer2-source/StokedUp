using System.Windows.Input;
using StokedUp.Services;

namespace StokedUp.Controls;

public sealed class EditorHeader : Grid
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(EditorHeader), string.Empty);
    public static readonly BindableProperty BackCommandProperty =
        BindableProperty.Create(nameof(BackCommand), typeof(ICommand), typeof(EditorHeader));
    public static readonly BindableProperty SaveCommandProperty =
        BindableProperty.Create(nameof(SaveCommand), typeof(ICommand), typeof(EditorHeader));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public ICommand BackCommand { get => (ICommand)GetValue(BackCommandProperty); set => SetValue(BackCommandProperty, value); }
    public ICommand SaveCommand { get => (ICommand)GetValue(SaveCommandProperty); set => SetValue(SaveCommandProperty, value); }

    private readonly Label _title = new()
    {
        FontAttributes = FontAttributes.Bold,
        HorizontalTextAlignment = TextAlignment.Center,
        VerticalTextAlignment = TextAlignment.Center,
        LineBreakMode = LineBreakMode.WordWrap
    };
    private readonly Button _back = ActionButton("←", Colors.Black);
    private readonly Button _save = ActionButton("Save", Color.FromArgb("#247531"));

    public EditorHeader()
    {
        ColumnDefinitions = new ColumnDefinitionCollection(
            new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star),
            new ColumnDefinition(GridLength.Auto));
        ColumnSpacing = 4;
        SemanticProperties.SetDescription(_back, "Back");
        _back.SetBinding(Button.CommandProperty, static (EditorHeader h) => h.BackCommand, source: this);
        _save.SetBinding(Button.CommandProperty, static (EditorHeader h) => h.SaveCommand, source: this);
        _title.SetBinding(Label.TextProperty, static (EditorHeader h) => h.Title, source: this);
        this.Add(_back, 0);
        this.Add(_title, 1);
        this.Add(_save, 2);
    }

    private static Button ActionButton(string text, Color color) => new()
    {
        Text = text, TextColor = color, BackgroundColor = Colors.Transparent,
        FontAttributes = FontAttributes.Bold, Padding = new Thickness(6, 0),
        MinimumHeightRequest = 48, MinimumWidthRequest = 48, VerticalOptions = LayoutOptions.Center
    };

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        var metrics = LayoutMetrics.For(width, Window?.Height ?? 0);
        Padding = new Thickness(metrics.Gutter, metrics.Gutter / 2);
        _back.FontSize = metrics.Title + 6;
        _title.FontSize = metrics.Title;
        _save.FontSize = metrics.Title - 2;
    }
}
