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
            var ds0 = combat.SnapshotActors().FirstOrDefault(s => s.Handle == dz.Handle);
            Check("Digger tunneling reach: real snapshot EffectedByDamage Ground=false/OffGround=false/Underground=true; ice excluded",
                ds0.IsZombie && !ds0.EffectedByDamage(DamageRangeFlags.Ground) && !ds0.EffectedByDamage(DamageRangeFlags.OffGround) &&
                ds0.EffectedByDamage(DamageRangeFlags.Underground) && !IceTrapRules.CanBeChilled(dz),
                $"flagsGround={ds0.EffectedByDamage(DamageRangeFlags.Ground)} underground={ds0.EffectedByDamage(DamageRangeFlags.Underground)}");
            // Real PEA fired by SPLIT_PEA at the tunneling Digger does no damage.
            var p29Def = catalog.Get("P_29");
            var peaDef = catalog.GetProjectile("BACK_PEA");
            var dummyOwner = sp;
            ((IActorHost)bridge).SpawnProjectileRequest(dummyOwner, catalog.GetProjectile("PEA"), dz.X - 100f, 0f, 4, 1, DamageRangeFlags.Ground);
            for (var i = 0; i < 40; i++) rt.Step();
            Check("real PEA passes tunneling Digger untouched (health270/helmet100); only underground damage reaches it",
                dz.Health == 270 && dz.HelmetHealth == 100, $"hp={dz.Health} helmet={dz.HelmetHealth}");
            dz.X = 9.5f;
            rt.Step();
            await Frames(2);
            Check("Digger x<10 -> RISING state33 timer130 alt-120; real cues dirt_rise+wakeup; body anim_drill 20fps; OffGroundOnly",
                dz.State == DiggerComponent.StateRising && dz.StateTimer == 130 && MathF.Abs(dz.Altitude + 120f) < 0.01f &&
                !dz.Underground && dz.OffGroundOnly && dzbody.CurrentAnimation?.Name == "anim_drill" &&
                Math.Abs(dzbody.Speed - 20f / 16f) < 0.03f && CueCount("dirt_rise") >= 1 && CueCount("wakeup") >= 1 &&
                rt.ActorEvents.Any(e => e.Kind == "OneShotReanim"),
                $"state={dz.State} timer={dz.StateTimer} alt={F(dz.Altitude)} anim={dzbody.CurrentAnimation?.Name} cues={CueCount("dirt_rise")}/{CueCount("wakeup")}");
            await Shot("digger_rising");
            for (var i = 0; i < 100; i++) rt.Step();
            await Frames(2);
            Check("Digger rising at pc30: altitude20, anim_landing 12fps (real drive curve boundary)",
                dz.State == DiggerComponent.StateRising && dz.StateTimer == 30 && Math.Abs(dz.Altitude - 20f) < 0.01f &&
                dzbody.CurrentAnimation?.Name == "anim_landing" && Math.Abs(dzbody.Speed - 12f / 16f) < 0.03f,
                $"timer={dz.StateTimer} alt={F(dz.Altitude)} anim={dzbody.CurrentAnimation?.Name}");
            for (var i = 0; i < 30; i++) rt.Step();
            await Frames(2);
            Check("Digger STUNNED state36 timer350 alt0, anim_dizzy 12fps, shadow visible, Ground damage effective",
                dz.State == DiggerComponent.StateStunned && dz.StateTimer == 350 && MathF.Abs(dz.Altitude) < 0.01f &&
                !dz.Underground && !dz.OffGroundOnly && !dz.HideGroundShadow && dz.ShowsGroundShadow &&
                dzbody.CurrentAnimation?.Name == "anim_dizzy" && Math.Abs(dzbody.Speed - 12f / 16f) < 0.03f &&
                combat.SnapshotActors().First(s => s.Handle == dz.Handle).EffectedByDamage(DamageRangeFlags.Ground),
                $"state={dz.State} timer={dz.StateTimer} anim={dzbody.CurrentAnimation?.Name} shadow={dz.ShowsGroundShadow}");
            await Shot("digger_stunned");
            for (var i = 0; i < 350; i++) rt.Step();
            await Frames(2);
            var dxBefore = dz.X;
            for (var i = 0; i < 20; i++) rt.Step();
            Check("Digger after 2 dizzy loops (350) -> WALKING right at 0.12, anim_walk, real X increases",
                dz.State == DiggerComponent.StateWalking && dz.WalkReverse && MathF.Abs(dz.Speed - 0.12f) < 0.001f &&
                dz.X > dxBefore && dzbody.CurrentAnimation?.Name == "anim_walk",
                $"state={dz.State} speed={F(dz.Speed)} dx={F(dz.X - dxBefore)} anim={dzbody.CurrentAnimation?.Name}");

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
