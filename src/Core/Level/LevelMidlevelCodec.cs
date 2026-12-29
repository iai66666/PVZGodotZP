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
        if (snapshot.Version != LevelMidlevelSnapshot.CurrentVersion)
        {
            error = $"unsupported resume version {snapshot.Version}";
            return false;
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
            if (dave.InitialShiftTicks != DaveTimeShiftTicks)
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
