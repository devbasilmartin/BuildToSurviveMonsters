using System.Collections.Generic;

// Contents of every placed chest, keyed by the chest's block position.
public sealed class ChestStorage
{
    readonly Dictionary<Vector3Int, Inventory> _chests = new();

    public Inventory At(Vector3Int pos)
    {
        if (!_chests.TryGetValue(pos, out var inv))
            _chests[pos] = inv = new Inventory();
        return inv;
    }

    public void Clear() => _chests.Clear();

    // Moves one item's whole stack from one inventory to another.
    public static void MoveStack(Inventory from, Inventory to, byte id) =>
        to.Add(id, from.TakeAll(id));
}
