using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Coin/Sun presentation (Sprite layer). Owns the original Sun reanim (anim_all, REANIM_LOOP,
/// 6 fps = CoinInitialize's mAnimRate) and maps the pure SunToken state to placement,
/// mScale and GetColor alpha. Flight/pop motion lives in LevelRuntime (Actor state layer).
/// </summary>
public partial class SunSprite : Node2D
{
    private ReanimPlayer? _player;

    public ReanimPlayer? Player => _player;
    public bool IsFrozen => _player?.IsFrozen ?? false;

    public void Configure(ReanimDefinition definition)
    {
        if (_player is not null)
            return;
        var fps = definition.Fps > 0f ? definition.Fps : 12f;
        _player = new ReanimPlayer
        {
            Name = "SunReanim",
            AutoAdvance = true,
            ZIndex = 0,
        };
        AddChild(_player);
        _player.Configure(definition, "anim_all", loop: true, speed: SunCoinRules.SunReanimFps / fps);
        // CoinInitialize leaves mAnimTime at zero for suns (no random phase).
        _player.SeekFramePosition(0f);
    }

    /// <summary>
    /// Coin::Update + Coin::GetColor: normal sun uses mScale directly; collected sun uses
    /// clamp(collectionDistance*0.05,0.5,1)*GetSunScale (1) and alpha clamp(dist*0.035,0.35,1).
    /// FadeTicks uses the final 15-tick linear alpha fade (mFadeCount 15..0).
    /// </summary>
    public void Apply(in SunToken sun, Vector2 collectTarget)
    {
        if (_player is null)
            return;
        Position = new Vector2(sun.X, sun.Y);
        var distance = Position.DistanceTo(collectTarget);
        var scale = sun.Collected
            ? Mathf.Clamp(distance * SunCoinRules.CollectScaleFactor, SunCoinRules.CollectScaleMin, 1f)
            : Mathf.Max(0.01f, sun.Scale);
        var alpha = sun.Collected
            ? Mathf.Clamp(distance * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f)
            : sun.FadeTicks > 0 ? Mathf.Clamp(sun.FadeTicks / (float)SunCoinRules.SunFadeTicks, 0f, 1f) : 1f;
        _player.Scale = new Vector2(scale, scale);
        _player.Opacity = alpha;
        _player.ZIndex = sun.Collected ? 1 : 0;
    }

    public void SetFrozen(bool frozen) => _player?.SetFrozen(frozen);
}
