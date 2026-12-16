using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// source-15-110 development probe through the real Actor + startup_slice Zombie reanims:
///  - BUCKETHEAD Z_03: armor stages 1100..733 bucket1, 732..366 bucket2, 365..1 bucket3,
///    zero hide anim_bucket/restore anim_hair + ZombiePail particle; stage override survives walk.
///  - POLE_VAULTING Z_05: pole/pole2 pixel textures, (+21,+111) shadow, anim_run with poles,
///    anim_jump 43f at 24fps blend20 (cursor/tick, poles drop at source frame86), 180-tick
///    jump, land shift150, ordinary speed reroll + anim_walk, 30/60/144 FPS parity.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --quit-after 5000 --path . res://src/Dev/Zombie15110Probe.tscn
/// </summary>
public partial class Zombie15110Probe : Node2D
{
    private ActorCatalog _catalog = null!;
    private LevelAssets _assets = null!;
    private ReanimAssetLibrary _library = null!;
    private Node2D _root = null!;
    private int _checks;
    private int _failures;

    private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "Z15110 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        try
        {
            _catalog = ActorCatalog.LoadEmbedded();
            _assets = new LevelAssets();
            _library = _assets.ReanimLibrary ?? throw new InvalidOperationException("no reanim library");
            _root = new Node2D { Name = "Z15110Root" };
            AddChild(_root);
            GD.Print("Z15110 assetRoot=" + _assets.AssetRoot);
            RunChecks();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("Z15110 EXCEPTION " + ex);
        }
        GD.Print("Z15110 SUMMARY checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunChecks()
    {
        CheckBucket();
        CheckPole();
        CheckPoleFpsParity();
    }

    private List<LimbParticleNode> TickParticles()
    {
        var list = new List<LimbParticleNode>();
        foreach (var child in _root.GetChildren())
        {
            if (child is LimbParticleNode { ManualStep: false } p && GodotObject.IsInstanceValid(p) && !p.IsQueuedForDeletion())
                list.Add(p);
        }
        return list;
    }

    private void CheckBucket()
    {
        var host = new ProbeHost(3101u);
        var bucket = Actor.Spawn(ActorId.Parse("Z_03"), _catalog, _library, 600f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 3101, parent: _root);
        bucket.ProcessMode = Node.ProcessModeEnum.Disabled;
        Step(bucket, host);
        var body = bucket.Sprite!.Body!;
        var b2 = body.Definition!.GetTexture("IMAGE_REANIM_ZOMBIE_BUCKET2");
        var b3 = body.Definition.GetTexture("IMAGE_REANIM_ZOMBIE_BUCKET3");
        Check("Z_03 bucket2/bucket3 aliases registered with distinct textures; pole shadow?",
            b2 is not null && b3 is not null && !ReferenceEquals(b2.Texture, b3.Texture) &&
            b2.SourcePath.Replace('\\', '/').EndsWith("Zombie_bucket2.png") &&
            b3.SourcePath.Replace('\\', '/').EndsWith("Zombie_bucket3.png"),
            (b2?.SourcePath ?? "null") + " / " + (b3?.SourcePath ?? "null"));
        Check("Z_03 initial: 1100 helmet / 270 body, anim_bucket visible, anim_hair hidden, bucket1 no override",
            bucket.State.HelmetHealth == 1100 && bucket.State.HelmetMaxHealth == 1100 && bucket.State.Health == 270 &&
            body.IsTrackVisibleNow("anim_bucket") && body.HiddenTracks.Contains("anim_hair") &&
            !body.TrackImageOverrides.ContainsKey("anim_bucket"));

        bucket.ApplyDamage(367); bucket.SyncVisualFrame(); // helmet 733
        Check("bucket 1100->733 boundary stays bucket1 (733 is not below floor(1100*2/3)=733)",
            bucket.State.HelmetHealth == 733 && bucket.State.Health == 270 && !body.TrackImageOverrides.ContainsKey("anim_bucket") && body.IsTrackVisibleNow("anim_bucket"));
        bucket.ApplyDamage(1); bucket.SyncVisualFrame(); // helmet 732
        Check("bucket 733->732: stage1 override anim_bucket -> IMAGE_REANIM_ZOMBIE_BUCKET2",
            bucket.State.HelmetHealth == 732 && body.TrackImageOverrides.TryGetValue("anim_bucket", out var o1) && o1 == "IMAGE_REANIM_ZOMBIE_BUCKET2" && body.IsTrackVisibleNow("anim_bucket"));
        bucket.ApplyDamage(366); bucket.SyncVisualFrame(); // helmet 366
        Check("bucket 732->366 boundary stays bucket2 (366 not below floor(1100/3)=366)",
            bucket.State.HelmetHealth == 366 && body.TrackImageOverrides.TryGetValue("anim_bucket", out var o2) && o2 == "IMAGE_REANIM_ZOMBIE_BUCKET2" && bucket.State.Health == 270);
        bucket.ApplyDamage(1); bucket.SyncVisualFrame(); // helmet 365
        Check("bucket 366->365: stage2 override anim_bucket -> IMAGE_REANIM_ZOMBIE_BUCKET3",
            bucket.State.HelmetHealth == 365 && body.TrackImageOverrides.TryGetValue("anim_bucket", out var o3) && o3 == "IMAGE_REANIM_ZOMBIE_BUCKET3" && body.IsTrackVisibleNow("anim_bucket"));
        var cursorBefore = body.Cursor;
        for (var i = 0; i < 6; i++) Step(bucket, host);
        Check("bucket stage2 override survives walk ticks while cursor advances",
            MathF.Abs(body.Cursor - cursorBefore) > 0.0001f && body.TrackImageOverrides.TryGetValue("anim_bucket", out var o4) && o4 == "IMAGE_REANIM_ZOMBIE_BUCKET3" && bucket.State.HelmetHealth == 365);

        var dropWorld = bucket.Sprite.ToGlobal(body.GetTrackCenterLocal("anim_bucket"));
        var particlesBefore = TickParticles().Count;
        bucket.ApplyDamage(365); bucket.SyncVisualFrame(); // helmet 0, body270 alive
        var drops = TickParticles();
        Check("bucket 365->0: helmet0, body270 alive, anim_bucket hidden+locked, anim_hair restored",
            bucket.State.HelmetHealth == 0 && bucket.State.Health == 270 && bucket.State.IsAlive &&
            !body.IsTrackVisibleNow("anim_bucket") && body.HiddenTracks.Contains("anim_bucket") &&
            !body.HiddenTracks.Contains("anim_hair") && body.IsTrackVisibleNow("anim_hair") && drops.Count == particlesBefore + 1,
            $"helmet={bucket.State.HelmetHealth} body={bucket.State.Health} alive={bucket.State.IsAlive} hairVisible={body.IsTrackVisibleNow("anim_hair")} drops={drops.Count}/{particlesBefore}");
        if (drops.Count > 0)
        {
            var ps = drops[^1].State;
            var origin = ps is null ? Vector2.Zero : new Vector2(ps.X - ps.VX, ps.Y - ps.VY);
            Check("ZombiePail drop particle: reanim/Zombie_bucket3.png, age1, 50/100, scale.8, at anim_bucket centre",
                ps is { Age: 1, Expired: false } && ps.Definition.Image == "reanim/Zombie_bucket3.png" &&
                ps.TrackDurationTicks == 100 && MathF.Abs(ps.Scale - 0.8f) < 0.0001f && (origin - dropWorld).Length() < 0.05f,
                $"origin={origin} expected={dropWorld} img={ps?.Definition.Image}");
        }

        Check("Z_03 body data still dies normally after armor gone (fallback 1800 on body270)",
            bucket.ApplyDamage(1800) && !bucket.State.IsAlive && bucket.State.DeathStarted && bucket.State.Health == 0);
    }

    private Actor NewPole(String tag, uint seed, long handle, out ProbeHost host, out int triggerTick)
    {
        host = new ProbeHost(seed) { Plant = new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300) };
        var pole = Actor.Spawn(ActorId.Parse("Z_05"), _catalog, _library, 600f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: handle, parent: _root);
        pole.ProcessMode = Node.ProcessModeEnum.Disabled;
        triggerTick = -1;
        return pole;
    }

    private void CheckPole()
    {
        var pole = NewPole("main", 4101u, 4101, out var host, out _);
        var body = pole.Sprite!.Body!;
        var def = pole.State.Definition;
        var poleTex = body.Definition!.GetTexture("IMAGE_REANIM_ZOMBIE_POLEVAULTER_POLE");
        var pole2Tex = body.Definition.GetTexture("IMAGE_REANIM_ZOMBIE_POLEVAULTER_POLE2");
        var shadowTex = ActorShadow.LoadTexture(_library.RootPath, def.Shadow!.Texture);
        Check("Z_05 pole/pole2 pixels: both textures exist, non-empty, distinct; shadow plantshadow.png loads",
            poleTex is not null && pole2Tex is not null && !ReferenceEquals(poleTex.Texture, pole2Tex.Texture) &&
            poleTex.Texture.GetWidth() > 0 && pole2Tex.Texture.GetWidth() > 0 && shadowTex is not null &&
            shadowTex.GetWidth() == 86 && shadowTex.GetHeight() == 36,
            $"pole={poleTex?.Texture.GetWidth()}x{poleTex?.Texture.GetHeight()} pole2={pole2Tex?.Texture.GetWidth()}x{pole2Tex?.Texture.GetHeight()} shadow={shadowTex?.GetWidth()}x{shadowTex?.GetHeight()}");
        Check("Z_05 shadow data = (+21,+111) plantshadow ground (source DrawShadow polevaulter +36/+11 offsets)",
            def.Shadow.Layer == "ground" && def.Shadow.OffsetX == 21f && def.Shadow.OffsetY == 111f && def.Shadow.ScaleX == 1f && def.Shadow.ScaleY == 1f,
            $"shadow=({def.Shadow.OffsetX},{def.Shadow.OffsetY}) scale={def.Shadow.ScaleX}");

        // r60: original Zombie::UpdateActions calls UpdateZombiePolevaulter on EVERY 100 Hz tick
        // (rv-r60-v1/orig-Zombie.cpp:4462-4465; local EN 0x525dc0; ActorComponents.cs:1248-1254),
        // not only on a walk-frame event. ProbeHost.TryGetPlantTarget returns its Plant
        // unconditionally, so the very first Tick already enters IN_VAULT. Observe the PRE_VAULT
        // anim_run/pole pose before that Tick (state is finalized by OnSpawn; SyncVisualFrame
        // presents it), then verify that one Tick triggers Vaulting with no frame-event delay.
        pole.SyncVisualFrame();
        Check("Z_05 PRE_VAULT at spawn (before any Tick): anim_run, speed .66..68, pole + pole2 + innerhand tracks visible",
            pole.State.Phase == ActorPhase.Walking && pole.State.WalkAnimation == "anim_run" &&
            pole.State.Speed >= 0.66f && pole.State.Speed <= 0.68f && body.CurrentAnimation?.Name == "anim_run" &&
            body.IsTrackVisibleNow("Zombie_polevaulter_pole") && body.IsTrackVisibleNow("Zombie_polevaulter_pole2") &&
            body.IsTrackVisibleNow("Zombie_polevaulter_innerhand") && !pole.State.VaultPoleDropped,
            $"phase={pole.State.Phase} speed={F(pole.State.Speed)} anim={body.CurrentAnimation?.Name} poleVisible={body.IsTrackVisibleNow("Zombie_polevaulter_pole")}");
        Step(pole, host);
        Check("Z_05 r60 every-100Hz-tick trigger: unconditional ProbeHost plant -> first Tick (host.Tick=1) enters Vaulting 180, elapsed0, anim_jump frame0, pole visible",
            host.Tick == 1 && pole.State.Phase == ActorPhase.Vaulting && pole.State.VaultDurationTicks == 180 &&
            pole.State.VaultTicks == 180 && pole.State.VaultElapsedTicks == 0 && pole.State.VaultPoleDropped && !pole.State.Vaulted &&
            body.CurrentAnimation?.Name == "anim_jump" && MathF.Abs(body.Cursor) < 0.001f &&
            body.IsTrackVisibleNow("Zombie_polevaulter_pole"),
            $"tick={host.Tick} phase={pole.State.Phase} elapsed={pole.State.VaultElapsedTicks} anim={body.CurrentAnimation?.Name} cursor={F(body.Cursor)} poleVisible={body.IsTrackVisibleNow("Zombie_polevaulter_pole")}");

        var guard = 0;
        while (pole.State.Phase == ActorPhase.Walking && guard++ < 80) Step(pole, host);
        Check("Z_05 vault trigger: Phase Vaulting, 180 ticks, elapsed0, mHasObject/poleDropped=false state true, anim_jump frame0",
            pole.State.Phase == ActorPhase.Vaulting && pole.State.VaultDurationTicks == 180 && pole.State.VaultTicks == 180 &&
            pole.State.VaultElapsedTicks == 0 && pole.State.VaultPoleDropped && !pole.State.Vaulted &&
            body.CurrentAnimation?.Name == "anim_jump" && MathF.Abs(body.Cursor) < 0.001f &&
            body.IsTrackVisibleNow("Zombie_polevaulter_pole"),
            $"phase={pole.State.Phase} anim={body.CurrentAnimation?.Name} cursor={F(body.Cursor)} triggerTick={host.Tick}");
        var triggerX = pole.State.X;
        var velocity = pole.State.VaultSpeed;
        var jumpSamples = new[] { 1, 10, 50, 100, 125, 145, 149, 150, 151, 160, 179 };
        var jumpOk = true; var jumpDetail = new List<string>();
        for (var i = 1; i <= 179; i++)
        {
            Step(pole, host);
            if (!jumpSamples.Contains(i)) continue;
            var local = MathF.Min(42f, i * 24f / 100f);
            // Actual displayed global frame includes the last float rounding (e150 cursor=35.9999 => frame85).
            var globalFrame = body.CurrentGlobalFrame;
            var poleVisible = body.IsTrackVisibleNow("Zombie_polevaulter_pole");
            var pole2Visible = body.IsTrackVisibleNow("Zombie_polevaulter_pole2");
            var expectVisible = globalFrame <= 85; // source tracks f>=0 frames 50..85, f<0 86..92
            var ok = pole.State.Phase == ActorPhase.Vaulting && pole.State.VaultElapsedTicks == i &&
                     pole.State.VaultTicks == 180 - i && !pole.State.Vaulted && body.CurrentAnimation?.Name == "anim_jump" &&
                     MathF.Abs(body.Cursor - local) < 0.08f && poleVisible == expectVisible && pole2Visible == expectVisible &&
                     MathF.Abs(pole.State.X - (triggerX - i * velocity)) < 0.08f;
            if (!ok) jumpOk = false;
            jumpDetail.Add($"e{i}:frame{local}/cursor{F(body.Cursor)}/g{globalFrame}/pole={poleVisible}/x={F(pole.State.X)}");
        }
        Check("Z_05 jump 43f@24fps: cursor=elapsed*.24 (sample ticks), 180 total ticks, pole pixels visible 50..85 then gone 86..92, X=mX-i*vel",
            jumpOk, string.Join(" ", jumpDetail.Take(6)) + " ... " + string.Join(" ", jumpDetail.Skip(Math.Max(0, jumpDetail.Count - 4))));

        // The 179th elapsed tick was checked above. Next tick = 180th finishes anim_jump: land.
        var preLandX = pole.State.X;
        Step(pole, host);
        var post = def.Vault!.PostVaultWalk!;
        Check("Z_05 landing tick180: Vaulted, Walking, speed rerolled .23...37, anim_walk + its own _ground rate, no landing blend",
            pole.State.Vaulted && pole.State.Phase == ActorPhase.Walking && pole.State.VaultElapsedTicks == 180 &&
            pole.State.VaultTicks == 0 && pole.State.Speed >= 0.23f && pole.State.Speed <= 0.37f &&
            pole.State.WalkAnimation == "anim_walk" && body.CurrentAnimation?.Name == "anim_walk" &&
            MathF.Abs(pole.State.WalkRateFps - post.AnimRateFps(pole.State.Speed, "anim_walk")) < 0.001f &&
            !body.HasActiveBlend && MathF.Abs(pole.State.X - (preLandX - pole.State.VaultSpeed - 150f)) < 0.05f,
            $"speed={F(pole.State.Speed)} rate={F(pole.State.WalkRateFps)} x={F(pole.State.X)} blend={body.HasActiveBlend} expectedPreLand-150={F(preLandX - 150f)}");
        Check("Z_05 landed near plant.X-70 (~430) with pole pixels hidden in anim_walk while innerhand remains",
            pole.State.X >= 429f && pole.State.X <= 431f && !body.IsTrackVisibleNow("Zombie_polevaulter_pole") &&
            !body.IsTrackVisibleNow("Zombie_polevaulter_pole2") && body.IsTrackVisibleNow("Zombie_polevaulter_innerhand"),
            $"x={F(pole.State.X)} pole={body.IsTrackVisibleNow("Zombie_polevaulter_pole")} innerhand={body.IsTrackVisibleNow("Zombie_polevaulter_innerhand")}");

        host.Plant = null; // the vaulted plant is behind the zombie; keep walking to test the new gait
        var landX = pole.State.X; var landFrame = pole.State.WalkLocalFrame;
        Step(pole, host);
        var expectedStep = -(post.GroundX[1] - post.GroundX[0]) * post.PixelsPerUnit * (pole.State.WalkRateFps / 100f);
        Check("Z_05 post-vault walk tick: world X moves by anim_walk _ground delta, body cursor advances, anim_walk persists",
            pole.State.Phase == ActorPhase.Walking && pole.State.WalkAnimation == "anim_walk" &&
            MathF.Abs(pole.State.X - (landX + expectedStep)) < 0.002f && body.CurrentAnimation?.Name == "anim_walk" &&
            MathF.Abs(body.Cursor - pole.State.WalkLocalFrame) < 0.05f && pole.State.WalkLocalFrame > landFrame,
            $"dx={F(pole.State.X - landX)} exp={F(expectedStep)} local={F(pole.State.WalkLocalFrame)} cursor={F(body.Cursor)}");

        // Body thresholds 500: arm <333, head <166. A single 335 normal hit (after no armor) drops
        // both and the pole-vaulter-specific particle images/head tracks are selected by data.
        var dropHost = new NullActorHost(4202u);
        var dropPole = Actor.Spawn(ActorId.Parse("Z_05"), _catalog, _library, 600f, 280f, 2, aiEnabled: false,
            isPreview: false, host: dropHost, handle: 4202, parent: _root);
        dropPole.ProcessMode = Node.ProcessModeEnum.Disabled;
        var dropBody = dropPole.Sprite!.Body!;
        Step(dropPole, dropHost);
        dropPole.ApplyDamage(335); dropPole.SyncVisualFrame();
        Check("Z_05 body500 hit335: arm(<333)+head(<166) drop, anim head/hair hidden, pole* tracks hidden by DropPole, head particle uses ZombiePoleVaulterHead texture",
            dropPole.State.Health == 165 && dropPole.State.ArmDropped && dropPole.State.HeadDropped &&
            !dropBody.IsTrackVisibleNow("anim_head1") && dropBody.HiddenTracks.Contains("anim_hair") &&
            !dropBody.IsTrackVisibleNow("Zombie_polevaulter_pole") &&
            dropBody.TrackImageOverrides.TryGetValue("Zombie_polevaulter_outerarm_upper", out var ov) && ov == "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERARM_UPPER2" &&
            dropPole.State.Definition.DamageStates!.HeadParticle!.Image == "particles/ZombiePoleVaulterHead.png",
            $"health={dropPole.State.Health} arm={dropPole.State.ArmDropped} head={dropPole.State.HeadDropped} headVisible={dropBody.IsTrackVisibleNow("anim_head1")} hidden=[{string.Join(",", dropBody.HiddenTracks)}]");

        // Zombie::MowDown 8631-8634: DropPole at squash start (before the 51-tick overlay).
        var mowHost = new NullActorHost(4203u);
        var mowerPole = Actor.Spawn(ActorId.Parse("Z_05"), _catalog, _library, 600f, 280f, 2, aiEnabled: true,
            isPreview: false, host: mowHost, handle: 4203, parent: _root);
        mowerPole.ProcessMode = Node.ProcessModeEnum.Disabled;
        var mowerBody = mowerPole.Sprite!.Body!;
        Step(mowerPole, mowHost);
        var mowerHadPole = mowerBody.IsTrackVisibleNow("Zombie_polevaulter_pole") && mowerBody.IsTrackVisibleNow("Zombie_polevaulter_pole2");
        mowerPole.ApplyDamage(5000, DamageKind.Mower); mowerPole.SyncVisualFrame();
        Check("Z_05 MowDown start: MowerSquashStarted + VaultPoleDropped, pole/pole2/innerhand/innerarm hidden immediately (DropPole), still Dying (not normal death)",
            mowerHadPole && mowerPole.State.MowerSquashStarted && !mowerPole.State.DeathStarted && mowerPole.State.VaultPoleDropped &&
            mowerPole.State.Phase == ActorPhase.Dying && mowerBody.HiddenTracks.Contains("Zombie_polevaulter_pole") &&
            !mowerBody.IsTrackVisibleNow("Zombie_polevaulter_pole") && !mowerBody.IsTrackVisibleNow("Zombie_polevaulter_pole2") &&
            !mowerBody.IsTrackVisibleNow("Zombie_polevaulter_innerhand") && !mowerBody.IsTrackVisibleNow("Zombie_polevaulter_innerarm_upper"),
            $"hadPole={mowerHadPole} mower={mowerPole.State.MowerSquashStarted} drop={mowerPole.State.VaultPoleDropped} poleVisible={mowerBody.IsTrackVisibleNow("Zombie_polevaulter_pole")} innerhand={mowerBody.IsTrackVisibleNow("Zombie_polevaulter_innerhand")}");
    }

    private void CheckPoleFpsParity()
    {
        var signatures = new List<string>();
        foreach (var fps in new[] { 30, 60, 144 })
        {
            var host = new ProbeHost(4301u) { Plant = new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300) };
            var pole = Actor.Spawn(ActorId.Parse("Z_05"), _catalog, _library, 600f, 280f, 2, aiEnabled: true,
                isPreview: false, host: host, handle: 4301 + fps, parent: _root);
            pole.ProcessMode = Node.ProcessModeEnum.Disabled;
            var body = pole.Sprite!.Body!;
            var clock = new ActorFrameClock();
            while (clock.Tick < 270)
            {
                var steps = clock.Advance(1.0 / fps);
                for (var i = 0; i < steps; i++)
                {
                    host.Tick++; pole.Tick(host); pole.SyncVisualFrame();
                    if (pole.State.Vaulted) host.Plant = null; // keep walking the post-vault anim_walk gait
                }
            }
            var s = $"x={F(pole.State.X)},vaulted={pole.State.Vaulted},elapsed={pole.State.VaultElapsedTicks},speed={F(pole.State.Speed)},walk={pole.State.WalkAnimation},frame={F(pole.State.WalkLocalFrame)},anim={body.CurrentAnimation?.Name},cursor={F(body.Cursor)}";
            signatures.Add(s);
            GD.Print("Z15110 FPS " + fps + " " + s);
        }
        Check("Z_05 jump+land+post-walk: 30/60/144 FPS ActorFrameClock after 270 ticks give identical state and rendered cursor",
            signatures[0] == signatures[1] && signatures[0] == signatures[2], signatures[0]);
    }

    private void Step(Actor actor, IActorHost host)
    {
        if (host is ProbeHost ph) ph.Tick++;
        else if (host is NullActorHost nh) nh.Advance();
        actor.Tick(host);
        actor.SyncVisualFrame();
    }

    private sealed class ProbeHost : IActorHost
    {
        public ProbeHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public ActorTarget? Plant { get; set; }
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = Plant.GetValueOrDefault(); return Plant.HasValue; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }
}
