using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Contract for the asset-pipeline bundle at assets_local/generated/battle_all.
/// The local manifest maps stable plant SEED ids and zombie ids to reanim
/// definitions/animations/attachment tracks. When the bundle is absent (or a
/// seed/id is unmapped) the battle scene falls back to its built-in trio of
/// reanims and procedural eight-plant/special-zombie stand-ins.
/// </summary>
public sealed class BattleAssetManifest
{
    public int SchemaVersion { get; set; } = 1;

    public Dictionary<string, BattlePlantVisualSpec> Plants { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, BattleZombieVisualSpec> Zombies { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public static BattleAssetManifest? TryLoad(string bundleRoot)
    {
        var path = Path.Combine(bundleRoot, "manifest.json");
        if (!File.Exists(path))
            return null;
        try
        {
            var json = File.ReadAllText(path);
            var manifest = JsonSerializer.Deserialize<BattleAssetManifest>(json, Options);
            if (manifest == null || manifest.SchemaVersion != 1)
                return null;
            manifest.Plants = new Dictionary<string, BattlePlantVisualSpec>(
                manifest.Plants, StringComparer.OrdinalIgnoreCase);
            manifest.Zombies = new Dictionary<string, BattleZombieVisualSpec>(
                manifest.Zombies, StringComparer.OrdinalIgnoreCase);
            return manifest;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}

public sealed class BattlePlantVisualSpec
{
    /// <summary>Reanim definition name under the bundle root.</summary>
    public string Reanim { get; set; } = string.Empty;

    /// <summary>Idle/body animation name, usually anim_idle.</summary>
    public string BodyAnimation { get; set; } = "anim_idle";

    /// <summary>Optional separate head definition; empty means the same definition.</summary>
    public string HeadReanim { get; set; } = string.Empty;

    /// <summary>Optional head animation, e.g. anim_head_idle.</summary>
    public string HeadAnimation { get; set; } = "anim_head_idle";

    /// <summary>Optional attachment track used to place the head on the body.</summary>
    public string Attachment { get; set; } = string.Empty;

    public double ScaleX { get; set; } = 1.0;
    public double ScaleY { get; set; } = 1.0;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }

    public List<string> HiddenTracks { get; set; } = new();
}

public sealed class BattleZombieVisualSpec
{
    public string Reanim { get; set; } = string.Empty;
    public string WalkAnimation { get; set; } = "anim_walk";
    public string EatAnimation { get; set; } = "anim_eat";
    public string DeathAnimation { get; set; } = "anim_death";

    public double ScaleX { get; set; } = 1.0;
    public double ScaleY { get; set; } = 1.0;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }

    public List<string> HiddenTracks { get; set; } = new();
    public List<string> VisibleTracks { get; set; } = new();
    public BattlePaperAnimationSpec? PaperAnimations { get; set; }
    public Dictionary<string, List<string>> ImageStates { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Optional flag-pole companion attached to a body track (flag zombie).</summary>
    public BattleZombieCompanionSpec? FlagCompanion { get; set; }
}

public sealed class BattlePaperAnimationSpec
{
    public string Gasp { get; set; } = "anim_gasp";
    public string WalkNoPaper { get; set; } = "anim_walk_nopaper";
    public string EatNoPaper { get; set; } = "anim_eat_nopaper";
}

public sealed class BattleZombieCompanionSpec
{
    public string Reanim { get; set; } = string.Empty;
    public string Animation { get; set; } = string.Empty;
    public string Parent { get; set; } = string.Empty;
    public string AttachTrack { get; set; } = string.Empty;
    public int BasePose { get; set; }
    public string DrawOrder { get; set; } = "behind";
}
