using Godot;

namespace PVZGodotZP.UI;

/// <summary>
/// v1.0.1: pure-black backdrop behind menu scenes. The old r104 soft-fill side extension
/// is intentionally gone: every pixel not covered by real artwork is solid black.
/// Nothing is sampled, resampled, stretched, tinted or alpha-ramped.
/// It lives directly under the Window (not a CanvasLayer) so it follows the root
/// canvas_items stretch transform. Title / Selector / standalone Options call Begin(this)
/// in _Ready; the layer itself stays at the bottom (ZIndex -1000) and never takes input.
/// </summary>
public partial class WidescreenBackdrop : Control
{
    private static WidescreenBackdrop? _instance;
    private ulong _ownerId;

    private static WidescreenBackdrop? Ensure()
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
            return _instance;
        var window = WidescreenLayout.MainWindow;
        if (window == null)
            return null;
        _instance = new WidescreenBackdrop
        {
            Name = "WidescreenBackdrop",
            ZIndex = -1000,
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always,
        };
        window.AddChild(_instance);
        return _instance;
    }

    /// <summary>Marks the menu scene that owns the solid-black backdrop (clears stale art state never exists).</summary>
    public static void Begin(Control owner)
    {
        var backdrop = Ensure();
        if (backdrop == null)
            return;
        backdrop._ownerId = owner.GetInstanceId();
        backdrop.QueueRedraw();
        GD.Print($"WIDESCREEN backdrop solid-black owner={owner.Name}");
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += OnViewportSizeChanged;
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport))
            viewport.SizeChanged -= OnViewportSizeChanged;
        if (_instance == this)
            _instance = null;
    }

    private void OnViewportSizeChanged() => QueueRedraw();

    private bool OwnerAlive() =>
        _ownerId != 0 && GodotObject.IsInstanceValid(GodotObject.InstanceFromId(_ownerId));

    public override void _Process(double delta)
    {
        if (_ownerId != 0 && !OwnerAlive())
        {
            _ownerId = 0;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (!OwnerAlive())
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        DrawRect(new Rect2(0f, 0f, visible.X, visible.Y), Colors.Black);
    }
}
