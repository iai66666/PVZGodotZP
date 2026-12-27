using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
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
    /// <summary>
    /// v1.0.2: default ON only when the setting has never been saved (no config file / no
    /// video/widescreen16x9 key): a fresh install starts in 16:9. An existing config with an
    /// explicit video/widescreen16x9=false is always honoured — the value is read once at
    /// load and never force-enabled again. false = classic 4:3 (800x600); true = 16:9.
    /// </summary>
    public static bool Widescreen16x9 { get; set; } = true;
    /// <summary>r107: replace original startup_slice textures with the local HD repair pack mirror.
    /// Default OFF. Changing it is persisted here; a newly entered screen/level resolves the new
    /// mode (the main menu also rebuilds its assets when the More Settings page closes).</summary>
    public static bool HdTextures { get; set; }
    /// <summary>r109/r110: "Big Sun" difficulty option. Default OFF. Only PRODUCED sun values
    /// are doubled except the small 15-value Sun-shroom sun, which becomes 25 (SunValueRules).
    /// Starting sun and seed costs are never changed.</summary>
    public static bool BigSun { get; set; }
    /// <summary>r109: "Auto Collect" option. Default OFF. While ON, suns and money coins spawned
    /// in Battle immediately enter the original collected-flight state (same sound/animation).</summary>
    public static bool AutoCollect { get; set; }
    /// <summary>r160: "Extra Balance Adjustments" — master switch for the non-original,
    /// balance-only changes added by this port (currently the Threepeater edge-lane
    /// compensation). Default ON preserves the previous always-on behaviour; OFF restores the
    /// original game (the out-of-range outward head is skipped, so an edge volley is two peas).
    /// Persisted as gameplay/extra_balance_adjustments. The live value is held by
    /// ExtraBalanceOptions so the pure simulation rules can read it without a Godot dependency;
    /// this property is the persisted menu-side facade (load/save/toggle).</summary>
    public static bool ExtraBalanceAdjustments
    {
        get => ExtraBalanceOptions.Enabled;
        set => ExtraBalanceOptions.Enabled = value;
    }
    // r111: persisted frame-rate cap (30/60/120/240; default 60) and the global
    // bottom-left FPS/TPS readout toggle (default OFF). Applied by PerformanceDisplay.
    public static int PerformanceFpsLimit { get; set; } = PerformancePreferences.DefaultFpsLimit;
    public static bool ShowPerformanceStats { get; set; } = PerformancePreferences.ShowStatsByDefault;
    // r114: accessibility toggles on the same FPS & Display subpage. Both default ON; an old
    // menu_settings.cfg without these keys therefore keeps the original visuals.
    //   video/screen_shake    -> ScreenShakeEnabled: gates the new board ShakeBoard offset AND the
    //                            existing HouseEntry reanim shake and Plant::Animate body shake.
    //   video/explosion_flash -> ExplosionFlashEnabled: gates only the Doom purple / Ice blue
    //                            full-screen explosion flash (independent from screen shake).
    public static bool ScreenShakeEnabled { get; set; } = true;
    public static bool ExplosionFlashEnabled { get; set; } = true;

    // ---------------------------------------------------------------------
    // r109: rebindable battle hotkeys (persisted as key codes under [hotkeys]).
    // Actions 0..9 = seed slots 1..10, 10 = shovel, 11 = speed cycle
    // (r138: 100 -> 30 -> 200 -> 100 TPS; the config key stays "slow" for old files),
    // 12 = GLOBAL fullscreen (r113, default F11; config key fullscreen),
    // 13 = plant HP toggle (r138, default A; config key planthealth),
    // 14 = zombie HP toggle (r138, default S; config key zombiehealth).
    // Defaults: Key1..Key9, Key0, Q, Tab, F11, A, S.
    // ---------------------------------------------------------------------
    public const int HotkeySlotCount = 10;
    public const int HotkeyShovelIndex = 10;
    public const int HotkeySlowIndex = 11;
    // r113: action 12 is the GLOBAL fullscreen toggle (default F11; config key fullscreen).
    public const int HotkeyFullscreenIndex = 12;
    // r138: action 13/14 are the plant/zombie HP display toggles (defaults A / S).
    public const int HotkeyPlantHealthIndex = 13;
    public const int HotkeyZombieHealthIndex = 14;
    public const int HotkeyActionCount = 15;

    private static readonly Key[] s_defaultHotkeys =
    {
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5,
        Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0,
        Key.Q, Key.Tab, Key.F11, Key.A, Key.S,
    };
    private static readonly string[] s_hotkeyConfigKeys =
    {
        "slot1", "slot2", "slot3", "slot4", "slot5",
        "slot6", "slot7", "slot8", "slot9", "slot10",
        "shovel", "slow", "fullscreen", "planthealth", "zombiehealth",
    };
    private static readonly Key[] s_hotkeys = (Key[])s_defaultHotkeys.Clone();

    public static IReadOnlyList<Key> DefaultHotkeys => s_defaultHotkeys;
    public static IReadOnlyList<Key> Hotkeys => s_hotkeys;

    public static Key DefaultHotkey(int action) =>
        action >= 0 && action < HotkeyActionCount ? s_defaultHotkeys[action] : Key.None;

    public static Key GetHotkey(int action) =>
        action >= 0 && action < HotkeyActionCount ? s_hotkeys[action] : Key.None;

    public static void SetHotkey(int action, Key key)
    {
        if (action >= 0 && action < HotkeyActionCount)
            s_hotkeys[action] = key;
    }

    /// <summary>
    /// Assign <paramref name="key"/> to one hotkey action. If another action already owns that
    /// key the two bindings are swapped (the old key of <paramref name="action"/> moves to the
    /// conflicting action), so a successful assignment can never create a duplicate. Returns the
    /// conflicting action index (or -1 when no swap happened).
    /// </summary>
    public static int BindHotkey(int action, Key key)
    {
        if (action < 0 || action >= HotkeyActionCount)
            return -1;
        var previous = s_hotkeys[action];
        if (previous == key)
            return -1;
        var conflict = -1;
        if (key != Key.None)
        {
            for (var i = 0; i < HotkeyActionCount; i++)
            {
                if (i != action && s_hotkeys[i] == key)
                {
                    conflict = i;
                    break;
                }
            }
        }
        s_hotkeys[action] = key;
        if (conflict >= 0)
            s_hotkeys[conflict] = previous;
        return conflict;
    }

    public static void ClearHotkey(int action)
    {
        if (action >= 0 && action < HotkeyActionCount)
            s_hotkeys[action] = Key.None;
    }

    public static void ResetHotkeysToDefaults()
    {
        Array.Copy(s_defaultHotkeys, s_hotkeys, HotkeyActionCount);
    }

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
        // v1.0.2: only a missing key falls back to the new default (true). A saved false from
        // any previous version is a user choice and stays OFF on every launch.
        Widescreen16x9 = config.GetValue("video", "widescreen16x9", Widescreen16x9).AsBool();
        // r144: the More Settings HD Textures option was removed; old saved hd_textures values are ignored.
        HdTextures = false;
        BigSun = config.GetValue("gameplay", "big_sun", BigSun).AsBool();
        AutoCollect = config.GetValue("gameplay", "auto_collect", AutoCollect).AsBool();
        // r160: old menu_settings.cfg files predate this key -> default ON (previous behaviour).
        ExtraBalanceAdjustments = config.GetValue("gameplay", "extra_balance_adjustments", ExtraBalanceAdjustments).AsBool();
        var savedFpsLimit = config.GetValue("video", "max_fps", PerformancePreferences.DefaultFpsLimit);
        // Accept an integer or numeric-text value; unknown/corrupt tiers normalize to the
        // default 60 cap instead of becoming unlimited or crashing startup.
        PerformanceFpsLimit = savedFpsLimit.VariantType switch
        {
            Variant.Type.Int => PerformancePreferences.NormalizeFpsLimit(savedFpsLimit.AsInt32()),
            Variant.Type.Float => PerformancePreferences.NormalizeFpsLimit((int)Math.Round(savedFpsLimit.AsDouble())),
            Variant.Type.String => PerformancePreferences.TryParseFpsLimit(savedFpsLimit.AsString(), out var parsed)
                ? parsed : PerformancePreferences.DefaultFpsLimit,
            _ => PerformancePreferences.DefaultFpsLimit,
        };
        ShowPerformanceStats = config.GetValue("video", "show_perf_stats", ShowPerformanceStats).AsBool();
        ScreenShakeEnabled = config.GetValue("video", "screen_shake", ScreenShakeEnabled).AsBool();
        ExplosionFlashEnabled = config.GetValue("video", "explosion_flash", ExplosionFlashEnabled).AsBool();
        // r138: load every present field first; missing fields use their default. An old
        // menu_settings.cfg written before r138 has no planthealth/zombiehealth entries and may
        // already use A/S for something else: in that case the new action stays unbound instead
        // of silently stealing (duplicating) an existing user binding. Reset restores A/S.
        var loadedHotkeys = new Key[HotkeyActionCount];
        var fieldPresent = new bool[HotkeyActionCount];
        for (var i = 0; i < HotkeyActionCount; i++)
        {
            var fallback = s_defaultHotkeys[i];
            loadedHotkeys[i] = fallback;
            if (!config.HasSectionKey("hotkeys", s_hotkeyConfigKeys[i]))
                continue;
            fieldPresent[i] = true;
            var raw = config.GetValue("hotkeys", s_hotkeyConfigKeys[i], (long)fallback).AsInt64();
            loadedHotkeys[i] = raw < 0 ? fallback : (Key)raw;
        }
        for (var i = HotkeyPlantHealthIndex; i < HotkeyActionCount; i++)
        {
            if (fieldPresent[i] || loadedHotkeys[i] == Key.None)
                continue;
            var defaultValue = loadedHotkeys[i];
            for (var other = 0; other < HotkeyActionCount; other++)
            {
                if (other == i || loadedHotkeys[other] != defaultValue)
                    continue;
                loadedHotkeys[i] = Key.None;
                GD.Print($"MENU hotkeys legacy cfg: {s_hotkeyConfigKeys[i]} missing and default " +
                         $"{defaultValue} belongs to {s_hotkeyConfigKeys[other]}; left unbound");
                break;
            }
        }
        Array.Copy(loadedHotkeys, s_hotkeys, HotkeyActionCount);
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
        config.SetValue("video", "max_fps", PerformancePreferences.NormalizeFpsLimit(PerformanceFpsLimit));
        config.SetValue("video", "show_perf_stats", ShowPerformanceStats);
        config.SetValue("video", "screen_shake", ScreenShakeEnabled);
        config.SetValue("video", "explosion_flash", ExplosionFlashEnabled);
        config.SetValue("gameplay", "big_sun", BigSun);
        config.SetValue("gameplay", "auto_collect", AutoCollect);
        config.SetValue("gameplay", "extra_balance_adjustments", ExtraBalanceAdjustments);
        for (var i = 0; i < HotkeyActionCount; i++)
            config.SetValue("hotkeys", s_hotkeyConfigKeys[i], (long)s_hotkeys[i]);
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
