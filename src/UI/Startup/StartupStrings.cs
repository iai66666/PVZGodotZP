using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>Loads the original localized startup strings used by the 1-0 intro.</summary>
public sealed class StartupStrings
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public static StartupStrings? Load(string rootPath, List<string> errors)
    {
        var relative = Path.Combine("text", "startup_strings.json");
        var path = Path.Combine(rootPath, relative);
        if (!File.Exists(path))
        {
            errors.Add("missing file: text/startup_strings.json");
            return null;
        }
        try
        {
            var strings = new StartupStrings();
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                    strings._values[property.Name] = property.Value.GetString() ?? string.Empty;
            }
            return strings;
        }
        catch (Exception exception)
        {
            errors.Add($"text/startup_strings.json parse failed: {exception.Message}");
            return null;
        }
    }

    public string Get(string key) => _values.TryGetValue(key, out var value) ? value : string.Empty;

    public string PlayerHouse(string playerName)
    {
        var template = Get("PLAYERS_HOUSE");
        if (string.IsNullOrEmpty(template))
            template = "{PLAYER}'s House";
        var houseName = playerName.TrimEnd('!');
        return template.Replace("{PLAYER}", houseName, StringComparison.Ordinal);
    }
}