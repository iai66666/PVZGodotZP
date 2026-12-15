using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r8 zombie acceptance probe: original alpha-edge sanding (6-neighbour top/bottom rows),
/// original MowDown timing (101 float32 Reanimation::Update calls at 2/tick -> T+51 UpdateMowered DropHead/DropArm/DieWithLoot),
/// walk body kept animating under the overlay, and MoweredZombieHead/Arm particle contract.
/// Run: godot --headless --path . res://src/Dev/ZombieR8Probe.tscn
/// </summary>
public partial class ZombieR8Probe : Node2D
{
    private ActorCatalog _catalog = null!;
    private ReanimAssetLibrary _library = null!;
    private int _checks;
    private int _failures;

    private void Log(string s) { GD.Print("R8PROBE " + s); }
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (ok)
        {
            Log("PASS " + name + (detail.Length > 0 ? " | " + detail : ""));
            return;
        }
        _failures++;
        var line = "FAIL " + name + (detail.Length > 0 ? " | " + detail : "");
        GD.PrintErr("R8PROBE " + line);
        Log(line);
    }

    public override void _Ready()
    {
        SetProcess(true);
        var assets = new LevelAssets();
        _catalog = ActorCatalog.LoadEmbedded();
        _library = assets.ReanimLibrary!;
        if (_library is null) { GD.PrintErr("R8 PROBE FAIL: no library"); GetTree().Quit(1); return; }
        try
        {
            ProbeSandedTextures();
            var snaps30 = ProbeMowerTimeline(30);
            var snaps60 = ProbeMowerTimeline(60);
            var snaps144 = ProbeMowerTimeline(144);
            var firstDiff = -1;
            var minLen = Math.Min(snaps30.Length, snaps60.Length);
            for (var i = 0; i < minLen; i++) if (snaps30[i] != snaps60[i]) { firstDiff = i; break; }
            var detail = firstDiff >= 0
                ? $"30@{firstDiff}: {snaps30.Substring(Math.Max(0, firstDiff - 40), Math.Min(140, snaps30.Length - Math.Max(0, firstDiff - 40)))} || 60: {snaps60.Substring(Math.Max(0, firstDiff - 40), Math.Min(140, snaps60.Length - Math.Max(0, firstDiff - 40)))}"
                : $"len {snaps30.Length}/{snaps60.Length}/{snaps144.Length}";
            Check("mower 30/60/144 have identical sampled overlay/frame/walk-cursor snapshots",
                snaps30 == snaps60 && snaps60 == snaps144, detail);
            Log("snapshots " + snaps60);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R8 PROBE EXCEPTION " + ex);
            Log("EXCEPTION " + ex.Message);
        }
        Log($"SUMMARY checks={_checks} failures={_failures}");
        Log("R8 PROBE done");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------
    // 1. Original alpha-edge sanding.
    // ------------------------------------------------------------------
    private static int SandExpectedChannel(byte[] px, int w, int h, int x, int y, int channel)
    {
        var sum = 0;
        var count = 0;
        for (var dy = -1; dy <= 1; dy += 2)
        {
            var ny = y + dy;
            if (ny < 0 || ny >= h)
                continue;
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = x + dx;
                if (nx < 0 || nx >= w)
                    continue;
                var off = (ny * w + nx) * 4;
                if (px[off + 3] == 0)
                    continue;
                sum += px[off + channel];
                count++;
            }
        }
        return count == 0 ? 0 : sum / count;
    }

    private void ProbeSandedTextures()
    {
        var def = _library.LoadDefinition("Zombie");
        var symbols = new[]
        {
            "IMAGE_REANIM_ZOMBIE_HEAD", "IMAGE_REANIM_ZOMBIE_BODY",
            "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER", "IMAGE_REANIM_ZOMBIE_INNERLEG_LOWER",
            "IMAGE_REANIM_ZOMBIE_TIE",
        };
        var transparentWithRgb = 0;
        var checkedTransparent = 0;
        var mismatches = 0;
        var textureMismatches = 0;
        var pixelDiffs = 0;
        var samples = 0;
        foreach (var symbol in symbols)
        {
            var info = def.GetTexture(symbol);
            if (info is null) { Check("sanding texture " + symbol, false, "missing"); continue; }
            if (!def.ImageFiles.TryGetValue(symbol, out var rel)) { Check("sanding image map " + symbol, false, "no relative path"); continue; }
            var path = _library.ResolveImagePath(rel)!;
            var raw = Image.LoadFromFile(path);
            raw.Convert(Image.Format.Rgba8);
            var w = raw.GetWidth(); var h = raw.GetHeight();
            var rawPixels = raw.GetData();
            var expected = (byte[])rawPixels.Clone();
            ReanimAssetLibrary.SandAlphaEdges(raw);
            var got = raw.GetData();
            if (w * h * 4 != rawPixels.Length || got.Length != rawPixels.Length) { mismatches++; continue; }
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var off = (y * w + x) * 4;
                if (rawPixels[off + 3] != 0)
                {
                    for (var c = 0; c < 4; c++) if (rawPixels[off + c] != got[off + c]) pixelDiffs++;
                    continue;
                }
                if (rawPixels[off] != 0 || rawPixels[off + 1] != 0 || rawPixels[off + 2] != 0)
                    transparentWithRgb++;
                if (got[off + 3] != 0)
                    pixelDiffs++;
                checkedTransparent++;
                for (var c = 0; c < 3; c++)
                {
                    var want = (byte)SandExpectedChannel(rawPixels, w, h, x, y, c);
                    if (want != got[off + c]) mismatches++;
                }
            }
            // The texture stored in the runtime definition must be the sanded image.
            var texImage = info.Texture.GetImage();
            if (texImage is null) { textureMismatches++; continue; }
            texImage.Convert(Image.Format.Rgba8);
            if (texImage.GetWidth() != w || texImage.GetHeight() != h) { textureMismatches++; continue; }
            var texPixels = texImage.GetData();
            var diff = 0;
            for (var i = 0; i < texPixels.Length; i++) if (texPixels[i] != got[i]) diff++;
            if (diff > 0) textureMismatches++;
            Log($"sanded {symbol} {w}x{h} rawTransparentRgb={transparentWithRgb} texDiff={diff}");
            samples++;
        }
        Check("sanding helper matches original 6-neighbour (top/bottom rows) AverageNearByPixels on real Zombie PNGs",
            samples == symbols.Length && mismatches == 0 && pixelDiffs == 0 && transparentWithRgb > 0,
            $"samples={samples} checkedAlpha0={checkedTransparent} mismatches={mismatches} opaqueChanged={pixelDiffs} rawAlpha0WithRgb={transparentWithRgb}");
        Check("ReanimAssetLibrary loads textures from the sanded image (runtime ImageTexture equals sanded data)",
            textureMismatches == 0 && samples == symbols.Length, $"textureMismatches={textureMismatches}");
    }

    // ------------------------------------------------------------------
    // 2. MowDown / UpdateMowered timeline at 30/60/144 render FPS.
    // ------------------------------------------------------------------
    private static string Overlay(ReanimPlayer b)
    {
        var m = b.OverlayTransform;
        return FormattableString.Invariant($"O=({m.Origin.X:F4},{m.Origin.Y:F4}) X=({m.X.X:F4},{m.X.Y:F4}) Y=({m.Y.X:F4},{m.Y.Y:F4})");
    }

    private string ProbeMowerTimeline(int fps)
    {
        // r13: overlay is non-attachment => 2 Reanimation::Update calls per tick (EffectSystem
        // auto-update + Zombie::UpdateReanim). T+50 = 100 updates; T+51 = 101st -> removal.
        var targets = new HashSet<int> { 0, 6, 12, 25, 30, 37, 44, 49, 50, 51 };
        var host = new Host(4242u); // same board RNG / walk clip / speed for all render FPS
        var actor = (ZombieActor)Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, 700f, 200f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 7000 + fps, parent: this);
        actor.SetProcess(false);
        actor.Sprite!.SetProcess(false);
        var body = actor.Sprite.Body!;
        body.SetProcess(false);
        actor.SyncVisualFrame();
        for (var i = 0; i < 37; i++) { host.Tick++; actor.Tick(host); }
        var cursorBefore = body.Cursor;
        var xBefore = actor.State.X;
        var died = ActorSimulation.ApplyDamage(actor.State, 1800, DamageKind.Mower, host);
        actor.SyncVisualFrame();
        Check($"mower {fps}fps: hit tick T starts overlay at animTime 0 / frame 0, walk continues next tick",
            died && actor.State.MowerSquashStarted && !actor.State.DeathStarted && actor.State.MowerSquashTicks == 0 &&
            actor.State.MowerAnimTime == 0f && actor.State.MowerSquashFrame == 0f &&
            Math.Abs(body.Cursor - cursorBefore) < 0.0001f && Math.Abs(actor.State.X - xBefore) < 0.0001f &&
            body.CurrentAnimation?.Name == actor.State.WalkAnimation,
            $"ticks={actor.State.MowerSquashTicks} animTime={actor.State.MowerAnimTime:F8} frame={actor.State.MowerSquashFrame:F4} cursor={body.Cursor:F4} walk={body.CurrentAnimation?.Name}");

        var clock = new ActorFrameClock();
        var snaps = new Dictionary<int, string>();
        var earlyDrop = false;
        var cursorMismatch = 0;
        var movedX = 0;
        var ticksObserved = 0;
        var aliveAt50 = false;
        var frameAt = new Dictionary<int, float>();
        var cursorAt = new Dictionary<int, float>();
        void Record()
        {
            var t = actor.State.MowerSquashTicks;
            if (targets.Contains(t) && !snaps.ContainsKey(t))
                snaps[t] = FormattableString.Invariant($"{t}:{actor.State.MowerAnimTime:F7}/{actor.State.MowerSquashFrame:F4}|cursor={body.Cursor:F4}|{Overlay(body)}");
        }
        Record();
        var frames = (int)Math.Ceiling(fps * 1.5);
        var lastTicks = 0;
        for (var f = 0; f < frames; f++)
        {
            var due = clock.Advance(1d / fps);
            for (var step = 0; step < due; step++)
            {
                host.Tick = (int)clock.Tick;
                actor.Tick(host);
                var t = actor.State.MowerSquashTicks;
                if (t > lastTicks)
                {
                    ticksObserved = t;
                    if (t < 51 && (actor.State.ArmDropped || actor.State.HeadDropped || host.Cues.Count > 0 || actor.LimbParticles.Count > 0))
                        earlyDrop = true;
                    if (Math.Abs(actor.State.X - xBefore) > 0.0001f) movedX++;
                    // Body reanim is an attachment: it advances once per tick, up to T+50.
                    // At T+51 UpdateMowered runs before UpdateReanim and removes the actor.
                    if (t <= 50 && Math.Abs(body.Cursor - actor.State.WalkLocalFrame) > 0.002f) cursorMismatch++;
                    if (t == 50 && !actor.State.RemoveRequested && !actor.State.ArmDropped && !actor.State.HeadDropped && host.Cues.Count == 0)
                        aliveAt50 = true;
                    if (!frameAt.ContainsKey(t)) frameAt[t] = actor.State.MowerSquashFrame;
                    if (!cursorAt.ContainsKey(t)) cursorAt[t] = body.Cursor;
                    lastTicks = t;
                }
                Record();
            }
            if (due == 0) actor.SyncVisualFrame();
        }
        Check($"mower {fps}fps: overlay uses animTime*7 at 2 updates/tick (tick12=1.68, tick25=3.50, tick49=6.86, tick50=6.999995, tick51=7.00)",
            frameAt.TryGetValue(12, out var f12) && Math.Abs(f12 - 1.68f) < 0.001f &&
            frameAt.TryGetValue(25, out var f25) && Math.Abs(f25 - 3.5f) < 0.001f &&
            frameAt.TryGetValue(49, out var f49) && Math.Abs(f49 - 6.86f) < 0.002f &&
            frameAt.TryGetValue(50, out var f50) && f50 < 7f && Math.Abs(f50 - 6.999995f) < 0.0001f &&
            frameAt.TryGetValue(51, out var f51) && Math.Abs(f51 - 7f) < 0.0001f,
            $"f12={Val(frameAt, 12):F5} f25={Val(frameAt, 25):F5} f49={Val(frameAt, 49):F5} f50={Val(frameAt, 50):F7} f51={Val(frameAt, 51):F5}");
        Check($"mower {fps}fps: body keeps walking every tick 1..50 (cursor follows WalkLocalFrame, X frozen)",
            cursorMismatch == 0 && movedX == 0 && ticksObserved == 51 &&
            cursorAt.ContainsKey(50) && cursorAt[50] != cursorBefore,
            $"cursorMismatch={cursorMismatch} movedX={movedX} ticksObserved={ticksObserved} cursor50={Val(cursorAt, 50):F4} before={cursorBefore:F4}");
        Check($"mower {fps}fps: no drop/cue/particle before T+51; at tick50 still alive holding frame 6.999995",
            !earlyDrop && aliveAt50 && snaps.ContainsKey(50),
            $"earlyDrop={earlyDrop} aliveAt50={aliveAt50} finalTicks={actor.State.MowerSquashTicks} finalRemove={actor.State.RemoveRequested}");
        Check($"mower {fps}fps: sampled ticks 0/6/12/25/30/37/44/49/50/51 all recorded",
            snaps.Count == targets.Count, $"count={snaps.Count} ticks=[{string.Join(",", snaps.Keys.OrderBy(v => v))}]");
        Check($"mower {fps}fps: removed at T+51 with DropHead+DropArm first, 2 limbs_pop cues, 2 limb particles",
            actor.State.RemoveRequested && actor.State.MowerSquashTicks == 51 && actor.State.ArmDropped && actor.State.HeadDropped &&
            !actor.State.DeathStarted && host.Cues.Count(c => c == "zombie_died") == 2 && actor.LimbParticles.Count == 2,
            $"remove={actor.State.RemoveRequested} ticks={actor.State.MowerSquashTicks} arm={actor.State.ArmDropped} head={actor.State.HeadDropped} cues={host.Cues.Count} particles={actor.LimbParticles.Count} deathStarted={actor.State.DeathStarted}");

        // Particle contract + spawn positions (under the final overlay pose).
        var mower = actor.State.Definition.MowerSquash!;
        var headParticle = actor.LimbParticles.Count > 0 ? actor.LimbParticles[0].State : null;
        var armParticle = actor.LimbParticles.Count > 1 ? actor.LimbParticles[1].State : null;
        var headDef = headParticle?.Definition;
        var armDef = armParticle?.Definition;
        Check($"mower {fps}fps: DropHead particle is MoweredZombieHead (dur180, 190..220deg, speed3.3, ground0, stop0.3, spin0)",
            ReferenceEquals(headDef, mower.HeadParticle) && headDef is not null && headDef.DurationTicks == 180 &&
            headDef.LaunchSpeed == 3.3f && headDef.LaunchAngleMin == 190f && headDef.LaunchAngleMax == 220f &&
            headDef.GroundOffsetY == 0f && headDef.SpinSpeedStopAt == 0.3f && headDef.GravityPerTick == 0.17f &&
            headDef.CollisionSpinMin == 0f && headDef.CollisionSpinMax == 0f,
            $"sameDef={ReferenceEquals(headDef, mower.HeadParticle)} dur={headDef?.DurationTicks} speed={headDef?.LaunchSpeed} angle={headDef?.LaunchAngleMin}..{headDef?.LaunchAngleMax} ground={headDef?.GroundOffsetY} stop={headDef?.SpinSpeedStopAt}");
        Check($"mower {fps}fps: DropArm particle is MoweredZombieArm (dur60, 190..220deg, speed3.4, ground0, offsetX30, spin-360..-180, collideSpin15)",
            ReferenceEquals(armDef, mower.ArmParticle) && armDef is not null && armDef.DurationTicks == 60 &&
            armDef.LaunchSpeed == 3.4f && armDef.LaunchAngleMin == 190f && armDef.LaunchAngleMax == 220f &&
            armDef.GroundOffsetY == 0f && armDef.EmitterOffsetX == 30f && armDef.SpinSpeedMin == -360f && armDef.SpinSpeedMax == -180f &&
            armDef.CollisionSpinMin == 15f && armDef.CollisionSpinMax == 15f && armDef.CollisionSpinStopAt >= 1f &&
            armDef.CollisionReflect == 0.5f && armDef.CollisionReflectStopAt >= 1f,
            $"sameDef={ReferenceEquals(armDef, mower.ArmParticle)} dur={armDef?.DurationTicks} speed={armDef?.LaunchSpeed} angle={armDef?.LaunchAngleMin}..{armDef?.LaunchAngleMax} ground={armDef?.GroundOffsetY} offX={armDef?.EmitterOffsetX} spin={armDef?.SpinSpeedMin}..{armDef?.SpinSpeedMax} cspin={armDef?.CollisionSpinMin}..{armDef?.CollisionSpinMax} stop={armDef?.CollisionSpinStopAt}");
        if (actor.LimbParticles.Count == 2 && headParticle is not null && armParticle is not null)
        {
            // r42: zombies render from Sprite = State + visualRootOffset (Z_01: +15,-8) and
            // ZombieActor.SpawnLimbParticle emits at Sprite.ToGlobal(track centre). The old
            // expectation sampled actor.ToGlobal, the raw logical mPos origin, and was off by
            // exactly the visual root even though the particles were right.
            var sprite = actor.Sprite!;
            var headLocal = body.GetTrackCenterLocal("anim_head1");
            var armLocal = body.GetTrackCenterLocal("Zombie_outerarm_lower");
            var headCenter = sprite.ToGlobal(headLocal);
            var armCenter = sprite.ToGlobal(armLocal);
            var rawHeadCenter = actor.ToGlobal(headLocal);
            var rawArmCenter = actor.ToGlobal(armLocal);
            var rootDelta = sprite.GlobalPosition - actor.ToGlobal(Vector2.Zero);
            // r10: PvzpParticleEmitter::SpawnParticle immediately runs UpdateParticle, so the
            // first observable state is Age=1 and position = spawn + post-gravity velocity.
            // Back out that one step to verify the original overlaid-track-centre emitter.
            var headSpawnX = headParticle.X - headParticle.VX;
            var headSpawnY = headParticle.Y - headParticle.VY;
            var armSpawnX = armParticle.X - armParticle.VX;
            var armSpawnY = armParticle.Y - armParticle.VY;
            Check($"mower {fps}fps: head/arm particles spawn at the overlay Sprite-global track centres (visual root +15,-8; arm emitter +30 X; order Head then Arm)",
                headParticle.Age == 1 && armParticle.Age == 1 &&
                Math.Abs(headSpawnX - headCenter.X) < 0.01f && Math.Abs(headSpawnY - headCenter.Y) < 0.01f &&
                Math.Abs(armSpawnX - (armCenter.X + 30f)) < 0.01f && Math.Abs(armSpawnY - armCenter.Y) < 0.01f &&
                Math.Abs(armParticle.Spin + MathF.PI * 0.5f) > 0.01f && armParticle.Spin < -MathF.PI * 0.5f &&
                Math.Abs(armParticle.GodotRotation + armParticle.Spin) < 0.00001f &&
                actor.LimbParticles[0].Name.ToString().StartsWith("LimbParticle_anim_head1") &&
                actor.LimbParticles[1].Name.ToString().StartsWith("LimbParticle_Zombie_outerarm_lower"),
                $"ages={headParticle.Age}/{armParticle.Age} rootDelta=({rootDelta.X:F1},{rootDelta.Y:F1}) headSpawn=({headSpawnX:F2},{headSpawnY:F2}) spriteHeadCenter=({headCenter.X:F2},{headCenter.Y:F2}) rawActorHead=({rawHeadCenter.X:F2},{rawHeadCenter.Y:F2}) armSpawn=({armSpawnX:F2},{armSpawnY:F2}) spriteArmCenter+30=({armCenter.X + 30f:F2},{armCenter.Y:F2}) rawActorArm+30=({rawArmCenter.X + 30f:F2},{rawArmCenter.Y:F2}) armSpin={armParticle.Spin:F4} godotRot={armParticle.GodotRotation:F4} names={actor.LimbParticles[0].Name},{actor.LimbParticles[1].Name}");
            // Mower drop particles must outlive the zombie: they are tick-driven, not manual actor-stepped.
            Check($"mower {fps}fps: mower limb particles are host-tick-driven and outlive the actor (not actor-manual)",
                !actor.LimbParticles[0].ManualStep && !actor.LimbParticles[1].ManualStep &&
                headParticle.VX < 0f && headParticle.VY < 0f && armParticle.VX < 0f && armParticle.VY < 0f,
                $"manual={actor.LimbParticles[0].ManualStep}/{actor.LimbParticles[1].ManualStep} headV=({headParticle.VX:F3},{headParticle.VY:F3}) armV=({armParticle.VX:F3},{armParticle.VY:F3})");
        }
        var ordered = string.Join("|", snaps.OrderBy(kv => kv.Key).Select(kv => kv.Value + "|" + Overlay(body)));
        foreach (var p in actor.LimbParticles) if (GodotObject.IsInstanceValid(p)) p.Free();
        actor.Free();
        return ordered;
    }

    private static float Val(Dictionary<int, float> d, int k) => d.TryGetValue(k, out var v) ? v : float.NaN;

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 300f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
