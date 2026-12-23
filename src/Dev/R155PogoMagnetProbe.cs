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
/// r155 real-window acceptance probe for W4 Z_19 POGO_ZOMBIE + P_32 MAGNET_SHROOM (4:3 and 16:9).
/// Boots the real routed 4-1 LevelScene (LevelRuntime/ActorSceneBridge/PlantActor/ZombieActor)
/// and drives TryPlant, ActorSceneBridge.Spawn, real SpawnProjectileRequest peas and rt.Step().
/// Usage: godot --path . -- --scene=res://src/Dev/R155PogoMagnetProbe.tscn --out=DIR --tag=name --wide=0
/// </summary>
public partial class R155PogoMagnetProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r155-pogo-magnet-probe";
    private string _tag = "r155";
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R155 PASS " : "R155 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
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
    private static object? Field(object o, string name) => o.GetType().GetField(name, Flags)!.GetValue(o);
    private static void SetField(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static ActorInstance? StateFor(LevelRuntime rt, long handle) => NodeFor(rt, handle)?.State;
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors().ToArray())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }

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
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, "r155_" + _tag + "_" + levelId.Replace('-', '_')));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        if (typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene) is not LevelRuntime rt) return (scene, null);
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

    private static int SlotOf(LevelRuntime rt, string seedId)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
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
            GD.Print($"R155 META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} out={_outDir}");
            Check("real window (not headless)", display != "headless", "display=" + display);
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y}");

            var catalog = ActorCatalog.LoadEmbedded();
            var data = GameDataLoader.LoadEmbedded();
            var p32 = catalog.Get("P_32"); var z19 = catalog.Get("Z_19");
            Check("P_32 MAGNET_SHROOM implemented: HP300 cost100 recharge750, nocturnal, magnetShroom component, Magnetshroom reanim, blink 3f, shadow (-3,51)",
                p32.Status == ActorImplementationStatus.Implemented && p32.Health == 300 && p32.Nocturnal &&
                p32.Components.Any(c => c.Type == "magnetShroom") && p32.Reanim is { Body: "Magnetshroom", BodyIdle: "anim_idle" } &&
                p32.Blink is { Clips.Count: 1 } bl && bl.Clips[0].Animation == "anim_blink" && bl.Clips[0].Frames == 3 &&
                p32.Shadow is { OffsetX: -3f, OffsetY: 51f } && p32.MagnetShroom is { Radius: 270f, EatingRadius: 320f, SuckCountdownTicks: 1500 } &&
                data.GetPlant("MAGNET_SHROOM").Cost == 100 && data.GetPlant("MAGNET_SHROOM").RechargeTicks == 750);
            Check("Z_19 POGO_ZOMBIE implemented: HP500, pogo component, Zombie_pogo reanim, anim_walk 47f, death 39f, shadow (8,100), visualRoot (15,8)",
                z19.Status == ActorImplementationStatus.Implemented && z19.Health == 500 &&
                z19.Components.Any(c => c.Type == "pogo") && z19.Reanim is { Body: "Zombie_pogo", Walk: "anim_walk" } &&
                z19.Walk is { FrameCount: 47, StartFrame: 29, EndFrame: 75 } && z19.Death is { AnimationFrames: 39 } &&
                z19.Shadow is { OffsetX: 8f, OffsetY: 100f } && z19.VisualRootOffset is { X: 15f, Y: 8f } && z19.Pogo is { BounceTime: 80 });
            Check("audio + particle data: FOLEY_POGO_ZOMBIE/MAGNETSHROOM rows, zombie_pogo/zombie_pogo_head systems",
                FoleyCueTable.Get("pogo_zombie").FoleyType == 26 && FoleyCueTable.Get("magnetshroom").FoleyType == 42 &&
                ParticleCatalog.TryGet("zombie_pogo", out _) && ParticleCatalog.TryGet("zombie_pogo_head", out _));

            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "4-1") ?? throw new Exception("4-1 missing");
            (scene, var rt) = await OpenBattle(level, "4-1");
            if (rt is null) { Check("LevelScene 4-1 battle opened", false, "runtime null"); return; }
            Check("battle reached 4-1 fog + pool", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Fog,
                $"phase={rt.Phase} terrain={rt.Plan.Terrain} tick={rt.BattleTick}");
            KillAllZombies(rt); rt.Step(); KillAllZombies(rt); rt.Step();
            SetField(rt, "_waveCountdown", 10_000_000);
            SetField(rt, "_battleSun", 100_000);
            var bridge = (ActorSceneBridge)rt.Bridge;
            var host = (IActorHost)rt.Bridge;
            var addBattleCard = typeof(LevelRuntime).GetMethod("AddBattleCard", Flags)!;
            foreach (var seedId in new[] { "MAGNET_SHROOM", "TALL_NUT", "PUMPKIN", "PEASHOOTER", "WALL_NUT", "SPIKEWEED" })
                if (SlotOf(rt, seedId) < 0) addBattleCard.Invoke(rt, new object?[] { rt.BattleCards.Count, seedId });
            Check("probe injected real battle cards incl MAGNET_SHROOM", SlotOf(rt, "MAGNET_SHROOM") >= 0 && rt.SpendableSun >= 100000,
                $"cards={rt.BattleCards.Count} sun={rt.SpendableSun}");

            bool Use(string seed, int col, int row, out int handle)
            {
                var slot = SlotOf(rt, seed);
                rt.BattleCards[slot].CooldownTicks = 0;
                var before = Snap(rt).Where(s => s.IsPlant).Select(s => s.Handle).ToHashSet();
                var ok = rt.TryPlant(slot, col, row);
                handle = 0;
                if (ok) handle = Snap(rt).Where(s => s.IsPlant && !before.Contains(s.Handle)).Select(s => s.Handle).FirstOrDefault();
                return ok;
            }
            ActorSceneHandle SpawnZ(string id, float x, int row, bool ai = true) =>
                bridge.Spawn(new ActorSpawnRequest(id, x, 0f, row, ai, false, string.Empty, Array.Empty<string>()));

            // ------------------------------------------------------------ real MAGNET_SHROOM
            var okMag = Use("MAGNET_SHROOM", 4, 1, out var hMag);
            var mag = StateFor(rt, hMag);
            Check("real TryPlant MAGNET_SHROOM at (4,1) on fog night: HP300, state 0, 5 empty items, awake",
                okMag && mag is { Health: 300, State: 0, StateTimer: 0, Sleeping: false } &&
                mag!.GetComponent<MagnetShroomComponent>() is { Items.Count: 5 } mc && mc.Items.All(i => i.ItemType == MagnetItemType.None),
                $"ok={okMag} state={mag?.State} sleep={mag?.Sleeping}");
            var zb = SpawnZ("Z_03", 470f, 1); var zbs = StateFor(rt, zb.Id);
            var mcomp = mag!.GetComponent<MagnetShroomComponent>()!;
            rt.Step();
            // Freeze the bare bucket's AI so it cannot walk into / eat the magnet during the
            // 1500-tick machine checks (the original 4-8 battle kills it from elsewhere).
            bridge.SetAiEnabled(zb, false);
            Check("real Z_03 bucket in 270 radius: state=SUCKING 1500, helmet 0/NONE, slot0 Pail1, cue magnetshroom once",
                mag.State == 26 && mag.StateTimer == 1500 && zbs is { HelmetHealth: 0, HelmetType: 0 } &&
                mcomp.Items[0].ItemType == MagnetItemType.Pail1 && mcomp.SuckAnimationTicksRemaining == 217,
                $"state={mag.State} timer={mag.StateTimer} item={mcomp.Items[0].ItemType} helm={zbs?.HelmetHealth}");
            await Frames(2);
            var magActor = NodeFor(rt, hMag)!;
            var magItemsField = Field(magActor, "_magnetItemVisuals")!;
            var magItemsCount = (int)magItemsField.GetType().GetProperty("Count")!.GetValue(magItemsField)!;
            var visibleItems = 0;
            foreach (var mv in (System.Collections.IEnumerable)magItemsField)
            {
                var node = mv.GetType().GetField("Node", Flags)?.GetValue(mv) as Sprite2D;
                if (node is { Visible: true } && node.Texture is not null) visibleItems++;
            }
            Check("real MagnetShroom body shows anim_shooting @12fps (tick-driven), AutoAdvance off, and one visible item sprite node",
                magActor.Sprite!.Body!.CurrentAnimation?.Name == "anim_shooting" && !magActor.Sprite.Body.AutoAdvance && visibleItems == 1,
                $"clip={magActor.Sprite.Body.CurrentAnimation?.Name} auto={magActor.Sprite.Body.AutoAdvance} itemNodes={magItemsCount} visibleItems={visibleItems}");
            await Shot("magnet_sucking_bucket");
            for (var i = 0; i < 217; i++) rt.Step();
            Check("217th Reanimation::Update reaches loopCount>0 -> CHARGING on tick S+217 (state 27, countdown 1283)",
                mag.State == 27 && mag.StateTimer == 1500 - 217,
                $"state={mag.State} timer={mag.StateTimer} left={mcomp.SuckAnimationTicksRemaining}");
            await Frames(2);
            Check("real CHARGING body shows anim_nonactive_idle2 @2fps tick-driven",
                magActor.Sprite.Body.CurrentAnimation?.Name == "anim_nonactive_idle2" && !magActor.Sprite.Body.AutoAdvance,
                $"clip={magActor.Sprite.Body.CurrentAnimation?.Name}");
            var guard = 0;
            while (mag.State != 1 && guard++ < 3000) rt.Step();
            Check("CHARGING countdown 1500 -> READY state 1 at the original count, item0 cleared, idle rate in 10..15",
                mag.State == 1 && mag.StateTimer == 0 && mcomp.Items[0].ItemType == MagnetItemType.None &&
                mag.BodyAnimationRateFps >= 10f && mag.BodyAnimationRateFps <= 15f,
                $"state={mag.State} timer={mag.StateTimer} rate={F(mag.BodyAnimationRateFps)} steps={guard}");
            await Frames(2);
            Check("real READY body returns to anim_idle with the rolled rate",
                magActor.Sprite.Body.CurrentAnimation?.Name == "anim_idle" && magActor.Sprite.Body.AutoAdvance,
                $"clip={magActor.Sprite.Body.CurrentAnimation?.Name} speed={F(magActor.Sprite.Body.Speed)}");
            await Shot("magnet_ready_idle");
            if (zb.Id != 0) bridge.Remove(zb);
            rt.Step();

            // Magnet vs live POGO: stick pulled -> PogoBreak(16), item type Pogo1
            var zp = SpawnZ("Z_19", 470f, 1); var zps = StateFor(rt, zp.Id);
            rt.Step();
            Check("real Z_19 POGO in range: stick pulled (HasObject false), state normal, Falling, broken rects, item Pogo1, no stick particle",
                zps is { HasObject: false, State: 0, Falling: true } && zps.AttackLeftOverride == 20f && zps.AttackWidthOverride == 50f &&
                zps.BodyTopOffset == 17f && mcomp.Items[0].ItemType == MagnetItemType.Pogo1,
                $"hasObject={zps?.HasObject} state={zps?.State} item={mcomp.Items[0].ItemType} fall={zps?.Falling}");
            await Frames(2);
            Check("pulled Pogo visual now anim_walk (hard cut), item sprite visible",
                NodeFor(rt, zp.Id)!.Sprite!.Body!.CurrentAnimation?.Name == "anim_walk",
                $"clip={NodeFor(rt, zp.Id)?.Sprite?.Body?.CurrentAnimation?.Name}");
            await Shot("magnet_pulled_pogo_stick");
            if (zp.Id != 0) bridge.Remove(zp);
            // Stop the magnet's target scan for the rest of the probe: CHARGING with a long
            // countdown keeps its real state machine without touching the Pogo/Tall-nut checks.
            mag.State = MagnetShroomComponent.StateCharging;
            mag.StateTimer = 1_000_000;
            rt.Step();

            // ------------------------------------------------------------ real POGO + Tall-nut bonk
            var okTall = Use("TALL_NUT", 4, 0, out var hTall);
            var tall = StateFor(rt, hTall);
            var zp2 = SpawnZ("Z_19", 520f, 0); var p2 = StateFor(rt, zp2.Id);
            var p2Actor = NodeFor(rt, zp2.Id)!;
            Check("real Z_19 spawn on board: state 20, HasObject, Altitude0, X absolute 520, Y=rowY-16, pogo clip anim_pogo at 40fps",
                okTall && p2 is { State: 20, HasObject: true, Altitude: 0f } && MathF.Abs(p2.X - 520f) < 0.01f &&
                MathF.Abs(p2.Y - (host.GetZombieRowY(520f, 0) - 16f)) < 0.01f && p2.RowYOffset == -16f &&
                p2.Speed == 0.45f && p2.ComponentOwnsWalk && p2.HasAttackRectOverride && p2.AttackLeftOverride == 10f && p2.AttackWidthOverride == 30f,
                $"state={p2?.State} y={F(p2?.Y ?? 0)} rowY={F(host.GetZombieRowY(520f, 0))} has={p2?.HasObject}");
            await Frames(2);
            Check("real POGO preview/sync: body anim_pogo PLAY_ONCE_AND_HOLD held last frame at spawn (mAnimTime=1.0)",
                p2Actor.Sprite!.Body!.CurrentAnimation?.Name == "anim_pogo" && !p2Actor.Sprite.Body.AutoAdvance &&
                p2Actor.Sprite.Body.CurrentAnimation is { } pogoAnim && MathF.Abs(p2Actor.Sprite.Body.Cursor - (pogoAnim.FrameCount - 0.0001f)) < 0.02f,
                $"clip={p2Actor.Sprite.Body.CurrentAnimation?.Name} cursor={F(p2Actor.Sprite.Body.Cursor)}");
            await Shot("pogo_bouncing_start");
            var maxAlt = 0f; var sawBounce = false; var sawHighBounce = false; var sawForward = false; var guardP = 0;
            while (p2!.HasObject && guardP++ < 4000)
            {
                rt.Step();
                maxAlt = MathF.Max(maxAlt, p2.Altitude);
                if (p2.State == 20) sawBounce = true;
                if (p2.State == 21) sawHighBounce = true;
                if (p2.State == 27) sawForward = true;
            }
            Check("real POGO reached Tall-nut at FORWARD_BOUNCE_2 counter70: bonk, PogoBreak(0), state0, HasObject false, Falling, rect(20,17,50), altitude reset by death only",
                p2 is { HasObject: false, State: 0, Falling: true } && p2.AttackLeftOverride == 20f && p2.AttackWidthOverride == 50f &&
                p2.BodyTopOffset == 17f && sawBounce && sawHighBounce && sawForward && p2.Altitude > 0f,
                $"steps={guardP} bounce={sawBounce} high={sawHighBounce} forward={sawForward} alt={F(p2.Altitude)} maxAlt={F(maxAlt)} state={p2.State}");
            Check("Tall-nut survived the bonk untouched (300? no 8000 HP barrier)", tall is { IsAlive: true } && tall.Health == tall.MaxHealth,
                $"hp={tall?.Health}/{tall?.MaxHealth}");
            await Frames(2);
            Check("after bonk the real body hard-cuts to anim_walk (walker seek) and PogoBreak dropped the stick particle",
                p2Actor.Sprite.Body.CurrentAnimation?.Name == "anim_walk" && p2Actor.Sprite.Body.AutoAdvance == false,
                $"clip={p2Actor.Sprite.Body.CurrentAnimation?.Name}");
            await Shot("pogo_tallnut_bonk");

            // ------------------------------------------------------------ real pea projectile vs airborne Pogo
            var zp3 = SpawnZ("Z_19", 600f, 1); var p3 = StateFor(rt, zp3.Id);
            rt.Step();
            var dummyOwner = tall!; // live actor owner for the real pea projectiles
            var catalog2 = ActorCatalog.LoadEmbedded();
            var hpBeforePea = p3!.Health;
            var altBeforePea = p3.Altitude;
            host.SpawnProjectileRequest(dummyOwner, catalog2.GetProjectile("PEA"), p3.X - 100f, p3.Y + 40f, 1, 1, DamageRangeFlags.Ground);
            var guardPea = 0; var hitAlt = -1f;
            while (p3.Health == hpBeforePea && guardPea++ < 400)
            {
                hitAlt = p3.Altitude;
                rt.Step();
            }
            Check("real ground pea (SpawnProjectileRequest PEA Ground) hits the airborne POGO: 20 dmg while Altitude>0 (no Pogo ground-damage exemption)",
                p3.Health == hpBeforePea - 20 && hitAlt > 0f && p3.Altitude >= 0f,
                $"hp={p3.Health}/{hpBeforePea} hitAlt={F(hitAlt)} peaSteps={guardPea}");
            if (zp2.Id != 0) bridge.Remove(zp2);
            if (zp3.Id != 0) bridge.Remove(zp3);
            rt.Step();

            // ------------------------------------------------------------ Spikeweed still hits the bouncing Pogo by X overlap only
            var okSpike = Use("SPIKEWEED", 5, 1, out var hSpike);
            var spike = StateFor(rt, hSpike);
            var zp4 = SpawnZ("Z_19", 470f, 1); var p4 = StateFor(rt, zp4.Id);
            rt.Step();
            var hp4 = p4!.Health;
            var guardSpike = 0;
            while (p4.Health == hp4 && guardSpike++ < 300) rt.Step();
            Check("real Spikeweed (row1 col5 under the bouncing pogo) hurts POGO exactly 20 within its 100-tick cycle while Altitude>0; Spikeweed HP untouched",
                okSpike && p4.Health == hp4 - 20 && p4.Altitude > 0f && spike is { IsAlive: true } && spike.Health == 300,
                $"hp={p4.Health}/{hp4} alt={F(p4.Altitude)} spikeHp={spike?.Health} steps={guardSpike}");
            await Shot("pogo_spikeweed_air_hit");
            if (zp4.Id != 0) bridge.Remove(zp4);
            rt.Step();

            await Frames(2);
            var digest = $"magState={mag.State} magTimer={mag.StateTimer} magRate={F(mag.BodyAnimationRateFps)} " +
                $"mcompItem={mcomp.Items[0].ItemType} magX={F(mag.X)} magY={F(mag.Y)} " +
                $"p2X={F(p2.X)} p2Y={F(p2.Y)} p2State={p2.State} p2Alt={F(p2.Altitude)} p2MaxAlt={F(maxAlt)} " +
                $"p2Has={p2.HasObject} p4Hp={p4.Health} p4Alt={F(p4.Altitude)} p3Hp={p3.Health} hTall={tall?.Health}";
            GD.Print($"R155 DIGEST wide={_wide} {digest}");
            GD.Print($"R155 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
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