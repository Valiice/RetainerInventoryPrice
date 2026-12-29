using Dalamud.Configuration;
using Dalamud.Plugin;

namespace RetainerInventoryPrice;

// The saved file stores the full type names, so moving or renaming a type in this file loses players' data.
public sealed class Configuration : IPluginConfiguration, IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(30);

    private readonly Lock saveGate = new();
    private Timer? saveTimer;
    private int dirty;
    private int revision;

    public int Version { get; set; } = 1;

    public Dictionary<ulong, List<SavedItem>> RetainerInventories { get; set; } = [];

    public Dictionary<ulong, string> RetainerNames { get; set; } = [];

    public List<SavedItem> PlayerBags { get; set; } = [];

    public List<SavedItem> PlayerCrystals { get; set; } = [];

    public Dictionary<uint, SavedPrice> Prices { get; set; } = [];

    public List<NetWorthSnapshot> NetWorthHistory { get; set; } = [];

    public bool DebugTrace { get; set; }

    public string? LastSeenVersion { get; set; }

    public bool DiscordNoticeDismissed { get; set; }

    public bool ShowHeaderLinks { get; set; } = true;

    internal Lock DataLock { get; } = new();

    internal int Revision => Volatile.Read(ref this.revision);

    public static Configuration Load(IDalamudPluginInterface pluginInterface) =>
        pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

    public void Save()
    {
        Interlocked.Increment(ref this.revision);
        if (Interlocked.Exchange(ref this.dirty, 1) == 1)
            return;

        lock (this.saveGate)
        {
            this.saveTimer ??= new Timer(_ => this.Flush());
            this.saveTimer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (this.saveGate)
        {
            this.saveTimer?.Dispose();
            this.saveTimer = null;
        }

        this.Flush();
    }

    internal void Forget(ulong retainerId)
    {
        lock (this.DataLock)
        {
            this.RetainerInventories.Remove(retainerId);
            this.RetainerNames.Remove(retainerId);
        }

        this.Save();
    }

    internal HashSet<uint> OwnedItemIds() =>
        this.RetainerInventories.Values.Append(this.PlayerBags).Append(this.PlayerCrystals)
            .SelectMany(items => items)
            .Select(item => item.ItemId)
            .ToHashSet();

    private Configuration Snapshot()
    {
        lock (this.DataLock)
        {
            var copy = (Configuration)this.MemberwiseClone();
            copy.RetainerInventories = new(this.RetainerInventories);
            copy.RetainerNames = new(this.RetainerNames);
            copy.Prices = new(this.Prices);
            copy.NetWorthHistory = [.. this.NetWorthHistory];
            return copy;
        }
    }

    private void Flush()
    {
        if (Interlocked.Exchange(ref this.dirty, 0) == 0)
            return;

        try
        {
            Services.PluginInterface.SavePluginConfig(this.Snapshot());
        }
        catch (Exception e)
        {
            Diagnostics.Error(e, "saving the configuration, retrying");
            this.Save();
        }
    }
}

public record struct SavedItem
{
    public uint ItemId { get; set; }

    public int Quantity { get; set; }

    public bool IsHq { get; set; }
}

public record struct SavedPrice
{
    public DateTime Fetched { get; set; }

    public uint HomeWorld { get; set; }

    public long World { get; set; }

    public long WorldHq { get; set; }

    public long Dc { get; set; }

    public long DcHq { get; set; }
}

public sealed class NetWorthSnapshot
{
    public DateTime Timestamp { get; set; }

    public long WorldTotal { get; set; }

    public long DcTotal { get; set; }
}
