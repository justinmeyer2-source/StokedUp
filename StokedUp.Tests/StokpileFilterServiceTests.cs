using System.Collections.Generic;
using StokedUp.Services;
using Xunit;

namespace StokedUp.Tests;

public class StokpileFilterServiceTests
{
    // Independent testing.
    private record TestItem(string Name, string Category);

    // Reusable sample data.
    private static List<TestItem> CreateTestItems()
    {
        return new List<TestItem>
        {
            new TestItem("Milk", "Dairy"),
            new TestItem("Chicken", "Meat"),
            new TestItem("Cheese", "Dairy"),
            new TestItem("Apple", "Fresh Produce")
        };
    }

    [Theory]
    [InlineData("Chicken", new[] { "Chicken" })]
    [InlineData("a", new[] { "Apples", "Apple Juice" })]
    [InlineData("A", new[] { "Apples", "Apple Juice" })]
    [InlineData("juice", new[] { "Apple Juice" })]
    [InlineData(" JUICE ", new[] { "Apple Juice" })]
    [InlineData(" ILK ", new string[0])]
    [InlineData("Banana", new string[0])]
    [InlineData("dairy", new string[0])]
    public void FilterByName_MatchesWordPrefixesIgnoringCase(string searchText, string[] expectedNames)
    {
        var items = new List<TestItem>
        {
            new("Milk", "Dairy"),
            new("Chicken", "Meat"),
            new("Apples", "Fresh Produce"),
            new("Apple Juice", "Drink")
        };
        var originalItems = items.ToArray();

        var result = StokpileFilterService.FilterByName(items, searchText, item => item.Name);

        Assert.Equal(expectedNames, result.Select(item => item.Name));
        Assert.Equal(originalItems, items);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void FilterByName_ClearSearch_ReturnsAllItems(string? searchText)
    {
        var items = CreateTestItems();
        Assert.Equal(items, StokpileFilterService.FilterByName(items, searchText, item => item.Name));
    }

    // STOK-229: Test filtering with different categories.
    [Theory]
    [InlineData("Dairy", 2)]
    [InlineData("Meat", 1)]
    [InlineData("Fresh Produce", 1)]
    public void FilterByCategory_ValidCategory_ReturnsMatchingItems(
        string category, int expectedCount)
    {
        // Arrange
        var items = CreateTestItems();

        // Act
        var result = StokpileFilterService.FilterByCategory(
            items,
            category,
            item => item.Category
        );

        // Assert
        Assert.Equal(expectedCount, result.Count);
        Assert.All(result, item => Assert.Equal(category, item.Category));
    }

    // STOK-229: Test a category with no matching items.
    [Fact]
    public void FilterByCategory_NoMatchingItems_ReturnsEmptyList()
    {
        // Arrange
        var items = CreateTestItems();

        // Act
        var result = StokpileFilterService.FilterByCategory(
            items,
            "Frozen",
            item => item.Category
        );

        // Assert
        Assert.Empty(result);
    }


    // STOK-229: Test clearing the category filter.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void FilterByCategory_ClearFilter_ReturnsAllItems(
        string? category)
    {
        // Arrange
        var items = CreateTestItems();

        // Act
        var result = StokpileFilterService.FilterByCategory(
            items,
            category,
            item => item.Category
        );

        // Assert
        Assert.Equal(items.Count, result.Count);
        Assert.Equal(items, result);
    }

    // STOK-229: Test case-insensitive filtering.
    [Theory]
    [InlineData("dairy")]
    [InlineData("DAIRY")]
    [InlineData("DaIrY")]
    public void FilterByCategory_DifferentCapitalization_ReturnsMatchingItems(
        string category)
    {
        // Arrange
        var items = CreateTestItems();

        // Act
        var result = StokpileFilterService.FilterByCategory(
            items,
            category,
            item => item.Category
        );

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, item => Assert.Equal("Dairy", item.Category));
    }

    // STOK-229: Test an empty Stokpile.
    [Fact]
    public void FilterByCategory_EmptyCollection_ReturnsEmptyList()
    {
        // Arrange
        var items = new List<TestItem>();

        // Act
        var result = StokpileFilterService.FilterByCategory(
            items,
            "Dairy",
            item => item.Category
        );

        // Assert
        Assert.Empty(result);
    }

    // STOK-229: Verify the original collection is preserved.
    [Fact]
    public void FilterByCategory_DoesNotModifyOriginalCollection()
    {
        // Arrange
        var items = CreateTestItems();
        var originalItems = new List<TestItem>(items);

        // Act
        var result = StokpileFilterService.FilterByCategory(
            items,
            "Dairy",
            item => item.Category
        );

        // Assert
        Assert.Equal(originalItems, items);
        Assert.Equal(2, result.Count);
        Assert.NotSame(items, result);
    }

    // STOK-220: Verify search command is not case sensitive, uses full words and starts of words to search

    [Theory]
    [InlineData("Mil", "Milk")]          // prefix of first word
    [InlineData("chi", "Chicken")]       // case-insensitive prefix
    [InlineData("app", "Apple")]
    [InlineData("Cheese", "Cheese")]     // full word
    public void FilterByName_PrefixMatch_IsCaseInsensitive(string search, string expectedName)
    {
        var items = CreateTestItems();
        var result = StokpileFilterService.FilterByName(items, search, i => i.Name);

        Assert.Single(result);
        Assert.Equal(expectedName, result[0].Name);
    }

    // STOK-220: Verify search command does not search using only middles or ends of words

    [Fact]
    public void FilterByName_DoesNotMatchMiddleOfWord()
    {
        var items = CreateTestItems();
        var result = StokpileFilterService.FilterByName(items, "icken", i => i.Name);

        Assert.Empty(result); // StartsWith only, not contains
    }

    // STOK-220: Verify search command matches any word in multi-word item name
    [Fact]
    public void FilterByName_MultiWordName_MatchesAnyWordPrefix()
    {
        var items = new List<TestItem>
    {
        new("Tomato Juice", "Drink"),
        new("Apple", "Fresh Produce")
    };

        var result = StokpileFilterService.FilterByName(items, "Jui", i => i.Name);

        Assert.Single(result);
        Assert.Equal("Tomato Juice", result[0].Name);
    }


}
