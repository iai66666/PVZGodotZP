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

/// <summary>critic-r52 independent edge probe: straight bowling nut aligned on row2 vs a zombie in row1 (above).</summary>
public partial class CriticR52BowlingRowProbe : Node2D
{
    private LevelAssets _assets = null!;
    private GameData _data = null!;
    private int _checks, _failures, _nextLayer;
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "CRITIC52 BOWL " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }
    public override void _Ready()
    {
        try { _assets = new LevelAssets(); _data = GameDataLoader.LoadEmbedded(); RunAll(); }
        catch (Exception ex) { _failures++; GD.PrintErr("CRITIC52 BOWL EXCEPTION " + ex); }
        GD.Print($"CRITIC52 BOWL SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }
    private sealed class Rig
    {
        public LevelRuntime Runtime = null!; public ActorSceneBridge Bridge = null!; public Node2D Layer = null!;
        public void Dispose() { Bridge.Clear(); Layer.QueueFree(); }
    }
    private LevelDefinition SyntheticDefinition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion, Index = 1, Id = "r52-critic-bowling-synthetic",
        Area = 1, Sub = 1, Type = "adventure", IsMinigame = true, MinigameMode = "wallnut_bowling",
        ConveyorMode = "weighted_pool",
        Conveyor = new LevelConveyorDefinition
        {
            Enabled = true, Free = true, SlotCapacity = 10,
            InitialCards = new List<string> { "WALL_NUT", "WALL_NUT" }, StartCountdownTicks = 1000000,
            Pool = new List<LevelConveyorPoolEntryDefinition> { new() { CardId = "WALL_NUT", Weight = 1 } },
        },
        WallnutBowling = new LevelWallnutBowlingDefinition { AllowedColumns = new List<int> { 0, 1, 2 }, MinAnimRate = 12f, MaxAnimRate = 12f },
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 5, PlayableRows = new List<int> { 0, 1, 2, 3, 4 } },
        StartingSun = 50,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "WALL_NUT" } },
        AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 1000000,
            Script = new List<LevelScriptWaveDefinition> { new() { Countdown = 1000000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } },
        },
    };
    private Rig NewRig(uint seed = 0x52C001u)
    {
        var definition = SyntheticDefinition(); var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "CriticBowlingLayer" + _nextLayer++ }; AddChild(layer);
        var bridge = new ActorSceneBridge(_assets); var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer, seed: seed, playerName: "Critic52", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } }, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "WALL_NUT" });
        var guard = 0; while (runtime.Phase != LevelPhase.Battle && guard++ < 5000) runtime.Step();
        if (runtime.Phase != LevelPhase.Battle || !runtime.WallnutBowlingActive) throw new InvalidOperationException("no battle");
        return new Rig { Runtime = runtime, Bridge = bridge, Layer = layer };
    }
    private static float GridY(int row) => BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
    private static ActorSnapshot? Snap(Rig rig, int handle) => rig.Bridge.SnapshotActors().Where(s => s.Handle == handle).Cast<ActorSnapshot?>().FirstOrDefault();
    private static int SpawnZombie(Rig rig, string id, int row, float x) => rig.Bridge.Spawn(new ActorSpawnRequest(id, x, GridY(row) - 40f, row, false, false, string.Empty, Array.Empty<string>())).Id;
    private static BowlingNutState Launch(Rig rig, int col, int row)
    {
        rig.Runtime.SelectBattleCard(0); var ok = rig.Runtime.TryPlantSelected(col, row);
        if (!ok) throw new InvalidOperationException("launch failed"); return rig.Runtime.BowlingNuts[^1];
    }
    private void Roll(int zombieRow, string label)
    {
        var rig = NewRig();
        var z = SpawnZombie(rig, "Z_01", zombieRow, 360f);
        var nut = Launch(rig, 0, 2);
        var hitTick = -1; float hitX = 0, hitNutY = 0, hitZx = 0; var nutYRow = GridY(2);
        var s0 = Snap(rig, z);
        GD.Print($"CRITIC52 BOWL INFO {label} start nut=({nut.X},{nut.Y}) row={nut.Row} dir={nut.Direction}; zombieRow={zombieRow} zombie=({s0?.X},{s0?.Y}) bodyTop={s0?.Y + ExplosionGeometry.ZombieBodyTop} bodyBottom={s0?.Y + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight}; ballY=[{nut.Y},{nut.Y + 80}]");
        for (var t = 1; t <= 600 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            rig.Runtime.Step();
            var s = Snap(rig, z);
            if (hitTick < 0 && (s is null || !s.Value.IsAlive)) { hitTick = t; hitX = nut.X; hitNutY = nut.Y; hitZx = s?.X ?? -1; }
        }
        var end = Snap(rig, z);
        var alive = end is { IsAlive: true };
        GD.Print($"CRITIC52 BOWL RESULT {label} alive={alive} hitTick={hitTick} hitNutX={hitX:F1} hitNutY={hitNutY:F1} nutRow={nut.Row} nutDir={nut.Direction} rowY={nutYRow} endHealth={(end?.Health.ToString() ?? "removed")}");
        if (zombieRow == 1) Check("straight row2 nut must not hit zombie in row1 (above) [original FindTargetZombie requires zombie.Row==plant.Row]", alive, $"alive={alive} hitTick={hitTick} hitNutX={hitX:F1} hitNutY={hitNutY:F1} zX={(end?.X ?? hitZx):F1}");
        else if (zombieRow == 3) Check("straight row2 nut does not hit zombie in row3 below (control)", alive, $"alive={alive} hitTick={hitTick}");
        else if (zombieRow == 2) Check("straight row2 nut kills zombie in same row (positive control)", !alive, $"alive={alive} hitTick={hitTick} hitNutX={hitX:F1}");
        rig.Dispose();
    }
    private void RunAll()
    {
        Roll(2, "same-row-control");
        Roll(3, "below-control");
        Roll(1, "above-row1");
        Roll(1, "above-row1-repeat");
        // r53 additions: keep the genuine row2->3 transit improvement and prove the row above
        // stays safe for bounced nuts as well (its tall body geometrically overlaps them too).
        TransitionRow2To3AtFormerMiss();
        BounceDoesNotHitRowAbove("bounce-down-row1-trap", 0x52B001u, 1, 1, 200f);
        // CriticR52 rig defers startup audio, so the shared RNG stream differs from the R52
        // probe rig; pick a deterministic seed whose first real bounce goes up in THIS rig.
        BounceDoesNotHitRowAbove("bounce-up-row0-trap", FindBounceSeed(-1, 0x52B002u, 0, 212f), -1, 0, 212f);
    }

    private uint FindBounceSeed(int wantedDirection, uint startSeed, int trapRow, float trapX)
    {
        for (var seed = startSeed; seed < startSeed + 0x100u; seed++)
        {
            var rig = NewRig(seed);
            var trigger = SpawnZombie(rig, "Z_01", 2, 200f);
            // Same spawn order as BounceDoesNotHitRowAbove: spawning the trap consumes shared
            // RNG draws, so the seed must be chosen with that exact scenario in place.
            SpawnZombie(rig, "Z_01", trapRow, trapX);
            var nut = Launch(rig, 0, 2);
            var gotDirection = 0;
            for (var t = 0; t < 200; t++)
            {
                rig.Runtime.Step();
                if (Snap(rig, trigger) is { IsAlive: false }) { gotDirection = nut.Direction; break; }
            }
            var gotRow = nut.Row;
            rig.Dispose();
            if (gotDirection == wantedDirection && gotRow == 2 + wantedDirection)
            {
                GD.Print($"CRITIC52 BOWL INFO found bounce seed=0x{seed:X} after first row2 hit: row={gotRow} dir={gotDirection}");
                return seed;
            }
        }
        throw new InvalidOperationException($"no seed found for bounce direction {wantedDirection}");
    }

    private static bool AabbOverlap(BowlingNutState nut, in ActorSnapshot s, out float overlapY)
    {
        var zLeft = s.X + ExplosionGeometry.ZombieBodyLeft;
        var zTop = s.Y + ExplosionGeometry.ZombieBodyTop;
        var overlapX = MathF.Min(nut.X + 60f, zLeft + ExplosionGeometry.ZombieBodyWidth) - MathF.Max(nut.X, zLeft);
        overlapY = MathF.Min(nut.Y + 80f, zTop + ExplosionGeometry.ZombieBodyHeight) - MathF.Max(nut.Y, zTop);
        return overlapX >= 0f && overlapY >= 0f;
    }

    // r53: the fix must not regress into "only the aligned arrival tick matters". After the real
    // row2 hit rebounds down (Row=3, Direction=+1), a row3 target at low X is struck while the nut
    // is still interpolating toward row3. These X positions were missed by the pre-r52 code
    // (which only sampled row3 at its aligned arrival X, to the right of these bodies).
    private void TransitionRow2To3AtFormerMiss()
    {
        const uint seed = 0x52B001u;
        var control = NewRig(seed);
        var controlTrigger = SpawnZombie(control, "Z_01", 2, 200f);
        var controlNut = Launch(control, 0, 2);
        var controlHit = -1;
        for (var t = 1; t <= 400; t++)
        {
            control.Runtime.Step();
            if (Snap(control, controlTrigger) is { IsAlive: false }) { controlHit = t; break; }
        }
        var alignedX = -1f;
        for (var t = 0; t < 400 && control.Runtime.BowlingNuts.Contains(controlNut); t++)
        {
            var beforeRow = controlNut.Row;
            control.Runtime.Step();
            if (beforeRow == 3 && controlNut.Row == 4) { alignedX = controlNut.X; break; }
        }
        control.Dispose();
        GD.Print($"CRITIC52 BOWL INFO transition-control firstHitTick={controlHit} row3AlignedArrivalX={alignedX:F1} (only tick old code checked row3 with row filter)");

        foreach (var targetX in new[] { 150f, 170f, 185f, 200f })
        {
            var rig = NewRig(seed);
            var trigger = SpawnZombie(rig, "Z_01", 2, 200f);
            var nut = Launch(rig, 0, 2);
            var triggerTick = -1;
            for (var t = 1; t <= 400; t++)
            {
                rig.Runtime.Step();
                if (Snap(rig, trigger) is { IsAlive: false }) { triggerTick = t; break; }
            }
            var armed = triggerTick > 0 && nut.Row == 3 && nut.Direction == 1;
            if (!armed)
            {
                Check($"transition x={targetX:F0}: row2 hit rebounds down into Row3", false, $"triggerTick={triggerTick} row={nut.Row} dir={nut.Direction}");
                rig.Dispose();
                continue;
            }
            var target = SpawnZombie(rig, "Z_01", 3, targetX);
            var dead = false;
            var delta = -1;
            var preRow = -1;
            var preDir = 0;
            float deathX = 0, deathY = 0;
            for (var t = 1; t <= 300 && rig.Runtime.BowlingNuts.Contains(nut); t++)
            {
                preRow = nut.Row;
                preDir = nut.Direction;
                rig.Runtime.Step();
                if (Snap(rig, target) is { IsAlive: false }) { dead = true; delta = t; deathX = nut.X; deathY = nut.Y; break; }
            }
            var bodyLeft = targetX + ExplosionGeometry.ZombieBodyLeft;
            var alignedOverlapX = MathF.Min(alignedX + 60f, bodyLeft + ExplosionGeometry.ZombieBodyWidth) - MathF.Max(alignedX, bodyLeft);
            var deltaY = MathF.Abs(deathY - GridY(3));
            var detail = $"dead={dead} delta={delta} preRow={preRow} preDir={preDir} deathX={deathX:F1} deathY={deathY:F1} abs(Y-row3Y)={deltaY:F1} rowAfter={nut.Row} dirAfter={nut.Direction} oldAlignedX={alignedX:F1} oldAlignedOverlapX={alignedOverlapX:F2}";
            GD.Print($"CRITIC52 BOWL INFO transition x={targetX:F0} {detail}");
            Check($"row2->3 transition hits row3 x={targetX:F0} that old aligned-only sampling at X={alignedX:F1} would miss",
                dead && delta > 0 && preRow == 3 && preDir == 1 && deltaY > 2f && alignedX > 0f && alignedOverlapX < 0f && deathX < alignedX,
                detail);
            if (dead)
                Check($"transition x={targetX:F0}: hit while Row3 target is still >2px off its row; rebound becomes Row2 dir -1",
                    preRow == 3 && preDir == 1 && deltaY > 2f && nut.Row == 2 && nut.Direction == -1,
                    $"preRow={preRow} preDir={preDir} rowAfter={nut.Row} dirAfter={nut.Direction} abs(Y-row3Y)={deltaY:F1}");
            rig.Dispose();
        }
    }

    // r53: after a real bounce the ball is physically inside the tall bodies of neighboring rows
    // for several ticks. A trap in the row directly above the source/destination at the same
    // column overlaps its 60x80 rect yet must never be hit: only the destination row and (while
    // genuinely in transit) the row being left are eligible targets.
    private void BounceDoesNotHitRowAbove(string label, uint seed, int expectedDir, int trapRow, float trapX)
    {
        var rig = NewRig(seed);
        var trigger = SpawnZombie(rig, "Z_01", 2, 200f);
        var trap = SpawnZombie(rig, "Z_01", trapRow, trapX);
        var nut = Launch(rig, 0, 2);
        var firstTick = -1;
        var trapTick = -1;
        var bounceDir = 0;
        var bounceRow = -1;
        var ignoredOverlapTicks = 0;
        var maxIgnoredOverlapY = float.NegativeInfinity;
        var maxIgnoredAtRow = -1;
        var maxIgnoredAtDir = 0;
        var maxIgnoredAtY = 0f;
        for (var t = 1; t <= 600 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            // Row/Direction used by FindTargetZombie on this tick: before Step's state machine
            // may advance Row at an aligned tick. Y below is the post-interpolation Y.
            var collisionRow = nut.Row;
            var collisionDir = nut.Direction;
            rig.Runtime.Step();
            if (firstTick < 0 && Snap(rig, trigger) is { IsAlive: false }) { firstTick = t; bounceDir = nut.Direction; bounceRow = nut.Row; }
            var ts = Snap(rig, trap);
            if (ts is { IsAlive: false } && trapTick < 0) trapTick = t;
            if (ts is { IsAlive: true } s && AabbOverlap(nut, s, out var overlapY))
            {
                ignoredOverlapTicks++;
                if (overlapY > maxIgnoredOverlapY) { maxIgnoredOverlapY = overlapY; maxIgnoredAtRow = collisionRow; maxIgnoredAtDir = collisionDir; maxIgnoredAtY = nut.Y; }
            }
        }
        var endTrap = Snap(rig, trap);
        var trapAlive = endTrap is { IsAlive: true };
        var endHealth = endTrap?.Health ?? -1;
        var bounceOk = firstTick > 0 && bounceDir == expectedDir && bounceRow == 2 + expectedDir;
        GD.Print($"CRITIC52 BOWL INFO {label} seed=0x{seed:X} bounceTick={firstTick} bounceRow={bounceRow} bounceDir={bounceDir} trapRow={trapRow} trapX={trapX:F0} trapAlive={trapAlive} trapEndHealth={endHealth} trapDiedTick={trapTick} ignoredOverlapTicks={ignoredOverlapTicks} maxIgnoredOverlapY={maxIgnoredOverlapY:F1} collisionRow={maxIgnoredAtRow} collisionDir={maxIgnoredAtDir} postStepY={maxIgnoredAtY:F1} nutEndRow={nut.Row} nutEndDir={nut.Direction} nutEndX={nut.X:F1}");
        Check($"{label}: real rebound enters Row {2 + expectedDir} with Direction {expectedDir}", bounceOk, $"bounceTick={firstTick} row={bounceRow} dir={bounceDir}");
        Check($"{label}: row{trapRow} trap at the same column stays alive for the whole roll although its tall body geometrically overlaps the ball",
            trapAlive && trapTick < 0 && ignoredOverlapTicks > 0,
            $"alive={trapAlive} health={endHealth} diedTick={trapTick} ignoredOverlapTicks={ignoredOverlapTicks} maxOverlapY={maxIgnoredOverlapY:F1}");
        rig.Dispose();
    }
}
