using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>Resolved per-projectile draw data: definition Image + Tint, with a legacy fallback texture.</summary>
public readonly record struct ProjectileVisual(Texture2D? Texture, Color Tint, string ImageFile, bool UsesFallbackTexture);

/// <summary>
/// Generic ProjectileDefinition -> draw data resolver. No projectile or level id switches:
/// every entry's Image/Tint fields are consumed (PEA → ProjectilePea.png,
/// SNOW_PEA → ProjectileSnowPea.png, PUFF → particles/PuffShroom_puff1.png, any future
/// definition automatically). The level layer asks the live BattleProjectile subclass for
/// its placement (ResolveDraw): Puff uses the static puff1 centered at (X+16,Y+13.5) with
/// scale linear(age 0..30,.3→1), not a reanim and not the pea fallback.
/// Definitions that declare no Image (unknown/custom) keep the legacy fallback texture.
/// </summary>
public sealed class ProjectileVisualCatalog
{
    private readonly ActorCatalog _catalog;
    private readonly Func<string, Texture2D?> _loadTexture;
    private readonly Texture2D? _fallbackTexture;
    private readonly Dictionary<string, ProjectileVisual> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);

    public ProjectileVisualCatalog(ActorCatalog catalog, Func<string, Texture2D?> loadTexture,
        Texture2D? fallbackTexture)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _loadTexture = loadTexture ?? throw new ArgumentNullException(nameof(loadTexture));
        _fallbackTexture = fallbackTexture;
    }

    public ProjectileVisual Resolve(string projectileId)
    {
        if (string.IsNullOrWhiteSpace(projectileId))
            return new ProjectileVisual(_fallbackTexture, Colors.White, string.Empty, true);
        if (_cache.TryGetValue(projectileId, out var cached))
            return cached;

        ProjectileVisual visual;
        if (_catalog.TryGetProjectile(projectileId, out var definition))
        {
            var tint = ParseTint(definition.Tint, definition.Id);
            if (!string.IsNullOrWhiteSpace(definition.Image))
            {
                var texture = _loadTexture(definition.Image);
                if (texture != null)
                {
                    visual = new ProjectileVisual(texture, tint, definition.Image, false);
                    _cache[projectileId] = visual;
                    return visual;
                }
                if (_warned.Add(definition.Id))
                    GD.PushWarning($"projectile '{definition.Id}' declares image '{definition.Image}' but it could not be loaded; using fallback texture");
                visual = new ProjectileVisual(_fallbackTexture, tint, definition.Image, true);
            }
            else
            {
                visual = new ProjectileVisual(_fallbackTexture, tint, string.Empty, true);
            }
        }
        else
        {
            visual = new ProjectileVisual(_fallbackTexture, Colors.White, string.Empty, true);
        }
        _cache[projectileId] = visual;
        return visual;
    }

    /// <summary>Parses #RRGGBBAA / #RRGGBB (alpha defaults to FF); invalid values warn and use white.</summary>
    public static Color ParseTint(string? value, string context = "projectile")
    {
        if (TryParseHexRgba(value, out var color))
            return color;
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value.Trim(), "#FFFFFFFF", StringComparison.OrdinalIgnoreCase))
            GD.PushWarning($"projectile visual: invalid tint '{value}' for {context}; using white");
        return Colors.White;
    }

    public static bool TryParseHexRgba(string? value, out Color color)
    {
        color = Colors.White;
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var hex = value.Trim();
        if (hex.StartsWith('#'))
            hex = hex[1..];
        if (hex.Length == 6)
            hex += "FF";
        if (hex.Length != 8 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgba))
            return false;
        color = new Color(((rgba >> 24) & 0xFF) / 255f, ((rgba >> 16) & 0xFF) / 255f,
            ((rgba >> 8) & 0xFF) / 255f, (rgba & 0xFF) / 255f);
        return true;
    }
}

