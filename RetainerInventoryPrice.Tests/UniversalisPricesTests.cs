using RetainerInventoryPrice.Core;
using Xunit;

namespace RetainerInventoryPrice.Tests;

public class UniversalisPricesTests
{
    [Fact]
    public void SingleItemIsNeverRequestedAlone() =>
        Assert.Contains("/Twintania/20,0?", UniversalisPrices.BuildUrl("Twintania", [20]).ToString(), StringComparison.Ordinal);

    [Fact]
    public void EachQualityHasItsOwnListingAndMedianSale()
    {
        var markets = Parse("""
            {"minPrice":73,"minPriceNQ":73,"minPriceHQ":150,"recentHistory":[
                {"hq":false,"pricePerUnit":70},{"hq":false,"pricePerUnit":50000000},{"hq":false,"pricePerUnit":60},{"hq":true,"pricePerUnit":140}]}
            """);

        Assert.Equal(new ItemMarkets(new Market(73, 70), new Market(150, 140)), markets);
    }

    [Theory]
    [InlineData("""{"minPrice":42,"minPriceNQ":42,"minPriceHQ":0,"recentHistory":[{"hq":false,"pricePerUnit":40}]}""")]
    [InlineData("""{"minPrice":42,"minPriceNQ":0,"minPriceHQ":42,"recentHistory":[{"hq":true,"pricePerUnit":40}]}""")]
    public void QualityWithoutDataUsesTheOther(string item) =>
        Assert.Equal(new ItemMarkets(new Market(42, 40), new Market(42, 40)), Parse(item));

    [Fact]
    public void ItemWithoutDataIsEmpty() => Assert.Equal(default, Parse("""{"minPrice":null}"""));

    [Fact]
    public void UnmarketableItemIsEmpty() =>
        Assert.Equal(new() { [20] = default }, UniversalisPrices.Parse("""{"items":{}}""", [20]));

    [Fact]
    public void ResponseWithoutItemsIsAFailure() =>
        Assert.Throws<FormatException>(() => UniversalisPrices.Parse("""{"status":404}""", [20]));

    private static ItemMarkets Parse(string item) =>
        UniversalisPrices.Parse($"{{\"items\":{{\"2\":{item}}}}}", [2])[2];
}
