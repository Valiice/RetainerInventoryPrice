using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using RetainerInventoryPrice.Core;

namespace RetainerInventoryPrice;

internal sealed class InventoryWatcher : IDisposable
{
    private static readonly TimeSpan BellScanInterval = TimeSpan.FromMilliseconds(500);

    private readonly Configuration config;
    private readonly PriceFetcher prices;
    private readonly RetainerSettler<SavedItem> settler = new();
    private readonly List<SavedItem> readBuffer = [];
    private TimeSpan sinceScan;
    private string lastTrace = string.Empty;

    public InventoryWatcher(Configuration config, PriceFetcher prices)
    {
        this.config = config;
        this.prices = prices;
        // The merged event reports a move to a retainer only under the retainer, so the raw one is needed.
        Services.InventoryEvents.InventoryChangedRaw += this.OnInventoryChanged;
        Services.Condition.ConditionChange += this.OnConditionChange;
        Services.Framework.RunOnFrameworkThread(() => this.WatchBell(GameItems.AtSummoningBell));
    }

    public bool WatchingBell { get; private set; }

    public void Dispose()
    {
        this.WatchBell(false);
        Services.Condition.ConditionChange -= this.OnConditionChange;
        Services.InventoryEvents.InventoryChangedRaw -= this.OnInventoryChanged;
    }

    public void ScanPlayer()
    {
        // Before login the game reports the bags as loaded but empty.
        if (!Services.PlayerState.IsLoaded)
            return;

        var bags = this.ReadIfChanged(GameItems.Bags, this.config.PlayerBags);
        var crystals = this.ReadIfChanged(GameItems.Crystals, this.config.PlayerCrystals);
        if (bags is null && crystals is null)
            return;

        lock (this.config.DataLock)
        {
            this.config.PlayerBags = bags ?? this.config.PlayerBags;
            this.config.PlayerCrystals = crystals ?? this.config.PlayerCrystals;
        }

        this.OnItemsChanged($"player bags={this.config.PlayerBags.Count} crystals={this.config.PlayerCrystals.Count}");
    }

    private static bool IsCarried(InventoryType type) =>
        GameItems.Bags.Contains(type) || GameItems.Crystals.Contains(type);

    private List<SavedItem>? ReadIfChanged(InventoryType[] types, List<SavedItem> known) =>
        GameItems.TryRead(types, this.readBuffer) && !this.readBuffer.SequenceEqual(known) ? [.. this.readBuffer] : null;

    private void OnInventoryChanged(IReadOnlyCollection<InventoryEventArgs> events)
    {
        foreach (var change in events)
        {
            if (IsCarried((InventoryType)change.Item.ContainerType))
            {
                this.ScanPlayer();
                return;
            }
        }
    }

    private void OnConditionChange(ConditionFlag flag, bool value)
    {
        if (flag == ConditionFlag.OccupiedSummoningBell)
            this.WatchBell(value);
    }

    private void WatchBell(bool atBell)
    {
        if (atBell == this.WatchingBell)
            return;

        this.WatchingBell = atBell;
        Diagnostics.Event($"at bell={atBell}");
        if (atBell)
        {
            Services.Framework.Update += this.OnUpdate;
            return;
        }

        Services.Framework.Update -= this.OnUpdate;
        this.settler.Reset();
    }

    private void OnUpdate(IFramework framework)
    {
        this.sinceScan += framework.UpdateDelta;
        if (this.sinceScan < BellScanInterval)
            return;

        this.sinceScan = TimeSpan.Zero;
        this.ScanRetainer();
    }

    private void ScanRetainer()
    {
        if (GameItems.Active() is not { } retainer || !GameItems.TryRead(GameItems.RetainerPages, this.readBuffer))
        {
            this.settler.Reset();
            return;
        }

        var settled = this.settler.IsSettled(retainer.Id, retainer.ItemCount, this.readBuffer);
        if (Diagnostics.Enabled)
            Diagnostics.Changed(ref this.lastTrace, $"retainer \"{retainer.Name}\" itemCount={retainer.ItemCount} read={this.readBuffer.Count} settled={settled}");
        if (!settled)
            return;

        var known = this.config.RetainerInventories.TryGetValue(retainer.Id, out var saved) && this.readBuffer.SequenceEqual(saved);
        if (known && this.config.RetainerNames.GetValueOrDefault(retainer.Id) == retainer.Name)
            return;

        lock (this.config.DataLock)
        {
            this.config.RetainerInventories[retainer.Id] = [.. this.readBuffer];
            this.config.RetainerNames[retainer.Id] = retainer.Name;
        }

        this.OnItemsChanged($"retainer \"{retainer.Name}\" items={this.readBuffer.Count}");
    }

    private void OnItemsChanged(string what)
    {
        Diagnostics.Event($"changed: {what}");
        this.config.Save();
        this.prices.FetchMissing();
    }
}
