using System;
using System.Text;

// The crafting table's recipes and what crafting each one does to the player.
// Two recipes also change game state outside the player (turret upgrade, antidote);
// Game applies those after TryCraft succeeds.
public static class Crafting
{
    public record struct Ingredient(byte Id, int Amt);
    public record struct Recipe(string Name, int OutputId, int OutputCount, Ingredient[] Cost, int RequiredLevel = 0);

    // OutputId: a block id goes into the inventory, 247+ is a weapon or tool for the
    // hotbar, and negative ids are special effects handled in TryCraft.
    public const int TurretUpgrade = -12;
    public const int Antidote      = -15;

    public static readonly Recipe[] Recipes =
    {
        new("Ammo ×10",       -1, 10, new[]{ new Ingredient(3,1), new Ingredient(8,2) }),  // 1 wood + 2 iron
        new("Quiver ×20",     -1, 20, new[]{ new Ingredient(3,2), new Ingredient(8,1) }),  // 2 wood + 1 iron  (better rate)
        new("Bandage",        -5,  1, new[]{ new Ingredient(11,3) }),                       // 3 food → heal 25 HP
        new("Wood Club",      253,  1, new[]{ new Ingredient(3,3) }),                        // 3 wood
        new("Stone Sword",    254,  1, new[]{ new Ingredient(3,1), new Ingredient(2,3) }),  // 1 wood + 3 stone
        new("Wood Armor",      -2,  1, new[]{ new Ingredient(3,5) }),                         // 5 wood
        new("Stone Armor",     -3,  1, new[]{ new Ingredient(2,4), new Ingredient(3,2) },  RequiredLevel:1),
        new("Iron Sword",     252,  1, new[]{ new Ingredient(3,2), new Ingredient(8,5) },  RequiredLevel:2),
        new("Iron Armor",      -4,  1, new[]{ new Ingredient(8,6) },                        RequiredLevel:3),
        new("Stone Hatchet",  249,  1, new[]{ new Ingredient(2,2), new Ingredient(3,2) }),
        new("Iron Pickaxe",   250,  1, new[]{ new Ingredient(8,3), new Ingredient(3,2) },  RequiredLevel:2),
        new("Healing Amulet",  -8,  1, new[]{ new Ingredient(8,3), new Ingredient(2,2) },  RequiredLevel:3),
        new("Explosive",       -9,  1, new[]{ new Ingredient(8,2), new Ingredient(3,3) },  RequiredLevel:4),
        new("Steel Sword",    248,  1, new[]{ new Ingredient(8,2), new Ingredient(2,3) },  RequiredLevel:5),
        new("Large Medpack",  -10,  1, new[]{ new Ingredient(11,5) }),                       // 5 food → +75 HP
        new("Iron Ration",    -11,  1, new[]{ new Ingredient(3,3), new Ingredient(8,1) }),  // 3 wood + 1 iron → bulk restore
        new("Turret Upgrade", TurretUpgrade, 1, new[]{ new Ingredient(8,3), new Ingredient(2,3) },  RequiredLevel:3),
        new("Health Gem",     -13,  1, new[]{ new Ingredient(8,5), new Ingredient(2,2) },  RequiredLevel:4), // 5 iron + 2 stone -> +25 MaxHP
        new("Berserker Ring", -14,  1, new[]{ new Ingredient(8,3), new Ingredient(3,3) },  RequiredLevel:3),
        new("Antidote",       Antidote, 1, new[]{ new Ingredient(11,2), new Ingredient(8,1) }),           // 2 food + 1 iron → cure poison
        new("Bone Broth",     -16,  1, new[]{ new Ingredient(11,4) }),                                    // 4 food → bulk hunger+thirst+HP
        new("Shadow Blade",   247,  1, new[]{ new Ingredient(8,4), new Ingredient(2,2) }, RequiredLevel:6),  // 4 iron + 2 stone → ultimate melee
    };

    public static bool IsUnlocked(Recipe r, Player p) => p.Level >= r.RequiredLevel;

    public static bool CanAfford(Recipe r, Inventory inv)
    {
        foreach (var ing in r.Cost)
            if (!inv.Has(ing.Id, ing.Amt)) return false;
        return true;
    }

    public static string CostString(Recipe r, Inventory inv)
    {
        var sb = new StringBuilder("Costs: ");
        for (int i = 0; i < r.Cost.Length; i++)
        {
            var ing = r.Cost[i];
            sb.Append($"{inv.Count(ing.Id)}/{ing.Amt} {Blocks.Get(ing.Id).Name}");
            if (i < r.Cost.Length - 1) sb.Append("  +  ");
        }
        return sb.ToString();
    }

    // Pays the cost and applies the result to the player. Returns false, taking
    // nothing, if the recipe is locked or the player can't afford it.
    public static bool TryCraft(Recipe r, Player p)
    {
        if (!IsUnlocked(r, p) || !CanAfford(r, p.Inventory)) return false;
        foreach (var ing in r.Cost)
            p.Inventory.TryTake(ing.Id, ing.Amt);

        switch (r.OutputId)
        {
            case -1:  p.Ammo += r.OutputCount; break;
            case -2:  p.ArmorTier = Math.Max(p.ArmorTier, 1); break;
            case -3:  p.ArmorTier = Math.Max(p.ArmorTier, 2); break;
            case -4:  p.ArmorTier = Math.Max(p.ArmorTier, 3); break;
            case -5:  p.HP = Math.Min(p.MaxHP, p.HP + 25); break;
            case -8:  p.HealRate = Math.Min(1f, p.HealRate + 0.1f); break;   // caps at 1 HP/s
            case -9:  p.Explosives++; break;
            case -10: p.HP = Math.Min(p.MaxHP, p.HP + 75); break;
            case -11:
                p.Hunger = Math.Min(100f, p.Hunger + 80f);
                p.Thirst = Math.Min(100f, p.Thirst + 50f);
                break;
            case TurretUpgrade: break;   // Game shortens the turret fire interval
            case -13:
                p.MaxHP += 25;
                p.HP = Math.Min(p.HP + 25, p.MaxHP);
                break;
            case -14: p.MeleeDamageMultiplier = Math.Min(3f, p.MeleeDamageMultiplier + 0.5f); break;
            case Antidote: p.PoisonTimer = 0f; break;   // Game also resets its poison tick
            case -16:
                p.Hunger = Math.Min(100f, p.Hunger + 40f);
                p.Thirst = Math.Min(100f, p.Thirst + 40f);
                p.HP     = Math.Min(p.MaxHP, p.HP + 10);
                break;
            case >= 247:
                // Weapon or tool: first empty hotbar slot (lost if the hotbar is full, as before)
                for (int s = 0; s < p.HotbarBlocks.Length; s++)
                    if (p.HotbarBlocks[s].blockId == 0) { p.HotbarBlocks[s] = ((byte)r.OutputId, 1); break; }
                break;
            default:
                p.Inventory.Add((byte)r.OutputId, r.OutputCount);
                break;
        }
        return true;
    }
}
