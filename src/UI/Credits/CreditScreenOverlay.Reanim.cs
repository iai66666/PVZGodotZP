using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Credits;

public sealed partial class CreditScreenOverlay
{
    private ReanimDefinition? _phaseDef;
    private readonly List<ReanimPlayer> _stagePlayers = new();
    private readonly List<ReanimPlayer> _attachmentPlayers = new();
    private readonly Dictionary<ReanimPlayer, int> _playerGroup = new();
    private readonly Dictionary<ReanimPlayer, int> _playerParentTrack = new();
    private sealed class CreditBlinkState { public ReanimPlayer Player = null!; public ReanimPlayer Host = null!; }
    private readonly List<CreditBlinkState> _creditBlinks = new();
    private readonly Dictionary<int, Node2D> _attachmentRoots = new();
    private CreditScreenDrawLayer? _phasePreLayer;
    private CreditScreenDrawLayer? _bgFxLayer;
    private CreditScreenDrawLayer? _midFxLayer;
    private CreditScreenDrawLayer? _maskFxLayer;
    private Control? _doorClipControl;
    private PoolWaterEffect? _poolEffect;
    private int _creditsPoolCounter;
    private readonly Dictionary<ReanimPlayer, Dictionary<string, CreditAttachment>> _attachments = new();
    private readonly Dictionary<ReanimDefinition, List<ReanimTrack>> _textTrackCache = new();
    private readonly HashSet<string> _attachmentWarned = new(StringComparer.OrdinalIgnoreCase);

    private sealed class CreditAttachment
    {
        public ReanimPlayer Host = null!;
        public string HostTrack = "";
        public ReanimPlayer? Child;
        public string Signature = "";
        public string ReanimName = "";
        public string AnimTrack = "";
        public float Rate = 12f;
        public bool Loop = true;
        public bool Hold;
    }

    private bool StageFinished => _stagePlayers.Count > 0 && _stagePlayers[0].IsFinished;

    private void AdvanceStage(float delta)
    {
        if (_stagePlayers.Count == 0) return;
        foreach (var p in _stagePlayers)
        {
            p.Advance(delta);
            p.QueueRedraw();
        }
        UpdateAttachmentsFor(_stagePlayers);
        if (_attachmentPlayers.Count > 0)
        {
            for (var i = 0; i < _attachmentPlayers.Count; i++)
            {
                var p = _attachmentPlayers[i];
                if (!GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion()) continue;
                p.Advance(delta);
                p.QueueRedraw();
            }
            UpdateAttachmentsFor(_attachmentPlayers);
            AdvanceCreditBlinks(delta);
        }
    }

    private void BeginPhase(int phase)
    {
        var defName = phase switch { PhaseMain1 => "Credits_Main", PhaseMain2 => "Credits_Main2", PhaseMain3 => "Credits_Main3", _ => "" };
        if (defName.Length == 0) return;
        _phaseDef = Assets.Reanim(defName);
        if (_phaseDef == null)
        {
            _missingCreditAssets.Add(defName);
            GD.PushWarning($"CREDITS missing definition {defName}");
            EnterEnd();
            return;
        }
        ClearStage();
        _phaseDef = Assets.Reanim(defName); // ClearStage must not clear the definition
        _textTrackCache.Remove(_phaseDef, out _);
        var groups = ComputeRenderGroups(_phaseDef, phase);
        var counts = new int[4];
        // 1051 Draw draws clipped background rectangles (Main2/Main3 first 125 frames) BEFORE
        // reanim group 1. It is a real CanvasItem child that precedes the group players.
        _phasePreLayer = new CreditScreenDrawLayer { Name = "CreditClippedBackgrounds", Size = new Vector2(BoardWidth, BoardHeight), MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawClippedBackgrounds };
        _stageRoot.AddChild(_phasePreLayer);

        ReanimPlayer AddStagePlayer(int group, Node2D parent)
        {
            var visible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in _phaseDef.Tracks)
                if (groups.TryGetValue(t.Name, out var g) ? g == group : group == 0)
                    visible.Add(t.Name);
            var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in _phaseDef.Tracks)
                if (!visible.Contains(t.Name)) hidden.Add(t.Name);
            var player = new ReanimPlayer
            {
                Name = $"CreditStage_{defName}_Group{group}",
                AutoAdvance = false,
                Visible = true,
            };
            parent.AddChild(player);
            _playerGroup[player] = group;
            player.ConfigureFrameRange(_phaseDef, $"credit_{defName}_g{group}", 0, _phaseDef.TimelineFrames - 1, false, 1f);
            player.SetProcess(false);
            foreach (var h in hidden) player.HiddenTracks.Add(h);
            _stagePlayers.Add(player);
            _playerDrawOrder.Add(group);
            counts[group] = visible.Count;
            return player;
        }
        Node2D AddAttachmentRoot(int group, Node2D parent)
        {
            // Attachment children are standalone ReanimPlayers drawn AFTER the host group player
            // with a hand-composed absolute OverlayTransform (avoiding AttachInline's O(tracks)
            // CanvasItem layer rebuild per new dancer).
            var root = new Node2D { Name = $"CreditAttachLayer{group}" };
            parent.AddChild(root);
            _attachmentRoots[group] = root;
            return root;
        }
        CreditScreenDrawLayer MakeFx(string name, Action<CanvasItem> draw) => new()
        {
            Name = name, Size = new Vector2(BoardWidth, BoardHeight), MouseFilter = MouseFilterEnum.Ignore, DrawAction = draw,
        };

        // Exact 1051 Draw layer order:
        //   clipped-bg -> group1 -> [pool effect / door bottom overlay] -> group0 ->
        //   clip x>=48 [disco quads / fog machine -> group2] -> door+chimney masks -> group3
        AddStagePlayer(1, _stageRoot);
        AddAttachmentRoot(1, _stageRoot);
        _bgFxLayer = MakeFx("CreditBackgroundEffects", DrawBackgroundEffects);
        _stageRoot.AddChild(_bgFxLayer);

        AddStagePlayer(0, _stageRoot);
        AddAttachmentRoot(0, _stageRoot);

        _doorClipControl = new Control
        {
            Name = "CreditDoorClip48", Position = new Vector2(48, 0),
            Size = new Vector2(BoardWidth - 48, BoardHeight), ClipContents = false, MouseFilter = MouseFilterEnum.Ignore,
        };
        var doorClipInner = new Node2D { Name = "CreditDoorClipInner", Position = new Vector2(-48, 0) };
        _doorClipControl.AddChild(doorClipInner);
        _stageRoot.AddChild(_doorClipControl);
        _midFxLayer = MakeFx("CreditMidEffects", DrawMidEffects);
        doorClipInner.AddChild(_midFxLayer);
        AddStagePlayer(2, doorClipInner);
        AddAttachmentRoot(2, doorClipInner);

        _maskFxLayer = MakeFx("CreditMaskEffects", DrawMaskEffects);
        _stageRoot.AddChild(_maskFxLayer);

        AddStagePlayer(3, _stageRoot);
        AddAttachmentRoot(3, _stageRoot);

        _loadedDefinitionCounts.Add(_phaseDef.Tracks.Count);
        GD.Print($"CREDITS phase={phase} def={defName} fps={_phaseDef.Fps} frames={_phaseDef.TimelineFrames} tracks={_phaseDef.Tracks.Count} " +
                 $"groups1/0/2/3={counts[1]}/{counts[0]}/{counts[2]}/{counts[3]} texts={GetTextTracks(_phaseDef).Count}");
    }

    private void EnterPhase(int phase)
    {
        _phase = phase;
        _phaseTicks = 0;
        _phaseCounter = 0;
        _lastAnimTime = 0f;
        _brainDraw = false;
        _brainPosValid = false;
        BeginPhase(phase);
    }

    private void EnterEnd()
    {
        ClearStage();
        _phase = PhaseEnd;
        _phaseCounter = 0;
        _phaseTicks = 0;
        _brainDraw = false;
        _brainPosValid = false;
        _creditParticleStates.Clear();
        _creditParticleAdditiveStates.Clear();
        _creditStrobeTicks.Clear();
        _creditFogState = null;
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
        _playerGroup.Clear();
        _playerParentTrack.Clear();
        _creditBlinks.Clear();
        _attachmentRoots.Clear();
        _playerDrawOrder.Clear();
        _phasePreLayer = null;
        _bgFxLayer = null;
        _midFxLayer = null;
        _maskFxLayer = null;
        _doorClipControl = null;
    }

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
                if (!string.IsNullOrEmpty(f.Text))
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
    private void UpdateAttachmentsFor(List<ReanimPlayer> hosts)
    {
        for (var hi = 0; hi < hosts.Count; hi++)
        {
            var host = hosts[hi];
            if (!GodotObject.IsInstanceValid(host) || host.Definition == null || host.CurrentAnimation == null) continue;
            var def = host.Definition;
            var anim = host.CurrentAnimation;
            var cursor = host.Cursor;
            var count = Math.Max(1, anim.FrameCount);
            var local = Math.Clamp((int)Math.Floor(Math.Clamp(cursor, 0f, count - 1f)), 0, count - 1);
            var beforeIdx = Math.Min(anim.StartFrame + local, def.TimelineFrames - 1);
            foreach (var track in def.Tracks)
            {
                if (!track.Name.StartsWith("attacher__", StringComparison.OrdinalIgnoreCase)) continue;
                if (host.HiddenTracks.Contains(track.Name)) continue;
                var fr = track.Frames[Math.Clamp(beforeIdx, 0, track.Frames.Length - 1)];
                if (fr.F < 0f || string.IsNullOrEmpty(fr.Text) ||
                    !TryParseAttacher(fr.Text, out var name, out var animTrack, out var rate, out var loopType))
                {
                    RemoveAttachment(host, track.Name);
                    continue;
                }
                EnsureAttachment(host, track, name, animTrack, rate, loopType, beforeIdx);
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

    private void EnsureAttachment(ReanimPlayer host, ReanimTrack hostTrack, string reanimName, string animTrack,
        float rate, CreditAttachLoop loopType, int frameIndex)
    {
        if (!_attachments.TryGetValue(host, out var map))
        {
            map = new Dictionary<string, CreditAttachment>(StringComparer.OrdinalIgnoreCase);
            _attachments[host] = map;
        }
        var def = Assets.Reanim(reanimName);
        if (def == null)
        {
            if (_attachmentWarned.Add("def:" + reanimName))
                GD.PushWarning($"CREDITS attachment definition missing: {reanimName} (host {host.Definition?.Name}:{hostTrack.Name})");
            RemoveAttachment(host, hostTrack.Name);
            return;
        }
        if (!map.TryGetValue(hostTrack.Name, out var att))
        {
            att = new CreditAttachment { Host = host, HostTrack = hostTrack.Name };
            map[hostTrack.Name] = att;
        }

        var loop = loopType == CreditAttachLoop.Loop;
        var before = animTrack.Length > 0 ? def.FindAnimation(animTrack) : null;
        if (animTrack.Length > 0 && before == null)
        {
            if (_attachmentWarned.Add("anim:" + reanimName + "/" + animTrack))
                GD.PushWarning($"CREDITS attachment animation missing: {reanimName}/{animTrack}");
        }
        var start = before?.StartFrame ?? 0;
        var end = before?.EndFrame ?? Math.Max(0, def.TimelineFrames - 1);
        var label = animTrack.Length > 0 && before != null ? animTrack : "all";
        var signature = def.Name + "|" + label + "|" + start + "|" + end + "|" + loop + "|" + rate.ToString(CultureInfo.InvariantCulture);
        var needPlay = false;

        if (att.Child == null || !GodotObject.IsInstanceValid(att.Child) || !ReferenceEquals(att.Child.Definition, def))
        {
            DestroyAttachmentChild(host, hostTrack.Name, att);
            var child = new ReanimPlayer
            {
                Name = $"CreditAttach_{reanimName}_{host.Name}_{hostTrack.Name}",
                AutoAdvance = false,
                Visible = true,
            };
            var group = _playerGroup.TryGetValue(host, out var hg) ? hg : 0;
            var container = _attachmentRoots.TryGetValue(group, out var cr) ? cr : _stageRoot;
            container.AddChild(child);
            child.SetProcess(false);
            child.ConfigureFrameRange(def, "credit_attach_all", 0, Math.Max(0, def.TimelineFrames - 1), loop, rate / Math.Max(0.001f, def.Fps));
            att.Child = child;
            _attachmentPlayers.Add(child);
            _playerGroup[child] = group;
            // 1051 TurnOffTongues: recursion passes the host track index; Zombie_credits_dance
            // hides anim_tongue unless aParentTrack % 4 == 1.
            _playerParentTrack[child] = hostTrack.Index;
            if (def.Name.Equals("Zombie_credits_dance", StringComparison.OrdinalIgnoreCase) && hostTrack.Index % 4 != 1)
                child.HiddenTracks.Add("anim_tongue");
            needPlay = true;
        }
        var c = att.Child!;
        if (!string.Equals(att.Signature, signature, StringComparison.Ordinal) || needPlay)
        {
            c.PlayFrameRange(label, start, end, loop, rate / Math.Max(0.001f, def.Fps));
            att.Signature = signature;
        }
        c.Speed = rate / Math.Max(0.001f, def.Fps);
        c.OverlayTransform = host.OverlayTransform * host.GetTrackTransform(hostTrack.Name);
        c.Visible = true;
        att.ReanimName = reanimName;
        att.AnimTrack = animTrack;
        att.Rate = rate;
        att.Loop = loop;
        att.Hold = loopType == CreditAttachLoop.Hold;
    }

    private void DestroyAttachmentChild(ReanimPlayer host, string hostTrackName, CreditAttachment att)
    {
        if (att.Child == null) return;
        var child = att.Child;
        att.Child = null;
        DestroyAttachmentSubtree(child);
    }

    /// <summary>Remove an attachment and every attachment hosted by its own sub-tracks.</summary>
    private void DestroyAttachmentSubtree(ReanimPlayer child)
    {
        if (child == null) return;
        if (_attachments.TryGetValue(child, out var nested))
        {
            foreach (var nestedAtt in nested.Values.ToArray())
                if (nestedAtt.Child != null) DestroyAttachmentSubtree(nestedAtt.Child);
            _attachments.Remove(child);
        }
        _attachmentPlayers.Remove(child);
        _playerGroup.Remove(child);
        _playerParentTrack.Remove(child);
        if (!GodotObject.IsInstanceValid(child)) return;
        child.GetParent()?.RemoveChild(child);
        child.QueueFree();
    }

    private void RemoveAttachment(ReanimPlayer host, string hostTrackName)
    {
        if (!_attachments.TryGetValue(host, out var map)) return;
        if (!map.Remove(hostTrackName, out var att)) return;
        DestroyAttachmentChild(host, hostTrackName, att);
    }

    // ---------------------------------------------------------------- text over the reanim groups
    private void DrawStageText(CanvasItem canvas)
    {
        if (_phase == PhaseEnd) return;
        foreach (var p in _stagePlayers)
            DrawTextTracks(canvas, p, true);
        foreach (var p in _attachmentPlayers)
        {
            if (!GodotObject.IsInstanceValid(p) || !p.Visible) continue;
            DrawTextTracks(canvas, p, false);
        }
    }

    private void DrawTextTracks(CanvasItem canvas, ReanimPlayer player, bool stage)
    {
        var def = player.Definition;
        var anim = player.CurrentAnimation;
        if (def == null || anim == null) return;
        var texts = GetTextTracks(def);
        if (texts.Count == 0) return;
        var count = anim.FrameCount;
        if (count <= 0) return;
        var cursor = player.Cursor;
        var localBefore = Math.Clamp((int)Math.Floor(cursor), 0, count - 1);
        var localAfter = Math.Min(localBefore + 1, count - 1);
        var beforeIdx = anim.StartFrame + localBefore;
        var afterIdx = anim.StartFrame + localAfter;
        var frac = Mathf.Clamp(cursor - Mathf.Floor(cursor), 0f, 1f);
        foreach (var tr in texts)
        {
            if (player.HiddenTracks.Contains(tr.Name)) continue;
            var fb = tr.Frames[Math.Clamp(beforeIdx, 0, tr.Frames.Length - 1)];
            var fa = tr.Frames[Math.Clamp(afterIdx, 0, tr.Frames.Length - 1)];
            // 1051 DrawTrack: text is drawn only when mFont != nullptr. attacher__ tracks carry
            // a placeholder <text> with no font; those are attachment specs, never visible text.
            if (string.IsNullOrEmpty(fb.Font) && string.IsNullOrEmpty(fa.Font)) continue;
            var text = !string.IsNullOrEmpty(fb.Text) ? fb.Text : fa.Text;
            if (string.IsNullOrEmpty(text)) continue;
            var alpha = Mathf.Lerp(fb.A, fa.A, frac);
            if (alpha <= 0.001f) continue;
            var x = Mathf.Lerp(fb.X, fa.X, frac);
            var y = Mathf.Lerp(fb.Y, fa.Y, frac);
            var sx = Mathf.Lerp(fb.Sx, fa.Sx, frac);
            var sy = Mathf.Lerp(fb.Sy, fa.Sy, frac);
            var kx = Mathf.Lerp(fb.Kx, fa.Kx, frac);
            var ky = Mathf.Lerp(fb.Ky, fa.Ky, frac);
            var font = ResolveCreditTextFont(def, tr, beforeIdx, stage, fb.Font ?? fa.Font);
            if (font == null) continue;
            var color = ResolveCreditTextColor(def, tr, beforeIdx, stage);
            color.A = alpha;
            if (Mathf.Abs(kx) > 0.01f || Mathf.Abs(ky) > 0.01f || Mathf.Abs(sx - sy) > 0.05f)
            {
                // 1051 Transform + center alignment. Rare for the credits words; keep the
                // common no-rotation path exact and approximate rotated text with canvas space.
                DrawRotatedCreditText(canvas, font, text, x, y, sx, sy, kx, ky, color);
                continue;
            }
            var width = font.Measure(text, Mathf.Max(0.05f, sy));
            var bounds = font.InkBounds(text, Mathf.Max(0.05f, sy));
            var penX = x - width * 0.5f;
            var baseline = y + font.Base * sy;
            font.Draw(canvas, text, new Vector2(penX + bounds.Left, baseline + bounds.Top), sy, color);
        }
    }

    /// <summary>1051 DrawTrack text matrix: translate(-width/2, ascent) then
    /// MatrixFromTransform(x,y,kx,ky,sx,sy); TodDrawStringMatrix rasterises in that local space.
    /// We apply the same 2D affine via CanvasItem.DrawSetTransformMatrix so sx != sy and the
    /// rotation (kx,ky) are preserved for every text track.</summary>
    private void DrawRotatedCreditText(CanvasItem canvas, MenuFont font, string text, float x, float y,
        float sx, float sy, float kx, float ky, Color color)
    {
        if (string.IsNullOrEmpty(text)) return;
        var width = font.Measure(text, 1f);
        var scaleX = Mathf.Max(0.0001f, sx);
        var scaleY = Mathf.Max(0.0001f, sy);
        // Original: T(-w/2, mAscent) * MatrixFromTransform; its glyph top is 0 in that space.
        // Our ink renderer places glyph top at baseline-font.Base, so T(-w/2, 0) + baseline Base.
        var local = new Transform2D(new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(-width * 0.5f, 0f));
        var transform = ReanimPlayer.BuildMatrix(x, y, kx, ky, scaleX, scaleY) * local;
        canvas.DrawSetTransformMatrix(transform);
        DrawBaselineText(canvas, font, text, 0f, font.Base, 1f, color);
        canvas.DrawSetTransformMatrix(Transform2D.Identity);
    }

    private MenuFont? ResolveCreditTextFont(ReanimDefinition def, ReanimTrack track, int frameIndex, bool stage, string? symbol)
    {
        var key = "BrianneTod32";
        if (def.Name.Equals("Credits_WeAreTheUndead", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod32Black";
        else if (stage && (_phase == PhaseMain2 || _phase == PhaseMain3) &&
                 (track.Name.Equals("Words", StringComparison.OrdinalIgnoreCase) || track.Name.Equals("Words2", StringComparison.OrdinalIgnoreCase)) &&
                 frameIndex < 124) key = "BrianneTod32Black";
        else if (!string.IsNullOrEmpty(symbol))
        {
            if (symbol.Equals("FONT_BRIANNETOD32BLACK", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod32Black";
            else if (symbol.Equals("FONT_BRIANNETOD32", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod32";
            else if (symbol.Equals("FONT_BRIANNETOD16", StringComparison.OrdinalIgnoreCase)) key = "BrianneTod16";
        }
        if (_creditFonts.TryGetValue(key, out var cached)) return cached;
        var f = Assets.Font(key);
        _creditFonts[key] = f;
        return f;
    }

    private Color ResolveCreditTextColor(ReanimDefinition def, ReanimTrack track, int frameIndex, bool stage)
    {
        if (def.Name.Equals("Credits_WeAreTheUndead", StringComparison.OrdinalIgnoreCase)) return Colors.Black;
        if (stage && (_phase == PhaseMain2 || _phase == PhaseMain3))
            return frameIndex < 124 ? Colors.Black : Colors.White;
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
        if (kind == "strobe") _creditStrobeTicks.Add(6); // PARTICLE_FULLSCREEN (flag 512) FillRect ticks
        _creditParticleSeed = unchecked(_creditParticleSeed * 1664525u + 1013904223u);
        var state = new ParticleEffectState(def, x, y, _creditParticleSeed);
        var additive = false;
        for (var i = 0; i < def.Emitters.Count; i++)
            if ((def.Emitters[i].ParticleFlags & 256) != 0) additive = true;
        if (additive) _creditParticleAdditiveStates.Add(state); else _creditParticleStates.Add(state);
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
        // fog follows Background2 mTransX + 856, y=230 via ParticleEffectState.Translate (=SystemMove)
        if (_creditFogState != null && _stagePlayers.Count > 0)
        {
            var bg2 = SampleTrackForClip(_stagePlayers[0], "Background2");
            var targetX = bg2.X + 856f;
            _creditFogState.Translate(targetX - _creditFogState.CenterX, 230f - _creditFogState.CenterY);
        }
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
    private void ApplySunflowerImageOverride()
    {
        if (_phase >= PhaseEnd || _phaseDef == null) return;
        ReanimPlayer? sun = null;
        for (var i = 0; i < _attachmentPlayers.Count; i++)
        {
            var p = _attachmentPlayers[i];
            if (GodotObject.IsInstanceValid(p) && p.Definition != null &&
                p.Definition.Name.Equals("Sunflower", StringComparison.OrdinalIgnoreCase))
            { sun = p; break; }
        }
        if (sun == null) return;
        var def = sun.Definition!;
        if (_sunflowerAliasesRegistered.Add(def))
        {
            for (var i = 1; i <= 5; i++)
                Assets.ReanimLibrary?.RegisterImageAlias(def, $"IMAGE_REANIM_SUNFLOWER_HEAD_SING{i}", $"reanim/SunFlower_head_sing{i}.png");
            Assets.ReanimLibrary?.RegisterImageAlias(def, "IMAGE_REANIM_SUNFLOWER_HEAD_WINK", "reanim/SunFlower_head_wink.png");
        }
        var frameFactor = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        var wink = _phase == PhaseMain3 && CurrentAnimTime() > frameFactor * 255f;
        string? symbol = wink ? "IMAGE_REANIM_SUNFLOWER_HEAD_WINK" : _sunflowerFrame switch
        {
            1 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING1",
            2 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING2",
            3 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING3",
            4 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING4",
            5 => "IMAGE_REANIM_SUNFLOWER_HEAD_SING5",
            _ => null,
        };
        if (symbol == null) sun.ClearTrackImageOverride("anim_idle");
        else sun.SetTrackImageOverride("anim_idle", symbol);
        if (wink)
        {
            // 1051 UpdateMovie 1401-1407: after the wink starts both the sunflower and the
            // stage reanim advance backwards by one 100 Hz step per update (freeze pose).
            sun.Advance(-0.01f);
            ReanimPlayer? stage = null;
            for (var i = 0; i < _attachmentPlayers.Count; i++)
            {
                var p = _attachmentPlayers[i];
                if (GodotObject.IsInstanceValid(p) && p.Definition != null &&
                    p.Definition.Name.Equals("Credits_stage", StringComparison.OrdinalIgnoreCase))
                { stage = p; break; }
            }
            if (stage != null) stage.Advance(-0.01f);
            sun.QueueRedraw();
            stage?.QueueRedraw();
        }
    }

    private readonly Random _creditShakeRng = new(0x5A17);

    /// <summary>1051 UpdateMovie 1205-1213: Credits_WeAreTheUndead track "ShakyText"
    /// mShakeOverride = 2.0 once the main Credits reanim passes frameFactor*112; each Update
    /// randoms mShakeX/mShakeY in [-2,2] (RandRangeFloat) -> SetTrackShakeOffset.</summary>
    private void UpdateUndeadShakyText()
    {
        if (_phaseDef == null || _phase < PhaseMain2 || _phase >= PhaseEnd) return;
        ReanimPlayer? undead = null;
        for (var i = 0; i < _attachmentPlayers.Count; i++)
        {
            var p = _attachmentPlayers[i];
            if (GodotObject.IsInstanceValid(p) && p.Definition != null &&
                p.Definition.Name.Equals("Credits_WeAreTheUndead", StringComparison.OrdinalIgnoreCase))
            { undead = p; break; }
        }
        if (undead == null) return;
        var f = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
        if (CurrentAnimTime() > f * 112f)
        {
            var sx = (float)(_creditShakeRng.NextDouble() * 4.0 - 2.0);
            var sy = (float)(_creditShakeRng.NextDouble() * 4.0 - 2.0);
            undead.SetTrackShakeOffset("ShakyText", sx, sy);
        }
        else undead.SetTrackShakeOffset("ShakyText", 0f, 0f);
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
        var fade = percent * 255f;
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
        ReanimPlayer? sunflower = null;
        for (var i = 0; i < _attachmentPlayers.Count; i++)
        {
            var p = _attachmentPlayers[i];
            if (GodotObject.IsInstanceValid(p) && p.Definition != null &&
                p.Definition.Name.Equals("Sunflower", StringComparison.OrdinalIgnoreCase))
            { sunflower = p; break; }
        }
        if (sunflower == null) return;
        if (_phase == PhaseMain3)
        {
            var f = 1f / Math.Max(1, _phaseDef.TimelineFrames - 1);
            if (CurrentAnimTime() > f * 200f) return;
        }
        var def = sunflower.Definition;
        var blink = def?.FindAnimation("anim_blink");
        if (def == null || blink == null) return;
        var player = new ReanimPlayer { Name = "CreditSunflowerBlink", AutoAdvance = false, Visible = true };
        var group = _playerGroup.TryGetValue(sunflower, out var g) ? g : 0;
        var container = _attachmentRoots.TryGetValue(group, out var cr) ? cr : _stageRoot;
        container.AddChild(player);
        player.SetProcess(false);
        player.ConfigureFrameRange(def, "anim_blink", blink.StartFrame, blink.EndFrame, false, 15f / Mathf.Max(0.001f, def.Fps));
        player.OverlayTransform = sunflower.OverlayTransform * sunflower.GetTrackTransform("anim_idle");
        _creditBlinks.Add(new CreditBlinkState { Player = player, Host = sunflower });
    }

    private void AdvanceCreditBlinks(float delta)
    {
        if (_creditBlinks.Count == 0) return;
        for (var i = _creditBlinks.Count - 1; i >= 0; i--)
        {
            var b = _creditBlinks[i];
            if (!GodotObject.IsInstanceValid(b.Player) || !GodotObject.IsInstanceValid(b.Host) || b.Player.IsFinished)
            {
                if (GodotObject.IsInstanceValid(b.Player)) b.Player.QueueFree();
                _creditBlinks.RemoveAt(i);
                continue;
            }
            b.Player.Advance(delta);
            b.Player.OverlayTransform = b.Host.OverlayTransform * b.Host.GetTrackTransform("anim_idle");
            b.Player.QueueRedraw();
            if (b.Player.IsFinished)
            {
                b.Player.QueueFree();
                _creditBlinks.RemoveAt(i);
            }
        }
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
        var cursor = player.Cursor;
        var local = Math.Clamp((int)Math.Floor(Math.Clamp(cursor, 0f, count - 1f)), 0, count - 1);
        var beforeIdx = Math.Min(anim.StartFrame + local, def.TimelineFrames - 1);
        var afterIdx = Math.Min(beforeIdx + 1, def.TimelineFrames - 1);
        var fi = cursor - Mathf.Floor(cursor);
        var fb = track.Frames[Math.Clamp(beforeIdx, 0, track.Frames.Length - 1)];
        var fa = track.Frames[Math.Clamp(afterIdx, 0, track.Frames.Length - 1)];
        var info = string.IsNullOrEmpty(fb.Image) ? null : def.GetTexture(fb.Image);
        var visible = fb.F >= 0f && !string.IsNullOrEmpty(fb.Image) && info != null;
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

    private static void DrawClipWindow(CanvasItem canvas, CreditTrackSample t, Texture2D? bg, float dx, float dy)
    {
        if (!t.Visible || bg == null) return;
        DrawClippedAt(canvas, bg, new Vector2(t.X + dx, t.Y + dy), new Rect2(t.X, t.Y, t.CelW - 1, t.CelH - 1));
    }

    private static void DrawClippedAt(CanvasItem canvas, Texture2D? texture, Vector2 destPos, Rect2 clip)
    {
        if (texture == null) return;
        var dest = new Rect2(destPos, new Vector2(texture.GetWidth(), texture.GetHeight()));
        var intersection = dest.Intersection(clip);
        if (intersection.Size.X <= 0f || intersection.Size.Y <= 0f) return;
        var src = new Rect2(intersection.Position - dest.Position, intersection.Size);
        canvas.DrawTextureRectRegion(texture, intersection, src, Colors.White);
    }
}