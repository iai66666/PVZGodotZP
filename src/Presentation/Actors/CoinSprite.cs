using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r66 money-coin presentation. Parent _Draw paints what Coin::Draw paints directly:
///   * Diamond: IMAGE_AWARDPICKUPGLOW at mPos+(-56,-66), then the Diamond reanim (child player).
///   * Silver/Gold airborne or collected: COINGLOW at mPos+(-14,-12) and the static
///     coin_silver_dollar/coin_gold_dollar face at mPos+(8,10); r80: those two positions are
///     the original PvzpDrawImageCenterScaledF/CelCenterScaledF top-left corners (scale==1
///     draws at pos directly) and scaling is anchored at pos+size/2, both using mScale;
///     the reanim child is hidden exactly like Coin::Update's AttachmentOverrideColor(alpha 0).
///   * Silver/Gold grounded and not collected: only the spin reanim child (mPos+(9,9)).
/// The child ReanimPlayer is driven on real time and frozen with the Pausable EntityRoot.
/// </summary>
public partial class CoinSprite : Node2D
{
    private CoinToken _coin;
    private ReanimPlayer? _player;
    private Texture2D? _coinGlow;
    private Texture2D? _dollar;
    private Texture2D? _awardGlow;
    // R165 original ENDLESS award item art (Present.png / chocolate.png / moneybag_hi_res.png).
    private Texture2D? _awardPresent;
    private Texture2D? _awardChocolate;
    private Texture2D? _awardMoneyBag;
    // R167: original COIN_PRESENT_* (IsPresentWithAdvice): attached AwardPickupArrow particle
    // (AwardPickupGlow.png + DownArrow.png) while landed, PRESENTOPEN.png after Collect.
    private Texture2D? _awardPickupGlow;
    private Texture2D? _downArrow;
    private Texture2D? _presentOpen;
    private bool _configured;
    // v1.0.8 Coin::Draw 877-887: after collecting a present the coin shows ZenGarden::DrawPottedPlantIcon
    // at (mPosX+10, mPosY-20) scale 0.7 instead of Present.png. The shared scene helper
    // ZenPottedIconView (same Pot/ZenGarden_sprout/actor reanims + layout as ZenGardenScene) builds it.
    private Func<string, ReanimDefinition?>? _zenIconReanimLoader;
    private ZenPottedIconView? _pottedIcon;
    private bool _zenIconVisible;

    public int CoinId => _coin.Id;
    public CoinKind Kind => _coin.Kind;
    /// <summary>r72: shared creation/draw order with SunSprite used to sort the unified layer.</summary>
    public long DrawOrder => _coin.DrawOrder;
    public ReanimPlayer? Player => _player;
    public bool ReanimVisible => _player?.Visible ?? false;
    public bool UsesDollarFace { get; private set; }
    public float AppliedAlpha { get; private set; } = 1f;
    public float AppliedScale { get; private set; } = 1f;
    public bool IsFrozen => _player?.IsFrozen ?? false;

    public void Configure(in CoinToken coin, ReanimDefinition definition, Texture2D? coinGlow,
        Texture2D? dollar, Texture2D? awardGlow, Texture2D? awardPresent = null,
        Texture2D? awardChocolate = null, Texture2D? awardMoneyBag = null,
        Texture2D? awardPickupGlow = null, Texture2D? downArrow = null, Texture2D? presentOpen = null,
        Func<string, ReanimDefinition?>? zenIconReanimLoader = null)
    {
        if (_configured)
            return;
        _configured = true;
        _coin = coin;
        _coinGlow = coinGlow;
        _dollar = dollar;
        _awardGlow = awardGlow;
        _awardPresent = awardPresent;
        _awardChocolate = awardChocolate;
        _awardMoneyBag = awardMoneyBag;
        _awardPickupGlow = awardPickupGlow;
        _downArrow = downArrow;
        _presentOpen = presentOpen;
        _zenIconReanimLoader = zenIconReanimLoader;
        Position = Vector2.Zero;
        var fps = definition.Fps > 0f ? definition.Fps : 30f;
        // CoinInitialize mAnimRate is already in fps units (silver/gold base fps*0.6..1.0,
        // diamond 50..80). ReanimPlayer speed is a multiplier of definition.Fps.
        var speed = MathF.Max(0.01f, coin.AnimRateFps / fps);
        _player = new ReanimPlayer
        {
            Name = "CoinReanim",
            AutoAdvance = true,
            ZIndex = 0,
        };
        AddChild(_player);
        _player.Configure(definition, "anim_all", loop: true, speed: speed);
        // mAnimTime = RandRangeFloat(0,0.99) initial phase. ReanimPlayer.SeekFramePosition maps a
        // loop cursor over FrameCount-1 intervals, so phase * (timelineFrames-1) is the cursor.
        var span = Math.Max(0, definition.TimelineFrames - 1);
        _player.SeekFramePosition(coin.AnimPhase * span);
        Apply(coin, new Vector2(CoinRules.CoinBankTargetX, CoinRules.CoinBankTargetY));
    }

    public void Apply(in CoinToken coin, Vector2 collectTarget)
        => Apply(coin, collectTarget, new Vector2(coin.X, coin.Y));

    /// <summary>R78 REVIEW14-VIS-01: the coin is drawn at the actual displayed position
    /// (content token + wide presentation offset). R79 REVIEW15-MECH-01: COLLECTED scale/alpha
    /// distance is the source mCollectionDistance saved on the token = PRE-move aDelta distance
    /// for this tick (Coin.cpp 670-689), not the post-move geometric distance. Parent Position
    /// still carries only the presentation offset and _Draw keeps local-space coin.X/Y math.</summary>
    public void Apply(in CoinToken coin, Vector2 collectTarget, Vector2 visualPosition)
    {
        _coin = coin;
        if (_player is null)
            return;
        Position = visualPosition - new Vector2(coin.X, coin.Y);
        if (CoinRules.IsModeUnlockPresent(coin.Kind))
        {
            // R167 IsPresentWithAdvice: Coin::GetColor keeps alpha 1 (not money/sun, never fades),
            // mScale stays 1 through Collect/UpdateCollected. Do not borrow the money fade/scale.
            AppliedAlpha = coin.FadeTicks > 0 ? Mathf.Clamp(coin.FadeTicks / (float)CoinRules.FadeTicks, 0f, 1f) : 1f;
            AppliedScale = MathF.Max(0.01f, coin.Scale);
            _player.Visible = false;
            UsesDollarFace = false;
            QueueRedraw();
            return;
        }
        if (CoinRules.IsZenGiftCoin(coin.Kind))
        {
            // v1.0.8 Zen present/chocolate (normal + award): flat textures with no coin reanim.
            // GetColor only fades on mFadeCount; the collected hold is not a money bank flight,
            // so never apply the money collection-distance alpha/scale.
            AppliedAlpha = coin.FadeTicks > 0 ? Mathf.Clamp(coin.FadeTicks / (float)CoinRules.FadeTicks, 0f, 1f) : 1f;
            AppliedScale = MathF.Max(0.01f, coin.Scale);
            _player.Visible = false;
            UsesDollarFace = false;
            UpdateZenPottedIcon(coin);
            QueueRedraw();
            return;
        }
        // R81 REVIEW16: Collected with HasCollectionDistance=false is the source gap frame
        // before the first UpdateCollected. Keep old mScale (coin.Scale); alpha uses cd=0 → .35.
        var hasDistance = coin.Collected && coin.HasCollectionDistance;
        var distance = coin.Collected ? (hasDistance ? coin.CollectionDistance : 0f) : 0f;
        var alpha = coin.Collected
            ? Mathf.Clamp(distance * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f)
            : coin.FadeTicks > 0 ? Mathf.Clamp(coin.FadeTicks / (float)CoinRules.FadeTicks, 0f, 1f) : 1f;
        var scale = hasDistance
            ? Mathf.Clamp(distance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f)
            : MathF.Max(0.01f, coin.Scale);
        AppliedAlpha = alpha;
        AppliedScale = scale;
        if (CoinRules.IsAwardItem(coin.Kind))
        {
            // R165 award items are flat textures (no attached reanim): CoinSprite._Draw paints them.
            _player.Visible = false;
            UsesDollarFace = false;
            QueueRedraw();
            return;
        }

        // Coin::Update attachment position: silver/gold mPos+(9,9); diamond
        // mPos+(15-18*scale, 17-13*scale) (the +(-3,4) initial attach offset plus the
        // per-update (18-18*scale,13-13*scale) move).
        var reanimPosition = coin.Kind == CoinKind.Diamond
            ? new Vector2(coin.X + 15f - 18f * scale, coin.Y + 17f - 13f * scale)
            : new Vector2(coin.X + 9f, coin.Y + 9f);
        var reanimVisible = coin.Kind == CoinKind.Diamond || (coin.HitGround && !coin.Collected);
        UsesDollarFace = coin.Kind != CoinKind.Diamond && !reanimVisible;
        _player.Visible = reanimVisible;
        _player.Position = reanimPosition;
        _player.Scale = new Vector2(scale, scale);
        _player.Opacity = alpha;
        // r74: never promote the reanim child while collected. Coin::Collect /
        // UpdateCollected leave mRenderOrder untouched; Silver/Gold dollar faces are drawn by
        // this parent and Diamond's visible reanim must stay in the same shared-DrawOrder slot.
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_configured)
            return;
        var coin = _coin;
        var alpha = AppliedAlpha;
        var scale = AppliedScale;
        if (CoinRules.IsZenGift(coin.Kind))
        {
            // Coin::Draw 799-816 / 877-916 for COIN_PRESENT_PLANT / COIN_CHOCOLATE:
            //   glow: present at (mPosX-50, mPosY-64), chocolate at (mPosX-56, mPosY-50)
            //   image: Present.png at (mPosX, mPosY-20), chocolate.png at (mPosX, mPosY)
            // (the post-Collect DrawPottedPlantIcon is a still-open presentation gap, see
            // docs/evidence/v1.0.8/gifts/README.md; the glow + present remain visible until fade).
            var giftTint = new Color(1f, 1f, 1f, alpha);
            if (coin.Kind == CoinKind.PresentPlant)
            {
                // Coin::Draw 799-804: PRESENT_PLANT always draws the pickup glow; after Collect
                // 877-883 it returns the potted-plant icon (child reanims) instead of Present.png.
                if (_awardGlow != null)
                    DrawTexture(_awardGlow, new Vector2(coin.X - 50f, coin.Y - 64f), giftTint);
                if (coin.Collected && _zenIconVisible) return;
                if (_awardPresent != null)
                    DrawPvzpCenterScaled(_awardPresent, new Vector2(coin.X, coin.Y - 20f), scale, giftTint);
            }
            else
            {
                if (_awardGlow != null)
                    DrawTexture(_awardGlow, new Vector2(coin.X - 56f, coin.Y - 50f), giftTint);
                if (_awardChocolate != null)
                    DrawPvzpCenterScaled(_awardChocolate, new Vector2(coin.X, coin.Y), scale, giftTint);
            }
            return;
        }
        if (CoinRules.IsAwardItem(coin.Kind))
        {
            // R165 Coin.cpp 889-925: AWARD_PRESENT draws Present at (mPosX, mPosY-20);
            // AWARD_CHOCOLATE draws glow at (-56,-50) + chocolate.png at mPos; MONEY_BAG and
            // BAG_DIAMOND draw moneybag_hi_res.png centred at half scale (mPos + (-mWidth/2,-mHeight/2)).
            var awardTint = new Color(1f, 1f, 1f, alpha);
            if (CoinRules.IsModeUnlockPresent(coin.Kind))
            {
                // R167 Coin.cpp 802-828 / 900-914 / 691-713 for IsPresentWithAdvice only.
                // While landed & uncollected: attached PARTICLE_AWARD_PICKUP_ARROW is drawn
                // BEFORE the present (behind it): AwardPickupGlow.png at system origin+(0,62)
                // then bobbing DownArrow.png at the origin. On Collect the attachment detaches
                // and the present shows PRESENTOPEN.png at (mPosX-10, mPosY-10) while it flies.
                if (coin.Collected)
                {
                    if (_presentOpen != null)
                        DrawPvzpCenterScaled(_presentOpen, new Vector2(coin.X - 10f, coin.Y - 10f), scale, awardTint);
                }
                else
                {
                    if (coin.HitGround) DrawUnlockPresentPickupArrow(coin);
                    if (_awardPresent != null)
                        DrawPvzpCenterScaled(_awardPresent, new Vector2(coin.X, coin.Y - 20f), scale, awardTint);
                }
            }
            else if (coin.Kind == CoinKind.AwardPresent)
            {
                // R165 COIN_AWARD_PRESENT: glow only while mIsBeingCollected (Coin.cpp 805-810).
                if (coin.Collected && _awardGlow != null)
                    DrawTexture(_awardGlow, new Vector2(coin.X - 50f, coin.Y - 64f), awardTint);
                if (coin.Collected && _zenIconVisible) return;
                if (_awardPresent != null) DrawPvzpCenterScaled(_awardPresent, new Vector2(coin.X, coin.Y - 20f), scale, awardTint);
            }
            else if (coin.Kind == CoinKind.AwardChocolate)
            {
                if (_awardGlow != null) DrawTexture(_awardGlow, new Vector2(coin.X - 56f, coin.Y - 50f), awardTint);
                if (_awardChocolate != null) DrawPvzpCenterScaled(_awardChocolate, new Vector2(coin.X, coin.Y), scale, awardTint);
            }
            else if (_awardMoneyBag != null)
            {
                DrawPvzpCenterScaled(_awardMoneyBag, new Vector2(coin.X - 45.5f, coin.Y - 39f), scale * 0.5f, awardTint);
            }
            return;
        }
        if (coin.Kind == CoinKind.Diamond)
        {
            // Coin::Draw: colorized IMAGE_AWARDPICKUPGLOW at mPos+(-56,-66) under the reanim.
            if (_awardGlow != null)
                DrawTexture(_awardGlow, new Vector2(coin.X - 56f, coin.Y - 66f),
                    new Color(1f, 1f, 1f, alpha));
            return;
        }
        if (!UsesDollarFace)
            return;
        // Coin::Draw silver/gold moving or collected: dollar face + COINGLOW behind it.
        // PvzpDrawImageCenterScaledF(pos) uses pos as the unscaled top-left corner and scales
        // around pos+size/2 (scale==1 is a direct DrawImageF at pos).
        var tint = new Color(1f, 1f, 1f, alpha);
        if (_coinGlow != null)
            DrawPvzpCenterScaled(_coinGlow, new Vector2(coin.X - 14f, coin.Y - 12f), scale, tint);
        if (_dollar != null)
            DrawPvzpCenterScaled(_dollar, new Vector2(coin.X + 8f, coin.Y + 10f), scale, tint);
    }

    /// <summary>
    /// ZenGarden::DrawPottedPlantIcon (Z:88-91 -> DrawPottedPlant 94-163): a gift present's
    /// collected state draws the shared ZenPottedIconView at (mPosX+10, mPosY-20) with scale 0.7
    /// (same Pot / sprout / actor reanims and layout as ZenGardenScene, via ZenPottedIconRules).
    /// The view is created lazily on the first collected Apply; the parent CoinSprite anchor keeps
    /// the coin window's local coordinates (coin.X/Y). Modulate carries the 15-tick fade alpha.
    /// </summary>
    private void UpdateZenPottedIcon(in CoinToken coin)
    {
        var wantIcon = coin.Collected && coin.PottedPlantSpec is not null && CoinRules.IsZenPresent(coin.Kind);
        if (!wantIcon)
        {
            _zenIconVisible = false;
            if (_pottedIcon != null) _pottedIcon.Visible = false;
            return;
        }
        if (_pottedIcon == null && _zenIconReanimLoader != null)
        {
            var icon = ZenPottedIconView.Create(coin.PottedPlantSpec!, _zenIconReanimLoader, 0.7f, true);
            if (icon.IsConfigured)
            {
                icon.Name = "ZenPottedIcon";
                icon.Position = new Vector2(coin.X + 10f, coin.Y - 20f);
                AddChild(icon);
                _pottedIcon = icon;
            }
            else
            {
                icon.QueueFree();
                _zenIconReanimLoader = null; // assets missing: fall back to drawing Present.png
            }
        }
        if (_pottedIcon != null)
        {
            _pottedIcon.Visible = true;
            _pottedIcon.Position = new Vector2(coin.X + 10f, coin.Y - 20f);
            _pottedIcon.Modulate = new Color(1f, 1f, 1f, AppliedAlpha);
        }
        _zenIconVisible = _pottedIcon != null && _pottedIcon.IsConfigured;
    }

    /// <summary>R167 PARTICLE_AWARD_PICKUP_ARROW for an unlock present (IsPresentWithAdvice). Same
    /// emitters as the level-award pickup arrow: Coin::UpdateFall adds it on landing at
    /// mPos + (mWidth/2, mHeight/2 - 60 - 20) = coin + (40,-40) (Coin.cpp 536-539 -> 562).
    /// AwardPickupGlow.png is 176x176 centred at origin+(0,62); DownArrow.png 32x26 centred at
    /// origin with the 40-tick POSITION bob (0→10→0) and tint (1,0.9,0.4). Normal blend.
    /// Drawn before the Present art, so the glow sits behind the box as in Coin::Draw's attachment.</summary>
    private void DrawUnlockPresentPickupArrow(in CoinToken coin)
    {
        var origin = new Vector2(coin.X + 40f, coin.Y - 40f);
        if (_awardPickupGlow != null)
        {
            var gs = _awardPickupGlow.GetSize();
            var gc = origin + new Vector2(0f, LevelScene.AwardPickupGlowOffsetY);
            DrawTextureRect(_awardPickupGlow, new Rect2(gc - gs * 0.5f, gs), false, Colors.White);
        }
        if (_downArrow != null)
        {
            var ds = _downArrow.GetSize();
            var ac = origin + new Vector2(0f, LevelScene.SeedPacketArrowBobOffset(coin.DisappearCounter));
            DrawTextureRect(_downArrow, new Rect2(ac - ds * 0.5f, ds), false, new Color(1f, 0.9f, 0.4f, 1f));
        }
    }

    /// <summary>
    /// Original PvzpDrawImageCenterScaledF / PvzpDrawImageCelCenterScaledF geometry: the
    /// position is the top-left corner of the unscaled image, and scaling is anchored at
    /// pos + size/2, so the destination rect is pos + size*(1-scale)/2 with size*scale.
    /// </summary>
    private void DrawPvzpCenterScaled(Texture2D texture, Vector2 pos, float scale, Color tint)
    {
        var unscaled = texture.GetSize();
        var dest = new Rect2(pos + unscaled * (1f - scale) * 0.5f, unscaled * scale);
        DrawTextureRect(texture, dest, false, tint);
    }
}