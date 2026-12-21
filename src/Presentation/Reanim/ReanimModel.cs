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

    internal void SetTexture(string symbol, ReanimTextureInfo info) => _textures[symbol] = info;

    /// <summary>Replace one image texture while preserving the definition's cel grid.</summary>
    public bool OverrideTexture(string symbol, Texture2D texture)
    {
        if (!_textures.TryGetValue(symbol, out var info))
            return false;
        _textures[symbol] = new ReanimTextureInfo(texture, info.Columns, info.Rows, "localized");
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
