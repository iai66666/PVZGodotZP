using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>Small transient message band used for locked modes and placeholders.</summary>
public partial class MenuToast : Control
{
    public MenuFont? Font;
    public string Message = string.Empty;
    public Color Fill = new(0.95f, 0.92f, 0.78f);

    private float _remaining;

    private static readonly Rect2 PanelRect = new(190f, 532f, 420f, 46f);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
        Visible = false;
        ZIndex = 2500;
    }

    public void ShowMessage(string message, float seconds = 2.4f)
    {
        Message = message;
        _remaining = seconds;
        Visible = true;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        _remaining -= (float)delta;
        if (_remaining <= 0f)
            Visible = false;
    }

    public override void _Draw()
    {
        DrawRect(PanelRect, new Color(0.1f, 0.11f, 0.16f, 0.92f), true);
        DrawRect(PanelRect, new Color(0.52f, 0.53f, 0.68f, 0.95f), false, 2f);
        if (Font != null && !string.IsNullOrEmpty(Message))
            Font.DrawCenteredWithOutline(this, Message, PanelRect.GetCenter(), 0.9f, Fill,
                new Color(0.04f, 0.04f, 0.06f), 1);
    }
}