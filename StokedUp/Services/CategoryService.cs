using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ILocalDatabase _database;

    public CategoryService(ILocalDatabase database)
    {
        _database = database;
    }

    // Retrieve category records, including expiration and order.
    public Task<List<CategoryTable>> GetCategoryRecordsAsync()
    {
        return _database.GetCategoryRecordsAsync();
    }

    // Retrieve category names for Stokpile filtering and item dropdowns.
    public Task<List<string>> GetCategoryNamesAsync()
    {
        return _database.GetCategoriesAsync();
    }

    // Add a category.
    public Task<(string Name, bool WasCreated)> AddCategoryAsync(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _database.GetOrAddCategoryAsync(name.Trim(), 14);
    }

    // Update a category's name or default expiration date.
    public Task UpdateCategoryAsync(CategoryTable category)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(category.Name);
        if (category.DefaultCategoryExpirationDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(category),
                "Default category expiration must be greater than 0 days.");

        return _database.UpdateCategoryAsync(category);
    }

    // Save the current category order.
    public async Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);
        var snapshot = categories.ToArray();
        var ids = snapshot.Select(category => category.Id).ToArray();
        await _database.RunInTransactionAsync(tx =>
        {
            SaveOrder(tx, ids);
            return true;
        });

        for (int index = 0; index < snapshot.Length; index++)
            snapshot[index].SortOrder = index;
    }

    public Task<bool> DeleteCategoryAsync(int categoryId)
    {
        return _database.RunInTransactionAsync(tx =>
        {
            if (tx.CategoryIsReferenced(categoryId) || !tx.DeleteCategory(categoryId))
                return false;

            SaveOrder(tx, tx.GetOrderedCategoryIds());
            return true;
        });
    }

    private static void SaveOrder(ILocalTransaction tx, IReadOnlyList<int> ids)
    {
        for (int index = 0; index < ids.Count; index++)
            tx.SetCategoryOrder(ids[index], index);
    }
}
