using System;
using System.IO;
using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Android APK exports carry the runtime asset layers as non-resource files under
/// res://android_payload/<layer>, renamed with the .r78raw suffix so Godot's importer
/// leaves them untouched and exports their original bytes. The game code uses System.IO
/// file paths, so on first Android launch every layer is copied once into user://
/// (with the suffix stripped), then all existing asset resolvers use that private
/// writeable directory: startup_slice (MenuAssets), widescreen_16x9 (WidescreenArt)
/// and hd_texture_pack (HdTexturePack picks it up as the sibling of the startup root).
/// </summary>
public static class AndroidAssetBootstrap
{
    public const string PayloadRoot = "res://android_payload";
    public const string StartupLayer = "startup_slice";
    public const string WidescreenLayer = "widescreen_16x9";
    public const string HdTextureLayer = "hd_texture_pack";
    public const string SourceRoot = PayloadRoot + "/" + StartupLayer;
    public const string BundleVersion = "android-v100-1";
    public const string PayloadSuffix = ".r78raw";

    /// <summary>Every generated asset layer the Windows release keeps beside the EXE is mirrored here.</summary>
    public static readonly string[] PayloadLayers = { StartupLayer, WidescreenLayer, HdTextureLayer };

    public static bool IsAndroid => OS.HasFeature("android") || string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase);

    public static string DestinationParent => ProjectSettings.GlobalizePath("user://");

    public static string DestinationRoot => Path.Combine(DestinationParent, StartupLayer);

    /// <summary>Absolute user:// directory that holds one extracted payload layer.</summary>
    public static string ExtractedRoot(string layer) => Path.Combine(DestinationParent, layer);

    private static bool _done;

    public static string EnsureExtracted()
    {
        if (!IsAndroid) return DestinationRoot;
        if (_done) return DestinationRoot;
        _done = true;
        try
        {
            var dest = DestinationRoot;
            var marker = Path.Combine(dest, ".bundle_version");
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == BundleVersion && AllLayersPresent())
            {
                return dest;
            }

            var files = 0L;
            var bytes = 0L;
            var missing = 0;
            foreach (var layer in PayloadLayers)
            {
                var source = PayloadRoot + "/" + layer;
                string[] rootFiles;
                string[] rootDirectories;
                try { rootFiles = DirAccess.GetFilesAt(source); }
                catch { rootFiles = Array.Empty<string>(); }
                try { rootDirectories = DirAccess.GetDirectoriesAt(source); }
                catch { rootDirectories = Array.Empty<string>(); }
                // widescreen_16x9 has no root-level files: every file sits under main_menu/,
                // store/ or title/. A layer therefore exists when it has root files OR folders.
                if (rootFiles.Length == 0 && rootDirectories.Length == 0)
                {
                    GD.PushWarning("ANDROID assets package missing: " + source);
                    missing++;
                    continue;
                }
                CopyTree(source, ExtractedRoot(layer), ref files, ref bytes);
            }

            if (missing == 0 && files > 0)
            {
                File.WriteAllText(marker, BundleVersion);
                GD.Print($"ANDROID assets extracted files={files} bytes={bytes} root={DestinationParent} version={BundleVersion}");
            }
            else
            {
                GD.PushWarning($"ANDROID assets extract incomplete: missing_layers={missing} files={files}");
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("ANDROID assets extract failed: " + exception.Message);
        }
        return DestinationRoot;
    }

    private static bool AllLayersPresent()
    {
        foreach (var layer in PayloadLayers)
            if (!Directory.Exists(ExtractedRoot(layer)))
                return false;
        return true;
    }

    private static void CopyTree(string source, string destination, ref long files, ref long bytes)
    {
        Directory.CreateDirectory(destination);
        var sourcePrefix = source.TrimEnd('/');
        foreach (var file in DirAccess.GetFilesAt(sourcePrefix))
        {
            var from = sourcePrefix + "/" + file;
            var extractedName = file.EndsWith(PayloadSuffix, StringComparison.Ordinal)
                ? file[..^PayloadSuffix.Length]
                : file;
            var to = Path.Combine(destination, extractedName);
            using var stream = Godot.FileAccess.Open(from, Godot.FileAccess.ModeFlags.Read);
            if (stream == null)
            {
                GD.PushWarning("ANDROID assets read failed: " + from);
                continue;
            }
            var data = stream.GetBuffer((int)stream.GetLength());
            File.WriteAllBytes(to, data);
            files++;
            bytes += data.LongLength;
        }
        foreach (var directory in DirAccess.GetDirectoriesAt(sourcePrefix))
            CopyTree(sourcePrefix + "/" + directory, Path.Combine(destination, directory), ref files, ref bytes);
    }
}
