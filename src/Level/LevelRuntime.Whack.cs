using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// Generic whack_a_zombie minigame runtime. Selected only by plan.MinigameMode/Plan.WhackAZombie;
/// every number comes from the JSON whackAZombie block (no level id/ordinal checks).
/// Covers the original Challenge::WhackAZombiePlaceGraves / WhackAZombieSpawning /
/// MouseDownWhackAZombie rules documented in source-night.md §5. Normal levels never enter
/// this partial: WhackAZombieActive is false and all hooks are no-ops.
/// </summary>
public sealed partial class LevelRuntime
{
    private const int WhackRiseTicks = 50;
    private const float WhackRiseStartAltitude = -200f;
    private readonly Dictionary<int, int> _whackRising = new();
    private readonly Dictionary<int, int> _whackSpawnedByWave = new();
    private int _whackStateCounter;
    private int _whackSwingAge = -1;
    private int _whackSwingCount;
    private int _whackKilledCount;
    private int _whackHelmetHitCount;
    private int _whackLootDropCount;
    private int _whackSpawnedTotal;
    private int _whackSpawnRounds;
    private int _whackGraveRefills;
    private int _whackGravesPlacedTotal;
    private int _whackLastGroupWave;
    private int _whackLastGroupCount;
    private int _whackLastGroupRolledCount;
    private int _whackLastGroupCountRoll;
    private int _whackLastGroupTypeRoll;
    private float _whackLastGroupMaxSpeed;
    private int _whackLastHammerHitHandle;
    private string _whackLastHammerOutcome = string.Empty;

    /// <summary>True only for a level whose plan carries an enabled whack_a_zombie block.</summary>
    public bool WhackAZombieActive => Plan.WhackAZombie is { Enabled: true };
    public WhackAZombiePlan? WhackConfig => WhackAZombieActive ? Plan.WhackAZombie : null;
    /// <summary>Ticks since the last hammer swing (0 = click tick), -1 = never swung / held last frame.</summary>
    public int HammerSwingAge => _whackSwingAge;
    public int HammerSwingCount => _whackSwingCount;
    public int WhackKilledCount => _whackKilledCount;
    public int WhackHelmetHitCount => _whackHelmetHitCount;
    /// <summary>Number of hammer kills whose DropLootPiece roll produced the 3-coin sun burst.</summary>
    public int WhackLootDropCount => _whackLootDropCount;
    public int WhackSpawnedTotal => _whackSpawnedTotal;
    public int WhackSpawnRounds => _whackSpawnRounds;
    public int WhackGraveRefills => _whackGraveRefills;
    public int WhackGravesPlacedTotal => _whackGravesPlacedTotal;
    public int WhackRisingCount => _whackRising.Count;
    public IReadOnlyDictionary<int, int> WhackSpawnedByWave => _whackSpawnedByWave;
    public int WhackLastGroupWave => _whackLastGroupWave;
    public int WhackLastGroupCount => _whackLastGroupCount;
    public int WhackLastGroupRolledCount => _whackLastGroupRolledCount;
    public int WhackLastGroupCountRoll => _whackLastGroupCountRoll;
    public int WhackLastGroupTypeRoll => _whackLastGroupTypeRoll;
    public float WhackLastGroupMaxSpeed => _whackLastGroupMaxSpeed;
    public int WhackLastHammerHitHandle => _whackLastHammerHitHandle;
    public string WhackLastHammerOutcome => _whackLastHammerOutcome;
    public int WhackStateCounter => _whackStateCounter;

    /// <summary>
    /// Challenge::WhackAZombiePlaceGraves(theGraveCount) + Board::PickSpecialGraveStone on init.
    /// Candidate cells: columns/rows from the data block that can currently take a gravestone
    /// (no live grave there). Weight = occupiedCellWeight when a plant occupies the cell else
    /// emptyCellWeight. Each pick consumes Rand(sum of remaining weights) and zeroes that
    /// cell's weight; every picked cell kills its plants first, then AddAGraveStone draws
    /// counter = -Rand(50) on the shared board RNG. Picks stay in the array with weight 0.
    /// </summary>
    private void InitializeWhackGraves()
    {
        if (Plan.WhackAZombie is not { } cfg)
            return;
        WhackPlaceGraves(cfg.InitialGraves, pickSpecial: true);
    }

    private int WhackPlaceGraves(int requested, bool pickSpecial)
    {
        if (Plan.WhackAZombie is not { } cfg)
            return 0;
        var columns = new List<int>();
        var rows = new List<int>();
        var weights = new List<int>();
        var colMin = Math.Clamp(cfg.GraveColumnMin, 0, BoardGeometry.Columns - 1);
        var colMax = Math.Clamp(cfg.GraveColumnMax, 0, BoardGeometry.Columns - 1);
        var rowMin = Math.Clamp(cfg.GraveRowMin, 0, Math.Max(0, Plan.Rows - 1));
        var rowMax = Math.Clamp(cfg.GraveRowMax, 0, Math.Max(0, Plan.Rows - 1));
        for (var col = colMin; col <= colMax; col++)
        {
            for (var row = rowMin; row <= rowMax; row++)
            {
                if (!Plan.PlayableRows.Contains(row))
                    continue;
                if (HasGraveAt(col, row))
                    continue;
                columns.Add(col);
                rows.Add(row);
                weights.Add(FindPlantSnapshotAt(BoardGeometry.GridToPixelX(col), row) != null
                    ? cfg.OccupiedCellWeight
                    : cfg.EmptyCellWeight);
            }
        }

        var count = Math.Min(Math.Max(0, requested), columns.Count);
        var pending = new List<(int Column, int Row, int Counter)>();
        for (var i = 0; i < count; i++)
        {
            var pick = WhackAZombieRules.PickWeightedIndex(weights, _rng);
            if (pick < 0)
                break;
            var col = columns[pick];
            var row = rows[pick];
            weights[pick] = 0;
            // Source: every live plant in the picked cell dies before AddAGraveStone.
            WhackDestroyPlantsAt(col, row);
            // Board::AddAGraveStone: mGridItemCounter = -Rand(50).
            var counter = -_rng.NextBelow(50);
            pending.Add((col, row, counter));
        }

        // Board::PickSpecialGraveStone runs once at the end of InitLevel (initial placement
        // only): one Rand(live grave count) picks the special-look stone.
        var specialIndex = -1;
        if (pickSpecial)
        {
            var existingLive = 0;
            foreach (var stone in _graves)
            {
                if (stone.IsAlive) existingLive++;
            }
            var live = existingLive + pending.Count;
            if (live > 0)
            {
                var special = _rng.NextBelow(live);
                if (special < pending.Count)
                    specialIndex = special;
                else
                    _graves.Where(stone => stone.IsAlive).ElementAt(special - pending.Count).IsSpecial = true;
            }
        }

        for (var i = 0; i < pending.Count; i++)
        {
            var stone = pending[i];
            var visual = GraveVisualHash(_seed, stone.Column, stone.Row);
            _graves.Add(new GraveRuntime
            {
                Column = stone.Column,
                Row = stone.Row,
                Counter = stone.Counter,
                IsSpecial = i == specialIndex,
                CelLook = (int)(visual % 20u),
                CelOffsetX = (int)((visual >> 8) % 10u) - 5,
                CelOffsetY = (int)((visual >> 16) % 10u) - 5,
            });
        }
        if (pending.Count > 0)
        {
            _whackGravesPlacedTotal += pending.Count;
            GD.Print($"LEVEL whack graves placed={pending.Count} live={GraveCount} pending=[{string.Join(";", pending.Select(stone => $"({stone.Column},{stone.Row}){stone.Counter}"))}]");
        }
        return pending.Count;
    }

    private void WhackDestroyPlantsAt(int column, int row)
    {
        if (Bridge is not IActorCombatBridge combat)
            return;
        var plantX = BoardGeometry.GridToPixelX(column);
        List<int>? handles = null;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row)
                continue;
            if (MathF.Abs(snapshot.X - plantX) >= 30f)
                continue;
            (handles ??= new List<int>()).Add(snapshot.Handle);
        }
        if (handles is null)
            return;
        foreach (var handle in handles)
            combat.ApplyDamageToActor(handle, 1_000_000, DamageKind.Normal);
    }

    /// <summary>Original spawn loop: all live gravestones except cells whose plant is a grave-consuming plant (GRAVE_BUSTER), each with weight 1.</summary>
    private List<(GraveRuntime Grave, int Weight)> WhackSpawnCandidates()
    {
        var candidates = new List<(GraveRuntime Grave, int Weight)>();
        foreach (var grave in _graves)
        {
            if (!grave.IsAlive)
                continue;
            if (WhackCellHasGraveConsumer(grave.Column, grave.Row))
                continue;
            candidates.Add((grave, 1));
        }
        return candidates;
    }

    private bool WhackCellHasGraveConsumer(int column, int row)
    {
        if (Bridge is not IActorCombatBridge combat)
            return false;
        var plantX = BoardGeometry.GridToPixelX(column);
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row)
                continue;
            if (MathF.Abs(snapshot.X - plantX) >= 30f)
                continue;
            if (Bridge.TryGetActorDefinition(snapshot.ActorId, out var definition) &&
                definition.Placement?.RequiresGrave == true)
                return true;
        }
        return false;
    }

    /// <summary>Challenge::WhackAZombieSpawning, executed instead of Board::UpdateZombieSpawning for whack boards only.</summary>
    private void UpdateWhackWaves()
    {
        if (Plan.WhackAZombie is not { } cfg)
            return;
        if (_levelAwardActive)
            return;
        // Original mFinalWaveSoundCounter is decremented at the top of UpdateZombieSpawning even
        // on whack boards (finalwave.ogg fires 60 ticks after the banner from NextWaveComing).
        if (_finalWaveCueCountdown > 0)
        {
            _finalWaveCueCountdown--;
            if (_finalWaveCueCountdown == 0)
            {
                _finalWaveAnnounced = true;
                if (!ResumeAudioSilent) Audio.PlaySfx("finalwave.ogg", -8f);
                GD.Print($"LEVEL final wave announced wave={_waveIndex}/{WaveCount} tick={BattleTick} sfx=finalwave.ogg");
            }
        }

        var waveCount = Math.Max(1, cfg.WaveCount);
        // Delayed win: original Zombie::CheckForBoardEdge only sets BOARDRESULT_WON when
        // mCurrentWave == mNumWaves && mZombieCountDown == 0 && no enemy zombies remain.
        if (_waveIndex >= waveCount && _waveCountdown <= 0)
        {
            if (AliveEnemyZombieCount == 0)
                WinLevel();
            return;
        }

        var countdown = _waveCountdown - 1;
        _waveCountdown = countdown;
        if (countdown == cfg.GraveRefillCountdown && _waveIndex > 0)
        {
            var numGraves = cfg.MinimumGraves - GraveCount;
            var placed = WhackPlaceGraves(Math.Max(1, numGraves), pickSpecial: false);
            _whackGraveRefills++;
            GD.Print($"LEVEL whack grave refill wave={_waveIndex} countdown={countdown} deficit={numGraves} placed={placed} live={GraveCount}");
        }
        if (countdown == 5)
            NextWaveComing();
        if (countdown <= 0)
        {
            _waveCountdown = Math.Max(1, cfg.WaveIntervalTicks);
            _waveCountdownStart = _waveCountdown;
            if (_waveIndex < waveCount)
                _waveIndex++;
            _whackStateCounter = _waveIndex == waveCount ? 300 : 1;
        }
        else if (countdown < 300)
        {
            return;
        }

        if (--_whackStateCounter == 0)
            WhackSpawnGroup(cfg, waveCount);
    }

    /// <summary>One Challenge::WhackAZombieSpawning group: draws, weighted grave picks, AddZombie/RiseFromGrave order.</summary>
    private void WhackSpawnGroup(WhackAZombiePlan cfg, int waveCount)
    {
        var wave = Math.Clamp(_waveIndex, 1, waveCount);
        var phase = WhackAZombieRules.PhaseForWave(wave);
        var numHit = _rng.NextBelow(100);
        var typeHit = _rng.NextBelow(100);
        var isFinal = wave == waveCount;
        var (rolledCount, role) = WhackAZombieRules.DecideGroup(
            cfg.DoubleChance, cfg.TripleChance, cfg.PailChance, cfg.ConeChance,
            phase, numHit, typeHit, isFinal, cfg.FinalWaveCount);
        var rolledMaxSpeed = isFinal ? (float)cfg.FinalWaveMaxSpeed : WhackAZombieRules.MaxSpeed(cfg.MaxSpeedCurve, wave);
        var candidates = WhackSpawnCandidates();
        var count = Math.Min(rolledCount, candidates.Count);
        var spawned = 0;
        var weightBuffer = new List<int>(candidates.Count);
        for (var i = 0; i < count; i++)
        {
            weightBuffer.Clear();
            for (var k = 0; k < candidates.Count; k++)
                weightBuffer.Add(candidates[k].Weight);
            var pick = WhackAZombieRules.PickWeightedIndex(weightBuffer, _rng);
            if (pick < 0)
                break;
            var grave = candidates[pick].Grave;
            candidates[pick] = (grave, 0);
            var typeIndex = WhackAZombieRules.TypeIndexForRole(cfg.AllowedZombieTypeIndices, role);
            var maxSpeed = rolledMaxSpeed;
            if (isFinal)
            {
                // Final wave: aZombieType = Rand(2)==0 ? CONE : PAIL; aMaxSpeed = 2 for every zombie.
                var finalRole = _rng.NextBelow(2) == 0 ? WhackAZombieRules.ConeRole : WhackAZombieRules.PailRole;
                typeIndex = WhackAZombieRules.TypeIndexForRole(cfg.AllowedZombieTypeIndices, finalRole);
                maxSpeed = (float)cfg.FinalWaveMaxSpeed;
            }
            // Board::AddZombie -> PickRowForNewZombie consumes its smooth-picker draw even
            // though RiseFromGrave immediately overrides the row/position.
            _ = _rowPicker.Pick(_rng, wave, waveCount);
            if (!Bridge.TryGetActorIdForZombie(typeIndex, out var actorId))
                break;
            var graveX = BoardGeometry.GridToPixelX(grave.Column) - 25;
            var graveY = GetRowYForRow(Plan, grave.Row);
            var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, graveX, graveY, grave.Row, true, false,
                string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
            if (handle.Id == 0)
                break;
            // Zombie::RiseFromGrave: FOLEY_DIRT_RISE + particle on the shared RNG, then the
            // caller's RandRangeFloat(0.5, aMaxSpeed) speed roll, then phaseCounter=50.
            Audio.PlayCue("dirt_rise");
            var speed = maxSpeed <= 0.5f ? 0.5f : 0.5f + (float)_rng.NextFloatRange(maxSpeed - 0.5f);
            WhackBeginRise(handle.Id, graveX, graveY, grave.Row, speed);
            spawned++;
        }

        // Even the final wave consumes RandRangeInt(min,max) before it zeroes the counter.
        var nextCounter = WhackAZombieRules.NextSpawnCounter(_rng, cfg.SpawnCounterStart, cfg.SpawnCounterEnd, wave);
        _whackSpawnRounds++;
        _whackLastGroupWave = wave;
        _whackLastGroupCount = spawned;
        _whackLastGroupRolledCount = rolledCount;
        _whackLastGroupCountRoll = numHit;
        _whackLastGroupTypeRoll = typeHit;
        _whackLastGroupMaxSpeed = rolledMaxSpeed;
        _whackSpawnedTotal += spawned;
        _whackSpawnedByWave[wave] = (_whackSpawnedByWave.TryGetValue(wave, out var previous) ? previous : 0) + spawned;
        if (isFinal)
        {
            _whackStateCounter = 0;
            _waveCountdown = 0;
        }
        else
        {
            _whackStateCounter = nextCounter;
        }
        GD.Print($"LEVEL whack spawn wave={wave}/{waveCount} phase={phase} isFinal={isFinal} rolls=({numHit},{typeHit}) " +
                 $"rolledCount={rolledCount} spawned={spawned} role={role} maxSpeed={rolledMaxSpeed:F4} " +
                 $"nextCounter={nextCounter} graves={GraveCount} alive={AliveEnemyZombieCount} countdown={_waveCountdown}");
    }

    /// <summary>Writes the original RiseFromGrave pose/state onto the freshly spawned actor (grave X-25, row Y, altitude -200).</summary>
    private void WhackBeginRise(int handle, float x, float y, int row, float speed)
    {
        if (Bridge is ActorSceneBridge scene && scene.TryGetActorState(handle) is { } state)
        {
            state.X = x;
            state.Y = y;
            state.Row = row;
            state.Speed = speed;
            state.Altitude = WhackRiseStartAltitude;
            state.WalkBlocked = true;
            state.StateTimer = WhackRiseTicks;
        }
        _whackRising[handle] = WhackRiseTicks;
    }

    /// <summary>Original UpdateZombieRiseFromGrave with mPhaseCounter=50: linear altitude -200→0, no walking until it ends.</summary>
    private void TickWhackRises()
    {
        if (_whackRising.Count == 0)
            return;
        var scene = Bridge as ActorSceneBridge;
        List<int>? finished = null;
        foreach (var handle in _whackRising.Keys.ToList())
        {
            var remaining = _whackRising[handle] - 1;
            var state = scene?.TryGetActorState(handle);
            if (state is null || !state.IsAlive)
            {
                (finished ??= new List<int>()).Add(handle);
                continue;
            }
            if (remaining <= 0)
            {
                state.Altitude = 0f;
                state.WalkBlocked = false;
                state.StateTimer = 0;
                (finished ??= new List<int>()).Add(handle);
                continue;
            }
            state.Altitude = WhackRiseStartAltitude * (remaining / (float)WhackRiseTicks);
            state.WalkBlocked = true;
            state.StateTimer = remaining;
            _whackRising[handle] = remaining;
        }
        if (finished is null)
            return;
        foreach (var handle in finished)
            _whackRising.Remove(handle);
    }

    /// <summary>Battle entry for the mode (after the shared InitializeBattle reset).</summary>
    private void InitializeWhackBattle()
    {
        if (Plan.WhackAZombie is not { } cfg)
            return;
        _whackRising.Clear();
        _whackSpawnedByWave.Clear();
        _whackStateCounter = 0;
        _whackSwingAge = -1;
        _whackSwingCount = 0;
        _whackKilledCount = 0;
        _whackHelmetHitCount = 0;
        _whackLootDropCount = 0;
        _whackSpawnedTotal = 0;
        _whackSpawnRounds = 0;
        _whackGraveRefills = 0;
        _whackLastGroupWave = 0;
        _whackLastGroupCount = 0;
        _whackLastGroupRolledCount = 0;
        _whackLastGroupCountRoll = 0;
        _whackLastGroupTypeRoll = 0;
        _whackLastGroupMaxSpeed = 0f;
        _whackLastHammerHitHandle = 0;
        _whackLastHammerOutcome = string.Empty;
        _waveIndex = 0;
        _waveCountdown = Math.Max(0, cfg.FirstWaveCountdown);
        _waveCountdownStart = _waveCountdown;
        _skySunCountdown = 0;
    }

    /// <summary>Per-battle-tick mode work: hammer swing animation clock + grave-rise countdowns.</summary>
    private void TickWhackBattle()
    {
        if (_whackSwingAge >= 0)
            _whackSwingAge++;
        TickWhackRises();
    }

    /// <summary>
    /// Challenge::MouseDownWhackAZombie: plays FOLEY_SWING, then hits the highest-render-order
    /// living zombie whose body rect overlaps the circle (x, y + centerYOffset, radius).
    /// A helmet takes helmetDamage through TakeHelmDamage (with pail/cone impact Foley) and
    /// survives; an unhelmeted zombie plays FOLEY_BONK and DieWithLoot, then the cursor clears.
    /// Returns true when a zombie was hit (helmet or kill), false for a miss / inactive board.
    /// </summary>
    public bool HammerAt(Vector2 screenPoint)
    {
        if (!WhackAZombieActive || Phase != LevelPhase.Battle || _houseEntryActive || _levelAwardActive)
            return false;
        // r55: resume records this accepted swing as a generic data action (kind "hammer",
        // raw pointer X/Y, AtTick = this tick, list position = execution order among all other
        // recorded actions of the same tick). It is logged before any swing state, cue, hit
        // test, kill or loot RNG runs, and for misses/helmet hits too: those still advance the
        // swing clock and consume the shared audio RNG. LogResumeAction is a no-op while
        // replaying, so ReplayMidlevelSnapshot re-executes the swing without duplicating it.
        LogResumeAction("hammer", x: screenPoint.X, y: screenPoint.Y);
        var cfg = Plan.WhackAZombie!;
        _whackSwingCount++;
        _whackSwingAge = 0;
        // FOLEY_SWING is played before any hit test, so even a miss swings/consumes the cue.
        Audio.PlayCue("swing");
        if (Bridge is not IActorCombatBridge combat)
        {
            _whackLastHammerHitHandle = 0;
            _whackLastHammerOutcome = "miss";
            return false;
        }
        var centerX = screenPoint.X;
        var centerY = screenPoint.Y + cfg.Hammer.CenterYOffset;
        ActorSnapshot? top = null;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.MindControlled)
                continue;
            if (!ExplosionGeometry.OverlapsZombieBody(centerX, centerY, cfg.Hammer.Radius, snapshot.X, snapshot.Y,
                    snapshot.Body))
                continue;
            // Zombie render order = row * 10000 + RENDER_LAYER_ZOMBIE + 4; ties keep the later
            // board-list entry (>= in the source), i.e. the larger spawn handle.
            if (top is not { } current || snapshot.Row > current.Row ||
                (snapshot.Row == current.Row && snapshot.Handle > current.Handle))
                top = snapshot;
        }
        if (top is not { } target)
        {
            _whackLastHammerHitHandle = 0;
            _whackLastHammerOutcome = "miss";
            GD.Print($"LEVEL whack hammer miss x={screenPoint.X:F1} y={screenPoint.Y:F1} swing={_whackSwingCount}");
            return false;
        }
        _whackLastHammerHitHandle = target.Handle;
        if (target.HasHelmet)
        {
            if (target.HelmetType == ArmorFoley.HelmetPail)
                Audio.PlayCue("shield_hit");
            else if (target.HelmetType == ArmorFoley.HelmetTrafficCone)
                Audio.PlayCue("plastichit");
            var absorbed = combat.ApplyHelmetOnlyDamage(target.Handle, cfg.Hammer.HelmetDamage);
            _whackHelmetHitCount++;
            _whackLastHammerOutcome = "helmet";
            GD.Print($"LEVEL whack hammer helmet hit handle={target.Handle} helmType={target.HelmetType} " +
                     $"damage={cfg.Hammer.HelmetDamage} absorbed={absorbed} left={Math.Max(0, target.HelmetHealth - absorbed)}");
            return true;
        }
        Audio.PlayCue("bonk");
        // PARTICLE_POW: (theX - 3, theY + 9) RENDER_LAYER_ABOVE_UI. Runtime records the request;
        // LevelScene owns any visual particle presentation for the event.
        Report(new ActorSceneEvent("whack_pow", target.Handle, 0, $"{screenPoint.X - 3f:F1},{screenPoint.Y + 9f:F1}"));
        var killed = combat.KillActorWithLoot(target.Handle);
        if (killed)
        {
            _whackKilledCount++;
            _whackLastHammerOutcome = "killed";
            // DieWithLoot -> DropLootPiece whack branch: a single Rand(30000) roll can drop
            // three COIN_SUN worth 25 each; these are the only sun source on a whack board
            // (initial 0, no sky sun, no sun-producing cards).
            WhackTryDropLootSunCoins(target);
            // Board::ClearCursor.
            _selectedCard = -1;
            _shovelSelected = false;
        }
        else
        {
            _whackLastHammerOutcome = "kill_failed";
        }
        GD.Print($"LEVEL whack hammer kill handle={target.Handle} id={target.ActorId} killed={killed} " +
                 $"x={screenPoint.X:F1} y={screenPoint.Y:F1} swing={_whackSwingCount}");
        return true;
    }

    /// <summary>
    /// Board::DropLootPiece whack branch (source-night.md §5/§7.2): Rand(30000) against the
    /// sun-money tier window scaled by the zombie value. A hit plays FOLEY_SPAWN_SUN and
    /// spawns three 25-value sun coins near the body centre; misses drop nothing here (the
    /// generic non-sun loot table is outside whack scope). Coin presentation uses the shared
    /// COIN_MOTION_FROM_PLANT gravity/bounce token path, so collection uses the existing
    /// UpdateSuns/CollectSunAt/economy pipeline. The exact COIN_MOTION_COIN RNG sequence is
    /// not bit-matched; this is a playable approximation of the loot drop only.
    /// </summary>
    private void WhackTryDropLootSunCoins(in ActorSnapshot zombie)
    {
        var dropHit = _rng.NextBelow(30000);
        var chanceMax = _battleSun > 500 ? 2800 : _battleSun > 350 ? 3100 : _battleSun > 200 ? 3700 : 5000;
        var actorId = zombie.ActorId;
        var zombieDef = Data.Zombies.FirstOrDefault(z => string.Equals(z.ActorId, actorId, StringComparison.OrdinalIgnoreCase));
        var dropFactor = Math.Max(1, zombieDef?.Value ?? 1);
        if (dropHit < 2500 * dropFactor || dropHit > chanceMax * dropFactor)
            return;
        Audio.PlayCue("spawn_sun");
        var centerX = zombie.X + zombie.BodyLeft + zombie.BodyWidth / 2f;
        var centerY = zombie.Y + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight / 4f;
        for (var i = 1; i <= 3; i++)
        {
            var x = centerX - 20f * i;
            var y = centerY;
            var velocityX = -0.5f + (float)_rng.NextFloatRange(1.0);
            var velocityY = -3.0f - (float)_rng.NextFloatRange(2.0);
            var groundY = Math.Clamp(y + 45f + _rng.NextBelow(20), 80f, 521f) - 30f;
            _suns.Add(new SunToken(_nextSunId++, x, y, groundY, velocityY, 25, 0, false, false,
                velocityX, SunCoinRules.PlantInitialScaleForValue(25), FromPlant: true, Grounded: false, FadeTicks: 0));
        }
        _whackLootDropCount++;
        GD.Print($"LEVEL whack loot sun x3 hit={dropHit} range={2500 * dropFactor}..{chanceMax * dropFactor} ");
    }
}
