using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Presentation;

/// <summary>
/// R167: process-wide cache for decoded resources that are safe to share between scenes.
/// TitleScreen's cooperative preloader fills it during the title screen; later MenuAssets,
/// ReanimAssetLibrary and AudioDirector lookups reuse the same in-memory objects instead of
/// decoding PNG/Ogg files again on the main thread. Raw UI images and sanded reanim images
/// deliberately live in separate key spaces because the latter run the original alpha-edge fix.
/// </summary>
public static class AssetCache
{
    private static readonly Dictionary<string, Texture2D> RawTextures = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Texture2D> ReanimTextures = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, MenuFont> Fonts = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, AudioStream> AudioStreams = new(StringComparer.OrdinalIgnoreCase);

    public static int RawTextureCount => RawTextures.Count;
    public static int ReanimTextureCount => ReanimTextures.Count;
    public static int FontCount => Fonts.Count;
    public static int AudioCount => AudioStreams.Count;
    public static long RawTextureHits { get; private set; }
    public static long ReanimTextureHits { get; private set; }
    public static long FontHits { get; private set; }
    public static long AudioHits { get; private set; }

    public static bool TryGetTexture(string path, out Texture2D texture)
    {
        if (RawTextures.TryGetValue(Normalize(path), out var found) && GodotObject.IsInstanceValid(found))
        {
            RawTextureHits++;
            texture = found;
            return true;
        }
        texture = null!;
        return false;
    }

    public static void StoreTexture(string path, Texture2D texture) =>
        RawTextures[Normalize(path)] = texture;

    public static bool TryGetReanimTexture(string path, out Texture2D texture)
    {
        if (ReanimTextures.TryGetValue(Normalize(path), out var found) && GodotObject.IsInstanceValid(found))
        {
            ReanimTextureHits++;
            texture = found;
            return true;
        }
        texture = null!;
        return false;
    }

    public static void StoreReanimTexture(string path, Texture2D texture) =>
        ReanimTextures[Normalize(path)] = texture;

    public static bool TryGetFont(string fntPath, out MenuFont font)
    {
        if (Fonts.TryGetValue(Normalize(fntPath), out var found))
        {
            FontHits++;
            font = found;
            return true;
        }
        font = null!;
        return false;
    }

    public static void StoreFont(string fntPath, MenuFont font) =>
        Fonts[Normalize(fntPath)] = font;

    public static bool TryGetAudio(string path, out AudioStream stream)
    {
        if (AudioStreams.TryGetValue(Normalize(path), out var found) && GodotObject.IsInstanceValid(found))
        {
            AudioHits++;
            stream = found;
            return true;
        }
        stream = null!;
        return false;
    }

    public static void StoreAudio(string path, AudioStream stream) =>
        AudioStreams[Normalize(path)] = stream;

    /// <summary>Loads an Ogg stream once and shares it with every later caller.</summary>
    public static AudioStream? LoadAudioCached(string path)
    {
        if (TryGetAudio(path, out var cached))
            return cached;
        var full = Normalize(path);
        var stream = AudioStreamOggVorbis.LoadFromFile(full);
        if (stream != null)
            AudioStreams[full] = stream;
        return stream;
    }

    private static string Normalize(string path) => Path.GetFullPath(path);
}

