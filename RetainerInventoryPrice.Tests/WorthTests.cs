using RetainerInventoryPrice.Core;
using Xunit;

namespace RetainerInventoryPrice.Tests;

public class WorthTests
{
    [Fact]
    public void StacksAddUpPerMarket() =>
        Assert.Equal(new Worth(230, 115), (new Worth(10, 5) * 3) + (new Worth(100, 50) * 2));
}
