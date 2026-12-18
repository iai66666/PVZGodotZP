using System.Reflection;
using System.Text.RegularExpressions;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r100 / A: the headless rule layer is a real assembly boundary, not a naming convention.
/// PVZGodotZP.Core must stay loadable without GodotSharp, and the pure source folders must
/// never grow a Godot dependency token. These guards are intentionally reflection/source based:
/// they fail on the very change that would make the boundary untrue.
/// </summary>
public class PureLayerGuardRailR100Tests
{
    private static readonly string[] PureSourceDirectories =
    {
        Path.Combine("src", "Core"),
        Path.Combine("src", "Data"),
        Path.Combine("src", "Actors"),
        Path.Combine("src", "Simulation"),
    };

    // Matches a real Godot dependency (using Godot / using Godot.X / Godot.X), not the
    // project's own PVZGodotZP.* namespace or prose comments that merely say "no Godot".
    private static readonly Regex GodotDependency = new(
        @"using\s+Godot\b|\bGodot\.", RegexOptions.Compiled);

    [Fact]
    public void CoreAssembly_DoesNotReferenceGodotSharpOrAnyGodotAssembly()
    {
        var core = typeof(SimClock).Assembly;
        Assert.Equal("PVZGodotZP.Core", core.GetName().Name);

        var referenced = core.GetReferencedAssemblies()
            .Select(name => name.Name ?? string.Empty)
            .ToArray();

        var forbidden = referenced.Where(IsGodotAssembly).ToArray();
        Assert.True(forbidden.Length == 0,
            "PVZGodotZP.Core must stay pure; found referenced Godot assemblies: " + string.Join(", ", forbidden));

        // Positive controls: all old rule leaves (catalogs, data, simulation, clock) live in
        // the same assembly this test checked, so the guard cannot pass by inspecting the
        // test host or a different assembly.
        Assert.Same(core, typeof(SimClock).Assembly);
        Assert.Same(core, typeof(ActorCatalog).Assembly);
        Assert.Same(core, typeof(GameDataLoader).Assembly);
        Assert.Same(core, typeof(PVZGodotZP.Simulation.WaveBudgetComposer).Assembly);
    }

    [Fact]
    public void PureSourceDirectories_HaveNoGodotDependencyTokens()
    {
        var root = FindRepoRoot();
        var offenders = new List<string>();
        var scanned = 0;
        var seenDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var relativeDirectory in PureSourceDirectories)
        {
            var directory = Path.Combine(root, relativeDirectory);
            Assert.True(Directory.Exists(directory), "missing pure source directory " + directory);
            var files = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();
            Assert.NotEmpty(files);
            foreach (var file in files)
            {
                scanned++;
                seenDirectories.Add(relativeDirectory);
                var text = File.ReadAllText(file);
                if (GodotDependency.IsMatch(text))
                    offenders.Add(Path.GetRelativePath(root, file));
            }
        }

        Assert.Equal(PureSourceDirectories.Length, seenDirectories.Count);
        Assert.True(scanned >= 50, $"guard scanned suspiciously few pure .cs files: {scanned}");
        Assert.True(offenders.Count == 0,
            "pure source directories contain a Godot dependency token: " + string.Join(", ", offenders));
    }

    private static bool IsGodotAssembly(string name) =>
        name.Equals("GodotSharp", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Godot", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Godot.", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("GodotSharp", StringComparison.OrdinalIgnoreCase);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "Core", "PVZGodotZP.Core.csproj")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root (src/Core/PVZGodotZP.Core.csproj) not found above " + AppContext.BaseDirectory);
    }
}
