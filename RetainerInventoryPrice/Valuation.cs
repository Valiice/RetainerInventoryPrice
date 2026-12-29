using RetainerInventoryPrice.Core;

namespace RetainerInventoryPrice;

internal sealed class Valuation(Configuration config)
{
    public Worth PriceOf(SavedItem item)
    {
        SavedPrice price;
        lock (config.DataLock)
            price = config.Prices.GetValueOrDefault(item.ItemId);
        return item.IsHq ? new Worth(price.WorldHq, price.DcHq) : new Worth(price.World, price.Dc);
    }

    public Worth Of(List<SavedItem> items)
    {
        var sum = default(Worth);
        foreach (var item in items)
            sum += this.PriceOf(item) * item.Quantity;
        return sum;
    }

    public Worth Total()
    {
        var sum = this.Of(config.PlayerBags) + this.Of(config.PlayerCrystals);
        foreach (var items in config.RetainerInventories.Values)
            sum += this.Of(items);
        return sum;
    }
}
