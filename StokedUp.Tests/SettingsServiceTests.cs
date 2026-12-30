
using StokedUp.Data;
using StokedUp.Services;

namespace StokedUp.Tests;

public class SettingsServiceTests : IAsyncLifetime
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db3");

    private readonly LocalDatabase _database;
    private readonly SettingsService _service;

    public SettingsServiceTests()
    {
        _database = new LocalDatabase(_path);
        _service = new SettingsService(_database);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();

        if (File.Exists(_path))
            File.Delete(_path);
    }

    [Fact]
    public async Task GetExpirationAlertDaysBeforeAsync_ReturnsDefaultValue()
    {
        int days = await _service.GetExpirationAlertDaysBeforeAsync();

        Assert.Equal(7, days);
    }

    [Fact]
    public void ExpirationAlertDayBeforeValues_ContainsExpectedOptions()
    {
        Assert.Equal([3, 5, 7, 10, 14],
            _service.ExpirationAlertDayValues);
    }

    [Fact]
    public async Task SetExpirationAlertDaysBeforeAsync_SavesValidValue()
    {
        await _service.SetExpirationAlertDaysBeforeAsync(14);

        Assert.Equal(14, await _service.GetExpirationAlertDaysBeforeAsync());
    }

    [Fact]
    public async Task SetExpirationAlertDaysBeforeAsync_UsesDefaultForInvalidValue()
    {
        await _service.SetExpirationAlertDaysBeforeAsync(2);

        Assert.Equal(7, await _service.GetExpirationAlertDaysBeforeAsync());
    }

    [Fact]
    public async Task SetExpirationAlertDaysBeforeAsync_PersistsValue()
    {
        await _service.SetExpirationAlertDaysBeforeAsync(5);

        var secondService = new SettingsService(_database);

        Assert.Equal(5, await secondService.GetExpirationAlertDaysBeforeAsync());
    }

    [Fact]
    public async Task SetExpirationAlertDaysBeforeAsync_PersistsTenDayOptionAfterDatabaseReopens()
    {
        await _service.SetExpirationAlertDaysBeforeAsync(10);

        Assert.Equal(10, await _service.GetExpirationAlertDaysBeforeAsync());

        await _database.CloseAsync();

        var reopenedDatabase = new LocalDatabase(_path);

        try
        {
            var reopenedService = new SettingsService(reopenedDatabase);

            Assert.Equal(10,
                await reopenedService.GetExpirationAlertDaysBeforeAsync());
        }
        finally
        {
            await reopenedDatabase.CloseAsync();
        }
    }

    [Fact]
    public async Task GetSendExpirationNotificationsAsync_ReturnsDefaultValue()
    {
        bool enabled = await _service.GetSendExpirationNotificationsAsync();

        Assert.True(enabled);
    }

    [Fact]
    public async Task SetSendExpirationNotificationsAsync_DisablesNotifications()
    {
        await _service.SetSendExpirationNotificationsAsync(false);

        Assert.False(await _service.GetSendExpirationNotificationsAsync());
    }

    [Fact]
    public async Task SetSendExpirationNotificationsAsync_PersistsValue()
    {
        await _service.SetSendExpirationNotificationsAsync(false);

        var secondService = new SettingsService(_database);

        Assert.False(await secondService.GetSendExpirationNotificationsAsync());
    }

    [Fact]
    public async Task GetAppThemeAsync_ReturnsDefaultTheme()
    {
        string theme = await _service.GetAppThemeAsync();

        Assert.Equal("System", theme);
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public async Task SetAppThemeAsync_SavesValidTheme(string theme)
    {
        await _service.SetAppThemeAsync(theme);

        Assert.Equal(theme, await _service.GetAppThemeAsync());
    }

    [Fact]
    public async Task SetAppThemeAsync_IgnoresInvalidTheme()
    {
        await _service.SetAppThemeAsync("Light");
        await _service.SetAppThemeAsync("Blue");

        Assert.Equal("Light", await _service.GetAppThemeAsync());
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    [InlineData("System")]
    public async Task SetAppThemeAsync_PersistsTheme(string theme)
    {
        await _service.SetAppThemeAsync("Dark");
        await _service.SetAppThemeAsync(theme);

        var secondService = new SettingsService(_database);

        Assert.Equal(theme, await secondService.GetAppThemeAsync());
    }

    [Theory]
    [InlineData(3, "3 days")]
    [InlineData(5, "5 days")]
    [InlineData(7, "7 days")]
    [InlineData(10, "10 days")]
    [InlineData(14, "14 days")]
    public void FormatExpirationAlertOption_ReturnsExpectedText(
        int days,
        string expected)
    {
        Assert.Equal(expected, _service.FormatExpirationAlertOption(days));
    }

    [Theory]
    [InlineData("3 days", 3)]
    [InlineData("5 days", 5)]
    [InlineData("7 days", 7)]
    [InlineData("10 days", 10)]
    [InlineData("14 days", 14)]
    public void ParseExpirationAlertDaysBefore_ReturnsExpectedValue(
        string option,
        int expected)
    {
        Assert.Equal(expected, _service.ParseExpirationAlertDaysBefore(option));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("2 days")]
    [InlineData("1 day")]
    public void ParseExpirationAlertDaysBefore_ReturnsDefaultForInvalidOption(
        string? option)
    {
        Assert.Equal(7, _service.ParseExpirationAlertDaysBefore(option));
    }
    [Fact]
    public void FormatExpirationAlertOption_UsesDefaultForUnsupportedValue()
    {
        Assert.Equal("7 days",
            _service.FormatExpirationAlertOption(1));
    }
}
