using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
/// r41-headfix runtime probe: real LevelAssets/ReanimLibrary, real ActorSceneBridge and real
/// PlantActor/ZombieActor/LimbParticleNode/ParticleEffectNode instances. It triggers the
/// actual armed P_05 self-detonation (not a fake damage call) for Z_01/Z_02/Z_03/Z_04,
/// inspects the live node tree, and then runs a synthetic LevelRuntime map in both the
/// bridge and the real 100 Hz runtime driver.
///
/// Headless checks:
///   Godot_v4.8-stable_mono_win64_console.exe --headless --quit-after 30000 --path . res://src/Dev/HeadfixR41Probe.tscn
/// Windowed screenshots (same checks + PNGs):
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 800x600 res://src/Dev/HeadfixR41Probe.tscn -- --headfix-shots=work/headfix-r41/shots
///</summary>
public partial class HeadfixR41Probe : Node2D
{
    private const DamageFlags Source0x12 = DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody;
    private static readonly string[] MineVictimIds = { "Z_01", "Z_02", "Z_03", "Z_04" };
    private ActorCatalog _catalog = null!;
    private LevelAssets _assets = null!;
    private ReanimAssetLibrary _library = null!;
    private GameData _data = null!;
    private int _checks;
    private int _failures;
    private string _shotsDir = string.Empty;
    private Node2D? _stage;
    private readonly List<string> _shotLog = new();

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "HEADFIX41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--headfix-shots=", StringComparison.Ordinal))
                _shotsDir = arg["--headfix-shots=".Length..];
        AudioServer.SetBusMute(0, true);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            _assets = new LevelAssets();
            _catalog = ActorCatalog.LoadEmbedded();
            _data = GameDataLoader.LoadEmbedded();
            _library = _assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
            await RunBridgeMineAsync();
            await RunNormalLethalDropAsync();
            await RunImmediateRemovalHandoffAsync();
            foreach (var type in MineVictimIds)
                await RunLevelRuntimeCaseAsync(type);
            await RunShippedMap16Async();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("HEADFIX41 EXCEPTION " + ex);
        }
        GD.Print("HEADFIX41 SUMMARY checks=" + _checks + " failures=" + _failures);
        if (_shotsDir.Length > 0 && DisplayServer.GetName() != "headless")
        {
            try
            {
                await RunShotsAsync();
            }
            catch (Exception ex)
            {
                _failures++;
                GD.PrintErr("HEADFIX41 SHOTS EXCEPTION " + ex);
            }
            GD.Print("HEADFIX41 SUMMARY_WITH_SHOTS checks=" + _checks + " failures=" + _failures);
        }
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private Node2D NewStage()
    {
        if (_stage is not null && GodotObject.IsInstanceValid(_stage))
            _stage.QueueFree();
        _stage = new Node2D { Name = "Headfix41Stage" };
        AddChild(_stage);
        MoveChild(_stage, 0);
        return _stage;
    }

    private async Task FramesAsync(int count = 2)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static List<T> Descendants<T>(Node root) where T : Node
    {
        var list = new List<T>();
        void Walk(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                if (child is T typed)
                    list.Add(typed);
                if (child is Node childNode)
                    Walk(childNode);
            }
        }
        Walk(root);
        return list;
    }

    private static List<LimbParticleNode> LiveLimbs(Node root) =>
        Descendants<LimbParticleNode>(root)
            .Where(p => GodotObject.IsInstanceValid(p) && !p.IsQueuedForDeletion() && p.State is { Expired: false })
            .ToList();

    private static void FreezeAutoProcess(Node root)
    {
        foreach (var actor in Descendants<Actor>(root))
            actor.SetProcess(false);
    }

    private static void StepBridge(ActorSceneBridge bridge, ProbeSceneHost host)
    {
        host.Tick++;
        bridge.Tick(host.Tick);
    }

    // ---------------------------------------------------------------------------------
    // 1. Real ActorSceneBridge + real P_05 mine explosion across ordinary/cone/bucket/flag.
    // ---------------------------------------------------------------------------------
    private async Task RunBridgeMineAsync()
    {
        await FramesAsync();
        var layer = NewStage();
        var host = new ProbeSceneHost { Tick = 0, Layout = new BoardLayout(TerrainKind.Day, 5) };
        var bridge = new ActorSceneBridge(_assets);
        bridge.Initialize(layer, host);
        Check("bridge renders real actor catalog/reanim library", bridge.RendersVisuals && _library != null);

        var x = BoardGeometry.GridToPixelX(2);
        var rowGridY = new float[MineVictimIds.Length];
        var mineHandles = new List<ActorSceneHandle>();
        for (var row = 0; row < MineVictimIds.Length; row++)
        {
            rowGridY[row] = BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
            var mineSpawn = bridge.Spawn(new ActorSpawnRequest("P_05", x, rowGridY[row] - 3f, row, true, false,
                string.Empty, Array.Empty<string>()));
            mineHandles.Add(mineSpawn);
            Check($"row{row} P_05 mine spawns through real bridge", mineSpawn.Id != 0);
        }
        FreezeAutoProcess(layer);
        for (var i = 0; i < 1606; i++) StepBridge(bridge, host);
        var mines = Descendants<PlantActor>(layer).Where(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion()).ToList();
        Check("4 real P_05 mines reach ARMED at tick 1606 and draw armed glow",
            mines.Count == 4 && mines.All(m => m.State.State == ProximityMineComponent.StateArmed && m.IsInsideTree()));
        Check("no limb nodes exist before the explosion", LiveLimbs(layer).Count == 0);

        var zombieHandles = new List<ActorSceneHandle>();
        for (var row = 0; row < MineVictimIds.Length; row++)
        {
            var z = bridge.Spawn(new ActorSpawnRequest(MineVictimIds[row], x + 19f, rowGridY[row] - 40f, row, true, false,
                string.Empty, Array.Empty<string>()));
            zombieHandles.Add(z);
            Check($"row{row} {MineVictimIds[row]} spawns at mine trigger reach in the real bridge", z.Id != 0);
        }
        FreezeAutoProcess(layer);

        var explosionTick = -1;
        for (var i = 0; i < 12 && explosionTick < 0; i++)
        {
            StepBridge(bridge, host);
            if (host.Reports.Any(r => r.Kind == "explosion")) explosionTick = host.Tick;
        }
        for (var i = 0; i < 4 && bridge.ActiveCount > 0; i++) StepBridge(bridge, host);
        await FramesAsync();

        var explosions = host.Reports.Where(r => r.Kind == "explosion").ToList();
        Check("real armed mines self-detonate: 4 explosion reports, each hits=1, no direct damage injection",
            explosionTick > 0 && explosions.Count == 4 && explosions.All(r => r.Text.Contains("hits=1")),
            $"tick={explosionTick} reports=[{string.Join(";", explosions.Select(r => r.Text))}]");
        foreach (var z in zombieHandles)
        {
            Check($"{z.ActorId} handle={z.Id} reports Died and no ArmDropped/HeadDropped scene event",
                host.Reports.Any(r => r.Kind == "Died" && r.ActorId == z.Id) &&
                !host.Reports.Any(r => r.ActorId == z.Id && r.Kind is "ArmDropped" or "HeadDropped"));
        }
        Check("no zombie_died limb cue was played by the mines; original potato_mine cue x4",
            host.Cues.Count(c => c == "zombie_died") == 0 && host.Cues.Count(c => c == "potato_mine") == 4,
            $"cues=[{string.Join(",", host.Cues)}]");
        Check("all 8 real actors are removed in the same bridge window (ActiveCount=0)", bridge.ActiveCount == 0);

        var limbs = LiveLimbs(layer);
        Check("live node tree after explosion has ZERO LimbParticleNode (no head/arm/flag/helmet drops)",
            limbs.Count == 0, $"limbs=[{string.Join(",", limbs.Select(l => l.Name + ":" + l.State?.Definition.Image))}]");
        Check("live node tree has no ordinary/cone/bucket/flag actor left, dead or alive",
            !Descendants<ZombieActor>(layer).Any(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion()));
        var mineFx = Descendants<ParticleEffectNode>(layer).FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.State?.Name == "potato_mine");
        Check("real mine FX PARTICLE_POTATO_MINE remains as a sibling after its plant is freed (5 emitters)",
            mineFx is not null && mineFx.State is { } fx && fx.Definition.Emitters.Count == 5,
            $"fx={(mineFx?.State?.Name ?? "missing")} emitters={mineFx?.State?.Definition.Emitters.Count}");

        for (var i = 0; i < 240; i++) StepBridge(bridge, host);
        await FramesAsync();
        var limbsLater = LiveLimbs(layer);
        Check("240 ticks after the explosion the live tree still has zero LimbParticleNode and zero zombie actors",
            limbsLater.Count == 0 &&
            !Descendants<ZombieActor>(layer).Any(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion()),
            $"limbs={limbsLater.Count} forIds=[{string.Join(",", limbsLater.Select(l => l.State?.Definition.Image))}]");
        _ = mineHandles;
        bridge.Clear();
        layer.QueueFree();
        await FramesAsync();
    }

    // ---------------------------------------------------------------------------------
    // 2. Regression: normal lethal Explosion without flags still drops exactly one head
    //    and that manual particle steps its full 180 ticks and expires.
    // ---------------------------------------------------------------------------------
    private async Task RunNormalLethalDropAsync()
    {
        await FramesAsync();
        var layer = NewStage();
        var host = new ProbeSceneHost { Tick = 3000, Layout = new BoardLayout(TerrainKind.Day, 5) };
        var bridge = new ActorSceneBridge(_assets);
        bridge.Initialize(layer, host);
        IActorCombatBridge combat = bridge;
        var rowY = BoardGeometry.GridToPixelY(0, 2, TerrainKind.Day);
        var spawn = bridge.Spawn(new ActorSpawnRequest("Z_01", 360f, rowY - 40f, 2, false, false, string.Empty, Array.Empty<string>()));
        FreezeAutoProcess(layer);
        combat.ApplyDamageToActor(spawn.Id, 1800, DamageKind.Explosion);
        var limbs0 = LiveLimbs(layer);
        Check("normal Explosion(no flags) lethal still applies DropHead and creates one manual head particle immediately",
            limbs0.Count == 1 && limbs0[0].ManualStep && limbs0[0].State?.Definition.Image == "particles/ZombieHead.png" &&
            limbs0[0].State?.Age == 0, $"n={limbs0.Count} img={(limbs0.Count > 0 ? limbs0[0].State?.Definition.Image : "-")}");
        var head = limbs0.FirstOrDefault();
        var ageStart = head?.State?.Age ?? -1;
        for (var i = 0; i < 5; i++) StepBridge(bridge, host);
        var ageAfter5 = head is not null && GodotObject.IsInstanceValid(head) && head.State is { } hs ? hs.Age : -1;
        Check("normal head particle is still stepped by its living/dying owner (+1 age/tick)",
            ageAfter5 == ageStart + 5, $"age {ageStart}->{ageAfter5}");
        var ticksToFree = -1;
        for (var i = 1; i <= 220; i++)
        {
            StepBridge(bridge, host);
            if (LiveLimbs(layer).Count == 0 && ticksToFree < 0) ticksToFree = i;
        }
        await FramesAsync();
        Check("normal head particle expires by its 180-tick duration and is freed (regression preserved)",
            ticksToFree > 0 && ticksToFree <= 180 && LiveLimbs(layer).Count == 0, $"goneAfter={ticksToFree}");
        bridge.Clear();
        layer.QueueFree();
        await FramesAsync();
    }

    // ---------------------------------------------------------------------------------
    // 3. A manual arm+head particle that already existed before an immediate
    //    DoesntLeaveBody removal must not freeze when its owner actor is freed.
    // ---------------------------------------------------------------------------------
    private async Task RunImmediateRemovalHandoffAsync()
    {
        await FramesAsync();
        var layer = NewStage();
        var host = new ProbeSceneHost { Tick = 5000, Layout = new BoardLayout(TerrainKind.Day, 5) };
        var bridge = new ActorSceneBridge(_assets);
        bridge.Initialize(layer, host);
        IActorCombatBridge combat = bridge;
        var rowY = BoardGeometry.GridToPixelY(0, 2, TerrainKind.Day);
        var spawn = bridge.Spawn(new ActorSpawnRequest("Z_01", 430f, rowY - 40f, 2, false, false, string.Empty, Array.Empty<string>()));
        FreezeAutoProcess(layer);
        combat.ApplyDamageToActor(spawn.Id, 190, DamageKind.Normal);
        StepBridge(bridge, host);
        var limbAfterDrop = LiveLimbs(layer);
        Check("normal 190 damage spawns two manual limb nodes (ZombieArm + ZombieHead) while zombie is alive",
            limbAfterDrop.Count == 2 && limbAfterDrop.All(p => p.ManualStep) &&
            limbAfterDrop.Any(p => p.State?.Definition.Image == "particles/ZombieArm.png") &&
            limbAfterDrop.Any(p => p.State?.Definition.Image == "particles/ZombieHead.png"));
        for (var i = 0; i < 5; i++) StepBridge(bridge, host);
        var beforeKill = LiveLimbs(layer).ToDictionary(p => p.State!.Definition.Image, p => p.State!.Age);

        var eventsBefore = host.Reports.Count;
        combat.ApplyDamageToActor(spawn.Id, 1800, DamageKind.Explosion, Source0x12);
        Check("DoesntLeaveBody lethal on the pre-damaged zombie adds Died only (no new ArmDropped/HeadDropped)",
            host.Reports.Skip(eventsBefore).Any(r => r.Kind == "Died") &&
            !host.Reports.Skip(eventsBefore).Any(r => r.Kind is "ArmDropped" or "HeadDropped") &&
            LiveLimbs(layer).Count == 2, $"limbs={LiveLimbs(layer).Count}");
        StepBridge(bridge, host); // actor tick + bridge removal: PrepareForRemoval hands the manual nodes off
        await FramesAsync();
        var handed = LiveLimbs(layer);
        Check("owner actor is gone; both pre-existing particles remain as tick-driven app particles (ManualStep=false)",
            bridge.ActiveCount == 0 && handed.Count == 2 && handed.All(p => !p.ManualStep && p.IsInsideTree()),
            $"active={bridge.ActiveCount} n={handed.Count} manual=[{string.Join(",", handed.Select(p => p.ManualStep))}]");
        var headNode = handed.FirstOrDefault(p => p.State?.Definition.Image == "particles/ZombieHead.png");
        var armNode = handed.FirstOrDefault(p => p.State?.Definition.Image == "particles/ZombieArm.png");
        var headAtHandoff = headNode?.State?.Age ?? -1;
        var armAtHandoff = armNode?.State?.Age ?? -1;
        // beforeKill is sampled before the removal tick; that tick's OnSimulationTick still
        // advances the owner's manual particles once, then the bridge hands them off.
        var expectedHead = beforeKill.TryGetValue("particles/ZombieHead.png", out var h0) ? h0 + 1 : -1;
        var expectedArm = beforeKill.TryGetValue("particles/ZombieArm.png", out var a0) ? a0 + 1 : -1;
        Check("handoff preserves applied age: removal tick advances each particle exactly once (+1), not reset or double-stepped",
            headAtHandoff == expectedHead && armAtHandoff == expectedArm,
            $"head {expectedHead}->{headAtHandoff}, arm {expectedArm}->{armAtHandoff}");
        StepBridge(bridge, host);
        var headAfter1 = headNode is not null && GodotObject.IsInstanceValid(headNode) && headNode.State is { } h1 ? h1.Age : -1;
        var armAfter1 = armNode is not null && GodotObject.IsInstanceValid(armNode) && armNode.State is { } a1 ? a1.Age : -1;
        Check("after handoff, bridge end-of-tick sync advances both orphaned particles by exactly +1 per tick",
            headAfter1 == headAtHandoff + 1 && armAfter1 == armAtHandoff + 1,
            $"head {headAtHandoff}->{headAfter1}, arm {armAtHandoff}->{armAfter1}");
        for (var i = 0; i < 65; i++) StepBridge(bridge, host);
        var midHead = LiveLimbs(layer).FirstOrDefault(p => p.State?.Definition.Image == "particles/ZombieHead.png");
        var armGone = !LiveLimbs(layer).Any(p => p.State?.Definition.Image == "particles/ZombieArm.png");
        Check("65 ticks later: arm particle expired at its 60-tick duration; head keeps moving and ages toward 180",
            armGone && midHead is not null && midHead.State is { } hm && hm.Age == headAfter1 + 65,
            $"armGone={armGone} headAge={(midHead?.State?.Age.ToString() ?? "gone")} expected={headAfter1 + 65}");
        for (var i = 0; i < 130; i++) StepBridge(bridge, host);
        await FramesAsync();
        Check("195 ticks later both orphaned limb particles expired naturally; zero LimbParticleNode remains (no sticky head)",
            LiveLimbs(layer).Count == 0, $"limbs={LiveLimbs(layer).Count}");
        bridge.Clear();
        layer.QueueFree();
        await FramesAsync();
    }

    // ---------------------------------------------------------------------------------
    // 4. Synthetic real LevelRuntime map (100 Hz driver): plant P_05 with TryPlant,
    //    let its own component detonate, then check runtime events and real scene nodes.
    // ---------------------------------------------------------------------------------
    private LevelDefinition BuildRuntimeLevel() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = "r41-headfix-runtime-test",
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 25,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "POTATO_MINE" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 100000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private async Task RunLevelRuntimeCaseAsync(string zombieId)
    {
        await FramesAsync();
        var definition = BuildRuntimeLevel();
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = NewStage();
        layer.Name = "Headfix41Runtime_" + zombieId;
        var bridge = new ActorSceneBridge(_assets);
        IActorCombatBridge combat = bridge;
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer,
            seed: 0x41A1u, playerName: "Headfix41", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "POTATO_MINE" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser)
            runtime.ConfirmChooser(new[] { "POTATO_MINE" });
        var planted = runtime.Phase == LevelPhase.Battle && runtime.TryPlant(0, 1, 0);
        FreezeAutoProcess(layer);
        var mine = Descendants<PlantActor>(layer).FirstOrDefault(a => a.State.State >= 0 && a.State.IsPlant);
        Check($"{zombieId}: real LevelRuntime map enters Battle, TryPlant(POTATO_MINE) spawns a real PlantActor",
            planted && mine is not null && runtime.BattleCards.Count == 1 && runtime.BattleCards[0].SeedId == "POTATO_MINE",
            $"phase={runtime.Phase} planted={planted} mine={(mine is null ? "null" : "ok")} battle={runtime.BattleTick}");
        if (mine is null || !planted)
        {
            layer.QueueFree();
            await FramesAsync();
            return;
        }
        var armedTick = -1;
        for (var i = 0; i < 1700 && armedTick < 0 && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            if (mine.State.State == ProximityMineComponent.StateArmed)
                armedTick = runtime.BattleTick;
        }
        Check($"{zombieId}: real runtime mine reaches ARMED at BattleTick 1606", armedTick == 1606, $"armedTick={armedTick}");
        var mineX = mine.State.X;
        var spawned = runtime.SpawnZombieAtForTest(zombieId, mineX + 19f, 0);
        var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie);
        var zombieHandle = snap.Handle;
        FreezeAutoProcess(layer);
        Check($"{zombieId}: LevelRuntime.SpawnZombieAtForTest places the real zombie at the mine trigger reach",
            spawned && zombieHandle != 0 && Math.Abs(snap.X - (mineX + 19f)) < 0.01f,
            $"spawned={spawned} handle={zombieHandle} x={F(snap.X)} mineX={F(mineX)}");
        var before = runtime.ActorEvents.Count;
        var exploded = false;
        for (var i = 0; i < 40 && !exploded && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            exploded = runtime.ActorEvents.Skip(before).Any(e => e.Kind == "explosion");
        }
        // Let removal + queued frees settle without advancing the runtime further than needed.
        await FramesAsync();
        var added = runtime.ActorEvents.Skip(before).ToList();
        var explosion = added.LastOrDefault(e => e.Kind == "explosion");
        Check($"{zombieId}: runtime mine self-detonates and explosion report hits=1",
            exploded && explosion.Text is not null && explosion.Text.Contains("hits=1"), $"report={explosion.Text}");
        Check($"{zombieId}: runtime events show Died for the victim and zero ArmDropped/HeadDropped events",
            added.Any(e => e.Kind == "Died" && e.ActorId == zombieHandle) &&
            !added.Any(e => e.ActorId == zombieHandle && e.Kind is "ArmDropped" or "HeadDropped"));
        var limbs = LiveLimbs(layer);
        var zombieActors = Descendants<ZombieActor>(layer).Where(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion()).ToList();
        var fx = Descendants<ParticleEffectNode>(layer).FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.State?.Name == "potato_mine");
        Check($"{zombieId}: real LevelRuntime node tree after detonation has zero LimbParticleNode and zero zombie actor; mine FX exists",
            limbs.Count == 0 && zombieActors.Count == 0 && runtime.AliveZombieCount == 0 && fx is not null,
            $"limbs={limbs.Count} zombies={zombieActors.Count} aliveZombies={runtime.AliveZombieCount} fx={(fx?.State?.Name ?? "missing")}");
        for (var i = 0; i < 240; i++) runtime.Step();
        await FramesAsync();
        Check($"{zombieId}: 240 ticks later real map still has zero LimbParticleNode (no delayed/sticky head)",
            LiveLimbs(layer).Count == 0, $"limbs={LiveLimbs(layer).Count}");
        bridge.Clear();
        layer.QueueFree();
        await FramesAsync();
        _ = _catalog;
    }

    // ---------------------------------------------------------------------------------
    // Windowed screenshot stage. Functional checks above are identical in headless/windowed.
    // ---------------------------------------------------------------------------------
    /// <summary>
    /// Shipped map regression: load the real 1-6 definition through the same LevelRuntime,
    /// play its intro/lawn/ready phases, plant POTATO_MINE with TryPlant(slot,2,2), reach the
    /// armed mine at BattleTick 1606, then let it self-detonate on a real CONEHEAD at its trigger reach.
    /// ---------------------------------------------------------------------------------
    private async Task RunShippedMap16Async()
    {
        await FramesAsync();
        var shipped = _data.Levels.FirstOrDefault(l => string.Equals(l.Id, "1-6", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("shipped 1-6 level missing");
        var definition = shipped.Definition;
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = NewStage();
        layer.Name = "Headfix41Shipped16";
        var bridge = new ActorSceneBridge(_assets);
        IActorCombatBridge combat = bridge;
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer,
            seed: 0x4116u, playerName: "Headfix41", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "POTATO_MINE" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        var battleTickReached = -1;
        for (var i = 0; i < 30000 && runtime.Phase != LevelPhase.Battle; i++)
            runtime.Step();
        if (runtime.Phase == LevelPhase.Battle) battleTickReached = runtime.Tick;
        Check("shipped map 1-6: real LevelRuntime completes intro/lawn/ready and reaches Battle",
            runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} reachedAtTick={battleTickReached}");
        if (runtime.Phase != LevelPhase.Battle)
        {
            layer.QueueFree();
            await FramesAsync();
            return;
        }
        FreezeAutoProcess(layer);
        var slot = -1;
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (runtime.BattleCards[i].SeedId == "POTATO_MINE") slot = i;
        var planted = slot >= 0 && runtime.TryPlant(slot, 2, 2);
        var mine = Descendants<PlantActor>(layer).FirstOrDefault(a => GodotObject.IsInstanceValid(a) && a.State.IsPlant && a.State.State >= 0);
        Check("shipped map 1-6: TryPlant(POTATO_MINE) on the real 5-row lawn spawns P_05",
            planted && mine is not null && runtime.Phase == LevelPhase.Battle,
            $"slot={slot} planted={planted} mine={(mine is null ? "null" : "ok")} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        if (!planted || mine is null)
        {
            layer.QueueFree();
            await FramesAsync();
            return;
        }
        var armedTick = -1;
        for (var i = 0; i < 1800 && armedTick < 0 && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            if (mine.State.State == ProximityMineComponent.StateArmed)
                armedTick = runtime.BattleTick;
        }
        Check("shipped map 1-6: planted mine reaches ARMED at BattleTick 1606 on row 2",
            armedTick == 1606, $"armedBattleTick={armedTick} mineRow={mine.State.Row}");
        var spawned = runtime.SpawnZombieAtForTest("Z_02", mine.State.X + 19f, mine.State.Row);
        var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.ActorId == "Z_02");
        var victimHandle = snap.Handle;
        FreezeAutoProcess(layer);
        var before = runtime.ActorEvents.Count;
        var exploded = false;
        for (var i = 0; i < 30 && !exploded && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            exploded = runtime.ActorEvents.Skip(before).Any(e => e.Kind == "explosion");
        }
        // ActorSceneBridge's dictionary slot order is not guaranteed after the intro preview
        // actors are removed. If the victim ticked before the mine this tick, its RemoveRequested
        // is collected at the start of the next 100 Hz bridge tick (10 ms); the Died event already
        // hid it immediately. Let that normal cleanup tick run before inspecting the node tree.
        for (var i = 0; i < 2; i++) runtime.Step();
        await FramesAsync();
        var added = runtime.ActorEvents.Skip(before).ToList();
        var limbs = LiveLimbs(layer);
        var allZombies = Descendants<ZombieActor>(layer).Where(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion()).ToList();
        // The shipped intro/street-preview layer is owned by LevelRuntime; exclude preview-only
        // actors (IsPreview=true, row=-2, ai=false) from the battle victim assertion.
        var zombies = allZombies.Where(a => !a.State.IsPreview).ToList();
        Check("shipped map 1-6: real CONEHEAD self-detonated by the planted mine; Died once, no limb-drop events",
            spawned && victimHandle != 0 && exploded && added.Any(e => e.Kind == "Died" && e.ActorId == victimHandle) &&
            !added.Any(e => e.ActorId == victimHandle && e.Kind is "ArmDropped" or "HeadDropped"),
            $"spawned={spawned} handle={victimHandle} events=[{string.Join(",", added.Select(e => e.Kind + ":" + e.ActorId))}]");
        Check("shipped map 1-6: after conehead mine kill the real tree has zero LimbParticleNode (no head/cone particles) and zero zombie actor",
            limbs.Count == 0 && zombies.Count == 0 && runtime.AliveZombieCount == 0 &&
            Descendants<ParticleEffectNode>(layer).Any(n => GodotObject.IsInstanceValid(n) && n.State?.Name == "potato_mine"),
            $"limbs={limbs.Count} battleZombies={zombies.Count} alive={runtime.AliveZombieCount} previewActors={allZombies.Count - zombies.Count}");
        for (var i = 0; i < 180; i++) runtime.Step();
        await FramesAsync();
        Check("shipped map 1-6: 180 more battle ticks (before the shipped first wave countdown) still zero LimbParticleNode",
            LiveLimbs(layer).Count == 0, $"battleTick={runtime.BattleTick} limbs={LiveLimbs(layer).Count}");
        bridge.Clear();
        layer.QueueFree();
        await FramesAsync();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 800, 600), new Color(0.26f, 0.45f, 0.19f));
        // Four readable lawn bands matching the screenshot actors' rows.
        for (var row = 0; row < 4; row++)
        {
            var y = 130f + row * 105f;
            var shade = row % 2 == 0 ? new Color(0.42f, 0.63f, 0.29f) : new Color(0.38f, 0.59f, 0.26f);
            DrawRect(new Rect2(45, y - 28, 710, 88), shade);
            DrawRect(new Rect2(45, y - 28, 710, 2), new Color(0.25f, 0.4f, 0.17f));
        }
    }

    private async Task<bool> CaptureAsync(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        if (img is null) { Check("capture " + name, false, "null viewport image"); return false; }
        if (img.GetWidth() != 800 || img.GetHeight() != 600)
            img.Resize(800, 600, Image.Interpolation.Bilinear);
        Directory.CreateDirectory(_shotsDir);
        var path = Path.Combine(_shotsDir, name);
        var err = img.SavePng(path);
        _shotLog.Add($"SHOT {name} error={err} size={img.GetWidth()}x{img.GetHeight()}");
        GD.Print("HEADFIX41 SHOT " + name + " error=" + err);
        return err == Error.Ok;
    }

    private async Task RunShotsAsync()
    {
        await FramesAsync();
        if (_stage is not null && GodotObject.IsInstanceValid(_stage))
            _stage.QueueFree();
        _stage = new Node2D { Name = "Headfix41ShotStage" };
        AddChild(_stage);
        MoveChild(_stage, 0);
        await FramesAsync();
        var layer = _stage;
        var host = new ProbeSceneHost { Tick = 0, Layout = new BoardLayout(TerrainKind.Day, 5) };
        var bridge = new ActorSceneBridge(_assets);
        bridge.Initialize(layer, host);
        var x = 320f;
        var zombieY = new float[MineVictimIds.Length];
        for (var row = 0; row < MineVictimIds.Length; row++)
        {
            zombieY[row] = 130f + row * 105f;
            bridge.Spawn(new ActorSpawnRequest("P_05", x, zombieY[row] + 37f, row, true, false, string.Empty, Array.Empty<string>()));
        }
        FreezeAutoProcess(layer);
        for (var i = 0; i < 1606; i++) StepBridge(bridge, host);
        for (var row = 0; row < MineVictimIds.Length; row++)
            bridge.Spawn(new ActorSpawnRequest(MineVictimIds[row], x + 19f, zombieY[row], row, true, false, string.Empty, Array.Empty<string>()));
        FreezeAutoProcess(layer);
        await FramesAsync();
        var limbsBefore = LiveLimbs(layer).Count;
        await CaptureAsync("01_armed_mine_and_targets.png");
        _shotLog.Add($"before explosion: actors={bridge.ActiveCount} limbs={limbsBefore} tick={host.Tick}");
        StepBridge(bridge, host);
        await CaptureAsync("02_mine_explosion_tick.png");
        _shotLog.Add($"explosion tick={host.Tick} actors={bridge.ActiveCount} limbs={LiveLimbs(layer).Count} " +
                     $"limbNames=[{string.Join(",", LiveLimbs(layer).Select(l => l.Name))}] " +
                     $"fx=[{string.Join(",", Descendants<ParticleEffectNode>(layer).Where(n => GodotObject.IsInstanceValid(n)).Select(n => n.State?.Name ?? "?").Distinct())}]");
        for (var i = 0; i < 25; i++) StepBridge(bridge, host);
        await CaptureAsync("03_after_25_ticks.png");
        _shotLog.Add($"+25 ticks={host.Tick} actors={bridge.ActiveCount} limbs={LiveLimbs(layer).Count} " +
                     $"fx=[{string.Join(",", Descendants<ParticleEffectNode>(layer).Where(n => GodotObject.IsInstanceValid(n)).Select(n => n.State?.Name ?? "?").Distinct())}]");
        for (var i = 0; i < 240; i++) StepBridge(bridge, host);
        await CaptureAsync("04_after_265_ticks_no_sticky_head.png");
        _shotLog.Add($"+265 ticks={host.Tick} actors={bridge.ActiveCount} limbs={LiveLimbs(layer).Count} " +
                     $"zombieActors={Descendants<ZombieActor>(layer).Count(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion())}");
        Check("screenshot run: zero limb nodes and zero zombie actors remain 265 ticks after the mine explosions",
            LiveLimbs(layer).Count == 0 &&
            !Descendants<ZombieActor>(layer).Any(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion()));

        // Contrast frame: a normal Explosion(no flags) still produces the flying head particle.
        await FramesAsync();
        layer.QueueFree();
        await FramesAsync(3);
        _stage = new Node2D { Name = "Headfix41ShotStage2" };
        AddChild(_stage);
        MoveChild(_stage, 0);
        await FramesAsync();
        layer = _stage;
        var host2 = new ProbeSceneHost { Tick = 9000, Layout = new BoardLayout(TerrainKind.Day, 5) };
        var bridge2 = new ActorSceneBridge(_assets);
        bridge2.Initialize(layer, host2);
        IActorCombatBridge combat2 = bridge2;
        var spawn2 = bridge2.Spawn(new ActorSpawnRequest("Z_01", 330f, 235f, 1, false, false, string.Empty, Array.Empty<string>()));
        FreezeAutoProcess(layer);
        combat2.ApplyDamageToActor(spawn2.Id, 1800, DamageKind.Explosion);
        for (var i = 0; i < 10; i++) StepBridge(bridge2, host2);
        await CaptureAsync("05_contrast_normal_explosion_head_drop.png");
        var contrastLimbs = LiveLimbs(layer);
        _shotLog.Add($"contrast normal Explosion(no flags): limbs=[{string.Join(",", contrastLimbs.Select(l => (l.State?.Definition.Image ?? "?") + ":age" + l.State?.Age))}]");
        Check("contrast frame: normal Explosion(no flags) still has one live head particle at age 10",
            contrastLimbs.Count == 1 && contrastLimbs[0].State?.Definition.Image == "particles/ZombieHead.png" &&
            contrastLimbs[0].State?.Age == 10);
        Directory.CreateDirectory(_shotsDir);
        File.WriteAllLines(Path.Combine(_shotsDir, "shots_summary.txt"), _shotLog);
        _shotLog.Add("shots done");
        await FramesAsync();
    }

    private sealed class ProbeSceneHost : IActorSceneHost
    {
        public int Tick { get; set; }
        public BoardLayout Layout { get; set; } = new(TerrainKind.Day, 5);
        public Mt19937 Rng { get; } = new(0x41A0u);
        public List<ActorSceneEvent> Reports { get; } = new();
        public List<string> Cues { get; } = new();
        public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;
        public void SpawnProjectile(ActorProjectileRequest request) { }
        public void Report(ActorSceneEvent sceneEvent) => Reports.Add(sceneEvent);
        public void PlayCue(string cue) => Cues.Add(cue);
        public int NextRandom(int maxExclusive) => Rng.NextBelow(maxExclusive);
        public void SpawnSun(int value, float worldX, float worldY) { }
        public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale) { }
    }
}
