using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r21-flag acceptance probe. Headless:
///   godot --headless --path . res://src/Dev/FlagZombieProbe.tscn
/// Windowed captures (writes 30/60 equal-tick frames + drop sequences to the folder):
///   godot --path . res://src/Dev/FlagZombieProbe.tscn -- --flag-shots=work/r21-flag/shots
/// </summary>
public partial class FlagZombieProbe : Node2D
{
    private ActorCatalog _catalog = null!;
    private LevelAssets _assets = null!;
    private ReanimAssetLibrary _library = null!;
    private int _checks;
    private int _failures;
    private string _shotsDir = string.Empty;
    private Node2D _checkRoot = null!;
    private Node2D? _stage;
    private readonly List<string> _parity30 = new();
    private readonly List<string> _parity60 = new();
    private readonly List<string> _parity144 = new();
    private readonly List<string> _summaryRows = new();

    private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok)
        {
            _failures++;
            GD.PrintErr("R21PROBE FAIL " + name + (detail.Length > 0 ? " | " + detail : ""));
        }
        GD.Print("R21PROBE " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static void Log(string s) => GD.Print("R21PROBE " + s);

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--flag-shots=", StringComparison.Ordinal))
                _shotsDir = arg["--flag-shots=".Length..];
        _assets = new LevelAssets();
        _catalog = ActorCatalog.LoadEmbedded();
        _library = _assets.ReanimLibrary!;
        if (_library is null) { GD.PrintErr("R21PROBE no reanim library"); GetTree().Quit(2); return; }
        _checkRoot = new Node2D { Name = "CheckRoot" };
        AddChild(_checkRoot);
        try
        {
            RunChecks();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R21PROBE EXCEPTION " + ex);
        }
        Log("SUMMARY checks=" + _checks + " failures=" + _failures);
        if (_shotsDir.Length > 0 && DisplayServer.GetName() != "headless")
        {
            SetProcess(false);
            _ = RunShotsAsync();
            return;
        }
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private Actor NewFlag(uint seed, long handle, Vector2? pos = null, Node? parent = null)
    {
        var host = new NullActorHost(seed);
        var p = pos ?? new Vector2(400f, 300f);
        var actor = Actor.Spawn(ActorId.Parse("Z_04"), _catalog, _library, p.X, p.Y, 2,
            aiEnabled: true, isPreview: false, host: host, handle: handle, parent: parent ?? _checkRoot);
        actor.ProcessMode = Node.ProcessModeEnum.Disabled;
        return actor;
    }

    private static IReadOnlyList<LimbParticleNode> Limbs(Actor actor) => ((ZombieActor)actor).LimbParticles;

    private static void Advance(Actor actor, NullActorHost host)
    {
        host.Advance();
        actor.Tick(host);
        // Mirror ActorSceneBridge.Tick's end-of-tick SyncTickDrivenLimbParticles for the
        // host-tick-driven dropped-flag particle (no real frame processing in headless).
        foreach (var particle in Limbs(actor))
            if (GodotObject.IsInstanceValid(particle) && !particle.ManualStep)
                particle.SyncToHostTick(host.Tick);
    }

    private static bool Near(Transform2D a, Transform2D b, float eps = 0.02f) =>
        (a.X - b.X).Length() < eps && (a.Y - b.Y).Length() < eps && (a.Origin - b.Origin).Length() < eps;

    private void RunChecks()
    {
        var flag = _catalog.GetZombie(1);
        var normal = _catalog.GetZombie(0);
        Check("Z_04 is FLAG_ZOMBIE, body Zombie", flag.Id == "Z_04" && flag.LegacyId == "FLAG_ZOMBIE" && flag.Reanim!.Body == "Zombie");
        var companionSpec = flag.Reanim!.Companion!;
        Check("companion data: FlagPole full loop 15fps base frame 0 attached to Zombie_flaghand",
            companionSpec.Reanim == "Zombie_FlagPole" && companionSpec.Animation == "anim_all" &&
            Math.Abs(companionSpec.RateFps - 15f) < 1e-4f && companionSpec.AttachBaseFrame == 0 &&
            companionSpec.AttachTrack == "Zombie_flaghand",
            companionSpec.Animation + " rate=" + F(companionSpec.RateFps) + " base=" + companionSpec.AttachBaseFrame);
        Check("SetupReanimLayers: anim_innerarm1..3 hidden, Zombie_innerarm_screendoor + Zombie_flaghand visible",
            new[] { "anim_innerarm1", "anim_innerarm2", "anim_innerarm3" }.All(t => flag.Reanim.HiddenTracks.Contains(t)) &&
            !flag.Reanim.HiddenTracks.Contains("Zombie_innerarm_screendoor") &&
            flag.Reanim.VisibleTracks.Contains("Zombie_innerarm_screendoor") &&
            flag.Reanim.VisibleTracks.Contains("Zombie_flaghand"));
        Check("shadow = normal zombie branch (+8,+100 plantshadow.png ground)",
            flag.Shadow is { Layer: "ground", Texture: "plantshadow.png" } s &&
            Math.Abs(s.OffsetX - normal.Shadow!.OffsetX) < 1e-4f && Math.Abs(s.OffsetY - normal.Shadow.OffsetY) < 1e-4f &&
            s.OffsetX == 8f && s.OffsetY == 100f,
            "off=(" + flag.Shadow!.OffsetX + "," + flag.Shadow.OffsetY + ")");
        Check("Z_04 has damageStates/death/mowerSquash; arm-alone does not drop flag",
            flag.DamageStates is not null && flag.Death is not null && flag.MowerSquash is not null);
        var poleDef = _library.LoadDefinition("Zombie_FlagPole");
        Check("Zombie_FlagPole definition: 12fps 13 frames 2 tracks, anim_all 0..12",
            poleDef.Fps == 12f && poleDef.TimelineFrames == 13 && poleDef.Tracks.Count == 2 &&
            poleDef.FindAnimation("anim_all") is { StartFrame: 0, EndFrame: 12, FrameCount: 13 });

        // ---- Playback, attachment base pose, 30/60/144 tick parity ----
        var actor = NewFlag(101, 1001);
        var host = (NullActorHost)GetHost(actor);
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var comp = sprite.Companion!;
        Check("companion player exists, plays anim_all, 15/12 speed=1.25, overlay initially identity",
            comp.CurrentAnimation?.Name == "anim_all" && Math.Abs(comp.Speed - 1.25f) < 1e-4f &&
            Near(comp.OverlayTransform, Transform2D.Identity, 0.01f) && comp.Visible);
        Check("flag3 art registered on FlagPole definition (arm-drop override available)",
            comp.Definition!.GetTexture("IMAGE_REANIM_ZOMBIE_FLAG3") is { } flag3Tex &&
            flag3Tex.SourcePath.Replace('\\', '/').EndsWith("Zombie_flag3.png", StringComparison.OrdinalIgnoreCase) &&
            comp.Definition.GetTexture("IMAGE_REANIM_ZOMBIE_FLAG1") is { } flag1Tex && !ReferenceEquals(flag1Tex.Texture, flag3Tex.Texture));
        Check("Z_04 spawned with fixed speed 0.45, pixelsPerUnit=1.0 and forced anim_walk2",
            Math.Abs(actor.State.Speed - 0.45f) < 1e-4f && actor.State.WalkAnimation == "anim_walk2" &&
            Math.Abs(flag.Walk!.PixelsPerUnit - 1f) < 1e-5f);
        Advance(actor, host);
        Check("first visual tick plays body anim_walk2", body.CurrentAnimation?.Name == "anim_walk2", body.CurrentAnimation?.Name ?? "null");
        bool hiddenOk = !body.IsTrackVisibleNow("anim_innerarm1") && !body.IsTrackVisibleNow("anim_innerarm2") &&
                        !body.IsTrackVisibleNow("anim_innerarm3");
        bool visibleOk = body.IsTrackVisibleNow("Zombie_flaghand") && body.IsTrackVisibleNow("Zombie_innerarm_screendoor") &&
                         comp.IsTrackVisibleNow("Zombie_flagpole") && comp.IsTrackVisibleNow("Zombie_flag");
        Check("flag-holding tracks drawn by Body; normal innerarm* hidden; companion pole+flag visible", hiddenOk && visibleOk,
            "vis=[" + string.Join(",", body.GetVisibleTrackNames()) + "] hidden=[" + string.Join(",", body.HiddenTracks) + "]");
        // Advance to a mid-walk2 frame where the old animation-start base frame differs from explicit frame 0.
        for (var i = 0; i < 20; i++) Advance(actor, host);
        actor.SyncVisualFrame();
        var expectedOverlay = body.GetAttachOverlayTransform("Zombie_flaghand", 0);
        var legacyWrongOverlay = body.GetAttachOverlayTransform("Zombie_flaghand");
        Check("companion overlay = Zombie_flaghand current matrix * inverse(global frame 0), explicit mFrameBasePose=0",
            Near(comp.OverlayTransform, expectedOverlay) && companionSpec.AttachBaseFrame == 0,
            "cursor=" + F(comp.Cursor) + " base0=" + expectedOverlay.Origin + " legacyStartFrame=" + legacyWrongOverlay.Origin +
            " (Zombie clips start from the same arm pose as frame 0, so the legacy value coincides here)");

        var parityA = RunParity(30, _parity30);
        var parityB = RunParity(60, _parity60);
        var parityC = RunParity(144, _parity144);
        var firstParityDiff = "-";
        if (parityA != parityB || parityB != parityC)
        {
            var sa = parityA.Split('|'); var sb = parityB.Split('|'); var sc = parityC.Split('|');
            for (var di = 0; di < Math.Max(sa.Length, Math.Max(sb.Length, sc.Length)); di++)
            {
                var va = di < sa.Length ? sa[di] : "-"; var vb = di < sb.Length ? sb[di] : "-"; var vc = di < sc.Length ? sc[di] : "-";
                if (va != vb || vb != vc) { firstParityDiff = "idx" + di + " 30=" + va + " 60=" + vb + " 144=" + vc; break; }
            }
        }
        Check("30/60/144 same board-tick samples: world X, walk cursor, companion cursor identical",
            parityA == parityB && parityB == parityC && _parity30.Count == 12 && _parity60.Count == 12 && _parity144.Count == 12,
            "samples=" + _parity30.Count + " sample[5]=" + (_parity30.Count > 5 ? _parity30[5] : "-") + " diff=" + firstParityDiff);

        // Check the 15fps 13-frame loop math at the common ticks.
        bool loopMath = true;
        var expectedSamples = new List<string>();
        var hostM = new NullActorHost(404);
        var loopActor = NewFlag(404, 1002);
        var compM = loopActor.Sprite!.Companion!;
        for (var n = 1; n <= 120; n++)
        {
            Advance(loopActor, hostM);
            var expected = n * (15f / 13f) * 0.01f * 12f % 12f;
            if (Math.Abs(compM.Cursor - expected) > 0.002f) loopMath = false;
            if (n is 10 or 20 or 30 or 40 or 50 or 60 or 70 or 80 or 90 or 100 or 110 or 120)
                expectedSamples.Add(n + ":" + F(compM.Cursor));
        }
        Check("Zombie_flag loop: cursor = ticks*0.01*15/13*12 mod 12 (15fps over 13 frames) across wrap",
            loopMath && compM.CurrentGlobalFrame >= 0,
            string.Join(" ", expectedSamples.Take(8)) + " frame=" + compM.CurrentGlobalFrame);
        _summaryRows.Add("loop_cursor " + string.Join(" ", expectedSamples));

        // External gait cursor changes (LevelScene house-entry winner: Bridge.Tick frozen,
        // SyncVisualFrame called directly) must still advance the attached flag once per change.
        var house = NewFlag(206, 1003, new Vector2(400f, 300f));
        var houseHost = (NullActorHost)GetHost(house);
        var houseComp = house.Sprite!.Companion!;
        for (var i = 0; i < 12; i++) Advance(house, houseHost);
        var houseBefore = houseComp.Cursor;
        var span = flag.Walk!.FrameCount - 1f;
        var gaitStep = house.State.WalkRateFps / 100f * (span / flag.Walk!.FrameCount);
        foreach (var ticksThisFrame in new[] { 1, 1, 1, 2, 2 })
        {
            var pos = (house.State.WalkLocalFrame + ticksThisFrame * gaitStep) % span;
            var nextFrame = (int)MathF.Floor(pos);
            house.State.WalkFrame = nextFrame;
            house.State.WalkFrameCursor = pos - nextFrame;
            house.SyncVisualFrame(); // no Actor.Tick / no OnSimulationTick (cutscene owner)
        }
        var houseExpected = (houseBefore + 7f * (15f / 13f) * 0.01f * 12f) % 12f;
        Check("external house-entry gait Sync (no Bridge.Tick, 1-2 cutscene ticks/frame) advances companion at 100Hz",
            Math.Abs(houseComp.Cursor - houseExpected) < 0.006f && houseComp.Visible,
            "before=" + F(houseBefore) + " after=" + F(houseComp.Cursor) + " expected=" + F(houseExpected) + " gaitStep=" + F(gaitStep));

        // ---- DropArm: art swap, flag still waving ----
        var armActor = NewFlag(202, 2001, new Vector2(400f, 300f));
        var armHost = (NullActorHost)GetHost(armActor);
        var armSprite = armActor.Sprite!;
        var armComp = armSprite.Companion!;
        var armBody = armSprite.Body!;
        for (var i = 0; i < 25; i++) Advance(armActor, armHost);
        var cursorBeforeArm = armComp.Cursor;
        ActorSimulation.ApplyDamage(armActor.State, 100, DamageKind.Normal, armHost); // 270 -> 170
        Advance(armActor, armHost);
        Check("DropArm (100 dmg -> 170 HP): flag kept attached & animating, art override Zombie_flag=FLAG3",
            armActor.State.ArmDropped && !armActor.State.HeadDropped && !armActor.State.FlagDropped &&
            armComp.Visible && armComp.TrackImageOverrides.TryGetValue("Zombie_flag", out var armSym) &&
            armSym == "IMAGE_REANIM_ZOMBIE_FLAG3" && armComp.IsTrackVisibleNow("Zombie_flag") &&
            armBody.IsTrackVisibleNow("Zombie_flaghand") && armBody.IsTrackVisibleNow("Zombie_innerarm_screendoor") &&
            Limbs(armActor).Count == 1 && Math.Abs(armComp.Cursor - cursorBeforeArm - (15f / 13f) * 0.01f * 12f) < 0.002f,
            "override=" + (armComp.TrackImageOverrides.TryGetValue("Zombie_flag", out var s0) ? s0 : "none") +
            " particles=" + Limbs(armActor).Count + " cursor=" + F(armComp.Cursor));

        // ---- DropHead -> DropFlag ----
        var preCenterLocal = armBody.GetTrackCenterLocal("Zombie_flaghand");
        var preCenterWorld = armSprite.ToGlobal(preCenterLocal);
        var cursorBeforeHead = armComp.Cursor;
        ActorSimulation.ApplyDamage(armActor.State, 85, DamageKind.Normal, armHost); // 170 -> 85 (<90)
        armActor.SyncVisualFrame(); // visual sync at same pose: spawn particles at the original track centres
        var flagNode = Limbs(armActor).FirstOrDefault(n => n.State?.Definition.Image == "reanim/Zombie_flag3.png");
        Check("DropHead triggers DropFlag: companion removed; flaghand + innerarm_screendoor hidden; anim_innerarm1..3 shown",
            armActor.State.HeadDropped && armActor.State.FlagDropped && !armComp.Visible &&
            armBody.HiddenTracks.Contains("Zombie_flaghand") && armBody.HiddenTracks.Contains("Zombie_innerarm_screendoor") &&
            armBody.IsTrackVisibleNow("anim_innerarm1") && armBody.IsTrackVisibleNow("anim_innerarm2") && armBody.IsTrackVisibleNow("anim_innerarm3"),
            "hidden=[" + string.Join(",", armBody.HiddenTracks) + "] visible=[" + string.Join(",", armBody.GetVisibleTrackNames()) + "]");
        var expectedFlagSpawn = preCenterWorld + new Vector2(6f, -45f);
        Check("Dropped flag particle spawned at Zombie_flaghand centre + (6,-45), renderOrder+1, texture Zombie_flag3",
            flagNode is not null && (flagNode.GlobalPosition - expectedFlagSpawn).Length() < 0.05f &&
            flagNode.ZIndex == armActor.ZIndex + 1 && flagNode.State is { Age: 1 } fs &&
            fs.Definition.Image == "reanim/Zombie_flag3.png" && fs.TrackDurationTicks == 100 && fs.Definition.DurationTicks == 50,
            flagNode is null ? "missing" : "got=" + flagNode.GlobalPosition + " want=" + expectedFlagSpawn + " parts=" + Limbs(armActor).Count);
        Check("DropHead still spawns head particle; arm+head+flag = 3 limb particles",
            Limbs(armActor).Count == 3 &&
            Limbs(armActor).Any(n => n.State?.Definition.Image == "particles/ZombieHead.png") &&
            Limbs(armActor).Any(n => n.State?.Definition.Image == "particles/ZombieArm.png"));
        Advance(armActor, armHost);
        Check("after drop tick: companion stays hidden, no new flag particles, body keeps walking without flag",
            !armComp.Visible && Limbs(armActor).Count == 3 && armBody.CurrentAnimation?.Name == "anim_walk2" &&
            Limbs(armActor).Any(n => n.State?.Definition.Image == "reanim/Zombie_flag3.png" && n.State.Age == 2));

        // ---- Lethal single hit (0 HP): DropArm skipped, DropHead+DropFlag happen ----
        var lethalActor = NewFlag(203, 2002, new Vector2(400f, 300f));
        var lethalHost = (NullActorHost)GetHost(lethalActor);
        Advance(lethalActor, lethalHost);
        ActorSimulation.ApplyDamage(lethalActor.State, 270, DamageKind.Normal, lethalHost);
        lethalActor.SyncVisualFrame();
        Check("lethal 270 normal hit: arm threshold skipped (Health 0), head+flag drop & particles spawned same tick",
            lethalActor.State.DeathStarted && !lethalActor.State.ArmDropped && lethalActor.State.HeadDropped &&
            lethalActor.State.FlagDropped && !lethalActor.Sprite!.Companion!.Visible &&
            Limbs(lethalActor).Count == 2 &&
            Limbs(lethalActor).Any(n => n.State?.Definition.Image == "reanim/Zombie_flag3.png") &&
            Limbs(lethalActor).Any(n => n.State?.Definition.Image == "particles/ZombieHead.png"),
            "particles=" + Limbs(lethalActor).Count + " deathAnim=" + lethalActor.State.DeathAnimation);

        // ---- MowDown: DropFlag at hit tick T, overlay, then head/arm at T+51 ----
        var mowActor = NewFlag(204, 2003, new Vector2(400f, 300f));
        var mowHost = (NullActorHost)GetHost(mowActor);
        var mowComp = mowActor.Sprite!.Companion!;
        var mowBody = mowActor.Sprite!.Body!;
        for (var i = 0; i < 20; i++) Advance(mowActor, mowHost);
        var mowCenter = mowBody.GetTrackCenterLocal("Zombie_flaghand");
        var mowCenterWorld = mowActor.Sprite!.ToGlobal(mowCenter);
        Check("MowDown hit: ApplyDamage(Mower) enters squash + FlagDropped immediately, head/arm still attached",
            mowActor.ApplyDamage(1800, DamageKind.Mower) && mowActor.State.MowerSquashStarted &&
            mowActor.State.FlagDropped && !mowActor.State.HeadDropped && !mowActor.State.ArmDropped && mowComp.Visible);
        mowActor.SyncVisualFrame();
        var mowFlagNode = Limbs(mowActor).FirstOrDefault(n => n.State?.Definition.Image == "reanim/Zombie_flag3.png");
        Check("MowDown T visual: companion removed/hand tracks off, one flag particle at flaghand centre+offset",
            !mowComp.Visible && mowBody.HiddenTracks.Contains("Zombie_flaghand") &&
            mowBody.IsTrackVisibleNow("anim_innerarm1") && Limbs(mowActor).Count == 1 &&
            mowFlagNode is not null && (mowFlagNode.GlobalPosition - (mowCenterWorld + new Vector2(6f, -45f))).Length() < 0.05f,
            "particles=" + Limbs(mowActor).Count);
        bool earlyDrop = false;
        for (var i = 1; i <= 50; i++)
        {
            Advance(mowActor, mowHost);
            // The flag particle is tick-driven and expires at Age 50 (tracking list removes it on
            // the next tick); no head/arm particle may appear before T+51.
            if (mowActor.State.HeadDropped || mowActor.State.ArmDropped ||
                Limbs(mowActor).Any(n => n.State?.Definition.Image != "reanim/Zombie_flag3.png")) earlyDrop = true;
        }
        var mowFlagState = mowFlagNode?.State;
        Check("MowDown T+1..T+50: no second flag, no early head/arm drop; flag particle dies at age 50",
            !earlyDrop && mowFlagState is { Age: 50, Expired: true } &&
            Math.Abs(mowFlagState.SystemNormalizedTime - 1f) < 1e-4f && Math.Abs(mowFlagState.Alpha) < 1e-4f &&
            Math.Abs(mowFlagState.NormalizedTime - 50f / 99f) < 1e-3f,
            "trackingCount=" + Limbs(mowActor).Count + " flagAge=" + (mowFlagState?.Age.ToString() ?? "-") +
            " updates=" + mowActor.State.MowerSquashUpdates + " sysT=" + F(mowFlagState?.SystemNormalizedTime ?? -1f) +
            " particleT=" + F(mowFlagState?.NormalizedTime ?? -1f) + " alpha=" + F(mowFlagState?.Alpha ?? -1f));
        Advance(mowActor, mowHost);
        Check("MowDown T+51: UpdateMowered sets head+arm drops (2 new particles), removes actor; flag was already gone",
            mowActor.State.RemoveRequested && mowActor.State.HeadDropped && mowActor.State.ArmDropped &&
            mowActor.State.FlagDropped && !mowComp.Visible &&
            Limbs(mowActor).Any(n => n.State?.Definition.Image == "particles/ZombieHead.png") &&
            Limbs(mowActor).Any(n => n.State?.Definition.Image == "particles/ZombieArm.png"),
            "limbs=" + Limbs(mowActor).Count + " remove=" + mowActor.State.RemoveRequested);

        // ---- Shadow and walk data parity with EN assets ----
        Check("anim_walk2 ground data used for movement; Z_04 uses same 47 sample array as Z_01",
            flag.Walk!.AlternativeGroundX.SequenceEqual(normal.Walk!.AlternativeGroundX) &&
            flag.Walk.ForceAlternative && flag.Walk.AlternativeGroundX.Count == 47 &&
            Math.Abs(flag.Walk.AnimRateFps(0.45f, "anim_walk2") - 0.45f * (47f / 49.8f) * 47f) < 0.001f,
            "rate=" + F(flag.Walk.AnimRateFps(0.45f, "anim_walk2")));
        _summaryRows.Add("loop_cursor " + string.Join(" ", expectedSamples));
        _summaryRows.Add("parity 30=" + _parity30.Count + " 60=" + _parity60.Count + " 144=" + _parity144.Count + " identical=" + (parityA == parityB && parityB == parityC));
        _summaryRows.Add("flag_particle age50 expired=" + (mowFlagNode?.State is { Expired: true }));
    }

    private static IActorHost GetHost(Actor actor)
    {
        var f = typeof(Actor).GetField("Host", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (IActorHost)f!.GetValue(actor)!;
    }

    private string RunParity(int fps, List<string> samples)
    {
        samples.Clear();
        var actor = NewFlag(777, 3000 + fps, new Vector2(700f, 280f));
        var host = (NullActorHost)GetHost(actor);
        var clock = new ActorFrameClock();
        var comp = actor.Sprite!.Companion!;
        var body = actor.Sprite.Body!;
        var targets = new[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120 };
        var ti = 0;
        for (var f = 0; f < fps * 3 && ti < targets.Length; f++)
        {
            var steps = clock.Advance(1.0 / fps);
            for (var i = 0; i < steps; i++) Advance(actor, host);
            while (ti < targets.Length && clock.Tick >= targets[ti])
            {
                if (clock.Tick != targets[ti])
                    throw new Exception("clock overshot parity target " + targets[ti] + " fps=" + fps + " tick=" + clock.Tick);
                samples.Add(targets[ti] + ":" + F(actor.State.X) + ":" + F(body.Cursor) + ":" + F(comp.Cursor));
                ti++;
            }
        }
        if (ti != targets.Length)
            throw new Exception("parity sampler missed targets fps=" + fps + " ticks=" + samples.Count);
        return string.Join("|", samples);
    }

    // ---------------- windowed screenshots ----------------
    public override void _Draw()
    {
        // Flat lawn-like backdrop for readable screenshots; not used by the game runtime.
        DrawRect(new Rect2(0, 0, 800, 600), new Color(0.40f, 0.60f, 0.30f));
        DrawRect(new Rect2(0, 220, 800, 2), new Color(0.32f, 0.50f, 0.24f));
        DrawRect(new Rect2(0, 330, 800, 2), new Color(0.32f, 0.50f, 0.24f));
    }

    private Node2D NewStage()
    {
        _stage?.Free();
        _stage = new Node2D { Name = "FlagStage" };
        AddChild(_stage);
        MoveChild(_stage, 0);
        return _stage;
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
        if (err != Error.Ok) Check("capture " + name, false, "SavePng " + err);
        Log("SHOT " + name + " error=" + err);
        return err == Error.Ok;
    }

    private async Task RunShotsAsync()
    {
        try
        {
            Log("shots start dir=" + _shotsDir);
            _checkRoot.Free();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            _ = NewStage();
            // 30/60 equal tick walking frames (ticks 10..120; the 15fps flag cycle = 60 ticks).
            foreach (var fps in new[] { 30, 60 })
            {
                NewStage();
                var actor = NewFlag(4242, 4000 + fps, new Vector2(390f, 330f), _stage);
                var host = (NullActorHost)GetHost(actor);
                var clock = new ActorFrameClock();
                var targets = Enumerable.Range(1, 12).Select(i => i * 10).ToArray();
                var ti = 0;
                var guard = 0;
                while (ti < targets.Length && guard++ < 5000)
                {
                    var steps = clock.Advance(1.0 / fps);
                    for (var i = 0; i < steps; i++) Advance(actor, host);
                    while (ti < targets.Length && clock.Tick >= targets[ti])
                    {
                        if (clock.Tick != targets[ti]) throw new Exception("clock overshot target " + targets[ti] + " at fps " + fps + " tick=" + clock.Tick);
                        actor.SyncVisualFrame();
                        var comp = actor.Sprite!.Companion!;
                        var state = actor.State;
                        _summaryRows.Add("shot fps=" + fps + " tick=" + clock.Tick + " x=" + F(state.X) + " walk=" + state.WalkAnimation +
                                         " bodyCursor=" + F(actor.Sprite.Body!.Cursor) + " flagCursor=" + F(comp.Cursor) +
                                         " flagFrame=" + comp.CurrentGlobalFrame + " compVisible=" + comp.Visible);
                        await CaptureAsync("walk_fps" + fps + "_t" + targets[ti].ToString("D3") + ".png");
                        ti++;
                    }
                }
            }
            // Drop sequences at 60 fps sampling / explicit 100 Hz ticks.
            await CaptureDropShotsAsync();
            Log("shots done");
            File.WriteAllLines(Path.Combine(_shotsDir, "probe_summary.txt"), _summaryRows);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R21PROBE SHOTS EXCEPTION " + ex);
        }
        Log("SUMMARY_WITH_SHOTS checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task CaptureDropShotsAsync()
    {
        // 1) DropArm at 60fps: damaged flag art still waving in hand.
        NewStage();
        var a = NewFlag(5151, 5101, new Vector2(390f, 340f), _stage);
        var ah = (NullActorHost)GetHost(a);
        for (var i = 0; i < 36; i++) Advance(a, ah);
        ActorSimulation.ApplyDamage(a.State, 100, DamageKind.Normal, ah);
        Advance(a, ah);
        a.SyncVisualFrame();
        await CaptureAsync("state_fps60_arm_drop.png");
        _summaryRows.Add("state arm_drop tick=37 hp=" + a.State.Health + " arm=" + a.State.ArmDropped + " flagDropped=" + a.State.FlagDropped +
                         " override=" + (a.Sprite!.Companion!.TrackImageOverrides.TryGetValue("Zombie_flag", out var sym) ? sym : "none"));

        // 2) DropHead -> DropFlag series: fresh actor, damage at tick 37, then sample.
        NewStage();
        var h = NewFlag(5151, 5102, new Vector2(390f, 340f), _stage);
        var hh = (NullActorHost)GetHost(h);
        for (var i = 0; i < 36; i++) Advance(h, hh);
        ActorSimulation.ApplyDamage(h.State, 100, DamageKind.Normal, hh);
        Advance(h, hh);
        ActorSimulation.ApplyDamage(h.State, 85, DamageKind.Normal, hh);
        Advance(h, hh);
        h.SyncVisualFrame();
        var advanced = 0;
        foreach (var offset in new[] { 0, 5, 12, 22, 34, 40, 48 })
        {
            for (var i = advanced; i < offset; i++) Advance(h, hh);
            advanced = offset;
            h.SyncVisualFrame();
            await CaptureAsync("dropflag_fps60_t" + (37 + offset).ToString("D3") + ".png");
            var fn = Limbs(h).FirstOrDefault(n => n.State?.Definition.Image == "reanim/Zombie_flag3.png");
            _summaryRows.Add("dropflag t=" + (37 + offset) + " compVisible=" + h.Sprite!.Companion!.Visible +
                             " limbs=" + Limbs(h).Count + " flagAge=" + (fn?.State?.Age.ToString() ?? "gone") +
                             " flagAlpha=" + F(fn?.State?.Alpha ?? -1f) +
                             " flagPos=" + (fn is null ? "-" : fn.GlobalPosition.X.ToString("0.##", CultureInfo.InvariantCulture) + "," + fn.GlobalPosition.Y.ToString("0.##", CultureInfo.InvariantCulture)));
        }

        // 3) Mower hit: DropFlag at T, not at head-loss T+51.
        NewStage();
        var m = NewFlag(5151, 5103, new Vector2(390f, 340f), _stage);
        var mh = (NullActorHost)GetHost(m);
        for (var i = 0; i < 30; i++) Advance(m, mh);
        m.ApplyDamage(1800, DamageKind.Mower);
        m.SyncVisualFrame();
        for (var i = 0; i <= 40; i++)
        {
            if (i > 0) Advance(m, mh);
            m.SyncVisualFrame();
            if (i is 0 or 8 or 20 or 40)
                await CaptureAsync("mower_fps60_t" + (30 + i).ToString("D3") + ".png");
            if (i is 0 or 8 or 20 or 40)
                _summaryRows.Add("mower t=" + (30 + i) + " compVisible=" + m.Sprite!.Companion!.Visible + " limbs=" + Limbs(m).Count +
                                 " head=" + m.State.HeadDropped + " arm=" + m.State.ArmDropped + " remove=" + m.State.RemoveRequested);
        }
    }
}
