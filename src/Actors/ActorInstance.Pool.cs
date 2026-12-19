namespace PVZGodotZP.Actors;

/// <summary>Original ZombieHeight pool states for ordinary CheckForPool zombies.</summary>
public enum PoolHeight
{
    Normal = 0,
    InToPool = 1,
    OutOfPool = 2,
}

public sealed partial class ActorInstance
{
    /// <summary>Ordinary zombie ZombieHeight subset; Snorkel/Dolphin own their pool phases separately.</summary>
    public PoolHeight PoolHeight { get; set; } = PoolHeight.Normal;
}
