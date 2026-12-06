namespace BuildToSurviveMonsters.Tests;

public class InventoryTests
{
    const byte Stone = 2, Wood = 3, Iron = 8, Food = 11;

    [Fact]
    public void Missing_item_counts_as_zero()
    {
        Assert.Equal(0, new Inventory().Count(Iron));
    }

    [Fact]
    public void Add_accumulates()
    {
        var inv = new Inventory();
        inv.Add(Wood, 3);
        inv.Add(Wood, 4);
        Assert.Equal(7, inv.Count(Wood));
    }

    [Fact]
    public void TryTake_removes_when_there_is_enough()
    {
        var inv = new Inventory();
        inv.Add(Stone, 5);

        Assert.True(inv.TryTake(Stone, 3));
        Assert.Equal(2, inv.Count(Stone));
    }

    [Fact]
    public void TryTake_takes_nothing_when_short()
    {
        var inv = new Inventory();
        inv.Add(Stone, 2);

        Assert.False(inv.TryTake(Stone, 3));
        Assert.Equal(2, inv.Count(Stone));
    }

    [Fact]
    public void TakeAll_empties_one_item_and_returns_how_many()
    {
        var inv = new Inventory();
        inv.Add(Food, 6);
        inv.Add(Wood, 1);

        Assert.Equal(6, inv.TakeAll(Food));
        Assert.Equal(0, inv.Count(Food));
        Assert.Equal(1, inv.Count(Wood));
    }

    [Fact]
    public void Items_skip_empty_stacks_and_keep_the_order_they_were_first_added()
    {
        var inv = new Inventory();
        inv.Add(Wood, 1);
        inv.Add(Stone, 2);
        inv.Add(Food, 3);
        inv.TakeAll(Stone);

        Assert.Equal(new[] { (Wood, 1), (Food, 3) }, inv.Items);
    }

    [Fact]
    public void SortedItems_are_ordered_by_block_id()
    {
        var inv = new Inventory();
        inv.Add(Food, 3);
        inv.Add(Stone, 2);

        Assert.Equal(new[] { (Stone, 2), (Food, 3) }, inv.SortedItems());
    }
}
