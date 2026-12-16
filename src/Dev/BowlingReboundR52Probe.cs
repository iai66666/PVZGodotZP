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
/// r52 Wall-nut Bowling collision / bounce probe. Boots the REAL generic wallnut_bowling
/// LevelRuntime (synthetic level id, no shipped level data), real ActorSceneBridge actors and
/// steps the actual 100 Hz runtime. Verifies:
///  - attack rect (mX,mY,60,80) vs zombie body rect (mX+36,rowTop,42,115), inclusive touching edges;
///  - continuous per-tick 2D collision during Y ±2 row transitions (former row-arrival gap sweep);
///  - r53 row scope: a straight/aligned ball only targets its own Row (the 115px body above
///    overlaps by 15px but is never hit); a bounced ball may use the row it is leaving only
///    while genuinely in transit (|rowY(nut.Row)-nut.Y| > 2), never any other neighbor;
///  - leftmost zombie body first;
///  - bouncing nut keeps ±2 px/tick Y interpolation, row transitions and boundary flips;
///  - contact latch: one damage per zombie per continuous overlap, unlocked on separation;
///  - a Conehead first loses its 370 helmet (900 helm-only, body 270 alive), the nut bounces off a
///    second zombie and then the same nut returns to kill the cone body (1800) after separation.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/BowlingReboundR52Probe.tscn
/// </summary>
public partial class BowlingReboundR52Probe : Node2D
{
    private int _checks;
    private int _failures;
    private int _nextLayer;
    private LevelAssets _assets = null!;
    private GameData _data = null!;
    private readonly List<int> _coneFirstDirections = new();

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "BOWLING52 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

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
        Id = "r52-bowling-synthetic",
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
        AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD" },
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
        var layer = new Node2D { Name = "BowlingR52Layer" + _nextLayer++ };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer,
            seed: seed, playerName: "Bowling52", deferStartupAudio: false,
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

    private static ActorSnapshot? Snap(Rig rig, int handle) =>
        rig.Combat.SnapshotActors().Where(s => s.Handle == handle).Cast<ActorSnapshot?>().FirstOrDefault();

    private static int SpawnZombie(Rig rig, string id, int row, float x)
    {
        var handle = rig.Bridge.Spawn(new ActorSpawnRequest(id, x, ZombieSpawnY(row), row, false, false, string.Empty, Array.Empty<string>()));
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

    private static bool RectsOverlap(BowlingNutState nut, in ActorSnapshot snapshot)
    {
        const float nutWidth = 60f;
        const float nutHeight = 80f;
        var zLeft = snapshot.X + ExplosionGeometry.ZombieBodyLeft;
        var zTop = snapshot.Y + ExplosionGeometry.ZombieBodyTop;
        var overlapX = MathF.Min(nut.X + nutWidth, zLeft + ExplosionGeometry.ZombieBodyWidth) - MathF.Max(nut.X, zLeft);
        var overlapY = MathF.Min(nut.Y + nutHeight, zTop + ExplosionGeometry.ZombieBodyHeight) - MathF.Max(nut.Y, zTop);
        return overlapX >= 0f && overlapY >= 0f;
    }

    private void Run()
    {
        ScenarioTouchingEdges();
        ScenarioKinematics();
        ScenarioLeftmostPriority();
        ScenarioCrossRowCoverage();
        ScenarioNoFalseRowBelow();
        ScenarioConeChain(0x52B001u);
        ScenarioConeChain(0x52B002u);
        Check("cone chain exercised both vertical bounce directions",
            _coneFirstDirections.Distinct().Count() == 2, $"dirs=[{string.Join(",", _coneFirstDirections)}]");
    }

    // Attack-rect edge inclusivity and exact 60x80 geometry against the body rect.
    private void ScenarioTouchingEdges()
    {
        // Horizontal: nut at x=100 -> attack right=160. Normal body left = zombie.X + 36.
        // zombie at 124 => body left 160 => overlapX == 0 (touch counts, original >= 0).
        var rig = NewRig();
        var nut = Launch(rig, 0, 2);
        nut.RateFps = 0f;
        nut.X = 100f;
        nut.Y = GridY(2);
        var touch = SpawnZombie(rig, "Z_01", 2, 124f);
        rig.Runtime.Step();
        var ts = Snap(rig, touch);
        Check("60-wide attack rect right edge touching body left (overlapX=0) hits",
            ts is { IsAlive: false }, ts is null ? "no snapshot" : $"alive={ts.Value.IsAlive} health={ts.Value.Health}");
        rig.Dispose();

        // 0.5 px beyond the right edge must NOT hit while the nut is stationary.
        rig = NewRig();
        nut = Launch(rig, 0, 2);
        nut.RateFps = 0f;
        nut.X = 100f;
        nut.Y = GridY(2);
        var gap = SpawnZombie(rig, "Z_01", 2, 124.5f);
        for (var i = 0; i < 12; i++) rig.Runtime.Step();
        var gs = Snap(rig, gap);
        Check("0.5px horizontal gap beyond attack right stays unhit", gs is { IsAlive: true },
            gs is null ? "no snapshot" : $"alive={gs.Value.IsAlive} health={gs.Value.Health}");
        rig.Dispose();

        // Vertical edge in a genuine transition state (r53): after a real row2→row3 bounce
        // Row=3, Direction=+1 and Y is still rising toward GridY(3)=380; Tick adds +2 first.
        // Start Y=298 -> after Step Y=300: attack rect [300,380], bottom 380 touches the row3
        // body top 380 exactly (overlapY == 0, original inclusive >=0 counts as contact).
        // r52's old static setup (Row=2, Direction=0, forced Y=300, zombie row3) was not a
        // transition at all: it asked a row2 ball to hit a row3 body with mismatched rows,
        // the same invalid geometry as the critic's row2-vs-row1 false hit.
        rig = NewRig();
        nut = Launch(rig, 0, 2);
        nut.RateFps = 0f;
        nut.X = 100f;
        nut.Row = 3;
        nut.Direction = 1;
        nut.Y = GridY(3) - 82f; // 298 -> Tick's +2 interpolation gives 300
        var vtouch = SpawnZombie(rig, "Z_01", 3, 100f);
        rig.Runtime.Step();
        var vts = Snap(rig, vtouch);
        Check("80-tall attack rect bottom touching row3 body top (overlapY=0) hits during genuine Row3 Y transition",
            vts is { IsAlive: false } && MathF.Abs(nut.Y - 300f) < 0.001f,
            vts is null ? "no snapshot" : $"alive={vts.Value.IsAlive} health={vts.Value.Health} y={nut.Y:F1} overlapY={300f + 80f - (ZombieSpawnY(3) + ExplosionGeometry.ZombieBodyTop):F1} rowBeforeBounceWas3 dirBeforeBounceWas+1");
        rig.Dispose();

        // Same genuine Row3 transit: start Y=297.5 -> after +2: 299.5, attack bottom 379.5,
        // 0.5px short of the row3 body top 380 on this tick -> no hit (overlapY == -0.5).
        // Only this exact tick is asserted: the next tick moves 2px into real contact, which
        // must hit. (The old mismatched-Row stationary ball could be stepped 12 times because
        // the row filter rejected it forever; that is no longer the scenario being probed.)
        rig = NewRig();
        nut = Launch(rig, 0, 2);
        nut.RateFps = 0f;
        nut.X = 100f;
        nut.Row = 3;
        nut.Direction = 1;
        nut.Y = GridY(3) - 82.5f; // 297.5 -> after +2: 299.5
        var vgap = SpawnZombie(rig, "Z_01", 3, 100f);
        rig.Runtime.Step();
        var vgs = Snap(rig, vgap);
        var vgsOverlapY = vgs is { } vg
            ? MathF.Min(nut.Y + 80f, vg.Y + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight) - MathF.Max(nut.Y, vg.Y + ExplosionGeometry.ZombieBodyTop)
            : float.NaN;
        Check("0.5px vertical gap beyond attack bottom in Row3 transit stays unhit (overlapY=-0.5)",
            vgs is { IsAlive: true } && MathF.Abs(nut.Y - 299.5f) < 0.001f && MathF.Abs(vgsOverlapY + 0.5f) < 0.001f,
            vgs is null ? "no snapshot" : $"alive={vgs.Value.IsAlive} health={vgs.Value.Health} y={nut.Y:F1} overlapY={vgsOverlapY:F1} row={nut.Row} dir={nut.Direction}");
        rig.Dispose();
    }

    // First hit, latch creation/release, ±2 Y interpolation, row advance, boundary reversal, exit.
    private void ScenarioKinematics()
    {
        var rig = NewRig(0x52B001u);
        var plain = SpawnZombie(rig, "Z_01", 2, 200f);
        var nut = Launch(rig, 0, 2);
        Check("launch state: x=40 y=280 row=2 dir=0 rate=12 wallnut",
            nut.X == 40f && nut.Y == 280f && nut.Row == 2 && nut.Direction == 0 && MathF.Abs(nut.RateFps - 12f) < 0.0001f && !nut.Explosive,
            $"x={nut.X} y={nut.Y} row={nut.Row} dir={nut.Direction} rate={nut.RateFps:F2}");

        var hitTick = -1;
        var hitX = 0f;
        var hitPrevRow = -1;
        var hitPrevDir = 0;
        var hitRow = -1;
        var hitDir = 0;
        var hitHealth = -1;
        for (var t = 0; t < 400; t++)
        {
            var pd = nut.Direction;
            var pr = nut.Row;
            rig.Runtime.Step();
            var s = Snap(rig, plain);
            if (hitTick < 0 && s is { IsAlive: false })
            {
                hitTick = t + 1;
                hitX = nut.X;
                hitPrevDir = pd;
                hitPrevRow = pr;
                hitRow = nut.Row;
                hitDir = nut.Direction;
                hitHealth = s.Value.Health;
                break;
            }
        }
        Check("row2 Z_01 at x=200 is killed by the first hit", hitTick > 0 && hitHealth == 0, $"tick={hitTick} health={hitHealth}");
        Check("first contact happens on the 60-wide attack rect edge (x in [176,180])", hitX >= 176f && hitX <= 180f, $"hitX={hitX:F2}");
        Check("first hit leaves a live bouncing nut; newDir=±1 and row=prevRow+newDir",
            rig.Runtime.BowlingNuts.Contains(nut) && Math.Abs(hitDir) == 1 && (hitPrevDir == 0 || hitDir == -hitPrevDir) && hitRow == hitPrevRow + hitDir,
            $"prevRow={hitPrevRow} prevDir={hitPrevDir} -> row={hitRow} dir={hitDir}");
        Check("first contact adds the target to the per-contact latch", nut.ContactHitHandles.Contains(plain),
            $"locks=[{string.Join(",", nut.ContactHitHandles)}] handle={plain}");

        var yBefore = nut.Y;
        var dirBefore = nut.Direction;
        rig.Runtime.Step();
        Check("dead target latch releases on the next tick", !nut.ContactHitHandles.Contains(plain),
            $"locks=[{string.Join(",", nut.ContactHitHandles)}]");
        Check("post-hit tick still interpolates Y by exactly ±2", MathF.Abs((nut.Y - yBefore) - 2f * dirBefore) < 0.001f,
            $"dy={nut.Y - yBefore:F3} dirBefore={dirBefore}");

        var yOk = 0;
        var yTotal = 0;
        var rowChanges = 0;
        var rowOk = 0;
        var flips = 0;
        var flipRows = new List<int>();
        var minRow = nut.Row;
        var maxRow = nut.Row;
        var maxStepY = 0f;
        for (var t = 0; t < 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pd = nut.Direction;
            var pr = nut.Row;
            var py = nut.Y;
            rig.Runtime.Step();
            if (pd != 0)
            {
                yTotal++;
                var dy = nut.Y - py;
                maxStepY = MathF.Max(maxStepY, MathF.Abs(dy));
                if (MathF.Abs(dy - 2f * pd) < 0.001f) yOk++;
            }
            if (nut.Row != pr)
            {
                rowChanges++;
                if (nut.Row == pr + nut.Direction) rowOk++;
            }
            if (pd != 0 && nut.Direction != pd)
            {
                flips++;
                flipRows.Add(pr);
            }
            minRow = Math.Min(minRow, nut.Row);
            maxRow = Math.Max(maxRow, nut.Row);
        }
        Check("Y interpolation remains exactly ±2px/tick after hit (no jump)", yTotal > 50 && yOk == yTotal && maxStepY <= 2.001f,
            $"ok={yOk}/{yTotal} maxStepY={maxStepY:F3}");
        Check("every row-target change follows the post-tick Direction", rowChanges > 0 && rowOk == rowChanges,
            $"ok={rowOk}/{rowChanges}");
        Check("no-target boundary reverses Direction at row 0/4", flips >= 1 && flipRows.All(r => r == 0 || r == 4),
            $"flips={flips} at=[{string.Join(",", flipRows)}]");
        Check("all Row values stay inside 0..rows-1", minRow >= 0 && maxRow <= 4, $"min={minRow} max={maxRow}");
        Check("bouncing nut keeps rolling until X>800 removal", !rig.Runtime.BowlingNuts.Contains(nut), $"x={nut.X:F1}");
        rig.Dispose();
    }

    private void ScenarioLeftmostPriority()
    {
        var rig = NewRig(0x52B003u);
        var left = SpawnZombie(rig, "Z_01", 2, 200f);
        var right = SpawnZombie(rig, "Z_01", 2, 215f);
        var nut = Launch(rig, 0, 2);
        var leftTick = -1;
        var rightTick = -1;
        for (var t = 0; t < 400 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            rig.Runtime.Step();
            if (leftTick < 0 && Snap(rig, left) is { IsAlive: false }) leftTick = t + 1;
            if (rightTick < 0 && Snap(rig, right) is { IsAlive: false }) rightTick = t + 1;
            if (leftTick > 0 && rightTick > 0) break;
        }
        Check("two simultaneously reachable zombies resolve leftmost body first, second on later tick",
            leftTick > 0 && rightTick > leftTick, $"leftTick={leftTick} rightTick={rightTick}");
        rig.Dispose();
    }

    // Previously missed row-arrival X positions (old code sampled row3 only at x≈288.8/510.6 at rate12).
    private void ScenarioCrossRowCoverage()
    {
        var targets = new[] { 320f, 340f, 360f, 380f, 400f, 420f, 430f };
        var hits = 0;
        var midHits = 0;
        var overlapAliveViolations = 0;
        foreach (var x in targets)
        {
            var rig = NewRig(0x52B001u);
            var first = SpawnZombie(rig, "Z_01", 2, 200f);
            var nut = Launch(rig, 0, 2);
            var firstDead = false;
            for (var t = 0; t < 200; t++)
            {
                rig.Runtime.Step();
                if (Snap(rig, first) is { IsAlive: false }) { firstDead = true; break; }
            }
            if (!firstDead)
            {
                Check($"coverage x={x:F0}: first zombie killed", false, "first hit missing");
                rig.Dispose();
                continue;
            }
            var row = nut.Row;
            var dir = nut.Direction;
            var second = SpawnZombie(rig, "Z_01", row, x);
            var secondDead = false;
            var deathDelta = -1f;
            var hitX = 0f;
            for (var t = 0; t < 400 && rig.Runtime.BowlingNuts.Contains(nut); t++)
            {
                rig.Runtime.Step();
                var s = Snap(rig, second);
                if (s is { IsAlive: false }) { secondDead = true; deathDelta = MathF.Abs(nut.Y - GridY(row)); hitX = nut.X; break; }
                if (s is { IsAlive: true } && RectsOverlap(nut, s.GetValueOrDefault())) overlapAliveViolations++;
            }
            if (secondDead)
            {
                hits++;
                if (deathDelta > 2f) midHits++;
            }
            GD.Print($"BOWLING52 crossrow x={x:F0} row={row} dir={dir} dead={secondDead} hitX={hitX:F1} absY-rowY={deathDelta:F1}");
            rig.Dispose();
        }
        Check("all former gap X positions (320..430) in arrival row are hit — no pass-through", hits == targets.Length,
            $"hits={hits}/{targets.Length}");
        Check("cross-row hits occur while |nut.Y - zombieRowY| > 2 (during ±2 Y interpolation)", midHits > 0,
            $"midRowHits={midHits}/{hits}");
        Check("no tick ends overlapping a live unlocked zombie without resolving the hit", overlapAliveViolations == 0,
            $"violations={overlapAliveViolations}");
    }

    private void ScenarioNoFalseRowBelow()
    {
        var rig = NewRig(0x52B001u);
        var below = SpawnZombie(rig, "Z_01", 3, 300f);
        var nut = Launch(rig, 0, 2);
        var sawOverlap = false;
        for (var t = 0; t < 600 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            rig.Runtime.Step();
            var s = Snap(rig, below);
            if (s is { IsAlive: true } && RectsOverlap(nut, s.GetValueOrDefault())) sawOverlap = true;
        }
        var alive = Snap(rig, below) is { IsAlive: true };
        Check("straight row2 roll does not hit row3 body (20px vertical gap; Row/Dir stay 2/0)",
            alive && !sawOverlap && nut.Row == 2 && nut.Direction == 0,
            $"alive={alive} sawOverlap={sawOverlap} row={nut.Row} dir={nut.Direction}");
        rig.Dispose();
    }

    private void ScenarioConeChain(uint seed)
    {
        var rig = NewRig(seed);
        var first = SpawnZombie(rig, "Z_01", 2, 200f);
        var nut = Launch(rig, 0, 2);
        var firstHitTick = -1;
        for (var t = 0; t < 400; t++)
        {
            rig.Runtime.Step();
            if (Snap(rig, first) is { IsAlive: false }) { firstHitTick = t + 1; break; }
        }
        Check($"cone-chain[{seed:X}]: first Z_01 killed and live nut starts a bounce",
            firstHitTick > 0 && rig.Runtime.BowlingNuts.Contains(nut) && Math.Abs(nut.Direction) == 1,
            $"tick={firstHitTick} dir={nut.Direction} row={nut.Row}");
        if (firstHitTick < 0) { rig.Dispose(); return; }

        var dir = nut.Direction;
        _coneFirstDirections.Add(dir);
        int coneRow;
        float coneX;
        float lureX;
        if (dir > 0) { coneRow = 3; coneX = 300f; lureX = 380f; }
        else { coneRow = 1; coneX = 250f; lureX = 320f; }
        var lure = SpawnZombie(rig, "Z_01", 2, lureX);
        var cone = SpawnZombie(rig, "Z_02", coneRow, coneX);
        var initialCone = Snap(rig, cone)!.Value;
        var initialLure = Snap(rig, lure)!.Value;
        Check($"cone-chain[{seed:X}] setup: cone 370helm/270body, lure alive, coneRow={coneRow}",
            initialCone.HelmetHealth == 370 && initialCone.HelmetType == 1 && initialCone.Health == 270 && initialCone.IsAlive && initialLure.IsAlive,
            $"helm={initialCone.HelmetHealth} type={initialCone.HelmetType} body={initialCone.Health} coneRow={coneRow} dir={dir}");

        var prevLure = initialLure;
        var prevCone = initialCone;
        var helmTick = -1;
        var lureTick = -1;
        var deathTick = -1;
        var helmDeltaY = -1f;
        var deathDeltaY = -1f;
        var lockAfterHelm = false;
        var releasedBeforeSecond = false;
        var helmEvents = 0;
        var deathEvents = 0;
        var hitDirChecks = 0;
        var hitDirOk = 0;
        var hitRowChecks = 0;
        var hitRowOk = 0;
        var log = new List<string>();

        for (var t = 0; t < 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            if (helmTick > 0 && deathTick < 0)
            {
                if (nut.ContactHitHandles.Contains(cone)) lockAfterHelm = true;
                else releasedBeforeSecond = true;
            }
            var pd = nut.Direction;
            var pr = nut.Row;
            var px = nut.X;
            var py = nut.Y;
            rig.Runtime.Step();
            var nowLure = Snap(rig, lure);
            var nowCone = Snap(rig, cone);
            if (nowLure is { } sl)
            {
                if (prevLure.IsAlive && !sl.IsAlive)
                {
                    lureTick = t + 1;
                    log.Add($"t{t + 1}:lure DEAD x={px:F1} y={py:F1}");
                    if (pd != 0) { hitDirChecks++; if (nut.Direction == -pd) hitDirOk++; }
                    hitRowChecks++; if (nut.Row == pr + nut.Direction) hitRowOk++;
                }
                prevLure = sl;
            }
            if (nowCone is { } sc)
            {
                if (prevCone.IsAlive && sc.IsAlive && prevCone.HelmetHealth > 0 && sc.HelmetHealth == 0)
                {
                    helmTick = t + 1;
                    helmEvents++;
                    helmDeltaY = MathF.Abs(nut.Y - GridY(coneRow));
                    log.Add($"t{t + 1}:cone helm 370->0 body={sc.Health} x={px:F1} y={py:F1} row={pr}->{nut.Row} dir={pd}->{nut.Direction}");
                    Check($"cone-chain[{seed:X}] first contact: 900 helm-only -> helm 0, body 270 still alive",
                        sc.HelmetHealth == 0 && sc.Health == 270 && sc.IsAlive && !sc.HasHelmet,
                        $"helm={sc.HelmetHealth} body={sc.Health} alive={sc.IsAlive}");
                    Check($"cone-chain[{seed:X}] cone hit while crossing rows (|Y - coneRowY|={helmDeltaY:F1} > 2), not on a row-arrival tick",
                        helmDeltaY > 2f, $"deltaY={helmDeltaY:F1}");
                    Check($"cone-chain[{seed:X}] first cone hit enters contact latch and reverses bounce",
                        nut.ContactHitHandles.Contains(cone) && nut.Direction == -pd && nut.Row == pr + nut.Direction,
                        $"locked={nut.ContactHitHandles.Contains(cone)} dir={pd}->{nut.Direction} row={pr}->{nut.Row}");
                    hitDirChecks++; if (pd != 0 && nut.Direction == -pd) hitDirOk++;
                    hitRowChecks++; if (nut.Row == pr + nut.Direction) hitRowOk++;
                }
                if (prevCone.IsAlive && !sc.IsAlive)
                {
                    deathTick = t + 1;
                    deathEvents++;
                    deathDeltaY = MathF.Abs(nut.Y - GridY(coneRow));
                    log.Add($"t{t + 1}:cone DEAD body={sc.Health} x={px:F1} y={py:F1} row={pr}->{nut.Row} dir={pd}->{nut.Direction}");
                    hitDirChecks++; if (pd != 0 && nut.Direction == -pd) hitDirOk++;
                    hitRowChecks++; if (nut.Row == pr + nut.Direction) hitRowOk++;
                }
                prevCone = sc;
            }
        }

        Check($"cone-chain[{seed:X}] event order: first plain -> cone helm -> lure plain -> cone body",
            helmTick > 0 && lureTick > helmTick && deathTick > lureTick,
            $"firstHitTick={firstHitTick}; +{helmTick} helm, +{lureTick} lure, +{deathTick} coneDeath (ticks after first hit)");
        Check($"cone-chain[{seed:X}] cone was locked after first hit, unlocked on separation before second hit",
            lockAfterHelm && releasedBeforeSecond, $"lockedAfterHelm={lockAfterHelm} releasedBeforeSecond={releasedBeforeSecond}");
        Check($"cone-chain[{seed:X}] second cone hit is a later separated contact (gap >= 30 ticks; not a same-contact repeat)",
            helmTick > 0 && deathTick - helmTick >= 30, $"gap={deathTick - helmTick} helmDeltaY={helmDeltaY:F1} deathDeltaY={deathDeltaY:F1}");
        Check($"cone-chain[{seed:X}] exactly two cone contacts: one helm strip, one body kill",
            helmEvents == 1 && deathEvents == 1, $"helmEvents={helmEvents} deathEvents={deathEvents}");
        var endCone = Snap(rig, cone);
        var endLure = Snap(rig, lure);
        var endFirst = Snap(rig, first);
        var coneEndOk = endCone is null || (!endCone.Value.IsAlive && endCone.Value.Health == 0 && endCone.Value.HelmetHealth == 0);
        var lureEndOk = endLure is null || !endLure.Value.IsAlive;
        var firstEndOk = endFirst is null || !endFirst.Value.IsAlive;
        Check($"cone-chain[{seed:X}] end state: cone dead 0/0, lure dead, first dead",
            coneEndOk && lureEndOk && firstEndOk,
            $"cone={(endCone is null ? "removed" : $"alive={endCone.Value.IsAlive} body={endCone.Value.Health} helm={endCone.Value.HelmetHealth}")} " +
            $"lure={(endLure is null ? "removed" : endLure.Value.IsAlive.ToString())} first={(endFirst is null ? "removed" : endFirst.Value.IsAlive.ToString())}");
        Check($"cone-chain[{seed:X}] all 3 bounces flip Direction and update Row=oldRow+newDir",
            hitDirChecks == 3 && hitDirOk == 3 && hitRowChecks == 3 && hitRowOk == 3,
            $"dir={hitDirOk}/{hitDirChecks} row={hitRowOk}/{hitRowChecks}");
        GD.Print($"BOWLING52 cone[{seed:X}] dir={dir} first={firstHitTick} coneRow={coneRow} coneX={coneX:F0} lureX={lureX:F0} :: {string.Join(" | ", log)}");
        rig.Dispose();
    }
}
