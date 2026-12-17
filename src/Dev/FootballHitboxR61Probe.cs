using System;
using System.Collections.Generic;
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
/// r61 independent real-runtime probe for data-driven zombie hit boxes (ActorDefinition.Melee ->
/// ZombieBodySpan: Z_08 Football [zX+50,zX+107], Z_01 [zX+36,zX+78]).
/// Boots the real shipped src/Scenes/LevelScene.tscn: 2-7 (real embedded night level, plant
/// actors, Puff/Fume components, ActorSceneBridge, runtime.Step 100 Hz) and 1-5 (real Wall-nut
/// Bowling conveyor/board mode). No production rule from this probe is reused for the oracle:
/// expected values are derived from the original GetZombieRect rectangles (50/57 vs 36/42).
/// Scenarios:
///  1) 2-7 frozen Z_08 + real Puff: gap 245 never fires (r60-v1 fired); gap 240 touch fires;
///     gap 240.01 never fires. Real Fume: gap 360 never fires/damages (r60-v1 damaged helmet);
///     gap 350 touch only starts/fires a shot with zero damage (strict >0), gap 350.01 nothing,
///     gap 349.9 damages the helmet.
///  2) 2-7 real PEA pool projectiles vs frozen Z_08: exact touch X=zX+10 hits on tick 1;
///     0.01px short hits on tick 2; the old ordinary-body first contact X=zX-4 (would hit at
///     tick 1 with 36/42) does not hit until X reaches zX+10 (tick 6 at 3.33 px/tick).
///  3) 2-7 real bridge ApplyAreaDamage/TryGetZombieNearPoint/TryGetZombieTargetInAttackRect:
///     circle boundary zX moved by football 50/107 vs ordinary 36/78; Chomper touch at zX=190.
///  4) real 1-5 Wall-nut Bowling: deterministic pinned roll rate 12; nut attack [X,X+60] first
///     touches Football body [zX+50,...] at pathTick T when nut.X+60==zX+50; 0.01px short hits
///     at T+1; the old ordinary body [zX+36,...] would have hit earlier at T_old < T.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path <repo> res://src/Dev/FootballHitboxR61Probe.tscn -- --out=<dir>
/// </summary>
public partial class FootballHitboxR61Probe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] Picks = { "PUFF_SHROOM", "FUME_SHROOM", "SUN_SHROOM", "WALL_NUT", "SCAREDY_SHROOM" };
    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();
    private string _out = "work/r61-football-probe";
    private int _checks;
    private int _failures;

    private void Log(string s) => GD.Print("R61FB " + s);
    private void Check(string name, bool ok, string detail)
    {
        _checks++;
        if (!ok) _failures++;
        Log((ok ? "PASS " : "FAIL ") + name + " | " + detail);
        if (!ok) GD.PrintErr("R61FB FAIL " + name + " | " + detail);
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=")) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = Run();
    }

    private string Profile(string name, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R61FootballHitbox", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<(LevelScene lv, LevelRuntime rt, ActorSceneBridge b)> Rig(string name, string[] picks, string levelId, int profileLevel)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, profileLevel));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("no LevelScene");
        var lv = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("no runtime");
        var chosen = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !chosen)
            {
                rt.ConfirmChooser(picks);
                chosen = true;
                continue;
            }
            // r67: first-run 1-5 begins with the original Dave shovel tutorial (dialogue/
            // tutorial freeze). This combat hitbox probe consumes it through the documented
            // probe helper, then continues the real post-tutorial battle (timeline 9050).
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen)
            {
                rt.DevSkipDaveToIdle();
                continue;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception("did not reach battle: " + rt.Phase);
        if (levelId == "1-5" && (rt.DaveShiftTicks != 2500 || rt.DaveTutorialState != 18 || rt.BattleStartTick != 9050))
            throw new Exception($"1-5 did not complete Dave tutorial timeline: shift={rt.DaveShiftTicks} tutorial={rt.DaveTutorialState} battleStart={rt.BattleStartTick}");
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_battleSun", 5000);
        Log($"RIG {name} level={rt.Definition.Id} terrain={rt.Layout.Terrain} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
        return (lv, rt, (ActorSceneBridge)rt.Bridge);
    }

    private static int Slot(LevelRuntime rt, string id)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, id, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static (int Handle, ActorInstance State) SpawnFrozen(LevelRuntime rt, ActorSceneBridge b, string id, float x, int row)
    {
        if (!rt.SpawnZombieAtForTest(id, x, row)) throw new Exception("SpawnZombieAtForTest failed " + id);
        ActorSnapshot? found = null;
        foreach (var s in b.SnapshotActors())
        {
            if (!s.IsZombie || !s.IsAlive || s.ActorId != id || s.Row != row) continue;
            if (found is null || s.Handle > found.Value.Handle) found = s;
        }
        var snap = found ?? throw new Exception("spawned zombie not in snapshot " + id);
        var st = b.TryGetActorState(snap.Handle) ?? throw new Exception("no actor state for handle " + snap.Handle);
        st.IceTrapTicks = 10_000_000;
        st.ChilledTicks = 10_000_000;
        return (snap.Handle, st);
    }

    private async Task Run()
    {
        try
        {
            await RangedScenarios();
            await PeaScenario();
            await AreaAndMeleeScenario();
            await BowlingScenarios();
            Log($"SUMMARY checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception e)
        {
            Log("EXCEPTION " + e);
            GetTree().Quit(2);
        }
    }

    // ---------------------------------------------------------------- 2-7 Puff / Fume
    private async Task RangedScenario(string name, bool fume, float gap, bool expectFire, bool? expectDamage)
    {
        var plantId = fume ? "FUME_SHROOM" : "PUFF_SHROOM";
        var actorId = fume ? "P_11" : "P_09";
        var (lv, rt, b) = await Rig(name, Picks, "2-7", 17);
        try
        {
            var slot = Slot(rt, plantId);
            if (slot < 0) throw new Exception("no card " + plantId);
            if (!rt.TryPlant(slot, 1, 2)) throw new Exception("TryPlant failed " + plantId);
            rt.Step();
            ActorInstance? plant = null;
            foreach (var s in b.SnapshotActors())
            {
                if (!s.IsPlant || !s.IsAlive || s.Row != 2 || s.ActorId != actorId) continue;
                plant = b.TryGetActorState(s.Handle);
                break;
            }
            if (plant is null) throw new Exception("no plant actor " + actorId);
            var px = plant.X;
            var (zh, z) = SpawnFrozen(rt, b, "Z_08", px + gap, 2);
            var gapActual = z.X - px;
            var hp0 = z.Health;
            var helm0 = z.HelmetHealth;
            var shield0 = z.ShieldHealth;
            var firstShotTick = -1;
            var maxShots = 0;
            var maxProjectiles = 0;
            for (var t = 1; t <= 500; t++)
            {
                rt.Step();
                if (plant.ShotsFired > 0 && firstShotTick < 0) firstShotTick = t;
                if (plant.ShotsFired > maxShots) maxShots = plant.ShotsFired;
                if (rt.Projectiles.Count > maxProjectiles) maxProjectiles = rt.Projectiles.Count;
            }
            var damaged = z.Health < hp0 || z.HelmetHealth < helm0 || z.ShieldHealth < shield0;
            var detail = $"mX={px:F2} zX={z.X:F2} gap={gapActual:F2} shots={maxShots} firstShotTick={firstShotTick} maxProjectiles={maxProjectiles} hp={hp0}->{z.Health} helm={helm0}->{z.HelmetHealth} shield={shield0}->{z.ShieldHealth}";
            if (expectFire)
            {
                var ok = maxShots > 0 && (fume || maxProjectiles > 0);
                Check(name + "_fires_at_data_body_touch", ok, detail);
            }
            else
            {
                var ok = maxShots == 0 && maxProjectiles == 0;
                Check(name + "_out_of_data_body_range_never_fires", ok, detail);
            }
            if (expectDamage is { } wantDamage)
            {
                if (wantDamage)
                    Check(name + "_deals_damage", damaged, detail);
                else
                    Check(name + "_deals_zero_damage", !damaged, detail);
            }
        }
        finally
        {
            lv.QueueFree();
            await Frames(2);
        }
    }

    private async Task RangedScenarios()
    {
        // Puff at mX=120: attack [180,410]. Football zX=365 -> body [415,472], overlap -5: no shot.
        await RangedScenario("puff_gap245_football", false, 245f, false, false);
        // Original touch boundary: zX+50 == 410 -> gap 240 fires; 240.01 does not.
        await RangedScenario("puff_gap240_football_touch", false, 240f, true, null);
        await RangedScenario("puff_gap240_01_football", false, 240.01f, false, false);
        // Fume at mX=120: attack [180,520]. Football zX=480 -> body [530,587], overlap -10: no shot/no damage.
        await RangedScenario("fume_gap360_football", true, 360f, false, false);
        // Touch only: zX+50 == 520 -> gap 350. Targeting >=0 starts the clip; DoRowAreaDamage >0 deals nothing.
        await RangedScenario("fume_gap350_football_touch_only", true, 350f, true, false);
        await RangedScenario("fume_gap350_01_football", true, 350.01f, false, false);
        // Just inside the original strict boundary: gap 349.9 -> overlap 0.1 > 0 damages.
        await RangedScenario("fume_gap349_9_football", true, 349.9f, true, true);
    }

    // ---------------------------------------------------------------- 2-7 PEA projectile
    private async Task PeaScenario()
    {
        var (lv, rt, b) = await Rig("pea_football_boundary", Picks, "2-7", 17);
        try
        {
            var (zh, z) = SpawnFrozen(rt, b, "Z_08", 500f, 2);
            var zX = z.X;
            var row = z.Row;
            var speed = Catalog.GetProjectile("PEA").Speed;
            var hp0 = z.Health;

            int FirePea(float spawnX, out int hitTick, out float hitX)
            {
                var before = z.HelmetHealth;
                hitTick = -1;
                hitX = 0f;
                rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", spawnX, z.Y + 40f, row, speed, 20));
                for (var t = 1; t <= 200; t++)
                {
                    rt.Step();
                    if (z.HelmetHealth < before)
                    {
                        hitTick = t;
                        hitX = spawnX + speed * t;
                        break;
                    }
                    if (rt.Projectiles.Count == 0) break;
                }
                for (var t = 0; t < 500 && rt.Projectiles.Count > 0; t++) rt.Step();
                return before - z.HelmetHealth;
            }

            // A: exact data-body first contact at post-move X = zX+10 (X+40 == zX+50).
            var xA = zX + 10f - speed;
            var dA = FirePea(xA, out var tickA, out var hitXA);
            Check("pea_football_exact_touch_at_zX_plus_10_hits_tick1", tickA == 1 && dA == 20 && hp0 == z.Health,
                $"zX={zX:F2} spawnX={xA:F3} hitTick={tickA} hitX={hitXA:F3} expectedX={zX + 10f:F3} helmetDelta={dA} body={z.Health}");

            // B: 0.01px short of the data body first contact -> no hit at tick 1, hits at tick 2.
            var xB = zX + 10f - 0.01f - speed;
            var dB = FirePea(xB, out var tickB, out var hitXB);
            Check("pea_football_001px_short_hits_tick2_not_tick1", tickB == 2 && dB == 20,
                $"zX={zX:F2} spawnX={xB:F3} hitTick={tickB} hitX={hitXB:F3} firstTickRight={xB + speed + 40f:F3} bodyLeft={zX + 50f:F3} helmetDelta={dB}");

            // C: old ordinary-body first contact X=zX-4 (X+40 == zX+36): real data-body hit is later.
            var xC = zX - 4f - speed;
            var dC = FirePea(xC, out var tickC, out var hitXC);
            var expectedC = -1;
            for (var t = 1; t <= 60; t++)
            {
                if (xC + speed * t + 40f >= zX + 50f)
                {
                    expectedC = t;
                    break;
                }
            }
            var ordinaryOracleWouldHitTick1 = (xC + speed + 40f) >= (zX + 36f);
            Check("pea_football_old36_42_contact_at_tick1_now_hits_later_at_data_boundary",
                tickC == expectedC && expectedC > 1 && dC == 20 && ordinaryOracleWouldHitTick1,
                $"zX={zX:F2} spawnX={xC:F3} oldOrdinaryBodyLeft={zX + 36f:F2} tick1Right={xC + speed + 40f:F2} oldOracleWouldHitTick1={ordinaryOracleWouldHitTick1} hitTick={tickC} expectedTick={expectedC} hitX={hitXC:F3} dataBodyLeft={zX + 50f:F2} helmetDelta={dC}");

            Check("pea_football_three_hits_only_helmet_1400_minus_60_body_stays_270",
                z.HelmetHealth == 1340 && z.Health == hp0 && hp0 == 270 && dA == 20 && dB == 20 && dC == 20,
                $"helmet={z.HelmetHealth} body={z.Health} dA={dA} dB={dB} dC={dC}");
        }
        finally
        {
            lv.QueueFree();
            await Frames(2);
        }
    }

    // ---------------------------------------------------------------- 2-7 area / near-point / melee
    private async Task AreaAndMeleeScenario()
    {
        var (lv, rt, b) = await Rig("area_melee_football", Picks, "2-7", 17);
        try
        {
            var (zh, z) = SpawnFrozen(rt, b, "Z_08", 345f, 2);
            var zY = z.Y;
            var centerY = zY + 40f;
            IActorCombatBridge combat = b;
            int Total() => z.Health + z.HelmetHealth + z.ShieldHealth;
            var total0 = Total();

            // Circle (300, bodyTop) r90 vs ordinary [381,423] hits; Football [395,452] is 95px away.
            var oldOracleHit = ExplosionGeometry.OverlapsZombieBody(300f, centerY, 90f, z.X, zY);
            var hitsMiss = combat.ApplyAreaDamage(new AreaDamageSpec(300f, centerY, 90f, 2, 1, 10,
                DamageKind.Explosion, DamageFlags.None, DamageRangeFlags.All));
            Check("explosion_bridge_football_zx345_old36_78_oracle_hits_but_real_data_body_misses",
                hitsMiss == 0 && Total() == total0 && oldOracleHit,
                $"hits={hitsMiss} total={total0}->{Total()} oldOrdinaryOracleHit={oldOracleHit} zX={z.X:F1} footballLeft={z.X + 50f:F1} centerX=300 r=90");

            var nearMiss = b.TryGetZombieNearPoint(z, 300f, centerY, 90f, 0, out _);
            Check("scaredy_near_point_bridge_football_zx345_misses", !nearMiss,
                $"threat={nearMiss} zX={z.X:F1} footballLeft={z.X + 50f:F1} dx={z.X + 50f - 300f:F1} r=90");

            // Inclusive boundary: Football body left zX+50 == 390 -> dx == 90 at zX=340.
            z.X = 340f;
            var total1 = Total();
            var hitsTouch = combat.ApplyAreaDamage(new AreaDamageSpec(300f, centerY, 90f, 2, 1, 10,
                DamageKind.Explosion, DamageFlags.None, DamageRangeFlags.All));
            Check("explosion_bridge_football_zx340_exact_90px_hits",
                hitsTouch == 1 && Total() < total1,
                $"hits={hitsTouch} total={total1}->{Total()} zX={z.X:F1} footballLeft={z.X + 50f:F1} dx=90");

            var nearHit = b.TryGetZombieNearPoint(z, 300f, centerY, 90f, 0, out _);
            Check("scaredy_near_point_bridge_football_zx340_exact_90px_hits", nearHit,
                $"threat={nearHit} zX={z.X:F1} dx=90");

            // Chomper attack rect [200,240] vs Football [zX+50,zX+107]: touch at zX=190, not 190.01 or 204.
            z.X = 190f;
            var meleeIn = b.TryGetZombieTargetInAttackRect(z, 200f, 240f, 0f, 0f, out _);
            z.X = 190.01f;
            var meleeOut = b.TryGetZombieTargetInAttackRect(z, 200f, 240f, 0f, 0f, out _);
            z.X = 204f;
            var meleeOldOracle = b.TryGetZombieTargetInAttackRect(z, 200f, 240f, 0f, 0f, out _);
            Check("chomper_attack_rect_bridge_football_touch_zx190_only_not_old204",
                meleeIn && !meleeOut && !meleeOldOracle,
                $"zx190={meleeIn} zx190.01={meleeOut} oldOracleZx204={meleeOldOracle}");
        }
        finally
        {
            lv.QueueFree();
            await Frames(2);
        }
    }

    // ---------------------------------------------------------------- real 1-5 bowling
    private static float GridY(int row) => BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);

    private BowlingNutState LaunchReal(LevelRuntime rt, int col, int row)
    {
        var slot = -1;
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].CardId, "WALL_NUT", StringComparison.OrdinalIgnoreCase)) { slot = i; break; }
        if (slot < 0) throw new Exception("no WALL_NUT conveyor card");
        var selected = rt.SelectBattleCard(slot);
        var ok = selected && rt.TryPlantSelected(col, row);
        if (!ok || rt.BowlingNuts.Count == 0) throw new Exception($"real launch failed selected={selected} ok={ok} nuts={rt.BowlingNuts.Count}");
        var nut = rt.BowlingNuts[^1];
        // Pin the roll animation rate/time so the X path is deterministic across rigs.
        nut.RateFps = 12f;
        nut.AnimTime = 0f;
        Log($"BOWL launch col={col} row={row} x={nut.X:F2} y={nut.Y:F2} row={nut.Row} dir={nut.Direction} rate={nut.RateFps}");
        return nut;
    }

    private async Task<float[]> BowlBaseline(string name)
    {
        var (lv, rt, b) = await Rig(name, Picks, "1-5", 5);
        try
        {
            if (!rt.WallnutBowlingActive) throw new Exception("1-5 is not wallnut_bowling");
            if (rt.AliveZombieCount != 0) Log($"BOWL baseline note aliveZombies={rt.AliveZombieCount}");
            var nut = LaunchReal(rt, 0, 2);
            var path = new List<float>();
            var guard = 0;
            while (rt.BowlingNuts.Contains(nut) && guard++ < 900)
            {
                rt.Step();
                path.Add(nut.X);
            }
            Log($"BOWL baseline {name} pathLen={path.Count} exitX={nut.X:F2} t1={(path.Count > 0 ? path[0].ToString("F2") : "-")} t20={(path.Count > 19 ? path[19].ToString("F2") : "-")} t60={(path.Count > 59 ? path[59].ToString("F2") : "-")}");
            Check("bowl_baseline_rate12_real_1_5_rolls_and_exits", path.Count > 20 && path.Count > path[0], $"pathLen={path.Count} exitX={nut.X:F2}");
            return path.ToArray();
        }
        finally
        {
            lv.QueueFree();
            await Frames(3);
        }
    }

    private static int FirstBowlContactTick(float[] path, float threshold)
    {
        for (var t = 1; t <= path.Length; t++)
            if (path[t - 1] + 60f >= threshold) return t; // attack rect [nutX, nutX+60], inclusive
        return -1;
    }

    private async Task BowlCase(string name, float zX, int expectedTick, int oldOrdinaryTick)
    {
        var (lv, rt, b) = await Rig(name, Picks, "1-5", 5);
        try
        {
            if (!rt.WallnutBowlingActive) throw new Exception("1-5 is not wallnut_bowling");
            var (zh, z) = SpawnFrozen(rt, b, "Z_08", zX, 2);
            var actualX = z.X;
            var hp0 = z.Health;
            var helm0 = z.HelmetHealth;
            var snap = b.SnapshotActors().First(s => s.Handle == zh);
            Log($"BOWL case {name} spawnX={zX:F3} actualX={actualX:F3} snapshotBody=({snap.BodyLeft},{snap.BodyWidth}) row={z.Row} y={z.Y:F1} rowY={GridY(2):F1}");
            var nut = LaunchReal(rt, 0, 2);
            var hitTick = -1;
            var hitNutX = 0f;
            var prevNutX = nut.X;
            var limit = expectedTick + 40;
            for (var t = 1; t <= limit; t++)
            {
                prevNutX = nut.X;
                rt.Step();
                if (z.HelmetHealth < helm0)
                {
                    hitTick = t;
                    hitNutX = nut.X;
                    break;
                }
                if (!rt.BowlingNuts.Contains(nut)) break;
            }
            Check(name + "_football_real_1_5_bowling_hit_tick_is_data_body_boundary",
                hitTick == expectedTick && MathF.Abs(actualX - zX) < 0.001f,
                $"spawnX={zX:F3} actualX={actualX:F3} expectedTick={expectedTick} hitTick={hitTick} hitNutX={hitNutX:F2} prevNutX={prevNutX:F2} attackRightAtHit={hitNutX + 60f:F2} footballLeft={actualX + 50f:F2} oldOrdinaryBodyLeft={actualX + 36f:F2} oldOrdinaryPredictedTick={oldOrdinaryTick}");
            Check(name + "_football_bowling_helmet_only_900_body270",
                hitTick == expectedTick && z.HelmetHealth == helm0 - 900 && z.Health == hp0 && hp0 == 270,
                $"helm={helm0}->{z.HelmetHealth} body={hp0}->{z.Health} helmetType={snap.HelmetType} hitTick={hitTick}");
        }
        finally
        {
            lv.QueueFree();
            await Frames(3);
        }
    }

    private async Task BowlingScenarios()
    {
        var path = await BowlBaseline("bowl_baseline");
        var T = Math.Min(60, path.Length - 5);
        if (T < 5) throw new Exception("bowl path too short: " + path.Length);
        // zX chosen so nut attack right touches Football left exactly on roll tick T.
        var zX = path[T - 1] + 60f - 50f;
        var expected = FirstBowlContactTick(path, zX + 50f);
        var oldOrdinary = FirstBowlContactTick(path, zX + 36f);
        var expectedEps = FirstBowlContactTick(path, zX + 0.01f + 50f);
        Log($"BOWL boundary T={T} zX={zX:F3} expectedTick={expected} oldOrdinaryTick={oldOrdinary} expectedEpsTick={expectedEps} nutX_at_T={path[T - 1]:F2} nutX_at_T+1={(T < path.Length ? path[T].ToString("F2") : "-")}");
        Check("bowl_oracle_construction_football_boundary_vs_old36_42",
            expected == T && expectedEps == T + 1 && oldOrdinary > 0 && oldOrdinary < expected && path[T - 1] + 60f >= zX + 50f && path[T - 2] + 60f < zX + 50f && oldOrdinary < T,
            $"T={T} expected={expected} oldOrdinary={oldOrdinary} expectedEps={expectedEps} priorRight={path[T - 2] + 60f:F2} footballLeft={zX + 50f:F2} oldOrdinaryLeft={zX + 36f:F2}");
        await BowlCase("bowl_football_exact_touch", zX, expected, oldOrdinary);
        await BowlCase("bowl_football_001px_short", zX + 0.01f, expectedEps, oldOrdinary);
    }
}
