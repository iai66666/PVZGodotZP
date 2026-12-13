using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.UI.Startup;

public sealed class IntroPlant
{
    public int GridX { get; set; }
    public int GridY { get; set; }
    public string Seed { get; set; } = string.Empty;
    public string Reanim { get; set; } = string.Empty;
}

public sealed class IntroZombie
{
    public string Type { get; set; } = string.Empty;
    public float X { get; set; }
    public int Row { get; set; }
    public string Reanim { get; set; } = string.Empty;
}

public sealed class IntroBoardData
{
    public string Background { get; set; } = string.Empty;
    public int BackgroundOffsetX { get; set; }
    public int Rows { get; set; }
    public int Cols { get; set; }
    public List<IntroPlant> Plants { get; set; } = new();
    public List<IntroZombie> Zombies { get; set; } = new();

    public static IntroBoardData? Load(string rootPath, List<string> errors)
    {
        var path = Path.Combine(rootPath, "intro_board.json");
        if (!File.Exists(path))
        {
            errors.Add("missing file: intro_board.json");
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement.GetProperty("board");
            var data = new IntroBoardData
            {
                Background = root.GetProperty("background").GetString() ?? string.Empty,
                BackgroundOffsetX = root.GetProperty("backgroundOffsetX").GetInt32(),
                Rows = root.GetProperty("rows").GetInt32(),
                Cols = root.GetProperty("cols").GetInt32(),
            };
            foreach (var plant in document.RootElement.GetProperty("plants").EnumerateArray())
            {
                data.Plants.Add(new IntroPlant
                {
                    GridX = plant.GetProperty("gridX").GetInt32(),
                    GridY = plant.GetProperty("gridY").GetInt32(),
                    Seed = plant.GetProperty("seed").GetString() ?? string.Empty,
                    Reanim = plant.GetProperty("reanim").GetString() ?? string.Empty,
                });
            }
            foreach (var zombie in document.RootElement.GetProperty("zombies").EnumerateArray())
            {
                data.Zombies.Add(new IntroZombie
                {
                    Type = zombie.GetProperty("type").GetString() ?? string.Empty,
                    X = zombie.GetProperty("x").GetSingle(),
                    Row = zombie.GetProperty("row").GetInt32(),
                    Reanim = zombie.GetProperty("reanim").GetString() ?? string.Empty,
                });
            }
            return data;
        }
        catch (Exception exception)
        {
            errors.Add($"intro_board.json parse failed: {exception.Message}");
            return null;
        }
    }
}

public sealed class IntroCutsceneData
{
    public string Background { get; set; } = string.Empty;
    public string LogoImage { get; set; } = string.Empty;
    public string LogoMask { get; set; } = string.Empty;
    public float LogoScaleFrom { get; set; } = 5f;
    public float LogoScaleTo { get; set; } = 1f;
    public float LogoScaleStartMs { get; set; } = 5500f;
    public float LogoScaleEndMs { get; set; } = 5900f;
    public float LogoHoldUntilMs { get; set; } = 11890f;
    public int LogoDarkenAlpha { get; set; } = 128;
    public int LogoDarkenHeight { get; set; } = 150;
    public string PresentsTextKey { get; set; } = "INTRO_PRESENTS";
    public string PresentsFont { get; set; } = "BrianneTod32";
    public float PresentsY { get; set; } = 310f;
    public float PresentsStartMs { get; set; } = 1000f;
    public float PresentsFadeInMs { get; set; } = 1300f;
    public float PresentsFadeOutStartMs { get; set; } = 4290f;
    public float PresentsEndMs { get; set; } = 4890f;
    public float PanStartMs { get; set; } = 5890f;
    public float PanEndMs { get; set; } = 11890f;
    public float BoardXFrom { get; set; } = 100f;
    public float BoardXTo { get; set; } = -100f;
    public float FlashMs { get; set; } = 5900f;
    public float SirenMs { get; set; } = 10690f;
    public float FadeOutStartMs { get; set; } = 10890f;
    public float FadeOutEndMs { get; set; } = 11890f;
    public float EndMs { get; set; } = 13890f;

    public static IntroCutsceneData? Load(string rootPath, List<string> errors)
    {
        var path = Path.Combine(rootPath, "intro_cutscene.json");
        if (!File.Exists(path))
        {
            errors.Add("missing file: intro_cutscene.json");
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var data = new IntroCutsceneData
            {
                Background = root.GetProperty("background").GetString() ?? string.Empty,
                EndMs = root.GetProperty("endMs").GetSingle(),
            };
            var logo = root.GetProperty("logo");
            data.LogoImage = logo.GetProperty("image").GetString() ?? string.Empty;
            data.LogoMask = logo.GetProperty("mask").GetString() ?? string.Empty;
            data.LogoScaleFrom = logo.GetProperty("scaleFrom").GetSingle();
            data.LogoScaleTo = logo.GetProperty("scaleTo").GetSingle();
            data.LogoScaleStartMs = logo.GetProperty("scaleStartMs").GetSingle();
            data.LogoScaleEndMs = logo.GetProperty("scaleEndMs").GetSingle();
            data.LogoHoldUntilMs = logo.GetProperty("holdUntilMs").GetSingle();
            if (logo.TryGetProperty("darken", out var darken))
            {
                data.LogoDarkenAlpha = darken.GetProperty("alpha").GetInt32();
                data.LogoDarkenHeight = darken.GetProperty("height").GetInt32();
            }
            var presents = root.GetProperty("presents");
            data.PresentsTextKey = presents.GetProperty("textKey").GetString() ?? data.PresentsTextKey;
            data.PresentsFont = presents.GetProperty("font").GetString() ?? data.PresentsFont;
            if (presents.TryGetProperty("y", out var presentsY) && presentsY.ValueKind == JsonValueKind.Number)
                data.PresentsY = presentsY.GetSingle();
            data.PresentsStartMs = presents.GetProperty("startMs").GetSingle();
            data.PresentsFadeInMs = presents.GetProperty("fadeInMs").GetSingle();
            data.PresentsFadeOutStartMs = presents.GetProperty("fadeOutStartMs").GetSingle();
            data.PresentsEndMs = presents.GetProperty("endMs").GetSingle();
            var pan = root.GetProperty("pan");
            data.PanStartMs = pan.GetProperty("startMs").GetSingle();
            data.PanEndMs = pan.GetProperty("endMs").GetSingle();
            data.BoardXFrom = pan.GetProperty("boardXFrom").GetSingle();
            data.BoardXTo = pan.GetProperty("boardXTo").GetSingle();
            if (root.TryGetProperty("flash", out var flash))
                data.FlashMs = flash.GetProperty("ms").GetSingle();
            if (root.TryGetProperty("siren", out var siren))
                data.SirenMs = siren.GetProperty("ms").GetSingle();
            var fade = root.GetProperty("fadeOut");
            data.FadeOutStartMs = fade.GetProperty("startMs").GetSingle();
            data.FadeOutEndMs = fade.GetProperty("endMs").GetSingle();
            return data;
        }
        catch (Exception exception)
        {
            errors.Add($"intro_cutscene.json parse failed: {exception.Message}");
            return null;
        }
    }
}