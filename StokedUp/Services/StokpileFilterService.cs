
using System;
using System.Collections.Generic;
using System.Linq;

namespace StokedUp.Services;

public static class StokpileFilterService
{
    // STOK-170: Filter Stokpile by Category
    public static List<T> FilterByCategory<T>(
        IEnumerable<T> items,
        string? selectedCategory,
        Func<T, string> categorySelector)
    {
        // Return all items when no category is selected.
        if (string.IsNullOrWhiteSpace(selectedCategory))
        {
            return items.ToList();
        }

        // Return items matching the selected category.
        return items
            .Where(item => string.Equals(
                categorySelector(item),
                selectedCategory,
                StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    // STOK-220: Compare search term against Stokpile item names
    public static List<T> FilterByName<T>(
        List<T> items,
        string? searchText,
        Func<T, string> nameSelector)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return items;
        }

        var term = searchText.Trim();

        return items
            .Where(item => nameSelector(item)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(word => word.StartsWith(term, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
