using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Windows.Input;

namespace StokedUp.Controls;

public partial class NavigationBar : ContentView
{
    private IExpirationAlertService? _expirationAlertService;
    private static int _cachedUnreadAlertCount;
    private static bool _hasLoadedUnreadAlertCount;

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

    public static readonly BindableProperty UnreadAlertCountProperty =
        BindableProperty.Create(
            nameof(UnreadAlertCount),
            typeof(int),
            typeof(NavigationBar),
            defaultValue: 0);

    public static readonly BindableProperty HasUnreadAlertsProperty =
       BindableProperty.Create(
           nameof(HasUnreadAlerts),
           typeof(bool),
           typeof(NavigationBar),
           defaultValue: false);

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
    public int UnreadAlertCount
    {
        get => (int)GetValue(UnreadAlertCountProperty);
        set => SetValue(UnreadAlertCountProperty, value);
    }

    public bool HasUnreadAlerts
    {
        get => (bool)GetValue(HasUnreadAlertsProperty);
        set => SetValue(HasUnreadAlertsProperty, value);
    }

    public NavigationBar()
    {
        InitializeComponent();

        _expirationAlertService = Application.Current?.Handler?.MauiContext?.Services
                .GetService<IExpirationAlertService>();

        if (_hasLoadedUnreadAlertCount)
        {
            UnreadAlertCount = _cachedUnreadAlertCount;
            HasUnreadAlerts = _cachedUnreadAlertCount > 0;
        }

        Loaded += NavigationBar_Loaded;
        Unloaded += NavigationBar_Unloaded;
    }

    private async void NavigationBar_Loaded(object? sender, EventArgs e)
    {
        _expirationAlertService ??=
            Application.Current?.Handler?.MauiContext?.Services.GetService<IExpirationAlertService>();

        if (_expirationAlertService == null)
            return;

        _expirationAlertService.UnreadAlertCountChanged -= OnUnreadAlertCountChanged;
        _expirationAlertService.UnreadAlertCountChanged += OnUnreadAlertCountChanged;

        await RefreshUnreadAlertCountAsync();
    }

    private void NavigationBar_Unloaded(object? sender, EventArgs e)
    {
        if (_expirationAlertService != null)
        {
            _expirationAlertService.UnreadAlertCountChanged -= OnUnreadAlertCountChanged;
        }
    }

    private void OnUnreadAlertCountChanged(object? sender, int count)
    {
        _cachedUnreadAlertCount = count;
        _hasLoadedUnreadAlertCount = true;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            UnreadAlertCount = count;
            HasUnreadAlerts = count > 0;
        });
    }

    public async Task RefreshUnreadAlertCountAsync()
    {
        if (_expirationAlertService == null)
            return;

        try
        {
            int count = await _expirationAlertService.GetUnreadAlertCountAsync();

            _cachedUnreadAlertCount = count;
            _hasLoadedUnreadAlertCount = true;

            UnreadAlertCount = count;
            HasUnreadAlerts = count > 0;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Unable to refresh expiration alert badge: {ex.Message}");
        }
    }
}