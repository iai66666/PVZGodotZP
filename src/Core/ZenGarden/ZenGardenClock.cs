using System;

namespace PVZGodotZP.Core.ZenGarden;

/// <summary>
/// Injectable wall clock for Zen Garden. UnixNow is the unix-epoch second used for all
/// elapsed-second gates; LocalNow carries the local year/day-of-year used by the two
/// calendar predicates. Production clocks both come from the same instant.
/// </summary>
public interface IZenClock
{
    long UnixNow { get; }
    DateTime LocalNow { get; }
}

public sealed class ZenSystemClock : IZenClock
{
    public static readonly ZenSystemClock Instance = new();

    public long UnixNow => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public DateTime LocalNow
    {
        get
        {
            var now = DateTimeOffset.UtcNow;
            return TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local).DateTime;
        }
    }
}

/// <summary>Deterministic clock for tests and probes; LocalNow defaults to the same unix second in local time.</summary>
public sealed class ZenFixedClock : IZenClock
{
    public long UnixNow { get; private set; }
    public DateTime LocalNow { get; private set; }

    public ZenFixedClock(long unixNow, DateTime? localNow = null)
    {
        Set(unixNow, localNow);
    }

    public static ZenFixedClock FromLocal(DateTime localNow) =>
        new(new DateTimeOffset(DateTime.SpecifyKind(localNow, DateTimeKind.Local)).ToUnixTimeSeconds(), localNow);

    public void Set(long unixNow, DateTime? localNow = null)
    {
        UnixNow = unixNow;
        LocalNow = localNow ?? DateTimeOffset.FromUnixTimeSeconds(unixNow).ToLocalTime().DateTime;
    }
}
