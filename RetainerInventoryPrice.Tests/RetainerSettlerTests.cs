using RetainerInventoryPrice.Core;
using Xunit;

namespace RetainerInventoryPrice.Tests;

public class RetainerSettlerTests
{
    private readonly RetainerSettler<int> settler = new();

    [Fact]
    public void PreviousRetainersItemsAreNotTrustedAfterASwitch()
    {
        Assert.True(this.settler.IsSettled(1, 3, [1, 2, 3]));
        Assert.False(this.settler.IsSettled(2, 2, [1, 2, 3]));
        Assert.True(this.settler.IsSettled(2, 2, [4, 5]));
    }

    [Fact]
    public void PreviousRetainersItemsAreNotTrustedWhenBothHoldTheSameNumber()
    {
        this.settler.IsSettled(1, 2, [1, 2]);
        this.settler.Reset();

        Assert.False(this.settler.IsSettled(2, 2, [1, 2]));
        Assert.True(this.settler.IsSettled(2, 2, [3, 4]));
    }

    [Fact]
    public void RetainersThatReallyHoldTheSameItemsAreTrustedAfterAWhile()
    {
        this.settler.IsSettled(1, 1, [7]);

        for (var read = 1; read < RetainerSettler<int>.ReadsUntilIdenticalIsTrusted; read++)
            Assert.False(this.settler.IsSettled(2, 1, [7]));
        Assert.True(this.settler.IsSettled(2, 1, [7]));
    }

    [Fact]
    public void ReopeningTheSameRetainerIsTrustedAtOnce()
    {
        this.settler.IsSettled(1, 2, [1, 2]);
        this.settler.Reset();

        Assert.True(this.settler.IsSettled(1, 2, [1, 2]));
    }

    [Fact]
    public void SettledRetainerStaysTrustedWhileItemsMove()
    {
        this.settler.IsSettled(1, 2, [1, 2]);

        Assert.True(this.settler.IsSettled(1, 2, [1]));
    }

    [Fact]
    public void ResetRequiresAMatchAgain()
    {
        this.settler.IsSettled(1, 2, [1, 2]);
        this.settler.Reset();

        Assert.False(this.settler.IsSettled(1, 2, []));
    }
}
