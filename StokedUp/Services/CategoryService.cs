using StokedUp.Data;
using StokedUp.Models;

namespace StokedUp.Services;

public interface ICategoryService
{
    Task<List<CategoryTable>> GetCategoryRecordsAsync();
    Task<List<string>> GetCategoryNamesAsync();
    Task<string> AddCategoryAsync(string name);
    Task UpdateCategoryAsync(CategoryTable category);
    Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories);
    Task<bool> DeleteCategoryAsync(int categoryId);
}

public sealed class CategoryService : ICategoryService
{
    private readonly LocalDatabase _database;

    public CategoryService(LocalDatabase database)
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
    public Task<string> AddCategoryAsync(string name)
    {
        return _database.AddCategoryAsync(name);
    }

    // Update a category's name or default expiration date.
    public Task UpdateCategoryAsync(CategoryTable category)
    {
        return _database.UpdateCategoryAsync(category);
    }

    // Save the current category order.
    public Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories)
    {
        return _database.UpdateCategoryOrderAsync(categories);
    }

    // Delete when database confirms the category is unused.
    public Task<bool> DeleteCategoryAsync(int categoryId)
    {
        return _database.DeleteCategoryAsync(categoryId);
    }
}