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
            // LOADING charge, READY idle and FIRING anim_shooting explicitly call
            // PlayBodyReanim(..., 12.0f). ARMING's initial anim_unarmed_idle does NOT:
            // PlantInitialize only calls SetFramesForLayer and keeps the already-rolled
            // generic body mAnimRate RandRangeFloat(10,15) (source 145-148,420-428).
            // The reload entry at UpdateShooting 3440 does pass the definition fps 12.
            var useRolledArmingRate = state == CobCannonComponent.StateArming && _cobCannonVisualState < 0;
            var fps = useRolledArmingRate ? MathF.Max(0.001f, State.BodyAnimationRateFps) :
                state is CobCannonComponent.StateLoading or CobCannonComponent.StateReady
                    or CobCannonComponent.StateFiring ? 12f : baseFps;
            var speed = fps / baseFps;
            body.StartBlend(20);
            Sprite.PlayBody(anim, loop, speed, force: true);
            body.SeekFramePosition(0f);
            body.AutoAdvance = !isTickDriven;
            _cobCannonVisualState = state;
        }
        // R151 V4/F-06: source Plant.cpp1695-1696 applies GetFlashingColor(mMainCounter,75)
        // ONLY to track CobCannon_cob. PvzpCommon973-981: gray=clamp(200*abs(37-age)/37+55)
        // with age=mMainCounter%75 => age0:255, age37:55, age74:255. Other tracks stay white.
        if (state == CobCannonComponent.StateReady)
        {
            var age = Host.Tick % 75;
            var gray = Math.Clamp(200f * MathF.Abs(37f - age) / 37f + 55f, 55f, 255f) / 255f;
            body.SetTrackColor("CobCannon_cob", new Color(gray, gray, gray, 1f));
            _cobReadyFlashing = true;
        }
        else if (_cobReadyFlashing)
        {
            body.ClearTrackColor("CobCannon_cob");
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
