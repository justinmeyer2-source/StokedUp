using StokedUp.Models;

namespace StokedUp.Services.Interfaces;

public interface ICategoryService
{
    Task<List<CategoryTable>> GetCategoryRecordsAsync();
    Task<List<string>> GetCategoryNamesAsync();
    Task<(string Name, bool WasCreated)> AddCategoryAsync(string name);
    Task UpdateCategoryAsync(CategoryTable category);
    Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories);
    Task<bool> DeleteCategoryAsync(int categoryId);
}
