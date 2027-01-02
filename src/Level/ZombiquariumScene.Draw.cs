using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class ZombiquariumScene
{
    // ---- layers
    private ZenSceneLayer _backdropLayer = null!;
    private ZenSceneLayer _wavesOverlayLayer = null!;
    private ZenSceneLayer _bottomUiLayer = null!;
    private ZenSceneLayer _shadowLayer = null!;
    private Node2D _zombieLayer = null!;
    private ZenSceneLayer _brainLayer = null!;
    private ZenSceneLayer _awardFxLayer = null!;
    private Node2D _particleLayer = null!;
    private ParticleStateLayer _screenFlashLayer = null!;
    private readonly List<ParticleEffectState> _screenFlashes = new();
    private int _screenFlashSpawnCount;
    internal int ScreenFlashSpawnCount => _screenFlashSpawnCount;
    internal int ActiveScreenFlashCount => _screenFlashes.Count;
    private Node2D _sunLayer = null!;
    private ZenSceneLayer _awardCoinLayer = null!;
    private ZenSceneLayer _topUiLayer = null!;
    private Node2D _fanoutLayer = null!;
    private ZenSceneLayer _fadeLayer = null!;
    private ZenSceneLayer _dialogLayer = null!;
    private ZenSceneLayer _dialogUnderLayer = null!;
    private ReanimPlayer? _pauseDialogZombie;

    // ---- views
    private sealed class ZombieView
    {
        public ReanimPlayer? Player;
        public int AnimSerial;
        public ZombiquariumAnim Anim;
        public float AppliedRate;
    }
    private readonly Dictionary<int, ZombieView> _zombieViews = new();
    private readonly Dictionary<int, SunSprite> _sunViews = new();
    private readonly Dictionary<int, CoinSprite> _coinViews = new();
    private sealed class PlantingFx { public ParticleEffectState State = null!; public ParticleEffectNode Node = null!; }
    private readonly List<PlantingFx> _plantingFx = new();
    private readonly LevelAwardParticles _awardParticles = new();
    private readonly Mt19937 _fxRng = new(0x5A0B1C0Du);
    private int _seenPlantingSerial;
    private int _seenAwardSerial;

    // ---- assets
    private Texture2D? _aquariumTex, _wavesideTex, _wavecenterTex, _overlayTex, _seedBankTex;
    // v1.1.2: the two purchase packets use the same resolver/renderer as every card packet.
    private RuntimeSeedPacketRenderer? _packetRenderer;
    private Texture2D? _brainTex, _shadowTex, _arrowTex, _trophyTex, _moneyBagTex, _sunflowerTex;
    private Texture2D? _awardBackTex, _seedButtonTex, _seedButtonGlowTex, _seedButton2Tex, _seedButton2GlowTex;
    private Texture2D? _coinGlowTex, _goldDollarTex, _awardGlowTex, _star40Tex, _raysStarTex;
    private Texture2D? _dialogTl, _dialogTm, _dialogTr, _dialogCl, _dialogCm, _dialogCr, _dialogBl, _dialogBm, _dialogBr, _dialogHeader;
    // v1.1.4 V114-save: tall-bottom slices for the 506x344 ContinueDialog frame.
    private Texture2D? _dialogBigBl, _dialogBigBm, _dialogBigBr;
    private ReanimDefinition? _zombieDef, _sunDef, _coinGoldDef, _coinDiamondDef;
    private MenuFont? _fontSun, _fontPrice, _fontProgress, _fontLevelLabel, _fontAdvice, _fontTitle, _fontDialogTitle, _fontDialogBody, _fontAwardName, _fontBody, _fontButton, _fontSmallButton, _fontGameOverBody;
    private MenuFont? _house16FillFont;
    private bool _house16FillFontAttempted;

    private static readonly Color SunMoneyBlack = Colors.Black;
    private static readonly Color ProgressTextColor = new(224f / 255f, 187f / 255f, 98f / 255f, 1f);
    private static readonly Color AwardTitleGold = new(213f / 255f, 159f / 255f, 43f / 255f, 1f);
    private static readonly Color AwardDescriptionInk = new(40f / 255f, 50f / 255f, 90f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);
    private static readonly Color AdviceTextColor = new(253f / 255f, 245f / 255f, 173f / 255f, 1f);

    private float WsOffsetX => WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
    private Vector2 WsLeftHud(Vector2 contentPoint) => contentPoint + new Vector2(WsOffsetX, 0f);
    private Vector2 WsRightHud(Vector2 contentPoint) => contentPoint - new Vector2(WsOffsetX, 0f);
    private Rect2 WsSpan() => WidescreenLayout.VisibleSpanInContent(GetViewport().GetVisibleRect().Size);

    // CN V2 strings for the 1051 keys this scene uses (cn_shared LawnStrings.json). StartupLocalization's
    // zh-Hans table does not carry all challenge keys, so the same original translations are held here.
    private static readonly Dictionary<string, string> ChineseText = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ZOMBIQUARIUM"] = "僵尸水族馆",
        ["ADVICE_ZOMBIQUARIUM_CLICK_TO_FEED"] = "点击鱼缸给僵尸喂食",
        ["ADVICE_ZOMBIQUARIUM_COLLECT_SUN"] = "需要得到{SCORE}点阳光才能通过这关",
        ["ADVICE_ZOMBIQUARIUM_BUY_SNORKEL"] = "点击购买更多的潜水僵尸！",
        ["ADVICE_ZOMBIQUARIUM_CLICK_TROPHY"] = "点击战利品来完成关卡！",
        ["ADVICE_ALMOST_THERE"] = "就要成功了！",
        ["ZOMBIQUARIUM_DEATH_MESSAGE"] = "你的宠物僵尸已经全部死亡了！",
        ["ZOMBIQUARIUM_SNORKLE_TOOLTIP"] = "购买潜水僵尸",
        ["ZOMBIQUARIUM_TROPHY_TOOLTIP"] = "购买奖杯",
        ["GAME_PAUSED"] = "游戏暂停",
        ["BACK_TO_GAME"] = "返回游戏",
        ["MENU_BUTTON"] = "菜单",
        ["TRY_AGAIN"] = "再次尝试",
        ["MAIN_MENU_BUTTON"] = "主菜单",
        ["AWARD_MAIN_MENU_BUTTON"] = "主菜单",
        ["GOT_TROPHY"] = "你得到了一座奖杯！",
        ["TROPHY"] = "奖杯",
        ["CHALLENGE_UNLOCKED"] = "你已经解锁了一个新的迷你游戏！",
        ["GET_MORE_TROPHIES"] = "继续努力得到更多的奖杯",
        ["BEAT_GAME_MESSAGE1"] = "你获得了金向日葵作为战利品",
        ["BEAT_GAME_MESSAGE2"] = "哇哦！你集齐了所有的道具！现在是时候挑战无尽的试炼了！还有别忘了时不时去一趟你的禅境花园浇浇花锄锄草！",
        ["GOLD_SUNFLOWER_TROPHY"] = "金向日葵奖杯",
        // v1.0.28 M24: CN_V2 reference mg_zombiquarium_b.png bottom progress reads
        // 『僵尸水族馆 50/1000 太阳』 (the advice sentence still uses 阳光, matching its own
        // key). cn_shared/prototype used 太阳 for Slot but 阳光 here was a port choice.
        ["SUN"] = "太阳",
    };

    private string Loc(string key, string fallback)
    {
        if (_loc?.IsChinese == true && ChineseText.TryGetValue(key, out var chinese)) return chinese;
        var value = _loc?.Get(key, fallback);
        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    private string LocText(string key, string fallback) => Loc(key, fallback).Trim();

    private string LocalizedChallengeName() => LocText("ZOMBIQUARIUM", "Zombiquarium");

    private Texture2D? Img(string relative)
    {
        var tex = _assets.Texture("images/" + relative);
        return tex;
    }

    private Texture2D? LoadReanimTexture(string relative)
    {
        try
        {
            var path = _assets.ReanimLibrary?.ResolveImagePath(relative);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var image = Image.LoadFromFile(path);
            if (image == null || image.IsEmpty()) return null;
            return ImageTexture.CreateFromImage(image);
        }
        catch
        {
            return null;
        }
    }

    private void LoadVisualAssets()
    {
        _zombieDef = _assets.Reanim("Zombie_snorkle");
        _sunDef = _assets.Reanim("Sun");
        _coinGoldDef = _assets.Reanim("Coin_gold");
        _coinDiamondDef = _assets.Reanim("Diamond");
        _aquariumTex = Img("aquarium1.jpg");
        _wavesideTex = Img("waveside.png");
        _wavecenterTex = Img("wavecenter.png");
        _overlayTex = Img("Background_greenhouse_overlay.jpg");
        _seedBankTex = TransparentEdgeBleed.Load(Img("SeedBank.png"), "SeedBank.png", this);
        _packetRenderer = new RuntimeSeedPacketRenderer(new LevelAssets(), GameDataLoader.LoadEmbedded());
        _brainTex = Img("Brain.png");
        _shadowTex = Img("plantshadow2.png");
        _arrowTex = Img("DownArrow.png");
        _trophyTex = Img("trophy_hi_res.png");
        _moneyBagTex = Img("moneybag_hi_res.png");
        _sunflowerTex = Img("Sunflower_trophy_gold.png");
        _awardBackTex = Img("AwardScreen_Back.jpg");
        _seedButtonTex = Img("SeedChooser_Button.png");
        _seedButtonGlowTex = Img("SeedChooser_Button_Glow.png");
        _seedButton2Tex = Img("SeedChooser_Button2.png");
        _seedButton2GlowTex = Img("SeedChooser_Button2_Glow.png");
        _dialogTl = Img("dialog_topleft.png");
        _dialogTm = Img("dialog_topmiddle.png");
        _dialogTr = Img("dialog_topright.png");
        _dialogCl = Img("dialog_centerleft.png");
        _dialogCm = Img("dialog_centermiddle.png");
        _dialogCr = Img("dialog_centerright.png");
        _dialogBl = Img("dialog_bottomleft.png");
        _dialogBm = Img("dialog_bottommiddle.png");
        _dialogBr = Img("dialog_bottomright.png");
        _dialogBigBl = Img("dialog_bigbottomleft.png");
        _dialogBigBm = Img("dialog_bigbottommiddle.png");
        _dialogBigBr = Img("dialog_bigbottomright.png");
        _dialogHeader = Img("dialog_header.png");
        _coinGlowTex = LoadReanimTexture("reanim/CoinGlow.png");
        _goldDollarTex = LoadReanimTexture("reanim/coin_gold_dollar.png");
        _awardGlowTex = LoadReanimTexture("AwardPickupGlow.png");
        _star40Tex = Img("Star40.png");
        _raysStarTex = Img("AwardRays_star.png");
        var chinese = _loc?.IsChinese == true;
        _fontSun = _assets.Font("ContinuumBold14") ?? _loc?.SmallFont;
        // v1.1.8 v118-fonts (r95-seedpacket): CN_V2 packet cost digits are cn12 (cell_w, ascent 12).
        _fontPrice = _loc?.IsChinese == true
            ? _assets.Font("cn12") ?? _loc?.SmallFont
            : _assets.Font("Pico129") ?? _loc?.SmallFont;
        _fontProgress = _assets.Font("DwarvenTodcraft12") ?? _loc?.SmallFont;
        // v1.1.8 v118-fonts: Board::DrawLevel FONT_HOUSEOFTERROR16. The slice's default page is
        // the outline mask only; load the visible fill page (same as the LevelScene HUD label
        // and Slot Machine advice). CN uses cn36 x 1/2 (cell_w) at draw time.
        _fontLevelLabel = HouseOfTerror16FillFont() ?? _loc?.SmallFont;
        _fontAdvice = chinese
            ? _assets.Font("cn36") ?? _loc?.HintFont ?? _assets.Font("HouseofTerror28")
            : _assets.Font("HouseofTerror28") ?? _loc?.HintFont;
        // v1.1.8 v118-fonts: AwardScreen title is FONT_DWARVENTODCRAFT24 in 1051; its CN face
        // is cn24b x 24/26 (drawn at 24/26 scale in DrawAwardScreen), not cn36.
        _fontTitle = chinese
            ? _assets.Font("cn24b") ?? _loc?.HintFont ?? _assets.Font("DwarvenTodcraft24")
            : _assets.Font("DwarvenTodcraft24") ?? _loc?.HintFont;
        // v1.0.28 M07 + v1.1.8 v118-fonts: LawnDialog headers use the 24px CN face cn24b
        // (drawn 24/26 and shifted 10px left by DrawZqDialogTitle); CN dialog bodies are cn13
        // with the 1051 DwarvenTodcraft15 24px line spacing. EN keeps Dw24/Dw15.
        _fontDialogTitle = chinese
            ? _assets.Font("cn24b") ?? _loc?.HintFont ?? _assets.Font("DwarvenTodcraft24")
            : _assets.Font("DwarvenTodcraft24") ?? _loc?.HintFont;
        _fontDialogBody = chinese
            ? _assets.Font("cn13") ?? _loc?.SmallFont
            : _assets.Font("DwarvenTodcraft15") ?? _loc?.SmallFont;
        // v1.0.28 M19 / V128-46: AwardScreen DrawBottom name line Font_DWARVENTODCRAFT18YELLOW
        // (NOT DwarvenTodcraft15, which is only the start-button face). CN uses cn19 like the
        // LevelScene award name line.
        _fontAwardName = chinese
            ? _assets.Font("cn19") ?? _assets.Font("cn15") ?? _loc?.SmallFont
            : _assets.Font("DwarvenTodcraft18Yellow") ?? _assets.Font("DwarvenTodcraft18") ?? _loc?.SmallFont;
        _fontBody = chinese
            ? _assets.Font("cn15") ?? _assets.Font("cn19") ?? _loc?.SmallFont
            : _assets.Font("BrianneTod16") ?? _loc?.SmallFont;
        // v1.1.8 v118-fonts: AwardScreen primary button label uses FONT_DWARVENTODCRAFT15 ->
        // CN cn13 (FONT_MAPPING.md §3), not the port OptionsFont cn15.
        _fontButton = chinese
            ? _assets.Font("cn13") ?? _assets.Font("cn19") ?? _loc?.SmallFont
            : _assets.Font("DwarvenTodcraft15") ?? _loc?.SmallFont;
        _fontSmallButton = chinese
            ? _assets.Font("cn12") ?? _loc?.SmallFont
            : _assets.Font("BrianneTod12") ?? _loc?.SmallFont;
        _fontGameOverBody = chinese
            ? _assets.Font("cn13") ?? _loc?.SmallFont
            : _assets.Font("DwarvenTodcraft15") ?? _loc?.SmallFont;
        if (_zombieDef?.FindAnimation("anim_aquarium_swim") == null ||
            _zombieDef?.FindAnimation("anim_aquarium_bite") == null ||
            _zombieDef?.FindAnimation("anim_aquarium_death") == null)
            GD.PushWarning("ZOMBIQUARIUM: Zombie_snorkle aquarium animations missing");
    }

    private void BuildLayers()
    {
        _backdropLayer = new ZenSceneLayer { Name = "Backdrop", ZIndex = -100, DrawAction = DrawBackdropLayer };
        AddChild(_backdropLayer);
        _wavesOverlayLayer = new ZenSceneLayer
        {
            Name = "WavesOverlay", ZIndex = 0, DrawAction = DrawWavesOverlayLayer,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_wavesOverlayLayer);
        _bottomUiLayer = new ZenSceneLayer { Name = "BottomUi", ZIndex = 0, DrawAction = DrawBottomUiLayer };
        AddChild(_bottomUiLayer);
        _shadowLayer = new ZenSceneLayer { Name = "Shadows", ZIndex = 1, DrawAction = DrawShadowsLayer };
        AddChild(_shadowLayer);
        _zombieLayer = new Node2D { Name = "Zombies", ZIndex = 2 };
        AddChild(_zombieLayer);
        _brainLayer = new ZenSceneLayer { Name = "Brains", ZIndex = 3, DrawAction = DrawBrainsLayer };
        AddChild(_brainLayer);
        _awardFxLayer = new ZenSceneLayer { Name = "AwardFx", ZIndex = 3, DrawAction = DrawAwardFxLayer };
        AddChild(_awardFxLayer);
        _particleLayer = new Node2D { Name = "PlantParticles", ZIndex = 3 };
        AddChild(_particleLayer);
        _sunLayer = new Node2D { Name = "Suns", ZIndex = 4 };
        AddChild(_sunLayer);
        _awardCoinLayer = new ZenSceneLayer { Name = "AwardCoin", ZIndex = 4, DrawAction = DrawAwardCoinLayer };
        AddChild(_awardCoinLayer);
        // Challenge::SpawnLevelAward 2267: PARTICLE_SCREEN_FLASH at (400,300), RENDER_LAYER_TOP
        // (above all board actors/coins, below UI_TOP). screen_flash is particleFlags 512, so the
        // layer must opt into PARTICLE_FULLSCREEN emitters. ZIndex 5 and added before _topUiLayer
        // keeps it underneath the HUD (same-z siblings draw in tree order).
        _screenFlashLayer = new ParticleStateLayer
        {
            Name = "ScreenFlash",
            ZIndex = 5,
            IncludeFullscreenParticles = true,
            // particles.json imageFile paths are relative to images/ (e.g. particles/WhitePixel.png);
            // StartupAssets.Texture needs the images/ prefix (MenuAssets resolves images/<file>).
            TextureResolver = path => _assets.Texture("images/" + path),
            Source = () => _screenFlashes,
        };
        AddChild(_screenFlashLayer);
        _topUiLayer = new ZenSceneLayer { Name = "TopUi", ZIndex = 5, DrawAction = DrawTopUiLayer };
        AddChild(_topUiLayer);
        _fanoutLayer = new Node2D { Name = "FanoutCoins", ZIndex = 8 };
        AddChild(_fanoutLayer);
        _fadeLayer = new ZenSceneLayer { Name = "ScreenFade", ZIndex = 30, DrawAction = DrawFadeLayer };
        AddChild(_fadeLayer);
        // v1.0.28 M09: 1051 LawnApp::DoPauseDialog adds the Zombie_paper anim_idle ReanimationWidget
        // between the dialog frame and the dialog front (title/buttons). LevelScene already
        // implements it; the dedicated Zombiquarium scene never drew it. Layer 39 draws the frame,
        // the child ReanimPlayer draws above it, and _dialogLayer (40) draws the title/button.
        _dialogUnderLayer = new ZenSceneLayer { Name = "DialogUnder", ZIndex = 39, DrawAction = DrawDialogUnderLayer };
        AddChild(_dialogUnderLayer);
        var paperDefinition = _assets.Reanim("Zombie_paper");
        if (paperDefinition != null)
        {
            _pauseDialogZombie = new ReanimPlayer
            {
                Name = "PauseDialogZombie",
                Position = new Vector2(337f, 220f),
                ZIndex = 0,
                Tint = Colors.White,
                Opacity = 1f,
                AutoAdvance = true,
                Visible = false,
                ProcessMode = ProcessModeEnum.Always,
            };
            _dialogUnderLayer.AddChild(_pauseDialogZombie);
            try
            {
                _pauseDialogZombie.Configure(paperDefinition, "anim_idle", loop: true, speed: 1f);
                _pauseDialogZombie.SeekFramePosition(0f);
            }
            catch (Exception exception)
            {
                GD.PushWarning($"ZOMBIQUARIUM pause Zombie_paper configure failed: {exception.Message}");
                _pauseDialogZombie.QueueFree();
                _pauseDialogZombie = null;
            }
        }
        else
        {
            GD.PushWarning("ZOMBIQUARIUM pause Zombie_paper reanim missing");
        }
        _dialogLayer = new ZenSceneLayer { Name = "Dialogs", ZIndex = 40, DrawAction = DrawDialogLayer };
        AddChild(_dialogLayer);
        QueueAllRedraws();
    }

    private void QueueAllRedraws()
    {
        _backdropLayer?.QueueRedraw();
        _wavesOverlayLayer?.QueueRedraw();
        _bottomUiLayer?.QueueRedraw();
        _shadowLayer?.QueueRedraw();
        _brainLayer?.QueueRedraw();
        _awardFxLayer?.QueueRedraw();
        _awardCoinLayer?.QueueRedraw();
        _topUiLayer?.QueueRedraw();
        _fadeLayer?.QueueRedraw();
        _dialogLayer?.QueueRedraw();
    }

    // ---------------------------------------------------------------- views

    private void SyncViews()
    {
        if (!_started) return;
        SyncZombieViews();
        SyncSunViews();
        SyncCoinViews();
        QueueAllRedraws();
    }

    private void SyncZombieViews()
    {
        if (_zombieDef == null) return;
        var alive = new HashSet<int>();
        var fps = _zombieDef.Fps > 0f ? _zombieDef.Fps : 12f;
        foreach (var z in _sim.Zombies)
        {
            if (z.Removed) continue;
            alive.Add(z.Id);
            if (!_zombieViews.TryGetValue(z.Id, out var view))
            {
                var player = new ReanimPlayer { Name = $"Snorkel{z.Id}", AutoAdvance = false, ZIndex = 0 };
                _zombieLayer.AddChild(player);
                player.Configure(_zombieDef, "anim_aquarium_swim", loop: true, speed: z.AnimRateFps / fps);
                view = new ZombieView { Player = player, AnimSerial = 1, Anim = ZombiquariumAnim.Swim, AppliedRate = z.AnimRateFps };
                _zombieViews[z.Id] = view;
            }
            if (view.Player == null) continue;
            if (view.AnimSerial != z.AnimSerial || view.Anim != z.Anim)
            {
                var animName = z.Anim switch
                {
                    ZombiquariumAnim.Bite => "anim_aquarium_bite",
                    ZombiquariumAnim.Death => "anim_aquarium_death",
                    _ => "anim_aquarium_swim",
                };
                if (_zombieDef.FindAnimation(animName) != null)
                    view.Player.Play(animName, loop: z.Anim == ZombiquariumAnim.Swim, speed: z.AnimRateFps / fps);
                view.AnimSerial = z.AnimSerial;
                view.Anim = z.Anim;
                view.AppliedRate = z.AnimRateFps;
            }
            else if (z.Anim == ZombiquariumAnim.Swim && MathF.Abs(view.AppliedRate - z.AnimRateFps) > 0.001f)
            {
                view.Player.Speed = z.AnimRateFps / fps;
                view.AppliedRate = z.AnimRateFps;
            }
            // Zombie::UpdateReanim 5211-5267 + GetDrawPos 5807-5810: the reanim sits at
            // mPos + (15, -8), flipped and shifted +90 while facing right (IsWalkingBackwards).
            var backwards = z.IsWalkingBackwards;
            view.Player.Position = new Vector2(z.PosX + 15f + (backwards ? 90f : 0f), z.PosY - 8f);
            view.Player.Scale = new Vector2(backwards ? -1f : 1f, 1f);
            // Zombie::DrawReanim 5624-5629: health < 100 gets the aquarium green tint/additive.
            if (z.BodyHealth < 100)
            {
                var green = new Color(100f / 255f, 150f / 255f, 25f / 255f, 1f);
                view.Player.SetColorOverride(green, green);
            }
            else
            {
                view.Player.SetColorOverride(Colors.White, Colors.Black);
            }
            // Zombie::DrawReanim 5581-5584: fade alpha clamp(255*mZombieFade/10,0,255).
            float alpha = 1f;
            if (z.FadeCounter >= 0) alpha = Mathf.Clamp(z.FadeCounter / 10f, 0f, 1f);
            view.Player.Opacity = alpha;
        }
        if (_zombieViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _zombieViews.Keys) if (!alive.Contains(id)) (stale ??= new List<int>()).Add(id);
            if (stale != null)
            {
                foreach (var id in stale)
                {
                    if (_zombieViews[id].Player is { } p && GodotObject.IsInstanceValid(p)) p.QueueFree();
                    _zombieViews.Remove(id);
                }
            }
        }
    }

    private void SyncSunViews()
    {
        if (_sunDef == null) return;
        var alive = new HashSet<int>();
        foreach (var sun in _sim.Suns)
        {
            alive.Add(sun.Id);
            if (!_sunViews.TryGetValue(sun.Id, out var view))
            {
                view = new SunSprite { Name = $"Sun{sun.Id}" };
                _sunLayer.AddChild(view);
                view.Configure(_sunDef);
                _sunViews[sun.Id] = view;
            }
            view.Apply(sun, new Vector2(ZombiquariumSimulation.SunCollectTargetX, ZombiquariumSimulation.SunCollectTargetY));
        }
        if (_sunViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _sunViews.Keys) if (!alive.Contains(id)) (stale ??= new List<int>()).Add(id);
            if (stale != null)
            {
                foreach (var id in stale) { _sunViews[id].QueueFree(); _sunViews.Remove(id); }
            }
        }
    }

    private void SyncCoinViews()
    {
        var alive = new HashSet<int>();
        foreach (var coin in _sim.Coins)
        {
            if (coin.FadeTicks > 0 && coin.Collected == false && coin.Age > 200) { }
            var def = coin.Kind == CoinKind.Diamond ? _coinDiamondDef : coin.Kind == CoinKind.Gold ? _coinGoldDef : null;
            if (def == null) continue;
            alive.Add(coin.Id);
            if (!_coinViews.TryGetValue(coin.Id, out var view))
            {
                view = new CoinSprite { Name = $"Coin{coin.Id}" };
                _fanoutLayer.AddChild(view);
                view.Configure(coin, def, _coinGlowTex, _goldDollarTex, _awardGlowTex);
                _coinViews[coin.Id] = view;
            }
            view.Apply(coin, new Vector2(ZombiquariumSimulation.CoinCollectTargetX, ZombiquariumSimulation.CoinCollectTargetY));
        }
        if (_coinViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _coinViews.Keys) if (!alive.Contains(id)) (stale ??= new List<int>()).Add(id);
            if (stale != null)
            {
                foreach (var id in stale) { _coinViews[id].QueueFree(); _coinViews.Remove(id); }
            }
        }
    }

    private void SpawnPlantingParticle(float x, float y)
    {
        if (!ParticleCatalog.TryGet("planting_pool", out var definition))
        {
            GD.PushWarning("ZOMBIQUARIUM: planting_pool particle missing");
            return;
        }
        var state = new ParticleEffectState(definition, x, y, _fxRng.NextUInt32());
        var node = new ParticleEffectNode { Name = "PlantingPoolFx", ZIndex = 0 };
        _particleLayer.AddChild(node);
        node.Configure(state, _assets.ReanimLibrary, null, 0);
        node.ManualStep = true;
        _plantingFx.Add(new PlantingFx { State = state, Node = node });
    }

    /// <summary>Advance the SpawnLevelAward PARTICLE_SCREEN_FLASH states once per 100 Hz tick.
    /// Newly spawned states wait for their first presented frame (same contract as
    /// LevelRuntime.BeghouledScreenFlashes / ParticleStateLayer).</summary>
    private void AdvanceScreenFlashesOneTick()
    {
        for (var i = _screenFlashes.Count - 1; i >= 0; i--)
        {
            var state = _screenFlashes[i];
            if (!state.HasPresentedFirstFrame) continue;
            state.Step();
            if (state.Finished) _screenFlashes.RemoveAt(i);
        }
    }

    /// <summary>Challenge::SpawnLevelAward 2267: AddTodParticle(400,300,TOP,PARTICLE_SCREEN_FLASH).</summary>
    private void SpawnAwardScreenFlash()
    {
        if (!ParticleCatalog.TryGet("screen_flash", out var definition))
        {
            GD.PushWarning("ZOMBIQUARIUM: screen_flash particle missing");
            return;
        }
        _screenFlashes.Add(new ParticleEffectState(definition, 400f, 300f, _fxRng.NextUInt32()));
        _screenFlashSpawnCount++;
    }

    private void AdvancePlantingParticlesOneTick()
    {
        for (var i = _plantingFx.Count - 1; i >= 0; i--)
        {
            var fx = _plantingFx[i];
            if (fx.Node == null || !GodotObject.IsInstanceValid(fx.Node)) { _plantingFx.RemoveAt(i); continue; }
            fx.Node.AdvanceOneTick();
            if (fx.State.Finished)
            {
                fx.Node.QueueFree();
                _plantingFx.RemoveAt(i);
            }
        }
    }

    // ---------------------------------------------------------------- draw: backdrop / bottom UI

    private void DrawBackdropLayer(CanvasItem canvas)
    {
        if (!_started)
        {
            canvas.DrawRect(new Rect2(0, 0, RefWidth, RefHeight), new Color(0.05f, 0.07f, 0.05f));
            if (_fontAdvice != null)
                _fontAdvice.DrawCentered(canvas, "Zombiquarium failed: " + _failureText, new Vector2(400, 300), 0.6f, Colors.White);
            return;
        }
        if (_aquariumTex != null) ZenBackdropDraw.Draw(canvas, _aquariumTex, WsOffsetX);
        else canvas.DrawRect(WsSpan(), new Color(0.12f, 0.3f, 0.18f));
    }

    private void DrawWavesOverlayLayer(CanvasItem canvas)
    {
        if (!_started) return;
        // Board::DrawUIBottom 7356-7377: waves then the static additive greenhouse overlay.
        var frame = Math.Abs((_sim.Tick / 8) % 22 - 11);
        var sy = frame * 27f;
        if (_wavesideTex != null)
            canvas.DrawTextureRectRegion(_wavesideTex, new Rect2(0f, 40f, 160f, 27f), new Rect2(0f, sy, 160f, 27f));
        if (_wavecenterTex != null)
            for (var i = 0; i < 3; i++)
                canvas.DrawTextureRectRegion(_wavecenterTex, new Rect2(160f + i * 160f, 40f, 160f, 27f), new Rect2(0f, sy, 160f, 27f));
        if (_wavesideTex != null)
        {
            // TodDrawImageCelScaled(IMAGE_WAVESIDE, 800, 40, 0, aWaveTime, -1, 1) mirrored right edge.
            canvas.DrawSetTransform(new Vector2(800f, 0f), 0f, new Vector2(-1f, 1f));
            canvas.DrawTextureRectRegion(_wavesideTex, new Rect2(0f, 40f, 160f, 27f), new Rect2(0f, sy, 160f, 27f));
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        if (_overlayTex != null) ZenBackdropDraw.Draw(canvas, _overlayTex, WsOffsetX);
    }

    private void DrawBottomUiLayer(CanvasItem canvas)
    {
        if (!_started) return;
        var left = new Vector2(-WsOffsetX, 0f);
        canvas.DrawSetTransform(left, 0f, Vector2.One);
        if (_seedBankTex != null)
            canvas.DrawTextureRect(_seedBankTex, new Rect2(0f, 0f, 446f, 87f), false, Colors.White);
        // Board::InitLevel 1552-1556 / SeedPacket.cpp 292-293: centralized special-card
        // definitions (seeds.png cels 7/8) drawn by the shared packet resolver/renderer.
        DrawPacket(canvas, SnorkelPacketX, PacketY, "ZOMBIQUARIUM_SNORKEL", ZombiquariumSimulation.SnorkelCost);
        DrawPacket(canvas, TrophyPacketX, PacketY, "ZOMBIQUARIUM_TROPHY", ZombiquariumSimulation.TrophyCost);
        // SeedBank::Draw 964-972: money label at advance centre x=34, baseline 78, ContinuumBold14,
        // red while mOutOfMoneyCounter>0 && counter%20<10; shows max(mSunMoney,0).
        if (_fontSun != null)
        {
            var red = _sim.OutOfMoneyCounter > 0 && _sim.OutOfMoneyCounter % 20 < 10;
            var text = Math.Max(_sim.SunMoney, 0).ToString();
            _fontSun.DrawCentered(canvas, text, new Vector2(39f, 73.5f), 1f, red ? new Color(1f, 0f, 0f) : SunMoneyBlack);
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawPacket(CanvasItem canvas, float x, float y, string specialCardId, int cost)
    {
        if (_packetRenderer == null) return;
        var affordable = _sim.CanTakeSunMoney(cost);
        var style = affordable
            ? SeedPacketStyle.Normal
            : new SeedPacketStyle(0f, SeedPacketLayout.UnaffordableGrayness, true);
        // v1.1.2: resolver supplies cel 7/8 + no illustration + ShowPrice, renderer draws the
        // base/price with the same geometry/price formula as SeedPacket::DrawSeedPacket.
        _packetRenderer.Draw(canvas, specialCardId, new Vector2(x, y), 1f, style, _fontPrice,
            displayCostOverride: cost);
    }

    // ---------------------------------------------------------------- draw: entities

    private void DrawShadowsLayer(CanvasItem canvas)
    {
        if (!_started || _shadowTex == null) return;
        foreach (var z in _sim.Zombies)
        {
            if (z.Removed || z.IsDeadOrDying) continue; // HasShadow false while dying
            // Zombie::DrawShadow 9354-9360 + SNORKEL 9435-9445 + night type 1: IMAGE_PLANTSHADOW2
            // centred at (mPosX + (backwards ? -2 : 35), mPosY + 5 + 92).
            var backwards = z.IsWalkingBackwards;
            var cx = z.PosX + (backwards ? -2f : 35f);
            var cy = z.PosY + 5f + 92f;
            canvas.DrawTextureRect(_shadowTex, new Rect2(cx - 43f, cy - 18f, 86f, 36f), false, Colors.White);
        }
    }

    private void DrawBrainsLayer(CanvasItem canvas)
    {
        if (!_started || _brainTex == null) return;
        foreach (var brain in _sim.Brains)
        {
            if (brain.Removed) continue;
            canvas.DrawTextureRect(_brainTex, new Rect2(brain.PosX, brain.PosY, _brainTex.GetWidth(), _brainTex.GetHeight()), false, Colors.White);
        }
    }

    private void DrawAwardFxLayer(CanvasItem canvas)
    {
        if (!_started) return;
        _awardParticles.DrawStars(canvas, _sim.Tick, _star40Tex, _raysStarTex);
    }

    private void DrawAwardCoinLayer(CanvasItem canvas)
    {
        if (!_started || _sim.AwardCoin is not { } award) return;
        if (award.Kind == ZombiquariumAwardKind.MoneyBag && _moneyBagTex != null)
        {
            var scale = 0.5f * award.Scale;
            var w = _moneyBagTex.GetWidth() * scale;
            var h = _moneyBagTex.GetHeight() * scale;
            var cx = award.PosX - award.Width / 2f;
            var cy = award.PosY - award.Height / 2f;
            canvas.DrawTextureRect(_moneyBagTex, new Rect2(cx - w / 2f, cy - h / 2f, w, h), false, Colors.White);
        }
        else if (award.Kind == ZombiquariumAwardKind.Trophy && _trophyTex != null)
        {
            var scale = 0.5f * award.Scale;
            var w = _trophyTex.GetWidth() * scale;
            var h = _trophyTex.GetHeight() * scale;
            var cx = award.PosX - award.Width / 2f;
            var cy = award.PosY - award.Height / 2f;
            canvas.DrawTextureRect(_trophyTex, new Rect2(cx - w / 2f, cy - h / 2f, w, h), false, Colors.White);
        }
        else if (award.Kind == ZombiquariumAwardKind.GoldSunflower && _sunflowerTex != null)
        {
            var scale = 0.6f * award.Scale;
            var w = _sunflowerTex.GetWidth() * scale;
            var h = _sunflowerTex.GetHeight() * scale;
            canvas.DrawTextureRect(_sunflowerTex, new Rect2(award.PosX - 5f - w / 2f, award.PosY - h / 2f, w, h), false, Colors.White);
        }
    }

    // ---------------------------------------------------------------- draw: top UI

    private void DrawTopUiLayer(CanvasItem canvas)
    {
        if (!_started) return;
        var right = new Vector2(WsOffsetX, 0f);
        canvas.DrawSetTransform(right, 0f, Vector2.One);
        // Board::DrawTopRightUI: in-game menu stone button.
        var menuLabel = LocText("MENU_BUTTON", _loc?.IsChinese == true ? "菜单" : "Menu");
        var menuHover = MenuButtonRect.HasPoint(WsRightHud(_pointer));
        var menuDown = _paused && menuHover;
        StoneButtonArt.Draw(canvas, MenuButtonRect, menuLabel, menuDown, menuHover, _loc?.IsChinese == true,
            name => _assets.Texture("images/" + name), name => _assets.Font(name), CnGreen, CnGreenHover);
        var hasMeter = _sim.ProgressMeterWidth != 0;
        if (hasMeter) DrawProgressMeter(canvas);
        DrawLevelLabel(canvas, hasMeter);
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        DrawAdvice(canvas);
        DrawTutorialArrow(canvas);
        DrawPacketTooltip(canvas);
    }

    /// <summary>Board::UpdateToolTip / ToolTipWidget: pale yellow box, 1 px black border, PICO129/cn12 ink.</summary>
    private void DrawPacketTooltip(CanvasItem canvas)
    {
        if (_hoverPacket < 0 || _hoverPacket > 1 || _packetHoverTicks < 30 || _paused) return;
        var key = _hoverPacket == 0 ? "ZOMBIQUARIUM_SNORKLE_TOOLTIP" : "ZOMBIQUARIUM_TROPHY_TOOLTIP";
        var fallback = _hoverPacket == 0 ? "Buy Snorkel Zombie" : "Buy Trophy";
        var text = Loc(key, fallback);
        var font = _loc?.IsChinese == true ? _loc.SmallFont ?? _fontPrice : _fontPrice;
        if (font == null || text.Length == 0) return;
        const float ascent = 12f;
        var width = font.Measure(text, 1f) + 10f;
        var height = ascent + 6f;
        var packetX = _hoverPacket == 0 ? SnorkelPacketX : TrophyPacketX;
        var x = packetX + (PacketWidth - width) * 0.5f - WsOffsetX;
        var y = PacketY + PacketHeight;
        canvas.DrawRect(new Rect2(x, y, width, height), new Color(1f, 1f, 200f / 255f, 1f));
        canvas.DrawRect(new Rect2(x, y, width - 1f, height - 1f), Colors.Black, false, 1f);
        font.DrawCentered(canvas, text, new Vector2(x + width * 0.5f, y + 1f + ascent * 0.5f + 1f), 1f, Colors.Black);
    }

    private void DrawProgressMeter(CanvasItem canvas)
    {
        // Board::DrawProgressMeter 6677-6769 with IMAGE_FLAGMETER 158x54 (two 158x27 cels).
        var frame = Img("FlagMeter.png");
        var clipWidth = (int)MathF.Round(143f * _sim.ProgressMeterWidth / 150f, MidpointRounding.AwayFromZero);
        if (frame != null)
        {
            canvas.DrawTextureRectRegion(frame, new Rect2(600f, 575f, 158f, 27f), new Rect2(0f, 0f, 158f, 27f));
            if (clipWidth > 0)
            {
                var source = new Rect2(158f - clipWidth - 7f, 27f, clipWidth, 27f);
                var dest = new Rect2(158f - clipWidth + 593f, 575f, clipWidth, 27f);
                canvas.DrawTextureRectRegion(frame, dest, source);
            }
        }
        var plaque = Img("FlagMeterLevelProgress.png");
        if (plaque != null) canvas.DrawTextureRect(plaque, new Rect2(638f, 589f, 86f, 11f), false, Colors.White);
        // Text "%d / %d %s" at x = 600 + celWidth/2 = 679, baseline 589, DwarvenTodcraft12, (224,187,98).
        // v1.3.0 v130-numeric-display: denominator is ZombiquariumSimulation.WinningScore,
        // the same constant the win/tutorial state machine compares SunMoney against.
        var sunWord = LocText("SUN", _loc?.IsChinese == true ? "太阳" : "sun");
        var text = ProgressMeterText(_sim.SunMoney, sunWord);
        var font = _loc?.IsChinese == true ? _assets.Font("cn12") ?? _fontProgress : _fontProgress;
        DrawFontBaselineCentered(canvas, font, text, 679f, 589f, 1f, ProgressTextColor);
    }

    /// <summary>v1.3.0 v130-numeric-display: progress label shared by draw + selftest. The
    /// denominator is the single runtime winning threshold (ZombiquariumSimulation.WinningScore),
    /// never a display-side copy.</summary>
    internal static string ProgressMeterText(int sunMoney, string sunWord)
    {
        var pct = Math.Clamp(sunMoney, 0, ZombiquariumSimulation.WinningScore);
        return $"{pct} / {ZombiquariumSimulation.WinningScore} {sunWord}";
    }

    /// <summary>v1.3.0 v130-numeric-display: {SCORE} advice token = WinningScore.</summary>
    internal static string ResolveAdviceScore(string template) =>
        template.Replace("{SCORE}", ZombiquariumSimulation.WinningScore.ToString(CultureInfo.InvariantCulture));

    private void DrawLevelLabel(CanvasItem canvas, bool hasMeter)
    {
        // Board::DrawLevel 6800-6852: challenge name; x=593 when the progress meter is visible else 780;
        // baseline y=595; FONT_HOUSEOFTERROR16; colour (224,187,98); DS_ALIGN_RIGHT.
        var text = LocalizedChallengeName();
        var rightX = hasMeter ? 593f : 780f;
        if (_loc?.IsChinese == true)
        {
            // v1.1.8 v118-fonts: FONT_HOUSEOFTERROR16 in CN_V2 is gdi42 font3 (cn36) at 1/2 with
            // cell_w advances (same mapping already validated for the Slot Machine advice).
            // The old cn15 was the options face, not HouseofTerror16.
            if (_assets.Font("cn36") is not { } cnLabelFont) return;
            const float cnScale = 0.5f;
            const float cnBaseline = 590f; // 2px outline reproduces the CN_V2 capture bbox y572..597
            var advance = CnV2FontText.Measure(cnLabelFont, text, cnScale);
            var bounds = cnLabelFont.InkBounds(text, cnScale);
            // Right-aligned by the gdi42 cell advance (+3px overhang measured in CN_V2).
            CnV2FontText.DrawWithOutline(canvas, cnLabelFont, text,
                new Vector2(rightX - advance + 3f + bounds.Left, cnBaseline + bounds.Top), cnScale,
                ProgressTextColor, Colors.Black, 2);
            return;
        }
        var font = _fontLevelLabel;
        if (font == null) return;
        DrawFontBaseline(canvas, font, text, rightX - font.Measure(text, 1f), 595f, 1f, ProgressTextColor);
    }

    private void DrawAdvice(CanvasItem canvas)
    {
        // MessageWidget::Draw MESSAGE_STYLE_HINT_TALL_FAST: band y476 h100 black alpha 128, text
        // colour (253,245,173) pulsing 192..255 over 75 ticks. Only shown while duration > 0.
        if (_sim.AdviceTicksRemaining <= 0 || string.IsNullOrEmpty(_sim.AdviceKey)) return;
        var key = _sim.AdviceKey;
        var fallback = key switch
        {
            "ADVICE_ZOMBIQUARIUM_CLICK_TO_FEED" => "Click on tank to feed zombies",
            "ADVICE_ZOMBIQUARIUM_COLLECT_SUN" => "Get {SCORE} sun to pass the level",
            "ADVICE_ALMOST_THERE" => "Almost there!",
            "ADVICE_ZOMBIQUARIUM_BUY_SNORKEL" => "Click to buy more snorkel zombies!",
            "ADVICE_ZOMBIQUARIUM_CLICK_TROPHY" => "Click on the trophy to complete the level!",
            _ => key,
        };
        var text = ResolveAdviceScore(Loc(key, fallback));
        if (string.IsNullOrEmpty(text)) return;
        var span = WsSpan();
        var centreX = span.GetCenter().X;
        const float bandY = 476f;
        const float bandHeight = 100f;
        canvas.DrawRect(new Rect2(span.Position.X, bandY, span.Size.X, bandHeight), new Color(0f, 0f, 0f, 128f / 255f));
        var font = _fontAdvice;
        if (font == null) return;
        var cnV2 = _loc?.IsChinese == true;
        var scale = cnV2 ? CnV2FontText.AdviceScale : 1f;
        var lines = WrapLines(font, text.Replace("\r", string.Empty).Trim(), span.Size.X / scale)
            .SelectTrimmedNonEmpty();
        if (lines.Count == 0) return;
        var lineSpacing = font.LineHeight * scale;
        var glyphHeight = AdviceGlyphHeight(font) * scale;
        var inkBlock = glyphHeight + (lines.Count - 1) * lineSpacing;
        var bounds0 = font.InkBounds(lines[0], scale);
        float firstInkTop;
        if (cnV2)
        {
            firstInkTop = bandY + MathF.Floor((bandHeight - inkBlock) * 0.5f + CnV2FontText.AdviceYAdjust);
        }
        else
        {
            var blockHeight = inkBlock - AscentPadding;
            var shift = (int)((bandHeight - blockHeight) / 2f);
            var firstOriginY = bandY - 4f + shift + (font.Base - AscentPadding);
            firstInkTop = firstOriginY + bounds0.Top;
        }
        var color = AdviceTextColorAt(_sim.Tick);
        for (var i = 0; i < lines.Count; i++)
        {
            var bounds = font.InkBounds(lines[i], scale);
            var inkLeft = cnV2
                ? centreX - CnV2FontText.Measure(font, lines[i], scale) * 0.5f + bounds.Left + CnV2FontText.AdviceXAdjust
                : centreX - (bounds.Right - bounds.Left) * 0.5f;
            var inkTop = firstInkTop + i * lineSpacing + (bounds.Top - bounds0.Top);
            if (cnV2) CnV2FontText.DrawWithOutline(canvas, font, lines[i], new Vector2(inkLeft, inkTop), scale, color, Colors.Black, 1);
            else font.Draw(canvas, lines[i], new Vector2(inkLeft, inkTop), scale, color);
        }
    }

    private const float AscentPadding = 3f;

    private static float AdviceGlyphHeight(MenuFont font)
    {
        var bounds = font.InkBounds("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", 1f);
        return bounds.Bottom - bounds.Top;
    }

    private static int AdviceAlphaAt(int mainCounter)
    {
        // AnimateCurve(75,0,mainCounter%75,192,255,CURVE_BOUNCE_SLOW_MIDDLE).
        var age = ((mainCounter % 75) + 75) % 75;
        var t = 1f - age / 75f;
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return (int)MathF.Round(192f + 63f * warped, MidpointRounding.AwayFromZero);
    }

    private static Color AdviceTextColorAt(int mainCounter) =>
        new(253f / 255f, 245f / 255f, 173f / 255f, AdviceAlphaAt(mainCounter) / 255f);

    private void DrawTutorialArrow(CanvasItem canvas)
    {
        if (_sim.TutorialArrowPacket < 0 || _sim.TutorialArrowPacket > 1 || _arrowTex == null) return;
        // TutorialArrowShow -> PARTICLE_SEED_PACKET_PICK anchored at packet (x,y), emitter (25,80),
        // arrow texture DownArrow.png vertically flipped, tint (255,230,102), 0..10 px bob over 40 ticks.
        var left = new Vector2(-WsOffsetX, 0f);
        canvas.DrawSetTransform(left, 0f, Vector2.One);
        var packetX = _sim.TutorialArrowPacket == 0 ? SnorkelPacketX : TrophyPacketX;
        var phase = (_sim.Tick % 40) / 40f;
        var t = phase <= 0.5f ? phase * 2f : (1f - phase) * 2f;
        var weak = t * t * (3f - 2f * t);
        var center = new Vector2(packetX + 25f, PacketY + 80f + 10f * weak);
        canvas.DrawSetTransform(center, 0f, new Vector2(1f, -1f));
        canvas.DrawTexture(_arrowTex, new Vector2(-_arrowTex.GetWidth() * 0.5f, -_arrowTex.GetHeight() * 0.5f),
            new Color(1f, 0.9f, 0.4f, 1f));
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // ---------------------------------------------------------------- draw: fade / dialogs / award

    private void DrawFadeLayer(CanvasItem canvas)
    {
        if (!_started || _showAwardScreen) return;
        var fade = _sim.FadeCounter;
        if (fade < 0) return;
        // Board::DrawFadeOut 7299-7314: anAlpha=AnimateCurve(200,0,mBoardFadeOutCounter,0,255), white.
        var alpha = Mathf.Clamp((200 - fade) / 200f, 0f, 1f);
        if (alpha <= 0f) return;
        canvas.DrawRect(WsSpan(), new Color(1f, 1f, 1f, alpha));
    }

    private void DrawDialogLayer(CanvasItem canvas)
    {
        if (!_started) return;
        if (_resumePrompt) { DrawResumeDialogFront(canvas); return; }
        if (_showAwardScreen) { DrawAwardScreen(canvas); return; }
        if (_lostDialog) { DrawGameOverDialog(canvas); return; }
        if (_paused) DrawPauseDialog(canvas);
    }

    /// <summary>v1.0.28 M09: dialog background below the Zombie_paper (LevelScene _pauseZombieLayer).</summary>
    private void DrawDialogUnderLayer(CanvasItem canvas)
    {
        // v1.1.4 V114-save: the ContinueDialog overlays the paused board; its frame lives on
        // this under layer, with the front layer drawing text and stone buttons above it.
        var show = _started && !_lostDialog && !_showAwardScreen && (_paused || _resumePrompt);
        if (_pauseDialogZombie != null)
            _pauseDialogZombie.Visible = show;
        if (!show) return;
        if (_resumePrompt)
        {
            var dialog = _confirmResumeRestart ? ResumeRestartConfirmRect : ResumePromptDialogRect;
            DrawNativeDialogFrame(canvas, dialog, tallBottom: !_confirmResumeRestart);
            return;
        }
        DrawNativeDialogFrame(canvas, PauseDialogRect);
    }

    private void DrawNativeDialogFrame(CanvasItem canvas, Rect2 dialog, bool tallBottom = false)
    {
        // LawnDialog::Draw: thirteen dialog tiles. top row headerOffset=45; center rows 54 high;
        // bottom row 112/114 high; header plaque 187x64 at ((w-187)/2 - 5, 0).
        var bl = tallBottom && _dialogBigBl != null && _dialogBigBm != null && _dialogBigBr != null
            ? _dialogBigBl : _dialogBl;
        var bm = tallBottom && _dialogBigBl != null && _dialogBigBm != null && _dialogBigBr != null
            ? _dialogBigBm : _dialogBm;
        var br = tallBottom && _dialogBigBl != null && _dialogBigBm != null && _dialogBigBr != null
            ? _dialogBigBr : _dialogBr;
        if (_dialogTl == null || _dialogTm == null || _dialogTr == null || _dialogCl == null ||
            _dialogCm == null || _dialogCr == null || bl == null || bm == null || br == null)
        {
            canvas.DrawRect(dialog, new Color(0.16f, 0.17f, 0.22f, 0.98f));
            return;
        }
        var dx = dialog.Position.X;
        var dy = dialog.Position.Y;
        var width = Mathf.RoundToInt(dialog.Size.X);
        const int headerOffset = 45;
        var repeatX = Math.Max(0, (width - _dialogTl.GetWidth() - _dialogTr.GetWidth()) / _dialogTm.GetWidth());
        var topY = dy + headerOffset;
        var x = dx;
        canvas.DrawTexture(_dialogTl, new Vector2(x, topY));
        x += _dialogTl.GetWidth();
        for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(_dialogTm, new Vector2(x, topY)); x += _dialogTm.GetWidth(); }
        canvas.DrawTexture(_dialogTr, new Vector2(x, topY));
        var rightX = dx + _dialogTl.GetWidth() + repeatX * _dialogTm.GetWidth();
        var centerY = topY + _dialogTl.GetHeight();
        var repeatY = Math.Max(0, (Mathf.RoundToInt(dialog.Size.Y) - _dialogTl.GetHeight() - bl.GetHeight() - headerOffset) / _dialogCl.GetHeight());
        for (var r = 0; r < repeatY; r++)
        {
            canvas.DrawTexture(_dialogCl, new Vector2(dx, centerY));
            for (var i = 0; i < repeatX; i++) canvas.DrawTexture(_dialogCm, new Vector2(dx + _dialogCl.GetWidth() + i * _dialogCm.GetWidth(), centerY));
            canvas.DrawTexture(_dialogCr, new Vector2(rightX, centerY));
            centerY += _dialogCl.GetHeight();
        }
        canvas.DrawTexture(bl, new Vector2(dx, centerY));
        for (var i = 0; i < repeatX; i++) canvas.DrawTexture(bm, new Vector2(dx + bl.GetWidth() + i * bm.GetWidth(), centerY));
        canvas.DrawTexture(br, new Vector2(rightX, centerY));
        if (_dialogHeader != null) canvas.DrawTexture(_dialogHeader, new Vector2(dx + (width - _dialogHeader.GetWidth()) / 2 - 5, dy));
    }

    private void DrawStoneButton(CanvasItem canvas, Rect2 rect, string label, bool down, bool hover)
    {
        StoneButtonArt.Draw(canvas, rect, label, down, hover, _loc?.IsChinese == true,
            name => _assets.Texture("images/" + name), name => _assets.Font(name), CnGreen, CnGreenHover);
    }

    // v1.1.8 v118-fonts: 1051 CN LawnDialog rule (v1.0.27 B31 / v1.1.7 ProfileDialogOverlay /
    // v1.1.8 LawnConfirmDialog): CN header cn24b at 24/26 shifted 10px left, baseline
    // 35+45+27 (header slot 36); CN body cn13 with the 1015 Dw15 line spacing of 24px.
    private const float ZqCnDialogTitleScale = 24f / 26f;
    private const float ZqCnDialogTitleShiftX = 10f;
    private const float ZqCnDialogBodyLineHeight = 24f;

    private void DrawZqDialogTitle(CanvasItem canvas, string text, float centerX, float baselineY, Color ink)
    {
        if (_loc?.IsChinese == true)
            DrawFontBaselineCentered(canvas, _fontDialogTitle, text, centerX - ZqCnDialogTitleShiftX, baselineY,
                ZqCnDialogTitleScale, ink);
        else
            DrawFontBaselineCentered(canvas, _fontDialogTitle, text, centerX, baselineY, 1f, ink);
    }

    private float ZqDialogHeaderBaseline(Rect2 dialog) => dialog.Position.Y + 35f + 45f +
        (_loc?.IsChinese == true ? 27f : _fontDialogTitle?.Base ?? 27f);

    private float ZqDialogBodyLineHeight(MenuFont? font) =>
        _loc?.IsChinese == true ? ZqCnDialogBodyLineHeight : font?.LineHeight ?? 20f;

    /// <summary>v1.1.8 v118-fonts: visible HouseofTerror16 fill face (default page is outline-only).</summary>
    private MenuFont? HouseOfTerror16FillFont()
    {
        if (_house16FillFontAttempted)
            return _house16FillFont;
        _house16FillFontAttempted = true;
        try
        {
            var root = _assets.RootPath;
            var fnt = Path.Combine(root, "fonts", "HouseofTerror16.fnt");
            var fill = Path.Combine(root, "fonts", "HouseofTerror16_fill_page.png");
            if (File.Exists(fnt) && File.Exists(fill))
            {
                var menu = new MenuAssets(root);
                _house16FillFont = MenuFont.Load(fnt, menu,
                    c => new Color(1f, 1f, 1f, Math.Max(c.R, Math.Max(c.G, c.B))), fill);
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("ZOMBIQUARIUM HouseofTerror16 fill load failed: " + exception.Message);
        }
        _house16FillFont ??= _assets.Font("HouseofTerror16") ?? _loc?.SmallFont;
        return _house16FillFont;
    }

    private Rect2 ComputeGameOverRect()
    {
        // LawnDialog::CalcSize 83-139 with the GameOverDialog ctor: header = [GAME_OVER],
        // lines = ZOMBIQUARIUM_DEATH_MESSAGE, footer = TRY_AGAIN, button mode FOOTER.
        // v1.0.28 M06: the LawnDialog header is [GAME_OVER] (the challenge name bug is fixed
        // in DrawGameOverDialog); width must be measured from the same header text.
        var header = LocText("GAME_OVER", _loc?.IsChinese == true ? "游戏结束" : "GAME OVER");
        var body = LocText("ZOMBIQUARIUM_DEATH_MESSAGE", "All your pet zombies have perished!");
        // v1.1.8: measure at the CN 24/26 rule so the auto-sized dialog stays consistent
        // with the drawn header (1051 CN advances 24px vs cn24b 26px).
        var titleScale = _loc?.IsChinese == true ? ZqCnDialogTitleScale : 1f;
        var headerWidth = _fontDialogTitle?.Measure(header, titleScale) ?? 0f;
        var width = 36f + 46f + headerWidth; // contentInsets left/right + header width
        const float imageWidth = 107f + 120f + 93f; // topleft + topright + topmiddle
        if (width <= imageWidth) width = imageWidth;
        else
        {
            var extra = (int)(width - imageWidth) % 93;
            if (extra != 0) width += 93 - extra;
        }
        if (body.Length > 0) width += 93f;
        // 1051 CN header slot keeps the Dw24 36px line (ProfileDialogOverlay HeaderLineHeight);
        // EN keeps the source font line height. The CN body block uses 24px lines (Dw15 spacing).
        var headerBlock = (_loc?.IsChinese == true
            ? MathF.Max(_fontDialogTitle?.LineHeight ?? 30f, 36f)
            : (_fontDialogTitle?.LineHeight ?? 30f) * titleScale) + 10f;
        var bodyLines = 0;
        if (body.Length > 0)
        {
            bodyLines = WrapLines(_fontGameOverBody, body, width - 36f - 46f - 4f).Count;
            if (bodyLines == 0) bodyLines = 1;
        }
        var contentTop = 35f + (body.Length == 0 ? 15f : 0f);
        var bodyBlock = body.Length > 0 ? bodyLines * ZqDialogBodyLineHeight(_fontGameOverBody) + 30f : 0f;
        var height = contentTop + 36f + 45f + headerBlock + bodyBlock + 46f;
        const float imageHeight = 45f + 97f + 112f;
        if (height < imageHeight) height = imageHeight;
        else
        {
            var extra = (int)(height - imageHeight) % 54;
            if (extra != 0) height += 54 - extra;
        }
        return new Rect2(Mathf.Round((RefWidth - width) / 2f), Mathf.Round((RefHeight - height) / 2f), width, height);
    }

    private void DrawGameOverDialog(CanvasItem canvas)
    {
        var rect = _gameOverRect;
        DrawNativeDialogFrame(canvas, rect);
        // v1.0.28 M06: 1051 Board::ZombiesWon 5206-5241 passes ZOMBIQUARIUM_DEATH_MESSAGE as
        // the GameOverDialog body, whose header is always [GAME_OVER]; the old port put the
        // challenge name (僵尸水族馆 / Zombiquarium) in the header instead of 游戏结束 / GAME OVER.
        var header = LocText("GAME_OVER", _loc?.IsChinese == true ? "游戏结束" : "GAME OVER");
        var body = LocText("ZOMBIQUARIUM_DEATH_MESSAGE", "All your pet zombies have perished!");
        var centerX = rect.Position.X + rect.Size.X * 0.5f;
        var headerBaseline = ZqDialogHeaderBaseline(rect);
        DrawZqDialogTitle(canvas, header, centerX, headerBaseline, ProgressTextColor);
        if (_fontGameOverBody != null && body.Length > 0)
        {
            var lines = WrapLines(_fontGameOverBody, body, rect.Size.X - 36f - 46f - 4f);
            var bodyInk = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
            if (_loc?.IsChinese == true)
            {
                // v1.1.8: 1051 CN LawnDialog body block centred between header and buttons
                // (same formula as ProfileDialogOverlay's Message mode): n*24, cn13 Base.
                var lineHeight = ZqCnDialogBodyLineHeight;
                var top = rect.Position.Y + 35f + 45f + 36f + 10f;
                var blockHeight = lines.Count * lineHeight;
                var areaHeight = rect.Size.Y - 36f - 24f - (top - rect.Position.Y) - 55f;
                top += (areaHeight - blockHeight) * 0.5f;
                for (var i = 0; i < lines.Count; i++)
                {
                    if (lines[i].Length == 0) continue;
                    DrawFontBaselineCentered(canvas, _fontGameOverBody, lines[i], centerX - 5f,
                        top + i * lineHeight + _fontGameOverBody.Base, 1f, bodyInk);
                }
            }
            else
            {
                var lineHeight = Math.Max(1, _fontGameOverBody.LineHeight);
                var bodyTop = rect.Position.Y + 35f + 45f + (_fontDialogTitle?.LineHeight ?? 30f) + 6f;
                for (var i = 0; i < lines.Count; i++)
                {
                    if (lines[i].Length == 0) continue;
                    _fontGameOverBody.DrawCentered(canvas, lines[i], new Vector2(centerX, bodyTop + (i + 0.5f) * lineHeight), 1f,
                        bodyInk);
                }
            }
        }
        var tryLabel = LocText("TRY_AGAIN", _loc?.IsChinese == true ? "再次尝试" : "Try Again");
        var mainLabel = LocText("MAIN_MENU_BUTTON", _loc?.IsChinese == true ? "主菜单" : "Main Menu");
        var tryRect = TryAgainRect();
        var tryHover = tryRect.HasPoint(_pointer);
        DrawStoneButton(canvas, tryRect, tryLabel, false, tryHover);
        var menuHover = GameOverMenuRect.HasPoint(WsRightHud(_pointer));
        canvas.DrawSetTransform(new Vector2(WsOffsetX, 0f), 0f, Vector2.One);
        DrawStoneButton(canvas, GameOverMenuRect, mainLabel, false, menuHover);
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>v1.1.4 V114-save: 1051 ContinueDialog wording/buttons for a non-adventure,
    /// non-survival mode (Continue / New Game / Cancel, then New Game? confirm).</summary>
    private void DrawResumeDialogFront(CanvasItem canvas)
    {
        var chinese = _loc?.IsChinese == true;
        var ink = ProgressTextColor;
        if (_confirmResumeRestart)
        {
            var dialog = ResumeRestartConfirmRect;
            var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
            var title = chinese ? "开始新游戏？" : LocText("NEW_GAME_HEADER", "New Game?");
            var body = chinese ? "你确定要开始新游戏吗？" : LocText("NEW_GAME", "Are you sure that you want to start a new game?");
            DrawZqDialogTitle(canvas, title, centerX, dialog.Position.Y + 107f, ink);
            if (chinese)
            {
                // LawnDialog lines area (w-86 from insetLeft+2) centres at dialogCentre-5.
                DrawFontBaselineCentered(canvas, _fontDialogBody, body, centerX - 5f, dialog.Position.Y + 147f, 1f, ink);
            }
            else
            {
                var lines = WrapLines(_fontBody, body, dialog.Size.X - 86f);
                for (var i = 0; i < lines.Count; i++)
                    DrawFontBaselineCentered(canvas, _fontBody, lines[i], centerX,
                        dialog.Position.Y + 135f + i * 24f, 1f, ink);
            }
            DrawStoneButton(canvas, ResumeRestartConfirmYesRect, LocText("NEW_GAME_BUTTON", "New Game"),
                false, ResumeRestartConfirmYesRect.HasPoint(_pointer));
            DrawStoneButton(canvas, ResumeRestartConfirmNoRect, LocText("DIALOG_BUTTON_CANCEL", "CANCEL"),
                false, ResumeRestartConfirmNoRect.HasPoint(_pointer));
            return;
        }
        var prompt = ResumePromptDialogRect;
        var promptCenterX = prompt.Position.X + prompt.Size.X * 0.5f;
        var header = chinese ? "继续游戏？" : LocText("CONTINUE_GAME_HEADER", "CONTINUE GAME?");
        var promptBody = chinese ? "你想继续当前游戏还是开始新游戏？"
            : LocText("CONTINUE_GAME", "Do you want to continue your current game or start a new game?");
        DrawZqDialogTitle(canvas, header, promptCenterX, prompt.Position.Y + 107f, ink);
        if (chinese)
        {
            DrawFontBaselineCentered(canvas, _fontDialogBody, promptBody, promptCenterX - 5f, prompt.Position.Y + 162f, 1f, ink);
        }
        else
        {
            var lines = WrapLines(_fontBody, promptBody, prompt.Size.X - 86f);
            for (var i = 0; i < lines.Count; i++)
                DrawFontBaselineCentered(canvas, _fontBody, lines[i], promptCenterX,
                    prompt.Position.Y + 150f + i * 24f, 1f, ink);
        }
        DrawStoneButton(canvas, ResumePromptContinueRect, LocText("CONTINUE_BUTTON", "Continue"),
            false, ResumePromptContinueRect.HasPoint(_pointer));
        DrawStoneButton(canvas, ResumePromptNewGameRect, LocText("NEW_GAME_BUTTON", "New Game"),
            false, ResumePromptNewGameRect.HasPoint(_pointer));
        DrawStoneButton(canvas, ResumePromptCancelRect, LocText("DIALOG_BUTTON_CANCEL", "CANCEL"),
            false, ResumePromptCancelRect.HasPoint(_pointer));
    }

    private void DrawPauseDialog(CanvasItem canvas)
    {
        // Frame is drawn on _dialogUnderLayer below the Zombie_paper (M09).
        var header = LocText("GAME_PAUSED", _loc?.IsChinese == true ? "游戏暂停" : "GAME PAUSED");
        var centerX = PauseDialogRect.Position.X + PauseDialogRect.Size.X * 0.5f;
        // v1.1.8: same 1051 LawnDialog header baseline as the LevelScene GAME PAUSED dialog
        // (top + 35 + 45 + 27 CN / header ascent EN); the old +15 and 0.9 scale are removed.
        // CN_V2 pause reference center = dialogCentre-23.5 (the hardcoded ' 游戏暂停  ' has
        // gdi42 side padding); other CN dialogs keep the generic -10 header shift.
        if (_loc?.IsChinese == true)
            DrawFontBaselineCentered(canvas, _fontDialogTitle, header, centerX - 23.5f,
                ZqDialogHeaderBaseline(PauseDialogRect), ZqCnDialogTitleScale, ProgressTextColor);
        else
            DrawFontBaselineCentered(canvas, _fontDialogTitle, header, centerX,
                ZqDialogHeaderBaseline(PauseDialogRect), 1f, ProgressTextColor);
        var resumeLabel = LocText("BACK_TO_GAME", _loc?.IsChinese == true ? "返回游戏" : "Back To Game");
        DrawStoneButton(canvas, PauseResumeRect, resumeLabel, false, PauseResumeRect.HasPoint(_pointer));
        var mainLabel = LocText("MAIN_MENU_BUTTON", _loc?.IsChinese == true ? "主菜单" : "Main Menu");
        var menuHover = GameOverMenuRect.HasPoint(WsRightHud(_pointer));
        canvas.DrawSetTransform(new Vector2(WsOffsetX, 0f), 0f, Vector2.One);
        DrawStoneButton(canvas, GameOverMenuRect, mainLabel, false, menuHover);
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawAwardScreen(CanvasItem canvas)
    {
        var span = WsSpan();
        if (_awardBackTex != null) DrawCover(canvas, _awardBackTex, span);
        else canvas.DrawRect(span, new Color(0.62f, 0.42f, 0.25f));
        string title, name, desc;
        if (_earnedGoldAwardScreen)
        {
            title = LocText("BEAT_GAME_MESSAGE1", "YOU EARNED THE GOLD SUNFLOWER TROPHY!");
            name = LocText("GOLD_SUNFLOWER_TROPHY", "GOLD SUNFLOWER TROPHY");
            desc = LocText("BEAT_GAME_MESSAGE2", "You have collected all the trophies!");
            if (_sunflowerTex != null)
            {
                // 1051 AwardScreen: TodDrawImageCelCenterScaledF(Sunflower_trophy cel1, 325, 65, 0.6)
                // — V128-42 confirms this port position/scale is the correct reference (the
                // LevelScene generic AwardScreen was the one drawing it at (400,137)@0.7).
                const float scale = 0.6f;
                var w = _sunflowerTex.GetWidth() * scale;
                var h = _sunflowerTex.GetHeight() * scale;
                canvas.DrawTextureRect(_sunflowerTex, new Rect2(325f - w / 2f, 65f - h / 2f, w, h), false, Colors.White);
            }
        }
        else
        {
            title = LocText("GOT_TROPHY", "YOU GOT A TROPHY!");
            name = LocText("TROPHY", "TROPHY");
            desc = _challengePageTrophiesAfter <= 17
                ? LocText("CHALLENGE_UNLOCKED", "You unlocked a new mini-game!")
                : LocText("GET_MORE_TROPHIES", "Try to get more trophies");
            if (_trophyTex != null)
                canvas.DrawTextureRect(_trophyTex, new Rect2(400f - _trophyTex.GetWidth() / 2f, 137f, _trophyTex.GetWidth(), _trophyTex.GetHeight()), false, Colors.White);
        }
        // AwardScreen::DrawBottom 179-185.
        DrawFontBaselineCentered(canvas, _fontTitle, title, 400f, 58f,
            _loc?.IsChinese == true ? 24f / 26f : 1f, AwardTitleGold);
        // v1.0.28 M19 / V128-46: name line uses DwarvenTodcraft18Yellow / cn19 (not the button face).
        DrawFontBaselineCentered(canvas, _fontAwardName ?? _fontButton, name, 400f, 326f, 1f, Colors.White);
        if (_fontBody != null && desc.Length > 0)
        {
            var lines = WrapLines(_fontBody, desc, 230f);
            var lineHeight = Math.Max(1, _fontBody.LineHeight);
            var blockHeight = lines.Count * lineHeight;
            var top = 360f + Math.Max(0f, (90f - blockHeight) * 0.5f);
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length == 0) continue;
                _fontBody.DrawCentered(canvas, lines[i], new Vector2(400f, top + (i + 0.5f) * lineHeight), 1f, AwardDescriptionInk);
            }
        }
        // Non-adventure AwardScreen (AwardScreen.cpp 127-132): primary = MAIN_MENU_BUTTON, top-right hidden.
        var hover = AwardPrimaryRect.HasPoint(_pointer);
        // v1.0.28 V128-45: GameButton::Draw paints mButtonImage then mOverOverlayImage (Glow) on
        // top when hovered. SeedChooser_Button_Glow.png is alpha-only (no opaque pixels), so
        // replacing the base image made the button body vanish; draw base + overlay instead.
        if (_seedButtonTex != null) canvas.DrawTextureRect(_seedButtonTex, AwardPrimaryRect, false, Colors.White);
        else canvas.DrawRect(AwardPrimaryRect, new Color(0.45f, 0.32f, 0.13f));
        if (hover && _seedButtonGlowTex != null)
            canvas.DrawTextureRect(_seedButtonGlowTex, AwardPrimaryRect, false, Colors.White);
        // v1.0.28 V128-43: non-adventure primary start button label is [MAIN_MENU_BUTTON]
        // (EN "Main Menu"); AWARD_MAIN_MENU_BUTTON is only the hidden top-right mMenuButton.
        var label = LocText("MAIN_MENU_BUTTON", _loc?.IsChinese == true ? "主菜单" : "Main Menu");
        DrawFontBaselineCentered(canvas, _fontButton, label, AwardPrimaryRect.Position.X + AwardPrimaryRect.Size.X * 0.5f,
            // v1.0.28 V128-44: start button COLOR_LABEL/HILITE = (213,159,43) = AwardTitleGold.
            AwardPrimaryRect.Position.Y + 27f, 1f, AwardTitleGold);
        // AwardScreen::Draw 333-335: white fade-in over 180 ticks (mFadeInCounter).
        if (_awardFadeInCounter > 0)
        {
            var alpha = _awardFadeInCounter / 180f;
            canvas.DrawRect(span, new Color(1f, 1f, 1f, alpha));
        }
    }

    private static void DrawCover(CanvasItem canvas, Texture2D tex, Rect2 dest)
    {
        var tw = (float)tex.GetWidth();
        var th = (float)tex.GetHeight();
        if (tw <= 0f || th <= 0f) return;
        var scale = MathF.Max(dest.Size.X / tw, dest.Size.Y / th);
        var srcW = dest.Size.X / scale;
        var srcH = dest.Size.Y / scale;
        canvas.DrawTextureRectRegion(tex, dest, new Rect2((tw - srcW) / 2f, (th - srcH) / 2f, srcW, srcH));
    }

    // ---------------------------------------------------------------- text helpers

    private static void DrawFontBaseline(CanvasItem canvas, MenuFont? font, string text, float originX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    private static void DrawFontBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, float scale, Color color)
    {
        if (font == null) return;
        DrawFontBaseline(canvas, font, text, centerX - font.Measure(text, scale) * 0.5f, baselineY, scale, color);
    }

    private static bool ContainsCjk(string text)
    {
        foreach (var ch in text) if (ch >= 0x2E80) return true;
        return false;
    }

    /// <summary>PvzpDrawStringWrapped: manual newlines, EN on spaces, CN per character.</summary>
    private static List<string> WrapLines(MenuFont? font, string text, float maxWidth)
    {
        var lines = new List<string>();
        if (font == null) return lines;
        maxWidth = MathF.Max(1f, maxWidth);
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
        {
            if (paragraph.Length == 0 || font.Measure(paragraph, 1f) <= maxWidth)
            {
                lines.Add(paragraph);
                continue;
            }
            var current = string.Empty;
            var words = paragraph.Split(' ');
            if (words.Length > 1 && !ContainsCjk(paragraph))
            {
                foreach (var word in words)
                {
                    var candidate = current.Length == 0 ? word : current + " " + word;
                    if (current.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                    {
                        lines.Add(current);
                        current = word;
                    }
                    else current = candidate;
                }
                if (current.Length > 0) lines.Add(current);
                continue;
            }
            foreach (var ch in paragraph)
            {
                var candidate = current + ch;
                if (current.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                {
                    lines.Add(current);
                    current = ch.ToString();
                }
                else current = candidate;
            }
            if (current.Length > 0) lines.Add(current);
        }
        return lines;
    }
}

internal static class ZombiquariumListExtensions
{
    public static List<string> SelectTrimmedNonEmpty(this List<string> source)
    {
        var result = new List<string>();
        foreach (var line in source)
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0) result.Add(trimmed);
        }
        return result;
    }
}
