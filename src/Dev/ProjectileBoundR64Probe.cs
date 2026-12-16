using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r64 D-PROJ-BOUND REAL LevelScene regression probe (2-7): original Projectile::CheckForCollision
/// 0x46ce9d dies for mPosX &gt; WIDE_BOARD_WIDTH(800) before FindCollisionTarget, and the left
/// bound is mPosX + mWidth(40) &lt; 0. Every projectile uses that same hard bounds check.
///  * Real plants at col8 (~x680), real TryPlant/fire/Step, pinned ordinary Z_01 at x820:
///    P_01 PEA, P_06 SNOW_PEA, P_09 PUFF each fire, remain geometrically clear while X &lt;= 800,
///    then are removed on the first post-move X &gt; 800; HP 270 stays 270, no hit is recorded.
///    (The old maxX=900 oracle let the same shots reach contact X=816 and deal 20 damage.)
///  * Real runtime SpawnProjectile precise boundary controls against Z_01 pinned at x770:
///    post-move X=799.93 overlaps and deals 20; identical geometry at X&gt;800 is removed before
///    collision (geometric overlap still true at 800.03), HP/hit count unchanged for Pea/Snow/Puff.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path <repo> res://src/Dev/ProjectileBoundR64Probe.tscn -- --out=<dir>
/// </summary>
public partial class ProjectileBoundR64Probe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] Picks =
    {
        "PEASHOOTER", "SNOW_PEA", "PUFF_SHROOM", "SUNFLOWER", "WALL_NUT", "SCAREDY_SHROOM",
    };
    private const float OriginalWideBoardWidth = 800f; // GameConstants.h WIDE_BOARD_WIDTH / 0x46ce9d
    private const float OriginalProjectileWidth = 40f; // ProjectileInitialize mWidth
    private string _out = "work/r64-projectile-bound";
    private int _checks;
    private int _failures;

    private static string Fmt(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private void Log(string text) => GD.Print("PROJBOUNDR64 " + text);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"PROJBOUNDR64 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private async Task Frames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, F)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new InvalidOperationException("missing field " + name)).SetValue(target, value);

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal))
                _out = raw["--out=".Length..];
        if (!Path.IsPathRooted(_out))
            _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        GD.Print($"PROJBOUNDR64 READY out={_out} display={DisplayServer.GetName()}");
        _ = Run();
    }

    private async Task Run()
    {
        try
        {
            await ActualPlantScenario("pea", "PEASHOOTER", "PEA", "P_01", nameof(PeaProjectile));
            await ActualPlantScenario("snow_pea", "SNOW_PEA", "SNOW_PEA", "P_06", nameof(SnowPeaProjectile));
            await ActualPlantScenario("puff", "PUFF_SHROOM", "PUFF", "P_09", nameof(PuffProjectile));
            // Critic-r63-v2 second witness: Puff at col7 x600, pinned Z_01 x810 (age50 x>800 hit pre-fix).
            await ActualPlantScenario("puff_col7", "PUFF_SHROOM", "PUFF", "P_09", nameof(PuffProjectile), 7, 810f, 0);
            await ExactBoundaryScenario();
            Log($"SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Log("EXCEPTION " + ex);
            GetTree().Quit(2);
        }
    }

    private string Profile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "ProjectileBoundR64Probe",
            ["Language"] = "en",
            ["Level"] = 17,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, ActorSceneBridge Bridge)> Rig(string name)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, "2-7");
        AddChild(level);
        await Frames(3);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("runtime missing");
        var chosen = false;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (runtime.Phase == LevelPhase.Chooser && !chosen)
            {
                var pool = runtime.ChooserPoolSeedIds.ToList();
                Log($"RIG {name} chooserPool=[{string.Join(",", pool)}]");
                runtime.ConfirmChooser(Picks);
                chosen = true;
            }
            runtime.Step();
        }
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"rig {name} did not reach Battle: phase={runtime.Phase} guard={guard}");
        SetField(runtime, "_waveCountdown", 10_000_000);
        SetField(runtime, "_zombieHealthToNextWave", -1);
        SetField(runtime, "_hugeWaveCountdown", 0);
        SetField(runtime, "_battleSun", 5000);
        var bridge = (ActorSceneBridge)runtime.Bridge;
        Log($"RIG {name} level={runtime.Definition.Id} terrain={runtime.Layout.Terrain} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        return (level, runtime, bridge);
    }

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static ActorInstance SpawnPinned(LevelRuntime runtime, ActorSceneBridge bridge, float x, int row)
    {
        if (!runtime.SpawnZombieAtForTest("Z_01", x, row))
            throw new InvalidOperationException("SpawnZombieAtForTest failed");
        ActorSnapshot? found = null;
        foreach (var snapshot in bridge.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.ActorId != "Z_01" || snapshot.Row != row) continue;
            if (found is null || snapshot.Handle > found.Value.Handle) found = snapshot;
        }
        if (found is null) throw new InvalidOperationException("spawned Z_01 missing from snapshot");
        var state = bridge.TryGetActorState(found.Value.Handle) ?? throw new InvalidOperationException("Z_01 state missing");
        state.Speed = 0f;
        state.X = x;
        return state;
    }

    private static bool IsExpectedClass(BattleProjectile? projectile, string typeName) =>
        projectile is not null && string.Equals(projectile.GetType().Name, typeName, StringComparison.Ordinal);

    private async Task ActualPlantScenario(string tag, string seedId, string projectileId, string actorId, string expectedClass,
        int col = 8, float targetX = 820f, int row = 2)
    {
        var colX = 40f + col * 80f;
        var (level, runtime, bridge) = await Rig("actual_" + tag);
        try
        {
            var slot = SlotOf(runtime, seedId);
            Check($"{tag}_card_offered", slot >= 0, $"slot={slot} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
            if (slot < 0) return;
            var planted = runtime.TryPlant(slot, col, row);
            Check($"{tag}_planted_real_col{col}_row2", planted, $"slot={slot}");
            if (!planted) return;
            var plantSnap = bridge.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == actorId && s.Row == row);
            if (plantSnap.Handle <= 0)
            {
                Check($"{tag}_plant_snapshot_present", false, $"actor={actorId}");
                return;
            }
            var plant = bridge.TryGetActorState(plantSnap.Handle)!;
            var px = plant.X;
            Check($"{tag}_plant_definition_uses_{projectileId}", string.Equals(plant.Definition.Projectile, projectileId, StringComparison.Ordinal) && MathF.Abs(px - colX) <= 5.01f,
                $"actor={actorId} col={col} x={Fmt(px)} expected~{Fmt(colX)} projectile={plant.Definition.Projectile}");
            var z = SpawnPinned(runtime, bridge, targetX, row);
            var hp0 = z.Health;
            var hitBase = runtime.ProjectileHitCount;
            Check($"{tag}_pinned_z01_at_target_hp270", MathF.Abs(z.X - targetX) < 0.001f && hp0 == 270, $"zX={Fmt(z.X)} hp={hp0}");

            BattleProjectile? shot = null;
            var shotId = -1;
            var lastAliveX = 0f;
            var lastAliveAge = 0;
            var maxAliveX = 0f;
            var anyAliveOverlap = false;
            var shotTick = -1;
            var goneTick = -1;
            var lastAliveIteration = -1;
            var goneIteration = -1;
            for (var t = 1; t <= 900; t++)
            {
                runtime.Step();
                z.X = targetX;
                z.Speed = 0f;
                if (shot is null)
                {
                    shot = runtime.Projectiles.FirstOrDefault(p => string.Equals(p.ProjectileId, projectileId, StringComparison.Ordinal));
                    if (shot is not null)
                    {
                        shotId = shot.Id;
                        shotTick = runtime.BattleTick;
                        Log($"{tag} first shot id={shotId} class={shot.GetType().Name} x={Fmt(shot.X)} y={Fmt(shot.Y)} age={shot.AgeTicks} vx={Fmt(shot.VelocityX)} definitionMaxX={Fmt(shot.Definition.MaxX)}");
                    }
                }
                if (shot is null) continue;
                var live = runtime.Projectiles.FirstOrDefault(p => p.Id == shotId);
                if (live is not null)
                {
                    lastAliveIteration = t;
                    lastAliveX = live.X;
                    lastAliveAge = live.AgeTicks;
                    maxAliveX = MathF.Max(maxAliveX, live.X);
                    anyAliveOverlap |= live.OverlapsZombieBody(z.X);
                }
                else
                {
                    goneTick = runtime.BattleTick;
                    goneIteration = t;
                    break;
                }
            }

            var hpAfter = z.Health;
            var hitDelta = runtime.ProjectileHitCount - hitBase;
            var predictedNextX = lastAliveX + (shot?.VelocityX ?? 0f);
            var contactX = targetX + 36f - 40f; // ordinary Z_01 body left zX+36, projectile right X+40
            Log($"{tag} result shotTick={shotTick} class={shot?.GetType().Name} classOk={IsExpectedClass(shot, expectedClass)} lastAliveX={Fmt(lastAliveX)} " +
                $"lastAliveAge={lastAliveAge} predictedNextX={Fmt(predictedNextX)} goneTick={goneTick} hp={hp0}->{hpAfter} hitDelta={hitDelta} " +
                $"aliveOverlap={anyAliveOverlap} oldContactX={Fmt(contactX)} maxAliveX={Fmt(maxAliveX)}");
            Check($"{tag}_real_fired_expected_projectile_class", shot is not null && IsExpectedClass(shot, expectedClass) && shot.ProjectileId == projectileId && shotTick > 0,
                $"class={shot?.GetType().Name} expected={expectedClass} id={shot?.ProjectileId} shotTick={shotTick}");
            Check($"{tag}_far_target_not_hit_before_800", shot is not null && lastAliveIteration > 0 && !anyAliveOverlap && maxAliveX <= OriginalWideBoardWidth,
                $"maxAliveX={Fmt(maxAliveX)} overlaps={anyAliveOverlap} targetX={Fmt(targetX)} contactX={Fmt(contactX)}");
            Check($"{tag}_dies_first_tick_after_800", shot is not null && lastAliveIteration > 0 && goneIteration == lastAliveIteration + 1 &&
                lastAliveX <= OriginalWideBoardWidth && predictedNextX > OriginalWideBoardWidth && contactX > OriginalWideBoardWidth,
                $"lastAliveX={Fmt(lastAliveX)} predictedNextX={Fmt(predictedNextX)} goneTick={goneTick} shotTick={shotTick} contactX={Fmt(contactX)}");
            Check($"{tag}_x800_boundary_no_damage_hp270_hitcount0", shot is not null && hp0 == 270 && hpAfter == 270 && hitDelta == 0 && goneIteration > 0,
                $"hp={hp0}->{hpAfter} hitDelta={hitDelta} goneTick={goneTick} lastHit={runtime.LastProjectileHit?.ProjectileId ?? "none"}");
            if (projectileId == "PUFF")
                Check("puff_boundary_death_is_not_age75", shot is not null && lastAliveAge < 75 && lastAliveAge > 0 && goneIteration > 0,
                    $"lastAliveAge={lastAliveAge} limit=75 lastAliveX={Fmt(lastAliveX)}");
            if (projectileId == "SNOW_PEA")
                Check("snow_pea_boundary_death_no_chill", z.ChilledTicks == 0, $"chilledTicks={z.ChilledTicks}");
        }
        finally
        {
            level.QueueFree();
            await Frames(2);
        }
    }

    private async Task ExactBoundaryScenario()
    {
        var (level, runtime, bridge) = await Rig("exact_boundary");
        try
        {
            const int row = 2;
            const float zombieX = 770f;
            const float speed = 3.33f;
            var z = SpawnPinned(runtime, bridge, zombieX, row);
            var totalHits = 0;
            foreach (var (projectileId, expectedClass) in new[]
                     {
                         ("PEA", nameof(PeaProjectile)),
                         ("SNOW_PEA", nameof(SnowPeaProjectile)),
                         ("PUFF", nameof(PuffProjectile)),
                     })
            {
                var hpBeforeHit = z.Health;
                var hitsBefore = runtime.ProjectileHitCount;
                runtime.SpawnProjectile(new ActorProjectileRequest(0, projectileId, 796.60f, z.Y + 40f, row, speed, 20));
                var hitShot = runtime.Projectiles[^1];
                runtime.Step();
                z.X = zombieX;
                z.Speed = 0f;
                var hitX = hitShot.X;
                var hitDelta = runtime.ProjectileHitCount - hitsBefore;
                var removedAfterHit = runtime.Projectiles.All(p => p.Id != hitShot.Id);
                Log($"{projectileId} below800 hit control x={Fmt(hitX)} class={hitShot.GetType().Name} rectOverlap={hitShot.OverlapsZombieBody(zombieX)} hp={hpBeforeHit}->{z.Health} hitDelta={hitDelta}");
                Check($"{projectileId}_below800_geometric_overlap_still_hits_20",
                    IsExpectedClass(hitShot, expectedClass) && hitX <= OriginalWideBoardWidth && hitX > 799f && hitShot.OverlapsZombieBody(zombieX) &&
                    hitDelta == 1 && z.Health == hpBeforeHit - 20 && removedAfterHit,
                    $"x={Fmt(hitX)} class={hitShot.GetType().Name} overlap={hitShot.OverlapsZombieBody(zombieX)} hp={hpBeforeHit}->{z.Health} hitDelta={hitDelta} removed={removedAfterHit}");
                totalHits += hitDelta;
                for (var i = 0; i < 2; i++) { runtime.Step(); z.X = zombieX; z.Speed = 0f; }

                var hpBeforeMiss = z.Health;
                var hitBase = runtime.ProjectileHitCount;
                runtime.SpawnProjectile(new ActorProjectileRequest(0, projectileId, 796.70f, z.Y + 40f, row, speed, 20));
                var missShot = runtime.Projectiles[^1];
                runtime.Step();
                z.X = zombieX;
                z.Speed = 0f;
                var overBoundX = missShot.X;
                var removedBeforeCollision = runtime.Projectiles.All(p => p.Id != missShot.Id);
                var geometricOverlapAtOverBound = missShot.OverlapsZombieBody(zombieX);
                var expired = missShot.ExpiredAfterMotion();
                var hitDeltaMiss = runtime.ProjectileHitCount - hitBase;
                Log($"{projectileId} over800 die x={Fmt(overBoundX)} age={missShot.AgeTicks} class={missShot.GetType().Name} rectOverlap={geometricOverlapAtOverBound} expired={expired} removed={removedBeforeCollision} hp={hpBeforeMiss}->{z.Health} hitDelta={hitDeltaMiss}");
                Check($"{projectileId}_over800_dies_before_collision_even_when_rect_overlaps",
                    IsExpectedClass(missShot, expectedClass) && overBoundX > OriginalWideBoardWidth && overBoundX < 801f &&
                    missShot.AgeTicks == 1 && geometricOverlapAtOverBound && expired && removedBeforeCollision &&
                    hitDeltaMiss == 0 && z.Health == hpBeforeMiss,
                    $"x={Fmt(overBoundX)} class={missShot.GetType().Name} rectOverlap={geometricOverlapAtOverBound} expired={expired} removed={removedBeforeCollision} hp={hpBeforeMiss}->{z.Health} hitDelta={hitDeltaMiss}");
                for (var i = 0; i < 2; i++) { runtime.Step(); z.X = zombieX; z.Speed = 0f; }
                Check($"{projectileId}_no_delayed_damage_after_boundary_death", z.Health == hpBeforeMiss && runtime.ProjectileHitCount == hitBase && runtime.Projectiles.Count == 0,
                    $"hp={z.Health} hitDelta={runtime.ProjectileHitCount - hitBase} projectiles={runtime.Projectiles.Count}");
            }
            Check("exact_boundary_three_below800_controls_hit_three_over800_do_not", totalHits == 3 && z.Health == 270 - 60 && runtime.ProjectileHitCount == 3,
                $"hitControls={totalHits} hp={z.Health} runtimeHits={runtime.ProjectileHitCount}");
        }
        finally
        {
            level.QueueFree();
            await Frames(2);
        }
    }
}
