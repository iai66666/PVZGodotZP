using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.4 V114-save: snapshot of the standalone ZOMBIQUARIUM scene. Unlike the
/// LevelRuntime modes, this scene owns a pure 100 Hz simulation without a LevelScene snapshot,
/// so it has its own strict payload codec (same DTO/action journal policy, versioned).</summary>
public sealed class ZombiquariumResumeSnapshot
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public string LevelId { get; set; } = string.Empty;
    public uint Seed { get; set; }
    public int TargetTick { get; set; }
    public bool ChallengePreviouslyBeaten { get; set; }
    public int TotalTrophiesBefore { get; set; }
    public int SunValue { get; set; }
    public int BiteAnimTicks { get; set; }
    public int DeathAnimTicks { get; set; }
    public bool AutoCollectSuns { get; set; }
    public int SunMoney { get; set; }
    public int OutOfMoneyCounter { get; set; }
    public int ZombiesSpawned { get; set; }
    public int BrainsDropped { get; set; }
    public int SunsSpawned { get; set; }
    public int SunsAutoCollected { get; set; }
    public int SunsCollected { get; set; }
    public int CoinsScored { get; set; }
    public int LiveZombieCount { get; set; }
    public bool Won { get; set; }
    public bool Lost { get; set; }
    public int FadeCounter { get; set; } = -1;
    public bool LevelAwardSpawned { get; set; }
    public int TutorialState { get; set; }
    public string AdviceKey { get; set; } = string.Empty;
    public int AdviceTicksRemaining { get; set; }
    public int AwardSerial { get; set; }
    public int PlantingParticleSerial { get; set; }
    public string StateDigest { get; set; } = string.Empty;
    public List<LevelResumeAction> Actions { get; set; } = new();
    public string SavedAtUtc { get; set; } = string.Empty;
}

/// <summary>v1.1.4 V114-save: strict serializer / validator / deterministic replayer for the
/// ZOMBIQUARIUM standalone simulation. The user click journal contains only accepted
/// production clicks (zqcollectsun, zqcollectcoin, zqfeed, zqpacket) with validated ranges.
/// Replay starts from the original seed, reruns Step() and each click at its exact tick, checks
/// the stored summary plus a full-state digest, and rejects the payload on any divergence.</summary>
public static class ZombiquariumResumeCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static bool TryParse(string? payload, out ZombiquariumResumeSnapshot snapshot, out string error)
    {
        snapshot = null!;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(payload))
        {
            error = "empty Zombiquarium resume payload";
            return false;
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<ZombiquariumResumeSnapshot>(payload, JsonOptions);
            if (parsed == null)
            {
                error = "Zombiquarium resume payload is null";
                return false;
            }
            parsed.AdviceKey ??= string.Empty;
            parsed.StateDigest ??= string.Empty;
            parsed.SavedAtUtc ??= string.Empty;
            parsed.Actions ??= new List<LevelResumeAction>();
            foreach (var action in parsed.Actions)
            {
                if (action == null) continue;
                action.Kind ??= string.Empty;
                action.Items ??= new List<string>();
            }
            if (!Validate(parsed, out error))
                return false;
            snapshot = parsed;
            return true;
        }
        catch (Exception exception)
        {
            error = "Zombiquarium resume parse failed: " + exception.Message;
            return false;
        }
    }

    public static string Serialize(ZombiquariumResumeSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, JsonOptions);

    public static bool Validate(ZombiquariumResumeSnapshot snapshot, out string error)
    {
        error = string.Empty;
        if (snapshot.Version != ZombiquariumResumeSnapshot.CurrentVersion)
        {
            error = $"unsupported Zombiquarium resume version {snapshot.Version}";
            return false;
        }
        if (!string.Equals(snapshot.LevelId, MiniGameCatalog.ZombiquariumLevelId, StringComparison.Ordinal))
        {
            error = $"Zombiquarium resume has unexpected level id '{snapshot.LevelId}'";
            return false;
        }
        if (snapshot.TargetTick < 0 || snapshot.TargetTick > 5_000_000)
        {
            error = $"Zombiquarium resume target tick {snapshot.TargetTick} out of range";
            return false;
        }
        if (snapshot.SunValue < 1 || snapshot.SunValue > 1_000_000 ||
            snapshot.TotalTrophiesBefore < 0 || snapshot.TotalTrophiesBefore > 10_000 ||
            snapshot.BiteAnimTicks < 1 || snapshot.BiteAnimTicks > 10_000 ||
            snapshot.DeathAnimTicks < 1 || snapshot.DeathAnimTicks > 10_000)
        {
            error = "Zombiquarium resume has invalid starting parameters";
            return false;
        }
        // Banked sun may legitimately go negative while spent suns are still in flight
        // (TakeSunMoney's CanTakeSunMoney counts in-flight suns; source semantics).
        if (snapshot.SunMoney < -10_000 || snapshot.SunMoney > 1_000_000 || snapshot.OutOfMoneyCounter < 0 ||
            snapshot.ZombiesSpawned < 0 || snapshot.BrainsDropped < 0 || snapshot.SunsSpawned < 0 ||
            snapshot.SunsAutoCollected < 0 || snapshot.SunsCollected < 0 || snapshot.CoinsScored < 0 ||
            snapshot.LiveZombieCount < 0 || snapshot.AdviceTicksRemaining < 0 ||
            snapshot.AwardSerial < 0 || snapshot.PlantingParticleSerial < 0 ||
            snapshot.TutorialState < 0 || snapshot.TutorialState > 3 ||
            snapshot.AdviceKey == null || snapshot.AdviceKey.Length > 128)
        {
            error = "Zombiquarium resume has invalid summary counters";
            return false;
        }
        // Only active mid-game play is saveable. Terminal / fade / award / lost states are
        // settled by the scene and must never be resumed as a live game.
        if (snapshot.Won || snapshot.Lost || snapshot.LevelAwardSpawned || snapshot.FadeCounter != -1)
        {
            error = "Zombiquarium resume is not an active mid-game state";
            return false;
        }
        if (string.IsNullOrEmpty(snapshot.StateDigest) || snapshot.StateDigest.Length != 16 ||
            !ulong.TryParse(snapshot.StateDigest, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
        {
            error = "Zombiquarium resume has an invalid state digest";
            return false;
        }
        if (snapshot.Actions == null)
        {
            error = "Zombiquarium resume has no actions";
            return false;
        }
        var lastTick = -1;
        foreach (var action in snapshot.Actions)
        {
            if (action == null)
            {
                error = "Zombiquarium resume has a null action";
                return false;
            }
            if (action.AtTick < 0 || action.AtTick > snapshot.TargetTick)
            {
                error = $"Zombiquarium action '{action.Kind}' tick {action.AtTick} is outside 0..{snapshot.TargetTick}";
                return false;
            }
            if (action.AtTick < lastTick)
            {
                error = "Zombiquarium resume actions are not in chronological order";
                return false;
            }
            lastTick = action.AtTick;
            switch (action.Kind)
            {
                case "zqcollectsun":
                case "zqcollectcoin":
                    if (!float.IsFinite(action.X) || !float.IsFinite(action.Y) ||
                        action.X < -4096f || action.X > 4096f || action.Y < -4096f || action.Y > 4096f)
                    {
                        error = $"resume {action.Kind} action has invalid click coordinates ({action.X},{action.Y})";
                        return false;
                    }
                    break;
                case "zqfeed":
                    if (!float.IsFinite(action.X) || !float.IsFinite(action.Y) ||
                        action.X < ZombiquariumScene.FishTankMinX || action.X > ZombiquariumScene.FishTankMaxX ||
                        action.Y < ZombiquariumScene.FishTankMinY || action.Y > ZombiquariumScene.FishTankMaxY)
                    {
                        error = $"resume zqfeed action has a click outside the tank ({action.X},{action.Y})";
                        return false;
                    }
                    break;
                case "zqpacket":
                    if (action.A < 0 || action.A > 1)
                    {
                        error = $"resume zqpacket action has an invalid packet {action.A}";
                        return false;
                    }
                    break;
                default:
                    error = $"unknown Zombiquarium resume action '{action.Kind}'";
                    return false;
            }
        }
        return true;
    }

    /// <summary>Silently rebuilds the simulation from seed + journal and verifies every summary
    /// field and the complete-state digest. On success the caller replaces its live sim with it.
    /// On failure no scene state was changed.</summary>
    public static bool TryReplay(ZombiquariumResumeSnapshot snapshot, out ZombiquariumSimulation simulation, out string error)
    {
        simulation = null!;
        if (!Validate(snapshot, out error))
            return false;
        var sim = new ZombiquariumSimulation(snapshot.Seed, snapshot.ChallengePreviouslyBeaten,
            snapshot.TotalTrophiesBefore, snapshot.SunValue)
        {
            BiteAnimTicks = snapshot.BiteAnimTicks,
            DeathAnimTicks = snapshot.DeathAnimTicks,
            AutoCollectSuns = snapshot.AutoCollectSuns,
            ResumeRecording = false,
        };
        var actions = snapshot.Actions;
        var index = 0;
        try
        {
            for (var tick = 0; ; tick++)
            {
                while (index < actions.Count && actions[index].AtTick == tick)
                {
                    var action = actions[index++];
                    bool ok = action.Kind switch
                    {
                        "zqcollectsun" or "zqcollectcoin" => sim.TryCollectCoinAt(action.X, action.Y),
                        "zqfeed" => sim.TryFeedAt(action.X, action.Y),
                        "zqpacket" => sim.TryClickPacket(action.A),
                        _ => false,
                    };
                    if (!ok)
                    {
                        error = $"Zombiquarium resume replay rejected '{action.Kind}' at tick {tick} " +
                            $"(a={action.A},x={action.X:F2},y={action.Y:F2})";
                        return false;
                    }
                }
                if (tick >= snapshot.TargetTick) break;
                sim.Step();
                if (sim.Tick != tick + 1)
                {
                    error = $"Zombiquarium resume replay stopped at tick {sim.Tick} before target {snapshot.TargetTick}";
                    return false;
                }
            }
            if (index != actions.Count)
            {
                error = $"Zombiquarium resume replay left {actions.Count - index} actions pending";
                return false;
            }
            if (!SummaryMatches(snapshot, sim, out error))
                return false;
            var digest = sim.ComputeStateDigest();
            if (!string.Equals(digest, snapshot.StateDigest, StringComparison.Ordinal))
            {
                error = $"Zombiquarium resume state digest mismatch (expected {snapshot.StateDigest}, replayed {digest})";
                return false;
            }
            // Replay is silent: do not leak historical sounds or wallet-credit events into the
            // resumed run; the scene also reseats its presentation watermarks to the sim serials.
            sim.DrainSounds(new List<string>());
            sim.CoinScoredValues.Clear();
            // Re-enable the journal for the resumed session and adopt the captured history:
            // future clicks append to it so a later Leave Game writes a complete snapshot.
            sim.RestoreResumeActions(snapshot.Actions);
            sim.ResumeRecording = true;
            simulation = sim;
            return true;
        }
        catch (Exception exception)
        {
            error = "Zombiquarium resume replay exception: " + exception.Message;
            return false;
        }
    }

    private static bool SummaryMatches(ZombiquariumResumeSnapshot snapshot, ZombiquariumSimulation sim, out string error)
    {
        error = string.Empty;
        if (sim.Tick != snapshot.TargetTick || sim.SunMoney != snapshot.SunMoney ||
            sim.OutOfMoneyCounter != snapshot.OutOfMoneyCounter ||
            sim.ZombiesSpawned != snapshot.ZombiesSpawned || sim.BrainsDropped != snapshot.BrainsDropped ||
            sim.SunsSpawned != snapshot.SunsSpawned || sim.SunsAutoCollected != snapshot.SunsAutoCollected ||
            sim.SunsCollected != snapshot.SunsCollected || sim.CoinsScored != snapshot.CoinsScored ||
            sim.LiveZombieCount != snapshot.LiveZombieCount ||
            sim.TutorialState != (ZombiquariumTutorialState)snapshot.TutorialState ||
            !string.Equals(sim.AdviceKey ?? string.Empty, snapshot.AdviceKey, StringComparison.Ordinal) ||
            sim.AdviceTicksRemaining != snapshot.AdviceTicksRemaining ||
            sim.AwardSerial != snapshot.AwardSerial ||
            sim.PlantingParticleSerial != snapshot.PlantingParticleSerial ||
            sim.Won != snapshot.Won || sim.Lost != snapshot.Lost ||
            sim.FadeCounter != snapshot.FadeCounter || sim.LevelAwardSpawned != snapshot.LevelAwardSpawned)
        {
            error = $"Zombiquarium resume summary mismatch: tick={sim.Tick}/{snapshot.TargetTick} " +
                    $"sun={sim.SunMoney}/{snapshot.SunMoney} zombies={sim.ZombiesSpawned}/{snapshot.ZombiesSpawned} " +
                    $"brains={sim.BrainsDropped}/{snapshot.BrainsDropped} suns={sim.SunsSpawned}/{snapshot.SunsSpawned} " +
                    $"collected={sim.SunsCollected}/{snapshot.SunsCollected} coins={sim.CoinsScored}/{snapshot.CoinsScored} " +
                    $"live={sim.LiveZombieCount}/{snapshot.LiveZombieCount} tutorial={sim.TutorialState}/{snapshot.TutorialState} " +
                    $"advice={sim.AdviceKey}/{snapshot.AdviceKey} adviceTicks={sim.AdviceTicksRemaining}/{snapshot.AdviceTicksRemaining}";
            return false;
        }
        return true;
    }
}
