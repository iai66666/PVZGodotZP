using System;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>
/// r116: Godot port of the original pool water effect
/// (PvZ-Portable src/Lawn/System/PoolEffect.cpp: PoolEffect::PoolEffectDraw /
/// UpdateWaterEffect / BilinearLookupFixedPoint; original 1.0.0.1051 behaviour).
/// Draws three 15x5 triangle grids at the ORIGINAL stage coordinates:
///   layer 0: pool_base.jpg      warped water base      (35 + i*48, 279 + i*31.8)
///   layer 1: pool_shading.jpg   warped shading layer
///   layer 2: 128x64 RGBA caustic generated each tick from pool_caustic_effect.jpg
///            (45 + i*704/15, 288 + i*30).
/// r123: LevelScene.DrawStage paints the clamped base+shading pair immediately after the
/// background/sod (DrawBaseAndShading), and its separate PoolCausticLayer paints the
/// Repeat-enabled caustic (DrawCaustic) at the same z0 before all actors/mower layers
/// (original Board::DrawBackdrop -> mPoolEffect->PoolEffectDraw / PoolEffect.cpp:50,269-276).
/// </summary>
public sealed class PoolWaterEffect
{
    public const int CellsX = 15;
    public const int CellsY = 5;
    public const int CausticWidth = 128;
    public const int CausticHeight = 64;
    public const int PoolPhasePeriod = 316800;

    private static readonly int[] IndexOffsetX = { 0, 0, 1, 0, 1, 1 };
    private static readonly int[] IndexOffsetY = { 0, 1, 1, 0, 1, 0 };

    private readonly Texture2D? _base;
    private readonly Texture2D? _shading;
    // r141: original PoolEffect::PoolEffectDraw(g, StageIsNight()) selects the *_NIGHT
    // textures and the 0x30 caustic vertex alpha on a StageIsNight stage (fog).
    private readonly Texture2D? _baseNight;
    private readonly Texture2D? _shadingNight;
    private readonly byte[] _grayscale = new byte[256 * 256];
    private bool _hasCausticSource;
    private ImageTexture? _causticTexture;
    private Image? _causticImage;
    private byte[]? _causticBytes;
    private int _causticCounter = -1;
    // r123: wave offsets are shared by the clamp-sampled base/shading layer and the
    // repeat-sampled caustic layer, which now live on separate CanvasItems.
    private int _waveCounter = -1;
    // r130: the wave tables are refilled in place (no per-tick float[] allocations).
    private readonly float[,,] _waveOffsetsU = new float[3, 16, 6];
    private readonly float[,,] _waveOffsetsV = new float[3, 16, 6];
    private readonly float[,] _waveRowsU = new float[3, 6];
    private readonly float[,] _waveColumnsV = new float[3, 16];

    // r130: batched triangle submission scratch, reused by all three layers. The 15x5 cell
    // grid has 16x6 shared corner vertices (identical position/uv/colour for every triangle
    // that touches a corner, exactly the values the old per-triangle DrawPolygon calls used),
    // so one indexed RenderServer triangle-array command replaces up to 150 DrawPolygon calls.
    private const int GridStride = CellsX + 1;
    private const int GridVertexCount = (CellsX + 1) * (CellsY + 1);
    private const int MaxTriangleIndexCount = CellsX * CellsY * 2 * 3;
    private readonly Vector2[] _batchPoints = new Vector2[GridVertexCount];
    private readonly Vector2[] _batchUvs = new Vector2[GridVertexCount];
    private readonly Color[] _batchColors = new Color[GridVertexCount];
    private readonly int[] _batchIndices = new int[MaxTriangleIndexCount];

    public PoolWaterEffect(LevelAssets assets)
    {
        // r118: the original IMAGE_POOL_BASE / IMAGE_POOL_SHADING are 32-bit images whose
        // RGB comes from the .jpg and whose ALPHA comes from the paired underscore mask
        // (pool_base_.png / pool_shading_.jpg, PopCap's <name> + <name>_ alpha convention).
        // r116 drew the raw .jpg as opaque textures: the opaque blue shading layer covered
        // the whole base layer, so the water was a flat blue rectangle without the
        // original caustic/light patterns. Compose the RGBA pair exactly like the original
        // resource loader does (RGB * alpha mask); without the masks the flat fallback is
        // kept and a warning is printed so a partial overlay install cannot silently pass.
        _base = ComposeWithAlphaMask(assets, "pool_base.jpg", "pool_base_.png");
        _shading = ComposeWithAlphaMask(assets, "pool_shading.jpg", "pool_shading_.jpg");
        _baseNight = ComposeWithAlphaMask(assets, "pool_base_night.jpg", "pool_base_.png");
        _shadingNight = ComposeWithAlphaMask(assets, "pool_shading_night.jpg", "pool_shading_.jpg");
        if (_base != null && _shading != null)
            GD.Print("LEVEL pool water alpha masks composed: pool_base.jpg+pool_base_.png, pool_shading.jpg+pool_shading_.jpg");
        var caustic = assets.Texture("pool_caustic_effect.jpg");
        if (caustic != null)
        {
            var image = caustic.GetImage();
            if (image != null)
            {
                if (image.IsCompressed())
                    image.Decompress();
                if (image.GetFormat() != Image.Format.Rgb8)
                    image.Convert(Image.Format.Rgb8);
                var bytes = image.GetData();
                if (bytes.Length >= 256 * 256 * 3)
                {
                    for (var i = 0; i < 256 * 256; i++)
                        _grayscale[i] = bytes[i * 3]; // grayscale jpg: R == G == B
                    _hasCausticSource = true;
                }
            }
        }
        Ready = _base != null && _shading != null && _hasCausticSource;
        if (Ready)
            GD.Print($"LEVEL pool water ready base={_base!.GetWidth()}x{_base.GetHeight()} " +
                     $"shading={_shading!.GetWidth()}x{_shading.GetHeight()} causticSource=256x256->128x64");
        else
            GD.PrintErr("LEVEL pool water missing pool_base/pool_shading/pool_caustic_effect; water layer disabled");
    }

    /// <summary>r118: PopCap image pair loader. The original texture has the .jpg RGB and the
    /// paired underscore file as its alpha channel (luminance). Godot imported the .jpg as
    /// opaque, which made IMAGE_POOL_SHADING a solid blue cover. Compose RGBA8 once.</summary>
    private static ImageTexture? ComposeWithAlphaMask(LevelAssets assets, string rgbName, string alphaName)
    {
        var rgbTexture = assets.Texture(rgbName);
        if (rgbTexture == null)
            return null;
        var alphaTexture = assets.Texture(alphaName);
        var rgbImage = rgbTexture.GetImage();
        if (rgbImage == null)
            return ImageTexture.CreateFromImage(rgbTexture.GetImage()!);
        if (rgbImage.IsCompressed())
            rgbImage.Decompress();
        if (rgbImage.GetFormat() != Image.Format.Rgb8)
            rgbImage.Convert(Image.Format.Rgb8);
        if (alphaTexture == null)
        {
            GD.PushWarning($"pool water: alpha mask '{alphaName}' missing; '{rgbName}' stays opaque (flat water)");
            return ImageTexture.CreateFromImage(rgbImage);
        }
        var alphaImage = alphaTexture.GetImage();
        if (alphaImage == null)
            return ImageTexture.CreateFromImage(rgbImage);
        if (alphaImage.IsCompressed())
            alphaImage.Decompress();
        if (alphaImage.GetFormat() != Image.Format.Rgb8)
            alphaImage.Convert(Image.Format.Rgb8);
        var width = rgbImage.GetWidth();
        var height = rgbImage.GetHeight();
        if (alphaImage.GetWidth() != width || alphaImage.GetHeight() != height)
        {
            GD.PushWarning($"pool water: alpha mask '{alphaName}' size {alphaImage.GetWidth()}x{alphaImage.GetHeight()} != {width}x{height}");
            return ImageTexture.CreateFromImage(rgbImage);
        }
        var rgb = rgbImage.GetData();
        var alpha = alphaImage.GetData();
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            rgba[i * 4 + 0] = rgb[i * 3 + 0];
            rgba[i * 4 + 1] = rgb[i * 3 + 1];
            rgba[i * 4 + 2] = rgb[i * 3 + 2];
            // The mask files are neutral gray; Sexy uses the red/luminance channel as alpha.
            rgba[i * 4 + 3] = alpha[i * 3 + 0];
        }
        var composed = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(composed);
    }

    public bool Ready { get; }
    /// <summary>r141: StageIsNight (fog) pool textures loaded (pool_base_night/pool_shading_night).</summary>
    public bool NightReady => _baseNight != null && _shadingNight != null;
    /// <summary>r141: isNight argument of the latest Draw/DrawBaseAndShading/DrawCaustic call.</summary>
    public bool LastDrawNight { get; private set; }
    public int FramesDrawn { get; private set; }
    public int CausticUploads { get; private set; }
    public int LastCounter { get; private set; } = -1;
    public int LastDrawnTriangles { get; private set; }

    /// <summary>r119: the viewport clip used for this frame's per-vertex alpha, in the same
    /// content-root local coordinates as the mesh vertices. 4:3 = (0,0,800,600);
    /// 16:9 = (-O,0,800+2O,600), the actual visible span.</summary>
    public Rect2 LastClipRect { get; private set; }

    /// <summary>Legacy/probe single-CanvasItem convenience: one frame of the original three-layer
    /// mesh (draw base, shading, caustic on the supplied item). LevelScene production uses
    /// DrawBaseAndShading on the Disabled stage item and DrawCaustic on the Enabled caustic item.
    /// cameraX is the stage camera
    /// (background is drawn at offsetX - camera, actors at -camera), so the fixed original
    /// stage coordinates shift by -camera as well. visibleClip is the real viewport rect in
    /// content-root local coordinates (g->mClipRect in PoolEffect.cpp:227/252), NOT the old
    /// 800x600 content width: during the 16:9 intro/chooser preview pan the water moves into
    /// the extra visible columns [-O,800+O], and culling those vertices to 0 produced a white
    /// pool placeholder there.</summary>
    public void Draw(CanvasItem canvas, int poolCounter, float cameraX, Rect2 visibleClip, bool isNight = false)
    {
        if (!Ready)
            return;
        if (poolCounter < 0)
            poolCounter = 0;
        LastCounter = poolCounter;
        LastClipRect = visibleClip;
        DrawBaseAndShading(canvas, poolCounter, cameraX, visibleClip, isNight);
        DrawCaustic(canvas, poolCounter, cameraX, visibleClip, isNight);
    }

    /// <summary>r123: original IMAGE_POOL_BASE / IMAGE_POOL_SHADING are CLAMP_TO_EDGE
    /// sampler inputs. Only mCausticImage carries RenderImageFlag_Repeat (PoolEffect.cpp:50);
    /// GLInterface.cpp:559 selects GL_CLAMP_TO_EDGE for every other image and :1659 keeps
    /// their UVs clamped to the half-texel inset. Godot's CanvasItem.texture_repeat is
    /// per-CanvasItem, not per-texture, so these two layers must never share the caustic
    /// item's Enabled setting: with repeat on, the bilinear fetch at the top edge v=0 wraps
    /// to the bottom texel row, whose non-zero alpha paints a thin seam along the pool rim.
    /// The stage layer calls this method and stays Disabled (clamped).</summary>
    public void DrawBaseAndShading(CanvasItem canvas, int poolCounter, float cameraX, Rect2 visibleClip, bool isNight = false)
    {
        if (!Ready)
            return;
        if (poolCounter < 0)
            poolCounter = 0;
        LastCounter = poolCounter;
        LastClipRect = visibleClip;
        LastDrawNight = isNight;
        EnsureWaveOffsets(poolCounter);
        // PoolEffect.cpp 262-271: StageIsNight -> IMAGE_POOL_BASE_NIGHT / IMAGE_POOL_SHADING_NIGHT.
        var baseTexture = isNight && _baseNight != null ? _baseNight : _base!;
        var shadingTexture = isNight && _shadingNight != null ? _shadingNight : _shading!;
        DrawMesh(canvas, baseTexture, 0, cameraX, visibleClip);
        DrawMesh(canvas, shadingTexture, 1, cameraX, visibleClip);
    }

    /// <summary>r123: mCausticImage is the only pool texture with RenderImageFlag_Repeat
    /// (PoolEffect.cpp:50), so it alone is drawn by the dedicated Repeat-enabled layer
    /// directly above StageLayer. Everything else is bit-identical to the old Draw order.
    /// FramesDrawn/LastDrawnTriangles remain the end-of-frame counters of the full port.</summary>
    public void DrawCaustic(CanvasItem canvas, int poolCounter, float cameraX, Rect2 visibleClip, bool isNight = false)
    {
        if (!Ready)
            return;
        if (poolCounter < 0)
            poolCounter = 0;
        LastCounter = poolCounter;
        LastClipRect = visibleClip;
        LastDrawNight = isNight;
        EnsureWaveOffsets(poolCounter);
        EnsureCaustic(poolCounter);
        if (_causticTexture != null)
            DrawMesh(canvas, _causticTexture, 2, cameraX, visibleClip, isNight);
        FramesDrawn++;
    }

    private void EnsureWaveOffsets(int poolCounter)
    {
        if (_waveCounter == poolCounter)
            return;
        var phase = (poolCounter % PoolPhasePeriod) * MathF.PI;
        var waveTime1 = phase / 800f;
        var waveTime2 = phase / 150f;
        var waveTime3 = phase / 900f;
        var waveTime4 = phase / 800f;
        var waveTime5 = phase / 110f;

        // r130: reuse the scratch tables; the expressions below are unchanged, so every
        // stored float is bit-for-bit what the previous per-tick allocations produced.
        var waveU = _waveRowsU;
        var waveV = _waveColumnsV;
        for (var y = 1; y < 5; y++)
        {
            var yPhase = y * 3f * 2f * MathF.PI / 5f;
            waveU[0, y] = MathF.Sin(yPhase + waveTime2) * 0.002f + MathF.Sin(yPhase + waveTime1) * 0.005f;
            waveU[1, y] = MathF.Sin(yPhase * 0.2f + waveTime2) * 0.015f + MathF.Sin(yPhase * 0.2f + waveTime1) * 0.012f;
            waveU[2, y] = MathF.Sin(yPhase + waveTime1 * 1.5f) * 0.004f + MathF.Sin(yPhase + waveTime2 * 1.5f) * 0.005f;
        }
        for (var x = 1; x < 15; x++)
        {
            var xPhase = x * 3f * 2f * MathF.PI / 15f;
            waveV[0, x] = MathF.Sin(xPhase + waveTime5) * 0.01f + MathF.Sin(xPhase + waveTime3) * 0.015f + MathF.Sin(xPhase + waveTime4) * 0.005f;
            waveV[1, x] = MathF.Sin(xPhase * 0.2f + waveTime5) * 0.005f + MathF.Sin(xPhase * 0.2f + waveTime3) * 0.015f + MathF.Sin(xPhase * 0.2f + waveTime4) * 0.02f;
            waveV[2, x] = MathF.Sin(xPhase * 4f + waveTime5 * 2.5f) * 0.005f + MathF.Sin(xPhase * 2f + waveTime3 * 2.5f) * 0.04f + MathF.Sin(xPhase * 3f + waveTime4 * 2.5f) * 0.02f;
        }

        // aOffsetArray[layer][x][y][u/v]
        var offU = _waveOffsetsU;
        var offV = _waveOffsetsV;
        for (var x = 0; x <= 15; x++)
        {
            for (var y = 0; y <= 5; y++)
            {
                offU[2, x, y] = x / 15f;
                offV[2, x, y] = y / 5f;
                if (x != 0 && x != 15 && y != 0 && y != 5)
                {
                    offU[0, x, y] = waveU[0, y];
                    offV[0, x, y] = waveV[0, x];
                    offU[1, x, y] = waveU[1, y];
                    offV[1, x, y] = waveV[1, x];
                    offU[2, x, y] += waveU[2, y];
                    offV[2, x, y] += waveV[2, x];
                }
                // The edges keep zero for layers 0/1 (never written) and their base uv for layer 2.
            }
        }
        _waveCounter = poolCounter;
    }

    /// <summary>r130: submit one whole layer as a single indexed triangle-array canvas command.
    /// Same per-vertex position/UV/colour and the same triangle order as the old loop of
    /// DrawPolygon calls (each of which became its own Item::CommandPolygon); the engine's
    /// CanvasItemAddTriangleArray ends in that very same command type, so blending, texture
    /// clamp/repeat (per-CanvasItem state), z order and clip alpha are untouched.</summary>
    private void DrawMesh(CanvasItem canvas, Texture2D texture, int layer, float cameraX, Rect2 visibleClip, bool isNight = false)
    {
        const float gridSquareX = 720f / 15f;
        const float gridSquareY = 159f / 5f;
        var points = _batchPoints;
        var uvs = _batchUvs;
        var colors = _batchColors;
        var offU = _waveOffsetsU;
        var offV = _waveOffsetsV;

        for (var iy = 0; iy <= CellsY; iy++)
        {
            var row = iy * GridStride;
            for (var ix = 0; ix <= CellsX; ix++)
            {
                float px;
                float py;
                if (layer == 2)
                {
                    px = (704f / 15f) * ix + 45f - cameraX;
                    py = 30f * iy + 288f;
                }
                else
                {
                    px = ix * gridSquareX + 35f - cameraX;
                    py = iy * gridSquareY + 279f;
                }
                var v = row + ix;
                points[v] = new Vector2(px, py);
                uvs[v] = new Vector2(offU[layer, ix, iy] + ix / 15f, offV[layer, ix, iy] + iy / 5f);
                float alpha;
                // PoolEffect.cpp:227/252 tests g->mClipRect in the actual (untransformed)
                // viewport. px/py here are in content-root local coordinates after the
                // -camera shift, so the equivalent clip is the real visible span. A literal
                // 0..800 check is the 4:3 reference frame and wrongly zeros the alpha of every
                // water vertex that pans into the 16:9 extra columns.
                var inside = px >= visibleClip.Position.X && px < visibleClip.End.X &&
                             py >= visibleClip.Position.Y && py < visibleClip.End.Y;
                if (!inside)
                    alpha = 0f;
                else if (layer != 2)
                    alpha = 1f;
                else if (ix == 0 || ix == 15 || iy == 0)
                    alpha = 0x20 / 255f;
                else if (isNight)
                    alpha = 0x30 / 255f; // PoolEffect.cpp 235-238: night caustic alpha 0x30
                else
                    alpha = ix <= 7 ? 0xC0 / 255f : 0x80 / 255f;
                colors[v] = new Color(1f, 1f, 1f, alpha);
            }
        }

        var indices = _batchIndices;
        var indexCount = 0;
        for (var x = 0; x < CellsX; x++)
        {
            for (var y = 0; y < CellsY; y++)
            {
                for (var tri = 0; tri < 2; tri++)
                {
                    var vi = tri * 3;
                    var i0 = (y + IndexOffsetY[vi]) * GridStride + x + IndexOffsetX[vi];
                    var i1 = (y + IndexOffsetY[vi + 1]) * GridStride + x + IndexOffsetX[vi + 1];
                    var i2 = (y + IndexOffsetY[vi + 2]) * GridStride + x + IndexOffsetX[vi + 2];
                    if (colors[i0].A <= 0f && colors[i1].A <= 0f && colors[i2].A <= 0f)
                        continue;
                    indices[indexCount++] = i0;
                    indices[indexCount++] = i1;
                    indices[indexCount++] = i2;
                }
            }
        }
        var triangles = indexCount / 3;
        if (triangles > 0)
        {
            RenderingServer.CanvasItemAddTriangleArray(
                canvas.GetCanvasItem(),
                new ReadOnlySpan<int>(indices, 0, indexCount),
                new ReadOnlySpan<Vector2>(points, 0, GridVertexCount),
                new ReadOnlySpan<Color>(colors, 0, GridVertexCount),
                new ReadOnlySpan<Vector2>(uvs, 0, GridVertexCount),
                ReadOnlySpan<int>.Empty,
                ReadOnlySpan<float>.Empty,
                texture.GetRid(),
                triangles);
        }
        if (layer == 2)
            LastDrawnTriangles = triangles;
    }

    private void EnsureCaustic(int counter)
    {
        if (counter == _causticCounter && _causticTexture != null)
            return;
        _causticBytes ??= new byte[CausticWidth * CausticHeight * 4];
        ComputeCaustic(counter, _causticBytes);
        // r130: refill one persistent Image (Image.SetData replaces its pixel buffer) instead
        // of constructing a new Image object every tick. The 128x64 RGBA8 bytes and the
        // ImageTexture.Update call (upload / animation freeze keyed on _causticCounter) are
        // unchanged.
        _causticImage ??= Image.CreateFromData(CausticWidth, CausticHeight, false, Image.Format.Rgba8, _causticBytes);
        _causticImage.SetData(CausticWidth, CausticHeight, false, Image.Format.Rgba8, _causticBytes);
        if (_causticTexture == null)
            _causticTexture = ImageTexture.CreateFromImage(_causticImage);
        else
            _causticTexture.Update(_causticImage);
        _causticCounter = counter;
        CausticUploads++;
    }

    /// <summary>PoolEffect::UpdateWaterEffect: fixed point bilinear caustic + alpha curve.
    /// Output is opaque white RGB with alpha = alpha/3; the caustic mesh vertex alpha then
    /// modulates it (0x20 / 0x80 / 0xC0).</summary>
    private void ComputeCaustic(int counter, byte[] dst)
    {
        unchecked
        {
            uint aTimePool0 = (uint)counter << 16;
            uint aTimePool1 = ((uint)(counter & 65535) + 1u) << 16;
            uint aTimePool1Over6 = aTimePool1 / 6;
            uint aTimePool0Over8 = aTimePool0 / 8;
            uint aTimePool0Over10 = aTimePool0 / 10;
            var idx = 0;
            for (var y = 0; y < CausticHeight; y++)
            {
                uint timeV1 = (uint)(256 - y) << 17;
                uint timeV0 = (uint)y << 17;
                for (var x = 0; x < CausticWidth; x++)
                {
                    uint timeU = (uint)x << 17;
                    var a1 = (int)BilinearLookupFixedPoint(timeU - aTimePool1Over6, timeV1 + aTimePool0Over8);
                    var a0 = (int)BilinearLookupFixedPoint(timeU + aTimePool0Over10, timeV0);
                    var a = (a0 + a1) / 2;
                    int alpha;
                    if (a >= 160)
                        alpha = 255 - 2 * (a - 160);
                    else if (a >= 128)
                        alpha = 5 * (a - 128);
                    else
                        alpha = 0;
                    dst[idx++] = 255;
                    dst[idx++] = 255;
                    dst[idx++] = 255;
                    dst[idx++] = (byte)(alpha / 3);
                }
            }
        }
    }

    private uint BilinearLookupFixedPoint(uint u, uint v)
    {
        unchecked
        {
            uint timeU = u & 0xFFFF0000;
            uint timeV = v & 0xFFFF0000;
            uint factorU1 = ((u - timeU) & 0x0000FFFE) + 1;
            uint factorV1 = ((v - timeV) & 0x0000FFFE) + 1;
            uint factorU0 = 65536 - factorU1;
            uint factorV0 = 65536 - factorV1;
            uint indexU0 = (timeU >> 16) % 256;
            uint indexU1 = ((timeU >> 16) + 1) % 256;
            uint indexV0 = (timeV >> 16) % 256;
            uint indexV1 = ((timeV >> 16) + 1) % 256;
            return
                ((((factorU0 * factorV1) / 65536) * _grayscale[indexV1 * 256 + indexU0]) / 65536) +
                ((((factorU1 * factorV1) / 65536) * _grayscale[indexV1 * 256 + indexU1]) / 65536) +
                ((((factorU0 * factorV0) / 65536) * _grayscale[indexV0 * 256 + indexU0]) / 65536) +
                ((((factorU1 * factorV0) / 65536) * _grayscale[indexV0 * 256 + indexU1]) / 65536);
        }
    }
}
