using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>One user action replayed from the beginning of the level on resume.</summary>
public sealed class LevelResumeAction
{
    public int AtTick { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int A { get; set; }
    public int B { get; set; }
    public int C { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public List<string> Items { get; set; } = new();
    /// <summary>R149 P49: chosen mimic seed id for a chooser action containing IMITATER;
    /// omitted when empty so old snapshots/actions remain byte-identical.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImitaterTargetId { get; set; }

    public LevelResumeAction Clone() => new()
    {
        AtTick = AtTick, Kind = Kind, A = A, B = B, C = C, X = X, Y = Y,
        Items = new List<string>(Items ?? new List<string>()),
        ImitaterTargetId = ImitaterTargetId,
    };
}

/// <summary>
/// r69: immutable Dave binding stored in a mid-level snapshot. The initial half is the exact
/// decision state InitializeDave saw when the captured run started (profile conditions, the
/// selected variant id and the resulting timeline shift). The captured half records the
/// script/tutorial state when the snapshot was taken. Replay constructs its fresh runtime with
/// this binding so the original script is restored by identity instead of being re-selected
/// from a profile that the live run's YES charge / NO decline (or later progress) has changed.
/// Null for snapshots predating r69 and for levels without an active Dave script.
/// </summary>
public sealed class LevelDaveResumeBinding
{
    public bool ProfileAvailable { get; set; }
    public bool AdventureFinished { get; set; }
    public int InitialCoins { get; set; }
    public int InitialPurchases { get; set; }
    public int InitialDeclines { get; set; }
    public string InitialVariantId { get; set; } = string.Empty;
    public int InitialShiftTicks { get; set; }

    public string CapturedVariantId { get; set; } = string.Empty;
    public string CapturedEvent { get; set; } = string.Empty;
    public int CapturedTutorialState { get; set; }
    public int CapturedCoins { get; set; }
    public int CapturedPurchases { get; set; }
    public int CapturedDeclines { get; set; }

    public LevelDaveResumeBinding Clone() => new()
    {
        ProfileAvailable = ProfileAvailable,
        AdventureFinished = AdventureFinished,
        InitialCoins = InitialCoins,
        InitialPurchases = InitialPurchases,
        InitialDeclines = InitialDeclines,
        InitialVariantId = InitialVariantId,
        InitialShiftTicks = InitialShiftTicks,
        CapturedVariantId = CapturedVariantId,
        CapturedEvent = CapturedEvent,
        CapturedTutorialState = CapturedTutorialState,
        CapturedCoins = CapturedCoins,
        CapturedPurchases = CapturedPurchases,
        CapturedDeclines = CapturedDeclines,
    };

    /// <summary>True when this runtime's starting decision is the one stored in the snapshot.</summary>
    public bool InitialMatches(LevelDaveResumeBinding other) =>
        ProfileAvailable == other.ProfileAvailable &&
        AdventureFinished == other.AdventureFinished &&
        InitialCoins == other.InitialCoins &&
        InitialPurchases == other.InitialPurchases &&
        InitialDeclines == other.InitialDeclines &&
        string.Equals(InitialVariantId, other.InitialVariantId, StringComparison.Ordinal) &&
        InitialShiftTicks == other.InitialShiftTicks;
}

/// <summary>
/// The information kept in the profile's single mid-level resume slot. The original
/// 1.0.0.1051 saved the whole Board; this runtime is deterministic for a seed plus the
/// player's click stream, so the snapshot stores that click stream and the matching
/// summary fields (which also validate a replay before it is shown as resumed).
/// </summary>
public sealed class LevelMidlevelSnapshot
{
    /// <summary>Legacy replay-snapshot version (seed + actions; written by TryCaptureMidlevelSnapshot
    /// and still accepted/validated/replayed unchanged).</summary>
    public const int CurrentVersion = 1;
    /// <summary>v1.2.5 v1125-runtime-state: complete-state snapshot version (FullState attached by
    /// LevelScene with runtime + actor + scene JSON and the save-time digest).</summary>
    public const int FullStateVersion = 2;
    public int Version { get; set; } = CurrentVersion;
    public string LevelId { get; set; } = string.Empty;
    public uint Seed { get; set; }
    public int TargetTick { get; set; }
    public int TimelineTick { get; set; }
    public int BattleTick { get; set; }
    public string Phase { get; set; } = string.Empty;
    public int Sun { get; set; }
    public int PlantsPlaced { get; set; }
    public int WaveIndex { get; set; }
    public int SelectedCard { get; set; } = -1;
    // r141 4-5 ScaryPotter summary (deterministic replay re-derives every pot from the seed +
    // Actions). Older snapshots omit these fields (0); only compared when the level is scary_potter.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterStage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterPots { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterNextStageCounter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterMalletState { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    /// <summary>r141: _scaryPotterMalletAge + 1 (0 = no hammer in flight, so inactive snapshots
    /// keep the byte-identical legacy JSON; active ages start at 1).</summary>
    public int ScaryPotterMalletAge { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterUsableSeeds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterRakeChargesInitial { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterRakeCharges { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ScaryPotterRakeCount { get; set; }
    // R165 survival summary (Board::mChallenge->mSurvivalStage / mNextSurvivalStageCounter).
    // Omitted when 0 so every adventure snapshot stays byte-identical.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SurvivalStage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SurvivalNextStageCounter { get; set; }
    // v1.0.21 LAST_STAND summary (Challenge::mChallengeState / mSurvivalStage /
    // Board::mNextSurvivalStageCounter / mChallengeStateCounter). Deterministic replay
    // re-derives them from the seed + Actions (including the recorded onslaught clicks).
    // Omitted when 0/false so every non-LastStand snapshot stays byte-identical.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LastStandStage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool LastStandOnslaught { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LastStandNextStageCounter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LastStandStateCounter { get; set; }
    public int SunCollectedCount { get; set; }
    // r66: per-battle coin counters re-derived by deterministic replay. WalletCoinsAtCapture is
    // informational only (the persisted wallet is never credited by replay). Older snapshots
    // without these fields default to zero and still validate when no coin events happened.
    public int CoinsCollected { get; set; }
    public int LevelCoinsCollected { get; set; }
    public int DiamondsCollected { get; set; }
    public int CoinDropMoneyCount { get; set; }
    public int CoinDropSunBurstCount { get; set; }
    public bool DroppedFirstCoin { get; set; }
    public int WalletCoinsAtCapture { get; set; }
    /// <summary>v1.1.6 V116-saves: logical SimClock tick (used by UI timers) and the chooser
    /// entry SimClock tick. Present on new snapshots; old snapshots fall back to TargetTick.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SimulationClockTick { get; set; }
    /// <summary>v1.1.6 V116-saves: exact MT19937 state and UI/weather counters advanced by
    /// chooser/pause real time. Restored after replay, excluded from the strict digest.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public uint[]? RngState { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RngIndex { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EffectCounter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? OutOfMoneyCounter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StormyState { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StormyStateCounter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RainCounter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChooserEntrySimClockTick { get; set; }
    /// <summary>v1.1.6 V116-saves: FNV-1a 64-bit digest of the complete LevelRuntime gameplay
    /// state at capture (RNG + actors + cards/projectiles/coins/mowers + all mode counters).
    /// Absent/null on pre-v1.1.6 snapshots: those skip this check; every new capture writes it
    /// and replay must reproduce the exact digest or the slot is rejected.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StateDigest { get; set; }
    public List<LevelResumeAction> Actions { get; set; } = new();
    /// <summary>r48: sparse replayable pre-guard (0x514f70) release directives from paused
    /// audible Foley play. Older snapshots without these fields stay valid and empty.</summary>
    public List<FoleyReleaseEvent> FoleyReleases { get; set; } = new();
    /// <summary>r48: pause-ended voices not yet consumed by a same-type request at capture.</summary>
    public List<FoleyPendingRelease> FoleyPending { get; set; } = new();
    /// <summary>r49 / R48A-01: still tick-live, originally audible voices at capture
    /// (Sounded + remaining 100 Hz life + real Playing observation). Replay restores them
    /// as audible playback bodies so a later real pause sees the same candidates/releases
    /// as the uninterrupted run. Older snapshots without this field stay valid and empty.</summary>
    public List<FoleyLiveVoice> FoleyLiveVoices { get; set; } = new();
    /// <summary>r50 / R49A-01: UTC Unix ms when FoleyLiveVoices measured real player progress.
    /// 0 for legacy snapshots (r47/r48/r49); FinishFoleyReplay then uses the tick-implied
    /// migration estimate with no elapsed wall-time advance.</summary>
    public long FoleyCapturedUnixMsec { get; set; }
    /// <summary>r69: immutable Dave script/decision binding captured with the snapshot. Older
    /// payloads have no such property (null) and keep their legacy replay path.</summary>
    public LevelDaveResumeBinding? Dave { get; set; }
    /// <summary>r90: seed-chooser picks already made before Let's Rock, in bank-slot order.
    /// Captured only while Phase == Chooser and restored directly into the bank without replaying
    /// the fly-to-bank flight. Older payloads omit this optional property and default to an empty
    /// list (normal chooser with no picks, Start disabled).</summary>
    public List<string> ChooserSelection { get; set; } = new();
    /// <summary>R149 P49: Imitater chosen target seed id while saving in chooser; empty for
    /// all older snapshots and non-Imitater choosers (omitted so legacy JSON unchanged).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChooserImitaterTargetId { get; set; }
    /// <summary>r109: same-wave spawn stagger interval (100Hz ticks) the captured run used.
    /// Missing/0 in every older payload = legacy same-tick whole-wave spawn (exact old replay).
    /// Omitted from JSON when 0 so legacy recaptures stay byte-identical (golden behaviorHash).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int WaveSpawnStaggerTicks { get; set; }
    /// <summary>r141 review6 F-08 follow-up: true when this snapshot was captured from a runtime
    /// whose Battle transition tick also performed the first full Battle update (BattleTick=1 on
    /// the tick that enters Battle). Missing/false in every older payload = the legacy port
    /// convention where that tick left BattleTick at 0 and the first UpdateBattle ran on the next
    /// Step. Omitted from JSON when false so legacy recaptures stay byte-identical (golden
    /// behaviorHash) and old fixtures keep replaying with their original tick semantics.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool BattleUpdateOnTransitionTick { get; set; }
    /// <summary>R73 review12 W5-R12-DATA-01 / W4-F08-style additive snapshot compatibility:
    /// true = this capture was produced by the live source Board.cpp plants→zombies tick order.
    /// Missing/false in every older payload = legacy dictionary insertion order; old snapshots
    /// replay exactly as recorded (no plants-first reordering, no extra RNG/state divergence).
    /// Omitted from JSON when false so legacy recaptures stay byte-identical (golden hashes).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PlantsFirstTickOrder { get; set; }
    /// <summary>v1.1.6 V116-save: I,Zombie gameplay summary (stage/next counter/score/placed
    /// zombies/brains/selected packet/endless flags). Null for other modes and old snapshots;
    /// null skips the mode-specific compare, new captures require exact equality.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LevelIZombieResume? IZombie { get; set; }
    /// <summary>v1.1.6 V116-save: deterministic Wall-nut Bowling summary (rolling nuts with their
    /// real plant actor handles, conveyor belt counters/last card, belt cards). Captured only
    /// while the WNB board mode is active and omitted (null) for every other mode so legacy
    /// snapshots/JSON stay byte-identical. Older WNB payloads without the field skip the
    /// mode-specific post-replay comparison.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LevelWallnutBowlingResume? WallnutBowling { get; set; }
    /// <summary>v1.2.5 v1125-runtime-state: V2 direct-resume payload. Null on V1 snapshots (those
    /// keep the legacy seed+actions replay path). RuntimeStateJson/ActorStateJson/SceneStateJson
    /// are opaque strings for the codec; the runtime owns the runtime JSON and digest, r163 owns
    /// ActorStateJson, r165 owns SceneStateJson. Omitted from JSON on V1 snapshots so every legacy
    /// payload stays byte-identical.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LevelFullStateSnapshot? FullState { get; set; }
    [JsonIgnore]
    public bool IsFullStateSnapshot => Version >= FullStateVersion && FullState is not null;
}

/// <summary>v1.2.5 v1125-runtime-state: complete-state payload assembled by LevelScene.
/// Field order is part of the persisted format (Schema, Digest, Encoding, RuntimeStateJson,
/// ActorStateJson, SceneStateJson). Digest = LevelRuntime.ComputeResumeStateDigest() at save
/// time (includes the actor-snapshot section); RuntimeStateJson = CaptureFullStateJson();
/// ActorStateJson = ActorSceneBridge.CaptureActorStateJson() (r163, verbatim);
/// SceneStateJson = LevelScene.CaptureSceneResumeStateJson() (r165, verbatim).
/// Encoding = "gzip+base64" when the three state strings were transparently compressed by the
/// runtime's CaptureFullStateSnapshot; RestoreFullStateSnapshot returns decompressed actor/scene
/// JSON and restores the runtime from the decompressed runtime JSON.</summary>
public sealed class LevelFullStateSnapshot
{
    public const int CurrentSchema = 1;
    public int Schema { get; set; } = CurrentSchema;
    public string Digest { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Encoding { get; set; }
    public string RuntimeStateJson { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ActorStateJson { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SceneStateJson { get; set; }
}

/// <summary>v1.1.6 V116-save: I,Zombie gameplay state re-derived by deterministic replay.</summary>
public sealed class LevelIZombieResume
{
    public int Stage { get; set; }
    public int NextStageCounter { get; set; }
    public int Score { get; set; }
    public int ClearedStages { get; set; }
    public int SelectedSlot { get; set; } = -1;
    public int ZombiesPlaced { get; set; }
    public int BrainsEaten { get; set; }
    public int BrainsLeft { get; set; }
    public int PlantsSpawned { get; set; }
    public bool EndlessAwardPending { get; set; }
    public bool ReplayAwardPending { get; set; }
    public bool AwardSpawned { get; set; }
}

/// <summary>v1.1.6 V116-save: Wall-nut Bowling state re-derived by deterministic replay.
/// All values are read-only summaries compared after the replay reaches TargetTick.</summary>
public sealed class LevelWallnutBowlingResume
{
    public int NextNutId { get; set; }
    public int ConveyorCounter { get; set; }
    public int ConveyorBeltCounter { get; set; }
    public string LastCardId { get; set; } = string.Empty;
    public bool StripeVisible { get; set; }
    public List<LevelWallnutBowlingNut> Nuts { get; set; } = new();
    public List<LevelWallnutBowlingCard> Cards { get; set; } = new();
}

/// <summary>One rolling nut: Plant::UpdateBowling animation clock, ground X/Y, row, speed
/// rate (rolled from the shared board RNG at launch), bounce direction and the real P_04 /
/// P_50 / P_51 plant actor handle created by WallnutBowlingMode.TryUseCard.</summary>
public sealed class LevelWallnutBowlingNut
{
    public int Id { get; set; }
    public string CardId { get; set; } = string.Empty;
    public bool Explosive { get; set; }
    public bool Giant { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public int Row { get; set; }
    public int Direction { get; set; }
    public float RateFps { get; set; }
    public float AnimTime { get; set; }
    public int RenderOrder { get; set; }
    public int RenderRow { get; set; }
    public int ActorHandle { get; set; }
    /// <summary>1051 Plant::mLaunchCounter (Plant::UpdateBowling 2472-2498) used for the
    /// collision-count coin reward; part of the deterministic resume comparison.</summary>
    public int LaunchCounter { get; set; }
}

/// <summary>One conveyor belt packet currently in the bank (BattleCardState subset that
/// affects placement/slide/cooldown state; the belt is rebuilt from InitialCards + RNG).</summary>
public sealed class LevelWallnutBowlingCard
{
    public int Slot { get; set; }
    public string CardId { get; set; } = string.Empty;
    public string SeedId { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public int SeedIndex { get; set; }
    public bool FromConveyor { get; set; }
    public bool Active { get; set; }
    public float OffsetX { get; set; }
    public int CooldownTicks { get; set; }
    public int Cost { get; set; }
    public int RechargeTicks { get; set; }
}
