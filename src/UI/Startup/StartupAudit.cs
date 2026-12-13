using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>Headless/self-test entry: validates the startup_slice contract and exits non-zero on any missing asset.</summary>
public partial class StartupAudit : Node
{
    public override void _Ready()
    {
        var assets = new StartupAssets();
        var ok = assets.Validate();
        GD.Print("STARTUP AUDIT BEGIN");
        GD.Print(assets.Report());
        GD.Print($"STARTUP AUDIT END passed={ok} root={assets.RootPath}");
        GetTree().Quit(ok ? 0 : 1);
    }
}