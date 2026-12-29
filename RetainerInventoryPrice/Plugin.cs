using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using RetainerInventoryPrice.Core;
using RetainerInventoryPrice.Windows;

namespace RetainerInventoryPrice;

public sealed class Plugin : IDalamudPlugin
{
    private const string Name = "RetainerInventoryPrice";
    private const string CommandName = "/retainerprice";
    private static readonly TimeSpan UpkeepInterval = TimeSpan.FromMinutes(1);

    private readonly Configuration config;
    private readonly PriceFetcher prices;
    private readonly NetWorthRecorder netWorth;
    private readonly WindowSystem windowSystem = new(Name);
    private readonly MainWindow mainWindow;
    private readonly ChangelogWindow changelogWindow;
    private InventoryWatcher? watcher;
    private RetainerListOverlay? overlay;
    private DevBridge? devBridge;
    private Timer? upkeep;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();
        this.config = Configuration.Load(pluginInterface);
        Diagnostics.Start(this.config.DebugTrace);

        var valuation = new Valuation(this.config);
        this.prices = new PriceFetcher(this.config);
        this.netWorth = new NetWorthRecorder(this.config, valuation);

        var current = typeof(Plugin).Assembly.GetName().Version ?? new Version();
        var all = LoadChangelog();
        var releases = pluginInterface.IsDev ? all : Changelog.Shipped(all, current);
        var seenUpTo = releases.Select(r => r.Version).Append(current).Max()!;
        this.changelogWindow = new ChangelogWindow(releases, this.config, () => this.MarkSeen(seenUpTo));
        var view = new PriceView(this.config, valuation);
        // The first build costs 30 ms of JIT, which here is off the game thread.
        view.RefreshIfChanged();
        this.mainWindow = new MainWindow(this.config, view, this.prices);
        this.windowSystem.AddWindow(this.mainWindow);
        this.windowSystem.AddWindow(this.changelogWindow);

        var unseen = Changelog.Unseen(releases, this.config.LastSeenVersion, freshInstall: pluginInterface.Reason == PluginLoadReason.Installer);
        Diagnostics.Event($"changelog: last seen {this.config.LastSeenVersion ?? "none"}, running {current}, {releases.Count} releases, {unseen.Count} unseen");
        if (unseen.Count > 0)
            this.changelogWindow.Show(unseen);
        else
            this.MarkSeen(seenUpTo);

        // Dalamud never calls Dispose on a plugin whose ctor threw, so tear down ourselves.
        try
        {
            pluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
            pluginInterface.UiBuilder.OpenMainUi += this.OpenMain;
            pluginInterface.UiBuilder.OpenConfigUi += this.mainWindow.ShowSettings;
            Services.CommandManager.AddHandler(CommandName, new CommandInfo((_, _) => this.mainWindow.Toggle())
            {
                HelpMessage = "Show or hide the Retainer Inventory Price window.",
            });
            this.watcher = new InventoryWatcher(this.config, this.prices);
            this.overlay = new RetainerListOverlay(this.config, valuation);
            this.devBridge = this.CreateDevBridge(valuation, view, releases);
            this.upkeep = new Timer(_ => Services.Framework.RunOnFrameworkThread(this.Upkeep), null, TimeSpan.Zero, UpkeepInterval);
        }
        catch
        {
            this.Teardown();
            throw;
        }
    }

    public void Dispose() => this.Teardown();

    private static IReadOnlyList<Release> LoadChangelog()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null)
            return [];
        using var reader = new StreamReader(stream);
        return Changelog.Parse(reader.ReadToEnd());
    }

    private void Teardown()
    {
        this.upkeep?.Dispose();
        this.devBridge?.Dispose();
        this.overlay?.Dispose();
        this.watcher?.Dispose();
        Services.CommandManager.RemoveHandler(CommandName);
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.mainWindow.ShowSettings;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenMain;
        Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        this.windowSystem.RemoveAllWindows();
        this.prices.Dispose();
        this.config.Dispose();
    }

    private DevBridge CreateDevBridge(Valuation valuation, PriceView view, IReadOnlyList<Release> releases) => new(
        Name,
        () => new
        {
            windowOpen = this.mainWindow.IsOpen,
            changelogOpen = this.changelogWindow.IsOpen,
            lastSeen = this.config.LastSeenVersion,
            trace = Diagnostics.Enabled,
            watchingBell = this.watcher!.WatchingBell,
            overlayShown = this.overlay!.Shown,
            overlayRows = this.overlay.Rows,
            overlayLabels = this.overlay.Labels,
            fetching = this.prices.IsFetching,
            nextFetchAllowed = this.prices.NextFetchAllowed,
            pricesCached = this.config.Prices.Count,
            itemsOwned = this.config.OwnedItemIds().Count,
            bags = this.config.PlayerBags.Count,
            crystals = this.config.PlayerCrystals.Count,
            retainers = this.config.RetainerInventories.Select(r => new { id = r.Key, name = this.config.RetainerNames.GetValueOrDefault(r.Key), items = r.Value.Count, worth = valuation.Of(r.Value) }),
            total = valuation.Total(),
            snapshots = this.config.NetWorthHistory.Count,
        },
        new Dictionary<string, Action>
        {
            ["open"] = this.OpenMain,
            ["close"] = () => this.mainWindow.IsOpen = false,
            ["next-place"] = () => view.Select(view.Places[(Array.FindIndex(view.Places, place => place.Key == view.SelectedKey) + 1) % view.Places.Length]),
            ["settings"] = this.mainWindow.ShowSettings,
            ["changelog"] = () => this.changelogWindow.Show(releases),
            ["close-changelog"] = () => this.changelogWindow.IsOpen = false,
            ["discord-reset"] = () => this.config.DiscordNoticeDismissed = false,
            ["trace-on"] = () => Diagnostics.Enabled = true,
            ["trace-off"] = () => Diagnostics.Enabled = false,
            ["scan"] = this.watcher!.ScanPlayer,
            ["refresh-prices"] = this.prices.RefreshAll,
        });

    private void Upkeep()
    {
        if (!Services.PlayerState.IsLoaded)
            return;

        try
        {
            this.watcher?.ScanPlayer();
            this.netWorth.RecordIfDue();
            this.prices.FetchMissing();
        }
        catch (Exception e)
        {
            Diagnostics.Error(e, "upkeep");
        }
    }

    private void MarkSeen(Version seen)
    {
        var version = seen.ToString();
        if (this.config.LastSeenVersion == version)
            return;
        this.config.LastSeenVersion = version;
        this.config.Save();
        Diagnostics.Event($"changelog seen up to {version}");
    }

    private void OpenMain() => this.mainWindow.IsOpen = true;
}
