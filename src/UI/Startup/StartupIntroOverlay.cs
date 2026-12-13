using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Dynamic 1-0 intro, driven by the asset-pipeline intro_board.json /
/// intro_cutscene.json. The 43.2-49.6 segment is the original CutScene::DrawIntro
/// board (background3 pool + plants/zombies + scaled PvZ logo + pan + flash),
/// not a static collage image. Then the measured 51.7-60.5 level-intro house/lawn
/// (background1unsodded + SodRoll + PLAYERS_HOUSE + street zombies) runs.
/// </summary>
public partial class StartupIntroOverlay : Control
{
    private const float HouseStart = 14.1f;
    private const float HouseEnd = 22.9f;
    private const float SodStart = 20.1f;
    private const float SodEnd = 22.1f;
    private const float SodRowX = 19f;
    private const float SodRowY = 265f;
    private const float SodRowWidth = 771f;
    private const float SodRowHeight = 127f;

    private sealed class BoardPlant
    {
        public ReanimPlayer Player = null!;
        public Vector2 BasePosition;
    }

    private sealed class BoardZombie
    {
        public ReanimPlayer Player = null!;
        public ReanimPlayer? Accessory;
        public Vector2 BasePosition;
    }

    private StartupAssets _assets = null!;
    private IntroBoardData? _board;
    private IntroCutsceneData? _cutscene;
    private StartupStrings? _strings;
    private string _playerName = "REF!";
    private Texture2D? _boardBackground;
    private Texture2D? _poolWater;
    private Texture2D? _streetBackground;
    private Texture2D? _sodRow;
    private Texture2D? _logoTexture;
    private MenuFont? _presentsFont;
    private MenuFont? _houseFont;
    private ReanimDefinition? _sodDefinition;
    private ReanimPlayer? _sodRoll;
    private Sprite2D? _logo;
    private ColorRect? _logoDarken;
    private ColorRect? _flash;
    private ColorRect? _fade;
    private AudioStream? _hugeWave;
    private AudioStream? _siren;
    private readonly List<BoardPlant> _boardPlants = new();
    private readonly List<BoardZombie> _boardZombies = new();
    private readonly List<ReanimPlayer> _streetZombies = new();
    private static readonly Vector2[] StreetZombieWorldPositions =
    {
        new(1150f, 220f),
        new(1270f, 240f),
        new(1150f, 340f),
        new(1290f, 360f),
        new(1140f, 470f),
    };
    private float _elapsed;
    private bool _started;
    private bool _done;
    private bool _flashPlayed;
    private bool _sirenPlayed;
    private bool _boardActorsVisible;
    private bool _streetActorsVisible;

    public Action? Completed { get; set; }

    public void Initialize(StartupAssets assets, string playerName)
    {
        _assets = assets;
        _strings = assets.Strings;
        _playerName = playerName;
        _board = assets.IntroBoard;
        _cutscene = assets.IntroCutscene;
        if (_cutscene != null)
            RemapToReferenceTimeline(_cutscene);
        _boardBackground = _board != null ? assets.Texture(_board.Background) : null;
        // Original pak has a 720x159 pool.jpg. The current startup_slice omits it; if
        // present, draw it over background3's white pool placeholder. Never fake water.
        if (assets.HasFile("images/pool.jpg"))
            _poolWater = assets.Texture("images/pool.jpg");
        _streetBackground = assets.Texture("images/background1unsodded.jpg");
        _sodRow = assets.Texture("images/sod1row_masked.png");
        _logoTexture = assets.Texture("title_logo.png");
        if (_cutscene != null)
            _presentsFont = assets.Font(_cutscene.PresentsFont);
        _houseFont = assets.Font("HouseofTerror28");
        _sodDefinition = assets.Reanim("SodRoll");
        _hugeWave = assets.Sound("hugewave.ogg");
        _siren = assets.Sound("siren.ogg");
        _started = true;
        GD.Print($"STARTUP intro board assets plants={_board?.Plants.Count ?? 0} zombies={_board?.Zombies.Count ?? 0} fonts presents={_cutscene?.PresentsFont ?? "?"} house=HouseofTerror28");
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        if (_logoTexture != null)
        {
            _logo = new Sprite2D
            {
                Name = "PvZLogo",
                Texture = _logoTexture,
                Centered = true,
                Position = new Vector2(400f, 300f),
                ZIndex = 100,
                Visible = false,
            };
            AddChild(_logo);
        }
        _logoDarken = new ColorRect
        {
            Name = "LogoDarken",
            Position = new Vector2(0f, 300f - (_cutscene?.LogoDarkenHeight ?? 150) * 0.5f),
            Size = new Vector2(800f, _cutscene?.LogoDarkenHeight ?? 150),
            Color = new Color(0f, 0f, 0f, (_cutscene?.LogoDarkenAlpha ?? 128) / 255f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 90,
            Visible = false,
        };
        AddChild(_logoDarken);
        _flash = new ColorRect
        {
            Name = "Flash",
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
            Color = Colors.White,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 200,
            Visible = false,
        };
        AddChild(_flash);
        _fade = new ColorRect
        {
            Name = "Fade",
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
            Color = new Color(0f, 0f, 0f, 0f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 210,
            Visible = false,
        };
        AddChild(_fade);
        BuildBoardActors();
        BuildStreetActors();
        QueueRedraw();
    }

    /// <summary>
    /// The clean reference gives 43.6-49.6 as the whole board segment. The
    /// PvZ-Portable CutScene constants (13.89s / logo 5.5-5.9 / fade 10.89-11.89)
    /// are structure-only; remap them onto 37.6-43.2 presents, 43.2-43.6 logo,
    /// 43.6-49.6 board, 49.6-51.7 black, 51.7-60.5 level intro.
    /// </summary>
    private static void RemapToReferenceTimeline(IntroCutsceneData c)
    {
        c.PresentsStartMs = 1000f;
        c.PresentsFadeInMs = 1300f;
        c.PresentsFadeOutStartMs = 4800f;
        c.PresentsEndMs = 5600f;
        c.LogoScaleStartMs = 5600f;
        c.LogoScaleEndMs = 6000f;
        c.LogoHoldUntilMs = 12000f;
        c.PanStartMs = 6000f;
        c.PanEndMs = 12000f;
        c.BoardXFrom = 100f;
        c.BoardXTo = -100f;
        c.FlashMs = 6000f;
        c.SirenMs = 10800f;
        c.FadeOutStartMs = 11000f;
        c.FadeOutEndMs = 12000f;
        c.EndMs = 12000f;
    }

    private void BuildBoardActors()
    {
        if (_board == null)
            return;
        foreach (var plant in _board.Plants)
        {
            var definition = _assets.Reanim(plant.Reanim);
            if (definition == null || definition.Animations.Count == 0)
                continue;
            var animation = definition.FindAnimation("anim_full_idle") ?? definition.FindAnimation("anim_idle") ?? definition.Animations[0];
            var player = new ReanimPlayer
            {
                Name = "IntroPlant_" + plant.GridX + "_" + plant.GridY,
                ZIndex = 60 + plant.GridY,
                Visible = false,
            };
            AddChild(player);
            player.Configure(definition, animation.Name, loop: true, speed: 1f);
            var basePosition = new Vector2(40f + plant.GridX * 80f, 100f + plant.GridY * 80f);
            player.Position = basePosition;
            _boardPlants.Add(new BoardPlant { Player = player, BasePosition = basePosition });
        }

        foreach (var zombie in _board.Zombies)
        {
            var definition = _assets.Reanim(zombie.Reanim);
            if (definition == null || definition.Animations.Count == 0)
                continue;
            var animation = definition.FindAnimation("anim_walk") ?? definition.Animations[0];
            var player = new ReanimPlayer
            {
                Name = "IntroZombie_" + zombie.Row + "_" + (int)zombie.X,
                ZIndex = 40 + zombie.Row,
                Visible = false,
            };
            AddChild(player);
            player.HiddenTracks.Add("anim_cone");
            player.HiddenTracks.Add("anim_bucket");
            player.Configure(definition, animation.Name, loop: true, speed: 1f);
            var basePosition = new Vector2(zombie.X - 180f, 100f + zombie.Row * 80f);
            player.Position = basePosition;

            // Do NOT overlay a second ReanimPlayer for cone/pail: playing anim_cone/anim_bucket
            // draws the whole body at that animation span, producing duplicate zombies.
            // The walk player has the accessory tracks hidden, so no fake cones/pails.
            _boardZombies.Add(new BoardZombie { Player = player, Accessory = null, BasePosition = basePosition });
        }
    }

    private void BuildStreetActors()
    {
        if (_sodDefinition != null)
        {
            _sodRoll = new ReanimPlayer { Name = "SodRoll", ZIndex = 120, Visible = false };
            AddChild(_sodRoll);
            _sodRoll.Configure(_sodDefinition, _sodDefinition.Animations[0].Name, loop: false, speed: 1f);
            _sodRoll.Pause();
        }
        var zombieDefinition = _assets.Reanim("Zombie");
        if (zombieDefinition == null || zombieDefinition.Animations.Count == 0)
            return;
        var walk = zombieDefinition.FindAnimation("anim_walk") ?? zombieDefinition.Animations[0];
        for (var i = 0; i < StreetZombieWorldPositions.Length; i++)
        {
            var zombie = new ReanimPlayer
            {
                Name = "StreetZombie" + i,
                ZIndex = 10,
                Position = StreetZombieWorldPositions[i],
                Visible = false,
            };
            AddChild(zombie);
            zombie.HiddenTracks.Add("anim_cone");
            zombie.HiddenTracks.Add("anim_bucket");
            zombie.Configure(zombieDefinition, walk.Name, loop: true, speed: 1f);
            _streetZombies.Add(zombie);
        }
    }

    public override void _Process(double delta)
    {
        if (!_started || _done)
            return;
        StartupFrameCapture.Tick(this, delta);
        _elapsed += (float)delta;
        UpdateIntroActors();
        QueueRedraw();
        if (_elapsed >= HouseEnd)
        {
            _done = true;
            GD.Print($"STARTUP intro complete elapsed={_elapsed:F2}s");
            Completed?.Invoke();
        }
    }

    private void UpdateIntroActors()
    {
        if (_cutscene == null)
            return;
        var t = _elapsed;
        var logoStart = _cutscene.LogoScaleStartMs / 1000f;
        var logoEnd = _cutscene.LogoScaleEndMs / 1000f;
        var panStart = _cutscene.PanStartMs / 1000f;
        var panEnd = _cutscene.PanEndMs / 1000f;
        var fadeStart = _cutscene.FadeOutStartMs / 1000f;
        var fadeEnd = _cutscene.FadeOutEndMs / 1000f;
        var cutsceneEnd = _cutscene.EndMs / 1000f;

        var boardVisible = t >= logoEnd && t < cutsceneEnd;
        var pan = t < panStart ? _cutscene.BoardXFrom :
            t >= panEnd ? _cutscene.BoardXTo :
            Mathf.Lerp(_cutscene.BoardXFrom, _cutscene.BoardXTo, (t - panStart) / Mathf.Max(0.001f, panEnd - panStart));

        if (_logo != null)
        {
            var logoVisible = t >= logoStart && t < fadeEnd;
            _logo.Visible = logoVisible;
            if (logoVisible)
            {
                var scale = t < logoEnd
                    ? Mathf.Lerp(_cutscene.LogoScaleFrom, _cutscene.LogoScaleTo, (t - logoStart) / Mathf.Max(0.001f, logoEnd - logoStart))
                    : _cutscene.LogoScaleTo;
                _logo.Scale = new Vector2(scale, scale);
                _logo.Position = new Vector2(400f, 300f);
            }
        }
        if (_logoDarken != null)
            _logoDarken.Visible = t >= logoEnd && t < fadeEnd;

        if (_flash != null)
        {
            var flashAt = _cutscene.FlashMs / 1000f;
            var flashAge = t - flashAt;
            _flash.Visible = flashAge >= 0f && flashAge < 0.22f;
            if (_flash.Visible)
                _flash.Color = new Color(1f, 1f, 1f, Mathf.Clamp(1f - flashAge / 0.22f, 0f, 1f));
            if (!_flashPlayed && flashAge >= 0f)
            {
                _flashPlayed = true;
                PlaySound(_hugeWave);
            }
        }
        if (!_sirenPlayed && t >= _cutscene.SirenMs / 1000f)
        {
            _sirenPlayed = true;
            PlaySound(_siren);
        }
        if (_fade != null)
        {
            var fadeAlpha = t < fadeStart ? 0f : Mathf.Clamp((t - fadeStart) / Mathf.Max(0.001f, fadeEnd - fadeStart), 0f, 1f);
            _fade.Visible = t >= fadeStart && t < fadeEnd;
            _fade.Color = new Color(0f, 0f, 0f, t >= fadeEnd ? 0f : fadeAlpha);
        }

        if (_boardActorsVisible != boardVisible)
        {
            _boardActorsVisible = boardVisible;
            foreach (var plant in _boardPlants)
                plant.Player.Visible = boardVisible;
            foreach (var zombie in _boardZombies)
            {
                zombie.Player.Visible = boardVisible;
                if (zombie.Accessory != null)
                    zombie.Accessory.Visible = boardVisible;
            }
        }
        if (boardVisible)
        {
            foreach (var plant in _boardPlants)
                plant.Player.Position = plant.BasePosition + new Vector2(pan, 0f);
            foreach (var zombie in _boardZombies)
            {
                var position = zombie.BasePosition + new Vector2(pan, 0f);
                zombie.Player.Position = position;
                if (zombie.Accessory != null)
                    zombie.Accessory.Position = position;
            }
        }

        var houseVisible = t >= HouseStart;
        if (_streetActorsVisible != houseVisible)
        {
            _streetActorsVisible = houseVisible;
            foreach (var street in _streetZombies)
                street.Visible = houseVisible;
        }
        if (houseVisible)
        {
            var cameraX = CameraX(t);
            for (var i = 0; i < _streetZombies.Count; i++)
                _streetZombies[i].Position = StreetZombieWorldPositions[i] + new Vector2(cameraX, 0f);
        }

        if (_sodRoll != null)
        {
            if (t >= SodStart && t < SodEnd && !_sodRoll.Visible)
            {
                _sodRoll.Visible = true;
                _sodRoll.Play(_sodDefinition?.Animations[0].Name ?? "anim_all", loop: false, speed: 1f);
            }
            if (t >= SodEnd)
                _sodRoll.Visible = false;
        }
    }

    private float PanX(float t)
    {
        if (_cutscene == null)
            return 0f;
        var start = _cutscene.PanStartMs / 1000f;
        var end = _cutscene.PanEndMs / 1000f;
        if (t < start)
            return _cutscene.BoardXFrom;
        if (t >= end)
            return _cutscene.BoardXTo;
        return Mathf.Lerp(_cutscene.BoardXFrom, _cutscene.BoardXTo, (t - start) / Mathf.Max(0.001f, end - start));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0f, 0f, 800f, 600f), Colors.Black);
        if (_cutscene == null || _board == null)
            return;
        var presentsStart = _cutscene.PresentsStartMs / 1000f;
        var presentsEnd = _cutscene.PresentsEndMs / 1000f;
        var logoStart = _cutscene.LogoScaleStartMs / 1000f;
        if (_elapsed < presentsEnd)
        {
            StartupFrameCapture.Mark("intro_presents");
            DrawPresents(presentsStart);
            return;
        }
        if (_elapsed < _cutscene.LogoScaleEndMs / 1000f)
        {
            StartupFrameCapture.Mark("intro_logo");
            return;
        }
        if (_elapsed < _cutscene.FadeOutEndMs / 1000f)
        {
            StartupFrameCapture.Mark("intro_board");
            DrawBoardBackground();
            return;
        }
        if (_elapsed < HouseStart)
        {
            StartupFrameCapture.Mark("intro_black");
            return;
        }
        StartupFrameCapture.Mark(_elapsed >= SodStart ? "intro_sod" : "intro_house");
        DrawHouse();
    }

    private void DrawPresents(float presentsStart)
    {
        if (_presentsFont == null || _cutscene == null || _strings == null)
            return;
        var text = _strings.Get(_cutscene.PresentsTextKey);
        if (string.IsNullOrEmpty(text))
            return;
        var tMs = _elapsed * 1000f;
        var alpha = 0f;
        if (tMs >= _cutscene.PresentsStartMs && tMs <= _cutscene.PresentsEndMs)
        {
            if (tMs < _cutscene.PresentsStartMs + _cutscene.PresentsFadeInMs)
                alpha = Smooth((tMs - _cutscene.PresentsStartMs) / Mathf.Max(1f, _cutscene.PresentsFadeInMs));
            else if (tMs > _cutscene.PresentsFadeOutStartMs)
                alpha = 1f - Smooth((tMs - _cutscene.PresentsFadeOutStartMs) / Mathf.Max(1f, _cutscene.PresentsEndMs - _cutscene.PresentsFadeOutStartMs));
            else
                alpha = 1f;
        }
        if (alpha <= 0.001f)
            return;
        _presentsFont.DrawCentered(this, text, new Vector2(400f, _cutscene.PresentsY - 15f), 1f,
            new Color(1f, 1f, 1f, alpha));
    }

    private void DrawBoardBackground()
    {
        if (_boardBackground == null || _board == null || _cutscene == null)
            return;
        var pan = PanX(_elapsed);
        var sourceX = -_board.BackgroundOffsetX - pan;
        DrawTextureRectRegion(_boardBackground, new Rect2(0f, 0f, 800f, 600f),
            new Rect2(sourceX, 0f, 800f, 600f), Colors.White);
        if (_poolWater != null)
            DrawTextureRect(_poolWater, new Rect2(247f + _board.BackgroundOffsetX + pan, 282f, 720f, 159f), false);
    }

    private void DrawHouse()
    {
        var cameraX = CameraX(_elapsed);
        if (_streetBackground != null)
        {
            var source = new Rect2(-cameraX, 0f, 800f, 600f);
            DrawTextureRectRegion(_streetBackground, new Rect2(0f, 0f, 800f, 600f), source, Colors.White);
        }

        if (_houseFont != null && _strings != null)
        {
            var alpha = _elapsed < 17.0f ? 1f : 1f - Smooth((_elapsed - 17.0f) / 0.8f);
            if (alpha > 0.001f)
            {
                var text = _strings.PlayerHouse(_playerName);
                _houseFont.DrawCenteredWithOutline(this, text, new Vector2(385f, 500f), 0.85f,
                    new Color(1f, 1f, 0.9f, alpha), Colors.Black, 1);
            }
        }

        var progress = Mathf.Clamp((_elapsed - SodStart) / (SodEnd - SodStart), 0f, 1f);
        if (progress > 0f && _sodRow != null)
        {
            var width = SodRowWidth * progress;
            DrawTextureRectRegion(_sodRow, new Rect2(SodRowX, SodRowY, width, SodRowHeight),
                new Rect2(0f, 0f, width, SodRowHeight), Colors.White);
        }
    }

    private static float CameraX(float elapsed)
    {
        if (elapsed < 14.9f)
            return 0f;
        if (elapsed < 16.4f)
            return Mathf.Lerp(0f, -214f, Smooth((elapsed - 14.9f) / 1.5f));
        if (elapsed < 18.4f)
            return Mathf.Lerp(-214f, -600f, Smooth((elapsed - 16.4f) / 2.0f));
        if (elapsed < 20.1f)
            return Mathf.Lerp(-600f, -220f, Smooth((elapsed - 18.4f) / 1.7f));
        return -220f;
    }

    private void PlaySound(AudioStream? stream)
    {
        if (stream == null)
            return;
        var player = new AudioStreamPlayer { Stream = stream, Bus = new StringName("Sfx") };
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}