using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using StokedUp.Constants;
using StokedUp.Views;
using StokedUp.Models;
using StokedUp.Data;
using StokedUp.Services;

namespace StokedUp.ViewModels;

public class StokpilePageViewModel : INotifyPropertyChanged
{
    private readonly LocalDatabase _database;

    //for sorting algorithm
    private List<StokpileItemTable> _allStokpileItems = new();

    // STOK-226: Store the currently selected category.
    private string? _selectedCategory;

    public ObservableCollection<StokpileItemTable> StokpileItems 
            { get; } = new();

    public List<string> SortOptions { get; } = new()
    {
        "Name (A–Z)",
        "Name (Z–A)",
        "Expiration (Soonest)",
        "Expiration (Latest)"
    };

    private string _selectedSortOption = "Expiration (Soonest)";
    public string SelectedSortOption
    {
        get => _selectedSortOption;
        set
        {
            if (_selectedSortOption != value && value !=null)
            {
                _selectedSortOption = value;
                OnPropertyChanged();
                //ApplyFilterAndSort();
            }
        }
    }

    // STOK-226: Handle category selection from the UI.
    public ICommand ToggleCategoryCommand { get; }

    // STOK-188: Handle adding Stokpile item from the UI
    public ICommand AddStokpileItemCommand { get; }

    // STOK-320: Handle editing Stokpile item from the UI
    public ICommand EditStokpileItemCommand { get; }

    // Existing database service.
    public StokpilePageViewModel(LocalDatabase database)
    {
        _database = database;
        AddStokpileItemCommand = new Command(async () => await OnAddStokpileItem());

        ToggleCategoryCommand =
            new Command<CategoryFilter>(ToggleCategory);


        EditStokpileItemCommand = new Command<StokpileItemTable>(async item => await OnEditStokpileItem(item));
    }
 

    // STOK-225: Store predefined categories for filtering.
    public ObservableCollection<CategoryFilter> Categories 
        { get; } = new();

    public async Task LoadItemsAsync()
    {
        _allStokpileItems = await _database.GetStokpileItemsAsync();
        //ApplyFilterAndSort();
    }

    // STOK-225: Load predefined categories from shared constants.
    public void LoadCategories()
    {
        Categories.Clear();

        foreach (var category in GroceryCategories.Categories)
        {
            Categories.Add(new CategoryFilter
            {
                Name = category,
                IsSelected = false
            });
        }
    }

    // STOK-226: Identify and update the selected category.
    private void ToggleCategory(CategoryFilter? category)
    {
        if (category == null)
            return;

        // STOK-228: Clear the selection when tapped again.
        if (category.IsSelected)
        {
            _selectedCategory = null;
        }
        else
        {
            _selectedCategory = category.Name;
        }

        // Update the visual selection of every category.
        foreach (var availableCategory in Categories)
        {
            availableCategory.IsSelected =
                availableCategory.Name == _selectedCategory;
        }

        //ApplyFilterAndSort();
    }

    private void ApplyFilterAndSort()
    {
        //Put filtering and sorting here
    }

    private async Task OnAddStokpileItem()
    {
        var services = IPlatformApplication.Current!.Services;
        var page = services.GetRequiredService<AddEditStokpileItemPage>();
        await page.InitializeAsync(null);

        var navigation = Application.Current!.Windows[0].Page!.Navigation;
        await navigation.PushAsync(page);
    }

    private async Task OnEditStokpileItem(StokpileItemTable item)
    {
        var services = IPlatformApplication.Current!.Services;
        var page = services.GetRequiredService<AddEditStokpileItemPage>();
        await page.InitializeAsync(item);

        var navigation = Application.Current!.Windows[0].Page!.Navigation;
        await navigation.PushAsync(page);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
    }
}
