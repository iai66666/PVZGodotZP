using System;
using System.Collections;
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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60-combat real-runtime probe. Uses the real LevelScene/LevelRuntime/ActorSceneBridge/
/// ActorSimulation/PlantActor/ZombieActor with real embedded actors.json + assets + audio
/// (muted in the windowed run). Engine.TimeScale=0; every scenario advances the real 100Hz
/// simulation with rt.Step() and takes windowed viewport screenshots. Independent oracle:
/// local EN 1.0.0.1051 decompiled geometry (Zombie::Initialize 0x522d30..0x522d4c, GetZombieAttackRect
/// 0x532140, FindPlantTarget 0x52e780 + cmp eax,0x14 @0x52e80f, UpdateZombiePolevaulter 0x525dc0,
/// Plant::GetPlantRect 0x467ef0, Plant::FindTargetZombie POLEVAULTER mX+=40/mWidth-=40, GOTY
/// Zombie::EffectedByDamage 8088-8165 / HasShadow 9304-9317 / EatPlant 7033-7075).
/// </summary>
public partial class R60CombatProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly FieldInfo ActorsField = typeof(ActorSceneBridge).GetField("_actors", F)!;
    private string _out = "work/r60-combat/out";
    private int _checks;
    private int _fail;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--out=")) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = Run();
    }

    private void Log(string s) => GD.Print("R60COMBAT " + s);
    private void Expect(string name, bool ok, string detail)
    {
        _checks++;
        if (!ok) _fail++;
        Log((ok ? "PASS " : "FAIL ") + name + " | " + detail);
        if (!ok) GD.PrintErr("R60COMBAT FAIL " + name + " | " + detail);
    }
    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static void SetField(object o, string n, object? v) => (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);
    private async Task Frames(int n = 1) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    private string Profile(string name, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?> { ["Name"] = "R60CombatProbe", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0 };
        var dir = Path.Combine(_out, "profiles"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json"); File.WriteAllText(path, JsonSerializer.Serialize(payload)); return path;
    }

    private async Task<(LevelScene lv, LevelRuntime rt, ActorSceneBridge b)> Rig(string name, string[] picks, string levelId = "2-7", int profileLevel = 17)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, profileLevel));
        Engine.TimeScale = 0; GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, levelId);
        AddChild(level); await Frames(3);
        var rt = Field<LevelRuntime>(level, "_runtime") ?? throw new Exception("runtime missing");
        bool confirmed = false; int guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var pool = rt.ChooserPoolSeedIds.ToList();
                var use = picks.Where(p => pool.Contains(p)).ToArray();
                if (use.Length == 0) use = pool.Take(Math.Min(6, pool.Count)).ToArray();
                Log($"RIG {name} level={levelId} profileLevel={profileLevel} chooserPool={pool.Count} picks=[{string.Join(",", use)}]");
                rt.ConfirmChooser(use); confirmed = true;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception("rig did not reach Battle: " + name + " phase=" + rt.Phase);
        SetField(rt, "_waveCountdown", 10_000_000); SetField(rt, "_zombieHealthToNextWave", -1); SetField(rt, "_hugeWaveCountdown", 0); SetField(rt, "_battleSun", 5000);
        Log($"RIG {name} battle terrain={rt.Layout.Terrain} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
        return (level, rt, (ActorSceneBridge)rt.Bridge);
    }

    private static int Slot(LevelRuntime rt, string id)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++) if (string.Equals(rt.BattleCards[i].SeedId, id, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
    private static Actor? PlantNode(ActorSceneBridge b, string actorId, int row = -1) =>
        ((IDictionary)ActorsField.GetValue(b)!).Values.Cast<Actor?>().FirstOrDefault(a => a != null && GodotObject.IsInstanceValid(a) && a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == actorId && (row < 0 || a.Row == row));
    private static Actor? ZombieNode(ActorSceneBridge b, int row = -1, string? actorId = null) =>
        ((IDictionary)ActorsField.GetValue(b)!).Values.Cast<Actor?>().FirstOrDefault(a => a != null && GodotObject.IsInstanceValid(a) && a.State.IsZombie && a.State.IsAlive && (row < 0 || a.Row == row) && (actorId == null || a.State.ActorId.Value == actorId));

    private async Task<Actor> PlantAt(LevelRuntime rt, ActorSceneBridge b, string seedId, int row, int preferredCol)
    {
        var slot = Slot(rt, seedId);
        if (slot < 0) throw new Exception("seed not in battle cards: " + seedId);
        var cols = new List<int> { preferredCol };
        foreach (var c in new[] { 2, 3, 4, 1, 5, 0, 6, 7 }) if (!cols.Contains(c)) cols.Add(c);
        foreach (var col in cols)
        {
            if (!rt.TryPlant(slot, col, row)) continue;
            rt.Step();
            var actor = PlantNode(b, rt.BattleCards[slot].ActorId, row);
            if (actor != null) { Log($"PLANT {seedId} at ({col},{row}) actor={actor.State.ActorId.Value} x={actor.State.X:0.###} y={actor.State.Y:0.###}"); return actor; }
        }
        throw new Exception($"could not plant {seedId} in row {row}");
    }

    private static IReadOnlyList<GroundShadowItem> ShadowItems(LevelScene lv)
    {
        var ground = lv.FindChild("GroundShadowLayer", true, false) as GroundShadowLayer;
        return ground?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
    }
    private static int CountZombieShadows(LevelScene lv) => ShadowItems(lv).Count(i => i.Kind == GroundShadowKind.Zombie);

    private async Task Capture(string file, string note)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im == null) { Log("CAPTURE_FAIL " + file); _checks++; return; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file); var e = im.SavePng(p); _checks++;
        Log($"SHOT {file} err={e} {im.GetWidth()}x{im.GetHeight()} note={note} path={p}");
    }

    private async Task Run()
    {
        try
        {
            await TestWideGapZ01();
            await TestDefaultGapZ08();
            await TestVaultWallnutShadowLanding();
            await TestVaultCherryProjectileImmunity();
            await TestVaultDoomKills();
            await TestVaultMineSafety();
            await TestAwakeChewImmune();
            await TestSleepingMushroomsDay();
            Log($"DONE checks={_checks} failures={_fail}");
            GetTree().Quit(_fail == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception e) { Log("EXCEPTION " + e); GetTree().Quit(2); }
    }

    // 1. Z_01 ordinary wide attack rect (+20,+70) vs Wall-nut [p+10,p+70], overlap>=20 => z<=p+30.
    private async Task TestWideGapZ01()
    {
        var (lv, rt, b) = await Rig("gap_wide", new[] { "WALL_NUT", "POTATO_MINE", "CHERRY_BOMB", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" });
        try
        {
            var plant = await PlantAt(rt, b, "WALL_NUT", 2, 3); float px = plant.State.X;
            rt.SpawnZombieAtForTest("Z_01", px + 31f, 2); var z = ZombieNode(b, 2, "Z_01") ?? throw new Exception("Z_01 missing");
            rt.Step(); float gap1 = z.State.X - px; var phase1 = z.State.Phase;
            Expect("z01_gap31_first_step_still_walking", phase1 == ActorPhase.Walking && gap1 > 30f, $"px={px:0.###} gapAfterStep={gap1:0.###} phase={phase1} (old window would already chew at gap<=60)");
            int tick = 1; while (z.State.Phase != ActorPhase.Attacking && tick < 200) { rt.Step(); tick++; }
            float gapAt = z.State.X - px;
            Expect("z01_enters_attack_at_gap_le30", z.State.Phase == ActorPhase.Attacking && gapAt <= 30.0001f && gapAt >= 26f, $"tick={tick} attackerX={z.State.X:0.###} px={px:0.###} gap={gapAt:0.###} attackSpan=[{ZombieAttackRules.GetWorldAttackSpan(z.State).Left:0.###},{ZombieAttackRules.GetWorldAttackSpan(z.State).Right:0.###}]");
            for (var i = 0; i < 8 && z.State.Phase == ActorPhase.Attacking; i++) rt.Step();
            await Frames(2); await Capture("01_z01_wallnut_attack_at_gap30.png", "real 2-7 Z_01/Wall-nut: Attacking only after integer mX reaches p+30 (attack 20..70 vs plant 10..70 overlap>=20)");
        }
        finally { lv.QueueFree(); await Frames(2); }
    }

    // 2. Z_08 Football default attack rect (50,20): cannot start before reaching the plant (z<=p).
    private async Task TestDefaultGapZ08()
    {
        var (lv, rt, b) = await Rig("gap_football", new[] { "WALL_NUT", "POTATO_MINE", "CHERRY_BOMB", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" });
        try
        {
            var plant = await PlantAt(rt, b, "WALL_NUT", 2, 3); float px = plant.State.X;
            rt.SpawnZombieAtForTest("Z_08", px + 1f, 2); var z = ZombieNode(b, 2, "Z_08") ?? throw new Exception("Z_08 missing");
            int tick = 0; float gapAt = 99f;
            while (z.State.Phase != ActorPhase.Attacking && tick < 30) { rt.Step(); tick++; gapAt = z.State.X - px; }
            Expect("z08_football_attacks_only_at_gap_le0", z.State.Phase == ActorPhase.Attacking && gapAt <= 0.5001f && gapAt >= -8f, $"tick={tick} attackerX={z.State.X:0.###} px={px:0.###} gap={gapAt:0.###} attackSpan=[{ZombieAttackRules.GetWorldAttackSpan(z.State).Left:0.###},{ZombieAttackRules.GetWorldAttackSpan(z.State).Right:0.###}] (old gap was ~60)");
            await Frames(2); await Capture("02_z08_football_attacks_at_contact.png", "real 2-7 Z_08 Football default attack rect 50..70 reaches Wall-nut only at contact (gap<=0)");
        }
        finally { lv.QueueFree(); await Frames(2); }
    }

    // 3. Real pole vault over a Wall-nut: trigger at p+79 (not +109), small mVelX right drift, landing p-70, no shadow mid-air, shadow follows X after landing, queries filtered during vault.
    private async Task TestVaultWallnutShadowLanding()
    {
        var (lv, rt, b) = await Rig("vault_wallnut", new[] { "WALL_NUT", "POTATO_MINE", "CHERRY_BOMB", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" });
        try
        {
            var plant = await PlantAt(rt, b, "WALL_NUT", 1, 3); float px = plant.State.X;
            rt.SpawnZombieAtForTest("Z_05", px + 120f, 1); var z = ZombieNode(b, 1, "Z_05") ?? throw new Exception("Z_05 missing");
            var state = z.State;
            rt.Step();
            int preShadow = CountZombieShadows(lv);
            float preShadowX = ShadowItems(lv).FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie).X;
            Expect("z05_pre_vault_shadow_exists_and_follows_x", preShadow == 1 && MathF.Abs(preShadowX - state.Definition.GroundShadowWorldX(state.X)) < 0.02f, $"zX={state.X:0.###} zombieGroundShadows={preShadow} shadowX={preShadowX:0.###} expected={state.Definition.GroundShadowWorldX(state.X):0.###}");
            int approach = 1; while (state.Phase != ActorPhase.Vaulting && approach < 300) { rt.Step(); approach++; }
            float triggerX = state.X; float triggerGap = triggerX - px;
            var attack = ZombieAttackRules.GetAttackRect(state);
            Expect("z05_vault_trigger_uses_pre_vault_minus29_width70_at_p_plus79", state.Phase == ActorPhase.Vaulting && triggerGap >= 78f && triggerGap <= 80.01f, $"approachTicks={approach} triggerX={triggerX:0.####} px={px:0.###} gap={triggerGap:0.####} attackRect=({attack.Left},{attack.Width},{attack.Height}) expected (-29,70,115) => integer mX<=p+79; +109 is not original");
            int shadowTrigger = CountZombieShadows(lv);
            int shadowDuring = 0, minShadowDuring = 99; float xMin = triggerX, xMax = triggerX, xMid = triggerX; int midElapsed = -1; int shots = 0;
            var midDone = false;
            while (state.Phase == ActorPhase.Vaulting && shots++ < 260)
            {
                rt.Step();
                if (state.Phase == ActorPhase.Vaulting)
                {
                    int sc = CountZombieShadows(lv); shadowDuring += sc; minShadowDuring = Math.Min(minShadowDuring, sc);
                    xMin = MathF.Min(xMin, state.X); xMax = MathF.Max(xMax, state.X);
                    if (!midDone && state.VaultElapsedTicks >= 78)
                    {
                        midDone = true; midElapsed = state.VaultElapsedTicks; xMid = state.X;
                        bool nearMid = b.TryGetZombieNearPoint(plant.State, state.X, state.Y + 60f, 150f, 1, out _);
                        bool targetMid = b.TryGetZombieTargetInAttackSpan(plant.State, 0f, 900f, DamageRangeFlags.Ground, out _);
                        bool targetOff = b.TryGetZombieTargetInAttackSpan(plant.State, 0f, 900f, DamageRangeFlags.All, out _);
                        Expect("z05_in_vault_no_ground_shadow", sc == 0, $"elapsed={state.VaultElapsedTicks} shadowCount={sc} state.X={state.X:0.###} (old code kept 1 shadow following X)");
                        Expect("z05_in_vault_not_targeted_by_ground_queries", !nearMid && !targetMid && targetOff, $"nearPoint={nearMid} groundTarget={targetMid} allRangeTarget={targetOff} phase={state.Phase} flags Ground=1 All=127");
                        await Frames(2); await Capture("03_z05_vault_midair_no_shadow.png", $"real 2-7 Z_05 mid-vault elapsed={state.VaultElapsedTicks} x={state.X:0.##}; GroundShadowLayer has no zombie shadow item; 180-tick jump over Wall-nut");
                    }
                }
            }
            int vaultTicks = state.VaultElapsedTicks; float landedX = state.X;
            Expect("z05_landing_x_about_p_minus70_and_vaulted", state.Vaulted && state.Phase == ActorPhase.Walking && vaultTicks == 180 && MathF.Abs(landedX - (px - 70f)) <= 2.0f, $"triggerX={triggerX:0.###} landedX={landedX:0.###} landing-(px-70)={landedX - (px - 70f):0.###} elapsed={vaultTicks} phase={state.Phase}");
            Expect("z05_vault_trajectory_small_not_plus50_right", xMax - triggerX >= 0f && xMax - triggerX <= 4f && xMin >= triggerX - 0.5f, $"triggerX={triggerX:0.###} minX={xMin:0.###} maxX={xMax:0.###} rightDrift={xMax - triggerX:0.###} midX={xMid:0.###} midElapsed={midElapsed}");
            Expect("z05_shadow_absent_all_vault_ticks", shadowTrigger == 0 && minShadowDuring == 0 && shadowDuring == 0, $"triggerShadow={shadowTrigger} midMin={minShadowDuring} sumDuring={shadowDuring} ticks={shots}");
            int postShadow = CountZombieShadows(lv);
            var sItems = ShadowItems(lv); var zItem = sItems.FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie);
            float shadowBefore = zItem.X; float xBefore = state.X;
            bool nearAfter = b.TryGetZombieNearPoint(plant.State, state.X, state.Y + 60f, 150f, 1, out _);
            bool targetAfter = b.TryGetZombieTargetInAttackSpan(plant.State, 0f, 900f, DamageRangeFlags.Ground, out _);
            Expect("z05_landed_shadow_returns_and_ground_targeting_resumes", postShadow == 1 && nearAfter && targetAfter, $"shadowCount={postShadow} shadowX={zItem.X:0.###} stateX={state.X:0.###} nearPoint={nearAfter} groundTarget={targetAfter}");
            for (var i = 0; i < 5; i++) rt.Step();
            var zItem2 = ShadowItems(lv).FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie);
            float stateDelta = state.X - xBefore; float shadowDelta = zItem2.X - shadowBefore;
            Expect("z05_post_land_shadow_follows_live_x", MathF.Abs(shadowDelta - stateDelta) < 0.02f && MathF.Abs(zItem2.X - state.Definition.GroundShadowWorldX(state.X)) < 0.02f, $"xDelta={stateDelta:0.####} shadowDelta={shadowDelta:0.####} shadowX={zItem2.X:0.###} expected={state.Definition.GroundShadowWorldX(state.X):0.###}");
            await Frames(2); await Capture("04_z05_landed_shadow_follows_x.png", $"real 2-7 Z_05 landed x={state.X:0.##} (p-70={px - 70f:0.##}) with ground shadow restored at x={zItem2.X:0.##}");
        }
        finally { lv.QueueFree(); await Frames(2); }
    }

    // 4. Real Cherry bomb fuse over a vaulting Z_05: PEA/SNOW_PEA/ground queries ignored; Cherry flags 127 (OffGround) kills mid-vault.
    private async Task TestVaultCherryProjectileImmunity()
    {
        var (lv, rt, b) = await Rig("vault_cherry", new[] { "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" });
        try
        {
            var cherry = await PlantAt(rt, b, "CHERRY_BOMB", 2, 4); float px = cherry.State.X;
            int fuseStart = cherry.State.StateTimer, hp0 = cherry.State.Health;
            rt.SpawnZombieAtForTest("Z_05", px + 90f, 2); var z = ZombieNode(b, 2, "Z_05") ?? throw new Exception("Z_05 missing"); var state = z.State;
            int guard = 0; while (state.Phase != ActorPhase.Vaulting && guard++ < 120) rt.Step();
            Expect("vault_cherry_triggered", state.Phase == ActorPhase.Vaulting && cherry.State.StateTimer > 0, $"px={px} triggerX={state.X:0.###} gap={state.X - px:0.###} fuseRemaining={cherry.State.StateTimer} fuseStart={fuseStart} hp={hp0}");
            rt.Step(); // elapsed 1
            int hpVault0 = state.Health;
            rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", state.X - 12f, state.Y + 40f, 2, 3.33f, 20));
            for (var i = 0; i < 20; i++) rt.Step();
            var peaAlive = rt.Projectiles.Any(p => p.ProjectileId == "PEA" && p.X > state.X + 20f);
            Expect("vaulting_ignores_ground_pea", state.Phase == ActorPhase.Vaulting && state.Health == hpVault0 && peaAlive, $"hp={hpVault0}->{state.Health} phase={state.Phase} elapsed={state.VaultElapsedTicks} peaPassedBeyondZombie={peaAlive} projectiles=[{string.Join(",", rt.Projectiles.Select(p => p.ProjectileId + "@" + p.X.ToString("0.#")))}]");
            rt.SpawnProjectile(new ActorProjectileRequest(0, "SNOW_PEA", state.X - 12f, state.Y + 40f, 2, 3.33f, 20));
            for (var i = 0; i < 20; i++) rt.Step();
            var snowAlive = rt.Projectiles.Any(p => p.ProjectileId == "SNOW_PEA" && p.X > state.X + 20f);
            Expect("vaulting_ignores_ground_snow_pea_and_chill", state.Phase == ActorPhase.Vaulting && state.Health == hpVault0 && state.ChilledTicks == 0 && snowAlive, $"hp={state.Health} chilled={state.ChilledTicks} elapsed={state.VaultElapsedTicks} snowPassed={snowAlive}");
            int hpBeforeArea = state.Health;
            int hitsGroundArea = b.ApplyAreaDamage(new AreaDamageSpec(state.X, state.Y + 60f, 115f, 2, 1, 10, DamageKind.Normal, DamageFlags.None, DamageRangeFlags.Ground));
            int hpAfterGroundArea = state.Health;
            int hitsAllArea = b.ApplyAreaDamage(new AreaDamageSpec(state.X, state.Y + 60f, 115f, 2, 1, 10, DamageKind.Normal, DamageFlags.None, DamageRangeFlags.All));
            int hpAfterAllArea = state.Health;
            int hitsGroundRow = b.RowAreaDamageRequest(cherry.State, new RowAreaDamageSpec((long)cherry.State.Handle, 2, 0f, 900f, 20, DamageFlags.HitsShieldAndBody, DamageKind.Normal, DamageRangeFlags.Ground | DamageRangeFlags.Dog));
            int hpAfterRowGround = state.Health;
            int hitsAllRow = b.RowAreaDamageRequest(cherry.State, new RowAreaDamageSpec((long)cherry.State.Handle, 2, 0f, 900f, 20, DamageFlags.HitsShieldAndBody, DamageKind.Normal, DamageRangeFlags.All));
            int hpAfterAllRow = state.Health;
            Expect("vaulting_area_row_ground_flags_zero_offground_flags_hit", hitsGroundArea == 0 && hpAfterGroundArea == hpBeforeArea && hitsAllArea == 1 && hpAfterAllArea == hpBeforeArea - 10 && hitsGroundRow == 0 && hpAfterRowGround == hpAfterAllArea && hitsAllRow == 1 && hpAfterAllRow == hpBeforeArea - 30, $"hp={hpBeforeArea}->{hpAfterGroundArea}(groundArea hits={hitsGroundArea})->{hpAfterAllArea}(allArea hits={hitsAllArea})->rowGroundHits={hitsGroundRow} hp={hpAfterRowGround}->rowAllHits={hitsAllRow} hp={hpAfterAllRow}");
            await Frames(2); await Capture("05_z05_vault_midair_cherry_fuse_pea_ignored.png", $"real 2-7 Z_05 vaulting elapsed={state.VaultElapsedTicks} with live Cherry fuse remaining={cherry.State.StateTimer}; injected PEA/SNOW_PEA passed through without HP/chill change");
            // Let the same Cherry (flags127) detonate while the zombie is still IN_VAULT.
            int exp0 = rt.ActorEvents.Count(e => e.Kind == "explosion");
            bool exploded = false, vaultAtExplosion = false; int hpAfter = state.Health; bool aliveAfter = state.IsAlive; int elapsedAtExplosion = -1; int loop = 0;
            while (!exploded && loop++ < 110)
            {
                bool wasVault = state.Phase == ActorPhase.Vaulting; int wasElapsed = state.VaultElapsedTicks;
                rt.Step();
                if (rt.ActorEvents.Count(e => e.Kind == "explosion") > exp0)
                {
                    exploded = true; vaultAtExplosion = wasVault; elapsedAtExplosion = wasElapsed; hpAfter = state.Health; aliveAfter = state.IsAlive;
                }
            }
            Expect("cherry_flags127_kills_z05_while_vaulting", exploded && vaultAtExplosion && elapsedAtExplosion > 0 && elapsedAtExplosion < 180 && (!aliveAfter || hpAfter == 0), $"exploded={exploded} vaultAtExplosion={vaultAtExplosion} elapsedAtExplosion={elapsedAtExplosion} hpAfter={hpAfter} aliveAfter={aliveAfter} initialPlantHP={hp0}");
            Expect("cherry_flags127_alive_zombie_removed_after_vault_explosion", b.SnapshotActors().All(s => s.Handle != (int)state.Handle || !s.IsAlive), $"snapshotAlive={b.SnapshotActors().Any(s => s.Handle == (int)state.Handle && s.IsAlive)} phase={state.Phase}");
        }
        finally { lv.QueueFree(); await Frames(2); }
    }

    // 4b. Real Doom-shroom explosion (data damageRangeFlags 127) also kills a mid-vault Z_05.
    private async Task TestVaultDoomKills()
    {
        var (lv, rt, b) = await Rig("vault_doom", new[] { "DOOM_SHROOM", "WALL_NUT", "POTATO_MINE", "HYPNO_SHROOM", "ICE_SHROOM", "CHERRY_BOMB" });
        try
        {
            var doom = await PlantAt(rt, b, "DOOM_SHROOM", 2, 4); float px = doom.State.X;
            bool sleeping = doom.State.Sleeping; int fuseStart = doom.State.StateTimer;
            rt.SpawnZombieAtForTest("Z_05", px + 90f, 2); var z = ZombieNode(b, 2, "Z_05") ?? throw new Exception("Z_05 missing"); var state = z.State;
            int guard = 0; while (state.Phase != ActorPhase.Vaulting && guard++ < 120) rt.Step();
            bool shot = false;
            if (!shot) { await Frames(2); await Capture("06a_z05_vaulting_over_awake_doom_fuse.png", $"real 2-7 night awake DOOM_SHROOM fuse StateTimer={doom.State.StateTimer} with Z_05 vaulting at x={state.X:0.##}; Doom flags127 can hit OffGround"); shot = true; }
            int exp0 = rt.ActorEvents.Count(e => e.Kind == "explosion"); bool exploded = false, vaultAt = false; int hpAfter = state.Health; bool aliveAfter = state.IsAlive; int elapsedAt = -1; int loop = 0;
            while (!exploded && loop++ < 140)
            {
                bool wasVault = state.Phase == ActorPhase.Vaulting; int wasElapsed = state.VaultElapsedTicks;
                rt.Step();
                if (rt.ActorEvents.Count(e => e.Kind == "explosion") > exp0) { exploded = true; vaultAt = wasVault; elapsedAt = wasElapsed; hpAfter = state.Health; aliveAfter = state.IsAlive; }
            }
            Expect("doom_flags127_kills_z05_while_vaulting", !sleeping && fuseStart > 0 && exploded && vaultAt && elapsedAt > 0 && elapsedAt < 180 && (!aliveAfter || hpAfter == 0), $"sleeping={sleeping} fuseStart={fuseStart} exploded={exploded} vaultAtExplosion={vaultAt} elapsedAtExplosion={elapsedAt} hpAfter={hpAfter} aliveAfter={aliveAfter} doomFlags={ActorCatalog.LoadEmbedded().Get("P_16").FindComponent("doomBlast")!.GetInt("damageRangeFlags", -1)}");
            Expect("doom_flags127_vault_zombie_removed", b.SnapshotActors().All(s => s.Handle != (int)state.Handle || !s.IsAlive), $"snapshotAlive={b.SnapshotActors().Any(s => s.Handle == (int)state.Handle && s.IsAlive)} phase={state.Phase}");
        }
        finally { lv.QueueFree(); await Frames(2); }
    }

    // 5. Real armed Potato Mine + post-vault Z_05: landing at p-70 does not explode; ordinary Z_01 still triggers.
    private async Task TestVaultMineSafety()
    {
        var (lv, rt, b) = await Rig("vault_mine", new[] { "POTATO_MINE", "WALL_NUT", "CHERRY_BOMB", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" });
        try
        {
            var mine = await PlantAt(rt, b, "POTATO_MINE", 3, 4); float mx = mine.State.X;
            int armGuard = 0; while (mine.State.State != 2 && armGuard++ < 2100) rt.Step();
            Expect("mine_armed", mine.State.State == 2 && mine.State.Health == 300, $"state={mine.State.State} hp={mine.State.Health} mx={mx} waited={armGuard}");
            int exp0 = rt.ActorEvents.Count(e => e.Kind == "explosion");
            rt.SpawnZombieAtForTest("Z_05", mx + 100f, 3); var z = ZombieNode(b, 3, "Z_05") ?? throw new Exception("Z_05 missing"); var state = z.State;
            int approach = 0; while (state.Phase != ActorPhase.Vaulting && approach++ < 300) rt.Step();
            float triggerGap = state.X - mx;
            int v = 0; while (state.Phase == ActorPhase.Vaulting && v++ < 260) rt.Step();
            float landed = state.X;
            Expect("mine_z05_vault_trigger_and_land_p70", state.Vaulted && MathF.Abs(triggerGap - 79f) <= 1.7f && MathF.Abs(landed - (mx - 70f)) <= 2f, $"mx={mx} triggerGapRecorded={triggerGap:0.###} landed={landed:0.###} expected={mx - 70:0.###} vaultTicks={v}");
            int expAtLanding = rt.ActorEvents.Count(e => e.Kind == "explosion") - exp0;
            await Frames(2); await Capture("06_mine_armed_z05_landed_safe.png", $"real 2-7 armed Potato Mine x={mx} + Z_05 landed x={landed:0.##} (mine-70); no explosion; quirk inset 40 -> mine rect [mx+40,mx+55] vs body [z+36,z+78] overlap -32 < -30");
            for (var i = 0; i < 60; i++) rt.Step();
            int expAfter60 = rt.ActorEvents.Count(e => e.Kind == "explosion") - exp0;
            bool mineStillArmed = GodotObject.IsInstanceValid(mine) && !mine.State.RemoveRequested && mine.State.State == 2 && mine.State.Health == 300;
            Expect("z05_landing_does_not_trigger_armed_mine_60_ticks", expAtLanding == 0 && expAfter60 == 0 && mineStillArmed && state.IsAlive, $"explosionsLanding={expAtLanding} explosionsAfter60={expAfter60} mineAlive={mineStillArmed} mineState={(GodotObject.IsInstanceValid(mine) ? mine.State.State : -1)} zAlive={state.IsAlive} zX={state.X:0.###} mineX={mx}");
            // Positive control: an ordinary zombie in the same row still triggers the mine.
            rt.SpawnZombieAtForTest("Z_01", mx + 60f, 3); rt.Step(); var plain = ZombieNode(b, 3, "Z_01") ?? throw new Exception("plain Z_01 missing");
            int trig = 0; while (rt.ActorEvents.Count(e => e.Kind == "explosion") == exp0 && trig++ < 400) rt.Step();
            bool exploded = rt.ActorEvents.Count(e => e.Kind == "explosion") > exp0;
            Expect("mine_still_triggers_on_ordinary_z01", exploded && (!plain.State.IsAlive || plain.State.Health <= 0) && !(GodotObject.IsInstanceValid(mine) && mine.State.IsAlive), $"exploded={exploded} afterTicks={trig} plainAlive={plain.State.IsAlive} plainHP={plain.State.Health} mineValid={GodotObject.IsInstanceValid(mine)}");
        }
        finally { lv.QueueFree(); await Frames(2); }
    }

    // 6. Awake Cherry/Doom/Ice/Hypno: eat pose + chew timed feedback but zero HP loss; Doom/Ice still detonate; Hypno charm wins.
    private async Task TestAwakeChewImmune()
    {
        var picks = new[] { "CHERRY_BOMB", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", "WALL_NUT", "POTATO_MINE" };
        // Cherry (day/night non-nocturnal, always awake).
        {
            var (lv, rt, b) = await Rig("awake_cherry", picks);
            try
            {
                var cherry = await PlantAt(rt, b, "CHERRY_BOMB", 2, 3); float px = cherry.State.X;
                rt.SpawnZombieAtForTest("Z_01", px + 20f, 2); var z = ZombieNode(b, 2, "Z_01") ?? throw new Exception("Z_01 missing"); var state = z.State;
                int hp0 = cherry.State.Health, minHp = hp0, bites = 0; bool sawAttack = false, sawChewEvent = false, canBeEatenSeen = true; int maxFlash = 0, firstAttack = -1; int exp0 = rt.ActorEvents.Count(e => e.Kind == "explosion");
                bool shot = false;
                for (var i = 0; i < 140; i++)
                {
                    rt.Step();
                    if (state.Phase == ActorPhase.Attacking) { sawAttack = true; if (firstAttack < 0) firstAttack = i; }
                    if (GodotObject.IsInstanceValid(cherry) && cherry.State.IsAlive)
                    {
                        minHp = Math.Min(minHp, cherry.State.Health); if (cherry.State.Health < hp0) bites++; canBeEatenSeen &= cherry.State.CanBeEaten; maxFlash = Math.Max(maxFlash, cherry.State.EatenFlashCountdown);
                    }
                    if (rt.ActorEvents.Count(e => e.Kind == "ChewEffect") > 0) sawChewEvent = true;
                    if (!shot && sawAttack && i >= firstAttack + 22) { shot = true; await Frames(2); await Capture("07_cherry_awake_chew_zero_hp_loss.png", $"real 2-7 awake CHERRY fuse StateTimer={cherry.State.StateTimer} hp={cherry.State.Health} with Z_01 Attacking; chew timed effect fired, zero bite damage"); }
                    if (rt.ActorEvents.Count(e => e.Kind == "explosion") > exp0) break;
                }
                bool exp = rt.ActorEvents.Count(e => e.Kind == "explosion") > exp0;
                Expect("cherry_awake_chew_immune_still_chews_and_explodes", sawAttack && minHp == hp0 && bites == 0 && canBeEatenSeen && (sawChewEvent || maxFlash > 0) && exp, $"hp={hp0}->min={minHp} bites={bites} sawAttack={sawAttack} firstAttackTick={firstAttack} ChewEffectEvent={sawChewEvent} maxFlash={maxFlash} CanBeEatenStayedTrue={canBeEatenSeen} exploded={exp} cuesTail=[{string.Join(",", rt.Audio.CueLog.Skip(Math.Max(0, rt.Audio.CueLog.Count - 12)))}]");
            }
            finally { lv.QueueFree(); await Frames(2); }
        }
        // Doom-shroom and Ice-shroom awake on night 2-7.
        foreach (var id in new[] { "DOOM_SHROOM", "ICE_SHROOM" })
        {
            var (lv, rt, b) = await Rig("awake_" + id.ToLowerInvariant(), picks);
            try
            {
                var plant = await PlantAt(rt, b, id, 2, 2); float px = plant.State.X;
                bool sleepingAtStart = plant.State.Sleeping; int hp0 = plant.State.Health, minHp = hp0, bites = 0; bool awakeImmune = plant.State.IsAwakeChewImmune; bool canBeEaten = plant.State.CanBeEaten;
                rt.SpawnZombieAtForTest("Z_01", px + 20f, 2); var z = ZombieNode(b, 2, "Z_01") ?? throw new Exception("Z_01 missing"); var state = z.State;
                bool sawAttack = false, sawChewEvent = false, shot = false; int maxFlash = 0; int firstAttack = -1; int exp0 = rt.ActorEvents.Count(e => e.Kind == "explosion"); bool removed = false; int hpAfterDetonation = -1; int chilledAtDetonation = -1;
                for (var i = 0; i < 180; i++)
                {
                    rt.Step();
                    if (state.Phase == ActorPhase.Attacking) { sawAttack = true; if (firstAttack < 0) firstAttack = i; }
                    if (GodotObject.IsInstanceValid(plant) && plant.State.IsAlive)
                    {
                        minHp = Math.Min(minHp, plant.State.Health); if (plant.State.Health < hp0) bites++; maxFlash = Math.Max(maxFlash, plant.State.EatenFlashCountdown);
                    }
                    if (rt.ActorEvents.Any(e => e.Kind == "ChewEffect")) sawChewEvent = true;
                    if (!shot && sawAttack && i >= firstAttack + 22 && GodotObject.IsInstanceValid(plant) && plant.State.IsAlive) { shot = true; await Frames(2); await Capture($"08_{id.ToLowerInvariant()}_awake_chew_zero_hp_loss.png", $"real 2-7 night awake {id} StateTimer={plant.State.StateTimer} hp={plant.State.Health} with Z_01 Attacking; chew feedback fires, zero bite damage"); }
                    if (!removed && (!GodotObject.IsInstanceValid(plant) || !plant.State.IsAlive || plant.State.RemoveRequested)) { removed = true; hpAfterDetonation = state.Health; chilledAtDetonation = state.ChilledTicks; }
                    if (removed && i > 2) break;
                }
                bool exp = id == "DOOM_SHROOM" ? rt.ActorEvents.Count(e => e.Kind == "explosion") > exp0 : rt.ActorEvents.Any(e => e.Kind == "ice") || state.ChilledTicks > 0 || state.IceTrapTicks > 0;
                Expect($"{id.ToLowerInvariant()}_awake_chew_immune_detonates", !sleepingAtStart && awakeImmune && canBeEaten && sawAttack && minHp == hp0 && bites == 0 && (sawChewEvent || maxFlash > 0) && removed && exp, $"sleeping={sleepingAtStart} awakeImmune={awakeImmune} canBeEaten={canBeEaten} hp={hp0}->min={minHp} bites={bites} sawAttack={sawAttack} firstAttackTick={firstAttack} ChewEffect={sawChewEvent} maxFlash={maxFlash} removed={removed} postDetonateEffect={exp} zHP={hpAfterDetonation} chilled={chilledAtDetonation} zMindControlled={state.MindControlled}");
            }
            finally { lv.QueueFree(); await Frames(2); }
        }
        // Hypno awake: no bite HP loss; the chew timed event charms the zombie at the first chew.
        {
            var (lv, rt, b) = await Rig("awake_hypno", picks);
            try
            {
                var hypno = await PlantAt(rt, b, "HYPNO_SHROOM", 2, 2); float px = hypno.State.X;
                int hp0 = hypno.State.Health; bool sleeping = hypno.State.Sleeping;
                rt.SpawnZombieAtForTest("Z_01", px + 20f, 2); var z = ZombieNode(b, 2, "Z_01") ?? throw new Exception("Z_01 missing"); var state = z.State;
                int minHp = hp0, bites = 0; bool sawAttack = false; int tick = 0;
                for (; tick < 100 && !state.MindControlled; tick++)
                {
                    rt.Step();
                    if (state.Phase == ActorPhase.Attacking) sawAttack = true;
                    if (GodotObject.IsInstanceValid(hypno) && hypno.State.IsAlive) { minHp = Math.Min(minHp, hypno.State.Health); if (hypno.State.Health < hp0) bites++; }
                }
                Expect("hypno_awake_no_bite_hp_loss_charms_at_chew", !sleeping && sawAttack && minHp == hp0 && bites == 0 && state.MindControlled, $"sleeping={sleeping} sawAttack={sawAttack} hp={hp0}->min={minHp} bites={bites} mindControlled={state.MindControlled} tick={tick} hypnoValid={GodotObject.IsInstanceValid(hypno)} plantRemoved={(GodotObject.IsInstanceValid(hypno) ? hypno.State.RemoveRequested : true)}");
                await Frames(2); await Capture("09_hypno_awake_charmed_zombie.png", $"real 2-7 night awake Hypno-shroom: Z_01 was in eat pose but HP stayed 300; charm fired at chew event (MindControlled={state.MindControlled})");
            }
            finally { lv.QueueFree(); await Frames(2); }
        }
    }

    // 7. Day board: nocturnal mushrooms sleep and are ordinary edible plants (HP drops); no awake-only immunity, no detonation/charm.
    private async Task TestSleepingMushroomsDay()
    {
        var (lv, rt, b) = await Rig("day_sleep", Array.Empty<string>(), "1-2", 2);
        try
        {
            if (rt.Layout.Terrain == TerrainKind.Day)
            {
                var rows = new[] { 1, 2, 3 }; var ids = new[] { "P_13", "P_15", "P_16" }; var plants = new List<(string id, Actor a, Actor z)>();
                foreach (var (id, r) in ids.Zip(rows))
                {
                    var rowY = BoardGeometry.GridToPixelY(0, r, rt.Layout.Terrain) - 3f;
                    var h = b.Spawn(new ActorSpawnRequest(id, BoardGeometry.GridToPixelX(3), rowY, r, true, false, string.Empty, Array.Empty<string>()));
                    rt.Step(); var actor = ((IDictionary)ActorsField.GetValue(b)!).Values.Cast<Actor?>().FirstOrDefault(a => a != null && a.State.Handle == h.Id);
                    if (actor == null) throw new Exception("spawn failed " + id);
                    rt.SpawnZombieAtForTest("Z_01", actor.State.X + 20f, r); rt.Step();
                    var z = ZombieNode(b, r, "Z_01") ?? throw new Exception("day Z_01 missing row " + r);
                    plants.Add((id, actor, z));
                }
                for (var i = 0; i < 88; i++) rt.Step();
                foreach (var (id, a, z) in plants)
                {
                    Expect($"day_sleeping_{id}_is_edible_takes_bite_damage", a.State.Sleeping && a.State.CanBeEaten && !a.State.IsAwakeChewImmune && a.State.Health < 300 && !z.State.MindControlled && z.State.ChilledTicks == 0 && z.State.IceTrapTicks == 0, $"id={id} sleeping={a.State.Sleeping} canBeEaten={a.State.CanBeEaten} awakeImmune={a.State.IsAwakeChewImmune} hp={a.State.Health} zombiePhase={z.State.Phase} mindControlled={z.State.MindControlled} chilled={z.State.ChilledTicks} iceTrap={z.State.IceTrapTicks} explosions={rt.ActorEvents.Count(e => e.Kind == "explosion")}");
                }
                Expect("day_sleeping_no_doom_explosion_or_ice_detonation", plants[1].a.State.Health < 300 && plants[2].a.State.Health < 300 && plants[1].a.State.State == 0 && plants[2].a.State.State == 0, $"ICE state={plants[1].a.State.State} DOOM state={plants[2].a.State.State} explosions={rt.ActorEvents.Count(e => e.Kind == "explosion")}");
                await Frames(2); await Capture("10_day_sleeping_mushrooms_are_eaten_normally.png", "real day level 1-2: Hypno/Ice/Doom asleep show sleeping pose and are eaten (HP below 300, no freezes/explosions yet)");
            }
            else { Expect("day_sleep_rig_is_day", false, $"terrain={rt.Layout.Terrain}"); }
        }
        finally { lv.QueueFree(); await Frames(2); }
    }
}
