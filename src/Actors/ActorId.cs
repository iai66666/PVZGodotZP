using System;
using System.Globalization;

namespace PVZGodotZP.Actors;

/// <summary>
/// Stable, human-readable actor key. Plants use P_01..P_49 and zombies Z_01..Z_33.
/// The key is independent from the legacy SeedType/ZombieType index (the legacy index
/// stays in <see cref="ActorDefinition.LegacyIndex"/> for data migration only).
/// </summary>
public readonly record struct ActorId(string Value) : IComparable<ActorId>
{
    public static readonly ActorId None = default;

    public bool IsDefined => !string.IsNullOrEmpty(Value);

    public ActorSeries Series =>
        IsDefined && Value[0] == 'P' ? ActorSeries.Plant :
        IsDefined && Value[0] == 'Z' ? ActorSeries.Zombie : ActorSeries.None;

    public int Number =>
        IsDefined && Value.Length == 4 && int.TryParse(Value.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n
            : 0;

    public static ActorId Plant(int number) => Create('P', number);

    public static ActorId Zombie(int number) => Create('Z', number);

    public static ActorId Parse(string? text)
    {
        if (!TryParse(text, out var id))
            throw new FormatException($"'{text}' is not a valid actor id (expected P_01..P_99 or Z_01..Z_99).");
        return id;
    }

    public static bool TryParse(string? text, out ActorId id)
    {
        id = default;
        if (string.IsNullOrEmpty(text) || text.Length != 4)
            return false;
        var series = char.ToUpperInvariant(text[0]);
        if (series != 'P' && series != 'Z')
            return false;
        if (text[1] != '_')
            return false;
        if (!int.TryParse(text.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
            number is < 1 or > 99)
            return false;
        id = new ActorId($"{series}_{number:00}");
        return true;
    }

    public int CompareTo(ActorId other) => string.CompareOrdinal(Value, other.Value);

    public override string ToString() => Value ?? string.Empty;

    private static ActorId Create(char series, int number)
    {
        if (number is < 1 or > 99)
            throw new ArgumentOutOfRangeException(nameof(number), number, "Actor id numbers are 1..99.");
        return new ActorId($"{series}_{number:00}");
    }
}

public enum ActorSeries
{
    None,
    Plant,
    Zombie,
}