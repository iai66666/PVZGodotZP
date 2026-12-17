using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>r67-almanac: battle-side persistence of the zombie seen/defeated set.
/// The original gZombieDefeated[] is session-only; per the r67 task it is persisted in
/// UserProfile.SeenZombies. The runtime enqueues the legacy zombie id from the same unfiltered
/// IActorHost.ZombieLootRequested hook point that mirrors Zombie::DropLoot's
/// AlmanacPlayerDefeatedZombie call; this partial drains the queue once per frame.</summary>
public partial class LevelScene
{
    private readonly HashSet<string> _almanacDefeatedThisSession = new(StringComparer.OrdinalIgnoreCase);

    private void DrainAlmanacDefeats()
    {
        while (_runtime.TryDequeueAlmanacDefeatedZombie(out var zombieId))
        {
            if (!_almanacDefeatedThisSession.Add(zombieId))
                continue;
            if (_selfTest)
                continue;
            try
            {
                UserProfileStore.RecordZombieSeen(zombieId);
            }
            catch (Exception exception)
            {
                GD.PrintErr($"ALMANAC seen zombie persist failed id={zombieId}: {exception.Message}");
            }
        }
    }
}
