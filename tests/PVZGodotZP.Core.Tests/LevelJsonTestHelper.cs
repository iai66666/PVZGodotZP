using System.Text.Json;
using System.Text.Json.Nodes;

namespace PVZGodotZP.Core.Tests;

/// <summary>Helpers to author throwaway level JSON files for loader/validator tests.</summary>
internal static class LevelJsonTestHelper
{
    public static JsonObject DefaultLevel(int index = 51, string id = "6-1", int area = 6, int sub = 1) =>
        new()
        {
            ["schemaVersion"] = 2,
            ["index"] = index,
            ["id"] = id,
            ["area"] = area,
            ["sub"] = sub,
            ["type"] = "adventure",
            ["terrain"] = new JsonObject
            {
                ["kind"] = "day",
                ["rows"] = 6,
                ["playableRows"] = new JsonArray(1, 2, 3, 4),
            },
            ["startingSun"] = 100,
            ["seedBank"] = new JsonObject
            {
                ["mode"] = "locked",
                ["seeds"] = new JsonArray("PEASHOOTER", "SUNFLOWER"),
            },
            ["allowedZombies"] = new JsonArray("ZOMBIE"),
            ["waves"] = new JsonObject
            {
                ["mode"] = "points",
                ["count"] = 3,
                ["firstCountdown"] = 10,
                ["points"] = new JsonObject
                {
                    ["zombiePool"] = "allowedZombies",
                    ["flagWaveEvery"] = 0,
                },
            },
        };

    public static string WriteFile(JsonObject level, string directory, string fileName = "level.json")
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        File.WriteAllText(path, level.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }
}

/// <summary>Temporary directory that removes itself on dispose.</summary>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pvz-levels-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, true);
            }
        }
        catch (IOException)
        {
            // Best effort cleanup; a lingering temp dir must not fail the test.
        }
    }
}
