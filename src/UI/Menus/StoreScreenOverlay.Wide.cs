using System;
using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r137: 16:9 StoreScreenOverlay. The original 800x600 stage stays centered at content x=0
/// (screen +offsetX at 1066x600) so every item rect, dialog rect, button and hit test keeps the
/// original coordinates. Only the backdrop and the wide hatchback move outside that stage:
///   backdrop : validated widescreen_16x9/store/store_background(.night).png (1066x600) drawn
///              over the whole visible span, origin -offsetX, natural width stretched 1066->1066.67;
///   car      : validated 788x495 store_car(.night).png at the original StoreScreen::Draw anchor
///              content-local (196,138) -> screen (329,138) at offset 133 (the same +offsetX stage
///              translation MoeLuoYu's wide patch uses: car at mX+196, background at mX-PAD).
///              This keeps the PREV/NEXT disabled tail-light textures (drawn at the original
///              button rects) exactly on the wide car's tail lights; the r137 bottom-right anchor
///              (278,105) made them appear as a second staggered pair of tail lights (r142).
///   closed   : store_carclosed.png over the open car (the pack's closed art is an overlay, not a
///              full car); night closed = store_car_night + store_carclosed + store_carclosed_night;
///   open     : store_car(_night).png already contains the raised hatch, so no 4:3 HatchbackOpen
///              overlay is drawn in wide mode.
/// These anchors are a deliberate layout inferred from the wide art itself: the widescreen zip
/// has no Store code/coordinates (its exe differs from the CN 1.0.0.1051 exe in only two small
/// non-Store code sites). 4:3 keeps the original 800x600 draw calls byte-for-byte.
/// </summary>
public partial class StoreScreenOverlay
{
    public bool IsWideStore { get; private set; }
    /// <summary>Half of the extra visible width on each side (133.333 at 1066.667x600).</summary>
    public float WideOffsetX => _wideOffsetX;
    public string WideArtKind => IsWideStore ? WidescreenArt.StoreWideKind : "original_800x600";
    public Rect2 VisibleStoreRect => new(-_wideOffsetX, 0f, StoreScreenWidth + 2f * _wideOffsetX, StoreScreenHeight);
    /// <summary>Wide car top-left in the overlay's local (content-root) coordinates = the original
    /// StoreScreen::Draw car anchor (196,138). r142: follows the 800 stage (+offsetX) exactly as
    /// the original StoreScreen graphics translation does, so the PREV/NEXT buttons (and their
    /// red "disabled" tail-light textures, which the original paints onto the car's tail lights)
    /// and every other original-coordinate chrome/item stay aligned with the wide hatchback.</summary>
    public Vector2 WideCarPosition => new(196f, 138f);
    /// <summary>Wide car top-left in screen/logical-viewport coordinates @1066x600.</summary>
    public Vector2 WideCarScreenPosition => WideCarPosition + new Vector2(_wideOffsetX, 0f);
    internal Rect2 WideCarLastDrawRect { get; private set; }
    internal Rect2 WideBackdropLastDrawRect { get; private set; }

    private float _wideOffsetX;
    private Texture2D? _texWideBackground;
    private Texture2D? _texWideBackgroundNight;
    private Texture2D? _texWideCar;
    private Texture2D? _texWideCarNight;
    private Texture2D? _texWideCarClosed;
    private Texture2D? _texWideCarClosedNight;
    private StoreWideLeftBand? _wideLeftBand;

    /// <summary>Called from _Ready once the overlay is inside the menu / level content root.</summary>
    private void TrySetupWide()
    {
        IsWideStore = false;
        _wideOffsetX = 0f;
        if (!WidescreenArt.IsActive(this))
            return;
        var visible = WidescreenLayout.VisibleSize(this);
        var offset = WidescreenLayout.ContentOffset(visible).X;
        if (offset <= 0.01f)
            return;
        // v1.0.1: IsWideViewport now also covers 16:10/4:3 screens (visible 800..1066.667 wide,
        // 1066 art side-cropped). The wide store overlay draws its 1066 textures into a
        // VisibleStoreRect sized 800+2*offset, which would squeeze art on those narrower
        // screens; keep it for the full 1066/1066.667 viewport only and let the original
        // 800x600 store stay centered on pure black instead (no stretch).
        if (visible.X < WidescreenArt.WideWidth - 0.5f)
            return;
        var day = WidescreenArt.StoreBackground(false);
        var night = WidescreenArt.StoreBackground(true);
        var car = WidescreenArt.StoreCarDay();
        var carNight = WidescreenArt.StoreCarNight();
        var closed = WidescreenArt.StoreCarClosedDay();
        var closedNight = WidescreenArt.StoreCarClosedNight();
        if (day == null || night == null || car == null || carNight == null || closed == null || closedNight == null)
        {
            GD.PushWarning("SHOP wide store assets missing in assets_local/generated/widescreen_16x9/store; " +
                           "keeping the original 800x600 store (install the r137 wide store overlay)");
            return;
        }
        _texWideBackground = day; _texWideBackgroundNight = night;
        _texWideCar = car; _texWideCarNight = carNight; _texWideCarClosed = closed; _texWideCarClosedNight = closedNight;
        _wideOffsetX = offset;
        IsWideStore = true;
        // Cover the right band with real input; the left band is covered by StoreWideLeftBand
        // because a Control's hit rect cannot start at a negative local x while Position stays 0.
        Size = new Vector2(StoreScreenWidth + offset, StoreScreenHeight);
        _wideLeftBand = new StoreWideLeftBand
        {
            Name = "WideLeftBand", Position = new Vector2(-offset, 0f), Size = new Vector2(offset, StoreScreenHeight),
            MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand, ZIndex = 1, OwnerStore = this,
        };
        AddChild(_wideLeftBand);
        GD.Print($"SHOP wide store active art={WidescreenArt.StoreWideKind} visible={visible.X:0.###}x{visible.Y:0.###} offsetX={offset:0.###} " +
                 $"size={Size.X:0.###}x{Size.Y:0.###} carLocal={WideCarPosition.X:0.###},{WideCarPosition.Y:0.###} " +
                 $"carScreen={WideCarScreenPosition.X:0.###},{WideCarScreenPosition.Y:0.###} bgDay={day.GetWidth()}x{day.GetHeight()} car={car.GetWidth()}x{car.GetHeight()}");
    }

    private void DrawWideStoreBackground(CanvasItem canvas)
    {
        var background = Night ? _texWideBackgroundNight : _texWideBackground;
        var rect = VisibleStoreRect;
        WideBackdropLastDrawRect = rect;
        if (background != null)
            canvas.DrawTextureRect(background, rect, false, Colors.White);
        else
            canvas.DrawRect(rect, new Color(0.24f, 0.45f, 0.55f));
    }

    /// <summary>Wide hatchback: open = one full car sprite; closed = open body + the pack's hatch/glass overlays.</summary>
    private bool DrawWideCar(CanvasItem canvas)
    {
        WideCarLastDrawRect = default;
        if (!IsWideStore)
            return false;
        var anchor = WideCarPosition;
        var open = _hatchTicks == 0 && _hatchOpen;
        if (open)
        {
            var texture = Night ? _texWideCarNight : _texWideCar;
            if (texture != null)
            {
                canvas.DrawTexture(texture, anchor, Colors.White);
                WideCarLastDrawRect = new Rect2(anchor, new Vector2(WidescreenArt.StoreWideCarWidth, WidescreenArt.StoreWideCarHeight));
            }
            return true;
        }
        var baseCar = Night ? _texWideCarNight : _texWideCar;
        var closed = _texWideCarClosed;
        var closedNight = Night ? _texWideCarClosedNight : null;
        if (baseCar != null)
            canvas.DrawTexture(baseCar, anchor, Colors.White);
        if (closed != null)
            canvas.DrawTexture(closed, anchor, Colors.White);
        if (closedNight != null)
            canvas.DrawTexture(closedNight, anchor, Colors.White);
        WideCarLastDrawRect = new Rect2(anchor, new Vector2(WidescreenArt.StoreWideCarWidth, WidescreenArt.StoreWideCarHeight));
        return true;
    }
}