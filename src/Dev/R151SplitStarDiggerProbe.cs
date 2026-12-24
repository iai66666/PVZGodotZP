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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r151 real-window acceptance probe for W4 P_29 SPLIT_PEA, P_30 STARFRUIT and Z_18 DIGGER.
/// Boots the real routed 4-1 LevelScene (LevelRuntime/ActorSceneBridge/PlantActor/ZombieActor/
/// AudioDirector/projectile layer), spawns through the bridge, and drives the actual projectile
/// pool (PEA, BACK_PEA, STAR). Usage:
///   godot --path . --scene=res://src/Dev/R151SplitStarDiggerProbe.tscn -- --out=DIR --tag=name --wide=0
/// </summary>
public partial class R151SplitStarDiggerProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r151-splitstar-digger-probe";
    private string _tag = "r151";
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R151 PASS " : "R151 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors().ToArray())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private static bool ShadowVisible(Actor actor)
    {
        var s = typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(actor.Sprite!);
        return s is CanvasItem ci && ci.Visible;
    }
    private static bool IsDiggerSkipHandled(int age, float vx) => StarTargetRules.SkipsEarlyDigger(age, vx);

    private string WriteProfile(LevelDef level, string name)
    {
        var unlocks = level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = Math.Min(50, level.Definition.Index + 1),
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }
    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }
    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, "r151_" + _tag + "_" + levelId.Replace('-', '_')));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        var runtimeField = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
        if (runtimeField is not LevelRuntime rt) return (scene, null);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            IReadOnlyList<string> pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        return (scene, rt);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            PVZGodotZP.UI.Menus.MenuSettings.EnsureLoaded();
            PVZGodotZP.UI.Menus.MenuSettings.Widescreen16x9 = _wide;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            PVZGodotZP.UI.WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            var display = DisplayServer.GetName();
            GD.Print($"R151 META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} out={_outDir}");
            Check("real window (not headless)", display != "headless", "display=" + display);
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y}");

            var catalog = ActorCatalog.LoadEmbedded();
            var data = GameDataLoader.LoadEmbedded();
            var p29 = catalog.Get("P_29");
            var p30 = catalog.Get("P_30");
            var z18 = catalog.Get("Z_18");
            Check("P_29 SPLIT_PEA implemented: cost125/recharge750 HP300 attack150; two heads; BACK_PEA backwards; blink clipRoll2",
                p29.Status == ActorImplementationStatus.Implemented && p29.Health == 300 && p29.AttackInterval == 150 &&
                data.GetPlant("SPLIT_PEA").Cost == 125 && data.GetPlant("SPLIT_PEA").RechargeTicks == 750 &&
                p29.SplitPea is { BackProjectileId: "BACK_PEA", FrontDamageRangeFlags: 1, BackDamageRangeFlags: 1 } spspec &&
                spspec.FrontShoot is { Animation: "anim_shooting", FrameCount: 25, Rate: 45f, Counter: 26 } &&
                spspec.BackShoot is { Animation: "anim_splitpea_shooting", FrameCount: 13, Rate: 35f, Counter: 26 } &&
                p29.Reanim is { Body: "SplitPea", HeadIdle: "anim_head_idle", AttachmentLayers.Count: 1 } &&
                p29.Blink is { ClipRoll: 2 } && catalog.GetProjectile("BACK_PEA").Motion == ProjectileMotionKind.Backwards,
                $"status={p29.Status} back={p29.SplitPea?.BackProjectileId}");
            Check("P_30 STARFRUIT implemented: cost125/recharge750 HP300 attack150; anim_shoot 17f@28 c40 fire39; STAR five velocities; no shadow",
                p30.Status == ActorImplementationStatus.Implemented && p30.Health == 300 && p30.AttackInterval == 150 &&
                data.GetPlant("STARFRUIT").Cost == 125 && data.GetPlant("STARFRUIT").RechargeTicks == 750 &&
                p30.Shoot is { Layer: "body", Animation: "anim_shoot", FrameCount: 17, Rate: 28f, Counter: 40, FireTick: 39 } &&
                p30.Starfruit is { StarSpeed: 3.33f, StarAngleDegrees: 30f, DiggerTargetWidthBonus: 10f } &&
                p30.Shadow is null && p30.PlantDrawHeightOffset == 10f &&
                catalog.GetProjectile("STAR") is { Motion: ProjectileMotionKind.Star, Family: ProjectileFamily.Star, Image: "images/Projectile_star.png" },
                $"status={p30.Status} star={catalog.GetProjectile("STAR").Motion}");
            Check("Z_18 DIGGER implemented: torso270 helmet100 type4; phases 32..39; walk 37f; death anim40 rate18; charred_digger; pickup tracks",
                z18.Status == ActorImplementationStatus.Implemented && z18.Health == 270 &&
                z18.FindComponent("armor")?.GetInt("helmetHealth", 0) == 100 && z18.Melee is { BodyLeft: 50f, BodyWidth: 28f } &&
                z18.Digger is { TunnelingState: 32, RisingState: 33, PauseWithoutAxeState: 34, RiseWithoutAxeState: 35, StunnedState: 36, WalkingState: 37, WalkingWithoutAxeState: 38 } d &&
                d.TunnelSpeedMin == 0.66f && d.TunnelSpeedMax == 0.68f && d.WalkSpeed == 0.12f &&
                z18.Walk is { FrameCount: 37, StartFrame: 18, EndFrame: 54 } && z18.Death is { AnimationFrames: 40, RateMin: 18f, RateMax: 18f } &&
                z18.Digger!.PickaxeTrack == "Zombie_digger_pickaxe" && z18.Digger.DirtTrack == "Zombie_digger_dirt" &&
                z18.Burn is { Reanim: "Zombie_charred_digger" },
                $"status={z18.Status} dig={z18.Digger?.TunnelingState}");
            Check("new particle assets/systems and audio: digger_tunnel, digger_rise, wakeup, Star splat textures loaded",
                ParticleCatalog.TryGet("digger_tunnel", out _) && ParticleCatalog.TryGet("digger_rise", out _) &&
                FoleyCueTable.TryGet("wakeup", out var wk) && wk.FoleyType == 83 && wk.Candidates.Contains("wakeup.ogg") &&
                File.Exists(Path.Combine(ProjectSettings.GlobalizePath("res://assets_local/generated/startup_slice/images/Projectile_star.png"))),
                "particles/cues/assets");

            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "4-1") ?? throw new Exception("4-1 missing");
            (scene, var rt) = await OpenBattle(level, "4-1");
            if (rt is null) { Check("LevelScene 4-1 battle opened", false, "runtime null"); return; }
            Check("battle reached 4-1 fog + pool", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Fog,
                $"phase={rt.Phase} terrain={rt.Plan.Terrain} tick={rt.BattleTick}");
            KillAllZombies(rt);
            rt.Step();
            var bridge = (ActorSceneBridge)rt.Bridge;
            var combat = (IActorCombatBridge)rt.Bridge;
            var terrain = rt.Plan.Terrain;
            int CueCount(string cue) => rt!.Audio.CueLog.Count(c => c == cue);

            // ---------------- SPLIT_PEA ----------------
            var bx = (float)BoardGeometry.GridToPixelX(2);
            var by = (float)BoardGeometry.GridToPixelY(2, 1, terrain);
            var sph = bridge.Spawn(new ActorSpawnRequest("P_29", bx, by, 1, true, false, string.Empty, Array.Empty<string>()));
            var spn = NodeFor(rt, sph.Id);
            var sp = spn?.State;
            Check("P_29 spawned through real ActorSceneBridge as PlantActor", spn is PlantActor && sp is not null && sp.IsAlive && sp.Definition.LegacyId == "SPLIT_PEA",
                $"handle={sph.Id} node={spn?.GetType().Name}");
            if (sp is null || spn is null || spn.Sprite is not { } spsprite || spsprite.Body is not { } spbody)
            { Check("splitpea visual bound", false, "missing body"); return; }
            await Frames(2);
            Check("SplitPea presentation: Body SplitPea + front head anim_head_idle + one extra head anim_splitpea_idle; actor shadow visible",
                spsprite.BodyDefinition?.Name == "SplitPea" && spbody.CurrentAnimation?.Name == "anim_idle" &&
                spsprite.Head?.CurrentAnimation?.Name == "anim_head_idle" && spsprite.ExtraHeads.Count == 1 &&
                spsprite.ExtraHeads[0].CurrentAnimation?.Name == "anim_splitpea_idle" && ShadowVisible(spn),
                $"body={spbody.CurrentAnimation?.Name} head={spsprite.Head?.CurrentAnimation?.Name} extra={spsprite.ExtraHeads.FirstOrDefault()?.CurrentAnimation?.Name}");

            var fh = bridge.Spawn(new ActorSpawnRequest("Z_01", bx + 260f, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            var bh = bridge.Spawn(new ActorSpawnRequest("Z_01", bx - 140f, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            var fz = NodeFor(rt, fh.Id)?.State; var bz = NodeFor(rt, bh.Id)?.State;
            if (fz is null || bz is null) { Check("splitpea targets missing", false); return; }
            sp.AttackCooldown = 1;
            rt.Step();
            Check("SplitPea launch tick: both heads PLAY (shot ticks 0), no projectile yet", sp.SplitPeaFrontShotTick == 0 && sp.SplitPeaBackShotTick == 0 && rt.Projectiles.Count == 0,
                $"front={sp.SplitPeaFrontShotTick} back={sp.SplitPeaBackShotTick} proj={rt.Projectiles.Count}");
            for (var i = 0; i < 3; i++) rt.Step();
            await Frames(2);
            Check("SplitPea visual seek: head anim_shooting 25f@45fps, back anim_splitpea_shooting 13f@35fps, AutoAdvance off, blend <=20",
                spsprite.Head?.CurrentAnimation?.Name == "anim_shooting" && spsprite.Head?.CurrentAnimation?.FrameCount == 25 &&
                spsprite.ExtraHeads.Count == 1 && spsprite.ExtraHeads[0].CurrentAnimation?.Name == "anim_splitpea_shooting" &&
                !spsprite.Head!.AutoAdvance && !spsprite.ExtraHeads[0].AutoAdvance &&
                Math.Abs(spsprite.Head.Speed - 45f / 12f) < 0.05f && Math.Abs(spsprite.ExtraHeads[0].Speed - 35f / 12f) < 0.05f &&
                spsprite.Head.MaxBlendCounter <= 20 && spsprite.ExtraHeads[0].MaxBlendCounter <= 20,
                $"front={spsprite.Head?.CurrentAnimation?.Name} back={spsprite.ExtraHeads.FirstOrDefault()?.CurrentAnimation?.Name}");
            await Shot("splitpea_both_heads_shooting");
            for (var i = 0; i < 22; i++) rt.Step(); // shot tick 25 -> UpdateShooting counter==1 fires both heads
            var pe = rt.Projectiles.OfType<PeaProjectile>().Where(p => !p.IsFireball && p.Motion == ProjectileMotionKind.Straight).ToArray();
            var backPea = rt.Projectiles.OfType<BackwardsPeaProjectile>().ToArray();
            var peaDx = pe.Length > 0 && backPea.Length > 0 ? pe[0].X - backPea[0].X : 0f;
            // Both projectiles advance once in the spawn tick: front +3.33, back -3.33, so the
            // post-update gap is 88 + 6.66*n (n=1 in the source tick order).
            var peaSteps = MathF.Round((peaDx - 88f) / 6.66f);
            Check("SplitPea tick25: real pool has PEA (straight, no bypass) + BACK_PEA (backwards, bypass shield), origins differ by 88, both Ground",
                pe.Length == 1 && backPea.Length == 1 && pe[0].Motion == ProjectileMotionKind.Straight &&
                backPea[0].Motion == ProjectileMotionKind.Backwards && backPea[0].RangeFlags == DamageRangeFlags.Ground &&
                pe[0].RangeFlags == DamageRangeFlags.Ground && pe[0].DamageFlagsOnHit(false) == DamageFlags.None &&
                backPea[0].DamageFlagsOnHit(false) == DamageFlags.BypassShield &&
                peaSteps >= 0f && MathF.Abs(peaDx - 88f - 6.66f * peaSteps) < 0.03f &&
                MathF.Abs((pe[0].X - sp.X) - sp.MuzzleLocalX) < 3.5f && MathF.Abs(backPea[0].VelocityX + 3.33f) < 0.01f,
                $"peas={pe.Length} back={backPea.Length} dx={F((pe.FirstOrDefault()?.X ?? 0) - (backPea.FirstOrDefault()?.X ?? 0))} muzzle={F(sp.MuzzleLocalX)}");
            var hb = 0; while (bz.Health >= 270 && hb++ < 120) rt.Step();
            var hf = 0; while (fz.Health >= 270 && hf++ < 180) rt.Step();
            Check("SplitPea real projectiles damage both targets: back (shield-less) first and front", bz.Health < 270 && fz.Health < 270,
                $"back={bz.Health}@{hb} front={fz.Health}@{hf}");
            await Shot("splitpea_hits_back_and_front");

            // ---------------- STARFRUIT ----------------
            var sx = (float)BoardGeometry.GridToPixelX(3);
            var sy = (float)BoardGeometry.GridToPixelY(3, 0, terrain);
            var sh = bridge.Spawn(new ActorSpawnRequest("P_30", sx, sy, 0, true, false, string.Empty, Array.Empty<string>()));
            var sun = NodeFor(rt, sh.Id);
            var st = sun?.State;
            Check("P_30 spawned through real ActorSceneBridge as PlantActor", sun is PlantActor && st is not null && st.IsAlive && st.Definition.LegacyId == "STARFRUIT",
                $"handle={sh.Id} node={sun?.GetType().Name}");
            if (st is null || sun is null || sun.Sprite is not { } stsprite || stsprite.Body is not { } stbody)
            { Check("starfruit visual bound", false, "missing body"); return; }
            var sth = bridge.Spawn(new ActorSpawnRequest("Z_01", sx - 240f, 0f, 0, false, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            st.AttackCooldown = 1;
            rt.Step();
            for (var i = 0; i < 3; i++) rt.Step();
            await Frames(2);
            Check("Starfruit launch: ShotActive, body anim_shoot 17f@28fps seek-driven, blend<=20",
                st.ShotActive && st.ActiveShoot?.Animation == "anim_shoot" && stbody.CurrentAnimation?.Name == "anim_shoot" &&
                !stbody.AutoAdvance && Math.Abs(stbody.Speed - 28f / 12f) < 0.05f && stbody.MaxBlendCounter <= 20,
                $"active={st.ShotActive} anim={stbody.CurrentAnimation?.Name} speed={F(stbody.Speed)} blend={stbody.MaxBlendCounter}");
            for (var i = 0; i < 36; i++) rt.Step();
            await Frames(2);
            var stars = rt.Projectiles.OfType<StarProjectile>().ToArray();
            var ordered = stars.OrderBy(s => s.VelocityX).ThenBy(s => s.VelocityY).ToArray();
            var hasLeft = stars.Any(s => MathF.Abs(s.VelocityX + 3.33f) < 0.001f && s.VelocityY == 0f);
            var hasUp = stars.Any(s => s.VelocityX == 0f && MathF.Abs(s.VelocityY + 3.33f) < 0.001f);
            var hasDown = stars.Any(s => s.VelocityX == 0f && MathF.Abs(s.VelocityY - 3.33f) < 0.001f);
            var hasUpDiag = stars.Any(s => MathF.Abs(s.VelocityX - 2.883865f) < 0.001f && MathF.Abs(s.VelocityY - 1.665f) < 0.001f);
            var hasDownDiag = stars.Any(s => MathF.Abs(s.VelocityX - 2.883865f) < 0.001f && MathF.Abs(s.VelocityY + 1.665f) < 0.001f);
            Check("Starfruit tick39 real pool: five STAR velocities left/up/down/+30/-30 at 3.33, all spawned around mX+25,mY+25 with Ground flags",
                stars.Length == 5 && hasLeft && hasUp && hasDown && hasUpDiag && hasDownDiag && ordered.All(s => s.RangeFlags == DamageRangeFlags.Ground) &&
                stars.All(s => MathF.Abs(s.RotationSpeed) >= 0.05f && MathF.Abs(s.RotationSpeed) <= 0.1f) &&
                stars.Select(s => s.RotationSpeed).Distinct().Count() > 1 &&
                stars.All(s => s.Y > 0f && s.Motion == ProjectileMotionKind.Star),
                $"stars={stars.Length} rot={string.Join(',', stars.Select(s => F(s.RotationSpeed)))}");
            var leftStar = stars.FirstOrDefault(s => s.VelocityX < 0f);
            var rightStar = stars.FirstOrDefault(s => s.VelocityX > 0f);
            Check("Starfruit shield flags: left-moving STAR bypasses shield, diagonal/right does not; early-Digger skip is age<25 & vx>=0",
                leftStar is not null && leftStar.DamageFlagsOnHit(false) == DamageFlags.BypassShield &&
                rightStar is not null && rightStar.DamageFlagsOnHit(false) == DamageFlags.None &&
                IsDiggerSkipHandled(24, 0f) && !IsDiggerSkipHandled(25, 0f) && !IsDiggerSkipHandled(10, -3.33f),
                $"left={(leftStar?.DamageFlagsOnHit(false))} right={rightStar?.DamageFlagsOnHit(false)}");
            await Shot("starfruit_five_star_volley");
            for (var i = 0; i < 22; i++) rt.Step(); // tick39 -> tick61: anim_shoot 17f@28 ends
            Check("Starfruit ShotActive clears at anim_shoot end (tick61) and BodyAnimationRateFps returns to 12",
                !st.ShotActive && st.BodyAnimationRateFps == 12f, $"tick={st.ShotTick} active={st.ShotActive} rate={F(st.BodyAnimationRateFps)}");
            var starGoneTicks = 0;
            while (stars.Any(s => rt.Projectiles.Contains(s)) && starGoneTicks++ < 450) rt.Step();
            Check("Starfruit up/down/diagonal stars leave the 40..600 Y band / board and are culled from the real pool",
                stars.All(s => !rt.Projectiles.Contains(s)), $"ticks={starGoneTicks}");

            // ---------------- F-04: Starfruit target rect includes Altitude + BodyTopOffset ----------------
            var altSx = (float)BoardGeometry.GridToPixelX(1);
            var altSy = (float)BoardGeometry.GridToPixelY(1, 2, terrain);
            var altSh = bridge.Spawn(new ActorSpawnRequest("P_30", altSx, altSy, 2, true, false, string.Empty, Array.Empty<string>()));
            var altStar = NodeFor(rt, altSh.Id)?.State;
            var altPh = bridge.Spawn(new ActorSpawnRequest("Z_19", 300f, 0f, 3, false, false, string.Empty, Array.Empty<string>()));
            var altPogo = NodeFor(rt, altPh.Id)?.State;
            if (altStar is null || altPogo is null) { Check("altitude test actors missing", false); return; }
            altPogo.Y = 335f;
            altPogo.State = PogoComponent.StateHighBounce1;
            altPogo.Speed = 0f;
            altPogo.Altitude = 55f;
            altPogo.BodyTopOffset = 0f;
            var altReach = CombatEligibility.EffectedByDamage(altPogo, DamageRangeFlags.Ground);
            var altWithAltitude = StarTargetRules.FindStarFruitTarget(altStar, altStar.Definition.Starfruit!, new[] { altPogo });
            altPogo.Altitude = 0f;
            var altControl = StarTargetRules.FindStarFruitTarget(altStar, altStar.Definition.Starfruit!, new[] { altPogo });
            Check("F-04 real 4-1: P_30 col1/row2 center(160,290) vs Pogo row3 X300 Y335 alt55 -> rectY 280 centerY 337 angle 13.4 => no target; alt0 => target",
                altReach && !altWithAltitude && altControl,
                $"reach={altReach} withAlt={altWithAltitude} control={altControl} plant=({F(altStar.X)},{F(altStar.Y)}) pogo=({F(altPogo.X)},{F(altPogo.Y)})");
            altStar.AiEnabled = false;
            altPogo.AiEnabled = false;

            // ---------------- DIGGER ----------------
            var dh = bridge.Spawn(new ActorSpawnRequest("Z_18", 600f, 0f, 4, true, false, string.Empty, Array.Empty<string>()));
            var dn = NodeFor(rt, dh.Id);
            var dz = dn?.State;
            Check("Z_18 spawned through real ActorSceneBridge as ZombieActor: tunneling state32, Underground, helmet100, pickaxe, sound cue",
                dn is ZombieActor && dz is not null && dz.IsAlive && dz.State == DiggerComponent.StateTunneling && dz.Underground &&
                !dz.OffGroundOnly && dz.HideGroundShadow && dz.HasPickaxe && dz.HelmetHealth == 100 && dz.HelmetType == 4 &&
                dz.Speed >= 0.66f && dz.Speed <= 0.68f && rt.Audio.CueLog.Count(c => c == "foley_digger") >= 1,
                $"state={dz?.State} speed={F(dz?.Speed ?? 0)} helmet={dz?.HelmetHealth} cues={CueCount("foley_digger")}");
            if (dz is null || dn is null || dn.Sprite is not { } dzsprite || dzsprite.Body is not { } dzbody)
            { Check("digger visual bound", false, "missing body"); return; }
            for (var i = 0; i < 3; i++) rt.Step();
            await Frames(2);
            Check("Digger tunneling visual: body anim_dig loop 12fps tick-driven, no shadow, shadow hidden",
                dzbody.CurrentAnimation?.Name == "anim_dig" && !dzbody.AutoAdvance &&
                Math.Abs(dzbody.Speed - 12f / 16f) < 0.03f && !dz.ShowsGroundShadow,
                $"anim={dzbody.CurrentAnimation?.Name} speed={F(dzbody.Speed)} shadow={dz.ShowsGroundShadow}");
            // ---------------- r152: attached PARTICLE_DIGGER_TUNNEL follows the actor ----------------
            var dna = dn as ZombieActor;
            var tunnelNode = dna?.DiggerTunnelParticleNode;
            var tunnelState = tunnelNode?.State;
            Check("r152 spawn: attached digger_tunnel ParticleEffectNode at (X+60,Y+100), z=same as zombie",
                tunnelNode is not null && tunnelState is not null && tunnelState.Name == "digger_tunnel" && tunnelNode.Visible &&
                tunnelNode.ZIndex == dn.ZIndex && MathF.Abs(tunnelState.CenterX - (dz.X + 60f)) < 0.05f &&
                MathF.Abs(tunnelState.CenterY - (dz.Y + 100f)) < 0.05f,
                tunnelState == null ? "no attached tunnel node" : $"state={tunnelState.Name} center=({F(tunnelState.CenterX)},{F(tunnelState.CenterY)}) expect=({F(dz.X + 60f)},{F(dz.Y + 100f)}) z={tunnelNode!.ZIndex}/actor={dn.ZIndex} updates={tunnelState.Updates}");
            var followStartX = dz.X;
            var followStartCenter = tunnelState?.CenterX ?? 0f;
            var diggerBaseSpriteX = dzsprite.Position.X;
            var diggerBaseScaleX = dzsprite.Scale.X;
            Check("R3-V3 pre-state: TUNNELING is NOT IsWalkingBackwards; full sprite scale stays positive and no +90 overlay shift",
                !ZombieAttackRules.IsWalkingBackwards(dz) && dzsprite.Scale.X > 0f &&
                MathF.Abs(dzsprite.Position.X - diggerBaseSpriteX) < 0.01f && MathF.Abs(dzsprite.Scale.X - diggerBaseScaleX) < 0.01f,
                $"scale={dzsprite.Scale} posX={F(dzsprite.Position.X)}");
            var ds0 = combat.SnapshotActors().FirstOrDefault(s => s.Handle == dz.Handle);
            Check("Digger tunneling reach: real snapshot EffectedByDamage Ground=false/OffGround=false/Underground=true; ice excluded",
                ds0.IsZombie && !ds0.EffectedByDamage(DamageRangeFlags.Ground) && !ds0.EffectedByDamage(DamageRangeFlags.OffGround) &&
                ds0.EffectedByDamage(DamageRangeFlags.Underground) && !IceTrapRules.CanBeChilled(dz),
                $"flagsGround={ds0.EffectedByDamage(DamageRangeFlags.Ground)} underground={ds0.EffectedByDamage(DamageRangeFlags.Underground)}");
            // Real PEA fired by SPLIT_PEA at the tunneling Digger does no damage.
            var p29Def = catalog.Get("P_29");
            var peaDef = catalog.GetProjectile("BACK_PEA");
            var dummyOwner = sp;
            ((IActorHost)bridge).SpawnProjectileRequest(dummyOwner, catalog.GetProjectile("PEA"), dz.X - 100f, (float)BoardGeometry.GridToPixelY(0, 4, terrain) + 10f, 4, 1, DamageRangeFlags.Ground);
            for (var i = 0; i < 40; i++) rt.Step();
            Check("real PEA passes tunneling Digger untouched (health270/helmet100); only underground damage reaches it",
                dz.Health == 270 && dz.HelmetHealth == 100, $"hp={dz.Health} helmet={dz.HelmetHealth}");
            Check("r152 tunnel follow: same attached node after 40 ticks; center tracks (X+60,Y+100), delta equals actor delta",
                ReferenceEquals(dna?.DiggerTunnelParticleNode, tunnelNode) && tunnelNode is not null && tunnelState is not null &&
                GodotObject.IsInstanceValid(tunnelNode) && tunnelState.Name == "digger_tunnel" &&
                MathF.Abs(tunnelState.CenterX - (dz.X + 60f)) < 0.05f &&
                MathF.Abs(tunnelState.CenterY - (dz.Y + 100f)) < 0.05f &&
                MathF.Abs((tunnelState.CenterX - followStartCenter) - (dz.X - followStartX)) < 0.05f &&
                tunnelState.LiveParticlesInEmitter(0) + tunnelState.LiveParticlesInEmitter(1) > 0,
                tunnelState == null ? "no attached tunnel node" : $"center=({F(tunnelState.CenterX)},{F(tunnelState.CenterY)}) expect=({F(dz.X + 60f)},{F(dz.Y + 100f)}) dx={F(tunnelState.CenterX - followStartCenter)} actorDx={F(dz.X - followStartX)} live={tunnelState.LiveParticlesInEmitter(0)}+{tunnelState.LiveParticlesInEmitter(1)}");
            await Shot("digger_tunnel_attached_following");
            dz.X = 9.5f;
            rt.Step();
            await Frames(2);
            var clipAtRisingEntry = dzbody.ClipBottomLocal;
            Check("R3-V2 Digger RISING entry pc130 alt-120: ClipBottomLocal = 121-(-altitude)=1 (underground exit mask), not whole body",
                dz.State == DiggerComponent.StateRising && dz.StateTimer == 130 && MathF.Abs(dz.Altitude + 120f) < 0.01f &&
                clipAtRisingEntry is { } cbEntry && MathF.Abs(cbEntry - 1f) < 0.05f,
                $"clip={(clipAtRisingEntry.HasValue ? F(clipAtRisingEntry.Value) : "null")} expected=1 alt={F(dz.Altitude)} timer={dz.StateTimer}");
            Check("R3-V3 Digger RISING(33) full-body mirror: IsWalkingBackwards true, Sprite.Scale.X=-baseScale, origin shifted +90*baseScale",
                ZombieAttackRules.IsWalkingBackwards(dz) && dzsprite.Scale.X < 0f &&
                MathF.Abs(dzsprite.Scale.X + MathF.Abs(diggerBaseScaleX)) < 0.01f &&
                MathF.Abs(dzsprite.Position.X - (diggerBaseSpriteX + 90f * MathF.Abs(diggerBaseScaleX))) < 0.05f,
                $"backwards={ZombieAttackRules.IsWalkingBackwards(dz)} scale {F(diggerBaseScaleX)}->{F(dzsprite.Scale.X)} posX {F(diggerBaseSpriteX)}->{F(dzsprite.Position.X)} expected={F(diggerBaseSpriteX + 90f * MathF.Abs(diggerBaseScaleX))}");
            var tunnelAfterDetach = dna?.DiggerTunnelParticleNode;
            var tunnelVisibleAfter = scene!.FindChildren("ParticleEffect_digger_tunnel_*", "", true, false)
                .OfType<ParticleEffectNode>().Count(n => GodotObject.IsInstanceValid(n) && n.Visible);
            var riseNode = scene.FindChildren("ParticleEffect_digger_rise_*", "", true, false).OfType<ParticleEffectNode>()
                .FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.State?.Name == "digger_rise" &&
                                     MathF.Abs(n.State.CenterX - (dz.X + 60f)) < 0.5f);
            Check("r152 TUNNELING->RISING: attached digger_tunnel hidden/freed; one world digger_rise at (x+60,y+118), z=actor z+1",
                tunnelAfterDetach == null && tunnelVisibleAfter == 0 &&
                (tunnelNode == null || !GodotObject.IsInstanceValid(tunnelNode) || !tunnelNode.Visible) &&
                riseNode != null && riseNode.ZIndex == ActorRenderOrderRules.ZombieEffectZ(dz) &&
                riseNode.ZIndex == dn.ZIndex + 1 &&
                MathF.Abs(riseNode.State!.CenterX - (dz.X + 60f)) < 0.05f &&
                MathF.Abs(riseNode.State.CenterY - (dz.Y + 118f)) < 0.05f,
                $"after={tunnelAfterDetach?.Name ?? "null"} visibleTunnel={tunnelVisibleAfter} rise={(riseNode == null ? "none" : $"{F(riseNode.State!.CenterX)},{F(riseNode.State!.CenterY)} z={riseNode.ZIndex}")} expected=({F(dz.X + 60f)},{F(dz.Y + 118f)}) actorZ={dn.ZIndex}");
            Check("Digger x<10 -> RISING state33 timer130 alt-120; real cues dirt_rise+wakeup; body anim_drill 20fps; OffGroundOnly",
                dz.State == DiggerComponent.StateRising && dz.StateTimer == 130 && MathF.Abs(dz.Altitude + 120f) < 0.01f &&
                !dz.Underground && dz.OffGroundOnly && dzbody.CurrentAnimation?.Name == "anim_drill" &&
                Math.Abs(dzbody.Speed - 20f / 16f) < 0.03f && CueCount("dirt_rise") >= 1 && CueCount("wakeup") >= 1 &&
                rt.ActorEvents.Any(e => e.Kind == "OneShotReanim"),
                $"state={dz.State} timer={dz.StateTimer} alt={F(dz.Altitude)} anim={dzbody.CurrentAnimation?.Name} cues={CueCount("dirt_rise")}/{CueCount("wakeup")}");
            await Shot("digger_rising");
            for (var i = 0; i < 100; i++) rt.Step();
            await Frames(2);
            Check("r152 digger_rise stays the original world-position particle while Digger rises; no tunnel attachment recreated",
                riseNode != null && GodotObject.IsInstanceValid(riseNode) && riseNode.State is { } riseState &&
                riseState.Name == "digger_rise" && riseState.Updates > 0 &&
                MathF.Abs(riseState.CenterX - (dz.X + 60f)) < 0.05f &&
                MathF.Abs(riseState.CenterY - (dz.Y + 118f)) < 0.05f &&
                dna?.DiggerTunnelParticleNode == null,
                riseNode == null || riseNode.State == null ? "no rise node" : $"rise=({F(riseNode.State.CenterX)},{F(riseNode.State.CenterY)}) updates={riseNode.State.Updates} tunnel={(dna?.DiggerTunnelParticleNode == null ? "null" : "present")}");
            Check("Digger rising at pc30: altitude20, anim_landing 12fps (real drive curve boundary)",
                dz.State == DiggerComponent.StateRising && dz.StateTimer == 30 && Math.Abs(dz.Altitude - 20f) < 0.01f &&
                dzbody.CurrentAnimation?.Name == "anim_landing" && Math.Abs(dzbody.Speed - 12f / 16f) < 0.03f,
                $"timer={dz.StateTimer} alt={F(dz.Altitude)} anim={dzbody.CurrentAnimation?.Name}");
            Check("R3-V2 pc30 alt20: clip-bottom local = 121+alt = 141 while pc>20 (then cleared at pc20; underground clip only)",
                dzbody.ClipBottomLocal is { } cb30 && MathF.Abs(cb30 - 141f) < 0.1f,
                $"clip={(dzbody.ClipBottomLocal.HasValue ? F(dzbody.ClipBottomLocal.Value) : "null")} expected=141 alt={F(dz.Altitude)}");
            for (var i = 0; i < 10; i++) rt.Step();
            await Frames(2);
            Check("R3-V2 pc20: GetDrawPos CLIP_HEIGHT_OFF -> ClipBottomLocal null (clip removed before landing completes)",
                dz.State == DiggerComponent.StateRising && dz.StateTimer == 20 && dzbody.ClipBottomLocal == null,
                $"state={dz.State} timer={dz.StateTimer} clip={(dzbody.ClipBottomLocal.HasValue ? F(dzbody.ClipBottomLocal.Value) : "null")} alt={F(dz.Altitude)}");
            for (var i = 0; i < 20; i++) rt.Step();
            await Frames(2);
            Check("Digger STUNNED state36 timer350 alt0, anim_dizzy 12fps, shadow visible, Ground damage effective",
                dz.State == DiggerComponent.StateStunned && dz.StateTimer == 350 && MathF.Abs(dz.Altitude) < 0.01f &&
                !dz.Underground && !dz.OffGroundOnly && !dz.HideGroundShadow && dz.ShowsGroundShadow &&
                dzbody.CurrentAnimation?.Name == "anim_dizzy" && Math.Abs(dzbody.Speed - 12f / 16f) < 0.03f &&
                dzbody.ClipBottomLocal == null &&
                combat.SnapshotActors().First(s => s.Handle == dz.Handle).EffectedByDamage(DamageRangeFlags.Ground),
                $"state={dz.State} timer={dz.StateTimer} anim={dzbody.CurrentAnimation?.Name} shadow={dz.ShowsGroundShadow} clip={(dzbody.ClipBottomLocal.HasValue ? F(dzbody.ClipBottomLocal.Value) : "null")}");
            var stunnedShadowItems = (IReadOnlyList<GroundShadowItem>)typeof(ActorSceneBridge)
                .GetMethod("BuildGroundShadowItems", Flags)!.Invoke(rt.Bridge, null)!;
            var stunnedShadow = stunnedShadowItems.FirstOrDefault(item => item.Kind == GroundShadowKind.Zombie &&
                item.Row == dz.Row && MathF.Abs(item.X - (dz.X + 14f)) < 0.05f &&
                MathF.Abs(item.Y - (dz.Y + 97f)) < 0.05f);
            Check("R3-V1 real STUNNED(36) Digger ground shadow item = state.X+14, state.Y+97 (Digger backwards branch), not old +23/+92",
                stunnedShadow.Kind == GroundShadowKind.Zombie && stunnedShadow.Row == dz.Row && ZombieAttackRules.IsWalkingBackwards(dz),
                $"item=({F(stunnedShadow.X)},{F(stunnedShadow.Y)}) expected=({F(dz.X + 14f)},{F(dz.Y + 97f)}) kind={stunnedShadow.Kind} items={stunnedShadowItems.Count}");
            Check("R3-V3 STUNNED(36) full-body mirror remains: Scale.X negative, origin +90; Clip cleared",
                dzsprite.Scale.X < 0f && MathF.Abs(dzsprite.Scale.X + MathF.Abs(diggerBaseScaleX)) < 0.01f &&
                MathF.Abs(dzsprite.Position.X - (diggerBaseSpriteX + 90f * MathF.Abs(diggerBaseScaleX))) < 0.05f,
                $"scale={F(dzsprite.Scale.X)} posX={F(dzsprite.Position.X)} expectedPosX={F(diggerBaseSpriteX + 90f * MathF.Abs(diggerBaseScaleX))}");
            await Shot("digger_stunned");
            for (var i = 0; i < 350; i++) rt.Step();
            await Frames(2);
            var dxBefore = dz.X;
            for (var i = 0; i < 20; i++) rt.Step();
            Check("Digger after 2 dizzy loops (350) -> WALKING right at 0.12, anim_walk, real X increases",
                dz.State == DiggerComponent.StateWalking && dz.WalkReverse && MathF.Abs(dz.Speed - 0.12f) < 0.001f &&
                dz.X > dxBefore && dzbody.CurrentAnimation?.Name == "anim_walk",
                $"state={dz.State} speed={F(dz.Speed)} dx={F(dz.X - dxBefore)} anim={dzbody.CurrentAnimation?.Name}");
            var walkShadowItems = (IReadOnlyList<GroundShadowItem>)typeof(ActorSceneBridge)
                .GetMethod("BuildGroundShadowItems", Flags)!.Invoke(rt.Bridge, null)!;
            var walkShadow = walkShadowItems.FirstOrDefault(item => item.Kind == GroundShadowKind.Zombie &&
                item.Row == dz.Row && MathF.Abs(item.X - (dz.X + 14f)) < 0.05f &&
                MathF.Abs(item.Y - (dz.Y + 97f)) < 0.05f);
            Check("R3-V1 real WALKING(37) Digger ground shadow item = state.X+14, state.Y+97; and forward branch formula = X+17,Y+97",
                walkShadow.Kind == GroundShadowKind.Zombie && walkShadow.Row == dz.Row &&
                ZombieAttackRules.IsWalkingBackwards(dz) &&
                MathF.Abs(dz.Definition.GroundShadowWorldX(dz.X, false) - (dz.X + 17f)) < 0.01f &&
                MathF.Abs(dz.Definition.GroundShadowWorldY(dz.Y) - (dz.Y + 97f)) < 0.01f,
                $"item=({F(walkShadow.X)},{F(walkShadow.Y)}) expected=({F(dz.X + 14f)},{F(dz.Y + 97f)}) fwdX={F(dz.Definition.GroundShadowWorldX(dz.X, false))} expectFwd={F(dz.X + 17f)}");
            Check("R3-V3 WALKING(37) full-body mirror: Scale.X negative, origin +90 (screenshot digger_stunned/walking uses it)",
                dzsprite.Scale.X < 0f && MathF.Abs(dzsprite.Scale.X + MathF.Abs(diggerBaseScaleX)) < 0.01f &&
                MathF.Abs(dzsprite.Position.X - (diggerBaseSpriteX + 90f * MathF.Abs(diggerBaseScaleX))) < 0.05f,
                $"scale={F(dzsprite.Scale.X)} posX={F(dzsprite.Position.X)} expectedPosX={F(diggerBaseSpriteX + 90f * MathF.Abs(diggerBaseScaleX))}");

            // ---------------- F-02: mirrored Digger body flows into snapshot + real projectile hit ----------------
            var mirrorSnap = combat.SnapshotActors().First(s => s.Handle == dz.Handle);
            Check("F-02 real snapshot for WALKING Digger: BodyLeft 42 / BodyWidth 28 / right 70 = mWidth120-bodyLeft50-width28; shared span agrees",
                mirrorSnap.BodyLeft == 42f && mirrorSnap.BodyWidth == 28f &&
                MathF.Abs((mirrorSnap.BodyLeft + mirrorSnap.BodyWidth) - 70f) < 0.001f &&
                ZombieBodySpan.From(dz).Left == 42f && ZombieAttackRules.IsWalkingBackwards(dz),
                $"body={mirrorSnap.BodyLeft}/{mirrorSnap.BodyWidth} state={dz.State} span={ZombieBodySpan.From(dz)}");
            bridge.SetAiEnabled(dh, false); // freeze state 37; isolate the horizontal boundary
            dz.X = 100f;
            var pinnedSnap = combat.SnapshotActors().First(s => s.Handle == dz.Handle);
            // Y at the row anchor: mShadowY=rowY+67 => delta 67 < 90 so SuppressHitTest is false.
            var row4ShotY = (float)BoardGeometry.GridToPixelY(0, 4, terrain);
            // PEA at X=104.67 advances +3.33 to 108 on its first update: [X-15,X+40]=[93,148].
            // Mirrored body [142,170] -> overlap; old [150,178] right threshold 150 > 148 -> no hit.
            ((IActorHost)bridge).SpawnProjectileRequest(sp, catalog.GetProjectile("PEA"), 104.67f, row4ShotY, 4, 1, DamageRangeFlags.Ground);
            rt.Step();
            Check("F-02 real PEA at X=108 right edge 148 hits only the mirrored Digger body (left 142); helmet 100->80, body 270",
                pinnedSnap.BodyLeft == 42f && pinnedSnap.BodyWidth == 28f && dz.HelmetHealth == 80 && dz.Health == 270,
                $"body={pinnedSnap.BodyLeft}/{pinnedSnap.BodyWidth} helmet={dz.HelmetHealth} hp={dz.Health} proj={rt.Projectiles.Count}");

            // ---------------- BACK_PEA x TORCHWOOD: ConvertToFireball keeps MOTION_BACKWARDS ----------------
            sp.AiEnabled = false;
            st.AiEnabled = false;
            altStar.AiEnabled = false;
            Fld<List<BattleProjectile>>(rt, "_projectiles").Clear(); // isolate from earlier test volleys
            KillAllZombies(rt);
            rt.Step();
            var nth = bridge.Spawn(new ActorSpawnRequest("P_29", 360f, by, 1, true, false, string.Empty, Array.Empty<string>()));
            var ntn = NodeFor(rt, nth.Id);
            var nt = ntn?.State;
            var tw1h = bridge.Spawn(new ActorSpawnRequest("P_23", 280f, by, 1, true, false, string.Empty, Array.Empty<string>()));
            var tw2h = bridge.Spawn(new ActorSpawnRequest("P_23", 520f, by, 1, true, false, string.Empty, Array.Empty<string>()));
            var tfbh = bridge.Spawn(new ActorSpawnRequest("Z_01", 640f, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            var tbbh = bridge.Spawn(new ActorSpawnRequest("Z_01", 40f, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            var tFront = NodeFor(rt, tfbh.Id)?.State;
            var tBack = NodeFor(rt, tbbh.Id)?.State;
            if (nt is null || tFront is null || tBack is null) { Check("torchwood regression actors missing", false); return; }
            nt.AttackCooldown = 1;
            rt.Step();
            BackwardsFirePeaProjectile? backFire = null;
            FirePeaProjectile? frontFire = null;
            var backId = -1; var frontId = -1; var backConvertTick = -1; var frontConvertTick = -1; var backHpAtConvert = -1;
            for (var i = 0; i < 180; i++)
            {
                rt.Step();
                var b = rt.Projectiles.OfType<BackwardsFirePeaProjectile>().FirstOrDefault();
                if (b != null && backFire == null)
                {
                    backFire = b; backConvertTick = rt.BattleTick; backHpAtConvert = tBack.Health;
                }
                var f = rt.Projectiles.OfType<FirePeaProjectile>().FirstOrDefault(q => q is not BackwardsFirePeaProjectile);
                if (f != null && frontFire == null) { frontFire = f; frontConvertTick = rt.BattleTick; }
                if (backId < 0)
                {
                    var p = rt.Projectiles.OfType<BackwardsPeaProjectile>().FirstOrDefault()
                        ?? (BattleProjectile?)rt.Projectiles.OfType<BackwardsFirePeaProjectile>().FirstOrDefault();
                    if (p != null) backId = p.Id;
                }
                if (frontId < 0)
                {
                    var p = rt.Projectiles.OfType<PeaProjectile>().FirstOrDefault(q => q is not BackwardsPeaProjectile && q is not FirePeaProjectile);
                    if (p != null) frontId = p.Id;
                }
                if (backFire != null && frontFire != null) break;
            }
            var backCol = BoardGeometry.PixelToGridX(280);
            Check("BACK_PEA x Torchwood: live BACK_PEA converts to BackwardsFirePeaProjectile (FIRE_PEA dmg40, Motion Backwards, hit-col = Torchwood column, rate 50..80, no reconvert)",
                backFire != null && backFire.ProjectileId == "FIRE_PEA" && backFire.Definition.Id == "FIRE_PEA" &&
                backFire.Damage == 40 && backFire.Motion == ProjectileMotionKind.Backwards && backFire.VelocityX < 0f &&
                backFire.HitTorchwoodGridX == backCol && backFire.FireAnimRate >= 50f && backFire.FireAnimRate <= 80f &&
                !backFire.CanConvertAtTorchwood && backFire.IsFireball && backHpAtConvert == 270,
                backFire == null ? "not converted" : $"id={backFire.ProjectileId} motion={backFire.Motion} dmg={backFire.Damage} tick={backConvertTick} hpAtConvert={backHpAtConvert} vx={F(backFire.VelocityX)} col={backFire.HitTorchwoodGridX}");
            Check("Torchwood control: straight PEA still converts to normal FirePeaProjectile (offset -25, no mirror); back->normal conversions are distinct",
                frontFire != null && frontFire.Motion == ProjectileMotionKind.Straight && frontFire.ProjectileId == "FIRE_PEA" &&
                frontFire.Damage == 40 && MathF.Abs(frontFire.ReanimOffsetX + 25f) < 0.01f && !frontFire.ReanimMirroredX &&
                frontFire.FireAnimRate >= 50f && frontFire.FireAnimRate <= 80f && backFire != null &&
                frontFire.Id != backFire.Id && backConvertTick < frontConvertTick,
                frontFire == null ? "front not converted" : $"frontId={frontFire.Id} tick={frontConvertTick} backTick={backConvertTick} offset={F(frontFire.ReanimOffsetX)}");
            await Frames(3);
            ReanimPlayer? backFireVisual = null;
            if (backFire != null)
                backFireVisual = scene!.FindChildren($"FirePeaProjectile_{backFire.Id}", "", true, false).OfType<ReanimPlayer>().FirstOrDefault();
            Check("Backwards fireball live visual: FirePea reanim player at X+55 (ConvertToFireball -25+80), Y-25, Scale(-1,1), real parts drawn",
                backFire != null && backFireVisual != null && backFireVisual.Definition?.Name == "FirePea" &&
                backFireVisual.LastDrawnPartCount > 0 && backFireVisual.Visible &&
                MathF.Abs(backFireVisual.Position.X - (backFire.X + 55f)) < 0.05f &&
                MathF.Abs(backFireVisual.Position.Y - (backFire.Y - 25f)) < 0.05f &&
                backFireVisual.Scale.X < -0.99f && MathF.Abs(backFireVisual.Scale.Y - 1f) < 0.01f &&
                backFire.ReanimOffsetX == 55f && backFire.ReanimMirroredX,
                backFireVisual == null || backFire == null ? "no visual" :
                    $"def={backFireVisual.Definition?.Name} pos={backFireVisual.Position} expect=({F(backFire.X + 55f)},{F(backFire.Y - 25f)}) scale={backFireVisual.Scale} parts={backFireVisual.LastDrawnPartCount}");
            await Shot("splitpea_backwards_fireball");

            // ---------------- r152: DiggerLoseAxe detach + RISE_WITHOUT_AXE digger_rise; death detach ----------------
            var dh2 = bridge.Spawn(new ActorSpawnRequest("Z_18", 500f, 0f, 4, true, false, string.Empty, Array.Empty<string>()));
            var dn2 = NodeFor(rt, dh2.Id) as ZombieActor;
            var dz2 = dn2?.State;
            if (dn2 is null || dz2 is null) { Check("second digger missing", false); return; }
            rt.Step();
            await Frames(2);
            var tunnel2 = dn2.DiggerTunnelParticleNode;
            var tunnel2State = tunnel2?.State;
            Check("r152 second Digger spawn: attached digger_tunnel created at (X+60,Y+100), z = actor z",
                tunnel2 != null && tunnel2State != null && tunnel2State.Name == "digger_tunnel" && tunnel2.Visible &&
                tunnel2.ZIndex == dn2.ZIndex && MathF.Abs(tunnel2State.CenterX - (dz2.X + 60f)) < 0.05f &&
                MathF.Abs(tunnel2State.CenterY - (dz2.Y + 100f)) < 0.05f,
                tunnel2State == null ? "no attached tunnel node" : $"state={tunnel2State.Name} center=({F(tunnel2State.CenterX)},{F(tunnel2State.CenterY)}) expect=({F(dz2.X + 60f)},{F(dz2.Y + 100f)}) updates={tunnel2State.Updates}");
            var x2Before = dz2.X;
            var c2Before = tunnel2State?.CenterX ?? 0f;
            rt.Step();
            Check("r152 second Digger follow: same tunnel node tracks actor movement (delta centre = delta X+60/Y+100)",
                ReferenceEquals(dn2.DiggerTunnelParticleNode, tunnel2) && tunnel2State is not null &&
                MathF.Abs(tunnel2State.CenterX - (dz2.X + 60f)) < 0.05f &&
                MathF.Abs(tunnel2State.CenterY - (dz2.Y + 100f)) < 0.05f &&
                MathF.Abs((tunnel2State.CenterX - c2Before) - (dz2.X - x2Before)) < 0.05f,
                tunnel2State == null ? "no attached tunnel node" : $"center=({F(tunnel2State.CenterX)},{F(tunnel2State.CenterY)}) expect=({F(dz2.X + 60f)},{F(dz2.Y + 100f)}) dx={F(tunnel2State.CenterX - c2Before)} actorDx={F(dz2.X - x2Before)}");
            var lost2 = dz2.GetComponent<DiggerComponent>()!.TryLoseAxeForMagnet(dz2, bridge);
            rt.Step();
            await Frames(2);
            var tunnel2After = dn2.DiggerTunnelParticleNode;
            var visibleTunnel2 = scene!.FindChildren("ParticleEffect_digger_tunnel_*", "", true, false)
                .OfType<ParticleEffectNode>().Count(n => GodotObject.IsInstanceValid(n) && n.Visible);
            Check("r152 DiggerLoseAxe: 32->PAUSE_WITHOUT_AXE(34), attached digger_tunnel hidden/freed; paused Digger has no tunnel particle",
                lost2 && dz2.State == DiggerComponent.StatePauseWithoutAxe && tunnel2After == null && visibleTunnel2 == 0 &&
                (tunnel2 == null || !GodotObject.IsInstanceValid(tunnel2) || !tunnel2.Visible),
                $"lost={lost2} state={dz2.State} attachedAfter={tunnel2After?.Name ?? "null"} visibleTunnel={visibleTunnel2}");
            var pauseX2 = dz2.X;
            var pauseY2 = dz2.Y;
            var guard2 = 0;
            while (dz2.State == DiggerComponent.StatePauseWithoutAxe && guard2++ < 220) rt.Step();
            await Frames(2);
            var rise2 = scene!.FindChildren("ParticleEffect_digger_rise_*", "", true, false).OfType<ParticleEffectNode>()
                .FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.State?.Name == "digger_rise" &&
                                     MathF.Abs(n.State.CenterX - (pauseX2 + 60f)) < 0.5f);
            Check("r152 PAUSE reaches 0 -> RISE_WITHOUT_AXE(35) emits one world digger_rise at (pauseX+60,Y+118); no tunnel attach",
                dz2.State == DiggerComponent.StateRiseWithoutAxe && dz2.StateTimer == 130 && guard2 >= 190 && guard2 <= 210 &&
                rise2 != null && MathF.Abs(rise2.State!.CenterX - (pauseX2 + 60f)) < 0.05f &&
                MathF.Abs(rise2.State.CenterY - (pauseY2 + 118f)) < 0.05f &&
                dn2.DiggerTunnelParticleNode == null && !DiggerComponent.HasAttachedTunnelParticle(dz2),
                $"state={dz2.State} timer={dz2.StateTimer} guard={guard2} rise={(rise2 == null ? "none" : $"{F(rise2.State!.CenterX)},{F(rise2.State!.CenterY)}")} expect=({F(pauseX2 + 60f)},{F(pauseY2 + 118f)})");
            var dh3 = bridge.Spawn(new ActorSpawnRequest("Z_18", 450f, 0f, 4, true, false, string.Empty, Array.Empty<string>()));
            var dn3 = NodeFor(rt, dh3.Id) as ZombieActor;
            var dz3 = dn3?.State;
            if (dn3 is null || dz3 is null) { Check("third digger missing", false); return; }
            rt.Step();
            await Frames(2);
            var tunnel3 = dn3.DiggerTunnelParticleNode;
            var died3 = ActorSimulation.DieWithLoot(dz3, bridge);
            rt.Step();
            await Frames(2);
            var dn3Alive = GodotObject.IsInstanceValid(dn3);
            var tunnel3After = dn3Alive ? dn3.DiggerTunnelParticleNode : null;
            var visibleTunnel3 = scene!.FindChildren("ParticleEffect_digger_tunnel_*", "", true, false)
                .OfType<ParticleEffectNode>().Count(n => GodotObject.IsInstanceValid(n) && n.Visible);
            Check("r152 death/removal while TUNNELING: attached digger_tunnel hidden/freed by PrepareForRemoval; no visible tunnel particles remain",
                died3 && tunnel3 != null && tunnel3After == null && visibleTunnel3 == 0 &&
                (tunnel3 == null || !GodotObject.IsInstanceValid(tunnel3) || !tunnel3.Visible) && !GodotObject.IsInstanceValid(dn3),
                $"died={died3} actorAlive={dn3Alive} attachedAfter={tunnel3After?.Name ?? "null"} visibleTunnel={visibleTunnel3}");

            // ---------------- R3-03: normal death keeps tunnel attachment until death timeline ends ----------------
            var dh4 = bridge.Spawn(new ActorSpawnRequest("Z_18", 470f, 0f, 4, true, false, string.Empty, Array.Empty<string>()));
            var dn4 = NodeFor(rt, dh4.Id) as ZombieActor;
            var dz4 = dn4?.State;
            if (dn4 is null || dz4 is null) { Check("fourth digger missing", false); return; }
            rt.Step();
            await Frames(2);
            var tunnel4 = dn4.DiggerTunnelParticleNode;
            var lethal4 = ActorSimulation.ApplyDamage(dz4, 100000, DamageKind.Normal, bridge);
            rt.Step();
            await Frames(2);
            var dn4Valid = GodotObject.IsInstanceValid(dn4);
            Check("R3-03 TUNNELING lethal hit: Phase Dying/!IsAlive; attached digger_tunnel stays same visible node and follows anchor; dying mHasObject IsWalkingBackwards true",
                lethal4 && dz4.State == DiggerComponent.StateTunneling && dz4.Phase == ActorPhase.Dying && !dz4.IsAlive && !dz4.RemoveRequested &&
                tunnel4 != null && dn4Valid && GodotObject.IsInstanceValid(tunnel4) && tunnel4.Visible &&
                ReferenceEquals(dn4.DiggerTunnelParticleNode, tunnel4) && tunnel4.State is { } ts4 &&
                MathF.Abs(ts4.CenterX - (dz4.X + 60f)) < 0.05f && MathF.Abs(ts4.CenterY - (dz4.Y + 100f)) < 0.05f &&
                ZombieAttackRules.IsWalkingBackwards(dz4) && DiggerComponent.HasAttachedTunnelParticle(dz4),
                $"lethal={lethal4} state={dz4.State} phase={dz4.Phase} alive={dz4.IsAlive} removed={dz4.RemoveRequested} node={(tunnel4 != null && GodotObject.IsInstanceValid(tunnel4) ? (tunnel4.Visible ? "visible" : "hidden") : "freed")} center={(tunnel4?.State == null ? "null" : $"{F(tunnel4.State.CenterX)},{F(tunnel4.State.CenterY)}")} expected=({F(dz4.X + 60f)},{F(dz4.Y + 100f)})");
            var deathGuard4 = 0;
            while (!dz4.RemoveRequested && deathGuard4++ < 500) rt.Step();
            await Frames(2);
            var dn4AfterAlive = GodotObject.IsInstanceValid(dn4);
            var tunnel4After = dn4AfterAlive ? dn4.DiggerTunnelParticleNode : null;
            var visibleTunnel4 = scene!.FindChildren("ParticleEffect_digger_tunnel_*", "", true, false)
                .OfType<ParticleEffectNode>().Count(n => GodotObject.IsInstanceValid(n) && n.Visible);
            Check("R3-03 after Dying timeline finishes (RemoveRequested): attached digger_tunnel hidden/freed; no visible tunnel particles remain",
                dz4.RemoveRequested && deathGuard4 < 500 && tunnel4After == null && visibleTunnel4 == 0 &&
                (tunnel4 == null || !GodotObject.IsInstanceValid(tunnel4) || !tunnel4.Visible),
                $"removed={dz4.RemoveRequested} guard={deathGuard4} actorAlive={dn4AfterAlive} attachedAfter={tunnel4After?.Name ?? "null"} visibleTunnel={visibleTunnel4}");

            GD.Print($"R151 DIGEST tag={_tag} wide={_wide} tick={rt.BattleTick} spX={F(sp.X)} spMuzzle={F(sp.MuzzleLocalX)} " +
                $"frontHealth={fz.Health} backHealth={bz.Health} starX={(st is null ? 0 : F(st.X))} diggerX={F(dz.X)} diggerState={dz.State}");
            GD.Print($"R151 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
        }
        catch (Exception exception)
        {
            Check("probe exception", false, exception.ToString());
            GD.PrintErr(exception.ToString());
        }
        finally
        {
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
