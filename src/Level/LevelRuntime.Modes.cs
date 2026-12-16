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
    public float X;
    public float Y;
    public int Row;
    /// <summary>0 = no vertical state yet; -1 = BOWLING_UP; +1 = BOWLING_DOWN.</summary>
    public int Direction;
    public float RateFps;
    public float AnimTime;
    /// <summary>r52: zombies already hit during the current continuous attack-rect overlap; released on separation.</summary>
    public HashSet<int> ContactHitHandles { get; } = new();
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
    public LevelWallnutBowlingDefinition WallnutBowlingConfig =>
        Definition.WallnutBowling ?? new LevelWallnutBowlingDefinition();

    public IReadOnlyList<BowlingNutState> BowlingNuts =>
        _boardMode is WallnutBowlingMode bowling ? bowling.Nuts : Array.Empty<BowlingNutState>();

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
    }

    private void TickModeBattle()
    {
        _boardMode.Tick();
        _conveyor?.Tick();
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
            "WALL_NUT", "EXPLODE_O_NUT",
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
            return _host._battleSun >= card.Cost;
        }

        public bool TryUseCard(int slot, int gridX, int gridY)
        {
            if (!CanUseCard(slot, gridX, gridY))
                return false;
            var card = _host._battleCards[slot];
            var rowY = BoardGeometry.GridToPixelY(0, gridY, _host.Plan.Terrain);
            var explosive = string.Equals(card.CardId, "EXPLODE_O_NUT", StringComparison.OrdinalIgnoreCase);
            // PlantInitialize: mAnimRate = RandRangeFloat(12.0, 18.0): Sexy RandRangeFloat is
            // RandRangeInt(min*100, max*100)/100, i.e. inclusive 0.01 steps 12.00..18.00.
            var minRate = Math.Min(_config.MinAnimRate, _config.MaxAnimRate);
            var maxRate = Math.Max(_config.MinAnimRate, _config.MaxAnimRate);
            var rateSteps = Math.Max(0, (int)MathF.Round((maxRate - minRate) * 100f));
            var rate = minRate + _host.NextRandom(rateSteps + 1) * 0.01f;
            var nut = new BowlingNutState
            {
                Id = _host._nextBowlingNutId++,
                CardId = card.CardId,
                Explosive = explosive,
                X = BoardGeometry.GridToPixelX(gridX),
                Y = rowY,
                Row = gridY,
                Direction = 0,
                RateFps = rate,
                AnimTime = 0f,
            };
            Nuts.Add(nut);
            _host._selectedCard = -1;
            _host.RemoveBattleCardAt(slot);
            _host._plantsPlaced++;
            if (!_host.ResumeAudioSilent) _host.Audio.PlaySfx("bowling.ogg", -4f);
            _host.LogResumeAction("plant", a: slot, b: gridX, c: gridY);
            GD.Print($"LEVEL bowling launch card={card.CardId} grid=({gridX},{gridY}) " +
                     $"x={nut.X:F1} y={nut.Y:F1} row={nut.Row} rate={nut.RateFps:F2}");
            return true;
        }

        public void Tick()
        {
            if (_host.Phase != LevelPhase.Battle || Nuts.Count == 0)
                return;
            var combat = _host.Bridge as IActorCombatBridge;
            var rows = _host.Plan.Rows;
            for (var i = Nuts.Count - 1; i >= 0; i--)
            {
                var nut = Nuts[i];
                var rowY = BoardGeometry.GridToPixelY(0, nut.Row, _host.Plan.Terrain);
                // Original UpdateBowling order: Y interpolation first, then X motion, then row state machine.
                if (nut.Direction < 0)
                    nut.Y -= 2f;
                else if (nut.Direction > 0)
                    nut.Y += 2f;
                // Plant::Update -> UpdateBowling runs before Reanimation::Update. It reads
                // GetTrackVelocity("_ground") = (X[next] - X[cur]) * 0.01 * mAnimRate at the
                // current mAnimTime and then does mX -= aSpeed. The Wallnut _ground deltas
                // are negative, so the nut rolls to the RIGHT (X+); do not invert this sign.
                // The visual clock advances by mAnimRate * 0.01 / mFrameCount (already advanced
                // after measuring this tick's displacement, like UpdateAbilities -> UpdateReanim).
                nut.X -= SampleGroundVelocity(nut);
                AdvanceRollClock(nut);
                if (nut.X > 800f)
                {
                    Nuts.RemoveAt(i);
                    continue;
                }

                var dir = nut.Direction;
                var newDir = dir;
                // r52: collision is evaluated every tick against the real 2D body rectangle,
                // including while Y interpolates between rows; r53 scopes candidate rows
                // inside FindTargetZombie (same Row, plus the leaving row only in real transit). The original early-return
                // alignment gate only throttled the row-target state machine (and made the
                // ball sample middle rows every ~220px horizontally, missing bodies in between).
                var zombie = combat == null ? null : FindTargetZombie(combat, nut, rowY);
                if (zombie is { } target)
                {
                    // One damage application per zombie per continuous contact (see FindTargetZombie).
                    nut.ContactHitHandles.Add(target.Handle);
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
                        _host.Report(new ActorSceneEvent("bowling_explode", nut.Id, 90, string.Empty));
                        GD.Print($"LEVEL bowling explode x={cx:F1} y={cy:F1} row={nut.Row}");
                        Nuts.RemoveAt(i);
                        continue;
                    }

                    // FOLEY_BOWLINGIMPACT (0x14, pitchRange -3, Rand(1)) -> shared board RNG, muted on replay.
                    _host.Audio.PlayCue("bowlingimpact");
                    var snapshot = target;
                    if (snapshot.HasHelmet)
                    {
                        // Local Plant::DoSpecial bowling helmet branch: after FOLEY_BOWLINGIMPACT,
                        // cone/football/digger play FOLEY_PLASTIC_HIT and pail plays FOLEY_SHIELD_HIT
                        // BEFORE TakeHelmDamage(900,0). Classify by original mHelmType, never by
                        // HelmetMaxHealth (1100 bucket vs 1100 wallnut were not distinguishable).
                        var helmetCue = ArmorFoley.HelmetImpactCue(snapshot.HelmetType);
                        // FOLEY_PLASTIC_HIT / FOLEY_SHIELD_HIT after the impact cue, also on replay.
                        if (helmetCue is not null)
                            _host.Audio.PlayCue(helmetCue);
                        var absorbed = combat!.ApplyHelmetOnlyDamage(snapshot.Handle, 900);
                        GD.Print($"LEVEL bowling helmet-hit handle={snapshot.Handle} absorbed={absorbed} " +
                                 $"helmetLeft={Math.Max(0, snapshot.HelmetHealth - absorbed)}");
                    }
                    else
                    {
                        combat!.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
                        GD.Print($"LEVEL bowling hit handle={snapshot.Handle} damage=1800 kind=Normal");
                    }

                    if (nut.Row >= rows - 1 || dir > 0)
                        newDir = -1;
                    else if (nut.Row <= 0 || dir < 0)
                        newDir = 1;
                    else
                        newDir = _host.NextRandom(2) == 0 ? -1 : 1;
                }
                else if ((rowY - nut.Y) >= -2f && (rowY - nut.Y) <= 2f)
                {
                    // Original Plant::UpdateBowling 0x462ce0: only after Y reaches its row
                    // target (|GridToPixelY(mRow)-mY| <= 2) does the no-hit state machine
                    // reverse at rows 0 / rows-1 or step mRow one more row in the same state.
                    if (dir < 0 && nut.Row <= 0)
                        newDir = 1;
                    else if (dir > 0 && nut.Row >= rows - 1)
                        newDir = -1;
                }
                else
                {
                    // Mid-row with no contact: keep interpolating Y±2 toward nut.Row.
                    newDir = 0;
                }

                if (newDir < 0)
                {
                    nut.Direction = -1;
                    nut.Row = Math.Max(0, nut.Row - 1);
                }
                else if (newDir > 0)
                {
                    nut.Direction = 1;
                    nut.Row = Math.Min(rows - 1, nut.Row + 1);
                }
            }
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
        /// r52: continuous 60x80 attack rect vs zombie body rect. Original 1.0.0.1051
        /// Plant::GetPlantAttackRect (0x467f90) in a Wallnut Bowling level returns
        /// Rect(mX, mY, mWidth-20, mHeight) = (mX, mY, 60, 80); Zombie::GetZombieRect
        /// (0x5320b0) for the normal body is (mX+36, rowTop, 42, 115) and our actor snapshot
        /// Y is rowTop-40. GetRectOverlap accepts touching edges (FindTargetZombie rejects
        /// only overlap &lt; -extraRange, where extraRange is 0 for the bowling weapon); weight is
        /// -zombieRect.mX, i.e. leftmost zombie body left. Original FindTargetZombie also
        /// required zombie.Row == plant.Row: without it a straight row-r nut's 60x80 rect
        /// overlaps the above row's body by 15px (row-r-1 body bottom = rowY+15, ball top =
        /// rowY) and wrongly kills it. r53 restores the same-row rule for straight/aligned
        /// states and still evaluates the genuine 2D overlap every tick. A straight/non-transiting ball only targets
        /// nut.Row. While a bounced ball is genuinely between rows (|rowY(nut.Row)-nut.Y|>2)
        /// it may also hit the row it is leaving (nut.Row - nut.Direction). That is the
        /// only neighbor ever admitted: rows merely overlapping the tall body by geometry
        /// (r-1 above a straight row r, r-2 above an upward transit, etc.) are never targets,
        /// so the old false hit on the row above cannot come back. This keeps r52's full
        /// transit coverage and cone chain order without its AABB-only overreach.
        /// </summary>
        private static ActorSnapshot? FindTargetZombie(IActorCombatBridge combat, BowlingNutState nut, float ownRowY)
        {
            var snapshots = combat.SnapshotActors();
            // r52's continuous 2D overlap was too permissive: a row-r body is 115px tall
            // (rowY-100..rowY+15) while the aligned 60x80 attack rect is rowY..rowY+80, so a
            // straight row-r ball overlaps row r-1 by 15px and wrongly killed it.
            // r53 same-row rule + movement-scoped neighbor: only the row the nut is heading
            // to (nut.Row) is always eligible; the row it is leaving in the same bounce
            // (nut.Row - nut.Direction) is eligible only during real transit. Direction 0
            // (fresh launch / never bounced) and the aligned arrival tick are strictly
            // single-row, exactly the cases where the tall previous-row body is not a hit.
            var inTransit = nut.Direction != 0 && MathF.Abs(ownRowY - nut.Y) > 2f;
            var sourceRow = nut.Row - nut.Direction;
            if (nut.ContactHitHandles.Count > 0)
            {
                List<int>? released = null;
                foreach (var locked in nut.ContactHitHandles)
                {
                    var stillTouching = false;
                    foreach (var snapshot in snapshots)
                    {
                        if (snapshot.Handle != locked || !snapshot.IsZombie || !snapshot.IsAlive)
                            continue;
                        stillTouching = OverlapsAttackRect(nut, snapshot);
                        break;
                    }
                    if (!stillTouching)
                        (released ??= new List<int>()).Add(locked);
                }
                if (released != null)
                {
                    foreach (var locked in released)
                        nut.ContactHitHandles.Remove(locked);
                }
            }

            ActorSnapshot? best = null;
            foreach (var snapshot in snapshots)
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive)
                    continue;
                // The latch above stays purely geometric (released only when rects separate
                // or the target dies), independent of this row-eligibility test.
                if (snapshot.Row != nut.Row && !(inTransit && snapshot.Row == sourceRow))
                    continue;
                if (!OverlapsAttackRect(nut, snapshot))
                    continue;
                // Repeat-hit guard: one damage application per zombie per continuous contact.
                // Original only avoided repeats because the bounce made it leave row alignment;
                // with continuous 2D collision this explicit contact latch reproduces that
                // without an arbitrary cooldown: the zombie unlocks the moment the rects separate.
                if (nut.ContactHitHandles.Contains(snapshot.Handle))
                    continue;
                if (best == null || snapshot.X < best.Value.X)
                    best = snapshot;
            }
            return best;
        }

        private static bool OverlapsAttackRect(BowlingNutState nut, ActorSnapshot snapshot)
        {
            // Original Plant::GetPlantAttackRect Wallnut-Bowling branch: (mX,mY,mWidth-20,mHeight).
            const float nutWidth = 60f;
            const float nutHeight = 80f;
            var zLeft = snapshot.X + ExplosionGeometry.ZombieBodyLeft;
            var zTop = snapshot.Y + ExplosionGeometry.ZombieBodyTop;
            var overlapX = MathF.Min(nut.X + nutWidth, zLeft + ExplosionGeometry.ZombieBodyWidth) -
                           MathF.Max(nut.X, zLeft);
            var overlapY = MathF.Min(nut.Y + nutHeight, zTop + ExplosionGeometry.ZombieBodyHeight) -
                           MathF.Max(nut.Y, zTop);
            return overlapX >= 0f && overlapY >= 0f;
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
            _counter = Math.Max(1, (int)Math.Round(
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
