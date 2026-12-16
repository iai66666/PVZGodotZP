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

    /// <summary>Minimal valid schema-v3 level: 5 rows, row 2 sodded, street preview + intro + optional sections.</summary>
    public static JsonObject DefaultV3Level(int index = 51, string id = "6-1", int area = 6, int sub = 1)
    {
        var level = DefaultLevel(index, id, area, sub);
        level["schemaVersion"] = 3;
        // schemaVersion only describes the JSON shape. A synthetic level intended to be
        // executable by LevelScene must opt in to the generic capability explicitly.
        level["capabilities"] = new JsonObject { ["levelScene"] = true };
        level["terrain"] = new JsonObject
        {
            ["kind"] = "day",
            ["rows"] = 5,
            ["playableRows"] = new JsonArray(2),
        };
        level["background"] = new JsonObject
        {
            ["texture"] = "background1unsodded.jpg",
            ["offsetX"] = -220,
            ["offsetY"] = 0,
            ["cameraX"] = 0,
        };
        level["intro"] = new JsonObject
        {
            ["durationTicks"] = 8550,
            ["camera"] = new JsonObject
            {
                ["easing"] = "easeInOut",
                ["keyframes"] = new JsonArray(
                    new JsonObject { ["tick"] = 0, ["x"] = -220 },
                    new JsonObject { ["tick"] = 1500, ["x"] = -220 },
                    new JsonObject { ["tick"] = 3500, ["x"] = 380 },
                    new JsonObject { ["tick"] = 4500, ["x"] = 380 },
                    new JsonObject { ["tick"] = 6000, ["x"] = 0 }),
            },
            ["streetZombies"] = new JsonObject
            {
                ["type"] = "Z_01",
                ["count"] = 5,
                ["gridColumns"] = 5,
                ["gridRows"] = 5,
                ["originX"] = 830,
                ["originY"] = 70,
                ["stepX"] = 56,
                ["stepY"] = 90,
                ["oddColumnYOffset"] = 30,
                ["jitterX"] = 15,
                ["jitterY"] = 15,
                ["idleAnimation"] = "anim_idle",
                ["removeWhenIntroEnds"] = true,
                ["aiEnabled"] = false,
                ["hideTracks"] = new JsonArray("Zombie_mustache", "anim_tongue", "anim_cone", "anim_bucket"),
            },
            ["music"] = new JsonObject
            {
                ["track"] = "bgm/chooseyourseeds.ogg",
                ["fromStart"] = true,
                ["loopOffsetSeconds"] = 3.598844,
                ["volumeDb"] = 0,
                ["fadeInTicks"] = 0,
                ["fadeOutStartTick"] = 4550,
                ["fadeOutTicks"] = 200,
            },
            ["hugeWaveSound"] = "hugewave.ogg",
            ["sirenSound"] = "siren.ogg",
        };
        level["lawn"] = new JsonObject
        {
            ["unsoddedRows"] = new JsonArray(0, 1, 3, 4),
            ["sodRows"] = new JsonArray(new JsonObject
            {
                ["row"] = 2,
                ["texture"] = "sod1row_masked.png",
                ["x"] = 19,
                ["y"] = 265,
                ["width"] = 771,
                ["height"] = 127,
            }),
            ["sodRoll"] = new JsonObject
            {
                ["startTick"] = 6000,
                ["endTick"] = 8000,
                ["reanim"] = "SodRoll",
                ["x"] = 0,
                ["y"] = 0,
                ["layer"] = "top",
                ["order"] = 0,
                ["foley"] = "digger_zombie.ogg",
                ["foleyVolumeDb"] = -3,
            },
            ["particles"] = new JsonArray(new JsonObject
            {
                ["effect"] = "sod_roll",
                ["x"] = 35,
                ["y"] = 348,
                ["layer"] = "top",
                ["order"] = 1,
            }),
        };
        level["chooser"] = new JsonObject { ["policy"] = "unlock-count" };
        level["readySetPlant"] = new JsonObject
        {
            ["enabled"] = false,
            ["durationTicks"] = 1830,
            ["cue"] = "readysetplant.ogg",
            ["x"] = 400,
            ["y"] = 324,
        };
        return level;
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
