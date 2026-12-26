using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>R163 Zomboss presentation: full robot body animation, attached driver and the
/// original fire/ice ball reanimation. All clocks/pieces are driven from BossComponent state.
/// No simulation or RNG state is read/written here except the existing ActorInstance fields.</summary>
public sealed partial class ZombieActor
{
    private ReanimPlayer? _bossDriver;
    private ReanimPlayer? _bossBallPlayer;
    private string _bossBodyClip = string.Empty;
    private string _bossDriverClip = string.Empty;
    private bool _bossBallIsFire;
    private bool _bossBallWasActive;
    private bool _bossBallRole;
    private bool _bossBallAssetMissing;

    /// <summary>Probe/diagnostic access: the inline Boss_driver player and active spit ball.</summary>
    public ReanimPlayer? BossDriver => _bossDriver;
    public ReanimPlayer? BossBallPlayer => _bossBallPlayer;
    public string BossBodyClip => _bossBodyClip;

    private void ResetBossPresentation()
    {
        if (_bossBallPlayer is not null && GodotObject.IsInstanceValid(_bossBallPlayer))
            _bossBallPlayer.QueueFree();
        if (_bossDriver is not null && GodotObject.IsInstanceValid(_bossDriver))
        {
            Sprite?.Body?.DetachInline(_bossDriver);
            _bossDriver.QueueFree();
        }
        _bossDriver = null;
        _bossBallPlayer = null;
        _bossBodyClip = string.Empty;
        _bossDriverClip = string.Empty;
        _bossBallIsFire = false;
        _bossBallWasActive = false;
        _bossBallRole = false;
        _bossBallAssetMissing = false;
    }

    private void SetupBossPresentation()
    {
        ResetBossPresentation();
        if (!State.IsBossZombie || Sprite?.Body is not { } body) return;
        if (!body.HasTrack("Boss_head2")) return;
        try
        {
            var def = Assets.LoadDefinition("Zombie_Boss_driver");
            var fps = MathF.Max(0.001f, def.Fps);
            var driver = new ReanimPlayer { Name = "BossDriver", AutoAdvance = true, ZIndex = 0, Visible = false };
            driver.Configure(def, "anim_idle", loop: true, speed: 18f / fps);
            if (body.AttachInline(driver, "Boss_head2"))
            {
                Sprite.AddChild(driver);
                _bossDriver = driver;
                _bossDriverClip = "anim_idle";
            }
            else driver.QueueFree();
        }
        catch (Exception ex)
        {
            GD.PushWarning($"BOSS driver reanimation unavailable: {ex.Message}");
        }
    }

    /// <summary>Zombie::BossSetupReanim: driver attached to Boss_head2 at offset (28,-84) x1.2;
    /// its own clips are idle / drive / laugh / death. mDontDrawIfParentHidden=true means the
    /// driver is hidden whenever Boss_head2 has no authored cel. Chilled runs head at 6fps
    /// (laugh/drive 18/36 -> half), IceTrap freezes its anim rate at zero.</summary>
    private void SyncBossDriver(bool frozen = false)
    {
        if (_bossDriver is null || Sprite?.Body is not { } body || body.Definition is null) return;
        var visible = Sprite.Visible && !State.AshDeathStarted && !State.ImmediateBodyRemoval &&
                      body.IsTrackVisibleNow("Boss_head2");
        _bossDriver.Visible = visible;
        if (!visible)
        {
            _bossDriver.Speed = 0f;
            return;
        }
        var clip = "anim_idle";
        var loop = true;
        var rate = 18f;
        if (State.State == BossComponent.Defeated)
        {
            clip = "anim_death"; loop = false; rate = 18f;
        }
        else if (State.State == BossComponent.HeadSpit)
        {
            var boss = State.GetComponent<BossComponent>();
            if (boss is not null && boss.PhaseTicks >= 142)
            {
                clip = "anim_laugh"; rate = 18f;
            }
            else
            {
                clip = "anim_drive"; rate = 36f;
            }
        }
        var fps = MathF.Max(0.001f, _bossDriver.Definition?.Fps ?? 17f);
        if (!string.Equals(_bossDriverClip, clip, StringComparison.Ordinal))
        {
            if (_bossDriver.Definition?.FindAnimation(clip) is null) clip = "anim_idle";
            _bossDriver.Play(clip, loop, rate / fps);
            _bossDriverClip = clip;
        }
        var chill = !frozen && State.ChilledTicks > 0 ? 0.5f : 1f;
        _bossDriver.Speed = frozen ? 0f : rate / fps * chill;
        _bossDriver.Tint = body.Tint;
        _bossDriver.SetExtraAdditiveColor(body.ExtraAdditiveColor);
        // Original mFrameBasePose=0 attachment: current Boss_head2 matrix * offset(28,-84) * 1.2.
        var head = body.GetTrackTransform("Boss_head2");
        var local = new Transform2D(0f, new Vector2(1.2f, 1.2f), 0f, new Vector2(28f, -84f));
        _bossDriver.OverlayTransform = head * local;
    }

    /// <summary>R163 Zombie::BossHeadSpitContact/BossDestroy*: draw the original boss ball
    /// reanimation at z=mRenderOrder+1. anim_form PLAY_ONCE @16fps, then anim_role LOOP @2fps.
    /// The same node is hidden the instant BossComponent clears the ball (left edge, Jalapeno,
    /// Ice-shroom or boss death), so a destroyed ball cannot remain visible.</summary>
    private void SyncBossBall()
    {
        var boss = State.GetComponent<BossComponent>();
        if (boss is null) return;
        if (!boss.FireballActive || _bossBallAssetMissing)
        {
            if (_bossBallPlayer is not null && GodotObject.IsInstanceValid(_bossBallPlayer))
                _bossBallPlayer.Visible = false;
            _bossBallWasActive = false;
            return;
        }
        if (_bossBallPlayer is null || !GodotObject.IsInstanceValid(_bossBallPlayer) || _bossBallIsFire != boss.IsFireBall)
        {
            if (_bossBallPlayer is not null && GodotObject.IsInstanceValid(_bossBallPlayer)) _bossBallPlayer.QueueFree();
            try
            {
                var assetName = boss.IsFireBall ? "Zombie_boss_fireball" : "Zombie_boss_iceball";
                var def = Assets.LoadDefinition(assetName);
                var fps = MathF.Max(0.001f, def.Fps);
                var ball = new ReanimPlayer { Name = "BossBall", AutoAdvance = true, ZIndex = 0, Visible = false };
                ball.Configure(def, "anim_form", loop: false, speed: 16f / fps);
                AddChild(ball);
                _bossBallPlayer = ball;
                _bossBallIsFire = boss.IsFireBall;
                _bossBallWasActive = false;
                _bossBallRole = false;
            }
            catch (Exception ex)
            {
                _bossBallAssetMissing = true;
                GD.PushWarning($"BOSS ball reanimation unavailable: {ex.Message}");
                return;
            }
        }
        var player = _bossBallPlayer!;
        var ballFps = MathF.Max(0.001f, player.Definition?.Fps ?? 12f);
        if (!_bossBallWasActive)
        {
            player.Play("anim_form", false, 16f / ballFps);
            _bossBallRole = false;
            _bossBallWasActive = true;
        }
        else if (!_bossBallRole && player.IsFinished)
        {
            player.Play("anim_role", true, 2f / ballFps);
            _bossBallRole = true;
        }
        var world = new Vector2(boss.FireballX, Host.GetBoardPosYBasedOnRow(boss.FireballX + 75f, boss.FireRow) - 90f);
        player.Position = world - Position;
        player.Visible = true;
        player.Tint = Sprite?.Body?.Tint ?? Colors.White;
    }

    /// <summary>R163 boss clip selection from Zombie.cpp 9712-10464. The body player uses the
    /// original clip mappings and rates (Enter 12, Idle 6, Spawn/Stomp 12, BungeeEnter 12,
    /// BungeeLeave 18, RV 16, HeadEnter 12, head idle/spit 12, head leave 12 or 24 dying,
    /// death 18). Head-down clips stay raw; upright clips get full robot layers from the
    /// BossReanimRepair definition. Returns true for a live/preview boss so the generic walk
    /// path never overwrites the chosen clip.</summary>
    private bool ApplyBossVisual()
    {
        if (!State.IsBossZombie || Sprite?.Body is not { } body || body.Definition is null) return false;
        var clip = "anim_idle";
        var loop = true;
        var rate = 6f;
        var boss = State.GetComponent<BossComponent>();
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
        if (!string.Equals(_bossBodyClip, clip, StringComparison.Ordinal) ||
            !string.Equals(body.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase))
        {
            if (!Sprite.PlayBody(clip, loop, rate * chill / fps, force: true))
                Sprite.PlayBody("anim_idle", true, rate * chill / fps, force: true);
            _bossBodyClip = clip;
        }
        else
        {
            body.AutoAdvance = true;
            body.Speed = rate * chill / fps;
        }
        SyncBossDriver();
        SyncBossBall();
        return true;
    }
}