using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>v1.2.3 I,Zombie: additive copies of the three whole-plant silhouette passes
/// (1051 IZombieDrawPlant → body Reanimation::DrawRenderGroup; Reanimation::DrawTrack emits
/// the normal quad then an additive quad in EVERY pass, including the three
/// FILTER_EFFECT_WHITE ghost passes). Source aExtraAdditiveColor = mExtraAdditiveColor with
/// alpha = mExtraAdditiveColor.a * aImageAlpha; it is not multiplied by g->SetColor. Body/head
/// 1..3 use the white-filtered image; companion/inline attachments keep their normal texture.
/// This layer has CanvasItemMaterial.BlendMode=Add and is inserted right after IZPlantOutline
/// (before Body); PlantActor hides it whenever no participant has an additive colour.
/// Residual boundary: the three additive sets are painted after the three silhouette sets
/// rather than interleaved normal+additive per track inside each pass.</summary>
public sealed partial class IZombiePlantOutlineAdditiveLayer : Node2D
{
    public int ParticipantCount => _participants.Count;
    private readonly List<(ReanimPlayer Player, bool White)> _participants = new();

    /// <summary>Participants whose current mExtraAdditiveColor has a non-zero RGB channel.
    /// 0 while no plant is eaten/highlighted (flash off) → _Draw paints nothing.</summary>
    public int ActiveParticipantCount
    {
        get
        {
            var n = 0;
            for (var i = 0; i < _participants.Count; i++)
            {
                var c = _participants[i].Player.ExtraAdditiveColor;
                if (c.R > 0f || c.G > 0f || c.B > 0f) n++;
            }
            return n;
        }
    }

    public void SetParticipants(IReadOnlyList<(ReanimPlayer? Player, bool White)> parts)
    {
        _participants.Clear();
        for (var i = 0; i < parts.Count; i++)
            if (parts[i].Player is { } player) _participants.Add((player, parts[i].White));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Visible && ActiveParticipantCount > 0) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_participants.Count == 0 || ActiveParticipantCount == 0) return;
        var passes = IZombiePlantOutlineLayer.Passes;
        for (var p = 0; p < passes.Length; p++)
        {
            var (offset, _) = passes[p];
            for (var i = 0; i < _participants.Count; i++)
            {
                var (player, white) = _participants[i];
                if (!IsInstanceValid(player)) continue;
                player.DrawIZombieCompositeAdditivePass(this, offset, white);
            }
        }
    }
}
