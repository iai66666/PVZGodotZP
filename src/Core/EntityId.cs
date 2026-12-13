namespace PVZGodotZP.Core;

public enum EntityKind
{
    Plant = 0,
    Zombie = 1,
    Projectile = 2,
    Coin = 3,
    Mower = 4,
}

/// <summary>
/// Stable handle to a pooled entity. Reused slots bump <see cref="Generation"/>,
/// so stale handles can be rejected instead of silently aliasing a new object.
/// </summary>
public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
{
    public EntityKind Kind { get; }
    public int Slot { get; }
    public int Generation { get; }

    public EntityId(EntityKind kind, int slot, int generation)
    {
        Kind = kind;
        Slot = slot;
        Generation = generation;
    }

    public bool IsValid => Slot >= 0 && Generation > 0;

    public bool Equals(EntityId other) =>
        Kind == other.Kind && Slot == other.Slot && Generation == other.Generation;

    public override bool Equals(object? obj) => obj is EntityId other && Equals(other);

    public override int GetHashCode() => HashCode.Combine((int)Kind, Slot, Generation);

    public int CompareTo(EntityId other)
    {
        var c = ((int)Kind).CompareTo((int)other.Kind);
        if (c != 0) return c;
        c = Slot.CompareTo(other.Slot);
        if (c != 0) return c;
        return Generation.CompareTo(other.Generation);
    }

    public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);
    public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);
    public static bool operator <(EntityId left, EntityId right) => left.CompareTo(right) < 0;
    public static bool operator >(EntityId left, EntityId right) => left.CompareTo(right) > 0;

    public override string ToString() => $"{Kind}#{Slot}:{Generation}";
}
