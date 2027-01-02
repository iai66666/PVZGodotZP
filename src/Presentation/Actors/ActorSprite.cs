using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Base visual layer ("Sprite") for every actor. It owns the reanim body, the
/// optional head attachment layer, the optional companion layer, appearance tracks
/// and the real animated muzzle. Both battle and preview instantiate this class.
/// </summary>
public abstract partial class ActorSprite : Node2D
{
    private ReanimVisualDefinition? _visual;
    private MuzzleDefinition? _muzzle;
    private AppearanceDefinition? _appearance;
    private ArmorAppearanceDefinition? _armorAppearance;
    private ShadowDefinition? _shadowSpec;
    private ActorShadow? _shadow;
    private bool _stageIsNight;
    private bool _usesNightShadow;
    private float _shadowStageFactor = 1f;
    // v1.0.16: Plant::DrawShadow 3961-3966 flying-plant gate (Coffee Bean). The shadow spec and
    // node still exist; visibility is suppressed while a normal-position or pumpkin top plant
    // shares the cell. Kept separate from SetShadowVisible so Actor.SyncVisualFrame's per-frame
    // SetShadowVisible(State.IsAlive) cannot re-enable it.
    private bool _shadowSuppressed;
    private bool _shadowVisibleRequested = true;
    /// <summary>v1.0.21 Invisi-ghoul: hides the body/head/companion draw players while
    /// keeping the Sprite root alive so ice traps, butter and attached effects still draw.</summary>
    private bool _bodyHidden;
    private string _bodyAnimation = string.Empty;
    private string _headAnimation = string.Empty;
    private string _attachmentTrack = string.Empty;
    private int _headBaseFrame;
    private Vector2 _lastMuzzle;
    private bool _hasMuzzle;
    private bool _shootPlaying;
    private ReanimPlayer? _shootPlayer;
    private float _lastShootFrame = float.NaN;
    private int _lastShootGeneration = -1;
    // R119: set whenever any ActorSprite body seek actually invokes the source per-100Hz
    // blend decrement. ZombieActor.ApplyVisualState resets this mark before its core visual
    // update and, if set, stamps its _lastBodyBlendHostTick with Host.Tick. That single guard
    // makes a later same-tick frozen Sync (ApplyButterToActor/ice) idempotent for every body
    // seek path (eat, walk, climb, vault, timed clips, death, snorkel...), while switched
    // StartBlend snapshots which do not decrement leave the mark clear for the frozen branch.
    private bool _bodyBlendSteppedInCurrentApply;
    public void ResetBodyBlendStepMark() => _bodyBlendSteppedInCurrentApply = false;
    public void MarkBodyBlendStepped() => _bodyBlendSteppedInCurrentApply = true;
    public bool ConsumeBodyBlendStepMark()
    {
        var stepped = _bodyBlendSteppedInCurrentApply;
        _bodyBlendSteppedInCurrentApply = false;
        return stepped;
    }
    private void StepBodyBlendTickMarked()
    {
        if (Body is null) return;
        this.Body.StepBlendTick();
        _bodyBlendSteppedInCurrentApply = true;
    }
    private float _lastWalkSeekFrame = float.NaN;
    private float _lastEatNormalized = float.NaN;
    private float _lastDeathFrame = float.NaN;
    private float _lastVaultFrame = float.NaN;
    private float _lastTimedClipFrame = float.NaN;
    private string _lastTimedClip = string.Empty;
    // r122 pool-phase seek hand-off: per-clip normalized cursor last sampled by SeekSnorkelBodyFrame.
    // The anim_jumpinpool StartBlend(20) needs one StepBlendTick per new 100 Hz sample (source
    // Reanimation::Update runs once per board tick), never per repeated render sync.
    private string _lastSnorkelSeekClip = string.Empty;
    private float _lastSnorkelSeekTime = float.NaN;
    private bool _bodySeekControlled;
    private bool _headSeekControlled;
    // r113: the two independent whole-sprite alpha layers. Death/corpse fade stays the source
    // mZombieFade factor; the wave entrance fade is our 30-sim-tick 0->1 fade. Both compose
    // on this CanvasItem so Body, Head, Companion and any attached shadow inherit the product.
    private float _deathAlpha = 1f;
    private float _spawnFadeAlpha = 1f;
    private float _bodySpeed = 1f;
    private float _headSpeed = 1f;
    private Vector2 _basePosition;
    private float _drawHeightOffsetY;
    // v1.2.6 v1126-leftpeater-actor: persistent SEED_LEFTPEATER mirror (Plant::UpdateReanim
    // 2816-2820: aOffsetX += 80*aScaleX; aScaleX *= -1). The +80 offset is stored here instead
    // of mutating Position once, so every later ApplyDrawPosition (SetAltitude(0) runs from
    // PlantActor.ApplyVisualState every frame, plus draw-height/floating/squish updates) keeps
    // the source transform. _leftPeaterOffsetX uses the pre-mirror X scale exactly like source.
    private bool _leftPeaterMirror;
    private float _leftPeaterOffsetX;
    /// <summary>True when the SEED_LEFTPEATER reanim mirror is active on this sprite.</summary>
    public bool LeftPeaterMirror => _leftPeaterMirror;
    /// <summary>Mirror base X offset (80 * pre-mirror X scale); 0 for ordinary actors.</summary>
    public float LeftPeaterOffsetX => _leftPeaterOffsetX;
    // R50: dynamic PlantFlowerPotHeightOffset delta applied after Configure (FlowerPot covered/uncovered).
    private float _dynamicDrawHeightOffsetY;
    private Vector2 _dynamicShadowOffset;
    // R52: temporary shadow delta for a plant carried by Bungee (source Plant::Draw inside the
    // carrier-translated graphics moves its shadow together with the body).
    // r118: live PlantDrawHeightOffset doFloating sine component (non-flying plants on pool squares).
    // Added to the draw translation AND the DrawShadow offset parameter, never to State.Y.
    private float _floatingOffsetY;
    // r116 3-2: dynamic shadow offset delta relative to ShadowDefinition.Offset. Squash uses
    // it to keep Plant::DrawShadow's ground anchor while mY rises/falls (original adds
    // GridToPixelY(plantCol,row)-mY+5 to the shadow parameter). Zero for every other actor.
    private Vector2 _shadowOffsetDelta;
    private readonly HashSet<string> _lockedHidden = new(StringComparer.OrdinalIgnoreCase);
    // r116 3-3: attached plant head layers (Threepeater's three head copies). One player per
    // ReanimHeadLayerDefinition; they live on the same reanim definition as the body and are
    // positioned every frame by the body's attach track (original AttachToAnotherReanimation).
    private readonly List<ReanimPlayer> _extraHeads = new();
    private readonly List<int> _extraHeadBaseFrames = new();
    private float _idleSpeed = 1f;

    public IReadOnlyList<ReanimPlayer> ExtraHeads => _extraHeads;
    public ReanimPlayer? Body { get; private set; }
    public ReanimPlayer? Head { get; private set; }
    public ReanimPlayer? Companion { get; private set; }
    // r153 P_31: the inner normal plant draws the pumpkin's back group (Plant::Draw 4016-4023).
    private ReanimPlayer? _pumpkinBack;
    public ReanimPlayer? PumpkinBack => _pumpkinBack;
    public ReanimDefinition? BodyDefinition { get; private set; }
    public ReanimVisualDefinition? Visual => _visual;
    public bool HasMuzzle => _hasMuzzle;
    public Vector2 MuzzleLocal => _lastMuzzle;
    public bool AnimationsFrozen { get; private set; }
    /// <summary>Original mScaleZombie value this sprite was configured with (1 = ordinary).</summary>
    public float RuntimeZombieScale { get; private set; } = 1f;

    /// <summary>
    /// Scene-gate freeze for house-entry (Plant::Update 0x463E40 / Zombie::Update 0x52AE60
    /// skip non-winners while app scene != SCENE_PLAYING). Stops the body/head/companion
    /// auto-advance and this sprite's per-frame attachment work; the cursor is preserved.
    /// </summary>
    public void SetAnimationsFrozen(bool frozen)
    {
        AnimationsFrozen = frozen;
        SyncAnimationFreeze();
    }

    /// <summary>v1.0.12 Plant::Squish -> RemoveEffects/Plant::Animate mFrame=0: a squished plant
    /// must stop ALL reanim players (Body/Head/extraHeads/Companion) and this sprite's per-frame
    /// attachment/shoot work. AnimationsFrozen (house-entry gate) and the squished pose are
    /// independent OR inputs so unpausing never unfreezes a squished plant (and vice versa).</summary>
    private void SyncAnimationFreeze()
    {
        var frozen = AnimationsFrozen || _squishedPose;
        Body?.SetFrozen(frozen);
        Head?.SetFrozen(frozen);
        Companion?.SetFrozen(frozen);
        foreach (var extraHead in _extraHeads)
            extraHead.SetFrozen(frozen);
        // v1.1.3 V113: 1051 gates the whole Plant::Update / Zombie::Update (incl.
        // UpdateReanim) outside SCENE_PLAYING; every ReanimPlayer owned by the sprite
        // (shoot head, pumpkin back, blink layer, glow, bungee arms, tangle-kelp grab,
        // the balloon propeller nested under Body, Zombotany head, ...) must hold its
        // cursor too, not only the three main layers. One-shot/particle/global effect
        // nodes are not ReanimPlayer children here and stay on the EffectSystem clock.
        FreezeReanimDescendants(this, frozen);
        SetProcess(!frozen);
    }

    private static void FreezeReanimDescendants(Node node, bool frozen)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is null || !GodotObject.IsInstanceValid(child))
                continue;
            if (child is ReanimPlayer player)
            {
                player.SetFrozen(frozen);
                FreezeReanimDescendants(player, frozen);
            }
        }
    }

    public void Configure(
        ReanimVisualDefinition visual,
        ReanimAssetLibrary library,
        bool isZombie,
        AppearanceDefinition? appearance,
        AttachmentDefinition? attachment,
        MuzzleDefinition? muzzle,
        ShadowDefinition? shadow = null,
        ArmorAppearanceDefinition? armorAppearance = null,
        Vector2 visualRootOffset = default,
        bool stageIsNight = false,
        float drawHeightOffsetY = 0f,
        float runtimeZombieScale = 1f)
    {
        _visual = visual;
        _appearance = appearance;
        _armorAppearance = armorAppearance;
        _muzzle = muzzle;
        _shadowSpec = shadow;
        _shadowOffsetDelta = Vector2.Zero;
        _shadowSuppressed = false;
        _shadowVisibleRequested = true;
        _stageIsNight = stageIsNight;
        _attachmentTrack = attachment?.Track ?? string.Empty;
        // The actor root is the logical mPos (State.X/Y). Plants live at original mY=rowY
        // (r60); their static PlantDrawHeightOffset shifts only this body draw and the
        // data shadow parameter, never State.Y, collision or shot origins. Zombies add
        // their data-driven visual-root offset (r42/r60: Z_05 (9,-19), Z_08 (15,-24),
        // others (15,-8) = Zombie::UpdateReanim's body-overlay origin). The reanim
        // OffsetX/Y remain the extra art offset inside that overlay (e.g. P_05 +12,+12).
        _drawHeightOffsetY = drawHeightOffsetY;
        _dynamicDrawHeightOffsetY = 0f;
        _floatingOffsetY = 0f;
        _leftPeaterMirror = false;
        _leftPeaterOffsetX = 0f;
        RuntimeZombieScale = float.IsFinite(runtimeZombieScale) && runtimeZombieScale > 0f ? runtimeZombieScale : 1f;
        var totalScaleX = visual.ScaleX * RuntimeZombieScale;
        var totalScaleY = visual.ScaleY * RuntimeZombieScale;
        _basePosition = new Vector2(visual.OffsetX + visualRootOffset.X,
            visual.OffsetY + visualRootOffset.Y + drawHeightOffsetY);
        // r132 LittleTrouble: Zombie::UpdateReanim 5328-5368 uses mScaleZombie for BOTH the
        // overlay scale and the (30,120) pivot correction, plus the Football-only
        // anOffsetY += 20 - 20*s (data ReanimVisualDefinition.ZombieScaleOffsetY=20).
        // At runtime scale 1 this is byte-identical to the earlier visual.ScaleX/Y layout.
        // r92: Zombie::UpdateReanim (PvZ-Portable Zombie.cpp:5364-5365; local FUN_0052c310)
        // scales the body overlay around its (30,120) pivot:
        //   SetPosition(anOffsetX + 30 - 30*mScaleZombie, anOffsetY + 120 - 120*mScaleZombie).
        // visualRootOffset carries the scale-1 origin (anOffsetX, anOffsetY); scaled zombies
        // need the +(30*(1-s),120*(1-s)) pivot correction. The original mScaleZombie=.8 for
        // Z_09/Z_10 gave +(6,24); r94's user-preference product override displays them at .9,
        // giving +(3,12) (both keep the same fixed world pivot state+(45,112)). Only the Sprite
        // root moves: logical State.X/Y, collision and the DrawShadow world parameters
        // (GroundShadowWorldX/Y) stay unchanged. Plants keep their own Plant::Draw space, so
        // this is zombie-only.
        if (isZombie)
        {
            _basePosition.X += 30f * (1f - totalScaleX);
            _basePosition.Y += (120f + visual.ZombieScaleOffsetY) * (1f - totalScaleY);
        }
        Position = _basePosition;
        Scale = new Vector2(totalScaleX, totalScaleY);
        _squishedPose = false;
        _squishedDropY = 0f;
        _squishedRestoreScale = Scale;

        // Plant::DrawShadow is painted before the plant body at the same render order;
        // adding the shadow first keeps that exact order. Zombie::DrawShadow uses
        // RENDER_LAYER_GROUND+3, i.e. below the plant/zombie layers (data z = -2).
        if (!isZombie)
            BuildShadow(library);

        BodyDefinition = library.LoadDefinition(visual.Body);
        // Generic reanim image alias for a special-head override (newspaper madhead is not
        // present in Zombie_paper.json's images map; the alias is registered before first draw).
        if (!string.IsNullOrWhiteSpace(visual.PaperMadHeadImageSymbol) &&
            !string.IsNullOrWhiteSpace(visual.PaperMadHeadImageFile) &&
            !library.RegisterImageAlias(BodyDefinition, visual.PaperMadHeadImageSymbol, visual.PaperMadHeadImageFile))
            GD.PushWarning($"ActorSprite: paper madhead alias '{visual.PaperMadHeadImageSymbol}' was not registered for {Name}");
        RegisterArmorImageAliases(library);
        Body = CreatePlayer(BodyDefinition, visual.BodyIdle, "Body");
        // r123: track-attached particle systems (pool-rise seaweed) resolve particles.json images
        // through the same actor library as every other texture (HD mirror aware).
        Body.ParticleTextureLibrary = library;
        AddChild(Body);

        // r122: Reanimation::AttachToAnotherReanimation (PvZ-Portable Reanimator.cpp:983-991)
        // sets the PARENT body's mFrameBasePose = body.mFrameStart at the moment a head/blink
        // is attached, and GetAttachmentOverlayMatrix (1025-1038) inverts that body base pose:
        //   overlay = bodyAttachTrack(current) * inverse(bodyAttachTrack(body base frame)).
        // The base frame is the body's own bound animation start (Threepeater anim_idle=124),
        // never the attached head clip's first frame (head_idle1/2/3 start 4/86/45 are inside
        // the body anim_head* track's blank prefix, so inverting them yielded an identity base
        // and applied the whole absolute neck translation a second time). The same body base
        // also holds for single-head pea-family attachments (anim_stem at body start 4 equals
        // the transform at anim_head_idle start 29 there, so this is not a behaviour change
        // for them). Keep both fields on the body base pose so future plants inherit the rule.
        var bodyBaseFrame = Body.CurrentAnimation?.StartFrame
                            ?? BodyDefinition.FindAnimation(visual.BodyIdle)?.StartFrame
                            ?? 0;
        _headBaseFrame = bodyBaseFrame;

        if (attachment is not null && !string.IsNullOrWhiteSpace(attachment.Track))
        {
            var headDefinition = string.IsNullOrWhiteSpace(visual.Head)
                ? BodyDefinition
                : library.LoadDefinition(visual.Head);
            Head = CreatePlayer(headDefinition, visual.HeadIdle, "Head");
            AddChild(Head);
        }

        // r116 3-3 Threepeater / generic attached head layers: data-declared head copies attached
        // to body tracks. Each layer is the same reanim played with its own idle/shoot clips.
        if (visual.AttachmentLayers.Count > 0)
        {
            var layerDefinition = string.IsNullOrWhiteSpace(visual.Head) ? BodyDefinition : library.LoadDefinition(visual.Head);
            foreach (var layer in visual.AttachmentLayers)
            {
                if (string.IsNullOrWhiteSpace(layer.AttachTrack) || string.IsNullOrWhiteSpace(layer.IdleAnimation))
                    continue;
                var layerPlayer = CreatePlayer(layerDefinition, layer.IdleAnimation,
                    $"HeadLayer{_extraHeads.Count}");
                AddChild(layerPlayer);
                _extraHeads.Add(layerPlayer);
                _extraHeadBaseFrames.Add(bodyBaseFrame);
            }
            // r122: Reanimation::DrawRenderGroup paints an attachment inline right after its host
            // track. Threepeater's body host tracks are anim_head1 (index 18), anim_head3 (23),
            // anim_head2 (30); the data layer order head1/head2/head3 is the FIRE order, not the
            // draw order. Re-order the sibling ReanimPlayers by host track index so overlapping
            // head cels paint in the original order (head1 below, head3, head2 on top).
            if (_extraHeads.Count > 1)
            {
                var drawOrdered = new List<(int TrackIndex, ReanimPlayer Player)>();
                for (var li = 0; li < _extraHeads.Count && li < visual.AttachmentLayers.Count; li++)
                {
                    var hostTrack = BodyDefinition.FindTrack(visual.AttachmentLayers[li].AttachTrack);
                    drawOrdered.Add((hostTrack?.Index ?? int.MaxValue, _extraHeads[li]));
                }
                drawOrdered.Sort((a, b) => a.TrackIndex.CompareTo(b.TrackIndex));
                var firstSlot = Body.GetIndex() + 1;
                for (var k = 0; k < drawOrdered.Count; k++)
                    MoveChild(drawOrdered[k].Player, firstSlot + k);
            }
        }

        if (visual.Companion is { } companion && !string.IsNullOrWhiteSpace(companion.Reanim))
        {
            var companionDefinition = library.LoadDefinition(companion.Reanim);
            var companionAnimation = companionDefinition.FindAnimation(companion.Animation)?.Name
                                       ?? companionDefinition.FirstAnimation?.Name
                                       ?? "anim_all";
            Companion = CreatePlayer(companionDefinition, companionAnimation, "Companion");
            // r60-layers: an attached companion belongs to its owner's render order. The old
            // ±1 escaped the actor's slot (zombies share row*10+1 with every same-row zombie,
            // so +1 painted over them and -1 fell down to the plant layer). Keep relative Z 0
            // and use sibling order: a behind companion draws before Body, others after Head.
            Companion.ZIndex = 0;
            // Original ZombieInitialize: aFlagReanim->PlayReanim("Zombie_flag", LOOP, 0, 15.0f).
            // ReanimPlayer advances by definition.Fps * Speed; store the ratio for the
            // explicit PlayReanim rate. Cursor advancement is driven once per 100 Hz tick
            // by ZombieActor.OnSimulationTick, never by render delta.
            if (companion.RateFps > 0f && companionDefinition.Fps > 0f)
                Companion.Speed = companion.RateFps / companionDefinition.Fps;
            if (companion.ArmDropImage is { } imageSwap)
                library.RegisterImageAlias(companionDefinition, imageSwap.ImageSymbol, imageSwap.ImageFile);
            AddChild(Companion);
            if (companion.Behind)
                MoveChild(Companion, 0);
        }

        if (isZombie)
            BuildShadow(library);

        ApplyHiddenTracks();
        SetVariant(false);

        // Mustache is a cheat-only track; never show it even if a mod forgets to hide it.
        if (isZombie)
        {
            _lockedHidden.Add("Zombie_mustache");
            HideTrack("Zombie_mustache");
        }

        SetProcess(true);
    }

    private void BuildShadow(ReanimAssetLibrary library)
    {
        if (_shadowSpec is not { } spec || string.IsNullOrWhiteSpace(spec.Texture))
            return;
        if (string.Equals(spec.Layer, "ground", StringComparison.OrdinalIgnoreCase))
            return;
        var textureName = spec.TextureNameFor(_stageIsNight);
        var texture = ActorShadow.LoadTexture(library.RootPath, textureName);
        var usesNightShadow = _stageIsNight &&
            !string.IsNullOrWhiteSpace(spec.NightTexture) &&
            string.Equals(textureName, spec.NightTexture, StringComparison.OrdinalIgnoreCase);
        if (texture is null && usesNightShadow)
        {
            // A partial asset install must not erase actor shadows: the day cel is the
            // same geometry and is the previous fallback, while normal installs load p2.
            usesNightShadow = false;
            textureName = spec.Texture;
            texture = ActorShadow.LoadTexture(library.RootPath, textureName);
        }
        if (texture is null)
        {
            GD.PrintErr($"ActorSprite: shadow texture '{textureName}' not found for {Name}");
            return;
        }
        _usesNightShadow = usesNightShadow;

        _shadow = new ActorShadow
        {
            Name = "Shadow",
            Texture = texture,
            ZIndex = spec.ZIndex,
        };
        // ShadowDefinition.Offset is the source DrawShadow parameter relative to the actor
        // root. For plants that is (mX+offsetX, mY+PlantDrawHeightOffset+offsetY); the
        // height offset is already included in the data because Plant::DrawShadow runs on
        // the same Graphics translation as the body. PvzpDrawImageCelCenterScaledF keeps
        // the unscaled cel centre at param+(43,18) for every scale, so the drawn top-left
        // is param+c*(1-scale). Plant::DrawShadow runs on unscaled Graphics, independent
        // of the body reanim pose. ActorSprite may carry a scaled/offset body (P_05
        // PotatoMine: 0.8 at +12,+12), so UpdateShadowTransform inverts that parent
        // transform to keep the raw 86x36 cel at the source geometry. Body animations
        // never affect this sibling node.
        AddChild(_shadow);
        ApplyShadowScale(1f);
        QueueRedraw();
    }

    /// <summary>
    /// Recompute the inverse-parent-compensated node scale from ShadowDefinition's base
    /// ScaleX/Y and the uniform stage multiplier from data (stage-scale rows and base scale),
    /// then re-anchor the node using PvzpDrawImageCelCenterScaledF geometry.
    /// </summary>
    private void ApplyShadowScale(float stageFactor)
    {
        if (_shadow is null || _shadowSpec is not { } spec)
            return;
        _shadowStageFactor = stageFactor;
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        _shadow.ShadowScale = new Vector2(spec.ScaleX * stageFactor / parentScaleX,
            spec.ScaleY * stageFactor / parentScaleY);
        UpdateShadowTransform(parentScaleX, parentScaleY);
        _shadow.QueueRedraw();
    }

    /// <summary>
    /// Place the ActorShadow node so its drawn top-left in actor-root space equals
    /// ActorShadow.CenterScaledTopLeft(spec.Offset, celSize, sourceScale): the unscaled
    /// source cel centre stays at spec.Offset+(43,18) for small/growing/big stages and the
    /// halo expands around it. spec.Offset is the original DrawShadow parameter relative
    /// to the actor root (plants: relative to mY=rowY, height offset included in the data).
    /// </summary>
    private void UpdateShadowTransform(float parentScaleX, float parentScaleY)
    {
        if (_shadow is null || _shadowSpec is not { } spec || _shadow.Texture is null)
            return;
        var sourceScale = new Vector2(spec.ScaleX * _shadowStageFactor, spec.ScaleY * _shadowStageFactor);
        var textureSize = new Vector2(_shadow.Texture.GetWidth(), _shadow.Texture.GetHeight());
        var topLeft = ActorShadow.CenterScaledTopLeft(
            new Vector2(spec.OffsetX + _shadowOffsetDelta.X + _dynamicShadowOffset.X,
                spec.OffsetY + _shadowOffsetDelta.Y + _floatingOffsetY + _dynamicDrawHeightOffsetY + _dynamicShadowOffset.Y),
            textureSize, sourceScale);
        _shadow.Position = new Vector2((topLeft.X - Position.X) / parentScaleX,
            (topLeft.Y - Position.Y) / parentScaleY);
    }

    /// <summary>r118: PlantDrawHeightOffset live doFloating component. Plant.cpp:3564-3572:
    /// sin(row*PI + col*PI*.25 + (mMainCounter % 200)*2PI/200)*2. The same value shifts
    /// the body and the DrawShadow parameter aOffsetY (Plant::Draw 4005 / 3941).</summary>
    public void SetFloatingOffsetY(float offset)
    {
        if (!float.IsFinite(offset)) offset = 0f;
        if (MathF.Abs(_floatingOffsetY - offset) < 0.0001f) return;
        _floatingOffsetY = offset;
        ApplyDrawPosition();
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        UpdateShadowTransform(parentScaleX, parentScaleY);
        Body?.RefreshClipWorldAnchor();
    }

    public float FloatingOffsetY => _floatingOffsetY;

    /// <summary>R52: add a temporary actor-root-space shadow parameter delta (Bungee-held plant).
    /// Body OffsetX/Y remains unchanged; UpdateShadowTransform recomputes world placement.</summary>
    public void SetDynamicShadowOffset(Vector2 offset)
    {
        if (_dynamicShadowOffset == offset) return;
        _dynamicShadowOffset = offset;
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        UpdateShadowTransform(parentScaleX, parentScaleY);
    }

    public Vector2 DynamicShadowOffset => _dynamicShadowOffset;

    /// <summary>r116 3-2: add a runtime delta to the data shadow offset without mutating the shared
    /// ShadowDefinition. Used by PlantActor to anchor a jumping Squash's shadow to its original cell.</summary>
    public void SetShadowOffsetDelta(Vector2 delta)
    {
        if (_shadowOffsetDelta == delta)
            return;
        _shadowOffsetDelta = delta;
        if (_shadow is null)
            return;
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        UpdateShadowTransform(parentScaleX, parentScaleY);
    }

    /// <summary>True when this actor built its shadow with the data-declared NightTexture.</summary>
    public bool UsesNightShadow => _usesNightShadow && _shadow is not null;

    /// <summary>Uniform source DrawShadow aScale currently applied (1 for generic actors).</summary>
    public float ShadowStageFactor => _shadowStageFactor;

    /// <summary>
    /// Apply ShadowDefinition.StageScales for the current actor state. The growing state
    /// interpolates with the body's source mAnimTime; static states use their data Scale.
    /// </summary>
    public void ApplyShadowStage(int state, float sourceAnimationTime = 0f)
    {
        if (_shadow is null || _shadowSpec is not { } spec)
            return;
        var factor = spec.ScaleFactorFor(state, sourceAnimationTime);
        if (float.IsFinite(factor) && factor > 0f)
            ApplyShadowScale(factor);
    }

    /// <summary>Hide the shadow while dying/dead (Zombie::HasShadow is false in PHASE_ZOMBIE_DYING).</summary>
    public void SetShadowVisible(bool visible)
    {
        _shadowVisibleRequested = visible;
        if (_shadow is not null)
            _shadow.Visible = visible && !_squishedPose && !_shadowSuppressed;
    }

    /// <summary>v1.0.21 Zombie.cpp 6217-6227 Invisi-ghoul body invisibility. Only the body
    /// reanim draw players (body/head/companion/attached extra heads) are hidden; the Sprite
    /// root, ice overlay, butter overlays and dropped limb particles are unaffected.</summary>
    public void SetBodyHidden(bool hidden)
    {
        if (_bodyHidden == hidden)
            return;
        _bodyHidden = hidden;
        var visible = !hidden;
        if (Body is not null) Body.Visible = visible;
        if (Head is not null) Head.Visible = visible;
        if (Companion is not null) Companion.Visible = visible;
        foreach (var extraHead in _extraHeads)
            extraHead.Visible = visible;
    }

    /// <summary>
    /// v1.0.16: 1051 Plant::DrawShadow 3961-3966 flying-plant gate: when a normal-position or
    /// pumpkin plant occupies the cell, the shadow returns before the draw. This only hides
    /// the existing node (spec + node stay configured) and is independent of the squish/
    /// IsAlive gate in SetShadowVisible.
    /// </summary>
    public void SetShadowSuppressed(bool suppressed)
    {
        if (_shadowSuppressed == suppressed)
            return;
        _shadowSuppressed = suppressed;
        if (_shadow is not null)
            _shadow.Visible = _shadowVisibleRequested && !_squishedPose && !_shadowSuppressed;
    }

    /// <summary>
    /// Original Plant::UpdateReanimColor -> Reanimation::mEnableExtraAdditiveDraw/
    /// mExtraAdditiveColor: an additive grey pass over the whole plant (body + attached
    /// head) with channel clamp(mEatenFlashCountdown*3, 0, 255)/255. 0 disables it.
    /// </summary>
    public void SetExtraAdditive(float strength)
    {
        Body?.SetExtraAdditive(strength);
        Head?.SetExtraAdditive(strength);
        Companion?.SetExtraAdditive(strength);
        foreach (var extraHead in _extraHeads) extraHead.SetExtraAdditive(strength);
    }

    /// <summary>Explicit Reanimation::mExtraAdditiveColor for every attached layer (white + alpha 196 for Plant::mHighlighted).</summary>
    public void SetExtraAdditiveColor(Color color)
    {
        Body?.SetExtraAdditiveColor(color);
        Head?.SetExtraAdditiveColor(color);
        Companion?.SetExtraAdditiveColor(color);
        // r122: Reanimation::PropogateColorToAttachments / UpdateAttacherTrack copies the body's
        // mColorOverride + additive to every attached reanimation. Threepeater's three attached
        // heads must flash with the body while being eaten (before this they stayed unflashed).
        foreach (var extraHead in _extraHeads) extraHead.SetExtraAdditiveColor(color);
    }

    /// <summary>
    /// Original Reanimation::mColorOverride + mExtraAdditiveColor for every attached
    /// layer. Zombie::DrawReanim (0x52bf60) uses Color(75,75,255,alpha) for a chilled
    /// zombie's normal draw and its additive copy; passing white + black restores the
    /// ordinary single-pass draw. Death alpha stays on this node's Modulate.
    /// </summary>
    public void SetColorOverride(Color tint, Color extraAdditiveColor)
    {
        Body?.SetColorOverride(tint, extraAdditiveColor);
        Head?.SetColorOverride(tint, extraAdditiveColor);
        Companion?.SetColorOverride(tint, extraAdditiveColor);
        foreach (var extraHead in _extraHeads) extraHead.SetColorOverride(tint, extraAdditiveColor);
    }

    /// <summary>
    /// Declares the armor layer's original RENDER_GROUP_SHIELD / RENDER_GROUP_OVER_SHIELD
    /// tracks on the body reanim (Zombie::AttachShield 8818-8844). Only the body carries armor.
    /// </summary>
    public void ConfigureShieldGroups(IEnumerable<string>? shieldTracks, IEnumerable<string>? overShieldTracks) =>
        Body?.SetShieldGroupTracks(shieldTracks, overShieldTracks);

    /// <summary>R124: DetachShield ReanimShowPrefix(prefix, RENDER_GROUP_NORMAL), ladder shield only at call site.</summary>
    public int ResetShieldRenderGroupPrefixToNormal(string prefix) =>
        Body?.ResetShieldRenderGroupPrefixToNormal(prefix) ?? 0;

    /// <summary>
    /// Shield-only flash tint/additive plus the recoil offset in reanim-local X. The body and
    /// over-shield tracks keep the normal status colours set through SetColorOverride.
    /// </summary>
    public void SetShieldAppearance(Color tint, Color additiveColor, float offsetX) =>
        Body?.SetShieldAppearance(tint, additiveColor, offsetX);

    /// <summary>
    /// r139: union of the current-frame ink AABBs of all direct ReanimPlayer layers (Body,
    /// Head, Companion, extra heads, blink/mine glows...), transformed into Actor-local space
    /// through this Sprite node's live Position/Scale (including zombie runtime scale and
    /// mind-control mirroring). Used only to place the optional health readout above the head.
    /// </summary>
    public bool TryGetCurrentInkBounds(out Rect2 bounds)
    {
        bounds = default;
        var any = false;
        var minX = float.MaxValue;
        var minY = float.MaxValue;
        var maxX = float.MinValue;
        var maxY = float.MinValue;
        var spriteTransform = Transform;
        var childCount = GetChildCount();
        for (var childIndex = 0; childIndex < childCount; childIndex++)
        {
            if (GetChild(childIndex) is not ReanimPlayer player)
                continue;
            if (!player.TryGetCurrentInkBoundsLocal(out var local))
                continue;
            for (var corner = 0; corner < 4; corner++)
            {
                var point = new Vector2(
                    (corner & 1) == 0 ? local.Position.X : local.End.X,
                    (corner & 2) == 0 ? local.Position.Y : local.End.Y);
                var mapped = spriteTransform * point;
                minX = MathF.Min(minX, mapped.X);
                minY = MathF.Min(minY, mapped.Y);
                maxX = MathF.Max(maxX, mapped.X);
                maxY = MathF.Max(maxY, mapped.Y);
                any = true;
            }
        }
        if (!any)
            return false;
        bounds = new Rect2(minX, minY, maxX - minX, maxY - minY);
        return true;
    }

    public override void _Process(double delta)
    {
        // ReanimPlayer advances itself in its own _Process when AutoAdvance is true.
        // Advancing Body/Head/Companion here as well ran every free-running actor loop at
        // twice its requested rate (preview idle rates 12..24 became 24..48). Seek-driven
        // layers already switch AutoAdvance off and are re-seeked by ApplyVisualState.
        _ = delta;
        if (_squishedPose)
            return;

        if (Head is not null && _visual is { } visual && Body is not null)
        {
            Head.OverlayTransform = string.IsNullOrWhiteSpace(_attachmentTrack)
                ? Transform2D.Identity
                : Body.GetAttachOverlayTransform(_attachmentTrack, _headBaseFrame);
        }
        if (Body is not null && _visual is { } layeredVisual && _extraHeads.Count > 0)
        {
            for (var i = 0; i < _extraHeads.Count && i < layeredVisual.AttachmentLayers.Count; i++)
            {
                var attachTrack = layeredVisual.AttachmentLayers[i].AttachTrack;
                if (!string.IsNullOrWhiteSpace(attachTrack) && Body.HasTrack(attachTrack))
                    _extraHeads[i].OverlayTransform =
                        Body.GetAttachOverlayTransform(attachTrack, _extraHeadBaseFrames[i]);
            }
        }

        UpdateCompanionAttachment();

        // One-shot head shooting returns to the idle head animation when it finishes.
        if (_shootPlaying && (Head is { IsFinished: true } || (Head is null && Body is { IsFinished: true })))
        {
            _shootPlaying = false;
            // Plant::UpdateShooting: StartBlend(20) before returning the shooting layer
            // to anim_head_idle. The layer is auto-advancing here, so Advance(delta)
            // decrements the blend counter at the source's 100 Hz rate.
            (_shootPlayer ?? Head ?? Body)?.StartBlend(20);
            // Plant::UpdateShooting tail: returning the shooting head to anim_head_idle sets
            // mAnimRate = body mAnimRate (0 in I,Zombie). Reuse the last idle speed requested
            // by the actor (Plant PlayPlantIdle passes the rolled rate / IZ 0) instead of
            // resetting to 1.0, so an IZ shooter's head stays frozen after the clip ends.
            PlayIdle(_idleSpeed);
        }

        UpdateMuzzle();
        // r128: the ReanimPlayers run their own _Process redraw (including attached heads
        // and companions), and OverlayTransform now queues a redraw only when it really
        // changed. The old unconditional QueueRedraw list here duplicated that work for
        // every layer on every rendered frame.
    }

    public void SetAttachmentTrack(string track) => _attachmentTrack = track ?? string.Empty;

    public void SetVariant(bool variant)
    {
        if (_appearance is null)
            return;

        foreach (var track in _appearance.VariantTracks)
        {
            if (variant)
                ShowTrack(track);
            else
                HideTrack(track);
        }

        foreach (var track in _appearance.ForcedHiddenTracks)
            HideTrack(track);
    }

    public void HideTrack(string track)
    {
        if (string.IsNullOrWhiteSpace(track))
            return;
        Body?.HiddenTracks.Add(track);
        Head?.HiddenTracks.Add(track);
        Companion?.HiddenTracks.Add(track);
        foreach (var extraHead in _extraHeads)
            extraHead.HiddenTracks.Add(track);
    }

    public void ShowTrack(string track)
    {
        if (string.IsNullOrWhiteSpace(track))
            return;
        if (_lockedHidden.Contains(track))
            return;
        Body?.HiddenTracks.Remove(track);
        Head?.HiddenTracks.Remove(track);
        Companion?.HiddenTracks.Remove(track);
        foreach (var extraHead in _extraHeads)
            extraHead.HiddenTracks.Remove(track);
    }

    public void HideTracks(IEnumerable<string>? tracks)
    {
        if (tracks is null)
            return;
        foreach (var track in tracks)
            HideTrack(track);
    }

    /// <summary>Original ReanimShowPrefix(prefix, HIDDEN): hide anim_head/anim_hair/anim_tongue.</summary>
    public void HideTracksWithPrefix(IEnumerable<string>? prefixes) =>
        HideTracksWithPrefixCore(prefixes, locked: false);

    /// <summary>
    /// DropHead's hides are permanent: lock every matching track so a later SetVariant(true)
    /// cannot reveal anim_tongue/anim_head* again.
    /// </summary>
    public void HideTracksWithPrefixLocked(IEnumerable<string>? prefixes) =>
        HideTracksWithPrefixCore(prefixes, locked: true);

    private void HideTracksWithPrefixCore(IEnumerable<string>? prefixes, bool locked)
    {
        if (prefixes is null)
            return;
        foreach (var prefix in prefixes)
        {
            if (string.IsNullOrWhiteSpace(prefix))
                continue;
            foreach (var track in EnumerateTrackNames(Body))
            {
                if (track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    HideTrackLocked(track, locked);
            }
            foreach (var track in EnumerateTrackNames(Head))
            {
                if (track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    HideTrackLocked(track, locked);
            }
            foreach (var track in EnumerateTrackNames(Companion))
            {
                if (track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    HideTrackLocked(track, locked);
            }
        }
    }

    private void HideTrackLocked(string track, bool locked)
    {
        if (locked)
            _lockedHidden.Add(track);
        HideTrack(track);
    }

    public bool SetTrackImageOverride(string track, string imageSymbol)
    {
        if (string.IsNullOrWhiteSpace(track) || string.IsNullOrWhiteSpace(imageSymbol))
            return false;
        var changed = Body?.SetTrackImageOverride(track, imageSymbol) ?? false;
        changed |= Head?.SetTrackImageOverride(track, imageSymbol) ?? false;
        changed |= Companion?.SetTrackImageOverride(track, imageSymbol) ?? false;
        return changed;
    }

    /// <summary>Clear a SetTrackImageOverride on body/head/companion (health-stage exit).</summary>
    public bool ClearTrackImageOverride(string track)
    {
        if (string.IsNullOrWhiteSpace(track))
            return false;
        var changed = Body?.ClearTrackImageOverride(track) ?? false;
        changed |= Head?.ClearTrackImageOverride(track) ?? false;
        changed |= Companion?.ClearTrackImageOverride(track) ?? false;
        return changed;
    }

    /// <summary>True when a body/head/companion player currently keeps an image override for the track (tests).</summary>
    public bool HasTrackImageOverride(string track)
    {
        if (string.IsNullOrWhiteSpace(track))
            return false;
        return (Body?.TrackImageOverrides.ContainsKey(track) ?? false) ||
               (Head?.TrackImageOverrides.ContainsKey(track) ?? false) ||
               (Companion?.TrackImageOverrides.ContainsKey(track) ?? false);
    }

    /// <summary>
    /// Original armor stage images (cone2/cone3, bucket2/3, ...) are often absent from the
    /// stock reanim images map. Register each declared file as an alias on the body
    /// definition before the first sync; the same definition object is shared by all
    /// players built from it. Data-driven: only Definition.ArmorAppearance is consulted.
    /// </summary>
    private void RegisterArmorImageAliases(ReanimAssetLibrary library)
    {
        if (_armorAppearance is null || BodyDefinition is null)
            return;
        RegisterArmorLayerAliases(library, _armorAppearance.Helmet);
        RegisterArmorLayerAliases(library, _armorAppearance.Shield);
    }

    private void RegisterArmorLayerAliases(ReanimAssetLibrary library, ArmorLayerAppearanceDefinition? layer)
    {
        if (layer is null || BodyDefinition is null)
            return;
        foreach (var stage in layer.Stages)
        {
            if (string.IsNullOrWhiteSpace(stage.ImageSymbol) || string.IsNullOrWhiteSpace(stage.ImageFile))
                continue;
            if (!library.RegisterImageAlias(BodyDefinition, stage.ImageSymbol, stage.ImageFile))
                GD.PushWarning($"ActorSprite: armor image '{stage.ImageSymbol}' -> '{stage.ImageFile}' was not registered for {Name}");
        }
    }

    /// <summary>External preview hide list: persistent even if the appearance variant tries to reveal the track.</summary>
    public void HideTracksLocked(IEnumerable<string>? tracks)
    {
        if (tracks is null)
            return;
        foreach (var track in tracks)
        {
            _lockedHidden.Add(track);
            HideTrack(track);
        }
    }

    public bool PlayBody(string animation, bool loop = true, float speed = 1f, bool force = false)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        _bodySeekControlled = false;
        Body.AutoAdvance = true;
        if (!force && string.Equals(_bodyAnimation, animation, StringComparison.Ordinal))
        {
            if (Math.Abs(_bodySpeed - speed) > 0.0001f)
            {
                Body.Speed = speed;
                _bodySpeed = speed;
            }
            return true;
        }
        if (!Body.TryPlay(animation, loop, speed))
            return false;
        _bodyAnimation = animation;
        _bodySpeed = speed;
        return true;
    }

    public bool PlayHead(string animation, bool loop = true, float speed = 1f, bool force = false)
    {
        if (Head is null || string.IsNullOrWhiteSpace(animation))
            return false;
        _headSeekControlled = false;
        Head.AutoAdvance = true;
        if (!force && string.Equals(_headAnimation, animation, StringComparison.Ordinal))
        {
            if (Math.Abs(_headSpeed - speed) > 0.0001f)
            {
                Head.Speed = speed;
                _headSpeed = speed;
            }
            return true;
        }
        if (!Head.TryPlay(animation, loop, speed))
            return false;
        _headAnimation = animation;
        _headSpeed = speed;
        return true;
    }

    public void PlayIdle(float speed = 1f)
    {
        if (_visual is null)
            return;
        if (_shootPlaying)
            return;
        _headSeekControlled = false;
        _bodySeekControlled = false;
        _idleSpeed = speed;
        if (Head is not null) Head.AutoAdvance = true;
        if (Body is not null) Body.AutoAdvance = true;
        PlayBody(_visual.BodyIdle, true, speed);
        PlayHead(_visual.HeadIdle, true, speed);
        SyncExtraHeadsIdle();
    }

    /// <summary>
    /// r116 3-3 Threepeater idle heads: every attached head loops anim_head_idleN at the body
    /// animation rate with the body's normalized animation time (UpdateShooting 3321-3345:
    /// after a shooting clip mLoopCount>0 sets anim_head_idleN, mAnimRate=body rate and
    /// mAnimTime=body time; PlantInitialize 266-285 starts them locked to the body rate).
    /// Called from PlayIdle only when no shooting clip currently owns the heads.
    /// </summary>
    private void SyncExtraHeadsIdle()
    {
        if (Body is null || _visual is null || _extraHeads.Count == 0)
            return;
        var layers = _visual.AttachmentLayers;
        var bodyAnimation = Body.CurrentAnimation;
        var bodySpan = Math.Max(1f, (bodyAnimation?.FrameCount ?? 1) - 1f);
        var normalized = Mathf.Clamp(Body.Cursor / bodySpan, 0f, 0.9999f);
        for (var i = 0; i < _extraHeads.Count && i < layers.Count; i++)
        {
            var player = _extraHeads[i];
            if (!string.Equals(player.CurrentAnimation?.Name, layers[i].IdleAnimation,
                    StringComparison.OrdinalIgnoreCase))
            {
                if (!player.TryPlay(layers[i].IdleAnimation, loop: true, _idleSpeed))
                    continue;
            }
            else if (Math.Abs(player.Speed - _idleSpeed) > 0.0001f)
            {
                player.Speed = _idleSpeed;
            }
            player.AutoAdvance = true;
            var headSpan = Math.Max(1f, (player.CurrentAnimation?.FrameCount ?? 1) - 1f);
            player.SeekFramePosition(normalized * headSpan);
        }
    }

    /// <summary>Drive the body walk cursor from the exact _ground animation-local frame.</summary>
    public bool SeekWalkFrame(string animation, float localFrame, int blendTicks = 20, bool clearWalkBlend = false)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        // Zombie::StartWalkAnim(20) -> PlayZombieReanim(..., blendTime=20): leaving eat/jump
        // captures the current pose, then blends into anim_walk over 20 source updates.
        // The initial battle walk is already playing from OnBound, so spawn does not blend.
        var switched = !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched && blendTicks > 0)
            Body.StartBlend(blendTicks);
        else if (switched && clearWalkBlend)
            Body.ClearBlend(); // R113 OBS-R8-02: only the fake pre-beat anim_eat pose blend is cleared; ordinary blend0 PlayReanim keeps old blending as source
        if (!PlayBody(animation, true))
            return false;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        // WalkLocalFrame is already an animation-local frame position in the original
        // REANIM_LOOP frame-time space (0..FrameCount-1); seek it directly.
        Body.SeekFramePosition(localFrame);
        // One blend tick per new 100 Hz walk cursor value (SyncVisualFrame can run several
        // times for the same simulation tick at 60/144 FPS).
        if (!switched && Math.Abs(localFrame - _lastWalkSeekFrame) > 0.0001f)
            StepBodyBlendTickMarked();
        else if (switched && blendTicks > 0 && Math.Abs(localFrame) > 0.0001f)
            StepBodyBlendTickMarked(); // R112: same-tick UpdateReanim already advanced the new walk cursor (StopEating→StartWalkAnim20→BeginClimb)
        _lastWalkSeekFrame = localFrame;
        return true;
    }

    /// <summary>
    /// Original Zombie::UpdateZombiePolevaulter jump: PlayZombieReanim(anim_jump,
    /// PLAY_ONCE_AND_HOLD, blend=20, mAnimRate=24f). The clip is seek-driven from the 100Hz
    /// vault cursor: localFrame = min(frameCount-1, elapsedTicks*JumpRateFps/100), so the jump
    /// advances identically at 30/60/144 render FPS and holds its last frame until landing.
    /// </summary>
    public bool SeekVaultJumpFrame(string animation, int elapsedTicks, float rateFps, int blendTicks = 20)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        var switched = !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched && BodyDefinition?.FindAnimation(animation) is null)
            return false;
        if (switched && blendTicks > 0)
            Body.StartBlend(blendTicks);
        if (!PlayBody(animation, false, 1f))
            return false;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        var localFrame = Math.Min(count - 1f, Math.Max(0, elapsedTicks) * rateFps / 100f);
        Body.SeekNormalized(Mathf.Clamp(localFrame / count, 0f, 0.9999f));
        // First tick is the StartBlend(20) snapshot; later new 100Hz cursors consume one tick.
        if (!switched && (float.IsNaN(_lastVaultFrame) || Math.Abs(localFrame - _lastVaultFrame) > 0.0001f))
            StepBodyBlendTickMarked();
        _lastVaultFrame = localFrame;
        return true;
    }

    public void EndWalkSeek()
    {
        if (!_bodySeekControlled)
            return;
        _bodySeekControlled = false;
        if (Body is not null) Body.AutoAdvance = true;
    }

    /// <summary>Start an idle variant and seek to the original random mAnimTime once.</summary>
    public bool PlayBodyNormalized(string animation, float normalized, float speed)
    {
        if (Body is null || !PlayBody(animation, true, speed))
            return false;
        // Idle start time is the source's normalized mAnimTime (RandFloat(0, 0.99));
        // REANIM_LOOP frame position = mAnimTime * (FrameCount - 1).
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        _bodySeekControlled = false;
        Body.AutoAdvance = true;
        Body.SeekFramePosition(Mathf.Clamp(normalized, 0f, 0.999999f) * Math.Max(0f, count - 1f));
        return true;
    }

    /// <summary>
    /// Seek the shooting layer to the original counter's current animation frame.
    /// <paramref name="shotGeneration"/> is ActorInstance.ShotGeneration. A new generation
    /// restarts the clip (StartBlend 20) even when the layer already played anim_shooting:
    /// local FindTargetAndFire calls StartBlend(20)+PlayReanim again when the Repeater's
    /// second shot fires on the same tick that the next primary launch restarts the animation.
    /// </summary>
    public bool SeekShootFrame(ShootDefinition shoot, float localFrame, int shotGeneration = 0, bool[]? headRowAllowed = null)
    {
        if (string.Equals(shoot.Layer, "multiHead", StringComparison.OrdinalIgnoreCase))
            return SeekMultiHeadShootFrame(shoot, localFrame, shotGeneration, headRowAllowed);
        var player = string.Equals(shoot.Layer, "body", StringComparison.OrdinalIgnoreCase) ? Body : Head;
        player ??= Body;
        if (player is null)
            return false;

        var fps = player.Definition?.Fps ?? 12f;
        var speed = shoot.Rate / Math.Max(0.001f, fps);
        // Plant::FindTargetAndFire: aHeadReanim->StartBlend(20) then anim_shooting.
        // Snapshot the current idle pose before PlayHead/PlayBody resets the clip.
        var switched = !string.Equals(player.CurrentAnimation?.Name, shoot.Animation, StringComparison.OrdinalIgnoreCase);
        var newShot = shotGeneration != 0 && shotGeneration != _lastShootGeneration;
        if (switched || newShot)
            player.StartBlend(20);
        var played = ReferenceEquals(player, Head)
            ? PlayHead(shoot.Animation, false, speed)
            : PlayBody(shoot.Animation, false, speed);
        if (!played)
            return false;

        player.AutoAdvance = false;
        if (ReferenceEquals(player, Head))
            _headSeekControlled = true;
        else
            _bodySeekControlled = true;
        _shootPlaying = true;
        _shootPlayer = player;
        var count = Math.Max(1f, player.CurrentAnimation?.FrameCount ?? 1f);
        player.SeekNormalized(Mathf.Clamp(localFrame / count, 0f, 0.9999f));
        // The shooting cursor is driven by the 100 Hz ShotTick, not Advance(delta);
        // consume one blend tick per new source frame (SyncVisualFrame can run more
        // than once for the same tick at high render FPS). The switch tick itself is
        // the StartBlend snapshot (factor 1.0), matching Reanimation::Update order.
        // A restarted shot generation is the same StartBlend snapshot tick, not a blend step.
        if (!switched && !newShot)
        {
            if (float.IsNaN(_lastShootFrame) || Math.Abs(localFrame - _lastShootFrame) > 0.0001f)
                player.StepBlendTick();
        }
        _lastShootFrame = localFrame;
        _lastShootGeneration = shotGeneration;
        return true;
    }

    /// <summary>
    /// r116 3-3 Threepeater: every attached head plays its own anim_shootingN synchronously
    /// (LaunchThreepeater 834-853: PLAY_ONCE_AND_HOLD at 20 fps, StartBlend(10)). The shoot
    /// cursor is the shared Plant::mShootingCounter frame localFrame = ShotTick*Rate/100; the
    /// clips run all 13 frames (65 ticks) while the release happened at counter==1 (tick 34).
    /// </summary>
    private bool SeekMultiHeadShootFrame(ShootDefinition shoot, float localFrame, int shotGeneration, bool[]? headRowAllowed)
    {
        if (_visual is null || _extraHeads.Count == 0)
            return false;
        var layers = _visual.AttachmentLayers;
        var any = false;
        var newShot = shotGeneration != 0 && shotGeneration != _lastShootGeneration;
        var cursorChanged = float.IsNaN(_lastShootFrame) || Math.Abs(localFrame - _lastShootFrame) > 0.0001f;
        for (var i = 0; i < _extraHeads.Count && i < layers.Count; i++)
        {
            var layer = layers[i];
            if (string.IsNullOrWhiteSpace(layer.ShootAnimation))
                continue;
            // r122: LaunchThreepeater (Plant.cpp:834-853) only starts anim_shooting1 when
            // RowCanHaveZombies(rowBelow) and anim_shooting3 when RowCanHaveZombies(rowAbove).
            // row0/row5 heads keep their looping idle clip: no StartBlend, no shooting pose.
            if (headRowAllowed is not null && i < headRowAllowed.Length && !headRowAllowed[i])
                continue;
            var player = _extraHeads[i];
            var fps = player.Definition?.Fps ?? 12f;
            var speed = shoot.Rate / Math.Max(0.001f, fps);
            var switched = !string.Equals(player.CurrentAnimation?.Name, layer.ShootAnimation,
                StringComparison.OrdinalIgnoreCase);
            if (switched || newShot)
                player.StartBlend(10);
            if (!player.TryPlay(layer.ShootAnimation, loop: false, speed))
                continue;
            player.AutoAdvance = false;
            var count = Math.Max(1f, player.CurrentAnimation?.FrameCount ?? 1f);
            player.SeekNormalized(Mathf.Clamp(localFrame / count, 0f, 0.9999f));
            // r122: one 100 Hz blend tick per new shooting cursor (same as the single-head path
            // below). Without it the StartBlend(10) counter stayed frozen at 10, blend factor
            // remained 1.0 and the drawn heads stayed on the pre-shot idle snapshot for the
            // whole clip (r122 probe: blend=10,10,10 through ShotTick 64, anim_face1 constant).
            if (!switched && !newShot && cursorChanged)
                player.StepBlendTick();
            any = true;
        }
        if (any)
        {
            _shootPlaying = true;
            _lastShootFrame = localFrame;
            _lastShootGeneration = shotGeneration;
        }
        return any;
    }

    public void EndShootSeek(ShootDefinition? shoot)
    {
        var layer = shoot?.Layer ?? "head";
        if (string.Equals(layer, "multiHead", StringComparison.OrdinalIgnoreCase))
        {
            // Shooting clip finished: restore all attached heads to anim_head_idleN with
            // StartBlend(20), same rate/time as the body (UpdateShooting 3321-3345).
            // r122: StartBlend(20) was documented here but never called; snapshot the last
            // shooting pose BEFORE SyncExtraHeadsIdle switches the clip (the original starts the
            // blend first, then SetFramesForLayer + mAnimTime = body mAnimTime). Only heads
            // that actually played a shooting clip blend back: an out-of-bounds head kept
            // looping idle and the source leaves it untouched (guarded by mLoopType).
            _shootPlaying = false;
            _lastShootFrame = float.NaN;
            var layers = _visual?.AttachmentLayers;
            for (var i = 0; i < _extraHeads.Count; i++)
            {
                var shootName = layers is not null && i < layers.Count ? layers[i].ShootAnimation : string.Empty;
                if (!string.IsNullOrWhiteSpace(shootName) &&
                    string.Equals(_extraHeads[i].CurrentAnimation?.Name, shootName, StringComparison.OrdinalIgnoreCase))
                    _extraHeads[i].StartBlend(20);
            }
            SyncExtraHeadsIdle();
            return;
        }
        if (string.Equals(layer, "body", StringComparison.OrdinalIgnoreCase))
        {
            _bodySeekControlled = false;
            if (Body is not null) Body.AutoAdvance = true;
        }
        else
        {
            _headSeekControlled = false;
            if (Head is not null) Head.AutoAdvance = true;
        }
    }

    private void EndAllSeek()
    {
        _bodySeekControlled = false;
        _headSeekControlled = false;
        if (Body is not null) Body.AutoAdvance = true;
        if (Head is not null) Head.AutoAdvance = true;
    }

    public bool PlayShoot(float speed = 1.35f)
    {
        if (_visual is null)
            return false;
        var played = PlayHead(_visual.Shoot, false, speed, force: true)
            || PlayBody(_visual.Shoot, false, speed, force: true);
        if (played)
            _shootPlaying = true;
        return played;
    }

    public bool PlayWalk(float speed = 1f) =>
        _visual is not null && PlayBody(_visual.Walk, true, speed);

    public bool PlayEat(float speed = 1f) =>
        _visual is not null && PlayBody(_visual.Eat, true, speed);

    /// <summary>
    /// Drive anim_eat from the fixed 100Hz normalized mAnimTime (source rate 36fps for
    /// Z_01, 40-frame anim_eat). StartEating -> PlayZombieReanim(..., blend=20): the
    /// first tick snapshots the previous pose, later ticks consume one blend tick in
    /// step with the simulation cursor. Cursor = normalized * (FrameCount-1), exactly
    /// Reanimation::GetFrameTime(REANIM_LOOP).
    /// </summary>
    public bool SeekEatFrame(float normalizedTime, float speed = 1f, string? animation = null, bool forceRestart = false)
    {
        if (Body is null || _visual is null)
            return false;
        animation = string.IsNullOrWhiteSpace(animation) ? _visual.Eat : animation;
        var switched = forceRestart || !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched)
            Body.StartBlend(20); // R120 forceRestart: DetachShield PlayZombieReanim restarts anim_eat at frame0 / blend20 even if already anim_eat
        if (!PlayBody(animation!, true, speed))
            return false;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        var wrapped = normalizedTime - MathF.Floor(normalizedTime);
        Body.SeekFramePosition(Mathf.Clamp(wrapped, 0f, 0.99999f) * Math.Max(0f, count - 1f));
        if (!switched && (float.IsNaN(_lastEatNormalized) || Math.Abs(wrapped - _lastEatNormalized) > 0.000001f))
            StepBodyBlendTickMarked();
        _lastEatNormalized = wrapped;
        return true;
    }

    public bool PlayDeath(float speed = 1f)
    {
        if (_visual is null)
            return false;
        EndAllSeek();
        // Legacy actors use the auto-advanced path, but still enter death with the
        // original 20-tick blend (Zombie::PlayDeathAnim -> PlayZombieReanim(..., 3, 20, rate)).
        var switched = Body is not null &&
                       !string.Equals(Body.CurrentAnimation?.Name, _visual.Death, StringComparison.OrdinalIgnoreCase);
        if (switched && BodyDefinition?.FindAnimation(_visual.Death) is not null)
            Body!.StartBlend(20);
        return PlayBody(_visual.Death, false, speed);
    }

    /// <summary>
    /// Seek the original one-shot death clip from the 100 Hz state cursor. The clip is
    /// PLAY_ONCE_AND_HOLD, so the cursor stops at the last source frame. PlayDeathAnim ->
    /// PlayZombieReanim(track, 3, 20, rate) snapshots the current (possibly eating) pose
    /// with StartBlend(20) and sets mAnimRate to the absolute death FPS. Because this clip
    /// is seek-driven, each new 100 Hz death cursor consumes one blend tick explicitly.
    /// </summary>
    public bool SeekDeathFrame(string animation, float localFrame, float rateFps = 0f, float sourceAnimTime = -1f)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        var switched = !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched && BodyDefinition?.FindAnimation(animation) is null)
            return false;
        // Must snapshot the eat/previous clip BEFORE PlayBody resets its cursor to frame 0.
        if (switched)
            Body.StartBlend(20);
        var fps = Math.Max(0.001f, BodyDefinition?.Fps ?? 12f);
        var speed = rateFps > 0f ? rateFps / fps : 1f;
        if (!PlayBody(animation, false, speed))
            return false;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        // r122: the visible frame is Reanimation::GetFrameTime(mAnimTime) = mAnimTime*(count-1)
        // for PLAY_ONCE_AND_HOLD, not the raw ticks*rate/100 frame cursor. DeathAnimTime is the
        // exact normalized mAnimTime advanced once per 100 Hz tick (float32 same as source).
        if (sourceAnimTime >= 0f)
            Body.SeekFramePosition(Mathf.Clamp(sourceAnimTime, 0f, 1f) * Math.Max(0f, count - 1f));
        else
            Body.SeekNormalized(Mathf.Clamp(localFrame / count, 0f, 0.9999f));
        // The switch tick is the StartBlend snapshot (counter=20, matching SeekEatFrame).
        // Later ticks consume exactly one blend tick per new death frame cursor, never per
        // repeated SyncVisualFrame call at an unchanged DeathTicks value.
        if (!switched &&
            (float.IsNaN(_lastDeathFrame) || Math.Abs(localFrame - _lastDeathFrame) > 0.0001f))
            StepBodyBlendTickMarked();
        _lastDeathFrame = localFrame;
        return true;
    }

    /// <summary>
    /// r116 3-3 SNORKEL body clip seek from the SnorkelComponent 100 Hz cursor. The clip is
    /// played once on the Body (same 100 Hz clock as Reanimation::Update mAnimTime += rate*.01/N);
    /// only IntoPool blends (PlayZombieReanim blend 20), all other switches are hard cuts.
    /// r122: GetFrameTime maps mAnimTime over (frameCount-1) intervals for REANIM_LOOP and
    /// PLAY_ONCE_AND_HOLD, and over frameCount only for REANIM_LOOP_FULL_LAST_FRAME (Snorkel
    /// anim_swim, Dolphin anim_ride). The caller passes fullLastFrame for exactly those two
    /// clips. Each new cursor sample also consumes one blend tick so the StartBlend(20)
    /// snapshot does not stay frozen at factor 1 for the whole jump.
    /// </summary>
    public bool SeekSnorkelBodyFrame(string animation, float normalizedTime, float rateFps, bool loop,
        bool fullLastFrame = false, bool stepBlendOnCursorChange = true)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        if (BodyDefinition?.FindAnimation(animation) is null)
            return false;
        var fps = Math.Max(0.001f, BodyDefinition?.Fps ?? 12f);
        var speed = Math.Abs(rateFps) / fps;
        var switched = !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched && string.Equals(animation, "anim_jumpinpool", StringComparison.OrdinalIgnoreCase))
            Body.StartBlend(20);
        if (switched && !Body.TryPlay(animation, loop, speed))
            return false;
        Body.Speed = speed;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        // r116 3-8: keep the PlayBody cache in sync with the clip this seek path actually put on
        // the Body. Without this, a later PlayBody("anim_walkdolphin") after Riding saw the stale
        // cached name and returned without switching the body away from anim_ride.
        _bodyAnimation = animation;
        _bodySpeed = speed;
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        Body.FullLastFrameLoop = fullLastFrame && loop;
        var sourceFrameCount = fullLastFrame ? count : Math.Max(0f, count - 1f);
        var clampedTime = Mathf.Clamp(normalizedTime, 0f, 1f);
        Body.SeekFramePosition(clampedTime * sourceFrameCount);
        if (switched || !string.Equals(_lastSnorkelSeekClip, animation, StringComparison.OrdinalIgnoreCase))
        {
            _lastSnorkelSeekClip = animation;
            _lastSnorkelSeekTime = normalizedTime;
        }
        else if (float.IsNaN(_lastSnorkelSeekTime) || Math.Abs(normalizedTime - _lastSnorkelSeekTime) > 1e-6f)
        {
            // R60: Bungee blend must decrement once per 100Hz Zombie::Update even while frozen
            // (rate0 stops mAnimTime only). Its caller drives StepBlendTick by Host.Tick instead
            // and passes false here so an unfrozen cursor change is not counted twice.
            if (stepBlendOnCursorChange) StepBodyBlendTickMarked();
            _lastSnorkelSeekTime = normalizedTime;
        }
        return true;
    }

    /// <summary>
    /// Zombie::MowDown / PHASE_ZOMBIE_MOWERED: multiply the LawnMoweredZombie locator
    /// overlay (source frame = mAnimTime * 7 from the 100 Hz state cursor) into the body
    /// reanim. The overlay tips the whole body backwards and flattens it. The body reanim
    /// is NOT frozen: 0x52C310 keeps updating both overlay and body (walk clip/cursor), so
    /// the caller passes the continued REANIM_LOOP frame position. PLAY_ONCE_AND_HOLD, no
    /// normal death.
    /// </summary>
    public bool SeekMowerSquashFrame(MowerSquashDefinition spec, float sourceFrame, float bodyLocalFrame)
    {
        if (Body is null)
            return false;
        _bodySeekControlled = true;
        Body.AutoAdvance = false;
        Body.SeekFramePosition(bodyLocalFrame);
        var f = spec.FrameAt(sourceFrame);
        Body.OverlayTransform = ReanimPlayer.BuildMatrix(f.X, f.Y, f.Kx, f.Ky, f.Sx, f.Sy);
        Body.QueueRedraw();
        return true;
    }

    /// <summary>Original mZombieFade alpha applied to the whole reanim.</summary>
    public void SetDeathAlpha(float alpha)
    {
        _deathAlpha = Mathf.Clamp(alpha, 0f, 1f);
        ApplyCompositeAlpha();
    }

    /// <summary>
    /// r113 wave-entrance fade alpha (1 = no fade). Kept separate from the death alpha so a
    /// zombie that starts dying mid-fade keeps the corpse fade exact: the visible Modulate is
    /// the product of both factors. All child CanvasItems (body reanim with head/armor tracks,
    /// attached head/companion players, inline layers and attached shadows) inherit Modulate.
    /// </summary>
    public void SetSpawnFadeAlpha(float alpha)
    {
        _spawnFadeAlpha = Mathf.Clamp(alpha, 0f, 1f);
        ApplyCompositeAlpha();
    }

    /// <summary>Effective whole-sprite alpha after composing death and wave-entrance fades.</summary>
    public float CompositeDrawAlpha => Mathf.Clamp(_deathAlpha * _spawnFadeAlpha, 0f, 1f);
    public float SpawnFadeAlpha => _spawnFadeAlpha;
    public float DeathAlpha => _deathAlpha;

    private void ApplyCompositeAlpha()
    {
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_deathAlpha * _spawnFadeAlpha, 0f, 1f));
    }

    /// <summary>
    /// Original Zombie::GetDrawPos sets bodyY = -mAltitude. Backup dancers rise from altitude -200
    /// to 0, so the whole reanim layer is offset down by 200 at spawn and returns to its data root.
    /// Logical State.X/Y (collision, targeting, shadow anchors) is unchanged.
    /// </summary>
    private float _altitude;
    private float _drawOffsetX;
    private float _drawOffsetY;
    // v1.0.12: Plant::Draw 3950-3964 squished draw: g->SetScale(1, .25) around the draw origin.
    // DrawShadow is only called in the non-squished else branch (Plant.cpp 4005), so the
    // shadow is hidden while squished (SetShadowVisible gates on _squishedPose). The sprite
    // root scales every reanim child and freezes all animation players (Plant::Squish
    // RemoveEffects / Plant::Animate mFrame=0); rotation is untouched.
    private bool _squishedPose;
    private float _squishedDropY;
    private Vector2 _squishedRestoreScale = Vector2.One;
    public bool SquishedPoseActive => _squishedPose;
    public float SquishedDropY => _squishedDropY;

    public void SetAltitude(float altitude)
    {
        _altitude = float.IsFinite(altitude) ? altitude : 0f;
        ApplyDrawPosition();
        // r87: the grave clip is a world-Y line, so moving the sprite (altitude) also moves the
        // uniform even when ClipBottomLocal itself stays unchanged.
        Body?.RefreshClipWorldAnchor();
    }

    /// <summary>R50: update the total draw height offset after ActorSprite.Configure (Plant Actor
    /// dynamic FlowerPot presence). The body moves by the delta from the last offset; the shadow
    /// parameter receives the same cumulative delta on top of its data offset (which already
    /// contains the original configure-time height offset). Used by FlowerPot coverage changes.</summary>
    public void SetDynamicDrawHeightOffsetY(float drawHeightOffsetY)
    {
        if (!float.IsFinite(drawHeightOffsetY)) drawHeightOffsetY = 0f;
        var delta = drawHeightOffsetY - _drawHeightOffsetY;
        if (MathF.Abs(delta) < 0.0001f) return;
        _drawHeightOffsetY = drawHeightOffsetY;
        _dynamicDrawHeightOffsetY += delta;
        _basePosition.Y += delta;
        ApplyDrawPosition();
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        UpdateShadowTransform(parentScaleX, parentScaleY);
        Body?.RefreshClipWorldAnchor();
    }

    /// <summary>r116 3-8 Zombie::GetDrawPos mImageOffsetX/Y for the DOLPHIN_RIDER phases
    /// (RIDING +70 X, IN_JUMP +70+altitude X, WALKING_IN_POOL / ZOMBIE_DYING +50 Y).
    /// Composed with the source mBodyY=-mAltitude offset (SetAltitude).</summary>
    public void SetDrawOffset(float offsetX, float offsetY)
    {
        if (!float.IsFinite(offsetX)) offsetX = 0f;
        if (!float.IsFinite(offsetY)) offsetY = 0f;
        if (MathF.Abs(_drawOffsetX - offsetX) < 0.0001f && MathF.Abs(_drawOffsetY - offsetY) < 0.0001f)
            return;
        _drawOffsetX = offsetX;
        _drawOffsetY = offsetY;
        ApplyDrawPosition();
        Body?.RefreshClipWorldAnchor();
    }

    /// <summary>R163 Plant::Draw 3950-3964: a squished plant is drawn with the plant graphics
    /// scale forced to (1, 0.25). Original effective draw offset is 60 + aOffsetY, with
    /// flying Coffee Bean +30, FlowerPot -15, InstantCoffee -20 (Plant::Draw 3942/3952/3956).
    /// The caller passes that already-summed drop in actor-root pixels. Scaling this root flattens
    /// every reanim child (Body/Head/extraHeads/blink/companion) together; rotation is left
    /// untouched. ActorShadow is a child too, so ShadowScale/position are inverse-compensated
    /// (same math as ApplyShadowScale) and the drawn shadow stays world-identical. Particle
    /// effects live on separate layers and are never scaled by this method.</summary>
    public void SetSquishedPose(bool squished, float dropY)
    {
        if (!float.IsFinite(dropY)) dropY = 0f;
        if (_squishedPose == squished && (!squished || MathF.Abs(_squishedDropY - dropY) < 0.0001f))
            return;
        if (squished)
        {
            if (!_squishedPose) _squishedRestoreScale = Scale;
            _squishedPose = true;
            _squishedDropY = dropY;
            // Exact source SetScale(1.0f, 0.25f, 0.0f, 0.0f): absolute X=1, Y=.25.
            // v1.2.6: the squished Plant::Draw uses DrawSeedType, which mirrors SEED_LEFTPEATER
            // with the same aOffsetX += 80*aScaleX; aScaleX *= -1: keep the negative X sign.
            Scale = new Vector2(_leftPeaterMirror ? -1f : 1f, 0.25f);
        }
        else
        {
            _squishedPose = false;
            _squishedDropY = 0f;
            Scale = _squishedRestoreScale;
        }
        ApplyDrawPosition();
        // Original Plant::Draw 4005 only calls DrawShadow inside else (non-squished).
        // SetShadowVisible also gates on _squishedPose for every later SyncVisualFrame.
        SetShadowVisible(!squished);
        SyncAnimationFreeze();
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        if (_shadow is not null)
        {
            if (_shadowSpec is { } spec)
                _shadow.ShadowScale = new Vector2(spec.ScaleX * _shadowStageFactor / parentScaleX,
                    spec.ScaleY * _shadowStageFactor / parentScaleY);
            UpdateShadowTransform(parentScaleX, parentScaleY);
        }
        Body?.RefreshClipWorldAnchor();
    }

    private void ApplyDrawPosition()
    {
        Position = _basePosition + new Vector2(_drawOffsetX + _leftPeaterOffsetX,
            -_altitude + _drawOffsetY + _floatingOffsetY + (_squishedPose ? _squishedDropY : 0f));
    }

    /// <summary>
    /// v1.2.6 v1126-leftpeater-actor: 1051 Plant::UpdateReanim 2816-2820 for SEED_LEFTPEATER:
    ///   aOffsetX += 80.0f * aScaleX; aScaleX *= -1.0f;
    /// then SetPosition(aOffsetX, aOffsetY) + OverrideScale(aScaleX, aScaleY). This is the only
    /// place that flips the sprite: the +80*pre-mirror-scale offset becomes persistent sprite
    /// state consumed by ApplyDrawPosition, and X scale is negated once. Idempotent.
    /// </summary>
    public void EnableLeftPeaterMirror()
    {
        if (_leftPeaterMirror) return;
        var baseScaleX = Scale.X;
        _leftPeaterOffsetX = 80f * baseScaleX;
        _leftPeaterMirror = true;
        Scale = new Vector2(-baseScaleX, Scale.Y);
        ApplyDrawPosition();
        var parentScaleX = MathF.Abs(Scale.X) > 1e-6f ? Scale.X : 1f;
        var parentScaleY = MathF.Abs(Scale.Y) > 1e-6f ? Scale.Y : 1f;
        UpdateShadowTransform(parentScaleX, parentScaleY);
        Body?.RefreshClipWorldAnchor();
    }

    /// <summary>
    /// r65 Zombie::DrawReanim rising clip. bottomLocal is the visible lower edge in Body
    /// (reanim overlay) coordinates; null clears the clip. Head/companion use other local
    /// spaces and are intentionally untouched (ordinary/cone/pail grave risers have no Head).
    /// </summary>
    public void SetGraveRiseClip(float? bottomLocal)
    {
        var value = bottomLocal.HasValue && float.IsFinite(bottomLocal.Value) ? bottomLocal : (float?)null;
        if (Body is not null)
            Body.ClipBottomLocal = value;
    }

    /// <summary>
    /// Seek a non-looping timed reanim clip from the fixed 100 Hz state cursor (newspaper anim_gasp
    /// 13 frames @8fps, dancer anim_point 10 frames @24fps). The clip holds its last frame
    /// (PLAY_ONCE_AND_HOLD); the switch tick snapshots the previous pose with StartBlend.
    /// </summary>
    public bool SeekTimedClipFrame(string animation, int elapsedTicks, float rateFps, int blendTicks = 0)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        if (BodyDefinition?.FindAnimation(animation) is null)
            return false;
        var switched = !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched && blendTicks > 0)
            Body.StartBlend(blendTicks);
        if (!PlayBody(animation, false, 1f))
            return false;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        // r122: Reanimation::Update adds rate*.01/count per tick to mAnimTime, and
        // GetFrameTime for PLAY_ONCE_AND_HOLD maps mAnimTime over (count-1) intervals:
        // framePosition = elapsedTicks * rate/100 * (count-1)/count. The old elapsed*rate/100
        // reached the last frame early (e.g. Bobsled anim_jump 24f reached at tick 115 not 120).
        var localFrame = Math.Min(count - 1f, Math.Max(0, elapsedTicks) * MathF.Max(0f, rateFps) / 100f
            * (Math.Max(0f, count - 1f) / count));
        Body.SeekFramePosition(localFrame);
        if (!switched && Math.Abs(localFrame - _lastTimedClipFrame) > 0.0001f)
            StepBodyBlendTickMarked();
        else if (switched && blendTicks > 0 && localFrame > 0.0001f)
            StepBodyBlendTickMarked(); // R114: same-tick UpdateReanim already advanced the new timed clip (PLACING blend10→9)
        _lastTimedClipFrame = localFrame;
        _lastTimedClip = animation;
        return true;
    }

    /// <summary>R116: seek a PLAY_ONCE_AND_HOLD timed clip from the source float32 mAnimTime
    /// (0..1) rather than a tick count at a constant rate. Play-once frame time maps mAnimTime
    /// over FrameCount-1 intervals, so the cursor is mAnimTime*(FrameCount-1): warm anim_placeladder
    /// .02→.22/tick, chilled .01→.11/tick, final mAnimTime==1→last frame. This keeps the Blender
    /// same-tick decrement rules (switched with a non-zero source-local frame = blend10→9).</summary>
    public bool SeekTimedClipAtTime(string animation, float animTime, int blendTicks = 0)
    {
        if (Body is null || string.IsNullOrWhiteSpace(animation))
            return false;
        if (BodyDefinition?.FindAnimation(animation) is null)
            return false;
        var switched = !string.Equals(Body.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase);
        if (switched && blendTicks > 0)
            Body.StartBlend(blendTicks);
        if (!PlayBody(animation, false, 1f))
            return false;
        Body.AutoAdvance = false;
        _bodySeekControlled = true;
        var count = Math.Max(1f, Body.CurrentAnimation?.FrameCount ?? 1f);
        var localFrame = Math.Min(count - 1f, Math.Clamp(animTime, 0f, 1f) * Math.Max(0f, count - 1f));
        Body.SeekFramePosition(localFrame);
        if (!switched && Math.Abs(localFrame - _lastTimedClipFrame) > 0.0001f)
            StepBodyBlendTickMarked();
        else if (switched && blendTicks > 0 && localFrame > 0.0001f)
            StepBodyBlendTickMarked(); // same-tick UpdateReanim already advanced this new timed clip
        _lastTimedClipFrame = localFrame;
        _lastTimedClip = animation;
        return true;
    }

    private static IEnumerable<string> EnumerateTrackNames(ReanimPlayer? player)
    {
        if (player?.Definition is { } definition)
        {
            foreach (var track in definition.Tracks)
                yield return track.Name;
        }
    }

    public void SetPaperVisible(bool visible)
    {
        if (_visual?.PaperTrack is not { } track)
            return;
        if (visible)
            ShowTrack(track);
        else
            HideTrack(track);
    }

    public bool PlayPaperGasp() =>
        _visual?.PaperGasp is { } animation && PlayBody(animation, false, 1f, force: true);

    public bool PlayWalkNoPaper() =>
        _visual?.PaperWalkNoPaper is { } animation && PlayBody(animation, true, 1f);

    public bool PlayEatNoPaper(float speed = 1f) =>
        _visual?.PaperEatNoPaper is { } animation && PlayBody(animation, true, speed);

    public bool TryGetMuzzleLocal(out Vector2 muzzle)
    {
        UpdateAttachments();
        UpdateMuzzle();
        muzzle = _lastMuzzle;
        return _hasMuzzle;
    }

    /// <summary>
    /// r135: actor-root-local mouth centre of one attached head layer in its CURRENT visual
    /// shoot pose. The mouth point is the layer's data mouthTrack cel centre
    /// (ReanimPlayer.GetTrackCenterLocal) under that head player's attach overlay, scaled by
    /// the sprite and offset by its draw position - the same basis as PlayerTrackSpace / the
    /// Peashooter muzzle. The overlay is refreshed here from the body's current attach track
    /// relative to the layer's body-base frame (124 for Threepeater), so the reading does not
    /// depend on ActorSprite._Process having run after the latest visual sync. False when the
    /// layer / mouthTrack / track is missing (callers keep the original origin).
    /// </summary>
    public bool TryGetHeadMouthLocal(int layerIndex, out Vector2 mouth)
    {
        mouth = default;
        if (_visual?.AttachmentLayers is not { } layers || layerIndex < 0 || layerIndex >= layers.Count)
            return false;
        if (layerIndex >= _extraHeads.Count || layerIndex >= _extraHeadBaseFrames.Count)
            return false;
        var layer = layers[layerIndex];
        if (string.IsNullOrWhiteSpace(layer.MouthTrack))
            return false;
        var player = _extraHeads[layerIndex];
        if (player.Definition?.FindTrack(layer.MouthTrack) is null)
            return false;
        if (Body is not null && !string.IsNullOrWhiteSpace(layer.AttachTrack) && Body.HasTrack(layer.AttachTrack))
            player.OverlayTransform = Body.GetAttachOverlayTransform(layer.AttachTrack, _extraHeadBaseFrames[layerIndex]);
        var local = player.GetTrackCenterLocal(layer.MouthTrack);
        var scaled = new Vector2(local.X * Scale.X, local.Y * Scale.Y);
        mouth = new Vector2(Position.X + scaled.X, Position.Y - _drawHeightOffsetY + scaled.Y);
        return true;
    }

    private void UpdateAttachments()
    {
        if (Head is not null && Body is not null)
        {
            Head.OverlayTransform = string.IsNullOrWhiteSpace(_attachmentTrack)
                ? Transform2D.Identity
                : Body.GetAttachOverlayTransform(_attachmentTrack, _headBaseFrame);
        }

        UpdateCompanionAttachment();
    }

    /// <summary>
    /// Attached reanims use the body track delta current * inverse(base pose). FLAG_ZOMBIE
    /// sets the body reanim's mFrameBasePose=0 (Zombie.cpp:595), so the base pose is
    /// global frame 0 even while anim_walk2 / anim_eat starts at a later frame.
    /// </summary>
    private void UpdateCompanionAttachment()
    {
        if (Companion is null || _visual?.Companion is not { } companionSpec || Body is null)
            return;
        if (string.IsNullOrWhiteSpace(companionSpec.AttachTrack))
            Companion.OverlayTransform = Transform2D.Identity;
        else if (companionSpec.AttachBaseFrame >= 0)
            Companion.OverlayTransform = Body.GetAttachOverlayTransform(
                companionSpec.AttachTrack, companionSpec.AttachBaseFrame);
        else
            Companion.OverlayTransform = Body.GetAttachOverlayTransform(companionSpec.AttachTrack);
    }

    /// <summary>DropFlag removes the attached flag reanimation (RemoveReanimation) for good.</summary>
    public void SetCompanionVisible(bool visible)
    {
        if (Companion is not null)
            Companion.Visible = visible;
    }

    /// <summary>SetupReanimForLostArm for FLAG_ZOMBIE: swap the attached Zombie_flag art to flag3.</summary>
    public bool ApplyCompanionArmDropImage()
    {
        if (Companion is null || _visual?.Companion?.ArmDropImage is not { } swap)
            return false;
        return Companion.SetTrackImageOverride(swap.Track, swap.ImageSymbol);
    }

    /// <summary>
    /// ReanimShowPrefix(prefix, RENDER_GROUP_NORMAL): un-hide all matching body/head tracks.
    /// Used by DropFlag to restore anim_innerarm1..3 when the flag-holding arm is removed.
    /// </summary>
    public void ShowTracksWithPrefix(IEnumerable<string>? prefixes)
    {
        if (prefixes is null)
            return;
        foreach (var prefix in prefixes)
        {
            if (string.IsNullOrWhiteSpace(prefix))
                continue;
            foreach (var track in EnumerateTrackNames(Body))
                if (track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    ShowTrack(track);
            foreach (var track in EnumerateTrackNames(Head))
                if (track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    ShowTrack(track);
            foreach (var track in EnumerateTrackNames(Companion))
                if (track.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    ShowTrack(track);
        }
    }

    private void UpdateMuzzle()
    {
        _hasMuzzle = false;
        if (_muzzle is null)
            return;

        var headSpace = Head is null ? null : new PlayerTrackSpace(this, Head);
        var bodySpace = Body is null ? null : new PlayerTrackSpace(this, Body);
        MuzzleSolver.TryResolve(_muzzle, headSpace, bodySpace, out var point);
        // v1.2.6 v1126-leftpeater-actor: OffsetInPixels board-pixel offsets are added AFTER the
        // space transform (GetTrackOriginLocal), so for the mirrored SEED_LEFTPEATER the raw
        // +24 muzzle offset would point to the unmirrored side. 1051 Plant::Fire 4641-4647 uses
        // mX - GetPeaHeadOffset().X + 27; the mirrored mouth local is 80-(stem+24) = 56-stem,
        // and the existing ReleaseShot formula mX + muzzleX - 29 then lands on 27-stem. Mirror
        // the pixel offset's X contribution once here (only when the mirror is active and the
        // offset is resolved in board pixels; track-space offsets are already mirrored by Scale.X).
        if (_leftPeaterMirror && _muzzle is { OffsetInPixels: true } mirroredMuzzle)
            point = new ActorPoint(point.X - 2f * mirroredMuzzle.OffsetX, point.Y);
        _lastMuzzle = new Vector2(point.X, point.Y);
        _hasMuzzle = true;
    }

    /// <summary>r153 P_31 PUMPKIN: original Plant::Draw 4016-4023 draws the pumpkin reanim's
    /// render group 1 (Pumpkin_back, Plant.cpp 407) inside the inner normal plant's Draw, before
    /// its own body. This creates the sibling ReanimPlayer that will draw only that track; the
    /// PlantActor mirrors the pumpkin body player's cursor/additive colour into it each sync.
    /// Tracks other than backTrack are hidden. Inserted before Body so the sibling child order
    /// is: shadow (ActorSprite._Draw) -> pumpkin back -> inner plant body.
    /// </summary>
    public ReanimPlayer? EnsurePumpkinBack(ReanimAssetLibrary library, string reanimName,
        string animation, string backTrack)
    {
        if (_pumpkinBack is not null)
            return _pumpkinBack;
        if (Body is null || string.IsNullOrWhiteSpace(reanimName) || string.IsNullOrWhiteSpace(backTrack))
            return null;
        var definition = library.LoadDefinition(reanimName);
        if (definition is null || definition.FindAnimation(animation) is null ||
            definition.FindTrack(backTrack) is null)
            return null;
        var player = CreatePlayer(definition, animation, "PumpkinBack");
        foreach (var track in definition.Tracks)
            if (!string.Equals(track.Name, backTrack, StringComparison.OrdinalIgnoreCase))
                player.HiddenTracks.Add(track.Name);
        AddChild(player);
        MoveChild(player, Body.GetIndex());
        _pumpkinBack = player;
        return player;
    }

    public void ApplyHiddenTracks()
    {
        if (_visual is null)
            return;
        foreach (var track in _visual.HiddenTracks)
            HideTrack(track);
        foreach (var track in _visual.VisibleTracks)
            ShowTrack(track);
    }

    private static ReanimPlayer CreatePlayer(ReanimDefinition definition, string animation, string name)
    {
        var resolved = definition.FindAnimation(animation)?.Name
                       ?? definition.FirstAnimation?.Name
                       ?? throw new InvalidOperationException($"reanim '{definition.Name}' has no animation '{animation}' and no fallback");
        var player = new ReanimPlayer
        {
            Name = name,
            AutoAdvance = false,
        };
        player.Configure(definition, resolved);
        return player;
    }

    private sealed class PlayerTrackSpace(ActorSprite owner, ReanimPlayer player) : IMuzzleSpace
    {
        public bool HasTrack(string track) => player.HasTrack(track);

        // Plant::GetPeaHeadOffset reads the raw reanim track translation; Plant::Fire adds
        // (24,-33) on the logical mY without PlantDrawHeightOffset. The sprite carries that
        // height offset for drawing only, so remove it from the actor-root muzzle basis.
        private Vector2 SourceRootPosition =>
            new(owner.Position.X, owner.Position.Y - owner._drawHeightOffsetY);

        public ActorPoint GetTrackPointLocal(string track, float offsetX, float offsetY)
        {
            var local = player.GetTrackPointLocal(track, new Vector2(offsetX, offsetY));
            var scaled = new Vector2(local.X * owner.Scale.X, local.Y * owner.Scale.Y);
            var root = SourceRootPosition;
            return new ActorPoint(root.X + scaled.X, root.Y + scaled.Y);
        }

        public ActorPoint GetTrackOriginLocal(string track)
        {
            var local = player.GetTrackPointLocal(track, Vector2.Zero);
            var scaled = new Vector2(local.X * owner.Scale.X, local.Y * owner.Scale.Y);
            var root = SourceRootPosition;
            return new ActorPoint(root.X + scaled.X, root.Y + scaled.Y);
        }
    }
}
