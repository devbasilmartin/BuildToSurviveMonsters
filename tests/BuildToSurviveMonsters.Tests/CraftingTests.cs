using System.Linq;
using System.Numerics;

namespace BuildToSurviveMonsters.Tests;

public class CraftingTests
{
    const byte Stone = 2, Wood = 3, Iron = 8, Food = 11;

    static Player NewPlayer()
    {
        var p = new Player(new VoxelWorld(1, 1, 1), Vector3.Zero);
        p.Inventory.TakeAll(Stone);   // start from an empty pack
        p.Inventory.TakeAll(Wood);
        return p;
    }

    static Crafting.Recipe Recipe(string name) => Crafting.Recipes.Single(r => r.Name == name);

    [Fact]
    public void Crafting_pays_the_cost_and_gives_the_output()
    {
        var p = NewPlayer();
        p.Inventory.Add(Wood, 1);
        p.Inventory.Add(Iron, 2);
        int ammo = p.Ammo;

        Assert.True(Crafting.TryCraft(Recipe("Ammo ×10"), p));

        Assert.Equal(ammo + 10, p.Ammo);
        Assert.Equal(0, p.Inventory.Count(Wood));
        Assert.Equal(0, p.Inventory.Count(Iron));
    }

    [Fact]
    public void Cannot_craft_without_the_ingredients_and_nothing_is_taken()
    {
        var p = NewPlayer();
        p.Inventory.Add(Wood, 1);
        p.Inventory.Add(Iron, 1);   // needs 2

        Assert.False(Crafting.TryCraft(Recipe("Ammo ×10"), p));
        Assert.Equal(1, p.Inventory.Count(Wood));
        Assert.Equal(1, p.Inventory.Count(Iron));
    }

    [Fact]
    public void Level_gated_recipe_is_refused_below_the_level()
    {
        var p = NewPlayer();
        p.Inventory.Add(Iron, 6);
        var armor = Recipe("Iron Armor");   // level 3

        Assert.False(Crafting.TryCraft(armor, p));
        Assert.Equal(6, p.Inventory.Count(Iron));

        p.Level = 3;
        Assert.True(Crafting.TryCraft(armor, p));
        Assert.Equal(3, p.ArmorTier);
    }

    [Fact]
    public void Crafting_weaker_armour_never_lowers_the_tier()
    {
        var p = NewPlayer();
        p.ArmorTier = 3;
        p.Inventory.Add(Wood, 5);

        Assert.True(Crafting.TryCraft(Recipe("Wood Armor"), p));
        Assert.Equal(3, p.ArmorTier);
    }

    [Fact]
    public void Weapon_goes_into_the_first_empty_hotbar_slot()
    {
        var p = NewPlayer();
        p.HotbarBlocks[6] = (0, 0);
        p.HotbarBlocks[8] = (0, 0);
        p.Inventory.Add(Wood, 3);

        Assert.True(Crafting.TryCraft(Recipe("Wood Club"), p));
        Assert.Equal((byte)253, p.HotbarBlocks[6].blockId);
        Assert.Equal((byte)0, p.HotbarBlocks[8].blockId);
    }

    [Fact]
    public void Bandage_heals_but_not_past_max_hp()
    {
        var p = NewPlayer();
        p.HP = p.MaxHP - 10;
        p.Inventory.Add(Food, 3);

        Assert.True(Crafting.TryCraft(Recipe("Bandage"), p));
        Assert.Equal(p.MaxHP, p.HP);
    }

    [Fact]
    public void Cost_text_shows_have_over_need()
    {
        var p = NewPlayer();
        p.Inventory.Add(Wood, 1);

        Assert.Equal("Costs: 1/1 Wood  +  0/2 Iron", Crafting.CostString(Recipe("Ammo ×10"), p.Inventory));
    }
}
