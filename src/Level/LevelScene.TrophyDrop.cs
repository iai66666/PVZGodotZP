using System;
using Godot;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// 1051 trophy drop presentation shared by COIN_TROPHY / COIN_AWARD_SILVER_SUNFLOWER /
/// COIN_AWARD_GOLD_SUNFLOWER. Source: Coin.cpp Draw 790-995 and Update/AddPickupParticle 480-552.
/// AwardScreen itself has no separate trophy-art glow layer; the halo is the landed coin's
/// PARTICLE_AWARD_PICKUP_ARROW emitter (AwardPickupGlow.png, behind the coin body), plus the
/// body's own 75-tick grayscale flashing while uncollected.
/// </summary>
public sealed partial class LevelScene
{
    public const int AwardBodyFlashPeriodTicks = 75;

    /// <summary>Coin.cpp:835-839 / TodCommon.cpp:1021-1028 GetFlashingColor(counter,75).</summary>
    public static int AwardFlashingGray(int counter, int flashTime = AwardBodyFlashPeriodTicks)
    {
        var half = flashTime / 2;
        if (half <= 0)
            return 255;
        var age = counter % flashTime;
        return Math.Clamp(55 + 200 * Math.Abs(half - age) / half, 0, 255);
    }

    /// <summary>Only the three source trophy reward kinds take part in the trophy-glow fix.</summary>
    public static bool IsTrophyDrop(LevelRewardDefinition? reward) =>
        reward is not null && reward.EffectiveKind is "trophy" or "gold_sunflower";

    /// <summary>Colorize applied to the trophy body only: uncollected level awards flash; collecting is white.</summary>
    public static Color AwardDropBodyModulate(LevelRuntime runtime, LevelRewardDefinition? reward)
    {
        if (runtime == null || !IsTrophyDrop(reward) || runtime.LevelAwardCollecting)
            return Colors.White;
        var gray = AwardFlashingGray(runtime.LevelAwardAge) / 255f;
        return new Color(gray, gray, gray, 1f);
    }

    /// <summary>Source rectangle for DropTexture: a single horizontal cel when DropTextureCelCount&gt;1, otherwise full texture.</summary>
    public static Rect2 AwardDropSourceRect(LevelRewardDefinition reward, Texture2D texture)
    {
        var textureWidth = Math.Max(1, texture.GetWidth());
        var textureHeight = Math.Max(1, texture.GetHeight());
        var celCount = reward.DropTextureCelCount is > 1 ? reward.DropTextureCelCount.Value : 1;
        var celWidth = Math.Max(1, textureWidth / celCount);
        var cel = Math.Clamp(reward.DropTextureCel, 0, celCount - 1);
        return new Rect2(cel * celWidth, 0f, celWidth, textureHeight);
    }
}
