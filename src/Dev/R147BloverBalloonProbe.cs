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
/// r147 real-window acceptance probe for W4 P_28 BLOVER + Z_17 BALLOON_ZOMBIE. Boots the
/// real routed 4-1 (LevelScene / LevelRuntime / ActorSceneBridge / PlantActor / ZombieActor /
/// AudioDirector / fog runtime) and drives Blover's 50-tick special, fog countdown 4000,
/// flying-only balloon marking, the +10/tick blow-away exit, pool-row LandFlyer death, the
/// anim_pop -> walking handoff, Cactus HIGH vs the real flying balloon, and the propeller
/// attached layer. Usage: godot --path . --scene=res://src/Dev/R147BloverBalloonProbe.tscn -- --out=DIR --tag=name --wide=0
/// </summary>
public partial class R147BloverBalloonProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r147-blover-balloon-probe";
    private string _tag = "r147";
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R147 PASS " : "R147 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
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
        foreach (var s in combat.SnapshotActors().ToArray())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private static bool HasShadow(Actor actor) =>
        typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(actor.Sprite!) is ActorShadow;
    private static bool IsBalloonFlying(ActorInstance a) => a.IsAlive && a.State == BalloonComponent.StateFlying;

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
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, "r147_" + _tag + "_" + levelId.Replace('-', '_')));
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
            GD.Print($"R147 META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} out={_outDir}");
            Check("real window (not headless)", display != "headless", "display=" + display);
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y}");

            var catalog = ActorCatalog.LoadEmbedded();
            var data = GameDataLoader.LoadEmbedded();
            var bloverDef = catalog.Get("P_28");
            var balloonDef = catalog.Get("Z_17");
            Check("P_28 BLOVER implemented: cost100/recharge750 HP300/no attack, blover block 50/200/20fps/4000/10/850, shadow (-3,51), blink zero clips",
                bloverDef.Status == ActorImplementationStatus.Implemented && bloverDef.Health == 300 && bloverDef.Damage == 0 && bloverDef.AttackInterval == 0 &&
                bloverDef.Blover is { CountdownTicks: 50, DisappearTicks: 200, BlowRateFps: 20f, OffBoardIdleRateFps: 10f, FogCountdownTicks: 4000, BlowStepX: 10f, BlowExitX: 850f } &&
                bloverDef.Shadow is { OffsetX: -3f, OffsetY: 51f, ScaleX: 1f, ScaleY: 1f } && bloverDef.Blink is { } blink && blink.Clips.Count == 0 &&
                data.GetPlant("BLOVER").Cost == 100 && data.GetPlant("BLOVER").RechargeTicks == 750 &&
                bloverDef.Reanim is { Body: "Blover", BodyIdle: "anim_idle" } && bloverDef.BodyRate is { FixedFps: 20f },
                $"status={bloverDef.Status} hp={bloverDef.Health} fog={bloverDef.Blover?.FogCountdownTicks}");
            Check("Z_17 BALLOON implemented: body270, flying20, alt25, anim_pop 28f@24 (117 ticks), walk 84..124 41f, death 28f, shadow (8,130), head particles",
                balloonDef.Status == ActorImplementationStatus.Implemented && balloonDef.Health == 270 && data.GetZombie("BALLOON_ZOMBIE").BodyHealth == 270 &&
                balloonDef.Balloon is { Altitude: 25f, FlyingHealth: 20, PopFrames: 28, PopRateFps: 24f, PopTicks: 117, BurnTicks: 300, PropellerRateFps: 12f } &&
                balloonDef.Walk is { FrameCount: 41, StartFrame: 84, EndFrame: 124 } && balloonDef.Walk.GroundX.Count == 41 &&
                balloonDef.Death is { AnimationFrames: 28, FallingSoundTime: 0.68f } && balloonDef.Shadow is { OffsetX: 8f, OffsetY: 130f } &&
                balloonDef.DamageStates is { HeadParticleExtras.Count: 2 } ds && ds.HeadHidePrefixes.Contains("hat") &&
                balloonDef.Audio?.AppearCue == "zombie_appear_balloon" && balloonDef.PoolCapable && !balloonDef.CanGoInPool,
                $"status={balloonDef.Status} hp={balloonDef.Health} fade={balloonDef.Balloon?.FlyingHealth} walk={balloonDef.Walk?.FrameCount}");
            Check("almanac/card data intact: BLOVER card+almanac, BALLOON almanac with propeller layer on hat",
                PVZGodotZP.Data.CardCatalog.LoadEmbedded().Contains("BLOVER") &&
                AlmanacCatalog.LoadEmbedded().Plants.Any(p => p.Id == "BLOVER" && p.Reanim == "Blover") &&
                AlmanacCatalog.LoadEmbedded().Zombies.Any(z => z.Id == "BALLOON_ZOMBIE" && z.Reanim == "Zombie_balloon" && z.LiveLayers.Count == 1),
                "almanac/card");

            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "4-1") ?? throw new Exception("4-1 missing");
            (scene, var rt) = await OpenBattle(level, "4-1");
            if (rt is null) { Check("LevelScene 4-1 battle opened", false, "runtime null"); return; }
            Check("battle reached 4-1 fog + pool", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Fog && rt.StageHasFog && rt.FogLeftColumn == 6,
                $"phase={rt.Phase} terrain={rt.Plan.Terrain} fog={rt.StageHasFog} left={rt.FogLeftColumn} tick={rt.BattleTick} cd={rt.FogBlownCountDown}");
            KillAllZombies(rt);
            rt.Step();
            var bridge = Bridge(rt);
            var terrain = rt.Plan.Terrain;
            var cdStart = rt.FogBlownCountDown;
            int CueCount(string cue) => rt!.Audio.CueLog.Count(c => c == cue);

            // ---- spawn P_28 BLOVER through the real bridge on land row 0 ----
            var bx = (float)BoardGeometry.GridToPixelX(2);
            var by = (float)BoardGeometry.GridToPixelY(2, 1, terrain);
            var bh = bridge.Spawn(new ActorSpawnRequest("P_28", bx, by, 1, true, false, string.Empty, Array.Empty<string>()));
            var bnode = NodeFor(rt, bh.Id);
            var b = bnode?.State;
            Check("P_28 spawned through real ActorSceneBridge as PlantActor", bnode is PlantActor && b is not null && b.IsAlive && b.Definition.LegacyId == "BLOVER",
                $"handle={bh.Id} node={bnode?.GetType().Name}");
            if (b is null || bnode is null || bnode.Sprite is not { } bsprite || bsprite.Body is not { } bbody)
            { Check("blover visual bound", false, "missing body"); return; }
            await Frames(2);
            var bcomp = b.GetComponent<BloverComponent>();
            Check("Blover on-spawn: state0 timer50 disappear200, body anim_blow @20fps (body speed 20/12) tick-driven, no blend, shadow node",
                b.State == BloverComponent.StateNotReady && b.StateTimer == 50 && b.SquishDisappearCountdown == 200 &&
                bbody.CurrentAnimation?.Name == "anim_blow" && Math.Abs(bbody.Speed - 20f / 12f) < 0.03f && !bbody.AutoAdvance &&
                bbody.MaxBlendCounter == 0 && HasShadow(bnode) && b.BodyAnimationRateFps == 20f,
                $"state={b.State} timer={b.StateTimer} anim={bbody.CurrentAnimation?.Name} speed={F(bbody.Speed)} auto={bbody.AutoAdvance} blend={bbody.MaxBlendCounter} rate={F(b.BodyAnimationRateFps)}");
            await Shot("blover_blow_start");

            // ---- spawn balloon (flying) + a second balloon to pop + an ordinary zombie ----
            var zx = bx + 100f; // in front of fog for clear screenshots (still 100px right of the Blover)
            var z1h = bridge.Spawn(new ActorSpawnRequest("Z_17", zx, 0f, 1, true, false, string.Empty, Array.Empty<string>()));
            var z2h = bridge.Spawn(new ActorSpawnRequest("Z_17", zx + 40f, 0f, 1, true, false, string.Empty, Array.Empty<string>()));
            var ogH = bridge.Spawn(new ActorSpawnRequest("Z_01", zx + 10f, 0f, 1, false, false, string.Empty, Array.Empty<string>()));
            bridge.SetAiEnabled(ogH, false);
            var z1n = NodeFor(rt, z1h.Id); var z1 = z1n?.State;
            var z2n = NodeFor(rt, z2h.Id); var z2 = z2n?.State;
            var og = NodeFor(rt, ogH.Id)?.State;
            Check("Z_17 spawned as ZombieActor: PHASE_BALLOON_FLYING(73), Flying, altitude25, flyingHealth20/body270, owns walk, shadowAddsAltitude",
                z1n is ZombieActor && z1 is not null && z1.IsAlive && z1.State == BalloonComponent.StateFlying && z1.Flying &&
                Math.Abs(z1.Altitude - 25f) < 0.01f && z1.FlyingHealth == 20 && z1.FlyingMaxHealth == 20 && z1.Health == 270 && z1.MaxHealth == 270 &&
                z1.ComponentOwnsWalk && z1.ShadowAddsAltitude && z1.FlyingHealth == 20,
                $"handle={z1h.Id} type={z1n?.GetType().Name} state={z1?.State} flying={z1?.Flying} alt={F(z1?.Altitude ?? 0)} fhp={z1?.FlyingHealth} hp={z1?.Health}");
            if (z1 is null || z1n is null || z1n.Sprite is not { } zsprite || zsprite.Body is not { } zbody || z2 is null || og is null)
            { Check("balloon visuals bound", false); return; }
            await Frames(2);
            var propeller = zbody.GetChildren().OfType<ReanimPlayer>().FirstOrDefault(p => p.Name == "BalloonPropeller");
            Check("balloon on-spawn presentation: body anim_idle loop @ walk-derived rate (BalloonFlyingRateFps), tick-driven, propeller child layer frames 2 visible on hat",
                zbody.CurrentAnimation?.Name == "anim_idle" && z1.BalloonFlyingRateFps > 0f &&
                Math.Abs(zbody.Speed - z1.BalloonFlyingRateFps / 12f) < 0.03f && !zbody.AutoAdvance &&
                propeller is not null && propeller.Visible && propeller.CurrentAnimation?.Name == "propeller" && propeller.CurrentAnimation.FrameCount == 2 &&
                Math.Abs(propeller.Speed - 1f) < 0.01f && !propeller.AutoAdvance,
                $"anim={zbody.CurrentAnimation?.Name} speed={F(zbody.Speed)} flyRate={F(z1.BalloonFlyingRateFps)} prop={propeller?.CurrentAnimation?.Name} frames={propeller?.CurrentAnimation?.FrameCount} vis={propeller?.Visible}");
            Check("balloon ground shadow item is at mPos+23,mPosY+122+altitude (ShadowAddsAltitude; actor-local 8,130) and ordinary Z_01 doesn't get the addend",
                z1.ShadowAddsAltitude && !(og.ShadowAddsAltitude) &&
                Math.Abs(z1.Definition.GroundShadowWorldY(z1.Y, -z1.Altitude) - (z1.Y + 147f)) < 0.01f &&
                Math.Abs(og.Definition.GroundShadowWorldY(og.Y, 0f) - (og.Y + 92f)) < 0.01f,
                $"balloonShadowY={F(z1.Definition.GroundShadowWorldY(z1.Y, -z1.Altitude))} zY={F(z1.Y)} ogShadowY={F(og.Definition.GroundShadowWorldY(og.Y, 0f))}");
            await Shot("balloon_flying_idle_propeller");

            // ---- Blover 50-tick timer: flying balloon marked; popping balloon excluded ----
            var z2xBefore = z2.X;
            ActorSimulation.ApplyDamage(z2, 20, DamageKind.Normal, bridge);
            Check("second Z_17 with flying health spent: PHASE_BALLOON_POPPING(74) anim_pop blend20, balloon_pop cue, HEIGHT_FALLING",
                z2.State == BalloonComponent.StatePopping && z2.Phase == ActorPhase.BalloonPopping && z2.StateTimer == 117 && z2.Falling && z2.Flying &&
                z2.FlyingHealth == 0 && z2.Health == 270 && rt.Audio.CueLog.Count(c => c == "balloon_pop") >= 1,
                $"state={z2.State} phase={z2.Phase} timer={z2.StateTimer} falling={z2.Falling} fhp={z2.FlyingHealth} popCues={CueCount("balloon_pop")}");
            await Frames(1);
            Check("popping balloon body shows anim_pop (28f) seek-driven by StateTimer (SeekTimedClipFrame sets speed 1 + elapsed*24/100), no AutoAdvance",
                z2n!.Sprite!.Body!.CurrentAnimation?.Name == "anim_pop" && z2n.Sprite.Body.CurrentAnimation?.FrameCount == 28 && !z2n.Sprite.Body.AutoAdvance && z2n.Sprite.Body.IsPlaying,
                $"anim={z2n.Sprite!.Body!.CurrentAnimation?.Name} frames={z2n.Sprite.Body.CurrentAnimation?.FrameCount} speed={F(z2n.Sprite.Body.Speed)} auto={z2n.Sprite.Body.AutoAdvance}");
            await Shot("balloon_popping_start");

            var blowBefore = rt.Audio.CueLog.Count(c => c == "blover");
            var stepsToBlow = 0;
            while (bcomp is { SpecialDone: false } && stepsToBlow < 200)
            {
                var bxPrev = z1.X;
                rt.Step();
                stepsToBlow++;
                if (!bcomp!.SpecialDone)
                {
                    Check($"pre-blow tick {stepsToBlow}: balloon moved -mVelX (chilled none) {F(bxPrev - z1.X)} == {F(z1.Speed)} and blover StateTimer {b.StateTimer}",
                        Math.Abs((bxPrev - z1.X) - z1.Speed) < 0.01f && b.StateTimer == 50 - stepsToBlow,
                        $"dx={F(bxPrev - z1.X)} speed={F(z1.Speed)} timer={b.StateTimer}");
                }
            }
            Check("Blover DoSpecial fires exactly 50 ticks after spawn: state DOINGSPECIAL(2), SpecialDone, fog countdown 3999 after this Step's decrement, cue blover +1",
                stepsToBlow == 50 && bcomp!.SpecialDone && b.State == BloverComponent.StateDoingSpecial && b.StateTimer == 0 &&
                rt.FogBlownCountDown == 3999 && rt.Audio.CueLog.Count(c => c == "blover") == blowBefore + 1,
                $"steps={stepsToBlow} state={b.State} timer={b.StateTimer} cd={rt.FogBlownCountDown} bloverCues={CueCount("blover") - blowBefore}");
            Check("after DoSpecial: only PHASE_BALLOON_FLYING balloon has mBlowingAway=true; popping balloon and ordinary Z_01 are untouched; flying health/body HP unchanged",
                z1.BlowingAway && !z2.BlowingAway && !og.BlowingAway && z1.FlyingHealth == 20 && z1.Health == 270 && og.Health == 270,
                $"flyingBlow={z1.BlowingAway} poppingBlow={z2.BlowingAway} z01Blow={og.BlowingAway} fhp={z1.FlyingHealth}");
            await Shot("blover_blow_special");

            // Fog offset grows on the next UpdateBattle tick; countdown 4000-... includes the +10 push.
            var fx0 = z1.X; var fcd0 = rt.FogBlownCountDown;
            rt.Step();
            Check("next tick (51): fog offset begins blowing open (countdown 3998, offset >4), balloon +10 - mVelX, anim_blow still running (20f/20fps=100 advances)",
                rt.FogBlownCountDown == 3998 && rt.FogOffset > 4f && rt.FogBlownCountDown < fcd0 &&
                Math.Abs((z1.X - fx0) - (10f - z1.Speed)) < 0.02f &&
                bbody.CurrentAnimation?.Name == "anim_blow" && !bbody.AutoAdvance,
                $"cd={rt.FogBlownCountDown} off={F(rt.FogOffset)} dx={F(z1.X - fx0)} anim={bbody.CurrentAnimation?.Name} steps={stepsToBlow + 1}");
            await Shot("blover_fog_open");

            // ---- blow-away exit + Blover clip clock in ONE combined step loop (balloon now exits ~tick 108) ----
            var finishTick = 0; var loopTick = 0; var removeTick = 0;
            for (var tick = 52; tick <= 400 && !z1.RemoveRequested; tick++)
            {
                rt.Step();
                if (finishTick == 0 && bbody.CurrentAnimation?.Name == "anim_blow" && bbody.IsFinished) finishTick = tick;
                if (loopTick == 0 && finishTick > 0 && bbody.CurrentAnimation?.Name == "anim_loop") loopTick = tick;
                if (z1.RemoveRequested) removeTick = tick;
            }
            Check("anim_blow finished (IsFinished) after 100 advances, still the displayed clip",
                finishTick == 100, $"finishTick={finishTick} anim={bbody.CurrentAnimation?.Name}");
            Check("next tick (101): UpdateBlover switches SetFramesForLayer(anim_loop) REANIM_LOOP at the same 20 fps; tick-driven, still playing",
                loopTick == 101 && bbody.CurrentAnimation?.Name == "anim_loop" && Math.Abs(bbody.Speed - 20f / 12f) < 0.03f && !bbody.AutoAdvance && bbody.IsPlaying,
                $"loopTick={loopTick} anim={bbody.CurrentAnimation?.Name} speed={F(bbody.Speed)} auto={bbody.AutoAdvance} playing={bbody.IsPlaying}");
            Check("blown balloon exits after mX > 850 (stale int, >tick101): DieWithLoot removes it (no HP damage route), flying health still 20; state stays FLYING until removal",
                z1.RemoveRequested && !z1.IsAlive && z1.FlyingHealth == 20 && z1.State == BalloonComponent.StateFlying &&
                NodeFor(rt, z1h.Id) == null && removeTick > 101,
                $"removeTick={removeTick} x={F(z1.X)} removed={z1.RemoveRequested} fhp={z1.FlyingHealth} state={z1.State}");
            Check("fog countdown is drifting down while the fog offset stays blown open (FogBlownCountDown>3500, offset>100)",
                rt.FogBlownCountDown > 3500 && rt.FogBlownCountDown <= 4000 && rt.FogOffset > 100f,
                $"cd={rt.FogBlownCountDown} off={F(rt.FogOffset)}");
            await Shot("balloon_blown_away_fog_open");
            await Shot("blover_loop_running");

            // let the popping balloon reach end of anim_pop (117 ticks) and start walking
            var popSteps = 0;
            while (z2.State == BalloonComponent.StatePopping && popSteps++ < 300) rt.Step();
            Check("popping balloon completes at 117 ticks after LandFlyer -> PHASE_BALLOON_WALKING, Flying=false, ordinary walker released, StateTimer0",
                z2.State == BalloonComponent.StateWalking && !z2.Flying && !z2.ComponentOwnsWalk && z2.Phase == ActorPhase.Walking &&
                z2.StateTimer == 0 && popSteps <= 300,
                $"popSteps={popSteps} state={z2.State} flying={z2.Flying} owns={z2.ComponentOwnsWalk} phase={z2.Phase}");
            await Shot("balloon_landed_walking");

            // ---- Cactus HIGH (real P_27) vs the real flying balloon ----
            var cx = (float)BoardGeometry.GridToPixelX(0);
            var cy = (float)BoardGeometry.GridToPixelY(0, 1, terrain);
            var ch = bridge.Spawn(new ActorSpawnRequest("P_27", cx, cy, 1, true, false, string.Empty, Array.Empty<string>()));
            var cnode = NodeFor(rt, ch.Id); var c = cnode?.State;
            var c3h = bridge.Spawn(new ActorSpawnRequest("Z_17", cx + 200f, 0f, 1, true, false, string.Empty, Array.Empty<string>()));
            var c3 = NodeFor(rt, c3h.Id)?.State;
            Check("real P_27 CACTUS + fresh flying Z_17 spawned for the high-flag interaction", c is not null && c3 is not null && c3.Flying && c.State == CactusComponent.StateLow,
                $"cactusState={c?.State} balloonState={c3?.State} flying={c3?.Flying}");
            if (c is null || c3 is null || cnode is null) { Check("cactus interaction actors missing", false); return; }
            var riseSteps = 0;
            while (c.State == CactusComponent.StateLow && riseSteps++ < 30) rt.Step();
            var riseGuard = 0;
            while (c.State == CactusComponent.StateRising && riseGuard++ < 300) rt.Step();
            Check("Cactus rises on the real flying balloon (LOW->RISING->HIGH)", c.State == CactusComponent.StateHigh, $"state={c.State} riseGuard={riseGuard}");
            var shots0 = rt.Projectiles.Count(p => p is SpikeProjectile);
            var wait = 0;
            while (c.State == CactusComponent.StateHigh && c.ShotsFired == 0 && wait++ < 200) rt.Step();
            var spike = rt.Projectiles.LastOrDefault(p => p is SpikeProjectile);
            Check("Cactus HIGH fires a SpikeProjectile with DamageRangeFlags.Flying(2): the real flying Z_17 is reached only by this flag",
                c.ShotsFired >= 1 && spike is SpikeProjectile && spike.RangeFlags == DamageRangeFlags.Flying && spike.Damage == 20,
                $"shots={c.ShotsFired} spikeFlags={spike?.RangeFlags} dmg={spike?.Damage} wait={wait}");
            var hit = 0;
            while (c3.State == BalloonComponent.StateFlying && hit++ < 200) rt.Step();
            Check("Cactus SPIKE spends the balloon's 20 flying HP: PHASE_BALLOON_POPPING, body HP still 270, no immediate kill on land row",
                c3.State == BalloonComponent.StatePopping && c3.FlyingHealth == 0 && c3.Health == 270 && c3.Flying,
                $"state={c3.State} fhp={c3.FlyingHealth} hp={c3.Health} hitSteps={hit}");
            await Shot("cactus_high_hit_balloon_popping");

            // ---- pool row: LandFlyer pops then DieWithLoot immediately ----
            var px = (float)BoardGeometry.GridToPixelX(5);
            var pzH = bridge.Spawn(new ActorSpawnRequest("Z_17", px, 0f, 2, true, false, string.Empty, Array.Empty<string>()));
            var pz = NodeFor(rt, pzH.Id)?.State;
            Check("pool row balloon spawned alive (row2 water; PoolCapable true, canGoInPool false)",
                pz is not null && pz.IsAlive && rt.Plan.Terrain == TerrainKind.Fog && BoardGeometry.IsWaterRow(terrain, 2) &&
                pz.Definition.PoolCapable && !pz.Definition.CanGoInPool,
                $"alive={pz?.IsAlive} row={pz?.Row} x={F(pz?.X ?? 0)}");
            if (pz is null) { Check("pool balloon missing", false); return; }
            var popCuesBefore = rt.Audio.CueLog.Count(c => c == "balloon_pop");
            ActorSimulation.ApplyDamage(pz, 20, DamageKind.Normal, bridge);
            Check("pool-row LandFlyer: SOUND_BALLOON_POP cue, PHASE_BALLOON_POPPING, then DieWithLoot immediately (RemoveRequested, node freed)",
                pz.RemoveRequested && !pz.IsAlive && rt.Audio.CueLog.Count(c => c == "balloon_pop") == popCuesBefore + 1 && pz.State == BalloonComponent.StatePopping,
                $"removed={pz.RemoveRequested} alive={pz.IsAlive} state={pz.State} cueDelta={CueCount("balloon_pop") - popCuesBefore}");
            rt.Step();
            await Frames(1);
            Check("pool-row balloon node was removed from the bridge on the next bridge tick", NodeFor(rt, pzH.Id) == null, $"handle={pzH.Id}");

            Check("final: fog countdown still running from Blover (<=4000), Blover disappeared after 200 ticks (plant removed), audio cue total blover=1",
                rt.FogBlownCountDown <= 4000 && rt.FogBlownCountDown > 0 && b.RemoveRequested &&
                rt.Audio.CueLog.Count(c => c == "blover") == blowBefore + 1,
                $"cd={rt.FogBlownCountDown} bloverRemoved={b.RemoveRequested} cues={CueCount("blover") - blowBefore}");
            GD.Print($"R147 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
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
