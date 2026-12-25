using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>r116 3-6 Z_13 ZAMBONI / Z_14 ZOMBIE_BOBSLED_TEAM presentation selection.
/// All clip names/rates and image symbols come from actors.json + the original reanims.
/// r122: Bobsled sled draw passes, outside/inside images, follower ordering, crash motion/fade
/// and the PHASE_ZOMBIE_BURNED look restored from Zombie::DrawBobsledReanim / DrawReanim.
/// Called from ZombieActor.ApplyVisualState before the generic Phase switch.</summary>
public sealed partial class ZombieActor
{
    private int _zamboniDamageStageApplied = -2;
    // r122 two sled pieces live on the actor that the source's DrawBobsledReanim pass belongs to:
    //   Sliding / Burned / Boarding(<.5) / preview: back then front, before slot 2's body.
    //   Boarding(>=.5): front after the leader body (slot 0), back before the last body (slot 3).
    //   Crashing: front only, after the leader body (inside skipped while crashed).
    private Sprite2D? _bobsledSledFront;
    private Sprite2D? _bobsledSledInside;
    private int _bobsledSledFrontKind = -1;
    private int _bobsledSledInsideKind = -1;
    // r122 TakeBodyDamage 7869-7873: on entering body damage index 2 the Zamboni adds one
    // attached ZAMBONI_SMOKE burst at actor+(27,72) (AddAttachedParticle -> follows the zombie).
    private ParticleEffectNode? _zamboniLowHealthSmokeNode;
    private Vector2 _zamboniLowHealthSmokeAnchor;
    private bool _zamboniLowHealthSmokeAnchorValid;
    public ParticleEffectNode? ZamboniLowHealthSmokeNode => _zamboniLowHealthSmokeNode;

    private void ResetWorld3R116VisualState()
    {
        _zamboniDamageStageApplied = -2;
        _bobsledSledFront = null;
        _bobsledSledInside = null;
        _bobsledSledFrontKind = -1;
        _bobsledSledInsideKind = -1;
        _zamboniSmokeNode = null;
        _zamboniSmokeAnchorValid = false;
        _zamboniLowHealthSmokeNode = null;
        _zamboniLowHealthSmokeAnchorValid = false;
    }

    /// <summary>r116 3-7: GetBodyDamageIndex image overrides shared by the live anim_drive and
    /// the DAMAGE_SPIKE dying wheelie clips (source TakeBodyDamage 7852-7856 sets DAMAGE2
    /// before calling ZamboniDeath, so the wheelie death shows the broken vehicle art).</summary>
    private void ApplyZamboniDamageStageImages()
    {
        if (Sprite is null)
            return;
        var stage = State.ZamboniDamageStage;
        if (stage == _zamboniDamageStageApplied || stage < 1 || Sprite.BodyDefinition is not { } body)
            return;
        _zamboniDamageStageApplied = stage;
        var suffix = stage == 1 ? "1" : "2";
        var symbol1 = "IMAGE_REANIM_ZOMBIE_ZAMBONI_1_DAMAGE" + suffix;
        var symbol2 = "IMAGE_REANIM_ZOMBIE_ZAMBONI_2_DAMAGE" + suffix;
        Assets.RegisterImageAlias(body, symbol1, "reanim/Zombie_zamboni_1_damage" + suffix + ".png");
        Assets.RegisterImageAlias(body, symbol2, "reanim/Zombie_zamboni_2_damage" + suffix + ".png");
        Sprite.SetTrackImageOverride("Zombie_zamboni_1", symbol1);
        Sprite.SetTrackImageOverride("Zombie_zamboni_2", symbol2);
    }

    /// <summary>Zamboni: GetDrawPos already puts the overlay at (83,-31); the body plays
    /// anim_drive LOOP at mAnimRate 12 (ZombieInitialize 467). TakeBodyDamage ZAMBONI swaps the
    /// two hood tracks to the data damage images: GetBodyDamageIndex 1 (<2/3) DAMAGE1, 2 (<1/3)
    /// DAMAGE2 (Zombie.cpp 7862-7875). No generic walking/eating animation exists for it.</summary>
    private bool ApplyZamboniVehicleVisual()
    {
        if (Sprite is null)
            return false;
        ApplyZamboniDamageStageImages();
        UpdateZamboniLowHealthSmoke();
        var fps = Sprite.BodyDefinition?.Fps ?? 12f;
        var current = Sprite.Body?.CurrentAnimation?.Name;
        if (!string.Equals(current, "anim_drive", StringComparison.OrdinalIgnoreCase))
            Sprite.PlayBody("anim_drive", true, 12f / MathF.Max(0.001f, fps));
        else if (Sprite.Body is not null)
            Sprite.Body.AutoAdvance = true; // r118: resume after an (impossible-for-Zamboni) freeze hold
        return true;
    }

    /// <summary>r122 TakeBodyDamage ZAMBONI 7862-7875: when aBodyHealth crosses into damage
    /// index 2 (bodyHealth < 1/3 max) the source calls AddAttachedParticle(27,72,ZAMBONI_SMOKE).
    /// AddAttachedParticle adds the particle at mX+27,mY+72 and AttachmentUpdateAndMove shifts
    /// the live system by the zombie's per-tick delta during its 20-tick lifetime.</summary>
    private void UpdateZamboniLowHealthSmoke()
    {
        if (Sprite is null || State.ZamboniDamageStage < 2 || !State.IsAlive || State.AshDeathStarted)
            return;
        var anchor = new Vector2(State.X + 27f, State.Y + 72f);
        if (_zamboniLowHealthSmokeNode is null || !GodotObject.IsInstanceValid(_zamboniLowHealthSmokeNode))
        {
            _zamboniLowHealthSmokeNode = null;
            if (!ParticleCatalog.TryGet("zamboni_smoke", out var definition))
                return;
            var seed = unchecked((uint)State.Handle * 2654435761u ^ (uint)(Host.Tick + 1) * 2246822519u ^ 0x5A4D4F4Bu);
            var state = new ParticleEffectState(definition, anchor.X, anchor.Y, seed);
            var node = new ParticleEffectNode
            {
                Name = "ParticleEffect_zamboni_smoke_damage2",
                ZIndex = ActorRenderOrderRules.ZombieEffectZ(State, 0),
            };
            node.Configure(state, Assets, Host, Host.Tick);
            var parent = GetParent();
            if (parent is not null && IsInsideTree())
            {
                parent.AddChild(node);
                node.Position = Vector2.Zero;
            }
            else
            {
                AddChild(node);
                node.Position = -new Vector2(State.X, State.Y);
            }
            _zamboniLowHealthSmokeNode = node;
            _zamboniLowHealthSmokeAnchor = anchor;
            _zamboniLowHealthSmokeAnchorValid = true;
            return;
        }
        if (_zamboniLowHealthSmokeAnchorValid && _zamboniLowHealthSmokeNode.State is { } smokeState)
        {
            var delta = anchor - _zamboniLowHealthSmokeAnchor;
            if (delta.LengthSquared() > 0.0001f)
                smokeState.Translate(delta.X, delta.Y);
        }
        _zamboniLowHealthSmokeAnchor = anchor;
        _zamboniLowHealthSmokeAnchorValid = true;
    }

    /// <summary>R140: source DieNoLoot/AttachmentDie kills the parent-layer attached smoke
    /// when the actor actually leaves the board. Detach from the row layer immediately so
    /// no frame can keep drawing it, clear the actor ref/anchor, then QueueFree.</summary>
    private void ReleaseZamboniLowHealthSmokeAttachment()
    {
        var node = _zamboniLowHealthSmokeNode;
        _zamboniLowHealthSmokeNode = null;
        _zamboniLowHealthSmokeAnchorValid = false;
        if (node is null || !GodotObject.IsInstanceValid(node)) return;
        if (!node.IsQueuedForDeletion())
        {
            if (node.IsInsideTree()) node.GetParent()?.RemoveChild(node);
            node.QueueFree();
        }
    }

    /// <summary>Bobsled team member clips: SLIDING anim_push LOOP 30fps; BOARDING anim_jump
    /// PLAY_ONCE_AND_HOLD 20fps seeked from the 100 Hz BobsledAnimTicks cursor; CRASHING
    /// anim_walk at the crash walker's _ground rate, seeded at crash start (leader 0, follower
    /// Rand(0,1)); BURNED anim rate 0 keeps the current clip/cursor. After Walkers the ordinary
    /// walker continues the same anim_walk gait. r122 sled layers replace the old leader-only
    /// child that was always painted underneath every zombie.</summary>
    private bool ApplyBobsledTeamVisual()
    {
        if (Sprite is null)
            return false;
        var phase = (BobsledPhase)State.BobsledState;
        if (phase == BobsledPhase.Walkers)
        {
            HideBobsledSled();
            return false;
        }
        var body = Sprite.Body;
        switch (phase)
        {
            case BobsledPhase.Sliding:
            {
                var fps = Sprite.BodyDefinition?.Fps ?? 12f;
                var current = body?.CurrentAnimation?.Name;
                if (!string.Equals(current, "anim_push", StringComparison.OrdinalIgnoreCase))
                    Sprite.PlayBody("anim_push", true, 30f / MathF.Max(0.001f, fps));
                else if (body is not null)
                    body.AutoAdvance = true; // r118: resume after a freeze hold
                break;
            }
            case BobsledPhase.Boarding:
                // Source PlayZombieReanim(anim_jump, PLAY_ONCE_AND_HOLD, 0, 20f): mAnimTime grows
                // by 20*.01/24 once per 100 Hz Update. BobsledAnimTicks counts UpdateZombieBobsled
                // passes, and the switch tick (AnimTicks==0) also ends with one Reanimation::Update,
                // so the drawn mAnimTime is (BobsledAnimTicks+1)*20*.01/24.
                Sprite.SeekTimedClipFrame("anim_jump", State.BobsledAnimTicks + 1, 20f, 0);
                break;
            case BobsledPhase.Crashing:
                // r122: StartWalkAnim(0) at crash: anim_walk with the _ground gait rate; followers
                // start at Rand(0,1). The cursor lives in the state (WalkLocalFrame) so both the
                // 150 crashing ticks and the post-crash walker use one source-timed cursor.
                Sprite.SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame, 0);
                break;
            case BobsledPhase.Burned:
                // ApplyBurn: SetAnimRate(0) -> clip and cursor freeze while the blackened team
                // remains on the board for the 300-tick PHASE_ZOMBIE_BURNED countdown.
                if (body is not null)
                {
                    body.AutoAdvance = false;
                    // Zombie::DrawReanim 5684-5689: PHASE_ZOMBIE_BURNED overrides tint to opaque
                    // black and disables the additive pass for the whole body reanim.
                    Sprite.SetColorOverride(new Color(0f, 0f, 0f, 1f), Colors.Black);
                }
                break;
            default:
                HideBobsledSled();
                return false;
        }
        UpdateBobsledSledLayer(phase);
        return true;
    }

    private ActorInstance? ResolveBobsledLeader()
    {
        if (State.BobsledSlot == 0)
            return State;
        if (State.BobsledSlot < 0 || State.BobsledLeaderHandle == 0)
            return null;
        // FindTeamActor (not FindActor): a burned sled team is IsAlive=false (PHASE_ZOMBIE_BURNED)
        // yet still draws the shared sled until the 300-tick countdown ends.
        return Host.FindTeamActor(State.BobsledLeaderHandle);
    }

    /// <summary>GetHelmDamageIndex 5804-5817 on a given member state: &lt;1/3 max -> 2, &lt;2/3 -> 1, else 0.</summary>
    private static int HelmetDamageIndexOf(ActorInstance st)
    {
        var max = st.HelmetMaxHealth;
        if (max <= 0) return 0;
        if (st.HelmetHealth < max / 3) return 2;
        if (st.HelmetHealth < (max * 2) / 3) return 1;
        return 0;
    }

    private static float BobsledCrashSlide(float counter)
    {
        // PvzpAnimateCurveFloat(150, 0, mPhaseCounter, 0, 50, CURVE_EASE_OUT):
        // warped time = (counter-150)/(0-150); CURVE_EASE_OUT = 2t-t^2.
        var t = Mathf.Clamp((counter - 150f) / -150f, 0f, 1f);
        return 50f * (2f * t - t * t);
    }

    /// <summary>r122 Zombie::DrawBobsledReanim (PvZ-Portable Zombie.cpp 5393-5541): exact
    /// before/after pass and inside/front image of the shared sled relative to the member
    /// currently being drawn. Children at relative Z 0 are ordered by tree position: before
    /// Sprite = drawn before this member's body; appended after Sprite = after its body, both
    /// still within this actor's own render-order slot (same convention as IceTrapBack/Front).</summary>
    private void UpdateBobsledSledLayer(BobsledPhase phase)
    {
        if (State.BobsledSlot < 0)
        {
            HideBobsledSled();
            return;
        }
        var leader = ResolveBobsledLeader();
        if (leader is null)
        {
            HideBobsledSled();
            return;
        }
        var slot = State.BobsledSlot;
        var frontBefore = false;
        var frontAfter = false;
        var backBefore = false;
        if (State.IsPreview)
        {
            // ZOMBIE_WAVE_CUTSCENE branch: the single preview zombie draws sled back before its
            // body and sled front after it.
            backBefore = slot == 0;
            frontAfter = slot == 0;
        }
        else if (phase == BobsledPhase.Crashing)
        {
            // crashed: draw sled back and front after the leader zombie. The back (inside) piece
            // is skipped because aBobsledDamageStatus==3.
            frontAfter = slot == 0;
        }
        else if (phase == BobsledPhase.Sliding || phase == BobsledPhase.Burned)
        {
            // sliding or burned: draw sled back and front before the 2nd follower's body (slot 2).
            if (slot == 2) { backBefore = true; frontBefore = true; }
        }
        else if (phase == BobsledPhase.Boarding)
        {
            // Same mAnimTime formula as the seek above (+1 for the switch-tick Update).
            var animTime = (leader.BobsledAnimTicks + 1) * 20f * 0.01f / 24f;
            if (animTime < 0.5f)
            {
                if (slot == 2) { backBefore = true; frontBefore = true; }
            }
            else
            {
                if (slot == 0) frontAfter = true;
                else if (slot == 3) backBefore = true;
            }
        }

        if (!frontBefore && !frontAfter && !backBefore)
        {
            HideBobsledSled();
            return;
        }

        // aOffsetX = leader.mPosX + drawPos.mImageOffsetX - mPosX - 76; aOffsetY = 15.
        // Actor root == logical mPos, so relative = leader.X - State.X - 76.
        var x = leader.X - State.X - 76f;
        var y = 15f;
        var alpha = 1f;
        var burned = phase == BobsledPhase.Burned;
        var crashing = phase == BobsledPhase.Crashing;
        var kind = HelmetDamageIndexOf(leader) + 1;
        if (crashing)
        {
            kind = 4; // Zombie_bobsled4.png while crashing
            var counter = Mathf.Clamp((float)State.BobsledPhaseCounter, 0f, 150f);
            x += (150f - counter) * leader.Speed / 2f; // ZOMBIE_LIMP_SPEED_FACTOR = 2
            x -= BobsledCrashSlide(counter);
            y += 5f + 5f * Mathf.Clamp((150f - counter) / 75f, 0f, 1f);
            alpha = Mathf.Clamp(counter / 30f, 0f, 1f);
        }
        alpha *= WaveSpawnFadeAlpha;
        var color = burned ? new Color(0f, 0f, 0f, alpha) : new Color(1f, 1f, 1f, alpha);
        var hitFlash = leader.JustGotShotCounter > 0 && !burned;
        var hitGray = Mathf.Clamp(leader.JustGotShotCounter * 10, 0, 255) / 255f;

        if (backBefore)
            UpdateBobsledSledNode(ref _bobsledSledInside, ref _bobsledSledInsideKind, "BobsledSledInside",
                "Zombie_bobsled_inside.png", true, new Vector2(x, y), color, hitFlash, hitGray);
        else if (_bobsledSledInside is not null && GodotObject.IsInstanceValid(_bobsledSledInside))
            _bobsledSledInside.Visible = false;
        // Front must be ordered AFTER the inside piece when both are drawn before slot2: inserting
        // each child immediately before Sprite in this order yields [Inside, Front, Sprite,...].
        if (frontBefore || frontAfter)
            UpdateBobsledSledNode(ref _bobsledSledFront, ref _bobsledSledFrontKind, "BobsledSled",
                "Zombie_bobsled" + kind + ".png", frontBefore, new Vector2(x, y), color, hitFlash, hitGray);
        else if (_bobsledSledFront is not null && GodotObject.IsInstanceValid(_bobsledSledFront))
            _bobsledSledFront.Visible = false;
    }

    private void UpdateBobsledSledNode(ref Sprite2D? node, ref int loadedKind, string nodeName,
        string textureFile, bool beforeBody, Vector2 position, Color color, bool hitFlash, float hitGray)
    {
        if (node is null || !GodotObject.IsInstanceValid(node))
        {
            node = new Sprite2D
            {
                Name = nodeName,
                Centered = false,
                ZIndex = 0,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            AddChild(node);
            loadedKind = -1;
        }
        var wantedKind = textureFile.GetHashCode();
        if (loadedKind != wantedKind)
        {
            loadedKind = wantedKind;
            node.Texture = LimbParticleTextures.Load(textureFile, Assets);
        }
        node.Position = position;
        node.Modulate = color;
        node.Visible = node.Texture is not null;
        // r122 DrawBobsledReanim 5521-5538: after each normal sled piece, while the LEADER's
        // mJustGotShotCounter>0, draw an ADD-blended copy with Color(gray,gray,gray,255). The
        // additive copy is a child of its normal piece so tree order + inherited alpha stay exact.
        var add = node.GetNodeOrNull<Sprite2D>("AdditiveFlash");
        if (hitFlash && node.Texture is not null)
        {
            if (add is null)
            {
                add = new Sprite2D
                {
                    Name = "AdditiveFlash",
                    Centered = false,
                    Position = Vector2.Zero,
                    ZIndex = 0,
                    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                };
                node.AddChild(add);
            }
            add.Texture = node.Texture;
            add.Modulate = new Color(hitGray, hitGray, hitGray, 1f);
            add.Visible = true;
        }
        else if (add is not null)
        {
            add.Visible = false;
        }
        // before-body pass: immediately before this actor's Sprite child; after-body: last child.
        if (beforeBody)
        {
            var spriteIndex = Sprite is not null ? Sprite.GetIndex() : 0;
            if (node.GetIndex() > spriteIndex)
                MoveChild(node, spriteIndex);
        }
        else if (node.GetIndex() != GetChildCount() - 1)
        {
            MoveChild(node, -1);
        }
    }

    private void HideBobsledSled()
    {
        if (_bobsledSledFront is not null && GodotObject.IsInstanceValid(_bobsledSledFront))
            _bobsledSledFront.Visible = false;
        if (_bobsledSledInside is not null && GodotObject.IsInstanceValid(_bobsledSledInside))
            _bobsledSledInside.Visible = false;
    }

    /// <summary>State-based GetHelmDamageIndex used by the leader (kept for compatibility).</summary>
    private int HelmetDamageIndex() => HelmetDamageIndexOf(State);
}
