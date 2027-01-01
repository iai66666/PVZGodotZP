using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>v1.1.10 I,Zombie: whole-plant silhouette layer. CN_V2 Challenge::IZombieDrawPlant
/// (0x42B690) / 1051 4850-4884 sets FILTER_EFFECT_WHITE on the body + head1..3 reanims and
/// calls the BODY reanimation's DrawRenderGroup(g,0) three times with shifted colours —
/// attached heads/extra heads are drawn inline by that same render-group traversal — then
/// once more normally. The port's plant parts are sibling ReanimPlayers, so this CanvasItem
/// is inserted before Body and paints every participant for ghost pass 1, then pass 2, then
/// pass 3; the normal players then draw themselves once on top (no per-part ghost/normal
/// interleaving → no internal outlines between parts). Passes/colours are the exact source
/// values: (+4,+4,122,86,58), (+2,+2,171,135,107), (-2,-2,171,135,107). Only body/head/extra
/// heads are white-filtered; companions/inline attachments keep their normal texture tinted
/// by the pass colour (IZombieSetPlantFilterEffect only touches body+head1/2/3).</summary>
public sealed partial class IZombiePlantOutlineLayer : Node2D
{
    internal static readonly (Vector2 Offset, Color Color)[] Passes =
    {
        (new Vector2(4f, 4f), new Color(122f / 255f, 86f / 255f, 58f / 255f, 1f)),
        (new Vector2(2f, 2f), new Color(171f / 255f, 135f / 255f, 107f / 255f, 1f)),
        (new Vector2(-2f, -2f), new Color(171f / 255f, 135f / 255f, 107f / 255f, 1f)),
    };
    public const int PassCount = 3;
    public int ParticipantCount => _participants.Count;
    private readonly List<(ReanimPlayer Player, bool White)> _participants = new();

    public void SetParticipants(IReadOnlyList<(ReanimPlayer? Player, bool White)> parts)
    {
        _participants.Clear();
        for (var i = 0; i < parts.Count; i++)
            if (parts[i].Player is { } player) _participants.Add((player, parts[i].White));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_participants.Count == 0) return;
        for (var p = 0; p < Passes.Length; p++)
        {
            var (offset, color) = Passes[p];
            for (var i = 0; i < _participants.Count; i++)
            {
                var (player, white) = _participants[i];
                if (!IsInstanceValid(player)) continue;
                player.DrawIZombieCompositePass(this, offset, color, white);
            }
        }
    }
}
