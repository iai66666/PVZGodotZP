using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Credits;

public sealed partial class CreditScreenOverlay
{
    private ReanimDefinition? _phaseDef;
    private readonly List<ReanimPlayer> _stagePlayers = new();
    private readonly List<ReanimPlayer> _attachmentPlayers = new();
    private sealed class CreditBlinkState { public ReanimPlayer Player = null!; public CreditHost Host = null!; public int BasePoseFrame; }
    private readonly List<CreditBlinkState> _creditBlinks = new();
    private CreditScreenDrawLayer? _phasePreLayer;
    private CreditScreenDrawLayer? _wideBackdropLayer;
    private CreditScreenDrawLayer? _wideBackgroundLayer;
    private Control? _boardClipRoot;
    private ParticleStateLayer? _endParticleLayer;
    private CreditScreenDrawLayer? _widePanelMaskLayer;
    private CreditScreenDrawLayer? _bgFxLayer;
    private CreditScreenDrawLayer? _midFxLayer;
    private CreditScreenDrawLayer? _maskFxLayer;
    private Control? _doorClipControl;
    private PoolWaterEffect? _poolEffect;
    private int _creditsPoolCounter;
    private readonly Dictionary<ReanimPlayer, Dictionary<int, CreditAttachment>> _attachments = new();
    private readonly Dictionary<ReanimDefinition, List<ReanimTrack>> _textTrackCache = new();
    private readonly HashSet<string> _attachmentWarned = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>v1.0.26: literal placeholder attacher strings present in the ORIGINAL 1051
    /// compiled reanim data that do not resolve to any ReanimationType. Credits_WeAreTheUndead
    /// track 12 carries the keyframe text "attacher__Zombie9" (no "__anim" part / tags) in
    /// assets/pak/compiled/reanim/Credits_WeAreTheUndead.reanim.compiled. 1051
    /// Reanimator.cpp 1386-1401 builds "reanim\Zombie9.reanim", finds no ReanimationParams
    /// entry (the table has Zombie.reanim and Zombie_credits_dance.reanim, no Zombie9) ->
    /// REANIM_NONE -> AttachmentDie(track) -> the track draws nothing. It is NOT a missing
    /// dancer: the other 11 attachers of the definition all resolve to Zombie_credits_dance.
    /// 1051 therefore silently drops it; log once as informational, not as a warning.</summary>
    private static readonly HashSet<string> CreditDataPlaceholderAttachers = new(StringComparer.OrdinalIgnoreCase) { "Zombie9" };
    private readonly HashSet<string> _creditPlaceholderLogged = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(ReanimPlayer Host, int TrackIndex), Node2D> _attachContainers = new();
    private readonly List<CreditScreenDrawLayer> _textLayers = new();
    private readonly List<CanvasItem> _phaseRedrawItems = new();
    private readonly List<ReanimPlayer> _attachmentHostClocks = new();
    private readonly List<ReanimPlayer> _rootHostClocks = new();
    private CreditHost? _rootHost;
    private ReanimPlayer? _mainClock;

    /// <summary>One reanimation host (the root credits reanim or an attached sub-reanim).
    /// Clock keeps the 100 Hz clip state; Players = clock + every per-track image player
    /// split out so attachers and text draw at their exact 1051 track position.</summary>
    private sealed class CreditHost
    {
        public ReanimDefinition Def = null!;
        public ReanimPlayer Clock = null!;
        public readonly List<ReanimPlayer> Players = new();
        public string Label = "all";
        public int StartFrame;
        public int EndFrame;
        public bool Loop;
        public float Rate = 12f;
        public Color ColorOverride = Colors.White;
        public bool HasEverAttached;
        public readonly List<CreditScreenDrawLayer> TextLayers = new();
    }

    private sealed class CreditAttachment
    {
        public ReanimPlayer Host = null!;
        public string HostTrack = "";
        public int HostTrackIndex;
        public CreditHost? ChildHost;
        public ReanimPlayer? Child => ChildHost?.Clock;
        public string Signature = "";
        public string ReanimName = "";
        public string AnimTrack = "";
        public float Rate = 12f;
        public bool Loop = true;
        public bool Hold;
        public int StartFrame;
        public int EndFrame;
    }

    private bool StageFinished => _mainClock is { IsFinished: true };

    private void AdvanceStage(float delta)
    {
        if (_rootHost == null || _mainClock == null) return;
        for (var i = 0; i < _stagePlayers.Count; i++)
        {
            var p = _stagePlayers[i];
            if (!GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion()) continue;
            p.Advance(delta);
            p.QueueRedraw();
        }
        // 1051 Reanimation::Update updates the root, creates its attachment children, then
        // EffectSystem::Update advances those children (which may create grandchildren).
        UpdateAttachmentsFor(_rootHostClocks);
        for (var i = 0; i < _attachmentPlayers.Count; i++)
        {
            var p = _attachmentPlayers[i];
            if (!GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion()) continue;
            p.Advance(delta);
            p.QueueRedraw();
        }
        // v1.0.27 (B21): 1051 Reanimation::Update updates a newly created attacher reanim inside
        // the same Update via AttachmentUpdateAndSetMatrix -> Attachment::Update. Our level-1
        // children are advanced above, but grandchildren created in UpdateAttachmentsFor were
        // only advanced on the NEXT tick. Advance the newly added clocks right away.
        var attachmentCount = _attachmentPlayers.Count;
        UpdateAttachmentsFor(_attachmentHostClocks);
        for (var i = attachmentCount; i < _attachmentPlayers.Count; i++)
        {
            var p = _attachmentPlayers[i];
            if (!GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion()) continue;
            p.Advance(delta);
            p.QueueRedraw();
        }
        AdvanceCreditBlinks(delta);
    }

    private void BeginPhase(int phase)
    {
        var defName = phase switch { PhaseMain1 => "Credits_Main", PhaseMain2 => "Credits_Main2", PhaseMain3 => "Credits_Main3", _ => "" };
        if (defName.Length == 0) return;
        _phaseDef = LoadCreditDefinition(defName);
        if (_phaseDef == null)
        {
            _missingCreditAssets.Add(defName);
            GD.PushWarning($"CREDITS missing definition {defName}");
            EnterEnd();
            return;
        }
        ClearStage();
        _phaseDef = LoadCreditDefinition(defName);
        _textTrackCache.Remove(_phaseDef, out _);
        var groups = ComputeRenderGroups(_phaseDef, phase);
        var counts = new int[4];
        foreach (var t in _phaseDef.Tracks) counts[groups[t.Name]]++;

        // 1051 CreditScreen::Draw layer order:
        //   clipped boxes -> group1 -> pool/door overlay -> group0 ->
        //   clip x>=48 [disco / fog machine -> group2] -> door+chimney masks ->
        //   group3 -> particles -> fog -> group3 -> brain.
        // A render group's tracks are split into per-track image players, text layers and
        // attacher containers at their exact definition order (DrawRenderGroup iterates tracks
        // and draws attachments inline after the hosting track).
        _phasePreLayer = MakeFx("CreditClippedBackgrounds", DrawClippedBackgrounds);
        _stageRoot.AddChild(_phasePreLayer);
        RegisterPhaseRedraw(_phasePreLayer);

        // v1.0.26 true 16:9: the MV's own 1400x600 Background/Background2 art is centered on
        // the 800x600 content, but the authored pans start at x=0 so the left band has no
        // source art for the first ~3s of each scene. Extend the MV's own background into the
        // uncovered side bands (mirror of the adjacent image edge) behind the real group-1
        // background. The 1051 0..800 window itself is never moved, scaled or cropped.
        _wideBackdropLayer = MakeFx("CreditWideBackdropExtension", DrawWideBackdropExtension);
        _stageRoot.AddChild(_wideBackdropLayer);
        RegisterPhaseRedraw(_wideBackdropLayer);

        // v1.0.26-R01/R02: group 1 (root tracks whose name
        // starts with "Background") is rendered by this custom layer: the 1400-wide images are
        // drawn unclipped, while Credits_box panels (290x210, sliding in from x=810 in
        // Main2/Main3 frames 0..~6) are geometrically clipped to the board. The built-in
        // group-1 BuildHostSequence is skipped so nothing unclipped draws panels. This is the
        // ONLY art clipped to the board (plus the preview windows in DrawClippedAt).
        _wideBackgroundLayer = MakeFx("CreditWideBackground", DrawGroup1Backgrounds);
        _stageRoot.AddChild(_wideBackgroundLayer);
        RegisterPhaseRedraw(_wideBackgroundLayer);

        // Pool/door water FX stays unclipped (background3.jpg contains a white hole filled by
        // PoolWaterEffect; the 1400 art extends into the side bands so the FX covers that
        // side-band part, otherwise a white strip appears at the board edge in wide scenes).
        // Order: group1 -> bgFx -> group0, exactly as 1051.
        _bgFxLayer = MakeFx("CreditBackgroundEffects", DrawBackgroundEffects);
        _stageRoot.AddChild(_bgFxLayer);
        RegisterPhaseRedraw(_bgFxLayer);

        // v1.0.26-R02/B14 (conditional clip): B12's CreditBoardClip800 was active for the whole
        // phase (hard vertical cuts at the 800 edge in big 16:9 scenes); B13 clipped only the
        // panels (the opening football zombie then floated alone in the right band). Final:
        // the Clip800 container is toggled ON only during the 1051 clipped-window opening
        // (Main2/Main3 while DrawClippedBackgrounds is active: animTime < frameFactor*125).
        // In that window all board content - panels, previews, group0/2/3, attachers, blink,
        // text, particles, fog, brain - is clipped to 800 (right band naturally black, no
        // floating entrance sprites). From frame 125 on ClipContents=false: every stage
        // player/layer is unclipped again (B09 seamless wide scenes). Group1 panels remain
        // geometrically clipped at all times (DrawGroup1Backgrounds).
        _boardClipRoot = new Control
        {
            Name = "CreditBoardClip800", Position = Vector2.Zero, Size = new Vector2(BoardWidth, BoardHeight),
            ClipContents = true, MouseFilter = MouseFilterEnum.Ignore,
        };
        _stageRoot.AddChild(_boardClipRoot);

        _rootHost = CreateHost(_phaseDef, "credit_root_", 0, _phaseDef.TimelineFrames - 1,
            false, 1f, _boardClipRoot, _stagePlayers);
        _mainClock = _rootHost.Clock;
        _rootHostClocks.Add(_mainClock);


        BuildHostSequence(_rootHost, 0, _boardClipRoot, _stagePlayers, skipAttachments: false, groupMap: groups);

        _doorClipControl = new Control
        {
            Name = "CreditDoorClip48", Position = new Vector2(48, 0),
            Size = new Vector2(BoardWidth - 48, BoardHeight), ClipContents = false, MouseFilter = MouseFilterEnum.Ignore,
        };
        var doorClipInner = new Node2D { Name = "CreditDoorClipInner", Position = new Vector2(-48, 0) };
        _doorClipControl.AddChild(doorClipInner);
        _boardClipRoot.AddChild(_doorClipControl);
        _midFxLayer = MakeFx("CreditMidEffects", DrawMidEffects);
        doorClipInner.AddChild(_midFxLayer);
        RegisterPhaseRedraw(_midFxLayer);
        BuildHostSequence(_rootHost, 2, doorClipInner, _stagePlayers, skipAttachments: false, groupMap: groups);

        _maskFxLayer = MakeFx("CreditMaskEffects", DrawMaskEffects);
        _boardClipRoot.AddChild(_maskFxLayer);
        RegisterPhaseRedraw(_maskFxLayer);

        BuildHostSequence(_rootHost, 3, _boardClipRoot, _stagePlayers, skipAttachments: false, groupMap: groups);

        _effectsLayer = MakeFx("CreditEffectsLayer", DrawCreditEffects);
        _stageRoot.AddChild(_effectsLayer);
        RegisterPhaseRedraw(_effectsLayer);

        _phaseParticleLayer = new ParticleStateLayer
        {
            Name = "CreditParticleLayer", TextureResolver = Assets.Texture, Source = () => _creditParticleStates,
        };
        _boardClipRoot.AddChild(_phaseParticleLayer);
        RegisterPhaseRedraw(_phaseParticleLayer);

        _fogLayer = MakeFx("CreditFogEffectLayer", DrawFogGrid);
        _boardClipRoot.AddChild(_fogLayer);
        RegisterPhaseRedraw(_fogLayer);

        // 1051 CreditScreen.cpp 973 + 989: DrawRenderGroup(3) is called twice, once before the
        // particle pass and once after the fog effect. The second pass has no stored group-3
        // attacher in the shipped credits (cattail attacher is unused); images + text are cloned.
        BuildHostSequence(_rootHost, 3, _boardClipRoot, _stagePlayers, skipAttachments: true);

        _brainLayer = MakeFx("CreditBrainLayer", DrawBrainLayer);
        _boardClipRoot.AddChild(_brainLayer);
        RegisterPhaseRedraw(_brainLayer);

        UpdateBoardClip();
        _loadedDefinitionCounts.Add(_phaseDef.Tracks.Count);
        GD.Print($"CREDITS phase={phase} def={defName} fps={_phaseDef.Fps} frames={_phaseDef.TimelineFrames} tracks={_phaseDef.Tracks.Count} " +
                 $"groups1/0/2/3={counts[1]}/{counts[0]}/{counts[2]}/{counts[3]} texts={GetTextTracks(_phaseDef).Count} " +
                 $"hosts={1 + _attachmentHostClocks.Count}");
    }

    private CreditHost CreateHost(ReanimDefinition def, string namePrefix, int startFrame, int endFrame,
        bool loop, float speed, Node parent, List<ReanimPlayer> advanceList)
    {
        var clock = new ReanimPlayer
        {
            Name = namePrefix + "Clock", AutoAdvance = false, Visible = true,
        };
        parent.AddChild(clock);
        clock.SetProcess(false);
        clock.ConfigureFrameRange(def, namePrefix + "clip", startFrame, endFrame, loop, speed);
        foreach (var t in def.Tracks) clock.HiddenTracks.Add(t.Name);
        var host = new CreditHost
        {
            Def = def, Clock = clock, Label = namePrefix + "clip", StartFrame = startFrame, EndFrame = endFrame,
            Loop = loop, Rate = def.Fps * speed,
        };
        host.Players.Add(clock);
        advanceList.Add(clock);
        _hostByClock[clock] = host;
        RegisterPhaseRedraw(clock);
        return host;
    }

    private static bool IsAttacherTrackName(string name) =>
        name.StartsWith("attacher__", StringComparison.OrdinalIgnoreCase);

    private static bool TrackHasCircleFade(ReanimDefinition def, ReanimTrack track)
    {
        foreach (var f in track.Frames)
            if (f.F >= 0f && string.Equals(f.Image, "IMAGE_REANIM_CREDITS_CIRCLEFADE", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static bool TrackHasImage(ReanimDefinition def, ReanimTrack track)
    {
        foreach (var f in track.Frames)
            if (f.F >= 0f && !string.IsNullOrEmpty(f.Image) && def.GetTexture(f.Image) != null)
                return true;
        return false;
    }

    /// <summary>Split one host's render group into the source track order: consecutive image
    /// tracks form one ReanimPlayer, text tracks a text layer, attacher tracks an attachment
    /// container drawn immediately after the track's own image (1051 DrawRenderGroup 865-877).</summary>
    private void BuildHostSequence(CreditHost host, int? rootGroup, Node parent,
        List<ReanimPlayer> advanceList, bool skipAttachments, Dictionary<string, int>? groupMap = null)
    {
        var def = host.Def;
        var textSet = new HashSet<ReanimTrack>(GetTextTracks(def));
        var run = new List<ReanimTrack>();
        var textRun = new List<ReanimTrack>();
        var runSerial = 0;
        var textSerial = 0;

        void FlushImages()
        {
            if (run.Count == 0) return;
            var names = new HashSet<string>(run.Select(t => t.Name), StringComparer.OrdinalIgnoreCase);
            var p = new ReanimPlayer
            {
                Name = host.Clock.Name + "_img" + (++runSerial), AutoAdvance = false, Visible = true,
            };
            parent.AddChild(p);
            p.SetProcess(false);
            // v1.0.27 (B20): non-loop clips sample mAnimTime*(count-1); give the image player the
            // compensated speed so its own cursor equals the 1051 frame position (clock stays raw).
            var fcount = Math.Max(1, host.EndFrame - host.StartFrame + 1);
            var baseSpeed = host.Rate / Math.Max(0.001f, def.Fps);
            var imageSpeed = !host.Loop && fcount > 1 ? baseSpeed * (fcount - 1f) / fcount : baseSpeed;
            p.ConfigureFrameRange(def, host.Label, host.StartFrame, host.EndFrame, host.Loop, imageSpeed);
            foreach (var t in def.Tracks)
                if (!names.Contains(t.Name)) p.HiddenTracks.Add(t.Name);
            // v1.0.28 (B33): 1051 ReanimatorTrackInstance ctor (Reanimator.cpp 270-285) sets
            // mTruncateDisappearingFrames = true by default, and GetTransformAtTime 568-571
            // hides the track as soon as before.F>=0 / after.F==-1 / fraction>0. Without this
            // flag every disappearing cel of the credits (Credits_Main 58, Main2 46, Main3 77
            // events) lingers one full 1/7 s MTK frame interval (~8-9 display frames at 60fps).
            p.TruncateDisappearingFrames = true;
            p.Tint = host.ColorOverride;
            p.OverlayTransform = host.Clock.OverlayTransform;
            advanceList.Add(p);
            host.Players.Add(p);
            RegisterPhaseRedraw(p);
            run.Clear();
        }

        void FlushText()
        {
            if (textRun.Count == 0) return;
            var tracks = textRun.ToArray();
            var layer = MakeFx(host.Clock.Name + "_text" + (++textSerial), canvas => DrawTextTracksForHost(canvas, host, tracks));
            parent.AddChild(layer);
            _textLayers.Add(layer);
            host.TextLayers.Add(layer);
            RegisterPhaseRedraw(layer);
            textRun.Clear();
        }

        var circleMaskInserted = false;
        void AddAttachContainer(ReanimTrack track)
        {
            if (skipAttachments) return;
            if (_attachContainers.ContainsKey((host.Clock, track.Index))) return;
            var container = new Node2D { Name = $"{host.Clock.Name}_attach_{track.Index}" };
            parent.AddChild(container);
            _attachContainers[(host.Clock, track.Index)] = container;
        }

        foreach (var track in def.Tracks)
        {
            if (rootGroup is { } want)
            {
                var assigned = groupMap != null && groupMap.TryGetValue(track.Name, out var g) ? g : 0;
                if (assigned != want) continue;
            }

            var hasImage = TrackHasImage(def, track);
            // v1.0.27 (B22): the Main3 iris wipe (Credits_CircleFade cels on root tracks 52..57,
            // render group 2) must draw ABOVE the 16:9 side-band mask, while the group2 attachers
            // (dancing zombies, tracks 13..51) must stay below it (they would otherwise leak
            // 3-4% bright pixels into the side bands during the closed hold 256..299). Insert
            // the mask as a marker layer in the track order right before the first CircleFade
            // image track; it is a no-op outside those 240..299 frames.
            if (hasImage && !circleMaskInserted && TrackHasCircleFade(def, track))
            {
                FlushImages();
                FlushText();
                var maskLayer = MakeFx(host.Clock.Name + "_circleSideMask", DrawWidePanelSideMask);
                parent.AddChild(maskLayer);
                RegisterPhaseRedraw(maskLayer);
                _widePanelMaskLayer = maskLayer;
                circleMaskInserted = true;
            }
            var isText = !hasImage && textSet.Contains(track);
            var isAttacher = IsAttacherTrackName(track.Name);

            if (isText)
            {
                FlushImages();
                textRun.Add(track);
                if (isAttacher) { FlushText(); AddAttachContainer(track); }
                continue;
            }
            if (isAttacher)
            {
                if (hasImage) run.Add(track);
                FlushText();
                FlushImages();
                AddAttachContainer(track);
                continue;
            }
            if (hasImage)
            {
                FlushText();
                run.Add(track);
                continue;
            }
        }
        FlushImages();
        FlushText();
    }

    private void RegisterPhaseRedraw(CanvasItem item)
    {
        if (!_phaseRedrawItems.Contains(item)) _phaseRedrawItems.Add(item);
    }

    private void QueueAllLayersRedraw()
    {
        for (var i = 0; i < _phaseRedrawItems.Count; i++)
        {
            var item = _phaseRedrawItems[i];
            if (GodotObject.IsInstanceValid(item)) item.QueueRedraw();
        }
        if (GodotObject.IsInstanceValid(_postLayer)) _postLayer.QueueRedraw();
        QueueRedraw();
    }

    private void EnterPhase(int phase)
    {
        _phase = phase;
        _phaseTicks = 0;
        _phaseCounter = 0;
        _lastAnimTime = 0f;
        _brainDraw = false;
        _brainPosValid = false;
        // v1.0.27 (Undo B04): 1051 CreditScreen::UpdateMovie 1125-1140 runs
        // mEffectSystem->Update() every tick and PlayReanim only ReanimationDie()s the old
        // credits reanim. Effect systems are NOT freed on a phase switch: strobe/rayswipe/
        // zombieheadwipe/melon/fog keep playing until their own lifetime (or the explicit
        // frame 248/336 die). Only the old stage reanim/hosts/attachers are removed (BeginPhase
        // -> ClearStage). EffectSystemFreeAll is only for JumpToFrame (sync jump) and Replay.
        BeginPhase(phase);
    }

    /// <summary>1051 EffectSystemFreeAll at a Credits phase change: drop all particle systems,
    /// strobe fills and the fog handle. Seeds/counters stay (1051 does not re-seed).</summary>
    private void ClearCreditEffectStates()
    {
        for (var i = 0; i < _creditParticleStates.Count; i++)
        {
            try { _creditParticleStates[i].KillImmediately(); } catch { }
        }
        _creditParticleStates.Clear();
        _creditParticleAdditiveStates.Clear();
        _creditStrobeTicks.Clear();
        _creditFogState = null;
    }

    private void EnterEnd()
    {
        ClearStage();
        _phase = PhaseEnd;
        _phaseCounter = 0;
        _phaseTicks = 0;
        _brainDraw = false;
        _brainPosValid = false;
        // v1.0.27: 1051 keeps mEffectSystem alive in the END phase too (UpdateMovie runs every
        // Update in END; Draw draws non-attachment particle systems above the final credits).
        // Effects are NOT cleared here; the old Main3 reanim is dropped by ClearStage (1051
        // keeps it alive but its last frames are empty). A particle layer renders any
        // still-living effect over the final credits (under the fade overlay).
        _endParticleLayer = new ParticleStateLayer
        {
            Name = "CreditEndParticleLayer", TextureResolver = Assets.Texture, Source = () => _creditParticleStates,
        };
        _stageRoot.AddChild(_endParticleLayer);
        RegisterPhaseRedraw(_endParticleLayer);
        _lastAnimTime = 1f;
        _tickAccumulator = 0d;
        GD.Print($"CREDITS END enter tick={_tickCount} counter=0 fadeStart={EndFadeStartTick} fadeEnd={EndFadeEndTick} reveal={EndButtonRevealTick}");
        QueueRedraw();
    }

    private void ClearStage()
    {
        // Remove synchronously so the next phase's ordering is clean (QueueFree alone leaves
        // pending children in front of newly appended stage players for one frame).
        foreach (var node in _stageRoot.GetChildren())
        {
            _stageRoot.RemoveChild(node);
            node.QueueFree();
        }
        _stagePlayers.Clear();
        _attachmentPlayers.Clear();
        _attachments.Clear();
        _creditBlinks.Clear();
        _attachContainers.Clear();
        _textLayers.Clear();
        _phaseRedrawItems.Clear();
        _attachmentHostClocks.Clear();
        _rootHostClocks.Clear();
        _hostByClock.Clear();
        _rootHost = null;
        _mainClock = null;
        _phasePreLayer = null;
        _wideBackdropLayer = null;
        _wideBackgroundLayer = null;
        _boardClipRoot = null;
        _endParticleLayer = null;
        _widePanelMaskLayer = null;
        _bgFxLayer = null;
        _midFxLayer = null;
        _maskFxLayer = null;
        _doorClipControl = null;
        _effectsLayer = null;
        _phaseParticleLayer = null;
        _fogLayer = null;
        _brainLayer = null;
    }

    private CreditScreenDrawLayer MakeFx(string name, Action<CanvasItem> draw) => new()
    {
        Name = name, Size = new Vector2(BoardWidth, BoardHeight), MouseFilter = MouseFilterEnum.Ignore, DrawAction = draw,
    };

    /// <summary>1051 CreditScreen::PlayReanim AssignRenderGroupToPrefix calls per phase.</summary>
    private static Dictionary<string, int> ComputeRenderGroups(ReanimDefinition def, int phase)
    {
        // prefix -> group, applied in the exact source order (later assignments win).
        var prefixes = new List<(string Prefix, int Group)>
        {
            ("Background", 1),
            ("attacher__Zombie", 2),
        };
        if (phase == PhaseMain2 || phase == PhaseMain3) prefixes.Add(("attacher__undead", 2));
        if (phase == PhaseMain3)
        {
            prefixes.Add(("attacher__DiscoLights", 2));
            prefixes.Add(("attacher__cattail", 3));
            prefixes.Add(("attacher__undead", 2));
        }
        prefixes.Add(("Words", 3));
        prefixes.Add(("SpotFront", 3));
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in def.Tracks)
        {
            var group = 0;
            foreach (var (prefix, g) in prefixes)
                if (t.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) group = g;
            result[t.Name] = group;
        }
        return result;
    }

    private List<ReanimTrack> GetTextTracks(ReanimDefinition def)
    {
        if (_textTrackCache.TryGetValue(def, out var list)) return list;
        list = new List<ReanimTrack>();
        foreach (var t in def.Tracks)
        {
            foreach (var f in t.Frames)
            {
                // 1051 DrawTrack draws text only when mFont != null && *mText != 0.
                // Attacher placeholder tracks carry text with no font and are never visible text.
                if (!string.IsNullOrEmpty(f.Text) && !string.IsNullOrEmpty(f.Font))
                {
                    list.Add(t);
                    break;
                }
            }
        }
        _textTrackCache[def] = list;
        return list;
    }

    private float TrackAlpha(ReanimTrack track, int idx)
    {
        idx = Math.Clamp(idx, 0, track.Frames.Length - 1);
        return track.Frames[idx].A;
    }

    private static string TrackText(ReanimTrack track, int before, int after)
    {
        var b = track.Frames[Math.Clamp(before, 0, track.Frames.Length - 1)].Text;
        if (!string.IsNullOrEmpty(b)) return b;
        return track.Frames[Math.Clamp(after, 0, track.Frames.Length - 1)].Text ?? "";
    }

    // ---------------------------------------------------------------- attachments
    private readonly Dictionary<ReanimPlayer, CreditHost> _hostByClock = new();

    private void UpdateAttachmentsFor(List<ReanimPlayer> hosts)
    {
        for (var hi = 0; hi < hosts.Count; hi++)
        {
            var host = hosts[hi];
            if (!GodotObject.IsInstanceValid(host) || host.Definition == null || host.CurrentAnimation == null) continue;
            if (!_hostByClock.TryGetValue(host, out var hostObj)) continue;
            var def = host.Definition;
            var hostPair = HostFramePair(hostObj);
            var beforeIdx = Math.Min(hostPair.Before, def.TimelineFrames - 1);
            var afterIdx = Math.Min(hostPair.After, def.TimelineFrames - 1);
            foreach (var track in def.Tracks)
            {
                if (!IsAttacherTrackName(track.Name)) continue;
                var fr = track.Frames[Math.Clamp(beforeIdx, 0, track.Frames.Length - 1)];
                var fa = track.Frames[Math.Clamp(afterIdx, 0, track.Frames.Length - 1)];
                // v1.0.28 (B34): 1051 UpdateAttacherTrack 1380-1382 -> ParseAttacherTrack 1271-1278
                // first does "if (theTransform.mFrame == -1.0f) return;" and GetCurrentTransform /
                // GetTransformAtTime 568-571 sets mFrame=-1 when before.F>=0 / after.F==-1 /
                // fraction>0 (mTruncateDisappearingFrames=true). Without this check the attached
                // child (Sunflower / ZombieArmy / dancers / giants …) stayed alive one MTK frame
                // interval (0.143s, 8-9 display frames) after its host cel had already been hidden
                // by B33 — visible as old plants/zombies standing on the black cut.
                if (fr.F < 0f || (fa.F < 0f && hostPair.Frac > 0f) || string.IsNullOrEmpty(fr.Text) ||
                    !TryParseAttacher(fr.Text, out var name, out var animTrack, out var rate, out var loopType))
                {
                    RemoveAttachment(host, track.Index);
                    continue;
                }
                EnsureAttachment(hostObj, host, track, name, animTrack, rate, loopType);
            }
        }
    }

    private enum CreditAttachLoop { Loop, Hold, Once }

    private static bool TryParseAttacher(string text, out string reanimName, out string trackName,
        out float rate, out CreditAttachLoop loop)
    {
        reanimName = ""; trackName = ""; rate = 12f; loop = CreditAttachLoop.Loop;
        if (string.IsNullOrEmpty(text)) return false;
        var sep = text.IndexOf("__", StringComparison.Ordinal);
        if (sep < 0) return false;
        var rest = text[(sep + 2)..];
        var tagStart = rest.IndexOf('[');
        var trackSep = rest.IndexOf("__", StringComparison.Ordinal);
        if (trackSep >= 0 && tagStart >= 0 && tagStart < trackSep) return false; // invalid per source
        if (trackSep >= 0)
        {
            reanimName = rest[..trackSep];
            trackName = tagStart >= 0 ? rest[(trackSep + 2)..tagStart] : rest[(trackSep + 2)..];
        }
        else if (tagStart >= 0)
        {
            reanimName = rest[..tagStart];
        }
        else reanimName = rest;
        if (tagStart >= 0)
        {
            var i = tagStart;
            while (i < rest.Length)
            {
                var open = rest.IndexOf('[', i);
                if (open < 0) break;
                var close = rest.IndexOf(']', open + 1);
                if (close < 0) break;
                var code = rest[(open + 1)..close];
                if (float.TryParse(code, NumberStyles.Float, CultureInfo.InvariantCulture, out var r)) rate = r;
                else if (code == "hold") loop = CreditAttachLoop.Hold;
                else if (code == "once") loop = CreditAttachLoop.Once;
                i = close + 1;
            }
        }
        return reanimName.Trim().Length > 0;
    }

    /// <summary>1051 Reanimation::GetFramesForLayer: first and last transform index where the
    /// named track has mFrame >= 0. Unlike the animation table this is inclusive of gaps.</summary>
    private static (int Start, int End) TrackLayerRange(ReanimDefinition def, string trackName)
    {
        var track = def.FindTrack(trackName);
        if (track != null)
        {
            var first = -1; var last = -1;
            for (var i = 0; i < track.Frames.Length; i++)
                if (track.Frames[i].F >= 0f) { if (first < 0) first = i; last = i; }
            if (first >= 0) return (first, last);
        }
        var anim = def.FindAnimation(trackName);
        if (anim != null) return (anim.StartFrame, anim.EndFrame);
        return (0, Math.Max(0, def.TimelineFrames - 1));
    }

    private static Color MultiplyColor(Color a, Color b) => new(
        // v1.0.27 (B26): 1051 TodCommon.cpp 1042-1055 ColorsMultiply = integer
        // ColorComponentMultiply: ClampInt(c1*c2/255,0,255) (truncating 8-bit multiply), not a
        // floating-point multiply rounded by the GPU. Truncate each component to 1/255.
        Mathf.Floor(Mathf.Clamp(a.R * b.R, 0f, 1f) * 255f) / 255f, Mathf.Floor(Mathf.Clamp(a.G * b.G, 0f, 1f) * 255f) / 255f,
        Mathf.Floor(Mathf.Clamp(a.B * b.B, 0f, 1f) * 255f) / 255f, Mathf.Floor(Mathf.Clamp(a.A * b.A, 0f, 1f) * 255f) / 255f);

    private static float TrackAlphaAt(CreditHost host, ReanimTrack track, out int beforeIdx, out int afterIdx, out float frac)
    {
        var pair = HostFramePair(host);
        beforeIdx = Math.Clamp(pair.Before, 0, track.Frames.Length - 1);
        afterIdx = Math.Clamp(pair.After, 0, track.Frames.Length - 1);
        frac = pair.Frac;
        return Mathf.Lerp(track.Frames[beforeIdx].A, track.Frames[afterIdx].A, frac);
    }

    private static Transform2D TrackTransformAt(CreditHost host, ReanimTrack track, int frameIndex)
    {
        var f = track.Frames[Math.Clamp(frameIndex, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(f.X, f.Y, f.Kx, f.Ky, f.Sx, f.Sy);
    }

    private static Transform2D TrackTransformCurrent(CreditHost host, ReanimTrack track, out int beforeIdx, out int afterIdx, out float frac)
    {
        TrackAlphaAt(host, track, out beforeIdx, out afterIdx, out frac);
        var b = track.Frames[Math.Clamp(beforeIdx, 0, track.Frames.Length - 1)];
        var a = track.Frames[Math.Clamp(afterIdx, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(
            Mathf.Lerp(b.X, a.X, frac), Mathf.Lerp(b.Y, a.Y, frac), Mathf.Lerp(b.Kx, a.Kx, frac),
            Mathf.Lerp(b.Ky, a.Ky, frac), Mathf.Lerp(b.Sx, a.Sx, frac), Mathf.Lerp(b.Sy, a.Sy, frac));
    }

    private void EnsureAttachment(CreditHost hostObj, ReanimPlayer host, ReanimTrack hostTrack, string reanimName,
        string animTrack, float rate, CreditAttachLoop loopType)
    {
        if (!_attachments.TryGetValue(host, out var map))
        {
            map = new Dictionary<int, CreditAttachment>();
            _attachments[host] = map;
        }
        var def = LoadCreditDefinition(reanimName);
        if (def == null)
        {
            if (CreditDataPlaceholderAttachers.Contains(reanimName))
            {
                // Original 1051 data placeholder (see CreditDataPlaceholderAttachers). 1051
                // Reanimator.cpp 1398-1401 calls AttachmentDie for REANIM_NONE; no visual.
                var key = reanimName + "@" + host.Definition?.Name + ":" + hostTrack.Name;
                if (_creditPlaceholderLogged.Add(key))
                    GD.Print($"CREDITS 1051 placeholder attacher skipped (no ReanimationType, no visual): {reanimName} " +
                             $"(host {host.Definition?.Name}:{hostTrack.Name}); original compiled reanim text is literal 'attacher__{reanimName}'");
            }
            else if (_attachmentWarned.Add("def:" + reanimName))
            {
                GD.PushWarning($"CREDITS attachment definition missing: {reanimName} (host {host.Definition?.Name}:{hostTrack.Name})");
            }
            RemoveAttachment(host, hostTrack.Index);
            return;
        }
        // 1051 TrackInstance key is the track index, not the name. Credits_Main* ship duplicate
        // track names (attacher__Stage2 text + image; two attacher__ZombieArmy2), so a name map
        // deleted one attachment per tick / shared one dancer between two tracks.
        if (!map.TryGetValue(hostTrack.Index, out var att))
        {
            att = new CreditAttachment { Host = host, HostTrack = hostTrack.Name, HostTrackIndex = hostTrack.Index };
            map[hostTrack.Index] = att;
        }

        var loop = loopType == CreditAttachLoop.Loop;
        var (start, end) = animTrack.Length > 0 ? TrackLayerRange(def, animTrack) : (0, Math.Max(0, def.TimelineFrames - 1));
        if (animTrack.Length > 0 && def.FindTrack(animTrack) == null && def.FindAnimation(animTrack) == null &&
            _attachmentWarned.Add("anim:" + reanimName + "/" + animTrack))
            GD.PushWarning($"CREDITS attachment animation missing: {reanimName}/{animTrack}");
        var label = animTrack.Length > 0 ? animTrack : "all";
        var speed = rate / Math.Max(0.001f, def.Fps);
        var signature = def.Name + "|" + start + "|" + end + "|" + rate.ToString(CultureInfo.InvariantCulture);

        var createdNew = att.ChildHost == null || !GodotObject.IsInstanceValid(att.ChildHost.Clock) ||
            !ReferenceEquals(att.ChildHost.Def, def);
        if (createdNew)
        {
            if (att.ChildHost != null) DestroyAttachmentHost(att.ChildHost);
            var container = _attachContainers.TryGetValue((host, hostTrack.Index), out var parentNode)
                ? parentNode : _stageRoot;
            var childHost = CreateHost(def, $"CreditAttach_{reanimName}_{host.Name}_{hostTrack.Index}_",
                start, end, loop, speed, container, _attachmentPlayers);
            childHost.Label = label;
            childHost.Rate = rate;
            _attachmentHostClocks.Add(childHost.Clock);
            att.ChildHost = childHost;
            // 1051 TurnOffTongues recurses with the hosting track index: a Zombie_credits_dance
            // child hides anim_tongue unless aParentTrack % 4 == 1.
            BuildHostSequence(childHost, null, container, _attachmentPlayers, skipAttachments: false);
            // 1051 CreditScreen::TurnOffTongues (1424-1441) hides anim_tongue of every
            // Zombie_credits_dance reanim unless its hosting track index % 4 == 1. This has to
            // be applied AFTER BuildHostSequence: the image clone players are created there,
            // and hiding the track only on the clock (no tracks drawn) left the tongue visible.
            if (def.Name.Equals("Zombie_credits_dance", StringComparison.OrdinalIgnoreCase) && hostTrack.Index % 4 != 1)
                foreach (var p in childHost.Players) p.HiddenTracks.Add("anim_tongue");
        }
        var child = att.ChildHost!;
        if (!createdNew && (att.StartFrame != start || att.EndFrame != end))
        {
            // 1051 UpdateAttacherTrack: StartBlend(20) then SetFramesForLayer on a range change.
            foreach (var p in child.Players) p.StartBlend(20);
            foreach (var p in child.Players) p.PlayFrameRange(label, start, end, loop, speed);
        }
        att.StartFrame = start;
        att.EndFrame = end;
        child.StartFrame = start;
        child.EndFrame = end;
        child.Rate = rate;
        child.Label = label;
        child.Loop = loop;
        child.Rate = rate;
        foreach (var p in child.Players)
        {
            p.SetLoop(loop);
            // v1.0.27 (B20): image players of non-loop children run at the source GetFrameTime
            // span (count-1)/count; the child clock keeps the raw rate so HostFramePair and the
            // mAnimTime==1 hold tick stay identical to 1051.
            var pcount = Math.Max(1, p.CurrentAnimation?.FrameCount ?? 1);
            p.Speed = !ReferenceEquals(p, child.Clock) && !loop && pcount > 1 ? speed * (pcount - 1f) / pcount : speed;
        }
        // 1051 UpdateAttacherTrack + AttachmentPropogateColor: child color override = parent
        // color override * host track color, alpha *= host track transform alpha.
        TrackAlphaAt(hostObj, hostTrack, out _, out _, out _);
        var parentAlpha = SampleTrackAlphaCurrent(hostObj, hostTrack);
        // 1051 Reanimator.cpp 1432-1433: ColorsMultiply then
        // aColor.mAlpha = ClampInt(FloatRoundToInt(aTransform.mAlpha * aColor.mAlpha), 0, 255).
        var effective = MultiplyColor(hostObj.ColorOverride, new Color(1f, 1f, 1f,
            Mathf.Floor(Mathf.Clamp(parentAlpha, 0f, 1f) * 255f + 0.5f) / 255f));
        child.ColorOverride = effective;
        // v1.0.26: 1051 Reanimator.cpp 1404-1413 UpdateAttacherTrack: a newly created child
        // sets the HOST's mFrameBasePose = NO_BASE_POSE; GetAttachmentOverlayMatrix then uses an
        // identity base pose (Reanimator.cpp 923-926). The previous v1.0.25 "first attach only"
        // inverse produced a one-tick offset correction: every new attachment was drawn at
        // (0,0)/its base pose for its first visible tick and snapped to the authored transform
        // on the next tick (the "new zombie flashes at the refresh point" report). Do NOT invert
        // here. The only Credits caller that sets a real base pose is UpdateBlink's
        // AttachToAnotherReanimation(Sunflower, "anim_idle"), handled in UpdateCreditBlink.
        var overlay = TrackTransformCurrent(hostObj, hostTrack, out _, out _, out _);
        hostObj.HasEverAttached = true;
        foreach (var p in child.Players)
        {
            p.OverlayTransform = hostObj.Clock.OverlayTransform * overlay;
            p.Tint = effective;
            p.QueueRedraw();
        }
        att.ReanimName = reanimName;
        att.AnimTrack = animTrack;
        att.Rate = rate;
        att.Loop = loop;
        att.Hold = loopType == CreditAttachLoop.Hold;
        att.Signature = signature;
    }

    private static float SampleTrackAlphaCurrent(CreditHost host, ReanimTrack track)
    {
        var pair = HostFramePair(host);
        var bIdx = Math.Clamp(pair.Before, 0, track.Frames.Length - 1);
        var aIdx = Math.Clamp(pair.After, 0, track.Frames.Length - 1);
        return Mathf.Lerp(track.Frames[bIdx].A, track.Frames[aIdx].A, pair.Frac);
    }

    private void DestroyAttachmentHost(CreditHost childHost)
    {
        var clock = childHost.Clock;
        if (_attachments.TryGetValue(clock, out var nested))
        {
            foreach (var nestedAtt in nested.Values.ToArray())
                if (nestedAtt.ChildHost != null) DestroyAttachmentHost(nestedAtt.ChildHost);
            _attachments.Remove(clock);
        }
        // Containers belong to this host's sequence (the parent's track container is NOT freed).
        foreach (var key in _attachContainers.Keys.Where(k => k.Host == clock).ToArray())
        {
            if (_attachContainers.Remove(key, out var container) && GodotObject.IsInstanceValid(container))
            {
                container.GetParent()?.RemoveChild(container);
                container.QueueFree();
            }
        }
        foreach (var layer in childHost.TextLayers)
        {
            if (!GodotObject.IsInstanceValid(layer)) continue;
            layer.GetParent()?.RemoveChild(layer);
            layer.QueueFree();
        }
        foreach (var p in childHost.Players)
        {
            _attachmentPlayers.Remove(p);
            _hostByClock.Remove(p);
            if (!GodotObject.IsInstanceValid(p)) continue;
            p.GetParent()?.RemoveChild(p);
            p.QueueFree();
        }
        _hostByClock.Remove(clock);
        _attachmentHostClocks.Remove(clock);
    }

    private void RemoveAttachment(ReanimPlayer host, int hostTrackIndex)
    {
        if (!_attachments.TryGetValue(host, out var map)) return;
        if (!map.Remove(hostTrackIndex, out var att)) return;
        if (att.ChildHost != null) DestroyAttachmentHost(att.ChildHost);
    }

    /// <summary>v1.0.27 (B20): 1051 Reanimation::GetFrameTime (Reanimator.cpp 835-856) walks
    /// mFrameStart + mAnimTime * (mFrameCount - 1) for non-FULL_LAST clips, i.e. the source frame
    /// position is cursor * (count-1)/count when the host clock cursor advances at animTime*count
    /// (our non-loop ReanimPlayer.Advance adds fps*0.01 per 100Hz tick and finishes at cursor>=count,
    /// which keeps the phase-switch / timed-event animTime exactly on the 1051 tick). Image clone
    /// players are given the compensated speed in FlushImages and sample natively; every sampling
    /// of a host clock (text, attacher tracks, overlay transforms, clip windows, CircleFade)
    /// must go through this pair, otherwise every cel/text/attacher is up to one frame early.</summary>
    private static (int Before, int After, float Frac) HostFramePair(CreditHost host)
    {
        var anim = host.Clock.CurrentAnimation;
        if (anim == null) return (0, 0, 0f);
        var count = Math.Max(1, anim.FrameCount);
        var cursor = Mathf.Clamp(host.Clock.Cursor, 0f, Math.Max(0f, count - 0.0001f));
        var local = cursor;
        if (!host.Loop && count > 1) local = cursor * (count - 1f) / count;
        var li = Math.Clamp((int)MathF.Floor(local), 0, count - 1);
        var start = anim.StartFrame;
        return (start + li, start + Math.Min(li + 1, count - 1), Mathf.Clamp(local - MathF.Floor(local), 0f, 1f));
    }

    // ---------------------------------------------------------------- text tracks
    /// <summary>1051 Reanimator::DrawTrack text rules: transform sampled from before/after
    /// (position/skew/scale/alpha interpolated); StringWidth from the unscaled font; matrix
    /// T(-w/2, ascent) * Transform * overlay * T(-0.5,-0.5); DrawTrack returns false when the
    /// before frame is blank (mFrame &lt; 0) and when alpha &lt;= 0. Text/font come from the before
    /// transform (GetTransformAtTime 564-566), never from the after frame.</summary>
    private void DrawTextTracksForHost(CanvasItem canvas, CreditHost host, ReanimTrack[] tracks)
    {
        if (_phase == PhaseEnd) return;
        var def = host.Def;
        var anim = host.Clock.CurrentAnimation;
        if (anim == null) return;
        var (beforeIdx, afterIdx, frac) = HostFramePair(host);
        foreach (var tr in tracks)
        {
            var fb = tr.Frames[Math.Clamp(beforeIdx, 0, tr.Frames.Length - 1)];
            var fa = tr.Frames[Math.Clamp(afterIdx, 0, tr.Frames.Length - 1)];
            if (fb.F < 0f) continue;                       // GetTransformAtTime: blank before frame
            // B33: 1051 GetTransformAtTime 568-571 with mTruncateDisappearingFrames=true: when
            // the before cel is visible but the after cel is the blank (-1) frame and fraction>0,
            // the track is hidden immediately (no extra 0.143s tail of the last text cel).
            if (fa.F < 0f && frac > 0f) continue;
            if (string.IsNullOrEmpty(fb.Text)) continue;   // mText from the before transform only
            if (string.IsNullOrEmpty(fb.Font)) continue;   // mFont from the before transform only
            var alpha = Mathf.Lerp(fb.A, fa.A, frac);
            if (alpha <= 0.0001f) continue;
            var font = ResolveCreditTextFont(def, tr, beforeIdx, fb.Font);
            if (font == null) continue;
            var trackColor = ResolveCreditTextColor(def, tr, beforeIdx);
            // 1051 Reanimator.cpp 637-651: trackColor * mColorOverride (integer multiply) then
            // aImageAlpha = FloatRoundToInt(transformAlpha * colorAlpha).
            var baseColor = MultiplyColor(trackColor, host.ColorOverride);
            var imageAlpha = Mathf.Floor(Mathf.Clamp(baseColor.A * alpha, 0f, 1f) * 255f + 0.5f) / 255f;
            var color = new Color(baseColor.R, baseColor.G, baseColor.B, imageAlpha);
            if (color.A <= 0.0001f) continue;
            var text = fb.Text;
            var width = font.Measure(text, 1f);
            var x = Mathf.Lerp(fb.X, fa.X, frac);
            var y = Mathf.Lerp(fb.Y, fa.Y, frac);
            var sx = Mathf.Lerp(fb.Sx, fa.Sx, frac);
            var sy = Mathf.Lerp(fb.Sy, fa.Sy, frac);
            var kx = Mathf.Lerp(fb.Kx, fa.Kx, frac);
            var ky = Mathf.Lerp(fb.Ky, fa.Ky, frac);
            // 1051 Reanimator.cpp 692-715: base T(-w/2, ascent), then Transform, overlay,
            // and finally the 0.5 px track drawing nudge.
            var local = new Transform2D(new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(-width * 0.5f, 0f));
            var matrix = host.Clock.OverlayTransform * ReanimPlayer.BuildMatrix(x, y, kx, ky, sx, sy) * local;
            matrix = new Transform2D(new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(-0.5f, -0.5f)) * matrix;
            canvas.DrawSetTransformMatrix(matrix);
            DrawBaselineText(canvas, font, text, 0f, font.Base, 1f, color);
            canvas.DrawSetTransformMatrix(Transform2D.Identity);
        }
    }

    private MenuFont? ResolveCreditTextFont(ReanimDefinition def, ReanimTrack track, int frameIndex, string symbol)
    {
        var key = "BrianneTod32";
        if (def.Name.Equals("Credits_WeAreTheUndead", StringComparison.OrdinalIgnoreCase))
            key = "BrianneTod32Black";
        else if ((_phase == PhaseMain2 || _phase == PhaseMain3) &&
                 (track.Name.Equals("Words", StringComparison.OrdinalIgnoreCase) ||
                  track.Name.Equals("Words2", StringComparison.OrdinalIgnoreCase)) && frameIndex < 124)
            key = "BrianneTod32Black";
        else if (symbol.Equals("FONT_BRIANNETOD32BLACK", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod32Black";
        else if (symbol.Equals("FONT_BRIANNETOD32", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod32";
        else if (symbol.Equals("FONT_BRIANNETOD16", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod16";
        if (_creditFonts.TryGetValue(key, out var cached)) return cached;
        var f = Assets.Font(key);
        _creditFonts[key] = f;
        return f;
    }

    private Color ResolveCreditTextColor(ReanimDefinition def, ReanimTrack track, int frameIndex)
    {
        if (def.Name.Equals("Credits_WeAreTheUndead", StringComparison.OrdinalIgnoreCase))
        {
            // 1051 UpdateMovie 1198-1203 sets ONLY bubbletext1..3 black; ShakyText is an
            // image track. Any other text track keeps the default white track color.
            return track.Name.Equals("bubbletext1", StringComparison.OrdinalIgnoreCase) ||
                   track.Name.Equals("bubbletext2", StringComparison.OrdinalIgnoreCase) ||
                   track.Name.Equals("bubbletext3", StringComparison.OrdinalIgnoreCase)
                ? Colors.Black : Colors.White;
        }
        if (_phase == PhaseMain2 || _phase == PhaseMain3)
        {
            // v1.0.27 (B18): 1051 UpdateMovie 1184-1192 compares the CONTINUOUS mAnimTime with
            // frameFactor*124. frameFactor=1/(TimelineFrames-1). The discrete before-frame test
            // switched to white ~4.6 ticks (100Hz) early for Main2/Main3 (384/330 frames).
            var f = 1f / Math.Max(1, (_phaseDef?.TimelineFrames ?? 1) - 1);
            return CurrentAnimTime() < f * 124f ? Colors.Black : Colors.White;
        }
        return Colors.White;
    }

    private readonly List<ParticleEffectState> _creditParticleStates = new();
    private readonly List<ParticleEffectState> _creditParticleAdditiveStates = new();
    private readonly List<int> _creditStrobeTicks = new();
    private ParticleEffectState? _creditFogState;
    private uint _creditParticleSeed = 0x9E3779B9u;
    public int CreditParticleStateCount => _creditParticleStates.Count + _creditParticleAdditiveStates.Count;
    public IReadOnlyList<ParticleEffectState> CreditParticleStates => _creditParticleStates;
    public IReadOnlyList<ParticleEffectState> CreditParticleAdditiveStates => _creditParticleAdditiveStates;
    public IReadOnlyList<int> CreditStrobeTicks => _creditStrobeTicks;

    private static string CreditParticleKey(string kind) => kind switch
    {
        "strobe" => "credit_strobe", "rayswipe" => "credit_rayswipe", "zombieheadwipe" => "credit_zombieheadwipe",
        "fog" => "credit_fog", "melonsplash" => "melonsplash", _ => "",
    };

    /// <summary>1051 AddTodParticle with the converted 1051 XML definitions (particles.json
    /// credit_strobe / credit_rayswipe / credit_zombieheadwipe / credit_fog / melonsplash).
    /// ParticleEffectState mirrors PvzpParticleSystem (100 Hz Step, same emitters/tracks/fields).</summary>
    private void SpawnCreditParticle(string kind, float x, float y)
    {
        _particlesSpawned.Add(kind);
        var key = CreditParticleKey(kind);
        if (key.Length == 0 || !ParticleCatalog.TryGet(key, out var def))
        {
            GD.PushWarning($"CREDITS particle system '{key}' missing from particles.json");
            return;
        }
        // v1.0.27: 1051 AddTodParticle happens after mEffectSystem->Update, so the first
        // emitter update (and first visible frame) is the NEXT 100Hz tick: particleDuration 6
        // gives visible ticks T+1..T+6. Store 7 here, decay at the start of each later
        // AdvanceCreditEffects, and skip the fresh value (7) in DrawCreditEffects so the first
        // white fill is T+1 (previously it was drawn one tick early, T..T+5).
        if (kind == "strobe") _creditStrobeTicks.Add(7);
        _creditParticleSeed = unchecked(_creditParticleSeed * 1664525u + 1013904223u);
        var state = new ParticleEffectState(def, x, y, _creditParticleSeed);
        // One ParticleStateLayer draws every normal item in _Draw and its built-in
        // AdditivePass child draws ONLY the particles whose OWN emitter has flag 256.
        // Routing a whole system with any additive emitter into an Add-material layer made
        // Credits_RaysWipe's non-additive AwardGlow additive (1051 RenderParticle uses the
        // per-emitter draw mode). Keeping every state here also preserves spawn order.
        _creditParticleStates.Add(state);
        if (kind == "fog") _creditFogState = state;
    }

    private void ClearCreditParticle(string kind)
    {
        _particlesCleared.Add(kind);
        if (kind == "strobe") { _creditStrobeTicks.Clear(); }
        var key = CreditParticleKey(kind);
        if (kind == "fog" && _creditFogState != null)
        {
            _creditFogState.KillImmediately();
            _creditParticleStates.Remove(_creditFogState);
            _creditFogState = null;
        }
        _creditParticleStates.RemoveAll(s => s.Name == key);
        _creditParticleAdditiveStates.RemoveAll(s => s.Name == key);
    }

    /// <summary>One 100 Hz CreditScreen Update: decay the 6-tick strobe fullscreen fill,
    /// PvzpParticleSystem Step (current states), SystemMove fog to Background2.x+856, and drop Finished.</summary>
    private void AdvanceCreditEffects()
    {
        for (var i = _creditStrobeTicks.Count - 1; i >= 0; i--)
        {
            var left = _creditStrobeTicks[i] - 1;
            if (left <= 0) _creditStrobeTicks.RemoveAt(i); else _creditStrobeTicks[i] = left;
        }
        // v1.0.29 (B29): 1051 UpdateMovie 1125-1127 steps the effect system BEFORE the timed
        // events; the fog SystemMove(bg2.x+856,230) is only done in the timed-event block at
        // 1286-1303 AFTER the step (and after the frame-188 spawn), so newly spawned fog
        // particles use the previous tick's emitter centre. Background2 pans -6.67px/frame
        // during frames 188..248 (~0.95px/tick); moving before the step shifted every spawn by
        // one tick. The Translate now lives only in UpdateTimedEvents.
        StepStateList(_creditParticleStates);
        StepStateList(_creditParticleAdditiveStates);
    }

    private void StepStateList(List<ParticleEffectState> states)
    {
        for (var i = states.Count - 1; i >= 0; i--)
        {
            var s = states[i];
            s.Step();
            if (ReferenceEquals(s, _creditFogState)) continue;
            if (s.Finished) states.RemoveAt(i);
        }
    }

    private readonly List<string> _particlesSpawned = new();
    private readonly List<string> _particlesCleared = new();
    public IReadOnlyList<string> CreditParticlesSpawned => _particlesSpawned;
    public IReadOnlyList<string> CreditParticlesCleared => _particlesCleared;

    private readonly HashSet<ReanimDefinition> _sunflowerAliasesRegistered = new();

    /// <summary>1051 UpdateMovie 1398-1420: FindSubReanim(REANIM_SUNFLOWER) + SetImageOverride
    /// on track "anim_idle" for the five singing head cels and the Main3 wink.</summary>
    private CreditHost? FindAttachmentHost(string defName)
    {
        for (var i = 0; i < _attachmentHostClocks.Count; i++)
        {
            var clock = _attachmentHostClocks[i];
            if (!GodotObject.IsInstanceValid(clock) || !_hostByClock.TryGetValue(clock, out var host)) continue;
            if (host.Def.Name.Equals(defName, StringComparison.OrdinalIgnoreCase)) return host;
        }
        return null;
    }

    /// <summary>All live attachment hosts with this definition (1051 FindSubReanim returns only
    /// the first; during the 1051 stage crossfade two Sunflowers are visible at once and the
    /// second kept the idle smiling head for ~14 ticks while the other was singing).</summary>
    private List<CreditHost> FindAttachmentHosts(string defName)
    {
        var result = new List<CreditHost>();
        for (var i = 0; i < _attachmentHostClocks.Count; i++)
        {
            var clock = _attachmentHostClocks[i];
            if (!GodotObject.IsInstanceValid(clock) || !_hostByClock.TryGetValue(clock, out var host)) continue;
            if (host.Def.Name.Equals(defName, StringComparison.OrdinalIgnoreCase)) result.Add(host);
        }
        return result;
    }

    private void ApplySunflowerImageOverride()
    {
        if (_phase >= PhaseEnd || _phaseDef == null) return;
        var sunHosts = FindAttachmentHosts("Sunflower");
        if (sunHosts.Count == 0) return;
        var frameFactor = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        var wink = _phase == PhaseMain3 && CurrentAnimTime() > frameFactor * 255f;
        var symbol = wink ? "IMAGE_REANIM_SUNFLOWER_HEAD_WINK" : _sunflowerFrame switch
        {
            1 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING1",
            2 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING2",
            3 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING3",
            4 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING4",
            5 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING5",
            _ => null,
        };
        foreach (var sunHost in sunHosts)
        {
            var def = sunHost.Def;
            if (_sunflowerAliasesRegistered.Add(def))
            {
                for (var i = 1; i <= 5; i++)
                    Assets.ReanimLibrary?.RegisterImageAlias(def, $"IMAGE_REANIM_SUNFLOWER_HEAD_SING{i}", $"reanim/SunFlower_head_sing{i}.png");
                Assets.ReanimLibrary?.RegisterImageAlias(def, "IMAGE_REANIM_SUNFLOWER_HEAD_WINK", "reanim/SunFlower_head_wink.png");
            }
            foreach (var p in sunHost.Players)
            {
                if (symbol == null) p.ClearTrackImageOverride("anim_idle");
                else p.SetTrackImageOverride("anim_idle", symbol);
            }
            if (wink)
            {
                // 1051 UpdateMovie 1401-1407: once the wink starts both the sunflower and the
                // stage reanim cancel the current 100 Hz advance (their mAnimTime is decremented
                // by exactly one Update step). Every per-track player of those hosts must freeze.
                foreach (var p in sunHost.Players) p.Advance(-0.01f);
                foreach (var p in sunHost.Players) p.QueueRedraw();
            }
        }
        if (wink)
        {
            foreach (var stageHost in FindAttachmentHosts("Credits_stage"))
            {
                foreach (var p in stageHost.Players) p.Advance(-0.01f);
                foreach (var p in stageHost.Players) p.QueueRedraw();
            }
        }
    }

    private readonly Random _creditShakeRng = new(0x5A17);

    /// <summary>1051 UpdateMovie 1205-1213: Credits_WeAreTheUndead track "ShakyText"
    /// mShakeOverride = 2.0 once the main Credits reanim passes frameFactor*112; each Update
    /// randoms mShakeX/mShakeY in [-2,2] (RandRangeFloat) -> SetTrackShakeOffset.</summary>
    private void UpdateUndeadShakyText()
    {
        if (_phaseDef == null || _phase < PhaseMain2 || _phase >= PhaseEnd) return;
        var undead = FindAttachmentHost("Credits_WeAreTheUndead");
        if (undead == null) return;
        var f = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        var shaking = CurrentAnimTime() > f * 112f;
        var sx = shaking ? (float)(_creditShakeRng.NextDouble() * 4.0 - 2.0) : 0f;
        var sy = shaking ? (float)(_creditShakeRng.NextDouble() * 4.0 - 2.0) : 0f;
        foreach (var p in undead.Players) p.SetTrackShakeOffset("ShakyText", sx, sy);
    }

    private (bool Pool, bool NightPool, bool DoorBottom, bool Chimney, bool Disco, bool Fog) ComputeCreditDrawFlags()
    {
        if (_phaseDef == null || _stagePlayers.Count == 0 || _phase >= PhaseEnd) return default;
        var probe = _stagePlayers[0];
        var animTime = CurrentAnimTime();
        var f = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        var bg1 = SampleTrackForClip(probe, "Background").Visible;
        var bg2 = SampleTrackForClip(probe, "Background2").Visible;
        bool pool = false, night = false, door = false, chimney = false, disco = false, fog = false;
        if (_phase == PhaseMain1)
        {
            if (animTime > f * 203f && animTime < f * 268f) pool = true;
            if (animTime > f * 305f && animTime < f * 339f) { pool = true; door = true; }
        }
        else if (_phase == PhaseMain2)
        {
            if (animTime > f * 187f && animTime < f * 249f)
            {
                pool = true; night = true;
                if (bg1 || bg2) disco = true;
            }
            if (animTime > f * 123f && animTime < f * 189f && bg1) disco = true;
            if (animTime > f * 189f && animTime < f * 249f && bg2) { disco = true; fog = true; }
        }
        else if (_phase == PhaseMain3)
        {
            if (animTime > f * 123f && animTime < f * 218f) chimney = true;
            if (animTime > f * 217f && bg1) disco = true;
        }
        // CreditScreen::Draw: without a live Background2 (inner door) neither the pool effect
        // nor the door bottom / chimney mask is drawn (aDrawPool etc. live inside the else).
        if (!bg2) { pool = false; night = false; door = false; chimney = false; }
        return (pool, night, door, chimney, disco, fog);
    }

    /// <summary>1051 CreditScreen::Draw 865-995: aBackground2G carries mTransX = bg2.x+220;
    /// pool effects/masks are drawn relative to that offset.</summary>
    private void DrawBackgroundEffects(CanvasItem canvas)
    {
        if (_phaseDef == null || _stagePlayers.Count == 0) return;
        var flags = ComputeCreditDrawFlags();
        if (!flags.DoorBottom && !flags.Pool) return;
        var bg2 = SampleTrackForClip(_stagePlayers[0], "Background2");
        if (!bg2.Visible) return;
        var offX = bg2.X + 220f;
        if (flags.Pool || flags.NightPool)
        {
            _poolEffect ??= new PoolWaterEffect(Assets);
            // The original PoolEffect tests untransformed stage vertices against g->mClipRect
            // (0..800) then draws through the graphics mTransX offset. cameraX = -offX shifts
            // the mesh; visibleClip is shifted equally so the vertex gate equals the source.
            _poolEffect.Draw(canvas, _creditsPoolCounter, -offX, new Rect2(offX, 0f, BoardWidth, BoardHeight), flags.NightPool);
        }
        if (flags.DoorBottom)
        {
            var overlay = Assets.Texture("images/background3_gameover_interior_overlay.png");
            if (overlay != null) canvas.DrawTexture(overlay, new Vector2(offX - 171f, 241f));
        }
    }

    /// <summary>1051 Draw 948-962: disco lights on the clipped stage, then the fog machine at
    /// aBackground2G.DrawImage(IMAGE_REANIM_CREDITS_FOGMACHINE, 600, 200).</summary>
    private void DrawMidEffects(CanvasItem canvas)
    {
        if (_phaseDef == null || _stagePlayers.Count == 0) return;
        var flags = ComputeCreditDrawFlags();
        if (flags.Disco)
        {
            var animTime = CurrentAnimTime();
            var discoTime = _phaseDef.TimelineFrames * animTime / _phaseDef.Fps;
            DrawDisco(canvas, 600f, 450f, discoTime);
            DrawDisco(canvas, 200f, 450f, discoTime);
        }
        if (flags.Fog)
        {
            var bg2 = SampleTrackForClip(_stagePlayers[0], "Background2");
            var machine = LoadCreditEffectTexture("reanim/textures/reanim/Credits_fogmachine.png");
            if (machine != null && bg2.Visible)
                canvas.DrawTexture(machine, new Vector2(bg2.X + 220f + 600f, 200f));
        }
    }

    private void DrawMaskEffects(CanvasItem canvas)
    {
        if (_phaseDef == null || _stagePlayers.Count == 0) return;
        var flags = ComputeCreditDrawFlags();
        if (!flags.DoorBottom && !flags.Chimney) return;
        var bg2 = SampleTrackForClip(_stagePlayers[0], "Background2");
        if (!bg2.Visible) return;
        var offX = bg2.X + 220f;
        if (flags.DoorBottom)
        {
            var mask = Assets.Texture("images/background3_gameover_mask.png");
            if (mask != null) canvas.DrawTexture(mask, new Vector2(offX - 172f, 234f));
        }
        if (flags.Chimney)
        {
            var mask = Assets.Texture("images/background5_gameover_mask.png");
            if (mask != null) canvas.DrawTexture(mask, new Vector2(offX - 220f, 81f));
        }
    }

    /// <summary>1051 DrawDisco (CreditScreen.cpp 601-659): two triangle pairs per centre from
    /// four ellipse-offset screen corners, texture IMAGE_REANIM_CREDITS_DISCOLIGHTS, white
    /// vertex colour alpha 128, UV (0,0)/(1,0)/(1,1)/(0,1).</summary>
    private void DrawDisco(CanvasItem canvas, float centerX, float centerY, float time)
    {
        if (_phaseDef == null) return;
        var tex = LoadCreditEffectTexture("reanim/textures/reanim/Credits_DiscoLights.png");
        if (tex == null) return;
        float c = MathF.Cos(time), s = MathF.Sin(time);
        float x1 = c * 600f, y1 = s * 200f;
        float x2 = -s * 600f, y2 = c * 200f;
        float x3 = -c * 600f, y3 = -s * 200f;
        float x4 = s * 600f, y4 = -c * 200f;
        var p1 = new Vector2(x1 + centerX, y1 + centerY);
        var p2 = new Vector2(x2 + centerX, y2 + centerY);
        var p3 = new Vector2(x3 + centerX, y3 + centerY);
        var p4 = new Vector2(x4 + centerX, y4 + centerY);
        var color = new Color(1f, 1f, 1f, 128f / 255f);
        var colors = new[] { color, color, color };
        canvas.DrawPolygon(new[] { p1, p2, p4 }, colors, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1) }, tex);
        canvas.DrawPolygon(new[] { p4, p2, p3 }, colors, new[] { new Vector2(0, 1), new Vector2(1, 0), new Vector2(1, 1) }, tex);
    }

    /// <summary>1051 CreditScreen::DrawFogEffect 680-720: 14x7 fog cells from IMAGE_FOG (8 cels,
    /// 210x190 each), animated colour variant; caller supplies the linear fade percent.</summary>
    private void DrawFogGrid(CanvasItem canvas)
    {
        if (_phaseDef == null || _stagePlayers.Count == 0) return;
        var flags = ComputeCreditDrawFlags();
        if (!flags.Fog) return;
        var bg2 = SampleTrackForClip(_stagePlayers[0], "Background2");
        if (!bg2.Visible) return;
        var fog = LoadCreditEffectTextureMasked("images/fog.jpg", "images/fog_.jpg");
        if (fog == null) return;
        var f = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        var animTime = CurrentAnimTime();
        var percent = AnimateCurveFloatTime(f * 189f, f * 249f, animTime, 0f, 1f, 1);
        var animSeconds = _phaseDef.TimelineFrames * animTime / (_phaseDef.Fps * 0.01f);
        var aTime = animSeconds * MathF.PI * 2f;
        var offX = bg2.X + 220f;
        // v1.0.27 (B27): 1051 DrawFogEffect (CreditScreen.cpp 666) computes
        // "int aFadeAmount = theTime * 255.0f;" (truncation), then uses that integer as alpha.
        var fade = Mathf.Floor(Mathf.Clamp(percent, 0f, 1f) * 255f);
        for (var x = 0; x < 14; x++)
        {
            for (var y = 0; y < 7; y++)
            {
                var celLook = x + (x + 17) * y;
                var celCol = celLook % 8;
                var posX = x * 80f - 15f + offX;
                var posY = y * 85f + 200f;
                var phaseX = 6f * MathF.PI * x / 14f;
                var phaseY = 6f * MathF.PI * y / 7f;
                var motion = 13f + 4f * MathF.Sin(aTime / 900f + phaseY) + 8f * MathF.Sin(aTime / 500f + phaseX);
                var colorVariant = (int)(255f - (celLook % 20) * 1.5f - motion * 1.5f);
                var lightVariant = (int)(255f - (celLook % 20) - motion);
                var col = new Color(colorVariant / 255f, colorVariant / 255f, lightVariant / 255f, fade / 255f);
                canvas.DrawTextureRectRegion(fog, new Rect2(posX, posY, 210f, 190f), new Rect2(celCol * 210f, 0f, 210f, 190f), col);
            }
        }
    }

    private void UpdateCreditDoorClip()
    {
        if (_doorClipControl == null) return;
        _doorClipControl.ClipContents = ComputeCreditDrawFlags().DoorBottom;
    }

    /// <summary>1051 CreditScreen::UpdateBlink (1018-1048): every 700 UpdateMovie calls a
    /// Sunflower anim_blink ReanimPlayer (rate 15, full-last-frame once) is attached at the
    /// sub-reanim's "anim_idle" track; Main3 stops blinking after frame 200.</summary>
    private void UpdateCreditBlink()
    {
        _blinkCountdown--;
        if (_blinkCountdown > 0) return;
        _blinkCountdown = 700;
        if (_phaseDef == null || _phase >= PhaseEnd) return;
        if (_phase == PhaseMain3)
        {
            var f = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
            if (CurrentAnimTime() > f * 200f) return;
        }
        foreach (var sunflower in FindAttachmentHosts("Sunflower"))
        {
            if (!GodotObject.IsInstanceValid(sunflower.Clock)) continue;
            var def = sunflower.Def;
            if (def.FindTrack("anim_blink") == null && def.FindAnimation("anim_blink") == null) continue;
            var (start, end) = TrackLayerRange(def, "anim_blink");
            var idle = def.FindTrack("anim_idle");
            if (idle == null) continue;
            // 1051 UpdateBlink 1042-1046: aBlinkReanim->AttachToAnotherReanimation(aSunFlowerReanim,
            // "anim_idle") sets the SUNFLOWER's mFrameBasePose = its current mFrameStart (idle start,
            // frame 4). GetAttachmentOverlayMatrix (Reanimator.cpp 948-961) then always draws the
            // blink with idleCurrent * hostOverlay * inverse(idle base pose at that frame). Without
            // inverse(idle@4) the 30x16 eyelid cels are offset by the whole head position (~+10,+15)
            // and land on the mouth/cheek - the reported "singing mouth glitches" during blinks.
            var basePose = TrackTransformAt(sunflower, idle, sunflower.StartFrame);
            var player = new ReanimPlayer { Name = "CreditSunflowerBlink", AutoAdvance = false, Visible = true };
            var container = sunflower.Clock.GetParent() as Node2D ?? _stageRoot;
            container.AddChild(player);
            player.SetProcess(false);
            player.ConfigureFrameRange(def, "anim_blink", start, end, false, 15f / Mathf.Max(0.001f, def.Fps));
            player.OverlayTransform = sunflower.Clock.OverlayTransform *
                (TrackTransformCurrent(sunflower, idle, out _, out _, out _) * basePose.AffineInverse());
            player.Tint = sunflower.ColorOverride;
            RegisterPhaseRedraw(player);
            _creditBlinks.Add(new CreditBlinkState { Player = player, Host = sunflower, BasePoseFrame = sunflower.StartFrame });
        }
    }

    private void AdvanceCreditBlinks(float delta)
    {
        if (_creditBlinks.Count == 0) return;
        for (var i = _creditBlinks.Count - 1; i >= 0; i--)
        {
            var b = _creditBlinks[i];
            var hostValid = GodotObject.IsInstanceValid(b.Host.Clock) &&
                            GodotObject.IsInstanceValid(b.Host.Clock.GetParent());
            if (!GodotObject.IsInstanceValid(b.Player) || !hostValid || b.Player.IsFinished)
            {
                if (GodotObject.IsInstanceValid(b.Player)) b.Player.QueueFree();
                _creditBlinks.RemoveAt(i);
                continue;
            }
            b.Player.Advance(delta);
            var idle = b.Host.Def.FindTrack("anim_idle");
            if (idle != null)
            {
                var idleBase = TrackTransformAt(b.Host, idle, b.BasePoseFrame);
                b.Player.OverlayTransform = b.Host.Clock.OverlayTransform *
                    (TrackTransformCurrent(b.Host, idle, out _, out _, out _) * idleBase.AffineInverse());
            }
            b.Player.Tint = b.Host.ColorOverride;
            b.Player.QueueRedraw();
            if (b.Player.IsFinished)
            {
                b.Player.QueueFree();
                _creditBlinks.RemoveAt(i);
            }
        }
    }

    private void DrawBrainLayer(CanvasItem canvas)
    {
        if (_phase == PhaseEnd) return;
        if (_brainDraw && _brainTexture != null)
            canvas.DrawTexture(_brainTexture, new Vector2(_brainX, _brainY));
    }

    private readonly struct CreditTrackSample
    {
        public readonly bool Visible;
        public readonly string? Image;
        public readonly int CelW;
        public readonly int CelH;
        public readonly float X;
        public readonly float Y;
        public CreditTrackSample(bool visible, string? image, int celW, int celH, float x, float y)
            { Visible = visible; Image = image; CelW = celW; CelH = celH; X = x; Y = y; }
    }

    private CreditTrackSample SampleTrackForClip(ReanimPlayer player, string trackName)
    {
        var def = player.Definition;
        var anim = player.CurrentAnimation;
        var track = def?.FindTrack(trackName);
        if (def == null || anim == null || track == null) return new CreditTrackSample(false, null, 0, 0, 0, 0);
        var count = Math.Max(1, anim.FrameCount);
        var cursor = Mathf.Clamp(player.Cursor, 0f, Math.Max(0f, count - 0.0001f));
        // v1.0.27 (B20): source GetFrameTime span (count-1) for the non-loop root clock passed here.
        var localPos = count > 1 ? cursor * (count - 1f) / count : cursor;
        var local = Math.Clamp((int)MathF.Floor(localPos), 0, count - 1);
        var beforeIdx = Math.Min(anim.StartFrame + local, def.TimelineFrames - 1);
        var afterIdx = Math.Min(anim.StartFrame + Math.Min(local + 1, count - 1), def.TimelineFrames - 1);
        var fi = Mathf.Clamp(localPos - MathF.Floor(localPos), 0f, 1f);
        var fb = track.Frames[Math.Clamp(beforeIdx, 0, track.Frames.Length - 1)];
        var fa = track.Frames[Math.Clamp(afterIdx, 0, track.Frames.Length - 1)];
        var info = string.IsNullOrEmpty(fb.Image) ? null : def.GetTexture(fb.Image);
        // B33: 1051 GetTransformAtTime truncate rule also applies to the transform used by
        // CreditScreen::Draw's Background/Background2 visible tests (DrawClippedBackgrounds,
        // pool/disco/fog flags) and to SampleTrackForClip's clip-window sampling.
        var visible = fb.F >= 0f && !(fa.F < 0f && fi > 0f) && !string.IsNullOrEmpty(fb.Image) && info != null;
        return new CreditTrackSample(visible, fb.Image, info?.CelWidth ?? 0, info?.CelHeight ?? 0,
            Mathf.Lerp(fb.X, fa.X, fi), Mathf.Lerp(fb.Y, fa.Y, fi));
    }

    /// <summary>1051 CreditScreen::Draw lines 803-864: Main2/Main3 first 125 frames show the next
    /// lawn through three 290x210 Credits_box windows. We draw the identical clipped background
    /// sub-rectangles on a child canvas before the group-1 Background tracks.</summary>
    private void DrawClippedBackgrounds(CanvasItem canvas)
    {
        var probe = _stagePlayers.Count > 0 ? _stagePlayers[0] : null;
        if (probe == null || _phaseDef == null || _phase >= PhaseEnd) return;
        var factor = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        var animTime = CurrentAnimTime();
        if (_phase == PhaseMain2 && factor * 125f > animTime)
        {
            var bg1 = Assets.Texture("images/background1.jpg");
            var bg2 = Assets.Texture("images/background2.jpg");
            DrawClipWindow(canvas, SampleTrackForClip(probe, "Background2"), bg1, -400f, -300f);
            DrawClipWindow(canvas, SampleTrackForClip(probe, "Background3"), bg1, -400f, -300f);
            DrawClipWindow(canvas, SampleTrackForClip(probe, "Background4"), bg2, -400f, -300f);
        }
        else if (_phase == PhaseMain3 && factor * 125f > animTime)
        {
            var bg1 = Assets.Texture("images/background1.jpg");
            var bg2 = Assets.Texture("images/background2.jpg");
            var bg3 = Assets.Texture("images/background3.jpg");
            var pool = Assets.Texture("images/pool.jpg");
            DrawClipWindow(canvas, SampleTrackForClip(probe, "Background"), bg1, -400f, -300f);
            var b3 = SampleTrackForClip(probe, "Background3");
            if (b3.Visible)
            {
                // aBackground3G.mTransX += transX - 20; mTransY += transY - 260;
                // clip(20,260,w-1,h-1); DrawImageF(IMAGE_BACKGROUND3, -220, 0); DrawImageF(IMAGE_POOL, 34, 278)
                var dx = b3.X - 20f; var dy = b3.Y - 260f;
                DrawClippedAt(canvas, bg3, new Vector2(-220f + dx, dy), new Rect2(20f + dx, 260f + dy, b3.CelW - 1, b3.CelH - 1));
                DrawClippedAt(canvas, pool, new Vector2(34f + dx, 278f + dy), new Rect2(20f + dx, 260f + dy, b3.CelW - 1, b3.CelH - 1));
            }
            DrawClipWindow(canvas, SampleTrackForClip(probe, "Background4"), bg2, -400f, -300f);
        }
    }

    /// <summary>v1.0.26 true 16:9 side-band extension for the MV's own wide backgrounds.
    /// Draws behind the real group-1 background. Only the uncovered band left of the image
    /// (when the 1051 pan has x > visible-left) or right of it (x+width < visible-right) is
    /// filled, using a horizontally mirrored copy of the adjacent image columns. The original
    /// 800x600 region is untouched (1051 artwork, no scaling/cropping/moving).</summary>
    private void DrawWideBackdropExtension(CanvasItem canvas)
    {
        if (_phaseDef == null || _mainClock == null || _mainClock.CurrentAnimation == null) return;
        var viewport = GetViewport();
        var visible = viewport != null ? viewport.GetVisibleRect().Size : new Vector2(BoardWidth, BoardHeight);
        var offset = WidescreenLayout.ContentOffset(visible);
        if (offset.X <= 0.01f) return;
        var left = -offset.X;
        var right = BoardWidth + offset.X;
        foreach (var trackName in WideBackdropTracks)
        {
            var sample = SampleTrackForClip(_mainClock, trackName);
            if (!sample.Visible || string.IsNullOrEmpty(sample.Image)) continue;
            var info = _phaseDef.GetTexture(sample.Image);
            var tex = info?.Texture;
            if (tex == null) continue;
            var w = info!.CelWidth;
            var h = info.CelHeight;
            // Only the 1400x600 background art (the 290x210 Credits_box windows are skipped).
            if (w <= BoardWidth + 1) continue;
            var x = sample.X;
            var y = sample.Y;
            var track = _phaseDef.FindTrack(trackName);
            var tint = track != null
                ? new Color(1f, 1f, 1f, Mathf.Clamp(SampleTrackAlphaCurrent(_rootHost!, track), 0f, 1f))
                : Colors.White;
            var leftGap = Mathf.Min((float)w, x - left);
            if (leftGap > 0.5f)
            {
                canvas.DrawSetTransformMatrix(new Transform2D(new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(x, y)));
                canvas.DrawTextureRectRegion(tex, new Rect2(0f, 0f, leftGap, h), new Rect2(0f, 0f, leftGap, h), tint);
                canvas.DrawSetTransformMatrix(Transform2D.Identity);
            }
            var imageRight = x + w;
            var rightGap = Mathf.Min((float)w, right - imageRight);
            if (rightGap > 0.5f)
            {
                canvas.DrawSetTransformMatrix(new Transform2D(new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(imageRight + rightGap, y)));
                canvas.DrawTextureRectRegion(tex, new Rect2(0f, 0f, rightGap, h), new Rect2(w - rightGap, 0f, rightGap, h), tint);
                canvas.DrawSetTransformMatrix(Transform2D.Identity);
            }
        }
    }

    /// <summary>True while the root reanim draws a Credits_CircleFade (Main3 frames 240..299).</summary>
    private bool CreditCircleFadeVisible()
    {
        if (_phaseDef == null || _mainClock?.CurrentAnimation is not { } anim) return false;
        var idx = Math.Clamp(HostFramePair(_rootHost!).Before, 0, _phaseDef.TimelineFrames - 1);
        foreach (var track in _phaseDef.Tracks)
        {
            var ni = Math.Min(idx + 1, track.Frames.Length - 1);
            var frame = track.Frames[Math.Clamp(idx, 0, track.Frames.Length - 1)];
            if (frame.F >= 0f && !(track.Frames[ni].F < 0f && _rootHost != null && HostFramePair(_rootHost).Frac > 0f) &&
                string.Equals(frame.Image, "IMAGE_REANIM_CREDITS_CIRCLEFADE", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void DrawWidePanelSideMask(CanvasItem canvas)
    {
        var viewport = GetViewport();
        var visible = viewport != null ? viewport.GetVisibleRect().Size : new Vector2(BoardWidth, BoardHeight);
        var offset = WidescreenLayout.ContentOffset(visible);
        if (offset.X <= 0.01f || _phaseDef == null || _rootHost?.Clock?.CurrentAnimation == null) return;
        // v1.0.27 (B22): 1051 Main3 240..299 is an iris wipe: tracks 56/57 (and later 53/54/55)
        // draw the 801x801 Credits_CircleFade cel (opaque black outside a transparent circular
        // hole), scaled 10.207 down to 1.0 over frames 240..255 and held to 299; tracks 52/56/57
        // shrink the square to a point on 298..299. On the 800x600 board the huge early cels
        // already cover the board, so the side bands must NOT snap to black on the first
        // CircleFade frame. The mask lives BELOW group2 (the cels draw on top and the shrinking
        // hole continuously uncovers the wide background) and only ramps in as the closing cel
        // approaches full-screen coverage (scale 1.9 -> 1.6; by then the shrinking iris hole no longer
        // reaches the side bands); while the cels shrink away (scale<1, frames 298..299) the iris
        // is closed to a point and the bands stay black until the cel
        // ends at frame 300 (background track also turns blank on 300, so the screen is black).
        var pair = HostFramePair(_rootHost!);
        var sClose = float.MaxValue;
        var hasClosingAway = false;
        var anyCel = false;
        foreach (var track in _phaseDef.Tracks)
        {
            if (pair.Before < 0 || pair.Before >= track.Frames.Length) continue;
            var b = track.Frames[pair.Before];
            if (b.F < 0f || !string.Equals(b.Image, "IMAGE_REANIM_CREDITS_CIRCLEFADE", StringComparison.OrdinalIgnoreCase)) continue;
            var a = track.Frames[Math.Clamp(pair.After, 0, track.Frames.Length - 1)];
            if (a.F < 0f && pair.Frac > 0f) continue; // B33: 1051 truncates the last cel at frac>0
            var sx = Mathf.Lerp(b.Sx, a.Sx, pair.Frac);
            var sy = Mathf.Lerp(b.Sy, a.Sy, pair.Frac);
            var s = Mathf.Min(Mathf.Abs(sx), Mathf.Abs(sy));
            if (s <= 0.0001f) continue;
            anyCel = true;
            if (s < 1.0f) hasClosingAway = true;
            else sClose = Mathf.Min(sClose, s);
        }
        if (!anyCel) return;
        float alpha;
        if (hasClosingAway) alpha = 1f;
        else if (sClose == float.MaxValue) return;
        else alpha = Mathf.Clamp((1.9f - sClose) / 0.3f, 0f, 1f);
        if (alpha <= 0.001f) return;
        var col = new Color(0f, 0f, 0f, alpha);
        canvas.DrawRect(new Rect2(-offset.X, -offset.Y, offset.X, visible.Y), col);
        canvas.DrawRect(new Rect2(BoardWidth, -offset.Y, offset.X, visible.Y), col);
    }

    /// <summary>v1.0.26-R01: group-1 replacement (root tracks whose name starts with
    /// "Background"). The MV's 1400-wide background images are drawn unclipped so they fill the
    /// true-16:9 visible span; all non-wide group-1 art (Credits_box 290x210 panel frames,
    /// including Main2 track1 / Main3 track0 sliding in from x=810) is geometrically clipped to
    /// the original 800x600 board. In 4:3 the same function draws the whole 800x600 screen.
    /// Output matches the old group-1 ReanimPlayer sampling (before-frame image, interpolated
    /// transform/alpha) in definition track order.</summary>
    private void DrawGroup1Backgrounds(CanvasItem canvas)
    {
        if (_phaseDef == null || _mainClock?.CurrentAnimation is not { } anim) return;
        var (pairBefore, pairAfter, frac) = HostFramePair(_rootHost!);
        var bIdx = Mathf.Clamp(pairBefore, 0, _phaseDef.TimelineFrames - 1);
        var aIdx = Mathf.Clamp(pairAfter, 0, _phaseDef.TimelineFrames - 1);
        var board = new Rect2(0f, 0f, BoardWidth, BoardHeight);
        foreach (var track in _phaseDef.Tracks)
        {
            if (!track.Name.StartsWith("Background", StringComparison.OrdinalIgnoreCase)) continue;
            var b = track.Frames[Math.Clamp(bIdx, 0, track.Frames.Length - 1)];
            var a = track.Frames[Math.Clamp(aIdx, 0, track.Frames.Length - 1)];
            if (b.F < 0f || (a.F < 0f && frac > 0f) || string.IsNullOrEmpty(b.Image)) continue; // B33 truncate
            var info = _phaseDef.GetTexture(b.Image);
            if (info == null) continue;
            var alpha = Mathf.Lerp(b.A, a.A, frac);
            if (alpha <= 0.001f) continue;
            var x = Mathf.Lerp(b.X, a.X, frac);
            var y = Mathf.Lerp(b.Y, a.Y, frac);
            var kx = Mathf.Lerp(b.Kx, a.Kx, frac);
            var ky = Mathf.Lerp(b.Ky, a.Ky, frac);
            var sx = Mathf.Lerp(b.Sx, a.Sx, frac);
            var sy = Mathf.Lerp(b.Sy, a.Sy, frac);
            var w = (float)info.CelWidth;
            var h = (float)info.CelHeight;
            if (w > BoardWidth + 1f)
            {
                // 1400-wide background art: the only group-1 art allowed outside the board.
                canvas.DrawSetTransformMatrix(ReanimPlayer.BuildMatrix(x, y, kx, ky, sx, sy));
                canvas.DrawTextureRectRegion(info.Texture, new Rect2(0f, 0f, w, h), new Rect2(0f, 0f, w, h),
                    new Color(1f, 1f, 1f, alpha));
                canvas.DrawSetTransformMatrix(Transform2D.Identity);
                continue;
            }
            // No rotated panel exists in the shipped credits data. Guard so an unexpected
            // rotated non-wide background can never spill outside the board.
            if (MathF.Abs(kx) > 0.0001f || MathF.Abs(ky) > 0.0001f) continue;
            var left = x + MathF.Min(0f, sx * w);
            var right = x + MathF.Max(0f, sx * w);
            var top = y + MathF.Min(0f, sy * h);
            var bottom = y + MathF.Max(0f, sy * h);
            var inter = new Rect2(left, top, right - left, bottom - top).Intersection(board);
            if (inter.Size.X <= 0.001f || inter.Size.Y <= 0.001f) continue;
            var sxAbs = MathF.Abs(sx) < 0.0001f ? 1f : sx;
            var syAbs = MathF.Abs(sy) < 0.0001f ? 1f : sy;
            var src = new Rect2((inter.Position.X - x) / sxAbs, (inter.Position.Y - y) / syAbs,
                inter.Size.X / sxAbs, inter.Size.Y / syAbs);
            canvas.DrawTextureRectRegion(info.Texture, inter, src, new Color(1f, 1f, 1f, alpha));
        }
    }

    /// <summary>v1.0.26-R02/B14: true while the phase is in the 1051 "clipped background
    /// windows" opening. Mirrors DrawClippedBackgrounds: Main2/Main3 only and
    /// CurrentAnimTime() < frameFactor * 125 (frames 0..124).</summary>
    private bool CreditOpeningWindowPhase()
    {
        if (_phase is not (PhaseMain2 or PhaseMain3) || _phaseDef == null) return false;
        var factor = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        // v1.0.29 (B35 / A): 1051 only clips on the physical 800x600 screen; in 16:9 the MV must
        // not cut its wide content at the 4:3 board edge. The conditional Clip800 existed for the
        // Credits_box entrance (R01/R02: frames 0..~9, panels + preview windows + floating
        // foreground). The undead scene begins at anim frame 92 (Main2 root track 21 /
        // Main3 track 58 "attacher__undead" text key at 92): Credits_WeAreTheUndead head,
        // ShakyText caption from 112 (threshold), bubbletexts, the zombieheadwipe particle
        // system spawned at 120 and the opening strobes from 111.5 all live inside the 800
        // board clip until frame 125 in v1.0.27/28 — on 16:9 the head/effect/text were cut at
        // x=800 for those frames (user report). End the whole-board Clip800 at frame 92
        // (earlier than 125): the group1 Credits_box panels + preview windows keep their own
        // 800 clip (DrawGroup1Backgrounds / DrawClippedBackgrounds) so panel spill stays 0 and
        // the R01 windows (ticks 5715..5778 / 11202..11262 = frames 0..~9) are unchanged.
        // 4:3 800 has no side bands, so nothing changes there.
        return CurrentAnimTime() < factor * 92f;
    }

    /// <summary>Toggle the Clip800 container: ON only during the opening window phase, OFF
    /// afterwards so every stage group overflows the 800 board in wide scenes (B09).</summary>
    private void UpdateBoardClip()
    {
        if (_boardClipRoot == null || !GodotObject.IsInstanceValid(_boardClipRoot)) return;
        var clip = CreditOpeningWindowPhase();
        if (_boardClipRoot.ClipContents != clip) _boardClipRoot.ClipContents = clip;
    }

    private static readonly string[] WideBackdropTracks = { "Background", "Background2" };

    private static void DrawClipWindow(CanvasItem canvas, CreditTrackSample t, Texture2D? bg, float dx, float dy)
    {
        if (!t.Visible || bg == null) return;
        DrawClippedAt(canvas, bg, new Vector2(t.X + dx, t.Y + dy), new Rect2(t.X, t.Y, t.CelW - 1, t.CelH - 1));
    }

    private static void DrawClippedAt(CanvasItem canvas, Texture2D? texture, Vector2 destPos, Rect2 clip)
    {
        if (texture == null) return;
        var dest = new Rect2(destPos, new Vector2(texture.GetWidth(), texture.GetHeight()));
        // v1.0.26-R01: preview windows are 1051 board art; never draw them in the 16:9 side bands
        // (Main2/Main3 opening: the Credits_box windows slide in from x=810..).
        clip = clip.Intersection(new Rect2(0f, 0f, BoardWidth, BoardHeight));
        var intersection = dest.Intersection(clip);
        if (intersection.Size.X <= 0f || intersection.Size.Y <= 0f) return;
        var src = new Rect2(intersection.Position - dest.Position, intersection.Size);
        canvas.DrawTextureRectRegion(texture, intersection, src, Colors.White);
    }
}
