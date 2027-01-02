using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;
using PVZGodotZP.Level;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// v1.2.5 v1125-actor-state: exact ReanimPlayer snapshot (clip + frame range, cursor,
/// speed, loop/paused/finished/frozen, AutoAdvance, PlaySerial, blend counters, color
/// overrides, additive/shield colors, extra overlay, overlay transform, shield track sets,
/// track color/shake overrides, frame count override, clip material, imitater filter and
/// node transform/visibility). Playback is reconstructed with PlayFrameRange (works for
/// authored and explicit range clips) and the internal fields are overwritten directly, so
/// restoring never advances the cursor, never consumes RNG and never starts a blend.
/// </summary>
public partial class ReanimPlayer
{
    internal JsonObject CaptureStateV1125()
    {
        var o = new JsonObject
        {
            // v1.3.1: node props (zIndex/visible/position/rotation/scale/modulate...) are derived
            // presentation and are no longer captured. Only the generic animation fields below.
            ["def"] = _definition?.Name ?? string.Empty,
            ["isPlaying"] = IsPlaying,
            ["isFinished"] = IsFinished,
            ["autoAdvance"] = AutoAdvance,
            ["paused"] = _paused,
            ["frozen"] = _frozen,
            ["loop"] = _loop,
            ["cursor"] = _cursor,
            ["speed"] = _speed,
            ["fullLastFrameLoop"] = FullLastFrameLoop,
            ["frameCountOverride"] = _frameCountOverride,
            ["playSerial"] = PlaySerial,
            ["inlineAttached"] = InlineAttached,
            ["overlay"] = ActorStateCodecV1125Encode.Transform2D(_overlayTransform),
            ["tint"] = ActorStateCodecV1125Encode.Color(_tint),
            ["extraAdditiveColor"] = ActorStateCodecV1125Encode.Color(_extraAdditiveColor),
            ["shieldTint"] = ActorStateCodecV1125Encode.Color(_shieldTint),
            ["shieldAdditiveColor"] = ActorStateCodecV1125Encode.Color(_shieldAdditiveColor),
            ["shieldOffsetX"] = _shieldOffsetX,
            ["combinedBaseMix"] = ActorStateCodecV1125Encode.Vector3(_combinedBaseMix),
            ["combinedShieldMix"] = ActorStateCodecV1125Encode.Vector3(_combinedShieldMix),
            ["combinedBaseTintAlpha"] = _combinedBaseTintAlpha,
            ["combinedShieldTintAlpha"] = _combinedShieldTintAlpha,
            ["hasActiveBlend"] = _hasActiveBlend,
            ["blendTickAccumulator"] = _blendTickAccumulator,
            ["clipBottomLocal"] = _clipBottomLocal.HasValue ? JsonValue.Create(_clipBottomLocal.Value) : null,
            ["extraOverlayEnabled"] = ExtraOverlayEnabled,
            ["extraOverlayColor"] = ActorStateCodecV1125Encode.Color(ExtraOverlayColor),
            ["izombieGhostPassesEnabled"] = IZombieGhostPassesEnabled,
            ["opacity"] = Opacity,
            ["showTrackParticles"] = ShowTrackParticles,
            ["truncateDisappearingFrames"] = TruncateDisappearingFrames,
        };
        if (_animation != null)
        {
            o["anim"] = new JsonObject
            {
                ["name"] = _animation.Name, ["start"] = _animation.StartFrame, ["end"] = _animation.EndFrame,
            };
        }
        else o["anim"] = null;
        if (_trackBlends != null)
        {
            var arr = new JsonArray();
            foreach (var b in _trackBlends)
            {
                arr.Add(b == null ? null : new JsonObject
                {
                    ["x"] = b.X, ["y"] = b.Y, ["kx"] = b.Kx, ["ky"] = b.Ky, ["sx"] = b.Sx, ["sy"] = b.Sy,
                    ["alpha"] = b.Alpha, ["counter"] = b.Counter, ["time"] = b.Time,
                });
            }
            o["trackBlends"] = arr;
        }
        var hidden = new JsonArray();
        foreach (var t in HiddenTracks) hidden.Add(t);
        o["hiddenTracks"] = hidden;
        var shield = new JsonArray();
        foreach (var t in _shieldTracks) shield.Add(t);
        o["shieldTracks"] = shield;
        var overShield = new JsonArray();
        foreach (var t in _overShieldTracks) overShield.Add(t);
        o["overShieldTracks"] = overShield;
        var colors = new JsonArray();
        foreach (var pair in _trackColorOverrides) colors.Add(new JsonArray(pair.Key, ActorStateCodecV1125Encode.Color(pair.Value)));
        o["trackColorOverrides"] = colors;
        var shakes = new JsonArray();
        foreach (var pair in _trackShakeOffsets) shakes.Add(new JsonArray(pair.Key, ActorStateCodecV1125Encode.Vector2(pair.Value)));
        o["trackShakeOffsets"] = shakes;
        if (_imitaterFilterMaterial != null)
        {
            var lum = 1.8f;
            try { lum = _imitaterFilterMaterial.GetShaderParameter("lum_mul").AsSingle(); } catch { }
            o["imitaterFilterLum"] = lum;
        }
        return o;
    }

    internal bool RestoreStateV1125(JsonObject o, out string error, bool applyNodeProps = true)
    {
        error = string.Empty;
        try
        {
            var defName = o["def"]?.GetValue<string>() ?? string.Empty;
            if (_definition == null) { error = $"player '{Name}' has no definition (saved '{defName}')"; return false; }
            if (!string.Equals(_definition.Name, defName, StringComparison.OrdinalIgnoreCase) && defName.Length > 0)
                error = $"definition mismatch player '{Name}': saved '{defName}' current '{_definition.Name}'";

            AutoAdvance = o["autoAdvance"]?.GetValue<bool>() ?? true;
            ExtraOverlayEnabled = o["extraOverlayEnabled"]?.GetValue<bool>() ?? false;
            if (o["extraOverlayColor"] is JsonObject eoc) ExtraOverlayColor = ActorStateCodecV1125Encode.ReadColor(eoc);
            IZombieGhostPassesEnabled = o["izombieGhostPassesEnabled"]?.GetValue<bool>() ?? false;
            Opacity = o["opacity"]?.GetValue<float>() ?? 1f;
            ShowTrackParticles = o["showTrackParticles"]?.GetValue<bool>() ?? true;
            TruncateDisappearingFrames = o["truncateDisappearingFrames"]?.GetValue<bool>() ?? false;

            var anim = o["anim"] as JsonObject;
            var loop = o["loop"]?.GetValue<bool>() ?? true;
            var speed = o["speed"]?.GetValue<float>() ?? 1f;
            if (anim != null)
            {
                var name = anim["name"]?.GetValue<string>() ?? string.Empty;
                var start = anim["start"]?.GetValue<int>() ?? 0;
                var end = anim["end"]?.GetValue<int>() ?? start;
                PlayFrameRange(name, start, end, loop, speed);
            }
            else
            {
                _animation = null;
                _loop = loop;
                _speed = speed;
                _cursor = 0f;
                IsPlaying = false;
                IsFinished = false;
            }

            _cursor = o["cursor"]?.GetValue<float>() ?? 0f;
            _speed = o["speed"]?.GetValue<float>() ?? _speed;
            _loop = loop;
            _paused = o["paused"]?.GetValue<bool>() ?? false;
            _frozen = o["frozen"]?.GetValue<bool>() ?? false;
            IsPlaying = o["isPlaying"]?.GetValue<bool>() ?? false;
            IsFinished = o["isFinished"]?.GetValue<bool>() ?? false;
            FullLastFrameLoop = o["fullLastFrameLoop"]?.GetValue<bool>() ?? false;
            _frameCountOverride = o["frameCountOverride"]?.GetValue<int>() ?? 0;
            PlaySerial = o["playSerial"]?.GetValue<long>() ?? PlaySerial;
            _overlayTransform = o["overlay"] is JsonObject ot ? ActorStateCodecV1125Encode.ReadTransform2D(ot) : Transform2D.Identity;
            _tint = o["tint"] is JsonObject tc ? ActorStateCodecV1125Encode.ReadColor(tc) : Colors.White;
            _extraAdditiveColor = o["extraAdditiveColor"] is JsonObject ac ? ActorStateCodecV1125Encode.ReadColor(ac) : Colors.Black;
            _shieldTint = o["shieldTint"] is JsonObject sc ? ActorStateCodecV1125Encode.ReadColor(sc) : Colors.White;
            _shieldAdditiveColor = o["shieldAdditiveColor"] is JsonObject sac ? ActorStateCodecV1125Encode.ReadColor(sac) : Colors.Black;
            _shieldOffsetX = o["shieldOffsetX"]?.GetValue<float>() ?? 0f;
            _combinedBaseMix = o["combinedBaseMix"] is JsonObject bm ? ActorStateCodecV1125Encode.ReadVector3(bm) : Vector3.Zero;
            _combinedShieldMix = o["combinedShieldMix"] is JsonObject sm ? ActorStateCodecV1125Encode.ReadVector3(sm) : Vector3.Zero;
            _combinedBaseTintAlpha = o["combinedBaseTintAlpha"]?.GetValue<float>() ?? 1f;
            _combinedShieldTintAlpha = o["combinedShieldTintAlpha"]?.GetValue<float>() ?? 1f;
            _combinedColorsValid = false;
            _hasActiveBlend = o["hasActiveBlend"]?.GetValue<bool>() ?? false;
            _blendTickAccumulator = o["blendTickAccumulator"]?.GetValue<float>() ?? 0f;
            _clipBottomLocal = o["clipBottomLocal"] is JsonValue cb && cb.TryGetValue<float>(out var clip) ? clip : null;

            if (o["trackBlends"] is JsonArray blends)
            {
                _trackBlends = new TrackBlendState[blends.Count];
                for (var i = 0; i < blends.Count; i++)
                {
                    if (blends[i] is not JsonObject b) { _trackBlends[i] = null!; continue; }
                    _trackBlends[i] = new TrackBlendState
                    {
                        X = b["x"]?.GetValue<float>() ?? 0f, Y = b["y"]?.GetValue<float>() ?? 0f,
                        Kx = b["kx"]?.GetValue<float>() ?? 0f, Ky = b["ky"]?.GetValue<float>() ?? 0f,
                        Sx = b["sx"]?.GetValue<float>() ?? 0f, Sy = b["sy"]?.GetValue<float>() ?? 0f,
                        Alpha = b["alpha"]?.GetValue<float>() ?? 1f,
                        Counter = b["counter"]?.GetValue<int>() ?? 0, Time = b["time"]?.GetValue<int>() ?? 0,
                    };
                }
            }
            else _trackBlends = null;

            HiddenTracks.Clear();
            if (o["hiddenTracks"] is JsonArray hidden)
                foreach (var t in hidden) if (t != null) HiddenTracks.Add(t.GetValue<string>());
            var shield = new List<string>();
            if (o["shieldTracks"] is JsonArray shieldArr)
                foreach (var t in shieldArr) if (t != null) shield.Add(t.GetValue<string>());
            var overShield = new List<string>();
            if (o["overShieldTracks"] is JsonArray overArr)
                foreach (var t in overArr) if (t != null) overShield.Add(t.GetValue<string>());
            SetShieldGroupTracks(shield, overShield);

            _trackColorOverrides.Clear();
            if (o["trackColorOverrides"] is JsonArray colors)
                foreach (var item in colors.OfType<JsonArray>())
                    if (item.Count == 2 && item[0] != null && item[1] is JsonObject co)
                        _trackColorOverrides[item[0]!.GetValue<string>()] = ActorStateCodecV1125Encode.ReadColor(co);
            _trackShakeOffsets.Clear();
            if (o["trackShakeOffsets"] is JsonArray shakes)
                foreach (var item in shakes.OfType<JsonArray>())
                    if (item.Count == 2 && item[0] != null && item[1] is JsonObject so)
                        _trackShakeOffsets[item[0]!.GetValue<string>()] = ActorStateCodecV1125Encode.ReadVector2(so);

            if (o.ContainsKey("imitaterFilterLum"))
            {
                var lum = o["imitaterFilterLum"]?.GetValue<float>() ?? 1.8f;
                ApplyImitaterWashedOutFilter(lum < 1.5f);
            }

            // v1.3.1 v131-resume-generic: the saved node snapshot (zIndex/visible/position/rotation/scale/
        // modulate/topLevel...) is DERIVED presentation and is never written back over a freshly
        // spawned, state-driven node. Only the generic animation fields above are restored.
        if (applyNodeProps && o["node"] is JsonObject np) ActorStateCodecV1125Encode.ApplyNodeProps(this, np);
            SyncAdditivePass();
            QueueRedraw();
            return true;
        }
        catch (Exception ex)
        {
            error = $"player '{Name}' restore failed: {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }
}
