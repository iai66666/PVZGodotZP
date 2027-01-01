using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>v1.2.3 v1123-plant-flash: I,Zombie ghost plants must keep the source eaten / highlight
/// additive copies. 1051 Plant::UpdateReanimColor sets mEnableExtraAdditiveDraw +
/// mExtraAdditiveColor (highlight Color(255,255,255,196) > eaten grey clamp(c*3,0,255)) for the
/// body and attached heads; IZombieDrawPlant never clears it, and every silhouette pass of
/// Reanimation::DrawTrack also emits its additive copy. The port's IZ branch previously passed
/// Colors.Black as the second SetColorOverride argument, overwriting the correctly computed
/// additive colour on every IZ plant. These checks pin the restored colours on the real
/// izombie-N plant actors plus the ghost additive layer wiring.</summary>
public sealed partial class LevelScene
{
    private static bool V1123Near(Color c, float r, float g, float b, float a) =>
        MathF.Abs(c.R - r) < 0.002f && MathF.Abs(c.G - g) < 0.002f && MathF.Abs(c.B - b) < 0.002f && MathF.Abs(c.A - a) < 0.002f;

    private static float V1123Grey(ActorInstance st, int countdown) =>
        Mathf.Clamp(countdown * 3f, 0f, st.IsImitaterCopy ? 128f : 255f) / 255f;

    private void RunV1123PlantFlashChecks()
    {
        if (_bridge is not ActorSceneBridge bridge) return;
        var plants = new List<(ActorInstance State, PlantActor Actor, ActorSprite Sprite, IZombiePlantOutlineLayer Outline, IZombiePlantOutlineAdditiveLayer Additive, ReanimPlayer? Glow)>();
        foreach (var snap in bridge.SnapshotActors())
        {
            if (!snap.IsPlant || !snap.IsAlive) continue;
            var st = bridge.TryGetActorState(snap.Handle);
            if (st is null || !st.IZombieFrozenAnimation) continue;
            if (ActorNodeOf(bridge, snap.Handle) is not PlantActor actor || actor.Sprite is not { } sprite) continue;
            var outline = sprite.GetChildren().OfType<IZombiePlantOutlineLayer>().FirstOrDefault();
            var additive = sprite.GetChildren().OfType<IZombiePlantOutlineAdditiveLayer>().FirstOrDefault();
            if (outline is null || additive is null) continue;
            var glow = typeof(PlantActor).GetField("_glowPlayer", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(actor) as ReanimPlayer;
            plants.Add((st, actor, sprite, outline, additive, glow));
        }
        if (plants.Count == 0) { V1110Check("v1123 plant flash: IZ plants with outline+additive layers found", false, "none"); return; }

        // Local check over every layer of the plant (body, head, extra heads, companion, glow).
        bool LayersMatch(PlantActor actor, ActorSprite sprite, ReanimPlayer? glow, float r, float g, float b, float a, out string detail)
        {
            var ok = true; var checkedN = 0; var bad = string.Empty;
            var layers = new List<(string Name, ReanimPlayer? Player)> { ("body", sprite.Body), ("head", sprite.Head) };
            for (var i = 0; i < sprite.ExtraHeads.Count; i++) layers.Add(("extraHead" + i, sprite.ExtraHeads[i]));
            layers.Add(("companion", sprite.Companion));
            layers.Add(("glow", glow));
            foreach (var (name, player) in layers)
            {
                if (player is null) continue;
                checkedN++;
                var c = player.ExtraAdditiveColor;
                if (!V1123Near(c, r, g, b, a)) { ok = false; bad += $" {name}=({c.R:F3},{c.G:F3},{c.B:F3},{c.A:F3})"; }
            }
            detail = $"checked={checkedN}{bad}";
            return ok && checkedN > 0;
        }

        // (a) Wiring: one additive layer right after IZPlantOutline, Add material, same participants,
        // and every IZ plant idle (flash 0) has additive off + hidden additive layer.
        var wiringOk = 0; var offOk = 0; var headCount = 0; var extraHeadCount = 0; var companionCount = 0; var glowCount = 0;
        foreach (var p in plants)
        {
            var (st, actor, sprite, outline, additive, glow) = p;
            if (sprite.Head is not null) headCount++;
            if (sprite.ExtraHeads.Count > 0) extraHeadCount++;
            if (sprite.Companion is not null) companionCount++;
            if (glow is not null) glowCount++;
            var idx = sprite.GetChildren().IndexOf(additive);
            var addLayers = sprite.GetChildren().OfType<IZombiePlantOutlineAdditiveLayer>().Count();
            var mat = additive.Material as CanvasItemMaterial;
            var participantsMatch = additive.ParticipantCount == outline.ParticipantCount && additive.ParticipantCount > 0;
            if (addLayers == 1 && idx == 1 && mat is { BlendMode: CanvasItemMaterial.BlendModeEnum.Add } && participantsMatch && outline.GetIndex() == 0) wiringOk++;
            st.EatenFlashCountdown = 0;
            if (actor.IsHighlighted) actor.SetHighlighted(false);
            actor.ApplyVisualState();
            if (LayersMatch(actor, sprite, glow, 0f, 0f, 0f, 1f, out _) && additive.ActiveParticipantCount == 0 && !additive.Visible) offOk++;
        }
        V1110Check("v1123 plant flash (IZ): each IZ plant has ONE IZPlantOutlineAdditive layer directly after IZPlantOutline (Sprite child 1), CanvasItemMaterial Add, participants == silhouette participants, and no legacy ghost flags",
            wiringOk == plants.Count, $"plants={plants.Count} wiringOk={wiringOk}");
        V1110Check("v1123 plant flash (IZ): EatenFlashCountdown=0 → Body/Head/ExtraHeads/Companion/glow mExtraAdditiveColor is Black (RGB 0), additive layer ActiveParticipantCount=0 and hidden (no draw)",
            offOk == plants.Count, $"plants={plants.Count} offOk={offOk}");

        // (b) Eaten flash: countdown 1 → 3/255, countdown 50 → 150/255 gray with alpha 1 on ALL
        // attached layers, and the additive ghost layer is active with all participants.
        foreach (var (countDown, label) in new[] { (1, "1"), (50, "50") })
        {
            var ok = 0; var layerOk = 0; var sample = string.Empty;
            foreach (var p in plants)
            {
                var (st, actor, sprite, outline, additive, glow) = p;
                st.EatenFlashCountdown = countDown;
                actor.ApplyVisualState();
                var grey = V1123Grey(st, countDown);
                if (LayersMatch(actor, sprite, glow, grey, grey, grey, 1f, out var d)) ok++;
                else if (sample.Length == 0) sample = d;
                if (additive.Visible && additive.ActiveParticipantCount == additive.ParticipantCount && additive.ParticipantCount > 0) layerOk++;
            }
            V1110Check($"v1123 plant flash (IZ): EatenFlashCountdown={label} → Body/Head/ExtraHeads/Companion/glow mExtraAdditiveColor == grey clamp(c*3,0,255)/255 (a=1), additive ghost layer visible with all participants active",
                ok == plants.Count && layerOk == plants.Count, $"plants={plants.Count} colorOk={ok} layerOk={layerOk} grey={V1123Grey(plants[0].State, countDown):F4} heads={headCount} extraHeads={extraHeadCount} companions={companionCount} glow={glowCount} {sample}");
        }

        // (c) Highlight precedence: Plant::UpdateReanimColor checks mHighlighted before eaten flash.
        {
            var p = plants[0];
            p.State.EatenFlashCountdown = 50;
            p.Actor.ApplyVisualState();
            p.Actor.SetHighlighted(true);
            var hi = p.State.IsImitaterCopy ? 92f / 255f : 196f / 255f;
            var hiOk = LayersMatch(p.Actor, p.Sprite, p.Glow, 1f, 1f, 1f, hi, out var hiDetail);
            var hiLayer = p.Additive.Visible && p.Additive.ActiveParticipantCount == p.Additive.ParticipantCount;
            p.Actor.SetHighlighted(false);
            var grey = V1123Grey(p.State, 50);
            var backOk = LayersMatch(p.Actor, p.Sprite, p.Glow, grey, grey, grey, 1f, out var backDetail);
            V1110Check("v1123 plant flash (IZ): mHighlighted takes precedence over EatenFlashCountdown → white additive (255,255,255,196/255; imitater 92) on all layers, and clearing it restores the eaten grey",
                hiOk && hiLayer && backOk, $"highlight={hiOk} alpha={hi:F4} layer={hiLayer} restore={backOk} {hiDetail} {backDetail}");
        }

        // (d) Non-IZ control: the ordinary path keeps the eaten additive (it never calls the IZ
        // SetColorOverride), so the same grey must be present when the IZ marker is cleared.
        {
            var p = plants[0];
            p.State.IZombieFrozenAnimation = false;
            p.State.EatenFlashCountdown = 50;
            p.Actor.ApplyVisualState();
            var grey = V1123Grey(p.State, 50);
            var nonIzOk = LayersMatch(p.Actor, p.Sprite, p.Glow, grey, grey, grey, 1f, out var nonIzDetail);
            p.State.IZombieFrozenAnimation = true;
            p.State.EatenFlashCountdown = 0;
            p.Actor.ApplyVisualState();
            var restored = LayersMatch(p.Actor, p.Sprite, p.Glow, 0f, 0f, 0f, 1f, out _) && !p.Additive.Visible;
            V1110Check("v1123 plant flash (non-IZ control): ordinary plants keep the eaten grey additive; restoring the IZ marker returns to the frozen black additive",
                nonIzOk && restored, $"nonIz={nonIzOk} restored={restored} {nonIzDetail}");
        }

        // (e) Reset every plant to flash 0 so the rest of RunIZombieSelfTest sees idle plants.
        foreach (var p in plants)
        {
            p.State.EatenFlashCountdown = 0;
            if (p.Actor.IsHighlighted) p.Actor.SetHighlighted(false);
            p.Actor.ApplyVisualState();
        }
        GD.Print($"V1123 plant flash coverage: plants={plants.Count} withHead={headCount} withExtraHeads={extraHeadCount} withCompanion={companionCount} withGlow={glowCount}");
    }
}
