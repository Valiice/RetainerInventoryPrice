namespace RetainerInventoryPrice.Core;

// The game keeps showing the previous retainer's items for about a second after a switch.
public sealed class RetainerSettler<T>
{
    public const int ReadsUntilIdenticalIsTrusted = 6;

    private readonly List<T> lastItems = [];
    private ulong lastRetainer;
    private ulong settled;
    private int identicalReads;

    public bool IsSettled(ulong retainerId, int expectedItems, IReadOnlyCollection<T> items)
    {
        if (this.settled != retainerId)
            this.settled = items.Count == expectedItems && !this.LooksLikePrevious(retainerId, items) ? retainerId : 0;
        if (this.settled != retainerId)
            return false;

        this.lastRetainer = retainerId;
        this.lastItems.Clear();
        this.lastItems.AddRange(items);
        return true;
    }

    public void Reset()
    {
        this.settled = 0;
        this.identicalReads = 0;
    }

    private bool LooksLikePrevious(ulong retainerId, IReadOnlyCollection<T> items)
    {
        if (items.Count > 0 && retainerId != this.lastRetainer && items.SequenceEqual(this.lastItems))
            return ++this.identicalReads < ReadsUntilIdenticalIsTrusted;

        this.identicalReads = 0;
        return false;
    }
}
