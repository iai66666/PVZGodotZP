using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// Headless visual acceptance: P_01 fires when anim_shooting reaches the original
/// mShootingCounter FireFrame, and Z_01's rendered _ground cursor is the same cursor
/// that moves world X. Runs the identical Actor path at 30 and 60 FPS.
/// </summary>
public partial class ActorAnimationAcceptance : Node2D
{
    private int _failures;
    private int _checks;
    private string _walkerSummary = "";

    // Original Zombie.json (1.0.0.1051, reanim fps 12) walk timelines: anim_walk = source
    // frames 44..90, anim_walk2 = source frames 91..137 (47 frames each). WalkDefinition's
    // StartFrame=44 and PlantedRanges describe the primary anim_walk numbering only, so the
    // probe takes the clip start from the playing ReanimAnimation and maps local -> source
    // frame per clip. Using walk.StartFrame + localFrame for anim_walk2 labelled real frame
    // 132 as "global=85" and applied the anim_walk stance assumptions to the wrong clip.
    //
    // Sampled stance/toe-roll intervals: inclusive source-timeline 'before' frames g, i.e.
    // frame pair g -> g+1, using the same local bands 17..24 (outer) and 41..46 (inner) the
    // acceptance already covered. The cursor spans [0, FrameCount-1), so the largest
    // reachable local 'before' frame is 45, giving the exact sampled windows anim_walk
    // outer 44+17..24=61..68, inner 44+41..45=85..89 and anim_walk2 outer 91+17..24=108..115,
    // inner 91+41..45=132..136. Source world foot drift per animation frame =
    //   (footX[g+1]-footX[g]) - (_ground[g+1]-_ground[g])
    //   anim_walk  outer 61..68   : -0.1, 0.0, -0.1, -0.1, -0.1, -0.1, -0.1, -0.2 unit
    //   anim_walk  inner 85..89   : -0.1, 0.0, -0.1, -0.1, +0.1                 unit
    //   anim_walk2 outer 108..115 : -0.2, -0.1, -0.2, -0.1, -0.2, -0.2, +0.2, +0.1 unit
    //   anim_walk2 inner 132..136 : -0.4, -0.2, -0.2, -0.1, -0.1                 unit
    // The original anim_walk2 132->133 pair rolls Zombie_innerleg_foot x 35.8 -> 35.5
    // (-0.3/frame) while _ground x rises 39.5 -> 39.6 (+0.1/frame). With the REANIM_LOOP
    // 46/47 cursor factor the source itself therefore moves the planted foot world X by
    //   -0.1*rate/100 + (-0.3)*rate/100*46/47 = -0.0518 px/tick at rate 13.152 fps.
    // That authored toe-roll makes the old fixed 0.05 px threshold invalid; every sampled
    // tick is now compared with its own original-track expectation instead.
    private static readonly (string Clip, string Track, int StartFrame, int EndFrame)[] StanceWindows =
    {
        ("anim_walk", "Zombie_outerleg_foot", 61, 68),
        ("anim_walk", "Zombie_innerleg_foot", 85, 89),
        ("anim_walk2", "Zombie_outerleg_foot", 108, 115),
        ("anim_walk2", "Zombie_innerleg_foot", 132, 136),
    };

    private static string? StanceTrack(string clip, int sourceFrame)
    {
        foreach (var window in StanceWindows)
            if (window.Clip == clip && sourceFrame >= window.StartFrame && sourceFrame <= window.EndFrame)
                return window.Track;
        return null;
    }

    public override void _Ready()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary;
        if (library is null)
        {
            GD.PrintErr("ACTOR ANIM FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        var shots30 = RunShooter(catalog, library, 30, out var muzzle30, out var muzzleMoved30);
        var shots60 = RunShooter(catalog, library, 60, out var muzzle60, out var muzzleMoved60);
        var shots144 = RunShooter(catalog, library, 144, out _, out var muzzleMoved144);
        Check(shots30.SequenceEqual(shots60), $"P_01 shot ticks differ 30/60: [{string.Join(",", shots30)}] vs [{string.Join(",", shots60)}]");
        Check(shots30.SequenceEqual(shots144), $"P_01 shot ticks differ 30/144: [{string.Join(",", shots30)}] vs [{string.Join(",", shots144)}]");
        Check(shots30.Count >= 7, "P_01 expected 7 shots in 10s, got " + shots30.Count);
        // Every shot fires on the same animation frame, so the muzzle must be the same
        // at each FireFrame; what matters is that it moved from the shot-start frame to FireFrame.
        Check(muzzleMoved30, "P_01 muzzle did not move from anim frame 0 to FireFrame (30fps)");
        Check(muzzleMoved60, "P_01 muzzle did not move from anim frame 0 to FireFrame (60fps)");
        Check(muzzleMoved144, "P_01 muzzle did not move from anim frame 0 to FireFrame (144fps)");

        var gait30 = RunZombie(catalog, library, 30);
        var gait60 = RunZombie(catalog, library, 60);
        var gait144 = RunZombie(catalog, library, 144);
        Check(Math.Abs(gait30 - gait60) < 0.001f, $"Z_01 final X differs 30/60: {gait30:F4} vs {gait60:F4}");
        Check(Math.Abs(gait30 - gait144) < 0.001f, $"Z_01 final X differs 30/144: {gait30:F4} vs {gait144:F4}");
        CheckIdleAndWalkVariants(catalog, library);

        GD.Print($"ACTOR ANIM acceptance done checks={_checks} failures={_failures} " +
                $"shots30=[{string.Join(",", shots30)}] shots60=[{string.Join(",", shots60)}] " +
                 $"muzzleMoved={muzzleMoved30}/{muzzleMoved60} " +
                $"zombieX30={gait30:F4} zombieX60={gait60:F4} zombieX144={gait144:F4} " +
                $"walker={_walkerSummary}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private List<long> RunShooter(ActorCatalog catalog, Presentation.Reanim.ReanimAssetLibrary library, int fps,
        out List<float> muzzles, out bool muzzleMoved)
    {
        var definition = catalog.GetPlant(0);
        var shoot = definition.Shoot!;
        var host = new Host(11)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };
        var actor = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 40f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 1);
        var clock = new ActorFrameClock();
        var shotTicks = new List<long>();
        muzzles = new List<float>();
        muzzleMoved = false;
        var lastCount = 0;
        long simulationTick = 0;
        var shotStartMuzzle = new Vector2(actor.State.MuzzleLocalX, actor.State.MuzzleLocalY);
        // This harness drives the fixed 100 Hz counter synchronously, so ActorSprite._Process
        // never runs; advance the body reanim once per render frame the way the real loop does.
        // P_01's source muzzle is body anim_stem + (24,-33), so the body idle must keep moving.
        var bodyPlayer = actor.Sprite?.Body;

        for (var frame = 0; frame < fps * 10; frame++)
        {
            bodyPlayer?.Advance((float)(1.0 / fps));
            var steps = clock.Advance(1d / fps);
            for (var step = 0; step < steps; step++)
            {
                simulationTick++;
                host.Tick = (int)simulationTick;
                actor.Tick(host);
                actor.SyncVisualFrame();
                if (actor.State.ShotActive && actor.State.ShotTick == 0)
                    shotStartMuzzle = new Vector2(actor.State.MuzzleLocalX, actor.State.MuzzleLocalY);

                if (host.Projectiles.Count == lastCount)
                    continue;

                lastCount = host.Projectiles.Count;
                shotTicks.Add(simulationTick);
                muzzles.Add(actor.State.MuzzleLocalX);
                var muzzleNow = new Vector2(actor.State.MuzzleLocalX, actor.State.MuzzleLocalY);
                if ((muzzleNow - shotStartMuzzle).Length() > 0.01f)
                    muzzleMoved = true;
                var head = actor.Sprite?.Head;
                Check(actor.State.ShotTick == shoot.FireTick,
                    $"P_01 fire tick counter {actor.State.ShotTick} != {shoot.FireTick}");
                Check(actor.State.ShotFrame >= shoot.FireFrame - 0.001f,
                    $"P_01 fire frame {actor.State.ShotFrame:F2} < {shoot.FireFrame:F2}");
                Check(head?.CurrentAnimation?.Name == shoot.Animation,
                    "P_01 head is not playing anim_shooting at FireFrame");
                Check(head is not null && Math.Abs(head.Cursor - actor.State.ShotFrame) < 0.15f,
                    $"P_01 visual head frame {head?.Cursor:F2} != counter frame {actor.State.ShotFrame:F2}");
                var projectile = host.Projectiles[^1];
                Check(Math.Abs(projectile.X - (actor.WorldX + actor.State.MuzzleLocalX)) < 0.01f,
                    "P_01 projectile X is not the current muzzle X");
                Check(Math.Abs(projectile.Y - (actor.WorldY + actor.State.MuzzleLocalY)) < 0.01f,
                    "P_01 projectile Y is not the current muzzle Y");
            }
        }

        return shotTicks;
    }

    private float RunZombie(ActorCatalog catalog, Presentation.Reanim.ReanimAssetLibrary library, int fps)
    {
        var definition = catalog.GetZombie(0);
        var walk = definition.Walk!;
        var host = new Host(13);
        var actor = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 700f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 2);
        var clock = new ActorFrameClock();
        var lastX = actor.WorldX;
        var checkedVisual = 0;
        var maxStep = 0f;
        var stanceTicksCompared = 0;
        var maxStanceTickSlip = 0f;
        var maxSourceExpectedTickSlip = 0f;
        var maxStanceResidual = 0f;
        var worstStanceDetail = string.Empty;
        var worstStanceResidualDetail = string.Empty;
        var stanceTracks = new SortedSet<string>(StringComparer.Ordinal);
        float? lastStanceFootX = null;
        var lastStanceKey = string.Empty;
        var playedClip = string.Empty;
        var playedClipStart = -1;

        for (var frame = 0; frame < fps * 6; frame++)
        {
            var steps = clock.Advance(1d / fps);
            for (var step = 0; step < steps; step++)
            {
                var frameBefore = actor.State.WalkFrame;
                host.Tick = (int)clock.Tick;
                actor.Tick(host);
                actor.SyncVisualFrame();
                var body = actor.Sprite?.Body;
                if (body is null)
                    continue;

                Check(body.CurrentAnimation?.Name == actor.State.WalkAnimation,
                    $"Z_01 body animation {body.CurrentAnimation?.Name} != {actor.State.WalkAnimation}");
                Check(Math.Abs(body.Cursor - actor.State.WalkLocalFrame) < 0.15f,
                    $"Z_01 visual _ground cursor {body.Cursor:F2} != state cursor {actor.State.WalkLocalFrame:F2}");
                checkedVisual++;

                // Identity and source start of the clip actually playing (44 anim_walk, 91 anim_walk2).
                var clip = body.CurrentAnimation;
                var clipName = clip?.Name ?? "<none>";
                var clipStart = clip?.StartFrame ?? -1;
                playedClip = clipName;
                playedClipStart = clipStart;

                // Zombie::UpdateZombieWalking (Reanimation::GetTrackVelocity): every 100 Hz tick
                // moves by the _ground delta of the frame it is on, at the clip's rate. No tick may
                // carry a whole frame's delta (that was the right-foot 5.1 px jump).
                var ground = walk.GroundFor(actor.State.WalkAnimation);
                var at = Math.Min(walk.FrameCount - 2, frameBefore);
                var expectedTick = -(ground[at + 1] - ground[at]) * walk.PixelsPerUnit * (actor.State.WalkRateFps / 100f);
                Check(Math.Abs((actor.WorldX - lastX) - expectedTick) < 0.001f,
                    $"Z_01 tick delta {actor.WorldX - lastX:F4} != ground velocity {expectedTick:F4} at source frame {clipStart + at} ({clipName})");
                maxStep = MathF.Max(maxStep, MathF.Abs(actor.WorldX - lastX));

                // Source-timeline frame of the clip actually playing. WalkDefinition.StartFrame
                // is only anim_walk's 44; anim_walk2 local frame 41 is original frame 132.
                var globalFrame = clipStart + frameBefore;
                var track = StanceTrack(clipName, globalFrame);
                if (track is not null)
                {
                    var spriteScaleX = actor.Sprite?.Scale.X ?? 1f;
                    var footWorldX = actor.WorldX + body.GetTrackPointLocal(track).X * spriteScaleX;
                    // Only compare ticks inside the same source frame pair: a tick that changes
                    // the integer frame used the previous frame's _ground delta and is covered
                    // by the per-tick ground-velocity check above.
                    var key = clipName + "|" + track;
                    if (lastStanceFootX is { } previousFootX && lastStanceKey == key &&
                        actor.State.WalkFrame == frameBefore)
                    {
                        var slip = footWorldX - previousFootX;
                        // Original expectation for this tick on the same frame pair g -> g+1:
                        //   body ΔX = -(_ground[g+1]-_ground[g])*ppu*rate/100
                        //   foot ΔX = (footX[g+1]-footX[g])*Sprite.Scale.X*rate/100*(FrameCount-1)/FrameCount
                        // (AdvanceGait moves X by the raw _ground delta; the visual cursor spans
                        // the REANIM_LOOP [0, FrameCount-1) range, hence the 46/47 factor.)
                        var sourceFrames = body.Definition?.FindTrack(track)?.Frames;
                        if (sourceFrames is null || globalFrame + 1 >= sourceFrames.Length)
                        {
                            Check(false, $"Z_01 source track {track} has no frame pair {globalFrame}->{globalFrame + 1}");
                        }
                        else
                        {
                            var groundDelta = ground[at + 1] - ground[at];
                            var footDelta = sourceFrames[globalFrame + 1].X - sourceFrames[globalFrame].X;
                            var spanFactor = (walk.FrameCount - 1f) / walk.FrameCount;
                            var rate = actor.State.WalkRateFps;
                            var expectedSlip = -groundDelta * walk.PixelsPerUnit * (rate / 100f) +
                                               footDelta * spriteScaleX * (rate / 100f) * spanFactor;
                            var residual = slip - expectedSlip;
                            stanceTicksCompared++;
                            stanceTracks.Add(track);
                            if (MathF.Abs(slip) > MathF.Abs(maxStanceTickSlip))
                            {
                                maxStanceTickSlip = slip;
                                worstStanceDetail = $"{clipName} {track} {globalFrame}->{globalFrame + 1} tick={clock.Tick} x={footWorldX:F4} last={previousFootX:F4} slip={slip:F5} sourceExpected={expectedSlip:F5}";
                            }
                            if (MathF.Abs(expectedSlip) > MathF.Abs(maxSourceExpectedTickSlip))
                                maxSourceExpectedTickSlip = expectedSlip;
                            if (MathF.Abs(residual) > MathF.Abs(maxStanceResidual))
                            {
                                maxStanceResidual = residual;
                                worstStanceResidualDetail = $"{clipName} {track} {globalFrame}->{globalFrame + 1} tick={clock.Tick} slip={slip:F5} != sourceExpected={expectedSlip:F5} residual={residual:F5}";
                            }
                        }
                    }
                    lastStanceFootX = footWorldX;
                    lastStanceKey = key;
                }
                else
                {
                    lastStanceFootX = null;
                }

                lastX = actor.WorldX;
            }
        }

        Check(checkedVisual > 100, "Z_01 visual cursor was not sampled");
        Check(actor.WorldX < 700f, "Z_01 did not move");
        Check(maxStep < 0.5f, $"Z_01 moved {maxStep:F3} px in one tick (must be continuous)");
        Check(stanceTicksCompared > 0,
            $"Z_01 source stance-foot windows were never sampled (clip={playedClip} start={playedClipStart})");
        Check(MathF.Abs(maxStanceResidual) < 0.001f,
            $"Z_01 stance foot world X does not follow the original foot track minus _ground (clip={playedClip} start={playedClipStart}: {worstStanceResidualDetail})");
        var walkerLine = $"clip={playedClip} start={playedClipStart} maxTickStep={maxStep:F4} " +
                         $"stanceTicks={stanceTicksCompared} stanceFootMaxTickSlip={MathF.Abs(maxStanceTickSlip):F5} " +
                         $"sourceExpectedMaxTickSlip={MathF.Abs(maxSourceExpectedTickSlip):F5} " +
                         $"stanceFootMaxResidual={MathF.Abs(maxStanceResidual):F6} tracks=[{string.Join(",", stanceTracks)}]";
        GD.Print($"ACTOR ANIM walker fps={fps} {walkerLine} worst=[{worstStanceDetail}]");
        _walkerSummary = walkerLine;
        return actor.WorldX;
    }

    private void CheckIdleAndWalkVariants(ActorCatalog catalog, Presentation.Reanim.ReanimAssetLibrary library)
    {
        var host = new Host(31);
        var idle2 = 0;
        var idle = 0;
        for (var i = 0; i < 80; i++)
        {
            var actor = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 1000f, 200f, 2,
                aiEnabled: false, isPreview: true, host: host, handle: 100 + i);
            actor.SyncVisualFrame();
            Check(actor.State.IdleChosen, "Z_01 preview has no idle variant");
            Check(actor.Sprite?.Body?.CurrentAnimation?.Name == actor.State.IdleAnimation,
                $"Z_01 idle visual {actor.Sprite?.Body?.CurrentAnimation?.Name} != {actor.State.IdleAnimation}");
            var expectedSpeed = actor.State.IdleRateFps / Math.Max(0.001f, actor.Sprite?.BodyDefinition?.Fps ?? 12f);
            Check(actor.Sprite?.Body is not null && Math.Abs(actor.Sprite.Body.Speed - expectedSpeed) < 0.01f,
                "Z_01 preview idle speed does not match source rate");
            if (actor.State.IdleAnimation == "anim_idle2")
            {
                idle2++;
                Check(actor.State.IdleRateFps is >= 12f and <= 24f, "idle2 rate outside 12..24");
            }
            else
            {
                idle++;
                Check(actor.State.IdleAnimation == "anim_idle", "unknown idle animation");
                Check(actor.State.IdleRateFps is >= 12f and <= 18f, "idle rate outside 12..18");
            }
        }
        Check(idle2 is >= 50 and <= 70, $"idle2 count {idle2}/80 != 75%");
        Check(idle is >= 10 and <= 30, $"idle count {idle}/80 != 25%");

        var walkHost = new Host(32);
        var walk2 = 0;
        var walk = 0;
        for (var i = 0; i < 80; i++)
        {
            var actor = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 800f, 240f, 2,
                aiEnabled: true, isPreview: false, host: walkHost, handle: 200 + i);
            if (actor.State.WalkAnimation == "anim_walk2")
                walk2++;
            else
            {
                walk++;
                Check(actor.State.WalkAnimation == "anim_walk", "unknown walk animation");
            }
        }
        Check(walk2 is >= 25 and <= 55, $"walk2 count {walk2}/80 != 50%");
        Check(walk is >= 25 and <= 55, $"walk count {walk}/80 != 50%");
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
            return;
        _failures++;
        GD.PrintErr("ACTOR ANIM FAIL: " + message);
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);

        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<ActorEvent> Events { get; } = new();

        public float GetRowY(int row) => 80f + row * 100f - 40f;

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Zombie.GetValueOrDefault();
            return Zombie.HasValue;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            return false;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, direction));

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) { }
    }
}
