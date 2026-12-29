using RetainerInventoryPrice.Core;
using Xunit;

namespace RetainerInventoryPrice.Tests;

public class MarketTests
{
    [Theory]
    [InlineData(100, 120, 0, 100)]
    [InlineData(300, 100, 0, 300)]
    [InlineData(301, 100, 0, 100)]
    [InlineData(50_000_000, 100, 0, 100)]
    [InlineData(50_000_000, 0, 80, 80)]
    [InlineData(50_000_000, 0, 0, 0)]
    [InlineData(0, 100, 0, 100)]
    [InlineData(0, 0, 80, 80)]
    [InlineData(0, 0, 0, 0)]
    public void MissingOrFarTooHighListingCountsAsTheTypicalSale(long listing, long sale, long saleElsewhere, long expected) =>
        Assert.Equal(expected, new Market(listing, sale).FairPrice(saleElsewhere));
}
