using System.Text;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;

namespace PVZGodotZP.Tools.Capabilities;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);

        var write = false;
        var check = false;
        string? root = null;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--write":
                    write = true;
                    break;
                case "--check":
                    check = true;
                    break;
                case "--root" when index + 1 < args.Length:
                    root = args[++index];
                    break;
                default:
                    if (args[index].StartsWith("--root=", StringComparison.Ordinal))
                    {
                        root = args[index].Substring("--root=".Length);
                        break;
                    }
                    return Usage($"unknown argument: {args[index]}");
            }
        }

        if (write == check)
            return Usage("pass exactly one of --write or --check.");

        root ??= FindRepoRoot();
        if (root is null)
            return Usage("cannot find the repository root (run from the repo root or pass --root <path>).");
        root = Path.GetFullPath(root);

        try
        {
            var data = GameDataLoader.LoadEmbedded();
            var actors = ActorCatalog.LoadEmbedded();
            var registryPath = Path.Combine(root, CapabilityReportBuilder.RegistryRelativePath);
            var registryJson = File.ReadAllText(registryPath, Encoding.UTF8);
            var report = CapabilityReportBuilder.Build(data, actors, registryJson, root);

            var markdownPath = Path.Combine(root, CapabilityReportBuilder.MarkdownRelativePath);
            var snapshotPath = Path.Combine(root, CapabilityReportBuilder.SnapshotRelativePath);

            if (write)
            {
                File.WriteAllText(markdownPath, report.Markdown, new UTF8Encoding(false));
                File.WriteAllText(snapshotPath, report.Json, new UTF8Encoding(false));
                Console.WriteLine("wrote " + CapabilityReportBuilder.MarkdownRelativePath);
                Console.WriteLine("wrote " + CapabilityReportBuilder.SnapshotRelativePath);
                return 0;
            }

            var stale = false;
            stale |= CheckFile(markdownPath, report.Markdown);
            stale |= CheckFile(snapshotPath, report.Json);
            if (stale)
            {
                Console.Error.WriteLine("capability report is stale.");
                Console.Error.WriteLine("Regenerate with: " + CapabilityReportBuilder.WriteCommand);
                return 1;
            }
            Console.WriteLine("capability report is current (docs/CURRENT_CAPABILITIES.md + .json).");
            return 0;
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or IOException)
        {
            Console.Error.WriteLine("capability report failed: " + exception.Message);
            return 1;
        }
    }

    private static bool CheckFile(string path, string expected)
    {
        if (!File.Exists(path))
        {
            Console.Error.WriteLine("missing generated file: " + path);
            return true;
        }
        var actual = File.ReadAllText(path, Encoding.UTF8);
        if (string.Equals(actual, expected, StringComparison.Ordinal))
            return false;
        Console.Error.WriteLine("generated file differs from current data/router: " + path);
        return true;
    }

    private static int Usage(string message)
    {
        Console.Error.WriteLine(message);
        Console.Error.WriteLine("usage: dotnet run --project tools/capabilities/CapabilityReport.csproj -- (--write | --check) [--root <repo-root>]");
        return 2;
    }

    private static string? FindRepoRoot()
    {
        var starts = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (var start in starts)
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "PVZGodotZP.sln")) &&
                    Directory.Exists(Path.Combine(directory.FullName, "src", "Data", "Levels")))
                    return directory.FullName;
            }
        }
        return null;
    }
}
