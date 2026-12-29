using System.Net;
using RetainerInventoryPrice.Core;

namespace RetainerInventoryPrice;

internal sealed class PriceFetcher(Configuration config) : IDisposable
{
    private const int ItemsPerRequest = 100;
    private static readonly TimeSpan PriceLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DelayBetweenRequests = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan InitialBackoff = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(1);

    private readonly HttpClient http = new(new SocketsHttpHandler { UseProxy = false, AutomaticDecompression = DecompressionMethods.All }) { Timeout = RequestTimeout };
    private readonly CancellationTokenSource unload = new();
    private TimeSpan backoff = InitialBackoff;
    private DateTime refreshRequested = DateTime.MinValue;

    public bool IsFetching { get; private set; }

    public DateTime NextFetchAllowed { get; private set; } = DateTime.MinValue;

    public void Dispose()
    {
        this.unload.Cancel();
        this.http.Dispose();
        this.unload.Dispose();
    }

    public void RefreshAll()
    {
        this.refreshRequested = DateTime.UtcNow;
        this.NextFetchAllowed = DateTime.MinValue;
        this.FetchMissing();
    }

    public void FetchMissing()
    {
        if (this.IsFetching || DateTime.UtcNow < this.NextFetchAllowed)
            return;

        // Retainers can only sell on the home world, so its prices apply even while visiting another.
        if (Services.PlayerState.HomeWorld.ValueNullable is not { } world || world.DataCenter.ValueNullable is not { } dataCenter)
            return;

        uint[] missing;
        lock (config.DataLock)
            missing = [.. config.OwnedItemIds().Where(id => this.NeedsPrice(id, world.RowId))];

        if (missing.Length > 0)
            _ = this.FetchAsync(missing, world.RowId, world.Name.ToString(), dataCenter.Name.ToString());
    }

    private bool NeedsPrice(uint id, uint homeWorld) =>
        !config.Prices.TryGetValue(id, out var price)
        || price.HomeWorld != homeWorld
        || price.Fetched < this.refreshRequested
        || DateTime.UtcNow - price.Fetched > PriceLifetime;

    private async Task FetchAsync(uint[] itemIds, uint homeWorld, string world, string dataCenter)
    {
        this.IsFetching = true;
        var cancel = this.unload.Token;
        try
        {
            Diagnostics.Event($"fetching {itemIds.Length} prices for {world} and {dataCenter}");
            foreach (var chunk in itemIds.Chunk(ItemsPerRequest))
            {
                var prices = await Task.WhenAll(this.FetchChunk(world, chunk, cancel), this.FetchChunk(dataCenter, chunk, cancel)).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                this.Store(chunk, homeWorld, prices[0], prices[1]);
                await Task.Delay(DelayBetweenRequests, cancel).ConfigureAwait(false);
            }

            this.backoff = InitialBackoff;
            Diagnostics.Event("fetch complete");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            this.NextFetchAllowed = DateTime.UtcNow + this.backoff;
            Services.Log.Warning($"Universalis fetch failed, retrying in {this.backoff.TotalMinutes:0} min: {e.Message}");
            Diagnostics.Event($"fetch failed, retry after {this.NextFetchAllowed:HH:mm:ss} UTC: {e}");
            this.backoff = this.backoff * 2 < MaxBackoff ? this.backoff * 2 : MaxBackoff;
        }
        finally
        {
            this.IsFetching = false;
        }
    }

    private static SavedPrice ToPrice(DateTime fetched, uint homeWorld, ItemMarkets world, ItemMarkets dataCenter) => new()
    {
        Fetched = fetched,
        HomeWorld = homeWorld,
        World = world.Normal.FairPrice(dataCenter.Normal.TypicalSale),
        WorldHq = world.HighQuality.FairPrice(dataCenter.HighQuality.TypicalSale),
        Dc = dataCenter.Normal.FairPrice(world.Normal.TypicalSale),
        DcHq = dataCenter.HighQuality.FairPrice(world.HighQuality.TypicalSale),
    };

    private void Store(uint[] itemIds, uint homeWorld, Dictionary<uint, ItemMarkets> world, Dictionary<uint, ItemMarkets> dataCenter)
    {
        var now = DateTime.UtcNow;
        lock (config.DataLock)
        {
            foreach (var id in itemIds)
                config.Prices[id] = ToPrice(now, homeWorld, world[id], dataCenter[id]);
        }

        config.Save();
    }

    private async Task<Dictionary<uint, ItemMarkets>> FetchChunk(string worldOrDataCenter, uint[] itemIds, CancellationToken cancel)
    {
        var url = UniversalisPrices.BuildUrl(worldOrDataCenter, itemIds);
        string response;
        try
        {
            response = await this.http.GetStringAsync(url, cancel).ConfigureAwait(false);
        }
        catch (TaskCanceledException) when (!cancel.IsCancellationRequested)
        {
            Diagnostics.Event($"timeout, trying once more: {url}");
            response = await this.http.GetStringAsync(url, cancel).ConfigureAwait(false);
        }

        return UniversalisPrices.Parse(response, itemIds);
    }
}
