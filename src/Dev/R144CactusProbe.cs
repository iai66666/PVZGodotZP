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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r144 real-window acceptance probe for W4 P_27 CACTUS. Boots real routed 1-1 (LevelScene /
/// LevelRuntime / ActorSceneBridge / PlantActor / AudioDirector), then drives the two-posture
/// plant through a real ground Z_01 and a generic Flying target (Z_01.State.Flying=true: the
/// Balloon actor is not implemented yet; no actor-name check exists in production code).
/// Usage: godot --path . --scene=res://src/Dev/R144CactusProbe.tscn -- --out=DIR --tag=name --wide=0
/// </summary>
public partial class R144CactusProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r144-cactus-probe";
    private string _tag = "r144";
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R144 PASS " : "R144 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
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
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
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
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private static bool HasShadow(Actor actor) =>
        typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(actor.Sprite!) is ActorShadow;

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
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, "r144_" + _tag + "_" + levelId.Replace('-', '_')));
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
            MenuSettings.EnsureLoaded();
            MenuSettings.Widescreen16x9 = _wide;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            var display = DisplayServer.GetName();
            GD.Print($"R144 META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} out={_outDir}");
            Check("real window (not headless)", display != "headless", "display=" + display);
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y}");

            // ---- static data / almanac / card identity (dataOnly -> Implemented did not break display data) ----
            var catalog = ActorCatalog.LoadEmbedded();
            var cactusDef = catalog.Get("P_27");
            var spikeDef = catalog.GetProjectile("SPIKE");
            var almanac = AlmanacCatalog.LoadEmbedded().Plants.Single(p => p.Id == "CACTUS");
            Check("P_27 implemented: health300/damage20/interval150/cost125/recharge750/SPIKE",
                cactusDef.Status == ActorImplementationStatus.Implemented && cactusDef.Health == 300 && cactusDef.Damage == 20 &&
                cactusDef.AttackInterval == 150 && cactusDef.LegacyIndex == 26 && cactusDef.Projectile == "SPIKE" &&
                GameDataLoader.LoadEmbedded().GetPlant("CACTUS").Cost == 125 && GameDataLoader.LoadEmbedded().GetPlant("CACTUS").RechargeTicks == 750 &&
                spikeDef.Damage == 20 && spikeDef.Family == ProjectileFamily.Spike,
                $"status={cactusDef.Status} hp={cactusDef.Health} dmg={cactusDef.Damage} spikeDmg={spikeDef.Damage}");
            Check("Cactus almanac & seed card data intact (reanim Cactus / anim_idle / cache hidden anim_waterline / shadow -8,50)",
                almanac.Reanim == "Cactus" && almanac.CacheAnim == "anim_idle" && almanac.CacheHiddenTracks.Contains("anim_waterline") &&
                almanac.LiveShadowGeometry is { OffsetX: -8f, OffsetY: 50f } && CardCatalog.LoadEmbedded().Contains("CACTUS"),
                $"reanim={almanac.Reanim} card={CardCatalog.LoadEmbedded().Contains("CACTUS")}");
            Check("Cactus source definition: high anim_shootinghigh 14f@35 counter23 origin+93,-50; low anim_shooting 18f@35 counter35 origin+70,+23; flags 1/2; 125/109 ticks",
                cactusDef.Shoot is { Animation: "anim_shooting", FrameCount: 18, Counter: 35, OriginX: 70f, OriginY: 23f } &&
                cactusDef.Cactus is { RiseTicks: 125, LowerTicks: 109, LowDamageRangeFlags: 1, HighDamageRangeFlags: 2, BlendTicks: 20 } &&
                cactusDef.Cactus.HighShoot is { Animation: "anim_shootinghigh", FrameCount: 14, Counter: 23, OriginX: 93f, OriginY: -50f },
                "low=" + cactusDef.Shoot?.Animation + " high=" + cactusDef.Cactus?.HighShoot.Animation);

            var data = GameDataLoader.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "3-1") ?? throw new Exception("3-1 missing");
            (scene, var rt) = await OpenBattle(level, "3-1");
            if (rt is null) { Check("LevelScene battle opened 1-1", false, "runtime null"); return; }
            Check("battle reached 3-1 pool", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Pool, $"phase={rt.Phase} terrain={rt.Plan.Terrain} tick={rt.BattleTick}");
            KillAllZombies(rt);
            rt.Step();
            var bridge = Bridge(rt);
            var terrain = rt.Plan.Terrain;

            // ---- spawn P_27 through the real routed bridge on 3-1 land row 1 ----
            var cx = (float)BoardGeometry.GridToPixelX(3);
            var cy = (float)BoardGeometry.GridToPixelY(3, 1, terrain);
            var ch = bridge.Spawn(new ActorSpawnRequest("P_27", cx, cy, 1, true, false, string.Empty, Array.Empty<string>()));
            var cnode = NodeFor(rt, ch.Id);
            var c = cnode?.State;
            Check("P_27 spawned through real ActorSceneBridge as PlantActor", cnode is PlantActor && c is not null && c.IsAlive && c.Definition.LegacyId == "CACTUS", $"handle={ch.Id} node={cnode?.GetType().Name}");
            if (c is null || cnode is null || cnode.Sprite is not { } sprite || sprite.Body is not { } body)
            { Check("cactus visual bound", false, "missing body"); return; }

            Check("on-spawn initial state is STATE_CACTUS_LOW(30), anim_idle, source body rate roll 10..15",
                c.State == 30 && c.StateTimer == 0 && !c.ShotActive && body.CurrentAnimation?.Name == "anim_idle" &&
                c.BodyAnimationRateFps >= 10f && c.BodyAnimationRateFps <= 15f &&
                Math.Abs(body.Speed - c.BodyAnimationRateFps / 12f) < 0.02f,
                $"state={c.State} anim={body.CurrentAnimation?.Name} rate={F(c.BodyAnimationRateFps)} speed={F(body.Speed)} blend={body.MaxBlendCounter}");
            Check("Cactus shadow present and source (-8,50) scale1, body height offset 0",
                HasShadow(cnode) && c.Definition.Shadow is { OffsetX: -8f, OffsetY: 50f, ScaleX: 1f, ScaleY: 1f } &&
                c.Definition.PlantDrawHeightOffset == 0f &&
                ((ActorShadow)typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(sprite)!).Visible,
                "shadow=" + HasShadow(cnode));
            Check("Cactus blink block: 5-frame anim_blink attached to anim_face data, no initial blink active",
                c.Definition.Blink is { Clips.Count: 1, AttachTrack: "anim_face", InitialDelayMinTicks: 400 } &&
                c.Definition.Blink.Clips[0] is { Animation: "anim_blink", Frames: 5 } && c.PlantBlink is { Active: false, Countdown: >= 400 and <= 799 },
                $"countdown={c.PlantBlink?.Countdown} active={c.PlantBlink?.Active}");
            await Shot("cactus_idle_low");

            // ---- LOW posture: ground target only; real projectile flags=1, real damage 20 ----
            var gx = c.X + 130f;
            var gh = bridge.Spawn(new ActorSpawnRequest("Z_01", gx, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            bridge.SetAiEnabled(gh, false);
            var gnode = NodeFor(rt, gh.Id);
            var g = gnode?.State;
            Check("ground Z_01 target spawned (AI off) at x=cactus+130 row1; start HP 270", g is not null && g.IsAlive && Math.Abs(g.Health - 270) < 1 && !g.Flying,
                $"target={gh.Id} hp={g?.Health} x={F(g?.X ?? 0)}");
            if (g is null || gnode is null) { Check("ground target missing", false); return; }
            var shootBefore = rt.Audio.CueLog.Count(x => x == "shoot");
            var growBefore = rt.Audio.CueLog.Count(x => x == "plantgrow");
            c.AttackCooldown = 1;
            rt.Step();
            Check("LOW: cooldown expiry starts real body anim_shooting at 35fps counter35 (ShotTick0, ShotActive, blend20 start)",
                c.State == 30 && c.ShotActive && c.ShotTick == 0 && c.ShotsFired == 0 && c.ActiveShoot is { Animation: "anim_shooting", Counter: 35 } &&
                body.CurrentAnimation?.Name == "anim_shooting" && body.MaxBlendCounter > 0 && Math.Abs(body.Speed - 35f / 12f) < 0.02f &&
                rt.Projectiles.Count == 0,
                $"state={c.State} active={c.ShotActive} tick={c.ShotTick} anim={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} speed={F(body.Speed)}");
            await Shot("cactus_low_shooting_start");
            for (var i = 1; i <= 5; i++) rt.Step();
            Check("LOW shot cursor follows 100Hz ShotTick: ShotTick5, body.Cursor≈1.75 (5*0.35, anim_shooting 18f@35fps), still no release",
                c.ShotTick == 5 && c.ShotActive && Math.Abs(body.Cursor - 1.75f) < 0.06f && c.ShotsFired == 0 &&
                rt.Audio.CueLog.Count(x => x == "shoot") == shootBefore,
                $"tick={c.ShotTick} cursor={F(body.Cursor)} shots={c.ShotsFired} shootCues={rt.Audio.CueLog.Count(x => x == "shoot") - shootBefore}");
            await Shot("cactus_low_shooting_mid");
            var lowReleaseTick = -1;
            for (var i = 6; i <= 60 && lowReleaseTick < 0; i++)
            {
                rt.Step();
                if (c.ShotsFired == 1) lowReleaseTick = i;
            }
            Check("LOW: sprite/fire release at ShotTick34 (counter35 reaches 1), ShotsFired1, real SPIKE spawned with Ground flags=1",
                lowReleaseTick == 34 && c.ShotTick == 34 && c.ShotActive,
                $"releaseTick={lowReleaseTick} tick={c.ShotTick} shots={c.ShotsFired} active={c.ShotActive}");
            var lowProj = rt.Projectiles.FirstOrDefault(p => p is SpikeProjectile);
            Check("LOW SPIKE: SpikeProjectile at origin mX+70,mY+23 (within 2 ticks of travel), damage20, RangeFlags Ground(1), shoot cue +1",
                lowProj is SpikeProjectile && lowProj.Damage == 20 && lowProj.Row == 1 &&
                lowProj.RangeFlags == DamageRangeFlags.Ground &&
                lowProj.X >= c.X + 70f - 0.01f && lowProj.X <= c.X + 70f + 6.7f &&
                Math.Abs(lowProj.Y - (c.Y + 23f)) < 0.01f &&
                rt.Audio.CueLog.Count(x => x == "shoot") == shootBefore + 1 &&
                rt.Audio.CueLog.Count(x => x == "plantgrow") == growBefore,
                $"type={lowProj?.GetType().Name} flags={lowProj?.RangeFlags} x={F(lowProj?.X ?? 0)} y={F(lowProj?.Y ?? 0)} cues={rt.Audio.CueLog.Count(x => x == "shoot") - shootBefore}");
            var hitGuard = 0;
            while (g.Health == 270 && hitGuard++ < 100) rt.Step();
            Check("LOW SPIKE hits real ground Z_01 for 20 (270->250), no extra hit from same spike, still low (no flying target)",
                g.Health == 250 && c.State == 30 && c.ShotsFired == 1,
                $"hp={g.Health} state={c.State} ticksToHit={hitGuard} shots={c.ShotsFired}");
            // Wait for the rest of the 18-frame shot clip: source holds mShootingCounter until loop end (tick52).
            var clipGuard = 0;
            while (c.ShotActive && clipGuard++ < 100) rt.Step();
            Check("LOW shot clip ends at total ShotTick52 (18f@35fps): shot inactive, anim_idle restored, body rate fixed to 12 (PlayIdleAnim def FPS) with blend",
                !c.ShotActive && c.ShotsFired == 1 && c.State == 30 && body.CurrentAnimation?.Name == "anim_idle" &&
                Math.Abs(c.BodyAnimationRateFps - 12f) < 0.001f && Math.Abs(body.Speed - 1f) < 0.02f && body.MaxBlendCounter > 0,
                $"active={c.ShotActive} tick={c.ShotTick} anim={body.CurrentAnimation?.Name} rate={F(c.BodyAnimationRateFps)} speed={F(body.Speed)} blend={body.MaxBlendCounter} wait={clipGuard}");
            await Shot("cactus_low_idle_after_shot");

            // ---- generic FLYING target (future Balloon flag): LOW rises; HIGH fires flying-only flags=2 ----
            var fx = c.X + 140f;
            var fh = bridge.Spawn(new ActorSpawnRequest("Z_01", fx, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            bridge.SetAiEnabled(fh, false);
            var fnode = NodeFor(rt, fh.Id);
            var f = fnode?.State;
            if (f is null) { Check("flying target missing", false); return; }
            f.Flying = true; // generic IsFlying input; production Cactus never reads any actor name/type for this
            await Frames(1);
            Check("generic Flying=true makes the real bridge snapshot selectable only by FLYING flags (not by actor name)",
                CombatEligibility.EffectedByDamage(f, DamageRangeFlags.Flying) && !CombatEligibility.EffectedByDamage(f, DamageRangeFlags.Ground),
                $"source={f.ActorId.Value} flying={f.Flying} flyingHit={CombatEligibility.EffectedByDamage(f, DamageRangeFlags.Flying)} groundHit={CombatEligibility.EffectedByDamage(f, DamageRangeFlags.Ground)}");
            rt.Step();
            Check("LOW seeing FLYING target starts RISING (state31, timer125) with anim_rise blend20, FOLEY_PLANTGROW cue once, no low shot",
                c.State == 31 && c.StateTimer == 125 && !c.ShotActive && c.ShotsFired == 1 &&
                rt.Audio.CueLog.Count(x => x == "plantgrow") == growBefore + 1 &&
                body.CurrentAnimation?.Name == "anim_rise" && body.MaxBlendCounter > 0 && body.MaxBlendCounter <= 20 &&
                Math.Abs(body.Cursor) < 0.05f,
                $"state={c.State} timer={c.StateTimer} active={c.ShotActive} anim={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} cursor={F(body.Cursor)} grow={rt.Audio.CueLog.Count(x => x == "plantgrow") - growBefore}");
            await Shot("cactus_rising_start");
            var riseCursor0 = body.Cursor;
            var riseBlend0 = body.MaxBlendCounter;
            await Frames(1); rt.Step();
            Check("RISING advances exactly one 100Hz reanim tick: 12fps -> cursor +0.12, blend counter -1, timer124, no shot",
                c.State == 31 && c.StateTimer == 124 && Math.Abs((body.Cursor - riseCursor0) - 0.12f) < 0.02f && body.MaxBlendCounter == riseBlend0 - 1 &&
                !c.ShotActive && body.CurrentAnimation?.Name == "anim_rise",
                $"timer={c.StateTimer} cursor={F(riseCursor0)}->{F(body.Cursor)} blend={riseBlend0}->{body.MaxBlendCounter}");
            await Shot("cactus_rising_mid");
            var riseSteps = 0;
            while (c.State == 31 && riseSteps++ < 200) rt.Step();
            Check("RISING completes exactly 125 ticks after entry: state HIGH(32), same-tick first HIGH shot active (anchor counter 23, tick0)",
                c.State == 32 && riseSteps == 124 && c.StateTimer == 0 && c.ShotActive && c.ShotTick == 0 && c.ShotsFired == 1 &&
                c.ActiveShoot is { Animation: "anim_shootinghigh", Counter: 23 } &&
                body.CurrentAnimation?.Name == "anim_shootinghigh" && Math.Abs(body.Cursor) < 0.05f &&
                body.MaxBlendCounter > 0 && Math.Abs(body.Speed - 35f / 12f) < 0.02f,
                $"state={c.State} riseStepsAfterStart={riseSteps} timer={c.StateTimer} active={c.ShotActive} tick={c.ShotTick} anim={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} speed={F(body.Speed)}");
            await Shot("cactus_high_shooting_start");
            var highRelease = -1;
            var groundHpBeforeHigh = g.Health;
            for (var i = 1; i <= 21; i++)
            {
                rt.Step();
                if (i == 21) { Check("HIGH shot still not released at ShotTick21 (counter23 fires at 22): cursor=7.35, no new projectile", c.ShotTick == 21 && c.ShotActive && c.ShotsFired == 1 && Math.Abs(body.Cursor - 7.35f) < 0.08f, $"tick={c.ShotTick} cursor={F(body.Cursor)} shots={c.ShotsFired}"); await Shot("cactus_high_shooting_mid"); }
            }
            rt.Step();
            if (c.ShotsFired == 2) highRelease = 22;
            Check("HIGH fires SPIKE at ShotTick22 (counter23 reaches 1); real projectile RangeFlags Flying(2) at origin mX+93,mY-50; shoot cue +1",
                highRelease == 22 && c.ShotTick == 22 && c.ShotActive && c.ShotsFired == 2 &&
                rt.Audio.CueLog.Count(x => x == "shoot") == shootBefore + 2,
                $"release={highRelease} tick={c.ShotTick} shots={c.ShotsFired} cues={rt.Audio.CueLog.Count(x => x == "shoot") - shootBefore}");
            var highProj = rt.Projectiles.LastOrDefault(p => p is SpikeProjectile);
            Check("HIGH SPIKE is the real SpikeProjectile: damage20 flags2, origin near mX+93,mY-50, never Torchwood-convertible / no splat",
                highProj is SpikeProjectile && highProj.Damage == 20 && highProj.Row == 1 && highProj.RangeFlags == DamageRangeFlags.Flying &&
                highProj.X >= c.X + 93f - 0.01f && highProj.X <= c.X + 93f + 6.7f && Math.Abs(highProj.Y - (c.Y - 50f)) < 0.01f &&
                !highProj.CanConvertAtTorchwood && highProj.SplatKind == ProjectileSplatKind.None,
                $"type={highProj?.GetType().Name} flags={highProj?.RangeFlags} x={F(highProj?.X ?? 0)} y={F(highProj?.Y ?? 0)}");
            var highHitGuard = 0;
            while (f.Health == 270 && highHitGuard++ < 100) rt.Step();
            Check("HIGH SPIKE hits the generic FLYING Z_01 for 20 (270->250); ground Z_01 HP unchanged at 250 (flags2 is flying-only)",
                f.Health == 250 && g.Health == groundHpBeforeHigh && g.Health == 250,
                $"flyingHp={f.Health} groundHp={g.Health} hitWait={highHitGuard}");
            var afterHigh = 0;
            while (c.ShotActive && afterHigh++ < 100) rt.Step();
            Check("HIGH clip completes at total ShotTick40 (14f@35fps): state stays HIGH with flying target alive, anim_idlehigh restored at def FPS 12, blend20, no extra shot",
                !c.ShotActive && c.State == 32 && c.ShotsFired == 2 && body.CurrentAnimation?.Name == "anim_idlehigh" &&
                Math.Abs(c.BodyAnimationRateFps - 12f) < 0.001f && Math.Abs(body.Speed - 1f) < 0.02f && body.MaxBlendCounter > 0,
                $"state={c.State} active={c.ShotActive} shots={c.ShotsFired} anim={body.CurrentAnimation?.Name} rate={F(c.BodyAnimationRateFps)} speed={F(body.Speed)} blend={body.MaxBlendCounter} wait={afterHigh}");
            await Shot("cactus_high_idle");

            // ---- flying target lands (Flying=false): HIGH -> LOWERING 109 ticks -> LOW; no shot while lowering ----
            f.Flying = false;
            rt.Step();
            Check("HIGH loses FLYING target -> LOWERING state33 timer109 with anim_lower blend20",
                c.State == 33 && c.StateTimer == 109 && !c.ShotActive && c.ShotsFired == 2 &&
                body.CurrentAnimation?.Name == "anim_lower" && body.MaxBlendCounter > 0 && Math.Abs(body.Cursor) < 0.05f,
                $"state={c.State} timer={c.StateTimer} anim={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} cursor={F(body.Cursor)}");
            await Shot("cactus_lowering_start");
            c.AttackCooldown = 1;
            rt.Step();
            Check("LOWERING: cooldown expiry resets cadence but does not set shooting counter/StartShot (no shot in state33), timer108",
                c.State == 33 && c.StateTimer == 108 && !c.ShotActive && c.ShotsFired == 2 && rt.Projectiles.All(p => p is not SpikeProjectile || p.AgeTicks > 10),
                $"state={c.State} timer={c.StateTimer} active={c.ShotActive} shots={c.ShotsFired}");
            var lowSteps = 0;
            while (c.State == 33 && lowSteps++ < 200) rt.Step();
            Check("LOWERING completes exactly 109 ticks after entry: LOW(30), anim_idle restored at fixed def FPS 12 blend20, shot inactive",
                c.State == 30 && lowSteps == 108 && c.StateTimer == 0 && !c.ShotActive && c.ShotsFired == 2 &&
                body.CurrentAnimation?.Name == "anim_idle" && Math.Abs(c.BodyAnimationRateFps - 12f) < 0.001f && Math.Abs(body.Speed - 1f) < 0.02f && body.MaxBlendCounter > 0,
                $"state={c.State} lowStepsAfterEntry={lowSteps} anim={body.CurrentAnimation?.Name} rate={F(c.BodyAnimationRateFps)} speed={F(body.Speed)} blend={body.MaxBlendCounter} shots={c.ShotsFired}");
            await Shot("cactus_low_after_lowering");
            Check("final real-window state: cactus alive HP300 and shadow remains visible; cues shoot+2 / plantgrow+1 exactly",
                c.IsAlive && c.Health == 300 && c.MaxHealth == 300 && HasShadow(cnode) &&
                rt.Audio.CueLog.Count(x => x == "shoot") == shootBefore + 2 &&
                rt.Audio.CueLog.Count(x => x == "plantgrow") == growBefore + 1,
                $"hp={c.Health}/{c.MaxHealth} shootCues={rt.Audio.CueLog.Count(x => x == "shoot") - shootBefore} growCues={rt.Audio.CueLog.Count(x => x == "plantgrow") - growBefore}");

            GD.Print($"R144 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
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
