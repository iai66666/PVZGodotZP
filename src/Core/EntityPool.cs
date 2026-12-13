namespace PVZGodotZP.Core;

/// <summary>
/// Deterministic slot pool. Iteration is always ascending by slot, never by hash/pointer order.
/// </summary>
public sealed class EntityPool<T> where T : class
{
    private readonly List<T?> _items = new();
    private readonly List<int> _generations = new();
    private readonly Stack<int> _freeSlots = new();

    public EntityPool(EntityKind kind)
    {
        Kind = kind;
    }

    public EntityKind Kind { get; }
    public int Count { get; private set; }

    public EntityId Allocate(Func<EntityId, T> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        int slot;
        int generation;
        if (_freeSlots.Count > 0)
        {
            slot = _freeSlots.Pop();
            generation = _generations[slot] + 1;
            _generations[slot] = generation;
        }
        else
        {
            slot = _items.Count;
            generation = 1;
            _items.Add(null);
            _generations.Add(generation);
        }

        var id = new EntityId(Kind, slot, generation);
        _items[slot] = factory(id);
        Count++;
        return id;
    }

    public bool TryGet(EntityId id, out T value)
    {
        value = null!;
        if (id.Kind != Kind || id.Slot < 0 || id.Slot >= _items.Count)
        {
            return false;
        }

        if (_generations[id.Slot] != id.Generation)
        {
            return false;
        }

        var item = _items[id.Slot];
        if (item is null)
        {
            return false;
        }

        value = item;
        return true;
    }

    public bool Free(EntityId id)
    {
        if (!TryGet(id, out _))
        {
            return false;
        }

        _items[id.Slot] = null;
        _freeSlots.Push(id.Slot);
        Count--;
        return true;
    }

    public IEnumerable<(EntityId Id, T Value)> Active()
    {
        for (var slot = 0; slot < _items.Count; slot++)
        {
            var item = _items[slot];
            if (item is null)
            {
                continue;
            }

            yield return (new EntityId(Kind, slot, _generations[slot]), item);
        }
    }
}
