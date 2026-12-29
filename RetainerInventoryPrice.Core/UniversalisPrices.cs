using System.Text.Json;

namespace RetainerInventoryPrice.Core;

public static class UniversalisPrices
{
    // Universalis answers 404 to a request for one unmarketable item, but not to one for several.
    private const uint PaddingItemId = 0;
    private const int SalesPerItem = 20;
    private const string Fields = "items.minPrice,items.minPriceNQ,items.minPriceHQ,items.recentHistory.pricePerUnit,items.recentHistory.hq";

    public static Uri BuildUrl(string worldOrDataCenter, IEnumerable<uint> itemIds) =>
        new($"https://universalis.app/api/v2/{worldOrDataCenter}/{string.Join(",", itemIds.Append(PaddingItemId))}?entries={SalesPerItem}&fields={Fields}");

    public static Dictionary<uint, ItemMarkets> Parse(string response, IEnumerable<uint> itemIds)
    {
        using var document = JsonDocument.Parse(response);
        if (!document.RootElement.TryGetProperty("items", out var items))
            throw new FormatException("Universalis response has no items");

        return itemIds.ToDictionary(id => id, id => items.TryGetProperty($"{id}", out var item) ? ParseItem(item) : default);
    }

    private static ItemMarkets ParseItem(JsonElement item)
    {
        var cheapest = ReadPrice(item, "minPrice");
        var sales = ReadSales(item);
        return new ItemMarkets(
            new Market(ListedOr(ReadPrice(item, "minPriceNQ"), cheapest), TypicalSale(sales, hq: false)),
            new Market(ListedOr(ReadPrice(item, "minPriceHQ"), cheapest), TypicalSale(sales, hq: true)));
    }

    private static long ListedOr(long price, long fallback) => price > 0 ? price : fallback;

    private static long ReadPrice(JsonElement item, string field) =>
        item.TryGetProperty(field, out var price) && price.ValueKind == JsonValueKind.Number ? price.GetInt64() : 0;

    private static Sale[] ReadSales(JsonElement item) =>
        item.TryGetProperty("recentHistory", out var history) && history.ValueKind == JsonValueKind.Array
            ? [.. history.EnumerateArray().Select(sale => new Sale(sale.GetProperty("hq").GetBoolean(), ReadPrice(sale, "pricePerUnit")))]
            : [];

    private static long TypicalSale(Sale[] sales, bool hq)
    {
        var sameQuality = sales.Where(sale => sale.Hq == hq).ToArray();
        return Median(sameQuality.Length > 0 ? sameQuality : sales);
    }

    private static long Median(Sale[] sales) =>
        sales.Length == 0 ? 0 : sales.Select(sale => sale.Price).Order().ElementAt((sales.Length - 1) / 2);

    private readonly record struct Sale(bool Hq, long Price);
}
