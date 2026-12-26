using System;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Actors;

// R148 P48 COB_CANNON body clip controller. Data-driven by the cobCannon component state:
// ARMING/anim_unarmed_idle loop -> LOADING/anim_charge once-hold @12fps tick-driven ->
// READY/anim_idle loop @12fps -> FIRING/anim_shooting once-hold @12fps tick-driven.
public sealed partial class PlantActor
{
    private int _cobCannonVisualState = -1;
    private bool _cobReadyFlashing;

    private bool ApplyCobCannonVisual()
    {
        var comp = State.GetComponent<CobCannonComponent>();
        if (comp is null || State.IsPreview) return false;
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDefinition) return false;
        var state = State.State;
        var anim = comp.AnimationForState(state);
        if (_cobCannonVisualState != state ||
            !string.Equals(body.CurrentAnimation?.Name, anim, StringComparison.OrdinalIgnoreCase))
        {
            var isTickDriven = state is CobCannonComponent.StateLoading or CobCannonComponent.StateFiring;
            var loop = state is CobCannonComponent.StateArming or CobCannonComponent.StateReady;
            var baseFps = MathF.Max(0.001f, bodyDefinition.Fps);
            // LOADING charge and READY idle are both PlayBodyReanim(..., 12.0f); FIRING
            // anim_shooting is 12fps. ARMED idle loop uses the definition default fps.
            var speed = state is CobCannonComponent.StateLoading or CobCannonComponent.StateReady
                or CobCannonComponent.StateFiring ? 12f / baseFps : 1f;
            body.StartBlend(20);
            Sprite.PlayBody(anim, loop, speed, force: true);
            body.SeekFramePosition(0f);
            body.AutoAdvance = !isTickDriven;
            _cobCannonVisualState = state;
        }
        // R150: READY phase flashes the cannon (source CobCannon_cob track GetFlashingColor
        // on mMainCounter,75). Approximate over the whole Cob reanim player with a deterministic
        // triangle light pulse; arming/loading/firing restore white.
        if (state == CobCannonComponent.StateReady)
        {
            var phase = Host.Tick % 75;
            var wave = phase < 38 ? phase / 37f : (74 - phase) / 36f;
            var brightness = 0.55f + 0.45f * Math.Clamp(wave, 0f, 1f);
            body.SetColorOverride(new Color(brightness, brightness, brightness, 1f), Colors.Black);
            _cobReadyFlashing = true;
        }
        else if (_cobReadyFlashing)
        {
            body.SetColorOverride(Colors.White, Colors.Black);
            _cobReadyFlashing = false;
        }
        return true;
    }

    private void AdvanceCobCannonVisualTick()
    {
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive) return;
        if (State.State is not (CobCannonComponent.StateLoading or CobCannonComponent.StateFiring)) return;
        if (Sprite?.Body is { } body && !body.AutoAdvance)
            body.Advance(0.01f);
    }
}
