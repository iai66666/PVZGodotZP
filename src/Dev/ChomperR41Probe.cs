using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 Chomper real-runtime probe. Uses the actual ActorSceneBridge + PlantActor/ZombieActor +
/// ReanimPlayer + embedded actors.json + LevelAssets audio lookup (no fake animation cursors).
/// Numeric (headless): Godot --headless --path . res://src/Dev/ChomperR41Probe.tscn
/// Stage shots (windowed): Godot --path . --resolution 800x600 --fixed-fps 60 \
///   res://src/Dev/ChomperR41Probe.tscn -- --chomper-shots=work/chomper-r41/shots
/// Evidence: local 1.0.0.1051 Plant::UpdateChomper 0x461320, Zombie::DieWithLoot 0x5302f0.
/// </summary>
public partial class ChomperR41Probe : Node2D
{
    private string _shotDir = string.Empty;
    private int _checks;
    private int _failures;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;
    private ReanimAssetLibrary _library = null!;
    private Label? _stageStatus;

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--chomper-shots=", StringComparison.Ordinal))
                _shotDir = arg[("--chomper-shots=".Length)..];
        try
        {
            _assets = new LevelAssets();
            _catalog = ActorCatalog.LoadEmbedded();
            _library = _assets.ReanimLibrary!;
            if (!string.IsNullOrWhiteSpace(_shotDir))
            {
                BuildStage();
                _ = CaptureStageAsync();
                return;
            }
            RunDataChecks();
            RunSwallowTimeline();
            RunMissTimeline();
            RunHeavyTargetTimeline();
            RunArmoredSwallow();
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("CHOM41 PROBE EXCEPTION " + exception);
        }
        GD.Print($"CHOM41 PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------ real bridge scenario

    private sealed class ProbeSceneHost : IActorSceneHost
    {
        public ProbeSceneHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public BoardLayout Layout => new(TerrainKind.Day, 5);
        public Mt19937 Rng { get; }
        public List<ActorSceneEvent> Reports { get; } = new();
        public List<string> Cues { get; } = new();
        public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;
        public void SpawnProjectile(ActorProjectileRequest request) { }
        public void Report(ActorSceneEvent sceneEvent) => Reports.Add(sceneEvent);
        public void PlayCue(string cue) => Cues.Add(cue);
        public int NextRandom(int maxExclusive) => Rng.NextBelow(maxExclusive);
        public void SpawnSun(int value, float worldX, float worldY) { }
        public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY,
            float groundY, float startScale) { }
    }

    private sealed class World
    {
        public Node2D Root = null!;
        public Node2D Layer = null!;
        public ProbeSceneHost Host = null!;
        public ActorSceneBridge Bridge = null!;
        public int Tick;
    }

    private World NewWorld(string name)
    {
        var root = new Node2D { Name = name };
        AddChild(root);
        var layer = new Node2D { Name = "EntityLayer" };
        root.AddChild(layer);
        var host = new ProbeSceneHost(0x41u);
        var bridge = new ActorSceneBridge(_assets);
        bridge.Initialize(layer, host);
        return new World { Root = root, Layer = layer, Host = host, Bridge = bridge };
    }

    private static ActorSceneHandle Spawn(World world, string actorId, float x, float y, int row, bool aiEnabled) =>
        world.Bridge.Spawn(new ActorSpawnRequest(actorId, x, y, row, aiEnabled, false, string.Empty,
            Array.Empty<string>()));

    private static T ActorOf<T>(World world, ActorSceneHandle handle) where T : Actor
    {
        foreach (var child in world.Layer.GetChildren())
        {
            if (child is T actor && actor.Handle == handle.Id)
                return actor;
        }
        throw new InvalidOperationException($"actor handle {handle.Id} ({typeof(T).Name}) not found");
    }

    private static void StepWorld(World world)
    {
        world.Tick++;
        world.Host.Tick = world.Tick;
        world.Bridge.Tick(world.Tick);
    }

    private static void StepWorldTo(World world, int tick)
    {
        while (world.Tick < tick)
            StepWorld(world);
        if (world.Tick != tick)
            throw new InvalidOperationException($"world already at tick {world.Tick}, wanted {tick}");
    }

    // ------------------------------------------------------------ data / audio / shadow

    private void RunDataChecks()
    {
        var chomper = _catalog.Get("P_07");
        Check("P_07 loaded from embedded actors.json", chomper.Id == "P_07" && chomper.LegacyId == "CHOMPER");
        var anims = chomper.StateAnimations!.ToDictionary(s => s.State);
        Check("stateAnimations: 1 anim_bite once 24fps; 2 anim_chew loop 15fps; 4 anim_swallow once 12fps; 5 anim_bite once 24fps",
            anims[1].Animation == "anim_bite" && !anims[1].Loop && Near(anims[1].RateFps, 24f) &&
            anims[2].Animation == "anim_chew" && anims[2].Loop && Near(anims[2].RateFps, 15f) &&
            anims[4].Animation == "anim_swallow" && !anims[4].Loop && Near(anims[4].RateFps, 12f) &&
            anims[5].Animation == "anim_bite" && !anims[5].Loop && Near(anims[5].RateFps, 24f));
        var c = chomper.FindComponent("meleeConsume")!;
        Check("meleeConsume: biteTicks 70 / digestTicks 4000 / swallowTicks 234 / biteAnimationTicks 105",
            c.GetInt("biteTicks", -1) == 70 && c.GetInt("digestTicks", -1) == 4000 &&
            c.GetInt("swallowTicks", -1) == 234 && c.GetInt("biteAnimationTicks", -1) == 105);
        Check("meleeConsume: biteCue=bigchomp; heavy legacy {23,32,25} -> splat + 40 damage; no swallow cue invented",
            c.GetString("biteCue", string.Empty) == "bigchomp" &&
            c.GetIntList("biteResistantLegacyIndices").SequenceEqual(new[] { 23, 32, 25 }) &&
            c.GetInt("biteResistantDamage", -1) == 40 && c.GetString("biteResistantCue", string.Empty) == "splat");
        Check("P_07 source shadow parameter is actor-local (-21,57) relative to original mY=rowY (r60: no +3 origin correction, height offset 0)",
            Near(chomper.Shadow!.OffsetX, -21f) && Near(chomper.Shadow.OffsetY, 57f) &&
            Near(chomper.Shadow.ScaleX, 1f) && Near(chomper.Shadow.ScaleY, 1f));
        var clip = _library.LoadDefinition("Chomper");
        var map = clip.Animations.ToDictionary(a => a.Name, a => (a.StartFrame, a.FrameCount), StringComparer.OrdinalIgnoreCase);
        Check("Chomper.json clips: anim_bite 25..49 (25f), anim_chew 50..65 (16f), anim_swallow 66..93 (28f), def fps=12",
            Near(clip.Fps, 12f) && map["anim_bite"] == (25, 25) && map["anim_chew"] == (50, 16) && map["anim_swallow"] == (66, 28));

        CheckAudioAndFoley();
    }

    private void CheckAudioAndFoley()
    {
        const string bigSha = "9dc564fbbe730541817bb4c5a602d991ba6f5de4b59622ba9d9c464afb4683f3";
        var director = AudioDirector.Instance;
        Check("AudioDirector autoload available", director is not null);
        if (director is null) return;
        var cues = typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IDictionary;
        Check("AudioDirector.Cues has dedicated bigchomp + splat; existing chomp kept for zombie eating",
            cues is not null && cues.Contains("bigchomp") && cues.Contains("splat") && cues.Contains("chomp"));
        var bigPath = director.ResolveSfxPath("bigchomp.ogg");
        Check("bigchomp.ogg resolves under runtime asset roots", bigPath is not null && File.Exists(bigPath));
        if (bigPath is null) return;
        Check("bigchomp.ogg is the original 11680-byte OGG (sha256 9dc564fb...)",
            new FileInfo(bigPath).Length == 11680 && Sha256(bigPath) == bigSha);
        var stream = AudioStreamOggVorbis.LoadFromFile(bigPath);
        Check("bigchomp.ogg decodes as Ogg Vorbis (non-silent duration)", stream is not null && stream.GetLength() > 0.05d);
        var chompPath = director.ResolveSfxPath("chomp.ogg");
        Check("chomp.ogg is a different file from bigchomp.ogg (the old wrong cue remains only for its own foley)",
            chompPath is not null && File.Exists(chompPath) && Sha256(chompPath) != bigSha);
        var startup = Path.Combine(_assets.AssetRoot, "sounds", "bigchomp.ogg");
        var battleAll = Path.GetFullPath(Path.Combine(_assets.AssetRoot, "..", "battle_all", "sounds", "bigchomp.ogg"));
        Check("startup_slice and battle_all mirrors both carry identical bigchomp.ogg",
            File.Exists(startup) && File.Exists(battleAll) && Sha256(startup) == bigSha && Sha256(battleAll) == bigSha);
    }

    private void RunSwallowTimeline()
    {
        var world = NewWorld("SwallowWorld");
        // r60: live plants use original mY=rowY=280 for row 2 (no rowY-3 origin).
        var plantHandle = Spawn(world, "P_07", 200f, 280f, 2, true);
        var zombieHandle = Spawn(world, "Z_01", 240f, 240f, 2, false);
        var plant = ActorOf<PlantActor>(world, plantHandle);
        var zombie = ActorOf<ZombieActor>(world, zombieHandle);
        var sprite = plant.Sprite!;
        var body = sprite.Body!;
        var shadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
        Check("real PlantActor bound: sprite reanim Chomper, idle anim_idle, tick-driven state flags reset",
            sprite.BodyDefinition?.Name == "Chomper" && body.CurrentAnimation?.Name == "anim_idle" &&
            plant.State.State == MeleeConsumeComponent.StateReady && plant.State.StateTimer == 0);

        // r60: actor root is original mY=rowY (280). Source DrawShadow parameter is
        // (mX-21, mY+57); scale 1 => top-left = parameter; actor-local (-21,+57); world (179,337).
        Check("P_07 real Sprite: shadow child exists, 86x36 texture, before Body in draw order, visible",
            shadow is not null && shadow.Texture is not null && shadow.Texture.GetWidth() == 86 &&
            shadow.Texture.GetHeight() == 36 && shadow.GetIndex() < body.GetIndex() && shadow.Visible);
        Check("P_07 shadow actor-local source parameter=(-21,57), Sprite offset=(0,0) scale=(1,1)",
            shadow is not null && Near(shadow.Position, new Vector2(-21f, 57f)) &&
            Near(sprite.Position, Vector2.Zero) && Near(sprite.Scale, Vector2.One));
        Check("P_07 shadow world top-left = (179,337) = (mX-21, rowY+57) with actor root (200,280)=original mY=rowY",
            shadow is not null && Near(plant.GlobalPosition, new Vector2(200f, 280f)) &&
            Near(shadow.GlobalPosition, new Vector2(179f, 337f)));
        Check("P_07 has no reanim offset that could shift shadow relative to body",
            chomperReanimOffsetIsZero());

        StepWorld(world); // tick 1: READY finds target, starts anim_bite at 24fps
        Check("tick1: READY -> BITING, timer=70, target bound",
            plant.State.State == MeleeConsumeComponent.StateBiting && plant.State.StateTimer == 70 &&
            plant.State.TargetHandle == zombie.Handle);
        Check("tick1: real body plays anim_bite, loop=false, 24fps, AutoAdvance=false, cursor advanced once to 0.24 (frame25)",
            body.CurrentAnimation?.Name == "anim_bite" && !body.AutoAdvance && Near(body.Speed * 12f, 24f) &&
            !body.IsFinished && Near(body.Cursor, 0.24f, 0.0005f) && body.CurrentGlobalFrame == 25);
        var biteSerial = body.PlaySerial;

        StepWorldTo(world, 70);
        Check("tick70: still BITING timer=1; anim_bite cursor=16.8 frame41; no cue/chomp yet; zombie alive",
            plant.State.State == MeleeConsumeComponent.StateBiting && plant.State.StateTimer == 1 &&
            body.CurrentAnimation?.Name == "anim_bite" && Near(body.Cursor, 16.8f, 0.002f) && body.CurrentGlobalFrame == 41 &&
            world.Host.Cues.Count == 0 && !world.Host.Reports.Any(r => r.Kind == "chomp") && zombie.State.IsAlive);

        StepWorld(world); // tick 71: countdown 0 -> bigchomp + FindTargetZombie -> DieWithLoot
        Check("tick71: exactly one BIGCHOMP cue (no chomp/gulp) and chomp scene event for swallowed zombie",
            world.Host.Cues.SequenceEqual(new[] { "bigchomp" }) &&
            world.Host.Reports.Any(r => r.Kind == "chomp" && r.Value == zombieHandle.Id));
        Check("tick71: DieWithLoot removed zombie from bridge same tick (ActiveCount=1, snapshot has only P_07)",
            world.Bridge.ActiveCount == 1 && world.Bridge.SnapshotActors().Count == 1 &&
            world.Bridge.SnapshotActors().All(s => s.IsPlant && s.Handle == plantHandle.Id));
        Check("tick71: swallowed state dead + RemoveRequested + ImmediateBodyRemoval; no death timeline/corpse fade",
            zombie.State.RemoveRequested && zombie.State.Health == 0 && zombie.State.Phase == ActorPhase.Dead &&
            zombie.State.ImmediateBodyRemoval && !zombie.State.DeathStarted && zombie.State.CorpseFade == -1 &&
            !zombie.State.HeadDropped && !zombie.State.ArmDropped);
        Check("tick71: swallowed zombie sprite hidden immediately; no AshCorpse/LimbParticle sibling spawned",
            zombie.Sprite is not null && !zombie.Sprite.Visible &&
            !world.Layer.GetChildren().OfType<AshCorpseNode>().Any() &&
            !world.Layer.GetChildren().OfType<LimbParticleNode>().Any());
        Check("tick71: no gulp/zombie_falling/zombie_died/limb cue emitted for swallow",
            !world.Host.Cues.Any(c => c != "bigchomp") &&
            !world.Host.Reports.Any(r => r.Kind is "HeadDropped" or "ArmDropped" or "Damaged"));
        Check("tick71: Chomper stays BITING (0xB hold) timer=35; anim_bite continues cursor 17.04 frame42, PlaySerial unchanged",
            plant.State.State == MeleeConsumeComponent.StateBiting && plant.State.StateTimer == 35 &&
            body.CurrentAnimation?.Name == "anim_bite" && Near(body.Cursor, 17.04f, 0.002f) &&
            body.CurrentGlobalFrame == 42 && !body.IsFinished && body.PlaySerial == biteSerial);

        StepWorldTo(world, 104);
        Check("tick104: still BITING/anim_bite cursor=24.96 frame49, not finished, never re-played",
            plant.State.State == MeleeConsumeComponent.StateBiting && body.CurrentAnimation?.Name == "anim_bite" &&
            Near(body.Cursor, 24.96f, 0.002f) && body.CurrentGlobalFrame == 49 && !body.IsFinished &&
            body.PlaySerial == biteSerial);
        StepWorld(world); // 105
        Check("tick105: body anim_bite just finished (cursor held at last frame 49); state still BITING timer=1 until next tick",
            plant.State.State == MeleeConsumeComponent.StateBiting && plant.State.StateTimer == 1 &&
            body.CurrentAnimation?.Name == "anim_bite" && body.IsFinished && Near(body.Cursor, 24.999f, 0.002f) &&
            body.CurrentGlobalFrame == 49 && body.PlaySerial == biteSerial);

        StepWorld(world); // 106 parse anim_chew REANIM_LOOP 15fps
        var chewSerial = body.PlaySerial;
        Check("tick106: GOT_ONE sees bite complete -> DIGESTING timer=4000; real body switches to anim_chew loop, 15fps, AutoAdvance=false",
            plant.State.State == MeleeConsumeComponent.StateDigesting && plant.State.StateTimer == 4000 &&
            body.CurrentAnimation?.Name == "anim_chew" && body.AutoAdvance == false && body.IsPlaying && !body.IsFinished &&
            Near(body.Speed * 12f, 15f) && body.CurrentGlobalFrame == 50 && Near(body.Cursor, 0.140625f, 0.0005f) &&
            body.PlaySerial > biteSerial);

        var frames = new HashSet<int> { body.CurrentGlobalFrame };
        var wraps = 0;
        var prev = body.Cursor;
        var chewCursors = new List<float> { body.Cursor };
        var serialStable = true;
        while (world.Tick < 4105)
        {
            StepWorld(world);
            if (body.CurrentAnimation?.Name != "anim_chew") break;
            if (body.PlaySerial != chewSerial) serialStable = false;
            if (body.Cursor < prev) wraps++;
            prev = body.Cursor;
            frames.Add(body.CurrentGlobalFrame);
            if (world.Tick <= 110) chewCursors.Add(body.Cursor);
            if (world.Tick == 120) frames.Add(body.CurrentGlobalFrame);
        }
        Check("chew tick107..110: cursor advances +0.140625 every 100Hz tick (0.28125, 0.421875, 0.5625, 0.703125) — not frozen/reset",
            chewCursors.Count == 5 && Near(chewCursors[1], 0.28125f, 0.001f) && Near(chewCursors[2], 0.421875f, 0.001f) &&
            Near(chewCursors[3], 0.5625f, 0.001f) && Near(chewCursors[4], 0.703125f, 0.001f));
        Check("chew ticks 106..4105: anim_chew loop stays the same ReanimPlayer (PlaySerial stable, AutoAdvance=false)",
            serialStable && body.PlaySerial == chewSerial && !body.AutoAdvance && !body.IsFinished && body.IsPlaying &&
            body.CurrentAnimation?.Name == "anim_chew");
        // REANIM_LOOP spans FrameCount-1 = 15 intervals: integer before-frames are 50..64,
        // with frame 65 as the interpolation target of the final interval before wrapping.
        Check($"chew 4000 ticks visits all 15 loop intervals/frames 50..64 and wraps ({wraps} wraps) — real animation not a still frame",
            frames.SetEquals(Enumerable.Range(50, 15)) && wraps >= 35);
        Check("tick4105: last DIGESTING tick: timer=1, still anim_chew (no early swallow)",
            plant.State.State == MeleeConsumeComponent.StateDigesting && plant.State.StateTimer == 1 &&
            body.CurrentAnimation?.Name == "anim_chew" && !body.AutoAdvance && body.PlaySerial == chewSerial);

        StepWorld(world); // 4106 parse anim_swallow one-shot 12fps
        var swallowSerial = body.PlaySerial;
        Check("tick4106: DIGESTING countdown 0 -> SWALLOWING timer=234; real body anim_swallow one-shot 12fps, cursor 0.12 frame66",
            plant.State.State == MeleeConsumeComponent.StateSwallowing && plant.State.StateTimer == 234 &&
            body.CurrentAnimation?.Name == "anim_swallow" && !body.AutoAdvance && body.IsPlaying && !body.IsFinished &&
            Near(body.Speed * 12f, 12f) && body.CurrentGlobalFrame == 66 && Near(body.Cursor, 0.12f, 0.0005f) &&
            body.PlaySerial > chewSerial);

        StepWorldTo(world, 4338);
        Check("tick4338: SWALLOWING timer=2; anim_swallow cursor=27.96 frame93, still playing not finished",
            plant.State.State == MeleeConsumeComponent.StateSwallowing && plant.State.StateTimer == 2 &&
            body.CurrentAnimation?.Name == "anim_swallow" && Near(body.Cursor, 27.96f, 0.002f) &&
            !body.IsFinished && body.CurrentGlobalFrame == 93 && body.PlaySerial == swallowSerial);
        StepWorld(world); // 4339
        Check("tick4339: swallow body just finished (cursor held 27.9999, frame93), state SWALLOWING timer=1; no new cue",
            plant.State.State == MeleeConsumeComponent.StateSwallowing && plant.State.StateTimer == 1 &&
            body.CurrentAnimation?.Name == "anim_swallow" && body.IsFinished && Near(body.Cursor, 27.999f, 0.002f) &&
            body.CurrentGlobalFrame == 93 && world.Host.Cues.SequenceEqual(new[] { "bigchomp" }));
        StepWorld(world); // 4340
        Check("tick4340: loopCount complete -> READY idle (anim_idle, AutoAdvance=true); only bigchomp was ever played",
            plant.State.State == MeleeConsumeComponent.StateReady && plant.State.StateTimer == 0 &&
            body.CurrentAnimation?.Name == "anim_idle" && body.AutoAdvance && !body.IsFinished &&
            world.Host.Cues.SequenceEqual(new[] { "bigchomp" }) &&
            shadow is not null && shadow.Visible);
        Check("full real-runtime cycle duration = 70 + 35 hold + 4000 digest + 234 swallow = 4339 ticks from acquisition",
            world.Tick == 4340);

        var z2 = Spawn(world, "Z_01", 245f, 240f, 2, false);
        StepWorld(world); // 4341
        Check("after READY a new zombie at +45 restarts the cycle: BITING timer70 anim_bite cursor0.24",
            plant.State.State == MeleeConsumeComponent.StateBiting && plant.State.StateTimer == 70 &&
            body.CurrentAnimation?.Name == "anim_bite" && Near(body.Cursor, 0.24f, 0.001f) &&
            plant.State.TargetHandle == z2.Id);
        world.Bridge.Clear();
    }

    private bool chomperReanimOffsetIsZero()
    {
        var p = _catalog.Get("P_07");
        return p.Reanim is { } r && Near(r.OffsetX, 0f) && Near(r.OffsetY, 0f) && Near(r.ScaleX, 1f) && Near(r.ScaleY, 1f);
    }

    private void RunMissTimeline()
    {
        var world = NewWorld("MissWorld");
        var plantHandle = Spawn(world, "P_07", 200f, 277f, 2, true);
        var zombieHandle = Spawn(world, "Z_01", 240f, 240f, 2, false);
        var plant = ActorOf<PlantActor>(world, plantHandle);
        var body = plant.Sprite!.Body!;
        StepWorld(world); // 1 acquire
        var serial = body.PlaySerial;
        world.Bridge.Remove(zombieHandle); // target disappears during the 70t wind-up
        StepWorldTo(world, 70);
        Check("miss setup tick70: still BITING anim_bite cursor16.8, no cue yet",
            plant.State.State == MeleeConsumeComponent.StateBiting && Near(body.Cursor, 16.8f, 0.002f) &&
            world.Host.Cues.Count == 0);
        StepWorld(world); // 71: miss
        Check("miss tick71: bigchomp cue fires, state MISSED timer35, no chomp scene event",
            world.Host.Cues.SequenceEqual(new[] { "bigchomp" }) &&
            plant.State.State == MeleeConsumeComponent.StateMissed && plant.State.StateTimer == 35 &&
            !world.Host.Reports.Any(r => r.Kind == "chomp") && !world.Host.Reports.Any(r => r.Kind == "Died"));
        Check("miss tick71: same anim_bite continues cursor17.04 frame42, PlaySerial unchanged (no restart)",
            body.CurrentAnimation?.Name == "anim_bite" && Near(body.Cursor, 17.04f, 0.002f) &&
            body.CurrentGlobalFrame == 42 && !body.IsFinished && body.PlaySerial == serial && !body.AutoAdvance);
        StepWorldTo(world, 105);
        Check("miss tick105: same clip finished (24.9999 frame49), state MISSED timer1, never re-played",
            plant.State.State == MeleeConsumeComponent.StateMissed && plant.State.StateTimer == 1 &&
            body.CurrentAnimation?.Name == "anim_bite" && body.IsFinished && body.CurrentGlobalFrame == 49 &&
            Near(body.Cursor, 24.999f, 0.002f) && body.PlaySerial == serial);
        StepWorld(world); // 106
        Check("miss tick106 -> READY idle anim_idle AutoAdvance=true; only bigchomp; no chomp/damage ever",
            plant.State.State == MeleeConsumeComponent.StateReady && body.CurrentAnimation?.Name == "anim_idle" &&
            body.AutoAdvance && world.Host.Cues.SequenceEqual(new[] { "bigchomp" }) &&
            !world.Host.Reports.Any(r => r.Kind is "chomp" or "Died"));
        world.Bridge.Clear();
    }

    private void RunHeavyTargetTimeline()
    {
        var world = NewWorld("GargWorld");
        var plantHandle = Spawn(world, "P_07", 200f, 277f, 2, true);
        var gargHandle = Spawn(world, "Z_24", 250f, 240f, 2, false);
        var plant = ActorOf<PlantActor>(world, plantHandle);
        var garg = ActorOf<ZombieActor>(world, gargHandle);
        var body = plant.Sprite!.Body!;
        var healthBefore = garg.State.Health;
        StepWorld(world);
        var serial = body.PlaySerial;
        StepWorldTo(world, 71);
        Check("Gargantuar tick71: cues bigchomp then splat; state MISSED timer35; zero ChompRequest/Died",
            world.Host.Cues.SequenceEqual(new[] { "bigchomp", "splat" }) &&
            plant.State.State == MeleeConsumeComponent.StateMissed && plant.State.StateTimer == 35 &&
            !world.Host.Reports.Any(r => r.Kind is "chomp" or "Died"));
        Check("Gargantuar tick71: still alive, full actor not removed, HP 3000->2960 (TakeDamage 40), no head/arm drop",
            garg.State.IsAlive && !garg.State.RemoveRequested && healthBefore == 3000 && garg.State.Health == 2960 &&
            !garg.State.HeadDropped && !garg.State.ArmDropped && world.Bridge.ActiveCount == 2 &&
            world.Bridge.SnapshotActors().Any(s => s.Handle == gargHandle.Id && s.IsAlive && s.Health == 2960));
        Check("Gargantuar tick71: plant keeps anim_bite cursor17.04, PlaySerial unchanged",
            body.CurrentAnimation?.Name == "anim_bite" && Near(body.Cursor, 17.04f, 0.002f) && body.PlaySerial == serial);
        StepWorldTo(world, 105);
        Check("Gargantuar tick105: anim_bite finished; still MISSED timer1",
            plant.State.State == MeleeConsumeComponent.StateMissed && plant.State.StateTimer == 1 && body.IsFinished);
        StepWorld(world); // 106
        Check("Gargantuar tick106: READY idle; Gargantuar still alive; only bigchomp+splat total",
            plant.State.State == MeleeConsumeComponent.StateReady && body.CurrentAnimation?.Name == "anim_idle" &&
            garg.State.IsAlive && garg.State.Health == 2960 && world.Bridge.ActiveCount == 2 &&
            world.Host.Cues.SequenceEqual(new[] { "bigchomp", "splat" }));
        world.Bridge.Clear();
    }

    private void RunArmoredSwallow()
    {
        var world = NewWorld("ArmorWorld");
        var plantHandle = Spawn(world, "P_07", 200f, 277f, 2, true);
        var zombieHandle = Spawn(world, "Z_03", 240f, 240f, 2, false);
        var plant = ActorOf<PlantActor>(world, plantHandle);
        var zombie = ActorOf<ZombieActor>(world, zombieHandle);
        var helmetBefore = zombie.State.HelmetHealth;
        Check("armored swallow setup: P_07 + buckethead with helmet health > 0",
            helmetBefore > 0 && zombie.State.IsAlive);
        StepWorldTo(world, 71);
        Check("buckethead swallowed at tick71 despite full health/helmet: removed same tick, no damage/drop event, helmet untouched",
            !zombie.State.IsAlive && zombie.State.RemoveRequested && zombie.State.ImmediateBodyRemoval &&
            zombie.State.Health == 0 && zombie.State.HelmetHealth == helmetBefore &&
            !zombie.State.ArmDropParticleRequested && !zombie.State.HeadDropParticleRequested &&
            zombie.Sprite is not null && !zombie.Sprite.Visible && world.Bridge.ActiveCount == 1 &&
            world.Host.Cues.SequenceEqual(new[] { "bigchomp" }) &&
            !world.Host.Reports.Any(r => r.Kind is "Damaged" or "ArmDropped" or "HeadDropped") &&
            !world.Layer.GetChildren().OfType<LimbParticleNode>().Any());
        world.Bridge.Clear();
    }

    // ------------------------------------------------------------ windowed stage evidence

    private void BuildStage()
    {
        AddChild(new ColorRect { Name = "Background", Color = new Color(0.33f, 0.55f, 0.24f), Size = new Vector2(800, 600), ZIndex = -100 });
        _stageStatus = new Label { Position = new Vector2(24, 20), Modulate = Colors.White, ZIndex = 90 };
        _stageStatus.AddThemeFontSizeOverride("font_size", 18);
        AddChild(_stageStatus);
    }

    private async Task CaptureStageAsync()
    {
        var dir = Path.IsPathRooted(_shotDir) ? _shotDir : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), _shotDir));
        Directory.CreateDirectory(dir);
        _assets = new LevelAssets();
        _catalog = ActorCatalog.LoadEmbedded();
        _library = _assets.ReanimLibrary!;
        var world = NewWorld("StageWorld");
        var plantHandle = Spawn(world, "P_07", 300f, 277f, 2, true);
        var zombieHandle = Spawn(world, "Z_01", 365f, 240f, 2, false);
        var plant = ActorOf<PlantActor>(world, plantHandle);
        var zombie = ActorOf<ZombieActor>(world, zombieHandle);
        var body = plant.Sprite!.Body!;

        await Shot(dir, "stage_00_idle.png", world, plant, zombie);
        StepWorldTo(world, 35);
        await Shot(dir, "stage_01_bite.png", world, plant, zombie);
        StepWorldTo(world, 71);
        await Shot(dir, "stage_02_commit.png", world, plant, zombie);
        StepWorldTo(world, 140);
        await Shot(dir, "stage_03_chew_a.png", world, plant, zombie);
        StepWorldTo(world, 149);
        await Shot(dir, "stage_04_chew_b.png", world, plant, zombie);
        StepWorldTo(world, 4200);
        await Shot(dir, "stage_05_swallow.png", world, plant, zombie);
        StepWorldTo(world, 4339);
        await Shot(dir, "stage_06_swallow_last.png", world, plant, zombie);
        StepWorldTo(world, 4340);
        await Shot(dir, "stage_07_ready.png", world, plant, zombie);
        GD.Print($"CHOM41 STAGE done ticks={world.Tick} cues=[{string.Join(",", world.Host.Cues)}] active={world.Bridge.ActiveCount}");
        GetTree().Quit(0);
    }

    private async Task Shot(string dir, string name, World world, PlantActor plant, ZombieActor zombie)
    {
        var body = plant.Sprite!.Body!;
        if (_stageStatus is not null)
            _stageStatus.Text = $"tick {world.Tick} | state {plant.State.State} | {body.CurrentAnimation?.Name} frame {body.CurrentGlobalFrame} cursor {body.Cursor:F3} | " +
                $"zombie alive={zombie.State.IsAlive} | cues [{string.Join(",", world.Host.Cues)}]";
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { GD.PrintErr("CHOM41 SHOT null image " + name); return; }
        var path = Path.Combine(dir, name);
        var error = image.SavePng(path);
        GD.Print($"CHOM41 SHOT {name} tick={world.Tick} state={plant.State.State} anim={body.CurrentAnimation?.Name} " +
                 $"frame={body.CurrentGlobalFrame} cursor={body.Cursor:F4} zombieAlive={zombie.State.IsAlive} error={error}");
    }

    private static bool Near(float a, float b, float eps = 0.0001f) => MathF.Abs(a - b) <= eps;
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.0001f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    private void Check(string label, bool condition)
    {
        _checks++;
        if (!condition) { _failures++; GD.PrintErr("CHOM41 CHECK FAIL " + label); }
        else GD.Print("CHOM41 CHECK PASS " + label);
    }
}
