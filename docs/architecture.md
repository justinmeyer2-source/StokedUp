# MVVM and service-layer development standards

Use this guide when adding a feature or reviewing a change to StokedUp. Start with the user action and identify which layer owns each decision.

## Where code belongs

| Layer | Responsibilities | Example |
| --- | --- | --- |
| View | Bind controls to state and commands. Keep focus, gestures, scrolling and layout in the View. | Settings handles drag coordinates and auto-scrolling. |
| ViewModel | Coordinate commands, busy state, validation messages, confirmations and navigation. | The editor asks whether to continue after a duplicate match. |
| Service | Own reusable business rules and coordinate external operations. | ItemTransferService decides whether to preserve a matching Shopping List entry. |
| Data | Execute queries, enforce integrity, run transactions and migrate schemas. | LocalDatabase implements SQLite reads and writes. |
| Platform | Implement device-specific behavior and respond to lifecycle events. | AndroidDisplayService applies system bar visibility. |

Views and ViewModels must access persistence through application services. Keep SQL, database connections, preferences and Android APIs out of them. A ViewModel may use model types in bindings and service calls.

## Choose the service

| Operation | Contract |
| --- | --- |
| Validate, load or save inventory and shopping items | `IStokpileItemService`, `IShoppingListItemService` |
| Read category names or manage categories, expiration defaults and order | `ICategoryService` |
| Find potential Stokpile duplicates when adding or renaming | `IItemDuplicateService` |
| Move items between lists | `IItemTransferService` |
| Persist preferences or apply display changes | `ISettingsService`, `IDisplayService` |
| Prompt the user or navigate | `IDialogService`, `INavigationService` |

Extend an existing service when it already owns the rule. Pure, deterministic helpers such as `StokpileFilterService` and `StokpileSortService` can stay static. Put new external dependencies behind injectable interfaces.

## Follow a transfer through the app

1. [StokpilePageViewModel](../StokedUp/ViewModels/StokpilePageViewModel.cs) asks the user to confirm removal and choose whether to move the item. Finish these prompts before starting a transaction.
2. [ItemTransferService](../StokedUp/Services/ItemTransferService.cs) reads the source and checks for an existing Shopping List entry within one transaction. It preserves an existing entry or inserts a new one, then removes the source.
3. [LocalDatabase](../StokedUp/Data/LocalDatabase.cs) commits when the callback succeeds. If a required write fails, the service throws so SQLite can roll back.
4. The ViewModel updates its collection after success. A `false` transfer result means the existing destination was kept and the source was removed. An exception indicates failure.

Editor duplicate warnings are a separate decision. Both editors let the user continue after a warning. Only the Stokpile editor passes an excluded Stokpile ID. Shopping List IDs can overlap with Stokpile IDs.

## Add or change a feature

1. **Define the contract.** Place `IFeatureService.cs` in [Services/Interfaces](../StokedUp/Services/Interfaces) and `FeatureService.cs` in [Services](../StokedUp/Services). Put shared input records, results and enums in [Services/Contracts](../StokedUp/Services/Contracts). Keep the `StokedUp.Services` namespace across these folders. Use one public type per file and match its filename.
2. **Implement the rule.** Inject dependencies through constructors. Return enough information for the ViewModel to display the correct outcome. For example, category creation returns the stored name and `WasCreated`, avoiding a separate existence check.
3. **Add persistence only where needed.** Extend [ILocalDatabase](../StokedUp/Data/ILocalDatabase.cs) and its implementation together. Keep schema upgrades and historical seed values in the data layer. Put defaults for newly created records in the owning service.
4. **Register dependencies.** Use [MauiProgram.cs](../StokedUp/MauiProgram.cs). The database and shared services are singletons. Keep per-editor state out of singletons. Pages and editor ViewModels are transient. The Stokpile page ViewModel is shared across visits. Keep Android implementations in `Platforms/Android`.
5. **Connect the UI.** Bind XAML to properties and commands. Use `SetProperty` for change notifications and `ExecuteBusyAsync` for operations that need re-entry protection and error reporting. Refresh command availability when busy state changes. Preserve form values on failure so the user can retry.
6. **Use typed navigation.** Add main destinations to `MainDestination`, the navigation bar and `NavigationService`. Keep MAUI page construction inside the navigation implementation. Editors implement `IItemEditor` and call `CloseEditorAsync(this)` so a delayed save cannot close a different editor.

## Preserve atomic writes

Use `ILocalDatabase.RunInTransactionAsync` when several operations must succeed together. Perform dependent reads and writes through [ILocalTransaction](../StokedUp/Data/ILocalTransaction.cs) inside the callback.

- Keep the callback synchronous. Never retain the transaction or start background work with it.
- Keep prompts, navigation and network calls outside the transaction.
- Check required write results. Throw on failure after a partial write. Returning `false` normally still commits the transaction.
- Apply changes to UI collections after the transaction completes. Test rollback with a real SQLite database.

## Verify a change

Run from the repository root after following the [setup instructions](../README.md).

```powershell
dotnet test StokedUp.Tests/StokedUp.Tests.csproj
dotnet build StokedUp/StokedUp.csproj
git diff --check
```

| Change | Evidence to include in review |
| --- | --- |
| Service rule | Isolated tests with fake dependencies covering the decision and skipped writes. See [ServicePolicyTests](../StokedUp.Tests/ServicePolicyTests.cs). |
| ViewModel command | Exercise confirmation, cancellation, busy state, failed saves and retry where applicable. See [ItemEditorViewModelTests](../StokedUp.Tests/ItemEditorViewModelTests.cs). |
| Schema or transaction | Test persisted results, migration of existing data and rollback after a failed write. See [CategoryMigrationTests](../StokedUp.Tests/CategoryMigrationTests.cs) and [StokpileItemTransferTests](../StokedUp.Tests/StokpileItemTransferTests.cs). |
| XAML, navigation or Android behavior | Build the Android project and exercise the changed flow on a device or emulator. Record any unverified steps. |

The [test project](../StokedUp.Tests/StokedUp.Tests.csproj) links application source files. Check its include and exclude patterns when moving files or adding a ViewModel. Verify that the intended tests are discovered and keep device-only dependencies out of host tests.
