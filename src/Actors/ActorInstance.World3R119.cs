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

    /// <summary>r119: PvZ-Portable Zombie.cpp 1764-1766 pole-vaulter TallNut bonk sets
    /// HEIGHT_FALLING and subtracts 30 from mPosY directly (Dolphin bonk at 1895-1897 instead
    /// sets mAltitude=30). Falling is cleared by UpdateZombieFalling on the next awake tick;
    /// mPosY then returns toward the row anchor via UpdateZombiePosition 1 px/tick.</summary>
    public bool VaultBonkFalling { get; set; }
}
