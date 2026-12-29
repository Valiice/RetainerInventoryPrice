namespace RetainerInventoryPrice.Core;

public readonly record struct Market(long CheapestListing, long TypicalSale)
{
    private const int MaxMarkup = 3;

    public long FairPrice(long typicalSaleElsewhere)
    {
        var typical = this.TypicalSale > 0 ? this.TypicalSale : typicalSaleElsewhere;
        return this.CheapestListing == 0 || this.CheapestListing > typical * MaxMarkup ? typical : this.CheapestListing;
    }
}

public readonly record struct ItemMarkets(Market Normal, Market HighQuality);
