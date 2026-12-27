using StokedUp.Models;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class ShoppingListItemViewModel : BaseViewModel
{
    public ShoppingListItemTable Item { get; }

    public bool HasNotes => !string.IsNullOrWhiteSpace(Item.Notes);

    private bool _isNotesExpanded;
    public bool IsNotesExpanded
    {
        get => _isNotesExpanded;
        set => SetProperty(ref _isNotesExpanded, value);
    }

    //STOK-404: Dropdown to view notes on each item
    public ICommand ToggleNotesCommand { get; }

    public ShoppingListItemViewModel(ShoppingListItemTable item)
    {
        Item = item;

        ToggleNotesCommand = new Command(() =>
        {
            IsNotesExpanded = !IsNotesExpanded;
        });
    }

    //STOK-260 & STOK-262: Detect when Shopping List item is checked off
    public bool IsChecked
    {
        get => Item.IsChecked;
        set
        {
            if (Item.IsChecked == value)
                return;

            Item.IsChecked = value;
            OnPropertyChanged();
        }
    }
}