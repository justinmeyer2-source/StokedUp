
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;

namespace StokedUp.Tests;

public class ExpirationAlertServiceTests : IAsyncLifetime
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db3");

    private readonly LocalDatabase _database;
    private readonly StokpileItemService _stokpileItemService;
    private readonly FakeSettingsService _settings;
    private readonly FakeExpirationNotificationService _notifications;
    private readonly ExpirationAlertService _service;

    public ExpirationAlertServiceTests()
    {
        _database = new LocalDatabase(_path);

        _stokpileItemService = new StokpileItemService(_database);
        _settings = new FakeSettingsService();
        _notifications = new FakeExpirationNotificationService();

        _service = new ExpirationAlertService(
            _database,
            _stokpileItemService,
            _settings,
            _notifications);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    [Fact]
    public async Task NewItemInsideWindow_PostsOnceAndKeepsSummaryWhileUnread()
    {
        var milk = await AddItemAsync("Milk", DateTime.Today.AddDays(3));
        await _service.CheckRemindersAsync(default);
        Assert.Equal((milk.Id, "Milk expires in 3 days."), Assert.Single(_notifications.Reminders));
        _notifications.Active.Clear();
        var restarted = new ExpirationAlertService(_database, _stokpileItemService, _settings, _notifications);
        await restarted.CheckRemindersAsync(default);
        await restarted.RefreshUnreadAlertCountAsync();
        Assert.Single(_notifications.Reminders);
        Assert.Equal(3, _notifications.ShowCallCount);

        await _database.DeleteStokpileItemAsync(milk.Id);
        await AddItemAsync("Bread", DateTime.Today.AddDays(1));
        await restarted.CheckRemindersAsync(default);
        Assert.Equal(4, _notifications.ShowCallCount);
        Assert.Equal(1, _notifications.LastUnreadCount);
        Assert.Equal("Bread expires tomorrow.", _notifications.Reminders.Last().Message);
    }

    [Fact]
    public async Task Summary_RetriesAfterPermissionAndResetsAfterDisable()
    {
        await AddItemAsync("Milk", DateTime.Today);
        _notifications.PermissionGranted = false;
        await _service.CheckRemindersAsync(default);
        _notifications.PermissionGranted = true;
        await _service.CheckRemindersAsync(default);
        Assert.Equal(1, _notifications.ShowCallCount);
        _settings.SendExpirationNotifications = false;
        await _service.CheckRemindersAsync(default);
        _settings.SendExpirationNotifications = true;
        await _service.CheckRemindersAsync(default);
        Assert.Equal(2, _notifications.ShowCallCount);
    }

    [Fact]
    public async Task BackgroundCheck_UpdatesUnreadSummaryAndCancelsItAfterLastDeletion()
    {
        var milk = await AddItemAsync("Milk", DateTime.Today.AddDays(7));
        var bread = await AddItemAsync("Bread", DateTime.Today);
        var butter = await AddItemAsync("Butter", DateTime.Today.AddDays(8));
        await _service.CheckRemindersAsync(default);
        Assert.Equal(2, _notifications.LastUnreadCount);

        await _database.DeleteStokpileItemAsync(bread.Id);
        milk.ExpirationDate = DateTime.Today.AddDays(8);
        butter.ExpirationDate = DateTime.Today.AddDays(7);
        await _database.UpdateStokpileItemAsync(milk);
        await _database.UpdateStokpileItemAsync(butter);
        await _service.CheckRemindersAsync(default);
        Assert.Equal(1, _notifications.LastUnreadCount);
        Assert.Equal(butter.Id, Assert.Single(_notifications.Active).Key.Id);

        await _database.DeleteStokpileItemAsync(butter.Id);
        await _database.DeleteStokpileItemAsync(milk.Id);
        await _service.CheckRemindersAsync(default);
        Assert.Equal(1, _notifications.CancelCallCount);
        Assert.Empty(_notifications.Active);
        Assert.False(_notifications.ScheduleEnabled);
    }

    [Fact]
    public async Task Edit_ReplacesDueReminderAndCancelsItWhenMovedOutsideWindow()
    {
        var milk = await AddItemAsync("Milk", DateTime.Today.AddDays(7));
        await _service.CheckRemindersAsync(default);
        milk.ExpirationDate = DateTime.Today;
        await _database.UpdateStokpileItemAsync(milk);
        await _service.CheckRemindersAsync(default);
        Assert.Equal("Milk expires today.", Assert.Single(_notifications.Active).Value);

        milk.ExpirationDate = DateTime.Today.AddDays(30);
        await _database.UpdateStokpileItemAsync(milk);
        await _service.CheckRemindersAsync(default);
        Assert.Empty(_notifications.Active);
        Assert.True(_notifications.ScheduleEnabled);

        milk.ExpirationDate = DateTime.Today.AddDays(7);
        await _database.UpdateStokpileItemAsync(milk);
        await _service.CheckRemindersAsync(default);
        Assert.Equal("Milk expires in 7 days.", Assert.Single(_notifications.Active).Value);
    }

    [Fact]
    public async Task Delete_CancelsOnlyDeletedItemsReminderAndPreservesRenamedItem()
    {
        var milk = await AddItemAsync("Milk", DateTime.Today);
        var butter = await AddItemAsync("Butter", DateTime.Today);
        await _service.CheckRemindersAsync(default);
        await _database.DeleteStokpileItemAsync(milk.Id);
        butter.Name = "Salted butter";
        await _database.UpdateStokpileItemAsync(butter);
        await _service.CheckRemindersAsync(default);
        var remaining = Assert.Single(_notifications.Active);
        Assert.Equal(butter.Id, remaining.Key.Id);
        Assert.Equal("Salted butter expires today.", remaining.Value);
        _notifications.Active.Clear(); // User dismissed the notification.
        await _service.CheckRemindersAsync(default);
        Assert.Empty(_notifications.Active);
        Assert.Equal(3, _notifications.Reminders.Count);
    }

    [Fact]
    public async Task ReminderSchedule_TracksFutureInventoryAndSettings()
    {
        await _service.CheckRemindersAsync(default);
        Assert.False(_notifications.ScheduleEnabled);
        var item = await AddItemAsync("Milk", DateTime.Today.AddDays(30));
        await _service.CheckRemindersAsync(default);
        Assert.True(_notifications.ScheduleEnabled);
        Assert.Empty(_notifications.Reminders);

        _settings.SendExpirationNotifications = false;
        await _service.CheckRemindersAsync(default);
        Assert.False(_notifications.ScheduleEnabled);
        _settings.SendExpirationNotifications = true;
        await _service.CheckRemindersAsync(default);
        Assert.True(_notifications.ScheduleEnabled);

        await _database.DeleteStokpileItemAsync(item.Id);
        await _service.CheckRemindersAsync(default);
        Assert.False(_notifications.ScheduleEnabled);
    }

    [Fact]
    public async Task ReminderSchedule_IncludesDayAfterExpiration()
    {
        var item = await AddItemAsync("Milk", DateTime.Today);
        await _service.CheckRemindersAsync(default);
        Assert.True(_notifications.ScheduleEnabled);
        item.ExpirationDate = DateTime.Today.AddDays(-1);
        await _database.UpdateStokpileItemAsync(item);
        await _service.CheckRemindersAsync(default);
        Assert.True(_notifications.ScheduleEnabled);
        item.ExpirationDate = DateTime.Today.AddDays(-2);
        await _database.UpdateStokpileItemAsync(item);
        await _service.CheckRemindersAsync(default);
        Assert.False(_notifications.ScheduleEnabled);
    }

    [Fact]
    public async Task ExpirationDay_PostsOnceWithoutReopeningReadAlert()
    {
        var milk = await AddItemAsync("Milk", DateTime.Today);
        _settings.SendExpirationNotifications = false;
        await _service.MarkAllAlertsAsReadAsync();
        Assert.Empty(_notifications.Reminders);
        _settings.SendExpirationNotifications = true;
        await _service.CheckRemindersAsync(default);
        await _service.RefreshUnreadAlertCountAsync();
        var restarted = new ExpirationAlertService(_database, _stokpileItemService, _settings, _notifications);
        await restarted.CheckRemindersAsync(default);
        Assert.Equal((milk.Id, "Milk expires today."), Assert.Single(_notifications.Reminders));
        Assert.Equal(ExpirationNotificationType.ExpirationDay, Assert.Single(_notifications.Types));
        Assert.True(Assert.Single(await _service.GetExpirationAlertsAsync()).IsRead);
    }

    [Fact]
    public async Task ExpirationDay_CanCoincideWithPreferredAndDayAfterReminders()
    {
        await AddItemAsync("Milk", DateTime.Today);
        await AddItemAsync("Butter", DateTime.Today.AddDays(7));
        await _database.AddStokpileItemAsync(new StokpileItemTable
        {
            Name = "Cheese", Category = "Dairy", Quantity = 1, ExpirationDate = DateTime.Today.AddDays(-1)
        });
        await _service.CheckRemindersAsync(default);
        Assert.Equal(3, _notifications.Reminders.Count);
        Assert.Contains(_notifications.Reminders, r => r.Message == "Cheese has expired.");
        Assert.Contains(_notifications.Reminders, r => r.Message == "Milk expires today.");
        Assert.Contains(_notifications.Reminders, r => r.Message == "Butter expires in 7 days.");
    }

    [Fact]
    public async Task MissedReminder_RetriesUntilDeliveredAndUsesRemainingDays()
    {
        var item = new StokpileItemTable
        {
            Name = "Milk", Category = "Dairy", Quantity = 1,
            DateAdded = DateTime.Today.AddDays(-10), ExpirationDate = DateTime.Today.AddDays(6)
        };
        await _database.AddStokpileItemAsync(item);
        _notifications.PermissionGranted = false;
        await _service.CheckRemindersAsync(default);
        Assert.Empty(_notifications.Reminders);
        _notifications.PermissionGranted = true;
        await _service.CheckRemindersAsync(default);
        _notifications.Active.Clear();
        await _service.RefreshUnreadAlertCountAsync();
        Assert.Equal((item.Id, "Milk expires in 6 days."), Assert.Single(_notifications.Reminders));
    }

    [Fact]
    public async Task MissedReminder_PreservesEarlierDeliveryWhenAnotherItemIsDue()
    {
        var milk = new StokpileItemTable
        {
            Name = "Milk", Category = "Dairy", Quantity = 1,
            DateAdded = DateTime.Today.AddDays(-10), ExpirationDate = DateTime.Today.AddDays(1)
        };
        await _database.AddStokpileItemAsync(milk);
        await _service.CheckRemindersAsync(default);
        Assert.Equal(ExpirationNotificationType.DayBeforeExpiration, Assert.Single(_notifications.Types));
        _notifications.Reminders.Clear();
        var bread = await AddItemAsync("Bread", DateTime.Today.AddDays(7));
        await _service.CheckRemindersAsync(default);
        await _service.CheckRemindersAsync(default);
        Assert.Equal((bread.Id, "Bread expires in 7 days."), Assert.Single(_notifications.Reminders));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WindowTransition_ReopensOnceRegardlessOfNotificationSetting(bool enabled)
    {
        _settings.SendExpirationNotifications = enabled;
        await AddItemAsync("Milk", DateTime.Today.AddDays(5));
        await _service.MarkAllAlertsAsReadAsync();
        _settings.ExpirationAlertDays = 3;
        Assert.Empty(await _service.GetExpirationAlertsAsync());
        _settings.ExpirationAlertDays = 7;
        Assert.Equal(1, await _service.GetUnreadAlertCountAsync());
        await _service.MarkAllAlertsAsReadAsync();
        await _service.CheckRemindersAsync(default);
        Assert.Equal(0, await _service.GetUnreadAlertCountAsync());
        Assert.Equal(enabled ? 1 : 0, _notifications.Reminders.Count);
    }

    [Fact]
    public async Task ExpiredWindow_ReopensOnceAndDelayedDeliveryPreservesReadChoice()
    {
        await AddItemAsync("Milk", DateTime.Today);
        var alert = Assert.Single(await _service.GetExpirationAlertsAsync());
        // Simulate yesterday's approaching state without changing the device clock.
        var item = alert.Item;
        item.ExpirationDate = DateTime.Today.AddDays(-1);
        await _database.UpdateStokpileItemAsync(item);
        var expired = Assert.Single(await _service.GetExpirationAlertsAsync());
        var previous = (await _database.GetExpirationAlertStateAsync(expired.NotificationKey))!;
        previous.LastKnownAlertState = (int)ExpirationAlertState.Approaching;
        previous.IsRead = true;
        await _database.SaveExpirationAlertStateAsync(previous);

        _settings.SendExpirationNotifications = false;
        await _service.CheckRemindersAsync(default);
        Assert.Equal(1, await _service.GetUnreadAlertCountAsync());
        await _service.MarkAllAlertsAsReadAsync();
        _settings.SendExpirationNotifications = true;
        await _service.CheckRemindersAsync(default);
        Assert.Equal(ExpirationNotificationType.DayAfterExpiration, Assert.Single(_notifications.Types));
        Assert.Equal(0, await _service.GetUnreadAlertCountAsync());
    }

    [Fact]
    public async Task SevenDayReminder_OnlyPostsOnceAcrossRefreshAndRestart()
    {
        var milk = await AddItemAsync("Milk", DateTime.Today.AddDays(7));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(9));
        await AddItemAsync("Butter", DateTime.Today.AddDays(8));
        await _service.MarkAllAlertsAsReadAsync();
        await _service.RefreshUnreadAlertCountAsync();
        var restarted = new ExpirationAlertService(_database, _stokpileItemService, _settings, _notifications);
        await restarted.CheckRemindersAsync(default);
        Assert.Equal((milk.Id, "Milk expires in 7 days."), Assert.Single(_notifications.Reminders));
    }

    [Fact]
    public async Task Reminder_RetriesAfterPermissionGrantedAndRespectsSettings()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(3));
        _settings.ExpirationAlertDays = 3;
        _settings.SendExpirationNotifications = false;
        await _service.CheckRemindersAsync(default);
        _settings.SendExpirationNotifications = true;
        _notifications.PermissionGranted = false;
        await _service.CheckRemindersAsync(default);
        Assert.Empty(_notifications.Reminders);
        _notifications.PermissionGranted = true;
        await _service.CheckRemindersAsync(default);
        Assert.Equal("Milk expires in 3 days.", Assert.Single(_notifications.Reminders).Message);
    }

    [Theory]
    [InlineData(7, 2024, 2, 29)]
    [InlineData(3, 2024, 3, 4)]
    [InlineData(14, 2024, 2, 22)]
    public void Schedule_QualifiesThroughoutReminderWindow(int days, int year, int month, int day)
    {
        var schedule = ExpirationNotificationSchedule.Calculate(new DateTime(2024, 3, 7, 23, 59, 0), days)!;
        var reminder = new DateOnly(year, month, day);
        var expiration = new DateOnly(2024, 3, 7);
        Assert.Equal(reminder, schedule.PreferredReminderDate);
        Assert.False(schedule.IsDue(ExpirationNotificationType.PreferredReminder, reminder.AddDays(-1)));
        Assert.True(schedule.IsDue(ExpirationNotificationType.PreferredReminder, reminder));
        Assert.True(schedule.IsDue(ExpirationNotificationType.PreferredReminder, reminder.AddDays(1)));
        Assert.Equal(expiration.AddDays(-1), schedule.DayBeforeExpirationDate);
        Assert.Equal(expiration, schedule.ExpirationDate);
        Assert.Equal(expiration.AddDays(1), schedule.DayAfterExpirationDate);
    }

    [Fact]
    public void Schedule_SkipsMissingDatesAndAvoidsDuplicateSameDayReminders()
    {
        Assert.Null(ExpirationNotificationSchedule.Calculate(default, 7));
        var schedule = ExpirationNotificationSchedule.Calculate(new DateTime(2027, 1, 1), 0)!;
        Assert.Null(schedule.PreferredReminderDate);
        Assert.True(schedule.IsDue(ExpirationNotificationType.ExpirationDay, schedule.ExpirationDate));
    }

    [Fact]
    public async Task DueNotification_UsesCurrentSettingsIndependentlyOfReadStatus()
    {
        _settings.ExpirationAlertDays = 1;
        await AddItemAsync("Milk", DateTime.Today.AddDays(3));
        Assert.Empty(await _service.GetExpirationAlertsAsync());
        _settings.ExpirationAlertDays = 7;
        await _service.MarkAllAlertsAsReadAsync();
        _settings.ExpirationAlertDays = 3;
        var alert = Assert.Single(await _service.GetExpirationAlertsAsync());
        Assert.True(alert.IsRead);
        await _service.CheckRemindersAsync(default);
        Assert.Equal(ExpirationNotificationType.PreferredReminder, Assert.Single(_notifications.Types));
    }

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();

        if (File.Exists(_path))
            File.Delete(_path);
    }

    private async Task<StokpileItemTable> AddItemAsync(
        string name,
        DateTime expirationDate)
    {
        var input = new StokpileItemInput(
            Name: name,
            QuantityText: "1",
            Unit: "",
            Category: "Dairy",
            ExpirationDate: expirationDate,
            Notes: "",
            AllowedCategories: ["Dairy"]);

        var validation = _stokpileItemService.Validate(input);

        Assert.True(validation.IsValid);

        return await _stokpileItemService.AddStokpileItemAsync(
            input,
            validation.ParsedQuantity);
    }

    [Fact]
    public async Task GetExpirationStatusesAsync_ReturnsNormalForMissingExpirationDate()
    {
        var item = new StokpileItemTable
        {
            Id = 1,
            Name = "Milk",
            ExpirationDate = default
        };

        var result = await _service.GetExpirationStatusesAsync([item]);

        Assert.Equal(ExpirationStatus.Normal, result[1]);
    }

    [Fact]
    public async Task GetExpirationStatusesAsync_ReturnsOverdueForExpiredItem()
    {
        var item = new StokpileItemTable
        {
            Id = 1,
            Name = "Milk",
            ExpirationDate = DateTime.Today.AddDays(-1)
        };

        var result = await _service.GetExpirationStatusesAsync([item]);

        Assert.Equal(ExpirationStatus.Overdue, result[1]);
    }

    [Fact]
    public async Task GetExpirationStatusesAsync_ReturnsApproachingForItemExpiringToday()
    {
        var item = new StokpileItemTable
        {
            Id = 1,
            Name = "Milk",
            ExpirationDate = DateTime.Today
        };

        var result = await _service.GetExpirationStatusesAsync([item]);

        Assert.Equal(ExpirationStatus.Approaching, result[1]);
    }

    [Fact]
    public async Task GetExpirationStatusesAsync_ReturnsApproachingWithinAlertWindow()
    {
        _settings.ExpirationAlertDays = 7;

        var item = new StokpileItemTable
        {
            Id = 1,
            Name = "Milk",
            ExpirationDate = DateTime.Today.AddDays(5)
        };

        var result = await _service.GetExpirationStatusesAsync([item]);

        Assert.Equal(ExpirationStatus.Approaching, result[1]);
    }

    [Fact]
    public async Task GetExpirationStatusesAsync_ReturnsNormalBeyondAlertWindow()
    {
        _settings.ExpirationAlertDays = 7;

        var item = new StokpileItemTable
        {
            Id = 1,
            Name = "Milk",
            ExpirationDate = DateTime.Today.AddDays(8)
        };

        var result = await _service.GetExpirationStatusesAsync([item]);

        Assert.Equal(ExpirationStatus.Normal, result[1]);
    }

    [Fact]
    public async Task GetExpirationStatusesAsync_ReturnsStatusForEveryItem()
    {
        var items = new List<StokpileItemTable>
        {
            new()
            {
                Id = 1,
                Name = "Milk",
                ExpirationDate = DateTime.Today.AddDays(-1)
            },
            new()
            {
                Id = 2,
                Name = "Cheese",
                ExpirationDate = DateTime.Today.AddDays(3)
            },
            new()
            {
                Id = 3,
                Name = "Butter",
                ExpirationDate = DateTime.Today.AddDays(10)
            }
        };

        var result = await _service.GetExpirationStatusesAsync(items);

        Assert.Equal(3, result.Count);
        Assert.Equal(ExpirationStatus.Overdue, result[1]);
        Assert.Equal(ExpirationStatus.Approaching, result[2]);
        Assert.Equal(ExpirationStatus.Normal, result[3]);
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_IncludesExpiredItems()
    {
        var dairyCategory = (await _database.GetCategoryRecordsAsync())
        .Single(category => category.Name == "Dairy");

        await _database.AddStokpileItemAsync(new StokpileItemTable
        {
            Name = "Expired Milk",
            Quantity = 1,
            Unit = "",
            CategoryId = dairyCategory.Id,
            Category = dairyCategory.Name,
            ExpirationDate = DateTime.Today.AddDays(-1),
            Notes = "",
            DateAdded = DateTime.Now
        });

        var alerts = await _service.GetExpirationAlertsAsync();

        var alert = Assert.Single(alerts);

        Assert.Equal("Expired Milk", alert.Item.Name);
        Assert.True(alert.IsExpired);
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_IncludesItemsExpiringToday()
    {
        await AddItemAsync("Milk", DateTime.Today);

        var alerts = await _service.GetExpirationAlertsAsync();

        Assert.Single(alerts);
        Assert.False(alerts[0].IsExpired);
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_IncludesItemAtAlertCutoff()
    {
        _settings.ExpirationAlertDays = 7;

        await AddItemAsync("Milk", DateTime.Today.AddDays(7));

        var alerts = await _service.GetExpirationAlertsAsync();

        Assert.Single(alerts);
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_ExcludesItemsBeyondAlertCutoff()
    {
        _settings.ExpirationAlertDays = 7;

        await AddItemAsync("Milk", DateTime.Today.AddDays(8));

        var alerts = await _service.GetExpirationAlertsAsync();

        Assert.Empty(alerts);
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_ExcludesItemsWithoutExpirationDate()
    {
        var dairyCategory = (await _database.GetCategoryRecordsAsync())
            .Single(category => category.Name == "Dairy");

        await _database.AddStokpileItemAsync(new StokpileItemTable
        {
            Name = "Milk",
            Quantity = 1,
            Unit = "",
            CategoryId = dairyCategory.Id,
            Category = dairyCategory.Name, // NEW
            ExpirationDate = default,
            Notes = "",
            DateAdded = DateTime.Now
        });

        var alerts = await _service.GetExpirationAlertsAsync();

        Assert.Empty(alerts);
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_SortsByExpirationDateThenName()
    {
        DateTime expirationDate = DateTime.Today.AddDays(3);

        await AddItemAsync("Banana", expirationDate);
        await AddItemAsync("Apple", expirationDate);
        await AddItemAsync("Milk", DateTime.Today.AddDays(1));

        var alerts = await _service.GetExpirationAlertsAsync();

        Assert.Equal(
            ["Milk", "Apple", "Banana"],
            alerts.Select(alert => alert.Item.Name).ToList());
    }

    [Fact]
    public async Task GetExpirationAlertsAsync_CreatesExpectedNotificationKey()
    {
        var item = await AddItemAsync(
            "Milk",
            DateTime.Today.AddDays(2));

        var alert = Assert.Single(await _service.GetExpirationAlertsAsync());

        Assert.Equal(
            $"{item.Id}:{item.ExpirationDate.Ticks}",
            alert.NotificationKey);
    }

    [Fact]
    public async Task SetAlertReadStatusAsync_MarksAlertAsRead()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(2));

        var alert = Assert.Single(await _service.GetExpirationAlertsAsync());

        await _service.SetAlertReadStatusAsync(
            alert.NotificationKey,
            true);

        var updatedAlert =
            Assert.Single(await _service.GetExpirationAlertsAsync());

        Assert.True(updatedAlert.IsRead);
    }

    [Fact]
    public async Task SetAlertReadStatusAsync_MarksAlertAsUnread()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(2));

        var alert = Assert.Single(await _service.GetExpirationAlertsAsync());

        await _service.SetAlertReadStatusAsync(
            alert.NotificationKey,
            true);

        await _service.SetAlertReadStatusAsync(
            alert.NotificationKey,
            false);

        var updatedAlert =
            Assert.Single(await _service.GetExpirationAlertsAsync());

        Assert.False(updatedAlert.IsRead);
    }

    [Fact]
    public async Task SetAlertReadStatusAsync_IgnoresEmptyNotificationKey()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(2));

        await _service.SetAlertReadStatusAsync("", true);

        Assert.Equal(1, await _service.GetUnreadAlertCountAsync());
    }

    [Fact]
    public async Task SetAlertReadStatusAsync_IgnoresUnknownNotificationKey()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(2));

        await _service.SetAlertReadStatusAsync("unknown-key", true);

        Assert.Equal(1, await _service.GetUnreadAlertCountAsync());
    }

    [Fact]
    public async Task GetUnreadAlertCountAsync_ReturnsOnlyUnreadAlerts()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(1));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(2));

        var alerts = await _service.GetExpirationAlertsAsync();

        await _service.SetAlertReadStatusAsync(
            alerts[0].NotificationKey,
            true);

        Assert.Equal(1, await _service.GetUnreadAlertCountAsync());
    }

    [Fact]
    public async Task MarkAllAlertsAsReadAsync_MarksEveryAlertAsRead()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(1));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(2));

        await _service.MarkAllAlertsAsReadAsync();

        var alerts = await _service.GetExpirationAlertsAsync();

        Assert.All(alerts, alert => Assert.True(alert.IsRead));
        Assert.Equal(0, await _service.GetUnreadAlertCountAsync());
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_RaisesUnreadAlertCountChanged()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(1));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(2));

        int? raisedCount = null;

        _service.UnreadAlertCountChanged += (_, count) =>
        {
            raisedCount = count;
        };

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(2, raisedCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_ShowsNotificationWhenEnabledAndUnreadAlertsExist()
    {
        _settings.SendExpirationNotifications = true;

        await AddItemAsync("Milk", DateTime.Today.AddDays(1));

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(1, _notifications.ShowCallCount);
        Assert.Equal(1, _notifications.LastUnreadCount);
        Assert.Equal(0, _notifications.CancelCallCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_CancelsNotificationWhenNotificationsAreDisabled()
    {
        _settings.SendExpirationNotifications = false;

        await AddItemAsync("Milk", DateTime.Today.AddDays(1));

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(0, _notifications.ShowCallCount);
        Assert.Equal(1, _notifications.CancelCallCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_CancelsNotificationWhenNoUnreadAlertsExist()
    {
        await AddItemAsync("Milk", DateTime.Today.AddDays(1));

        var alert = Assert.Single(await _service.GetExpirationAlertsAsync());

        await _service.SetAlertReadStatusAsync(
            alert.NotificationKey,
            true);

        _notifications.Reset();

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(0, _notifications.ShowCallCount);
        Assert.Equal(1, _notifications.CancelCallCount);
    }

    [Fact]
    public async Task RequestNotificationPermissionAsync_DelegatesToNotificationService()
    {
        _notifications.PermissionGranted = true;

        bool result = await _service.RequestNotificationPermissionAsync();

        Assert.True(result);
        Assert.Equal(1, _notifications.PermissionRequestCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_IncreasingAlertDaysUpdatesNotification()
    {
        _settings.ExpirationAlertDays = 3;
        _settings.SendExpirationNotifications = true;

        await AddItemAsync("Milk", DateTime.Today.AddDays(2));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(8));
        await AddItemAsync("Butter", DateTime.Today.AddDays(12));

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(1, _notifications.LastUnreadCount);

        _notifications.Reset();

        _settings.ExpirationAlertDays = 10;

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(2, await _service.GetUnreadAlertCountAsync());
        Assert.Equal(2, _notifications.LastUnreadCount);
        Assert.Equal(1, _notifications.ShowCallCount);
        Assert.Equal(0, _notifications.CancelCallCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_DecreasingAlertDaysUpdatesNotification()
    {
        _settings.ExpirationAlertDays = 14;
        _settings.SendExpirationNotifications = true;

        await AddItemAsync("Milk", DateTime.Today.AddDays(2));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(8));
        await AddItemAsync("Butter", DateTime.Today.AddDays(12));

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(3, _notifications.LastUnreadCount);

        _notifications.Reset();

        _settings.ExpirationAlertDays = 3;

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(1, await _service.GetUnreadAlertCountAsync());
        Assert.Equal(1, _notifications.LastUnreadCount);
        Assert.Equal(1, _notifications.ShowCallCount);
        Assert.Equal(0, _notifications.CancelCallCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_DisablingNotificationsPreservesInAppAlerts()
    {
        _settings.ExpirationAlertDays = 7;
        _settings.SendExpirationNotifications = true;

        await AddItemAsync("Milk", DateTime.Today.AddDays(2));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(5));

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(2, _notifications.LastUnreadCount);

        _notifications.Reset();

        int? raisedCount = null;

        _service.UnreadAlertCountChanged += (_, count) =>
        {
            raisedCount = count;
        };

        _settings.SendExpirationNotifications = false;

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(2, await _service.GetUnreadAlertCountAsync());
        Assert.Equal(2, (await _service.GetExpirationAlertsAsync()).Count);
        Assert.Equal(2, raisedCount);
        Assert.Equal(0, _notifications.ShowCallCount);
        Assert.Equal(1, _notifications.CancelCallCount);
    }

    [Fact]
    public async Task RefreshUnreadAlertCountAsync_ReenablingNotificationsRestoresNotification()
    {
        _settings.ExpirationAlertDays = 7;
        _settings.SendExpirationNotifications = false;

        await AddItemAsync("Milk", DateTime.Today.AddDays(2));
        await AddItemAsync("Cheese", DateTime.Today.AddDays(5));

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(0, _notifications.ShowCallCount);
        Assert.Equal(1, _notifications.CancelCallCount);
        Assert.Equal(2, await _service.GetUnreadAlertCountAsync());

        _notifications.Reset();

        _settings.SendExpirationNotifications = true;

        await _service.RefreshUnreadAlertCountAsync();

        Assert.Equal(1, _notifications.ShowCallCount);
        Assert.Equal(2, _notifications.LastUnreadCount);
        Assert.Equal(0, _notifications.CancelCallCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AreNotificationsEnabledAsync_ReturnsSystemPermission(
        bool systemEnabled)
    {
        _notifications.SystemNotificationsEnabled = systemEnabled;

        bool result = await _service.AreNotificationsEnabledAsync();

        Assert.Equal(systemEnabled, result);
        Assert.Equal(0, _notifications.PermissionRequestCount);
    }

    [Fact]
    public async Task OpenNotificationSettingsAsync_DelegatesToNotificationService()
    {
        _notifications.Reset();

        await _service.OpenNotificationSettingsAsync();

        Assert.Equal(1, _notifications.OpenSettingsCallCount);
        Assert.Equal(0, _notifications.PermissionRequestCount);
    }
    private sealed class FakeSettingsService : ISettingsService
    {
        public int ExpirationAlertDays { get; set; } = 7;

        public bool SendExpirationNotifications { get; set; } = true;

        // STOK-297: Match the supported expiration alert options.
        public IReadOnlyList<int> ExpirationAlertDayValues { get; } =
            [3, 5, 7, 10, 14];

        public IReadOnlyList<string> ExpirationAlertOptions =>
            ExpirationAlertDayValues
                .Select(FormatExpirationAlertOption)
                .ToList();

        public Task InitializeAsync() => Task.CompletedTask;

        public Task<int> GetExpirationAlertDaysAsync() =>
            Task.FromResult(ExpirationAlertDays);

        public Task SetExpirationAlertDaysAsync(int days)
        {
            ExpirationAlertDays = days;
            return Task.CompletedTask;
        }

        public string FormatExpirationAlertOption(int days) =>
            $"{days} days";

        public int ParseExpirationAlertDays(string? option)
        {
            if (string.IsNullOrWhiteSpace(option))
                return 7;

            string number = new(option.TakeWhile(char.IsDigit).ToArray());

            return int.TryParse(number, out int days) ? days : 7;
        }

        public Task<bool> GetSendExpirationNotificationsAsync() =>
            Task.FromResult(SendExpirationNotifications);

        public Task SetSendExpirationNotificationsAsync(bool enabled)
        {
            SendExpirationNotifications = enabled;
            return Task.CompletedTask;
        }

        public Task<bool> GetNotificationPermissionRequestedAsync()
        {
            return Task.FromResult(false);
        }

        public Task SetNotificationPermissionRequestedAsync(bool requested)
        {
            return Task.CompletedTask;
        }

        public Task<string> GetAppThemeAsync() =>
            Task.FromResult("Light");

        public Task SetAppThemeAsync(string theme) =>
            Task.CompletedTask;
    }

    private sealed class FakeExpirationNotificationService
        : IExpirationNotificationService
    {
        public int ShowCallCount { get; private set; }
        public bool ScheduleEnabled { get; private set; }
        public void SetReminderScheduleEnabled(bool enabled) => ScheduleEnabled = enabled;

        public int CancelCallCount { get; private set; }

        public int PermissionRequestCount { get; private set; }

        public int LastUnreadCount { get; private set; }

        public bool PermissionGranted { get; set; } = true;

        public List<(int Id, string Message)> Reminders { get; } = [];

        public List<ExpirationNotificationType> Types { get; } = [];
        public Dictionary<(int Id, ExpirationNotificationType Type), string> Active { get; } = [];
        public IReadOnlyDictionary<(int Id, ExpirationNotificationType Type), string> GetActiveReminders() =>
            new Dictionary<(int, ExpirationNotificationType), string>(Active);
        public void CancelReminder(int itemId, ExpirationNotificationType type) => Active.Remove((itemId, type));

        public Task<bool> ShowReminderAsync(int itemId, string message, ExpirationNotificationType type)
        {
            if (PermissionGranted)
            {
                Reminders.Add((itemId, message));
                Active[(itemId, type)] = message;
                Types.Add(type);
            }
            return Task.FromResult(PermissionGranted);
        }

        public Task<bool> RequestPermissionAsync()
        {
            PermissionRequestCount++;
            return Task.FromResult(PermissionGranted);
        }

        public Task<bool> ShowOrUpdateNotificationAsync(int unreadCount)
        {
            if (!PermissionGranted)
                return Task.FromResult(false);
            ShowCallCount++;
            LastUnreadCount = unreadCount;
            return Task.FromResult(true);
        }

        public Task CancelNotificationAsync()
        {
            CancelCallCount++;
            return Task.CompletedTask;
        }

        public void Reset()
        {
            ShowCallCount = 0;
            CancelCallCount = 0;
            LastUnreadCount = 0;
            PermissionRequestCount = 0;
            OpenSettingsCallCount = 0;
        }

        // STOK-299: Simulate Android system notification settings.
        public bool SystemNotificationsEnabled { get; set; } = true;

        public int OpenSettingsCallCount { get; private set; }

        public Task<bool> AreNotificationsEnabledAsync()
        {
            return Task.FromResult(SystemNotificationsEnabled);
        }

        public Task OpenNotificationSettingsAsync()
        {
            OpenSettingsCallCount++;
            return Task.CompletedTask;
        }
    }
}
