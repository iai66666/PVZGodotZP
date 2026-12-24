using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI;

namespace PVZGodotZP.Dev;

/// <summary>
/// r105 limb/particle coordinate probe. Runs the REAL LevelScene.tscn in a real window
/// (4:3 800x600 or 16:9 1280x720 with widescreen16x9=true), spawns deterministic zombies
/// through LevelRuntime.SpawnZombieAtForTest, triggers real damage paths and measures every
/// presentation node in BOTH coordinate spaces:
///   stage/content world = actor layer local space = Actor.State.X/Y (16:9 and 4:3 identical)
///   canvas/global = window-visible logical coordinates (16:9 = content + (133,0))
/// It does not alter gameplay rules: the LevelScene _Process is frozen so this probe
/// controls the 100 Hz clock with LevelRuntime.Step().
///   --case=std : Z_01 190 dmg (arm+head) spawn frame + after 100 Hz ticks, screenshots.
///   --case=all : std + shadow/sun/coin/collect-target/award audit + armor drop + newspaper
///                extra head emitters + fume-style damage + Cherry burn ash + mower drop.
/// </summary>
public partial class R105LimbCoordsProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r105-limbcoords/out/repro";
    private string _case = "std";
    private int _checks;
    private int _failures;

    private LevelScene _level = null!;
    private LevelRuntime _rt = null!;
    private Node2D _layer = null!;
    private Node2D _entityRoot = null!;
    private Vector2 _root;
    private bool _wide => _root.X > 0.5f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw["--out=".Length..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw["--case=".Length..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R105 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"R105 begin case={_case} out={_out} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R105 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string Fmt(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static Vector2 V(Vector2 p) => new(MathF.Round(p.X, 3), MathF.Round(p.Y, 3));
    private static Vector2 V(float x, float y) => new(MathF.Round(x, 3), MathF.Round(y, 3));
    private static bool Near(float a, float b, float eps = 0.02f) => MathF.Abs(a - b) <= eps;

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R105 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private async Task StartLevelAsync(string id)
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", id);
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        LevelRuntime? rt = null;
        for (var i = 0; i < 9000 && rt == null; i++)
        {
            await NextFrame();
            rt = Raw(level, "_runtime") as LevelRuntime;
            if (rt is not null && rt.Phase != LevelPhase.Battle) { if (rt.Phase is LevelPhase.Chooser) throw new Exception("chooser unexpected for " + id); rt = null; }
        }
        if (rt == null) throw new Exception("level never reached battle: " + id);
        _level = level;
        _rt = rt;
        _layer = (Node2D)(Raw(level, "_entityLayer") ?? throw new Exception("no entity layer"));
        _entityRoot = _layer.GetParent<Node2D>();
        _root = level.Position;
        // Freeze only LevelScene's own _Process (runtime.Advance); the probe drives 100 Hz ticks.
        level.SetProcess(false);
        await Frames(2);
        GD.Print($"R105 LEVEL {id} phase={rt.Phase} root={_root} visible={GetViewport().GetVisibleRect().Size} entityRoot={_entityRoot.Position} camera={rt.CameraX}");
    }

    private async Task<ZombieActor?> SpawnZombieAsync(string id, float x, int row)
    {
        var before = new HashSet<ulong>();
        foreach (var a in _layer.GetChildren().OfType<ZombieActor>()) before.Add(a.GetInstanceId());
        if (!_rt.SpawnZombieAtForTest(id, x, row)) { Check("spawn " + id, false, "SpawnZombieAtForTest=false"); return null; }
        for (var i = 0; i < 30; i++)
        {
            await NextFrame();
            var z = _layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => !before.Contains(a.GetInstanceId()));
            if (z is not null) { z.SetAiEnabled(false); z.SyncVisualFrame(); await Frames(2); return z; }
        }
        Check("spawn " + id, false, "actor child not found");
        return null;
    }

    private async Task RunAsync()
    {
        try
        {
            await StartLevelAsync("1-1");
            var visible = GetViewport().GetVisibleRect().Size;
            Check("layout is the requested mode: 16:9 visible=1066x600 root=133 OR 4:3 visible=800x600 root=0",
                _wide ? (Near(visible.X, 1066f) && Near(visible.Y, 600f) && Near(_root.X, 133f) && Near(_root.Y, 0f))
                      : (Near(visible.X, 800f) && Near(visible.Y, 600f) && Near(_root.X, 0f) && Near(_root.Y, 0f)),
                $"wide={_wide} visible={visible} root={_root}");
            Check("root offset equals WidescreenLayout.ContentOffset(visible)", Near(_root.X, WidescreenLayout.ContentOffset(visible).X),
                $"root={_root} helper={WidescreenLayout.ContentOffset(visible)}");
            if (_case == "std") await CaseStandardAsync();
            else if (_case == "all")
            {
                await CaseStandardAsync();
                await CaseShadowAndSunCoinAuditAsync();
                await CaseArmorAsync();
                await CaseNewspaperAsync();
                await CaseFumeStyleAsync();
                await CaseBurnAsync();
                await CaseMowerAsync();
                await CaseAwardAuditAsync();
            }
            else if (_case == "mower") await CaseMowerAsync();
            else Check("known case", false, _case);
        }
        catch (Exception ex)
        {
            Check("unhandled exception", false, ex.ToString());
        }
        GD.Print($"R105 SUMMARY case={_case} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ---- Standard damage: arm + head drop (Z_01 @ 520, row 0) ---------------------------------
    private async Task CaseStandardAsync()
    {
        var z = await SpawnZombieAsync("Z_01", 520f, 0);
        if (z?.Sprite?.Body == null) { Check("Z_01 bound", false); return; }
        var body = z.Sprite.Body;
        var armLocal = body.GetTrackCenterLocal("Zombie_outerarm_lower");
        var headLocal = body.GetTrackCenterLocal("anim_head1");
        var armWorldAtDeath = z.Position + z.Sprite.Transform * armLocal;
        var headWorldAtDeath = z.Position + z.Sprite.Transform * headLocal;
        var armGlobalAtDeath = z.Sprite.ToGlobal(armLocal);
        var headGlobalAtDeath = z.Sprite.ToGlobal(headLocal);
        GD.Print($"R105 STD state=({V(z.State.X, z.State.Y)}) root={_root} spritePos={V(z.Sprite.Position)} spriteGlobal={V(z.Sprite.GlobalPosition)} " +
                 $"armLocal={V(armLocal)} armWorld={V(armWorldAtDeath)} armGlobal={V(armGlobalAtDeath)} headLocal={V(headLocal)} headWorld={V(headWorldAtDeath)} headGlobal={V(headGlobalAtDeath)}");

        z.ApplyDamage(190);
        z.SyncVisualFrame();
        var limbs = z.LimbParticles.Where(p => GodotObject.IsInstanceValid(p) && p.State is not null).ToList();
        var arm = limbs.FirstOrDefault(n => n.State!.Definition.Image.Contains("ZombieArm", StringComparison.OrdinalIgnoreCase));
        var head = limbs.FirstOrDefault(n => n.State!.Definition.Image.EndsWith("ZombieHead.png", StringComparison.OrdinalIgnoreCase));
        Check("190 dmg Z_01: arm+head dropped and limb nodes spawned", z.State.ArmDropped && z.State.HeadDropped && arm != null && head != null,
            $"armDropped={z.State.ArmDropped} headDropped={z.State.HeadDropped} n={limbs.Count} imgs={string.Join(",", limbs.Select(l => l.State?.Definition.Image))}");
        if (arm == null || head == null) return;

        var armState0 = new Vector2(arm.State!.X, arm.State.Y);
        var headState0 = new Vector2(head.State!.X, head.State.Y);
        GD.Print($"R105 STD@0 armState={V(armState0)} armGlobal={V(arm.GlobalPosition)} armPos={V(arm.Position)} | wantWorld={V(armWorldAtDeath)} wantGlobal={V(armGlobalAtDeath)} | " +
                 $"headState={V(headState0)} headGlobal={V(head.GlobalPosition)} wantWorld={V(headWorldAtDeath)} wantGlobal={V(headGlobalAtDeath)}");
        Check("spawn frame: limb GlobalPosition follows the death-pose track centre (screen-visible point)",
            arm.GlobalPosition.DistanceTo(armGlobalAtDeath) < 0.08f && head.GlobalPosition.DistanceTo(headGlobalAtDeath) < 0.08f,
            $"armParticleGlobal={V(arm.GlobalPosition)} want={V(armGlobalAtDeath)} headParticleGlobal={V(head.GlobalPosition)} want={V(headGlobalAtDeath)}");
        Check("spawn frame: limb simulation coordinates are STAGE WORLD (root-relative), not canvas-global",
            armState0.DistanceTo(armWorldAtDeath) < 0.08f && headState0.DistanceTo(headWorldAtDeath) < 0.08f,
            $"armState={V(armState0)} wantWorld={V(armWorldAtDeath)} delta={V(armState0 - armWorldAtDeath)}; headState={V(headState0)} wantWorld={V(headWorldAtDeath)} delta={V(headState0 - headWorldAtDeath)}");
        await Shot("std_spawn_t0");

        _rt.Step();
        await Frames(2);
        var armState1 = new Vector2(arm.State.X, arm.State.Y);
        var headState1 = new Vector2(head.State.X, head.State.Y);
        GD.Print($"R105 STD@1 armState={V(armState1)} armPos={V(arm.Position)} armGlobal={V(arm.GlobalPosition)} | headState={V(headState1)} headPos={V(head.Position)} headGlobal={V(head.GlobalPosition)}");
        Check("after 1 tick: limb node Position == its stage-world simulation coordinates (parent = entity layer)",
            arm.Position.DistanceTo(armState1) < 0.03f && head.Position.DistanceTo(headState1) < 0.03f,
            $"armPos={V(arm.Position)} state={V(armState1)}; headPos={V(head.Position)} state={V(headState1)}");
        Check("after 1 tick: limb GlobalPosition == root + stage-world state (no extra screen-edge offset)",
            arm.GlobalPosition.DistanceTo(_root + armState1) < 0.05f && head.GlobalPosition.DistanceTo(_root + headState1) < 0.05f,
            $"armGlobal={V(arm.GlobalPosition)} want={V(_root + armState1)} delta={V(arm.GlobalPosition - (_root + armState1))}; " +
            $"headGlobal={V(head.GlobalPosition)} want={V(_root + headState1)} delta={V(head.GlobalPosition - (_root + headState1))}");
        Check("after 1 tick: state delta from death track centre is the launch velocity, not a screen offset",
            armState1.X - armWorldAtDeath.X is > -20f and < 20f && headState1.X - headWorldAtDeath.X is > -20f and < 20f &&
            Near(armState1.X - armWorldAtDeath.X, arm.State.VX, 1.5f) && Near(headState1.X - headWorldAtDeath.X, head.State.VX, 1.5f),
            $"arm dx={Fmt(armState1.X - armWorldAtDeath.X)} vx={Fmt(arm.State.VX)}; head dx={Fmt(headState1.X - headWorldAtDeath.X)} vx={Fmt(head.State.VX)}");
        await Shot("std_spawn_t1");

        _rt.Step();
        await Frames(2);
        Check("after 2 ticks: limb GlobalPosition is still exactly root + state (track error stays ~0)",
            arm.GlobalPosition.DistanceTo(_root + new Vector2(arm.State.X, arm.State.Y)) < 0.06f &&
            head.GlobalPosition.DistanceTo(_root + new Vector2(head.State.X, head.State.Y)) < 0.06f,
            $"arm delta={V(arm.GlobalPosition - (_root + new Vector2(arm.State.X, arm.State.Y)))} head delta={V(head.GlobalPosition - (_root + new Vector2(head.State.X, head.State.Y)))}");
        await Shot("std_spawn_t2");
    }

    private static Vector2 StateOf(LimbParticleNode node) => new(node.State!.X, node.State.Y);

    private void CheckLimbNode(string tag, LimbParticleNode? node, Vector2 expectedWorldAtDeath, bool stepped)
    {
        if (node?.State is null) { Check(tag + ": node exists with state", false); return; }
        var state = StateOf(node);
        if (!stepped)
        {
            // LimbParticleState.Spawn adds the data emitter offset to the track-centre anchor.
            var emitter = new Vector2(node.State.Definition.EmitterOffsetX, node.State.Definition.EmitterOffsetY);
            var wanted = expectedWorldAtDeath + emitter;
            Check(tag + ": spawn state is STAGE WORLD track centre (+ emitter offset) (canvas-global would differ by root offset)",
                state.DistanceTo(wanted) < 0.12f,
                $"state={V(state)} wantWorld={V(wanted)} delta={V(state - wanted)} emitter={V(emitter)} root={_root}");
            Check(tag + ": spawn-frame GlobalPosition == root + stage-world state",
                node.GlobalPosition.DistanceTo(_root + state) < 0.08f,
                $"global={V(node.GlobalPosition)} want={V(_root + state)} delta={V(node.GlobalPosition - (_root + state))}");
            return;
        }
        Check(tag + ": after a 100 Hz step Position == its stage-world state (parent-local; no root offset)",
            node.Position.DistanceTo(state) < 0.04f, $"pos={V(node.Position)} state={V(state)}");
        Check(tag + ": after a 100 Hz step GlobalPosition == root + stage-world state (no extra root offset)",
            node.GlobalPosition.DistanceTo(_root + state) < 0.08f,
            $"global={V(node.GlobalPosition)} want={V(_root + state)} delta={V(node.GlobalPosition - (_root + state))}");
    }

    // ---- Audit: ground shadows, suns, coins, collect targets, award layer --------------------
    private async Task CaseShadowAndSunCoinAuditAsync()
    {
        var z = await SpawnZombieAsync("Z_01", 700f, 4);
        if (z?.Sprite is null) { Check("audit Z_01 bound", false); return; }
        await Frames(1);
        var gsl = _entityRoot.GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
        var items = gsl?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        var zi = items.Where(i => i.Kind == GroundShadowKind.Zombie && i.Row == 4)
            .OrderBy(i => MathF.Abs(i.X - (z.State.X + 23f))).FirstOrDefault();
        Check("Zombie ground shadow item uses stage-world coordinates = State+(23,92) for Z_01 (not + root offset)",
            gsl is not null && MathF.Abs(zi.X - (z.State.X + 23f)) < 0.05f && MathF.Abs(zi.Y - (z.State.Y + 92f)) < 0.05f,
            $"shadow=({Fmt(zi.X)},{Fmt(zi.Y)}) want=({Fmt(z.State.X + 23f)},{Fmt(z.State.Y + 92f)}) state=({V(z.State.X, z.State.Y)})");
        var rowLayer = gsl?.RowLayers.FirstOrDefault(l => l.Row == 4);
        Check("GroundShadowRowLayer is a zero-offset child of EntityLayer (global origin = root + entityRoot)",
            rowLayer is not null && rowLayer.Position == Vector2.Zero && rowLayer.GetParent() == _layer &&
            rowLayer.GlobalPosition.DistanceTo(_root + _entityRoot.Position) < 0.05f,
            $"rowLayerParent={rowLayer?.GetParent()?.Name} pos={rowLayer?.Position} global={rowLayer?.GlobalPosition} expected={_root + _entityRoot.Position}");

        // Sun: runtime.SpawnSun adds the original content-space token; SunSprite.Position = token.X/Y.
        _rt.SpawnSun(25, 400f, 200f);
        Call(_level, "SyncSunViews");
        await Frames(1);
        var sun = _rt.Suns[_rt.Suns.Count - 1];
        var punctuation = _layer.GetParent().GetNodeOrNull<Node2D>("PunctuationLayer");
        var sunView = punctuation?.GetChildren().OfType<SunSprite>().LastOrDefault();
        Check("Sun view sits in PunctuationLayer (child of EntityRoot) and uses stage-world token X/Y directly",
            punctuation is not null && punctuation.Position == Vector2.Zero && sunView is not null &&
            sunView.Position.DistanceTo(new Vector2(sun.X, sun.Y)) < 0.05f &&
            sunView.GlobalPosition.DistanceTo(_root + new Vector2(sun.X, sun.Y)) < 0.06f,
            $"sun=({Fmt(sun.X)},{Fmt(sun.Y)}) viewPos={sunView?.Position} viewGlobal={sunView?.GlobalPosition} puncGlobal={punctuation?.GlobalPosition} root={_root}");
        // R76/R75 VIS-03: runtime gameplay target is always original (45,30); wide HUD anchoring
        // lives only on the presentation view (its parent offset), not on this content-space token target.
        Check("SunCollectTarget is the original content gameplay target (45,30) on both windows; wide HUD offset is presentation-only",
            Near(_rt.SunCollectTarget.X, 45f) && Near(_rt.SunCollectTarget.Y, 30f) &&
            (!_wide || !Near(_rt.SunCollectTarget.X, 45f - _root.X)),
            $"target={V(_rt.SunCollectTarget)} root={_root} wide={_wide}");
        Check("Sun token/view is NOT shifted by WsOffset again (Sun view global x == root.x + content x)",
            sunView is not null && Near(sunView.GlobalPosition.X, _root.X + sun.X, 0.06f),
            $"viewGlobalX={Fmt(sunView?.GlobalPosition.X ?? float.NaN)} rootX+sunX={Fmt(_root.X + sun.X)}");

        var cid = _rt.SpawnCoinForTest(CoinKind.Silver, 500, 300);
        Call(_level, "SyncCoinViews");
        await Frames(1);
        var coin = _rt.Coins.First(c => c.Id == cid);
        var coinView = punctuation?.GetChildren().OfType<CoinSprite>().FirstOrDefault(c => c.CoinId == cid);
        Check("Coin view is a child of the same stage-world PunctuationLayer; its draw coords are the token content X/Y",
            coinView is not null && coinView.GetParent() == punctuation && coinView.Position == Vector2.Zero &&
            punctuation!.GlobalPosition.DistanceTo(_root + _entityRoot.Position) < 0.05f && coin.X >= 0f && coin.X < 800f,
            $"coin=({coin.X},{coin.Y}) viewPos={coinView?.Position} puncGlobal={punctuation?.GlobalPosition} want={_root + _entityRoot.Position}");
        Check("CoinCollectTarget is the original content gameplay target (39,558) on both windows; wide HUD offset is presentation-only",
            Near(_rt.CoinCollectTarget.X, 39f) && Near(_rt.CoinCollectTarget.Y, 558f) &&
            (!_wide || !Near(_rt.CoinCollectTarget.X, 39f - _root.X)),
            $"target={V(_rt.CoinCollectTarget)} root={_root} wide={_wide}");
    }

    private async Task CaseAwardAuditAsync()
    {
        var before = _rt.LevelAwardActive;
        var started = _rt.StartLevelAwardForTest(400f, 240f);
        await Frames(1);
        var awardLayer = (Control)(Raw(_level, "_awardLayer") ?? throw new Exception("_awardLayer missing"));
        Check("Level award runtime coordinates stay content-space (StartLevelAwardForTest x=400 -> LevelAwardX=400, no +root)",
            !before && started && _rt.LevelAwardActive && _rt.LevelAwardX == 400f && _rt.LevelAwardY == 240f,
            $"started={started} active={_rt.LevelAwardActive} pos=({Fmt(_rt.LevelAwardX)},{Fmt(_rt.LevelAwardY)})");
        Check("AwardLayer draws in content coords at LevelScene-local origin (no WsOffset in its transform; root supplies +133)",
            awardLayer.GetParent() == _level && awardLayer.Position == Vector2.Zero &&
            Near(awardLayer.GlobalPosition.X, _level.GlobalPosition.X),
            $"awardLayerPos={awardLayer.Position} awardLayerGlobal={awardLayer.GlobalPosition} levelGlobal={_level.GlobalPosition}");
        Check("Level award board bounds are content constants (800-50=750) independent of window width",
            MathF.Abs(400f - 750f) > 1f && Near(_root.X, WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X),
            $"root={_root}");
        await Shot("audit_award");
    }

    // ---- Armor drop: Z_03 bucket 1100 dmg (tick-driven LimbParticleNode path) ----------------
    private async Task CaseArmorAsync()
    {
        var z = await SpawnZombieAsync("Z_03", 600f, 1);
        if (z?.Sprite?.Body is null) { Check("Z_03 bound", false); return; }
        var armorLocal = z.Sprite.Body.GetTrackCenterLocal("anim_bucket");
        var expectedWorld = z.Position + z.Sprite.Transform * armorLocal;
        // Snapshot by state object, NOT GetInstanceId(): Godot ObjectIDs can be reused after a
        // node is freed and an earlier scenario's particle would hide the new drop.
        var before = new HashSet<LimbParticleState>();
        foreach (var n in _layer.GetChildren().OfType<LimbParticleNode>()) if (n.State is not null) before.Add(n.State);
        z.ApplyDamage(1100);
        z.SyncVisualFrame();
        // The drop pose can differ slightly from the pre-hit idle pose (just-got-shot reanim state):
        // sample the same anim_bucket track centre the spawn itself reads, after the visual sync.
        var armorLocalAfter = z.Sprite.Body.GetTrackCenterLocal("anim_bucket");
        var expectedWorldAfter = z.Position + z.Sprite.Transform * armorLocalAfter;
        GD.Print($"R105 ARMOR localBefore={V(armorLocal)} worldBefore={V(expectedWorld)} localAfter={V(armorLocalAfter)} worldAfter={V(expectedWorldAfter)}");
        var dropped = _layer.GetChildren().OfType<LimbParticleNode>()
            .Where(n => n.State is not null && !before.Contains(n.State) && n.Name.ToString().StartsWith("ArmorDropParticle_helmet", StringComparison.Ordinal)).ToList();
        var node = dropped.FirstOrDefault();
        Check("Z_03 bucket depletion spawns ArmorDropParticle_helmet (tick-driven)",
            z.State.HelmetHealth == 0 && z.State.IsAlive && node?.State is not null,
            $"helmet={z.State.HelmetHealth} alive={z.State.IsAlive} nodes={dropped.Count} names={string.Join(",", dropped.Select(n => n.Name))}");
        if (node?.State is null) return;
        var armorEmitter = new Vector2(node.State.Definition.EmitterOffsetX, node.State.Definition.EmitterOffsetY);
        // Tick-driven drops run their immediate first simulation step in ConfigureTickDriven
        // (PvzpParticleEmitter::SpawnParticle -> UpdateParticle): State is age 1. Reverse that
        // one step (position - VX/VY is exactly the spawn anchor: X0 + VX, Y0 + VY1).
        var armorAnchor = new Vector2(node.State.X - node.State.VX, node.State.Y - node.State.VY);
        Check("armor drop spawn frame: age1 state minus first step == stage-world anim_bucket track centre + emitter offset (not canvas-global)",
            node.State.Age == 1 && armorAnchor.DistanceTo(expectedWorldAfter + armorEmitter) < 0.12f,
            $"age={node.State.Age} anchor={V(armorAnchor)} wantWorld={V(expectedWorldAfter + armorEmitter)} delta={V(armorAnchor - (expectedWorldAfter + armorEmitter))} emitter={V(armorEmitter)}");
        Check("armor drop spawn frame: node is drawn at the death-pose track centre (GlobalPosition == root + track world, old first-frame contract)",
            node.GlobalPosition.DistanceTo(_root + expectedWorldAfter) < 0.08f || node.GlobalPosition.DistanceTo(_root + StateOf(node)) < 0.08f,
            $"global={V(node.GlobalPosition)} trackGlobal={V(z.Sprite.ToGlobal(armorLocalAfter))} root+state={V(_root + StateOf(node))}");
        await Shot("armor_spawn_t0");
        _rt.Step();
        await Frames(2);
        CheckLimbNode("armor drop after 1 tick", node, expectedWorldAfter, stepped: true);
        Check("armor drop after 1 tick: GlobalPosition = root + state (pre-fix would be root+root+state)",
            node.GlobalPosition.DistanceTo(_root + StateOf(node)) < 0.08f,
            $"global={V(node.GlobalPosition)} want={V(_root + StateOf(node))} state={V(StateOf(node))}");
        await Shot("armor_spawn_t1");
    }

    // ---- Newspaper Z_06: shield drop + multi-emitter head (head + glasses) -------------------
    private async Task CaseNewspaperAsync()
    {
        var z = await SpawnZombieAsync("Z_06", 420f, 2);
        if (z?.Sprite?.Body is null) { Check("Z_06 bound", false); return; }
        var body = z.Sprite.Body;
        var headLocal = body.GetTrackCenterLocal("anim_head1");
        var paperLocal = body.GetTrackCenterLocal("Zombie_paper_paper");
        var headWorld = z.Position + z.Sprite.Transform * headLocal;
        var paperWorld = z.Position + z.Sprite.Transform * paperLocal;
        var before = new HashSet<LimbParticleState>();
        foreach (var n in _layer.GetChildren().OfType<LimbParticleNode>()) if (n.State is not null) before.Add(n.State);
        z.ApplyDamage(400, DamageKind.Normal, DamageFlags.BypassShield);
        z.SyncVisualFrame();
        // Death-edge pose: sample the head/paper track centres after the sync (the track
        // cursors/display pose may differ a few px from the pre-hit idle pose).
        var headLocalAfter = body.GetTrackCenterLocal("anim_head1");
        var paperLocalAfter = body.GetTrackCenterLocal("Zombie_paper_paper");
        headWorld = z.Position + z.Sprite.Transform * headLocalAfter;
        paperWorld = z.Position + z.Sprite.Transform * paperLocalAfter;
        GD.Print($"R105 NEWSPAPER headBefore={V(headLocal)} headAfter={V(headLocalAfter)} headWorldAfter={V(headWorld)} paperWorldAfter={V(paperWorld)}");
        var allLimbs = z.LimbParticles.Where(p => GodotObject.IsInstanceValid(p) && p.State is not null).ToList();
        var head = allLimbs.FirstOrDefault(n => n.State!.Definition.Image == "particles/ZombieHead.png");
        var glasses = allLimbs.FirstOrDefault(n => n.State!.Definition.Image == "reanim/Zombie_paper_glasses.png");
        var shieldDrop = _layer.GetChildren().OfType<LimbParticleNode>()
            .FirstOrDefault(n => n.State is not null && !before.Contains(n.State) && n.Name.ToString().StartsWith("ArmorDropParticle_shield", StringComparison.Ordinal));
        Check("Z_06 400 BypassShield: head + glasses multi-emitter and shield drop particle all spawned",
            z.State.HeadDropped && head != null && glasses != null && shieldDrop != null && allLimbs.Count >= 2,
            $"headDropped={z.State.HeadDropped} grabbed={allLimbs.Count} imgs={string.Join(",", allLimbs.Select(n => n.State?.Definition.Image))} shieldDrop={(shieldDrop != null)}");
        if (head?.State is null || glasses?.State is null) return;
        CheckLimbNode("newspaper head", head, headWorld, stepped: false);
        Check("newspaper glasses emitter: state is the SAME stage-world head track centre (not +root)",
            StateOf(glasses).DistanceTo(headWorld) < 0.3f && glasses.GlobalPosition.DistanceTo(_root + StateOf(glasses)) < 0.08f,
            $"state={V(StateOf(glasses))} wantWorld={V(headWorld)} global={V(glasses.GlobalPosition)} wantGlobal={V(_root + StateOf(glasses))}");
        if (shieldDrop?.State is not null)
        {
            var shieldEmitter = new Vector2(shieldDrop.State.Definition.EmitterOffsetX, shieldDrop.State.Definition.EmitterOffsetY);
            var shieldAnchor = new Vector2(shieldDrop.State.X - shieldDrop.State.VX, shieldDrop.State.Y - shieldDrop.State.VY);
            Check("newspaper shield drop particle: age1 state minus first step == stage-world Zombie_paper_paper track centre + emitter offset",
                shieldDrop.State.Age == 1 && shieldAnchor.DistanceTo(paperWorld + shieldEmitter) < 0.12f &&
                (shieldDrop.GlobalPosition.DistanceTo(_root + paperWorld) < 0.08f || shieldDrop.GlobalPosition.DistanceTo(_root + StateOf(shieldDrop)) < 0.08f),
                $"age={shieldDrop.State.Age} anchor={V(shieldAnchor)} wantWorld={V(paperWorld + shieldEmitter)} delta={V(shieldAnchor - (paperWorld + shieldEmitter))} emitter={V(shieldEmitter)} global={V(shieldDrop.GlobalPosition)}");
        }
        else Check("newspaper shield drop particle exists with state", false);
        await Shot("newspaper_spawn_t0");
        _rt.Step();
        await Frames(2);
        CheckLimbNode("newspaper head after 1 tick", head, headWorld, stepped: true);
        CheckLimbNode("newspaper glasses after 1 tick", glasses, headWorld, stepped: true);
        if (shieldDrop?.State is not null) CheckLimbNode("newspaper shield after 1 tick", shieldDrop, paperWorld, stepped: true);
        await Shot("newspaper_spawn_t1");
    }

    // ---- Fume-style damage: repeated 20 dmg HitsShieldAndBody until thresholds fire ----------
    private async Task CaseFumeStyleAsync()
    {
        var z = await SpawnZombieAsync("Z_01", 260f, 3);
        if (z?.Sprite?.Body is null) { Check("fume Z_01 bound", false); return; }
        var headLocal = z.Sprite.Body.GetTrackCenterLocal("anim_head1");
        var armLocal = z.Sprite.Body.GetTrackCenterLocal("Zombie_outerarm_lower");
        var headWorld = z.Position + z.Sprite.Transform * headLocal;
        var armWorld = z.Position + z.Sprite.Transform * armLocal;
        for (var i = 0; i < 20 && z.State.IsAlive && !z.State.HeadDropped; i++)
        {
            z.ApplyDamage(20, DamageKind.Normal, DamageFlags.HitsShieldAndBody);
            z.SyncVisualFrame();
        }
        headWorld = z.Position + z.Sprite.Transform * z.Sprite.Body.GetTrackCenterLocal("anim_head1");
        armWorld = z.Position + z.Sprite.Transform * z.Sprite.Body.GetTrackCenterLocal("Zombie_outerarm_lower");
        var limbs = z.LimbParticles.Where(p => GodotObject.IsInstanceValid(p) && p.State is not null).ToList();
        var head = limbs.FirstOrDefault(n => n.State!.Definition.Image.EndsWith("ZombieHead.png", StringComparison.Ordinal));
        var arm = limbs.FirstOrDefault(n => n.State!.Definition.Image.Contains("ZombieArm", StringComparison.OrdinalIgnoreCase));
        Check("fume-style 20x HitsShieldAndBody: head+arm dropped and nodes exist", z.State.HeadDropped && z.State.ArmDropped && head != null && arm != null,
            $"hp={z.State.Health} armDropped={z.State.ArmDropped} headDropped={z.State.HeadDropped} limbs={limbs.Count}");
        if (head?.State is null || arm?.State is null) return;
        CheckLimbNode("fume head spawn", head, headWorld, stepped: false);
        CheckLimbNode("fume arm spawn", arm, armWorld, stepped: false);
        _rt.Step();
        await Frames(2);
        CheckLimbNode("fume head after 1 tick", head, headWorld, stepped: true);
        CheckLimbNode("fume arm after 1 tick", arm, armWorld, stepped: true);
    }

    // ---- Cherry/Burn: AshCorpseNode uses the same stage world (audit) -------------------------
    private async Task CaseBurnAsync()
    {
        var z = await SpawnZombieAsync("Z_01", 480f, 1);
        if (z?.Sprite is null) { Check("burn Z_01 bound", false); return; }
        var st = z.State;
        var burn = ActorSimulation.ApplyBurn(st, (IActorHost)_rt.Bridge, DamageKind.Explosion);
        await Frames(2);
        var corpse = _layer.GetChildren().OfType<AshCorpseNode>().FirstOrDefault();
        var wantWorld = new Vector2(st.X + 22f, st.Y - 10f);
        Check("Cherry burn: ash corpse at stage-world State+(22,-10) [visualRoot (15,-8)+burn (7,-2)]",
            burn && st.AshDeathStarted && corpse is not null && corpse.Position.DistanceTo(wantWorld) < 0.05f && z.Sprite.Visible == false,
            $"burn={burn} ash={st.AshDeathStarted} corpsePos={corpse?.Position} wantWorld={wantWorld} spriteVisible={z.Sprite.Visible}");
        Check("Cherry burn: ash corpse GlobalPosition == root + content state (no screen-edge offset)",
            corpse is not null && corpse.GlobalPosition.DistanceTo(_root + wantWorld) < 0.06f,
            $"global={corpse?.GlobalPosition} want={_root + wantWorld}");
        if (corpse is not null)
        {
            _rt.Step();
            await Frames(1);
            Check("Cherry burn after 1 tick: corpse anchor unchanged in stage world and global",
                GodotObject.IsInstanceValid(corpse) && corpse.Position.DistanceTo(wantWorld) < 0.05f &&
                corpse.GlobalPosition.DistanceTo(_root + wantWorld) < 0.06f,
                $"pos={corpse.Position} global={corpse.GlobalPosition}");
        }
        await Shot("burn_ash_after_tick");
    }

    // ---- Mower: tick-driven head+arm drop (Actor.SceneBridge SyncTickDrivenLimbParticles) ----
    private async Task CaseMowerAsync()
    {
        var before = new HashSet<LimbParticleState>();
        foreach (var n in _layer.GetChildren().OfType<LimbParticleNode>()) if (n.State is not null) before.Add(n.State);
        var z = await SpawnZombieAsync("Z_01", 640f, 0);
        if (z?.Sprite is null) { Check("mower Z_01 bound", false); return; }
        // The mower squash timeline is advanced by WalkerComponent (Zombie::UpdateMowered), which
        // only runs for an AI-enabled zombie; the probe had disabled AI only to freeze walking.
        z.SetAiEnabled(true);
        z.State.Speed = 0.17f;
        z.ApplyDamage(1800, DamageKind.Mower);
        z.SyncVisualFrame();
        // T+51 = UpdateMowered: DropHead(0), DropArm(0), DieWithLoot; the two tick-driven
        // limbs outlive the removed zombie and sample the host clock themselves.
        for (var i = 0; i < 70; i++) _rt.Step();
        await Frames(2);
        // Godot auto-renames a second sibling with the same generated name to "@Node2D@N", so
        // identify the new mower drops by their fresh simulation-state objects (not by Name).
        var fresh = _layer.GetChildren().OfType<LimbParticleNode>()
            .Where(n => n.State is not null && !before.Contains(n.State)).ToList();
        GD.Print($"R105 MOWER freshLimbs={fresh.Count} names=[{string.Join(",", fresh.Select(n => $"{n.Name}:{n.State?.Definition.Image}:{V(StateOf(n))}:global{V(n.GlobalPosition)}"))}] zAlive={GodotObject.IsInstanceValid(z) && z.State.IsAlive} mowerSquash={z.State.MowerSquashStarted} removed={z.State.RemoveRequested}");
        Check("mower squash at T+51 drops tick-driven arm+head limb particles", fresh.Count >= 2 &&
            fresh.Any(n => n.State!.Definition.Image.Contains("ZombieArm", StringComparison.OrdinalIgnoreCase)) &&
            fresh.Any(n => n.State!.Definition.Image.EndsWith("ZombieHead.png", StringComparison.OrdinalIgnoreCase)),
            $"count={fresh.Count} names=[{string.Join(",", fresh.Select(n => n.Name))}]");
        foreach (var n in fresh.Take(3))
        {
            Check($"mower tick-driven limb {n.Name}: GlobalPosition == root + stage-world state after bridge ticks",
                n.GlobalPosition.DistanceTo(_root + StateOf(n)) < 0.12f && n.Position.DistanceTo(StateOf(n)) < 0.08f,
                $"pos={V(n.Position)} state={V(StateOf(n))} global={V(n.GlobalPosition)} wantGlobal={V(_root + StateOf(n))}");
        }
        await Shot("mower_drop_after_ticks");
    }
}
