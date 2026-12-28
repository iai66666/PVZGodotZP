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
    private long _drawOrder;

    public ReanimPlayer? Player => _player;
    public bool IsFrozen => _player?.IsFrozen ?? false;
    /// <summary>r72: shared creation/draw order with CoinSprite used to sort the unified layer.</summary>
    public long DrawOrder => _drawOrder;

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
    /// Coin::Update + Coin::GetColor: a standing sun uses mScale directly (SunToken.Scale already
    /// carries its value curve: produced coins grow .4*S(value) → S(value), sky/static suns hold
    /// S(value)); a collected sun uses clamp(collectionDistance*0.05,0.5,1)*GetSunScale, where
    /// GetSunScale is now SunCoinRules.SunScaleForValue(sun.Value) (15→.5, 25→1, 50→1.5; v1.0.12 caps >=50 at 1.5).
    /// Alpha is clamp(dist*0.035,0.35,1); FadeTicks uses the final 15-tick linear alpha fade.
    /// </summary>
    public void Apply(in SunToken sun, Vector2 collectTarget)
        => Apply(sun, collectTarget, new Vector2(sun.X, sun.Y));

    /// <summary>R78 REVIEW14-VIS-01: the sun is drawn at the actual displayed position passed by
    /// LevelScene (runtime token + wide presentation offset). R79 REVIEW15-MECH-01: collected
    /// scale/alpha distance is the source mCollectionDistance saved on the token = PRE-move
    /// aDelta distance for this tick, not post-move geometry. collectTarget remains in the
    /// signature for the 4:3/non-collected contract and same-space layout documentation.</summary>
    public void Apply(in SunToken sun, Vector2 collectTarget, Vector2 visualPosition)
    {
        _drawOrder = sun.DrawOrder;
        if (_player is null)
            return;
        Position = visualPosition;
        // R81 REVIEW16: 0 is a real pre-move distance only after HasCollectionDistance=true.
        // Collected-but-not-yet-updated frames (zero-tick draw / auto-collect spawn frame) keep
        // the source pre-collect mScale (sun.Scale); alpha below uses cd=0 → source .35.
        var hasDistance = sun.Collected && sun.HasCollectionDistance;
        var distance = sun.Collected ? (hasDistance ? sun.CollectionDistance : 0f) : visualPosition.DistanceTo(collectTarget);
        var scale = hasDistance
            ? SunCoinRules.CollectedScaleForValue(sun.Value, distance)
            : Mathf.Max(0.01f, sun.Scale);
        var alpha = sun.Collected
            ? Mathf.Clamp(distance * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f)
            : sun.FadeTicks > 0 ? Mathf.Clamp(sun.FadeTicks / (float)SunCoinRules.SunFadeTicks, 0f, 1f) : 1f;
        _player.Scale = new Vector2(scale, scale);
        _player.Opacity = alpha;
        // r74: never promote the reanim child while collected. The original Coin::Collect and
        // Coin::UpdateCollected leave mRenderOrder untouched, so flight stays at the shared
        // PunctuationLayer's DrawOrder (earlier sun below every later-created standing item).
    }

    public void SetFrozen(bool frozen) => _player?.SetFrozen(frozen);
}
