using Microsoft.Maui.ApplicationModel;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using StokedUp.ViewModels;
using System.Linq;

namespace StokedUp.Tests;

public class SettingsPageViewModelTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db3");
    private readonly LocalDatabase _database;
    private readonly RecordingCategoryService _categoryService;

    private readonly Dialogs _dialogs = new();
    private readonly SettingsService _settingsService = new();
    private readonly FakeExpirationAlertService _expirationAlertService = new();

    private readonly FakeThemeService _themeService = new();
    private readonly SettingsPageViewModel _page;

    public SettingsPageViewModelTests()
    {
        _database = new LocalDatabase(_path);
        _categoryService = new RecordingCategoryService(new CategoryService(_database));
        _page = new SettingsPageViewModel(_categoryService, null!, _dialogs, _settingsService, _expirationAlertService, _themeService);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    [Fact]
    public void NotificationToggle_RequestsOnlyWhenEnabled_AndAllowsRetryAfterDenial()
    {
        _page.SendExpirationNotifications = false;
        Assert.Equal(0, _expirationAlertService.PermissionRequestCount);
        Assert.False(_settingsService.SendExpirationNotifications);

        _expirationAlertService.SystemNotificationsEnabled = false;
        _page.SendExpirationNotifications = true;
        Assert.Equal(1, _expirationAlertService.PermissionRequestCount);
        Assert.True(_page.IsNotificationPermissionBlocked);

        _page.SendExpirationNotifications = false;
        _expirationAlertService.SystemNotificationsEnabled = true;
        _page.SendExpirationNotifications = true;
        Assert.Equal(2, _expirationAlertService.PermissionRequestCount);
        Assert.True(_settingsService.SendExpirationNotifications);
        Assert.False(_page.IsNotificationPermissionBlocked);
        Assert.Empty(_dialogs.Alerts);
    }

    private sealed class FakeThemeService : IThemeService
    {
        public AppThemeMode SelectedTheme { get; private set; } = AppThemeMode.System;
        public AppThemeMode EffectiveTheme { get; private set; } = AppThemeMode.Light;
        public AppThemeMode CurrentTheme => EffectiveTheme;

        public int SetThemeCalls { get; private set; }
        public bool LastForce { get; private set; }

        public void SetTheme(AppThemeMode theme, bool force = false)
        {
            SetThemeCalls++;
            LastForce = force;
            SelectedTheme = theme;
            EffectiveTheme = theme == AppThemeMode.System ? AppThemeMode.Light : theme;
        }

        public void ToggleTheme()
        {
            AppThemeMode next = SelectedTheme switch
            {
                AppThemeMode.System => AppThemeMode.Light,
                AppThemeMode.Light => AppThemeMode.Dark,
                _ => AppThemeMode.System
            };

            SetTheme(next);
        }
    }

    private sealed class RecordingCategoryService(ICategoryService inner) : ICategoryService
    {
        public List<int> DeleteRequests { get; } = [];

        public Task<bool> DeleteCategoryAsync(int categoryId)
        {
            DeleteRequests.Add(categoryId);
            return inner.DeleteCategoryAsync(categoryId);
        }

        public Task<List<CategoryTable>> GetCategoryRecordsAsync() => inner.GetCategoryRecordsAsync();
        public Task<List<string>> GetCategoryNamesAsync() => inner.GetCategoryNamesAsync();
        public Task<(string Name, bool WasCreated)> AddCategoryAsync(string name) => inner.AddCategoryAsync(name);
        public Task UpdateCategoryAsync(CategoryTable category) => inner.UpdateCategoryAsync(category);
        public Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories) =>
            inner.UpdateCategoryOrderAsync(categories);
    }

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();
        File.Delete(_path);
    }

    private async Task<CategoryTable> AddCategoryAsync(string name)
    {
        await _categoryService.AddCategoryAsync(name);

        var categories = await _categoryService.GetCategoryRecordsAsync();

        return Assert.Single(categories, category => category.Name == name);
    }

    private async Task LoadCategoriesAsync()
    {
        _page.ToggleCategoriesCommand.Execute(null);
        await WaitForIdleAsync();
    }

    private async Task WaitForIdleAsync()
    {
        var timeout = TimeSpan.FromSeconds(5);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        while (_page.IsBusy)
        {
            if (stopwatch.Elapsed >= timeout)
            {
                throw new TimeoutException(
                    "The SettingsPageViewModel did not finish its operation.");
            }

            await Task.Delay(10);
        }
    }

    [Fact]
    public void ExpirationAlertDays_ChangesRefreshUnreadAlertCount()
    {
        int originalRefreshCalls = _expirationAlertService.RefreshCalls;

        _page.ExpirationAlertDaysBefore = 5;

        Assert.Equal(5, _settingsService.ExpirationAlertDaysBefore);

        Assert.Equal(
            originalRefreshCalls + 1, _expirationAlertService.RefreshCalls);
    }

    [Theory]
    [InlineData(true, true, false, "")]
    [InlineData(true, false, true, "Notifications are blocked by Android. Enable them in your device settings.")]
    [InlineData(false, true, false, "")]
    [InlineData(false, false, false, "")]
    public async Task InitializeSettingsAsync_DisplaysCorrectNotificationStatus(
                        bool appEnabled,
                        bool systemEnabled,
                        bool expectedBlocked,
                        string expectedMessage)
    {
        await _settingsService
            .SetSendExpirationNotificationsAsync(appEnabled);

        _expirationAlertService.SystemNotificationsEnabled =
            systemEnabled;

        await _page.InitializeSettingsAsync();

        Assert.Equal(appEnabled, _page.SendExpirationNotifications);
        Assert.Equal(systemEnabled, _page.SystemNotificationsEnabled);
        Assert.Equal(expectedBlocked, _page.IsNotificationPermissionBlocked);
        Assert.Equal(expectedMessage, _page.NotificationStatusMessage);
    }

    [Fact]
    public async Task RefreshNotificationPermissionAsync_UpdatesRestoredPermission()
    {
        _expirationAlertService.SystemNotificationsEnabled = false;

        await _page.InitializeSettingsAsync();

        Assert.True(_page.IsNotificationPermissionBlocked);

        _expirationAlertService.SystemNotificationsEnabled = true;

        await _page.RefreshNotificationPermissionAsync();

        Assert.True(_page.SystemNotificationsEnabled);
        Assert.False(_page.IsNotificationPermissionBlocked);

        Assert.Equal(string.Empty, _page.NotificationStatusMessage);

        Assert.True(_settingsService.SendExpirationNotifications);

        Assert.Equal(
            0, _expirationAlertService.PermissionRequestCount);
    }

    [Fact]
    public async Task OpenNotificationSettingsCommand_OpensAndroidSettings()
    {
        _expirationAlertService.SystemNotificationsEnabled = false;

        await _page.InitializeSettingsAsync();

        _page.OpenNotificationSettingsCommand.Execute(null);

        Assert.Equal(
            1, _expirationAlertService.OpenSettingsCallCount);
    }

    [Fact]
    public async Task SendExpirationNotifications_PermissionDeniedPreservesPreference()
    {
        await _settingsService
            .SetSendExpirationNotificationsAsync(false);

        _expirationAlertService.SystemNotificationsEnabled = false;

        await _page.InitializeSettingsAsync();

        _page.SendExpirationNotifications = true;

        Assert.True(_settingsService.SendExpirationNotifications);
        Assert.True(_page.SendExpirationNotifications);
        Assert.False(_page.SystemNotificationsEnabled);
        Assert.True(_page.IsNotificationPermissionBlocked);

        Assert.Equal(
            1, _expirationAlertService.PermissionRequestCount);

        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task ToggleCategories_ExpandsAndLoadsCategories()
    {
        await LoadCategoriesAsync();

        Assert.True(_page.IsCategoriesExpanded);
        Assert.NotEmpty(_page.Categories);

        Assert.Equal(
            (await _categoryService.GetCategoryRecordsAsync()).Select(category => category.Id),
            _page.Categories.Select(category => category.Id));
    }

    [Fact]
    public async Task ToggleCategories_CollapsesWithoutReloading()
    {
        await LoadCategoriesAsync();

        var originalCount = _page.Categories.Count;

        _page.ToggleCategoriesCommand.Execute(null);
        await WaitForIdleAsync();

        Assert.False(_page.IsCategoriesExpanded);
        Assert.Equal(originalCount, _page.Categories.Count);
    }

    [Fact]
    public async Task AddCategory_AddsNewCategoryAndDisplaysSuccess()
    {
        await LoadCategoriesAsync();

        var existingCategories = await _categoryService.GetCategoryRecordsAsync();


        Assert.DoesNotContain(
           existingCategories,
           category => category.NameKey == "bakery");

        _dialogs.PromptResult = "Bakery";

        _page.AddCategoryCommand.Execute(null);
        await WaitForIdleAsync();

        Assert.Contains(
            _page.Categories,
            category => category.Name == "Bakery");

        Assert.Contains(
            "Category 'Bakery' was added.",
            Assert.Single(_dialogs.SuccessMessages));

        Assert.Contains(
            await _categoryService.GetCategoryRecordsAsync(),
            category => category.Name == "Bakery");
    }

    [Fact]
    public async Task AddCategory_DuplicateDisplaysExistingCategoryMessage()
    {
        await AddCategoryAsync("Bakery");
        await LoadCategoriesAsync();

        _dialogs.PromptResult = "bakery";

        _page.AddCategoryCommand.Execute(null);
        await WaitForIdleAsync();

        Assert.Contains("Category 'Bakery' already exists.",
            Assert.Single(_dialogs.SuccessMessages));

        Assert.Single(_page.Categories, category => category.Name == "Bakery");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddCategory_InvalidNameDoesNotAddCategory(string? name)
    {
        await LoadCategoriesAsync();

        _dialogs.PromptResult = name;
        var originalCount = _page.Categories.Count;

        _page.AddCategoryCommand.Execute(null);
        await WaitForIdleAsync();

        Assert.Equal(originalCount, _page.Categories.Count);
        Assert.Empty(_dialogs.SuccessMessages);
        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task AddCategory_CancelDoesNotAddCategory()
    {
        await LoadCategoriesAsync();

        _dialogs.PromptResult = null;
        var originalCount = _page.Categories.Count;

        _page.AddCategoryCommand.Execute(null);
        await WaitForIdleAsync();

        Assert.Equal(originalCount, _page.Categories.Count);
        Assert.Empty(_dialogs.SuccessMessages);
    }

    [Fact]
    public async Task EditCategoryName_RenamesCategoryAfterConfirmation()
    {
        await AddCategoryAsync("Bakery");
        await LoadCategoriesAsync();

        var category = Assert.Single(
            _page.Categories,
            item => item.Name == "Bakery");

        _dialogs.PromptResult = "Baked Goods";
        _dialogs.Decision = Task.FromResult(true);

        _page.EditCategoryNameCommand.Execute(category);
        await WaitForIdleAsync();

        var prompt = Assert.Single(_dialogs.Confirmations);

        Assert.Contains("Bakery", prompt);
        Assert.Contains("Baked Goods", prompt);
        Assert.Contains("Stokpile", prompt);
        Assert.Contains("Shopping List", prompt);

        Assert.Contains(_page.Categories, item => item.Name == "Baked Goods");
        Assert.DoesNotContain(_page.Categories, item => item.Name == "Bakery");

        Assert.Contains(await _categoryService.GetCategoryRecordsAsync(),
            item => item.Name == "Baked Goods");

        Assert.Contains("Category 'Bakery' was renamed to 'Baked Goods'.",
            Assert.Single(_dialogs.SuccessMessages));
    }

    [Fact]
    public async Task EditCategoryName_CancelKeepsOriginalName()
    {
        await AddCategoryAsync("Bakery");
        await LoadCategoriesAsync();

        var category = Assert.Single(_page.Categories, item => item.Name == "Bakery");

        _dialogs.PromptResult = "Baked Goods";
        _dialogs.Decision = Task.FromResult(false);

        _page.EditCategoryNameCommand.Execute(category);
        await WaitForIdleAsync();

        Assert.Contains(_page.Categories, item => item.Name == "Bakery");
        Assert.DoesNotContain(_page.Categories, item => item.Name == "Baked Goods");

        Assert.Empty(_dialogs.SuccessMessages);

        Assert.Equal("Bakery",
            Assert.Single(await _categoryService.GetCategoryRecordsAsync(),
                item => item.Name == "Bakery").Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EditCategoryName_InvalidNameKeepsOriginalName(string? name)
    {
        await LoadCategoriesAsync();

        var category = Assert.Single(_page.Categories, item => item.Name == "Dairy");

        _dialogs.PromptResult = name;

        _page.EditCategoryNameCommand.Execute(category);
        await WaitForIdleAsync();

        Assert.Equal("Dairy", category.Name);
        Assert.Empty(_dialogs.Confirmations);
        Assert.Empty(_dialogs.SuccessMessages);
    }

    [Fact]
    public async Task EditCategoryName_UnchangedNameDoesNotRequestConfirmation()
    {
        await LoadCategoriesAsync();

        var category = Assert.Single(_page.Categories, item => item.Name == "Dairy");

        _dialogs.PromptResult = "Dairy";

        _page.EditCategoryNameCommand.Execute(category);
        await WaitForIdleAsync();

        Assert.Empty(_dialogs.Confirmations);
        Assert.Empty(_dialogs.SuccessMessages);
    }

    [Fact]
    public async Task DeleteCategory_DeletesAfterConfirmation()
    {
        await AddCategoryAsync("Bakery");
        await LoadCategoriesAsync();

        var category = Assert.Single(_page.Categories, item => item.Name == "Bakery");

        _dialogs.Decision = Task.FromResult(true);

        _page.DeleteCategoryCommand.Execute(category);
        await WaitForIdleAsync();

        Assert.DoesNotContain(_page.Categories, item => item.Name == "Bakery");

        var categories = await _categoryService.GetCategoryRecordsAsync();

        Assert.DoesNotContain(categories, item => item.Name == "Bakery");

        Assert.Contains(category.Id, _categoryService.DeleteRequests);
        Assert.Contains("Category 'Bakery' was deleted.", _dialogs.SuccessMessages);
    }

    [Fact]
    public async Task DeleteCategory_CancelKeepsCategory()
    {
        await AddCategoryAsync("Bakery");
        await LoadCategoriesAsync();

        var category = Assert.Single(_page.Categories, item => item.Name == "Bakery");

        _dialogs.Decision = Task.FromResult(false);

        _page.DeleteCategoryCommand.Execute(category);
        await WaitForIdleAsync();

        Assert.Contains(_page.Categories, item => item.Name == "Bakery");

        var categories = await _categoryService.GetCategoryRecordsAsync();

        Assert.Contains(categories, item => item.Name == "Bakery");
        Assert.Empty(_dialogs.SuccessMessages);
        Assert.DoesNotContain(category.Id, _categoryService.DeleteRequests);
    }

    [Fact]
    public async Task SaveCategoryExpiration_SavesUpdatedExpiration()
    {
        await LoadCategoriesAsync();

        var category = Assert.Single(_page.Categories, item => item.Name == "Dairy");

        var expirationDate = DateTime.Today.AddDays(30);

        await _page.SaveCategoryExpirationAsync(category, expirationDate);

        var savedCategory = Assert.Single(await _categoryService.GetCategoryRecordsAsync(),
            item => item.Id == category.Id);

        Assert.Equal(30, savedCategory.DefaultCategoryExpirationDays);
        Assert.Equal(expirationDate, category.DefaultCategoryExpirationDate);
        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task ReorderCategory_SavesNewOrder()
    {
        await AddCategoryAsync("Bakery");
        await AddCategoryAsync("Seafood");
        await LoadCategoriesAsync();

        var originalOrder = _page.Categories
            .Select(category => category.Id)
            .ToList();

        var draggedCategoryId = _page.Categories[0].Id;

        await _page.ReorderCategoryAsync(draggedCategoryId, 2);

        var expectedOrder = originalOrder.ToList();
        expectedOrder.Remove(draggedCategoryId);
        expectedOrder.Insert(2, draggedCategoryId);

        Assert.Equal(expectedOrder, _page.Categories.Select(category => category.Id));

        Assert.Equal(expectedOrder, (await _categoryService.GetCategoryRecordsAsync())
                .Select(category => category.Id));
    }

    [Fact]
    public async Task ReorderCategory_InvalidIndexDoesNotChangeOrder()
    {
        await LoadCategoriesAsync();

        var originalOrder = _page.Categories
            .Select(category => category.Id)
            .ToList();

        await _page.ReorderCategoryAsync(originalOrder[0], -1);

        Assert.Equal(originalOrder, _page.Categories.Select(category => category.Id));
    }

    [Fact]
    public async Task ReorderCategory_NonexistentCategoryDoesNotChangeOrder()
    {
        await LoadCategoriesAsync();

        var originalOrder = _page.Categories
            .Select(category => category.Id)
            .ToList();

        await _page.ReorderCategoryAsync(-1, 1);

        Assert.Equal(originalOrder, _page.Categories.Select(category => category.Id));
    }

    [Fact]
    public async Task SaveCategoryOrder_SavesCurrentOrder()
    {
        await AddCategoryAsync("Bakery");
        await AddCategoryAsync("Seafood");
        await LoadCategoriesAsync();

        _page.Categories.Move(0, 2);

        var expectedOrder = _page.Categories
            .Select(category => category.Id)
            .ToList();

        await _page.SaveCategoryOrderAsync();

        Assert.Equal(expectedOrder, (await _categoryService.GetCategoryRecordsAsync())
                .Select(category => category.Id));
    }

    private sealed class Dialogs : IDialogService
    {
        public List<string> Confirmations { get; } = [];
        public List<(string Title, string Message)> Alerts { get; } = [];
        public List<(string Title, string Message, string InitialValue)> Prompts { get; } = [];
        public List<string> SuccessMessages { get; } = [];

        public Task<bool> Decision { get; set; } = Task.FromResult(true);
        public string? PromptResult { get; set; }

        public Task<bool> ConfirmAsync(
            string title,
            string message,
            string accept,
            string cancel)
        {
            Confirmations.Add(message);
            return Decision;
        }

        public Task AlertAsync(string title, string message)
        {
            Alerts.Add((title, message));
            return Task.CompletedTask;
        }

        public Task<string?> PromptAsync(
            string title,
            string message,
            string initialValue = "")
        {
            Prompts.Add((title, message, initialValue));
            return Task.FromResult(PromptResult);
        }

        public Task ShowSuccessAsync(string message)
        {
            SuccessMessages.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class SettingsService : ISettingsService
    {
        // STOK-297: Match the supported expiration alert options.
        public IReadOnlyList<int> ExpirationAlertDayValues { get; } =
            [3, 5, 7, 10, 14];

        public IReadOnlyList<string> ExpirationAlertOptions =>
            ExpirationAlertDayValues
                .Select(FormatExpirationAlertOption)
                .ToList();

        public int ExpirationAlertDaysBefore { get; private set; } = 5;
        public bool SendExpirationNotifications { get; private set; } = true;
        public string AppTheme { get; private set; } = "Light";

        public Task InitializeAsync() => Task.CompletedTask;

        public Task<int> GetExpirationAlertDaysBeforeAsync() =>
            Task.FromResult(ExpirationAlertDaysBefore);

        public Task SetExpirationAlertDaysBeforeAsync(int days)
        {
            ExpirationAlertDaysBefore = days;
            return Task.CompletedTask;
        }

        public string FormatExpirationAlertOption(int days) =>
            $"{days} days";

        public int ParseExpirationAlertDaysBefore(string? option)
        {
            if (string.IsNullOrWhiteSpace(option))
                return ExpirationAlertDaysBefore;

            var digits = new string(option.Where(char.IsDigit).ToArray());

            return int.TryParse(digits, out int days)
                ? days
                : ExpirationAlertDaysBefore;
        }

        public Task<bool> GetSendExpirationNotificationsAsync() =>
            Task.FromResult(SendExpirationNotifications);

        public Task SetSendExpirationNotificationsAsync(bool enabled)
        {
            SendExpirationNotifications = enabled;
            return Task.CompletedTask;
        }

        public Task<bool> GetNotificationPermissionRequestedAsync()
        {
            return Task.FromResult(false);
        }

        public Task SetNotificationPermissionRequestedAsync(bool requested)
        {
            return Task.CompletedTask;
        }

        public Task<string> GetAppThemeAsync() =>
            Task.FromResult(AppTheme);

        public Task SetAppThemeAsync(string theme)
        {
            AppTheme = theme;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeExpirationAlertService : IExpirationAlertService
    {
        private readonly HashSet<string> _readKeys = [];

        public event EventHandler<int>? UnreadAlertCountChanged;

        public int RefreshCalls { get; private set; }

        public Task<int> GetUnreadAlertCountAsync()
        {
            return Task.FromResult(0);
        }

        public Task RefreshUnreadAlertCountAsync()
        {
            RefreshCalls++;
            UnreadAlertCountChanged?.Invoke(this, 0);
            return Task.CompletedTask;
        }

        public Task<List<ExpirationAlert>> GetExpirationAlertsAsync()
        {
            return Task.FromResult(new List<ExpirationAlert>());
        }

        public Task SetAlertReadStatusAsync(string alertKey, bool isRead)
        {
            if (isRead)
                _readKeys.Add(alertKey);
            else
                _readKeys.Remove(alertKey);

            return Task.CompletedTask;
        }

        public Task MarkAllAlertsAsReadAsync()
        {
            return Task.CompletedTask;
        }

        public Task<int> GetExpirationAlertDaysBeforeAsync()
        {
            return Task.FromResult(5);
        }

        public Task<IReadOnlyDictionary<int, ExpirationStatus>> GetExpirationStatusesAsync(
                IReadOnlyCollection<StokpileItemTable> items)
        {
            return Task.FromResult<IReadOnlyDictionary<int, ExpirationStatus>>(
                new Dictionary<int, ExpirationStatus>());
        }

        public int PermissionRequestCount { get; private set; }

        // STOK-304: Simulate granted or denied Android permission.
        public Task<bool> RequestNotificationPermissionAsync()
        {
            PermissionRequestCount++;

            return Task.FromResult(SystemNotificationsEnabled);
        }

        // STOK-299: Simulate Android notification permissions.
        public bool SystemNotificationsEnabled { get; set; } = true;

        public int OpenSettingsCallCount { get; private set; }

        public Task<bool> AreNotificationsEnabledAsync()
        {
            return Task.FromResult(SystemNotificationsEnabled);
        }

        public Task OpenNotificationSettingsAsync()
        {
            OpenSettingsCallCount++;
            return Task.CompletedTask;
        }

        public Task CheckRemindersAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

    }
}
