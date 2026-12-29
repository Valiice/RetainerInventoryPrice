namespace RetainerInventoryPrice.Core;

public readonly record struct Worth(long World, long DataCenter)
{
    public static Worth operator +(Worth left, Worth right) => new(left.World + right.World, left.DataCenter + right.DataCenter);

    public static Worth operator *(Worth price, int quantity) => new(price.World * quantity, price.DataCenter * quantity);
}
