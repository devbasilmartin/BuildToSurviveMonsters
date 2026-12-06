namespace BuildToSurviveMonsters.Tests;

public class ChestStorageTests
{
    const byte Wood = 3, Food = 11;

    [Fact]
    public void Each_chest_position_has_its_own_contents()
    {
        var chests = new ChestStorage();
        chests.At(new Vector3Int(1, 2, 3)).Add(Wood, 4);

        Assert.Equal(4, chests.At(new Vector3Int(1, 2, 3)).Count(Wood));
        Assert.Equal(0, chests.At(new Vector3Int(9, 9, 9)).Count(Wood));
    }

    [Fact]
    public void MoveStack_moves_the_whole_stack_and_adds_to_what_is_there()
    {
        var pack  = new Inventory();
        var chest = new Inventory();
        pack.Add(Food, 5);
        chest.Add(Food, 2);

        ChestStorage.MoveStack(pack, chest, Food);

        Assert.Equal(0, pack.Count(Food));
        Assert.Equal(7, chest.Count(Food));
    }

    [Fact]
    public void Clear_empties_every_chest()
    {
        var chests = new ChestStorage();
        chests.At(new Vector3Int(1, 2, 3)).Add(Wood, 4);

        chests.Clear();

        Assert.Empty(chests.At(new Vector3Int(1, 2, 3)).Items);
    }
}
