using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r24-cone development probe: real Z_02 Actor + startup_slice reanim library. Verifies
/// data-driven helmet stage overrides (246 remains cone1, 245/123 cone2, 122/1 cone3),
/// zero-health hide/restore, the traffic-cone drop particle and FPS-independent stepping.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/ConeArmorR24Probe.tscn
/// </summary>
public partial class ConeArmorR24Probe : Node2D
{
    private ActorCatalog _catalog = null!;
    private LevelAssets _assets = null!;
    private ReanimAssetLibrary _library = null!;
    private Node2D _checkRoot = null!;
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok)
        {
            _failures++;
            GD.PrintErr("CONER24 FAIL " + name + (detail.Length > 0 ? " | " + detail : ""));
        }
        GD.Print("CONER24 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static string F(float v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        try
        {
            _catalog = ActorCatalog.LoadEmbedded();
            _assets = new LevelAssets();
            _library = _assets.ReanimLibrary ?? throw new InvalidOperationException("no reanim library");
            GD.Print("CONER24 assetRoot=" + _assets.AssetRoot);
            _checkRoot = new Node2D { Name = "CheckRoot" };
            AddChild(_checkRoot);
            RunChecks();
        }
        catch (Exception ex)
        {
            // Always quit on bad catalog/assets; otherwise an exception inside _Ready leaves
            // a headless Godot process alive until the caller times out.
            _failures++;
            GD.PrintErr("CONER24 EXCEPTION " + ex);
        }
        GD.Print("CONER24 SUMMARY checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private Actor NewActor(string id, uint seed, long handle, out NullActorHost host)
    {
        host = new NullActorHost(seed);
        var actor = Actor.Spawn(ActorId.Parse(id), _catalog, _library, 380f, 320f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: handle, parent: _checkRoot);
        actor.ProcessMode = Node.ProcessModeEnum.Disabled;
        return actor;
    }

    private void Advance(Actor actor, NullActorHost host)
    {
        host.Advance();
        actor.Tick(host);
        SyncParticles(_checkRoot, host.Tick);
    }

    private static void SyncParticles(Node parent, int hostTick)
    {
        foreach (var child in parent.GetChildren())
        {
            if (child is LimbParticleNode { ManualStep: false } particle && GodotObject.IsInstanceValid(particle) && !particle.IsQueuedForDeletion())
                particle.SyncToHostTick(hostTick);
        }
    }

    private List<LimbParticleNode> Particles()
    {
        var result = new List<LimbParticleNode>();
        foreach (var child in _checkRoot.GetChildren())
        {
            // Armor drops are tick-driven app-layer particles. ZombieActor's ordinary arm/head
            // drops are ManualStep particles owned by the actor and deliberately excluded here.
            if (child is LimbParticleNode { ManualStep: false } particle && GodotObject.IsInstanceValid(particle) && !particle.IsQueuedForDeletion())
                result.Add(particle);
        }
        return result;
    }

    private void RunChecks()
    {
        var z02 = _catalog.Get("Z_02");
        var z03 = _catalog.Get("Z_03");
        Check("data is opt-in: Z_02 cone armorAppearance declared; Z_03 bucket armorAppearance declared separately",
            z02.ArmorAppearance?.Helmet is not null && z03.ArmorAppearance?.Helmet?.Track == "anim_bucket");

        // Load the shared Zombie body through an untouched buckethead first. The stock
        // images map only has cone1; the cone2/3 aliases must come from armor data.
        var bucket = NewActor("Z_03", 8101u, 8101, out var bucketHost);
        Advance(bucket, bucketHost);
        var bucketBody = bucket.Sprite!.Body!;
        Check("stock Zombie definition has cone1 but not cone2/cone3 before armor alias registration",
            bucketBody.Definition!.GetTexture("IMAGE_REANIM_ZOMBIE_CONE1") is not null &&
            bucketBody.Definition.GetTexture("IMAGE_REANIM_ZOMBIE_CONE2") is null &&
            bucketBody.Definition.GetTexture("IMAGE_REANIM_ZOMBIE_CONE3") is null);
        bucket.ApplyDamage(1000);
        bucket.SyncVisualFrame();
        // r24/S15-110: Z_03 now opts into bucket armorAppearance (1100 HP). A 1000 hit leaves
        // helmet=100 (<366=floor(1100/3)), so the same generic armor code selects bucket3.
        Check("Z_03 bucket 1100->100 helmet: stage2 override IMAGE_REANIM_ZOMBIE_BUCKET3, bucket visible, no drop yet",
            bucket.State.HelmetHealth == 100 && bucket.State.Health == 270 &&
            string.Equals(bucketBody.CurrentAnimation?.Name, bucket.State.WalkAnimation, StringComparison.OrdinalIgnoreCase) &&
            bucketBody.TrackImageOverrides.TryGetValue("anim_bucket", out var bucketStage) && bucketStage == "IMAGE_REANIM_ZOMBIE_BUCKET3" &&
            !bucketBody.HiddenTracks.Contains("anim_bucket") && bucketBody.IsTrackVisibleNow("anim_bucket") && Particles().Count == 0,
            "helmet=" + bucket.State.HelmetHealth + " body=" + bucket.State.Health + " anim=" + (bucketBody.CurrentAnimation?.Name ?? "null") + "/" + bucket.State.WalkAnimation + " override=" + bucketBody.TrackImageOverrides.Count + " hiddenBucket=" + bucketBody.HiddenTracks.Contains("anim_bucket") + " visibleBucket=" + bucketBody.IsTrackVisibleNow("anim_bucket") + " particles=" + Particles().Count);

        var actor = NewActor("Z_02", 2024u, 2024, out var host);
        Advance(actor, host);
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var cone2 = body.Definition!.GetTexture("IMAGE_REANIM_ZOMBIE_CONE2");
        var cone3 = body.Definition.GetTexture("IMAGE_REANIM_ZOMBIE_CONE3");
        Check("armor appearance registered cone2/cone3 aliases with distinct 59x57 PNG sources",
            cone2 is not null && cone3 is not null && !ReferenceEquals(cone2.Texture, cone3.Texture) &&
            cone2.SourcePath.Replace('\\', '/').EndsWith("Zombie_cone2.png", StringComparison.OrdinalIgnoreCase) &&
            cone3.SourcePath.Replace('\\', '/').EndsWith("Zombie_cone3.png", StringComparison.OrdinalIgnoreCase),
            (cone2?.SourcePath ?? "null") + " / " + (cone3?.SourcePath ?? "null"));
        Check("initial Z_02: helmet 370/body 270, anim_walk, cone visible, hair hidden, cone1 (no override), no particle",
            actor.State.HelmetHealth == 370 && actor.State.Health == 270 &&
            actor.State.HelmetMaxHealth == 370 &&
            string.Equals(body.CurrentAnimation?.Name, actor.State.WalkAnimation, StringComparison.OrdinalIgnoreCase) && body.IsTrackVisibleNow("anim_cone") &&
            body.HiddenTracks.Contains("anim_hair") && !body.TrackImageOverrides.ContainsKey("anim_cone") &&
            Particles().Count == 0,
            "anim=" + (body.CurrentAnimation?.Name ?? "null") + "/" + actor.State.WalkAnimation + " visibleCone=" + body.IsTrackVisibleNow("anim_cone") + " hiddenHair=" + body.HiddenTracks.Contains("anim_hair") + " overrides=" + body.TrackImageOverrides.Count + " particles=" + Particles().Count);

        actor.ApplyDamage(100);
        actor.SyncVisualFrame();
        Check("helmet 370->270: stage0, cone1 stays, body untouched, no particle",
            actor.State.HelmetHealth == 270 && actor.State.Health == 270 &&
            !body.TrackImageOverrides.ContainsKey("anim_cone") && body.IsTrackVisibleNow("anim_cone") && Particles().Count == 0);

        actor.ApplyDamage(24);
        actor.SyncVisualFrame();
        Check("helmet 270->246: 246 is not below floor(370*2/3)=246, still stage0 cone1",
            actor.State.HelmetHealth == 246 && actor.State.Health == 270 &&
            !body.TrackImageOverrides.ContainsKey("anim_cone") && Particles().Count == 0);

        actor.ApplyDamage(1);
        actor.SyncVisualFrame();
        Check("helmet 246->245: stage1 override anim_cone -> IMAGE_REANIM_ZOMBIE_CONE2, still drawn",
            actor.State.HelmetHealth == 245 && actor.State.Health == 270 &&
            body.TrackImageOverrides.TryGetValue("anim_cone", out var firstOverride) &&
            firstOverride == "IMAGE_REANIM_ZOMBIE_CONE2" && body.IsTrackVisibleNow("anim_cone") && Particles().Count == 0,
            "override=" + (body.TrackImageOverrides.TryGetValue("anim_cone", out var ov1) ? ov1 : "<none>"));

        var cursorStage1 = body.Cursor;
        for (var i = 0; i < 5; i++)
            Advance(actor, host);
        Check("stage1 override survives 5 animation ticks and walk cursor advances",
            actor.State.HelmetHealth == 245 && actor.State.Health == 270 &&
            Math.Abs(body.Cursor - cursorStage1) > 0.0001f &&
            body.TrackImageOverrides.TryGetValue("anim_cone", out var persisted1) && persisted1 == "IMAGE_REANIM_ZOMBIE_CONE2" &&
            body.IsTrackVisibleNow("anim_cone"),
            "cursor " + F(cursorStage1) + " -> " + F(body.Cursor));

        actor.ApplyDamage(122);
        actor.SyncVisualFrame();
        Check("helmet 245->123: 123 is not below floor(370/3)=123, stays stage1 cone2",
            actor.State.HelmetHealth == 123 && actor.State.Health == 270 &&
            body.TrackImageOverrides.TryGetValue("anim_cone", out var stillCone2) && stillCone2 == "IMAGE_REANIM_ZOMBIE_CONE2" && Particles().Count == 0);

        actor.ApplyDamage(1);
        actor.SyncVisualFrame();
        Check("helmet 123->122: stage2 override anim_cone -> IMAGE_REANIM_ZOMBIE_CONE3",
            actor.State.HelmetHealth == 122 && actor.State.Health == 270 &&
            body.TrackImageOverrides.TryGetValue("anim_cone", out var thirdOverride) && thirdOverride == "IMAGE_REANIM_ZOMBIE_CONE3" &&
            body.IsTrackVisibleNow("anim_cone") && Particles().Count == 0,
            "override=" + (body.TrackImageOverrides.TryGetValue("anim_cone", out var ov3) ? ov3 : "<none>"));

        var cursorStage2 = body.Cursor;
        for (var i = 0; i < 4; i++)
            Advance(actor, host);
        Check("stage2 override survives 4 animation ticks and walk cursor advances",
            actor.State.HelmetHealth == 122 && body.TrackImageOverrides.TryGetValue("anim_cone", out var persisted2) &&
            persisted2 == "IMAGE_REANIM_ZOMBIE_CONE3" && Math.Abs(body.Cursor - cursorStage2) > 0.0001f &&
            body.IsTrackVisibleNow("anim_cone"),
            "cursor " + F(cursorStage2) + " -> " + F(body.Cursor));

        // DropHelm samples GetTrackPosition(anim_cone) before hiding it. Capture that
        // expected world point from the same live pose the Actor uses.
        var expectedSpawnWorld = sprite.ToGlobal(body.GetTrackCenterLocal("anim_cone"));
        var tickAtDrop = host.Tick;
        actor.ApplyDamage(122);
        actor.SyncVisualFrame();
        var dropped = Particles();
        Check("helmet 122->0: all 370 absorbed, body stays 270/alive, z-index still above zombie",
            actor.State.HelmetHealth == 0 && actor.State.HelmetMaxHealth == 370 &&
            actor.State.Health == 270 && actor.State.IsAlive && Particles().Count == 1 &&
            dropped.Count == 1 && dropped[0].Name == "ArmorDropParticle_helmet_anim_cone" &&
            dropped[0].ZIndex == actor.ZIndex + 1,
            "helmet=" + actor.State.HelmetHealth + " body=" + actor.State.Health + " z=" + (dropped.Count > 0 ? dropped[0].ZIndex : -1) + "/actor " + actor.ZIndex);
        Check("depleted: anim_cone hidden permanently, anim_hair restored and now actually drawn",
            body.HiddenTracks.Contains("anim_cone") && !body.IsTrackVisibleNow("anim_cone") &&
            !body.HiddenTracks.Contains("anim_hair") && body.IsTrackVisibleNow("anim_hair"),
            "visible=[" + string.Join(",", body.GetVisibleTrackNames()) + "] hidden=[" + string.Join(",", body.HiddenTracks) + "]");

        LimbParticleNode? helmetParticle = dropped.Count > 0 ? dropped[0] : null;
        var particleState = helmetParticle?.State;
        if (helmetParticle is not null && particleState is not null)
        {
            // State.Age==1 means ConfigureTickDriven already applied SpawnParticle's immediate
            // UpdateParticle. At age 1 the spawn origin is (X - VX, Y - VY).
            var spawnWorld = new Vector2(particleState.X - particleState.VX, particleState.Y - particleState.VY);
            Check("drop particle: app-layer sibling, tick-driven, age1, cone3 50/100, scale .8, at anim_cone centre",
                helmetParticle.GetParent() == _checkRoot && helmetParticle.IsInsideTree() && !helmetParticle.ManualStep &&
                !helmetParticle.Finished && particleState.Age == 1 && !particleState.Expired &&
                particleState.Definition.Image == "reanim/Zombie_cone3.png" && particleState.Definition.DurationTicks == 50 &&
                particleState.TrackDurationTicks == 100 && Math.Abs(particleState.Scale - 0.8f) < 0.0001f &&
                (spawnWorld - expectedSpawnWorld).Length() < 0.05f,
                "spawn=" + spawnWorld + " expected=" + expectedSpawnWorld + " age=" + particleState.Age +
                " launchV=(" + F(particleState.VX) + "," + F(particleState.VY) + ")");
        }
        else
        {
            Check("drop particle exists", false);
        }

        for (var i = 0; i < 5; i++)
            Advance(actor, host);
        Check("tick-driven particle follows host ticks only: age = tick-spawnTick+1, still one drop, zombie alive",
            helmetParticle is not null && helmetParticle.State is { Age: 6, Expired: false } &&
            host.Tick == tickAtDrop + 5 && Particles().Count == 1 && actor.State.IsAlive &&
            actor.State.HelmetHealth == 0 && actor.State.Health == 270,
            helmetParticle?.State is { } ps5 ? "age=" + ps5.Age + " host=" + host.Tick + " spawnHost=" + tickAtDrop : "missing");

        actor.ApplyDamage(1);
        actor.State.Variant = true;
        actor.SyncVisualFrame();
        Check("body damage after drop (270->269) + variant sync do not duplicate or restore armor",
            actor.State.HelmetHealth == 0 && actor.State.Health == 269 && Particles().Count == 1 &&
            body.HiddenTracks.Contains("anim_cone") && !body.IsTrackVisibleNow("anim_cone") &&
            !body.HiddenTracks.Contains("anim_hair") && body.IsTrackVisibleNow("anim_hair"));

        // The dropped cone lives in the app layer: after the zombie is killed and freed it
        // must finish its 50-tick emitter lifetime using Host.Tick.
        actor.ApplyDamage(999);
        actor.SyncVisualFrame();
        Check("lethal body hit after helmet loss starts original death clip and still leaves exactly one armor drop alive",
            !actor.State.IsAlive && actor.State.DeathStarted && !actor.State.MowerSquashStarted &&
            actor.State.HelmetHealth == 0 && Particles().Count == 1 &&
            helmetParticle is not null && helmetParticle.State is { Expired: false } &&
            string.Equals(body.CurrentAnimation?.Name, actor.State.DeathAnimation, StringComparison.OrdinalIgnoreCase),
            "deathStarted=" + actor.State.DeathStarted + " anim=" + (body.CurrentAnimation?.Name ?? "null") + "/" + actor.State.DeathAnimation + " tickParticles=" + Particles().Count);
        _checkRoot.RemoveChild(actor);
        actor.Free();
        host.Advance();
        if (helmetParticle is not null && GodotObject.IsInstanceValid(helmetParticle))
            helmetParticle.SyncToHostTick(host.Tick);
        Check("particle survives freed zombie and advances on host tick",
            helmetParticle is not null && GodotObject.IsInstanceValid(helmetParticle) &&
            helmetParticle.GetParent() == _checkRoot && helmetParticle.State is { Age: 7, Expired: false });

        while (helmetParticle is not null && GodotObject.IsInstanceValid(helmetParticle) &&
               !helmetParticle.IsQueuedForDeletion() && helmetParticle.State is { Expired: false, Age: < 49 })
        {
            host.Advance();
            helmetParticle.SyncToHostTick(host.Tick);
        }
        Check("age49: still alive, systemAlpha in .8..1 fade band (0.102 expected), not expired",
            helmetParticle is not null && helmetParticle.State is { Age: 49, Expired: false, Alpha: > 0.09f and < 0.11f }, 
            helmetParticle?.State is { } ps49 ? "age=" + ps49.Age + " alpha=" + F(ps49.Alpha) : "missing");
        if (helmetParticle is not null && GodotObject.IsInstanceValid(helmetParticle))
        {
            host.Advance();
            helmetParticle.SyncToHostTick(host.Tick);
            Check("age50: expired at systemDuration, node queued for deletion even without zombie",
                helmetParticle.State is { Age: 50, Expired: true } && helmetParticle.Finished && helmetParticle.IsQueuedForDeletion(),
                helmetParticle.State is { } ps50 ? "age=" + ps50.Age + " alpha=" + F(ps50.Alpha) + " queued=" + helmetParticle.IsQueuedForDeletion() : "missing");
        }

        // Direct 0->2 transition and a second independent Z_02: stage lookup is by current
        // health ratio, not by counting prior image swaps; dropped state is per actor.
        var actor2 = NewActor("Z_02", 2025u, 2025, out var host2);
        Advance(actor2, host2);
        var body2 = actor2.Sprite!.Body!;
        actor2.ApplyDamage(300);
        actor2.SyncVisualFrame();
        Check("second Z_02 direct 370->70 (0->2): cone3 set immediately, body 270",
            actor2.State.HelmetHealth == 70 && actor2.State.Health == 270 &&
            body2.TrackImageOverrides.TryGetValue("anim_cone", out var directCone3) && directCone3 == "IMAGE_REANIM_ZOMBIE_CONE3" &&
            body2.IsTrackVisibleNow("anim_cone") && Particles().Count == 0,
            "override=" + (body2.TrackImageOverrides.TryGetValue("anim_cone", out var ovDirect) ? ovDirect : "<none>") + " particles=" + Particles().Count + " visibleCone=" + body2.IsTrackVisibleNow("anim_cone"));
        actor2.ApplyDamage(70);
        actor2.SyncVisualFrame();
        Check("second Z_02 70->0 drops independently: cone hidden, hair restored, one new particle",
            actor2.State.HelmetHealth == 0 && actor2.State.Health == 270 && body2.HiddenTracks.Contains("anim_cone") &&
            !body2.HiddenTracks.Contains("anim_hair") && body2.IsTrackVisibleNow("anim_hair") &&
            !body2.IsTrackVisibleNow("anim_cone") && Particles().Count == 1,
            "particles=" + Particles().Count);
        // Ordinary zombie body thresholds remain independent of helmet: only after the
        // 370 helmet is gone do these body-health hits reach 270 -> 180 -> 179 -> 90 -> 89 -> 0.
        actor2.ApplyDamage(90);
        actor2.SyncVisualFrame();
        Check("Z_02 body 270->180: ordinary arm threshold (<180) not yet crossed, arm still drawn",
            actor2.State.Health == 180 && actor2.State.HelmetHealth == 0 &&
            !actor2.State.ArmDropped && !actor2.State.HeadDropped &&
            body2.IsTrackVisibleNow("Zombie_outerarm_lower") && !body2.TrackImageOverrides.ContainsKey("Zombie_outerarm_upper"),
            "body=" + actor2.State.Health + " arm=" + actor2.State.ArmDropped + " visible=" + body2.IsTrackVisibleNow("Zombie_outerarm_lower"));
        actor2.ApplyDamage(1);
        actor2.SyncVisualFrame();
        Check("Z_02 body 180->179: ordinary arm drop hides outerarm_lower and overrides outerarm_upper -> UPPER2",
            actor2.State.Health == 179 && actor2.State.ArmDropped && !actor2.State.HeadDropped &&
            !body2.IsTrackVisibleNow("Zombie_outerarm_lower") && body2.HiddenTracks.Contains("Zombie_outerarm_lower") &&
            body2.TrackImageOverrides.TryGetValue("Zombie_outerarm_upper", out var armUpper) &&
            armUpper == "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2",
            "override=" + (body2.TrackImageOverrides.TryGetValue("Zombie_outerarm_upper", out var ovArm) ? ovArm : "<none>"));
        actor2.ApplyDamage(89);
        actor2.SyncVisualFrame();
        Check("Z_02 body 179->90: ordinary head threshold (<90) not yet crossed, head still drawn",
            actor2.State.Health == 90 && !actor2.State.HeadDropped && body2.IsTrackVisibleNow("anim_head1"),
            "body=" + actor2.State.Health + " headDropped=" + actor2.State.HeadDropped + " visibleHead=" + body2.IsTrackVisibleNow("anim_head1"));
        actor2.ApplyDamage(1);
        actor2.SyncVisualFrame();
        Check("Z_02 body 90->89: ordinary head drop hides anim_head/hair prefixes and locks restored hair",
            actor2.State.Health == 89 && actor2.State.HeadDropped &&
            body2.HiddenTracks.Contains("anim_head1") && body2.HiddenTracks.Contains("anim_hair") &&
            !body2.IsTrackVisibleNow("anim_hair") && body2.IsTrackVisibleNow("anim_cone") == false,
            "hiddenHead=" + body2.HiddenTracks.Contains("anim_head1") + " hiddenHair=" + body2.HiddenTracks.Contains("anim_hair") + " visibleHair=" + body2.IsTrackVisibleNow("anim_hair"));
        actor2.ApplyDamage(89);
        actor2.SyncVisualFrame();
        Check("Z_02 body 89->0: original death clip timeline starts under the already-lost helmet",
            !actor2.State.IsAlive && actor2.State.DeathStarted && !actor2.State.MowerSquashStarted &&
            string.Equals(body2.CurrentAnimation?.Name, actor2.State.DeathAnimation, StringComparison.OrdinalIgnoreCase) &&
            Particles().Count == 1,
            "anim=" + (body2.CurrentAnimation?.Name ?? "null") + "/" + actor2.State.DeathAnimation + " tickParticles=" + Particles().Count);

        // Mower kill on a fresh Z_02 uses the ordinary MowDown timeline: no death clip;
        // helmet still reaches zero here, so its visual drop happens while the squash starts.
        var actor3 = NewActor("Z_02", 2026u, 2026, out var host3);
        Advance(actor3, host3);
        var tickDropsBeforeMower = Particles().Count;
        var body3 = actor3.Sprite!.Body!;
        Check("mower kill: fresh Z_02 enters MowerSquash, not DeathStarted, helmet+body consumed",
            actor3.ApplyDamage(1800, DamageKind.Mower) && actor3.State.MowerSquashStarted &&
            !actor3.State.DeathStarted && !actor3.State.ArmDropped && !actor3.State.HeadDropped &&
            actor3.State.HelmetHealth == 0 && actor3.State.Health == 0,
            "squash=" + actor3.State.MowerSquashStarted + " death=" + actor3.State.DeathStarted + " helmet=" + actor3.State.HelmetHealth + " body=" + actor3.State.Health);
        actor3.SyncVisualFrame();
        Check("mower start sync drives LawnMowered overlay, hides cone/restores hair/drops cone once, no head/arm yet",
            body3.OverlayTransform is { } squash && Math.Abs(squash.Origin.X) < 0.02f && Math.Abs(squash.Origin.Y) < 0.02f &&
            !body3.IsTrackVisibleNow("anim_cone") && !body3.HiddenTracks.Contains("anim_hair") && body3.IsTrackVisibleNow("anim_hair") &&
            !actor3.State.ArmDropped && !actor3.State.HeadDropped && Particles().Count == tickDropsBeforeMower + 1,
            "overlayOrigin=" + (body3.OverlayTransform.Origin) + " tickParticles=" + Particles().Count + "/before " + tickDropsBeforeMower + " visibleCone=" + body3.IsTrackVisibleNow("anim_cone") + " hiddenHair=" + body3.HiddenTracks.Contains("anim_hair") + " visibleHair=" + body3.IsTrackVisibleNow("anim_hair"));
        var dropCountBeforeMowerTicks = Particles().Count;
        for (var i = 0; i < 3; i++)
            Advance(actor3, host3);
        Check("mower overlay animates across ticks while armor drop stays single and hidden",
            actor3.State.MowerSquashUpdates == 6 && actor3.State.MowerSquashTicks == 3 &&
            body3.OverlayTransform.Origin.X > 20f && !body3.IsTrackVisibleNow("anim_cone") &&
            !actor3.State.ArmDropped && !actor3.State.HeadDropped && Particles().Count == dropCountBeforeMowerTicks,
            "updates=" + actor3.State.MowerSquashUpdates + " ticks=" + actor3.State.MowerSquashTicks + " overlayX=" + F(body3.OverlayTransform.Origin.X) + " tickParticles=" + Particles().Count);
    }
}
