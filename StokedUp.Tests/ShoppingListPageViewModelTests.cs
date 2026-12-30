using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using StokedUp.ViewModels;

namespace StokedUp.Tests;

public class ShoppingListPageViewModelTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db3");
    private readonly LocalDatabase _database;
    private readonly ShoppingListItemService _shoppingListItemService;
    private readonly StokpileItemService _stokpileItemService;
    private readonly ItemTransferService _itemTransferService;
    private readonly FakeExpirationAlertService _expirationAlertService = new();
    private readonly Dialogs _dialogs = new();
    private readonly ShoppingListPageViewModel _page;

    public ShoppingListPageViewModelTests()
    {
        _database = new LocalDatabase(_path);
        _shoppingListItemService = new ShoppingListItemService(_database);
        _stokpileItemService = new StokpileItemService(_database);
        _itemTransferService = new ItemTransferService(_database);

        _page = new ShoppingListPageViewModel(_shoppingListItemService, _itemTransferService, _expirationAlertService, null!, _dialogs);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();
        File.Delete(_path);
    }

    private async Task AddAsync(string name, bool selected)
    {
        var input = new ShoppingListItemInput(
             Name: name,
             QuantityText: "1",
             Unit: "",
             Category: "Dairy",
             Notes: "",
             AllowedCategories: ["Dairy"]);

        var validation = _shoppingListItemService.Validate(input);

        Assert.True(validation.IsValid);

        var item = await _shoppingListItemService.AddShoppingListItemAsync(input, validation.ParsedQuantity);

        item.IsChecked = selected;

        await _shoppingListItemService.UpdateShoppingListItemCheckedStatusAsync(item);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoSelectionAlertsWithoutStartingTransfer(bool hasUncheckedItem)
    {
        if (hasUncheckedItem)
        {
            await AddAsync("Milk", false);
            await _page.LoadShoppingListItemsAsync();
        }

        Assert.True(_page.TransferAllCommand.CanExecute(null));

        _page.TransferAllCommand.Execute(null);

        Assert.Empty(_dialogs.Confirmations);
        Assert.Contains("no checked-off items",
            Assert.Single(_dialogs.Alerts).Message);

        Assert.Equal(hasUncheckedItem, File.Exists(_path));
        Assert.Equal(hasUncheckedItem ? 1 : 0, _page.ShoppingListItems.Count);
    }

    [Fact]
    public async Task CancelKeepsBothListsAndSelection()
    {
        await AddAsync("Milk", true);
        await _page.LoadShoppingListItemsAsync();

        _dialogs.Decision = Task.FromResult(false);

        await _page.TransferAllAsync();

        Assert.Single(_dialogs.Confirmations);
        Assert.Empty(_dialogs.Alerts);
        Assert.True(Assert.Single(_page.ShoppingListItems).IsChecked);

        var shoppingItems = await _shoppingListItemService.GetShoppingListItemsAsync();

        Assert.True(Assert.Single(shoppingItems).IsChecked);

        var stokpileItems = await _stokpileItemService.GetStokpileItemsAsync();

        Assert.Empty(stokpileItems);
    }

    [Fact]
    public async Task ConfirmationBlocksRepeatedTapsAndMovesOnlySelectedItems()
    {
        await AddAsync("Milk", true);
        await AddAsync("Cream", true);
        await AddAsync("Butter", false);

        await _page.LoadShoppingListItemsAsync();

        var decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _dialogs.Decision = decision.Task;

        var transfer = _page.TransferAllAsync();

        Assert.False(_page.TransferAllCommand.CanExecute(null));

        await _page.TransferAllAsync();

        decision.SetResult(true);

        await transfer;

        var prompt = Assert.Single(_dialogs.Confirmations);

        Assert.Contains("2 item", prompt);
        Assert.Contains("category", prompt);
        Assert.Contains("manually", prompt);
        Assert.Contains("expiration dates", prompt);

        Assert.Equal("Butter", Assert.Single(_page.ShoppingListItems).Item.Name);

        var stokpileItems = await _stokpileItemService.GetStokpileItemsAsync();

        Assert.Contains(stokpileItems, item => item.Name == "Milk");
        Assert.Contains(stokpileItems, item => item.Name == "Cream");
        Assert.DoesNotContain(stokpileItems, item => item.Name == "Butter");

        var successMessage = Assert.Single(_dialogs.SuccessMessages);

        Assert.Contains("2 item(s)", successMessage);
        Assert.True(_page.TransferAllCommand.CanExecute(null));
    }

    [Fact]
    public async Task DatabaseFailureAlertsAndKeepsSelection()
    {
        await AddAsync("Milk", true);
        await _page.LoadShoppingListItemsAsync();

        using (var connection = new SQLite.SQLiteConnection(_path))
        {
            connection.Execute(
                "CREATE TRIGGER RejectMove " +
                "BEFORE INSERT ON StokpileItems " +
                "BEGIN SELECT RAISE(ABORT, 'reject'); END");
        }

        await _page.TransferAllAsync();

        Assert.Equal("Transfer Failed",
            Assert.Single(_dialogs.Alerts).Title);

        Assert.True(Assert.Single(_page.ShoppingListItems).IsChecked);

        var shoppingItems = await _shoppingListItemService.GetShoppingListItemsAsync();

        Assert.True(Assert.Single(shoppingItems).IsChecked);

        var stokpileItems = await _stokpileItemService.GetStokpileItemsAsync();

        Assert.Empty(stokpileItems);

        Assert.False(_page.IsBusy);
    }

    private sealed class Dialogs : IDialogService
    {
        public List<string> Confirmations { get; } = [];

        public List<(string Title, string Message)> Alerts { get; } = [];

        public Task<bool> Decision { get; set; } = Task.FromResult(true);

        public List<string> SuccessMessages { get; } = [];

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
            string initialValue = "") =>
            throw new NotSupportedException();

        public Task ShowSuccessAsync(string message)
        {
            SuccessMessages.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeExpirationAlertService : IExpirationAlertService
    {
        public event EventHandler<int>? UnreadAlertCountChanged;

        public Task<List<ExpirationAlert>> GetExpirationAlertsAsync() =>
            Task.FromResult(new List<ExpirationAlert>());

        public Task<IReadOnlyDictionary<int, ExpirationStatus>> GetExpirationStatusesAsync(
            IReadOnlyCollection<StokpileItemTable> items) =>
            Task.FromResult<IReadOnlyDictionary<int, ExpirationStatus>>(
                new Dictionary<int, ExpirationStatus>());

        public Task SetAlertReadStatusAsync(string notificationKey, bool isRead) =>
            Task.CompletedTask;

        public Task MarkAllAlertsAsReadAsync() => Task.CompletedTask;

        public Task RefreshUnreadAlertCountAsync()
        {
            UnreadAlertCountChanged?.Invoke(this, 0);
            return Task.CompletedTask;
        }

        public Task<int> GetUnreadAlertCountAsync() => Task.FromResult(0);

        public Task<bool> RequestNotificationPermissionAsync() =>
            Task.FromResult(true);

        public Task<bool> AreNotificationsEnabledAsync()
        {
            return Task.FromResult(true);
        }

        public Task OpenNotificationSettingsAsync()

        {
            return Task.CompletedTask;
        }

        public Task CheckRemindersAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}