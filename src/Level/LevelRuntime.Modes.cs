using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>Runtime view of one rolling Wall-nut / Explode-o-nut (mode-owned, not a plant actor).</summary>
    public sealed class BowlingNutState
    {
    public int Id;
    public string CardId = string.Empty;
    public bool Explosive;
    /// <summary>v1.0.21 SEED_GIANT_WALLNUT (WALL_NUT_BOWLING_2): speed x2, anim rate 6..10,
    /// damage 1800 bypassing armor, no hit bounce (1051 Plant.cpp 2368-2372/2424-2427/2483).</summary>
    public bool Giant;
    public float X;
    public float Y;
    public int Row;
    /// <summary>0 = no vertical state yet; -1 = BOWLING_UP; +1 = BOWLING_DOWN.</summary>
    public int Direction;
    public float RateFps;
    public float AnimTime;
    /// <summary>Original Plant::mRenderOrder (CalcRenderOrder; bowing layer PROJECTILE) and its
    /// row field. Source DOWN recomputes BEFORE mRow++, UP after mRow--. Presentation z/tie
    /// follows RenderOrder, not the live collider Row.</summary>
    public int RenderOrder;
    public int RenderRow;
    /// <summary>v1.1.3 v113-bowlingplants: real Plant actor handle (P_04 WALL_NUT / P_50
    /// EXPLODE_O_NUT / P_51 GIANT_WALLNUT). 0 only when the bridge cannot spawn actors.</summary>
    public int ActorHandle;
    /// <summary>1051 Plant::mLaunchCounter (+0x?) as used by Plant::UpdateBowling 2472-2498:
    /// incremented once per zombie collision of a plain SEED_WALLNUT; the collision count
    /// selects the coin payout (2=1 silver, 3=2 silver, 4=3 silver, 5+=1 gold). Stored per
    /// nut and validated in the WNB resume replay like every other rolling-nut field.</summary>
    public int LaunchCounter;
}

/// <summary>
/// Generic rule/conveyor runtime. The JSON fields isMinigame/minigameMode/conveyorMode select
/// these implementations; no level id/ordinal is consulted here. Adventure semantics
/// (progression, reward, save) remain unchanged for every variant.
/// </summary>
public sealed partial class LevelRuntime
{
    private CardCatalog _cardCatalog = null!;
    private Node2D? _entityLayerForFx;
    private IBoardMode _boardMode = null!;
    private ConveyorBeltRuntime? _conveyor;
    private int _nextBowlingNutId = 1;
    private bool _bowlingLineVisible;

    public bool IsConveyorActive => _conveyor != null;
    public bool WallnutBowlingActive => _boardMode is WallnutBowlingMode;
    /// <summary>Little Trouble rules are active (JSON minigameMode=little_trouble).</summary>
    public bool LittleTroubleActive => _boardMode is LittleTroubleMode;
    /// <summary>Runtime mScaleZombie every on-board/preview zombie gets in this level (1 = none).</summary>
    public float ActiveZombieScale => LittleTroubleActive && Plan.LittleTrouble is { } lt ? lt.ZombieScale : 1f;
    /// <summary>Runtime integer health divisor (body/helmet/shield; 1 = none).</summary>
    public int ActiveZombieHealthDivisor => LittleTroubleActive && Plan.LittleTrouble is { } lt ? lt.HealthDivisor : 1;
    // v1.0.21: Board.cpp 5504-5507 also uses the fixed 750 tick inter-wave countdown for
    // LAST_STAND. (Same data-driven value as LittleTrouble; reuse the existing read site.)
    public int LittleTroubleInterWaveCountdownTicks => LittleTroubleActive && Plan.LittleTrouble is { } lt
        ? lt.InterWaveCountdownTicks
        : IsLastStandMode ? Definition.LastStand!.InterWaveCountdownTicks : 0;

    /// <summary>Single spawn choke point for every on-board/preview zombie request: applies the
    /// data-resolved LittleTrouble runtime scale/health/pitch options. Plants never pass here.</summary>
    private ActorSceneHandle SpawnZombieActor(ActorSpawnRequest request)
    {
        if (LittleTroubleActive && Plan.LittleTrouble is { } lt)
        {
            request = request with
            {
                ZombieScale = lt.ZombieScale,
                ZombieHealthDivisor = lt.HealthDivisor,
                GroanPitchMin = lt.GroanPitchMin,
                GroanPitchMax = lt.GroanPitchMax,
            };
        }
        return Bridge.Spawn(request);
    }
    /// <summary>
    /// 原版 Challenge::mShowBowlingLine：背景红线是静态车道界线，不是种植预览。
    /// 冒险入口（data showStripeFromIntro）在 StartLevelIntro 即置 true；任何 bowling 进入 Battle 时置 true。
    /// </summary>
    public bool BowlingStripeVisible => _bowlingLineVisible && WallnutBowlingActive;
    /// <summary>Rolling nut animation range from the mode's data-selected layer (Wallnut _ground: 43..55).</summary>
    public int BowlingRollFrameStart => _boardMode is WallnutBowlingMode b ? b.RollFrameStart : 0;
    public int BowlingRollFrameCount => _boardMode is WallnutBowlingMode b ? b.RollFrameCount : 0;
    /// <summary>Standard SeedBank frame/sun counter is replaced by the mode HUD when false.</summary>
    public bool UsesStandardSeedBankHud => _conveyor == null && _boardMode.UsesStandardSeedBankHud;
    public bool UsesSunCounter => _conveyor == null && _boardMode.UsesSunCounter;
    public bool UsesSkySun => _conveyor == null && _boardMode.UsesSkySun;
    public bool UsesSeedChooser => _conveyor == null && _boardMode.UsesSeedChooser;
    public int ConveyorBeltFrame => _conveyor?.BeltFrame ?? 0;
    /// <summary>r141 diagnostic: current conveyor spawn countdown (mConveyorBeltCounter).</summary>
    public int ConveyorCounter => _conveyor?.Counter ?? 0;
    // v1.1.6 V116-save WNB summary: raw belt clock (the slide cadence uses _beltCounter %
    // SlideTicksPerPixel) and the last spawned card id (half-weight rule for the next pick).
    public int ConveyorBeltCounter => _conveyor?.BeltCounterRaw ?? 0;
    public string ConveyorLastCardId => _conveyor?.LastCardIdRaw ?? string.Empty;
    public int ConveyorCapacity => _conveyor?.Capacity ?? 0;
    public LevelWallnutBowlingDefinition WallnutBowlingConfig =>
        Definition.WallnutBowling ?? new LevelWallnutBowlingDefinition();

    public IReadOnlyList<BowlingNutState> BowlingNuts =>
        _boardMode is WallnutBowlingMode bowling ? bowling.Nuts : Array.Empty<BowlingNutState>();

    /// <summary>v1.1.3 v113-bowlingplants selftest hook (no gameplay use): append a WNB card
    /// (WALL_NUT / EXPLODE_O_NUT / GIANT_WALLNUT) to the belt exactly as the conveyor does.</summary>
    public bool WallnutBowlingGrantCardForTest(string cardId) =>
        _boardMode is WallnutBowlingMode bowling && bowling.GrantCardForTest(cardId);

    /// <summary>
    /// r113: right edge of the actually visible stage in stage-world X, pushed by LevelScene from
    /// the real viewport + stage camera/board shift. Default 800 = the original 4:3 cull (headless
    /// or Core callers that never sync a viewport keep the legacy behaviour). Only the Wall-nut
    /// Bowling despawn gate reads it; zombie/mower/projectile bounds are separate and untouched.
    /// </summary>
    public float BowlingVisibleWorldRight { get; set; } = BowlingRules.LegacyDespawnRight;

    /// <summary>r113: effective rolling-nut cull X (4:3 -> 800; wide -> visible world right + NutRadius).</summary>
    public float BowlingDespawnRight => BowlingRules.DespawnRight(BowlingVisibleWorldRight);

    /// <summary>
    /// r118: real visible stage-world X window for the plant projectile despawn gate, pushed by
    /// LevelScene.SyncWidescreenStageBounds() (same viewport + StageCamera + BoardShift derivation
    /// as BowlingVisibleWorldRight). Defaults to the original 4:3 contract [0,800] for headless /
    /// Core callers that never sync a viewport. Only LevelRuntime.UpdateProjectiles reads it.
    /// </summary>
    public float ProjectileVisibleWorldLeft { get; set; }
    public float ProjectileVisibleWorldRight { get; set; } = ProjectileCollision.WideBoardWidth;

    /// <summary>r118: effective window; 4:3 -> original (0,800); 16:9 @1066 logical -> (-133, 983).</summary>
    public ProjectileDespawnWindow ProjectileWindow =>
        ProjectileDespawnWindow.ForVisibleStage(ProjectileVisibleWorldLeft, ProjectileVisibleWorldRight);

    private void InitializeModes()
    {
        _cardCatalog = CardCatalog.LoadEmbedded(Data);
        _conveyor = Plan.ConveyorMode.Length > 0 && Definition.Conveyor is { Enabled: true } config
            ? new ConveyorBeltRuntime(this, config)
            : null;
        _boardMode = Plan.MinigameMode switch
        {
            "wallnut_bowling" => new WallnutBowlingMode(this),
            "whack_a_zombie" => new WhackAZombieMode(this),
            "little_trouble" => new LittleTroubleMode(this),
            "scary_potter" => new ScaryPotterMode(this),
            "izombie" => new IZombieMode(this),
            "beghouled" => new BeghouledMode(this),
            "raining_seeds" => new RainingSeedsMode(this),
            "seeing_stars" => new SeeingStarsMode(this),
            "slot_machine" => new SlotMachineMode(this),
            _ => new AdventureMode(this),
        };
        GD.Print($"LEVEL mode board={_boardMode.Id} isMinigame={Plan.IsMinigame} " +
                 $"conveyor={Plan.ConveyorMode} free={_conveyor?.IsFree}");
        // CutScene::StartLevelIntro sets mShowBowlingLine for the adventure bowling entry
        // (data showStripeFromIntro); challenge entries only set it at StartBattle below.
        _bowlingLineVisible = WallnutBowlingActive && WallnutBowlingConfig.ShowStripe &&
                             WallnutBowlingConfig.ShowStripeFromIntro;
    }

    private void InitializeModeBattle()
    {
        // Challenge::StartLevel: every Wall-nut Bowling variant shows the lane stripe
        // from the first Battle frame on, even when the intro did not show it.
        if (WallnutBowlingActive && WallnutBowlingConfig.ShowStripe)
            _bowlingLineVisible = true;
        _boardMode.InitializeBattle();
        _conveyor?.InitializeBattle();
        ApplyBobsledBonanzaIce(); // Challenge::StartLevel 206-216
        InitializeBossBattle();
    }

    private void TickModeBattle()
    {
        _boardMode.Tick();
    }

    /// <summary>
    /// r141 review F-03: Board::Update runs UpdateGame(UpdateZombieSpawning)→UpdateFog→
    /// Challenge::Update(UpdateStormyNight→UpdateRain→UpdateConveyorBelt 1377-1405).
    /// Conveyor therefore ticks after UpdateWaves/ice/fog (not before UpdateWaves).
    /// Called from Step after the Challenge stormy+rain tick; transition-tick convention:
    /// the first UpdateBattle (BattleTick1) is the first tick to tick the belt/countdown, so
    /// wave0 and the first belt card still coincide at BattleTick200 as in the first-time data.
    /// </summary>
    private void TickConveyorAfterWaves()
    {
        _conveyor?.Tick();
        // v1.0.21 SLOT_MACHINE Challenge::Update -> UpdateSlotMachine: after UpdateWaves/Fog,
        // before the next tick's GameObjects pass. The slot runtime owns all reels/payouts.
        if (SlotMachineActive)
            TickSlotMachineAfterWaves();
    }

    private interface IBoardMode
    {
        string Id { get; }
        bool UsesStandardSeedBankHud { get; }
        bool UsesSunCounter { get; }
        bool UsesSkySun { get; }
        bool UsesMowers { get; }
        bool UsesSeedChooser { get; }
        void InitializeBattle();
        void Tick();
        bool CanUseCard(int slot, int gridX, int gridY);
        bool TryUseCard(int slot, int gridX, int gridY);
        bool IsCellAllowed(int gridX, int gridY);
    }

    /// <summary>Default adventure board rules (used by ordinary levels and by conveyor plant levels).</summary>
    private sealed class AdventureMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public AdventureMode(LevelRuntime host) => _host = host;
        public string Id => "adventure";
        public bool UsesStandardSeedBankHud => true;
        public bool UsesSunCounter => true;
        // Generic level data: Plan.SkySunEnabled defaults from terrain (night=false) and can
        // be overridden by level JSON. No level id/ordinal is consulted.
        public bool UsesSkySun => _host.Plan.SkySunEnabled;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => true;
        public void InitializeBattle() { }
        public void Tick() { }
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>
    /// Little Trouble board (3-5 and any JSON level selecting isMinigame + minigameMode=little_trouble
    /// + littleTrouble.enabled). Plant/card semantics are the ordinary conveyor-plant rules
    /// (generic AdventureMode.CanPlant/TryPlant); the mode owns no new art/HUD. Its original
    /// differences are data: conveyor seed bank (no chooser/sky sun), zombie mScaleZombie=.5 +
    /// health/4 on every spawn (LevelRuntime.ZombieSpawnScale/HealthDivisor), fixed 750-tick
    /// inter-wave countdown (LevelRuntime.Waves), 30-wave x4 budgets, preview capacity 15 /
    /// ±25 jitter and 1/4 loot chance.
    /// </summary>
    private sealed class LittleTroubleMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public LittleTroubleMode(LevelRuntime host) => _host = host;
        public string Id => "little_trouble";
        public bool UsesStandardSeedBankHud => false;
        public bool UsesSunCounter => false;
        public bool UsesSkySun => false;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => false;
        public void InitializeBattle() { }
        public void Tick() { }
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>
    /// v1.0.28 I,Zombie board (minigameMode=izombie): 5 brains, zombie seed packets with no
    /// recharge, 150 starting sun, no mowers/chooser/sky sun/waves. All rules live in
    /// LevelRuntime.IZombie.cs; LevelScene draws the zombie packet HUD and brains.
    /// </summary>
    private sealed class IZombieMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public IZombieMode(LevelRuntime host) => _host = host;
        public string Id => "izombie";
        public bool UsesStandardSeedBankHud => true;
        public bool UsesSunCounter => true;
        public bool UsesSkySun => false;
        public bool UsesMowers => false;
        public bool UsesSeedChooser => false;
        public void InitializeBattle() => _host.InitializeIZombieBattle();
        public void Tick() => _host.TickIZombie();
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => false;
        public bool TryUseCard(int slot, int gridX, int gridY) => false;
    }

    /// <summary>
    /// r141 4-5 Scary Potter / Vasebreaker board (minigameMode=scary_potter + scaryPotter.enabled).
    /// Fixed CHERRYBOMB packet lives in the hidden seed bank (mY stays -87 because mSunMoney is 0),
    /// no chooser/sky sun/waves; pot/mallet/stage rules live in LevelRuntime.ScaryPotter.cs.
    /// </summary>
    private sealed class ScaryPotterMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public ScaryPotterMode(LevelRuntime host) => _host = host;
        public string Id => "scary_potter";
        public bool UsesStandardSeedBankHud => false;
        public bool UsesSunCounter => false;
        public bool UsesSkySun => false;
        // R165: Board::InitLawnMowers 1624-1634 gives mowers only to adventure 4-5 (mLevel==35).
        // Every standalone Puzzle Vasebreaker level (SP1..9 + ENDLESS) has no mowers at all.
        public bool UsesMowers => !_host.IsVasebreakerPuzzleMode;
        public bool UsesSeedChooser => false;
        public void InitializeBattle() => _host.InitializeScaryPotterBattle();
        public void Tick() => _host.TickScaryPotter();
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>
    /// Generic whack_a_zombie board (2-5 and any JSON level selecting isMinigame +
    /// minigameMode=whack_a_zombie + whackAZombie.enabled). Fixed seed cards from plan.Cards,
    /// no sky sun, no chooser; all spawning/graves/hammer work is in LevelRuntime.Whack.cs.
    /// </summary>
    private sealed class WhackAZombieMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public WhackAZombieMode(LevelRuntime host) => _host = host;
        public string Id => "whack_a_zombie";
        public bool UsesStandardSeedBankHud => true;
        public bool UsesSunCounter => true;
        public bool UsesSkySun => false;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => false;
        public void InitializeBattle() => _host.InitializeWhackBattle();
        public void Tick() => _host.TickWhackBattle();
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>
    /// Wall-nut Bowling rules: only conveyor ammo is used; a card placed on an allowed column
    /// becomes a rolling nut (not a plant actor). 1-5 uses this variant; any level selecting
    /// isMinigame/minigameMode=wallnut_bowling gets identical rules.
    /// </summary>
    private sealed class WallnutBowlingMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        private readonly LevelWallnutBowlingDefinition _config;
        public readonly List<BowlingNutState> Nuts = new();
        // Data-selected roll layer: original Reanimation::SetFramesForLayer("_ground") uses
        // the global timeline frames where that track is visible (f >= 0). For Wallnut.json
        // that is 43..55 (13 frames) and the _ground track X is the per-frame roll displacement.
        private readonly float[]? _groundX;
        private readonly int _rollFrameStart;
        private readonly int _rollFrameCount;
        private readonly int _rollFrameEnd;
        private static readonly HashSet<string> BowlingCards = new(StringComparer.OrdinalIgnoreCase)
        {
            "WALL_NUT", "EXPLODE_O_NUT", "GIANT_WALLNUT",
        };

        public WallnutBowlingMode(LevelRuntime host)
        {
            _host = host;
            _config = host.WallnutBowlingConfig;
            var rollDefinition = host.Assets.Reanim(_config.RollReanim);
            if (rollDefinition?.FindTrack(_config.RollLayer) is { } track)
            {
                var first = -1;
                var last = -1;
                var limit = Math.Min(track.Frames.Length, rollDefinition.TimelineFrames);
                for (var i = 0; i < limit; i++)
                {
                    if (track.Frames[i].F < 0f)
                        continue;
                    if (first < 0)
                        first = i;
                    last = i;
                }
                if (first >= 0)
                {
                    _rollFrameStart = first;
                    _rollFrameEnd = last;
                    _rollFrameCount = last - first + 1;
                    _groundX = new float[_rollFrameCount];
                    for (var i = 0; i < _rollFrameCount; i++)
                        _groundX[i] = track.Frames[first + i].X;
                }
            }
            if (_rollFrameCount < 2)
                GD.PushWarning($"LEVEL bowling roll layer '{_config.RollLayer}' missing in '{_config.RollReanim}'; " +
                               "using the measured Wallnut _ground fallback");
            else
                GD.Print($"LEVEL bowling roll layer={_config.RollLayer} frames={_rollFrameStart}..{_rollFrameEnd} " +
                         $"count={_rollFrameCount} rate={_config.MinAnimRate}..{_config.MaxAnimRate}");
        }

        public string Id => "wallnut_bowling";
        public int RollFrameStart => _rollFrameCount > 1 ? _rollFrameStart : 43;
        public int RollFrameCount => _rollFrameCount > 1 ? _rollFrameCount : 13;
        public bool UsesStandardSeedBankHud => false;
        public bool UsesSunCounter => false;
        public bool UsesSkySun => false;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => false;

        public void InitializeBattle() => Nuts.Clear();

        public bool IsCellAllowed(int gridX, int gridY)
        {
            if (_config.AllowedColumns is { Count: > 0 } && !_config.AllowedColumns.Contains(gridX))
                return false;
            return true;
        }

        /// <summary>v1.1.3 selftest helper: append a WNB card with the same BattleCardState shape
        /// as ConveyorBeltRuntime.AddCard (explode/giant cards are not in the 1-5 85/15 pool).</summary>
        public bool GrantCardForTest(string cardId)
        {
            if (_host.Phase != LevelPhase.Battle || _host._battleCards.Count >= 10) return false;
            if (!_host._cardCatalog.TryGet(cardId, out var identity)) return false;
            var n = _host._battleCards.Count;
            _host._battleCards.Add(new BattleCardState
            {
                Slot = n,
                CardId = identity.Id,
                SeedId = identity.Id,
                SeedIndex = identity.SeedIndex,
                ActorId = identity.ActorId,
                Cost = 0,
                RechargeTicks = 0,
                CooldownTicks = 0,
                ShowPrice = false,
                FromConveyor = true,
                OffsetX = 60f * n,
            });
            return true;
        }

        public bool CanUseCard(int slot, int gridX, int gridY)
        {
            if (_host.Phase != LevelPhase.Battle || slot < 0 || slot >= _host._battleCards.Count)
                return false;
            if (gridX < 0 || gridX >= BoardGeometry.Columns || gridY < 0 || gridY >= _host.Plan.Rows)
                return false;
            if (!IsCellAllowed(gridX, gridY))
                return false;
            var card = _host._battleCards[slot];
            if (!card.Active || card.CooldownTicks > 0 || !BowlingCards.Contains(card.CardId))
                return false;
            // r80: generic paid-card gate uses Board::CanTakeSunMoney semantics (banked + flight).
            return _host.SpendableSun >= card.Cost;
        }

        public bool TryUseCard(int slot, int gridX, int gridY)
        {
            if (!CanUseCard(slot, gridX, gridY))
                return false;
            var card = _host._battleCards[slot];
            var rowY = BoardGeometry.GridToPixelY(0, gridY, _host.Plan.Terrain);
            var explosive = string.Equals(card.CardId, "EXPLODE_O_NUT", StringComparison.OrdinalIgnoreCase);
            var giant = string.Equals(card.CardId, "GIANT_WALLNUT", StringComparison.OrdinalIgnoreCase);
            // PlantInitialize: mAnimRate = RandRangeFloat(12.0, 18.0): Sexy RandRangeFloat is
            // RandRangeInt(min*100, max*100)/100, i.e. inclusive 0.01 steps 12.00..18.00.
            // 1051 Plant.cpp:176-179: GIANT_WALLNUT instead rolls RandRangeFloat(6.0, 10.0).
            var minRate = giant ? 6f : Math.Min(_config.MinAnimRate, _config.MaxAnimRate);
            var maxRate = giant ? 10f : Math.Max(_config.MinAnimRate, _config.MaxAnimRate);
            var rateSteps = Math.Max(0, (int)MathF.Round((maxRate - minRate) * 100f));
            var rate = minRate + _host.NextRandom(rateSteps + 1) * 0.01f;
            var nut = new BowlingNutState
            {
                Id = _host._nextBowlingNutId++,
                CardId = card.CardId,
                Explosive = explosive,
                Giant = giant,
                X = BoardGeometry.GridToPixelX(gridX),
                Y = rowY,
                Row = gridY,
                Direction = 0,
                RateFps = rate,
                AnimTime = 0f,
            };
            nut.RenderOrder = BowlingRules.CalcRenderOrder(nut.Row, (int)nut.X);
            nut.RenderRow = nut.Row;
            // v1.1.3 v113-bowlingplants: every WNB nut is a real 1051 Plant entity. P_04 is the
            // existing WALL_NUT actor; EXPLODE_O_NUT / GIANT_WALLNUT are the appended P_50/P_51
            // (1051 gPlantDefs 74-75, seed order 49/50). The mode keeps its validated rolling
            // visuals; the plant actor supplies the unified plant list / target / Vault rules.
            var plantActorId = explosive ? "P_50" : giant ? "P_51" : "P_04";
            var plantHandle = _host.Bridge.Spawn(new ActorSpawnRequest(plantActorId, nut.X, nut.Y,
                gridY, true, false, string.Empty, Array.Empty<string>()));
            nut.ActorHandle = plantHandle.Id;
            if (nut.ActorHandle != 0 && _host.Bridge is ActorSceneBridge nutScene)
            {
                if (nutScene.TryGetActorState(nut.ActorHandle) is { } nutState)
                {
                    nutState.X = nut.X;
                    nutState.Y = nut.Y;
                    nutState.Row = gridY;
                    nutState.HideGroundShadow = true;
                }
                // The scene keeps drawing the validated rolling ReanimPlayer (_bowlingNutNodes);
                // hide the plant actor's own sprite/shadow so nothing is drawn twice.
                nutScene.SetActorPresentationVisible(nut.ActorHandle, false);
            }
            Nuts.Add(nut);
            _host._selectedCard = -1;
            _host.RemoveBattleCardAt(slot);
            _host._plantsPlaced++;
            if (!_host.ResumeAudioSilent) _host.Audio.PlaySfx("bowling.ogg", -4f);
            _host.LogResumeAction("plant", a: slot, b: gridX, c: gridY);
            GD.Print($"LEVEL bowling launch card={card.CardId} grid=({gridX},{gridY}) " +
                     $"x={nut.X:F1} y={nut.Y:F1} row={nut.Row} rate={nut.RateFps:F2} " +
                     $"plantActor={plantActorId} handle={nut.ActorHandle}");
            return true;
        }

        public void Tick()
        {
            if (_host.Phase != LevelPhase.Battle || Nuts.Count == 0)
                return;
            var combat = _host.Bridge as IActorCombatBridge;
            var scene = _host.Bridge as ActorSceneBridge;
            var rows = _host.Plan.Rows;
            for (var i = Nuts.Count - 1; i >= 0; i--)
            {
                var nut = Nuts[i];
                // v1.1.3 v113-bowlingplants: the nut is a real Plant actor. If it was removed
                // externally (shovel / Die), drop the mode nut + its rolling visual too.
                if (nut.ActorHandle != 0 &&
                    (scene == null || scene.TryGetActorState(nut.ActorHandle) is not { IsAlive: true }))
                {
                    Nuts.RemoveAt(i);
                    continue;
                }
                // Plant::Update -> UpdateBowling: X root motion from _ground, then the
                // UP/DOWN Y interpolation. Reanimation::Update advances the clock afterwards.
                // 1051 Plant.cpp:2368-2372: GIANT_WALLNUT multiplies the _ground velocity by 2.
                nut.X = BowlingRules.AdvanceNutMx((int)nut.X, SampleGroundVelocity(nut) * (nut.Giant ? 2f : 1f));
                AdvanceRollClock(nut);
                // r113: 4:3 keeps the original X>800 cull; wide screens use the real visible world
                // right edge + nut radius so the whole nut has left the screen before it is removed.
                if (nut.X > _host.BowlingDespawnRight)
                {
                    // Plant::UpdateBowling 2392-2393: X>800 -> Die() removes the plant actor too.
                    KillNutPlantActor(nut);
                    Nuts.RemoveAt(i);
                    continue;
                }
                if (nut.Direction < 0)
                    nut.Y -= 2f;
                else if (nut.Direction > 0)
                    nut.Y += 2f;

                // Original UpdateBowling early return: while GridToPixelY(0,mRow)-mY is
                // outside [-2,2] there is no target query, no boundary flip and no row
                // advance. The nut only interpolates Y toward its already chosen Row.
                var rowY = BoardGeometry.GridToPixelY(0, nut.Row, _host.Plan.Terrain);
                // Keep the real plant actor's X/Y/Row equal to the rolling nut state so the
                // unified plant list (FindPlantTarget / CanTargetPlant) sees current geometry.
                SyncNutPlantState(scene, nut);
                if (!BowlingRules.IsRowAligned(rowY, nut.Y))
                    continue;

                var dir = nut.Direction;
                var newDir = BowlingRules.DirectionAfterBoundary(dir, nut.Row, rows);
                var zombie = combat == null ? null : FindTargetZombie(combat, nut);
                if (zombie is { } target)
                {
                    if (nut.Explosive)
                    {
                        var cx = nut.X + 40f;
                        var cy = nut.Y + 40f;
                        // Plant::UpdateBowling EXPLODE_O_NUT: PlayFoley(FOLEY_CHERRYBOMB 0x37) THEN
                        // PlaySample(SOUND_BOWLINGIMPACT2). r45: cherrybomb is a shared-RNG Foley
                        // cue and still runs muted during replay; bowlingimpact2 stays a gated
                        // private PlaySample (non-Foley, no board draw).
                        _host.Audio.PlayCue("cherrybomb");
                        if (!_host.ResumeAudioSilent) _host.Audio.PlaySfx("bowlingimpact2.ogg", -4f);
                        combat!.ApplyAreaDamage(new AreaDamageSpec(cx, cy, 90f, nut.Row, 1, 1800,
                            DamageKind.Explosion, DamageFlags.Burn)); // original burn=true → Zombie::ApplyBurn
                        if (_host._entityLayerForFx is { } fxLayer && _host.Bridge is IActorHost actorHost)
                        {
                            ExplosionFx.SpawnPowie(fxLayer, cx, cy, _host.Assets.ReanimLibrary,
                                actorHost, unchecked((uint)(nut.Id * 2654435761u) ^ (uint)_host.Tick));
                        }
                        // v1.0.27 A02 / 1051 Plant.cpp 2429-2434: Powie particle ->
                        // ShakeBoard(3,-4) -> Die. The port previously removed the nut
                        // without ever starting the screen shake.
                        _host.RequestScreenShake(3, -4, ScreenShakeRules.DefaultDurationTicks);
                        _host.Report(new ActorSceneEvent("bowling_explode", nut.Id, 90, string.Empty));
                        GD.Print($"LEVEL bowling explode x={cx:F1} y={cy:F1} row={nut.Row}");
                        // Plant::Die() after the Powie particle: remove the plant actor as well.
                        KillNutPlantActor(nut);
                        Nuts.RemoveAt(i);
                        continue;
                    }

                    // FOLEY_BOWLINGIMPACT (0x14, pitchRange -3, Rand(1)) -> shared board RNG, muted on replay.
                    _host.Audio.PlayCue("bowlingimpact");
                    // v1.0.27 A03 / 1051 Plant.cpp 2439-2440: FOLEY_BOWLINGIMPACT ->
                    // ShakeBoard(1,-2) -> armor/body damage. One request per hit; last
                    // ShakeBoard call wins (same Board fields as the source).
                    _host.RequestScreenShake(1, -2, ScreenShakeRules.DefaultDurationTicks);
                    var snapshot = target;
                    // Original Plant::UpdateBowling 2424-2452 branch order, from the PRE-HIT
                    // active armor classes: giant; DOOR shield once the nut is no longer
                    // NOTREADY -> full 1800; any other shield -> TakeShieldDamage(400), overflow
                    // discarded; helmet -> TakeHelmDamage(900) after its impact cue; else 1800.
                    var route = BowlingRules.SelectImpact(nut.Giant, dir,
                        snapshot.HasShield ? snapshot.ShieldType : ArmorFoley.ShieldNone,
                        snapshot.HasHelmet ? snapshot.HelmetType : ArmorFoley.HelmetNone);
                    if (route == BowlingImpactRoute.ShieldOnly)
                    {
                        var absorbed = combat!.ApplyShieldOnlyDamage(snapshot.Handle, BowlingRules.ShieldDamage);
                        GD.Print($"LEVEL bowling shield-only handle={snapshot.Handle} absorbed={absorbed} " +
                                 $"shieldLeft={Math.Max(0, snapshot.ShieldHealth - absorbed)} body={snapshot.Health}");
                    }
                    else if (route == BowlingImpactRoute.HelmetOnly)
                    {
                        // v1.3.0 1051 Plant::UpdateBowling 2454-2466 helmet branch: after FOLEY_BOWLINGIMPACT
                        // only PAIL plays FOLEY_SHIELD_HIT and only TRAFFIC_CONE plays FOLEY_PLASTIC_HIT
                        // (Football, Digger and other helmets are silent here) BEFORE TakeHelmDamage(900,0).
                        // This subset is NOT Projectile::PlayImpactSound's helmet table. Classify by
                        // original mHelmType, never by HelmetMaxHealth.
                        var helmetCue = ArmorFoley.BowlingHelmetImpactCue(snapshot.HelmetType);
                        // FOLEY_PLASTIC_HIT / FOLEY_SHIELD_HIT after the impact cue, also on replay.
                        if (helmetCue is not null)
                            _host.Audio.PlayCue(helmetCue);
                        var absorbed = combat!.ApplyHelmetOnlyDamage(snapshot.Handle, BowlingRules.HelmetDamage);
                        GD.Print($"LEVEL bowling helmet-hit handle={snapshot.Handle} absorbed={absorbed} " +
                                 $"helmetLeft={Math.Max(0, snapshot.HelmetHealth - absorbed)}");
                    }
                    else
                    {
                        combat!.ApplyDamageToActor(snapshot.Handle, BowlingRules.FullDamage, DamageKind.Normal);
                        GD.Print($"LEVEL bowling hit handle={snapshot.Handle} damage={BowlingRules.FullDamage} kind=Normal");
                    }
                    // 1051 Plant::UpdateBowling 2472-2498 (SN_PLANT_UPDATE_BOWLING 0x462CE0): after the
                    // armor/body damage resolution and BEFORE the hit-direction/bounce Rand(2), only a
                    // plain SEED_WALLNUT (not EXPLODE_O_NUT / GIANT_WALLNUT) increments mLaunchCounter
                    // once per collision. Allowed when the run is not first-time Adventure or the
                    // player's saved level is > 10: WNB/WNB2 minigames and an AdventureFinished 1-5
                    // replay qualify; a first-time Adventure 1-5 (saved level 5) does not. The coin
                    // centre is the source int aPosX=mX+mWidth/2, aPosY=mY+mHeight/2 (80x80 plant).
                    if (!nut.Explosive && !nut.Giant &&
                        string.Equals(nut.CardId, "WALL_NUT", StringComparison.OrdinalIgnoreCase) &&
                        (!_host.IsFirstTimeAdventureMode || _host.Definition.Index > 10))
                    {
                        nut.LaunchCounter++;
                        var posX = (int)nut.X + 40;
                        var posY = (int)nut.Y + 40;
                        if (nut.LaunchCounter == 2)
                        {
                            _host.Audio.PlayCue("spawn_sun");
                            _host.AddCoin(CoinKind.Silver, posX, posY, CoinSpawnMotion.Coin);
                        }
                        else if (nut.LaunchCounter == 3)
                        {
                            _host.Audio.PlayCue("spawn_sun");
                            _host.AddCoin(CoinKind.Silver, posX - 5, posY, CoinSpawnMotion.Coin);
                            _host.AddCoin(CoinKind.Silver, posX + 5, posY, CoinSpawnMotion.Coin);
                        }
                        else if (nut.LaunchCounter == 4)
                        {
                            _host.Audio.PlayCue("spawn_sun");
                            _host.AddCoin(CoinKind.Silver, posX - 10, posY, CoinSpawnMotion.Coin);
                            _host.AddCoin(CoinKind.Silver, posX, posY, CoinSpawnMotion.Coin);
                            _host.AddCoin(CoinKind.Silver, posX + 10, posY, CoinSpawnMotion.Coin);
                        }
                        else if (nut.LaunchCounter >= 5)
                        {
                            _host.Audio.PlayCue("spawn_sun");
                            _host.AddCoin(CoinKind.Gold, posX, posY, CoinSpawnMotion.Coin);
                        }
                        GD.Print($"LEVEL bowling coin nut={nut.Id} counter={nut.LaunchCounter} " +
                                 $"center=({posX},{posY}) row={nut.Row} handle={snapshot.Handle}");
                    }

                    // Hit reversal reads the PRE-HIT state and row. Rand(2) is consumed only
                    // on the interior NOTREADY branch, exactly like original UpdateBowling;
                    // Sexy::Rand(2)==0 chooses DOWN(+1), ==1 chooses UP(-1).
                    // 1051 Plant.cpp:2483: a GIANT_WALLNUT skips the entire hit-bounce block
                    // (no row/direction change and no Rand(2) draw); only the boundary flip
                    // computed above still applies to it.
                    if (!nut.Giant)
                        newDir = dir == 0 && nut.Row > 0 && nut.Row < rows - 1
                            ? BowlingRules.DirectionAfterHit(dir, nut.Row, rows, _host.NextRandom(2))
                            : BowlingRules.DirectionAfterHit(dir, nut.Row, rows, 0);
                }

                // Post-update: UP decrements Row, DOWN increments Row and records Direction;
                // NOTREADY (0) leaves both untouched. Boundary reversal for an aligned no-hit
                // tick was already folded into newDir above.
                if (newDir < 0)
                {
                    nut.Direction = -1;
                    nut.Row--;
                    // Plant.cpp:2500-2505: UP decrements first, THEN CalcRenderOrder.
                    nut.RenderOrder = BowlingRules.CalcRenderOrder(nut.Row, (int)nut.X);
                    nut.RenderRow = nut.Row;
                }
                else if (newDir > 0)
                {
                    nut.Direction = 1;
                    // Plant.cpp:2506-2510: source DOWN calls CalcRenderOrder BEFORE mRow++.
                    nut.RenderOrder = BowlingRules.CalcRenderOrder(nut.Row, (int)nut.X);
                    nut.RenderRow = nut.Row;
                    nut.Row++;
                }
                // Row may have changed (UP/DOWN): mirror the final X/Y/Row into the plant actor.
                SyncNutPlantState(scene, nut);
            }
        }

        /// <summary>v1.1.3 v113-bowlingplants: mirror the rolling nut geometry into the real
        /// Plant actor (the actor itself is hidden; the mode keeps the validated ReanimPlayer
        /// rolling visual and shadow).</summary>
        private static void SyncNutPlantState(ActorSceneBridge? scene, BowlingNutState nut)
        {
            if (scene == null || nut.ActorHandle == 0) return;
            if (scene.TryGetActorState(nut.ActorHandle) is not { } state) return;
            state.X = nut.X;
            state.Y = nut.Y;
            state.Row = nut.Row;
            state.HideGroundShadow = true;
        }

        /// <summary>Plant::Die / UpdateBowling X>800 / explode: remove the real plant actor.
        /// DamageKind.Shovel is the port's plant-removal route (same as TryUseShovelAt).</summary>
        private void KillNutPlantActor(BowlingNutState nut)
        {
            if (nut.ActorHandle == 0) return;
            if (_host.Bridge is IActorCombatBridge combat)
                combat.ApplyDamageToActor(nut.ActorHandle, 1_000_000, DamageKind.Shovel);
        }

        /// <summary>
        /// Reanimation::GetTrackVelocity(layer): integer frame pair at the current normalized
        /// clock, X[next] - X[cur], times 0.01 * mAnimRate. _rollFrameCount is the layer's
        /// global frame count (13 for Wallnut _ground 43..55); mAnimTime maps over count-1.
        /// </summary>
        private float SampleGroundVelocity(BowlingNutState nut)
        {
            if (_groundX is { Length: >= 2 } ground)
            {
                var position = nut.AnimTime * (_rollFrameCount - 1);
                var before = Math.Clamp((int)MathF.Floor(position), 0, _rollFrameCount - 1);
                var after = Math.Min(before + 1, _rollFrameCount - 1);
                return (ground[after] - ground[before]) * 0.01f * nut.RateFps;
            }
            // Definition unavailable: mean Wallnut _ground Δx is -18.7167 px/frame.
            return -18.7167f * 0.01f * nut.RateFps;
        }

        /// <summary>Reanimation::Update: mAnimTime += 0.01 * mAnimRate / mFrameCount; wrap at 1.</summary>
        private void AdvanceRollClock(BowlingNutState nut)
        {
            nut.AnimTime += nut.RateFps * 0.01f / RollFrameCount;
            if (nut.AnimTime >= 1f)
                nut.AnimTime -= 1f;
        }

        /// <summary>
        /// Original Plant::FindTargetZombie(mRow, WEAPON_PRIMARY) for Wall-nut Bowling.
        /// Only called by Tick after |GridToPixelY(mRow)-mY| &lt;= 2; it never rescues a
        /// mid-transit nut. Same-row living, non-mind-controlled, ground-reachable zombies
        /// only (EffectedByDamage(primary=Ground): a pole-vaulter in vault is not hittable);
        /// GetRectOverlap is X-only ([mX,mX+60] vs the data body ZombieBodySpan: ordinary
        /// [zX+36,zX+78], Football [zX+50,zX+107]; touching counts) and the
        /// winner is the leftmost body rect, as in the original -zombieRect.mX weight. One
        /// tick yields at most one target; no contact latch or previous-row permission.
        /// </summary>
        private static ActorSnapshot? FindTargetZombie(IActorCombatBridge combat, BowlingNutState nut)
        {
            ActorSnapshot? best = null;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (!BowlingRules.IsTargetEligible(snapshot.IsZombie, snapshot.IsAlive, snapshot.MindControlled,
                        snapshot.Row, nut.Row))
                    continue;
                // Original FindTargetZombie wraps candidates in aZombie->EffectedByDamage(primary).
                // Normal/Explode-o-nut primary range flags = Ground(1): vaulting pole-vaulters
                // and other off-ground phases are skipped; mind control is also checked there.
                if (!snapshot.EffectedByDamage(DamageRangeFlags.Ground))
                    continue;
                if (!BowlingRules.OverlapsAttackX(nut.X, snapshot.X, snapshot.Body))
                    continue;
                // Original weight is -aZombieRect.mX (left edge of the BODY rect, including
                // bodyLeft — not raw snapshot.X). Same-body race is unchanged, but different
                // body spans (e.g. Football 50/57) now choose the true leftmost collision edge.
                var candidateLeft = MathF.Truncate(snapshot.X) + snapshot.Body.Left;
                var bestLeft = best is { } b ? MathF.Truncate(b.X) + b.Body.Left : float.PositiveInfinity;
                if (candidateLeft < bestLeft)
                    best = snapshot;
            }
            return best;
        }
    }

    /// <summary>Generic weighted-pool conveyor belt (1-5 and 1-10 share this class).</summary>
    private sealed class ConveyorBeltRuntime
    {
        private readonly LevelRuntime _host;
        private readonly LevelConveyorDefinition _config;
        private int _counter;
        private int _beltCounter;
        private string _lastCardId = string.Empty;

        public ConveyorBeltRuntime(LevelRuntime host, LevelConveyorDefinition config)
        {
            _host = host;
            _config = config;
        }

        public bool IsFree => _config.Free;
        public double SpacingPx => _config.SpacingPx;
        public int Capacity => Math.Clamp(_config.SlotCapacity, 1, SimConstants.SeedBankCapacity);
        public int Counter => _counter;
        public int BeltCounterRaw => _beltCounter;
        public string LastCardIdRaw => _lastCardId;
        public int BeltFrame => (_beltCounter / 4) % 6;

        public void InitializeBattle()
        {
            _counter = Math.Max(0, _config.StartCountdownTicks);
            _beltCounter = 0;
            _lastCardId = string.Empty;
            foreach (var cardId in _config.InitialCards)
                AddCard(cardId);
        }

        public void Tick()
        {
            // Challenge::UpdateConveyorBelt 1379: if (mBoard->HasLevelAwardDropped()) return;
            if (_host._levelAwardActive || _host._levelAwardCollecting || _host.Phase == LevelPhase.Won)
                return;
            _beltCounter++;
            var slideEvery = Math.Max(1, _config.SlideTicksPerPixel);
            if (_beltCounter % slideEvery == 0)
            {
                foreach (var card in _host._battleCards)
                {
                    if (card.FromConveyor && card.OffsetX > 0f)
                        card.OffsetX = MathF.Max(0f, card.OffsetX - 1f);
                }
            }

            if (_counter > 0)
                _counter--;
            if (_counter > 0)
                return;
            // Source Challenge::UpdateConveyorBelt computes the next interval from the count
            // BEFORE this spawn, then picks/adds even if the belt is already full (AddSeed no-ops).
            // Challenge.cpp:1405 assigns the float product to int mConveyorBeltCounter: C++
            // truncates (e.g. final boss .875*425=371.875 -> 371), it does not round. R156 audit:
            // the interval base 400/425/500/1000 is shared by every adventure conveyor level;
            // only final boss 5-10 has speedMultiplier .875 (slide stays CONVEYOR_SPEED=4 ticks/px).
            _counter = Math.Max(1, (int)(
                Math.Max(0.01, _config.SpeedMultiplier) * TicksForOnBeltCount(_host._battleCards.Count)));
            TrySpawn();
        }

        private int TicksForOnBeltCount(int count)
        {
            var rules = _config.SpawnIntervalTicks?.ByOnBeltCount ?? new List<LevelConveyorIntervalRuleDefinition>();
            foreach (var rule in rules.OrderBy(rule => rule.Max))
            {
                if (count <= rule.Max)
                    return Math.Max(1, rule.Ticks);
            }
            return rules.Count > 0 ? Math.Max(1, rules[^1].Ticks) : 400;
        }

        private void TrySpawn()
        {
            var pool = _config.Pool ?? new List<LevelConveyorPoolEntryDefinition>();
            if (pool.Count == 0)
                return;
            var weights = new int[pool.Count];
            var total = 0;
            for (var i = 0; i < pool.Count; i++)
            {
                var entry = pool[i];
                var weight = Math.Max(0, entry.Weight);
                var canonical = CardCatalog.CanonicalizeId(entry.CardId);
                var sameOnBelt = _host._battleCards.Count(card =>
                    string.Equals(card.CardId, canonical, StringComparison.OrdinalIgnoreCase));
                // Original Challenge::UpdateConveyorBelt special filter: entries marked
                // requiresUncoveredGraves (Grave Buster) are removed when graves <= planted
                // same-card actors + same-card packets already on the belt. Generic: the
                // card's own ActorId from CardCatalog identifies its planted actors.
                if (entry.RequiresUncoveredGraves)
                {
                    var plantedSame = 0;
                    if (_host._cardCatalog.TryGet(canonical, out var identity) &&
                        !string.IsNullOrEmpty(identity.ActorId) &&
                        _host.Bridge is IActorCombatBridge combat)
                    {
                        foreach (var snapshot in combat.SnapshotActors())
                        {
                            if (snapshot.IsPlant && snapshot.IsAlive &&
                                string.Equals(snapshot.ActorId, identity.ActorId, StringComparison.OrdinalIgnoreCase))
                                plantedSame++;
                        }
                    }
                    if (_host.GraveCount <= plantedSame + sameOnBelt)
                        weight = 0;
                }
                // Original Challenge::UpdateConveyorBelt 1631-1634 (SEED_LILYPAD):
                // weight = PvzpAnimateCurve(0,18,CountPlantByType(seed)+CountOnBelt(seed),weight,1,LINEAR).
                // This pass runs BEFORE the crowd rule below and uses the total (planted + belt)
                // count, unlike the crowd rule which uses the belt count only.
                if (entry.CountWeightRamp is { } ramp && weight > 0)
                {
                    var totalSame = sameOnBelt;
                    if (_host._cardCatalog.TryGet(canonical, out var rampIdentity) &&
                        !string.IsNullOrEmpty(rampIdentity.ActorId) &&
                        _host.Bridge is IActorCombatBridge rampCombat)
                    {
                        foreach (var snapshot in rampCombat.SnapshotActors())
                        {
                            if (snapshot.IsPlant && snapshot.IsAlive &&
                                string.Equals(snapshot.ActorId, rampIdentity.ActorId, StringComparison.OrdinalIgnoreCase))
                                totalSame++;
                        }
                    }
                    weight = ConveyorWeightRules.Ramp(weight, ramp.MinCount, ramp.MaxCount, ramp.EndWeight, totalSame);
                }
                // W5 M10 Challenge.cpp 1640-1658 final boss modifiers: attack plants
                // MELONPULT/KERNELPULT/CABBAGEPULT lose weight with <=2 / <=5 empty pots;
                // FLOWER_POT weight=500 while BossPhase DROP_RV (RV landing imminent).
                if (weight > 0 && _host.IsBossLevelActive)
                {
                    if (canonical is "MELON_PULT" or "KERNEL_PULT" or "CABBAGE_PULT")
                    {
                        var emptyPots = _host.CountEmptyFlowerPotsForBoss();
                        if (emptyPots <= 2) weight /= 5; else if (emptyPots <= 5) weight /= 3;
                    }
                    if (canonical == "FLOWER_POT" && _host.BossIsRvPhase) weight = 500;
                }
                // Original Challenge.cpp: this protection only runs when the pool has >2 entries.
                if (pool.Count > 2 && weight > 0)
                {
                    if (_config.CrowdWeightRule is { } rule && sameOnBelt >= rule.MinCountFor1)
                        weight = 1;
                    else if (_config.CrowdWeightRule is { } rule5 && sameOnBelt >= rule5.MinCountFor5)
                        weight = 5;
                    else if (_config.LastCardHalfWeight && string.Equals(canonical, _lastCardId, StringComparison.OrdinalIgnoreCase))
                        weight /= 2;
                }
                weights[i] = weight;
                total += weight;
            }
            if (total <= 0)
                return;
            var roll = _host.NextRandom(total);
            var pick = pool.Count - 1;
            for (var i = 0; i < pool.Count; i++)
            {
                if (roll < weights[i])
                {
                    pick = i;
                    break;
                }
                roll -= weights[i];
            }
            var cardId = pool[pick].CardId;
            _lastCardId = CardCatalog.CanonicalizeId(cardId);
            AddCard(cardId);
        }

        private bool AddCard(string cardId)
        {
            if (_host._battleCards.Count >= Capacity)
                return false;
            if (!_host._cardCatalog.TryGet(cardId, out var identity))
            {
                GD.PrintErr($"LEVEL conveyor unknown card '{cardId}'");
                return false;
            }
            var n = _host._battleCards.Count;
            var offset = (float)(_config.EntryOffsetX - _config.SpacingPx * n);
            if (n > 0)
            {
                var prev = _host._battleCards[n - 1];
                if (offset < prev.OffsetX)
                    offset = prev.OffsetX + 40f;
            }
            _host._battleCards.Add(new BattleCardState
            {
                Slot = n,
                CardId = identity.Id,
                SeedId = identity.Id,
                SeedIndex = identity.SeedIndex,
                ActorId = identity.ActorId,
                Cost = 0,
                RechargeTicks = 0,
                CooldownTicks = 0,
                ShowPrice = false,
                FromConveyor = true,
                OffsetX = offset,
            });
            _host.RecordBattleOrder("conveyor:" + identity.Id);
            GD.Print($"LEVEL conveyor add card={identity.Id} count={n + 1}/{Capacity} offsetX={offset:F1} " +
                     $"nextCounter={_counter}");
            return true;
        }

        /// <summary>Called after a conveyor card was successfully used. Remaining packets shift left by one spacing.</summary>
        public void OnCardUsed(int slot)
        {
            _host.RemoveBattleCardAt(slot);
        }
    }

    private void RemoveBattleCardAt(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count)
            return;
        var wasConveyor = _battleCards[slot].FromConveyor;
        _battleCards.RemoveAt(slot);
        for (var i = 0; i < _battleCards.Count; i++)
            _battleCards[i].Slot = i;
        if (wasConveyor && _conveyor != null)
        {
            var spacing = (float)_conveyor.SpacingPx;
            for (var i = slot; i < _battleCards.Count; i++)
                _battleCards[i].OffsetX += spacing;
        }
        if (_selectedCard == slot)
            _selectedCard = -1;
        else if (_selectedCard > slot)
            _selectedCard--;
    }

    /// <summary>GUI dev autoplay for conveyor levels: use the leftmost belt card on the next valid empty cell.</summary>
    private void UpdateConveyorAutoDemo()
    {
        if (Phase != LevelPhase.Battle || _battleCards.Count == 0)
            return;
        if (BattleTick % 25 != 5)
            return;
        if (_selectedCard < 0)
        {
            SelectBattleCard(0);
            if (_selectedCard < 0)
                return;
        }
        foreach (var row in Plan.PlayableRows.OrderBy(row => row))
        {
            for (var column = 0; column < BoardGeometry.Columns; column++)
            {
                if (!_boardMode.CanUseCard(_selectedCard, column, row))
                    continue;
                _boardMode.TryUseCard(_selectedCard, column, row);
                return;
            }
        }
    }

    /// <summary>GUI dev autoplay for Wall-nut Bowling: select the leftmost belt ammo and launch it into a row.</summary>
    private void UpdateBowlingAutoDemo()
    {
        if (Phase != LevelPhase.Battle || _battleCards.Count == 0)
            return;
        if (BattleTick % 90 != 10)
            return;
        if (_selectedCard < 0)
        {
            SelectBattleCard(0);
            if (_selectedCard < 0)
                return;
        }
        var rows = Plan.PlayableRows;
        var row = rows.Count > 0 ? rows[(int)((uint)_plantsPlaced % (uint)rows.Count)] : 2;
        TryPlantSelected(1, row);
    }
}
