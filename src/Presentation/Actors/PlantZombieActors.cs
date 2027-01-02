using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>Plant actor. Animation selection is data-driven; there are no per-plant view classes.</summary>
public sealed partial class PlantActor : Actor
{
    private bool _sleeping;
    // r59 / R57-A04: Plant::SetSleeping sleeping reanim (source REANIM_SLEEPING = reanim/Z.reanim).
    // A separately drawn Zzz overlay at the State-captured absolute origin; advanced once per
    // 100 Hz simulation tick at State.SleepAnimationRateFps, starting at mAnimTime roll 0..0.9.
    private ReanimPlayer? _sleepPlayer;
    private bool _sleepReanimUnavailable;
    private float _restoreIdleNormalized = -1f;
    // r39 generic proximity mine presentation (buried idle → rise@18fps → armed@12..15fps + glow).
    private int _mineVisualState = -1;
    private ReanimPlayer? _glowPlayer;
    // v1.1.10 I,Zombie: whole-plant ghost pass layer (drawn before Body; normal players on top).
    private IZombiePlantOutlineLayer? _izOutlineLayer;
    private IZombiePlantOutlineAdditiveLayer? _izOutlineAdditiveLayer;
    private int _glowBaseFrame;
    private float _mineArmedRate;
    // r116 3-2 Squash: one-shot body clips (look left/right, jumpup, jumpdown) are tick-driven
    // on the 100Hz clock and must survive repeated visual syncs without restarting.
    private int _squashVisualState = -1;
    private string _squashClipName = string.Empty;
    private float _squashShadowDeltaY = float.NaN;
    // r144 Cactus P_27: state 30 LOW (ordinary idle), 31 RISING anim_rise once-hold, 32 HIGH
    // anim_idlehigh loop, 33 LOWERING anim_lower once-hold; all tick-driven at the reanim
    // definition FPS (Cactus.json fps=12) with PlayBodyReanim's StartBlend(20).
    private int _cactusVisualState = -1;
    private bool _cactusJustSwitched;
    // r41 Chomper stateAnimations: clip is selected on state change and advanced once per
    // 100Hz simulation tick (Reanimation::Update 0x471BC0 = rate*0.01/frameCount per tick).
    // Never re-Play on every SyncVisualFrame: REANIM_LOOP restarted to frame 0 each frame.
    private bool _stateAnimationActive;
    private int _stateAnimationState = -1;
    // v1.0.10: track names that currently carry a simulated Reanimation::Update shake override
    // (stateAnimations[].shakeOverrides; DoomShroom_head1/2/3 during anim_explode).
    private string[] _stateShakeTracks = Array.Empty<string>();
    // r24 generic plant contracts, driven only by actors.json component params / healthStages / chewFeedback.
    private bool _fuseAnimationStarted;
    private bool _healthStageInitialized;
    private HealthStageDefinition? _healthStage;
    private string _healthStageTrack = string.Empty;
    private float _idleSpeed = 1f;
    private int _feedbackOrdinal;
    // r24-blink: generic idle blink (Plant::DoBlink / AttachBlinkAnim / UpdateBlink).
    private PlantBlinkState? _blink;
    private BlinkDefinition? _blinkDefinition;
    private ReanimPlayer? _blinkPlayer;
    // r92: host player the blink overlay is drawn inside (AttachInline at the host attachment
    // track, original Reanimation::DrawRenderGroup inline attachment order). Null = standalone
    // fallback when the host/track is unavailable.
    private ReanimPlayer? _blinkInlineHost;
    private string _blinkLayerAnimation = string.Empty;
    private string _blinkAttachTrack = string.Empty;
    private bool _blinkAttachToHead;
    // r118 A-15: Threepeater per-head blink overlay host (ExtraHeads index) and face track.
    private int _blinkInlineLayerIndex = -1;
    private readonly List<string> _blinkHiddenTracks = new();
    // Plant::mHighlighted (EN 1.0.0.1051 Plant::UpdateReanimColor 0x4635C0): shovel-hovered
    // plants get a white additive pass at alpha 0xC4=196 until mHighlighted is cleared.
    private static readonly Color HighlightAdditiveColor = new(1f, 1f, 1f, 196f / 255f);
    // 1051 Plant.cpp 2711-2714: highlighted Imitater copy (mImitaterType==SEED_IMITATER) is 92, not 196.
    private static readonly Color ImitaterHighlightAdditiveColor = new(1f, 1f, 1f, 92f / 255f);
    private bool _highlighted;
    // r54 generic graveConsume sink: Plant::Animate 2780-2783 adds curve(400..0 -> 0..30, linear)
    // to the body offsetY while EATING; applied through ActorSprite.SetDrawOffset (R50).
    private float _plantBodyOffsetY;
    // r58: Plant::Animate top-of-tick mShakeOffsetX/Y body draw offset (Plant::Draw GOTY
    // 4025-4026, added after DrawShadow), copied from State.PlantShakeOffsetX/Y.
    private Vector2 _plantShakeOffset = new(float.NaN, float.NaN);
    // v1.0.6: Plant::UpdateReanim 2784-2789 wake-up bounce. While WakeUpCounter is in 70..1
    // the body reanim's Y scale is multiplied by the CURVE_EASE_SIN_WAVE factor and its
    // origin is shifted by 80 - 80*factor (see PlantSleepRules.WakeUpBounce*).
    private float _plantBodyScaleY = 1f;
    public bool IsHighlighted => _highlighted;

    protected override ActorSprite CreateSprite() => new ReanimActorSprite();

    protected override void OnBound()
    {
        _highlighted = false;
        _sleeping = false;
        _sleepPlayer = null;
        _sleepReanimUnavailable = false;
        _restoreIdleNormalized = -1f;
        _fuseAnimationStarted = false;
        _healthStageInitialized = false;
        _healthStage = null;
        _healthStageTrack = string.Empty;
        _idleSpeed = 1f;
        _feedbackOrdinal = 0;
        EndMineGlow();
        _mineVisualState = -1;
        _mineArmedRate = 0f;
        _squashVisualState = -1;
        _squashClipName = string.Empty;
        _squashShadowDeltaY = float.NaN;
        _cactusVisualState = -1;
        _cactusJustSwitched = false;
        _stateAnimationActive = false;
        _stateAnimationState = -1;
        ResetMagnetVisualState();
        _plantBodyOffsetY = float.NaN;
        _plantShakeOffset = new Vector2(float.NaN, float.NaN);
        _plantBodyScaleY = 1f;
        RegisterHealthStageAliases();
        InitializeBlink();
        if (!State.IsPreview && State.AiEnabled && State.Definition.FindComponent("fuseExplosion") is { } fuse)
        {
            StartFuseAnimation(fuse);
            return;
        }
        // r59: a daytime nocturnal plant is already asleep at bind: PlantInitialize's
        // SetSleeping(true) switched the body to anim_sleep at the rolled rate and created
        // the Zzz reanim before the first rendered frame. Never flash anim_idle on bind.
        if (State.Sleeping)
        {
            ApplySleepingVisual();
        }
        else
        {
            // r57: the first bound frame already reads the PlantInitialize body rate (generic 10..15 /
            // pea override 15..20 / mine fixed 12) instead of flashing definition fps 12.
            PlayPlantIdle();
        }
        // Plant.cpp 289-292: PlantInitialize calls SetTruncateDisappearingFrames() for
        // GOLD_MAGNET (and only a few other plants). Without this flag the sparks/eyebrows
        // whose authored f becomes -1 blend/fade to disappearance instead of snapping off
        // at the first invisible frame (ReanimPlayer.TruncateDisappearingFrames).
        if (!State.IsPreview && State.Definition.HasComponent("goldMagnet") && Sprite?.Body is { } goldMagnetBody)
            goldMagnetBody.TruncateDisappearingFrames = true;
        // Actor state/components were initialized before Bind (SunProducer.OnSpawn sets SMALL),
        // so Plant::DrawShadow's small .5 multiplier must already be live on the very first
        // presented frame, even if the caller freezes the actor before its first SyncVisualFrame.
        if (!State.IsPreview)
            Sprite?.ApplyShadowStage(State.State, Sprite.Body?.SourceAnimTime ?? 0f);
        // W4 4-1 P_26 PLANTERN: PlantInitialize 417-420 attaches PARTICLE_LANTERN_SHINE once.
        // The component reports that particle during OnSpawn, before ActorSceneBridge has
        // registered the node in _actors; the simulated event is therefore not routed back to
        // this actor. Spawn the same persistent system here from the same data block so the
        // live plantern actually glows. (Core hosts still receive the original Particle event.)
        if (!State.IsPreview && State.AiEnabled &&
            State.Definition.FindComponent("plantern") is { } plantern &&
            plantern.GetString("particle", string.Empty) is { Length: > 0 } lanternParticle)
        {
            SpawnParticleEffect(lanternParticle,
                State.X + plantern.GetFloat("particleOffsetX", 40f),
                State.Y + plantern.GetFloat("particleOffsetY", 40f),
                plantern.GetInt("particleZIndex", 500001));
        }
    }

    /// <summary>
    /// Plant::PlantInitialize (EN 1.0.0.1051 0x45db60): an in-play fused plant switches its
    /// body to the fuse clip (CherryBomb: anim_explode, 0..13) as PLAY_ONCE_AND_HOLD. The
    /// body reanim rate (RandRangeFloat(10,15) in the original) is the generic PlantInitialize
    /// draw rolled by PlantAnimationRates.BeginPlantInitialize (r57) and mirrored into
    /// State.FuseAnimationRateFps by CompletePlantInitialize; presentation only reads it.
    /// Previews / AI-disabled actors never call this (they stay on anim_idle).
    /// </summary>
    private void StartFuseAnimation(ComponentDefinition fuse)
    {
        _fuseAnimationStarted = true;
        var animation = fuse.GetString("fuseAnimation", string.Empty);
        if (string.IsNullOrWhiteSpace(animation))
        {
            Sprite?.PlayIdle();
            return;
        }
        var speed = 1f;
        var baseFps = Sprite?.BodyDefinition?.Fps ?? 12f;
        if (baseFps > 0f && State.FuseAnimationRateFps > 0f)
            speed = State.FuseAnimationRateFps / baseFps;
        if (Sprite is null || !Sprite.PlayBody(animation, false, speed, force: true))
            Sprite?.PlayIdle();
        else if (Sprite.Body is { } fuseBody)
            // v1.0.15: 1051 Reanimation::Update runs in the app-wide EffectSystem 100 Hz pass,
            // not on render delta. OnSimulationTick advances this fuse clip once per tick.
            fuseBody.AutoAdvance = false;
    }

    public override void ApplyVisualState()
    {
        if (Sprite is null)
            return;
        // R149 P49: morphed target actor carries the washed-out body/head filter.
        ApplyImitaterCopyFilter();
        ApplyPlantBodyOffset();
        ApplyBungeePlantFollow();
        ApplyPlantShakeOffset();
        ApplySquashShadowOffset();

        // Plant::Die (GOTY Plant.cpp:4932-4965): mDead=true and RemoveEffects(); there is
        // no death animation, no corpse clip and no fade. ActorSimulation sets
        // RemoveRequested on the lethal chew tick, so hide immediately and never draw
        // the legacy idle corpse while waiting for the bridge to free the handle.
        if (!State.IsAlive || State.RemoveRequested ||
            State.Phase is ActorPhase.Dying or ActorPhase.Dead)
        {
            EndBlinkLayer();
            EndSleepReanimation();
            _sleeping = false;
            _restoreIdleNormalized = -1f;
            EndMineGlow();
            _mineVisualState = -1;
            _squashVisualState = -1;
            _squashClipName = string.Empty;
            Sprite.SetShadowVisible(false);
            Sprite.Visible = false;
            return;
        }

        // v1.0.12 Plant::Draw 3950-3964: squished plants use the flattened pose (scale 1,.25),
        // no DrawShadow (it is inside the non-squished else branch at 4005), and no animated
        // body (Plant::Squish RemoveEffects + Plant::Animate 3441-3445 freeze). Gargantuar and
        // Zomboni both arrive here via ActorSimulation.SquishPlant -> State.Squished.
        ApplySquishedVisual();
        if (State.Squished) return;
        ApplyFlyingPlantShadowGate();

        // Plant::UpdateReanimColor (EN 1.0.0.1051 0x4635C0; Plant.cpp 2707-2742): precedence is
        // mHighlighted > mEatenFlashCountdown. Highlighted sets Color(255,255,255,196) white
        // additive; otherwise mEatenFlashCountdown>0 uses an additive grey of
        // clamp(mEatenFlashCountdown*3, 0, 255). EN1051's Beghouled hint writes
        // mEatenFlashCountdown=300 (Challenge.cpp 1428-1429/1441-1443) and never assigns
        // mBeghouledFlashCountdown, so the hint is exactly this eaten-flash additive path and
        // the extra overlay pass stays disabled (only mBeghouledFlashCountdown>0 enables it).
        var flashGray = State.EatenFlashCountdown > 0
            ? Mathf.Clamp(State.EatenFlashCountdown * 3f, 0f, State.IsImitaterCopy ? 128f : 255f) / 255f
            : 0f;
        var additiveColor = _highlighted
            ? (State.IsImitaterCopy ? ImitaterHighlightAdditiveColor : HighlightAdditiveColor)
            : new Color(flashGray, flashGray, flashGray, 1f);
        Sprite.SetExtraAdditiveColor(additiveColor);
        // Plant::UpdateReanimColor -> PropogateColorToAttachments: the attached blink reanim
        // receives the same eaten-flash additive strength as the body.
        ApplyBlinkFlash(additiveColor);

        // Plant::AnimateNuts health-stage image override (track anim_face -> CRACKED1/2).
        // Data comes from Definition.HealthStages; the stage particle fires once per change.
        ApplyHealthStage();
        // v1.1.10 I,Zombie: 1051 IZombieSetupPlant 4440-4459 only zeroes the body/head1-3
        // mAnimRate ONCE at setup. Idle points (PlayIdleAnim, Cactus idlehigh, Chomper chew,
        // Magnet idle/nonactive idle2, Potato armed) hold at rate 0 and the UpdateReanim
        // 3173-3185 auto-resume is skipped in IZ; attack/work PlayBodyReanim clips still run
        // at their own positive rates. So do NOT freeze the players here and do NOT return:
        // fall through to the ordinary state-driven visual dispatch below, where the idle
        // paths apply the IZ rate-0 rule. (Old per-frame AutoAdvance=false removed.)
        if (State.IZombieFrozenAnimation)
        {
            // Plant::Draw 4076-4079 -> IZombieDrawPlant 4850-4884: FILTER_EFFECT_WHITE on body +
            // head1/2/3, three white passes then the normal pass with tint (255,201,160).
            EnableIZombieGhostPasses();
            var izTint = new Color(1f, 201f / 255f, 160f / 255f, 1f);
            // v1.2.3: IZombieDrawPlant only sets FILTER_EFFECT_WHITE / colorizeImages / SetColor for the
            // three silhouette passes and does NOT clear mEnableExtraAdditiveDraw. Pass the already
            // computed additiveColor (highlight > eaten-flash, imitater clamped; 1051
            // Plant::UpdateReanimColor 2707-2742) into SetColorOverride — its second argument
            // overwrites ReanimPlayer._extraAdditiveColor, so the old Colors.Black here killed the
            // IZ eaten flash on body/head/extra heads/companion (non-IZ never calls this).
            Sprite?.SetColorOverride(izTint, additiveColor);
            // v1.1.10 follow-up: source IZombieDrawPlant uses g->SetColorizeImages(true)+SetColor,
            // so every attachment of the body render group (including a non-head light reanim,
            // whose own filter stays NONE) is multiplied by the pass colour during the three
            // ghost passes and by (255,201,160) in the normal pass. The port's inline glow is
            // drawn by Body's inline path, which reads the glow player's own colour override;
            // apply the same tint when it exists (IZ Setup itself creates no light: 1051 only
            // adds it on POTATO_RISING completion, while IZ enters STATE_POTATO_ARMED directly).
            if (_glowPlayer is { } izGlowTint && GodotObject.IsInstanceValid(izGlowTint))
                izGlowTint.SetColorOverride(izTint, additiveColor);
            // The additive ghost layer only paints while at least one participant carries an
            // additive colour (1051 mEnableExtraAdditiveDraw); flash=0 hides it completely.
            if (_izOutlineAdditiveLayer is { } izAdd && GodotObject.IsInstanceValid(izAdd))
                izAdd.Visible = izAdd.ActiveParticipantCount > 0;
        }
        // r153 P_31 PUMPKIN: inner plant draws the shell back group; the shell hides its own back
        // while a normal-position plant is present (Plant::Draw 3967-4023).
        ApplyPumpkinShellVisual();
        // r57: pose only while the simulation-owned shared-RNG blink clock is active. On the
        // tick it ends, keep the last shown pose until OnSimulationTick removes the layer.
        if (_blinkPlayer is not null && _blink is { Active: true })
            UpdateBlinkLayerPose();

        // In-play fused plants show the fuse clip for their whole short life; the component
        // removes them on the detonation tick (DoSpecial -> Die). Never restart anim_idle here.
        if (State.Definition.FindComponent("fuseExplosion") is { } fuse &&
            !string.IsNullOrWhiteSpace(fuse.GetString("fuseAnimation", string.Empty)))
        {
            if (!_fuseAnimationStarted)
                StartFuseAnimation(fuse);
            return;
        }

        if (State.Sleeping)
        {
            // r59: original SetSleeping(true) switches TrackExists(anim_sleep) to the sleep
            // clip while keeping the rolled body mAnimRate; no anim_sleep track pins rate 1.
            ApplySleepingVisual();
            return;
        }
        // v1.3.1 v131-resume-generic: the Zzz reanim player is derived from State.Sleeping.
        // A restored actor may carry a SleepReanimation node created by Bind (definition/level
        // default) while the restored generic state is already awake (_sleeping false), so the
        // awake path must also retire any existing SleepReanimation player, not only the
        // _sleeping flag. This is the single generic rule for every plant definition.
        if (_sleeping || _sleepPlayer is not null)
            LeaveSleepingVisual();
        // r39: state-driven plant mechanics are data-only. No LegacyId / actor-id switches:
        //   - proximityMine: buried idle → anim_rise@18fps (one-shot) → anim_armed@12..15fps + glow
        //     (all names/rates/particles are the component's params in actors.json).
        //   - stateAnimations: Chomper state 1 bite(24fps, once) / 2 chew(15fps loop) /
        //     4 swallow(12fps, once) / 5 missed bite.
        if (State.Definition.FindComponent("proximityMine") is { } mine)
        {
            ApplyProximityMineVisual(mine);
            return;
        }
        // r116 3-2: SQUASH state-driven clips come from its squash component and State fields;
        // idle (state 0) falls through to the ordinary randomized-rate idle + shared blink.
        if (State.Definition.FindComponent("squash") is { } squash && ApplySquashVisual(squash))
            return;
        // r116 3-7 P_22 SPIKEWEED: tick-driven anim_attack, then the rolled idle rate.
        if (State.Definition.FindComponent("spikeweed") is { } spikeweed && ApplySpikeweedVisual(spikeweed))
            return;
        // r144 P_27 CACTUS: LOW idle / RISING / HIGH / LOWERING + two shot clips.
        if (State.Definition.FindComponent("cactus") is { } cactus && ApplyCactusVisual(cactus))
            return;
        // W5 M7 P_38 UMBRELLA_LEAF: TRIGGERED/REFLECTING anim_block PLAY_ONCE_AND_HOLD @22fps.
        if (State.Definition.FindComponent("umbrella") is not null && ApplyUmbrellaVisual())
            return;
        // W5 M4 P_36 COFFEE_BEAN: after 100t mDoSpecialCountdown, anim_crumble once-hold @22fps
        // (StartBlend20) until its loop completes and the component Dies.
        if (State.Definition.FindComponent("coffeeBean") is not null && ApplyCoffeeBeanVisual())
            return;
        // r147 P_28 BLOVER: in-play anim_blow (20 frames PLAY_ONCE_AND_HOLD @20fps) then anim_loop.
        if (State.Definition.FindComponent("blover") is { } blover && ApplyBloverVisual(blover))
            return;
        // W4 P_29 SPLIT_PEA: two independent attached heads (anim_shooting 45fps 25f /
        // anim_splitpea_shooting 35fps 13f) seeked from SplitPeaFront/BackShotTick.
        if (State.Definition.SplitPea is { } splitPea && ApplySplitPeaVisual(splitPea))
            return;
        // W4 P_30 STARFRUIT: body anim_shoot is seeked by Actor.SyncVisualFrame; this only
        // guards PlayPlantIdle during the clip and blends back when it finishes.
        if (State.Definition.Starfruit is { } starfruit && ApplyStarfruitVisual(starfruit))
            return;
        // W4 P_32 MAGNET_SHROOM: anim_shooting / anim_nonactive_idle2 tick-driven clips.
        if (State.Definition.MagnetShroom is { } magnetSpec && ApplyMagnetVisual(magnetSpec))
            return;
        // R147 P46 GOLD_MAGNET: SUCKING anim_attract tick-driven, coin item overlays, idle14.
        if (State.GetComponent<GoldMagnetComponent>() is { } goldMagnet && ApplyGoldMagnetVisual(goldMagnet))
            return;
        // R148 P48 COB_CANNON: state-driven unarmed/charge/ready/shooting body clips.
        if (State.GetComponent<CobCannonComponent>() is not null && ApplyCobCannonVisual())
            return;
        // R149 P49 IMITATER: anim_explode tick-driven during STATE_IMITATER_MORPHING.
        if (State.Definition.FindComponent("imitater") is not null && ApplyImitaterVisual())
            return;
        if (ApplyStateAnimation())
            return;
        PlayPlantIdle();
    }

    /// <summary>
    /// r116 3-2 Plant::UpdateSquash presentation. State NOTREADY keeps the normal idle
    /// loop/blink. LOOK selects anim_lookleft/right at 24fps once-hold; PRE_LAUNCH starts
    /// anim_jumpup at 24fps; RISING continues the same clip without restarting; FALLING
    /// switches once to anim_jumpdown at 60fps; DONE_FALLING holds it. Clips advance exactly
    /// once per 100Hz tick via ReanimPlayer.Advance(0.01f), never by render delta, and the
    /// generic blink layer remains eligible on the ground (blocked by PlantBlinkRules when
    /// SquashComponent.IsNotOnGround). All clip names/rates come from actors.json.
    /// </summary>
    private bool ApplySquashVisual(ComponentDefinition squash)
    {
        if (State.IsPreview || !State.AiEnabled || State.State == SquashComponent.StateNotReady)
        {
            _squashVisualState = -1;
            _squashClipName = string.Empty;
            return false;
        }
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is null)
            return false;
        var baseFps = MathF.Max(0.001f, Sprite.BodyDefinition.Fps);
        string clip;
        float fps;
        switch (State.State)
        {
            case SquashComponent.StateLook:
                clip = State.SquashLookLeft
                    ? squash.GetString("lookLeftAnimation", "anim_lookleft")
                    : squash.GetString("lookRightAnimation", "anim_lookright");
                fps = squash.GetFloat("lookRateFps", 24f);
                break;
            case SquashComponent.StatePreLaunch:
            case SquashComponent.StateRising:
                clip = squash.GetString("jumpUpAnimation", "anim_jumpup");
                fps = squash.GetFloat("jumpUpRateFps", 24f);
                break;
            case SquashComponent.StateFalling:
            case SquashComponent.StateDoneFalling:
                clip = squash.GetString("jumpDownAnimation", "anim_jumpdown");
                fps = squash.GetFloat("jumpDownRateFps", 60f);
                break;
            default:
                _squashVisualState = -1;
                _squashClipName = string.Empty;
                return false;
        }
        if (!string.Equals(_squashClipName, clip, StringComparison.OrdinalIgnoreCase))
        {
            if (!Sprite.PlayBody(clip, loop: false, speed: fps / baseFps, force: true))
            {
                _squashClipName = string.Empty;
                _squashVisualState = -1;
                Sprite.PlayIdle();
                return false;
            }
            _squashClipName = clip;
            _squashVisualState = State.State;
        }
        // PlayBody re-enables the render-delta clock; the one-shot clips are tick-driven instead.
        body.AutoAdvance = false;
        return true;
    }

    /// <summary>
    /// r116 3-2 Plant::DrawShadow SEED_SQUASH offset: aShadowOffsetY = 51 +
    /// (GridToPixelY(plantCol,row) - mY) + 5 = groundY + 56 - mY. ShadowDefinition.OffsetY
    /// already stores the ground-state 56 (51+5); while the squash's logical Y changes, add
    /// (groundY - State.Y) as a runtime delta so the shadow stays anchored to its original
    /// cell during the jump. The shared shadow data is never mutated.
    /// </summary>
    private void ApplySquashShadowOffset()
    {
        if (Sprite is null)
            return;
        var squash = State.Definition.FindComponent("squash");
        var deltaY = 0f;
        if (squash is not null && !State.IsPreview && State.State != SquashComponent.StateNotReady)
            deltaY = State.SquashGroundY - State.Y;
        if (!float.IsNaN(_squashShadowDeltaY) && MathF.Abs(deltaY - _squashShadowDeltaY) < 0.0001f)
            return;
        _squashShadowDeltaY = deltaY;
        Sprite.SetShadowOffsetDelta(new Vector2(0f, deltaY));
    }

    /// <summary>
    /// v1.0.16: 1051 Plant::DrawShadow 3961-3966. Plant::IsFlying (5159-5162) is true only for
    /// SEED_INSTANT_COFFEE: aShadowOffsetY += 10, then return WITHOUT drawing when
    /// GetTopPlantAt(col,row,TOPPLANT_ONLY_NORMAL_POSITION) or (..._ONLY_PUMPKIN) exists.
    /// The only legal Coffee Bean placement is on a sleeping normal-position plant, so its
    /// shadow stays suppressed there; it is drawn only when that top plant is gone.
    /// GetPlantsOnLawn also owns the source IsNotOnGround exclusion (squished/dead/rising).
    /// </summary>
    private void ApplyFlyingPlantShadowGate()
    {
        if (Sprite is null)
            return;
        var blocked = false;
        if (State.Definition.PlantFlying && !State.IsPreview &&
            Host?.PlantInstances is { Count: > 0 } plants)
        {
            PlantStackRules.GetPlantsOnLawn(plants, PlantStackRules.CellColumn(State), State.Row,
                out _, out _, out var pumpkin, out var normal);
            blocked = normal is not null || pumpkin is not null;
        }
        Sprite.SetShadowSuppressed(blocked);
    }

    /// <summary>r54 graveConsume: body sinks 0..eatingSinkOffsetY px while eating (GOTY Plant::Animate
    /// PvzpAnimateCurveFloat(400,0,mStateCountdown,0,30,CURVE_LINEAR)). Only the Sprite node is
    /// offset; State.X/Y and draw layers stay untouched. All other plants keep offset 0.</summary>
    /// <summary>
    /// r144 P_27 CACTUS presentation (Plant.cpp 1708-1750, 3205-3418, 5220-5231; Cactus.json fps12):
    ///   LOW(30)      ordinary PlayPlantIdle (initial rolled body rate 10..15, overwritten to def
    ///                 FPS 12 by PlayBodyReanim at rise start / PlayIdleAnim at shot clip end);
    ///   RISING(31)   anim_rise  PLAY_ONCE_AND_HOLD @defFPS, StartBlend 20 on entry;
    ///   HIGH(32)     anim_idlehigh LOOP @defFPS, StartBlend 20 on entry;
    ///   LOWERING(33) anim_lower PLAY_ONCE_AND_HOLD @defFPS, StartBlend 20 on entry.
    /// The simulation owns State/StateTimer/ShotActive/BodyAnimationRateFps. Source
    /// UpdateShooting restores a state idle clip BEFORE UpdateCactus/UpdateShooter run again in
    /// the same tick; CactusIdleSnapshotPending makes that intermediate StartBlend snapshot
    /// (idle frame 0) the blend source for a same-tick state switch or new shot clip. Shot clips
    /// (low anim_shooting 18f@35 counter35, high anim_shootinghigh 14f@35 counter23) are seeked
    /// by Actor.SyncVisualFrame through ActorInstance.ActiveShoot and are never restarted here.
    /// </summary>
    private bool ApplyCactusVisual(ComponentDefinition component)
    {
        _ = component;
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDefinition ||
            State.Definition.Cactus is not { } spec)
            return false;
        if (State.IsPreview)
        {
            _cactusVisualState = CactusComponent.StateLow;
            return false;
        }

        var baseFps = MathF.Max(0.001f, bodyDefinition.Fps);
        var rateFps = spec.TransitionRateFps > 0f ? spec.TransitionRateFps : baseFps;
        var speed = rateFps / baseFps;
        var state = State.State;

        bool ConsumeIdleSnapshot()
        {
            if (!State.CactusIdleSnapshotPending)
                return false;
            State.CactusIdleSnapshotPending = false;
            // UpdateShooting 3374-3387 (HIGH state: anim_idlehigh, then mAnimRate=def FPS),
            // UpdateShooting 3411-3414 / UpdateCactus 1741 PlayIdleAnim (LOW: anim_idle),
            // UpdateCactus 1719 (RISING->HIGH: anim_idlehigh), UpdateCactus 1741 (LOWERING->LOW).
            var idleClip = state == CactusComponent.StateHigh || state == CactusComponent.StateLowering
                ? spec.HighIdleAnimation
                : spec.LowIdleAnimation;
            body.StartBlend(spec.BlendTicks);
            // v1.1.10 I,Zombie: HIGH idlehigh and LOW idle carry IZ rate 0 (source 1729-1733 /
            // 3411-3416 / PlayIdleAnim); the clip switch still happens so the pose is the idle one.
            var idleSpeed = State.IZombieFrozenAnimation ? 0f : speed;
            if (!Sprite.PlayBody(idleClip, true, idleSpeed, force: true))
                return false;
            body.SeekFramePosition(0f);
            body.AutoAdvance = false;
            _cactusJustSwitched = true;
            return true;
        }

        if (State.ShotActive)
        {
            // FindTargetAndFire started a shot in this tick (possibly the same tick as a
            // state transition). Consume any idle snapshot first so the shot clip's
            // StartBlend(20) snapshots idle frame 0, exactly like the source's second call.
            _ = ConsumeIdleSnapshot();
            _cactusVisualState = state;
            return true;
        }

        var snapshotApplied = ConsumeIdleSnapshot();
        switch (state)
        {
            case CactusComponent.StateHigh:
                var highSpeed = State.IZombieFrozenAnimation ? 0f : speed;
                if (_cactusVisualState != CactusComponent.StateHigh)
                {
                    if (!snapshotApplied)
                    {
                        body.StartBlend(spec.BlendTicks);
                        if (Sprite.PlayBody(spec.HighIdleAnimation, true, highSpeed, force: true))
                        {
                            body.SeekFramePosition(0f);
                            _cactusJustSwitched = true;
                        }
                    }
                }
                else if (body.CurrentAnimation?.Name != spec.HighIdleAnimation)
                {
                    // Defensive only: some other path re-selected the body clip; restore HIGH idle.
                    if (Sprite.PlayBody(spec.HighIdleAnimation, true, highSpeed, force: true))
                        body.SeekFramePosition(0f);
                }
                body.AutoAdvance = false;
                if (MathF.Abs(body.Speed - highSpeed) > 0.0001f) body.Speed = highSpeed;
                _cactusVisualState = CactusComponent.StateHigh;
                return true;
            case CactusComponent.StateRising:
            case CactusComponent.StateLowering:
                if (_cactusVisualState != state)
                {
                    var clip = state == CactusComponent.StateRising ? spec.RiseAnimation : spec.LowerAnimation;
                    // PlayBodyReanim(clip, PLAY_ONCE_AND_HOLD, 20, def FPS): StartBlend snapshots
                    // the current pose first (after a shot-end snapshot that is idle frame 0).
                    body.StartBlend(spec.BlendTicks);
                    if (Sprite.PlayBody(clip, false, speed, force: true))
                    {
                        body.SeekFramePosition(0f);
                        _cactusJustSwitched = true;
                    }
                }
                body.AutoAdvance = false;
                if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
                _cactusVisualState = state;
                return true;
            default:
                // LOW: Plant::PlayIdleAnim(0.0f) at 1741 does StartBlend(20) then sets anim_idle;
                // PlayPlantIdle (return false) performs the non-forced clip switch below using
                // the simulation body rate (initial roll 10..15, or def FPS after first rise/shot).
                if (_cactusVisualState != -1 && _cactusVisualState != CactusComponent.StateLow && !snapshotApplied)
                {
                    body.StartBlend(spec.BlendTicks);
                    _cactusJustSwitched = true;
                }
                _cactusVisualState = CactusComponent.StateLow;
                return false;
        }
    }

    /// <summary>
    /// W5 M4 P_36 Coffee Bean: Plant::DoSpecial 4396-4398 sets STATE_DOINGSPECIAL and
    /// PlayBodyReanim("anim_crumble", PLAY_ONCE_AND_HOLD, 20, 22.0f). The component owns the
    /// deterministic death clock; this presents the one-shot clip at 22fps until removal,
    /// with StartBlend(20) taken from the current idle/twitch pose. Before DoSpecial the
    /// ordinary plant idle path is used (Coffeebean anim_idle).
    /// <summary>W5 M7 P_38 UMBRELLA_LEAF: Plant::DoSpecial 4358 PlayBodyReanim(anim_block,
    /// PLAY_ONCE_AND_HOLD, 0,22fps); component owns normalized clock & TRIGGERED→REFLECTING.
    /// Umbrellaleaf.json anim_block19..31 =13f; loop completion returns to ordinary idle.</summary>
    private bool ApplyUmbrellaVisual()
    {
        if (Sprite?.Body is null || State.State is not (UmbrellaComponent.StateTriggered or UmbrellaComponent.StateReflecting))
            return false;
        Sprite.EndWalkSeek();
        return Sprite.SeekTimedClipAtTime("anim_block", State.UmbrellaAnimationTime, 0);
    }

    private bool ApplyCoffeeBeanVisual()
    {
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDefinition ||
            State.Definition.CoffeeBean is not { } spec)
            return false;
        if (State.IsPreview || !State.AiEnabled) return false;
        if (State.State != CoffeeBeanComponent.StateDoingSpecial) return false;
        var speed = MathF.Max(0.001f, spec.CrumbleRateFps) / MathF.Max(0.001f, bodyDefinition.Fps);
        var current = body.CurrentAnimation?.Name ?? string.Empty;
        if (!string.Equals(current, spec.CrumbleAnimation, StringComparison.OrdinalIgnoreCase))
        {
            if (spec.CrumbleBlendTicks > 0) body.StartBlend(spec.CrumbleBlendTicks);
            if (!Sprite.PlayBody(spec.CrumbleAnimation, false, speed, force: true)) return false;
            body.AutoAdvance = false;
            body.SeekFramePosition(0f);
            return true;
        }
        body.AutoAdvance = false;
        if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
        return true;
    }

    /// r147 P_28 BLOVER presentation (Plant.cpp 202-218, 1613-1621; Blover.json fps 12):
    ///   in-play PlantInitialize sets anim_blow 33..52 (20f) PLAY_ONCE_AND_HOLD @20fps (the
    ///   generic body-rate roll 10..15 is overwritten to 20 with no extra draw);
    ///   UpdateBlover runs once per Plant::Update: when mLoopCount&gt;0 switch to anim_loop
    ///   52..61 (10f) REANIM_LOOP at the same 20 fps, never restart anim_blow.
    /// The clip is advanced exactly once per 100 Hz tick in OnSimulationTick; render FPS only
    /// samples. The clip switch follows the finished clock (Reanimation::Update at the end of
    /// tick T sets mLoopCount; UpdateBlover at tick T+1 switches), not the blow timer.
    /// Preview/off-board uses anim_idle rate 10 (PlayPlantIdle).
    /// </summary>
    private bool ApplyBloverVisual(ComponentDefinition component)
    {
        _ = component;
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDefinition ||
            State.Definition.Blover is not { } spec)
            return false;
        if (State.IsPreview || !State.AiEnabled) return false;
        var baseFps = MathF.Max(0.001f, bodyDefinition.Fps);
        var speed = spec.BlowRateFps / baseFps;
        var current = body.CurrentAnimation?.Name ?? string.Empty;
        if (string.Equals(current, spec.BlowAnimation, StringComparison.OrdinalIgnoreCase))
        {
            if (body.IsFinished && !State.Squished)
            {
                // UpdateBlover 1615-1620: mLoopCount&gt;0 &amp;&amp; mLoopType != REANIM_LOOP ->
                // SetFramesForLayer(anim_loop); mLoopType = REANIM_LOOP (mAnimRate unchanged).
                if (!Sprite.PlayBody(spec.LoopAnimation, true, speed, force: true)) return false;
                body.AutoAdvance = false;
                body.SeekFramePosition(0f);
                return true;
            }
            body.AutoAdvance = false;
            if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
            return true;
        }
        if (string.Equals(current, spec.LoopAnimation, StringComparison.OrdinalIgnoreCase) && body.IsPlaying)
        {
            body.AutoAdvance = false;
            if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
            return true;
        }
        // First sync / a clip switch elsewhere: start the in-play blow clip (no blend: PlayReanim
        // is called with the default blend 0 in PlantInitialize).
        if (!Sprite.PlayBody(spec.BlowAnimation, false, speed, force: true)) return false;
        body.AutoAdvance = false;
        body.SeekFramePosition(0f);
        return true;
    }

    /// <summary>R163 Plant::Draw 3942-3964: compute the original squished draw Y offset
    /// (60 + aOffsetY; flying Instant Coffee adds 30 then subtracts 20 in the squished branch;
    /// FlowerPot subtracts 15) and hand it to ActorSprite.SetSquishedPose. The static aOffsetY
    /// (PlantDrawHeightOffsetY) is already inside ActorSprite's base position; only the
    /// squish-specific constants are added here.</summary>
    private void ApplySquishedVisual()
    {
        if (Sprite is null) return;
        if (!State.Squished)
        {
            Sprite.SetSquishedPose(false, 0f);
            return;
        }
        var y = 60f;
        var def = State.Definition;
        if (def.PlantFlying) y += 30f;
        if (def.HasComponent("flowerPot")) y -= 15f;
        if (def.HasComponent("coffeeBean")) y -= 20f;
        var entering = !Sprite.SquishedPoseActive;
        Sprite.SetSquishedPose(true, y);
        if (entering)
        {
            // Plant::Squish 2348 RemoveEffects: blink/sleep/mine glow and other non-body
            // reanim effects are removed; only the flattened fixed body remains.
            EndBlinkLayer();
            EndSleepReanimation();
            EndMineGlow();
        }
    }

    private void ApplyPlantBodyOffset()
    {
        if (Sprite is null)
            return;
        // R50 dynamic PlantDrawHeightOffset: FlowerPot present/absent changes the top plant's
        // PlantFlowerPotHeightOffset(seed,1) after Configure (Plant.cpp 3436-3486/3576-3580).
        // Identity for non-roof/non-pot plants; ActorSprite moves both body and shadow parameter.
        Sprite.SetDynamicDrawHeightOffsetY(PlantDrawHeightOffsetFor(State, Host));
        var sink = 0f;
        if (State.Definition.FindComponent("graveConsume") is { } grave &&
            State.State == GraveConsumeComponent.StateEating)
        {
            var eatTicks = Math.Max(1, grave.GetInt("eatTicks", 400));
            var total = grave.GetFloat("eatingSinkOffsetY", 30f);
            sink = total * Mathf.Clamp((eatTicks - State.StateTimer) / (float)eatTicks, 0f, 1f);
        }
        if (float.IsNaN(_plantBodyOffsetY) || Math.Abs(sink - _plantBodyOffsetY) > 0.0001f)
        {
            _plantBodyOffsetY = sink;
            Sprite.SetDrawOffset(0f, sink);
        }
    }

    /// <summary>R50 Bungee-grabbed/rising plant: Board::Draw skips mOnBungeeState != NOT_ON_BUNGEE
    /// (Board.cpp 6153); Zombie::DrawBungeeReanim draws the plant at carrier graphics with
    /// mTransY += 30 - mAltitude (+10 roof col<=4, -34 Spikeweed while RISING). Follow the
    /// carrier height here; it restores at the original cell on release/death.</summary>
    private void ApplyBungeePlantFollow()
    {
        if (Sprite is null)
            return;
        if (State.OnBungeeState == 0 || State.BungeeCarrierHandle == 0)
        {
            Sprite.SetAltitude(0f);
            Sprite.SetDynamicShadowOffset(Vector2.Zero);
            return;
        }
        var carrier = Host.FindActor(State.BungeeCarrierHandle);
        if (carrier is null || !carrier.IsAlive)
        {
            Sprite.SetAltitude(0f);
            Sprite.SetDynamicShadowOffset(Vector2.Zero);
            return;
        }
        var extra = 30f;
        if (carrier.BungeePhase == BungeeComponent.Rising && State.Definition.HasComponent("spikeweed"))
            extra -= 34f;
        if (BoardGeometry.PixelToGridX((int)MathF.Floor(State.X)) <= 4 && Host.Terrain == TerrainKind.Roof)
            extra += 10f;
        var dx = carrier.X - State.X;
        var dy = carrier.Y + extra - State.Y;
        Sprite.SetAltitude(carrier.Altitude);
        Sprite.SetDrawOffset(dx, dy);
        // R52 VIS-04: source Plant::Draw runs inside the carrier's translated Graphics, so the
        // plant's shadow rises by the same (dx, dy - altitude) as the body. ActorSprite's shadow
        // is normally world-fixed via spec.Offset; feed the held-body delta into its shadow param.
        Sprite.SetDynamicShadowOffset(new Vector2(dx, dy - carrier.Altitude));
        // R52 VIS-05: only the carrier's ARMS group should overpaint cargo/plant; raise the
        // held plant to carrier+1 so carrier body (z) is behind it and arms overlay (z+2) is above.
        ZIndex = ActorRenderOrderRules.BattleZIndex(carrier) + 1;
    }

    /// <summary>
    /// r58 Plant::Animate 0x464db0 top: mShakeOffsetX/Y = RandRangeFloat(-1,1) twice per
    /// simulated tick. ActorSimulation already consumed both shared-RNG draws and stored them
    /// in State.PlantShakeOffsetX/Y; presentation only mirrors them on the body player so the
    /// shadow (drawn before the shake is added in Plant::Draw, GOTY 4005 vs 4025-4026) stays put.
    /// Logical State.X/Y and collision remain the un-shaken mPos.
    /// </summary>
    private void ApplyPlantShakeOffset()
    {
        if (Sprite is null)
            return;
        // r114 accessibility: with video/screen_shake OFF the CherryBomb/Jalapeno body shake
        // (the only Plant::Animate shake actor in data, P_03) draws at its un-shaken position.
        // The RNG draws and stored State.PlantShakeOffsetX/Y are untouched; the cached compare
        // below turns the toggle into a zero/non-zero transition on the next visual sync.
        var offset = MenuSettings.ScreenShakeEnabled
            ? new Vector2(State.PlantShakeOffsetX, State.PlantShakeOffsetY)
            : Vector2.Zero;
        // v1.0.6 Plant::UpdateReanim 2784-2789: Coffee Bean sets WakeUpCounter=100; the
        // bounce starts at 70 and runs to 1 over the still-playing anim_sleep, then
        // SetSleeping(false) at 0 hands over to the ordinary idle. The source scales the
        // body reanim on Y around its origin and compensates its position by 80-80*factor.
        // Apply exactly that to the body player only: ActorSprite's own transform (static
        // art scale), the shadow (drawn separately in Plant::DrawShadow) and the sibling
        // Zzz reanimation are all outside the original OverrideScale.
        var wakeScaleY = PlantSleepRules.WakeUpBounceScaleFactor(State.WakeUpCounter);
        offset.Y += PlantSleepRules.WakeUpBounceOffsetY(State.WakeUpCounter);
        if (Sprite.Body is { } wakeBody && MathF.Abs(wakeScaleY - _plantBodyScaleY) > 0.00001f)
        {
            _plantBodyScaleY = wakeScaleY;
            wakeBody.Scale = new Vector2(1f, wakeScaleY);
        }
        if (!float.IsNaN(_plantShakeOffset.X) && offset == _plantShakeOffset)
            return;
        _plantShakeOffset = offset;
        if (Sprite.Body is { } body)
            body.Position = offset;
    }

    /// <summary>Data-driven state → body clip mapping (ActorDefinition.StateAnimations; r39).</summary>
    private bool ApplyStateAnimation()
    {
        // Off-board seed-packet/preview actors keep the plain auto-advancing idle clip.
        // A state entry for state 0 (night plants) must never freeze the preview.
        if (State.IsPreview)
            return false;
        var states = State.Definition.StateAnimations;
        if (states is null || states.Count == 0 || Sprite is null)
            return false;
        // r92: while a body-layer shooting clip owns the reanimated body (Scaredy:
        // Shoot.Layer "body" + holdShotAfterRelease), the state-0 idle mapping must not
        // re-play anim_idle on every visual sync. Doing so reset the clip cursor and the
        // StartBlend snapshot to idle frame 0 every tick, so anim_shooting was never actually
        // drawn. Source UpdateScaredyShroom returns immediately while mShootingCounter > 0;
        // FindTargetAndFire plays anim_shooting on the body until UpdateShooting restores idle.
        if (State.ShotActive &&
            string.Equals(State.Definition.Shoot?.Layer, "body", StringComparison.OrdinalIgnoreCase))
            return true;
        StateAnimationDefinition? match = null;
        foreach (var entry in states)
        {
            if (entry.State == State.State)
            {
                match = entry;
                break;
            }
        }
        if (match is null || string.IsNullOrWhiteSpace(match.Animation) || Sprite.Body is null)
        {
            _stateAnimationActive = false;
            _stateAnimationState = -1;
            SetStateShakeOffsets(Sprite.Body, null);
            return false;
        }
        var body = Sprite.Body;
        var baseFps = MathF.Max(0.001f, Sprite.BodyDefinition?.Fps ?? 12f);
        // r54 night plants / r56 O-01: randomized state-entry rate (original Plant::UpdateScaredyShroom
        // RandRangeFloat(7,12), UpdateSunShroom big-idle 12..15). r92: Scaredy anim_scaredidle is
        // an 11-frame REANIM_LOOP at 10fps (PlayBodyReanim(...,0.0f) keeps the previous rate because
        // it only assigns mAnimRate when theAnimRate > 0), NOT a rate-0 freeze.
        // The shared board RNG roll already happened in the simulation at the original transition
        // tick (PlantAnimationRates) and is stored on State; presentation only reads it, so replays
        // and snapshot restores consume exactly the same tokens at the same points.
        var usesRange = match.RateMinFps > 0f && match.RateMaxFps >= match.RateMinFps;
        // r57: an explicit rateFps is the original PlayBodyReanim(..., rate) argument. A state-0
        // entry with no explicit rate/range (GraveBuster landing) runs at the rolled
        // PlantInitialize body rate; other states without an explicit rate use definition fps.
        var fixedFps = match.RateFps > 0f
            ? match.RateFps
            : (match.State == 0 && State.BodyAnimationRateFps > 0f ? State.BodyAnimationRateFps : baseFps);
        var fixedSpeed = match.Freeze ? 0f : fixedFps / baseFps;
        if (!match.Freeze && usesRange)
        {
            // -1 is the definition-FPS sentinel (PlayIdleAnim(mDefinition->mFPS) after Scaredy's
            // shooting clip completes). A state without a stored roll falls back to the range mid;
            // it is not a RNG draw (all real entries roll in PlantAnimationRates).
            var fps = State.StateAnimationRateState == State.State
                ? (State.StateAnimationRateFps > 0f ? State.StateAnimationRateFps : baseFps)
                : (match.RateMinFps + match.RateMaxFps) * 0.5f;
            fixedSpeed = fps / baseFps;
        }
        // v1.1.10 I,Zombie: 1051 Chomper Digesting plays anim_chew(LOOP, 15fps) then sets
        // mAnimRate=0 (1826-1831); Sun-shroom/Scaly-shroom... state-0 idle entries are
        // PlayIdleAnim(IZ→0). NOT every loop clip is frozen: Sun-shroom BIG anim_bigidle
        // (12..15), Scaredy anim_scaredidle@10 and GraveBuster Eating anim_idle@12 are
        // PlayBodyReanim with a positive rate and keep advancing in IZ. So freeze only the
        // chomper chew loop and state-0 loop entries.
        if (State.IZombieFrozenAnimation && match.Loop &&
            (match.State == 0 || (match.State == 2 && State.Definition.HasComponent("meleeConsume"))))
            fixedSpeed = 0f;
        var sameClip = string.Equals(body.CurrentAnimation?.Name, match.Animation, StringComparison.OrdinalIgnoreCase);
        // BITING → MISSED (and the 0xB GOT_ONE hold, which keeps public state 1) reuse the same
        // anim_bite PLAY_ONCE_AND_HOLD clip. The original only continues updating it; it never
        // calls PlayBodyReanim again, so the remaining frames/cursor stay untouched.
        var continueOneShot = !match.Loop && sameClip && !body.IsFinished;
        // r92: only a real state-clip switch gets StartBlend. The very first state activation
        // (PlantInitialize/ApplyVisualState) merely takes over the idle clip that OnBound /
        // PlayPlantIdle already started — the original PlantInitialize SetFramesForLayer does
        // no StartBlend there. Without this gate a fresh Scaredy/Sun got an extra 20-tick
        // blend from idle frame 0 (r59 overlay oracle saw a 0.106 matrix deviation).
        var wasActive = _stateAnimationActive;
        if (!_stateAnimationActive || _stateAnimationState != State.State || !sameClip)
        {
            var speed = fixedSpeed;
            if (continueOneShot)
            {
                body.Speed = speed;
            }
            else
            {
                // r92: Plant::PlayBodyReanim(..., theBlendTime, ...) always calls
                // StartBlend(theBlendTime) before SetFramesForLayer. Snapshot the previous
                // clip's current pose BEFORE PlayBody resets the cursor.
                // - enterBlendTicks: Grave Buster's first LANDING→EATING blend (10) applies
                //   unconditionally (original call isn't gated on wasActive).
                // - blendTicks: Scaredy's state switches (10/10/10, idle 20) apply only after
                //   a previous state (wasActive); other plants keep 0 = historical no-blend.
                if (match.EnterBlendTicks > 0)
                    body.StartBlend(match.EnterBlendTicks);
                else if (match.BlendTicks > 0 && wasActive)
                    body.StartBlend(match.BlendTicks);
                if (!Sprite.PlayBody(match.Animation, match.Loop, speed, force: true))
                {
                    _stateAnimationActive = false;
                    _stateAnimationState = -1;
                    PlayPlantIdle();
                    return true;
                }
                // A wake transition restores the preserved normalized mAnimTime (SetSleeping(false));
                // every other state entry starts its clip at frame 0 as before.
                // v1.0.10 DoomShroom: SetSleeping(false) switches to anim_idle with the preserved
                // mAnimTime, but the SAME tick's UpdateDoomShroom calls SetFramesForLayer("anim_explode")
                // which resets mAnimTime to 0 (Reanimator.cpp 990-998). Carrying the sleep time into
                // anim_explode made the explosion swell start at a random mid frame (probe: frame 21 / 45).
                // Only the idle clip that SetSleeping(false) itself selects keeps the restored time.
                var restore = _restoreIdleNormalized;
                var idleClip = State.Definition.Reanim?.BodyIdle;
                if (restore >= 0f && !string.IsNullOrEmpty(idleClip) &&
                    !string.Equals(match.Animation, idleClip, StringComparison.OrdinalIgnoreCase))
                    restore = -1f;
                _restoreIdleNormalized = -1f;
                var frames = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
                body.SeekFramePosition(restore >= 0f ? restore * Math.Max(0, frames - 1) : 0f);
            }
        }
        else if (Math.Abs(body.Speed - fixedSpeed) > 0.0001f)
        {
            // Same state + same clip (e.g. anim_chew REANIM_LOOP or the Scaredy post-shot
            // definition-FPS reset): refresh rate only. Re-playing here reset cursor=0 every
            // rendered frame → no visible chewing.
            body.Speed = fixedSpeed;
        }
        // Driven once per 100 Hz Actor.Tick in OnSimulationTick by body.Advance(0.01f):
        // rate 24/15/12fps over 25/16/28 frames = 0.0096/0.009375/0.0042857 anim-time per tick.
        body.AutoAdvance = false;
        _stateAnimationActive = true;
        _stateAnimationState = State.State;
        SetStateShakeOffsets(body, match);
        return true;
    }

    /// <summary>
    /// v1.0.10: mirror the simulation-rolled ReanimatorTrackInstance mShakeX/mShakeY values
    /// (ReanimShakeRules, shared board RNG) into the live body player for the state clip's
    /// declared shakeOverrides. Called on every visual sync; SetTrackShakeOffset short-circuits
    /// equal values. When the state clip no longer declares the override the tracks are cleared.
    /// </summary>
    private void SetStateShakeOffsets(ReanimPlayer? body, StateAnimationDefinition? match)
    {
        var overrides = match?.ShakeOverrides;
        if (body is null || overrides is null || overrides.Count == 0)
        {
            if (_stateShakeTracks.Length > 0 && body is not null)
            {
                for (var i = 0; i < _stateShakeTracks.Length; i++)
                    if (!string.IsNullOrEmpty(_stateShakeTracks[i]))
                        body.SetTrackShakeOffset(_stateShakeTracks[i], 0f, 0f);
            }
            if (overrides is null || overrides.Count == 0)
                _stateShakeTracks = Array.Empty<string>();
            return;
        }
        var count = Math.Min(overrides.Count, ReanimShakeRules.MaxSlots);
        // Drop shake from a track the previous state clip shook and this one no longer lists.
        for (var i = 0; i < _stateShakeTracks.Length; i++)
        {
            var old = _stateShakeTracks[i];
            if (string.IsNullOrEmpty(old)) continue;
            var keep = false;
            for (var j = 0; j < count; j++)
                if (string.Equals(overrides[j].Track, old, StringComparison.OrdinalIgnoreCase)) { keep = true; break; }
            if (!keep) body.SetTrackShakeOffset(old, 0f, 0f);
        }
        for (var i = 0; i < count; i++)
        {
            var trackName = overrides[i].Track;
            if (string.IsNullOrWhiteSpace(trackName)) continue;
            body.SetTrackShakeOffset(trackName, ReanimShakeRules.OffsetX(State, i), ReanimShakeRules.OffsetY(State, i));
        }
        // Reuse the name array across visual syncs (ApplyVisualState runs at render rate).
        var sameNames = _stateShakeTracks.Length == count;
        if (sameNames)
        {
            for (var i = 0; i < count; i++)
                if (!string.Equals(_stateShakeTracks[i], overrides[i].Track, StringComparison.OrdinalIgnoreCase)) { sameNames = false; break; }
        }
        if (!sameNames)
        {
            var names = new string[count];
            for (var i = 0; i < count; i++) names[i] = overrides[i].Track;
            _stateShakeTracks = names;
        }
    }

    /// <summary>
    /// r39 generic proximity mine presentation, from the proximityMine component params only:
    ///  - preview: armed clip (original: not in play → anim_armed, state ARMED);
    ///  - State 0 BURIED: idle clip (anim_idle 0..0, buried) until the component raises rise;
    ///  - State 1 RISING: anim_rise PLAY_ONCE_AND_HOLD at riseRateFps (18) + rise particle at
    ///    actor+(riseParticleOffsetX, riseParticleOffsetY);
    ///  - State 2 ARMED: anim_armed loop at the shared-RNG [armedRateMinFps..armedRateMaxFps]
    ///    (12..15) fps rolled by ProximityMineComponent at the rise-complete transition
    ///    (State.MineArmedRateFps) + a second ReanimPlayer on the same body definition playing anim_glow,
    ///    hidden to only that track (original ShowOnlyTrack("anim_glow")), rate armed-2, attached
    ///    through the body's anim_light track (GetAttachOverlayTransform, base = anim_armed start).
    /// </summary>
    /// <summary>v1.1.10 I,Zombie: IZombieDrawPlant runs THREE whole-composite white passes
    /// (body DrawRenderGroup includes attached heads inline) and then ONE normal pass. The old
    /// implementation set per-player IZombieGhostPassesEnabled, which painted ghost+normal per
    /// track of each sibling player → internal outlines between parts. Now a single overlay
    /// CanvasItem placed before Body paints all participants for pass 1, pass 2, pass 3; the
    /// normal players draw their normal pass afterwards. Only body/head/extra heads are white
    /// filtered (IZombieSetPlantFilterEffect sets body+head1/2/3); a data-declared Companion
    /// belongs to the same render group but keeps its own texture tinted by the pass colour.
    /// </summary>
    private void EnableIZombieGhostPasses()
    {
        if (Sprite is null) return;
        if (Sprite.Body is { } body) body.IZombieGhostPassesEnabled = false;
        if (Sprite.Head is { } head) head.IZombieGhostPassesEnabled = false;
        if (Sprite.Companion is { } companion) companion.IZombieGhostPassesEnabled = false;
        if (Sprite.ExtraHeads is { Count: > 0 } existingExtras)
            for (var i = 0; i < existingExtras.Count; i++)
                if (existingExtras[i] is { } extra) extra.IZombieGhostPassesEnabled = false;
        if (_izOutlineLayer is null || !GodotObject.IsInstanceValid(_izOutlineLayer) || _izOutlineLayer.GetParent() != Sprite)
        {
            _izOutlineLayer = new IZombiePlantOutlineLayer { Name = "IZPlantOutline", ZIndex = 0 };
            Sprite.AddChild(_izOutlineLayer);
            Sprite.MoveChild(_izOutlineLayer, 0);
            _izOutlineLayer.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        }
        var parts = new List<(ReanimPlayer? Player, bool White)>();
        parts.Add((Sprite.Body, true));
        if (Sprite.Head is { } h) parts.Add((h, true));
        if (Sprite.ExtraHeads is { Count: > 0 } extras)
            for (var i = 0; i < extras.Count; i++) parts.Add((extras[i], true));
        if (Sprite.Companion is { } c) parts.Add((c, false));
        // Any Sprite child ReanimPlayer that is NOT inline-attached (the light/glow player is
        // normally attached inline through body.AttachInline(anim_light), in which case Body's
        // DrawInlineIZPassOn already paints it in every ghost pass with the pass colour). A
        // standalone child would be missing from the body render group traversal, so add it
        // here as a non-white (filter NONE) participant.
        if (_glowPlayer is { } glowStandalone && GodotObject.IsInstanceValid(glowStandalone) && !glowStandalone.InlineAttached)
            parts.Add((glowStandalone, false));
        // v1.2.3: the additive ghost copies use exactly the same participants/order as the
        // silhouette passes. It is the second Sprite child (after IZPlantOutline, before Body);
        // CanvasItemMaterial.Add; hidden until a participant has a non-black additive colour.
        if (_izOutlineAdditiveLayer is null || !GodotObject.IsInstanceValid(_izOutlineAdditiveLayer) || _izOutlineAdditiveLayer.GetParent() != Sprite)
        {
            _izOutlineAdditiveLayer = new IZombiePlantOutlineAdditiveLayer
            {
                Name = "IZPlantOutlineAdditive",
                ZIndex = 0,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Visible = false,
            };
            Sprite.AddChild(_izOutlineAdditiveLayer);
            _izOutlineAdditiveLayer.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        }
        _izOutlineLayer.SetParticipants(parts);
        _izOutlineAdditiveLayer.SetParticipants(parts);
        if (_izOutlineLayer.GetIndex() != 0)
            Sprite.MoveChild(_izOutlineLayer, 0);
        if (_izOutlineAdditiveLayer.GetIndex() != 1)
            Sprite.MoveChild(_izOutlineAdditiveLayer, 1);
    }

    private void FreezeIZombieAnimations()
    {
        if (Sprite?.Body is { } body) body.AutoAdvance = false;
        if (Sprite?.Head is { } head) head.AutoAdvance = false;
        if (Sprite?.Companion is { } companion) companion.AutoAdvance = false;
        if (Sprite?.ExtraHeads is { Count: > 0 } extras)
            for (var i = 0; i < extras.Count; i++)
                if (extras[i] is { } extra) extra.AutoAdvance = false;
        if (_glowPlayer is not null) _glowPlayer.AutoAdvance = false;
    }

    private void ApplyProximityMineVisual(ComponentDefinition mine)
    {
        var sprite = Sprite!;
        var bodyDef = sprite.BodyDefinition;
        var baseFps = MathF.Max(0.001f, bodyDef?.Fps ?? 12f);
        // Original PlantInitialize (POTATOMINE): aBodyReanim->AssignRenderGroupToTrack("anim_glow",
        // RENDER_GROUP_HIDDEN). The body's own one-frame LIGHT2 at track 17 must never flash on
        // its own; the attached light reanim (StartMineGlow) is the only anim_glow source.
        sprite.HideTrack(mine.GetString("glowAnimation", "anim_glow"));
        if (State.IsPreview)
        {
            if (_mineVisualState != 2)
            {
                var previewArmed = mine.GetString("armedAnimation", "anim_armed");
                if (!sprite.PlayBody(previewArmed, true, 1f, force: true))
                    sprite.PlayIdle();
                _mineVisualState = 2;
            }
            return;
        }

        switch (State.State)
        {
            case ProximityMineComponent.StateBuried:
                if (_mineVisualState != 0)
                {
                    _mineVisualState = 0;
                    sprite.PlayIdle(); // bodyIdle anim_idle = the one buried frame
                }
                return;

            case ProximityMineComponent.StateRising:
                if (_mineVisualState != 1)
                {
                    _mineVisualState = 1;
                    var riseFps = mine.GetFloat("riseRateFps", 18f);
                    var riseAnimation = mine.GetString("riseAnimation", "anim_rise");
                    if (!sprite.PlayBody(riseAnimation, false, riseFps > 0f ? riseFps / baseFps : 1f, force: true))
                        sprite.PlayIdle();
                    var riseParticle = mine.GetString("riseParticle", string.Empty);
                    if (riseParticle.Length > 0)
                    {
                        SpawnParticleEffect(riseParticle,
                            State.X + mine.GetFloat("riseParticleOffsetX", 0f),
                            State.Y + mine.GetFloat("riseParticleOffsetY", 0f),
                            RowBandZ.At(State.Row, RowBandZ.EffectSlotFromLegacyOffset(mine.GetInt("riseParticleZIndex", 1))));
                    }
                }
                return;

            case ProximityMineComponent.StateArmed:
                if (_mineVisualState != 2)
                {
                    _mineVisualState = 2;
                    var min = mine.GetFloat("armedRateMinFps", 12f);
                    _mineArmedRate = State.MineArmedRateFps > 0f ? State.MineArmedRateFps : min;
                    var armedAnimation = mine.GetString("armedAnimation", "anim_armed");
                    // v1.1.10 I,Zombie: IZombieSetupPlant plays anim_armed with theAnimRate=0
                    // (PlayBodyReanim only assigns a positive rate) and state ARMED; the armed
                    // pose stays on frame 0 while the component logic keeps ticking. No light
                    // reanim is created by the setup path.
                    var armedSpeed = State.IZombieFrozenAnimation ? 0f : _mineArmedRate / baseFps;
                    if (!sprite.PlayBody(armedAnimation, true, armedSpeed, force: true))
                        sprite.PlayIdle();
                    if (State.IZombieFrozenAnimation)
                        return;
                    StartMineGlow(mine);
                }
                if (_glowPlayer is not null && sprite.Body is not null &&
                    mine.GetString("glowAttachTrack", "anim_light") is { Length: > 0 } glowTrack)
                {
                    _glowPlayer.OverlayTransform = sprite.Body.GetAttachOverlayTransform(glowTrack, _glowBaseFrame);
                    // r60-layers: Plant::UpdatePotato STATE_POTATO_ARMED without a target sets
                    // aLightReanim->mFrameCount = AnimateCurve(200,50,DistanceToClosestZombie(),10,3,LIN).
                    // The value is rolled by the simulation (State.MineGlowFrameCount); here
                    // it only retargets the attached light's frame window.
                    var frameCount = State.MineGlowFrameCount > 0
                        ? State.MineGlowFrameCount
                        : mine.GetInt("glowInitialFrameCount", 10);
                    _glowPlayer.FrameCountOverride = frameCount;
                }
                return;

            default:
                return;
        }
    }

    private void StartMineGlow(ComponentDefinition mine)
    {
        EndMineGlow();
        var sprite = Sprite;
        var bodyDef = sprite?.BodyDefinition;
        var body = sprite?.Body;
        if (sprite is null || bodyDef is null || body is null)
            return;
        var animation = mine.GetString("glowAnimation", "anim_glow");
        if (bodyDef.FindAnimation(animation) is null)
            return;
        var baseFps = MathF.Max(0.001f, bodyDef.Fps);
        var rate = MathF.Max(0.1f, _mineArmedRate + mine.GetFloat("glowRateOffsetFps", -2f));
        // r60-layers: original AddReanimation + AttachToAnotherReanimation(body,"anim_light").
        // The light is drawn inline at body track 16 (anim_light), before the front rock
        // tracks 18..21; it must not be a positive-ZIndex sibling painted over the whole body.
        // AutoAdvance is off: PlantActor.OnSimulationTick advances it once per 100 Hz tick.
        var player = new ReanimPlayer { Name = "MineGlow", AutoAdvance = false, ZIndex = 0 };
        player.Configure(bodyDef, animation, loop: true, speed: rate / baseFps);
        foreach (var track in bodyDef.Tracks)
        {
            if (!string.Equals(track.Name, animation, StringComparison.OrdinalIgnoreCase))
                player.HiddenTracks.Add(track.Name);
        }
        _glowBaseFrame = bodyDef.FindAnimation(mine.GetString("armedAnimation", "anim_armed"))?.StartFrame ?? 0;
        var attachTrack = mine.GetString("glowAttachTrack", "anim_light");
        player.OverlayTransform = body.GetAttachOverlayTransform(attachTrack, _glowBaseFrame);
        player.FrameCountOverride = mine.GetInt("glowInitialFrameCount", 10);
        body.AttachInline(player, attachTrack);
        sprite.AddChild(player);
        _glowPlayer = player;
    }

    private void EndMineGlow()
    {
        if (_glowPlayer is null)
            return;
        var glow = _glowPlayer;
        _glowPlayer = null;
        Sprite?.Body?.DetachInline(glow);
        if (GodotObject.IsInstanceValid(glow))
        {
            glow.GetParent()?.RemoveChild(glow);
            glow.QueueFree();
        }
    }

    /// <summary>
    /// Idle with Plant::AnimateNuts' eaten slowdown: while State.RecentlyEatenCountdown &gt; 0
    /// the body reanim runs at healthStages.eatenAnimationRateFps (Wall-nut 0.1 fps); the
    /// resume rate RandRangeFloat(10,15) is rolled from the shared board RNG by the simulation
    /// on the tick the countdown reaches zero (PlantAnimationRates.TickAnimateNuts) and stored
    /// in State.PlantIdleRateFps. Presentation only reads both values.
    /// </summary>
    private void PlayPlantIdle()
    {
        if (Sprite is null)
            return;
        var bodyDefinition = Sprite.BodyDefinition;
        var baseFps = MathF.Max(0.001f, bodyDefinition?.Fps ?? 12f);
        // r57 / R56-A01: the idle body reads the PlantInitialize body rate (generic 10..15,
        // pea-family override 15..20, Potato Mine fixed 12). The old PlayIdle(1f) pinned 13/16
        // implemented plants to definition fps 12 and lost both the display rate and parity.
        // R84 REVIEW20-VIS-01: covered FlowerPot rate0 is a real freeze (Body.Speed=0, anim_idle
        // cursor not reset); other plants with rate0 keep the unset→baseFps fallback.
        var fps = PlantAnimationRates.PresentationIdleFps(State.Definition, State.IsPreview, State.BodyAnimationRateFps, baseFps);
        // W4 P_28 BLOVER off-board (PlantInitialize 214-218): body anim_idle at 10.0f.
        if (State.IsPreview && State.Definition.Blover is { } bloverPreview)
            fps = bloverPreview.OffBoardIdleRateFps;
        if (State.Definition.HealthStages is { EatenAnimationRateFps: > 0f } stages && bodyDefinition is not null)
        {
            // AnimateNuts: eaten countdown pins 0.1 fps; once resumed the re-rolled 10..15 rate
            // (State.PlantIdleRateFps >= 0) takes over until the next bite cycle.
            fps = State.RecentlyEatenCountdown > 0
                ? stages.EatenAnimationRateFps
                : (State.PlantIdleRateFps >= 0f ? State.PlantIdleRateFps : fps);
        }
        // v1.1.10 I,Zombie: source PlayIdleAnim 5265-5272 explicitly sets mAnimRate=0 in IZ
        // after PlayBodyReanim(anim_idle, LOOP, 20, theRate); the rolled idle rate is kept
        // in State but the idle loop/blink pose is held (no auto-resume in UpdateReanim).
        if (State.IZombieFrozenAnimation)
            fps = 0f;
        _idleSpeed = fps / baseFps;
        Sprite.PlayIdle(_idleSpeed);
        // SetSleeping(false) preserves the body mAnimTime across the anim_sleep -> anim_idle
        // frame switch (GOTY Plant.cpp:592-598). Apply it once on the first awake sync.
        if (_restoreIdleNormalized >= 0f && Sprite.Body is { CurrentAnimation: { } idleAnim } body &&
            string.Equals(idleAnim.Name, Sprite.Visual?.BodyIdle, StringComparison.OrdinalIgnoreCase))
        {
            body.SeekFramePosition(_restoreIdleNormalized * Math.Max(0, idleAnim.FrameCount - 1));
            _restoreIdleNormalized = -1f;
        }
    }

    /// <summary>Register cracked stage images (not in Wallnut.json's stock images map) on the shared body definition.</summary>
    private void RegisterHealthStageAliases()
    {
        if (State.Definition.HealthStages is not { } stages || Sprite?.BodyDefinition is not { } body)
            return;
        foreach (var stage in stages.Stages)
        {
            if (string.IsNullOrWhiteSpace(stage.ImageSymbol) || string.IsNullOrWhiteSpace(stage.ImageFile))
                continue;
            if (!Assets.RegisterImageAlias(body, stage.ImageSymbol, stage.ImageFile))
                GD.PushWarning($"PLANT healthStages: image '{stage.ImageSymbol}' -> '{stage.ImageFile}' was not registered for {State.ActorId.Value}");
        }
    }

    /// <summary>
    /// Plant::AnimateNuts 0x464480 (EN 1.0.0.1051): every tick compares health to the configured
    /// thresholds; on a change of the active override it swaps the track image and emits the
    /// stage particle (mX+40, mY+10, mRenderOrder+4 for Wall-nut CRACKED1/2). The override is
    /// cleared when no threshold matches. The stage's ImageSymbol/ImageFile were aliased in OnBound.
    /// </summary>
    private void ApplyHealthStage()
    {
        if (State.Definition.HealthStages is not { } config || Sprite is null)
            return;
        var stage = config.StageFor(State.Health, State.MaxHealth);
        if (!_healthStageInitialized)
        {
            _healthStageInitialized = true;
            _healthStage = stage;
            ApplyHealthStageOverride(stage);
            return;
        }
        if (ReferenceEquals(stage, _healthStage))
            return;
        _healthStage = stage;
        ApplyHealthStageOverride(stage);
        if (stage is null)
            return;
        if (stage.Particle.Length > 0)
            SpawnParticleEffect(stage.Particle, State.X + stage.ParticleOffsetX, State.Y + stage.ParticleOffsetY,
                RowBandZ.At(State.Row, RowBandZ.EffectSlotFromLegacyOffset(stage.ParticleZOffset)));
        if (stage.SoundCue.Length > 0)
            Host.PlayCue(stage.SoundCue);
    }

    private void ApplyHealthStageOverride(HealthStageDefinition? stage)
    {
        if (Sprite is null)
            return;
        var track = stage?.Track ?? string.Empty;
        if (_healthStageTrack.Length > 0 && !string.Equals(_healthStageTrack, track, StringComparison.OrdinalIgnoreCase))
        {
            Sprite.ClearTrackImageOverride(_healthStageTrack);
            _healthStageTrack = string.Empty;
        }
        if (stage is null || string.IsNullOrWhiteSpace(stage.ImageSymbol) || string.IsNullOrWhiteSpace(stage.Track))
        {
            if (_healthStageTrack.Length > 0)
            {
                Sprite.ClearTrackImageOverride(_healthStageTrack);
                _healthStageTrack = string.Empty;
            }
            return;
        }
        if (!Sprite.SetTrackImageOverride(stage.Track, stage.ImageSymbol))
        {
            GD.PushWarning($"PLANT healthStages: image override '{stage.ImageSymbol}' on track '{stage.Track}' failed for {State.ActorId.Value}");
            return;
        }
        _healthStageTrack = stage.Track;
        // r167 v1.0.7 Plant::AnimateGarlic 3163-3169: the BODY3 (health < max/3) branch also
        // runs AssignRenderGroupToPrefix("Garlic_stem", RENDER_GROUP_HIDDEN). Original hides all
        // three garlic sprout tracks and never restores them in AnimateGarlic, so this is a
        // persistent prefix hide (other healthStages carry no prefixes → no behaviour change).
        if (stage.HideTrackPrefixes.Count > 0)
            Sprite.HideTracksWithPrefix(stage.HideTrackPrefixes);
    }

    public override void OnActorEvent(in ActorEvent evt)
    {
        if (evt.ActorHandle != State.Handle)
            return;
        base.OnActorEvent(evt);
        switch (evt.Type)
        {
            case ActorEventType.Explosion:
                // FuseExplosionComponent reports the detonation centre just before RequestRemove.
                // The Powie system is parented beside the actor so it survives the removal.
                if (State.Definition.FindComponent("fuseExplosion") is { } fuse)
                {
                    var particle = fuse.GetString("detonationParticle", string.Empty);
                    if (particle.Length > 0)
                        SpawnParticleEffect(particle, evt.X, evt.Y, fuse.GetInt("detonationParticleZIndex", 45));
                }
                else if (State.Definition.FindComponent("proximityMine") is { } mine &&
                         mine.GetString("detonationParticle", string.Empty) is { Length: > 0 } mineParticle)
                {
                    // r39 ProximityMineComponent DoSpecial: NOT a Powie — original PARTICLE_POTATO_MINE
                    // (id30: Mashed/LowParts/HighParts/"SPUDOW" Word/Flash), emitted at the explosion
                    // centre + (20,0) = (mX+40, mY+40). v1.0.27 A07 / 1051 Plant.cpp 4424-4425:
                    // its render order is Board::MakeRenderOrder(PARTICLE, mRow, 0), i.e. the
                    // row-relative particle band — NOT RenderLayer::TOP. The old data/comment used
                    // TOP (400000 → LevelLayerZ.TopParticle), drawing the whole explosion over higher rows.
                    var mineParticleZ = mine.GetBool("detonationParticleRowBand", false)
                        ? RowBandZ.Particle(State.Row)
                        : mine.GetInt("detonationParticleZIndex", 45);
                    SpawnParticleEffect(mineParticle,
                        evt.X + mine.GetFloat("detonationParticleOffsetX", 0f),
                        evt.Y + mine.GetFloat("detonationParticleOffsetY", 0f),
                        mineParticleZ);
                }
                break;
            case ActorEventType.ChewParticle:
                // WalkerComponent emits the eater's mouth position resolved from our ChewFeedback data.
                if (State.Definition.ChewFeedback is { Particle.Length: > 0 } chew)
                    SpawnParticleEffect(chew.Particle, evt.X, evt.Y, RowBandZ.Projectile(State.Row));
                break;
        }
    }

    /// <summary>
    /// Spawn one original 100 Hz particle system (particles.json) as a sibling of the actor
    /// under the same parent: it is not freed when the actor is removed and samples Host.Tick
    /// (ActorSceneBridge syncs ParticleEffectNodes at the end of every bridge tick too).
    /// </summary>
    private ParticleEffectNode? SpawnParticleEffect(string particle, float worldX, float worldY, int zIndex)
    {
        if (!ParticleCatalog.TryGet(particle, out var definition))
        {
            GD.PushWarning($"PLANT particle system '{particle}' not found for {State.ActorId.Value}");
            return null;
        }
        var ordinal = _feedbackOrdinal++;
        var seed = unchecked((uint)State.Handle * 2654435761u ^ (uint)(Host.Tick + 1) * 2246822519u ^ (uint)ordinal * 3266489917u);
        var state = new ParticleEffectState(definition, worldX, worldY, seed);
        var node = new ParticleEffectNode { Name = $"ParticleEffect_{particle}_{ordinal}", ZIndex = Actor.ParticleCanvasZ(zIndex), ZAsRelative = !Actor.IsTopCanvasParticleZ(zIndex) };
        node.Configure(state, Assets, Host, Host.Tick);
        var parent = GetParent();
        if (parent is not null && IsInsideTree())
        {
            parent.AddChild(node);
            node.Position = Vector2.Zero; // state coordinates are already in the actor/parent world space
        }
        else
        {
            AddChild(node);
            node.Position = new Vector2(-State.X, -State.Y); // cancel the actor position for local draw space
        }
        return node;
    }

    // ------------------------------------------------------------ r24-blink (generic idle blink)

    private void InitializeBlink()
    {
        EndBlinkLayer();
        _blink = null;
        _blinkDefinition = null;
        _blinkAttachTrack = string.Empty;
        _blinkAttachToHead = false;
        _blinkInlineLayerIndex = -1;
        var definition = State.Definition.Blink;
        var sprite = Sprite;
        var bodyDefinition = sprite?.BodyDefinition;
        if (definition is null || sprite is null || bodyDefinition is null)
            return;
        if (State.IsPreview)
            return; // previews keep a still idle body; blink is advanced only by the 100 Hz simulation tick
        // r57 / R56-A02: the blink countdown and clip clock are created and advanced by
        // ActorSimulation on the SHARED board RNG (PlantBlinkRules + State.PlantBlink). The
        // handle-hash local Mt19937 stream is gone; presentation only reads the simulation state.
        _blink = State.PlantBlink;
        if (_blink is null)
            return;
        _blinkDefinition = definition;
        _blinkAttachTrack = string.IsNullOrWhiteSpace(definition.AttachTrack) ? "anim_face" : definition.AttachTrack;
        _blinkAttachToHead = string.Equals(definition.AttachTo, "head", StringComparison.OrdinalIgnoreCase) && sprite.Head is not null;
    }

    /// <summary>
    /// Plant::UpdateBlink (GOTY Plant.cpp:3067-3089) on the fixed 100 Hz simulation clock:
    /// an active blink clip progresses/ends first, then the countdown decrements and fires
    /// DoBlink at zero. Sleeping plants freeze the countdown (mIsAsleep early return).
    /// Runs after Actor.Tick's SyncVisualFrame; layer start/stop is applied immediately.
    /// </summary>
    protected override void OnSimulationTick()
    {
        // v1.1.3 V113: 1051 Plant::Update 2880-2902 / UpdateReanim advances every plant
        // reanimation (blink, fuse/magnet/cactus/squash clips, sleeping Zzz, glow, ...)
        // only inside doUpdate. Non-Battle on-board plants are frozen by the scene sync;
        // Actor.Tick(host) still reaches OnSimulationTick during SCENE_LEVEL_INTRO
        // (LawnLay/ReadySetPlant), so the tick-driven plant clips must stop here too.
        if (AnimationsFrozen) return;
        // v1.0.12 Plant::Squish -> RemoveEffects removes body/head/light/blink/sleep effects;
        // Plant::Animate 3441-3445 sets mFrame=0 and returns. No tick-driven plant/visual clock
        // may keep running once State.Squished is set (Gargantuar and Zomboni share this gate).
        if (State.Squished) return;
        // v1.0.15: the in-play CherryBomb/Jalapeno fuse body (anim_explode PLAY_ONCE_AND_HOLD,
        // body rate 10..15 fps rolled by PlantInitialize) is advanced exactly once per 100 Hz
        // simulation tick — 1051 Reanimation::Update (EffectSystem::Update) — not on render
        // delta. StartFuseAnimation set speed = FuseAnimationRateFps / definitionFps, so
        // Advance(0.01f) adds 0.01*FuseAnimationRateFps cursor units = mAnimTime +=
        // SECONDS_PER_UPDATE*mAnimRate/mFrameCount, and GetFrameTime maps it over mFrameCount-1.
        if (!State.IsPreview && State.AiEnabled && State.IsAlive &&
            State.Definition.HasComponent("fuseExplosion") &&
            Sprite is { Body: { } tickFuseBody } && !tickFuseBody.AutoAdvance && tickFuseBody.IsPlaying)
            tickFuseBody.Advance(0.01f);
        // W4 P_32 MAGNET_SHROOM: Reanimation::Update at the end of Plant::Update for the
        // SUCKING / CHARGING tick-driven clips.
        if (State.Definition.MagnetShroom is not null) AdvanceMagnetVisualTick();
        if (State.Definition.HasComponent("goldMagnet")) AdvanceGoldMagnetVisualTick();
        if (State.Definition.HasComponent("cobCannon")) AdvanceCobCannonVisualTick();
        if (State.Definition.HasComponent("imitater")) AdvanceImitaterVisualTick();
        // r59: the REANIM_SLEEPING Z reanim is a non-attached effect updated once per 100 Hz
        // plant update (Reanimation::Update). Drive it from the fixed tick, not render delta;
        // speed is the shared-RNG rolled 6..8 fps and the start frame is the rolled 0..0.9 time.
        if (_sleepPlayer is not null && GodotObject.IsInstanceValid(_sleepPlayer) &&
            State.Sleeping && State.IsAlive && !State.IsPreview)
            _sleepPlayer.Advance(0.01f);
        // r60-layers: the armed mine's attached red light is a Reanimation in the app pool:
        // Reanimation::Update advances it once per 100 Hz tick with the current mFrameCount
        // window (FrameCountOverride). It never auto-advances on render delta.
        if (_glowPlayer is not null && GodotObject.IsInstanceValid(_glowPlayer) &&
            State.IsAlive && !State.IsPreview && State.AiEnabled &&
            State.Definition.FindComponent("proximityMine") is not null &&
            State.State == ProximityMineComponent.StateArmed)
            _glowPlayer.Advance(0.01f);
        // Plant::UpdateReanim 0x463920 calls Reanimation::Update 0x471BC0 exactly once at the
        // end of every plant tick. State clips (Chomper anim_bite/anim_chew/anim_swallow) are
        // seek/advance-driven on this 100Hz clock, not on render delta, so 30/60/144 FPS and
        // headless Tick probes all see identical frames and loopCount/completion ticks.
        // While the shooter animation owns the body (State.ShotActive), Actor.SyncVisualFrame
        // seeks it deterministically; do not also auto-advance the state-animation cursor.
        if (_stateAnimationActive && !State.ShotActive && !State.IsPreview && State.AiEnabled && State.IsAlive &&
            Sprite is { Body: { } stateBody } sprite)
        {
            stateBody.Advance(0.01f);
            // Keep the tick-driven shadow multiplier in step with the just-advanced body
            // so a headless Tick and a rendered frame observe the same mAnimTime.
            sprite.ApplyShadowStage(State.State, stateBody.SourceAnimTime);
        }
        // r116 3-2 Squash: one-shot look/jumpup/jumpdown reanim advances once at the end of
        // each 100Hz plant tick (Plant::UpdateReanim), independent of wall/render delta.
        if (_squashVisualState > SquashComponent.StateNotReady && !State.IsPreview && State.AiEnabled &&
            State.IsAlive && Sprite is { Body: { } squashBody } squashSprite)
        {
            squashBody.Advance(0.01f);
            squashSprite.ApplyShadowStage(State.State, squashBody.SourceAnimTime);
        }
        // r144 Cactus: one Reanimation::Update per 100 Hz tick for the tick-driven posture clips
        // (anim_rise / anim_idlehigh / anim_lower). The clip switch tick itself is skipped because
        // original Reanimation::Update runs before Plant::Update; the clip set during that Plant
        // update receives its first Advance on the following tick. The shot clip is seek-driven
        // by Actor.SyncVisualFrame from ShotTick and is never also advanced here.
        if (State.Definition.HasComponent("cactus") && !State.IsPreview && State.AiEnabled && State.IsAlive &&
            Sprite is { Body: { } cactusBody })
        {
            if (_cactusJustSwitched)
            {
                _cactusJustSwitched = false;
            }
            else if (!State.ShotActive && _cactusVisualState is CactusComponent.StateRising
                         or CactusComponent.StateHigh or CactusComponent.StateLowering)
            {
                cactusBody.Advance(0.01f);
                Sprite.ApplyShadowStage(State.State, cactusBody.SourceAnimTime);
            }
        }
        if (_blink is null || State.IsPreview || !State.AiEnabled || !State.IsAlive)
            return;
        // r147 P_28 BLOVER: Reanimation::Update at the end of every Plant::Update advances the
        // tick-driven anim_blow / anim_loop exactly once (AutoAdvance is off for this clip).
        if (State.Definition.HasComponent("coffeeBean") && !State.IsPreview && State.AiEnabled && State.IsAlive &&
            State.State == CoffeeBeanComponent.StateDoingSpecial && Sprite is { Body: { } coffeeBody } &&
            !coffeeBody.AutoAdvance && coffeeBody.IsPlaying)
            coffeeBody.Advance(0.01f);
        if (State.Definition.HasComponent("blover") && !State.IsPreview && State.AiEnabled && State.IsAlive &&
            Sprite is { Body: { } bloverBody } && !bloverBody.AutoAdvance && bloverBody.IsPlaying)
            bloverBody.Advance(0.01f);
        // r57 / R56-A02: ActorSimulation.Step already advanced the simulation-owned blink clock
        // (shared board RNG: countdown decrement, DoBlink pre-roll/override/clip selection, active
        // clip progress, asleep freeze). Presentation only mirrors the Active clip into the
        // attached overlay ReanimPlayer; it never consumes random numbers or advances the clock.
        if (_blink.Active)
        {
            if (_blinkPlayer is null ||
                !string.Equals(_blinkLayerAnimation, _blink.ActiveAnimation, StringComparison.Ordinal))
                StartBlinkLayer(_blink.ActiveAnimation, _blink.ActiveFrames);
            UpdateBlinkLayerPose();
        }
        else if (_blinkPlayer is not null)
        {
            EndBlinkLayer();
        }
    }

    /// <summary>
    /// Plant::DoBlink -> AttachBlinkAnim: a separate reanim instance plays the chosen blink
    /// clip once at 15 fps with the full last frame (anim_blink_twitch 17..21 / twice 23..29 /
    /// thrice 31..41 in Wallnut.json) and is attached to the body's anim_face track. The
    /// overlay is body anim_face current transform * inverse(base pose) — the original
    /// GetAttachmentOverlayMatrix, same contract as the existing Head attachments.
    /// The body keeps its idle clip (0..16) and its CRACKED1/2 image override untouched.
    /// </summary>
    private void StartBlinkLayer(string animation, int frames)
    {
        _ = frames;
        var sprite = Sprite;
        var definition = _blinkDefinition;
        if (sprite is null || sprite.Body is null || sprite.BodyDefinition is not { } bodyDefinition || definition is null)
            return;
        EndBlinkLayer();
        var fps = MathF.Max(0.001f, bodyDefinition.Fps);
        var player = new ReanimPlayer
        {
            Name = "Blink",
            AutoAdvance = false,
            // r60-layers: the blink overlay stays in the row*10 plant slot, below every
            // same-row zombie (row*10+1). r92: like the mine light, it is NOT a top sibling:
            // Reanimation::DrawRenderGroup (Reanimator.cpp:931-955) flushes the host track and
            // then draws the attachment INLINE at the host's attachment track. Mushroom caps
            // / head tracks after anim_face must paint over the eyelid, as in the original.
            ZIndex = 0,
        };
        player.Configure(bodyDefinition, animation, loop: false, speed: definition.RateFps / fps);
        player.AutoAdvance = false;
        sprite.AddChild(player);
        _blinkPlayer = player;
        _blinkLayerAnimation = animation;
        // r118 A-15 Threepeater: each blinkAnimation belongs to one attachment layer and is
        // attached to that head reanim's faceTrack (source anim_face1/2/3). Fall back to the
        // existing body/head host for every other blink definition.
        _blinkInlineLayerIndex = -1;
        var layerIndex = -1;
        if (State.Definition.Reanim is { AttachmentLayers.Count: > 0 } layered)
        {
            for (var i = 0; i < layered.AttachmentLayers.Count && i < sprite.ExtraHeads.Count; i++)
            {
                if (!string.Equals(layered.AttachmentLayers[i].BlinkAnimation, animation,
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                layerIndex = i;
                _blinkAttachTrack = string.IsNullOrWhiteSpace(layered.AttachmentLayers[i].FaceTrack)
                    ? "anim_face"
                    : layered.AttachmentLayers[i].FaceTrack;
                break;
            }
        }
        _blinkInlineLayerIndex = layerIndex;
        // R146 P42 TWIN_SUNFLOWER: source AttachBlinkAnim chooses clip and its host track
        // together (anim_blink -> anim_face; anim_blink2 -> anim_face2). A non-empty per-clip
        // AttachTrack overrides the definition default for this blink instance.
        var chosenClip = definition.Clips.FirstOrDefault(c =>
            string.Equals(c.Animation, animation, StringComparison.OrdinalIgnoreCase));
        if (chosenClip is { AttachTrack.Length: > 0 })
            _blinkAttachTrack = chosenClip.AttachTrack;
        // AttachBlinkAnim targets the body anim_face by default (anim_idle for Sunflower/Lilypad)
        // or the head reanim's anim_face for the pea family. Draw the overlay inline at that
        // host track; the host's ordered leaf layers then place it below every later track.
        var host = _blinkInlineLayerIndex >= 0 && _blinkInlineLayerIndex < sprite.ExtraHeads.Count
            ? sprite.ExtraHeads[_blinkInlineLayerIndex]
            : (_blinkAttachToHead ? sprite.Head : sprite.Body);
        if (host is not null && host.HasTrack(_blinkAttachTrack) && host.AttachInline(player, _blinkAttachTrack))
            _blinkInlineHost = host;
        HideBlinkPrefix(definition.HideTrackPrefix);
        ApplyBlinkFlash(CurrentAdditiveColor());
        UpdateBlinkLayerPose();
    }

    private float CurrentFlashStrength() =>
        State.EatenFlashCountdown > 0 ? Mathf.Clamp(State.EatenFlashCountdown * 3f, 0f, State.IsImitaterCopy ? 128f : 255f) / 255f : 0f;

    private Color CurrentAdditiveColor() =>
        _highlighted
            ? (State.IsImitaterCopy ? ImitaterHighlightAdditiveColor : HighlightAdditiveColor)
            : new Color(CurrentFlashStrength(), CurrentFlashStrength(), CurrentFlashStrength(), 1f);

    private void ApplyBlinkFlash(Color color)
    {
        if (_blinkPlayer is not null && GodotObject.IsInstanceValid(_blinkPlayer))
            _blinkPlayer.SetExtraAdditiveColor(color);
    }

    /// <summary>FULL_LAST_FRAME_AND_HOLD cursor: elapsedTicks * rate / 100 in frames.</summary>
    private void UpdateBlinkLayerPose()
    {
        if (_blink is null || _blinkPlayer is null || !GodotObject.IsInstanceValid(_blinkPlayer) || Sprite?.Body is not { } body)
            return;
        var frames = Math.Max(1f, _blink.ActiveFrames);
        var localFrame = Mathf.Clamp(_blink.ActiveLocalFrame, 0f, frames - 0.0001f);
        _blinkPlayer.SeekFramePosition(localFrame);
        // r58: follow the original AttachBlinkAnim target (data-driven). Default = body, whose
        // anim_face (or anim_idle fallback for one-layer plants such as Sunflower/Lilypad)
        // carries the blink. Pea family = the head reanimation attached at body anim_stem; its
        // anim_face is then mapped through the head layer's already-composed body overlay.
        // Reanimation::GetAttachmentOverlayMatrix (Reanimator.cpp:1000-1038) inverts the host
        // base pose: explicit mFrameBasePose when set, else the CURRENT animation start.
        var host = _blinkInlineLayerIndex >= 0 && _blinkInlineLayerIndex < Sprite.ExtraHeads.Count
            ? Sprite.ExtraHeads[_blinkInlineLayerIndex]
            : (_blinkAttachToHead ? Sprite.Head : body);
        if (host is null || !host.HasTrack(_blinkAttachTrack))
        {
            _blinkPlayer.OverlayTransform = Transform2D.Identity;
            _blinkPlayer.Position = host?.Position ?? Vector2.Zero;
            return;
        }
        // r59: Reanimation::GetTrackBasePoseMatrix (Reanimator.cpp:1000-1012) uses an explicit
        // mFrameBasePose when it is >= 0, otherwise the host's current animation start mFrameStart.
        // Original PlantInitialize only Sun-shroom sets aBodyReanim->mFrameBasePose = 6
        // (GOTY Plant.cpp:372-376; EN 0x45db60 switch tail). That fixed frame is what scales the
        // small blink cel (anim_blink[1..3], sx~0.35) up onto the BIG anim_bigidle[39..50] face;
        // using anim_bigidle's start 39 as the base left it at ~1.0x and misplaced. Potato Mine
        // (-1 -> anim_armed start 20) and pea-family head hosts (-1 -> head idle start) stay on
        // their original current-animation-start base. Data-driven via BlinkDefinition.BasePoseFrame.
        var baseFrame = _blinkDefinition?.BasePoseFrame >= 0
            ? _blinkDefinition.BasePoseFrame
            : host.CurrentAnimation?.StartFrame ?? 0;
        var overlay = host.GetAttachOverlayTransform(_blinkAttachTrack, baseFrame);
        // An inline child is drawn by the host's leaf layers, which already prepend the host's
        // OverlayTransform (host-local space). A standalone (fallback) head child still needs
        // the old composed head overlay. Body inline: host overlay is identity for plants.
        if ((_blinkAttachToHead || _blinkInlineLayerIndex >= 0) && !_blinkPlayer.InlineAttached)
            overlay = host.OverlayTransform * overlay;
        _blinkPlayer.OverlayTransform = overlay;
        // Plant::Draw adds mShakeOffsetX/Y to the body's graphics translation before drawing
        // the body and its attachments (GOTY :4025-4026,4043). Mirror the host node offset
        // (inline drawing follows the host's own node transform; standalone needs Position).
        _blinkPlayer.Position = host.Position;
    }

    private void HideBlinkPrefix(string prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix) || Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } definition)
            return;
        foreach (var track in definition.Tracks)
        {
            if (!track.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            if (body.HiddenTracks.Add(track.Name))
                _blinkHiddenTracks.Add(track.Name);
        }
    }

    /// <summary>Plant::EndBlink: remove the attached blink reanim and restore the hidden eye tracks.</summary>
    private void EndBlinkLayer()
    {
        if (_blinkHiddenTracks.Count > 0 && Sprite?.Body is { } body)
        {
            foreach (var track in _blinkHiddenTracks)
                body.HiddenTracks.Remove(track);
            _blinkHiddenTracks.Clear();
        }
        if (_blinkInlineHost is not null && _blinkPlayer is not null && GodotObject.IsInstanceValid(_blinkInlineHost))
            _blinkInlineHost.DetachInline(_blinkPlayer);
        _blinkInlineHost = null;
        _blinkInlineLayerIndex = -1;
        if (_blinkPlayer is not null)
        {
            if (GodotObject.IsInstanceValid(_blinkPlayer))
            {
                _blinkPlayer.GetParent()?.RemoveChild(_blinkPlayer);
                _blinkPlayer.QueueFree();
            }
            _blinkPlayer = null;
        }
        _blinkLayerAnimation = string.Empty;
    }


    // ------------------------------------------------------------ r59 / R57-A04 sleeping

    private static float BodyNormalizedTime(ReanimPlayer? body)
    {
        if (body?.CurrentAnimation is not { } anim || anim.FrameCount <= 1)
            return 0f;
        return Mathf.Clamp(body.Cursor / (anim.FrameCount - 1f), 0f, 0.999999f);
    }

    /// <summary>
    /// Plant::SetSleeping(true) body part (GOTY Plant.cpp:566-585 / EN FUN_0045e860 lines 1277-1295):
    /// if the body has anim_sleep, StartBlend(20) and switch frames while keeping mAnimTime and
    /// the rolled mAnimRate; otherwise keep the frames and pin mAnimRate to 1.0. EndBlink is
    /// reflected by dropping our overlay when asleep. Presentation only reads simulation state.
    /// </summary>
    private void ApplySleepingVisual()
    {
        var sprite = Sprite;
        if (sprite is null)
            return;
        var sleep = State.Definition.PlantSleep;
        var target = string.IsNullOrWhiteSpace(sleep?.SleepAnimation) ? "anim_sleep" : sleep!.SleepAnimation;
        var baseFps = MathF.Max(0.001f, sprite.BodyDefinition?.Fps ?? 12f);
        var fps = State.BodyAnimationRateFps > 0f ? State.BodyAnimationRateFps : baseFps;
        var speed = fps / baseFps;
        if (!_sleeping)
        {
            _restoreIdleNormalized = -1f;
            // Plant::SetSleeping(true) -> EndBlink(): remove the attached eye overlay now; the
            // countdown itself stays frozen through UpdateBlink's mIsAsleep early return.
            EndBlinkLayer();
            var normalized = BodyNormalizedTime(sprite.Body);
            var switched = sprite.Body is not null &&
                !string.Equals(sprite.Body.CurrentAnimation?.Name, target, StringComparison.OrdinalIgnoreCase);
            if (switched)
                sprite.Body!.StartBlend(20); // SetSleeping: StartBlend(20) then SetFramesForLayer
            var useSleepTrack = sleep is null || sleep.HasSleepTrack;
            if (useSleepTrack && sprite.PlayBody(target, true, speed, force: switched))
            {
                if (sprite.Body is { CurrentAnimation: { } sleepAnim } body && switched)
                    body.SeekFramePosition(normalized * Math.Max(0, sleepAnim.FrameCount - 1));
            }
            else
            {
                // No anim_sleep track: SetSleeping leaves the frames alone and sets mAnimRate=1.0.
                // PlayPlantIdle reads State.BodyAnimationRateFps (1.0 from the data contract).
                PlayPlantIdle();
            }
            _sleeping = true;
        }
        else if (sprite.Body is { } current)
        {
            if (MathF.Abs(current.Speed - speed) > 0.0001f && string.Equals(
                    current.CurrentAnimation?.Name, target, StringComparison.OrdinalIgnoreCase))
                current.Speed = speed;
        }
        ApplySleepReanimation(sleep);
    }

    /// <summary>
    /// Plant::SetSleeping(false) body part: remove the Zzz reanim and StartBlend(20) back to
    /// anim_idle at the preserved mAnimTime. The actual idle body selection runs on the same
    /// frame through PlayPlantIdle/ApplyStateAnimation using State.BodyAnimationRateFps (which
    /// PlantSleepRules may have re-rolled 10..15 when the old rate was below 2).
    /// </summary>
    private void LeaveSleepingVisual()
    {
        var normalized = BodyNormalizedTime(Sprite?.Body);
        EndSleepReanimation();
        _sleeping = false;
        if (State.Definition.PlantSleep is not null && Sprite?.Body is { } body)
        {
            body.StartBlend(20); // SetSleeping(false): StartBlend(20), SetFramesForLayer(anim_idle)
            _restoreIdleNormalized = normalized;
        }
    }

    private void ApplySleepReanimation(PlantSleepDefinition? sleep)
    {
        if (Sprite is null || State.IsPreview || !State.IsAlive || !State.Sleeping ||
            State.SleepAnimationRateFps <= 0f || string.IsNullOrWhiteSpace(sleep?.SleepReanim))
        {
            EndSleepReanimation();
            return;
        }
        if (_sleepPlayer is null)
        {
            if (_sleepReanimUnavailable)
                return;
            ReanimDefinition? definition = null;
            try
            {
                definition = Assets?.LoadDefinition(sleep.SleepReanim);
            }
            catch (Exception exception)
            {
                _sleepReanimUnavailable = true;
                GD.PushWarning($"PLANT sleep reanim '{sleep.SleepReanim}' unavailable for {State.ActorId.Value}: {exception.Message}");
                return;
            }
            if (definition is null)
            {
                _sleepReanimUnavailable = true;
                return;
            }
            var animation = string.IsNullOrWhiteSpace(sleep.SleepReanimAnimation) ? "anim_all" : sleep.SleepReanimAnimation;
            if (definition.FindAnimation(animation) is null)
                animation = definition.FirstAnimation?.Name ?? string.Empty;
            if (string.IsNullOrEmpty(animation) || definition.FindAnimation(animation) is null)
            {
                _sleepReanimUnavailable = true;
                return;
            }
            var player = new ReanimPlayer
            {
                Name = "SleepReanimation",
                // r60-layers: original AddReanimation(..., mRenderOrder+2) is still inside
                // the plant's render order. In the row*10 plant / row*10+1 zombie slot model
                // the Zzz overlay stays at relative 0 (plant layer), drawn after Sprite by
                // sibling order; the raw data offset 2 must never become row*10+2.
                ZIndex = 0,
                AutoAdvance = false,
            };
            player.Configure(definition, animation, loop: true,
                speed: State.SleepReanimFrozen ? 0f : State.SleepAnimationRateFps / MathF.Max(0.001f, definition.Fps));
            player.AutoAdvance = false;
            var frames = Math.Max(1, player.CurrentAnimation?.FrameCount ?? 1);
            var start = Mathf.Clamp(State.SleepAnimationStartTime, 0f, 0.999999f);
            player.SeekFramePosition(start * Math.Max(0, frames - 1));
            AddChild(player);
            _sleepPlayer = player;
        }
        var def = _sleepPlayer.Definition;
        if (def is not null)
        {
            // v1.1.0 S19: Board::FreezeEffectsForCutscene sets mAnimRate=0 on every
            // REANIM_SLEEPING during the survival repick cutscene; StartLevel re-rolls 6..8.
            var want = State.SleepReanimFrozen ? 0f : State.SleepAnimationRateFps / MathF.Max(0.001f, def.Fps);
            if (MathF.Abs(_sleepPlayer.Speed - want) > 0.0001f)
                _sleepPlayer.Speed = want;
        }
        // Reanimation::AddReanimation used mRenderOrder+2 at the SetSleeping position. The
        // actor root is at the final logical State.X/Y (which includes Puff/Sun jitter rolled
        // after SetSleeping); the stored absolute origin keeps the Zzz where the source put it.
        _sleepPlayer.Position = new Vector2(State.SleepReanimX - State.X, State.SleepReanimY - State.Y);
    }

    private void EndSleepReanimation()
    {
        if (_sleepPlayer is null)
            return;
        if (GodotObject.IsInstanceValid(_sleepPlayer))
        {
            _sleepPlayer.GetParent()?.RemoveChild(_sleepPlayer);
            _sleepPlayer.QueueFree();
        }
        _sleepPlayer = null;
    }

    /// <summary>Acceptance view: the REANIM_SLEEPING Zzz overlay player (null when awake/unsupported).</summary>
    public ReanimPlayer? SleepReanimation => _sleepPlayer;
    /// <summary>Acceptance view: the body currently shows anim_sleep at the rolled rate.</summary>
    public bool IsSleepingBody => _sleeping;

    /// <summary>Acceptance view: the currently attached blink overlay player, or null when not blinking.</summary>
    public ReanimPlayer? BlinkLayer => _blinkPlayer;
    /// <summary>Acceptance view: the blink scheduler (null for plants without blink data or previews).</summary>
    public PlantBlinkState? BlinkState => _blink;

    /// <summary>
    /// Plant::mHighlighted (Board::UpdateMousePosition -> HighlightPlantsForMouse): true while
    /// this planted plant is the shovel hover target. ApplyVisualState paints the original white
    /// additive immediately, including when the actor is frozen by pause.
    /// </summary>
    public void SetHighlighted(bool highlighted)
    {
        if (_highlighted == highlighted)
            return;
        _highlighted = highlighted;
        if (Sprite is not null && State is not null)
            ApplyVisualState();
    }

    public override void OnShot()
    {
        // v1.1.3 V113-03: COB_CANNON is state-driven. 1051 CobCannonFire (Plant.cpp 4509-4511)
        // starts anim_shooting exactly once (PLAY_ONCE_AND_HOLD @12fps); the projectile launch
        // at mShootingCounter==1 only calls Plant::Fire (3238-3281) and the post-clip
        // transition (3434-3442) waits for loopCount. No Fire/Shot path restarts the body
        // clip. CobCannonComponent still reports the Shot event at launch, so the generic
        // OnShot->PlayShoot fallback (body _visual.Shoot=anim_shooting, force=true, 1.35x)
        // restarted the clip mid-FIRING and made it play twice. Keep the event, skip PlayShoot.
        var isCobCannon = State.GetComponent<CobCannonComponent>() is not null;
        if (!CobCannonRules.MayPlayGenericShotAnimation(isCobCannon, State.Definition.Shoot is not null))
            return;
        if (State.Definition.Shoot is null)
            Sprite?.PlayShoot();
    }

    // The shooter path now seeks anim_shooting to the exact FireFrame; only the
    // legacy/data-only path falls back to restarting the shoot animation on the event.
}

/// <summary>Zombie actor. Walk/eat/death/vault and tongue variant are all state-driven.</summary>
public sealed partial class ZombieActor : Actor
{
    // EN 1.0.0.1051 Zombie::DrawReanim @0x52c23b..0x52c25c: a chilled zombie's
    // normal pass and extra additive pass both use Color(75,75,255,alpha).
    private static readonly Color ChilledTint = new(
        SimCombat.ChilledTintR / 255f, SimCombat.ChilledTintG / 255f, SimCombat.ChilledTintB / 255f, 1f);
    // GOTY Zombie.cpp:76 ZOMBIE_MINDCONTROLLED_COLOR = Color(128,64,192,255); mind control
    // overrides chill for both the normal and additive draw passes (DrawReanim 5706-5718).
    private static readonly Color MindControlledTint = new(128f / 255f, 64f / 255f, 192f / 255f, 1f);
    private int _statusColorMode = -1;
    // Door-arm pose applied through armorAppearance.shield.armPose: 0 = holding (ShowDoorArms(true)),
    // 1 = eating with ordinary arms (ShowDoorArms(false)), -1 = no shield / not managed yet.
    private int _shieldArmPose = -1;
    private bool _shieldArmMissingApplied;
    // r54 charm mirror (DrawReanim 5333-5368): mirrored around the zombie sprite and shifted
    // +90*scale on X when mind-controlled. Base scale is captured from the configured Sprite.
    private bool _charmBaseScaleCaptured;
    private Vector2 _charmBaseScale = Vector2.One;
    // r54 Ice-shroom frozen overlay (DrawIceTrap 6205-6245): icetrap.png behind the body and
    // icetrap2.png in front, 54x30 each, at (46, 92 + bodyY). Sibling nodes of the actor root so
    // they are not flipped/tinted with the body. Toggled from State.IceTrapTicks.
    private Sprite2D? _iceBack;
    private Sprite2D? _iceFront;
    private bool _iceOverlayShown;
    // R164 GOTY Zombie::ShowYuckyFace 4713-4739: while the garlic yuck face runs (counter
    // 70..270) the 10 original face-capable types swap anim_head1 to the grossout head and
    // hide anim_head2/anim_head_jaw/anim_tongue; >270 restores them. State-driven.
    private bool _yuckyFaceImageShown;
    private bool _yuckyHead2WasHidden, _yuckyJawWasHidden, _yuckyTongueWasHidden;
    private bool _yuckyFaceAliasTried;
    // r94: Zombie::DrawDancerReanim (Z_09 only by Dancer data): two actor-root siblings
    // around Sprite, at the same row slot. Deliberately not Sprite children: the source
    // draws these on the unscaled Graphics frame, not the .9 / mirrored body overlay.
    private DancerSpotlightNode? _dancerSpotlightFront;
    private DancerSpotlightNode? _dancerSpotlightBack;
    public DancerSpotlightNode? DancerSpotlightFront => _dancerSpotlightFront;
    public DancerSpotlightNode? DancerSpotlightBack => _dancerSpotlightBack;
    // r40 ash death: one independent Zombie_charred node spawned as a sibling of the dead actor.
    private bool _ashCorpseSpawned;
    private AshCorpseNode? _ashCorpse;
    public AshCorpseNode? AshCorpse => _ashCorpse;
    // R163 Gargantuar/Redeye appearance: one-time bind overrides, persistent body damage stage,
    // and the throw-event permanent hiding of the carried Imp / whiterope.
    private bool _gargInitialApplied;
    private int _gargDamageStage;
    private bool _gargObjectHidden;
    // r116 3-4 TangleKelp attached anim_grab reanimation (child of Sprite so it sinks with
    // the dragged-under body and is hidden by ImmediateBodyRemoval).
    private ReanimPlayer? _tangleKelpGrabPlayer;
    public ReanimPlayer? TangleKelpGrabPlayer => _tangleKelpGrabPlayer;
    // Newspaper phase presentation state (driven by NewspaperComponent.State, never by an actor id).
    private bool _paperMad;
    private bool _paperMadHeadApplied;
    // R50: cargo drawn following its Bungee carrier instead of hidden at its ground cell.
    private bool _bungeeCargoFollowApplied;
    // R52 Bungee aux: rope behind body, paper target at landing, ARMS render group above cargo/plant.
    private BungeeCordNode? _bungeeCordNode;
    private Sprite2D? _bungeeTargetNode;
    private ReanimPlayer? _bungeeArmsPlayer;
    // R58: phase whose clip was last applied (to call StartBlend exactly on phase entry, not per render frame).
    private int _lastBungeeVisualPhase = -1;
    // R60: host 100Hz tick whose Zombie::UpdateReanim end update was already consumed for Bungee.
    private int _lastBungeeBlendHostTick = int.MinValue;
    // R117/R118: body blend host-tick guard for ALL frozen actors (walk StopEating blend20,
    // climb BeginClimb blend20, PLACING blend10, or any other active body blend). Source
    // Reanimation::Update decrements each track's mBlendCounter every 100Hz update even at
    // rate0 (IceTrap/butter frozen); frozen SyncVisualFrame may run many render frames per host
    // tick, so decrement exactly once per new Host.Tick until blend0. Normal placing/walk/climb
    // seek paths stamp the host tick after their own decrement, so the ApplyButterToActor
    // immediate Sync on the same tick does not double-decrement.
    private int _lastBodyBlendHostTick = int.MinValue;
    private static readonly string[] BungeeArmsTracks =
    {
        "Zombie_bungi_rightarm_lower2", "Zombie_bungi_rightarm_hand2",
        "Zombie_bungi_leftarm_lower2", "Zombie_bungi_leftarm_hand2",
    };
    private bool _vaulting;
    // W4 4-1 Z_16: Magnet disarm hide box/handle prefixes once (Plant.cpp 1951-1952).
    private bool _jackBoxHidden;
    // W4 Z_17 BALLOON: the separately-added propeller reanimation (same Zombie_balloon
    // definition, layer "propeller", attached to the body "hat" track; ZombieInitialize 639-642).
    private ReanimPlayer? _balloonPropeller;
    private bool _armDropVisualApplied;
    private bool _headDropVisualApplied;
    private bool _flagDropVisualApplied;
    private bool _vaultPoleDropVisualApplied;
    // r120 original pool ducky-tube appearance (Zombie::LoadPlainZombieReanim 1028-1036):
    // decided once, from the zombie's INITIALIZATION row (mPlantRow[mRow] == PLANTROW_POOL)
    // and never from the live mInPool flag. Source never hides the tube again on leaving
    // water; land-row spawns keep the SetupReanimLayers default (Zombie_duckytube hidden).
    private bool _poolWaterAppearanceActive;
    // r122 unconditional SetupWaterTrack track names (Snorkel / Dolphin Rider water & wake).
    private readonly List<string> _staticWaterTracks = new();
    /// <summary>True when this zombie was initialized on a water row and showed its pool appearance.</summary>
    public bool PoolWaterAppearanceActive => _poolWaterAppearanceActive;
    // r123 original pool-rise seaweed (Zombie::RiseFromGrave pool branch 8217-8246): created
    // once, lazily on the first visual sync after BeginPoolGraveRise armed the state flag.
    private bool _poolRiseParticlesCreated;
    public bool PoolRiseParticlesCreated => _poolRiseParticlesCreated;
    /// <summary>The systems attached to the body reanim (source AttachParticleToTrack).</summary>
    public IReadOnlyList<ReanimTrackParticleAttachment> PoolRiseParticles =>
        Sprite?.Body?.TrackParticles ?? (IReadOnlyList<ReanimTrackParticleAttachment>)Array.Empty<ReanimTrackParticleAttachment>();
    /// <summary>Source draw rule for a track attachment: its host track render group is shown
    /// (not in HiddenTracks). A blank cel does not hide it (mDontDrawIfParentHidden=false).</summary>
    public bool PoolRiseParticleShown(int index) =>
        Sprite?.Body is { } body && index >= 0 && index < body.TrackParticles.Count &&
        !body.HiddenTracks.Contains(body.TrackParticles[index].TrackName);
    // Companion clock hand-off: normal Actor.Tick steps advance the flag in OnSimulationTick.
    // House-entry (LevelScene.UpdateHouseEntryZombie) freezes Bridge.Tick and only updates
    // State.WalkLocalFrame then calls SyncVisualFrame; detecting that gait change here keeps
    // the attached flag waving on the winner zombie without advancing twice in normal ticks.
    private float _lastCompanionGaitFrame = float.NaN;
    private bool _companionAdvancedInVisualSync;
    // ReanimPlayer.PlaySerial of the idle seek we applied. The preview spawn path calls
    // Sprite.PlayBody(request.IdleAnimation, force: true) after Bind; when that (or any
    // other forced replay) resets the body, the next sync restores the chosen variant,
    // its rate and the original random start instead of staying at anim_idle/frame 0.
    private long _idlePlaySerial = -1;
    private readonly List<LimbParticleNode> _limbParticles = new();
    // The original particle system uses its own rand() stream, not the board/wave MT
    // stream. A local deterministic stream keeps limb visuals from shifting wave RNG.
    private readonly Mt19937 _limbRng = new(0x9E3779B9u);

    public IReadOnlyList<LimbParticleNode> LimbParticles => _limbParticles;

    protected override ActorSprite CreateSprite() => new ReanimActorSprite();

    /// <summary>
    /// Manual arm/head particles normally step from this actor's 100 Hz tick. When DieNoLoot
    /// or another immediate removal frees the owner, they must not freeze as orphaned
    /// siblings: hand each still-live manual node to the host tick (the app particle system)
    /// so it finishes its original DurationTicks. Already tick-driven drops are independent.
    /// </summary>
    public override void PrepareForRemoval()
    {
        // R140 attachment smoke must not outlive the owner on the row layer. Release at
        // actual removal for ALL routes even when there are no manual limb particles.
        ReleaseZamboniLowHealthSmokeAttachment();
        ReleaseZamboniSpikeSmokeAttachment();
        ReleaseCatapultLowHealthSmokeAttachment();
        ReleaseDiggerTunnelAttachment();
        if (_limbParticles.Count == 0)
            return;
        foreach (var particle in _limbParticles)
        {
            if (!GodotObject.IsInstanceValid(particle) || particle.IsQueuedForDeletion())
                continue;
            if (particle.Finished)
            {
                if (particle.IsInsideTree())
                    particle.QueueFree();
                continue;
            }
            if (particle.ManualStep && particle.IsInsideTree())
                particle.ContinueAsTickDriven(Host, Host.Tick);
        }
        _limbParticles.Clear();
    }

    protected override void OnBound()
    {
        _poolRiseParticlesCreated = false;
        _statusColorMode = -1;
        _shieldArmPose = -1;
        _shieldArmMissingApplied = false;
        if (Sprite?.Body is not null && State.Definition.ArmorAppearance?.Shield is { } shieldData)
            Sprite.ConfigureShieldGroups(shieldData.ShieldGroupTracks, shieldData.OverShieldGroupTracks);
        _charmBaseScaleCaptured = false;
        _jackBoxHidden = false;
        ResetPogoVisualState();
        _balloonPropeller = null;
        _iceOverlayShown = false;
        _ashCorpseSpawned = false;
        _gargInitialApplied = false; _gargDamageStage = 0; _gargObjectHidden = false;
        ResetWorld3R116VisualState();
        ApplyPoolWaterAppearance();
        _ashCorpse = null;
        _paperMad = false;
        _paperMadHeadApplied = false;
        _limbRng.Seed(unchecked((uint)State.Handle * 2654435761u + (uint)(State.Row + 2) * 97u));
        if (State.IsPreview || !State.AiEnabled)
            ApplyIdleVariant();
        else
        {
            Sprite?.PlayWalk();
            // r139: Dolphin Rider's original Initialize clip is anim_walkdolphin. OnBound's
            // generic PlayWalk would briefly use static anim_walk before the first Sync; run the
            // state-driven gait selection (hard cut, no blend) at bind time instead.
            if (State.Definition.HasComponent("dolphinrider"))
                ApplyVisualState();
            // Dancer moonwalk / backup rise must be visible from the binding frame, not one tick later.
            if (State.Definition.Dancer is not null || State.Definition.BackupDancer is not null)
                ApplyVisualState();
        }
        SetupBossPresentation();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
    }

    /// <summary>
    /// r120 PvZ-Portable Zombie::LoadPlainZombieReanim (1014-1037): called once from
    /// ZombieInitialize for the plain-Zombie reanim family (Z_01 normal, Z_02 cone, Z_03 pail,
    /// Z_04 flag; Z_07 shares the reanim but cannot enter water). When the zombie is created
    /// on a pool row and this is not the cutscene/preview wave (mFromWave !=
    /// ZOMBIE_WAVE_CUTSCENE), ReanimShowPrefix("zombie_duckytube") plus the two
    /// SetupWaterTrack calls. This only shows tracks already present in the SAME Zombie
    /// reanim: no zombie type swap, no stat/behavior change, no RNG draw. The decision is
    /// taken at Bind from the spawn row and kept for the actor's life (the source has no hide
    /// on exit; keyframe ranges only draw the tube in idle/walk/eat/swim/waterdeath frames).
    /// </summary>
    private void ApplyPoolWaterAppearance()
    {
        _poolWaterAppearanceActive = false;
        _staticWaterTracks.Clear();
        if (Sprite is null)
            return;
        // r122 ZombieInitialize SetupWaterTrack calls for Snorkel (Zombie.cpp:493-494) and
        // Dolphin Rider (412-413): unconditional, also for preview/pool deck walking. The
        // water/wake tracks ignore colour override, extra additive and the clip rect.
        if (State.Definition.Reanim?.WaterTracks is { Count: > 0 } waterTracks && Sprite.Body is { } waterBody)
        {
            foreach (var track in waterTracks)
            {
                if (string.IsNullOrWhiteSpace(track))
                    continue;
                _staticWaterTracks.Add(track);
                waterBody.IgnoreColorOverrideTracks.Add(track);
                waterBody.IgnoreExtraAdditiveTracks.Add(track);
                waterBody.SetIgnoreClipRectTrack(track, true);
            }
        }
        if (State.Definition.Reanim?.PoolWaterAppearance is not { } appearance)
            return;
        // r144: Zombie::LoadPlainZombieReanim 1028-1036 has a DUCKY_TUBE type arm
        // (mZombieType == ZOMBIE_DUCKY_TUBE) that shows the same Zombie reanim's ducky
        // prefixes independent of mPlantRow and mFromWave. That arm runs for the cutscene
        // street preview too; ordinary zombie types keep the r120 preview/row gate.
        // v1.0.21 ZomBotany 2: a forced pool-stage ducky preview substituted onto a plant-head
        // actor (Z_27) activates the same ducky appearance for that preview slot only.
        var poolRowOrForcedPreview = State.IsPreview ? State.PreviewPoolWaterAppearance : Host.IsWaterRow(State.Row);
        if (!appearance.AlwaysActive && !poolRowOrForcedPreview)
            return;
        _poolWaterAppearanceActive = true;
        Sprite.ShowTracksWithPrefix(appearance.ShowTrackPrefixes);
        if (Sprite.Body is not { } body)
            return;
        foreach (var track in appearance.IgnoreColorOverrideTracks)
            body.IgnoreColorOverrideTracks.Add(track);
        foreach (var track in appearance.IgnoreExtraAdditiveTracks)
            body.IgnoreExtraAdditiveTracks.Add(track);
        foreach (var track in appearance.IgnoreClipRectTracks)
            body.SetIgnoreClipRectTrack(track, true);
        // r128 USER-REQUESTED DEVIATION: pool-activated (and only those, never preview/land/
        // unactivated) zombies keep the ducky ring on anim_death/anim_death2, where the
        // original reanim has f=-1 for Zombie_duckytube. The ring rides the live body track.
        if (appearance.LandDeathKeep is { Enabled: true } landDeathKeep)
            body.LandDeathKeep = landDeathKeep;
    }

    /// <summary>
    /// r120 original ReanimIgnoreClipRect state while the pool appearance is active. Source:
    /// SetupWaterTrack sets mIgnoreClipRect=true for Zombie_whitewater/whitewater2;
    /// LoadPlainZombieReanim 1031-1033 sets it for Zombie_duckytube/Zombie_outerarm_hand/
    /// Zombie_innerarm3. While PHASE_RISING_FROM_GRAVE RiseFromGrave 8212-8215 clears the
    /// ignore on ducky/whitewater/outerarm_hand/innerarm3 and UpdateZombieRiseFromGrave
    /// 3067-3073 restores it. PlayDeathAnim 9022 clears it for Zombie_duckytube before the
    /// waterdeath clip. DragUnder -> ReanimReenableClipping clears every track's ignore.
    /// </summary>
    private void SyncPoolWaterClipExemptions()
    {
        if (Sprite?.Body is not { } body)
            return;
        var hasPoolAppearance = _poolWaterAppearanceActive && State.Definition.Reanim?.PoolWaterAppearance is not null;
        if (!hasPoolAppearance && _staticWaterTracks.Count == 0)
            return;
        if (State.TangleKelpDraggedUnder)
        {
            // DragUnder -> ReanimReenableClipping clears mIgnoreClipRect on every track (the
            // colour/additive ignores from SetupWaterTrack stay set in the source).
            if (hasPoolAppearance)
                foreach (var track in State.Definition.Reanim!.PoolWaterAppearance!.IgnoreClipRectTracks)
                    body.SetIgnoreClipRectTrack(track, false);
            foreach (var track in _staticWaterTracks)
                body.SetIgnoreClipRectTrack(track, false);
            return;
        }
        foreach (var track in _staticWaterTracks)
            body.SetIgnoreClipRectTrack(track, true);
        if (!hasPoolAppearance)
            return;
        var appearance = State.Definition.Reanim!.PoolWaterAppearance!;
        var rising = State.GraveRising;
        var waterClip = State.Definition.Death?.WaterAnimation ?? string.Empty;
        var waterDeath = State.DeathStarted && waterClip.Length > 0 &&
                         string.Equals(State.DeathAnimation, waterClip, StringComparison.OrdinalIgnoreCase);
        foreach (var track in appearance.IgnoreClipRectTracks)
        {
            var ignore = true;
            if (rising && ContainsTrack(appearance.RiseClippedTracks, track)) ignore = false;
            if (waterDeath && ContainsTrack(appearance.WaterDeathClippedTracks, track)) ignore = false;
            body.SetIgnoreClipRectTrack(track, ignore);
        }
    }

    private static bool ContainsTrack(System.Collections.Generic.List<string> tracks, string name)
    {
        foreach (var t in tracks)
            if (string.Equals(t, name, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    /// <summary>r123 Called by Actor.SyncVisualFrame after every pose/cursor/clip of this frame
    /// is final: lazily create the original seaweed systems once (only when the pool-rise
    /// entry point armed them), then keep their centres at the current track points.</summary>
    protected override void AfterVisualState()
    {
        EnsurePoolRiseParticles();
        if (_poolRiseParticlesCreated)
            Sprite?.Body?.SyncTrackParticlePositions();
    }

    /// <summary>
    /// r123 Zombie::RiseFromGrave pool branch (PvZ-Portable Zombie.cpp:8204-8249): after
    /// StartWalkAnim(0) and the ReanimIgnoreClipRect resets the source adds three
    /// PARTICLE_ZOMBIE_SEAWEED systems, calls OverrideParticleScale on each (mScaleZombie) and
    /// attaches them with AttachParticleToTrack. Nothing here reads a level id or actor id:
    /// the data block reanim.poolRiseAppearance decides particle, scale and the 3 (track, x, y)
    /// pairs, and State.PoolRiseAppearanceArmed is set only by BeginPoolGraveRise (ice-cancel
    /// spawns nothing; ordinary wave / preview / regular pool-row zombies never arm it).
    /// Seeds are a local presentation hash: the original AddPvzpParticle uses the Sexy::Rand
    /// visual stream, never the board Mt19937, so no simulation RNG draw is added here.
    /// Initial centre = the first track point (avoids the source AddPvzpParticle(0,0) interim
    /// before its first AttachmentUpdateAndSetMatrix).</summary>
    private void EnsurePoolRiseParticles()
    {
        if (_poolRiseParticlesCreated || !State.PoolRiseAppearanceArmed)
            return;
        _poolRiseParticlesCreated = true;
        if (Sprite?.Body is not { } body)
            return;
        var appearance = State.Definition.Reanim?.PoolRiseAppearance;
        if (appearance is null || string.IsNullOrWhiteSpace(appearance.Particle) || appearance.Attachments.Count == 0)
            return;
        if (!ParticleCatalog.TryGet(appearance.Particle, out var definition))
        {
            GD.PushWarning($"ZOMBIE pool rise particle system '{appearance.Particle}' missing from ParticleCatalog");
            return;
        }
        for (var i = 0; i < appearance.Attachments.Count; i++)
        {
            var attachment = appearance.Attachments[i];
            if (string.IsNullOrWhiteSpace(attachment.Track) || !body.HasTrack(attachment.Track))
            {
                GD.PushWarning($"ZOMBIE pool rise attachment track '{attachment.Track}' missing in '{body.Definition?.Name}'");
                continue;
            }
            var offset = new Vector2(attachment.X, attachment.Y);
            var anchor = body.GetTrackPointLocal(attachment.Track, offset);
            var seed = unchecked((uint)State.Handle * 2654435761u ^ (uint)(Host.Tick + 1) * 2246822519u ^
                                 (uint)(i + 1) * 3266489917u ^ 0x53454157u);
            var state = new ParticleEffectState(definition, anchor.X, anchor.Y, seed)
            {
                ScaleOverride = appearance.ParticleScale,
            };
            body.AttachParticleToTrack(attachment.Track, offset, state);
        }
    }

    /// <summary>House-entry freezes every non-winner actor. Apply the mGameScene ==
    /// SCENE_ZOMBIES_WON spotlight gate once before their frames stop syncing.</summary>
    public override void SetAnimationsFrozen(bool frozen)
    {
        base.SetAnimationsFrozen(frozen);
        if (frozen)
            ApplyDancerSpotlight();
    }

    /// <summary>r113: keep the sibling ice/spotlight nodes in step with the wave entrance fade even
    /// on the tick it starts, before the next full visual sync runs.</summary>
    protected override void ApplyWaveSpawnFadeToExtraLayers(float alpha)
    {
        if (_dancerSpotlightFront is not null && GodotObject.IsInstanceValid(_dancerSpotlightFront) &&
            _dancerSpotlightBack is not null && GodotObject.IsInstanceValid(_dancerSpotlightBack))
        {
            var front = _dancerSpotlightFront.Modulate;
            var back = _dancerSpotlightBack.Modulate;
            _dancerSpotlightFront.Modulate = new Color(front.R, front.G, front.B, alpha);
            _dancerSpotlightBack.Modulate = new Color(back.R, back.G, back.B, alpha);
        }
        if (_iceBack is not null && GodotObject.IsInstanceValid(_iceBack))
            _iceBack.Modulate = new Color(1f, 1f, 1f, alpha);
        if (_iceFront is not null && GodotObject.IsInstanceValid(_iceFront))
            _iceFront.Modulate = new Color(1f, 1f, 1f, alpha);
    }

    public override void ApplyVisualState()
    {
        if (Sprite is null)
            return;
        // R119: central body blend-step accounting. Any ActorSprite body seek that already
        // consumed this host tick's one source Reanimation::Update blend decrement marks it;
        // stamp the same guard used by the frozen branch so ApplyButterToActor's immediate
        // same-tick Sync cannot decrement a second time. Switched StartBlend snapshots do not
        // mark, so the frozen branch's single decrement supplies their T0 blend step (e.g.
        // Attacking A0 20→19, PLACING 10→9). Covers every body seek path, not only eat/walk.
        Sprite.ResetBodyBlendStepMark();
        ApplyVisualStateCore();
        if (Sprite.ConsumeBodyBlendStepMark())
            _lastBodyBlendHostTick = Host.Tick;
        // R164 v1.0.6: GOTY Reanimation::Update 505-509 decrements every track's mBlendCounter
        // once per 100Hz update even when mAnimRate is 0 (yucky hold). ApplyVisualStateCore's
        // seek paths only step a blend when the seek cursor changes, so during the yucky hold
        // (counter 0..169) the eat-time blend and the counter-70 StopEating→anim_walk blend
        // froze (probe: MaxBlendCounter stayed 20 at counter 70..170). The head image override
        // then used the anim_walk0 pose while the body tracks were still blended from the old
        // eat pose — the reported grossout misalignment / frozen-looking hold state. Drive the
        // source blend decrement here for the held zombie, once per host tick.
        if (State.IsZombie && State.YuckyFace && State.YuckyFaceCounter < 170 &&
            Sprite.Body is { } yuckyBlendBody && yuckyBlendBody.HasActiveBlend &&
            Host.Tick != _lastBodyBlendHostTick)
        {
            _lastBodyBlendHostTick = Host.Tick;
            yuckyBlendBody.StepBlendTick();
            Sprite.MarkBodyBlendStepped();
        }
    }

    /// <summary>W5 M6 Z_23 CATAPULT: state67 anim_shoot PLAY_ONCE_AND_HOLD seeked by the
    /// component's normalized 24fps clock; reloading anim_idle@12; walking uses the last
    /// PlayZombieReanim mOriginalAnimRate: initial on-board anim_walk 5.5fps (ZombieInitialize
    /// / 1051 line405), only after anim_shoot-&gt;reload the walk becomes 6.0fps (1620/1641).
    /// UpdateAnimSpeed (6685 -&gt; ApplyAnimRate 6640) re-applies that state each visual tick and
    /// halves it while chilled; it must not force a constant 6fps. Basketball tracks 1..4 are
    /// hidden as mSummonCounter drops through 4,3,2,1 (source 1600-1615).</summary>
    private void ApplyCatapultVisual()
    {
        if (Sprite is null) return;
        var reanim = State.Definition.Reanim;
        if (reanim is null) { return; }
        // v1.0.7: Zombie::UpdateReanim 5290-5308 + TakeBodyDamage 7877-7896.
        ApplyCatapultDamageStageImages();
        ApplyCatapultPoleOverride();
        UpdateCatapultLowHealthSmoke();
        Sprite.SetDrawOffset(State.CatapultShakeX, State.CatapultShakeY);
        var fps = MathF.Max(0.001f, Sprite.BodyDefinition?.Fps ?? 12f);
        if (State.State == CatapultComponent.StateLaunching)
        {
            Sprite.EndWalkSeek();
            if (!string.IsNullOrWhiteSpace(reanim.Shoot))
                Sprite.SeekTimedClipAtTime(reanim.Shoot, State.CatapultAnimationTime, 0);
        }
        else
        {
            var reloading = State.State == CatapultComponent.StateReloading || State.IsPreview;
            var anim = reloading ? reanim.BodyIdle : reanim.Walk;
            // mOriginalAnimRate is owned by the Catapult state machine: initial walk 5.5,
            // anim_shoot 24, reload idle 12, after the first shot/reload walk 6.0 (or preview
            // init idle 8.0). UpdateAnimSpeed -> ApplyAnimRate re-applies mOriginalAnimRate and
            // applies the chilled x0.5 factor; it never hard-codes 6.0 for the initial walk.
            var originalRate = State.CatapultOriginalAnimRateFps > 0f
                ? State.CatapultOriginalAnimRateFps
                : (State.IsPreview ? 8f : 5.5f);
            var rate = originalRate * (NightZombieRules.IsMovingAtChilledSpeed(Host, State) ? 0.5f : 1f);
            if (!string.IsNullOrWhiteSpace(anim))
            {
                var speed = rate / fps;
                var current = Sprite.Body?.CurrentAnimation?.Name ?? string.Empty;
                if (!string.Equals(current, anim, StringComparison.OrdinalIgnoreCase))
                    Sprite.PlayBody(anim, true, speed, force: true);
                else if (Sprite.Body is { } body)
                {
                    if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
                    // R163: the common Immobilizied hold sets AutoAdvance=false; unlike a
                    // changed clip, the same-clip fast path above does not call PlayBody and
                    // therefore must restore the auto clock itself when the butter thaws.
                    body.AutoAdvance = true;
                }
            }
        }
        var n = State.CatapultSummonCounter;
        if (n <= 4) Sprite.HideTrack("Zombie_catapult_basketball");
        if (n <= 3) Sprite.HideTrack("Zombie_catapult_basketball2");
        if (n <= 2) Sprite.HideTrack("Zombie_catapult_basketball3");
        if (n <= 1) Sprite.HideTrack("Zombie_catapult_basketball4");
        State.ComponentOwnsWalk = State.State is CatapultComponent.StateLaunching or CatapultComponent.StateReloading;
    }

    private void ApplyVisualStateCore()
    {
        if (Sprite is null)
            return;
        ApplyGargantuarAppearance();
        // W5 Z_21 HEIGHT_GETTING_BUNGEE_DROPPED (R50): own Draw returns, but the carrier's
        // DrawBungeeReanim draws the cargo from the same reanim with mTransY -= carrier.mAltitude.
        // Reuse the dropped actor's configured ActorSprite (keeps cone/etc hidden tracks), set
        // idle loop rate0 per Zombie.cpp 1166, and follow carrier altitude/X-Y relation.
        if (State.BungeeDropImmune)
        {
            var carrier = State.BungeeCarrierHandle != 0 ? Host.FindActor(State.BungeeCarrierHandle) : null;
            if (carrier is null || !carrier.IsAlive)
            {
                Sprite.Visible = false;
                return;
            }
            Sprite.Visible = true;
            Sprite.SetAltitude(carrier.Altitude);
            Sprite.SetDrawOffset(0f, carrier.Y - State.Y);
            // R52 VIS-05: carrier normal body z, cargo z+1, carrier ARMS overlay child z+2.
            ZIndex = ActorRenderOrderRules.BattleZIndex(carrier) + 1;
            _bungeeCargoFollowApplied = true;
            Sprite.SeekSnorkelBodyFrame("anim_idle", 0f, 0f, true, false);
            return;
        }
        if (_bungeeCargoFollowApplied)
        {
            _bungeeCargoFollowApplied = false;
            Sprite.SetDrawOffset(0f, 0f);
        }
        // R163: vanilla ApplyButter does NOT exclude CATAPULT, so this early visual branch must
        // yield to the common IsImmobilizied hold below. Otherwise PlayBody(anim_walk) kept
        // AutoAdvance=true and the buttered catapult kept walking/reloading under a patty.
        if (State.IsCatapultZombie && !State.Immobilized && State.Phase is ActorPhase.Walking && State.State is 0 or 67 or 68)
        {
            ApplyCatapultVisual();
            // R162 B07: this branch returned before ApplyChillColor(), so the 25-tick hit flash
            // (JustGotShotCounter) and chill/mind-control tint never reached the catapult
            // zombie (Zombie::DrawReanim applies them to every zombie reanim).
            ApplyChillColor();
            return;
        }
        if (!Sprite.Visible && State.IsAlive && !State.ImmediateBodyRemoval)
            Sprite.Visible = true;
        Sprite.SetAltitude(State.Altitude);
        // r116 3-4: TangleKelp's attached anim_grab player lives on the grabbed zombie.
        if (!State.IsAlive || State.TangleKelpGrabberHandle == 0)
            EndTangleKelpGrabReanim();
        // r90: original DrawReanim only clips during the rising phase itself (not Dying); an actor
        // killed while rising also drops the clip so the death reanim is shown whole.
        // r116: pool waterline (Zombie::GetDrawPos in-pool branch). A normal zombie standing in a
        // water row (CheckForPool: both forward points on a pool square and mX < 680) clips its
        // body at world rowTop+80 (mClipHeight=-7; +7 more while eating -> rowTop+73). Only applies
        // on TerrainKind.Pool via host.Layout.IsWaterRow; the legacy 20 levels return false.
        float? bodyClip = State.IsAlive && State.GraveRising ? State.GraveRiseClipBottomLocal : (float?)null;
        // r116 3-3 Zombie::GetDrawPos 6095-6113 (SNORKEL): l'Snorkel mBodyY=-mAltitude, mClipHeight
        // = CLIP_HEIGHT_OFF; INTO_POOL switches to -10 once animTime>=0.8; in pool
        // clipHeight = -altitude -5 +20 -20*scale (local bottom = 121 - clipHeight, same
        // waterline constant as the 3-1 normal-zombie in-pool formula). Land walking and the
        // post-exit walk (mInPool false) are un-clipped: the generic water-row clip is skipped.
        float drawOffsetX = 0f;
        float drawOffsetY = 0f;
        if (State.Definition.HasComponent("dolphinrider"))
        {
            // r116 3-8 Zombie::GetDrawPos 6028-6093 (DOLPHIN_RIDER): per-phase mClipHeight and
            // mImageOffsetX/Y (never the generic in-pool waterline).
            bodyClip = DolphinWaterlineClip();
            (drawOffsetX, drawOffsetY) = DolphinDrawOffset();
        }
        else if (State.Definition.HasComponent("snorkel"))
        {
            bodyClip = SnorkelWaterlineClip();
        }
        else if (State.IsAlive && State.Definition.Digger is not null &&
                 (State.State is DiggerComponent.StateRising or DiggerComponent.StateRiseWithoutAxe) &&
                 State.StateTimer > 20)
        {
            // Zombie::GetDrawPos 6135-6147: during DIGGER_RISING / DIGGER_RISE_WITHOUT_AXE
            // mBodyY=-mAltitude, and while mPhaseCounter>20 mClipHeight=-mAltitude (else
            // CLIP_HEIGHT_OFF). Body-local visible bottom at scale s: 121-clipHeight at s=1
            // (altitude -120 -> 1) / 120+(1-clipHeight)/s like the shared pool waterline math.
            // Dying drops the clip (same IsAlive gate as GraveRising line 1874).
            var diggerScale = (State.Definition.Reanim?.ScaleY ?? 1f) * State.ZombieScale;
            var diggerClipHeight = -State.Altitude;
            bodyClip = MathF.Abs(diggerScale - 1f) < 1e-6f
                ? 121f - diggerClipHeight
                : 120f + (1f - diggerClipHeight) / diggerScale;
        }
        else if (bodyClip is null && !State.IsPreview && State.Definition.CanGoInPool &&
                 State.InPool && Host.IsWaterRow(State.Row) && (State.IsAlive || State.DeathStarted))
        {
            // r118 GOTY GetDrawPos 6114-6124 only takes the mInPool branch for types that can
            // enter the pool (ZombieTypeCanGoInPool / data canGoInPool). Pole vaulter, newspaper,
            // screen door, football, dancer, backup, Zamboni and bobsled walk over pool rows
            // with mInPool false: no waterline clip in the source.
            // r120: GetDrawPos keeps the mInPool waterline for a zombie dying in the water too
            // (mInPool is unchanged by PlayDeathAnim; anim_waterdeath is clipped at the line).
            // r132: the source mScaleZombie in the in-pool clip formula is the static visual
            // scale times the runtime ZombieScale (.5 in LittleTrouble).
            var staticScale = State.Definition.Reanim?.ScaleY ?? 1f;
            var zombieScale = staticScale * State.ZombieScale;
            // r116 3-4: Zombie::GetDrawPos in-pool branch (6114-6123) includes mAltitude:
            // mBodyY=-mAltitude and mClipHeight=-mAltitude-7+10-10*scale (+7 eating).
            // Altitude is 0 for an ordinary pool zombie; HEIGHT_DRAGGED_UNDER steps it -1 per
            // tick, so the body sinks while the waterline stays fixed in world space.
            var clipHeight = -State.Altitude - 7f + 10f - 10f * zombieScale;
            if (State.Phase == ActorPhase.Attacking)
                clipHeight += 7f;
            // Body-local bottom passed to the shader. The source clip rect is screen-space; the
            // scaled sprite maps local points via total scale s around the pivot-corrected root,
            // so the local line is 120 + (1 - clipHeight)/s for s != 1 (at s=1: 121-clipHeight).
            bodyClip = MathF.Abs(zombieScale - 1f) < 1e-6f ? 121f - clipHeight : 120f + (1f - clipHeight) / zombieScale; // bottom local: 128 at scale 1 (121 while eating)
        }
        // r122 Zombie::UpdateReanim 5310-5327: the Zamboni body overlay origin includes the
        // per-tick ±1 (low health) / easing wheelie-death shake delta; zero for every other type.
        drawOffsetX += State.ZamboniShakeX;
        drawOffsetY += State.ZamboniShakeY;
        drawOffsetX += State.CatapultShakeX;
        drawOffsetY += State.CatapultShakeY;
        Sprite.SetDrawOffset(drawOffsetX, drawOffsetY);
        Sprite.SetGraveRiseClip(bodyClip);
        SyncPoolWaterClipExemptions();
        // HEIGHT_DRAGGED_UNDER: HasShadow() 9332-9335 returns false.
        if (State.TangleKelpDraggedUnder)
            Sprite.SetShadowVisible(false);
        UpdateTangleKelpGrabReanim(bodyClip);
        ApplyMindControlPose();
        ApplyDancerSpotlight();
        ApplyChillColor();
        SyncZomBotanyAppearance();
        ApplyShieldArmPose();
        ApplyIceTrapOverlay();
        ApplyYuckyFaceImage();
        // Zombie::ApplyBurn charred branch: the zombie itself is gone on the kill tick
        // (DieWithLoot). Never fall into PlayDeath()/anim_death; hide the body and start the
        // independent one-shot Zombie_charred corpse (rate from the simulation's 0.9..1.1 roll).
        if (State.AshDeathStarted)
        {
            // R140 source ApplyBurn 8691: burning detaches/kills attached smoke immediately.
            ReleaseZamboniLowHealthSmokeAttachment();
            ReleaseZamboniSpikeSmokeAttachment();
            ReleaseCatapultLowHealthSmokeAttachment();
            ApplyAshDeath();
            return;
        }
        // Zombie::PlayDeathAnim (local 0x533240): DoesntLeaveBody + non-Boss/non-Garg calls
        // DieNoLoot before StopEating, anim_death, or any drop. DieNoLoot removes the body,
        // mower overlay and special heads from the reanimation pool; no visual fallback may
        // run after that. Previously this fell through to PlayDeath and the DropHead state
        // spawned a manual LimbParticleNode whose owner was freed in the same bridge tick.
        if (State.ImmediateBodyRemoval)
        {
            Sprite.Visible = false;
            Sprite.SetShadowVisible(false);
            return;
        }

        // The simulation sets these state flags; the actual particle must be spawned from
        // the current reanim track pose, so it happens on the next visual sync. Reading the
        // state (rather than only the scene event) also keeps preview/headless paths exact.
        // Normal damage thresholds drop Arm then Head (UpdateDamageStates); UpdateMowered
        // calls DropHead then DropArm at the end of the mower squash.
        // FLAG_ZOMBIE DropFlag fires from DropHead (same tick as head loss) and at the
        // start of MowDown (before the squash overlay); after it the companion flag is gone
        // and the normal inner-arm tracks are restored.
        if (State.FlagDropped && !_flagDropVisualApplied)
        {
            _flagDropVisualApplied = true;
            ApplyFlagDrop();
        }

        AdvanceCompanionOnExternalGait();

        // Zombie::MowDown calls DropPole immediately when the squash starts (before the
        // overlay); pole tracks are otherwise naturally absent in anim_walk after landing.
        if (State.MowerSquashStarted && State.VaultPoleDropped && !_vaultPoleDropVisualApplied &&
            State.Definition.Vault is { DropPoleHidePrefixes.Count: > 0 } vaultDrop)
        {
            _vaultPoleDropVisualApplied = true;
            Sprite.HideTracksWithPrefixLocked(vaultDrop.DropPoleHidePrefixes);
        }

        if (State.MowerSquashStarted)
        {
            if (State.HeadDropped && !_headDropVisualApplied)
            {
                _headDropVisualApplied = true;
                ApplyHeadDrop(State.HeadDropParticleRequested);
            }
            if (State.ArmDropped && !_armDropVisualApplied)
            {
                _armDropVisualApplied = true;
                ApplyArmDrop(State.ArmDropParticleRequested);
            }
        }
        else
        {
            if (State.ArmDropped && !_armDropVisualApplied)
            {
                _armDropVisualApplied = true;
                ApplyArmDrop(State.ArmDropParticleRequested);
            }
            if (State.HeadDropped && !_headDropVisualApplied)
            {
                _headDropVisualApplied = true;
                ApplyHeadDrop(State.HeadDropParticleRequested);
            }
        }

        // PHASE_ZOMBIE_BURNED: SetAnimRate(0) on body/special head; do not re-select a clip
        // or call the Dancer armraise/Gait-driven branches while the 300-tick burn runs.
        // Colors/pose/ice overlay and limb drops were already updated above.
        if (State.IsBurnedPhase)
        {
            HoldBurnedBody();
            return;
        }

        // R52 W5 Z_21: off-board street previews run PHASE_BUNGEE_CUTSCENE (anim_drop loop,
        // altitude curve from the 100 Hz BungeeComponent.TickPreview). Must come BEFORE the
        // generic preview idle return, which used to keep them on anim_idle forever.
        if (State.Definition.HasComponent("bungee") && ApplyBungeeVisual()) return;

        if (State.IsPreview || !State.AiEnabled)
        {
            // W4 Z_19: ZombieInitialize POGO runs for previews too: anim_pogo PLAY_ONCE_AND_HOLD
            // at 40fps with mAnimTime=1.0 (held last frame; almanac comment).
            if (State.Definition.Pogo is { } pogoPreview && ApplyPogoVisual(pogoPreview)) return;
            ApplyIdleVariant();
            return;
        }

        // r116 3-7 Z_13 ZOMBONI DAMAGE_SPIKE death (ZamboniDeath 6505-6532): stays
        // PHASE_ZOMBIE_DYING for 280 ticks playing anim_wheelie1/anim_wheelie2, not anim_death.
        if (State.Definition.HasComponent("zamboni") && State.ZamboniSpikeDeathActive)
        {
            ApplyZamboniSpikeDeathVisual();
            return;
        }
        // v1.0.7 Z_23 CATAPULT DAMAGE_SPIKE death: anim_bounce@12fps, no anim_death/fade.
        if (State.IsCatapultZombie && State.CatapultSpikeDeathActive)
        {
            ApplyCatapultSpikeDeathVisual();
            return;
        }

        if (State.Phase is ActorPhase.Dying or ActorPhase.Dead)
        {
            Sprite.EndWalkSeek();
            if (State.MowerSquashStarted && State.Definition.MowerSquash is { } mowerSquash)
            {
                // Zombie::MowDown → PHASE_ZOMBIE_MOWERED: the body is tipped back and
                // flattened by the LawnMoweredZombie locator overlay. Never combined with
                // anim_death / corpse fade. The overlay is non-attachment: EffectSystem::Update
                // + Zombie::UpdateReanim update it twice per tick (2 calls/tick); T+1..T+50 =
                // 100 calls, the 101st at the start of T+51 sets loopCount=1 and the same
                // tick's UpdateMowered drops MOWERED head/arm and DieWithLoot removes the actor.
                Sprite.SetDeathAlpha(1f);
                Sprite.SeekMowerSquashFrame(mowerSquash, State.MowerSquashFrame, State.WalkLocalFrame);
                return;
            }
            if (State.Definition.Death is not null && State.DeathStarted)
            {
                // PLAY_ONCE_AND_HOLD, driven by the 100 Hz DeathTicks cursor: the same
                // source frame at 30/60/144 render FPS. DeathRateFps sets mAnimRate and
                // SeekDeathFrame does the 20-tick eating -> death StartBlend transition.
                // R130 R28-VIS-01: source DropShield→DetachShield→StartWalkAnim(0) first
                // hard-cut the BODY to ordinary anim_walk frame0; PlayDeathAnim's StartBlend20
                // then snapshot that new walk0 pose. Do this before SeekDeathFrame's StartBlend20.
                if (State.DeathWalkPreludePending) ConsumeDeathWalkPrelude();
                Sprite.SeekDeathFrame(State.DeathAnimation, State.DeathAnimationFrame, State.DeathRateFps,
                    State.DeathAnimTime);
                Sprite.SetDeathAlpha(State.CorpseAlpha);
            }
            else
            {
                Sprite.PlayDeath();
            }
            return;
        }

        // r118 Ice-shroom freeze: GOTY Zombie::IsImmobilizied() (mIceTrapCounter > 0) skips
        // UpdateActions (no clip selection runs: the dancer/backup never switch between
        // anim_walk and anim_armraise, Snorkel/Dolphin/Zamboni/Bobsled state machines never
        // advance) and Animate() returns before mAnimCounter++. UpdateAnimSpeed sets the body
        // reanim rate to 0, so mAnimTime stays where it was frozen. Hold the current body clip
        // and cursor: auto-advanced clips (dancer/backup armraise, anim_drive, anim_push and
        // the crashing bobsled's anim_walk) switch to manual hold so _Process cannot advance
        // them. Tint, ice overlay, spotlight, waterline clip and altitude above keep updating
        // from the frozen state exactly as Zombie::DrawReanim / Draw still run every tick.
        // R120 R15-DATA-01: shieldDepleted during LADDER eating must present source DetachShield
        // immediately: PlayZombieReanim("anim_eat", LOOP, 20, 0) = normal eat clip at cursor0 /
        // StartBlend20, even if the same tick's subsequent butter put us in the frozen branch
        // below. Consume the pending restart BEFORE the frozen early-return/hold; this is only a
        // clip seek, not StartWalkAnim (no speed/RNG reroll) and Phase stays Attacking/EatingActive.
        if (State.EatRestartPending && State.Phase == ActorPhase.Attacking)
            ConsumePendingEatRestart();
        // R125 source DetachShield non-eating branch: StartWalkAnim(0) plays the newly
        // selected ordinary walk clip at frame0 immediately even while Immobilized; only the
        // animation rate is zero. The simulation has already set State.WalkAnimation/WalkFrame0
        // and WalkHardCutPending (no extra StartWalkAnim/RNG here). Consume it BEFORE the frozen
        // early return so walking/IceTrap, interrupted PLACING and pre-beat Attacking (!EatingActive)
        // all switch from old anim_ladderwalk/placeladder/laddereat to State.WalkAnimation at
        // cursor0, AutoAdvance=false. R120 eating restart above is unchanged.
        if (State.WalkHardCutPending && State.Definition.Ladder is not null && State.ShieldHealth <= 0 &&
            State.Phase == ActorPhase.Walking && !State.LadderPlacing && !State.EatingActive)
            ConsumePendingDetachWalkRestart();
        if (State.IceTrapTicks > 0 || State.ButteredCounter > 0)
        {
            // W5 M3 Zombie::IsImmobilizied includes mButteredCounter>0; actions/clip
            // selection stop and the pose holds while buttered (UpdateAnimSpeed rate0).
            HoldBodyForIceTrap();
            if (State.IsBossZombie)
            {
                // v1.0.17 D: frozen ticks do not advance boss body/driver mAnimTime, so do not
                // let the render catch-up count them as missed updates after thaw.
                HoldBossAnimationClocks();
                SyncBossDriver(frozen: true);
                // 1051 UpdateBoss 10235 calls UpdateBossFireball BEFORE the ice-trap branch:
                // the ball and its trail keep moving/animating while only the boss body/driver
                // is rate=0. This call was missing from the frozen presentation branch.
                SyncBossBall();
                if (State.IceTrapTicks > 0) RemoveBossSpitParticlesOnIceTrap();
            }
            // R117/R118: source UpdateReanim still runs while Immobilized with anim rate0:
            // mAnimTime does not advance, but Reanimation::Update 505-509 unconditionally
            // decrements every active track blendCounter each 100Hz host tick, regardless
            // of clip/phase. This covers PLACING blend9→…→0, ordinary StopEating walking
            // blend19→…→0, and BeginClimb blend19→…→0 (plus any other active body blend).
            // HoldBody freezes AutoAdvance; drive that blend clock here once per new Host.Tick
            // (never per Sync/render frame). Thaw resumes normal seek without catch-up.
            if (Sprite?.Body is { } frozenBody && Host.Tick != _lastBodyBlendHostTick)
            {
                _lastBodyBlendHostTick = Host.Tick;
                if (frozenBody.HasActiveBlend) { frozenBody.StepBlendTick(); Sprite.MarkBodyBlendStepped(); }
            }
            return;
        }

        // R163 Z_26 boss: source UpdateBoss selects its own action clips/rates (the generic
        // walker has no anim_walk for this reanimation). Runs after the common IceTrap hold.
        if (State.IsBossZombie && ApplyBossVisual()) return;

        // W5 Z_21 BUNGEE: component phase drives anim_drop/anim_grab/anim_raise/anim_idle.
        if (State.Definition.HasComponent("bungee") && ApplyBungeeVisual()) return;

        // W4 Z_19 POGO_ZOMBIE: bouncing (phases 20..28) owns anim_pogo; normal/walking after
        // PogoBreak falls through to the shared walker seek.
        if (State.Definition.Pogo is { } pogoSpec && ApplyPogoVisual(pogoSpec)) return;
        if (State.Definition.HasComponent("imp") && ApplyImpThrownVisual()) return;
        if (State.Definition.HasComponent("gargantuar") && ApplyGargantuarPhaseVisual()) return;

        // W4 Z_17 BALLOON_ZOMBIE: FLYING anim_idle loop at the walk-derived rate; POPPING
        // anim_pop once-hold 24fps blend20; WALKING falls through to the shared walker; BURNED
        // holds the current pose (SetAnimRate(0)) for the simulation's 300-tick counter.
        if (State.Definition.Balloon is { } balloonSpec && ApplyBalloonVisual(balloonSpec)) return;

        // W4 Z_18 DIGGER: TUNNELING/RISING/PAUSE_WITHOUT_AXE/RISE_WITHOUT_AXE/STUNNED clips.
        if (State.Definition.Digger is { } diggerSpec && ApplyDiggerVisual(diggerSpec)) return;

        // W4 4-1 Z_16 JACK_IN_THE_BOX_ZOMBIE POPPING: UpdateZombieJackInTheBox 2042-2047
        // PlayZombieReanim("anim_pop", PLAY_ONCE_AND_HOLD, 20, 28.0f). Play once and hold from
        // the 100 Hz state timer: elapsed=0 on the transition tick, decrementing with
        // StateTimer each tick afterwards. Reuses the shared timed-clip seeker.
        if (State.Definition.JackInTheBox is { } jackSpec && State.State == JackInTheBoxComponent.StatePopping)
        {
            Sprite.EndWalkSeek();
            var popElapsed = Math.Max(0, jackSpec.PopTicks - State.StateTimer);
            if (!Sprite.SeekTimedClipFrame(jackSpec.PopAnimation, popElapsed, jackSpec.PopRateFps,
                    jackSpec.PopBlendTicks))
                Sprite.PlayWalk();
            return;
        }
        // Plant.cpp 1944-1958 Magnet pull (RUNNING only): ReanimShowPrefix hides the box and
        // handle tracks permanently; the zombie continues as PHASE_ZOMBIE_NORMAL with no box.
        if (State.Definition.JackInTheBox is { } disarmedSpec &&
            State.State == JackInTheBoxComponent.StateDisarmed && !_jackBoxHidden)
        {
            _jackBoxHidden = true;
            for (var i = 0; i < disarmedSpec.MagnetHideTrackPrefixes.Count; i++)
                Sprite.HideTracksWithPrefixLocked(new[] { disarmedSpec.MagnetHideTrackPrefixes[i] });
        }

        // r116 3-3 SNORKEL pool clips: IntoPool anim_jumpinpool@16 one-shot, WalkingInPool
        // anim_swim loop (full last frame notion, 7 frames @12), UpToEat anim_uptoeat@24 once,
        // EatingInPool anim_eat loop @20, DownFromEat anim_uptoeat backwards at -24. The
        // SnorkelComponent cursor is the ONLY clock (100 Hz ticks); render FPS only samples.
        if (State.Definition.HasComponent("snorkel") && State.SnorkelPhase != SnorkelPhase.Walking)
        {
            ApplySnorkelPoolVisual(State.Definition.FindComponent("snorkel")!);
            return;
        }

        // r116 3-8 Z_15 DOLPHIN_RIDER component-owned clips (Zombie.cpp 1828/1848/1876):
        // INTO_POOL anim_jumpinpool @16fps once-hold, RIDING anim_ride @12fps loop-full-last,
        // IN_JUMP anim_dolphinjump @10fps once-hold.  Walking/WALKING_IN_POOL/WALKING_WITHOUT are
        // left to the shared walker seek (anim_walkdolphin / anim_swim / anim_walk).
        if (State.Definition.HasComponent("dolphinrider") && ApplyDolphinRiderClipVisual())
            return;

        // r116 3-6 Z_13 ZAMBONI / Z_14 ZOMBIE_BOBSLED_TEAM clip selection (data components).
        if (State.Definition.HasComponent("zamboni") && ApplyZamboniVehicleVisual())
            return;
        if (State.Definition.HasComponent("bobsled") && ApplyBobsledTeamVisual())
            return;

        // Newspaper DropShield phase chain: MADDENING plays anim_gasp PLAY_ONCE_AND_HOLD at
        // 8 fps from the fixed 100 Hz StateTimer cursor; when the gasp completes the
        // simulation enters MAD (State.StopEating, .89.. .91, paperless clips) and the
        // madhead image is applied once to anim_head1.
        if (State.Definition.Newspaper is { } newspaper && State.HasComponent("newspaper"))
        {
            if (State.State == NewspaperComponent.StateMaddending)
            {
                Sprite.EndWalkSeek();
                var gaspElapsed = Math.Max(0, newspaper.GaspTicks - State.StateTimer);
                Sprite.SeekTimedClipFrame(newspaper.GaspAnimation, gaspElapsed,
                    newspaper.GaspRateFps, newspaper.GaspBlendTicks);
                return;
            }
            _paperMad = State.State == NewspaperComponent.StateMad;
            if (_paperMad && !_paperMadHeadApplied &&
                !string.IsNullOrWhiteSpace(newspaper.MadHeadImageSymbol))
            {
                _paperMadHeadApplied = true;
                var headTrack = string.IsNullOrWhiteSpace(newspaper.MadHeadTrack)
                    ? State.Definition.Reanim?.PaperMadHeadTrack ?? "anim_head1"
                    : newspaper.MadHeadTrack;
                Sprite.SetTrackImageOverride(headTrack, newspaper.MadHeadImageSymbol);
            }
        }

        // r139: a Dolphin hard-cut is only for its walk-gait hand-off. If the same tick enters
        // Attacking before a visual sync (landing on a plant), do not let that pending flag
        // survive the meal: StopEating's StartWalkAnim(20) must keep its 20-tick blend.
        if (State.Phase != ActorPhase.Walking)
            State.WalkHardCutPending = false;

        // W5 M3 Zombie.cpp 4074-4109 PHASE_LADDER_PLACING: PlayZombieReanim(
        // anim_placeladder, PLAY_ONCE_AND_HOLD, blend10,24fps), 12f=50t from the
        // per-tick countdown. After AddALadder the flag clears and normal walking resumes.
        if (State.LadderPlacing && State.Definition.Ladder is { } ladderVisual)
        {
            Sprite.EndWalkSeek();
            // R114/R115/R116: seek anim_placeladder from the source float32 mAnimTime clock
            // (already advanced by the same-tick UpdateReanim on the transition tick). Warm rate
            // 24 gives .22/tick; ChilledTicks>0 source ApplyAnimRate halves to 12 gives .11/tick;
            // mAnimTime clamps to 1 on float32 mLoopCount and holds the final frame. This clock
            // advances even after HeadDropped while the placement completion state is frozen.
            if (!Sprite.SeekTimedClipAtTime(ladderVisual.PlaceAnimation, State.LadderPlacingAnimTime, 10))
                Sprite.PlayBody(ladderVisual.PlaceAnimation, false, 1f, true);
            _lastBodyBlendHostTick = Host.Tick; // R117: freeze at this same host tick must not decrement again
            return;
        }

        // v1.0.21 ZomBotany plant-head visuals (cracked Wallnut/Tallnut head, Pea/Gatling shoot
        // clips, detached Squash head jump). Returns true while the detached Squash head owns
        // the body clip (anim_idle loop @12fps, walker blocked).
        if (State.Definition.ZomBotany is { } zomBotanySpec && ApplyZomBotanyVisual(zomBotanySpec))
            return;

        switch (State.Phase)
        {
            case ActorPhase.Attacking:
            {
                Sprite.EndWalkSeek();
                // Zombie::UpdateAnimSpeed 0x52F050 -> 0x52EFF0 multiplies the eating
                // mAnimRate (36f or 20f) by the walker's data-driven chilled factor 0.5.
                // BOTH newspaper clips use the same 100Hz cursor: StartEating plays anim_eat
                // for a reading newspaper but anim_eat_nopaper for PHASE_NEWSPAPER_MAD
                // (GOTY Zombie.cpp:6736-6739), and UpdateAnimSpeed still gives type 5 the
                // ordinary 36fps eating rate (6670-6681). Both clips have 24 frames, so the
                // normalized step is 36*0.01/24 warm and 18*0.01/24 chilled; timed chew
                // events stay at .14/.68 => ticks 10 and 46. Only the clip name differs.
                var eatScale = State.GetComponent<WalkerComponent>()?.EatAnimationRateScale(NightZombieRules.IsMovingAtChilledSpeed(Host, State)) ?? 1f;
                // Zombie::UpdateAnimSpeed 0x52F050: eating uses 36fps (3x the clip's stored
                // 12fps) warm and 18fps chilled. The walker advances normalized mAnimTime on
                // the fixed 100Hz tick; render FPS only samples that cursor. Walkers without
                // an eatFrameCount (or a missing paperless clip) use auto-advance at the same
                // absolute scaled speed.
                var eatRate = State.Definition.EatAnimationRateFps * eatScale;
                var fps = Sprite.BodyDefinition?.Fps ?? 12f;
                var eatSpeed = eatRate / Mathf.Max(0.001f, fps);
                var paperlessClip = State.Definition.Reanim?.PaperEatNoPaper;
                // R106 Zombie::StartEating 6722-6751: PHASE_LADDER_CARRYING plays the
                // dedicated anim_laddereat clip (24f), not anim_eat. Once placed/detached the
                // carrying flag clears and the ordinary eat clip resumes.
                var ladderEatClip = State.LadderCarrying && State.Definition.Ladder is { } ladderEatSpec
                    ? ladderEatSpec.CarryEatAnimation : null;
                var eatClipOverride = !string.IsNullOrWhiteSpace(ladderEatClip)
                    ? ladderEatClip : (_paperMad ? paperlessClip : null);
                var hasCursor = State.Definition.Reanim is { EatFrameCount: > 0 } ||
                                !string.IsNullOrWhiteSpace(ladderEatClip);
                var canSeek = hasCursor && (!_paperMad || !string.IsNullOrWhiteSpace(paperlessClip) || !string.IsNullOrWhiteSpace(ladderEatClip));
                if (!canSeek || !Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed, eatClipOverride))
                {
                    if (_paperMad)
                        Sprite.PlayEatNoPaper(eatScale);
                    else
                        Sprite.PlayEat(eatSpeed);
                }
                break;
            }
            case ActorPhase.Vaulting:
                Sprite.EndWalkSeek();
                _vaulting = true;
                if (State.Definition.Vault is { } vaultSpec)
                {
                    if (!Sprite.SeekVaultJumpFrame(vaultSpec.JumpAnimation, State.VaultElapsedTicks,
                            vaultSpec.JumpRateFps, vaultSpec.JumpBlendTicks))
                        Sprite.PlayWalk();
                }
                else if (!Sprite.PlayBody("anim_jump", false, force: true))
                    Sprite.PlayWalk();

                break;
            default:
                // Jump start uses StartBlend(20) (PlayZombieReanim(...,20,24)); landing calls
                // StartWalkAnim(0), so the jump->walk switch must not blend.
                var walkBlend = _vaulting || State.WalkHardCutPending ? 0 : 20;
                // The state transition asked for the source's hard cut (PlayZombieReanim blend 0
                // or StartWalkAnim(0), e.g. every Dolphin Rider gait hand-off); consume it once.
                State.WalkHardCutPending = false;
                _vaulting = false;
                // Dancer: anim_point snapping / hold is seek-driven from the 100 Hz StateTimer.
                // After it, the global dance rhythm alternates walking (frames 0..11) and
                // anim_armraise at 18 fps (frames 12..22, no movement).
                if (State.Definition.Dancer is { } dancerSpec && State.HasComponent("dancer"))
                {
                    if (State.State is DancerComponent.StateSnapping or DancerComponent.StateSnappingRetry
                        or DancerComponent.StateHold)
                    {
                        Sprite.EndWalkSeek();
                        var snapElapsed = State.State == DancerComponent.StateHold
                            ? dancerSpec.SnapTicks
                            : Math.Max(0, dancerSpec.SnapTicks - State.StateTimer);
                        Sprite.SeekTimedClipFrame(dancerSpec.SnapAnimation, snapElapsed,
                            dancerSpec.SnapRateFps, dancerSpec.SnapBlendTicks);
                        break;
                    }
                    if (State.State == DancerComponent.StateDancingIn)
                        walkBlend = 0; // PlayZombieReanim(anim_moonwalk, LOOP, blend 0, ...)
                    else if (State.State == DancerComponent.StateDancingLeft &&
                             NightZombieRules.DanceBlocksWalk(Host.Tick, dancerSpec.DanceFrameTicks,
                                 dancerSpec.DanceFrameCount, dancerSpec.DanceWalkLastFrame))
                    {
                        Sprite.EndWalkSeek();
                        var dancerFps = Sprite.BodyDefinition?.Fps ?? 12f;
                        // UpdateAnimSpeed: ZombieNotWalking() -> ApplyAnimRate(mOriginalAnimRate),
                        // and ApplyAnimRate halves that rate while IsMovingAtChilledSpeed() (the
                        // whole troupe is chilled when any linked member is chilled).
                        var dancerChill = NightZombieRules.IsMovingAtChilledSpeed(Host, State) ? 0.5f : 1f;
                        Sprite.PlayBody(dancerSpec.RaiseAnimation, true,
                            dancerSpec.RaiseRateFps * dancerChill / Mathf.Max(0.001f, dancerFps));
                        break;
                    }
                }
                // Backup dancer: static anim_walk at rate 0 while rising; then the same global
                // rhythm (armraise 18 fps, no walking).
                if (State.Definition.BackupDancer is { } backupSpec && State.HasComponent("backupDancer"))
                {
                    if (State.State == BackupDancerComponent.StateRising)
                    {
                        Sprite.EndWalkSeek();
                        Sprite.PlayBody(State.Definition.Walk?.Animation ?? "anim_walk", true, 0f);
                        break;
                    }
                    if (State.State == BackupDancerComponent.StateDancingLeft &&
                        NightZombieRules.DanceBlocksWalk(Host.Tick, backupSpec.DanceFrameTicks,
                            backupSpec.DanceFrameCount, backupSpec.DanceWalkLastFrame))
                    {
                        Sprite.EndWalkSeek();
                        var backupFps = Sprite.BodyDefinition?.Fps ?? 12f;
                        // ApplyAnimRate halves the armraise mAnimRate while the troupe is chilled.
                        var backupChill = NightZombieRules.IsMovingAtChilledSpeed(Host, State) ? 0.5f : 1f;
                        Sprite.PlayBody(backupSpec.RaiseAnimation, true,
                            backupSpec.RaiseRateFps * backupChill / Mathf.Max(0.001f, backupFps));
                        break;
                    }
                }
                if (State.GaitDriven && State.ActiveWalk is not null)
                {
                    var visualWalk = _paperMad &&
                                     !string.IsNullOrWhiteSpace(State.Definition.Reanim?.PaperWalkNoPaper)
                        ? State.Definition.Reanim!.PaperWalkNoPaper!
                        : State.WalkAnimation;
                    Sprite.SeekWalkFrame(visualWalk, State.WalkLocalFrame, walkBlend, State.ClearWalkBlendPending);
                    State.ClearWalkBlendPending = false; // one-shot for the fake pre-beat pose return only
                    State.DeathWalkPreludePending = false; // R131: alive normal walk presentation already hard-cut/presented State.WalkAnimation
                    // R164 v1.0.6: during the yucky hold the walk cursor stays at frame 0, so the
                    // seek above does not change the cursor and SeekWalkFrame never consumes the
                    // source per-tick blend decrement. Original Reanimation::Update 505-509
                    // decrements mBlendCounter every 100Hz update regardless of mAnimRate 0:
                    // without this the cnt70 StopEating→anim_walk blend20 froze at 20 until
                    // cnt171 (probe baseline: MaxBlendCounter 20 at cnt70/120/170), leaving the
                    // body stuck in the old eat-pose blend while the grossout head used the
                    // anim_walk0 transform. If this tick's seek really consumed a blend step,
                    // the mark is set and we must not consume a second one.
                    var walkBlendStepped = Sprite.ConsumeBodyBlendStepMark();
                    if (!walkBlendStepped && State.IsZombie && State.YuckyFace && State.YuckyFaceCounter < 170 &&
                        Sprite.Body is { } heldWalkBody && heldWalkBody.HasActiveBlend)
                    {
                        heldWalkBody.StepBlendTick();
                        Sprite.MarkBodyBlendStepped();
                    }
                    _lastBodyBlendHostTick = Host.Tick; // R118: normal walk/climb seek already consumed this tick's blend decrement; a same-tick ApplyButter Sync must not double-decrement
                    break;
                }
                Sprite.EndWalkSeek();
                if (_paperMad)
                    Sprite.PlayWalkNoPaper();
                else if (!Sprite.PlayWalk() && State.IsBossZombie && Sprite.Body is { } bossBody)
                {
                    // R163 forced-butter boss thaw: Boss has no walker clip (PlayWalk false);
                    // its idle auto clock was stopped by HoldBodyForIceTrap. Resume it here.
                    bossBody.AutoAdvance = true;
                }
                break;
        }
    }

    /// <summary>R163 Gargantuar/Redeye data-driven appearance (Zombie.cpp 431-455, 7900-7920,
    /// 8782-8785). Initial: REDEYE anim_head1 override + held prop variant from Initialize.
    /// Body damage stages persist their image overrides as the health crosses &lt;2/3 and &lt;1/3.
    /// HasObject=false after throw permanently hides Zombie_imp* and whiterope.</summary>
    private void ApplyGargantuarAppearance()
    {
        if (Sprite?.Body is null || State.Definition.GargantuarAppearance is not { } spec) return;
        if (!_gargInitialApplied)
        {
            _gargInitialApplied = true; _gargDamageStage = 0; _gargObjectHidden = false;
            ApplyGargantuarOverrides(spec.InitialImageOverrides);
            var held = State.GargantuarPoleVariant;
            if (held >= 0 && held < spec.HeldVariants.Count)
            {
                var variant = spec.HeldVariants[held];
                RegisterGargantuarImage(variant.ImageSymbol, variant.ImageFile);
                Sprite.SetTrackImageOverride(spec.HeldObjectTrack, variant.ImageSymbol);
            }
        }
        var stage = State.Health < State.MaxHealth / 3 ? 2 : State.Health < State.MaxHealth * 2 / 3 ? 1 : 0;
        if (stage > _gargDamageStage)
        {
            foreach (var damageStage in spec.DamageStages)
                if (damageStage.DamageIndex > _gargDamageStage && damageStage.DamageIndex <= stage)
                    ApplyGargantuarOverrides(damageStage.Overrides);
            _gargDamageStage = stage;
        }
        if (!State.HasObject && !_gargObjectHidden)
        {
            _gargObjectHidden = true;
            Sprite.HideTracksWithPrefixLocked(spec.ThrowHideTrackPrefixes);
            Sprite.HideTracksWithPrefixLocked(spec.ThrowHideTracks);
        }
    }

    private void ApplyGargantuarOverrides(System.Collections.Generic.List<GargantuarImageOverrideDefinition> overrides)
    {
        foreach (var o in overrides)
        {
            if (string.IsNullOrWhiteSpace(o.Track) || string.IsNullOrWhiteSpace(o.ImageSymbol)) continue;
            RegisterGargantuarImage(o.ImageSymbol, o.ImageFile);
            Sprite?.SetTrackImageOverride(o.Track, o.ImageSymbol);
        }
    }

    private void RegisterGargantuarImage(string symbol, string file)
    {
        if (Sprite?.BodyDefinition is null || string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(symbol)) return;
        Assets.RegisterImageAlias(Sprite.BodyDefinition, symbol, file);
    }

    /// <summary>R163 Imp Z_25 thrown flight (Zombie.cpp 2213-2214 / 2295-2318): anim_thrown
    /// PLAY_ONCE_AND_HOLD at 18 fps while State 71, anim_land once-and-hold while State 72,
    /// then the ordinary walking gait takes over again at State 0.</summary>
    /// <summary>R163 Gargantuar/Redeye phase clips (Zombie.cpp 2085-2291): State 69
    /// anim_throw PLAY_ONCE_AND_HOLD blend20 @24fps; State 70 anim_smash PLAY_ONCE_AND_HOLD
    /// blend20 @16fps, both seeking the component's normalized 100 Hz cursor.</summary>
    private bool ApplyGargantuarPhaseVisual()
    {
        if (State.State != GargantuarComponent.StateThrowing && State.State != GargantuarComponent.StateSmashing)
            return false;
        if (Sprite?.Body is null) return false;
        Sprite.EndWalkSeek();
        var animation = State.State == GargantuarComponent.StateThrowing ? "anim_throw" : "anim_smash";
        if (!Sprite.SeekTimedClipAtTime(animation, State.GargantuarAnimationTime, 20))
            Sprite.PlayWalk();
        return true;
    }

    private bool ApplyImpThrownVisual()
    {
        if (State.State == ImpComponent.StateThrown)
        {
            Sprite!.EndWalkSeek();
            if (!Sprite.SeekTimedClipFrame("anim_thrown", State.ImpThrownAnimationTicks, 18f, 0))
                Sprite.PlayWalk();
            return true;
        }
        if (State.State == ImpComponent.StateLanding)
        {
            Sprite!.EndWalkSeek();
            if (!Sprite.SeekTimedClipAtTime("anim_land", State.ImpLandingAnimationTime, 0))
                Sprite.PlayWalk();
            return true;
        }
        return false;
    }

    /// <summary>r118: stop the body reanim cursor for the whole Ice-shroom freeze. The cursor
    /// stays on the clip/frame that was displayed when the trap hit; no clip switch happens.
    /// A later thaw runs the ordinary ApplyVisualState branches, which restore seek control
    /// (or PlayBody's AutoAdvance for the dancer armraise clip).</summary>
    /// <summary>
    /// W4 Z_17 BALLOON_ZOMBIE presentation (Zombie.cpp 622-649 / 1647-1664 / 1677-1685 /
    /// 4302-4309 / 8712-8730). State==PHASE_BALLOON_FLYING(73): loop anim_idle at the
    /// mAnimRate computed by StartWalkAnim/UpdateAnimSpeed at Initialize (BalloonFlyingRateFps).
    /// PHASE_BALLOON_POPPING(74): anim_pop 31..58 PLAY_ONCE_AND_HOLD blend20 @24fps, seeked from
    /// StateTimer (PopTicks=117). PHASE_BALLOON_WALKING(75): returns false so the shared walker
    /// seeks anim_walk/_ground (SeekWalkFrame with blend 0 after the pop - WalkHardCutPending).
    /// PHASE_ZOMBIE_BURNED(2): SetAnimRate(0) - hold the current clip/cursor; the propeller
    /// stops spinning. The attached propeller is a separate ReanimPlayer over the same
    /// Zombie_balloon definition, layer 'propeller' (frames 153..154, default 12 fps, LOOP_FULL_LAST),
    /// child of Body, OverlayTransform = body.GetAttachOverlayTransform("hat").
    /// </summary>
    private bool ApplyBalloonVisual(BalloonDefinition spec)
    {
        if (Sprite?.Body is not { } body) return false;
        if (State.State == BalloonComponent.StateWalking)
        {
            if (_balloonPropeller is not null && GodotObject.IsInstanceValid(_balloonPropeller))
                _balloonPropeller.Visible = false;
            return false;
        }
        var baseFps = MathF.Max(0.001f, Sprite.BodyDefinition?.Fps ?? 12f);
        switch (State.State)
        {
            case BalloonComponent.StateFlying:
            {
                Sprite.EndWalkSeek();
                var fps = State.BalloonFlyingRateFps > 0f ? State.BalloonFlyingRateFps : baseFps;
                var speed = fps / baseFps;
                if (!string.Equals(body.CurrentAnimation?.Name, spec.IdleAnimation, StringComparison.OrdinalIgnoreCase) ||
                    body.IsFinished)
                {
                    if (!Sprite.PlayBody(spec.IdleAnimation, true, speed, force: true)) return false;
                    body.SeekFramePosition(0f);
                }
                if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
                body.AutoAdvance = false; // Reanimation::Update once per 100Hz tick in OnSimulationTick
                UpdateBalloonPropeller(body, spec);
                return true;
            }
            case BalloonComponent.StatePopping:
            {
                Sprite.EndWalkSeek();
                var elapsed = Math.Max(0, spec.PopTicks - State.StateTimer);
                if (!Sprite.SeekTimedClipFrame(spec.PopAnimation, elapsed, spec.PopRateFps, spec.PopBlendTicks))
                    Sprite.PlayWalk();
                UpdateBalloonPropeller(body, spec);
                return true;
            }
            case BalloonComponent.StateBurned:
            {
                // ApplyBurn 8712-8724 IsFlying branch: SetAnimRate(0), mPhaseCounter=300. Hold.
                body.AutoAdvance = false;
                if (_balloonPropeller is not null && GodotObject.IsInstanceValid(_balloonPropeller))
                    _balloonPropeller.AutoAdvance = false;
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>ZombieInitialize 639-642: a separately allocated reanimation of the same
    /// definition, SetFramesForLayer("Propeller") (frames 153..154),
    /// REANIM_LOOP_FULL_LAST_FRAME, mAnimRate default 12 fps, attached to the body's "hat"
    /// track. Its overlay transform is the host track delta relative to frame 0 (almanac's
    /// existing Balloon live-layer contract).</summary>
    private void UpdateBalloonPropeller(ReanimPlayer body, BalloonDefinition spec)
    {
        if (_balloonPropeller is null || !GodotObject.IsInstanceValid(_balloonPropeller))
        {
            if (body.Definition is null) return;
            var prop = new ReanimPlayer { Name = "BalloonPropeller", AutoAdvance = false };
            body.AddChild(prop);
            prop.Configure(body.Definition, body.CurrentAnimation?.Name ?? "anim_idle", true, 1f);
            if (!prop.PlayLayer(spec.PropellerTrack, true, 1f))
            {
                prop.QueueFree();
                return;
            }
            prop.FullLastFrameLoop = true;
            prop.AutoAdvance = false;
            _balloonPropeller = prop;
        }
        if (_balloonPropeller.Definition is { } definition)
            _balloonPropeller.Speed = spec.PropellerRateFps / MathF.Max(0.001f, definition.Fps);
        _balloonPropeller.Visible = true;
        _balloonPropeller.OverlayTransform = body.GetAttachOverlayTransform(spec.PropellerAttachTrack, 0);
    }

    /// <summary>R120: consume the DetachShield eating restart. Carrying was already cleared
    /// before this pending flag was set, so no anim_laddereat override applies; forceRestart
    /// guarantees PlayReanim semantics (StartBlend20, cursor0) even if the old clip were anim_eat.
    /// SeekEatFrame switched/forced does not StepBlendTick: this snapshot's first decrement is
    /// supplied (together with the normal freeze clock guards) on the following 100Hz tick.</summary>
    private void ConsumePendingEatRestart()
    {
        State.EatRestartPending = false;
        var eatScale = State.GetComponent<WalkerComponent>()?.EatAnimationRateScale(NightZombieRules.IsMovingAtChilledSpeed(Host, State)) ?? 1f;
        var eatRate = State.Definition.EatAnimationRateFps * eatScale;
        var fps = Sprite?.BodyDefinition?.Fps ?? 12f;
        var eatSpeed = eatRate / Mathf.Max(0.001f, fps);
        Sprite?.SeekEatFrame(0f, eatSpeed, null, forceRestart: true);
    }

    /// <summary>R130: present source StartWalkAnim(0) hard-cut before death. Body was still
    /// the old carry pose; SeekWalkFrame with blend0 and clearWalkBlend=true clears any old
    /// blend snapshot and seeks ordinary walk frame0. The immediately following
    /// SeekDeathFrame sees this anim_walk body and StartBlend20 snapshots its frame0
    /// transforms for the death transition. State speed/walk/RNG/death timeline are untouched.</summary>
    private void ConsumeDeathWalkPrelude()
    {
        State.DeathWalkPreludePending = false;
        if (Sprite?.Body is null) return;
        // R131 R29-MECH-02: PlayReanim(anim_walk,blend0) does NOT clear an existing real
        // blend snapshot; StartBlend20 later folds it via GetCurrentTransform. Pass only our
        // synthetic pre-beat fake-eat ClearWalkBlendPending flag; preserve placing9/StopEating20
        // etc. Use State.WalkLocalFrame (0 on the same-tick detach; current walk pose if a
        // pending non-lethal detach had already advanced State before this lethal Sync).
        Sprite.SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame, 0, State.ClearWalkBlendPending);
        State.WalkHardCutPending = false;
        State.ClearWalkBlendPending = false;
    }

    /// <summary>R125: consume only the walk-clip switch that simulation's DetachShield
    /// StartWalkAnim(0) already decided (WalkAnimation/WalkFrame/WalkFrameCursor=0 selected;
    /// WalkHardCutPending marks the hard edit). Seek the first frame with blend0 and keep the
    /// body manual/frozen: this never calls StartWalkAnim, PickRandomSpeed, Rand or Step.</summary>
    private void ConsumePendingDetachWalkRestart()
    {
        State.WalkHardCutPending = false;
        if (Sprite?.Body is null) return;
        if (!Sprite.SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame, 0, State.ClearWalkBlendPending))
            return;
        State.ClearWalkBlendPending = false;
        State.DeathWalkPreludePending = false; // alive R125 presentation has now shown this walk0
        _vaulting = false;
    }

    private void HoldBodyForIceTrap()
    {
        if (Sprite?.Body is { } body)
            body.AutoAdvance = false;
    }

    /// <summary>Zombie::ApplyBurn 8712-8724 SetAnimRate(0): hold the current body/special
    /// head/companion/propeller clip and cursor through PHASE_ZOMBIE_BURNED without selecting
    /// another clip. Independent limb/track particles are NOT held (they are global systems
    /// and still step in OnSimulationTick).</summary>
    private void HoldBurnedBody()
    {
        if (Sprite?.Body is { } body)
        {
            body.AutoAdvance = false;
            body.Speed = 0f;
        }
        if (Sprite?.Companion is { } companion)
            companion.AutoAdvance = false;
        if (_balloonPropeller is not null && GodotObject.IsInstanceValid(_balloonPropeller))
            _balloonPropeller.AutoAdvance = false;
    }

    /// <summary>r116 3-3 Zombie::GetDrawPos SNORKEL clip rect (see ApplyVisualState).</summary>
    private float? SnorkelWaterlineClip()
    {
        // r132: static visual scale * runtime mScaleZombie (LittleTrouble .5).
        var scale = (State.Definition.Reanim?.ScaleY ?? 1f) * State.ZombieScale;
        bool scaled = MathF.Abs(scale - 1f) >= 1e-6f;
        float LocalBottom(float clipHeight) => scaled ? 120f + (1f - clipHeight) / scale : 121f - clipHeight;
        // r122: GetDrawPos 6095-6113 keeps the SNORKEL branch while PHASE_ZOMBIE_DYING. A
        // Snorkel killed in the water (mInPool stays true) is still clipped to the waterline
        // during its anim_death fade; the old !IsAlive gate un-clipped the whole submerged body.
        if (State.SnorkelPhase == SnorkelPhase.IntoPool && State.IsAlive)
            return State.SnorkelAnimTime >= 0.8f ? LocalBottom(-10f) : null; // mClipHeight=-10
        if (State.InPool)
        {
            var clipHeight = -State.Altitude - 5f + 20f - 20f * scale;
            return LocalBottom(clipHeight);
        }
        return null;
    }


    /// <summary>r116 3-8 Zombie::GetDrawPos 6028-6093 DOLPHIN_RIDER waterline clips. Values are
    /// bottomLocal = 121 - clipHeight, the same body-local bottom edge convention as Snorkel.</summary>
    private float? DolphinWaterlineClip()
    {
        var spec = State.Definition.DolphinRider;
        if (spec is null)
            return null;
        if (State.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return 121f - (-State.Altitude + 44f); // 6077-6079: dying clip = -altitude+44
        switch (State.DolphinPhase)
        {
            case DolphinRiderPhase.IntoPool:
                // 6037-6044: [0.56,0.65] clip 0; animTime>=0.75 clip -altitude-10; else OFF.
                if (State.DolphinAnimTime >= 0.56f && State.DolphinAnimTime <= 0.65f)
                    return 121f;
                if (State.DolphinAnimTime >= 0.75f)
                    return 121f - (-State.Altitude - 10f);
                return null;
            case DolphinRiderPhase.Riding:
                // 6050-6057: dragged under -altitude-15, otherwise -altitude-10.
                return 121f - (State.TangleKelpDraggedUnder ? -State.Altitude - 15f : -State.Altitude - 10f);
            case DolphinRiderPhase.InJump:
                // 6063-6071: animTime<=0.06 -altitude-10; [0.5,0.76] -13; else OFF.
                if (State.DolphinAnimTime <= 0.06f)
                    return 121f - (-State.Altitude - 10f);
                if (State.DolphinAnimTime >= 0.5f && State.DolphinAnimTime <= 0.76f)
                    return 121f - (-13f);
                return null;
            case DolphinRiderPhase.WalkingInPool:
                // 6073-6084: alive WALKING_IN_POOL OFF (only dragged under gets -altitude+36).
                return State.TangleKelpDraggedUnder ? 121f - (-State.Altitude + 36f) : null;
            case DolphinRiderPhase.Walking:
            case DolphinRiderPhase.WalkingWithoutDolphin:
                // 6086-6093: HEIGHT_OUT_OF_POOL -> clipHeight=-altitude.
                return State.InPool ? 121f - (-State.Altitude) : null;
            default:
                return null;
        }
    }

    /// <summary>r116 3-8 Zombie::GetDrawPos 6046-6076: mImageOffsetX += 70 (RIDING) / 70+altitude
    /// (IN_JUMP); mImageOffsetY += 50 (WALKING_IN_POOL or ZOMBIE_DYING).</summary>
    private (float X, float Y) DolphinDrawOffset()
    {
        if (State.Phase is ActorPhase.Dying or ActorPhase.Dead || State.DolphinPhase == DolphinRiderPhase.WalkingInPool)
            return (0f, 50f);
        if (State.DolphinPhase == DolphinRiderPhase.Riding)
            return (70f, 0f);
        if (State.DolphinPhase == DolphinRiderPhase.InJump)
            return (70f + State.Altitude, 0f);
        return (0f, 0f);
    }

    /// <summary>r116 3-8 Z_15 component-owned clips: INTO_POOL anim_jumpinpool@16 once,
    /// RIDING anim_ride@12 loop full-last-frame, IN_JUMP anim_dolphinjump@10 once. The
    /// DolphinAnimTime cursor is the only clock; render FPS only samples it.</summary>
    private bool ApplyDolphinRiderClipVisual()
    {
        var spec = State.Definition.DolphinRider;
        if (spec is null)
            return false;
        switch (State.DolphinPhase)
        {
            case DolphinRiderPhase.IntoPool:
                return Sprite.SeekSnorkelBodyFrame(spec.JumpInPoolAnimation, State.DolphinAnimTime,
                    spec.JumpInPoolRateFps, loop: false, fullLastFrame: false);
            case DolphinRiderPhase.Riding:
                return Sprite.SeekSnorkelBodyFrame(spec.RideAnimation, State.DolphinAnimTime,
                    spec.RideRateFps, loop: true, fullLastFrame: true);
            case DolphinRiderPhase.InJump:
                return Sprite.SeekSnorkelBodyFrame(spec.JumpAnimation, State.DolphinAnimTime,
                    spec.JumpRateFps, loop: false, fullLastFrame: false);
            default:
                return false;
        }
    }

    /// <summary>r116 3-4 TANGLE_KELP grab attachment (Plant.cpp:1210-1228 AddAttachedReanim):
    /// a second copy of the grabbing plant's reanim on the ZOMBIE, anim_grab at 24 fps
    /// PLAY_ONCE_AND_HOLD, world origin zombie.mPos+(grabOffsetX,grabOffsetY). Data is copied
    /// to the target when the plant locks it; the 100 Hz cursor is TangleKelpGrabTicks.
    /// The player is parented under Sprite (same transform space as Body) and clipped at the
    /// same world waterline as the zombie body.</summary>
    private void UpdateTangleKelpGrabReanim(float? bodyClip)
    {
        if (Sprite is null || !State.IsAlive || State.TangleKelpGrabberHandle == 0 ||
            string.IsNullOrWhiteSpace(State.TangleKelpGrabReanim) || string.IsNullOrWhiteSpace(State.TangleKelpGrabAnimation))
            return;
        if (_tangleKelpGrabPlayer is null)
        {
            ReanimDefinition? definition = null;
            try { definition = Assets.LoadDefinition(State.TangleKelpGrabReanim); }
            catch (Exception exception) { GD.PushWarning($"TANGLEKELP grab reanim '{State.TangleKelpGrabReanim}' unavailable: {exception.Message}"); return; }
            if (definition is null || definition.FindAnimation(State.TangleKelpGrabAnimation) is null)
            {
                GD.PushWarning($"TANGLEKELP grab animation '{State.TangleKelpGrabAnimation}' missing in '{State.TangleKelpGrabReanim}'");
                return;
            }
            var player = new ReanimPlayer { Name = "TangleKelpGrab", AutoAdvance = false, ZIndex = 0 };
            player.Configure(definition, State.TangleKelpGrabAnimation, loop: false, speed: 1f);
            player.AutoAdvance = false;
            Sprite.AddChild(player);
            _tangleKelpGrabPlayer = player;
        }
        var scaleX = MathF.Max(0.0001f, Sprite.Scale.X);
        var scaleY = MathF.Max(0.0001f, Sprite.Scale.Y);
        var rvx = State.Definition.VisualRootOffsetX;
        var rvy = State.Definition.VisualRootOffsetY;
        // World origin = State.X + grabOffsetX, State.Y + grabOffsetY - mAltitude.
        _tangleKelpGrabPlayer.Position = new Vector2(
            (State.TangleKelpGrabOffsetX - rvx) / scaleX,
            (State.TangleKelpGrabOffsetY - rvy) / scaleY);
        var frames = Math.Max(1, State.TangleKelpGrabFrames);
        var framePos = Math.Clamp(State.TangleKelpGrabTicks * State.TangleKelpGrabRateFps * 0.01f, 0f, frames - 0.0001f);
        _tangleKelpGrabPlayer.SeekFramePosition(framePos);
        // Source at scale 1: the waterline world line is actor.Y+120 (Sprite.Body clip bottom
        // 128 at actor.Y-8). The attachment's own local line must be converted to Sprite space.
        if (bodyClip.HasValue)
            _tangleKelpGrabPlayer.ClipBottomLocal = (120f - State.TangleKelpGrabOffsetY + State.Altitude) / scaleY;
        else
            _tangleKelpGrabPlayer.ClipBottomLocal = null;
    }

    private void EndTangleKelpGrabReanim()
    {
        if (_tangleKelpGrabPlayer is null)
            return;
        if (GodotObject.IsInstanceValid(_tangleKelpGrabPlayer))
        {
            _tangleKelpGrabPlayer.GetParent()?.RemoveChild(_tangleKelpGrabPlayer);
            _tangleKelpGrabPlayer.QueueFree();
        }
        _tangleKelpGrabPlayer = null;
    }
    /// <summary>R52 VIS-02/05: source DrawBungeeReanim order = DrawBungeeCord -> body normal ->
    /// cargo/plant -> DrawRenderGroup(ARMS). The arms group holds the four *2 arm tracks
    /// (Zombie.cpp 330-333). Base Sprite hides those tracks and a sibling ReanimPlayer draws only
    /// them; its relative ZIndex 2 puts it above carrier body (z) and the held cargo/plant (z+1).</summary>
    private void SyncBungeeAux(string clip, float normalized, float rate, bool loop)
    {
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDef) return;
        if (_bungeeCordNode is null)
        {
            _bungeeCordNode = new BungeeCordNode
            {
                Name = "BungeeCord",
                CordTexture = ActorShadow.LoadTexture(Assets.RootPath, "BungeeCord.png"),
                ZIndex = -1,
            };
            AddChild(_bungeeCordNode);
        }
        if (_bungeeTargetNode is null)
        {
            _bungeeTargetNode = new Sprite2D
            {
                Name = "BungeeTarget",
                Texture = ActorShadow.LoadTexture(Assets.RootPath, "BungeeTarget.png"),
                Centered = false,
                ZAsRelative = true,
                ZIndex = 0, // relative value computed each sync below (absolute source PROJECTILE+1 equivalent)
                Visible = false,
            };
            AddChild(_bungeeTargetNode);
        }
        // R122: preview Bungee is source GROUND layer (below all ordinary previews, minimum z7).
        // Keep preview arms above its own body but one relative level lower: root5+1=6<7.
        // Battle Bungee unchanged: arms relative +2 over body/cargo.
        var bungeeArmsRelativeZ = State.IsPreview ? ActorRenderOrderRules.PreviewBungeeArmsRelativeZIndex : 2;
        if (_bungeeArmsPlayer is null)
        {
            var arms = new ReanimPlayer
            {
                Name = "BungeeArmsOverlay",
                AutoAdvance = false,
                Position = Vector2.Zero,
                Scale = Vector2.One,
                ZIndex = bungeeArmsRelativeZ,
                ZAsRelative = true,
            };
            for (var i = 0; i < bodyDef.Tracks.Count; i++)
            {
                var trackName = bodyDef.Tracks[i].Name;
                if (Array.IndexOf(BungeeArmsTracks, trackName) < 0)
                    arms.HiddenTracks.Add(trackName);
                else
                    body.HiddenTracks.Add(trackName);
            }
            Sprite.AddChild(arms);
            arms.Configure(bodyDef, clip, loop, 1f);
            _bungeeArmsPlayer = arms;
        }
        else if (!string.Equals(_bungeeArmsPlayer.CurrentAnimation?.Name, clip, StringComparison.OrdinalIgnoreCase))
        {
            _bungeeArmsPlayer.TryPlay(clip, loop, 1f);
        }
        var fps = Math.Max(0.001f, bodyDef.Fps);
        _bungeeArmsPlayer.ZIndex = bungeeArmsRelativeZ; // R122 preview1 / battle2
        _bungeeArmsPlayer.Speed = MathF.Abs(rate) / fps;
        _bungeeArmsPlayer.AutoAdvance = false;
        var armFrames = Math.Max(1f, _bungeeArmsPlayer.CurrentAnimation?.FrameCount ?? 1f);
        _bungeeArmsPlayer.SeekFramePosition(Mathf.Clamp(normalized, 0f, 1f) * Math.Max(0f, armFrames - 1f));

        // Cord: source GetTrackPosition("Zombie_bungi_body") anchor, then tile upward.
        var anchorY = Sprite.Position.Y + body.GetTrackPointLocal("Zombie_bungi_body").Y;
        _bungeeCordNode.ClipTopWorldY = BungeeCordTopClipWorldY();
        _bungeeCordNode.Refresh(anchorY, Position.Y);

        // Paper target: DrawBungeeTarget 5493-5515 (L5495 !IsOnBoard || IsFinalBossLevel return).
        // Only on board, no cargo, not HitOuchy/Rising; the final Boss suppresses it entirely.
        var showTarget = !Host.IsFinalBossLevel && !State.IsPreview && State.BungeeRelatedHandle == 0 &&
            State.BungeePhase is not (BungeeComponent.HitOuchy or BungeeComponent.Rising) &&
            State.BungeePhase != 0;
        if (_bungeeTargetNode is not null)
        {
            // Target is an independent source render item at MakeRenderOrder(PROJECTILE,row,1).
            // Actor child ZIndex is relative to carrier root; compute so effective z equals
            // RowBandZ.Projectile(row)+3 (above carrier body50/cargo51/ARMS52).
            // R163 user rule: when the board has a Boss this is the BungeeOverBoss band target,
            // so the relative value is bandTarget(54 mapped→9) − bandRoot(50 mapped→5).
            _bungeeTargetNode.ZIndex = ActorRenderOrderRules.BungeeTargetZIndex(State) - ZIndex;
            _bungeeTargetNode.Visible = showTarget;
            if (showTarget)
            {
                var t = Mathf.Clamp((3000f - (int)State.Altitude) / 400f, 0f, 1f);
                _bungeeTargetNode.Position = new Vector2(10f + 30f * (1f - t), 60f - 600f * (1f - t));
            }
        }
    }

    /// <summary>v1.0.16 DrawBungeeCord 5777-5793: only on board and final boss level; when this
    /// Bungee target column is right of the boss mTargetCol, top-clip the cord. Default 55px;
    /// boss PHASE_BOSS_BUNGEES_LEAVE fades 55 -> 0 over mAnimTime 0..0.2 (linear curve).
    /// Port anim_bungee_1_leave 18f@18fps = 100 ticks => mAnimTime=(PhaseTicks+1)/100: the body
    /// entry tick already advances one authored update (ApplyBossVisual clipChanged adds
    /// 0.01*rate/frames on the entry tick), so the first visible leave tick has mAnimTime=.01 and
    /// clip=52.25, not 55. 0.2 is reached at PhaseTicks=19 (clip0); use +1 to avoid one tick late.
    /// NaN = no extra clip (ordinary 5-5 BungeeBlitz, previews, Almanac).</summary>
    private float BungeeCordTopClipWorldY()
    {
        if (State.IsPreview || !Host.IsFinalBossLevel) return float.NaN;
        var boss = Host.FindBossZombie();
        if (boss is null) return float.NaN;
        var component = boss.GetComponent<BossComponent>();
        if (component is null || State.BungeeTargetCol <= component.TargetCol) return float.NaN;
        if (boss.State != BossComponent.BungeesLeave) return 55f;
        // v1.0.17 E/B: 1051 DrawBungeeCord 5784-5785 uses the BOSS BODY Reanimation mAnimTime
        // (TodAnimateCurveFloatTime 0..0.2 →55..0). Raw PhaseTicks was wrong when chilled
        // (body mAnimTime halves) and lagged when a render frame skipped host ticks.
        var animTime = component.BodyAnimTime;
        var t = Mathf.Clamp(animTime / 0.2f, 0f, 1f);
        return 55f * (1f - t);
    }

    /// <summary>W5 Z_21 Bungee clip selection from the fixed 100 Hz component cursor. Source
    /// PlayZombieReanim calls in Zombie.cpp 328/1236/1254/1330/1336: anim_drop LOOP@24,
    /// anim_grab ONCE_AND_HOLD blend20@24, anim_raise ONCE_AND_HOLD@36, anim_idle LOOP@24 with
    /// mAnimTime=.5. The anim thickness/frames live in Zombie_bungi.json.</summary>
    private bool ApplyBungeeVisual()
    {
        if (Sprite is null) return false;
        var def = State.Definition.FindComponent("bungee");
        if (def is null) return false;
        string clip; float rate; bool loop; float normalized;
        // R62: State.BungeeAnimProgress is source mAnimTime accumulated by BungeeComponent at
        // 24/36fps halved while ChilledTicks>0; it already includes the entry/current 100Hz
        // update, so presentation must not multiply raw BungeeAnimElapsed by a full-rate formula.
        var bungeeChillScale = State.ChilledTicks > 0 ? 0.5f : 1f;
        var bungeeAnimTime = (float)State.BungeeAnimProgress; // LOOP already wrap-subtracted in BungeeComponent; ONCE clamped 1f
        switch (State.BungeePhase)
        {
            case BungeeComponent.Diving:
            case BungeeComponent.DivingScreaming:
                if (State.BungeeRelatedHandle != 0)
                {
                    // BungeeDropZombie 1159: PlayZombieReanim(anim_raise, ONCE_AND_HOLD, 36).
                    clip = "anim_raise"; rate = 36f * bungeeChillScale; loop = false;
                    normalized = Mathf.Clamp(bungeeAnimTime, 0f, 1f);
                }
                else
                {
                    clip = "anim_drop"; rate = 24f * bungeeChillScale; loop = true;
                    normalized = bungeeAnimTime;
                }
                break;
            case BungeeComponent.AtBottom:
                clip = "anim_idle"; rate = 24f * bungeeChillScale; loop = true;
                normalized = bungeeAnimTime;
                break;
            case BungeeComponent.Grabbing:
                clip = "anim_grab"; rate = 24f * bungeeChillScale; loop = false;
                normalized = Mathf.Clamp(bungeeAnimTime, 0f, 1f);
                break;
            case BungeeComponent.Rising:
                if (State.BungeeHitUmbrella)
                {
                    // GOTY 1051 BungeeLanding 1233-1245: umbrella bounce sets Rising + HitUmbrella
                    // but never PlayZombieReanim. The Diving anim_drop LOOP (frames 20..28 at 24 fps)
                    // continues: the falling/floating pose with body + leftshirt/rightshirt coat
                    // tracks. anim_raise (54..66) is the plant-carrying pose (body2 + *2 arm
                    // overlays and NO body/shirt coat tracks); using it here made a bounced,
                    // empty-handed Bungee look like it holds a plant and erased the coat.
                    clip = "anim_drop"; rate = 24f * bungeeChillScale; loop = true;
                    normalized = bungeeAnimTime;
                }
                else
                {
                    clip = "anim_raise"; rate = 36f * bungeeChillScale; loop = false;
                    normalized = Mathf.Clamp(bungeeAnimTime, 0f, 1f);
                }
                break;
            case BungeeComponent.HitOuchy:
                clip = "anim_raise"; rate = 36f * bungeeChillScale; loop = false; normalized = 1f; break;
            case BungeeComponent.Cutscene:
                clip = "anim_drop"; rate = 24f * bungeeChillScale; loop = true;
                normalized = bungeeAnimTime;
                break;
            default:
                return false;
        }
        // R58 REVIEW4-MECH-02: source PlayZombieReanim blend args. Zombie.cpp 1336
        // BungeeLanding: anim_idle LOOP@24 blendCounter=5; Zombie.cpp 1236 BungeeStealTarget:
        // anim_grab ONCE_AND_HOLD@24 blendCounter=20. Reanimation::StartBlend snapshots the old
        // pose BEFORE the clip switch; StartBlend must run only on an actual clip change.
        // SeekSnorkelBodyFrame already calls StepBlendTick once per new 100 Hz cursor sample
        // (normalizedTime unchanged across render frames → no extra decrement).
        var bungeeBody = Sprite.Body;
        if (bungeeBody is null) return false;
        // Enter the state (not merely compare clip names): a fresh Z_21 body may already hold
        // anim_idle before the first AtBottom sync; source BungeeLanding still calls StartBlend(5).
        var enteredIdle = State.BungeePhase == BungeeComponent.AtBottom && _lastBungeeVisualPhase != BungeeComponent.AtBottom;
        var enteredGrab = State.BungeePhase == BungeeComponent.Grabbing && _lastBungeeVisualPhase != BungeeComponent.Grabbing;
        if (enteredIdle) bungeeBody.StartBlend(5);
        else if (enteredGrab) bungeeBody.StartBlend(20);
        // R60: Seek's own per-cursor StepBlendTick is disabled for Bungee (otherwise a tick
        // would decrement twice). Zombie::Update calls UpdateReanim unconditionally at tick end,
        // including the phase-entry tick (StartBlend's 5/20 -> 4/19) and frozen ticks (rate0:
        // animTime stays but mBlendCounter still decrements). Consume exactly once per new
        // Host.Tick; repeated render SyncVisualFrame calls in the same tick do nothing.
        if (!Sprite.SeekSnorkelBodyFrame(clip, normalized, rate, loop, false, stepBlendOnCursorChange: false)) return false;
        _lastBungeeVisualPhase = State.BungeePhase;
        var hostTick = Host.Tick;
        if (hostTick != _lastBungeeBlendHostTick)
        {
            _lastBungeeBlendHostTick = hostTick;
            if (bungeeBody.HasActiveBlend) { bungeeBody.StepBlendTick(); Sprite.MarkBodyBlendStepped(); }
        }
        SyncBungeeAux(clip, normalized, rate, loop);
        return true;
    }

    /// <summary>r116 3-3 SNORKEL state → body clip (names/rates from the snorkel component).</summary>
    private void ApplySnorkelPoolVisual(ComponentDefinition snorkel)
    {
        if (Sprite is null)
            return;
        string clip;
        float fps;
        bool loop;
        bool fullLastFrame = false;
        switch (State.SnorkelPhase)
        {
            case SnorkelPhase.IntoPool:
                clip = snorkel.GetString("jumpInPoolAnimation", "anim_jumpinpool");
                fps = snorkel.GetFloat("jumpInPoolRateFps", 16f);
                loop = false;
                break;
            case SnorkelPhase.WalkingInPool:
                clip = snorkel.GetString("swimAnimation", "anim_swim");
                fps = snorkel.GetFloat("swimRateFps", 12f);
                loop = true;
                fullLastFrame = true; // PlayZombieReanim(anim_swim, REANIM_LOOP_FULL_LAST_FRAME)
                break;
            case SnorkelPhase.UpToEat:
                clip = snorkel.GetString("upToEatAnimation", "anim_uptoeat");
                fps = snorkel.GetFloat("upToEatRateFps", 24f);
                loop = false;
                break;
            case SnorkelPhase.EatingInPool:
                clip = snorkel.GetString("eatAnimation", "anim_eat");
                fps = snorkel.GetFloat("eatRateFps", 20f);
                loop = true;
                break;
            case SnorkelPhase.DownFromEat:
                clip = snorkel.GetString("upToEatAnimation", "anim_uptoeat");
                fps = -snorkel.GetFloat("upToEatRateFps", 24f);
                loop = false;
                break;
            default:
                return;
        }
        // ApplyAnimRate halves the rate while chilled (UpdateAnimSpeed 6645): the stored
        // SnorkelAnimTime already advances at the chilled rate inside the component, so the
        // visual seek is time-driven and needs no extra rate change here.
        Sprite.SeekSnorkelBodyFrame(clip, State.SnorkelAnimTime, fps, loop, fullLastFrame);
    }

    private void ApplyIdleVariant()
    {
        if (Sprite is null)
            return;
        Sprite.EndWalkSeek();
        EnsureIdle();
        if (!State.IdleChosen)
        {
            Sprite.PlayIdle();
            return;
        }

        var fps = Sprite.BodyDefinition?.Fps ?? 12f;
        var speed = State.IdleRateFps / Math.Max(0.001f, fps);
        var body = Sprite.Body;
        var needsSeek = !State.IdleSeeked || body is null
            || _idlePlaySerial != body.PlaySerial
            || !string.Equals(body.CurrentAnimation?.Name, State.IdleAnimation, StringComparison.Ordinal)
            || Math.Abs(body.Speed - speed) > 0.0001f;
        if (needsSeek)
        {
            Sprite.PlayBodyNormalized(State.IdleAnimation, State.IdleStartNormalized, speed);
            State.IdleSeeked = true;
            _idlePlaySerial = Sprite.Body?.PlaySerial ?? -1;
        }
    }

    /// <summary>
    /// State-driven chill color: while State.ChilledTicks &gt; 0 apply the original blue
    /// normal + additive passes to all zombie reanim layers; at 0 restore white and
    /// disable the additive pass. Countdown/decrement lives in ActorSimulation.Step.
    /// </summary>
    private void ApplyChillColor()
    {
        // Zombie::DrawReanim 5684-5689 / shield group 5757-5762: PHASE_ZOMBIE_BURNED is the
        // highest-priority tint: pure opaque black body and shield, additive pass disabled.
        // This applies to generic IsBurnedPhase (headless/Yeti and flying balloon R5-01) and
        // the sled-team IsBobsledBurned state, before MC/chill/flash can override it.
        if (State.IsBurnedPhase || State.IsBobsledBurned)
        {
            _statusColorMode = 3;
            Sprite!.SetColorOverride(Colors.Black, Colors.Black);
            var burnedRecoil = State.ShieldRecoilCounter > 0
                ? 3f * Mathf.Clamp(State.ShieldRecoilCounter, 0, 12) / 12f
                : 0f;
            if (Sprite.Scale.X < 0f)
                burnedRecoil = -burnedRecoil;
            Sprite.SetShieldAppearance(Colors.Black, Colors.Black, burnedRecoil);
            return;
        }
        var mode = State.MindControlled ? 2 : (State.ChilledTicks > 0 || State.IceTrapTicks > 0 ? 1 : 0);
        var tint = mode == 2 ? MindControlledTint : mode == 1 ? ChilledTint : Colors.White;
        var additive = mode == 0 ? Colors.Black : tint;
        // 1051 DrawReanim 5595-5610: a boss below 10% HP pulses its whole body every 40 mainCounter
        // ticks (155..255 bounce); cold uses (65..75,65..75,155..255). Extra additive stays off
        // unless the 25-tick hit flash below adds its grey on top (5630-5636).
        if (State.IsBossZombie && State.State != BossComponent.Defeated && State.Health < State.MaxHealth / 10)
        {
            mode = 4;
            var age40 = Host.Tick % 40;
            var warped = 1f - MathF.Abs(2f * (age40 / 39f) - 1f);
            var grayByte = (int)MathF.Round(155f + 100f * warped);
            if (State.ChilledTicks > 0 || State.IceTrapTicks > 0)
            {
                var coldByte = (int)MathF.Round(65f + 10f * warped);
                tint = new Color(coldByte / 255f, coldByte / 255f, grayByte / 255f, 1f);
            }
            else tint = new Color(grayByte / 255f, grayByte / 255f, grayByte / 255f, 1f);
            additive = Colors.Black;
        }
        _statusColorMode = mode;
        // Zombie::DrawReanim 5725-5731: the 25-tick hit flash is ColorAdd(gray,gray,gray)
        // layered on top of the status additive - never a replacement for charm/chill.
        // (GOTY priority: BURNED > boss pulse > mind-control > chill > plain white.)
        // r122 Zombie::DrawReanim 5725-5731: the body flash additive is suppressed while a
        // bobsled team still owns its sled (!IsBobsledTeamWithSled); DrawBobsledReanim flashes
        // the sled pieces instead (see World3R116.UpdateBobsledSledNode).
        if (State.JustGotShotCounter > 0 && !State.IsBobsledTeamWithSled)
        {
            var gray = Mathf.Clamp(State.JustGotShotCounter * 10, 0, 250) / 255f;
            additive = new Color(Mathf.Min(1f, additive.R + gray), Mathf.Min(1f, additive.G + gray),
                Mathf.Min(1f, additive.B + gray), 1f);
        }
        Sprite!.SetColorOverride(tint, additive);
        // Zombie::DrawReanim 5755-5794: only while a shield exists, the SHIELD render group
        // alone gets the grey override + white additive and the linear 12-tick +3px recoil.
        var shieldFlash = State.ShieldJustGotShotCounter > 0 && State.ActiveShieldType != 0;
        var shieldTint = Colors.White;
        var shieldAdditive = Colors.Black;
        if (shieldFlash)
        {
            var shieldGray = Mathf.Clamp(State.ShieldJustGotShotCounter * 10, 0, 250) / 255f;
            shieldTint = new Color(shieldGray, shieldGray, shieldGray, 1f);
            shieldAdditive = Colors.White;
        }
        var recoil = State.ShieldRecoilCounter > 0
            ? 3f * Mathf.Clamp(State.ShieldRecoilCounter, 0, 12) / 12f
            : 0f;
        // The original adds g->mTransX in screen space; the mind-control pose mirrors the
        // sprite scale, so convert the +3..0 screen offset into reanim-local X.
        if (Sprite.Scale.X < 0f)
            recoil = -recoil;
        Sprite.SetShieldAppearance(shieldTint, shieldAdditive, recoil);
    }

    /// <summary>
    /// Door-arm pose through armorAppearance.shield.armPose (original SetupDoorArms /
    /// ShowDoorArms, GOTY Zombie.cpp:913-985): StartEating calls ShowDoorArms(false) for a
    /// DOOR shield, so the zombie eats with its ordinary anim_innerarm*/Zombie_outerarm_*
    /// arms while the three screendoor arm tracks hide and anim_screendoor stays in the
    /// SHIELD render group. Leaving Attacking calls ShowDoorArms(true) again. When the shield
    /// is gone DropShield's own depleted data owns the arm tracks (normals restored).
    /// </summary>
    private void ApplyShieldArmPose()
    {
        if (Sprite is null || State.Definition.ArmorAppearance?.Shield is not { ArmPose: { } pose })
            return;
        if (State.ActiveShieldType == 0)
        {
            _shieldArmPose = -1;
            _shieldArmMissingApplied = false;
            return;
        }
        // Zombie::ApplyBurn does not StopEating: source mIsEating remains true through
        // PHASE_ZOMBIE_BURNED (a burning screen-door zombie keeps its bare eating arms).
        var eating = State.Phase == ActorPhase.Attacking &&
                     (State.IsAlive || State.IsBurnedPhase || State.IsBobsledBurned);
        var wantPose = eating ? 1 : 0;
        var missingArm = State.ArmDropped;
        if (_shieldArmPose == wantPose && _shieldArmMissingApplied == missingArm)
            return;
        _shieldArmPose = wantPose;
        _shieldArmMissingApplied = missingArm;
        if (eating)
        {
            Sprite.ShowTracksWithPrefix(pose.NormalArmPrefixes);
            Sprite.HideTracksWithPrefix(pose.DoorArmPrefixes);
        }
        else
        {
            Sprite.HideTracksWithPrefix(pose.NormalArmPrefixes);
            Sprite.ShowTracksWithPrefix(pose.DoorArmPrefixes);
        }
        // ShowDoorArms tail: if (!mHasArm) hide Zombie_outerarm_lower and Zombie_outerarm_hand.
        if (missingArm)
            Sprite.HideTracksWithPrefix(pose.MissingArmHidePrefixes);
    }

    /// <summary>r54/r92 DrawReanim mirror override. Zombie::UpdateReanim 5333-5369 computes
    /// anOpposite: mMindControlled for every zombie, but for DANCER/BACKUP it resets the flag,
    /// sets it for PHASE_DANCER_DANCING_IN while not eating (the moonwalk intro) and then toggles
    /// it for mMindControlled. Opposite shifts the overlay origin by +90*mScaleZombie on X and
    /// flips m00 to -scale. The ground shadow (DrawShadow uses only IsWalkingBackwards) and the
    /// particles/overlays stay outside Sprite and are never mirrored by this pose.</summary>
    private void ApplyMindControlPose()
    {
        if (Sprite is null)
            return;
        if (!_charmBaseScaleCaptured)
        {
            _charmBaseScale = Sprite.Scale;
            _charmBaseScaleCaptured = true;
        }
        var basePosition = Sprite.Position;
        // DancerComponent.StateDancingIn is PHASE_DANCER_DANCING_IN. The component pauses the
        // snap/dance state machine while eating (actor.Phase == Attacking), matching the
        // source's "if (!mIsEating)" condition on the opposite flag. Backup dancers never
        // enter DANCING_IN, so they stay on the plain mMindControlled branch.
        // Preview/almanac/street actors (IsPreview) never entered the on-board DANCING_IN state:
        // DancerComponent.OnSpawn returns before setting it, and the default State=0 would alias
        // StateDancingIn. Original SetupZombie with no board plays anim_armraise with no mirror.
        var isDancer = State.Definition.Dancer is not null && State.HasComponent("dancer");
        var dancingIn = !State.IsPreview && isDancer &&
                        State.State == DancerComponent.StateDancingIn && State.Phase != ActorPhase.Attacking;
        // Zombie::UpdateReanim 5333-5368: anOpposite = IsWalkingBackwards() FIRST (mind control,
        // DIGGER RISING/STUNNED/WALKING 33/36/37, YETI running 91 !mHasObject). Dancers reset
        // that flag and use their own DANCING_IN/!mIsEating XOR mMindControlled rule below.
        var opposite = isDancer
            ? (dancingIn ^ State.MindControlled)
            : ZombieAttackRules.IsWalkingBackwards(State);
        if (opposite)
        {
            Sprite.Scale = new Vector2(-MathF.Abs(_charmBaseScale.X), _charmBaseScale.Y);
            Sprite.Position = new Vector2(basePosition.X + 90f * MathF.Abs(_charmBaseScale.X), basePosition.Y);
        }
        else
        {
            Sprite.Scale = new Vector2(MathF.Abs(_charmBaseScale.X), MathF.Abs(_charmBaseScale.Y));
        }
    }

    /// <summary>
    /// r94 Zombie::DrawDancerReanim: original front glow is painted on the actor-root Graphics
    /// frame before the body reanim; the tall back glow is painted after it. Both are 4x
    /// PvzpDrawImageScaledF images at (-30,60) / (-30,-480), tinted with the age-cycle colour.
    /// In this port they are siblings placed before / after Sprite (same ZIndex, same row slot):
    /// IceTrapBack → SpotlightFront → Sprite/Body → SpotlightBack → IceTrapFront. The ordering
    /// matches Zombie::Draw while keeping both glows inside the dancer's render order.
    /// </summary>
    private void ApplyDancerSpotlight()
    {
        if (Sprite is null || State.Definition.Dancer is null || !State.HasComponent("dancer"))
            return;
        if (_dancerSpotlightFront is null || !GodotObject.IsInstanceValid(_dancerSpotlightFront) ||
            _dancerSpotlightBack is null || !GodotObject.IsInstanceValid(_dancerSpotlightBack))
            BuildDancerSpotlightNodes();
        if (_dancerSpotlightFront is null || _dancerSpotlightBack is null)
            return;
        var show = DancerSpotlightRules.ShouldDraw(State, Host.ZombiesWonScene);
        _dancerSpotlightFront.Visible = show;
        _dancerSpotlightBack.Visible = show;
        if (!show)
            return;
        var (r, g, b) = DancerSpotlightRules.RgbForAge(State.AgeTicks);
        // r113: the spotlights are actor-root siblings, not Sprite children, so compose the
        // wave entrance fade explicitly (alpha stays 1 for every non-fading spawn).
        var tint = new Color(r / 255f, g / 255f, b / 255f, WaveSpawnFadeAlpha);
        _dancerSpotlightFront.Modulate = tint;
        _dancerSpotlightBack.Modulate = tint;
        _dancerSpotlightFront.QueueRedraw();
        _dancerSpotlightBack.QueueRedraw();
    }

    private void BuildDancerSpotlightNodes()
    {
        if (Sprite is null)
            return;
        var frontTexture = LimbParticleTextures.Load("images/spotlight2.png", Assets);
        var backTexture = LimbParticleTextures.Load("images/spotlight.png", Assets);
        if (frontTexture is null || backTexture is null)
            GD.PushWarning($"DancerSpotlight: missing spotlight textures front={frontTexture is not null} back={backTexture is not null}");
        var front = new DancerSpotlightNode
        {
            Name = "DancerSpotlightFront", Texture = frontTexture, TopLeft = new Vector2(-30f, 60f),
            ImageScale = 4f, ZIndex = 0, Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear, TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled,
        };
        var back = new DancerSpotlightNode
        {
            Name = "DancerSpotlightBack", Texture = backTexture, TopLeft = new Vector2(-30f, -480f),
            ImageScale = 4f, ZIndex = 0, Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear, TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled,
        };
        AddChild(front);
        MoveChild(front, Sprite.GetIndex()); // IceTrapBack stays before us; SpotlightFront before body.
        AddChild(back);                     // after Sprite/Body (and its ordered layers), same actor slot.
        // Preserve Zombie::Draw order if the ice overlay already exists when lights are built.
        if (_iceBack is not null && GodotObject.IsInstanceValid(_iceBack)) MoveChild(_iceBack, 0);
        if (_iceFront is not null && GodotObject.IsInstanceValid(_iceFront)) MoveChild(_iceFront, GetChildCount() - 1);
        _dancerSpotlightFront = front;
        _dancerSpotlightBack = back;
    }

    /// <summary>r54 DrawIceTrap: when IceTrapTicks&gt;0 draw IMAGE_ICETRAP behind the zombie body
    /// and IMAGE_ICETRAP2 in front at actor-local (46, 92 - altitude). No overlay for immediate
    /// removal/ash, which hide the body entirely. Tick-driven counter lives in ActorSimulation.Step.</summary>
    private void ApplyIceTrapOverlay()
    {
        // GOTY Zombie::DrawIceTrap 6205-6208: returns immediately for mInPool zombies (and
        // bosses): an in-pool frozen zombie is only chilled-tinted, the ice block is drawn for
        // land / dry zombies (including the water-edge CheckForPool frozen ones, mInPool false).
        var show = State.IceTrapTicks > 0 && State.IsAlive && !State.ImmediateBodyRemoval &&
                   !State.AshDeathStarted && !State.IsBossZombie && !IceTrapRules.IsInPool(State, Host);
        if (!show)
        {
            if (_iceBack is not null) _iceBack.Visible = false;
            if (_iceFront is not null) _iceFront.Visible = false;
            _iceOverlayShown = false;
            return;
        }
        if (_iceBack is null || !GodotObject.IsInstanceValid(_iceBack))
        {
            // GOTY DrawIceTrap 6244: theFront ? IMAGE_ICETRAP : IMAGE_ICETRAP2. The back layer
            // behind the body is the thin icetrap2.png jagged edge; the big ice block
            // icetrap.png is the front layer drawn over the body. (r54 had the two swapped.)
            var backTexture = LimbParticleTextures.Load("images/icetrap2.png");
            var frontTexture = LimbParticleTextures.Load("images/icetrap.png");
            if (backTexture is null || frontTexture is null)
                return;
            // r60-layers: original Zombie::Draw paints both ice layers inside this zombie's own
            // render order: DrawIceTrap(false) → body → DrawIceTrap(true). Keep both children at
            // relative Z 0 (row*10+1, this zombie's slot; never row*10+2 above same-row zombies)
            // and use tree order: IceTrapBack before Sprite, IceTrapFront added after Sprite.
            _iceBack = new Sprite2D { Name = "IceTrapBack", Texture = backTexture, Centered = false, ZIndex = 0 };
            _iceFront = new Sprite2D { Name = "IceTrapFront", Texture = frontTexture, Centered = false, ZIndex = 0 };
            AddChild(_iceBack);
            MoveChild(_iceBack, 0);
            AddChild(_iceFront);
        }
        // W4 Z_19: Zombie::DrawIceTrap 6213-6218 POGO adjusts the shared (46,92) origin by
        // (-10,+20) (aOffsetX-=10 / aOffsetY+=20 after the bodyY=-mAltitude term).
        var iceX = 46f;
        var iceY = 92f;
        if (State.Definition.Pogo is { } pogoIce)
        {
            iceX += pogoIce.IceTrapOffsetX;
            iceY += pogoIce.IceTrapOffsetY;
        }
        var local = new Vector2(iceX, iceY - State.Altitude);
        _iceBack!.Position = local;
        _iceFront!.Position = local;
        // r113: ice overlays are actor-root siblings; fade them with the zombie as well.
        _iceBack.Modulate = new Color(1f, 1f, 1f, WaveSpawnFadeAlpha);
        _iceFront.Modulate = new Color(1f, 1f, 1f, WaveSpawnFadeAlpha);
        _iceBack.Visible = true;
        _iceFront.Visible = true;
        _iceOverlayShown = true;
    }

    /// <summary>Acceptance view: whether the frozen ice overlay nodes are visible.</summary>
    public bool IceOverlayVisible => _iceOverlayShown;

    /// <summary>
    /// R164 GOTY Zombie::ShowYuckyFace 4713-4739 / local 1051 4606-4632. At counter 70 the
    /// 10 face-capable types (walker.params.hasYuckyFaceImage, the original HasYuckyFaceImage
    /// list 4695-4711) call SetImageOverride("anim_head1", IMAGE_REANIM_ZOMBIE_HEAD_GROSSOUT)
    /// and AssignRenderGroupToTrack HIDDEN for anim_head2, anim_head_jaw and anim_tongue.
    /// counter > 270 clears the override and restores the tracks the actor had visible before.
    /// The grossout texture is the original en reanim Zombie_head_grossout.png (53x76), placed
    /// at startup_slice/reanim/textures/reanim/Zombie_head_grossout.png and aliased onto the
    /// loaded Zombie definition (the stock images map has no symbol for it).
    /// </summary>
    private void ApplyYuckyFaceImage()
    {
        var faceType = State.Definition.FindComponent("walker")?.GetBool("hasYuckyFaceImage", false) ?? false;
        var want = faceType && State.YuckyFace && State.YuckyFaceCounter >= 70 && State.YuckyFaceCounter <= 270 &&
                   State.IsAlive && !State.HeadDropped;
        if (want == _yuckyFaceImageShown) return;
        if (Sprite?.Body is not { } body) return;
        if (want)
        {
            if (!_yuckyFaceAliasTried)
            {
                _yuckyFaceAliasTried = true;
                if (Sprite.BodyDefinition is { } def)
                    Assets.RegisterImageAlias(def, "IMAGE_REANIM_ZOMBIE_HEAD_GROSSOUT", "reanim/Zombie_head_grossout.png");
            }
            if (!Sprite.SetTrackImageOverride("anim_head1", "IMAGE_REANIM_ZOMBIE_HEAD_GROSSOUT"))
                return; // asset missing: keep the authored head, never substitute a fake face
            _yuckyHead2WasHidden = body.HiddenTracks.Contains("anim_head2");
            _yuckyJawWasHidden = body.HiddenTracks.Contains("anim_head_jaw");
            _yuckyTongueWasHidden = body.HiddenTracks.Contains("anim_tongue");
            Sprite.HideTrack("anim_head2");
            Sprite.HideTrack("anim_head_jaw");
            Sprite.HideTrack("anim_tongue");
            _yuckyFaceImageShown = true;
        }
        else
        {
            Sprite.ClearTrackImageOverride("anim_head1");
            if (!_yuckyHead2WasHidden) Sprite.ShowTrack("anim_head2");
            if (!_yuckyJawWasHidden) Sprite.ShowTrack("anim_head_jaw");
            if (!_yuckyTongueWasHidden) Sprite.ShowTrack("anim_tongue");
            _yuckyFaceImageShown = false;
        }
    }

    /// <summary>Acceptance view: whether the grossout head override is applied.</summary>
    public bool YuckyFaceImageShown => _yuckyFaceImageShown;

    /// <summary>
    /// Original Zombie::ApplyBurn regular branch: DieWithLoot removes the walking zombie and
    /// AddReanimation(mPosX+22, mPosY-10, mRenderOrder, REANIM_ZOMBIE_CHARRED) takes its place.
    /// BurnDefinition offsets are relative to the zombie reanim overlay origin, which the r42
    /// visual-root data anchors at State + visualRootOffset ((15,-8) => mPosX+15, mPosY-8).
    /// So the charred world = State + visualRootOffset + (7,-2) = mPos+(22,-10)
    /// (BurnDefinition offsets stay data-overridable).
    /// The corpse is parented to the entity layer beside the actor so it survives QueueFree.
    /// </summary>
    private void ApplyAshDeath()
    {
        if (Sprite is not null)
        {
            Sprite.Visible = false; // DieNoLoot removed the zombie body reanim — no anim_death.
            Sprite.SetShadowVisible(false);
        }
        if (_ashCorpseSpawned)
            return;
        _ashCorpseSpawned = true;
        var burn = State.Definition.Burn ?? BurnDefinition.Default;
        var node = new AshCorpseNode
        {
            Name = $"AshCorpse_{State.ActorId.Value}_{State.Handle}",
            // original AddReanimation(..., mRenderOrder, charred): same render order as the zombie
            // (deterministic battle ZIndex assigned by SyncVisualFrame; Dancer/Backup use the
            // R13 high-offset slot4, ordinary zombies slot1; transient spawn z is replaced first sync).
            ZIndex = ActorRenderOrderRules.BattleZIndex(State),
        };
        // r132 LittleTrouble: Zombie::ApplyBurn 8788-8801 scales the charred reanim by
        // mScaleZombie and shifts the overlay origin by (20*(1-s), 120*(1-s)) around its pivot.
        var corpseScale = State.ZombieScale;
        var animationOverride = string.IsNullOrWhiteSpace(State.AshAnimationOverride) ? null : State.AshAnimationOverride;
        var hiddenTracks = !State.HasObject && burn.HideTracksWhenNoObject.Count > 0 ? burn.HideTracksWhenNoObject : null;
        if (!node.Configure(Assets, burn, State.AshRateFactor, Host.Tick, corpseScale, animationOverride, hiddenTracks))
        {
            node.QueueFree();
            return;
        }
        var rootX = State.Definition.VisualRootOffsetX;
        var rootY = State.Definition.VisualRootOffsetY;
        var pivotX = 20f * (1f - corpseScale);
        var pivotY = 120f * (1f - corpseScale);
        var world = new Vector2(State.X + rootX + burn.OffsetX + State.AshCorpseExtraOffsetX + pivotX, State.Y + rootY + burn.OffsetY + pivotY);
        var parent = GetParent();
        if (parent is not null)
        {
            parent.AddChild(node);
            node.Position = world; // same parent space as this Actor (Position = State.X, State.Y)
        }
        else
        {
            AddChild(node);
            node.Position = new Vector2(rootX + burn.OffsetX + pivotX, rootY + burn.OffsetY + pivotY);
        }
        _ashCorpse = node;
    }

    protected override void OnSimulationTick()
    {
        // Zombie::ApplyBurn PHASE_ZOMBIE_BURNED only stops body/propeller/clip animation.
        // Independent limb particles and attached track particle systems belong to the global
        // mApp particle system and MUST keep stepping their age/position (R5-V2).
        // v1.1.3 V113: block the scene-gated zombie reanim work (Pogo/Digger/Balloon/
        // companion tick clips) while the actor is presentation-frozen (1051
        // Zombie::Update 4198-4215). The limb/track particle loops below stay on the
        // global EffectSystem clock exactly as before.
        if (!AnimationsFrozen && !State.IsBurnedPhase)
        {
        // R163: while IsImmobilizied (butter/ice) source UpdateAnimSpeed sets the body reanim
        // rate to 0. The POGO/DIGGER/BALLOON clips below are tick-driven, so their manual
        // Advance must be held too. The latter is the force-butter path for a flying balloon
        // (vanilla ApplyButter rejects it): body + propeller freeze, and thaw resumes at the
        // exact saved cursor. The separately attached flag companion keeps the original global
        // attached-reanimation clock.
        var butterOrIceHeld = State.Immobilized;
        // W4 Z_19 POGO: tick-driven anim_pogo bounce clip (one Reanimation::Update per tick).
        if (!butterOrIceHeld && State.Definition.Pogo is not null) AdvancePogoVisualTick();
        // W4 Z_18 DIGGER: tick-driven tunnel/rise/stun clips (Reanimation::Update once per tick).
        if (!butterOrIceHeld && State.Definition.Digger is not null) AdvanceDiggerVisualTick();
        // W4 Z_17 BALLOON: tick-driven body idle loop while FLYING and the attached propeller
        // layer (Reanimation::Update once per 100Hz tick; AutoAdvance off for both). POPPING is
        // seeked from StateTimer in SyncVisualFrame; BURNED holds (SetAnimRate 0).
        if (!butterOrIceHeld && State.Definition.Balloon is { } balloonTick && !State.IsPreview && State.AiEnabled && State.IsAlive &&
            Sprite?.Body is { } balloonTickBody)
        {
            if (State.State == BalloonComponent.StateFlying) balloonTickBody.Advance(0.01f);
            if (_balloonPropeller is not null && GodotObject.IsInstanceValid(_balloonPropeller) &&
                (State.State is BalloonComponent.StateFlying or BalloonComponent.StatePopping) &&
                !_balloonPropeller.IsFrozen)
                _balloonPropeller.Advance(0.01f);
        }
        // Zombie_FlagPole is an attached reanimation updated once per board tick by
        // Reanimation::Update (15 fps over its 13 frames; see companion.rateFps).
        // Advancing here, never from render delta, makes equal board ticks identical at
        // 30/60/144 FPS. DropFlag hides the companion and stops this.
        if (Sprite?.Companion is { Visible: true, IsFrozen: false } companion)
        {
            if (_companionAdvancedInVisualSync)
                _companionAdvancedInVisualSync = false; // already stepped by this tick's visual sync
            else
                companion.Advance(0.01f);
        }
        else
        {
            _companionAdvancedInVisualSync = false;
        }
        } // !State.IsBurnedPhase: only body/companion tick-driven animation is held

        for (var i = _limbParticles.Count - 1; i >= 0; i--)
        {
            var particle = _limbParticles[i];
            if (!GodotObject.IsInstanceValid(particle) || particle.IsQueuedForDeletion())
            {
                _limbParticles.RemoveAt(i);
                continue;
            }
            if (particle.Finished)
            {
                particle.QueueFree();
                _limbParticles.RemoveAt(i);
                continue;
            }
            if (!particle.ManualStep)
                continue; // mower drop particles follow Host.Tick on their own
            particle.StepTick();
        }
        // r123 Reanimation::Update -> AttachmentUpdateAndSetMatrix: each attached particle
        // system steps once per 100 Hz tick, then its centre follows the host track point.
        if (_poolRiseParticlesCreated)
            Sprite?.Body?.StepTrackParticles();
    }

    private void ApplyArmDrop(bool spawnParticle)
    {
        if (Sprite is null || State.Definition.DamageStates is not { } damageStates)
            return;

        Sprite.HideTracks(damageStates.ArmHideTracks);
        if (!string.IsNullOrWhiteSpace(damageStates.ArmUpperTrack) &&
            !string.IsNullOrWhiteSpace(damageStates.ArmUpperImage))
        {
            if (!string.IsNullOrWhiteSpace(damageStates.ArmUpperImageFile))
                Assets.RegisterImageAlias(Sprite.BodyDefinition!, damageStates.ArmUpperImage, damageStates.ArmUpperImageFile);
            Sprite.SetTrackImageOverride(damageStates.ArmUpperTrack, damageStates.ArmUpperImage);
        }
        // W4 Z_19 POGO: SetupReanimForLostArm 3786-3792 sets extra image overrides
        // (pogo_stickhands / pogo_stick / pogo_stick2) in addition to the upper arm.
        if (damageStates.ArmExtraImageOverrides is { Count: > 0 } extraOverrides)
        {
            for (var i = 0; i < extraOverrides.Count; i++)
            {
                var over = extraOverrides[i];
                if (over is null || string.IsNullOrWhiteSpace(over.Track) || string.IsNullOrWhiteSpace(over.ImageSymbol))
                    continue;
                if (!string.IsNullOrWhiteSpace(over.ImageFile))
                    Assets.RegisterImageAlias(Sprite.BodyDefinition!, over.ImageSymbol, over.ImageFile);
                Sprite.SetTrackImageOverride(over.Track, over.ImageSymbol);
            }
        }
        // Zombie::SetupReanimForLostArm ZOMBIE_FLAG branch: the attached flag stays in
        // hand but its brain-flag cel is swapped to the torn IMAGE_REANIM_ZOMBIE_FLAG3.
        if (!State.FlagDropped)
            Sprite.ApplyCompanionArmDropImage();

        var mowerDrop = State.MowerSquashStarted;
        var particle = mowerDrop
            ? State.Definition.MowerSquash?.ArmParticle ?? damageStates.ArmParticle
            : damageStates.ArmParticle;
        // DropArm(flags) hides the arm first and skips the particle when flags&0x10.
        // R10-M01: for NEWSPAPER in PHASE_ZOMBIE_MOWERED, source DropArm 3847-3848 keeps the
        // MOWERED arm particle parameters but overrides only its image to the newspaper lower
        // left arm (reanim/Zombie_paper_leftarm_lower.png) instead of the generic ZombieArm.
        var mowerNewspaperArmOverride = mowerDrop && State.Definition.Newspaper is not null
            ? damageStates.ArmParticle?.Image
            : null;
        if (spawnParticle)
            SpawnLimbParticle(particle, damageStates.ArmTrack, new Vector2(45f, -37f), tickDriven: mowerDrop,
                imageOverride: mowerNewspaperArmOverride);
    }

    private void ApplyHeadDrop(bool spawnParticle)
    {
        if (Sprite is null || State.Definition.DamageStates is not { } damageStates)
            return;

        // DropHead hides anim_head/anim_hair/anim_tongue for good. The variant sync runs
        // before ApplyVisualState on every frame, so a non-locked hide would be undone by
        // SetVariant(true) on the very next sync and the tongue would pop back on.
        Sprite.HideTracksWithPrefixLocked(damageStates.HeadHidePrefixes);
        // v1.0.21 Zombie::DropHead 3529-3536: IsZombotany removes the special plant-head reanim
        // and returns BEFORE spawning PARTICLE_ZOMBIE_HEAD. HeadDropParticleRequested is still
        // set by the generic damage thresholds; suppress the limb particle for these actors.
        if (State.Definition.ZomBotany is not null)
            return;
        var mowerDrop = State.MowerSquashStarted;
        // R10-M01/R11-O1: ordinary NEWSPAPER, BALLOON and POGO MowDown call DropHead(0) at
        // the squash-start tick T while the zombie is not yet PHASE_ZOMBIE_MOWERED. DropHead
        // 3562-3576 overrides the particle to NEWSPAPER/BALLOON/POGO_HEAD before checking
        // MOWERED; use the real DamageStates type particle (groundOffset90, angle150..185) plus
        // all its extra emitters (newspaper glasses; balloon hat+propeller; pogo glasses), NOT
        // MowerSquash.HeadParticle. Generic Football/Dancer/etc. still use the MOWERED head at T+51.
        var typeSpecificMowerHead = mowerDrop && (State.Definition.Newspaper is not null ||
            State.Definition.Balloon is not null || State.Definition.Pogo is not null);
        var particle = mowerDrop && !typeSpecificMowerHead
            ? State.Definition.MowerSquash?.HeadParticle ?? damageStates.HeadParticle
            : damageStates.HeadParticle;
        // DropHead(flags) hides the head tracks first and skips the particle (and DropFlag)
        // when flags&0x10. Keep that separately from the persistent HeadDropped state.
        // R12-V/clue: DropHead 3558-3561 sets aRenderOrder = mRenderOrder - 1 ONLY for
        // ZOMBIE_DANCER (Dancing Zombie, not Backup Dancer). Normal limb particles use
        // mRenderOrder + 1 (compressed actor ZIndex + 1); Dancer's head particle therefore
        // uses actor ZIndex - 1, below its same-row zombie/upper slots, including at mower T+51.
        var headZIndexOffset = ActorRenderOrderRules.DropHeadLimbZOffset(State);
        if (spawnParticle)
        {
            SpawnLimbParticle(particle, damageStates.HeadTrack, new Vector2(11f, -75f), tickDriven: mowerDrop,
                zIndexOffset: headZIndexOffset);
            // Multi-emitter PARTICLE_ZOMBIE_NEWSPAPER_HEAD: the second (glasses) emitter
            // starts from the same anim_head1 track origin as the head emitter. Newspaper's
            // squash-start DropHead also keeps both emitters; generic MowDown still uses its
            // own single MowerSquash particle contract.
            if (!mowerDrop || typeSpecificMowerHead)
            {
                for (var i = 0; i < damageStates.HeadParticleExtras.Count; i++)
                    SpawnLimbParticle(damageStates.HeadParticleExtras[i], damageStates.HeadTrack,
                        new Vector2(11f, -75f), tickDriven: mowerDrop, nameSuffix: ":extra" + i,
                        zIndexOffset: headZIndexOffset);
            }
        }
    }

    /// <summary>
    /// Zombie::DropFlag: RemoveReanimation(flag), show anim_innerarm*, hide the flag hand
    /// tracks, then AddPvzpParticle(track centre + (6,-45), mRenderOrder+1, ZombieFlag).
    /// </summary>
    private void AdvanceCompanionOnExternalGait()
    {
        if (Sprite?.Companion is not { Visible: true, IsFrozen: false } companion ||
            !State.GaitDriven || State.Definition.Walk is not { } walk)
            return;
        var frame = State.WalkLocalFrame;
        if (!float.IsNaN(_lastCompanionGaitFrame) &&
            Math.Abs(frame - _lastCompanionGaitFrame) > 0.0001f)
        {
            var ticks = 1;
            if (_companionAdvancedInVisualSync)
            {
                // Two visual syncs without an OnSimulationTick hand-off: the owner (house-entry
                // cutscene) owns the gait cursor directly. At 30/60 FPS several 100 Hz cutscene
                // ticks can elapse per rendered frame, so recover the tick count from the
                // gait cursor delta (normal battle ticks always hand off via OnSimulationTick).
                var span = walk.FrameCount - 1f;
                var step = State.WalkRateFps / 100f * (span / walk.FrameCount);
                if (step > 1e-5f && span > 0f)
                {
                    var delta = frame - _lastCompanionGaitFrame;
                    if (delta < 0f)
                        delta += span;
                    ticks = Math.Clamp((int)MathF.Round(delta / step), 1, 12);
                }
            }
            for (var i = 0; i < ticks; i++)
                companion.Advance(0.01f);
            _companionAdvancedInVisualSync = true;
        }
        _lastCompanionGaitFrame = frame;
    }

    private void ApplyFlagDrop()
    {
        if (Sprite is null || State.Definition.Reanim?.Companion is not { Drop: { } drop } companion)
            return;
        Sprite.SetCompanionVisible(false);
        Sprite.HideTracks(drop.HideTracks);
        Sprite.ShowTracksWithPrefix(drop.ShowTrackPrefixes);
        var track = string.IsNullOrWhiteSpace(companion.AttachTrack) ? "Zombie_flaghand" : companion.AttachTrack;
        // AddPvzpParticle immediately runs UpdateParticle once on creation, then the app
        // particle system owns it: it survives DieWithLoot and advances once per board tick
        // (tick-driven, like the mower drops), independent of render FPS.
        SpawnLimbParticle(drop.Particle, track, Vector2.Zero, tickDriven: true,
            worldOffset: new Vector2(drop.OffsetX, drop.OffsetY));
    }

    private void SpawnLimbParticle(LimbParticleDefinition? spec, string track, Vector2 fallback,
        bool tickDriven = false, Vector2? worldOffset = null, string nameSuffix = "", string? imageOverride = null,
        int zIndexOffset = 1)
    {
        if (spec is null || Sprite is null)
            return;
        // Source OverrideImage changes the particle definition image while keeping every other
        // emitter field. Clone first so LimbParticleState.Definition.Image reports the override too.
        if (!string.IsNullOrWhiteSpace(imageOverride))
            spec = spec.WithImage(imageOverride);
        var texture = LimbParticleTextures.Load(spec.Image, Assets);
        if (texture is null)
        {
            GD.PushWarning($"ZOMBIE limb particle texture missing: {spec.Image}");
            return;
        }

        var local = fallback;
        // Original GetTrackPosition returns GetTrackMatrix().translation, which includes the
        // track image's half-cel pivot: the particle starts at the visible part's centre
        // (under the mower overlay for UpdateMowered's DropHead/DropArm), not its top-left.
        if (Sprite.Body is { } body && !string.IsNullOrWhiteSpace(track) && body.HasTrack(track))
            local = body.GetTrackCenterLocal(track);

        // r105: the limb simulation (LimbParticleState) and LimbParticleNode.Position use
        // stage-world coordinates: the actor layer's local space, the same space as
        // State.X/Y and Actor.Position. Sprite.ToGlobal() returned viewport-global pixels
        // (16:9 adds the content-root offset 133); ApplyTransform then handed those back
        // to Position after the first 100 Hz step, shifting the detached arm/head +133 px
        // to the right. Convert the death-pose track centre into the parent layer space
        // once, here, and keep the particle node in that same space below.
        var world = SpritePointToStageWorld(local);
        if (worldOffset is { } offset)
            world += offset;

        var node = new LimbParticleNode
        {
            Name = $"LimbParticle_{track}{nameSuffix}",
            ManualStep = !tickDriven,
        };
        node.Configure(texture, LimbParticleState.Spawn(spec, world.X, world.Y, _limbRng));
        if (tickDriven)
            node.ConfigureTickDriven(Host, Host.Tick);

        var parent = GetParent();
        if (parent is not null)
        {
            parent.AddChild(node);
            // world is parent-layer local; do not write GlobalPosition (would add the
            // content-root offset again in widescreen / 4:3 parity bug r105).
            node.Position = world;
        }
        else
        {
            AddChild(node);
            node.Position = world - new Vector2(State.X, State.Y);
        }

        node.ZIndex = ZIndex + zIndexOffset;
        // Manual particles are advanced by OnSimulationTick once per 100 Hz actor tick.
        // Tick-driven particles (mower DropHead/DropArm) sample Host.Tick themselves and
        // intentionally survive the zombie: DieWithLoot removes the actor on the same tick
        // while the original particles live on in the app particle system. The parent
        // (entity layer) frees them on level teardown; they QueueFree when Expired.
        _limbParticles.Add(node);
    }
}
