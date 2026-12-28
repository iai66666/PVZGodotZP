using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// One fully resolved transform for one track at one timeline frame.
/// Missing JSON fields have already been forward-filled by the loader.
/// </summary>
public sealed class ReanimFrame
{
    public float X;
    public float Y;
    public float Kx;
    public float Ky;
    public float Sx = 1f;
    public float Sy = 1f;
    public float F;
    public float A = 1f;
    public string? Image;
    /// <summary>v1.0.16: 1051 ReanimatorTransform.mText (credits MV lyric/name tracks).
    /// Forward-filled per track exactly like mText (empty keeps the previous text).</summary>
    public string? Text;
    /// <summary>v1.0.16: 1051 font symbol (FONT_BRIANNETOD32 / FONT_BRIANNETOD32BLACK ...).</summary>
    public string? Font;
}

public sealed class ReanimTrack
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public ReanimFrame[] Frames { get; init; } = Array.Empty<ReanimFrame>();

    public bool IsAnimationMarker => Name.StartsWith("anim_", StringComparison.OrdinalIgnoreCase);
}

public sealed class ReanimAnimation
{
    public ReanimAnimation(string name, int startFrame, int endFrame)
    {
        if (endFrame < startFrame)
            throw new ArgumentException($"animation '{name}' has end < start");
        Name = name;
        StartFrame = startFrame;
        EndFrame = endFrame;
    }

    public string Name { get; }
    public int StartFrame { get; }
    public int EndFrame { get; }
    public int FrameCount => EndFrame - StartFrame + 1;

    public float DurationSeconds(float fps) => fps > 0f ? FrameCount / fps : 0f;

    public override string ToString() => $"{Name}[{StartFrame}..{EndFrame}]";
}

/// <summary>Runtime texture + cel layout for one reanim image symbol.</summary>
public sealed class ReanimTextureInfo
{
    public ReanimTextureInfo(Texture2D texture, int columns, int rows, string sourcePath)
    {
        Texture = texture;
        Columns = Math.Max(1, columns);
        Rows = Math.Max(1, rows);
        SourcePath = sourcePath;
    }

    public Texture2D Texture { get; }
    public int Columns { get; }
    public int Rows { get; }
    public int CelWidth => Math.Max(1, Texture.GetWidth() / Columns);
    public int CelHeight => Math.Max(1, Texture.GetHeight() / Rows);
    public string SourcePath { get; }
    // v1.0.5: optional definition-local atlas copy for batched drawing.
    public Texture2D? AtlasTexture { get; private set; }
    public float AtlasOffsetX { get; private set; }
    public float AtlasOffsetY { get; private set; }
    internal void SetAtlas(Texture2D atlas, int offsetX, int offsetY)
    {
        AtlasTexture = atlas;
        AtlasOffsetX = offsetX;
        AtlasOffsetY = offsetY;
    }
}

/// <summary>A loaded .reanim definition: resolved tracks, animations and image mapping.</summary>
public sealed class ReanimDefinition
{
    private readonly Dictionary<string, ReanimTrack> _trackByName;
    private readonly Dictionary<string, ReanimAnimation> _animationByName;
    private readonly Dictionary<string, ReanimTextureInfo> _textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _missingImages = new();

    public ReanimDefinition(
        string name,
        string sourcePath,
        float fps,
        int timelineFrames,
        IReadOnlyList<ReanimTrack> tracks,
        IReadOnlyList<ReanimAnimation> animations,
        IReadOnlyDictionary<string, string> imageFiles)
    {
        Name = name;
        SourcePath = sourcePath;
        Fps = fps;
        TimelineFrames = timelineFrames;
        Tracks = tracks;
        Animations = animations;
        ImageFiles = imageFiles;

        // r133: original Reanimation::FindTrackIndex returns the FIRST same-named track
        // (case-insensitive). Several shipped reanims contain duplicate track names; keeping
        // the last one silently changed PlayLayer / attachment / lookup semantics.
        _trackByName = new Dictionary<string, ReanimTrack>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in tracks)
            _trackByName.TryAdd(track.Name, track);

        _animationByName = new Dictionary<string, ReanimAnimation>(StringComparer.OrdinalIgnoreCase);
        foreach (var animation in animations)
            _animationByName[animation.Name] = animation;
    }

    public string Name { get; }
    public string SourcePath { get; }
    public float Fps { get; }
    public int TimelineFrames { get; }
    public IReadOnlyList<ReanimTrack> Tracks { get; }
    public IReadOnlyList<ReanimAnimation> Animations { get; }
    public IReadOnlyDictionary<string, string> ImageFiles { get; }
    public IReadOnlyList<string> MissingImageSymbols => _missingImages;
    /// <summary>r105: all resolved image symbols (including dynamically registered localized
    /// textures such as the selector change-user press and almanac/key shadows). Read-only
    /// snapshot used when cloning the SelectorScreen layout for the 16:9 wide variant.</summary>
    public IReadOnlyDictionary<string, ReanimTextureInfo> Textures => _textures;

    public ReanimTrack? FindTrack(string name) =>
        _trackByName.TryGetValue(name, out var track) ? track : null;

    public ReanimAnimation? FindAnimation(string name) =>
        _animationByName.TryGetValue(name, out var animation) ? animation : null;

    public ReanimAnimation? FirstAnimation => Animations.Count > 0 ? Animations[0] : null;

    public ReanimTextureInfo? GetTexture(string? imageSymbol)
    {
        if (string.IsNullOrEmpty(imageSymbol))
            return null;
        return _textures.TryGetValue(imageSymbol, out var info) ? info : null;
    }

    internal void SetTexture(string symbol, ReanimTextureInfo info) { _textures[symbol] = info; _atlasBuilt = false; }

    private bool _atlasBuilt;

    /// <summary>Build a per-definition atlas so one ReanimPlayer's similarly textured tracks can batch.</summary>
    public void EnsureAtlas()
    {
        if (_atlasBuilt) return;
        _atlasBuilt = true;
        var infos = new List<ReanimTextureInfo>();
        foreach (var info in _textures.Values)
            if (info.Texture != null && !infos.Contains(info)) infos.Add(info);
        if (infos.Count < 2) return;
        try
        {
            var images = new List<Image>(infos.Count);
            var area = 0L;
            var maxDim = 0;
            foreach (var info in infos)
            {
                var im = info.Texture.GetImage();
                if (im == null || im.IsEmpty()) return;
                if (im.IsCompressed() && im.Decompress() != Error.Ok) return;
                var w = im.GetWidth(); var h = im.GetHeight();
                images.Add(im); area += (long)(w + 2) * (h + 2); maxDim = Math.Max(maxDim, Math.Max(w, h));
            }
            if (maxDim > 512 || area > 1500000) return;
            var atlasWidth = 256;
            while (atlasWidth < maxDim + 2) atlasWidth *= 2;
            (int X, int Y)[]? Place(int width, out int totalHeight)
            {
                var result = new (int X, int Y)[infos.Count];
                var order = Enumerable.Range(0, infos.Count).OrderByDescending(i => images[i].GetHeight()).ThenByDescending(i => images[i].GetWidth()).ToArray();
                var x = 0; var y = 0; var rowH = 0;
                foreach (var i in order)
                {
                    var w = images[i].GetWidth() + 2; var h = images[i].GetHeight() + 2;
                    if (w > width) { totalHeight = int.MaxValue; return null; }
                    if (x + w > width) { x = 0; y += rowH; rowH = 0; }
                    result[i] = (x, y); x += w; rowH = Math.Max(rowH, h);
                }
                totalHeight = y + rowH;
                return result;
            }
            (int X, int Y)[] positions;
            int atlasHeight;
            while (true)
            {
                positions = Place(atlasWidth, out atlasHeight)!;
                if (positions != null && atlasHeight <= 2048) break;
                atlasWidth *= 2;
                if (atlasWidth > 2048) return;
            }
            atlasHeight = Math.Max(1, atlasHeight);
            var atlasImage = Image.CreateEmpty(atlasWidth, atlasHeight, false, Image.Format.Rgba8);
            atlasImage.Fill(new Color(0f, 0f, 0f, 0f));
            for (var i = 0; i < infos.Count; i++)
            {
                var im = images[i]; var pos = positions[i];
                int w = im.GetWidth(), h = im.GetHeight(), px = pos.X + 1, py = pos.Y + 1;
                atlasImage.BlitRect(im, new Rect2I(0, 0, w, h), new Vector2I(px, py));
                // Replicate the one-pixel border into the padding so bilinear sampling at
                // the original texture edge matches the old clamp-to-edge behavior.
                atlasImage.BlitRect(im, new Rect2I(0, 0, w, 1), new Vector2I(px, py - 1));
                atlasImage.BlitRect(im, new Rect2I(0, h - 1, w, 1), new Vector2I(px, py + h));
                atlasImage.BlitRect(im, new Rect2I(0, 0, 1, h), new Vector2I(px - 1, py));
                atlasImage.BlitRect(im, new Rect2I(w - 1, 0, 1, h), new Vector2I(px + w, py));
                atlasImage.SetPixel(px - 1, py - 1, im.GetPixel(0, 0));
                atlasImage.SetPixel(px + w, py - 1, im.GetPixel(w - 1, 0));
                atlasImage.SetPixel(px - 1, py + h, im.GetPixel(0, h - 1));
                atlasImage.SetPixel(px + w, py + h, im.GetPixel(w - 1, h - 1));
            }
            var atlas = ImageTexture.CreateFromImage(atlasImage);
            for (var i = 0; i < infos.Count; i++)
                infos[i].SetAtlas(atlas, positions[i].X + 1, positions[i].Y + 1);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"atlas build failed for {Name}: {ex.Message}");
        }
    }

    /// <summary>Replace one image texture while preserving the definition's cel grid.</summary>
    public bool OverrideTexture(string symbol, Texture2D texture)
    {
        if (!_textures.TryGetValue(symbol, out var info))
            return false;
        _textures[symbol] = new ReanimTextureInfo(texture, info.Columns, info.Rows, "localized");
        _atlasBuilt = false;
        return true;
    }

    internal void MarkMissingImage(string symbol)
    {
        if (!_missingImages.Contains(symbol, StringComparer.OrdinalIgnoreCase))
            _missingImages.Add(symbol);
    }

    public IEnumerable<ReanimAnimation> AnimationsStartingWith(string prefix) =>
        Animations.Where(a => a.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    public override string ToString() =>
        $"{Name} fps={Fps} frames={TimelineFrames} tracks={Tracks.Count} anims={Animations.Count}";
}
