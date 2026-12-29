using Dalamud.Game.Text;
using RetainerInventoryPrice.Core;
using Item = Lumina.Excel.Sheets.Item;

namespace RetainerInventoryPrice.Windows;

internal sealed record Amounts(string World, string DataCenter);

internal sealed record PlaceRow(string Key, string Name, string Count, Amounts Worth, List<SavedItem> Items, ulong? RetainerId = null);

internal sealed record ItemRow(uint Icon, bool Hq, string Name, string Detail, Amounts Total);

internal sealed record HistoryRow(string Time, Amounts Total);

internal sealed class PriceView(Configuration config, Valuation valuation)
{
    private const string EverythingKey = "everything";
    private int shownRevision = -1;

    public string SelectedKey { get; private set; } = EverythingKey;

    public bool ShowsHistory => this.SelectedKey == EverythingKey;

    public PlaceRow[] Places { get; private set; } = [];

    public ItemRow[] Items { get; private set; } = [];

    public HistoryRow[] History { get; private set; } = [];

    public void Select(PlaceRow place)
    {
        this.SelectedKey = place.Key;
        this.BuildDetails();
    }

    public void RefreshIfChanged()
    {
        var revision = config.Revision;
        if (this.shownRevision == revision)
            return;

        this.shownRevision = revision;
        this.BuildPlaces();
        if (!this.Places.Any(place => place.Key == this.SelectedKey))
            this.SelectedKey = EverythingKey;
        this.BuildDetails();
    }

    private static Amounts Format(Worth worth) => new($"{worth.World:N0}", $"{worth.DataCenter:N0}");

    private void BuildPlaces() => this.Places =
    [
        new PlaceRow(EverythingKey, "Everything", string.Empty, Format(valuation.Total()), []),
        this.ToPlace("bags", "Inventory", config.PlayerBags),
        this.ToPlace("crystals", "Crystals", config.PlayerCrystals),
        .. config.RetainerInventories
            .Select(retainer => this.ToPlace($"{retainer.Key}", config.RetainerNames.GetValueOrDefault(retainer.Key, $"{retainer.Key:X}"), retainer.Value) with { RetainerId = retainer.Key })
            .OrderBy(place => place.Name, StringComparer.OrdinalIgnoreCase),
    ];

    private void BuildDetails()
    {
        this.History = this.ShowsHistory ? this.ToHistory() : [];
        this.Items = this.ToItems(this.Places.FirstOrDefault(place => place.Key == this.SelectedKey)?.Items ?? []);
    }

    private PlaceRow ToPlace(string key, string name, List<SavedItem> items) =>
        new(key, name, items.Count == 1 ? "1 item" : $"{items.Count} items", Format(valuation.Of(items)), items);

    private HistoryRow[] ToHistory() =>
        [.. Enumerable.Reverse(config.NetWorthHistory)
            .Select(snapshot => new HistoryRow($"{snapshot.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm}", Format(new Worth(snapshot.WorldTotal, snapshot.DcTotal))))];

    private ItemRow[] ToItems(List<SavedItem> items) =>
        [.. items
            .Select(item => (Item: item, Price: valuation.PriceOf(item)))
            .OrderByDescending(x => x.Price.World * x.Item.Quantity)
            .Select(x => ToItem(x.Item, x.Price))];

    private static ItemRow ToItem(SavedItem item, Worth price)
    {
        var row = Services.DataManager.GetExcelSheet<Item>().GetRowOrDefault(item.ItemId);
        var name = row?.Name.ToString() ?? $"Item {item.ItemId}";
        return new ItemRow(
            row?.Icon ?? 0,
            item.IsHq,
            item.IsHq ? $"{name} {SeIconChar.HighQuality.ToIconString()}" : name,
            $"{item.Quantity:N0} x {price.World:N0}",
            Format(price * item.Quantity));
    }
}
