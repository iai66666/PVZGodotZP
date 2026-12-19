using System;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>r116 3-6 Z_13 ZAMBONI / Z_14 ZOMBIE_BOBSLED_TEAM presentation selection.
/// All clip names/rates and image symbols come from actors.json + the original reanims.
/// Called from ZombieActor.ApplyVisualState before the generic Phase switch.</summary>
public sealed partial class ZombieActor
{
    private int _zamboniDamageStageApplied = -2;
    private Sprite2D? _bobsledSled;
    private int _bobsledSledKind = -1;

    private void ResetWorld3R116VisualState()
    {
        _zamboniDamageStageApplied = -2;
        _bobsledSled = null;
        _bobsledSledKind = -1;
        _zamboniSmokeNode = null;
        _zamboniSmokeAnchorValid = false;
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
        var fps = Sprite.BodyDefinition?.Fps ?? 12f;
        var current = Sprite.Body?.CurrentAnimation?.Name;
        if (!string.Equals(current, "anim_drive", StringComparison.OrdinalIgnoreCase))
            Sprite.PlayBody("anim_drive", true, 12f / MathF.Max(0.001f, fps));
        else if (Sprite.Body is not null)
            Sprite.Body.AutoAdvance = true; // r118: resume after an (impossible-for-Zamboni) freeze hold
        return true;
    }

    /// <summary>Bobsled team member clips: SLIDING anim_push LOOP 30fps; BOARDING anim_jump
    /// PLAY_ONCE_AND_HOLD 20fps seeked from the 100 Hz BobsledAnimTicks cursor; CRASHING
    /// anim_walk (BobsledCrash StartWalkAnim(0)); after Walkers the ordinary walker applies.
    /// The lead also draws the sled sprite: Zombie_bobsled1..4 by GetHelmDamageIndex, 4 while
    /// crashing (Zombie::DrawBobsledReanim 5488-5519), at leader+( -76, 15).</summary>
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
        if (phase == BobsledPhase.Sliding)
        {
            var fps = Sprite.BodyDefinition?.Fps ?? 12f;
            var current = Sprite.Body?.CurrentAnimation?.Name;
            if (!string.Equals(current, "anim_push", StringComparison.OrdinalIgnoreCase))
                Sprite.PlayBody("anim_push", true, 30f / MathF.Max(0.001f, fps));
            else if (Sprite.Body is not null)
                Sprite.Body.AutoAdvance = true; // r118: resume after a freeze hold
        }
        else if (phase == BobsledPhase.Boarding)
        {
            Sprite.SeekTimedClipFrame("anim_jump", State.BobsledAnimTicks, 20f, 0);
        }
        else if (phase == BobsledPhase.Crashing)
        {
            var fps = Sprite.BodyDefinition?.Fps ?? 12f;
            var current = Sprite.Body?.CurrentAnimation?.Name;
            if (!string.Equals(current, "anim_walk", StringComparison.OrdinalIgnoreCase))
                Sprite.PlayBody("anim_walk", true, 1f);
            else if (Sprite.Body is not null)
                Sprite.Body.AutoAdvance = true; // r118: resume after a freeze hold
        }
        UpdateBobsledSled(phase);
        return true;
    }

    private void UpdateBobsledSled(BobsledPhase phase)
    {
        if (State.BobsledSlot != 0)
        {
            HideBobsledSled();
            return;
        }
        var kind = phase == BobsledPhase.Crashing ? 4 : HelmetDamageIndex() + 1;
        if (_bobsledSled is null || !GodotObject.IsInstanceValid(_bobsledSled))
        {
            var sprite = new Sprite2D
            {
                Name = "BobsledSled",
                Centered = false,
                ZIndex = -1,
                Position = new Vector2(-76f, 15f),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            AddChild(sprite);
            _bobsledSled = sprite;
            _bobsledSledKind = -1;
        }
        if (_bobsledSledKind != kind)
        {
            _bobsledSledKind = kind;
            _bobsledSled!.Texture = LimbParticleTextures.Load("Zombie_bobsled" + kind + ".png", Assets);
        }
        _bobsledSled!.Visible = true;
    }

    private void HideBobsledSled()
    {
        if (_bobsledSled is not null && GodotObject.IsInstanceValid(_bobsledSled))
            _bobsledSled.Visible = false;
    }

    /// <summary>GetHelmDamageIndex 5804-5817: &lt;1/3 max -> 2, &lt;2/3 -> 1, else 0.</summary>
    private int HelmetDamageIndex()
    {
        var max = State.HelmetMaxHealth;
        if (max <= 0) return 0;
        if (State.HelmetHealth < max / 3) return 2;
        if (State.HelmetHealth < (max * 2) / 3) return 1;
        return 0;
    }
}
