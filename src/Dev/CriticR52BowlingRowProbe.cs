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
/// r60-bowling: CriticR52BowlingRowProbe rewritten to the ORIGINAL UpdateBowling oracle.
/// Kept valid parts: straight aligned row2 nut only targets Row 2 (positive control) and
/// never row1/row3; rows are not inferred from the tall 115px body AABB.
/// Reversed r53 assertions: a real Row2->Row3 bounce only looks at Row3 on its aligned
/// tick; former gap X=150..200 are NOT hit mid-transit, while a target overlapping the
/// aligned arrival X IS hit on that exact aligned tick. A trap parked in the leaving row
/// or another tall-body-overlapping row is hit only when that row is aligned.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/CriticR52BowlingRowProbe.tscn
/// </summary>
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
    private void Log(string s) => GD.Print("CRITIC52 BOWL INFO " + s);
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
        public IActorCombatBridge Combat => Bridge;
        public void Dispose() { Bridge.Clear(); Layer.QueueFree(); }
    }
    private LevelDefinition SyntheticDefinition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion, Index = 1, Id = "r60-critic-bowling-synthetic",
        Area = 1, Sub = 1, Type = "adventure", IsMinigame = true, MinigameMode = "wallnut_bowling",
        ConveyorMode = "weighted_pool",
        Conveyor = new LevelConveyorDefinition
        {
            Enabled = true, Free = true, SlotCapacity = 10,
            InitialCards = new List<string> { "WALL_NUT", "WALL_NUT", "WALL_NUT", "WALL_NUT" }, StartCountdownTicks = 1000000,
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
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer, seed: seed, playerName: "Critic60", deferStartupAudio: true,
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
    private static BowlingNutState Freeze(Rig rig, int row, float x, float y)
    {
        var nut = Launch(rig, 0, row); nut.RateFps = 0f; nut.AnimTime = 0f; nut.X = x; nut.Y = y; return nut;
    }
    private static bool Aligned(int row, float nutY) => MathF.Abs(GridY(row) - nutY) <= 2f;

    private void Roll(int zombieRow, string label)
    {
        var rig = NewRig();
        var z = SpawnZombie(rig, "Z_01", zombieRow, 360f);
        var nut = Launch(rig, 0, 2);
        var hitTick = -1; float hitX = 0, hitNutY = 0, hitZx = 0; var nutYRow = GridY(2);
        var s0 = Snap(rig, z);
        Log($"{label} start nut=({nut.X},{nut.Y}) row={nut.Row} dir={nut.Direction}; zombieRow={zombieRow} z=({s0?.X},{s0?.Y}) body=[{s0?.X + ExplosionGeometry.ZombieBodyLeft},{s0?.X + ExplosionGeometry.ZombieBodyLeft + ExplosionGeometry.ZombieBodyWidth}] ballX=[{nut.X},{nut.X + 60}]");
        for (var t = 1; t <= 600 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            rig.Runtime.Step();
            var s = Snap(rig, z);
            if (hitTick < 0 && (s is null || !s.Value.IsAlive)) { hitTick = t; hitX = nut.X; hitNutY = nut.Y; hitZx = s?.X ?? -1; }
        }
        var end = Snap(rig, z);
        var alive = end is { IsAlive: true };
        Log($"{label} alive={alive} hitTick={hitTick} hitNutX={hitX:F1} hitNutY={hitNutY:F1} endHealth={(end?.Health.ToString() ?? "removed")}");
        if (zombieRow == 1) Check("straight row2 nut must not hit zombie in row1 above (original FindTargetZombie requires zombie.Row==plant.Row)", alive, $"alive={alive} hitTick={hitTick} hitX={hitX:F1}");
        else if (zombieRow == 3) Check("straight row2 nut does not hit zombie in row3 below (control)", alive, $"alive={alive} hitTick={hitTick}");
        else if (zombieRow == 2) Check("straight row2 nut kills zombie in same row (positive control)", !alive, $"alive={alive} hitTick={hitTick} hitX={hitX:F1}");
        rig.Dispose();
    }

    private void RunAll()
    {
        Roll(2, "same-row-control");
        Roll(3, "below-control");
        Roll(1, "above-row1");
        Roll(1, "above-row1-repeat");
        TransitOldRowTrapSurvivesUntilAlignedReturn();
        Row2To3FormerMissPositionsNowSurvive();
        AlignedArrivalStillHitsRow3();
        OtherSideRowTrapOnlyHitWhenThatRowIsAligned();
    }

    // Old r53 allowed the leaving row (nut.Row - nut.Direction) for the whole transit.
    // Original only queries the CURRENT Row after it is aligned; the trap in old row2
    // stays alive through every transit tick and is hit only when the nut returns to
    // row2 with |GridY(2)-Y|<=2 (about 199 ticks after the trigger).
    private void TransitOldRowTrapSurvivesUntilAlignedReturn()
    {
        var rig = NewRig(0x52C101u);
        var nut = Freeze(rig, 2, 100f, GridY(2));
        var trigger = SpawnZombie(rig, "Z_01", 2, 100f);
        rig.Runtime.Step();
        var ts = Snap(rig, trigger);
        var dir = nut.Direction;
        Check("old-row trap setup: trigger Z_01 killed, nut bouncing with Direction +/-1",
            ts is { IsAlive: false } && Math.Abs(dir) == 1 && nut.Row == 2 + dir, $"dir={dir} row={nut.Row}");
        var trap = SpawnZombie(rig, "Z_01", 2, 100f);
        var deathTick = -1; var deathPreRow = -1; var deathAligned = false; var offAlignedStateChanges = 0; var stateChanges = 0;
        for (var t = 1; t <= 300 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pr = nut.Row; var pd = nut.Direction;
            rig.Runtime.Step();
            var s = Snap(rig, trap);
            if ((s is null || !s.Value.IsAlive) && deathTick < 0)
            {
                deathTick = t; deathPreRow = pr; deathAligned = pr == 2 && Aligned(2, nut.Y);
            }
            if (nut.Row != pr || nut.Direction != pd)
            {
                stateChanges++;
                if (!Aligned(pr, nut.Y)) offAlignedStateChanges++;
            }
        }
        Log($"oldRowTrap deathTickAfterTrigger={deathTick} preRow={deathPreRow} alignedRow2={deathAligned} nutY={nut.Y:F1} stateChanges={stateChanges} offAligned={offAlignedStateChanges}");
        Check("leaving-row trap is NOT hit during transit; dies only when Row2 is aligned again on the return",
            deathTick > 100 && deathPreRow == 2 && deathAligned, $"deathTick={deathTick} preRow={deathPreRow} aligned={deathAligned}");
        Check("all nut Direction/Row changes before that legal hit were on aligned ticks", stateChanges > 0 && offAlignedStateChanges == 0,
            $"changes={stateChanges} offAligned={offAlignedStateChanges}");
        rig.Dispose();
    }

    private uint FindFirstDownSeed(uint startSeed)
    {
        for (var seed = startSeed; seed < startSeed + 0x400u; seed++)
        {
            var rig = NewRig(seed);
            var z = SpawnZombie(rig, "Z_01", 2, 200f);
            var nut = Launch(rig, 0, 2);
            var hit = -1;
            for (var t = 1; t <= 300; t++) { rig.Runtime.Step(); if (Snap(rig, z) is { IsAlive: false }) { hit = t; break; } }
            var ok = hit > 0 && nut.Direction == 1 && nut.Row == 3; rig.Dispose();
            if (ok) { Log($"found row2->3 seed=0x{seed:X}"); return seed; }
        }
        throw new InvalidOperationException("no down-bounce seed found");
    }

    private (int triggerHitTick, int alignedTick, float alignedX) MeasureRow3Arrival(uint seed)
    {
        var rig = NewRig(seed);
        var trigger = SpawnZombie(rig, "Z_01", 2, 200f);
        var nut = Launch(rig, 0, 2);
        var hit = -1; var aligned = -1; var alignedX = 0f;
        for (var t = 1; t <= 400 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pr = nut.Row;
            rig.Runtime.Step();
            if (hit < 0 && Snap(rig, trigger) is { IsAlive: false }) hit = t;
            if (hit > 0 && pr == 3 && Aligned(3, nut.Y)) { aligned = t; alignedX = nut.X; break; }
        }
        rig.Dispose();
        return (hit, aligned, alignedX);
    }

    // The old critic/r52 probes asserted Row3 targets at X=150..200 must die while the nut
    // is still >2px from Row3Y. Original UpdateBowling returns before FindTargetZombie in
    // that interval, so those former-gap positions are simply missed by this bounce's
    // single aligned Row3 sample (they remain alive).
    private void Row2To3FormerMissPositionsNowSurvive()
    {
        var seed = FindFirstDownSeed(0x52C201u);
        var (triggerHitTick, alignedTick, alignedX) = MeasureRow3Arrival(seed);
        Log($"control seed=0x{seed:X} triggerHitTick={triggerHitTick} row3AlignedTick={alignedTick} row3AlignedX={alignedX:F2}");
        Check("control: real Row2 trigger hit enters Row3 bounce and has an aligned Row3 arrival tick",
            triggerHitTick > 0 && alignedTick > triggerHitTick && alignedX > 0f, $"hit={triggerHitTick} aligned={alignedTick} x={alignedX:F2}");
        foreach (var targetX in new[] { 150f, 170f, 185f, 200f })
        {
            var rig = NewRig(seed);
            var trigger = SpawnZombie(rig, "Z_01", 2, 200f);
            var nut = Launch(rig, 0, 2);
            var triggerTick = -1;
            for (var t = 1; t <= 400 && rig.Runtime.BowlingNuts.Contains(nut); t++)
            {
                rig.Runtime.Step();
                if (Snap(rig, trigger) is { IsAlive: false }) { triggerTick = t; break; }
            }
            if (triggerTick < 0 || nut.Row != 3 || nut.Direction != 1)
            {
                Check($"former-miss x={targetX:F0}: real Row2 hit rebounds down into Row3", false, $"triggerTick={triggerTick} row={nut.Row} dir={nut.Direction}");
                rig.Dispose(); continue;
            }
            var target = SpawnZombie(rig, "Z_01", 3, targetX);
            var diedAt = -1; var sawAligned = false; var row3AlignedX = 0f;
            for (var t = 1; t <= 200 && rig.Runtime.BowlingNuts.Contains(nut); t++)
            {
                var pr = nut.Row;
                rig.Runtime.Step();
                var s = Snap(rig, target);
                if (s is null || !s.Value.IsAlive) { diedAt = t; break; }
                if (pr == 3 && Aligned(3, nut.Y)) { sawAligned = true; row3AlignedX = nut.X; break; }
            }
            var bodyLeft = targetX + ExplosionGeometry.ZombieBodyLeft;
            var overlap = MathF.Min(alignedX + 60f, bodyLeft + ExplosionGeometry.ZombieBodyWidth) - MathF.Max(alignedX, bodyLeft);
            var end = Snap(rig, target);
            Log($"formerMiss x={targetX:F0} diedAt={diedAt} sawAlignedTick={sawAligned} alignedX={row3AlignedX:F2} expectedOverlapXAtAlignment={overlap:F2} aliveAtAlignedTick={(end is { IsAlive: true })} ");
            Check($"former r53 gap x={targetX:F0} is NOT hit during Row3 transit; survives the aligned Row3 sample (attack overlapX={overlap:F1}<0)",
                diedAt < 0 && sawAligned && end is { IsAlive: true, Health: 270 } && overlap < 0f,
                $"diedAt={diedAt} sawAligned={sawAligned} overlapX={overlap:F2} alive={(end?.IsAlive.ToString() ?? "removed")}");
            rig.Dispose();
        }
    }

    private void AlignedArrivalStillHitsRow3()
    {
        var seed = FindFirstDownSeed(0x52C201u);
        var (triggerHitTick, alignedTick, alignedX) = MeasureRow3Arrival(seed);
        var targetX = alignedX - 40f; // body [alignedX-4, alignedX+38], aligned attack [alignedX, alignedX+60]
        var rig = NewRig(seed);
        var trigger = SpawnZombie(rig, "Z_01", 2, 200f);
        var nut = Launch(rig, 0, 2);
        var hitTick = -1;
        for (var t = 1; t <= 400 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            rig.Runtime.Step();
            if (Snap(rig, trigger) is { IsAlive: false }) { hitTick = t; break; }
        }
        var target = SpawnZombie(rig, "Z_01", 3, targetX);
        var diedAt = -1; var deathPreRow = -1; var deathAligned = false; var deathX = 0f; var deathY = 0f; var earlyDamage = false;
        for (var t = 1; t <= 200 && rig.Runtime.BowlingNuts.Contains(nut); t++)
        {
            var pr = nut.Row;
            rig.Runtime.Step();
            var s = Snap(rig, target);
            if (s is null || !s.Value.IsAlive)
            {
                diedAt = t; deathPreRow = pr; deathAligned = pr == 3 && Aligned(3, nut.Y); deathX = nut.X; deathY = nut.Y; break;
            }
            if (s.Value.Health < 270) earlyDamage = true;
        }
        var expectedDelta = alignedTick - triggerHitTick;
        Log($"alignedArrival targetX={targetX:F1} triggerHit={hitTick} diedAfterTrigger={diedAt} expectedAfterTrigger={expectedDelta} preRow={deathPreRow} aligned={deathAligned} deathX={deathX:F2} deathY={deathY:F1} postRow={nut.Row} postDir={nut.Direction} earlyDamage={earlyDamage}");
        Check("Row3 target overlapping the real aligned arrival X is hit exactly on that aligned tick (no pass-through at aligned sample)",
            hitTick > 0 && diedAt > 0 && diedAt == expectedDelta && deathPreRow == 3 && deathAligned && !earlyDamage,
            $"diedAfterTrigger={diedAt} expected={expectedDelta} preRow={deathPreRow} aligned={deathAligned} deathX={deathX:F2} alignedX={alignedX:F2}");
        Check("aligned Row2->3 hit reverses to Row2 Direction -1 (pre-hit state UP from DOWN)",
            nut.Row == 2 && nut.Direction == -1, $"row={nut.Row} dir={nut.Direction}");
        rig.Dispose();
    }

    // Trap on the other adjacent row (above for a down bounce, below for an up bounce).
    // Its 115px tall body geometrically overlaps the nut for many transit ticks at the same
    // X; original same-row targeting ignores it until that row itself is aligned.
    private void OtherSideRowTrapOnlyHitWhenThatRowIsAligned()
    {
        var hits = 0;
        foreach (var seed in new uint[] { 0x52C301u, 0x52C302u, 0x52C303u, 0x52C304u, 0x52C305u, 0x52C306u })
        {
            var rig = NewRig(seed);
            var nut = Freeze(rig, 2, 100f, GridY(2));
            var trigger = SpawnZombie(rig, "Z_01", 2, 100f);
            rig.Runtime.Step();
            var dir = nut.Direction;
            if (Math.Abs(dir) != 1) { rig.Dispose(); continue; }
            var otherRow = 2 - dir; // above the source row for a down bounce, below for an up bounce
            var trap = SpawnZombie(rig, "Z_01", otherRow, 100f);
            var deathTick = -1; var deathPreRow = -1; var deathAligned = false; var preChangesOffAligned = 0;
            for (var t = 1; t <= 500 && rig.Runtime.BowlingNuts.Contains(nut); t++)
            {
                var pr = nut.Row; var pd = nut.Direction;
                rig.Runtime.Step();
                var s = Snap(rig, trap);
                if ((s is null || !s.Value.IsAlive) && deathTick < 0)
                { deathTick = t; deathPreRow = pr; deathAligned = pr == otherRow && Aligned(otherRow, nut.Y); break; }
                if (nut.Row != pr || nut.Direction != pd) { if (!Aligned(pr, nut.Y)) preChangesOffAligned++; }
            }
            Log($"otherSideTrap seed=0x{seed:X} firstDir={dir} trapRow={otherRow} deathTick={deathTick} preRow={deathPreRow} aligned={deathAligned} preChangesOffAligned={preChangesOffAligned}");
            var ok = deathTick > 0 && deathPreRow == otherRow && deathAligned && preChangesOffAligned == 0;
            if (ok) hits++;
            Check($"seed=0x{seed:X} dir={dir}: row{otherRow} tall-body trap is hit only when Row{otherRow} is aligned, never during other-row transit",
                ok, $"deathTick={deathTick} preRow={deathPreRow} aligned={deathAligned} offAlignedChanges={preChangesOffAligned}");
            rig.Dispose();
        }
        Check("other-side row trap scenario ran both geometry directions", hits >= 2, $"legalHits={hits}");
    }
}
