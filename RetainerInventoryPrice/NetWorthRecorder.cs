namespace RetainerInventoryPrice;

internal sealed class NetWorthRecorder(Configuration config, Valuation valuation)
{
    private const int MaxSnapshots = 30 * 24;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private DateTime last = config.NetWorthHistory.LastOrDefault()?.Timestamp ?? DateTime.MinValue;

    public void RecordIfDue()
    {
        var now = DateTime.UtcNow;
        if (now - this.last < Interval || !this.AllPriced())
            return;

        this.last = now;
        var total = valuation.Total();
        lock (config.DataLock)
        {
            config.NetWorthHistory.Add(new NetWorthSnapshot { Timestamp = now, WorldTotal = total.World, DcTotal = total.DataCenter });
            if (config.NetWorthHistory.Count > MaxSnapshots)
                config.NetWorthHistory.RemoveRange(0, config.NetWorthHistory.Count - MaxSnapshots);
            this.ForgetUnownedPrices();
        }

        config.Save();
        Diagnostics.Event($"net worth {total}, {config.Prices.Count} prices kept");
    }

    private bool AllPriced()
    {
        var homeWorld = Services.PlayerState.HomeWorld.RowId;
        var owned = config.OwnedItemIds();
        lock (config.DataLock)
            return owned.Count > 0 && owned.All(id => config.Prices.TryGetValue(id, out var price) && price.HomeWorld == homeWorld);
    }

    private void ForgetUnownedPrices()
    {
        var owned = config.OwnedItemIds();
        foreach (var id in config.Prices.Keys.Where(id => !owned.Contains(id)).ToArray())
            config.Prices.Remove(id);
    }
}
