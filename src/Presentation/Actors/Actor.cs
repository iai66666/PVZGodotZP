using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Base scene actor ("Actor"). One instance wraps one pure <see cref="ActorInstance"/>;
/// battle and preview use exactly the same class. AI can be disabled without changing
/// the visual or damage path. The class never references LevelScene or BattleScene.
/// </summary>
public abstract partial class Actor : Node2D
{
    private static long _nextHandle;

    protected IActorHost Host = new NullActorHost();
    /// <summary>R151: deterministic presentation host tick exposed read-only for probes and
    /// animation diagnostics (Cob READY flashing etc.).</summary>
    public int HostTick => Host.Tick;

    public ActorInstance State { get; private set; } = null!;
    public ActorCatalog Catalog { get; private set; } = null!;
    public ReanimAssetLibrary Assets { get; private set; } = null!;
    public ActorSprite? Sprite { get; private set; }
    public string? IdleAnimationOverride { get; private set; }
    private bool _wasShotActive;
    private bool _animationsFrozen;
    private int _particleOrdinal;
    // r139/r141: optional health readout. The label lives in the bridge's per-row health layer (not an Actor child); see HealthOverlayRules.
    private HealthOverlayLabel? _healthOverlayLabel;
    // v1.0.7: static plant health anchor. Neutral sprite-local point (the inverse of Sprite.Transform at bind)
    // = 40,40 for the already-shipped pult/GARLIC/CATTAIL bodies, or the centre of the plant's own
    // initial idle ink AABB for every other plant. It never reads animated ink again after bind.
    private Vector2 _stableHealthAnchorLocal;
    private bool _stableHealthAnchorValid;
    /// <summary>v1.0.7: probe/self-test view of the cached neutral-space plant body core.</summary>
    public Vector2 StableHealthAnchorLocal => _stableHealthAnchorLocal;
    public bool HasStableHealthAnchor => _stableHealthAnchorValid;
    // v1.0.23: rise-from-grave / pool-rise health anchor, cached once when GraveRising is first seen.
    // It is the final-emergence body-ink centre (ordinary altitude 0, pool -40*totalScale), never
    // the current underground draw position. Cleared on the tick GraveRising becomes false.
    private Vector2 _graveRiseHealthAnchorLocal;
    private bool _graveRiseHealthAnchorValid;
    /// <summary>v1.0.23: probe/self-test view of the cached rise anchor while the zombie is underground.</summary>
    public Vector2 GraveRiseHealthAnchorLocal => _graveRiseHealthAnchorLocal;
    public bool HasGraveRiseHealthAnchor => _graveRiseHealthAnchorValid;
    private bool _healthOverlayHasText;
    private bool _healthOverlayLastZombie;
    private bool _healthOverlayLastChinese;
    private int _healthOverlayLastHealth, _healthOverlayLastMaxHealth;
    private int _healthOverlayLastHelmetHealth, _healthOverlayLastHelmetMaxHealth;
    private int _healthOverlayLastShieldHealth, _healthOverlayLastShieldMaxHealth;
    // Generic armor appearance state (r24-cone): last observed damage index for each
    // layer and whether the one-shot depleted transition has run.
    private int _helmetStage = -1;
    private bool _helmetDepletedApplied;
    private int _shieldStage = -1;
    private bool _shieldDepletedApplied;
    // R106/R163 Zombie::DrawButter (Zombie.cpp 6247-6295,6327-6330): persistent butter splat
    // image while mButteredCounter>0 (400 ticks). Texture is the original
    // IMAGE_REANIM_CORNPULT_BUTTER_SPLAT asset copied to the runtime slice. Actor-root
    // sibling (not a Sprite child): the splat is drawn in screen pixels and must neither
    // inherit the zombie scale (Dancer -0.9 flip / LittleTrouble .5) nor be clipped by it.
    private Sprite2D? _butterSplatOverlay;
    // Armor drops use their own deterministic stream, not the level/wave RNG.
    private readonly Mt19937 _armorDropRng = new(0xC024u);
    // r113: -1 = this actor has no wave entrance fade; 0..30 = elapsed 100 Hz simulation ticks
    // since it became live. Presentation-only: never serialized, never read by simulation/RNG.
    private int _waveSpawnFadeTicks = -1;
    public bool AnimationsFrozen => _animationsFrozen;

    /// <summary>True while the 30-tick wave entrance fade is still running (elapsed 0..29).</summary>
    public bool WaveSpawnFadeActive => WaveSpawnFadeRules.IsActiveAt(_waveSpawnFadeTicks);
    /// <summary>Elapsed simulation ticks since the wave spawn/release (clamped to 0 before start).</summary>
    public int WaveSpawnFadeElapsedTicks => Math.Max(0, _waveSpawnFadeTicks);
    /// <summary>Whole-actor alpha for the wave entrance fade: 0 at spawn, k/30 after k ticks, 1 at 30+; 1 when not fading.</summary>
    public float WaveSpawnFadeAlpha => _waveSpawnFadeTicks < 0 ? 1f : WaveSpawnFadeRules.AlphaAt(_waveSpawnFadeTicks);

    public long Handle => State.Handle;
    public ActorId ActorId => State.ActorId;
    public int Row => State.Row;
    public ActorPhase Phase => State.Phase;
    public bool IsPreview => State.IsPreview;
    /// <summary>r139: health block node (null for previews / non-Level hosts). Only visible while a host switch is on.</summary>
    public HealthOverlayLabel? HealthOverlay => _healthOverlayLabel;
    public bool HealthOverlayVisible => _healthOverlayLabel != null && _healthOverlayLabel.Visible;
    public string HealthOverlayText => _healthOverlayLabel?.Visible == true ? _healthOverlayLabel.DisplayText : string.Empty;

    public bool AiEnabled
    {
        get => State.AiEnabled;
        set => State.AiEnabled = value;
    }

    public float WorldX
    {
        get => State.X;
        set
        {
            State.X = value;
            Position = new Vector2(State.X, State.Y);
        }
    }

    public float WorldY
    {
        get => State.Y;
        set
        {
            State.Y = value;
            Position = new Vector2(State.X, State.Y);
        }
    }

    public void Bind(
        ActorInstance state,
        ActorCatalog catalog,
        ReanimAssetLibrary assets,
        IActorHost host,
        IReadOnlyList<string>? extraHiddenTracks = null,
        string? idleAnimation = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(host);

        State = state;
        Catalog = catalog;
        Assets = assets;
        Host = host;
        IdleAnimationOverride = idleAnimation;
        _armorDropRng.Seed(unchecked((uint)state.Handle * 2654435761u + (uint)(state.Row + 2) * 97u));
        Name = $"Actor_{state.ActorId.Value}_{state.Handle}";
        Position = new Vector2(state.X, state.Y);
        if (state.IsPreview)
            ActorSimulation.ChooseIdle(state, host);

        if (state.Definition.Reanim is { } visual)
        {
            Sprite = CreateSprite();
            Sprite.Name = "Sprite";
            AddChild(Sprite);
            Sprite.Configure(visual, assets, state.IsZombie, state.Definition.Appearance,
                state.Definition.Attachment, state.Definition.Muzzle, state.Definition.Shadow,
                state.Definition.ArmorAppearance,
                new Vector2(state.Definition.VisualRootOffsetX, state.Definition.VisualRootOffsetY),
                host.IsNight,
                state.IsZombie ? 0f : PlantDrawHeightOffsetFor(state, host),
                state.IsZombie ? state.ZombieScale : 1f);
            Sprite.HideTracksLocked(WithoutTypeAlwaysShownPrefixes(state.Definition, extraHiddenTracks,
                state.PreviewPoolWaterAppearance));
            Sprite.SetVariant(state.Variant);
            Sprite.PlayIdle();
            if (!state.IsZombie && !string.IsNullOrWhiteSpace(idleAnimation))
                Sprite.PlayBody(idleAnimation, true, force: true);
            // v1.0.7: cache the stable plant health body core NOW, after Configure + the initial
            // PlayIdle (cursor0, before any tick or OnBound state clip can alter the silhouette).
            // Legacy fixed cells (four pults/GARLIC/CATTAIL) keep their existing 40,40 cell core.
            // Every other plant uses the centre of its own neutral initial idle ink AABB, mapped
            // back through the Sprite's configured transform so its draw-height/roof offset stays
            // part of the anchor. This is not re-sampled on animation frames.
            if (state.IsPlant)
            {
                if (HealthOverlayRules.UsesFixedCellCoreAnchor(state.Definition.LegacyId))
                {
                    _stableHealthAnchorLocal = new Vector2(HealthOverlayRules.PlantBodyCoreCenterX, HealthOverlayRules.PlantBodyCoreCenterY);
                    _stableHealthAnchorValid = true;
                }
                else if (Sprite.TryGetCurrentInkBounds(out var initialInk) && initialInk.Size.X > 0.5f && initialInk.Size.Y > 0.5f)
                {
                    var initialCenter = initialInk.Position + initialInk.Size * 0.5f;
                    _stableHealthAnchorLocal = Sprite.Transform.AffineInverse() * initialCenter;
                    _stableHealthAnchorValid = true;
                }
                else
                {
                    _stableHealthAnchorLocal = new Vector2(HealthOverlayRules.PlantBodyCoreCenterX, HealthOverlayRules.PlantBodyCoreCenterY);
                    _stableHealthAnchorValid = false;
                }
            }
            if (Sprite.TryGetMuzzleLocal(out var muzzle))
                state.SetVisualMuzzle(muzzle.X, muzzle.Y);
            state.VisualBound = true;
        }

        OnBound();
        // r139/r141: only real battle hosts that own the row health layers receive a label.
        // It is created inside HealthOverlayPlantLayer_row / HealthOverlayZombieLayer_row,
        // NOT as an Actor child; previews and other hosts never get one.
        if (host is IActorHealthOverlayHost overlayHost && !state.IsPreview)
            _healthOverlayLabel = overlayHost.CreateHealthOverlayLabel(this);
        SetProcess(true);
    }

    /// <summary>r141: labels are no longer Actor children; free the row-layer label when this actor leaves the tree.</summary>
    public override void _ExitTree()
    {
        if (_healthOverlayLabel != null && GodotObject.IsInstanceValid(_healthOverlayLabel))
            _healthOverlayLabel.QueueFree();
        _healthOverlayLabel = null;
    }

    /// <summary>R165 original SEED_LEFTPEATER draw transform (Plant.cpp 2793-2797 / UpdateReanim
    /// 2816-2820): aOffsetX += 80*mScaleX; mScaleX *= -1. Mirrors the REPEATER reanim around
    /// actor.X+80. v1.2.6 v1126-leftpeater-actor: the mirror is persistent ActorSprite state
    /// now; the old one-shot Sprite.Position += 80 was lost on the next ApplyDrawPosition
    /// (SetAltitude(0) runs from every PlantActor.ApplyVisualState), leaving Scale.X=-1 around
    /// x=0 and shifting the whole visual one 80px cell to the left. Idempotent (a second call
    /// is a no-op).</summary>
    public void ApplyLeftFacingShooterVisual()
    {
        if (Sprite is null || !State.LeftFacingShooter) return;
        Sprite.EnableLeftPeaterMirror();
    }

    protected abstract ActorSprite CreateSprite();

    /// <summary>
    /// Zombie::SetupReanimLayers hides the plain-Zombie default render groups first; the
    /// type's own LoadPlainZombieReanim then re-shows them for ZOMBIE_DUCKY_TUBE
    /// (Zombie.cpp 1028-1036, the mZombieType arm). The port's extraHiddenTracks preview
    /// list plays the role of those default hidden groups, so a type with AlwaysActive
    /// pool-water appearance must not have its own show prefixes locked out by that list.
    /// Other tracks in the same list (mustache, tongue, screen door, flag) stay locked.
    /// </summary>
    private static IReadOnlyList<string>? WithoutTypeAlwaysShownPrefixes(
        ActorDefinition definition, IReadOnlyList<string>? hiddenTracks, bool previewPoolAppearance = false)
    {
        if (hiddenTracks is null)
            return null;
        if (definition.Reanim?.PoolWaterAppearance is not { } appearance ||
            (!appearance.AlwaysActive && !previewPoolAppearance) ||
            appearance.ShowTrackPrefixes.Count == 0)
            return hiddenTracks;
        var filtered = new List<string>(hiddenTracks.Count);
        foreach (var track in hiddenTracks)
        {
            var typeShown = false;
            foreach (var prefix in appearance.ShowTrackPrefixes)
            {
                if (!string.IsNullOrWhiteSpace(prefix) &&
                    track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    typeShown = true;
                    break;
                }
            }
            if (!typeShown)
                filtered.Add(track);
        }
        return filtered;
    }

    protected virtual void OnBound() { }

    private readonly System.Collections.Generic.List<OneShotReanimEffect> _attachedOneShots = new();

    /// <summary>R20: source Zombie::PlayDeathAnim 8956 AttachmentReanimTypeDie(mAttachmentID,
    /// REANIM_ZOMBIE_SURPRISE): immediately kill every attached one-shot of this reanimation
    /// type (normal newspaper DropShield surprise), not ordinary AddReanimation one-shots.</summary>
    public int KillAttachedOneShotReanim(string reanimName)
    {
        var killed = 0;
        for (var i = _attachedOneShots.Count - 1; i >= 0; i--)
        {
            var effect = _attachedOneShots[i];
            if (!GodotObject.IsInstanceValid(effect) || effect.IsQueuedForDeletion())
            {
                _attachedOneShots.RemoveAt(i);
                continue;
            }
            if (!string.Equals(effect.ReanimName, reanimName, StringComparison.OrdinalIgnoreCase))
                continue;
            effect.ReanimationDie();
            _attachedOneShots.RemoveAt(i);
            killed++;
        }
        return killed;
    }

    private void SyncAttachedOneShots()
    {
        if (_attachedOneShots.Count == 0) return;
        for (var i = _attachedOneShots.Count - 1; i >= 0; i--)
        {
            var effect = _attachedOneShots[i];
            if (!GodotObject.IsInstanceValid(effect) || effect.IsQueuedForDeletion())
            {
                _attachedOneShots.RemoveAt(i);
                continue;
            }
            effect.SyncFollowNow();
        }
    }

    private bool _inRenderProcess;
    public override void _Process(double delta)
    {
        _ = delta;
        if (_animationsFrozen)
            return;
        _inRenderProcess = true;
        try { SyncVisualFrame(); }
        finally { _inRenderProcess = false; }
    }

    /// <summary>
    /// Advance/present one visual frame from the current state. The headless animation
    /// acceptance harness calls this explicitly so 30/60 FPS runs are deterministic.
    /// </summary>
    public void SyncVisualFrame()
    {
        if (State is null)
            return;
        if (_animationsFrozen)
            return;

        Position = new Vector2(State.X, State.Y);
        SyncAttachedOneShots();
        if (!State.IsPreview)
        {
            // Original layers: plant 302000 < zombie 303000 < particle 307000. r124: a Squash
            // whose state is RISING/FALLING/DONE_FALLING has mRenderOrder
            // MakeRenderOrder(RENDER_LAYER_PARTICLE,mRow,0) (Plant.cpp:1521-1523) -> the
            // compressed row*10+3 slot; every other actor/state keeps the old slot.
            ZIndex = ActorRenderOrderRules.BattleZIndex(State);
        }
        Sprite?.SetVariant(State.Variant);
        Sprite?.SetShadowVisible(State.IsAlive);

        ApplyPoolFloatingOffset();
        // Tick(host) already applies state-driven visuals at 100 Hz. A render frame that
        // happens between ticks does not need to repeat that state pass; explicit external
        // SyncVisualFrame calls and the headless Tick() path still apply it.
        // Airborne sky-drop cargo (BungeeDropImmune) and rising-from-grave/pool zombies keep
        // the original per-render Apply: both carry a single-tick altitude change that the
        // health-anchor placement samples on each frame. The rise cache must read the ink
        // already shifted by the current altitude, otherwise the offset is applied twice.
        // These are tiny transient subsets; normal battle actors stay tick-only.
        if (!_inRenderProcess || (State.IsZombie && (State.BungeeDropImmune || State.GraveRising)))
            ApplyVisualState();
        // R149 P49: ImitaterMorph washed-out filter is re-applied after all animation/clip
        // materials are assigned each visual sync (body + head + attached extra heads).
        if (State.IsImitaterCopy && Sprite is not null)
        {
            if (Sprite.Body is { } washedBody) washedBody.ApplyImitaterWashedOutFilter(State.ImitaterLessWashed);
            if (Sprite.Head is { } washedHead) washedHead.ApplyImitaterWashedOutFilter(State.ImitaterLessWashed);
            if (Sprite.ExtraHeads is { Count: > 0 } washedExtras)
                for (var hi = 0; hi < washedExtras.Count; hi++)
                    washedExtras[hi]?.ApplyImitaterWashedOutFilter(State.ImitaterLessWashed);
        }
        SyncButterOverlay();
        ApplyInvisiGhoulVisibility();
        // W5 M3 Plant.cpp 798-809/3288-3302: STATE_KERNELPULT_BUTTER shows Cornpult_butter
        // and hides Cornpult_kernal during the shooting clip; Fire resets to kernel tracks.
        if (State.IsPlant && State.Definition.LegacyId == "KERNEL_PULT" && Sprite?.Body is { } kernelBody)
        {
            if (State.KernelButterPending)
            {
                kernelBody.HiddenTracks.Add("Cornpult_kernal");
                kernelBody.HiddenTracks.Remove("Cornpult_butter");
            }
            else
            {
                kernelBody.HiddenTracks.Remove("Cornpult_kernal");
                kernelBody.HiddenTracks.Add("Cornpult_butter");
            }
        }
        ApplyArmorAppearance();
        // R146 P47 Spikerock SpikeRockTakeDamage: at <=300 HP hide bigspike3, at <=150 hide
        // bigspike2 (source AssignRenderGroupToTrack HIDDEN). Data names live on spikeweed params.
        if (State.IsPlant && State.Definition.FindComponent("spikeweed") is { } spikerockStyle)
        {
            if (State.Health <= 300)
                foreach (var track in spikerockStyle.GetStringList("hiddenTracksBelow300")) Sprite?.HideTrack(track);
            if (State.Health <= 150)
                foreach (var track in spikerockStyle.GetStringList("hiddenTracksBelow150")) Sprite?.HideTrack(track);
        }
        // R124 source DetachShield 8859-8868: after a LADDER shield leaves (damage depletion,
        // AddALadder placement success, mower/death/any path clearing ShieldHealth), the
        // Zombie_outerarm prefix returns to RENDER_GROUP_NORMAL. Do this after armor depletion
        // visuals; only ladder-definition zombies and only while their shield is gone, so Z06/Z07
        // over-shield groups and Z22 carrying/preview state (ShieldHealth>0) stay unchanged.
        if (State.Definition.Ladder is not null && State.ShieldHealth <= 0)
            Sprite?.ResetShieldRenderGroupPrefixToNormal("Zombie_outerarm");
        // r113: reassert the composed whole-sprite alpha after every visual sync (also after a
        // death-alpha write inside ApplyVisualState, which composes with this factor).
        Sprite?.SetSpawnFadeAlpha(WaveSpawnFadeAlpha);
        // Plant::DrawShadow uses StageIsNight for its image and reads the live body
        // mAnimTime for the growing Sun-shroom shadow. Preview actors are off-board
        // and keep the unscaled idle shadow they historically exposed.
        if (!State.IsPreview)
            Sprite?.ApplyShadowStage(State.State, Sprite.Body?.SourceAnimTime ?? 0f);

        // r144 Cactus: the in-flight shot may be the high-posture anim_shootinghigh (counter 23,
        // origin mX+93,mY-50) while Definition.Shoot is the low anim_shooting (counter 35,
        // origin mX+70,mY+23). CactusComponent sets ActiveShoot at FindTargetAndFire time.
        var shoot = State.ActiveShoot ?? State.Definition.Shoot;
        // Local order in one 100 Hz tick: UpdateShooting decrements mShootingCounter to 1
        // and Fire()s using the head pose/muzzle it has at that moment; UpdateShooter then
        // runs and a Repeater's next FindTargetAndFire restarts anim_shooting (to counter 26).
        // Step() already produced both state changes, so sample the owed release FIRST at
        // its own pending frame/generation, then seek the newly started animation below.
        var headRowAllowed = MultiHeadRowAllowed(shoot);
        if (Sprite is not null && shoot is not null && State.ShotReleasePending &&
            Sprite.SeekShootFrame(shoot, State.PendingShotFrame, State.PendingShotGeneration, headRowAllowed))
        {
            var hasMuzzle = Sprite.TryGetMuzzleLocal(out var releaseMuzzle);
            // W4 4-1 SeaShroom (Plant.cpp 4559-4563) and Threepeater use a fixed Shoot.originX/Y
            // with muzzle=null. ReleaseShot resolves that origin itself; the owed release must
            // not be dropped just because no animated muzzle track pose exists.
            var hasFixedOrigin = shoot.OriginX is not null && shoot.OriginY is not null;
            if (hasMuzzle || hasFixedOrigin)
            {
                if (hasMuzzle) State.SetVisualMuzzle(releaseMuzzle.X, releaseMuzzle.Y);
                ActorSimulation.ReleaseShot(State, Host,
                    hasMuzzle ? releaseMuzzle.X : 0f, hasMuzzle ? releaseMuzzle.Y : 0f);
            }
        }

        var shotActive = State.ShotActive && shoot is not null;
        if (shotActive && Sprite is not null)
            Sprite.SeekShootFrame(shoot!, State.ShotFrame, State.ShotGeneration, headRowAllowed);
        else if (_wasShotActive && Sprite is not null)
            Sprite.EndShootSeek(shoot);
        _wasShotActive = shotActive;

        if (Sprite is not null && Sprite.TryGetMuzzleLocal(out var muzzle))
        {
            State.SetVisualMuzzle(muzzle.X, muzzle.Y);
            if (State.ShotReleasePending)
                ActorSimulation.ReleaseShot(State, Host, muzzle.X, muzzle.Y);
        }
        AfterVisualState();
        SyncHealthOverlay();
    }

    /// <summary>r139/r141: called by the bridge when the level-scoped switches/style change (also while paused/frozen).</summary>
    public void RefreshHealthOverlay()
    {
        // v1.3.1 v131-resume-generic: the label text is derived, never restored. A resumed actor
        // may have been rebuilt before the overlay style existed (no label) or inherit a saved
        // text cache from Actor fields (label created empty but the cache says "already set",
        // so no number was ever drawn). Create the label on demand and force one recompute.
        if (_healthOverlayLabel is null || !GodotObject.IsInstanceValid(_healthOverlayLabel))
        {
            if (Host is IActorHealthOverlayHost overlayHost && State is { IsPreview: false } && !State.IsPreview)
                _healthOverlayLabel = overlayHost.CreateHealthOverlayLabel(this);
            if (_healthOverlayLabel is null)
                return;
        }
        _healthOverlayHasText = false;
        SyncHealthOverlay();
    }

    private void SyncHealthOverlay()
    {
        var label = _healthOverlayLabel;
        if (label is null || !GodotObject.IsInstanceValid(label))
            return;
        if (Host is not IActorHealthOverlayHost overlayHost)
        {
            if (label.Visible) label.Visible = false;
            return;
        }
        var state = State;
        var isZombie = state.IsZombie;
        // v1.0.23: keep the cached final-emergence anchor alive even while the zombie health HUD
        // switch is OFF or the label is otherwise hidden; it must exist from the first GraveRising
        // observation, not from when a label later becomes visible.
        UpdateGraveRiseHealthAnchor();
        // R5-V3: PHASE_ZOMBIE_BURNED (generic IsBurnedPhase / sled IsBobsledBurned) keeps the
        // body drawn for 300 ticks though IsAlive is false (source IsDeadOrDying). The optional
        // health readout follows the visible body, not the damage/target IsAlive gate.
        var hasVisibleBody = state.IsAlive || state.IsBurnedPhase || state.IsBobsledBurned;
        if (!HealthOverlayRules.ShouldShow(state.IsPlant, isZombie, hasVisibleBody, state.IsPreview, Visible,
                overlayHost.PlantHealthDisplayEnabled, overlayHost.ZombieHealthDisplayEnabled, state.Health))
        {
            if (label.Visible) label.Visible = false;
            return;
        }
        var style = overlayHost.HealthOverlayStyle;
        if (style is null || !style.FontsReady)
        {
            if (label.Visible) label.Visible = false;
            return;
        }
        if (!ReferenceEquals(label.Style, style) || label.IsZombieStyle != isZombie)
            label.Configure(style, isZombie);
        var chinese = style.IsChinese;
        if (!_healthOverlayHasText || _healthOverlayLastZombie != isZombie || _healthOverlayLastChinese != chinese ||
            _healthOverlayLastHealth != state.BodyHealth || _healthOverlayLastMaxHealth != state.BodyMaxHealth ||
            _healthOverlayLastHelmetHealth != state.HelmetHealth || _healthOverlayLastHelmetMaxHealth != state.HelmetMaxHealth ||
            _healthOverlayLastShieldHealth != state.ShieldHealth || _healthOverlayLastShieldMaxHealth != state.ShieldMaxHealth)
        {
            label.SetLines(isZombie
                ? HealthOverlayRules.BuildZombieLines(state.BodyHealth, state.BodyMaxHealth,
                    state.HelmetHealth, state.HelmetMaxHealth, state.ShieldHealth, state.ShieldMaxHealth, chinese)
                : HealthOverlayRules.BuildPlantLines(state.Health, state.MaxHealth));
            _healthOverlayHasText = true;
            _healthOverlayLastZombie = isZombie;
            _healthOverlayLastChinese = chinese;
            _healthOverlayLastHealth = state.BodyHealth;
            _healthOverlayLastMaxHealth = state.BodyMaxHealth;
            _healthOverlayLastHelmetHealth = state.HelmetHealth;
            _healthOverlayLastHelmetMaxHealth = state.HelmetMaxHealth;
            _healthOverlayLastShieldHealth = state.ShieldHealth;
            _healthOverlayLastShieldMaxHealth = state.ShieldMaxHealth;
        }
        var labelVisible = UpdateHealthOverlayPlacement(label, isZombie, overlayHost);
        label.Visible = labelVisible;
    }

    /// <summary>
    /// v1.0.23: while State.GraveRising (ordinary PHASE_RISING_FROM_GRAVE or PoolGraveRise), the whole
    /// zombie Sprite is shifted down by -State.Altitude. The label must instead stay at the spot where
    /// the zombie will finally emerge. Cache that final position once, from the current full-body ink
    /// centre (TryGetCurrentInkBounds is deliberately un-clipped, so the world-line clip never enters
    /// this computation) plus the altitude correction currentAltitude - finalAltitude. Ordinary rise
    /// finishes at 0; pool rise settles at -40 * reanimScaleY * ZombieScale. When GraveRising clears,
    /// the cache is invalidated and UpdateHealthOverlayPlacement returns to the live ink centre.
    /// </summary>
    private void UpdateGraveRiseHealthAnchor()
    {
        if (!State.IsZombie || !State.GraveRising)
        {
            _graveRiseHealthAnchorValid = false;
            return;
        }
        if (_graveRiseHealthAnchorValid)
            return;
        if (Sprite == null || !Sprite.TryGetCurrentInkBounds(out var ink) || ink.Size.X <= 0.5f || ink.Size.Y <= 0.5f)
            return;
        var reanimScaleY = State.Definition.Reanim?.ScaleY ?? 1f;
        var currentCenter = ink.Position + ink.Size * 0.5f;
        var offsetY = GraveRiseRules.HealthAnchorOffsetFromLiveInkY(State.Altitude, State.PoolGraveRise,
            State.ZombieScale, reanimScaleY);
        // X is already the body centre with no horizontal altitude component. Y is shifted from the
        // live (underground / underwater) draw by altitude -> final altitude. No rise clip is applied.
        _graveRiseHealthAnchorLocal = new Vector2(currentCenter.X, currentCenter.Y + offsetY);
        _graveRiseHealthAnchorValid = true;
    }

    private bool UpdateHealthOverlayPlacement(HealthOverlayLabel label, bool isZombie, IActorHealthOverlayHost overlayHost)
    {
        // r141: overlay ON the actor body. NOT above the head, no HUD SafeTop clamp. State.X/Y are
        // content coordinates (Actor.Position == State in battle); the label lives in a row layer
        // under EntityRoot at position zero, so its Position is world-space.
        // v1.0.7 user: ALL plants now use the stable per-plant body core cached at Bind. It is a
        // neutral sprite-space point mapped through Sprite.Transform (static draw-height/roof scale,
        // real body-following offsets such as Bungee lifting or Squash state motion). Reanimation
        // tracks and Body offsets (idle blink, arm/basket throw, GARLIC stink, wake bounce, plant
        // shake, Tall-nut damage stages, state animations) are NOT part of Sprite.Transform, so the
        // number never chases animated ink. Only zombies still read the live ink AABB (unchanged).
        float centerX, centerY;
        if (!isZombie)
        {
            if (_stableHealthAnchorValid && Sprite != null)
            {
                var mapped = Sprite.Transform * _stableHealthAnchorLocal;
                // Pool plants bob by +/-2 logical px through Sprite._floatingOffsetY (pure idle
                // float of the whole sprite). The all-static readout stays still on the anchored
                // body, just as Cattail's R156 root anchor already did. A Bungee-carried plant
                // still follows its carrier (BungeeCarrierHandle != 0 keeps all transform offsets).
                if (State.BungeeCarrierHandle == 0)
                    mapped.Y -= Sprite.FloatingOffsetY;
                centerX = mapped.X;
                centerY = mapped.Y;
            }
            else
            {
                // Only reachable if the initial idle ink could not be read (missing textures).
                centerX = HealthOverlayRules.PlantBodyCoreCenterX;
                centerY = HealthOverlayRules.PlantBodyCoreCenterY;
            }
        }
        else if (State.GraveRising && _graveRiseHealthAnchorValid)
        {
            // v1.0.23: fixed at the final-emergence coordinate for the whole GraveRising phase.
            // The pool waterline clip / underground alt shift never re-enters this centre.
            centerX = _graveRiseHealthAnchorLocal.X;
            centerY = _graveRiseHealthAnchorLocal.Y;
        }
        else if (Sprite != null && Sprite.TryGetCurrentInkBounds(out var ink) && ink.Size.X > 0.5f && ink.Size.Y > 0.5f)
        {
            // Including the exact tick GraveRising turns false: cached anchor was invalidated above,
            // so the label immediately resumes following the live ink centre (all zombies/bungee).
            centerX = ink.Position.X + ink.Size.X * 0.5f;
            centerY = ink.Position.Y + ink.Size.Y * 0.5f;
        }
        else
        {
            centerX = State.Definition.VisualRootOffsetX + 30f;
            centerY = State.Definition.VisualRootOffsetY + 20f;
        }
        var inkRect = label.LocalInkRect;
        var halfWidth = inkRect.Size.X * 0.5f;
        var halfHeight = inkRect.Size.Y * 0.5f;
        // v1.0.0: Bungee carrier / still-carried sky-drop cargo use their real drawn centre while in
        // the air. Their label must not be clamped to the viewport edges (the old top clamp turned an
        // off-screen altitude -3000 actor into a "ghost" at the top-right) and is hidden until its
        // own ink block actually overlaps the visible area. Grounded phases keep the old placement.
        var actualScreenPosition = isZombie &&
            HealthOverlayRules.IsBungeeAirborneForHealthOverlay(State.IsBungeeZombie, State.Altitude, State.BungeeDropImmune);
        // Horizontal limits follow the LIVE visible span: 4:3 = [2,798], 16:9 wide = [-131,931].
        // Vertical limit is derived from the same 2..598 visible area. Normal actors are clamped to
        // it for anti-offscreen; plants stay on their stable body core; airborne Bungee is gated above.
        var placement = HealthOverlayRules.PlaceHealthLabel(
            State.X + centerX, State.Y + centerY, halfWidth, halfHeight,
            overlayHost.HealthOverlayLeftLimit, overlayHost.HealthOverlayRightLimit, actualScreenPosition);
        label.PlaceCentered(new Vector2(placement.CenterX, placement.CenterY));
        return placement.Visible;
    }

    /// <summary>r123: called at the very end of SyncVisualFrame after every sprite cursor, pose,
    /// overlay, tint and clip for this frame is final. ZombieActor uses it to keep the attached
    /// pool-rise seaweed particle systems on their host track points (in local draw space).</summary>
    protected virtual void AfterVisualState() { }

    /// <summary>r122/r127: which attached heads of a multiHead shooter really fire in this
    /// volley. Original LaunchThreepeater only restarted anim_shooting1/3 when the adjacent
    /// row existed (row0 had no rowAbove, row5 no rowBelow); r127 edge-lane compensation maps
    /// that outward head's projectile onto the shooter's own row instead of dropping it, so
    /// the head really fires and must play its anim_shootingN clip on the same tick and at the
    /// same rate as the other two (same data offsets + live RowCount for 5/6-row boards). Only
    /// an invalid shooter row leaves a head silent. Null for any non-multiHead shooter.</summary>
    private bool[]? MultiHeadRowAllowed(ShootDefinition? shoot)
    {
        if (shoot is null || !string.Equals(shoot.Layer, "multiHead", StringComparison.OrdinalIgnoreCase))
            return null;
        var layers = State.Definition.Reanim?.AttachmentLayers;
        if (layers is null || layers.Count == 0)
            return null;
        var allowed = new bool[layers.Count];
        for (var i = 0; i < layers.Count; i++)
            allowed[i] = MultiRowFireRules.HeadFires(State.Row, layers[i].RowOffset, Host.RowCount);
        return allowed;
    }

    /// <summary>W5 M1 PlantDrawHeightOffset: static plant/cell offset plus PlantFlowerPotHeightOffset(seed,1)
    /// when a live FlowerPot is under a different seed (Plant.cpp 3576-3580). The pot's own +26
    /// already lives in PlantDrawHeightOffsetY; FlowerPotHeightOffsetY is -5 default, -10 Chomper/
    /// Plantern and 0 Scaredy-shroom (3486-3536 at scale 1).</summary>
    protected static float PlantDrawHeightOffsetFor(ActorInstance state, IActorHost host)
    {
        // R85 REVIEW21-MECH-01: Plant::Draw uses the invariant mPlantCol, not moving mX.
        // Squash jumps from its pot(4,2) to landing column 5; using dynamic geometry here
        // dropped the original pot's FlowerPotHeightOffsetY (-5) for the airborne/landing tail.
        // CellColumn(state) reads stored PlantCellColumn (ad-hoc fallback only when unset).
        var column = PlantStackRules.CellColumn(state);
        var height = state.Definition.PlantDrawHeightOffsetAt(state.Row, column);
        if (state.IsPreview || state.Definition.HasComponent("flowerpot"))
            return height;
        if (host.HasFlowerPotAt(column, state.Row))
            height += state.Definition.FlowerPotHeightOffsetY;
        return height;
    }

    /// <summary>r118: original PlantDrawHeightOffset doFloating (Plant.cpp:3543-3572): every
    /// non-flying plant standing on a pool square (LilyPad itself and the plant on top of it)
    /// floats +-2px by sin(row*PI + col*PI*.25 + (mMainCounter%200)*2PI/200). Presentation-only.</summary>
    private void ApplyPoolFloatingOffset()
    {
        if (Sprite is null) return;
        if (State.IsZombie || State.IsPreview || !Host.IsWaterRow(State.Row))
        {
            Sprite.SetFloatingOffsetY(0f);
            return;
        }
        var column = BoardGeometry.PixelToGridX((int)MathF.Floor(State.X));
        var counter = Host.MainCounter;
        var phase = State.Row * MathF.PI + column * 0.25f * MathF.PI +
                    (counter % 200) * (2f * MathF.PI / 200f);
        Sprite.SetFloatingOffsetY(MathF.Sin(phase) * 2f);
    }

    /// <summary>R106/R108/R163 Zombie::DrawButter 6247-6295: original Cornpult_butter_splat.png
    /// (52x49) is drawn in screen pixels from the live attachment-track centre, then adjusted
    /// per zombie type exactly like the original. Keeping the overlay a direct Actor child is
    /// important: a Sprite child inherits Dancer/Backup 0.9 flip/shrink and LittleTrouble
    /// runtime scale, while DrawButter always draws a world-space sprite (only Garg/Redeye use
    /// their explicit 1.2 scale). Same relative Z as the body (0), last child while visible so
    /// it paints after ice/spotlight fronts as in Zombie::Draw; hidden at 0/death.</summary>
    private void SyncButterOverlay()
    {
        if (_butterSplatOverlay is not null && !GodotObject.IsInstanceValid(_butterSplatOverlay))
            _butterSplatOverlay = null;
        if (State is null || !State.IsZombie || Sprite is null)
        {
            if (_butterSplatOverlay is not null) _butterSplatOverlay.Visible = false;
            return;
        }
        // A forced-butter audit/debug state must not paint a splat over an already hidden
        // corpse or a stowed vehicle. Normal combat clears the counter on removal anyway.
        var show = State.ButteredCounter > 0 && State.IsAlive && Sprite.Visible && !State.ImmediateBodyRemoval && !State.AshDeathStarted;
        if (_butterSplatOverlay is null)
        {
            if (!show) return;
            var texture = ActorShadow.LoadTexture(Assets.RootPath, "reanim/textures/reanim/Cornpult_butter_splat.png");
            if (texture is null) return;
            _butterSplatOverlay = new Sprite2D
            {
                Name = "DrawButter", Texture = texture, Centered = false, ZIndex = 0,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            AddChild(_butterSplatOverlay);
        }
        if (!show)
        {
            _butterSplatOverlay.Visible = false;
            return;
        }
        if (Sprite.Body is not { } body)
        {
            _butterSplatOverlay.Visible = false;
            return;
        }

        // Zombie::DrawButter branch order. Newspaper picks the gasp-pose lookup track only in
        // PHASE_NEWSPAPER_MADDENING (port StateMaddending); StateMad falls back to anim_head1.
        // Catapult has no anim_head1: its driver lives at Zombie_catapult_driver_head.
        string track;
        if (State.Definition.Newspaper is not null && State.State == NewspaperComponent.StateMaddending)
            track = "anim_head_look";
        else if (State.IsCatapultZombie)
            track = "Zombie_catapult_driver_head";
        else
            track = "anim_head1";
        // Vanilla ApplyButter rejects Zomboni and Boss before DrawButter could be reached. The
        // R163 forced-display path gives them a visible head anchor from their own body
        // reanimation instead of drawing the splat at the Sprite origin.
        if (!body.HasTrack(track))
        {
            if (State.Definition.HasComponent("zamboni") && body.HasTrack("Zombie_head"))
                track = "Zombie_head";
            else if (State.IsBossZombie && body.HasTrack("Boss_head"))
                track = "Boss_head";
        }
        if (!body.HasTrack(track))
        {
            _butterSplatOverlay.Visible = false;
            return;
        }
        var offset = new Vector2(-29f, -36f);
        var splatScale = 1f;
        switch (State.Definition.LegacyId.ToUpperInvariant())
        {
            case "POGO_ZOMBIE":
                offset.Y -= 5f;
                break;
            case "GARGANTUAR":
            case "REDEYE_GARGANTUAR":
                offset += new Vector2(-5f, -15f);
                splatScale = 1.2f;
                break;
            case "ZOMBIE_SQUASH_HEAD":
                offset += new Vector2(6f, -9f);
                break;
            case "ZOMBIE_WALLNUT_HEAD":
                offset += new Vector2(-6f, -1f);
                break;
            case "ZOMBIE_TALLNUT_HEAD":
                offset += new Vector2(-24f, -39f);
                break;
        }
        // GetTrackCenterLocal includes the body reanim current pose. Sprite.ToGlobal carries
        // the visual-root offset, runtime/Dancer scale, mirror flip, altitude and Dolphin draw
        // offsets already on Sprite. Convert back into this Actor-relative draw space so the
        // butter texture itself stays an unscaled screen-space 52x49 (or Garg 1.2x) image.
        var worldCenter = Sprite.ToGlobal(body.GetTrackCenterLocal(track));
        _butterSplatOverlay.Position = ToLocal(worldCenter) + offset;
        _butterSplatOverlay.Scale = new Vector2(splatScale, splatScale);
        _butterSplatOverlay.Modulate = new Color(1f, 1f, 1f, WaveSpawnFadeAlpha);
        _butterSplatOverlay.Visible = true;
        if (_butterSplatOverlay.GetIndex() != GetChildCount() - 1)
            MoveChild(_butterSplatOverlay, GetChildCount() - 1);
    }

    /// <summary>
    /// Zombie::GetHelmDamageIndex / GetShieldDamageIndex + TakeHelmDamage / TakeShieldDamage
    /// + DropHelm / DropShield presentation (r24-assets-evidence/ref/Zombie.cpp:5804-5864,
    /// 7624-7807). Reads the live armor health from ActorInstance every visual sync; stage
    /// thresholds, override symbols/files, hides/restores and the drop particle all come
    /// from Definition.ArmorAppearance. No actor, legacy or level id is consulted.
    /// </summary>
    private void ApplyArmorAppearance()
    {
        if (Sprite is null || State.Definition.ArmorAppearance is not { } armor)
            return;
        ApplyArmorLayer(armor.Helmet, "helmet", State.HelmetHealth, State.HelmetMaxHealth,
            ref _helmetStage, ref _helmetDepletedApplied, State.HelmetDropParticleSuppressed);
        ApplyArmorLayer(armor.Shield, "shield", State.ShieldHealth, State.ShieldMaxHealth,
            ref _shieldStage, ref _shieldDepletedApplied, State.ShieldDropParticleSuppressed);
    }

    private void ApplyArmorLayer(ArmorLayerAppearanceDefinition? layer, string slot, int health, int maxHealth,
        ref int appliedStage, ref bool depletedApplied, bool suppressDropParticle)
    {
        if (layer is null || Sprite is null || maxHealth <= 0)
            return;
        if (health <= 0)
        {
            if (!depletedApplied)
            {
                depletedApplied = true;
                ApplyArmorDepleted(layer, slot, suppressDropParticle);
            }
            return;
        }
        if (depletedApplied)
            return;

        var damageIndex = layer.DamageIndexFor(health, maxHealth);
        if (damageIndex == appliedStage)
            return;
        appliedStage = damageIndex;
        if (damageIndex <= 0)
            return;
        if (layer.FindStage(damageIndex) is not { } stage || string.IsNullOrWhiteSpace(stage.ImageSymbol))
        {
            GD.PushWarning($"ARMOR {slot}: no stage {damageIndex} image declared for {State.ActorId.Value}");
            return;
        }
        if (!Sprite.SetTrackImageOverride(layer.Track, stage.ImageSymbol))
            GD.PushWarning($"ARMOR {slot}: image override '{stage.ImageSymbol}' on track '{layer.Track}' failed for {State.ActorId.Value}");
    }

    private void ApplyArmorDepleted(ArmorLayerAppearanceDefinition layer, string slot, bool suppressDropParticle)
    {
        if (Sprite is null || layer.Depleted is not { } depleted)
            return;
        // Original order: hide the armor track prefix permanently, show the underlying
        // tracks (anim_hair), then add the drop particle at the armor track centre.
        Sprite.HideTracksWithPrefixLocked(depleted.HideTrackPrefixes);
        Sprite.HideTracksLocked(depleted.HideTracks);
        Sprite.ShowTracksWithPrefix(depleted.ShowTrackPrefixes);
        // DropHelm/DropShield skip AddPvzpParticle when the hit carries DoesntLeaveBody.
        if (suppressDropParticle)
            return;
        var track = string.IsNullOrWhiteSpace(depleted.ParticleTrack) ? layer.Track : depleted.ParticleTrack;
        Vector2? fixedActorOrigin = depleted.ParticleActorOffsetX is { } ox && depleted.ParticleActorOffsetY is { } oy
            ? new Vector2(State.X + ox, State.Y + oy) : null;
        SpawnArmorDropParticle(depleted.Particle, track, slot, fixedActorOrigin);
    }

    /// <summary>
    /// r105: converts a point in the Sprite's local draw space (for example a reanim body
    /// track centre) to the actor layer's stage/world space. LimbParticleState.X/Y, the
    /// particle node's Position, Actor.Position and State.X/Y all live in this ONE space:
    /// the parent layer's local coordinates. In a LevelScene battle that is the 800x600
    /// content world (16:9 root offset 133 is NOT part of it). The old Sprite.ToGlobal()
    /// value was viewport-global; writing it back into Position after a 100 Hz step added
    /// the widescreen content offset a second time (+133 at 16:9). Off-tree callers keep
    /// the same layer-local math (Actor.Position == State.X/Y).
    /// </summary>
    protected Vector2 SpritePointToStageWorld(Vector2 spriteLocalPoint)
    {
        var parent = GetParent();
        if (IsInsideTree() && Sprite is not null && Sprite.IsInsideTree() && parent is CanvasItem parentCanvas)
            return parentCanvas.GetGlobalTransform().AffineInverse() * Sprite.ToGlobal(spriteLocalPoint);
        var basis = Sprite?.Transform ?? Transform2D.Identity;
        return new Vector2(State.X, State.Y) + basis * spriteLocalPoint;
    }

    /// <summary>W4: original Zombie::GetTrackPosition (GetTrackMatrix × half-cel centre +
    /// mPosX/mPosY, source Zombie.cpp 9565-9580) in stage/world space. False when this actor
    /// has no body player or the track does not exist.</summary>
    public bool TryGetBodyTrackCenterStageWorld(string track, out Vector2 world)
    {
        world = default;
        if (Sprite?.Body is not { } body || string.IsNullOrWhiteSpace(track) || !body.HasTrack(track))
            return false;
        world = SpritePointToStageWorld(body.GetTrackCenterLocal(track));
        return true;
    }

    /// <summary>
    /// Original DropHelm: AddPvzpParticle(GetTrackPosition(armorTrack), mRenderOrder + 1).
    /// The particle belongs to the app particle layer, not to the walking actor: it is
    /// parented beside the actor and samples Host.Tick so it survives actor death and
    /// advances identically at every render FPS.
    /// </summary>
    private void SpawnArmorDropParticle(LimbParticleDefinition? spec, string track, string slot, Vector2? fixedActorOrigin = null)
    {
        if (spec is null || Sprite is null)
            return;
        var texture = LimbParticleTextures.Load(spec.Image, Assets);
        if (texture is null)
        {
            GD.PushWarning($"ARMOR {slot}: drop particle texture missing: {spec.Image}");
            return;
        }

        var local = Vector2.Zero;
        // Same contract as ZombieActor's limb drops: GetTrackCenterLocal mirrors the
        // original GetTrackPosition (track pivot including the image half-cel).
        if (Sprite.Body is { } body && !string.IsNullOrWhiteSpace(track) && body.HasTrack(track))
            local = body.GetTrackCenterLocal(track);
        // r105: stage-world coordinates (actor layer local, same space as State.X/Y).
        var world = fixedActorOrigin ?? SpritePointToStageWorld(local);

        var node = new LimbParticleNode
        {
            Name = $"ArmorDropParticle_{slot}_{track}",
            ManualStep = false,
        };
        node.Configure(texture, LimbParticleState.Spawn(spec, world.X, world.Y, _armorDropRng));
        node.ConfigureTickDriven(Host, Host.Tick);

        var parent = GetParent();
        if (parent is not null)
        {
            parent.AddChild(node);
            // world is already in the parent layer's local space; GlobalPosition here would
            // re-apply the 16:9 content-root offset (r105).
            node.Position = world;
        }
        else
        {
            AddChild(node);
            node.Position = world - new Vector2(State.X, State.Y);
        }
        node.ZIndex = ZIndex + 1;
    }

    public virtual void ApplyVisualState() { }

    /// <summary>R163 audit/mod hook: force the buttered presentation on for any live zombie,
    /// including types that the untouched vanilla ApplyButter immunity gates reject. This is an
    /// explicit display trigger (never called by combat): the normal 400-tick countdown still
    /// runs, and the shared IsImmobilizied simulation gate then holds the pose. Returns false
    /// for non-zombies and for the six data-only definitions that own no ActorSprite.</summary>
    public bool ApplyButterForDisplay(int ticks = 400)
    {
        if (State is null || !State.IsZombie || !State.IsAlive || Sprite is null || ticks <= 0)
            return false;
        State.ButteredCounter = Math.Max(State.ButteredCounter, ticks);
        SyncVisualFrame();
        return true;
    }

    /// <summary>
    /// r113: start the wave entrance fade at alpha 0 on this simulation tick. Called by the
    /// scene bridge only for a live zombie from SpawnWave while the 16:9 stage is active - once
    /// at spawn for the first zombie and at ReleaseStagedActor for r109 staggered followers.
    /// </summary>
    public void BeginWaveSpawnFade()
    {
        if (State is null || !State.IsZombie || State.IsPreview)
            return;
        _waveSpawnFadeTicks = 0;
        ApplyWaveSpawnFadeToLocalLayers();
    }

    /// <summary>Advance exactly one simulation tick; render frames never call this.</summary>
    private void AdvanceWaveSpawnFadeTick()
    {
        // v1.1.3 V113: the wave spawn fade belongs to the zombie's scene-gated
        // presentation tail (1051 Zombie::Update 4198-4215 doUpdate). Bridge.Tick still
        // runs in SCENE_LEVEL_INTRO phases, so a frozen actor must not keep fading there.
        if (_animationsFrozen)
            return;
        if (_waveSpawnFadeTicks < 0)
            return;
        if (_waveSpawnFadeTicks < WaveSpawnFadeRules.DurationTicks)
            _waveSpawnFadeTicks++;
        ApplyWaveSpawnFadeToLocalLayers();
    }

    private void ApplyWaveSpawnFadeToLocalLayers()
    {
        var alpha = WaveSpawnFadeAlpha;
        Sprite?.SetSpawnFadeAlpha(alpha);
        if (_butterSplatOverlay is not null && GodotObject.IsInstanceValid(_butterSplatOverlay))
            _butterSplatOverlay.Modulate = new Color(1f, 1f, 1f, alpha);
        ApplyWaveSpawnFadeToExtraLayers(alpha);
    }

    /// <summary>ZombieActor overrides this for its sibling ice/spotlight nodes (not Sprite children).</summary>
    protected virtual void ApplyWaveSpawnFadeToExtraLayers(float alpha) { }

    /// <summary>v1.0.21 Zombie.cpp 6217-6227/9314 Invisi-ghoul: the host says whether this
    /// battle zombie's body reanim and shadow are visible (previews always stay visible).</summary>
    private void ApplyInvisiGhoulVisibility()
    {
        if (State is null || !State.IsZombie || Sprite is null)
            return;
        var hide = Host is IActorHost host && !host.IsZombieBodyRenderVisible(State);
        Sprite.SetBodyHidden(hide);
        if (hide)
            Sprite.SetShadowVisible(false);
    }

    /// <summary>
    /// Called by the scene bridge once before the actor node is freed. App-layer nodes that
    /// were spawned as siblings (limb particles) must outlive the actor: subclasses hand any
    /// still-ticking manual nodes to an independent clock here instead of orphaning them.
    /// </summary>
    public virtual void PrepareForRemoval() { }

    /// <summary>Advance the actor's AI for exactly one 100 Hz tick (LevelScene owns the clock).</summary>
    public void Tick()
    {
        AdvanceWaveSpawnFadeTick();
        ActorSimulation.Step(State, Host);
        // Animation drives the release even in a headless SeekTo loop where no _Process runs.
        SyncVisualFrame();
        OnSimulationTick();
    }

    public void Tick(IActorHost host)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        AdvanceWaveSpawnFadeTick();
        ActorSimulation.Step(State, Host);
        if (State is null || _animationsFrozen)
        {
            OnSimulationTick();
            return;
        }
        ApplyVisualState();
        ApplyInvisiGhoulVisibility();
        // The bridge runs this at 100 Hz, while _Process runs full visual sync once per
        // rendered frame. Keep the simulation-visible shot release and the one state field
        // that simulation reads back from presentation on every tick; the rest of the
        // sprite/tint/health-overlay presentation is coalesced into the render frame.
        // (Headless Tick() below still runs the full visual sync for deterministic probes.)
        var shoot = State.ActiveShoot ?? State.Definition.Shoot;
        // v1.1.0 G01: 1051 Plant::Update 2880-2902 does not run UpdateAbilities during the
        // seed-chooser / preview cutscene, so UpdateShooting never reaches Shoot()/the timed
        // release. Simulation steps are already frozen for on-board plants outside
        // SCENE_PLAYING; this guard also stops a shot that was already mid-release when the
        // previous battle ended (survival repick) from emitting a projectile during the intro.
        // Preview/off-board actors never own a release; Battle keeps the exact old path.
        if (!Host.BattlePhaseActive)
        {
            _wasShotActive = State.ShotActive && shoot is not null;
            OnSimulationTick();
            return;
        }
        var headRowAllowed = MultiHeadRowAllowed(shoot);
        if (Sprite is not null && shoot is not null && State.ShotReleasePending &&
            Sprite.SeekShootFrame(shoot, State.PendingShotFrame, State.PendingShotGeneration, headRowAllowed))
        {
            var hasMuzzle = Sprite.TryGetMuzzleLocal(out var releaseMuzzle);
            var hasFixedOrigin = shoot.OriginX is not null && shoot.OriginY is not null;
            if (hasMuzzle || hasFixedOrigin)
            {
                if (hasMuzzle) State.SetVisualMuzzle(releaseMuzzle.X, releaseMuzzle.Y);
                ActorSimulation.ReleaseShot(State, Host,
                    hasMuzzle ? releaseMuzzle.X : 0f, hasMuzzle ? releaseMuzzle.Y : 0f);
            }
        }
        if (State.ShotActive && shoot is not null && Sprite is not null)
            Sprite.SeekShootFrame(shoot, State.ShotFrame, State.ShotGeneration, headRowAllowed);
        else if (_wasShotActive && Sprite is not null)
            Sprite.EndShootSeek(shoot);
        _wasShotActive = State.ShotActive && shoot is not null;
        if (Sprite is not null && Sprite.TryGetMuzzleLocal(out var muzzle))
        {
            State.SetVisualMuzzle(muzzle.X, muzzle.Y);
            if (State.ShotReleasePending)
                ActorSimulation.ReleaseShot(State, Host, muzzle.X, muzzle.Y);
        }
        // ZombieActor.ApplyCatapultVisual writes this simulation-read ownership flag as a
        // side effect of visual sync. Preserve the exact tick-time value for catapults.
        if (State.IsCatapultZombie)
            State.ComponentOwnsWalk = State.State is CatapultComponent.StateLaunching or CatapultComponent.StateReloading;
        OnSimulationTick();
    }

    /// <summary>After the fixed 100 Hz step/sync; subclasses advance tick-driven particles.</summary>
    protected virtual void OnSimulationTick() { }

    public bool ApplyDamage(int amount, DamageKind kind = DamageKind.Normal, DamageFlags flags = DamageFlags.None) =>
        ActorSimulation.ApplyDamage(State, amount, kind, Host, flags);

    public bool ApplyChill(int ticks, float speedFactor = 0.4f) =>
        ActorSimulation.ApplyChill(State, ticks, speedFactor);

    public void Remove() => ActorSimulation.Remove(State, Host);

    public void SetAiEnabled(bool enabled) => AiEnabled = enabled;

    /// <summary>
    /// House-entry gate: Plant::Update 0x463E40 and normal Zombie::Update 0x52AE60 return
    /// immediately when the app scene is SCENE_ZOMBIES_WON; only the winner zombie
    /// (mFromWave == -4) and cutscene layers keep advancing. The game scene owns the
    /// actual gate (bridge.Tick stops); this freezes the presentation-side auto clocks
    /// that are otherwise driven by Godot _Process (plant idle reanim, companions, flash
    /// visuals) and preserves every cursor for an optional unfreeze.
    /// </summary>
    public virtual void SetAnimationsFrozen(bool frozen)
    {
        // v1.1.3 V113: outside SCENE_PLAYING the source does not run Plant::Update /
        // Zombie::Update, and every reanimation owned by the actor (idle body, head,
        // shoot head, blink, sleeping Zzz, glow, magnet/fuse clips, attached heads and
        // companions) only advances through Plant::UpdateReanim / Zombie::UpdateReanim.
        // Freeze the whole presentation clock, not just Body/Head: ActorSprite stops its
        // own players; this level also holds the ReanimPlayers that are direct actor
        // children (e.g. the sleeping Reanimation). Calling with true again re-syncs
        // players lazily attached while the actor stays frozen; false is idempotent.
        if (_animationsFrozen == frozen && !frozen)
            return;
        _animationsFrozen = frozen;
        Sprite?.SetAnimationsFrozen(frozen);
        for (var i = 0; i < GetChildCount(); i++)
        {
            // OneShotReanimEffect / LimbParticleNode / AshCorpseNode are global
            // EffectSystem effects, not actor reanimations: only a direct ReanimPlayer
            // child belongs to the actor's gated update (PlantActor's SleepReanimation).
            if (GetChild(i) is ReanimPlayer player && GodotObject.IsInstanceValid(player))
                player.SetFrozen(frozen);
        }
    }

    /// <summary>Choose the same original idle variant for a battle actor whose AI is disabled.</summary>
    public void EnsureIdle() => ActorSimulation.ChooseIdle(State, Host);

    public virtual void OnShot() { }

    public virtual void OnShieldBroken() { }

    /// <summary>Original DropArm; the scene bridge forwards the simulation event.</summary>
    public virtual void OnArmDropped() { }

    /// <summary>Original DropHead; the scene bridge forwards the simulation event.</summary>
    public virtual void OnHeadDropped() { }

    public virtual void OnActorEvent(in ActorEvent evt)
    {
        if (evt.ActorHandle != State.Handle)
            return;
        switch (evt.Type)
        {
            case ActorEventType.Shot:
                OnShot();
                break;
            case ActorEventType.Died:
                ApplyVisualState();
                break;
            case ActorEventType.ArmDropped:
                OnArmDropped();
                break;
            case ActorEventType.HeadDropped:
                OnHeadDropped();
                break;
            case ActorEventType.ChewEffect:
                // Target-plant event emitted at the zombie eat reanim timed events
                // (AnimateChewEffect 0x52BB40). Only the 25-tick additive countdown is
                // refreshed here; the 4-tick EatPlant bite already set RecentlyEaten.
                State.RefreshEatenFlash(evt.A > 0 ? evt.A : 25, Host.Tick);
                ApplyVisualState();
                break;
            case ActorEventType.Particle:
                // r54 generic component-driven particle request: evt.Text = particles.json key,
                // evt.A = ZIndex, evt.X/Y = world position already resolved by the component.
                SpawnActorParticle(evt.Text, evt.X, evt.Y, evt.A);
                break;
            case ActorEventType.OneShotReanim:
                SpawnOneShotReanim(evt.Text, evt.X, evt.Y, evt.A, evt.Attached);
                break;
        }
    }

    /// <summary>
    /// Spawn one original 100 Hz particle system (particles.json) as a sibling of the actor
    /// under the same parent: it survives the owner being removed and samples Host.Tick
    /// (the bridge also syncs ParticleEffectNodes at the end of every 100 Hz bridge tick).
    /// Shared by every actor type; no per-actor or per-level switch.
    /// </summary>
    /// <summary>W4 Z_18: one-shot effect reanim (AddReanimation / AddAttachedReanim). Tick-driven
    /// by Host.Tick and removed when its timeline finishes. Text format reanim|animation|rateFps|loop.</summary>
    protected OneShotReanimEffect? SpawnOneShotReanim(string spec, float worldX, float worldY, int zIndex, bool attached = false)
    {
        if (string.IsNullOrWhiteSpace(spec)) return null;
        var parts = spec.Split('|');
        if (parts.Length < 4) return null;
        var reanim = parts[0];
        var animation = parts[1];
        _ = float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var rate);
        if (rate <= 0f) rate = 12f;
        var loop = parts[3] == "1";
        var node = new OneShotReanimEffect { Name = $"OneShotReanim_{reanim}_{_particleOrdinal++}", ZIndex = ParticleCanvasZ(zIndex), ZAsRelative = !IsTopCanvasParticleZ(zIndex) };
        if (!node.Configure(Assets, reanim, animation, rate, loop)) { node.QueueFree(); return null; }
        var parent = GetParent();
        if (parent is not null && IsInsideTree()) { parent.AddChild(node); node.Position = new Vector2(worldX, worldY); }
        else { AddChild(node); node.Position = new Vector2(worldX - State.X, worldY - State.Y); }
        node.Begin(() => Host.Tick, Host.Tick);
        if (attached)
        {
            // R19: source AddAttachedReanim follows raw mPos; the event already carries the
            // world anchor (actor.X-11, actor.Y). Pass its offset from this actor so the node can
            // follow whenever the actor raw Position updates (SyncVisualFrame / _Process).
            node.Follow(this, new Vector2(worldX - State.X, worldY - State.Y));
            _attachedOneShots.Add(node);
        }
        return node;
    }

    protected ParticleEffectNode? SpawnActorParticle(string particle, float worldX, float worldY, int zIndex)
    {
        if (string.IsNullOrWhiteSpace(particle))
            return null;
        if (!ParticleCatalog.TryGet(particle, out var definition))
        {
            GD.PushWarning($"ACTOR particle system '{particle}' not found for {State.ActorId.Value}");
            return null;
        }
        var ordinal = _particleOrdinal++;
        var seed = unchecked((uint)State.Handle * 2654435761u ^ (uint)(Host.Tick + 1) * 2246822519u ^ (uint)ordinal * 3266489917u);
        var state = new ParticleEffectState(definition, worldX, worldY, seed);
        var node = new ParticleEffectNode { Name = $"ParticleEffect_{particle}_{ordinal}", ZIndex = ParticleCanvasZ(zIndex), ZAsRelative = !IsTopCanvasParticleZ(zIndex) };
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
            node.Position = new Vector2(-State.X, -State.Y);
        }
        return node;
    }

    /// <summary>
    /// R17-M01/M02: actor particle z families:
    ///  - source TOP=400000 and legacy stride-10 sentinels 44/45 → LevelLayerZ.TopParticle591
    ///    (same z as CursorPreview; preview is earlier tree sibling).
    ///  - source FOG or above (>= ZOrder.Fog=500000; Plantern 500001=FOG+1) → AboveFog594,
    ///    strictly above FogLayer/Storm593 and below TopUi595.
    /// Both absolute families use ZAsRelative=false (root-level; no parent/actor offset).
    /// Row-relative particle z (ZombieEffectZ etc.) stays a relative local ZIndex.
    public static bool IsAboveFogCanvasParticleZ(int zIndex) => zIndex >= ZOrder.Fog;
    public static bool IsTopCanvasParticleZ(int zIndex) =>
        zIndex >= ZOrder.UiBottom || zIndex is 44 or 45;

    public static int ParticleCanvasZ(int zIndex) =>
        IsAboveFogCanvasParticleZ(zIndex) ? LevelLayerZ.AboveFog :
        IsTopCanvasParticleZ(zIndex) ? LevelLayerZ.TopParticle : Math.Clamp(zIndex, -4096, 4096);

    /// <summary>
    /// The single spawn path for battle and preview. The scene bridge only supplies
    /// position/row/host; the actor owns its state after this call.
    /// </summary>
    public static Actor Spawn(
        ActorId id,
        ActorCatalog catalog,
        ReanimAssetLibrary assets,
        float worldX,
        float worldY,
        int row,
        int column = 0,
        bool aiEnabled = true,
        bool isPreview = false,
        IActorHost? host = null,
        long handle = 0,
        string? idleAnimation = null,
        IReadOnlyList<string>? hideTracks = null,
        Node? parent = null,
        bool rollInitializeSpawnX = false,
        bool isFlagWave = false,
        ActorPreviewPositionResolver? previewPosition = null,
        long relatedLeaderHandle = 0,
        int summonSlot = -1,
        float zombieScale = 1f,
        int zombieHealthDivisor = 1,
        float groanPitchMin = 0f,
        float groanPitchMax = 0f,
        int bodyHealthOverride = 0,
        bool previewPoolAppearance = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(assets);
        if (!catalog.TryGet(id, out var definition))
            throw new KeyNotFoundException($"Unknown actor id '{id}'.");

        host ??= new NullActorHost();
        if (handle == 0)
            handle = Interlocked.Increment(ref _nextHandle);

        var state = ActorSimulation.Spawn(catalog, definition, handle, worldX, worldY, row, column,
            aiEnabled, host, isPreview, rollInitializeSpawnX, isFlagWave, previewPosition,
            relatedLeaderHandle, summonSlot, zombieScale, zombieHealthDivisor, groanPitchMin, groanPitchMax,
            bodyHealthOverride, previewPoolAppearance);

        // bodyHealthOverride is applied inside ActorSimulation.Spawn before component OnSpawn.

        Actor actor = definition.Kind == ActorKind.Plant ? new PlantActor() : new ZombieActor();
        actor.Bind(state, catalog, assets, host, hideTracks, idleAnimation);
        parent?.AddChild(actor);
        return actor;
    }
}

public sealed partial class ReanimActorSprite : ActorSprite
{
}
