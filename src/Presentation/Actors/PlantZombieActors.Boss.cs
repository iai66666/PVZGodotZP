using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>R164 Zomboss presentation reconstructed from 1051 source.
/// - The authored sparse Zombie_boss timeline is used untouched: upright = legs, head-enter
///   reveals the robot head, head-idle/attack play at the jaw, head-leave retracts, death at end.
///   (R163's frame382 upright-body compositing was a non-original workaround and is retired.)
/// - Original render groups are four ReanimPlayer layers with Board::AddBossRenderItem depth:
///   innerleg -> back leg row1; outerleg+body2 -> front leg row3; main -> row4; innerarm+RV ->
///   back arm row4. Stomp/dying and row1/row3 stomp shifts follow Board.cpp 5964-6013.
/// - BossSetupReanim attaches Boss_driver inline to Boss_head2 at (28,-84) x1.2, hidden when
///   parent track is blank; its idle/drive/laugh/death clips are driven from BossComponent.
/// - HeadSpit is tick-driven so ball-form contact and jaw animation stay in sync; ball anim_form
///   @16fps is held at its original starting depth mRenderOrder+1, then anim_role @2fps moves to
///   RENDER_LAYER_PARTICLE row. Ball scale and 169px art are therefore the unmodified original.
/// - Ice ball swaps Boss_eyeglow_red/Boss_mouthglow_red images to the original blue assets.
/// No simulation/RNG state is changed here; all clocks derive from existing ActorInstance state.</summary>
public sealed partial class ZombieActor
{
    private enum BossTrackGroup { Main, BackLeg, FrontLeg, BackArm }
    // Free compressed slots inside the row band, between Dancer arm (14) and Hit particle (45).
    // Source boss layers are ZOMBIE+1000 (304000) above ordinary zombies and below projectiles.
    private const int BossBackLegSlot = 20;
    private const int BossFrontLegSlot = 21;
    private const int BossMainSlot = 22;
    private const int BossBackArmSlot = 23;

    private ReanimPlayer? _bossDriver;
    private ReanimPlayer? _bossBallPlayer;
    private ReanimPlayer? _bossBallGlowPlayer;
    private ReanimPlayer? _bossBackLeg;
    private ReanimPlayer? _bossFrontLeg;
    private ReanimPlayer? _bossBackArm;
    // v1.0.15 wide-only: in real 16:9 the extra right margin exposed the first anim_spawn
    // pose (Boss_outerarm, blank in anim_idle) fully on screen → a sudden pop. See Setup.
    private ReanimPlayer? _bossOuterArm;
    // v1.0.16 hotfix: SetupBossPresentation can run from OnBound before the actor enters the
    // SceneTree (store-loot InitializeBossBattle did exactly that). GetViewport() is null there,
    // so the wide-only split is deferred until the first ApplyBossVisual inside the tree.
    private bool _bossWideOuterArmChecked;
    private readonly List<ReanimPlayer> _bossParts = new();
    private string _bossBodyClip = string.Empty;
    private string _bossDriverClip = string.Empty;
    private bool _bossBallIsFire;
    private bool _bossBallWasActive;
    private bool _bossBallAssetMissing;
    private bool _bossBlueGlow;
    private int _bossDamageVisualIndex = -1;
    private int _bossSpitEffectSerial = 0;
    // 1051 ApplyBossSmokeParticles: up to 3 attached zamboni_smoke systems on Boss_head.
    private readonly ParticleEffectNode?[] _bossSmokeNodes = new ParticleEffectNode?[3];
    private readonly Vector2[] _bossSmokeAnchors = new Vector2[3];
    private readonly bool[] _bossSmokeAnchorValid = new bool[3];
    private float _bossBodyAnimTime;
    // v1.0.15: Reanimation::mAnimTime integration (0.01*rate/frameCount each 100Hz tick) instead
    // of PhaseTicks*currentRate. This preserves the fractional pose when IceTrap makes rate 0
    // and when Chilled halves the rate again after thaw (the old formula jumped backwards).
    private double _bossBodyProgress;
    private int _bossBodyProgressHostTick = int.MinValue;
    private double _bossDriverProgress;
    private int _bossDriverProgressHostTick = int.MinValue;

    /// <summary>Probe/diagnostic access to the live boss layers.</summary>
    public ReanimPlayer? BossDriver => _bossDriver;
    public ReanimPlayer? BossBallPlayer => _bossBallPlayer;
    public ReanimPlayer? BossBallAdditivePlayer => _bossBallGlowPlayer;
    public string BossBodyClip => _bossBodyClip;
    public ReanimPlayer? BossBackLeg => _bossBackLeg;
    public ReanimPlayer? BossFrontLeg => _bossFrontLeg;
    public ReanimPlayer? BossBackArm => _bossBackArm;
    public float BossBodyAnimTime => _bossBodyAnimTime;

    private static bool IsBossOuterArmTrack(string name) =>
        name.StartsWith("Boss_outerarm", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Boss-outerarm", StringComparison.OrdinalIgnoreCase);

    private static BossTrackGroup GroupOfBossTrack(string name)
    {
        if (name.StartsWith("Boss_innerleg", StringComparison.OrdinalIgnoreCase)) return BossTrackGroup.BackLeg;
        if (name.StartsWith("Boss_outerleg", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "Boss_body2", StringComparison.OrdinalIgnoreCase)) return BossTrackGroup.FrontLeg;
        if (name.StartsWith("Boss_innerarm", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Boss_RV", StringComparison.OrdinalIgnoreCase)) return BossTrackGroup.BackArm;
        return BossTrackGroup.Main;
    }

    private void ResetBossPresentation()
    {
        if (_bossBallPlayer is not null && GodotObject.IsInstanceValid(_bossBallPlayer))
            _bossBallPlayer.QueueFree();
        if (_bossBallGlowPlayer is not null && GodotObject.IsInstanceValid(_bossBallGlowPlayer))
            _bossBallGlowPlayer.QueueFree();
        if (_bossDriver is not null && GodotObject.IsInstanceValid(_bossDriver))
        {
            Sprite?.Body?.DetachInline(_bossDriver);
            _bossDriver.QueueFree();
        }
        foreach (var part in _bossParts)
            if (GodotObject.IsInstanceValid(part)) part.QueueFree();
        _bossParts.Clear();
        _bossBackLeg = null;
        _bossFrontLeg = null;
        _bossBackArm = null;
        _bossOuterArm = null;
        _bossWideOuterArmChecked = false;
        _bossDriver = null;
        _bossBallPlayer = null;
        _bossBallGlowPlayer = null;
        _bossBodyClip = string.Empty;
        _bossDriverClip = string.Empty;
        _bossBallIsFire = false;
        _bossBallWasActive = false;
        _bossBallAssetMissing = false;
        _bossBlueGlow = false;
        _bossDamageVisualIndex = -1;
        ReleaseBossSmokeParticles();
        _bossSpitEffectSerial = 0;
        _bossBodyAnimTime = 0f;
        _bossBodyProgress = 0.0;
        _bossBodyProgressHostTick = int.MinValue;
        _bossDriverProgress = 0.0;
        _bossDriverProgressHostTick = int.MinValue;
    }

    private void SetupBossPresentation()
    {
        ResetBossPresentation();
        if (!State.IsBossZombie || Sprite?.Body is not { } body) return;
        if (body.Definition is not { } def || !body.HasTrack("Boss_head2")) return;
        try
        {
            // Image overrides used by BossHeadSpit 10132-10146 (ice ball uses blue glow).
            Assets.RegisterImageAlias(def, "IMAGE_REANIM_ZOMBIE_BOSS_EYEGLOW_BLUE", "reanim/Zombie_boss_eyeglow_blue.png");
            Assets.RegisterImageAlias(def, "IMAGE_REANIM_ZOMBIE_BOSS_MOUTHGLOW_BLUE", "reanim/Zombie_boss_mouthglow_blue.png");
            // 1051 TakeBodyDamage 7874-7892: 5 image swaps per damage index (head, jaw,
            // outerarm hand, outerarm thumb2, foot: innerleg for idx1 / outerleg for idx2).
            foreach (var tag in new[] { "HEAD", "JAW", "OUTERARM_HAND", "OUTERARM_THUMB", "FOOT" })
                foreach (var level in new[] { "1", "2" })
                {
                    var symbol = "IMAGE_REANIM_ZOMBIE_BOSS_" + tag + (tag == "FOOT" ? "_DAMAGE" : "_DAMAGE") + level;
                    var file = tag switch
                    {
                        "HEAD" => "reanim/Zombie_boss_head_damage" + level + ".png",
                        "JAW" => "reanim/Zombie_boss_jaw_damage" + level + ".png",
                        "OUTERARM_HAND" => "reanim/Zombie_boss_outerarm_hand_damage" + level + ".png",
                        "OUTERARM_THUMB" => "reanim/Zombie_boss_outerarm_thumb_damage" + level + ".png",
                        _ => "reanim/Zombie_boss_foot_damage" + level + ".png",
                    };
                    Assets.RegisterImageAlias(def, symbol, file);
                }

            var driverDef = Assets.LoadDefinition("Zombie_Boss_driver");
            var driverFps = MathF.Max(0.001f, driverDef.Fps);
            var driver = new ReanimPlayer { Name = "BossDriver", AutoAdvance = true, ZIndex = 0, Visible = false };
            driver.Configure(driverDef, "anim_idle", loop: true, speed: 18f / driverFps);
            if (body.AttachInline(driver, "Boss_head2"))
            {
                Sprite.AddChild(driver);
                _bossDriver = driver;
                _bossDriverClip = "anim_idle";
            }
            else driver.QueueFree();

            // Original BossSetupReanim render groups -> separate players so each gets its own
            // Board::AddBossRenderItem depth. The Body player itself is the MAIN group.
            foreach (var track in def.Tracks)
                if (GroupOfBossTrack(track.Name) != BossTrackGroup.Main) body.HiddenTracks.Add(track.Name);
            body.ZIndex = RowBandZ.At(4, BossMainSlot);
            _bossBackLeg = AddBossPart(def, "BossBackLeg", BossTrackGroup.BackLeg, RowBandZ.At(1, BossBackLegSlot));
            _bossFrontLeg = AddBossPart(def, "BossFrontLeg", BossTrackGroup.FrontLeg, RowBandZ.At(3, BossFrontLegSlot));
            _bossBackArm = AddBossPart(def, "BossBackArm", BossTrackGroup.BackArm, RowBandZ.At(4, BossBackArmSlot));
            // v1.0.15 wide-only separation of the normal outer arm (prefix Boss_outerarm / Boss-outerarm).
            // In 4:3 the outer arm first appears outside the screen, but a 16:9 logical viewport reveals
            // the whole anim_spawn pose in the extra right margin. On wide only, draw it in a sibling
            // player and give it a wide-only entry offset (below), so it slides in from beyond the
            // real 16:9 right edge. 4:3 keeps the original single body player untouched.
            TrySetupBossWideOuterArm(def, body);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"BOSS presentation setup failed: {ex.Message}");
        }
    }

    /// <summary>v1.0.16: only split Boss_outerarm* out of the main body when a real wide
    /// viewport is active AND the node is already in the tree. SetupBossPresentation may run
    /// from OnBound before AddChild (store-loot flow) where GetViewport() is null; in that case
    /// leave it unchecked and retry on the first ApplyBossVisual inside the tree. 4:3 marks the
    /// check done without changing any track/pixel.</summary>
    private void TrySetupBossWideOuterArm(ReanimDefinition def, ReanimPlayer body)
    {
        if (_bossWideOuterArmChecked || !IsInsideTree()) return;
        var viewport = GetViewport();
        if (viewport is null) return;
        _bossWideOuterArmChecked = true;
        if (viewport.GetVisibleRect().Size.X <= 800.5f) return;
        foreach (var tr in def.Tracks)
            if (IsBossOuterArmTrack(tr.Name)) body.HiddenTracks.Add(tr.Name);
        var outer = new ReanimPlayer { Name = "BossWideOuterArm", AutoAdvance = false, ZIndex = RowBandZ.At(4, BossMainSlot) };
        outer.Configure(def, "anim_idle", loop: true, speed: 1f);
        foreach (var tr in def.Tracks)
            if (!IsBossOuterArmTrack(tr.Name)) outer.HiddenTracks.Add(tr.Name);
        Sprite.AddChild(outer);
        _bossParts.Add(outer);
        _bossOuterArm = outer;
    }

    private float BossWideVisibleWidth()
    {
        if (!IsInsideTree()) return 0f;
        var viewport = GetViewport();
        return viewport?.GetVisibleRect().Size.X ?? 0f;
    }

    private ReanimPlayer? AddBossPart(ReanimDefinition def, string name, BossTrackGroup group, int z)
    {
        if (Sprite is null) return null;
        var player = new ReanimPlayer { Name = name, AutoAdvance = false, ZIndex = z };
        player.Configure(def, "anim_idle", loop: true, speed: 1f);
        foreach (var track in def.Tracks)
            if (GroupOfBossTrack(track.Name) != group) player.HiddenTracks.Add(track.Name);
        Sprite.AddChild(player);
        _bossParts.Add(player);
        return player;
    }

    /// <summary>v1.0.17 D: called every frozen host tick (IceTrap/butter) so the missed-render
    /// catch-up below never counts frozen ticks as animation updates. Progress/cursor stays put.</summary>
    public void HoldBossAnimationClocks()
    {
        _bossBodyProgressHostTick = Host.Tick;
        _bossDriverProgressHostTick = Host.Tick;
    }

    private int BossElapsedTicks(BossComponent? boss)
    {
        var elapsed = boss?.PhaseTicks ?? 0;
        // BUNGEES_DROP keeps the anim_bungee_1_enter clip without replaying it. BossComponent
        // resets its state clock on the DROP transition, so add the 84 ticks already played.
        if (boss is not null && bossCurrentState == BossComponent.BungeesDrop) elapsed += 84;
        return Math.Max(0, elapsed);
    }

    // Set by ApplyBossVisual just before BossElapsedTicks (keeps helper signature small).
    private int bossCurrentState = -1;

    /// <summary>Reanimation::Update mAnimTime semantics: rate/frameCount per 100Hz tick, then
    /// GetFrameTime uses mAnimTime * (FrameCount-1) for ordinary LOOP / PLAY_ONCE clips.</summary>
    private static float BossNormalizedTime(int frameCount, float rateFps, float elapsedTicks, bool loop)
    {
        if (frameCount <= 0 || rateFps <= 0f) return 0f;
        var t = elapsedTicks * rateFps / (100f * frameCount);
        if (loop) t -= MathF.Floor(t);
        else t = Math.Clamp(t, 0f, 1f);
        return t;
    }

    private static float BossCursor(float normalized, int frameCount) =>
        Math.Max(0, frameCount - 1) * Math.Clamp(normalized, 0f, 1f);

    private void SetBossPartCursor(ReanimPlayer player, float normalized)
    {
        var frames = player.CurrentAnimation?.FrameCount ?? 0;
        if (frames <= 1) return;
        player.SeekFramePosition(BossCursor(normalized, frames));
    }

    /// <summary>Board.cpp 5964-6013 AddBossRenderItem depth. Back leg src row1, front leg src
    /// row3, main src row4, back arm src row4(+3). Dying moves back arm to row1; while stomping
    /// (animTime .25..75) targetRow1 lifts back leg to row2 and targetRow3 lowers front leg row4.</summary>
    private void SyncBossPartDepth(ReanimPlayer body, BossComponent? boss)
    {
        var backRow = 1; var frontRow = 3; var armRow = 4;
        if (State.State == BossComponent.Defeated) armRow = 1;
        else if (State.State == BossComponent.Stomping && boss is not null &&
                 _bossBodyAnimTime > 0.25f && _bossBodyAnimTime < 0.75f)
        {
            if (boss.TargetRow == 1) backRow = 2;
            else if (boss.TargetRow == 3) frontRow = 4;
        }
        body.ZIndex = RowBandZ.At(4, BossMainSlot);
        if (_bossBackLeg is not null) _bossBackLeg.ZIndex = RowBandZ.At(backRow, BossBackLegSlot);
        if (_bossFrontLeg is not null) _bossFrontLeg.ZIndex = RowBandZ.At(frontRow, BossFrontLegSlot);
        if (_bossBackArm is not null)
        {
            _bossBackArm.ZIndex = RowBandZ.At(armRow, BossBackArmSlot);
            // Zombie::DrawBossBackArm 9714-9732: only the back-arm render group is shifted
            // while dropping the RV / bungees so its hand reaches the chosen target cell.
            var offset = Vector2.Zero;
            if (boss is not null)
            {
                if (State.State == BossComponent.DropRv)
                    offset = new Vector2(boss.TargetCol * 80f, (boss.TargetRow - 1) * 85f - boss.TargetCol * 20f);
                else if (State.State is BossComponent.BungeesEnter or BossComponent.BungeesDrop or BossComponent.BungeesLeave)
                    offset = new Vector2(boss.TargetCol * 80f - 23f, 0f);
            }
            _bossBackArm.Position = offset;
        }
    }

    private void SyncBossTints(ReanimPlayer body)
    {
        foreach (var part in _bossParts)
        {
            part.Tint = body.Tint;
            part.SetExtraAdditiveColor(body.ExtraAdditiveColor);
        }
        if (_bossDriver is not null)
        {
            _bossDriver.Tint = body.Tint;
            _bossDriver.SetExtraAdditiveColor(body.ExtraAdditiveColor);
        }
        // v1.0.20: 1051 DrawReanim 5637-5639 sets mColorOverride/mExtraAdditiveColor only on
        // aBodyReanim (boss body), while DrawBossFireBall 9696-9709 draws mBossFireBallReanimID
        // separately without copying that tint. The boss chilled blue body tint must NOT be
        // applied to the ball or its additive glow (it made orange fireball multiply dark).
    }

    /// <summary>Zombie::BossSetupReanim / UpdateBoss driver contract. The driver is attached
    /// inline after Boss_head2 (hidden whenever the parent track is blank) at (28,-84) x1.2.
    /// In HEAD_SPIT it is tick-driven: anim_drive@36fps before contact, anim_laugh@18fps after.
    /// Else it runs idle@18fps (chilled half, IceTrap speed0) and anim_death on Defeated.</summary>
    private void SyncBossDriver(bool frozen = false)
    {
        if (Sprite?.Body is not { } body || body.Definition is null) return;
        SyncBossTints(body);
        // Frozen branch also calls this helper; refresh image states that can change while paused.
        var bossComp = State.GetComponent<BossComponent>();
        SyncBossDamageImages(body, bossComp);
        SyncBossSmokeParticles(body, bossComp);
        if (_bossDriver is null) return;
        var visible = Sprite.Visible && !State.AshDeathStarted && !State.ImmediateBodyRemoval &&
                      body.IsTrackVisibleNow("Boss_head2");
        _bossDriver.Visible = visible;
        if (!visible)
        {
            _bossDriver.Speed = 0f;
            return;
        }
        var boss = State.GetComponent<BossComponent>();
        var local = new Transform2D(0f, new Vector2(1.2f, 1.2f), 0f, new Vector2(28f, -84f));
        var head = body.GetTrackTransform("Boss_head2");
        if (frozen)
        {
            // 1051 UpdateBoss 10236-10267: mIceTrapCounter!=0 → aHeadReanim->mAnimRate=0.
            // Hold the current driver clip/cursor exactly, including HeadSpit/Defeated phases.
            _bossDriver.AutoAdvance = false;
            _bossDriver.Speed = 0f;
            _bossDriver.OverlayTransform = head * local;
            return;
        }
        var clip = "anim_idle";
        var loop = true;
        var rate = 18f;
        if (State.State == BossComponent.Defeated)
        {
            // 1051 UpdateDeath 9214-9222: .99 driver anim_flag@30 once; after its loop
            // anim_flag_loop@17 LOOP. Before .99 driver anim_death@18 runs from PlayDeathAnim.
            if (boss is not null && boss.DeathFlagStarted)
            {
                var flagFrames = _bossDriver.Definition?.FindAnimation("anim_flag")?.FrameCount ?? 14;
                var flagDurTicks = (int)MathF.Ceiling(flagFrames * 100f / 30f);
                if (boss.DeathFlagElapsedTicks >= flagDurTicks)
                {
                    clip = "anim_flag_loop"; loop = true; rate = 17f;
                    var loopFrames = _bossDriver.Definition?.FindAnimation("anim_flag_loop")?.FrameCount ?? 9;
                    var tLoop = BossNormalizedTime(loopFrames, rate, boss.DeathFlagElapsedTicks - flagDurTicks, true);
                    SetBossPartCursor(_bossDriver, tLoop);
                }
                else
                {
                    clip = "anim_flag"; loop = false; rate = 30f;
                    var tFlag = BossNormalizedTime(flagFrames, rate, boss.DeathFlagElapsedTicks, false);
                    SetBossPartCursor(_bossDriver, tFlag);
                }
                _bossDriver.AutoAdvance = false;
                _bossDriver.Speed = 1f;
            }
            else
            {
                clip = "anim_death"; loop = false; rate = 18f;
                _bossDriver.AutoAdvance = false;
                _bossDriver.Speed = 1f;
                var deathFrames = _bossDriver.Definition?.FindAnimation("anim_death")?.FrameCount ?? 86;
                var tDeath = BossNormalizedTime(deathFrames, rate, boss?.PhaseTicks ?? 0, false);
                SetBossPartCursor(_bossDriver, tDeath);
            }
        }
        else if (State.State == BossComponent.HeadSpit)
        {
            // v1.0.17 B: source BossHeadSpitContact switches the driver to anim_laugh at
            // BODY mAnimTime .42 (ShouldTriggerTimedEvent), not at raw tick140. With chilled
            // halving the body rate this would otherwise smile 140 ticks early while jaw is
            // still in anim_drive. _bossBodyAnimTime was advanced just above for this tick.
            if (_bossBodyAnimTime >= 0.42f) { clip = "anim_laugh"; rate = 18f; }
            else { clip = "anim_drive"; rate = 36f; }
        }
        var fps = MathF.Max(0.001f, _bossDriver.Definition?.Fps ?? 17f);
        var driverClipChanged = !string.Equals(_bossDriverClip, clip, StringComparison.Ordinal);
        if (driverClipChanged)
        {
            if (_bossDriver.Definition?.FindAnimation(clip) is null) clip = "anim_idle";
            _bossDriver.Play(clip, loop, rate / fps);
            _bossDriverClip = clip;
            _bossDriverProgress = 0.0;
            _bossDriverProgressHostTick = Host.Tick;
            if (State.State == BossComponent.HeadSpit)
            {
                // PlayReanim runs inside UpdateBoss; UpdateReanim at tick end advances one update.
                // v1.0.17 B/D: if this is the first render after several skipped host ticks,
                // seed the driver at the BODY mAnimTime-derived number of updates: anim_drive
                // starts with HeadSpit, anim_laugh starts at the .42 contact tick. This keeps
                // the driver mouth/laugh cursor aligned under both chilled and low-FPS pacing.
                var startFrames = _bossDriver.CurrentAnimation?.FrameCount ?? 1;
                var startRate = State.ChilledTicks > 0 ? 6f : rate;
                var startUpdates = 1;
                if (boss is not null && _bossBodyProgressHostTick == Host.Tick)
                {
                    var hsFrames = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
                    var bodyUpdate = 0.01 * (State.ChilledTicks > 0 ? 6.0 : 12.0) / hsFrames;
                    if (bodyUpdate > 0.0)
                    {
                        if (string.Equals(clip, "anim_laugh", StringComparison.Ordinal))
                            startUpdates = Math.Max(1, (int)Math.Floor((_bossBodyAnimTime - 0.42f) / bodyUpdate + 0.0001) + 1);
                        else
                            startUpdates = Math.Max(1, (int)Math.Floor(_bossBodyAnimTime / bodyUpdate + 0.0001));
                    }
                }
                for (var dt = 0; dt < Math.Clamp(startUpdates, 1, 10000); dt++)
                    _bossDriverProgress += 0.01 * startRate / Math.Max(1, startFrames);
            }
        }
        if (State.State == BossComponent.HeadSpit)
        {
            // v1.0.15 incremental driver mAnimTime, like the body: freeze stops ticks and does not
            // alter the fractional progress; after thaw the old/laugh clip resumes where it held.
            // 1051 UpdateBoss 10255-10257: while chilled the driver is forced to 6 fps (not 36*.5).
            _bossDriver.AutoAdvance = false;
            _bossDriver.Speed = 1f;
            var frames = _bossDriver.CurrentAnimation?.FrameCount ?? 1;
            var driverRate = State.ChilledTicks > 0 ? 6f : rate;
            if (!driverClipChanged && _bossDriverProgressHostTick != Host.Tick)
            {
                // v1.0.17 D: one render frame can span several 100Hz host steps. Advance the
                // normalized body/driver clock for EVERY missed step, not just one per frame
                // (otherwise the arm pose lags behind BossBungeeSpawn at tick84 in real time).
                var missed = Math.Clamp(Host.Tick - _bossDriverProgressHostTick, 0, 10000);
                _bossDriverProgressHostTick = Host.Tick;
                for (var mt = 0; mt < missed; mt++)
                {
                    _bossDriverProgress += 0.01 * driverRate / Math.Max(1, frames);
                    _bossDriverProgress -= Math.Floor(_bossDriverProgress); // original laugh/drive are LOOP
                }
            }
            SetBossPartCursor(_bossDriver, (float)_bossDriverProgress);
        }
        else if (State.State != BossComponent.Defeated)
        {
            _bossDriver.AutoAdvance = true;
            var chill = State.ChilledTicks > 0 ? 0.5f : 1f;
            _bossDriver.Speed = rate / fps * chill;
        }
        _bossDriver.OverlayTransform = head * local;
    }

    /// <summary>Zombie::BossHeadSpitEffect/Contact: anim_form 16f@16fps is formed in place at
    /// its original starting depth; after it completes, anim_role loops at 2fps and jumps to
    /// RENDER_LAYER_PARTICLE row. No scale override: the original keyed scale grows the 169px
    /// art from ~18px at birth (sx .109) to full size 1.0 throughout anim_form.</summary>
    private void SyncBossBall()
    {
        var boss = State.GetComponent<BossComponent>();
        if (boss is null) return;
        if (!boss.FireballActive || _bossBallAssetMissing || boss.FireRow < 0)
        {
            if (_bossBallPlayer is not null && GodotObject.IsInstanceValid(_bossBallPlayer))
                _bossBallPlayer.Visible = false;
            if (_bossBallGlowPlayer is not null && GodotObject.IsInstanceValid(_bossBallGlowPlayer))
                _bossBallGlowPlayer.Visible = false;
            _bossBallWasActive = false;
            return;
        }
        if (_bossBallPlayer is null || !GodotObject.IsInstanceValid(_bossBallPlayer) ||
            _bossBallIsFire != boss.IsFireBall)
        {
            if (_bossBallPlayer is not null && GodotObject.IsInstanceValid(_bossBallPlayer)) _bossBallPlayer.QueueFree();
            if (_bossBallGlowPlayer is not null && GodotObject.IsInstanceValid(_bossBallGlowPlayer)) _bossBallGlowPlayer.QueueFree();
            _bossBallGlowPlayer = null;
            try
            {
                var assetName = boss.IsFireBall ? "Zombie_boss_fireball" : "Zombie_boss_iceball";
                var def = Assets.LoadDefinition(assetName);
                var ball = new ReanimPlayer { Name = "BossBall", AutoAdvance = false, ZIndex = 0, Visible = false };
                ball.Configure(def, "anim_form", loop: false, speed: 1f);
                // DrawBossFireBall 9703-9709: base normal group, then additive group(s), then top.
                // Fire assigns additive + superglow; ice assigns ice_highlight. Hide them from
                // the normal player and draw only those tracks in a sibling CanvasItem with
                // BlendMode.Add, exactly after the normal pass at the same Z.
                foreach (var track in def.Tracks)
                    if (IsBossBallAdditiveTrack(track.Name)) ball.HiddenTracks.Add(track.Name);
                AddChild(ball);
                var glow = new ReanimPlayer { Name = "BossBallAdditive", AutoAdvance = false, ZIndex = 0, Visible = false };
                glow.Configure(def, "anim_form", loop: false, speed: 1f);
                foreach (var track in def.Tracks)
                    if (!IsBossBallAdditiveTrack(track.Name)) glow.HiddenTracks.Add(track.Name);
                glow.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                AddChild(glow);
                _bossBallPlayer = ball;
                _bossBallGlowPlayer = glow;
                _bossBallIsFire = boss.IsFireBall;
                _bossBallWasActive = false;
            }
            catch (Exception ex)
            {
                _bossBallAssetMissing = true;
                GD.PushWarning($"BOSS ball reanimation unavailable: {ex.Message}");
                return;
            }
        }
        var player = _bossBallPlayer!;
        player.Tint = Colors.White; // v1.0.20: ball never inherits the chilled body ColorOverride
        var age = Math.Max(0, boss.FireballAgeTicks);
        const int formTicks = 100; // 16 frames at the authored 16fps
        // The loopCount->anim_role switch is evaluated in UpdateBossFireball before the
        // reanimation Update that reaches mLoopCount>0; so role starts on age 101, not 100.
        var role = age > formTicks;
        var clip = role ? "anim_role" : "anim_form";
        if (!string.Equals(player.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase))
            player.Play(clip, role, 1f);
        player.AutoAdvance = false;
        player.Speed = 1f;
        var frames = player.CurrentAnimation?.FrameCount ?? 1;
        var t = BossNormalizedTime(frames, role ? 2f : 16f, role ? age - formTicks : age, role);
        SetBossPartCursor(player, t);
        var world = new Vector2(boss.FireballX, Host.GetBoardPosYBasedOnRow(boss.FireballX + 75f, boss.FireRow) - 90f);
        player.Position = world - Position;
        // BossHeadSpitContact AddReanimation uses boss mRenderOrder+1 (ZOMBIE row2 offset4 +1);
        // only after anim_form completes does source set MakeRenderOrder(PARTICLE,row,0).
        // 1051 ZombieInitialize 617/814: boss mRenderOrder = RENDER_LAYER_TOP + row0 +4; the
        // anim_form ball is AddReanimation(mRenderOrder+1) → TOP layer, above every boss part
        // (RENDER_LAYER_BOSS). Only after anim_form does it move to PARTICLE layer / its row.
        if (role) { player.ZAsRelative = true; player.ZIndex = RowBandZ.At(boss.FireRow, RowBandZ.ParticleSlot); }
        else { player.ZAsRelative = false; player.ZIndex = LevelLayerZ.TopParticle; }
        player.Visible = true;
        if (_bossBallGlowPlayer is { } glowPlayer && GodotObject.IsInstanceValid(glowPlayer))
        {
            if (!string.Equals(glowPlayer.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase))
                glowPlayer.Play(clip, role, 1f);
            glowPlayer.AutoAdvance = false;
            glowPlayer.Speed = 1f;
            SetBossPartCursor(glowPlayer, t);
            glowPlayer.Position = player.Position;
            glowPlayer.ZAsRelative = player.ZAsRelative;
            glowPlayer.ZIndex = player.ZIndex;
            glowPlayer.Tint = Colors.White; // source ball reanim has no body chilled tint
            glowPlayer.Visible = true;
        }
        _bossBallWasActive = true;
    }

    private static bool IsBossBallAdditiveTrack(string name) =>
        name.Equals("additive", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("superglow", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("ice_highlight", StringComparison.OrdinalIgnoreCase);



    /// <summary>1051 ApplyBossSmokeParticles 10597-10630. Attaches up to three ZAMBONI_SMOKE
    /// particles to Boss_head at (120,30)/(205,58) and, when HP < 10%, (193,27), with
    /// DontDrawIfParentHidden (only draw while Boss_head track is showing).</summary>
    private void SyncBossSmokeParticles(ReanimPlayer body, BossComponent? boss)
    {
        if (boss is null) return;
        var desired = 0;
        if (boss.BossSmokeEnabled)
        {
            desired = 2;
            if (State.Health < State.MaxHealth / 10) desired = 3;
        }
        for (var i = 0; i < 3; i++)
        {
            if (i >= desired)
            {
                if (_bossSmokeNodes[i] is { } old && GodotObject.IsInstanceValid(old)) old.QueueFree();
                _bossSmokeNodes[i] = null;
                _bossSmokeAnchorValid[i] = false;
                continue;
            }
            var anchor = BossSmokeAnchor(body, i);
            var node = _bossSmokeNodes[i];
            if (node is null || !GodotObject.IsInstanceValid(node))
            {
                node = SpawnActorParticle("zamboni_smoke", anchor.X, anchor.Y, 400000);
                if (node is null) return;
                node.Name = $"ParticleEffect_boss_smoke_{i}";
                _bossSmokeNodes[i] = node;
                _bossSmokeAnchors[i] = anchor;
                _bossSmokeAnchorValid[i] = true;
            }
            else
            {
                if (_bossSmokeAnchorValid[i] && node.State is { } smokeState)
                {
                    var delta = anchor - _bossSmokeAnchors[i];
                    if (delta.LengthSquared() > 0.0001f) smokeState.Translate(delta.X, delta.Y);
                }
                _bossSmokeAnchors[i] = anchor;
                _bossSmokeAnchorValid[i] = true;
            }
            if (GodotObject.IsInstanceValid(node))
                node.Visible = body.IsTrackVisibleNow("Boss_head");
        }
    }
    private Vector2 BossSmokeAnchor(ReanimPlayer body, int index)
    {
        var offset = index switch
        {
            0 => new Vector2(120f, 30f),
            1 => new Vector2(205f, 58f),
            _ => new Vector2(193f, 27f),
        };
        var local = body.GetTrackPointLocal("Boss_head", offset);
        var basePos = new Vector2(State.X, State.Y) + (Sprite?.Position ?? Vector2.Zero);
        return basePos + new Vector2(local.X * (Sprite?.Scale.X ?? 1f), local.Y * (Sprite?.Scale.Y ?? 1f));
    }
    private void ReleaseBossSmokeParticles()
    {
        for (var i = 0; i < 3; i++)
        {
            if (_bossSmokeNodes[i] is { } node && GodotObject.IsInstanceValid(node)) node.QueueFree();
            _bossSmokeNodes[i] = null;
            _bossSmokeAnchorValid[i] = false;
        }
    }

    /// <summary>1051 TakeBodyDamage boss damage overlays. Applied to every original render
    /// group player that owns the track (head/jaw/hand on main; innerleg foot on back-leg;
    /// outerleg foot on front-leg). TrackImageOverrides is per player, so body-only would not
    /// change the separated legs.</summary>
    private void SyncBossDamageImages(ReanimPlayer body, BossComponent? boss)
    {
        var idx = boss?.DamageVisualIndex ?? 0;
        if (idx == _bossDamageVisualIndex) return;
        _bossDamageVisualIndex = idx;
        if (idx == 1)
        {
            SetBossDamageImage("Boss_head", "IMAGE_REANIM_ZOMBIE_BOSS_HEAD_DAMAGE1");
            SetBossDamageImage("Boss_jaw", "IMAGE_REANIM_ZOMBIE_BOSS_JAW_DAMAGE1");
            SetBossDamageImage("Boss_outerarm_hand", "IMAGE_REANIM_ZOMBIE_BOSS_OUTERARM_HAND_DAMAGE1");
            SetBossDamageImage("Boss_outerarm_thumb2", "IMAGE_REANIM_ZOMBIE_BOSS_OUTERARM_THUMB_DAMAGE1");
            SetBossDamageImage("Boss_innerleg_foot", "IMAGE_REANIM_ZOMBIE_BOSS_FOOT_DAMAGE1");
        }
        else if (idx == 2)
        {
            SetBossDamageImage("Boss_head", "IMAGE_REANIM_ZOMBIE_BOSS_HEAD_DAMAGE2");
            SetBossDamageImage("Boss_jaw", "IMAGE_REANIM_ZOMBIE_BOSS_JAW_DAMAGE2");
            SetBossDamageImage("Boss_outerarm_hand", "IMAGE_REANIM_ZOMBIE_BOSS_OUTERARM_HAND_DAMAGE2");
            SetBossDamageImage("Boss_outerarm_thumb2", "IMAGE_REANIM_ZOMBIE_BOSS_OUTERARM_THUMB_DAMAGE2");
            SetBossDamageImage("Boss_outerleg_foot", "IMAGE_REANIM_ZOMBIE_BOSS_FOOT_DAMAGE2");
        }
        else
        {
            foreach (var track in new[] { "Boss_head", "Boss_jaw", "Boss_outerarm_hand", "Boss_outerarm_thumb2", "Boss_innerleg_foot", "Boss_outerleg_foot" })
                ClearBossDamageImage(track);
        }
    }
    private IEnumerable<ReanimPlayer> BossDamagePlayers()
    {
        if (Sprite?.Body is { } body) yield return body;
        if (_bossBackLeg is not null) yield return _bossBackLeg;
        if (_bossFrontLeg is not null) yield return _bossFrontLeg;
        if (_bossBackArm is not null) yield return _bossBackArm;
    }
    private void SetBossDamageImage(string track, string symbol)
    {
        foreach (var player in BossDamagePlayers())
            if (player.HasTrack(track)) player.SetTrackImageOverride(track, symbol);
    }
    private void ClearBossDamageImage(string track)
    {
        foreach (var player in BossDamagePlayers())
            if (player.HasTrack(track)) player.ClearTrackImageOverride(track);
    }


    /// <summary>1051 BossHeadSpitEffect 10082-10110 at animTime .37: PARTICLE_ZOMBIE_BOSS_FIREBALL
    /// at (mPosX + Boss_jaw transX +100, mPosY + transY +50), renderOrder+2. Ice overrides the
    /// emitter image to IMAGE_ZOMBIE_BOSS_ICEBALL_PARTICLES -> our duplicated catalog system.</summary>
    private void SyncBossSpitEffect(ReanimPlayer body, BossComponent? boss)
    {
        if (boss is null || boss.SpitEffectSerial == _bossSpitEffectSerial) return;
        _bossSpitEffectSerial = boss.SpitEffectSerial;
        if (State.State != BossComponent.HeadSpit) return;
        var jaw = body.GetTrackTransform("Boss_jaw").Origin;
        var world = new Vector2(jaw.X + 100f, jaw.Y + 50f);
        SpawnActorParticle(boss.IsFireBall ? "zombie_boss_fireball" : "zombie_boss_iceball", world.X, world.Y, 400000);
    }

    /// <summary>v1.0.16 1051 BossDestroyIceballInRow 10050: PARTICLE_ICEBALL_DEATH at TOP.</summary>
    public void SpawnBossIceballDeathEffect(float worldX, float worldY)
    {
        SpawnActorParticle("iceball_death", worldX, worldY, 400000);
    }

    /// <summary>v1.0.16 1051 Board::RemoveParticleByType(FIREBALL_TRAIL/ICEBALL_TRAIL) at
    /// BossDestroyFireball 10077 / BossDestroyIceballInRow 10054. All live systems of that
    /// authored trail type are removed, independent of owner actor or currently active ball.</summary>
    public void RemoveBossBallTrailParticles(bool fire)
    {
        var token = fire ? "fireball_trail" : "iceball_trail";
        foreach (var n in GetTree().GetNodesInGroup("pvz_particle_effect"))
        {
            if (!n.Name.ToString().Contains(token, StringComparison.Ordinal)) continue;
            n.RemoveFromGroup("pvz_particle_effect");
            n.QueueFree();
        }
    }

    /// <summary>1051 HitIceTrap 8379-8382: freezing a boss in PHASE_BOSS_HEAD_SPIT removes
    /// PARTICLE_ZOMBIE_BOSS_FIREBALL (both fire and overridden-image ice use the same source
    /// type) immediately. Our particles are sibling nodes in pvz_particle_effect.</summary>
    private void RemoveBossSpitParticlesOnIceTrap()
    {
        foreach (var n in GetTree().GetNodesInGroup("pvz_particle_effect"))
        {
            var name = n.Name.ToString();
            if (name.Contains("zombie_boss_fireball", StringComparison.Ordinal) ||
                name.Contains("zombie_boss_iceball", StringComparison.Ordinal))
                n.QueueFree();
        }
    }

    private void SyncBossGlow(ReanimPlayer body, BossComponent? boss)
    {
        var iceSpit = boss is not null && State.State == BossComponent.HeadSpit && !boss.IsFireBall;
        if (iceSpit == _bossBlueGlow) return;
        _bossBlueGlow = iceSpit;
        if (iceSpit)
        {
            body.SetTrackImageOverride("Boss_eyeglow_red", "IMAGE_REANIM_ZOMBIE_BOSS_EYEGLOW_BLUE");
            body.SetTrackImageOverride("Boss_mouthglow_red", "IMAGE_REANIM_ZOMBIE_BOSS_MOUTHGLOW_BLUE");
        }
        else
        {
            body.ClearTrackImageOverride("Boss_eyeglow_red");
            body.ClearTrackImageOverride("Boss_mouthglow_red");
        }
    }

    /// <summary>R164 boss clip selection from 1051 Zombie.cpp 9980-10469. All clips use the
    /// original player's frame ranges/rates. The body clock is advanced from BossComponent's
    /// PhaseTicks instead of wall time, so IceTrap freezes pose and jaw exactly with simulation,
    /// and the snapshot at tick N is the original pose at tick N.</summary>
    private bool ApplyBossVisual()
    {
        if (!State.IsBossZombie || Sprite?.Body is not { } body || body.Definition is null) return false;
        // Retry the wide-only outer-arm split lazily when Setup ran before tree entry.
        TrySetupBossWideOuterArm(body.Definition, body);
        var clip = "anim_idle";
        var loop = true;
        var rate = 6f;
        var boss = State.GetComponent<BossComponent>();
        bossCurrentState = State.State;
        if (State.IsPreview)
        {
            clip = "anim_idle"; loop = true; rate = 6f;
        }
        else switch (State.State)
        {
            case BossComponent.Enter: clip = "anim_enter"; loop = false; rate = 12f; break;
            case BossComponent.Idle: clip = "anim_idle"; loop = true; rate = 6f; break;
            case BossComponent.Spawning:
                clip = "anim_spawn_" + (Math.Clamp(boss?.TargetRow ?? 0, 0, 4) + 1);
                loop = false; rate = 12f; break;
            case BossComponent.Stomping:
                clip = "anim_stomp_" + (Math.Clamp(boss?.TargetRow ?? 0, 0, 3) + 1);
                loop = false; rate = 12f; break;
            case BossComponent.BungeesEnter:
            case BossComponent.BungeesDrop:
                clip = "anim_bungee_1_enter"; loop = false; rate = 12f; break;
            case BossComponent.BungeesLeave:
                clip = "anim_bungee_1_leave"; loop = false; rate = 18f; break;
            case BossComponent.DropRv: clip = "anim_RV_1"; loop = false; rate = 16f; break;
            case BossComponent.HeadEnter: clip = "anim_head_enter"; loop = false; rate = 12f; break;
            case BossComponent.HeadIdleBefore: clip = "anim_head_idle"; loop = true; rate = 12f; break;
            case BossComponent.HeadSpit:
                clip = "anim_head_attack_" + (Math.Clamp(boss?.FireRow ?? 0, 0, 4) + 1);
                loop = false; rate = 12f; break;
            case BossComponent.HeadIdleAfter: clip = "anim_head_idle"; loop = true; rate = 12f; break;
            case BossComponent.HeadLeave:
                clip = "anim_head_leave"; loop = false; rate = State.Health <= 1 ? 24f : 12f; break;
            case BossComponent.Defeated: clip = "anim_death"; loop = false; rate = 18f; break;
        }
        var fps = MathF.Max(0.001f, body.Definition.Fps);
        var chill = State.ChilledTicks > 0 ? 0.5f : 1f;
        rate *= chill;
        bool clipChanged = !string.Equals(_bossBodyClip, clip, StringComparison.Ordinal) ||
                           !string.Equals(body.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase);
        if (clipChanged)
        {
            if (!Sprite.PlayBody(clip, loop, 1f, force: true))
            {
                clip = "anim_idle"; loop = true; rate = 6f * chill;
                if (!Sprite.PlayBody(clip, loop, 1f, force: true)) return false;
            }
            _bossBodyClip = clip;
            foreach (var part in _bossParts)
            {
                if (!string.Equals(part.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase))
                    part.Play(clip, loop, 1f);
            }
        }
        // R164: all boss layers are tick-driven; real-time _Process must not advance independently.
        body.AutoAdvance = false;
        body.Speed = 1f;
        foreach (var part in _bossParts) { part.AutoAdvance = false; part.Speed = 1f; }
        var frames = body.CurrentAnimation?.FrameCount ?? 1;
        if (clipChanged)
        {
            // Zombie::UpdatePlaying runs UpdateBoss (PlayZombieReanim resets mAnimTime=0) and then
            // calls UpdateReanim at the END of the same 100Hz tick: the new clip already advances
            // one authored update on its entry tick. (The old PhaseTicks formula showed frame0.)
            _bossBodyProgress = 0.0;
            _bossBodyProgressHostTick = Host.Tick;
            // v1.0.17 D: if multiple 100Hz steps elapsed between the state transition and the
            // first render of this clip, consume all of its updates (phaseTicks counts steps
            // after the entry tick; entry tick itself is +1). Previously only one update was
            // applied, leaving the arm pose permanently behind at low FPS/high simulation rate.
            var initialUpdates = _bossBodyProgressHostTick == int.MinValue
                ? 1
                : Math.Clamp(Host.Tick - _bossBodyProgressHostTick, 1, 10000);
            for (var ut = 0; ut < initialUpdates; ut++)
            {
                _bossBodyProgress += 0.01 * rate / Math.Max(1, frames);
                if (loop) _bossBodyProgress -= Math.Floor(_bossBodyProgress);
                else _bossBodyProgress = Math.Min(1.0, _bossBodyProgress);
            }
        }
        else if (_bossBodyProgressHostTick != Host.Tick)
        {
            // v1.0.17 D: catch up all host steps since the previous render, preserving the
            // exact per-step Reanimation::Update float/double accumulation. The old single
            // advance per frame made the body timeline lag whenever real-time frames skipped
            // 100Hz ticks: at tick84 the game had spawned bungees but the hand pose could still
            // be at an earlier anim_bungee_1_enter frame (D wide/4:3 early-hand-off).
            var missed = Math.Clamp(Host.Tick - _bossBodyProgressHostTick, 0, 10000);
            _bossBodyProgressHostTick = Host.Tick;
            for (var mt = 0; mt < missed; mt++)
            {
                _bossBodyProgress += 0.01 * rate / Math.Max(1, frames);
                if (loop) _bossBodyProgress -= Math.Floor(_bossBodyProgress);
                else _bossBodyProgress = Math.Min(1.0, _bossBodyProgress);
            }
        }
        var t = (float)_bossBodyProgress;
        _bossBodyAnimTime = t;
        if (boss is not null) boss.BodyAnimTime = t;
        SetBossPartCursor(body, t);
        foreach (var part in _bossParts) SetBossPartCursor(part, t);
        SyncBossSpitEffect(body, boss);
        SyncBossPartDepth(body, boss);
        // v1.0.20 follow-up: the v1.0.15 wide-only outerarm slide-in was a port invention,
        // not 1051 or any wide-screen reference. It left the separated outer arm displaced
        // during Spawning and (with the old `:1f`) teleported it on Idle. Remove the entrance
        // offset entirely: the wide outerarm always uses the authored transform (0,0), in every
        // state and at every keyframe, exactly like the unsplit 4:3 body.
        if (_bossOuterArm is { } outerArm)
            outerArm.Position = Vector2.Zero;
        SyncBossGlow(body, boss);
        SyncBossDamageImages(body, boss);
        SyncBossDriver();
        SyncBossBall();
        return true;
    }
}
