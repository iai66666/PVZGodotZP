using Godot;

namespace PVZGodotZP.Dev;

/// <summary>
/// r108 launcher. The harness is added under /root so it survives the real
/// Leave Game -> MainMenu -> StartupTransition.RequestBattle reloads.
/// Run (real window): Godot --path . --resolution 1280x720 --fixed-fps 60 --mute --
///   --scene=res://src/Dev/R108ChooserPanelProbe.tscn
///   --r108-out=<abs dir> --r108-tag=on1280 --r108-expect=wide --r108-level=1-2
/// </summary>
public partial class R108ChooserPanelProbe : Node
{
    public override void _Ready()
    {
        GetTree().Root.AddChild(new R108ChooserPanelHarness { Name = "R108ChooserPanelHarness" });
        GD.Print($"R108 launcher scene={Name}");
    }
}
