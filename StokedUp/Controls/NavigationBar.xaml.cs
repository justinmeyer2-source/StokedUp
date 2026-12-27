using System.Windows.Input;

namespace StokedUp.Controls;

public partial class NavigationBar : ContentView
{
    public static readonly BindableProperty SelectedTabProperty =
        BindableProperty.Create(
            nameof(SelectedTab),
            typeof(string),
            typeof(NavigationBar),
            defaultValue: "Stokpile");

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
    }

   

    
}
