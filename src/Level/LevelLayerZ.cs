using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// r120: single authority for the LevelScene CanvasItem ZIndex stack around the board/UI seam.
///
/// Original (PvZ-Portable Lawn/Board.cpp): Board::DrawGameObjects builds ONE render list and sorts
/// it by MakeRenderOrder(layer,row,offset) = row*10000 + layer + offset (Board.cpp:477-483).
/// The highest row items are the RENDER_LAYER_PARTICLE / TOP additions of row 5: DoFwoosh
/// (REANIM_JALAPENO_FIRE, Board.cpp:9283-9294) and the fireball impact both use row*10+8 in
/// this port; the original render order of both is 307000 + row*10000 + 1. Boss parts
/// (RENDER_LAYER_BOSS 304000 + row*10000 + 2/3, Board.cpp:5996-6011), Zomboni attachments and
/// all pool additions stay inside the same row band. The ONE RENDER_ITEM_TOP_UI item is at
/// MakeRenderOrder(RENDER_LAYER_UI_TOP = 700000, 0, 0) (Board.cpp:6339) and draws DrawUITop
/// (Board.cpp:7453-7470: DrawProgressMeter + DrawLevel + advice + cursor + tooltip), so no row
/// item can ever cover the flag meter or the level label.
///
/// Godot CanvasItem.ZIndex is limited to [-4096, 4096], so the port compresses each original
/// row band to 10 indices under EntityRoot: row items use [row*10-3, row*10+8]. With
/// BoardGeometry.MaxRows == 6 the top row is 5 and the highest board item is
///   EntityRoot(5) + 5*10 + 8 = 63.   (LevelLayerZ.HighestBoardZ)
/// Source RENDER_LAYER_TOP - 1 (CursorPreview) is above every board item and below UI top:
///   HighestBoardZ + 1 = 64.
/// The complete UI-top / above-UI / screen-fade stack starts at
///   TopUi = HighestBoardZ + 2 = 65  (highest board z + 1 after the preview band).
/// Every former root-level z 50..72 is now expressed as TopUi + (old - 50), so the relative
/// order of HUD, suns, tooltip, Dave, overlay, award layers, cursor, lose cutscene and pause
/// dialogs is unchanged. Do not hand-write absolute z values for these layers again.
/// </summary>
public static class LevelLayerZ
{
    public const int RowStride = RowBandZ.Stride;
    public const int EntityRoot = 5;
    // R60: R58 needed negative local slots down to Ice -14 for row0. The root-level opaque
    // StageLayer used to be at z0, so row0 board items at effective 5-14=-9.. were painted
    // behind it. Keep EntityRoot/row bands unchanged (all relative chains and existing probes)
    // and lower the background stack below the lowest board layer: -20 < -19 < -9.
    public const int Stage = -20;
    public const int PoolCaustic = -19;
    public const int LowestBoardZ = EntityRoot + RowBandZ.IceOffset;
    public const int TopRow = BoardGeometry.MaxRows - 1;

    /// <summary>Highest per-row offset used by any board node: FuseExplosion fwooshZOffset = 8
    /// (actors.json, REANIM_JALAPENO_FIRE) and the fireball impact row*10+8
    /// (LevelRuntime.World3R118). Zombies are +1 (limb/armor drops +1 -> +2), mowers +2, ice
    /// splash/grave-rise +3, stage particles +4, ash corpse +1 — all inside this bound.</summary>
    public const int HighestRowOffset = RowBandZ.HighestRowOffset;

    /// <summary>Effective z of the highest possible board item (row 5, +85). 590.</summary>
    public const int HighestBoardZ = EntityRoot + TopRow * RowStride + HighestRowOffset;
    /// <summary>R17-M01/M02 strict seam:
    /// HighestBoardZ590 &lt; TopParticle591 == CursorPreview591 &lt; Fog/Storm593 &lt; AboveFog594 &lt; TopUi/Hud595.
    /// CursorPreview is source GameObject default TOP(400000) — same compressed tie591, with
    /// PlantPreviewLayer added before EntityRoot (earlier sibling; TOP particles draw later).
    /// Fog/Storm have their own integer593 strictly above TOP (R16-V02 preserved).
    /// AboveFog594 is source RENDER_LAYER_FOG+1=500001 (Plantern lantern_shine), above Fog but
    /// below UI top.</summary>
    public const int TopParticle = HighestBoardZ + 1;
    /// <summary>Cursor preview: same layer/z as TOP, earlier tree sibling than EntityRoot.</summary>
    public const int CursorPreview = TopParticle;
    /// <summary>v1.0.10 Board.cpp 6248-6254 / Plant::DrawMagnetItemsOnTop: magnet item sprites that are
    /// drawn on top use MakeRenderOrder(RENDER_LAYER_TOP, 0, -1) i.e. TOP−1. In this compressed
    /// stack that is TopParticle−1 == HighestBoardZ; it is still above every plant/zombie band
    /// (highest plant/zombie/health/fwoosh is 589) and below CursorPreview/Fog/HUD.</summary>
    public const int MagnetItemsOnTop = TopParticle - 1;
    /// <summary>RENDER_LAYER_FOG / storm: strictly above TOP particles/preview, below AboveFog/UI.</summary>
    public const int Fog = TopParticle + 2;
    /// <summary>R17-M01: RENDER_LAYER_FOG+1 (500001 Plantern shine), strictly above Fog.</summary>
    public const int AboveFog = Fog + 1;
    /// <summary>RENDER_LAYER_UI_TOP: first index above board, TOP/preview, Fog/Storm and AboveFog bands.</summary>
    public const int TopUi = AboveFog + 1;
    /// <summary>Children of EntityRoot/EntityLayer use this local z to reach effective TopParticle591;
    /// Actor top particles use ZAsRelative=false at the root-level TopParticle value.</summary>
    public const int TopParticleLocal = TopParticle - EntityRoot;

    // ---- root-level layers; each = TopUi + (former absolute z - 50) ----
    public const int Hud = TopUi;                    // was 50
    public const int WaveWarning = TopUi;            // was 50; same band, later tree sibling
    public const int Tooltip = TopUi + 8;            // was 58
    public const int Dave = TopUi + 9;               // was 59
    public const int Overlay = TopUi + 10;           // was 60
    public const int AwardRays = TopUi + 11;         // was 61
    public const int Award = TopUi + 12;             // was 62
    public const int AwardStars = TopUi + 13;        // was 63
    public const int AwardFade = TopUi + 13;         // was 63
    public const int FinalWaveBanner = TopUi + 13;   // was 63
    public const int AwardScreen = TopUi + 14;       // was 64
    public const int AwardScreenPlant = TopUi + 14;  // was 64
    public const int AwardButtonGlow = TopUi + 15;   // was 65
    public const int PlantCursor = TopUi + 15;       // was 65
    public const int HammerCursor = TopUi + 15;      // was 65
    public const int WhackPow = TopUi + 16;          // was 66
    public const int AwardScreenFade = TopUi + 16;   // was 66
    public const int CutsceneDark = TopUi + 16;      // was 66
    public const int ZombiesWon = TopUi + 17;        // was 67
    public const int GameOver = TopUi + 18;          // was 68
    public const int ExplosionFlash = TopUi + 19;    // was 69
    public const int Pause = TopUi + 20;             // was 70
    public const int PauseZombie = TopUi + 21;       // was 71
    public const int PauseText = TopUi + 22;         // was 72

    // ---- EntityRoot-relative layers ----
    /// <summary>PunctuationLayer holds suns / coins / money. User rule (r72): the seed bank stays
    /// behind suns — so it keeps its old +7 index above the HUD band and stays below Tooltip
    /// (effective TopUi + 7 = 72, previously 57 vs tooltip 58).</summary>
    public const int PunctuationRelative = TopUi + 7 - EntityRoot;
}
