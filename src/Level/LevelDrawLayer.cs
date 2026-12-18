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

/// <summary>Control 绘制层（委托给 LevelScene 的 DrawAction）。</summary>
public partial class LevelDrawLayer : Control
{
    public Action<CanvasItem>? DrawAction { get; set; }

    public override void _Draw() => DrawAction?.Invoke(this);
}
