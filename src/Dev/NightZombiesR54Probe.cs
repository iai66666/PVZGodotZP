using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r54 night-zombie probe. Uses the real LevelRuntime + ActorSceneBridge + ZombieActor/Sprite
/// with a synthetic 5-row night level (no shipped level id), real startup_slice reanim JSON/PNGs,
/// real LevelAudioBridge cue log and real 100 Hz stepping.
///   Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/NightZombiesR54Probe.tscn
/// </summary>
public partial class NightZombiesR54Probe : Node2D
{
    private int _checks;
    private int _failures;
    private LevelAssets _assets = null!;
    private GameData _data = null!;
    private ActorCatalog _catalog = null!;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "NIGHTZ54 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        try
        {
            _assets = new LevelAssets();
            _data = GameDataLoader.LoadEmbedded();
            _catalog = ActorCatalog.LoadEmbedded();
            RunAssetChecks();
            RunNewspaper();
            RunFootball();
            RunScreenDoor();
            RunDancer();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("NIGHTZ54 EXCEPTION " + ex);
        }
        GD.Print($"NIGHTZ54 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunAssetChecks()
    {
        var lib = _assets.ReanimLibrary;
        Check("startup_slice ReanimLibrary loaded", lib is not null);
        if (lib is null) return;
        foreach (var (name, clips, tracks) in new[]
        {
            ("Zombie_paper", new[] { "anim_gasp", "anim_walk_nopaper", "anim_eat_nopaper", "anim_walk", "anim_eat" }, new[] { "Zombie_paper_paper", "anim_head1" }),
            ("Zombie_football", new[] { "anim_walk", "anim_eat", "anim_idle", "anim_death" }, new[] { "zombie_football_helmet", "anim_hair" }),
            ("Zombie_Jackson", new[] { "anim_moonwalk", "anim_point", "anim_walk", "anim_armraise", "anim_eat", "anim_death" }, new[] { "anim_moonwalk", "anim_point", "anim_armraise" }),
            ("Zombie_dancer", new[] { "anim_walk", "anim_armraise", "anim_eat", "anim_death" }, new[] { "anim_walk", "anim_armraise" }),
        })
        {
            try
            {
                var def = lib.LoadDefinition(name);
                var missingClips = clips.Where(c => def.FindAnimation(c) is null).ToList();
                var missingTracks = tracks.Where(t => def.FindTrack(t) is null).ToList();
                Check($"reanim {name}: clips {string.Join(",", clips)} + tracks present", missingClips.Count == 0 && missingTracks.Count == 0,
                    $"missingClips=[{string.Join(",", missingClips)}] missingTracks=[{string.Join(",", missingTracks)}]");
            }
            catch (Exception ex)
            {
                Check($"reanim {name} loads", false, ex.Message);
            }
        }
        Check("EN dancer split: lead Jackson has moonwalk/point, backup Dancer has neither",
            lib.LoadDefinition("Zombie_Jackson").FindAnimation("anim_moonwalk") is not null &&
            lib.LoadDefinition("Zombie_dancer").FindAnimation("anim_moonwalk") is null &&
            lib.LoadDefinition("Zombie_dancer").FindAnimation("anim_point") is null);
        foreach (var rel in new[]
        {
            "reanim/textures/reanim/Zombie_paper_madhead.png", "reanim/textures/reanim/Zombie_paper_paper2.png",
            "reanim/textures/reanim/Zombie_paper_paper3.png", "reanim/textures/reanim/Zombie_football_helmet2.png",
            "reanim/textures/reanim/Zombie_football_helmet3.png", "reanim/textures/reanim/Zombie_screendoor2.png",
            "reanim/textures/reanim/Zombie_screendoor3.png", "reanim/textures/reanim/Zombie_Jackson_body1.png",
            "reanim/textures/reanim/Zombie_dancer_body1.png",
            "sounds/newspaper_rip.ogg", "sounds/plastichit.ogg", "sounds/plastichit2.ogg", "sounds/shieldhit.ogg", "sounds/shieldhit2.ogg",
        })
            Check("asset " + rel, File.Exists(Path.Combine(_assets.AssetRoot, rel.Replace('/', Path.DirectorySeparatorChar))));
    }

    private Rig NewRig(uint seed, string name)
    {
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1, Id = "r54-night-zombie-synthetic-" + name, Area = 1, Sub = 1, Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "night", Rows = 5, PlayableRows = new List<int> { 0, 1, 2, 3, 4 } },
            StartingSun = 50,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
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
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "NightZ54Layer_" + name };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer,
            seed: seed, playerName: "NightZ54", deferStartupAudio: false,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser)
            runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 3000)
            runtime.Step();
        return new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer };
    }

    private (ActorSceneHandle Handle, Actor Actor) SpawnZombie(Rig rig, string actorId, float x, int row, bool ai = true)
    {
        var y = ((IActorHost)rig.Bridge).GetRowY(row);
        var h = rig.Bridge.Spawn(new ActorSpawnRequest(actorId, x, y, row, ai, false, string.Empty, Array.Empty<string>()));
        var node = rig.Layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.Handle == h.Id);
        return (h, (Actor?)node!);
    }

    private static void DisposeRig(Rig rig)
    {
        rig.Bridge.Clear();
        rig.Layer.QueueFree();
    }

    private static int CountParticles(Rig rig, string namePart) =>
        rig.Layer.GetChildren().OfType<LimbParticleNode>().Count(p => p.Name.ToString().Contains(namePart));

    private void RunNewspaper()
    {
        var rig = NewRig(0x5406u, "newspaper");
        Check("newspaper: real night LevelRuntime reached Battle + ActorSceneBridge renders",
            rig.Runtime.Phase == LevelPhase.Battle && rig.Bridge.RendersVisuals, $"phase={rig.Runtime.Phase}");
        var (h, actor) = SpawnZombie(rig, "Z_06", 620f, 2);
        var state = rig.Bridge.TryGetActorState(h.Id);
        Check("Z_06 real ZombieActor bound with Zombie_paper body + paper visible",
            state is not null && actor is not null && actor.Sprite?.BodyDefinition?.Name == "Zombie_paper" &&
            actor.Sprite!.Body!.IsTrackVisibleNow("Zombie_paper_paper") && state.ShieldHealth == 150,
            $"body={actor?.Sprite?.BodyDefinition?.Name} shield={state?.ShieldHealth}");
        if (state is null || actor?.Sprite is null) { DisposeRig(rig); return; }
        var sp = actor.Sprite;
        var mark = rig.Audio.CueLog.Count;
        rig.Bridge.ApplyDamageToActor(h.Id, 20, DamageKind.Normal);
        rig.Runtime.Step();
        Check("newspaper partial hit: shield130, no rip, paper1 image", state.ShieldHealth == 130 &&
            !rig.Audio.CueLog.Skip(mark).Contains("newspaper_rip") && actor.Sprite.Body.IsTrackVisibleNow("Zombie_paper_paper"),
            $"shield={state.ShieldHealth} cues=[{string.Join(",", rig.Audio.CueLog.Skip(mark))}]");
        rig.Bridge.ApplyDamageToActor(h.Id, 40, DamageKind.Normal);
        rig.Runtime.Step();
        var img1 = string.Empty;
        Check("newspaper stage1 (<100, <2/3): PAPER2 override on Zombie_paper_paper",
            state.ShieldHealth == 90 && sp.Body!.TrackImageOverrides.TryGetValue("Zombie_paper_paper", out img1) &&
            img1 == "IMAGE_REANIM_ZOMBIE_PAPER_PAPER2", $"shield={state.ShieldHealth} img={img1}");
        rig.Bridge.ApplyDamageToActor(h.Id, 50, DamageKind.Normal);
        rig.Runtime.Step();
        var img2 = string.Empty;
        Check("newspaper stage2 (<50, <1/3): PAPER3 override",
            state.ShieldHealth == 40 && sp.Body!.TrackImageOverrides.TryGetValue("Zombie_paper_paper", out img2) &&
            img2 == "IMAGE_REANIM_ZOMBIE_PAPER_PAPER3", $"shield={state.ShieldHealth} img={img2}");
        mark = rig.Audio.CueLog.Count;
        rig.Bridge.ApplyDamageToActor(h.Id, 40, DamageKind.Normal);
        rig.Runtime.Step();
        var breakCues = rig.Audio.CueLog.Skip(mark).ToList();
        Check("newspaper shield reaches 0 on breaking hit: FOLEY_NEWSPAPER_RIP in real cue log, body270 intact",
            state.ShieldHealth == 0 && state.ShieldType == 0 && state.Health == 270 && breakCues.Contains("newspaper_rip"),
            $"shield={state.ShieldHealth} body={state.Health} cues=[{string.Join(",", breakCues)}]");
        Check("newspaper DropShield visuals: paper track hidden, paper drop particle spawned",
            !sp.Body!.IsTrackVisibleNow("Zombie_paper_paper") && sp.Body.HiddenTracks.Contains("Zombie_paper_paper") &&
            CountParticles(rig, "Zombie_paper_paper") > 0, $"particles={CountParticles(rig, "Zombie_paper_paper")}");
        Check("newspaper simulation phase after break = MADDENING (timer163) and gasping anim_gasp",
            state.State == NewspaperComponent.StateMaddending && state.StateTimer == 163 && state.WalkBlocked &&
            sp.Body.CurrentAnimation?.Name == "anim_gasp" && state.Health == 270,
            $"state={state.State} timer={state.StateTimer} anim={sp.Body.CurrentAnimation?.Name}");
        var xGasp = state.X;
        for (var i = 0; i < 80; i++) rig.Runtime.Step();
        Check("newspaper gasp holds X and anim_gasp cursor stays within 13-frame clip at 8fps (80 ticks≈6.4 frames)",
            MathF.Abs(state.X - xGasp) < 0.001f && state.State == NewspaperComponent.StateMaddending &&
            state.StateTimer == 83 && sp.Body.CurrentAnimation?.Name == "anim_gasp" &&
            sp.Body.Cursor is > 5.5f and < 7.3f, $"x={state.X} timer={state.StateTimer} cursor={sp.Body.Cursor:F2}");
        var guard = 0;
        while (state.State != NewspaperComponent.StateMad && guard++ < 300) rig.Runtime.Step();
        Check("newspaper gasp completes after 163 ticks -> MAD: speed .89...91, anim_walk_nopaper, MADHEAD override",
            state.State == NewspaperComponent.StateMad && state.Speed is >= 0.89f and <= 0.91f &&
            sp.Body.CurrentAnimation?.Name == "anim_walk_nopaper" &&
            sp.HasTrackImageOverride("anim_head1") && sp.Body.TrackImageOverrides["anim_head1"] == "IMAGE_REANIM_ZOMBIE_PAPER_MADHEAD" &&
            rig.Audio.CueLog.Contains("newspaper_rarrgh"),
            $"state={state.State} speed={state.Speed:F3} anim={sp.Body.CurrentAnimation?.Name} cuesLast={rig.Audio.CueLog.LastOrDefault()}");
        var xMad = state.X;
        for (var i = 0; i < 25; i++) rig.Runtime.Step();
        Check("newspaper MAD walks left with paperless clip; speed remains .89...91",
            state.X < xMad - 10f && state.Speed is >= 0.89f and <= 0.91f && sp.Body.CurrentAnimation?.Name == "anim_walk_nopaper",
            $"x={xMad:F1}->{state.X:F1} speed={state.Speed:F3} anim={sp.Body.CurrentAnimation?.Name}");
        DisposeRig(rig);
    }

    private void RunFootball()
    {
        var rig = NewRig(0x5408u, "football");
        var (h, actor) = SpawnZombie(rig, "Z_08", 620f, 1);
        var state = rig.Bridge.TryGetActorState(h.Id);
        Check("football: Zombie_football reanim bound (24 PNGs), helmet1400/type3, speed .66-.68",
            actor?.Sprite?.BodyDefinition?.Name == "Zombie_football" && state is not null && state.HelmetHealth == 1400 &&
            state.HelmetType == 3 && state.Speed is >= 0.66f and <= 0.68f &&
            MathF.Abs(actor.Sprite.Scale.X - 1f) < 0.001f && !sp_IsVisible(actor.Sprite.Body!, "anim_hair"),
            $"body={actor?.Sprite?.BodyDefinition?.Name} helm={state?.HelmetHealth} ht={state?.HelmetType} speed={state?.Speed:F3}");
        if (state is null || actor?.Sprite is null) { DisposeRig(rig); return; }
        var sp = actor.Sprite;
        // r61: Football keeps its original 50px-wide body rect (left = zX+50). A PEA spawned
        // at zX+1 (right edge X+40) needs several board ticks to reach that real boundary, so
        // each shot is advanced until the armor/body actually loses HP. Return every cue from
        // spawn through the impact tick; do not hard-code a one-Step hit and do not relax the
        // exact helmet / body / cue-count expectations below.
        List<string> FirePeaUntilFootballHit()
        {
            var helmBefore = state.HelmetHealth;
            var bodyBefore = state.Health;
            var cueMark = rig.Audio.CueLog.Count;
            rig.Runtime.SpawnProjectile(new ActorProjectileRequest(0, "PEA", state.X + 1f, state.Y + 40f, state.Row, 3.33f, 20));
            var waited = 0;
            while (state.HelmetHealth == helmBefore && state.Health == bodyBefore && waited < 60)
            {
                rig.Runtime.Step();
                waited++;
            }
            if (state.HelmetHealth == helmBefore && state.Health == bodyBefore)
                throw new InvalidOperationException($"football PEA did not hit within {waited} ticks: helm={state.HelmetHealth} body={state.Health} x={state.X:F2}");
            return rig.Audio.CueLog.Skip(cueMark).ToList();
        }
        // Real LevelRuntime projectile path: 24 PEA hits (480 dmg) -> helmet 920 (<933) stage1.
        var cues = new List<string>();
        for (var hit = 1; hit <= 24; hit++)
            cues.AddRange(FirePeaUntilFootballHit());
        rig.Runtime.Step(); // the visual sync for the last impact runs at the next board tick
        Check("football real PEA x24: helmet920, plastichit+hit impact cues reused on every hit",
            state.HelmetHealth == 920 && state.Health == 270 && cues.Count(c => c == "plastichit") == 24 && cues.Count(c => c == "hit") == 24 && !cues.Contains("shield_hit"),
            $"helm={state.HelmetHealth} body={state.Health} plast={cues.Count(c => c == "plastichit")} hit={cues.Count(c => c == "hit")}");
        Check("football stage1 (<933): helmet track override HELMET2, helmet still visible",
            sp.Body!.TrackImageOverrides.TryGetValue("zombie_football_helmet", out var f1) && f1 == "IMAGE_REANIM_ZOMBIE_FOOTBALL_HELMET2" &&
            sp.Body.IsTrackVisibleNow("zombie_football_helmet"), $"override={f1}");
        // 26 more PEA hits -> helmet400 (<466) stage2, then 20 more break it at 0.
        for (var hit = 1; hit <= 26; hit++)
            _ = FirePeaUntilFootballHit();
        rig.Runtime.Step(); // the visual sync for the last impact runs at the next board tick
        var f2 = string.Empty;
        Check("football stage2 (<466): HELMET3 override; helmet remains",
            state.HelmetHealth == 400 && sp.Body.TrackImageOverrides.TryGetValue("zombie_football_helmet", out f2) &&
            f2 == "IMAGE_REANIM_ZOMBIE_FOOTBALL_HELMET3" && sp.Body.IsTrackVisibleNow("zombie_football_helmet"), $"helm={state.HelmetHealth} override={f2}");
        var breakMark = rig.Audio.CueLog.Count;
        for (var hit = 1; hit <= 20; hit++)
            _ = FirePeaUntilFootballHit();
        rig.Runtime.Step(); // sync the helmet-drop visuals at the next board tick
        var breakCues = rig.Audio.CueLog.Skip(breakMark).ToList();
        Check("football helmet breaks on 70th hit (exact 1400): plastichit+hit still played (pre-hit helmet type), body270",
            state.HelmetHealth == 0 && state.HelmetType == 0 && state.Health == 270 &&
            breakCues.Count(c => c == "plastichit") == 20 && breakCues.Count(c => c == "hit") == 20,
            $"helm={state.HelmetHealth} body={state.Health} plast={breakCues.Count(c => c == "plastichit")} hit={breakCues.Count(c => c == "hit")}");
        Check("football DropHelm: helmet hidden, anim_hair restored, ZombieHelmet drop particle spawned",
            !sp.Body.IsTrackVisibleNow("zombie_football_helmet") && sp.Body.HiddenTracks.Contains("zombie_football_helmet") &&
            sp.Body.IsTrackVisibleNow("anim_hair") && CountParticles(rig, "zombie_football_helmet") > 0,
            $"hair={sp.Body.IsTrackVisibleNow("anim_hair")} particles={CountParticles(rig, "zombie_football_helmet")}");
        var post = FirePeaUntilFootballHit();
        Check("football 71st hit after helmet gone: only plain 'hit', no plastichit",
            post.Contains("hit") && !post.Contains("plastichit") && state.Health == 250, $"cues=[{string.Join(",", post)}] body={state.Health}");
        DisposeRig(rig);
    }

    private static bool sp_IsVisible(ReanimPlayer player, string track) => player.IsTrackVisibleNow(track);

    private void RunScreenDoor()
    {
        var rig = NewRig(0x5407u, "screendoor");
        var (h, actor) = SpawnZombie(rig, "Z_07", 620f, 2);
        var state = rig.Bridge.TryGetActorState(h.Id);
        Check("screen door: shield1100/type1, body270, generic Zombie reanim, door visible and normal arms hidden while attached",
            actor?.Sprite?.BodyDefinition?.Name == "Zombie" && state is not null && state.ShieldHealth == 1100 && state.ShieldType == 1 &&
            actor.Sprite!.Body!.IsTrackVisibleNow("anim_screendoor") && actor.Sprite.Body.IsTrackVisibleNow("Zombie_outerarm_screendoor") &&
            !actor.Sprite.Body.IsTrackVisibleNow("Zombie_outerarm_lower") && !actor.Sprite.Body.IsTrackVisibleNow("anim_innerarm1"),
            $"shield={state?.ShieldHealth} door={actor?.Sprite?.Body?.IsTrackVisibleNow("anim_screendoor")} arm={actor?.Sprite?.Body?.IsTrackVisibleNow("Zombie_outerarm_lower")}");
        if (state is null || actor?.Sprite is null) { DisposeRig(rig); return; }
        var sp = actor.Sprite;
        var mark = rig.Audio.CueLog.Count;
        rig.Runtime.SpawnProjectile(new ActorProjectileRequest(0, "PEA", state.X + 1f, state.Y + 40f, state.Row, 3.33f, 20));
        rig.Runtime.Step();
        var cues1 = rig.Audio.CueLog.Skip(mark).ToList();
        Check("screen door 1 real PEA: shield1080 + hit then shield_hit reuse",
            state.ShieldHealth == 1080 && state.Health == 270 && cues1.Contains("hit") && cues1.Contains("shield_hit") && !cues1.Contains("plastichit") &&
            cues1.IndexOf("hit") < cues1.IndexOf("shield_hit"), $"cues=[{string.Join(",", cues1)}] shield={state.ShieldHealth}");
        rig.Bridge.ApplyDamageToActor(h.Id, 400, DamageKind.Normal);
        rig.Runtime.Step();
        var s1 = string.Empty;
        Check("screen door stage1 (<733): SCREENDOOR2 on anim_screendoor",
            state.ShieldHealth == 680 && sp.Body!.TrackImageOverrides.TryGetValue("anim_screendoor", out s1) && s1 == "IMAGE_REANIM_ZOMBIE_SCREENDOOR2" &&
            sp.Body.IsTrackVisibleNow("anim_screendoor"), $"shield={state.ShieldHealth} img={s1}");
        rig.Bridge.ApplyDamageToActor(h.Id, 400, DamageKind.Normal);
        rig.Runtime.Step();
        var s2 = string.Empty;
        Check("screen door stage2 (<366): SCREENDOOR3",
            state.ShieldHealth == 280 && sp.Body.TrackImageOverrides.TryGetValue("anim_screendoor", out s2) && s2 == "IMAGE_REANIM_ZOMBIE_SCREENDOOR3" &&
            sp.Body.IsTrackVisibleNow("anim_screendoor"), $"shield={state.ShieldHealth} img={s2}");
        rig.Bridge.ApplyDamageToActor(h.Id, 280, DamageKind.Normal);
        rig.Runtime.Step();
        Check("screen door shield0: door board+door arms hidden, normal arms restored, ZombieDoor particle spawned, body270",
            state.ShieldHealth == 0 && state.ShieldType == 0 && state.Health == 270 &&
            !sp.Body.IsTrackVisibleNow("anim_screendoor") && !sp.Body.IsTrackVisibleNow("Zombie_outerarm_screendoor") &&
            !sp.Body.IsTrackVisibleNow("Zombie_innerarm_screendoor") && sp.Body.IsTrackVisibleNow("Zombie_outerarm_lower") &&
            sp.Body.IsTrackVisibleNow("anim_innerarm1") && CountParticles(rig, "anim_screendoor") > 0,
            $"door={sp.Body.IsTrackVisibleNow("anim_screendoor")} arm={sp.Body.IsTrackVisibleNow("Zombie_outerarm_lower")} particle={CountParticles(rig, "anim_screendoor")}");
        var before = rig.Audio.CueLog.Count;
        rig.Runtime.SpawnProjectile(new ActorProjectileRequest(0, "PEA", state.X + 1f, state.Y + 40f, state.Row, 3.33f, 20));
        rig.Runtime.Step();
        var post = rig.Audio.CueLog.Skip(before).ToList();
        Check("screen door hit after shield gone: only plain hit, no shield_hit",
            post.Contains("hit") && !post.Contains("shield_hit") && state.Health == 250, $"cues=[{string.Join(",", post)}] body={state.Health}");
        DisposeRig(rig);
    }

    private void RunDancer()
    {
        var rig = NewRig(0x5409u, "dancer");
        var (h, actor) = SpawnZombie(rig, "Z_09", 600f, 2);
        var dancer = rig.Bridge.TryGetActorState(h.Id);
        Check("dancer: real ZombieActor + Zombie_Jackson reanim at r94 product scale .9 (original .8; DANCING_IN opposite mirror X=-.9), health500, state DANCING_IN, timer300..311, speed .5",
            actor?.Sprite?.BodyDefinition?.Name == "Zombie_Jackson" && MathF.Abs(actor.Sprite.Scale.X + 0.9f) < 0.001f &&
            dancer is not null && dancer.Health == 500 && dancer.State == DancerComponent.StateDancingIn &&
            dancer.StateTimer is >= 300 and <= 311 && MathF.Abs(dancer.Speed - 0.5f) < 0.001f && !dancer.Variant,
            $"body={actor?.Sprite?.BodyDefinition?.Name} scale={actor?.Sprite?.Scale.X} state={dancer?.State} timer={dancer?.StateTimer} speed={dancer?.Speed:F3}");
        if (dancer is null || actor?.Sprite is null) { DisposeRig(rig); return; }
        var dsp = actor.Sprite;
        for (var i = 0; i < 12; i++) rig.Runtime.Step(); // _ground x is flat for frames 0..2, then steps left
        Check("dancer moonwalk: clip plays at fixed 24fps and moves left from its ground delta",
            dsp.Body!.CurrentAnimation?.Name == "anim_moonwalk" && MathF.Abs(dancer.WalkRateFps - 24f) < 0.001f && dancer.X < 600f,
            $"anim={dsp.Body.CurrentAnimation?.Name} rate={dancer.WalkRateFps:F2} x={dancer.X:F2}");
        var xBeforeSnap = dancer.X;
        var guard = 0;
        while (dancer.State == DancerComponent.StateDancingIn && guard++ < 500) rig.Runtime.Step();
        Check("dancer enters SNAPPING after 300+Rand(12) ticks: walk stopped, speed .45, anim_point PLAY_ONCE_AND_HOLD holds",
            dancer.State == DancerComponent.StateSnapping && dancer.StateTimer == 42 && MathF.Abs(dancer.Speed - 0.45f) < 0.001f &&
            dsp.Body.CurrentAnimation?.Name == "anim_point" && dsp.Body.AutoAdvance == false && !dsp.Body.IsFinished,
            $"state={dancer.State} timer={dancer.StateTimer} speed={dancer.Speed:F3} anim={dsp.Body.CurrentAnimation?.Name} auto={dsp.Body.AutoAdvance}");
        var snapTicks = 0;
        while (dancer.State == DancerComponent.StateSnapping && snapTicks < 100) { rig.Runtime.Step(); snapTicks++; }
        var snapshots = ((IActorCombatBridge)rig.Bridge).SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
        Check("dancer snap lasts 42 ticks then summons four real Z_10 actors through ActorSceneBridge (5 zombies total)",
            snapTicks == 42 && dancer.State == DancerComponent.StateHold && dancer.StateTimer == 200 && snapshots.Count == 5 &&
            snapshots.Count(s => s.ActorId == "Z_10") == 4 && dancer.FollowerHandles.Length == 4 && dancer.FollowerHandles.All(f => f != 0),
            $"snapTicks={snapTicks} zombies={snapshots.Count} followers=[{string.Join(",", dancer.FollowerHandles)}]");
        var backups = dancer.FollowerHandles.Select(f => rig.Bridge.TryGetActorState((int)f)).ToList();
        var backupNodes = dancer.FollowerHandles.Select(f => rig.Layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.Handle == f)).ToList();
        Check("backup actors are real ZombieActor with Zombie_dancer reanim at r94 product scale .9 (original .8), state RISING, altitude -200, timer150, related leader",
            backups.All(b => b is not null) && backups.All(b => b!.ActorId.Value == "Z_10" && b.State == BackupDancerComponent.StateRising &&
                b.StateTimer == 150 && MathF.Abs(b.Altitude + 200f) < 0.001f && b.RelatedLeaderHandle == dancer.Handle &&
                MathF.Abs(b.Speed - 0.45f) < 0.001f && !b.Variant) &&
            backupNodes.All(n => n is not null && n.Sprite?.BodyDefinition?.Name == "Zombie_dancer" && MathF.Abs(n.Sprite.Scale.X - 0.9f) < 0.001f),
            string.Join(";", backups.Select(b => $"id={b?.ActorId} state={b?.State} alt={b?.Altitude:F1} timer={b?.StateTimer} body={backupNodes[backups.IndexOf(b)]?.Sprite?.BodyDefinition?.Name}")));
        if (backups.Any(b => b is null) || backupNodes.Any(n => n is null)) { DisposeRig(rig); return; }
        var expectedRows = new[] { dancer.Row - 1, dancer.Row + 1, dancer.Row, dancer.Row };
        var xs = (float)MathF.Truncate(dancer.X);
        var expectedX = new[] { xs, xs, xs - 100f, xs + 100f };
        Check("dancer four backups: row -1/+1 at dancer X, same row at X-100/X+100; summon slots 0..3",
            Enumerable.Range(0, 4).All(i => backups[i]!.Row == expectedRows[i] && MathF.Abs(backups[i]!.X - expectedX[i]) < 0.001f && backups[i]!.SummonSlot == i),
            string.Join(";", Enumerable.Range(0, 4).Select(i => $"#{i} row={backups[i]!.Row} x={backups[i]!.X:F0} slot={backups[i]!.SummonSlot}")));
        var b0 = backups[0]!;
        var b0node = backupNodes[0]!;
        Check("backup rising is frozen at anim_walk speed0 and r94 product sprite bodyY = base 4 - Altitude (starts +204; original .8 base 16 => +216)",
            b0node.Sprite!.Body!.CurrentAnimation?.Name == "anim_walk" && MathF.Abs(b0node.Sprite.Body.Speed) < 0.001f &&
            MathF.Abs(b0node.Sprite.Position.Y - 204f) < 0.01f,
            $"anim={b0node.Sprite.Body.CurrentAnimation?.Name} spd={b0node.Sprite.Body.Speed} spriteY={b0node.Sprite.Position.Y:F2}");
        for (var i = 0; i < 75; i++) rig.Runtime.Step();
        Check("backup mid-rise 75 ticks: altitude≈-100, r94 product sprite bodyY≈+104 (base 4 +100; original .8 +116), still RISING and held",
            b0.State == BackupDancerComponent.StateRising && MathF.Abs(b0.Altitude + 100f) < 1.5f && b0.StateTimer == 75 &&
            MathF.Abs(b0node.Sprite.Position.Y - 104f) < 2f && b0.StateTimer > 0,
            $"alt={b0.Altitude:F2} timer={b0.StateTimer} spriteY={b0node.Sprite.Position.Y:F2}");
        for (var i = 0; i < 75; i++) rig.Runtime.Step();
        Check("backup after 150 rise ticks: altitude0, sprite bodyY back to r94 product pivot-corrected root 4 (original .8: 16), state DANCING_LEFT",
            b0.State == BackupDancerComponent.StateDancingLeft && MathF.Abs(b0.Altitude) < 0.001f &&
            MathF.Abs(b0node.Sprite.Position.Y - 4f) < 0.01f, $"state={b0.State} alt={b0.Altitude:F2} spriteY={b0node.Sprite.Position.Y:F2}");
        Check("dancer still HOLD after its 200 tick hold starts (50 ticks remaining at backup rise completion)",
            dancer.State == DancerComponent.StateHold && dancer.StateTimer == 50 && dsp.Body.CurrentAnimation?.Name == "anim_point",
            $"state={dancer.State} timer={dancer.StateTimer} anim={dsp.Body.CurrentAnimation?.Name}");
        var b0x = b0.X;
        var d0x = dancer.X;
        for (var i = 0; i < 60; i++) rig.Runtime.Step();
        Check("after hold ends dancer rejoins DANCING_LEFT; backup walks during global walk frames (0..11)",
            dancer.State == DancerComponent.StateDancingLeft && b0.X < b0x - 5f && dancer.X < d0x - 2f,
            $"dancerState={dancer.State} backup {b0x:F1}->{b0.X:F1} dancer {d0x:F1}->{dancer.X:F1} tick={rig.Runtime.Tick} frame={NightZombieRules.DanceFrame(rig.Runtime.Tick)}");
        // Advance until the shared global dance enters arm-raise frames (12..22).
        guard = 0;
        while (NightZombieRules.DanceFrame(rig.Runtime.Tick) < 12 && guard++ < 500) rig.Runtime.Step();
        rig.Runtime.Step();
        var frameRaise = NightZombieRules.DanceFrame(rig.Runtime.Tick);
        var heldDancer = dancer.X;
        var heldBackup = b0.X;
        for (var i = 0; i < 25; i++) rig.Runtime.Step();
        Check("global dance frames 12..22: dancer+backups arm-raise (18fps) and hold X still",
            NightZombieRules.DanceFrame(rig.Runtime.Tick) >= 12 && dancer.WalkBlocked && b0.WalkBlocked &&
            MathF.Abs(dancer.X - heldDancer) < 0.001f && MathF.Abs(b0.X - heldBackup) < 0.001f &&
            dsp.Body.CurrentAnimation?.Name == "anim_armraise" && b0node.Sprite.Body!.CurrentAnimation?.Name == "anim_armraise" &&
            MathF.Abs(dsp.Body.Speed - 1.5f) < 0.01f, $"frame={NightZombieRules.DanceFrame(rig.Runtime.Tick)} dx={dancer.X - heldDancer:F2} db={b0.X - heldBackup:F2} anims={dsp.Body.CurrentAnimation?.Name}/{b0node.Sprite.Body.CurrentAnimation?.Name} speed={dsp.Body.Speed:F2}");
        DisposeRig(rig);
    }

    private sealed class Rig
    {
        public LevelRuntime Runtime = null!;
        public ActorSceneBridge Bridge = null!;
        public LevelAudioBridge Audio = null!;
        public Node2D Layer = null!;
    }
}
