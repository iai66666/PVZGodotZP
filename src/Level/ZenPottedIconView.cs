using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>Geometry for the 1051 ZenGarden::DrawPottedPlant cached icon (Z:94-163).</summary>
public readonly record struct ZenPottedIconLayout(
    float PotScale, float PotOffsetX, float PotOffsetY,
    float PlantScaleX, float PlantScaleY, float PlantOffsetX, float PlantOffsetY, bool DrawPot);

/// <summary>
/// Pure rule part of the potted-plant icon used by coin post-Collect drawing (H19,
/// Coin.cpp:877-887 -&gt; ZenGarden::DrawPottedPlantIcon = DrawPottedPlant(...,0.7,true)),
/// the wheelbarrow button and any other cached-icon consumer.  It follows the original
/// scale/offset order: facing mirror +80*scale, SMALL +20/+40 *.5, MEDIUM +10/+20 *.75,
/// optional pot, PlantFlowerPotHeightOffset and PlantPottedDrawHeightOffset.
/// </summary>
public static class ZenPottedIconRules
{
    public readonly record struct Visual(
        string PlantReanim, string PlantAnimation, string PotAnimation, bool IsSprout, bool IsAquatic);

    public static bool IsAquaticIconSeed(ZenPottedPlant spec) =>
        spec.Age != PottedPlantAge.Sprout && ZenGardenRules.IsAquaticSeed(spec.Seed);

    public static Visual ResolveVisual(ZenPottedPlant spec)
    {
        var seed = (spec.Seed ?? string.Empty).ToUpperInvariant();
        var sprout = spec.Age == PottedPlantAge.Sprout;
        var aquatic = IsAquaticIconSeed(spec);
        if (sprout)
        {
            return new Visual("ZenGarden_sprout",
                seed == "MARIGOLD" ? "anim_idle" : "anim_idle_noflower",
                "anim_zengarden", true, false);
        }
        var reanim = string.Empty;
        var animation = "anim_idle";
        try
        {
            if (ActorCatalog.LoadEmbedded().TryGetByLegacyId(seed, out var actor) && actor?.Reanim != null)
            {
                reanim = actor.Reanim.Body ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(actor.Reanim.BodyIdle)) animation = actor.Reanim.BodyIdle;
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("ZEN potted icon actor lookup failed: " + exception.Message);
        }
        if (string.IsNullOrEmpty(reanim)) reanim = "Pot"; // harmless fallback; caller logs missing
        if (aquatic && (seed == "TANGLE_KELP" || seed == "SEA_SHROOM")) animation = "anim_idle_aquarium";
        return new Visual(reanim, animation, aquatic ? "anim_waterplants" : "anim_zengarden", false, aquatic);
    }

    // 1051 ReanimationLawn.cpp:16-31 ReanimatorCache::UpdateReanimationForVariation palette.
    private static readonly Color[] MarigoldVariationColors =
    {
        new(1f, 1f, 1f), new(230f / 255f, 30f / 255f, 195f / 255f), new(250f / 255f, 125f / 255f, 5f / 255f),
        new(1f, 145f / 255f, 215f / 255f), new(160f / 255f, 1f, 245f / 255f), new(230f / 255f, 30f / 255f, 30f / 255f),
        new(5f / 255f, 130f / 255f, 1f), new(195f / 255f, 55f / 255f, 235f / 255f), new(235f / 255f, 210f / 255f, 1f),
        new(1f, 245f / 255f, 55f / 255f), new(180f / 255f, 1f, 105f / 255f),
    };

    public static Color? MarigoldPetalColor(DrawVariation variation)
    {
        var i = (int)variation - (int)DrawVariation.MarigoldWhite;
        return i >= 0 && i < MarigoldVariationColors.Length ? MarigoldVariationColors[i] : null;
    }

    /// <summary>UpdateReanimationForVariation: MARIGOLD_WHITE..LIGHT_GREEN set the
    /// Marigold_petals track colour; every other variation leaves the reanim normal (the
    /// aquarium/sprout animations are selected by the caller).</summary>
    public static void ApplyDrawVariation(ReanimPlayer player, ZenPottedPlant spec)
    {
        if (player == null || spec == null) return;
        if (!string.Equals(spec.Seed, "MARIGOLD", StringComparison.OrdinalIgnoreCase)) return;
        if (spec.Age == PottedPlantAge.Sprout) return; // sprout reanim keeps VARIATION_NORMAL
        if (MarigoldPetalColor(spec.DrawVariation) is { } colour)
            player.SetTrackColor("Marigold_petals", colour);
    }

    public static ZenPottedIconLayout ComputeLayout(ZenPottedPlant spec, float iconScale = 0.7f, bool drawPot = true)
    {
        var spriteSeed = spec.Age == PottedPlantAge.Sprout ? "SPROUT" : (spec.Seed ?? string.Empty).ToUpperInvariant();
        float sx = iconScale, sy = iconScale;
        float ox = 0f, oy = 0f;
        if (spec.FacingLeft)
        {
            sx = -iconScale;
            ox += 80f * iconScale;
        }
        if (spec.Age == PottedPlantAge.Small)
        {
            ox += 20f * sx; oy += 40f * sy; sx *= 0.5f; sy *= 0.5f;
        }
        else if (spec.Age == PottedPlantAge.Medium)
        {
            ox += 10f * sx; oy += 20f * sy; sx *= 0.75f; sy *= 0.75f;
        }
        if (drawPot) oy += FlowerPotHeightOffset(spriteSeed, iconScale);
        oy += ZenGardenScene.PottedPlantHeightOffset(spriteSeed, sy);
        return new ZenPottedIconLayout(iconScale, 0f, 0f, sx, sy, ox, oy, drawPot);
    }

    /// <summary>Plant::PlantFlowerPotHeightOffset (1051 Plant.cpp; -5*scale + scaled fix).</summary>
    public static float FlowerPotHeightOffset(string seed, float potScale)
    {
        var height = -5f * potScale;
        var fix = 0f;
        switch ((seed ?? string.Empty).ToUpperInvariant())
        {
            case "CHOMPER":
            case "PLANTERN":
                height -= 5f; break;
            case "SCAREDY_SHROOM":
                height += 5f; fix -= 8f; break;
            case "SUN_SHROOM":
            case "PUFF_SHROOM":
                fix -= 4f; break;
            case "HYPNO_SHROOM":
            case "MAGNET_SHROOM":
            case "PEASHOOTER":
            case "REPEATER":
            case "LEFTPEATER":
            case "SNOW_PEA":
            case "THREEPEATER":
            case "SUNFLOWER":
            case "MARIGOLD":
            case "CABBAGE_PULT":
            case "MELON_PULT":
            case "TANGLE_KELP":
            case "BLOVER":
            case "SPIKEWEED":
                fix -= 8f; break;
            case "SEA_SHROOM":
            case "POTATO_MINE":
                fix -= 4f; break;
            case "LILY_PAD":
                fix -= 16f; break;
            case "COFFEE_BEAN":
                fix -= 20f; break;
        }
        return height + (potScale * fix - fix);
    }
}

/// <summary>
/// Reusable potted-plant icon node (pot reanim + plant reanim) for cached-tree consumers
/// (CoinSprite post-Collect H19, wheelbarrow button, store preview).  Call Configure with
/// the plant spec and a reanim loader, then add the node as a child at the desired origin.
/// The node itself is at the DrawPottedPlantIcon (x,y) anchor: children are positioned by
/// the ZenPottedIconRules layout (already scaled; do not scale the parent again).
/// </summary>
public sealed partial class ZenPottedIconView : Node2D
{
    public ReanimPlayer? PotPlayer { get; private set; }
    public ReanimPlayer? PlantPlayer { get; private set; }
    public ZenPottedPlant? Spec { get; private set; }
    public ZenPottedIconLayout Layout { get; private set; }
    public bool IsConfigured => PlantPlayer != null || PotPlayer != null;
    public string ResolvedPlantReanim { get; private set; } = string.Empty;
    public string ResolvedPlantAnimation { get; private set; } = string.Empty;

    public void Clear()
    {
        if (PotPlayer != null && GodotObject.IsInstanceValid(PotPlayer)) PotPlayer.QueueFree();
        if (PlantPlayer != null && GodotObject.IsInstanceValid(PlantPlayer)) PlantPlayer.QueueFree();
        PotPlayer = null;
        PlantPlayer = null;
        Spec = null;
        ResolvedPlantReanim = string.Empty;
        ResolvedPlantAnimation = string.Empty;
    }

    public void Configure(ZenPottedPlant spec, Func<string, ReanimDefinition?> loadReanim,
        float iconScale = 0.7f, bool drawPot = true)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(loadReanim);
        Clear();
        Spec = spec.Clone();
        var visual = ZenPottedIconRules.ResolveVisual(spec);
        Layout = ZenPottedIconRules.ComputeLayout(spec, iconScale, drawPot);
        if (drawPot)
        {
            var potDef = loadReanim("Pot");
            if (potDef != null)
            {
                var anim = potDef.FindAnimation(visual.PotAnimation) != null ? visual.PotAnimation : (potDef.FirstAnimation?.Name ?? "anim_idle");
                var pot = new ReanimPlayer { Name = "PottedIconPot", Position = new Vector2(Layout.PotOffsetX, Layout.PotOffsetY), Scale = new Vector2(Layout.PotScale, Layout.PotScale) };
                AddChild(pot);
                pot.Configure(potDef, anim, loop: true, speed: 1f);
                PotPlayer = pot;
            }
        }
        var plantDef = loadReanim(visual.PlantReanim);
        if (plantDef != null)
        {
            var anim = plantDef.FindAnimation(visual.PlantAnimation) != null ? visual.PlantAnimation : (plantDef.FirstAnimation?.Name ?? "anim_idle");
            var plant = new ReanimPlayer
            {
                Name = "PottedIconPlant",
                Position = new Vector2(Layout.PlantOffsetX, Layout.PlantOffsetY),
                Scale = new Vector2(Layout.PlantScaleX, Layout.PlantScaleY),
            };
            AddChild(plant);
            plant.Configure(plantDef, anim, loop: true, speed: 1f);
            ZenPottedIconRules.ApplyDrawVariation(plant, spec);
            PlantPlayer = plant;
            ResolvedPlantReanim = visual.PlantReanim;
            ResolvedPlantAnimation = anim;
        }
        else
        {
            GD.PushWarning($"ZEN potted icon: plant reanim '{visual.PlantReanim}' missing for seed={spec.Seed} age={spec.Age}");
        }
    }

    /// <summary>Convenience factory: creates and configures a view ready to AddChild.</summary>
    public static ZenPottedIconView Create(ZenPottedPlant spec, Func<string, ReanimDefinition?> loadReanim,
        float iconScale = 0.7f, bool drawPot = true)
    {
        var view = new ZenPottedIconView();
        view.Configure(spec, loadReanim, iconScale, drawPot);
        return view;
    }
}
