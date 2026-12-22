using System.Windows.Input;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.ViewModels;

namespace StokedUp.Tests;

public class ItemEditorViewModelTests
{
    private readonly EditorServices _services = new();

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task DuplicatePrompt_DisablesCommandsAndHonorsDecision(bool stokpile, bool accept)
    {
        var editor = CreateEditor(stokpile);
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        editor.Model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BaseViewModel.IsBusy) && !editor.Model.IsBusy)
                idle.TrySetResult();
        };

        editor.Save.Execute(null);
        Assert.True(editor.Model.IsBusy);
        Assert.False(editor.Save.CanExecute(null));
        Assert.False(editor.Cancel.CanExecute(null));
        Assert.Equal(1, _services.Prompts);
        Assert.Empty(_services.Writes);

        _services.Decision.SetResult(accept);
        await idle.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(editor.Save.CanExecute(null));
        Assert.True(editor.Cancel.CanExecute(null));
        Assert.Empty(editor.Model.ErrorMessage);
        if (accept)
        {
            Assert.Equal(stokpile ? "Stokpile" : "ShoppingList", Assert.Single(_services.Writes));
            Assert.Same(editor.Model, Assert.Single(_services.Closed));
            Assert.Equal(1, _services.Notifications);
        }
        else
        {
            Assert.Empty(_services.Writes);
            Assert.Empty(_services.Closed);
            Assert.Equal(0, _services.Notifications);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveFailure_PreservesInputAndAllowsRetry(bool stokpile)
    {
        var editor = CreateEditor(stokpile);
        _services.Decision.SetResult(true);
        _services.FailWrite = true;
        editor.Save.Execute(null);

        Assert.NotEmpty(editor.Model.ErrorMessage);
        Assert.Equal("Milk", editor.Name());
        Assert.Empty(_services.Closed);
        Assert.Equal(0, _services.Notifications);
        Assert.True(editor.Save.CanExecute(null));

        _services.FailWrite = false;
        editor.Save.Execute(null);
        Assert.Empty(editor.Model.ErrorMessage);
        Assert.Equal(2, _services.Writes.Count);
        Assert.Same(editor.Model, Assert.Single(_services.Closed));
        Assert.Equal(1, _services.Notifications);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancel_ClosesOnlyTheRequestingEditorWithoutSaving(bool stokpile)
    {
        var editor = CreateEditor(stokpile);
        editor.Cancel.Execute(null);
        Assert.Same(editor.Model, Assert.Single(_services.Closed));
        Assert.Empty(_services.Writes);
        Assert.Equal(0, _services.Prompts);
    }

    private (BaseViewModel Model, ICommand Save, ICommand Cancel, Func<string> Name) CreateEditor(bool stokpile)
    {
        if (stokpile)
        {
            var vm = new AddEditStokpileItemPageViewModel(_services, _services, _services, _services, _services)
                { StokpileItemName = "Milk" };
            return (vm, vm.SaveCommand, vm.BackToCancelCommand, () => vm.StokpileItemName);
        }

        var shopping = new AddEditShoppingListItemPageViewModel(_services, _services, _services, _services, _services)
            { ShoppingListItemName = "Milk" };
        return (shopping, shopping.SaveCommand, shopping.BackToCancelCommand, () => shopping.ShoppingListItemName);
    }

    private sealed class EditorServices : ICategoryService, INavigationService, IDialogService,
        IItemDuplicateService, IStokpileItemService, IShoppingListItemService
    {
        public TaskCompletionSource<bool> Decision { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> Writes { get; } = [];
        public List<IItemEditor> Closed { get; } = [];
        public int Prompts, Notifications;
        public bool FailWrite;

        private Task<T> Write<T>(string destination) where T : new()
        {
            Writes.Add(destination);
            return FailWrite ? Task.FromException<T>(new IOException()) : Task.FromResult(new T());
        }

        public Task<List<CategoryTable>> GetCategoryRecordsAsync() => throw new NotSupportedException();
        public Task<List<string>> GetCategoryNamesAsync() => throw new NotSupportedException();
        public Task<(string Name, bool WasCreated)> AddCategoryAsync(string name) => throw new NotSupportedException();
        public Task UpdateCategoryAsync(CategoryTable category) => throw new NotSupportedException();
        public Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories) => throw new NotSupportedException();
        public Task<bool> DeleteCategoryAsync(int categoryId) => throw new NotSupportedException();
        public Task NavigateToAsync(MainDestination destination) => throw new NotSupportedException();
        public Task OpenStokpileEditorAsync(StokpileItemTable? item = null) => throw new NotSupportedException();
        public Task OpenShoppingListEditorAsync(ShoppingListItemTable? item = null) => throw new NotSupportedException();
        public Task CloseEditorAsync(IItemEditor editor) { Closed.Add(editor); return Task.CompletedTask; }
        public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) { Prompts++; return Decision.Task; }
        public Task AlertAsync(string title, string message) => throw new NotSupportedException();
        public Task<string?> PromptAsync(string title, string message, string initialValue = "") => throw new NotSupportedException();
        public Task ShowSuccessAsync(string message) { Notifications++; return Task.CompletedTask; }
        public Task<IReadOnlyList<StokpileItemTable>> FindMatchingStokpileItemsAsync( string name, string? originalName = null, int? excludedStokpileId = null) =>
            Task.FromResult<IReadOnlyList<StokpileItemTable>>([new() { Name = name }]);
        public StokpileValidationResult Validate(StokpileItemInput input, DateTime? today = null) => StokpileValidationResult.Success(1);
        public Task<StokpileItemTable> AddStokpileItemAsync(StokpileItemInput input, double parsedQuantity) =>
            Write<StokpileItemTable>("Stokpile");
        public Task<StokpileItemTable> UpdateStokpileItemAsync(StokpileItemTable existingItem, StokpileItemInput input, double parsedQuantity) => throw new NotSupportedException();
        public Task<List<StokpileItemTable>> GetStokpileItemsAsync() => throw new NotSupportedException();
        public Task DeleteStokpileItemAsync(int id) => throw new NotSupportedException();
        public ShoppingListValidationResult Validate(ShoppingListItemInput input) => ShoppingListValidationResult.Success(1);
        public Task<ShoppingListItemTable> AddShoppingListItemAsync(ShoppingListItemInput input, double parsedQuantity) =>
            Write<ShoppingListItemTable>("ShoppingList");
        public Task<ShoppingListItemTable> UpdateShoppingListItemAsync(ShoppingListItemTable existingItem, ShoppingListItemInput input, double parsedQuantity) => throw new NotSupportedException();
        public Task<List<ShoppingListItemTable>> GetShoppingListItemsAsync() => throw new NotSupportedException();
        public Task UpdateShoppingListItemCheckedStatusAsync(ShoppingListItemTable item) => throw new NotSupportedException();
        public Task DeleteShoppingListItemAsync(int id) => throw new NotSupportedException();
    }
}
