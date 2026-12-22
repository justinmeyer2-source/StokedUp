using StokedUp.Models;
using StokedUp.Services;
using StokedUp.ViewModels;

namespace StokedUp.Tests;

public class MainPagesViewModelTests
{
    [Theory]
    [InlineData(MainDestination.Stokpile)]
    [InlineData(MainDestination.ShoppingList)]
    [InlineData(MainDestination.ExpirationAlerts)]
    [InlineData(MainDestination.Settings)]
    public void NavigateCommand_ForwardsSelectedDestination(MainDestination destination)
    {
        var navigation = new RecordingNavigation();
        var command = new MainPagesViewModel(navigation).NavigateCommand;

        Assert.True(command.CanExecute(destination));
        command.Execute(destination);

        Assert.Equal(destination, Assert.Single(navigation.Destinations));
    }

    private sealed class RecordingNavigation : INavigationService
    {
        public List<MainDestination> Destinations { get; } = [];

        public Task NavigateToAsync(MainDestination destination)
        {
            Destinations.Add(destination);
            return Task.CompletedTask;
        }

        public Task OpenStokpileEditorAsync(StokpileItemTable? item = null) => throw new NotSupportedException();
        public Task OpenShoppingListEditorAsync(ShoppingListItemTable? item = null) => throw new NotSupportedException();
        public Task CloseEditorAsync(IItemEditor editor) => throw new NotSupportedException();
    }
}
