using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r141: 4-4 magic taco redemption inside StoreScreen (PvZ-Portable StoreScreen.cpp:1110-1118).
/// When CRAZY_DAVE_603 is shown, the original clears mNeedsMagicTacoReward, writes the user
/// config, plays SOUND_DIAMOND and allocates one COIN_DIAMOND with COIN_MOTION_FROM_PRESENT at
/// (80,520), then overrides velX=0 / velY=-5. The coin is updated by StoreScreen::Update's own
/// mCoins loop; it bobbles up with 0.95 friction, auto-Collects at age 80, flies toward the store
/// coin bank destination (662,546) by 1/21 of each axis distance per tick, and ScoreCoin adds
/// GetCoinValue(COIN_DIAMOND)=100 internal coins when the pre-move distance drops below 12.
/// The payout is gated on the persisted flag so a replayed dialogue can never pay twice.
/// </summary>
public partial class StoreScreenOverlay
{
    /// <summary>Original Coin::CoinInitialize diamond branch (reference 115-128): mPosX/Y -= 15
    /// before the attached REANIM_DIAMOND at (-3,+4); the coin draw position is the adjusted one.</summary>
    private const float TacoDiamondInitOffset = -15f;
    /// <summary>Original Coin::CoinInitialize COIN_DIAMOND AnimRate = RandRangeFloat(50,80), reanim fps 30.
    /// No shared menu RNG exists in the port; a fixed in-range rate is used for presentation only.</summary>
    private const float TacoDiamondRateFps = 65f;

    private bool _tacoDiamondActive;
    private bool _tacoDiamondCollected;
    private int _tacoDiamondAge = -1;
    private float _tacoDiamondX;
    private float _tacoDiamondY;
    private float _tacoDiamondVelX;
    private float _tacoDiamondVelY;
    private float _tacoDiamondScale = 1f;
    private float _tacoDiamondAlpha = 1f;
    private float _tacoDiamondDistance;
    private int _tacoDiamondPaidCount;
    private Texture2D? _texTacoAwardGlow;
    private AudioStream? _sndTacoDiamond;
    private ReanimPlayer? _tacoDiamondPlayer;

    /// <summary>Probe hooks: current store-side taco diamond coin state (never game logic).</summary>
    public bool TacoDiamondActive => _tacoDiamondActive;
    public bool TacoDiamondCollected => _tacoDiamondCollected;
    public int TacoDiamondAge => _tacoDiamondAge;
    public Vector2 TacoDiamondPosition => new(_tacoDiamondX, _tacoDiamondY);
    public float TacoDiamondScale => _tacoDiamondScale;
    public float TacoDiamondAlpha => _tacoDiamondAlpha;
    public int TacoDiamondPaidCount => _tacoDiamondPaidCount;
    public bool TacoDiamondReanimReady => _tacoDiamondPlayer != null && GodotObject.IsInstanceValid(_tacoDiamondPlayer);

    /// <summary>StoreScreen::AdvanceCrazyDaveDialog aMessage==603 (reference 1110-1118).</summary>
    private void RedeemMagicTacoReward()
    {
        if (_profile == null)
            return;
        if (!_profile.NeedsMagicTacoReward)
        {
            // The original branch has no flag check, but only a first-time Adventure reaches the
            // aLevel-35 AwardScreen/store 601. Our port can re-open a store dialog from debug or a
            // replayed taco reward after the adventure is finished: never pay a second diamond.
            GD.Print($"SHOP taco dialog=603 ignored: NeedsMagicTacoReward=false coins={_profile.Coins}");
            return;
        }
        _profile.NeedsMagicTacoReward = false;
        _profile.MagicTacoRewardLevel = 0;
        UserProfileStore.Save(_profile);
        _state.Coins = _profile.Coins;
        _sndTacoDiamond ??= LoadOgg("chime.ogg"); // project SOUND_DIAMOND stand-in (see coins report)
        PlaySfx(_sndTacoDiamond);
        SpawnTacoDiamondCoin();
        GD.Print($"SHOP taco redeem dialog=603 flag=false saved=true sfx=chime.ogg " +
                 $"coin=COIN_DIAMOND init=({TacoRewardRules.CoinStartX},{TacoRewardRules.CoinStartY}) " +
                 $"vel=({_tacoDiamondVelX},{_tacoDiamondVelY}) bank=({TacoRewardRules.CoinBankX},{TacoRewardRules.CoinBankY}) " +
                 $"coins={_profile.Coins} target=0");
    }

    private void SpawnTacoDiamondCoin()
    {
        _tacoDiamondActive = true;
        _tacoDiamondCollected = false;
        _tacoDiamondAge = 0;
        // CoinInitialize diamond: mPosX/Y -= 15 before the attached reanim.
        _tacoDiamondX = TacoRewardRules.CoinStartX + TacoDiamondInitOffset;
        _tacoDiamondY = TacoRewardRules.CoinStartY + TacoDiamondInitOffset;
        _tacoDiamondVelX = TacoRewardRules.CoinVelocityX;
        _tacoDiamondVelY = TacoRewardRules.CoinVelocityY;
        _tacoDiamondScale = 1f;
        _tacoDiamondAlpha = 1f;
        _tacoDiamondDistance = 0f;
        _texTacoAwardGlow ??= BaseTexture("images/AwardPickupGlow.png");
        try
        {
            var definition = Assets.ReanimLibrary?.LoadDefinition("Diamond");
            if (definition != null)
            {
                if (_tacoDiamondPlayer == null || !GodotObject.IsInstanceValid(_tacoDiamondPlayer))
                {
                    _tacoDiamondPlayer = new ReanimPlayer
                    {
                        Name = "StoreTacoDiamond", AutoAdvance = false, ZIndex = 3, Visible = false,
                    };
                    AddChild(_tacoDiamondPlayer);
                    var fps = definition.Fps > 0f ? definition.Fps : 30f;
                    _tacoDiamondPlayer.Configure(definition, "anim_all", loop: true, speed: TacoDiamondRateFps / fps);
                }
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP taco diamond reanim unavailable: " + exception.Message);
            _tacoDiamondPlayer = null;
        }
        ApplyTacoDiamondVisual();
    }

    /// <summary>One 100 Hz Coin::Update tick for the store-owned taco diamond.</summary>
    private void AdvanceTacoDiamond()
    {
        if (!_tacoDiamondActive)
            return;
        _tacoDiamondAge++;
        if (!_tacoDiamondCollected)
        {
            // Coin::Update mCoinAge++ then UpdateFall FROM_PRESENT: pos += vel; vel *= 0.95;
            // at mCoinAge>=80 Collect() (mCollectX/Y = current pos).
            var collects = TacoRewardRules.AdvancePresentCoin(ref _tacoDiamondX, ref _tacoDiamondY,
                ref _tacoDiamondVelX, ref _tacoDiamondVelY, _tacoDiamondAge);
            if (collects)
            {
                _tacoDiamondCollected = true;
                // Coin::Collect does not set mCollectionDistance; it is still 0 on this tick,
                // so GetColor() gives the original 0.35 floor for exactly one collected tick.
                _tacoDiamondDistance = 0f;
                _tacoDiamondAlpha = TacoRewardRules.CollectedAlpha(_tacoDiamondDistance);
                GD.Print($"SHOP taco diamond auto-collect age={_tacoDiamondAge} pos=({_tacoDiamondX:F2},{_tacoDiamondY:F2})");
            }
        }
        else
        {
            var distance = TacoRewardRules.AdvanceCollectedCoin(ref _tacoDiamondX, ref _tacoDiamondY);
            _tacoDiamondDistance = distance;
            _tacoDiamondAlpha = TacoRewardRules.CollectedAlpha(distance);
            _tacoDiamondScale = TacoRewardRules.CollectedScale(distance);
            if (distance < TacoRewardRules.CoinScoreDistance)
                ScoreTacoDiamondCoin();
        }
        ApplyTacoDiamondVisual();
    }

    /// <summary>Coin::ScoreCoin: AddCoins(GetCoinValue(COIN_DIAMOND)=100); Die(); wallet persisted.</summary>
    private void ScoreTacoDiamondCoin()
    {
        _tacoDiamondActive = false;
        _tacoDiamondCollected = false;
        _tacoDiamondAge = -1;
        if (_tacoDiamondPlayer != null && GodotObject.IsInstanceValid(_tacoDiamondPlayer))
            _tacoDiamondPlayer.Visible = false;
        if (_profile == null)
            return;
        var before = _profile.Coins;
        UserProfileStore.AddCoins(_profile, TacoRewardRules.DiamondCoinValue);
        UserProfileStore.Save(_profile);
        _state.Coins = _profile.Coins;
        _tacoDiamondPaidCount++;
        GD.Print($"SHOP taco diamond SCORED +{TacoRewardRules.DiamondCoinValue} coins {before}->{_profile.Coins} " +
                 $"earnedTotal={_profile.CoinsEarnedTotal} paidCount={_tacoDiamondPaidCount}");
        QueueRedraw();
    }

    private void ApplyTacoDiamondVisual()
    {
        if (_tacoDiamondPlayer != null && GodotObject.IsInstanceValid(_tacoDiamondPlayer))
        {
            _tacoDiamondPlayer.Visible = _tacoDiamondActive;
            var scale = _tacoDiamondScale;
            // Coin::Update attachment: diamond reanim at mPos + (15 - 18*scale, 17 - 13*scale).
            _tacoDiamondPlayer.Position = new Vector2(_tacoDiamondX + 15f - 18f * scale, _tacoDiamondY + 17f - 13f * scale);
            _tacoDiamondPlayer.Scale = new Vector2(scale, scale);
            _tacoDiamondPlayer.Opacity = _tacoDiamondAlpha;
            _tacoDiamondPlayer.QueueRedraw();
        }
        QueueRedraw();
    }

    /// <summary>Coin::Draw diamond glow: IMAGE_AWARDPICKUPGLOW colorized at mPos+(-56,-66) (reference 842-845,805-810).</summary>
    private void DrawTacoDiamondCoinOverlay(CanvasItem canvas)
    {
        if (!_tacoDiamondActive || _texTacoAwardGlow == null)
            return;
        canvas.DrawTexture(_texTacoAwardGlow, new Vector2(_tacoDiamondX - 56f, _tacoDiamondY - 66f),
            new Color(1f, 1f, 1f, _tacoDiamondAlpha));
    }
}
