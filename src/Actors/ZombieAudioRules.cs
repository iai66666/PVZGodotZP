using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r43 / R42A2-02 — local 1.0.0.1051 zombie groan Foley rules.
///
/// Zombie::UpdatePlaying 0x52b340..0x52b415 (top of UpdatePlaying, before all phase work):
///   mGroanCounter--;                                    // int +0x3C
///   if (mGroanCounter != 0) return;
///   if (Rand(board->mZombies.mSize) != 0) return;       // shared board/global RNG, 1/N chance
///   if (!mHasHead || mZombieType == 0x19 /* Boss */ || board->HasLevelAwardDropped()) return;
///   if (mZombieType == 0x17 /* Gargantuar */) PlayFoley(FOLEY_LOW_GROAN /* 0x46 */);
///   else if (mVariant) PlayFoleyPitch(FOLEY_BRAINS /* 0xC */, pitch);
///   else if (app->mSukhbirMode) PlayFoleyPitch(FOLEY_SUKHBIR /* 0xD */, pitch);
///   else PlayFoleyPitch(FOLEY_GROAN /* 0xB */, pitch);
///   mGroanCounter = Rand(1000) + 500;                   // only on the playing path
///
/// There is no failure retry: a failed Rand(size) leaves the counter at 0, the next tick
/// decrements it below zero and the `== 0` test never passes again for that zombie.
///
/// Zombie::Initialize 0x5225dd..0x52265b draws mGroanCounter = Rand(101) + 400 (400..500)
/// from the same global generator. That draw is made in ActorSimulation.Spawn (all zombies,
/// previews included, because the original Initialize always draws it) after the
/// Board::AddZombieInRow variant roll and before the first PickRandomSpeed at 0x52279d.
///
/// PlayZombieAppearSound (0x530640) / StartZombieSound (0x530770) are called for each
/// IsOnBoard Initialize (row != -2/-3). PlayZombieAppearSound only has Foley branches for
/// ZAMBONI (0xC -> 0x10), DOLPHIN_RIDER (0xE -> 0x33) and BALLOON (0x10 -> 0x3C); the
/// ordinary Z_01..Z_05 zombies play nothing at spawn. StartZombieSound only starts the
/// looping Jack-in-the-box (phase 0xF, heads only) / Digger (phase 0x20) songs, neither of
/// which this runtime models yet. The original mApp->mSukhbirMode branch is a typed cheat
/// toggle and is not reachable here.
/// </summary>
public static class ZombieAudioRules
{
    /// <summary>mGroanCounter = Rand(101) + 400 (local 0x5225dd..0x52265b). Range 400..500.</summary>
    public const int InitialCounterBase = 400;
    public const int InitialCounterRange = 101;

    /// <summary>mGroanCounter = Rand(1000) + 500 after a played groan (0x52b403..0x52b412). Range 500..1499.</summary>
    public const int ResetCounterBase = 500;
    public const int ResetCounterRange = 1000;

    /// <summary>Foley 0xB GROAN: groan/groan2..groan6 (6 variants, pitchRange 0).</summary>
    public const string GroanCue = "zombie_groan";

    /// <summary>Foley 0xC BRAINS (20% tongue variant mVariant): the 6 groans + sukhbir4..6 (9 variants).</summary>
    public const string BrainsCue = "zombie_brains";

    /// <summary>Foley 0x46 LOW_GROAN (Gargantuar type 0x17 only): lowgroan/lowgroan2, pitchRange 2.0 semitones.</summary>
    public const string LowGroanCue = "zombie_low_groan";

    /// <summary>Zombie::Initialize mGroanCounter draw: 400 + Rand(101). Consumes one shared RNG token.</summary>
    public static int RollInitialCounter(Mt19937 rng) => InitialCounterBase + rng.NextBelow(InitialCounterRange);

    /// <summary>Post-groan mGroanCounter draw: 500 + Rand(1000). Consumes one shared RNG token.</summary>
    public static int RollResetCounter(Mt19937 rng) => ResetCounterBase + rng.NextBelow(ResetCounterRange);

    /// <summary>
    /// Per-actor data override (actors.json "audio"). Null GroanCue keeps the ordinary
    /// selection; an explicit empty GroanCue silences the zombie (Boss); a non-empty value
    /// always plays that cue (Gargantuar low groan). No actor id / legacy index / level id.
    /// </summary>
    public static string? ResolveGroanCue(ActorInstance actor)
    {
        var configured = actor.Definition.Audio?.GroanCue;
        if (configured is not null)
            return configured.Length == 0 ? null : configured;
        return actor.Variant ? BrainsCue : GroanCue;
    }

    /// <summary>One UpdatePlaying groan step (shared RNG, exact local check order).</summary>
    public static void StepAmbientGroan(ActorInstance actor, IActorHost host)
    {
        actor.GroanCounter--;
        if (actor.GroanCounter != 0)
            return;
        // Local 0x52b34a..0x52b35e: count = board+0xA0 (mZombies.mSize); Rand(count)==0.
        var count = host.OnBoardZombieCount;
        if (count < 1)
            count = 1;
        if (host.Rng.NextBelow(count) != 0)
            return;
        // Local 0x52b364..0x52b384: mHasHead, then type 0x19 (Boss, data empty cue), then award.
        if (actor.HeadDropped)
            return;
        var cue = ResolveGroanCue(actor);
        if (string.IsNullOrEmpty(cue))
            return;
        if (host.HasLevelAwardDropped)
            return;
        host.PlayCue(cue!);
        // Local 0x52b403..0x52b412: Rand(1000)+500, only after the Foley call path.
        actor.GroanCounter = RollResetCounter(host.Rng);
    }

    /// <summary>
    /// Zombie::Initialize tail (0x524013..0x524029): on-board (row != -2/-3) zombies call
    /// PlayZombieAppearSound 0x530640. Data "audio".appearCue holds the Foley cue for
    /// Zamboni / Dolphin Rider / Balloon; ordinary zombies have none.
    /// </summary>
    public static void PlaySpawnAppearSound(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsZombie || actor.IsPreview)
            return;
        var cue = actor.Definition.Audio?.AppearCue;
        if (!string.IsNullOrEmpty(cue))
            host.PlayCue(cue!);
    }
}
