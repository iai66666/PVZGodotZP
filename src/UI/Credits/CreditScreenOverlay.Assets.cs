using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.UI.Credits;

/// <summary>
/// v1.0.26 Credits-specific asset fixes. The startup_slice shipped many Credits textures in
/// their Chinese / opaque-JPEG form at the base (EN) path:
///   * CrazyDave_body1.jpg is opaque even though a same-stem RGBA CrazyDave_body1.png exists;
///   * ZombiesWon.jpg is an opaque Chinese card that is also shown in the English MV, while
///     ZombiesWon_cn_rgba.png / ZombiesWon_en_rgba.png carry real alpha in both languages;
///   * Credits_wearetheundead.png is the English RGBA card; the CN jpg + '_' alpha mask live
///     under locale/cn_shared/reanim but the base-only ReanimAssetLibrary never selects them;
///   * Credits_MTV.png at the base is the Chinese MTV card (the original EN pak card is
///     'ZOMBIES ON YOUR LAWN / LAURA SHIGIHARA / PVZ SOUNDTRACK / BLOOM AND DOOM RECORDS').
/// Everything here is scoped to the Credits definitions used by this overlay; gameplay reanims
/// are not touched. Selection is by the overlay's real locale (Loc.IsChinese).
/// </summary>
public partial class CreditScreenOverlay
{
    private readonly Dictionary<string, ReanimDefinition> _creditDefinitionCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Loads a definition through Assets.Reanim, then applies the Credits-only texture fixes once.</summary>
    private ReanimDefinition? LoadCreditDefinition(string name)
    {
        if (_creditDefinitionCache.TryGetValue(name, out var cached)) return cached;
        var def = Assets.Reanim(name);
        if (def == null) return null;
        ApplyCreditDefinitionTextureFixes(def);
        _creditDefinitionCache[name] = def;
        return def;
    }

    private void ApplyCreditDefinitionTextureFixes(ReanimDefinition def)
    {
        var zh = Loc != null && Loc.IsChinese;
        switch (def.Name.ToLowerInvariant())
        {
            case "credits_crazydave":
            {
                // Same-stem RGBA PNG exists next to the opaque authored JPEG (same 344x401 cel).
                OverrideCreditTexture(def, "IMAGE_REANIM_CRAZYDAVE_BODY1", LoadCreditEffectTexture("reanim/textures/reanim/CrazyDave_body1.png"));
                break;
            }
            case "credits_main":
            {
                // 1051 EN shows 'THE ZOMBIES ATE YOUR BRAINS!' and CN its localized card. Both
                // _rgba variants are already in the slice; prefer them over the opaque CJK JPEG.
                var rel = zh ? "reanim/textures/reanim/ZombiesWon_cn_rgba.png" : "reanim/textures/reanim/ZombiesWon_en_rgba.png";
                OverrideCreditTexture(def, "IMAGE_REANIM_ZOMBIESWON", LoadCreditEffectTexture(rel));
                break;
            }
            case "credits_main3":
            {
                // The base slice's Credits_MTV.png is the CN card; the original EN card is the
                // pak's 'ZOMBIES ON YOUR LAWN ... BLOOM AND DOOM RECORDS' 269x121 texture.
                if (!zh)
                {
                    var en = LoadCreditEffectTexture("reanim/textures/reanim/Credits_MTV_en.png");
                    if (en != null) OverrideCreditTexture(def, "IMAGE_REANIM_CREDITS_MTV", en);
                    else GD.PushWarning("CREDITS missing English MTV card reanim/textures/reanim/Credits_MTV_en.png; keeping localized base card");
                }
                break;
            }
            case "credits_wearetheundead":
            {
                if (!zh) break;
                // Capop image pair: RGB from locale/cn_shared/reanim/Credits_wearetheundead.jpg,
                // alpha from its underscore PNG mask (1051 Sexy ImageLib). The EN base RGBA
                // (Credits_wearetheundead.png) must not be shown in the CN MV.
                var cn = LoadCreditEffectTextureMasked(
                    "locale/cn_shared/reanim/Credits_wearetheundead.jpg",
                    "locale/cn_shared/reanim/Credits_wearetheundead_.png");
                OverrideCreditTexture(def, "IMAGE_REANIM_CREDITS_WEARETHEUNDEAD", cn);
                break;
            }
        }
    }

    private static void OverrideCreditTexture(ReanimDefinition def, string symbol, Texture2D? texture)
    {
        if (texture == null || def.GetTexture(symbol) == null) return;
        if (def.OverrideTexture(symbol, texture))
            GD.Print($"CREDITS texture fix def={def.Name} symbol={symbol} tex={texture.GetWidth()}x{texture.GetHeight()}");
    }
}
