using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>W4 R150 presentation for P_29 SPLIT_PEA, P_30 STARFRUIT and Z_18 DIGGER.</summary>
public sealed partial class PlantActor
{
    private bool _splitPeaFrontWasActive;
    private bool _splitPeaBackWasActive;
    private int _splitPeaFrontLastTick = -1;
    private int _splitPeaBackLastTick = -1;
    private bool _starfruitWasShooting;

    private bool ApplyStarfruitVisual(StarfruitDefinition spec)
    {
        _ = spec;
        if (State.ShotActive)
        {
            _starfruitWasShooting = true;
            return true; // body anim_shoot is seeked by Actor.SyncVisualFrame after ApplyVisualState
        }
        if (_starfruitWasShooting)
        {
            _starfruitWasShooting = false;
            // UpdateShooting: PlayIdleAnim(mDefinition->mFPS) = PlayBodyReanim(anim_idle, LOOP, 20, defFPS).
            Sprite?.Body?.StartBlend(State.Definition.Starfruit?.BlendTicks ?? 20);
        }
        return false;
    }

    private bool ApplySplitPeaVisual(SplitPeaDefinition spec)
    {
        var sprite = Sprite;
        if (sprite?.Head is not { } front || sprite.Body is not { } body) return false;
        if (State.IsPreview || !State.AiEnabled) return false;
        var ft = State.SplitPeaFrontShotTick;
        var bt = State.SplitPeaBackShotTick;
        var active = ft >= 0 || bt >= 0;
        var back = sprite.ExtraHeads.Count > 0 ? sprite.ExtraHeads[0] : null;
        var baseFps = MathF.Max(0.001f, sprite.BodyDefinition?.Fps ?? 12f);
        var idleFps = State.BodyAnimationRateFps > 0f ? State.BodyAnimationRateFps : baseFps;
        var idleSpeed = idleFps / baseFps;
        if (!active)
        {
            if (_splitPeaFrontWasActive || _splitPeaBackWasActive)
            {
                var normalized = 0f;
                if (body.CurrentAnimation is { FrameCount: > 1 } anim)
                    normalized = Mathf.Clamp(body.Cursor / (anim.FrameCount - 1f), 0f, 0.9999f);
                if (_splitPeaFrontWasActive)
                {
                    front.StartBlend(spec.BlendTicks);
                    if (sprite.PlayHead(spec.FrontIdleAnimation, true, idleSpeed, force: true))
                    {
                        var span = Math.Max(1f, (front.CurrentAnimation?.FrameCount ?? 1) - 1f);
                        front.AutoAdvance = true;
                        front.SeekFramePosition(normalized * span);
                    }
                }
                if (_splitPeaBackWasActive && back is not null)
                {
                    back.StartBlend(spec.BlendTicks);
                    if (back.TryPlay(spec.BackIdleAnimation, true, idleSpeed))
                    {
                        var span = Math.Max(1f, (back.CurrentAnimation?.FrameCount ?? 1) - 1f);
                        back.AutoAdvance = true;
                        back.SeekFramePosition(normalized * span);
                    }
                }
                _splitPeaFrontWasActive = false;
                _splitPeaBackWasActive = false;
                _splitPeaFrontLastTick = -1;
                _splitPeaBackLastTick = -1;
            }
            return false;
        }

        if (ft >= 0)
        {
            _splitPeaFrontWasActive = true;
            SeekSplitHead(front, spec.FrontShoot, ft, baseFps, ref _splitPeaFrontLastTick);
        }
        else if (_splitPeaFrontWasActive)
        {
            _splitPeaFrontWasActive = false;
            _splitPeaFrontLastTick = -1;
            RestoreSplitHead(front, spec.FrontIdleAnimation, idleSpeed, body);
        }

        if (back is not null)
        {
            if (bt >= 0)
            {
                _splitPeaBackWasActive = true;
                SeekSplitHead(back, spec.BackShoot, bt, baseFps, ref _splitPeaBackLastTick);
            }
            else if (_splitPeaBackWasActive)
            {
                _splitPeaBackWasActive = false;
                _splitPeaBackLastTick = -1;
                RestoreSplitHead(back, spec.BackIdleAnimation, idleSpeed, body);
            }
        }
        return true;
    }

    private static void RestoreSplitHead(ReanimPlayer player, string idleAnimation, float idleSpeed, ReanimPlayer body)
    {
        player.StartBlend(20);
        if (!player.TryPlay(idleAnimation, true, idleSpeed)) return;
        player.AutoAdvance = true;
        var frames = Math.Max(1, player.CurrentAnimation?.FrameCount ?? 1);
        var bodySpan = Math.Max(1f, (body.CurrentAnimation?.FrameCount ?? 1) - 1f);
        var normalized = Mathf.Clamp(body.Cursor / bodySpan, 0f, 0.9999f);
        player.SeekFramePosition(normalized * Math.Max(1, frames - 1));
    }

    private static void SeekSplitHead(ReanimPlayer player, ShootDefinition shoot, int tick, float baseFps, ref int lastTick)
    {
        var speed = shoot.Rate / baseFps;
        var same = string.Equals(player.CurrentAnimation?.Name, shoot.Animation, StringComparison.OrdinalIgnoreCase);
        if (tick == 0 || !same)
        {
            // FindTargetAndFire: StartBlend(20); mLoopType=PLAY_ONCE_AND_HOLD; set layer/rate.
            player.StartBlend(20);
            if (!player.TryPlay(shoot.Animation, false, speed)) return;
            player.AutoAdvance = false;
            player.SeekFramePosition(0f);
            lastTick = 0;
            return;
        }
        if (MathF.Abs(player.Speed - speed) > 0.0001f) player.Speed = speed;
        player.AutoAdvance = false;
        var frames = Math.Max(1f, player.CurrentAnimation?.FrameCount ?? 1f);
        var frame = Math.Min(frames - 1f, tick * shoot.Rate / 100f);
        player.SeekFramePosition(frame);
        if (lastTick != tick)
            player.StepBlendTick();
        lastTick = tick;
    }
}

public sealed partial class ZombieActor
{
    private string _diggerVisualClip = string.Empty;
    private int _diggerLastVisualState = -1;
    private int _diggerLastVisualTimer = -1;

    /// <summary>W4 Z_18 Digger special clips: TUNNELING anim_dig (LOOP_FULL_LAST_FRAME, 12fps),
    /// RISING anim_drill (LOOP, 20fps) then anim_landing (PLAY_ONCE_HOLD, 12fps) at pc 30,
    /// STUNNED anim_dizzy (LOOP, blend 10, 12fps), TUNNELING_PAUSE_WITHOUT_AXE freezes the
    /// digging clip (SetAnimRate 0), RISE_WITHOUT_AXE anim_landing from rate 0 then blend 20 at
    /// pc 30 to 12fps, then the walker's StartWalkAnim(20) takes over.</summary>
    private bool ApplyDiggerVisual(DiggerDefinition spec)
    {
        if (Sprite?.Body is not { } body) return false;
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive) return false;
        var st = State.State;
        if (st is not (DiggerComponent.StateTunneling or DiggerComponent.StateRising
                or DiggerComponent.StatePauseWithoutAxe or DiggerComponent.StateRiseWithoutAxe
                or DiggerComponent.StateStunned))
            return false;
        // Zombie::DiggerLoseAxe 2712-2714: ReanimShowTrack(pickaxe/dirt, RENDER_GROUP_HIDDEN).
        if (!State.HasPickaxe)
        {
            Sprite.HideTrack(spec.PickaxeTrack);
            Sprite.HideTrack(spec.DirtTrack);
        }
        var baseFps = MathF.Max(0.001f, Sprite.BodyDefinition?.Fps ?? 16f);
        string clip;
        bool loop;
        float rate;
        int blend = 0;
        switch (st)
        {
            case DiggerComponent.StateTunneling:
                clip = spec.DigAnimation; loop = true; rate = spec.AnimRateFps; break;
            case DiggerComponent.StateRising:
                if (State.StateTimer <= spec.LandingCounter) { clip = spec.LandingAnimation; loop = false; rate = spec.AnimRateFps; }
                else { clip = spec.DrillAnimation; loop = true; rate = spec.RisingDrillRateFps; }
                break;
            case DiggerComponent.StatePauseWithoutAxe:
                clip = spec.DigAnimation; loop = true; rate = 0f; break;
            case DiggerComponent.StateStunned:
                clip = spec.DizzyAnimation; loop = true; rate = spec.AnimRateFps; blend = 10; break;
            default: // RiseWithoutAxe
                clip = spec.LandingAnimation; loop = false;
                rate = State.StateTimer <= spec.LandingCounter ? spec.AnimRateFps : 0f;
                break;
        }
        // Zombie::HasShadow 9304-9317 hides the shadow for these four digger phases only.
        // STUNNED keeps its shadow.
        if (st != DiggerComponent.StateStunned) Sprite.SetShadowVisible(false);
        Sprite.EndWalkSeek();
        var clipChanged = !string.Equals(body.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase);
        var needRestart = st == DiggerComponent.StateRiseWithoutAxe && !clipChanged &&
                          _diggerLastVisualState == DiggerComponent.StateRiseWithoutAxe &&
                          _diggerLastVisualTimer > spec.LandingCounter &&
                          State.StateTimer <= spec.LandingCounter;
        if (clipChanged)
        {
            if (blend > 0) body.StartBlend(blend);
            // TUNNELING->RISING PlayZombieReanim(anim_drill, LOOP, 0, 20); pc==30
            // PlayZombieReanim(anim_landing, PLAY_ONCE_AND_HOLD, 0, 12); TUNNELING->PAUSE keeps
            // anim_dig frozen (no new Play).
            if (st == DiggerComponent.StatePauseWithoutAxe)
                clip = body.CurrentAnimation?.Name ?? clip;
            else if (!Sprite.PlayBody(clip, loop, rate / baseFps, force: true))
                return false;
            body.AutoAdvance = false;
            body.SeekFramePosition(0f);
        }
        else if (needRestart)
        {
            // RISE_WITHOUT_AXE pc==30: PlayZombieReanim("anim_landing", PLAY_ONCE_AND_HOLD, 20, 12).
            body.StartBlend(20);
            Sprite.PlayBody(spec.LandingAnimation, false, spec.AnimRateFps / baseFps, force: true);
            body.SeekFramePosition(0f);
        }
        body.AutoAdvance = false;
        var speed = rate / baseFps;
        if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
        _diggerVisualClip = body.CurrentAnimation?.Name ?? string.Empty;
        _diggerLastVisualState = st;
        _diggerLastVisualTimer = State.StateTimer;
        return true;
    }

    private void AdvanceDiggerVisualTick()
    {
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive) return;
        if (State.State is not (DiggerComponent.StateTunneling or DiggerComponent.StateRising
                or DiggerComponent.StatePauseWithoutAxe or DiggerComponent.StateRiseWithoutAxe
                or DiggerComponent.StateStunned)) return;
        if (Sprite?.Body is { } body && !body.AutoAdvance && _diggerVisualClip.Length > 0)
            body.Advance(0.01f); // Reanimation::Update once per 100 Hz tick (Zombie::UpdateReanim tail)
    }
}

