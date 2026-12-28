using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// Loads the asset-pipeline reanim JSON format (see
/// work/pvz_research/asset-pipeline/REPORT.md section 6).
/// Missing fields inherit the previous frame; every track is resolved to the
/// full shared timeline up front, mirroring ReanimationLoadDefinition().
/// </summary>
public static class ReanimDefinitionLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static ReanimDefinition LoadFile(string path, string? name = null, List<string>? warnings = null)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"reanim JSON not found: {path}", path);
        var stem = name ?? Path.GetFileNameWithoutExtension(path);
        return Parse(File.ReadAllText(path), stem, path, warnings);
    }

    public static ReanimDefinition Parse(string json, string name, string sourcePath = "",
        List<string>? warnings = null)
    {
        var doc = JsonSerializer.Deserialize<ReanimJsonDoc>(json, JsonOptions)
                  ?? throw new InvalidDataException($"empty reanim JSON: {sourcePath}");

        var jsonTracks = doc.Tracks ?? new List<ReanimJsonTrack>();
        var maxFrame = -1;
        foreach (var track in jsonTracks)
            foreach (var kf in track.Keyframes ?? new List<ReanimJsonKeyframe>())
                if (kf.Frame > maxFrame)
                    maxFrame = kf.Frame;

        var timelineFrames = doc.Format?.TimelineFrames ?? 0;
        if (timelineFrames <= 0)
            timelineFrames = maxFrame + 1;
        if (timelineFrames <= 0)
            throw new InvalidDataException($"reanim '{name}' has no timeline frames");
        if (maxFrame >= timelineFrames)
        {
            Warn(warnings, $"reanim '{name}': keyframe {maxFrame} is outside timeline {timelineFrames}; extending timeline");
            timelineFrames = maxFrame + 1;
        }

        var fps = doc.Format?.Fps ?? 0f;
        if (fps <= 0f)
            fps = 12f;

        var tracks = new List<ReanimTrack>();
        foreach (var jsonTrack in jsonTracks)
        {
            var frames = new ReanimFrame[timelineFrames];
            var state = new ReanimFrame();
            // v1.0.3: frame index array instead of one Dictionary per track. Reanimation frames
            // are dense, so direct indexing removes hashing from the hottest expansion loop.
            var byFrame = new ReanimJsonKeyframe?[timelineFrames];
            foreach (var kf in jsonTrack.Keyframes ?? new List<ReanimJsonKeyframe>())
            {
                if (kf.Frame < 0 || kf.Frame >= timelineFrames)
                {
                    Warn(warnings, $"reanim '{name}' track '{jsonTrack.Name}': frame {kf.Frame} out of range, skipped");
                    continue;
                }
                byFrame[kf.Frame] = kf;
            }

            for (var i = 0; i < timelineFrames; i++)
            {
                var kf = byFrame[i];
                if (kf != null)
                {
                    if (kf.X.HasValue) state.X = kf.X.Value;
                    if (kf.Y.HasValue) state.Y = kf.Y.Value;
                    if (kf.Kx.HasValue) state.Kx = kf.Kx.Value;
                    if (kf.Ky.HasValue) state.Ky = kf.Ky.Value;
                    if (kf.Sx.HasValue) state.Sx = kf.Sx.Value;
                    if (kf.Sy.HasValue) state.Sy = kf.Sy.Value;
                    if (kf.F.HasValue) state.F = kf.F.Value;
                    if (kf.A.HasValue) state.A = kf.A.Value;
                    if (!string.IsNullOrEmpty(kf.Image)) state.Image = kf.Image;
                    // v1.0.16 1051 ReanimationLoadDefinition: an empty <text> inherits the
                    // previous non-empty text, and mFont is forward-filled the same way.
                    if (!string.IsNullOrEmpty(kf.Text)) state.Text = kf.Text;
                    if (!string.IsNullOrEmpty(kf.Font)) state.Font = kf.Font;
                }

                frames[i] = new ReanimFrame
                {
                    X = state.X,
                    Y = state.Y,
                    Kx = state.Kx,
                    Ky = state.Ky,
                    Sx = state.Sx,
                    Sy = state.Sy,
                    F = state.F,
                    A = state.A,
                    Image = state.Image,
                    Text = state.Text,
                    Font = state.Font,
                };
            }

            tracks.Add(new ReanimTrack
            {
                Index = jsonTrack.Index ?? tracks.Count,
                Name = string.IsNullOrEmpty(jsonTrack.Name) ? $"track_{tracks.Count}" : jsonTrack.Name,
                Frames = frames,
            });
        }

        // Draw order is track index ascending (index 0 = furthest back).
        tracks.Sort((a, b) => a.Index.CompareTo(b.Index));

        var animations = new List<ReanimAnimation>();
        if (doc.Animations != null)
        {
            foreach (var (animName, span) in doc.Animations)
            {
                if (span == null)
                    continue;
                var start = Math.Clamp(span.Start, 0, timelineFrames - 1);
                var end = Math.Clamp(span.End, 0, timelineFrames - 1);
                // r133: the asset-pipeline animations map was folded with last-wins dictionary
                // semantics, but original Reanimation::SetFramesForLayer("anim_sleep") calls
                // FindTrackIndex/GetFramesForLayer, which use the FIRST same-named track. Only
                // anim_sleep is resolved that way by Plant::SetSleeping. SunShroom has two
                // anim_sleep tracks: #3 (small sleep 17..26) and #6 (sleep/grow/bigidle/bigsleep
                // 17..62). Reading the map span made a sleeping small Sun-shroom grow instead of
                // taking its tiny nap. Other duplicate names (Magnetshroom anim_eyes2, Tanglekelp
                // anim_blink) are not sleep layers and keep their existing spans.
                if (string.Equals(animName, "anim_sleep", StringComparison.OrdinalIgnoreCase) &&
                    TryGetFirstTrackVisibleSpan(tracks, animName, timelineFrames, out var firstStart, out var firstEnd))
                {
                    start = firstStart;
                    end = firstEnd;
                }
                if (end < start)
                {
                    Warn(warnings, $"reanim '{name}': animation '{animName}' has invalid span {span.Start}..{span.End}");
                    continue;
                }
                animations.Add(new ReanimAnimation(animName, start, end));
            }
        }

        // Fallback / completeness: an anim_* track is also an animation marker.
        foreach (var track in tracks.Where(t => t.IsAnimationMarker))
        {
            if (animations.Any(a => a.Name.Equals(track.Name, StringComparison.OrdinalIgnoreCase)))
                continue;
            var first = -1;
            var last = -1;
            for (var i = 0; i < timelineFrames; i++)
            {
                if (track.Frames[i].F >= 0f)
                {
                    if (first < 0) first = i;
                    last = i;
                }
            }
            if (first >= 0)
                animations.Add(new ReanimAnimation(track.Name, first, last));
        }

        if (animations.Count == 0)
        {
            Warn(warnings, $"reanim '{name}': no animations found, adding anim_all");
            animations.Add(new ReanimAnimation("anim_all", 0, timelineFrames - 1));
        }

        animations.Sort((a, b) =>
        {
            var byStart = a.StartFrame.CompareTo(b.StartFrame);
            return byStart != 0 ? byStart : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
        });

        var images = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (doc.Images != null)
        {
            foreach (var (symbol, path) in doc.Images)
                if (!string.IsNullOrEmpty(path))
                    images[symbol] = path;
        }

        return new ReanimDefinition(name, sourcePath, fps, timelineFrames, tracks, animations, images);
    }

    /// <summary>r133: original Reanimation::GetFramesForLayer on the FIRST matching track.
    /// Source span from its first non-blank frame through its last non-blank frame; an entirely
    /// blank first track yields the source's default one-frame window (0,1) and is ignored here.
    /// </summary>
    private static bool TryGetFirstTrackVisibleSpan(
        IReadOnlyList<ReanimTrack> tracks, string name, int timelineFrames, out int start, out int end)
    {
        start = -1;
        end = -1;
        foreach (var track in tracks)
        {
            if (!string.Equals(track.Name, name, StringComparison.OrdinalIgnoreCase))
                continue;
            var limit = Math.Min(track.Frames.Length, timelineFrames);
            for (var i = 0; i < limit; i++)
                if (track.Frames[i].F >= 0f) { start = i; break; }
            if (start < 0)
                return false;
            for (var j = start; j < limit; j++)
                if (track.Frames[j].F >= 0f) end = j;
            return true;
        }
        return false;
    }

    /// <summary>v1.0.3: title preload collects warnings off the main thread instead of paying for
    /// 15 native stack-trace prints while the loading bar is moving. Other callers keep the
    /// historical GD.PushWarning behaviour.</summary>
    private static void Warn(List<string>? warnings, string message)
    {
        if (warnings != null)
            warnings.Add(message);
        else
            GD.PushWarning(message);
    }

    private sealed class ReanimJsonDoc
    {
        [JsonPropertyName("format")] public ReanimJsonFormat? Format { get; set; }
        [JsonPropertyName("animations")] public Dictionary<string, ReanimJsonAnimation?>? Animations { get; set; }
        [JsonPropertyName("images")] public Dictionary<string, string?>? Images { get; set; }
        [JsonPropertyName("tracks")] public List<ReanimJsonTrack>? Tracks { get; set; }
    }

    private sealed class ReanimJsonFormat
    {
        [JsonPropertyName("fps")] public float Fps { get; set; }
        [JsonPropertyName("timelineFrames")] public int TimelineFrames { get; set; }
    }

    private sealed class ReanimJsonAnimation
    {
        [JsonPropertyName("start")] public int Start { get; set; }
        [JsonPropertyName("end")] public int End { get; set; }
    }

    private sealed class ReanimJsonTrack
    {
        [JsonPropertyName("index")] public int? Index { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("keyframes")] public List<ReanimJsonKeyframe>? Keyframes { get; set; }
    }

    private sealed class ReanimJsonKeyframe
    {
        [JsonPropertyName("frame")] public int Frame { get; set; }
        [JsonPropertyName("x")] public float? X { get; set; }
        [JsonPropertyName("y")] public float? Y { get; set; }
        [JsonPropertyName("kx")] public float? Kx { get; set; }
        [JsonPropertyName("ky")] public float? Ky { get; set; }
        [JsonPropertyName("sx")] public float? Sx { get; set; }
        [JsonPropertyName("sy")] public float? Sy { get; set; }
        [JsonPropertyName("f")] public float? F { get; set; }
        [JsonPropertyName("a")] public float? A { get; set; }
        [JsonPropertyName("image")] public string? Image { get; set; }
        [JsonPropertyName("text")] public string? Text { get; set; }
        [JsonPropertyName("font")] public string? Font { get; set; }
    }
}
