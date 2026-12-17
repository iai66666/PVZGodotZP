using System;
using System.IO;
using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Android APK exports carry the original startup_slice as non-resource files
/// under res://android_payload/startup_slice, renamed with the .r78raw suffix so
/// Godot's importer leaves them untouched and exports their original bytes. The
/// game code uses System.IO file paths, so on first Android launch the bundle is
/// copied once into user:// (with the suffix stripped), then all existing asset
/// resolvers use that private writeable directory.
/// </summary>
public static class AndroidAssetBootstrap
{
    public const string SourceRoot = "res://android_payload/startup_slice";
    public const string BundleVersion = "android-r78-2";
    public const string PayloadSuffix = ".r78raw";

    public static bool IsAndroid => OS.HasFeature("android") || string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase);

    public static string DestinationRoot => ProjectSettings.GlobalizePath("user://startup_slice");

    private static bool _done;

    public static string EnsureExtracted()
    {
        if (!IsAndroid) return DestinationRoot;
        if (_done) return DestinationRoot;
        try
        {
            var dest = DestinationRoot;
            var marker = Path.Combine(dest, ".bundle_version");
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == BundleVersion && Directory.Exists(dest))
            {
                _done = true;
                return dest;
            }

            string[] rootFiles;
            try { rootFiles = DirAccess.GetFilesAt(SourceRoot); }
            catch { rootFiles = Array.Empty<string>(); }
            if (rootFiles.Length == 0)
            {
                GD.PushWarning("ANDROID assets package missing: " + SourceRoot);
                _done = true;
                return dest;
            }

            Directory.CreateDirectory(dest);
            var files = 0L;
            var bytes = 0L;
            CopyTree(SourceRoot, dest, ref files, ref bytes);
            File.WriteAllText(marker, BundleVersion);
            GD.Print($"ANDROID assets extracted files={files} bytes={bytes} root={dest}");
            _done = true;
        }
        catch (Exception exception)
        {
            GD.PushWarning("ANDROID assets extract failed: " + exception.Message);
            _done = true;
        }
        return DestinationRoot;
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