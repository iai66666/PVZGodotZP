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
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r52 Chomper real-LevelScene probe. Boots the actual LevelScene 1-8 with a temp profile,
/// confirms the common SeedChooser with WALL_NUT + CHOMPER, plants them via LevelRuntime.TryPlant
/// (real ActorSceneBridge/PlantActor/ZombieActor + level HUD/lawn), spawns a Z_01 through
/// LevelRuntime.SpawnZombieAtForTest and advances the real 100 Hz runtime.Step() loop.
/// It reproduces: Chomper col1 behind Wall-nut col2; Z_01 stops in its eat pose at
/// X≈Wall-nut.X+60 (≈Chomper.X+140), outside the old rangeX=[mX,mX+100] window but inside
/// local 1.0.0.1051 FindTargetZombie's mIsEating aExtraRange=60 test; the Chomper must bite
/// and swallow at countdown 0, without damaging the Wall-nut itself.
/// Also captures real-runtime shadow-on/off frames at the level body origin for pixel evidence.
/// Run: Godot --headless --path . res://src/Dev/ChomperR52Probe.tscn -- --out=work/chomper-r52
///      Godot --path . --resolution 800x600 --fixed-fps 60 res://src/Dev/ChomperR52Probe.tscn -- --out=work/chomper-r52
/// </summary>
public partial class ChomperR52Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo ActorsField =
        typeof(ActorSceneBridge).GetField("_actors", Flags) ?? throw new InvalidOperationException("_actors missing");
    private string _outDir = "work/chomper-r52";
    private string _profileDir = "work/chomper-r52/profiles";
    private int _checks;
    private int _failures;
    private bool _chooserConfirmed;
    private readonly List<string> _metrics = new();

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw["--out=".Length..];
            else if (raw.StartsWith("--profiles=", StringComparison.Ordinal)) _profileDir = raw["--profiles=".Length..];
        }
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        var headless = DisplayServer.GetName() == "headless";
        GD.Print($"CHOM52 ready out={_outDir} headless={headless}");
        _ = RunAsync();
    }

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task CaptureAsync(string fileName, LevelRuntime runtime)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { Check("capture " + fileName + " image", false); return; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        GD.Print($"CHOM52 SHOT {fileName} err={error} battleTick={runtime.BattleTick}");
        _metrics.Add($"SHOT {fileName} err={error} battleTick={runtime.BattleTick}");
    }

    private void Check(string name, bool condition, string detail = "")
    {
        _checks++;
        if (!condition) _failures++;
        var line = $"CHOM52 {(condition ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!condition) GD.PrintErr(line);
        _metrics.Add(line);
    }

    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

    private string WriteProfile(string fileName)
    {
        var path = Path.Combine(AbsolutePath(_profileDir), fileName + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "ChomperR52",
            ["Language"] = "en",
            ["Level"] = 8,
            ["Unlocks"] = new[] { "WALL_NUT", "CHOMPER" },
            ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootAsync()
    {
        var profile = WriteProfile("chomper52-1-8");
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, "1-8");
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime")
                      ?? throw new InvalidOperationException("LevelScene._runtime missing");
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 3600)
        {
            if (runtime.Phase == LevelPhase.Chooser && !_chooserConfirmed)
            {
                _chooserConfirmed = true;
                // The real common chooser confirmation entry point (same as Let's Rock).
                runtime.ConfirmChooser(new[] { "WALL_NUT", "CHOMPER" });
                GD.Print($"CHOM52 chooser confirmed cards=[{string.Join(",", runtime.ChooserSelected)}] phase={runtime.Phase}");
            }
            await NextFrames(1);
        }
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level 1-8 never reached Battle (phase={runtime.Phase} frames={guard})");
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        GD.Print($"CHOM52 BOOT level=1-8 phase={runtime.Phase} tick={runtime.Tick} battleTick={runtime.BattleTick} " +
                 $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}]");
        return (level, runtime);
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle)
    {
        if (ActorsField.GetValue(bridge) is IDictionary dict && dict[handle] is Actor actor)
            return actor;
        return null;
    }

    private async Task RunAsync()
    {
        LevelScene? level = null;
        try
        {
            (level, var runtime) = await BootAsync();
            var bridge = (ActorSceneBridge)runtime.Bridge;
            var combat = (IActorCombatBridge)runtime.Bridge;
            // Keep natural wave/sky RNG from interfering with this deterministic tick loop.
            SetField(runtime, "_waveCountdown", 999999);
            SetField(runtime, "_skySunCountdown", 999999);
            SetField(runtime, "_battleSun", 5000);
            var wallSlot = -1; var chompSlot = -1;
            for (var i = 0; i < runtime.BattleCards.Count; i++)
            {
                if (runtime.BattleCards[i].CardId == "WALL_NUT") wallSlot = i;
                if (runtime.BattleCards[i].CardId == "CHOMPER") chompSlot = i;
            }
            Check("real 1-8 SeedChooser->Battle bank has WALL_NUT and CHOMPER",
                wallSlot >= 0 && chompSlot >= 0 && runtime.Phase == LevelPhase.Battle,
                $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}] wallSlot={wallSlot} chompSlot={chompSlot}");
            var wallPlanted = runtime.TryPlant(wallSlot, 2, 2);
            var chompPlanted = runtime.TryPlant(chompSlot, 1, 2);
            Check("LevelRuntime.TryPlant succeeds: Wall-nut col2 row2, Chomper col1 row2", wallPlanted && chompPlanted,
                $"wall={wallPlanted} chomp={chompPlanted} plantsPlaced={runtime.PlantsPlaced} sun={runtime.Sun}");
            var snaps = combat.SnapshotActors();
            var wallSnap = snaps.FirstOrDefault(s => s.IsPlant && s.ActorId == "P_04" && s.Row == 2);
            var chompSnap = snaps.FirstOrDefault(s => s.IsPlant && s.ActorId == "P_07" && s.Row == 2);
            // r60: the live plant root is original mY = GridToPixelY(row 2) = 280; the old -3
            // visual offset is gone (same contract already checked at line ~203 for P_07).
            Check("real bridge actors exist: P_04 Wall-nut at (200,280), P_07 Chomper at (120,280)",
                wallSnap.Handle != 0 && chompSnap.Handle != 0 && Near(wallSnap.X, 200f) && Near(wallSnap.Y, 280f) &&
                Near(chompSnap.X, 120f) && Near(chompSnap.Y, 280f) && wallSnap.Health == 4000 && chompSnap.Health == 300,
                $"wall=({wallSnap.X},{wallSnap.Y}) hp={wallSnap.Health} chomp=({chompSnap.X},{chompSnap.Y}) hp={chompSnap.Health}");
            var wallHandle = wallSnap.Handle; var chompHandle = chompSnap.Handle;
            var chompState = bridge.TryGetActorState(chompHandle)!;
            var wallState = bridge.TryGetActorState(wallHandle)!;
            var chompActor = (PlantActor)ActorNodeFor(bridge, chompHandle)!;
            var wallActor = (PlantActor)ActorNodeFor(bridge, wallHandle)!;
            var shadow = chompActor.Sprite!.GetNodeOrNull<ActorShadow>("Shadow");
            var body = chompActor.Sprite.Body!;
            // Let the planting dirt particles finish before shadow-on/off pixel capture (tick-driven).
            for (var i = 0; i < 45; i++) runtime.Step();
            await NextFrames(1);
            var chompGlobal = chompActor.GlobalPosition;
            var chompSpriteGlobal = chompActor.Sprite.GlobalPosition;
            var shadowLocal = shadow?.Position ?? new Vector2(9999, 9999);
            var shadowGlobal = shadow?.GetGlobalTransform().Origin ?? new Vector2(9999, 9999);
            Check("P_07 real actor root=(120,280)=original mY=rowY (r60); Sprite local=(0,0) (height offset 0) so body/shadow share the root",
                chompGlobal.DistanceTo(new Vector2(120f, 280f)) < 0.01f &&
                chompActor.Sprite.Position.DistanceTo(Vector2.Zero) < 0.01f &&
                chompSpriteGlobal.DistanceTo(chompGlobal) < 0.01f,
                $"root={chompGlobal} spriteGlobal={chompSpriteGlobal} spriteLocal={chompActor.Sprite.Position}");
            Check("P_07 shadow: real ActorShadow child exists, visible, 86x36 plantshadow, drawn before Body, z=0",
                shadow is not null && shadow.Visible && shadow.Texture is not null &&
                shadow.Texture.GetWidth() == 86 && shadow.Texture.GetHeight() == 36 &&
                shadow.GetIndex() < body.GetIndex() && shadow.ZIndex == 0 &&
                chompActor.ZIndex == chompState.Row * 10,
                $"idx={(shadow is null ? -1 : shadow.GetIndex())} bodyIdx={body.GetIndex()} shadowZ={(shadow?.ZIndex ?? -99)} actorZ={chompActor.ZIndex}");
            Check("P_07 shadow actor-local source parameter=(-21,57), effective global scale=(1,1), world top-left=(mX-21,rowY+57)=(99,337)",
                shadow is not null && Near(shadowLocal.X, -21f) && Near(shadowLocal.Y, 57f) &&
                Near(shadowGlobal.X, 99f) && Near(shadowGlobal.Y, 337f) &&
                Near(shadow!.GlobalScale.X, 1f) && Near(shadow.GlobalScale.Y, 1f),
                $"local={shadowLocal} global={shadowGlobal} globalScale={shadow?.GlobalScale}");
            Check("P_07 static source contract: r60 Plant::DrawShadow seed6 parameter(-21,+57) relative to original mY=rowY; no +3 origin correction",
                Near(shadowLocal.X, -21f) && Near(shadowLocal.Y, 57f) && chompState.Definition.Reanim is { } vis &&
                Near(vis.OffsetX, 0f) && Near(vis.OffsetY, 0f) && Near(vis.ScaleX, 1f) && Near(vis.ScaleY, 1f));
            if (shadow is not null)
            {
                // Actor._Process -> SyncVisualFrame -> Sprite.SetShadowVisible(State.IsAlive) runs
                // every rendered frame and would undo the manual toggle; freeze that presentation
                // sync for the two consecutive captures (all other runtime ticks are already paused).
                chompActor.SetAnimationsFrozen(true);
                await CaptureAsync("shadow_on.png", runtime);
                shadow.Visible = false;
                await NextFrames(1);
                await CaptureAsync("shadow_off.png", runtime);
                shadow.Visible = true;
                await NextFrames(1);
                await CaptureAsync("shadow_on_again.png", runtime);
                chompActor.SetAnimationsFrozen(false);
                Check("shadow toggled back visible after on/off/on capture", shadow.Visible);
            }
            // Main scenario: Wall-nut in front of Chomper, Z_01 walks in and starts eating the nut.
            var spawned = runtime.SpawnZombieAtForTest("Z_01", 300f, 2);
            await NextFrames(1);
            var zSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.Row == 2);
            Check("SpawnZombieAtForTest Z_01 x=300 row2 yields a real ZombieActor", spawned && zSnap.Handle != 0 && zSnap.IsAlive,
                $"spawned={spawned} handle={zSnap.Handle} x={zSnap.X} y={zSnap.Y}");
            var zHandle = zSnap.Handle;
            var nutHealthStart = wallState.Health;
            var firstEatingStep = -1; var acquiredStep = -1; var biteStartX = 0f; var firstEatingX = 0f;
            var acquiredWhileAttacking = false; var acquiredNutHealth = -1; var tailSteps = 0;
            var stayedReadyWhileWalking = true; var stoppedAtX = 0f; var stoppedTick = -1;
            for (var i = 1; i <= 700; i++)
            {
                runtime.Step();
                var zs = bridge.TryGetActorState(zHandle);
                var cs = bridge.TryGetActorState(chompHandle);
                if (zs is null || cs is null || !zs.IsAlive) break;
                if (zs.Phase == ActorPhase.Attacking && firstEatingStep < 0)
                {
                    firstEatingStep = i; firstEatingX = zs.X;
                    GD.Print($"CHOM52 EVENT first eating i={i} tick={runtime.BattleTick} zx={zs.X:F2} dx={zs.X - cs.X:F2} nutHp={wallState.Health}");
                }
                if (zs.Phase != ActorPhase.Attacking && cs.State == MeleeConsumeComponent.StateReady)
                {
                    tailSteps++;
                    // Old READY window [mX, mX+100] must not have accepted any pre-eating tick.
                    if (zs.X >= cs.X && zs.X - cs.X <= 100f) stayedReadyWhileWalking = false;
                }
                if (zs.Phase == ActorPhase.Attacking && stoppedTick < 0 && firstEatingStep >= 0 && i >= firstEatingStep + 2)
                {
                    stoppedTick = i; stoppedAtX = zs.X;
                }
                if (cs.State == MeleeConsumeComponent.StateBiting)
                {
                    acquiredStep = i; biteStartX = zs.X; acquiredWhileAttacking = zs.Phase == ActorPhase.Attacking;
                    acquiredNutHealth = wallState.Health;
                    GD.Print($"CHOM52 EVENT acquire i={i} tick={runtime.BattleTick} zx={zs.X:F2} dx={zs.X - cs.X:F2} " +
                             $"zPhase={zs.Phase} target={cs.TargetHandle} timer={cs.StateTimer} nutHp={wallState.Health}");
                    break;
                }
            }
            Check("Z_01 walks in and enters original Attacking/eating pose at the Wall-nut", firstEatingStep > 0,
                $"firstEatingStep={firstEatingStep} zx={firstEatingX:F2} dx={firstEatingX - 120f:F2} nutHp={wallState.Health}");
            Check("Before acquiring, Chomper stayed READY through all walking ticks (never used the old +100 X window)",
                stayedReadyWhileWalking && tailSteps > 0, $"walkingTicks={tailSteps}");
            Check("Chomper acquires in READY exactly because target IsEating: Z_01 X-ChomperX > 100 (old rangeX blind spot)",
                acquiredStep >= firstEatingStep && firstEatingStep > 0 && acquiredWhileAttacking &&
                biteStartX - 120f > 100f,
                $"acquiredStep={acquiredStep} firstEatingStep={firstEatingStep} biteStartX={biteStartX:F2} dx={biteStartX - 120f:F2} nutHpAtAcquire={acquiredNutHealth}");
            Check("Acquired while Wall-nut is alive (undamaged at the first eat tick); target handle is the zombie, not a plant",
                acquiredStep > 0 && chompState.TargetHandle == zHandle && wallState.IsAlive && wallState.Health > 0 &&
                acquiredNutHealth > 0 && acquiredNutHealth <= nutHealthStart,
                $"target={chompState.TargetHandle} z={zHandle} nutHp={wallState.Health}/{nutHealthStart} atAcquire={acquiredNutHealth}");
            Check("Acquisition overlap is in [-60,0): original aExtraRange=60 needed; rect=[200,240], zombie body starts zX+36",
                acquiredStep > 0 && MeleeTargetRules.HorizontalOverlap(200f, 240f, biteStartX) < 0f &&
                MeleeTargetRules.IsInRange(200f, 240f, biteStartX, 60f) &&
                !MeleeTargetRules.IsInRange(200f, 240f, biteStartX, 0f),
                $"zX={biteStartX:F2} overlap={MeleeTargetRules.HorizontalOverlap(200f, 240f, biteStartX):F2}");
            Check("Chomper enters BITING state 1 timer=70 with anim_bite body playing", chompState.State == MeleeConsumeComponent.StateBiting &&
                chompState.StateTimer == 70 && chompActor.Sprite.Body?.CurrentAnimation?.Name == "anim_bite",
                $"state={chompState.State} timer={chompState.StateTimer} anim={chompActor.Sprite.Body?.CurrentAnimation?.Name}");
            await CaptureAsync("wallnut_acquire.png", runtime);
            var biteFrames = 0;
            for (var k = 1; k <= 70; k++)
            {
                runtime.Step();
                var biteBody = chompActor.Sprite.Body;
                if (k == 35)
                {
                    Check("Mid wind-up (35/70): still BITING, anim_bite continues, Z_01 still eating Wall-nut",
                        chompState.State == MeleeConsumeComponent.StateBiting &&
                        biteBody?.CurrentAnimation?.Name == "anim_bite" &&
                        bridge.TryGetActorState(zHandle) is { IsAlive: true } zmid && zmid.Phase == ActorPhase.Attacking &&
                        wallState.IsAlive && wallState.Health < nutHealthStart,
                        $"timer={chompState.StateTimer} zAlive={bridge.TryGetActorState(zHandle)?.IsAlive} nutHp={wallState.Health}/{nutHealthStart}");
                    await CaptureAsync("wallnut_biting.png", runtime);
                }
                biteFrames++;
            }
            var afterZ = bridge.TryGetActorState(zHandle);
            var afterSnap = combat.SnapshotActors();
            var nutHealthAtCommit = wallState.Health;
            Check("At countdown 0 (70 ticks after acquisition) Z_01 was swallowed; Chomper holds StateBiting timer=35 (0xB), target cleared",
                chompState.State == MeleeConsumeComponent.StateBiting && chompState.StateTimer == 35 &&
                chompState.TargetHandle == 0 &&
                (afterZ is null || (!afterZ.IsAlive && afterZ.RemoveRequested && afterZ.ImmediateBodyRemoval)),
                $"state={chompState.State} timer={chompState.StateTimer} target={chompState.TargetHandle} afterZ={(afterZ is null ? "removed" : "alive=" + afterZ.IsAlive + " remove=" + afterZ.RemoveRequested + " immediate=" + afterZ.ImmediateBodyRemoval)}");
            Check("Wall-nut survived: alive, took eating damage during wind-up, still at (200,280); Chomper HP still 300",
                wallState.IsAlive && nutHealthAtCommit < nutHealthStart && nutHealthAtCommit > 0 &&
                Near(wallState.X, 200f) && chompState.IsAlive && chompState.Health == 300,
                $"nutHp={nutHealthAtCommit}/{nutHealthStart} chompHp={chompState.Health} nutX={wallState.X}");
            await CaptureAsync("wallnut_chomped.png", runtime);
            runtime.Step(); // removes the swallowed actor at the end of the next bridge tick
            var afterSnap2 = combat.SnapshotActors();
            Check("One tick after swallow: zombie removed from bridge snapshots (no corpse/remnant), Wall-nut health unchanged",
                !afterSnap2.Any(s => s.IsZombie) && wallState.IsAlive && wallState.Health == nutHealthAtCommit,
                $"zombiesInSnap={afterSnap2.Count(s => s.IsZombie)} nutHp={wallState.Health} expected={nutHealthAtCommit}");
            for (var k = 0; k < 34; k++) runtime.Step();
            Check("35 ticks after swallow: Chomper enters DIGESTING timer=4000 (0xD); Wall-nut health still unchanged",
                chompState.State == MeleeConsumeComponent.StateDigesting && chompState.StateTimer == 4000 &&
                wallState.IsAlive && wallState.Health == nutHealthAtCommit,
                $"state={chompState.State} timer={chompState.StateTimer} nutHp={wallState.Health} expected={nutHealthAtCommit}");
            await CaptureAsync("wallnut_digesting.png", runtime);
            GD.Print($"CHOM52 SUMMARY checks={_checks} failures={_failures}");
            _metrics.Add($"SUMMARY checks={_checks} failures={_failures}");
            File.WriteAllText(Path.Combine(AbsolutePath(_outDir), "probe-metrics.txt"), string.Join("\n", _metrics) + "\n");
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("CHOM52 EXCEPTION " + exception);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            if (level is not null) { level.QueueFree(); await NextFrames(2); }
        }
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }
}
