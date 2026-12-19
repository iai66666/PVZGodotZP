using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>投射物池绘制层（挂在 Actor entityRoot 下，随相机移动）。</summary>
public partial class LevelProjectileLayer : Node2D
{
    public Func<IReadOnlyList<BattleProjectile>>? Source { get; set; }
    /// <summary>Legacy/fallback projectile texture (used by Intro10 diorama and missing definitions).</summary>
    public Texture2D? Texture { get; set; }
    /// <summary>Generic per-ProjectileDefinition resolver wired by LevelScene.</summary>
    public ProjectileVisualCatalog? Visuals { get; set; }
    public int LastDrawnCount { get; private set; }

    public override void _Draw()
    {
        LastDrawnCount = 0;
        if (Source == null)
            return;
        foreach (var projectile in Source())
        {
            // r116 3-8 FIREBALL: Projectile::Draw 996-998 uses aImage=nullptr; the looping FirePea
            // reanim (LevelScene.SyncFirePeaNodes) is the whole visual, so no static cel is drawn.
            if (projectile.IsFireball)
            {
                LastDrawnCount++;
                continue;
            }
            var visual = Visuals?.Resolve(projectile.ProjectileId);
            var texture = visual?.Texture ?? Texture;
            var tint = visual?.Tint ?? Colors.White;
            if (texture != null)
            {
                // r60: the projectile subclass owns its draw placement. Pea/Snow: top-left at
                // (X,Y) native size. Puff: static puff1 centered at (X+16,Y+13.5), scaled
                // linearly from .3 to 1 over ages 0..30 (Projectile::Draw PUFF branch).
                var frame = projectile.ResolveDraw(texture.GetWidth(), texture.GetHeight());
                DrawTextureRectRegion(texture, new Rect2(frame.X, frame.Y, frame.Width, frame.Height),
                    new Rect2(0f, 0f, texture.GetWidth(), texture.GetHeight()), tint);
            }
            else
                DrawCircle(new Vector2(projectile.X, projectile.Y), 8f, new Color(0.55f, 0.9f, 0.2f));
            LastDrawnCount++;
        }
    }
}
