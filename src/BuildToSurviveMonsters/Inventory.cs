using System.Collections.Generic;

// Counts of each item (by block id) the player or a chest is holding.
public sealed class Inventory
{
    // Dictionary keeps first-added order when enumerated, which the HUD relies on.
    readonly Dictionary<byte, int> _counts = new();

    public int Count(byte id) => _counts.TryGetValue(id, out int n) ? n : 0;

    public bool Has(byte id, int amount) => Count(id) >= amount;

    public void Add(byte id, int amount) => _counts[id] = Count(id) + amount;

    // All or nothing: takes the amount only if there is enough.
    public bool TryTake(byte id, int amount)
    {
        int have = Count(id);
        if (have < amount) return false;
        _counts[id] = have - amount;
        return true;
    }

    public int TakeAll(byte id)
    {
        int have = Count(id);
        if (have > 0) _counts[id] = 0;
        return have;
    }

    // Non-empty stacks, in the order each item was first added.
    public IEnumerable<(byte id, int count)> Items
    {
        get
        {
            foreach (var kv in _counts)
                if (kv.Value > 0) yield return (kv.Key, kv.Value);
        }
    }

    public List<(byte id, int count)> SortedItems()
    {
        var list = new List<(byte id, int count)>(Items);
        list.Sort((a, b) => a.id - b.id);
        return list;
    }
}
