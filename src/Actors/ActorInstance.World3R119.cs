namespace PVZGodotZP.Actors;

public sealed partial class ActorInstance
{
    /// <summary>
    /// r116 3-9 TallNut bonk: PvZ-Portable ZombieHeight::HEIGHT_FALLING (set at Zombie.cpp
    /// 1764 for a pole-vaulter and 1895 for a dolphin rider). ActorSimulation decrements
    /// Altitude by 1 per awake 100 Hz tick until it reaches 0, mirroring UpdateZombieFalling
    /// 3327-3345; CheckIfPreyCaught 6861 returns early while this is set (the walker's
    /// target acquisition is gated on !Falling). Presentation already uses -Altitude.
    /// </summary>
    public bool Falling { get; set; }
}
