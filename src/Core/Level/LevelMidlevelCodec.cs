using System;
using System.Collections.Generic;
using System.Text.Json;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// r100 / B: pure mid-level snapshot DTO codec and validation policy. This is the exact
/// serializer (System.Text.Json, case-insensitive read, compact write) that used to be nested
/// inside LevelRuntime.Midlevel.cs. Property declarations and their order are unchanged so
/// persisted bytes stay identical; LevelRuntime keeps its public static methods as thin
/// delegates for existing probes/callers.
/// </summary>
public static class LevelMidlevelCodec
{
    // Original CutScene::StartLevelIntro mCrazyDaveTime = 4000 - 1500 = 2500. Shared with
    // LevelRuntime.Dave.cs through its private DaveTimeShiftTicks alias (single value).
    public const int DaveTimeShiftTicks = 2500;
    /// <summary>v1.1.6 V116-saves: final-boss adventure adds 4000 to mCrazyDaveTime
    /// (R165 B3 CutScene 828-834), so its Dave binding shift is 6500; the runtime still
    /// checks the per-board expected shift (2500 + IsBossLevelActive?4000:0).</summary>
    public const int BossDaveExtraShiftTicks = 4000;

    private static readonly JsonSerializerOptions ResumeJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static bool TryParse(string? payload, out LevelMidlevelSnapshot snapshot, out string error)
    {
        snapshot = null!;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(payload))
        {
            error = "empty resume payload";
            return false;
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<LevelMidlevelSnapshot>(payload, ResumeJsonOptions);
            if (parsed == null)
            {
                error = "resume payload is null";
                return false;
            }
            parsed.Actions ??= new List<LevelResumeAction>();
            foreach (var action in parsed.Actions)
            {
                action.Kind ??= string.Empty;
                action.Items ??= new List<string>();
            }
            parsed.StateDigest = string.IsNullOrWhiteSpace(parsed.StateDigest) ? null : parsed.StateDigest.Trim();
            if (parsed.FullState is { } full)
            {
                full.Digest = (full.Digest ?? string.Empty).Trim();
                full.RuntimeStateJson ??= string.Empty;
                if (string.IsNullOrWhiteSpace(full.ActorStateJson)) full.ActorStateJson = null;
                if (string.IsNullOrWhiteSpace(full.SceneStateJson)) full.SceneStateJson = null;
                if (string.IsNullOrWhiteSpace(full.Encoding)) full.Encoding = null;
            }
            parsed.FoleyReleases ??= new List<FoleyReleaseEvent>();
            parsed.FoleyPending ??= new List<FoleyPendingRelease>();
            parsed.FoleyLiveVoices ??= new List<FoleyLiveVoice>();
            parsed.ChooserSelection ??= new List<string>();
            if (parsed.Dave != null)
            {
                parsed.Dave.InitialVariantId ??= string.Empty;
                parsed.Dave.CapturedVariantId ??= string.Empty;
                parsed.Dave.CapturedEvent ??= string.Empty;
            }
            if (!Validate(parsed, out error))
                return false;
            snapshot = parsed;
            return true;
        }
        catch (Exception exception)
        {
            error = "resume payload parse failed: " + exception.Message;
            return false;
        }
    }

    public static string Serialize(LevelMidlevelSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, ResumeJsonOptions);

    /// <summary>v1.2.5 v1125-runtime-state: attach a complete-state payload and mark the snapshot
    /// V2 (FullState.Digest is the save-time digest; StateDigest is kept in sync). Returns snapshot.</summary>
    public static LevelMidlevelSnapshot AttachFullState(LevelMidlevelSnapshot snapshot, LevelFullStateSnapshot full)
    {
        if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
        if (full == null) throw new ArgumentNullException(nameof(full));
        snapshot.Version = LevelMidlevelSnapshot.FullStateVersion;
        snapshot.FullState = full;
        snapshot.StateDigest = full.Digest;
        return snapshot;
    }

    /// <summary>r141 review6 F-08 follow-up: the global Tick at which the captured Battle began.
    /// Live runs since F-08 enter Battle inside Step and immediately run the first full Battle
    /// update on that same tick (BattleTick=1), so BattleTick counts that tick:
    /// BattleStart = TargetTick - BattleTick + 1. Legacy payloads (field absent/false) counted
    /// BattleTick from the following Step, so their exact original formula is TargetTick - BattleTick.
    /// Before Battle starts (Intro/Chooser) BattleTick is 0 and no offset applies.</summary>
    public static int BattleStartGlobalTick(LevelMidlevelSnapshot snapshot) =>
        snapshot.TargetTick - snapshot.BattleTick +
        (snapshot.Phase == nameof(LevelPhase.Battle) && snapshot.BattleUpdateOnTransitionTick ? 1 : 0);

    public static bool Validate(LevelMidlevelSnapshot snapshot, out string error)
    {
        error = string.Empty;
        if (snapshot.Version != LevelMidlevelSnapshot.CurrentVersion &&
            snapshot.Version != LevelMidlevelSnapshot.FullStateVersion)
        {
            error = $"unsupported resume version {snapshot.Version}";
            return false;
        }
        if (snapshot.Version >= LevelMidlevelSnapshot.FullStateVersion)
        {
            // v1.2.5 v1125-runtime-state: V2 carries the complete-state payload. V1 (no FullState)
            // keeps the legacy replay path unchanged.
            var full = snapshot.FullState;
            if (full == null)
            {
                error = "resume v2 has no full state payload";
                return false;
            }
            if (full.Schema != LevelFullStateSnapshot.CurrentSchema)
            {
                error = $"unsupported full state schema {full.Schema}";
                return false;
            }
            var fullDigest = (full.Digest ?? string.Empty).Trim();
            if (fullDigest.Length != 16 ||
                !ulong.TryParse(fullDigest, System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                error = $"full state digest '{fullDigest}' is not a 16-digit hex FNV hash";
                return false;
            }
            if (string.IsNullOrWhiteSpace(full.RuntimeStateJson))
            {
                error = "full state has no runtime state JSON";
                return false;
            }
            if (!string.IsNullOrEmpty(full.Encoding) &&
                !string.Equals(full.Encoding, "gzip+base64", StringComparison.Ordinal))
            {
                error = $"unsupported full state encoding '{full.Encoding}'";
                return false;
            }
            if (!string.IsNullOrEmpty(full.Encoding) && full.RuntimeStateJson.Length == 0)
            {
                error = "compressed full state has no runtime state";
                return false;
            }
        }
        if (string.IsNullOrWhiteSpace(snapshot.LevelId))
        {
            error = "resume has no level id";
            return false;
        }
        if (snapshot.TargetTick < 0 || snapshot.TargetTick > 5_000_000)
        {
            error = $"resume target tick {snapshot.TargetTick} out of range";
            return false;
        }
        if (snapshot.SimulationClockTick is < 0 || snapshot.ChooserEntrySimClockTick is < 0 ||
            snapshot.EffectCounter is < 0 || snapshot.OutOfMoneyCounter is < 0 ||
            snapshot.StormyStateCounter is < 0 || snapshot.RainCounter is < 0 || snapshot.RngIndex is < 0 or > 624)
        {
            error = "resume has a negative simulation/UI/weather counter";
            return false;
        }
        if (snapshot.RngState is { } rng && rng.Length != 624)
        {
            error = "resume RNG state must contain 624 words";
            return false;
        }
        if (snapshot.RngState != null && snapshot.RngIndex is null)
        {
            error = "resume RNG state is missing its index";
            return false;
        }
        if (snapshot.StateDigest is { Length: > 0 } digest &&
            (digest.Length != 16 || !ulong.TryParse(digest, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out _)))
        {
            error = $"resume state digest '{digest}' is not a 16-digit hex FNV hash";
            return false;
        }
        if (snapshot.WaveSpawnStaggerTicks < 0 || snapshot.WaveSpawnStaggerTicks > 10_000)
        {
            error = $"resume wave spawn stagger {snapshot.WaveSpawnStaggerTicks} out of range";
            return false;
        }
        if (snapshot.Actions == null)
        {
            error = "resume has no actions";
            return false;
        }
        snapshot.FoleyReleases ??= new List<FoleyReleaseEvent>();
        snapshot.FoleyPending ??= new List<FoleyPendingRelease>();
        snapshot.FoleyLiveVoices ??= new List<FoleyLiveVoice>();
        snapshot.ChooserSelection ??= new List<string>();
        var chooserSelectionSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var seedId in snapshot.ChooserSelection)
        {
            if (string.IsNullOrWhiteSpace(seedId))
            {
                error = "resume chooser selection has an empty seed id";
                return false;
            }
            if (!chooserSelectionSeen.Add(seedId))
            {
                error = $"resume chooser selection has duplicate seed '{seedId}'";
                return false;
            }
        }
        if (snapshot.ChooserSelection.Count > 0 &&
            !string.Equals(snapshot.Phase, nameof(LevelPhase.Chooser), StringComparison.Ordinal))
        {
            error = $"resume chooser selection is only valid in Phase=Chooser (payload phase '{snapshot.Phase}')";
            return false;
        }
        if (snapshot.IZombie is { } iz)
        {
            if (iz.Stage < 0 || iz.NextStageCounter < 0 || iz.NextStageCounter > 100_000 ||
                iz.Score < 0 || iz.ClearedStages < 0 || iz.SelectedSlot < -1 || iz.SelectedSlot > 31 ||
                iz.ZombiesPlaced < 0 || iz.BrainsEaten < 0 || iz.BrainsLeft < 0 || iz.PlantsSpawned < 0)
            {
                error = "resume IZombie summary has an invalid counter";
                return false;
            }
        }
        if (snapshot.Dave is { } dave)
        {
            dave.InitialVariantId ??= string.Empty;
            dave.CapturedVariantId ??= string.Empty;
            dave.CapturedEvent ??= string.Empty;
            if (!dave.ProfileAvailable || string.IsNullOrWhiteSpace(dave.InitialVariantId) ||
                string.IsNullOrWhiteSpace(dave.CapturedVariantId))
            {
                error = "resume Dave binding is missing its initial/captured script";
                return false;
            }
            if (dave.InitialShiftTicks != DaveTimeShiftTicks &&
                dave.InitialShiftTicks != DaveTimeShiftTicks + BossDaveExtraShiftTicks)
            {
                error = $"resume Dave binding has invalid shift {dave.InitialShiftTicks}";
                return false;
            }
            if (dave.InitialCoins < 0 || dave.InitialPurchases < 0 || dave.InitialDeclines < 0 ||
                dave.CapturedCoins < 0 || dave.CapturedPurchases < 0 || dave.CapturedDeclines < 0 ||
                dave.CapturedTutorialState < 0)
            {
                error = "resume Dave binding has a negative counter/state";
                return false;
            }
        }
        var lastTick = -1;
        if (snapshot.FoleyCapturedUnixMsec < 0)
        {
            error = $"invalid foley capture timestamp {snapshot.FoleyCapturedUnixMsec}";
            return false;
        }
        foreach (var action in snapshot.Actions)
        {
            if (action.AtTick < 0 || action.AtTick > snapshot.TargetTick)
            {
                error = $"resume action '{action.Kind}' tick {action.AtTick} is outside 0..{snapshot.TargetTick}";
                return false;
            }
            if (action.AtTick < lastTick)
            {
                error = "resume actions are not in chronological order";
                return false;
            }
            lastTick = action.AtTick;
            switch (action.Kind)
            {
                case "select":
                case "cancel":
                case "plant":
                case "sun":
                case "coin":
                case "award":
                case "shovel":
                case "dig":
                case "chooser":
                case "skipintro":
                case "onslaught":
                    break;
                case "hammer":
                case "pot":
                case "useed":
                    // r55/r141: a hammer-like pointer action. X/Y are the raw pointer position
                    // (whack HammerAt / ScaryPotter click / usable seed packet click); AtTick +
                    // list order are the execution time and order. Reject corrupt coordinates.
                    if (!float.IsFinite(action.X) || !float.IsFinite(action.Y))
                    {
                        error = $"resume {action.Kind} action has a non-finite position ({action.X},{action.Y})";
                        return false;
                    }
                    break;
                case "beghcard":
                    // v1.1.4 V114-save: Beghouled card slot (dynamic bank: base 4 plus
                    // Shuffle/Crater; cap generously but reject negative/out-of-range slots).
                    if (action.A < 0 || action.A > 31)
                    {
                        error = $"resume beghcard action has an invalid slot {action.A}";
                        return false;
                    }
                    break;
                case "beghswap":
                    // A,B = from cell; C = toX; X = toY (stored in the float slot, integral).
                    if (action.A < 0 || action.A >= 8 || action.B < 0 || action.B >= 5 ||
                        action.C < 0 || action.C >= 8 || !float.IsFinite(action.X) ||
                        action.X < 0 || action.X >= 5 || MathF.Floor(action.X) != action.X ||
                        Math.Abs(action.A - action.C) + Math.Abs(action.B - (int)action.X) != 1)
                    {
                        error = $"resume beghswap action has an invalid adjacent swap ({action.A},{action.B})->({action.C},{action.X})";
                        return false;
                    }
                    break;
                case "beghrot":
                    // A,B = top-left of the 2x2 square on the 8x5 Beghouled board.
                    if (action.A < 0 || action.A >= 7 || action.B < 0 || action.B >= 4)
                    {
                        error = $"resume beghrot action has an invalid 2x2 square ({action.A},{action.B})";
                        return false;
                    }
                    break;
                case "slotpull":
                    // v1.1.4 V114-save: a successful paid handle click; no parameters.
                    break;
                case "stormpause":
                    // v1.1.6 V116-saves: paused storm state/counter A/B and RNG draw count C.
                    if (action.A < 0 || action.A > 64 || action.B < 0 || action.C < 0 || action.C > 100_000)
                    {
                        error = $"resume stormpause action has invalid state/counter/draws ({action.A},{action.B},{action.C})";
                        return false;
                    }
                    break;
                case "rngskip":
                    // v1.1.6 V116-saves: paused-storm shared-RNG draw count.
                    if (action.A <= 0 || action.A > 100_000)
                    {
                        error = $"resume rngskip action has an invalid draw count {action.A}";
                        return false;
                    }
                    break;
                case "slotpacket":
                    // v1.1.6 V116-saves: fixed slot packet index 0..2 (advice + rollCount clamp).
                    if (action.A < 0 || action.A > 2)
                    {
                        error = $"resume slotpacket action has an invalid packet index {action.A}";
                        return false;
                    }
                    break;
                case "wtut":
                case "spdave":
                case "useeddrop":
                case "cobcancel":
                    // v1.1.6 V116-saves: tutorial/dialog/usable-seed-drop/target-cancel entries
                    // with no numeric payload beyond their runtime preconditions.
                    break;
                case "cobpick":
                case "cobfire":
                    // v1.1.6 V116-saves: Cob Cannon target pick/fire pointer coordinates.
                    if (!float.IsFinite(action.X) || !float.IsFinite(action.Y) ||
                        action.X < -1000f || action.X > 2000f || action.Y < -1000f || action.Y > 2000f)
                    {
                        error = $"resume {action.Kind} action has an invalid pointer position ({action.X},{action.Y})";
                        return false;
                    }
                    break;
                case "survivalfade":
                case "izpick":
                case "izcancel":
                    // v1.1.4 V114-save: survival stage-clear fade start and I,Zombie packet
                    // pick/drop journal entries (no coordinates to validate).
                    break;
                case "izplace":
                    // v1.1.4 V114-save: I,Zombie placement at grid (B,C) with packet slot A.
                    if (action.A < 0 || action.B < 0 || action.B >= BoardGeometry.Columns ||
                        action.C < 0 || action.C >= BoardGeometry.MaxRows)
                    {
                        error = $"resume izplace action has an invalid packet/grid ({action.A},{action.B},{action.C})";
                        return false;
                    }
                    break;
                case "uplant":
                    // r141: usable seed packet planted at grid (A,B).
                    if (action.A < 0 || action.A >= BoardGeometry.Columns ||
                        action.B < 0 || action.B >= BoardGeometry.MaxRows)
                    {
                        error = $"resume uplant grid ({action.A},{action.B}) is outside the board";
                        return false;
                    }
                    break;
                default:
                    error = $"unknown resume action '{action.Kind}'";
                    return false;
            }
        }
        foreach (var release in snapshot.FoleyReleases)
        {
            if (release == null)
            {
                error = "resume has a null foley release record";
                return false;
            }
            if (release.FoleyType < 0 || release.TypeRequestIndex < 0 ||
                !FoleyPausePolicy.IsValidSlotMask(release.SlotMask))
            {
                error = $"invalid foley release record type={release.FoleyType} request={release.TypeRequestIndex} mask={release.SlotMask}";
                return false;
            }
        }
        foreach (var pending in snapshot.FoleyPending)
        {
            if (pending == null)
            {
                error = "resume has a null foley pending record";
                return false;
            }
            if (pending.FoleyType < 0 || !FoleyPausePolicy.IsValidSlotMask(pending.SlotMask))
            {
                error = $"invalid foley pending record type={pending.FoleyType} mask={pending.SlotMask}";
                return false;
            }
        }
        foreach (var live in snapshot.FoleyLiveVoices)
        {
            if (live == null)
            {
                error = "resume has a null foley live voice record";
                return false;
            }
            if (!FoleyPausePolicy.IsValidLiveVoice(live))
            {
                error = $"invalid foley live voice record type={live.FoleyType} slot={live.SlotIndex} remaining={live.RemainingUpdates} loop={live.Looping} pos={live.PlaybackPositionSeconds} len={live.StreamLengthSeconds} pitch={live.PitchScale}";
                return false;
            }
        }
        return true;
    }
}
