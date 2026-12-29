using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r44 / R43A-01: shared RNG rules for the local 1.0.0.1051 Zombie::Initialize placement.
///
/// Original single-zombie order on the shared board RNG (after Board::PickRowForNewZombie):
///   1. Board::AddZombieInRow 0x40ddf2        variant = !Rand(5)
///   2. Zombie::Initialize 0x522597..0x522798 mPosX = 780 + Rand(40) (+40 on a flag wave)
///   3. Zombie::Initialize 0x522651            mGroanCounter = 400 + Rand(101)
///   4. Zombie::Initialize 0x52279d            PickRandomSpeed #1 (discarded)
///   5. LoadReanim -> StartWalkAnim            PickRandomSpeed #2 + Rand(2)  [on-board]
///      LoadReanim idle rolls                                                [off-board]
///   6. Initialize type-3 branch 0x522cb4..0x522d0f (data-declared by SpawnX):
///        mVariant = 0; mPosX = 870 + Rand(10)   (consumed for previews too)
///        on-board only: anim_run + PickRandomSpeed #3 .66...68 (kept)
///
/// Step 2 moved out of LevelRuntime (which used to draw Rand(40) BEFORE the actor was
/// spawned, i.e. before step 1). ActorSimulation.Spawn now performs steps 1..6 in this
/// order on the host's shared Mt19937. The actor's generic placement numbers come from
/// ActorDefinition.InitializeSpawnX / InitializeSpawnXRandomRange / FlagWaveSpawnXBonus
/// and the branch numbers from SpawnX / SpawnXRandomRange / ForceNoVariant. No actor id,
/// legacy type index or level id is consulted.
/// </summary>
public static class ZombieSpawnRules
{
    /// <summary>
    /// True when the def's data declares the Initialize branch that runs after the
    /// generic walk-clip roll. Both the placement/variant fields and the existing vault
    /// opt-in must be present (only Z_05: spawnX=870, spawnXRandomRange=10, forceNoVariant=true).
    /// </summary>
    public static bool HasInitializeBranch(ActorDefinition definition, VaultDefinition? vault) =>
        definition.SpawnX is not null && definition.SpawnXRandomRange > 0 &&
        vault is { EnterPreVaultOnSpawn: true };

    /// <summary>
    /// Zombie::Initialize 0x522597..0x522798: mPosX = InitializeSpawnX + Rand(N); flag waves
    /// add FlagWaveSpawnXBonus (+40). Always consumes exactly one Rand(N) draw.
    /// </summary>
    public static float RollInitializeX(ActorDefinition definition, Mt19937 rng, bool isFlagWave)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(rng);
        var range = definition.InitializeSpawnXRandomRange;
        var x = definition.InitializeSpawnX + (range > 0 ? rng.NextBelow(range) : 0);
        if (isFlagWave)
            x += definition.FlagWaveSpawnXBonus;
        x += definition.InitializeSpawnXShift;
        return x;
    }

    /// <summary>
    /// Zombie::Initialize 0x522cd8..0x522cef: clears mVariant when ForceNoVariant is set
    /// (0x522cd8 mov byte [edi+0x50], bl), then consumes Rand(SpawnXRandomRange) and
    /// returns SpawnX + roll (870..879 for the original Z_05 data). The returned X
    /// overwrites the generic Initialize mPosX and any flag-wave +40; previews consume
    /// the same draw but their street-slot X stays pinned. Caller checks the data opt-in.
    /// </summary>
    public static float RollInitializeBranch(ActorInstance actor, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(rng);
        var definition = actor.Definition;
        if (definition.SpawnX is not { } baseX || definition.SpawnXRandomRange <= 0)
            throw new InvalidOperationException($"{definition.Id} has no data-declared Initialize spawn branch.");
        if (definition.ForceNoVariant)
            actor.Variant = false;
        return baseX + rng.NextBelow(definition.SpawnXRandomRange);
    }
}
