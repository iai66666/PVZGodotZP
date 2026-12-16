using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60-bowling: BowlingReboundR52Probe rewritten to the ORIGINAL Plant::UpdateBowling
/// oracle (local 1.0.0.1051 0x462CE0; GOTY Plant.cpp:2362-2512). The r52/r53 expectations
/// (continuous 2D collision during Y transit, inTransit/sourceRow old-row hits, a
/// ContactHitHandles latch) were not original and are removed. Real generic wallnut_bowling
/// LevelRuntime + ActorSceneBridge synthetic rig, real 100 Hz Step().
/// Checks: |rowY-nutY|<=2 alignment gate (inclusive), X-only inclusive GetRectOverlap,
/// same-row single-target selection/leftmost priority, row/direction change only at an
/// aligned tick, directional reversal uses PRE-HIT state and Sexy::Rand(2):0=DOWN/+1,
/// second same-row zombie survives a full roll, transit bounces require alignment,
/// TakeShieldDamage(400) for newspaper/ladder shields, DOOR full-1800 only when bounced
/// (state != NOTREADY), cone 900 helm-only then later 1800 body.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/BowlingReboundR52Probe.tscn
/// </summary>
public partial class BowlingReboundR52Probe : Node2D
{
    private int _checks;
    private int _failures;
    private int _nextLayer;
    private LevelAssets _assets = null!;
    private GameData _data = null!;
    private readonly HashSet<int> _transitDirections = new();

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "BOWLING52 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private void Log(string s) => GD.Print("BOWLING52 INFO " + s);

    public override void _Ready()
    {
        try
        {
            _assets = new LevelAssets();
            _data = GameDataLoader.LoadEmbedded();
            Run();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("BOWLING52 EXCEPTION " + ex);
        }
        GD.Print($"BOWLING52 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private sealed class Rig
    {
        public LevelRuntime Runtime = null!;
        public ActorSceneBridge Bridge = null!;
        public Node2D Layer = null!;
        public IActorCombatBridge Combat => Bridge;
        public void Dispose() { Bridge.Clear(); Layer.QueueFree(); }
    }

    private LevelDefinition SyntheticDefinition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = "r60-bowling-original-synthetic",
        Area = 1,
        Sub = 1,
        Type = "adventure",
        IsMinigame = true,
        MinigameMode = "wallnut_bowling",
        ConveyorMode = "weighted_pool",
        Conveyor = new LevelConveyorDefinition
        {
            Enabled = true,
            Free = true,
            SlotCapacity = 10,
            InitialCards = new List<string> { "WALL_NUT", "WALL_NUT", "WALL_NUT", "WALL_NUT", "WALL_NUT" },
            StartCountdownTicks = 1000000,
            Pool = new List<LevelConveyorPoolEntryDefinition> { new() { CardId = "WALL_NUT", Weight = 1 } },
        },
        WallnutBowling = new LevelWallnutBowlingDefinition
        {
            AllowedColumns = new List<int> { 0, 1, 2 },
            MinAnimRate = 12f,
            MaxAnimRate = 12f,
        },
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 5, PlayableRows = new List<int> { 0, 1, 2, 3, 4 } },
        StartingSun = 50,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "WALL_NUT" } },
        AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD", "NEWSPAPER", "SCREENDOOR", "LADDER" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script",
            Count = 1,
            FirstCountdown = 1000000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 1000000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private Rig NewRig(uint seed = 0x52B001u)
    {
        var definition = SyntheticDefinition();
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "BowlingR60Layer" + _nextLayer++ };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer,
            seed: seed, playerName: "Bowling60", deferStartupAudio: false,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "WALL_NUT" });
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 5000) runtime.Step();
        if (runtime.Phase != LevelPhase.Battle || !runtime.WallnutBowlingActive)
            throw new InvalidOperationException($"synthetic minigame did not enter Battle phase={runtime.Phase}");
        return new Rig { Runtime = runtime, Bridge = bridge, Layer = layer };
    }

    private static float GridY(int row) => BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
    private static float ZombieSpawnY(int row) => GridY(row) - 40f;
    // Independent oracle copy of original UpdataBowling alignment (not BowlingRules).
    private static bool Aligned(int row, float nutY) => MathF.Abs(GridY(row) - nutY) <= 2f;

    private static ActorSnapshot? Snap(Rig rig, int handle) =>
        rig.Combat.SnapshotActors().Where(s => s.Handle == handle).Cast<ActorSnapshot?>().FirstOrDefault();

    private static int SpawnZombie(Rig rig, string id, int row, float x, bool ai = false)
    {
        var handle = rig.Bridge.Spawn(new ActorSpawnRequest(id, x, ZombieSpawnY(row), row, ai, false, string.Empty, Array.Empty<string>()));
        if (handle.Id == 0) throw new InvalidOperationException($"failed to spawn {id}");
        return handle.Id;
    }

    private static BowlingNutState Launch(Rig rig, int col, int row)
    {
        var before = rig.Runtime.BowlingNuts.Count;
        var selected = rig.Runtime.SelectBattleCard(0);
        var ok = rig.Runtime.TryPlantSelected(col, row);
        if (!selected || !ok || rig.Runtime.BowlingNuts.Count != before + 1)
            throw new InvalidOperationException($"launch failed col={col} row={row} selected={selected} ok={ok} nuts={rig.Runtime.BowlingNuts.Count}");
        return rig.Runtime.BowlingNuts[^1];
    }

    private static BolwingFreeze FreezeAt(Rig rig, int col, int row, float x, float y)
    {
        var nut = Launch(rig, col, row);
        nut.RateFps = 0f;
        nut.AnimTime = 0f;
        nut.X = x;
        nut.Y = y;
        return new BolwingFreeze(nut);
    }
    private sealed class BolwingFreeze { public readonly BowlingNutState Nut; public BolwingFreeze(BowlingNutState n) => Nut = n; }

    private void Run()
    {
        ScenarioTouchingEdges();
        ScenarioAlignmentWindow();
        ScenarioVaultPhaseNotGroundTarget();
        ScenarioKinematics();
        ScenarioSameRowPair();
        ScenarioLeftmostPriority();
        ScenarioTransitGateBothDirections();
        ScenarioNewspaperShieldOnly();
        ScenarioDoorStraightIsShieldOnly();
        ScenarioDoorBouncedIsFull1800();
        ScenarioConeHelmetThenBody();
        Check("transit gate exercised both bounce directions", _transitDirections.Count == 2,
            $"dirs=[{string.Join(",", _transitDirections)}]");
    }

    // Original GetRectOverlap is inclusive and X-only; at an aligned same-row tick only X matters.
    private void ScenarioTouchingEdges()
    {
        var rig = NewRig();
        var fr = FreezeAt(rig, 0, 2, 100f, GridY(2));
        var touch = SpawnZombie(rig, "Z_01", 2, 124f);
        rig.Runtime.Step();
        var ts = Snap(rig, touch);
        Check("X edge: body left 160 vs attack right 160 (overlapX=0) hits",
            ts is { IsAlive: false }, ts is null ? "no snapshot" : $"alive={ts.Value.IsAlive} health={ts.Value.Health} y={fr.Nut.Y:F1}");
        rig.Dispose();

        rig = NewRig();
        fr = FreezeAt(rig, 0, 2, 100f, GridY(2));
        var gap = SpawnZombie(rig, "Z_01", 2, 124.5f);
        for (var i = 0; i < 12; i++) rig.Runtime.Step();
        var gs = Snap(rig, gap);
        Check("X gap: body left 160.5 vs attack right 160 stays unhit",
            gs is { IsAlive: true } && fr.Nut.Direction == 0,
            gs is null ? "no snapshot" : $"alive={gs.Value.IsAlive} health={gs.Value.Health} dir={fr.Nut.Direction}");
        rig.Dispose();

        rig = NewRig();
        fr = FreezeAt(rig, 0, 2, 100f, GridY(2));
        var shifted = SpawnZombie(rig, "Z_01", 2, 100f);
        // Same Row, overlapping X, but the draw Y is moved far away. Original
        // FindTargetZombie -> GetRectOverlap only compares X; Y must not take part.
        rig.Bridge.TryGetActorState(shifted)!.Y = GridY(2) + 900f;
        rig.Runtime.Step();
        var ss = Snap(rig, shifted);
        Check("same-row target with Y shifted by +900 still hits at aligned tick (Y not in GetRectOverlap)",
            ss is { IsAlive: false } && fr.Nut.Direction != 0,
            ss is null ? "no snapshot" : $"alive={ss.Value.IsAlive} snapY={ss.Value.Y:F1} dir={fr.Nut.Direction}");
        rig.Dispose();
    }

    private void ScenarioAlignmentWindow()
    {
        foreach (var offset in new[] { 2f, -2f })
        {
            var rig = NewRig();
            var fr = FreezeAt(rig, 0, 2, 100f, GridY(2) + offset);
            var z = SpawnZombie(rig, "Z_01", 2, 100f);
            rig.Runtime.Step();
            var s = Snap(rig, z);
            Check($"offset {offset:+0.0;-0.0}: |rowY-nutY|=2 is aligned and hits",
                s is { IsAlive: false } && fr.Nut.Direction != 0 && MathF.Abs(GridY(2) - fr.Nut.Y) <= 2f && fr.Nut.Y == GridY(2) + offset,
                s is null ? "no snapshot" : $"alive={s.Value.IsAlive} health={s.Value.Health} y={fr.Nut.Y} dir={fr.Nut.Direction}");
            rig.Dispose();
        }
        foreach (var offset in new[] { 2.01f, -2.01f })
        {
            var rig = NewRig();
            var fr = FreezeAt(rig, 0, 2, 100f, GridY(2) + offset);
            var z = SpawnZombie(rig, "Z_01", 2, 100f);
            for (var i = 0; i < 10; i++) rig.Runtime.Step();
            var s = Snap(rig, z);
            Check($"offset {offset:+0.00;-0.00}: |rowY-nutY|=2.01 is not aligned; no target query, no bounce",
                s is { IsAlive: true } && fr.Nut.Direction == 0 && fr.Nut.Row == 2 && fr.Nut.Y == GridY(2) + offset,
                s is null ? "no snapshot" : $"alive={s.Value.IsAlive} health={s.Value.Health} y={fr.Nut.Y} row={fr.Nut.Row} dir={fr.Nut.Direction}");
            rig.Dispose();
        }
    }

    // Original FindTargetZombie wraps candidates in EffectedByDamage(primary). A straight
    // WALL_NUT's primary damage range flags are Ground(1), so an off-ground Vaulting
    // pole-vaulter on the same Row/X must be skipped until it is ground-reachable again.
    private void ScenarioVaultPhaseNotGroundTarget()
    {
        var rig = NewRig(0x52B00Fu);
        var fr = FreezeAt(rig, 0, 2, 100f, GridY(2));
        var z = SpawnZombie(rig, "Z_05", 2, 100f);
        var state = rig.Bridge.TryGetActorState(z)!;
        state.Phase = ActorPhase.Vaulting;
        rig.Runtime.Step();
        var vs = Snap(rig, z);
        Check("EffectedByDamage(Ground): aligned same-row Vaulting pole-vaulter is skipped by bowling target query",
            vs is { IsAlive: true } && fr.Nut.Direction == 0 && fr.Nut.Row == 2,
            $"phase={state.Phase} alive={vs?.IsAlive} health={vs?.Health} dir={fr.Nut.Direction} row={fr.Nut.Row}");
        state.Phase = ActorPhase.Walking;
        rig.Runtime.Step();
        var gs = Snap(rig, z);
        Check("EffectedByDamage(Ground): once ground-reachable again, the same aligned same-row overlap hits",
            gs is { IsAlive: false } && fr.Nut.Direction != 0,
            $"phase={state.Phase} alive={gs?.IsAlive} health={gs?.Health} dir={fr.Nut.Direction} row={fr.Nut.Row}");
        rig.Dispose();
    }

    // First hit, original bounce state, +/-2 Y interpolation, boundary flips, aligned-only row changes, exit.
    private void ScenarioKinematics()
    {
        var rig = NewRig(0x52B001u);
        var plain = SpawnZombie(rig, "Z_01", 2, 200f);
        var nut = Launch(rig, 0, 2);
        Check("launch state: x=40 y=280 row=2 dir=0 rate=12 wallnut",
            nut.X == 40f && nut.Y == 280f && nut.Row == 2 && nut.Direction == 0 && MathF.Abs(nut.RateFps - 12f) < 0.0001f && !nut.Explosive,
            $"x={nut.X} y={nut.Y} row={nut.Row} dir={nut.Direction} rate={nut.RateFps:F2}");

        var hitTick = -1; var hitX = 0f; var hitY = 0f; var hitPrevRow = -1; var hitPrevDir = 0; var hitRow = -1; var hitDir = 0; var hitHealth = -1;
        var stateChanges = 0; var stateChangesAligned = 0; var stateChangesOffAligned = 0; var rowChangeBad = 0; var rowChanges = 0;
        var flips = 0; var flipRows = new List<int>(); var yOk = 0; var yTotal = 0; var maxStepY = 0f;
        var minRow = nut.Row; var maxRow = nut.Row; var hitAligned = false;
        for (var t = 0; t < 500; t++)
        {
            var pd = nut.Direction; var pr = nut.Row; var py = nut.Y;
            rig.Runtime.Step();
            var s = Snap(rig, plain);
            if (hitTick < 0 && s is { IsAlive: false })
            {
                hitTick = t + 1; hitX = nut.X; hitY = nut.Y; hitPrevDir = pd; hitPrevRow = pr; hitRow = nut.Row; hitDir = nut.Direction; hitHealth = s.Value.Health;
                hitAligned = MathF.Abs(GridY(pr) - py) <= 2f || MathF.Abs(GridY(pr) - hitY) <= 2f;
            }
            var stillActive = rig.Runtime.BowlingNuts.Contains(nut);
            if (stillActive && pd != 0)
            {
                yTotal++; var dy = nut.Y - py; maxStepY = MathF.Max(maxStepY, MathF.Abs(dy));
                if (MathF.Abs(dy - 2f * pd) < 0.001f) yOk++;
            }
            if (nut.Direction != pd || nut.Row != pr)
            {
                stateChanges++;
                // The original gate used pre-tick Row and post-Y-interpolation Y.
                var alignedAtChange = MathF.Abs(GridY(pr) - nut.Y) <= 2f;
                if (alignedAtChange) stateChangesAligned++; else stateChangesOffAligned++;
                if (nut.Row != pr + nut.Direction) rowChangeBad++;
            }
            if (nut.Row != pr) rowChanges++;
            if (pd != 0 && nut.Direction != pd) { flips++; flipRows.Add(pr); }
            minRow = Math.Min(minRow, nut.Row); maxRow = Math.Max(maxRow, nut.Row);
            if (!rig.Runtime.BowlingNuts.Contains(nut)) break;
        }
        Check("row2 Z_01 at x=200 is killed by the first hit", hitTick > 0 && hitHealth == 0, $"tick={hitTick} health={hitHealth}");
        Check("first contact happens on the aligned 60-wide attack edge (x in [176,180], |Y-row2Y|<=2)",
            hitTick > 0 && hitX >= 176f && hitX <= 180f && hitAligned, $"hitX={hitX:F2} hitY={hitY:F2} aligned={hitAligned}");
        Check("first hit leaves a live bouncing nut; newDir=+/-1 and row=prevRow+newDir",
            rig.Runtime.BowlingNuts.Contains(nut) || hitTick > 0,
            $"prevRow={hitPrevRow} prevDir={hitPrevDir} -> row={hitRow} dir={hitDir}");
        Check("hit reversal uses original row==top and state==NOTREADY: row=prevRow+newDir",
            hitTick > 0 && Math.Abs(hitDir) == 1 && hitRow == hitPrevRow + hitDir,
            $"prevRow={hitPrevRow} prevDir={hitPrevDir} -> row={hitRow} dir={hitDir}");
        Check("Y interpolation remains exactly +/-2px/tick after the bounce (no jump)", yTotal > 50 && yOk == yTotal && maxStepY <= 2.001f,
            $"ok={yOk}/{yTotal} maxStepY={maxStepY:F3}");
        Check("every Row change follows the post-tick Direction", rowChanges > 0 && rowChangeBad == 0,
            $"changes={rowChanges} bad={rowChangeBad}");
        Check("no Direction or Row change ever happens while |rowY(preRow)-nutY|>2 (no air bounce)",
            stateChanges > 0 && stateChangesOffAligned == 0 && stateChangesAligned == stateChanges,
            $"aligned={stateChangesAligned}/{stateChanges} offAligned={stateChangesOffAligned}");
        Check("no-target boundary reverses Direction only at row 0/4 aligned ticks", flips >= 1 && flipRows.All(r => r == 0 || r == 4),
            $"flips={flips} at=[{string.Join(",", flipRows)}]");
        Check("all Row values stay inside 0..4", minRow >= 0 && maxRow <= 4, $"min={minRow} max={maxRow}");
        Check("bouncing nut keeps rolling until X>800 removal", !rig.Runtime.BowlingNuts.Contains(nut), $"hitTick={hitTick} rowChanges={rowChanges} stateChanges={stateChanges}");
        rig.Dispose();
    }

    // User report #7: same-row pair must NOT be double-killed by one nut / in midair.
    private void ScenarioSameRowPair()
    {
        var rig = NewRig(0x52B002u);
        var front = SpawnZombie(rig, "Z_01", 2, 390f);
        var back = SpawnZombie(rig, "Z_01", 2, 450f);
        var nut = Launch(rig, 0, 2);
        var firstHit = -1; var firstY = 0f; var firstPostRow = -1; var firstPostDir = 0;
        var secondDamaged = -1; var offAlignedChanges = 0; var changes = 0; var backMinHealth = 270; var backDiedAt = -1;
        for (var t = 0; t < 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pr = nut.Row; var pd = nut.Direction;
            rig.Runtime.Step();
            var fs = Snap(rig, front); var bs = Snap(rig, back);
            if (firstHit < 0 && (fs is null || !fs.Value.IsAlive))
            {
                firstHit = t + 1; firstY = nut.Y; firstPostRow = nut.Row; firstPostDir = nut.Direction;
            }
            if (bs is { } b)
            {
                if (b.IsAlive) backMinHealth = Math.Min(backMinHealth, b.Health);
                else if (backDiedAt < 0) backDiedAt = t + 1;
                if (b.Health < 270 || !b.IsAlive) secondDamaged = secondDamaged < 0 ? t + 1 : secondDamaged;
            }
            if (nut.Row != pr || nut.Direction != pd)
            {
                changes++;
                if (MathF.Abs(GridY(pr) - nut.Y) > 2f) offAlignedChanges++;
            }
        }
        var backEnd = Snap(rig, back);
        var backAlive = backEnd is { IsAlive: true, Health: 270 };
        var preRowAtHit = firstPostRow - firstPostDir;
        Log($"pair firstHit={firstHit} firstY={firstY:F1} firstPostRow={firstPostRow} firstPostDir={firstPostDir} backDiedAt={backDiedAt} backMinHealth={backMinHealth} backAliveAtExit={backAlive} changes={changes} offAligned={offAlignedChanges}");
        Check("same-row pair: front Z_01 at x=390 is killed and the nut starts a bounce",
            firstHit > 0 && Math.Abs(firstPostDir) == 1 && firstPostRow == 2 + firstPostDir,
            $"firstHit={firstHit} row={firstPostRow} dir={firstPostDir}");
        Check("first kill occurred on the aligned tick |GridToPixelY(2)-nutY|<=2",
            firstHit > 0 && MathF.Abs(GridY(2) - firstY) <= 2f && preRowAtHit == 2,
            $"firstY={firstY:F2} row2Y={GridY(2):F1} preRow={preRowAtHit}");
        Check("same-row pair: rear Z_01 at x=450 survives the whole roll (no one-nut double kill)",
            firstHit > 0 && secondDamaged < 0 && backAlive,
            $"secondDamagedTick={secondDamaged} backDiedAt={backDiedAt} end={(backEnd is null ? "removed" : $"alive={backEnd.Value.IsAlive} health={backEnd.Value.Health}")}");
        Check("same-row pair: every Direction/Row change was on an aligned tick", changes > 0 && offAlignedChanges == 0,
            $"changes={changes} offAligned={offAlignedChanges}");
        rig.Dispose();
    }

    private void ScenarioLeftmostPriority()
    {
        var rig = NewRig(0x52B003u);
        var fr = FreezeAt(rig, 0, 2, 176f, GridY(2));
        // Both bodies overlap the 60-wide attack rect at x=176: left z=199 body [235,277] overlap 1;
        // right z=200 body [236,278] overlap 0 (inclusive). Original picks the leftmost body.
        var left = SpawnZombie(rig, "Z_01", 2, 199f);
        var right = SpawnZombie(rig, "Z_01", 2, 200f);
        rig.Runtime.Step();
        var ls = Snap(rig, left); var rs = Snap(rig, right);
        Check("two simultaneously reachable same-row zombies: only leftmost body dies this tick",
            ls is { IsAlive: false } && rs is { IsAlive: true, Health: 270 },
            $"left={(ls is null ? "removed" : $"alive={ls.Value.IsAlive} health={ls.Value.Health}")} right={(rs is null ? "removed" : $"alive={rs.Value.IsAlive} health={rs.Value.Health}")}");
        for (var i = 0; i < 10; i++) rig.Runtime.Step();
        rs = Snap(rig, right);
        Check("right zombie stays untouched while the nut interpolates away from row2", rs is { IsAlive: true, Health: 270 },
            rs is null ? "removed" : $"alive={rs.Value.IsAlive} health={rs.Value.Health} nutY={fr.Nut.Y:F1} row={fr.Nut.Row} dir={fr.Nut.Direction}");
        rig.Dispose();
    }

    // Deterministic ±2 Y interpolation into the next row with RateFps=0: a target in that
    // same new Row at the same X must stay alive until the FIRST aligned tick (~49 ticks),
    // then it is hit and the bounce reverses. No midair per-tick hits.
    private void ScenarioTransitGateBothDirections()
    {
        foreach (var seed in new uint[] { 0x52B101u, 0x52B102u, 0x52B103u, 0x52B104u })
        {
            var rig = NewRig(seed);
            var fr = FreezeAt(rig, 0, 2, 100f, GridY(2));
            var nut = fr.Nut;
            var first = SpawnZombie(rig, "Z_01", 2, 100f);
            rig.Runtime.Step();
            var fs = Snap(rig, first);
            var dir = nut.Direction; var targetRow = nut.Row;
            if (fs is not { IsAlive: false } || Math.Abs(dir) != 1 || targetRow != 2 + dir) { rig.Dispose(); continue; }
            _transitDirections.Add(dir);
            var second = SpawnZombie(rig, "Z_01", targetRow, 100f);
            var hitAt = -1; var alignedAt = false; var earlyChange = false; var earlyDamage = false; var preDirAtHit = 0;
            var postDir = 0; var postRow = -1;
            for (var t = 1; t <= 80 && rig.Runtime.BowlingNuts.Contains(nut); t++)
            {
                var pr = nut.Row; var pd = nut.Direction;
                rig.Runtime.Step();
                var s = Snap(rig, second);
                if (hitAt < 0 && (s is null || !s.Value.IsAlive))
                {
                    hitAt = t; preDirAtHit = pd; postDir = nut.Direction; postRow = nut.Row;
                    alignedAt = pr == targetRow && MathF.Abs(GridY(targetRow) - nut.Y) <= 2f;
                }
                else if (hitAt < 0)
                {
                    if (s is { } alive && alive.Health != 270) earlyDamage = true;
                    if (pr != nut.Row || pd != nut.Direction) earlyChange = true;
                }
            }
            // From Y=280 toward row3=380 / row1=180 two pixels per tick: the inclusive ±2 gate
            // first passes at Y=378 or Y=182, i.e. 49 ticks after the hit.
            var expected = (int)((MathF.Abs(GridY(targetRow) - GridY(2)) - 2f) / 2f);
            Log($"transit seed=0x{seed:X} dir={dir} targetRow={targetRow} hitAt={hitAt} expectedFirstAlignedTick={expected} aligned={alignedAt} preDir={preDirAtHit} post=({postRow},{postDir}) earlyChange={earlyChange} earlyDamage={earlyDamage}");
            Check($"transit seed=0x{seed:X} dir={dir}: new-row target untouched while |rowY-nutY|>2",
                hitAt > 0 && !earlyDamage && !earlyChange && alignedAt, $"hitAt={hitAt} aligned={alignedAt} earlyDamage={earlyDamage} earlyChange={earlyChange}");
            Check($"transit seed=0x{seed:X} dir={dir}: target is hit exactly on the first aligned tick ({expected})",
                hitAt == expected, $"hitAt={hitAt} expected={expected}");
            Check($"transit seed=0x{seed:X} dir={dir}: aligned hit reverses Direction using pre-hit state (UP<->DOWN), Row returns to 2",
                preDirAtHit == dir && postDir == -dir && postRow == 2, $"preDir={preDirAtHit} dir={dir} -> post=({postRow},{postDir})");
            rig.Dispose();
        }
    }

    private void ScenarioNewspaperShieldOnly()
    {
        var rig = NewRig(0x52B010u);
        var paper = SpawnZombie(rig, "Z_06", 2, 390f);
        var nut = Launch(rig, 0, 2);
        var firstShieldDrop = -1; var bodyChanged = -1; var shieldAtHit = -1; var bodyAtHit = -1; var preShield = 150;
        for (var t = 0; t < 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            rig.Runtime.Step();
            var s = Snap(rig, paper); if (s is null) break;
            if (firstShieldDrop < 0 && s.Value.ShieldHealth < preShield)
            {
                firstShieldDrop = t + 1; shieldAtHit = s.Value.ShieldHealth; bodyAtHit = s.Value.Health;
            }
            if (firstShieldDrop >= 0 && s.Value.Health < 270 && bodyChanged < 0) bodyChanged = t + 1;
        }
        var end = Snap(rig, paper);
        var alive = end is { IsAlive: true } e && e.Health == 270 && e.ShieldHealth == 0 && e.ShieldType == 0;
        Log($"newspaper hitTick={firstShieldDrop} shieldAtHit={shieldAtHit} bodyAtHit={bodyAtHit} bodyChangedTick={bodyChanged} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} type={end.Value.ShieldType}")}");
        Check("newspaper Z_06: bowling hit routes TakeShieldDamage(400) -> shield 150 to 0, absorbed 150, overflow discarded",
            firstShieldDrop > 0 && shieldAtHit == 0 && bodyAtHit == 270, $"tick={firstShieldDrop} shield={shieldAtHit} body={bodyAtHit}");
        Check("newspaper Z_06: body stays 270/alive with shield 0 at end of roll (not killed by 1800 full hit)",
            alive && bodyChanged < 0, $"bodyChangedTick={bodyChanged} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth}")}");
        rig.Dispose();
    }

    private void ScenarioDoorStraightIsShieldOnly()
    {
        var rig = NewRig(0x52B011u);
        var door = SpawnZombie(rig, "Z_07", 2, 390f);
        var nut = Launch(rig, 0, 2);
        var hitTick = -1; var shieldAtHit = -1; var bodyAtHit = -1; var dirAtHit = 0;
        for (var t = 0; t < 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pd = nut.Direction;
            rig.Runtime.Step();
            var s = Snap(rig, door); if (s is null) break;
            if (hitTick < 0 && s.Value.ShieldHealth < 1100)
            {
                hitTick = t + 1; shieldAtHit = s.Value.ShieldHealth; bodyAtHit = s.Value.Health; dirAtHit = pd;
            }
        }
        var end = Snap(rig, door);
        Log($"doorStraight hitTick={hitTick} preDir={dirAtHit} shieldAtHit={shieldAtHit} bodyAtHit={bodyAtHit} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} type={end.Value.ShieldType}")}");
        Check("door Z_07 with NOTREADY straight nut: original branch is TakeShieldDamage(400), not full 1800",
            hitTick > 0 && dirAtHit == 0 && shieldAtHit == 700 && bodyAtHit == 270, $"tick={hitTick} preDir={dirAtHit} shield={shieldAtHit} body={bodyAtHit}");
        Check("door Z_07 straight hit stays alive 270 body with shield 700 after the nut rolls away",
            end is { IsAlive: true, Health: 270, ShieldHealth: 700, ShieldType: 1 },
            end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} type={end.Value.ShieldType}");
        rig.Dispose();
    }

    // A genuinely bouncing nut (pre-hit state != NOTREADY) hitting DOOR takes TakeDamage(1800,0).
    // RateFps=0 keeps X at 100: after the first plain hit on row2 the nut takes 4 full row
    // transits (about 200 ticks) and returns to row2 aligned with Direction != 0.
    private void ScenarioDoorBouncedIsFull1800()
    {
        var rig = NewRig(0x52B012u);
        var fr = FreezeAt(rig, 0, 2, 100f, GridY(2));
        var nut = fr.Nut;
        var trigger = SpawnZombie(rig, "Z_01", 2, 100f);
        rig.Runtime.Step();
        var ts = Snap(rig, trigger);
        var firstDir = nut.Direction;
        Check("bounced-door setup: row2 plain trigger killed, nut leaves with Direction!=0",
            ts is { IsAlive: false } && Math.Abs(firstDir) == 1 && nut.Row == 2 + firstDir,
            $"triggerAlive={(ts?.IsAlive)} dir={firstDir} row={nut.Row}");
        var door = SpawnZombie(rig, "Z_07", 2, 100f);
        var hitTick = -1; var aligned = false; var preDir = 0; var shieldBeforeHit = 1100;
        var hitAlive = true; var hitHealth = -1; var hitShield = -1;
        for (var t = 1; t <= 260 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pr = nut.Row; var pd = nut.Direction;
            rig.Runtime.Step();
            var s = Snap(rig, door); if (s is null) break;
            if (hitTick < 0 && (s.Value.ShieldHealth < shieldBeforeHit || !s.Value.IsAlive))
            {
                hitTick = t; preDir = pd; aligned = pr == 2 && MathF.Abs(GridY(2) - nut.Y) <= 2f;
                hitAlive = s.Value.IsAlive; hitHealth = s.Value.Health; hitShield = s.Value.ShieldHealth;
            }
        }
        var end = Snap(rig, door);
        Log($"doorBounced hitTickAfterTrigger={hitTick} preDir={preDir} alignedRow2={aligned} hitAlive={hitAlive} hitBody={hitHealth} hitShield={hitShield} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} helmet={end.Value.HelmetHealth}")}");
        Check("door Z_07 hit by bounced nut (state DOWN/UP) on aligned Row2 takes full TakeDamage(1800) -> shield 0 and body 0",
            hitTick > 0 && aligned && preDir != 0 && !hitAlive && hitHealth == 0 && hitShield == 0,
            $"tick={hitTick} preDir={preDir} aligned={aligned} hitAlive={hitAlive} hitBody={hitHealth} hitShield={hitShield}");
        rig.Dispose();
    }

    private void ScenarioConeHelmetThenBody()
    {
        var rig = NewRig(0x52B013u);
        var cone = SpawnZombie(rig, "Z_02", 2, 390f);
        var nut = Launch(rig, 0, 2);
        var helmHitTick = -1; var helmAfterHit = -1; var bodyAfterHit = -1; var dirAtHit = 0;
        for (var t = 0; t < 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pd = nut.Direction;
            rig.Runtime.Step();
            var s = Snap(rig, cone); if (s is null) break;
            if (helmHitTick < 0 && s.Value.HelmetHealth < 370)
            {
                helmHitTick = t + 1; helmAfterHit = s.Value.HelmetHealth; bodyAfterHit = s.Value.Health; dirAtHit = pd;
            }
        }
        var afterFirst = Snap(rig, cone);
        Check("cone Z_02: first straight nut hit is TakeHelmDamage(900) -> helmet 0, body 270, still alive",
            helmHitTick > 0 && dirAtHit == 0 && helmAfterHit == 0 && bodyAfterHit == 270 &&
            afterFirst is { IsAlive: true, Health: 270, HelmetHealth: 0, HelmetType: 0 },
            $"tick={helmHitTick} preDir={dirAtHit} helm={helmAfterHit} body={bodyAfterHit} end={(afterFirst is null ? "removed" : $"alive={afterFirst.Value.IsAlive} helm={afterFirst.Value.HelmetHealth} body={afterFirst.Value.Health}")}");
        if (afterFirst is { IsAlive: true })
        {
            var nut2 = Launch(rig, 0, 2);
            var deathTick = -1;
            for (var t = 0; t < 400 && rig.Runtime.BowlingNuts.Contains(nut2); t++)
            {
                rig.Runtime.Step();
                var s = Snap(rig, cone);
                if (s is null || !s.Value.IsAlive) { deathTick = t + 1; break; }
            }
            Check("cone Z_02: a second straight nut now takes the no-helmet 1800 body branch and kills it",
                deathTick > 0, $"deathTickAfterSecondLaunch={deathTick} nuts={rig.Runtime.BowlingNuts.Count}");
        }
        rig.Dispose();
    }
}
