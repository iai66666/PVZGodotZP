using System;
using Godot;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>Persisted menu/audio settings (user:// only, no project settings changed).</summary>
public static class MenuSettings
{
    private const string ConfigPath = "user://menu_settings.cfg";
    private static bool _loaded;

    public static float MusicVolume { get; set; } = 0.55f;
    public static float SfxVolume { get; set; } = 0.7f;
    public static bool FullScreen { get; set; }
    public static bool Acceleration3D { get; set; } = true;
    /// <summary>r102: false = classic 4:3 (800x600, keep/fractional, black bars); true = 16:9 expand (content centered, side stage).</summary>
    public static bool Widescreen16x9 { get; set; }
    /// <summary>r107: replace original startup_slice textures with the local HD repair pack mirror.
    /// Default OFF. Changing it is persisted here; a newly entered screen/level resolves the new
    /// mode (the main menu also rebuilds its assets when the More Settings page closes).</summary>
    public static bool HdTextures { get; set; }

    public static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        var config = new ConfigFile();
        if (config.Load(ConfigPath) != Error.Ok)
            return;
        MusicVolume = Mathf.Clamp((float)config.GetValue("audio", "music", MusicVolume).AsDouble(), 0f, 1f);
        SfxVolume = Mathf.Clamp((float)config.GetValue("audio", "sfx", SfxVolume).AsDouble(), 0f, 1f);
        FullScreen = config.GetValue("video", "fullscreen", FullScreen).AsBool();
        Acceleration3D = config.GetValue("video", "acceleration3d", Acceleration3D).AsBool();
        Widescreen16x9 = config.GetValue("video", "widescreen16x9", Widescreen16x9).AsBool();
        HdTextures = config.GetValue("video", "hd_textures", HdTextures).AsBool();
    }

    /// <summary>Applies the persisted fullscreen flag at startup (capture runs stay windowed).</summary>
    public static void ApplySavedFullScreen()
    {
        if (MenuCapture.Requested || StartupFrameCapture.Enabled || !FullScreen)
            return;
        if (WidescreenLayout.IsFullscreenMode)
            return;
        // r108: funnel through WidescreenLayout so leaving this startup-fullscreen session
        // restores a real 16:9 client area when Widescreen16x9 is ON.
        WidescreenLayout.SetFullscreen(true, "startup-saved");
        GD.Print("MENU restored fullscreen setting");
    }

    public static void Save()
    {
        var config = new ConfigFile();
        config.SetValue("audio", "music", MusicVolume);
        config.SetValue("audio", "sfx", SfxVolume);
        config.SetValue("video", "fullscreen", FullScreen);
        config.SetValue("video", "acceleration3d", Acceleration3D);
        config.SetValue("video", "widescreen16x9", Widescreen16x9);
        config.SetValue("video", "hd_textures", HdTextures);
        var error = config.Save(ConfigPath);
        if (error != Error.Ok)
            GD.PushWarning($"[menu] could not save {ConfigPath}: {error}");
    }
}

/// <summary>
/// Menu audio routing: two global buses so the Music/Sound FX sliders affect
/// future BGM and the button click alike. The extracted PC assets only ship the
/// menu click as OGG (the title theme is an unsupported MO3), so no BGM is
/// started here; a Music-bus player can be added later without touching the UI.
/// </summary>
public static class MenuAudio
{
    public const string MusicBus = "Music";
    public const string SfxBus = "Sfx";

    private static AudioStream? _click;
    private static AudioStreamPlayer? _player;

    public static void Initialize(Node owner, MenuAssets assets)
    {
        MenuSettings.EnsureLoaded();
        EnsureBuses();
        if (_player != null && !GodotObject.IsInstanceValid(_player))
            _player = null;
        if (_player == null)
        {
            _player = new AudioStreamPlayer
            {
                Name = "MenuClick",
                Bus = new StringName(SfxBus),
                VolumeDb = 0f,
            };
            owner.AddChild(_player);
        }
        _click ??= assets.Sound("sounds/buttonclick.ogg");
        ApplyVolumes();
        GD.Print($"MENU audio buses music={AudioServer.GetBusIndex(new StringName(MusicBus))} " +
                 $"sfx={AudioServer.GetBusIndex(new StringName(SfxBus))} click={_click != null}");
    }

    public static void EnsureBuses()
    {
        if (AudioServer.GetBusIndex(new StringName(MusicBus)) < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, new StringName(MusicBus));
        }
        if (AudioServer.GetBusIndex(new StringName(SfxBus)) < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, new StringName(SfxBus));
        }
    }

    public static void ApplyVolumes()
    {
        SetBusVolume(MusicBus, MenuSettings.MusicVolume);
        SetBusVolume(SfxBus, MenuSettings.SfxVolume);
    }

    public static void SetMusicVolume(float value)
    {
        MenuSettings.MusicVolume = Mathf.Clamp(value, 0f, 1f);
        SetBusVolume(MusicBus, MenuSettings.MusicVolume);
        // r46: FOLEY_WINMUSIC (flags 0x08) follows MusicVolume at fixed Sfx gain (0x515460).
        AudioDirector.Instance?.RefreshMusicVolumeFoleys();
    }

    public static void SetSfxVolume(float value)
    {
        MenuSettings.SfxVolume = Mathf.Clamp(value, 0f, 1f);
        SetBusVolume(SfxBus, MenuSettings.SfxVolume);
        // r46: USES_MUSIC_VOLUME rows compensate the Sfx bus with MusicVolume/SfxVolume.
        AudioDirector.Instance?.RefreshMusicVolumeFoleys();
    }

    public static void SetBusVolume(string bus, float linear)
    {
        var index = AudioServer.GetBusIndex(new StringName(bus));
        if (index < 0)
            return;
        var silence = linear <= 0.0001f;
        AudioServer.SetBusMute(index, silence);
        AudioServer.SetBusVolumeDb(index, silence ? -80f : 20f * MathF.Log10(linear));
    }

    public static void PlayClick()
    {
        // Global autoload: a click still plays while the scene is being replaced.
        if (AudioDirector.Instance != null)
        {
            AudioDirector.Instance.PlayUiClick();
            return;
        }
        if (_click == null || _player == null || !GodotObject.IsInstanceValid(_player))
            return;
        _player.Stream = _click;
        _player.Play();
    }
}
