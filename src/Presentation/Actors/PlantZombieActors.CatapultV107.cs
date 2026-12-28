using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>v1.0.7 Z_23 CATAPULT damage art, smoke, shake and DAMAGE_SPIKE death visuals.
/// Source Zombie.cpp UpdateReanim 5290-5327, TakeBodyDamage 7877-7896, CatapultDeath 6541-6560.</summary>
public sealed partial class ZombieActor
{
    private ParticleEffectNode? _catapultLowHealthSmokeNode;
    private Vector2 _catapultLowHealthSmokeAnchor;
    private bool _catapultLowHealthSmokeAnchorValid;
    private bool _catapultLowHealthSmokeCreated;
    private bool _catapultDamageAliasesRegistered;

    private void ApplyCatapultDamageStageImages()
    {
        if (Sprite?.BodyDefinition is not { } body) return;
        if (!_catapultDamageAliasesRegistered)
        {
            void Alias(string symbol, string file)
            {
                if (!body.ImageFiles.ContainsKey(symbol))
                    Assets.RegisterImageAlias(body, symbol, file);
            }
            Alias("IMAGE_REANIM_ZOMBIE_CATAPULT_SIDING_DAMAGE", "reanim/Zombie_catapult_siding_damage.png");
            Alias("IMAGE_REANIM_ZOMBIE_CATAPULT_POLE_DAMAGE", "reanim/Zombie_catapult_pole_damage.png");
            Alias("IMAGE_REANIM_ZOMBIE_CATAPULT_POLE_DAMAGE_WITHBALL", "reanim/Zombie_catapult_pole_damage_withball.png");
            _catapultDamageAliasesRegistered = true;
        }
        if (State.CatapultDamageStage >= 1 || State.CatapultSpikeDeathActive)
            Sprite.SetTrackImageOverride("Zombie_catapult_siding", "IMAGE_REANIM_ZOMBIE_CATAPULT_SIDING_DAMAGE");
    }


    private void ApplyCatapultPoleOverride()
    {
        if (Sprite is null || !_catapultDamageAliasesRegistered) return;
        var damaged = State.CatapultDamageStage >= 2 || State.CatapultSpikeDeathActive;
        var hasBalls = State.CatapultSummonCounter != 0;
        var symbol = damaged
            ? (hasBalls ? "IMAGE_REANIM_ZOMBIE_CATAPULT_POLE_DAMAGE_WITHBALL" : "IMAGE_REANIM_ZOMBIE_CATAPULT_POLE_DAMAGE")
            : (hasBalls ? "IMAGE_REANIM_ZOMBIE_CATAPULT_POLE_WITHBALL" : "IMAGE_REANIM_ZOMBIE_CATAPULT_POLE");
        Sprite.SetTrackImageOverride("Zombie_catapult_pole", symbol);
    }

    /// <summary>TakeBodyDamage 7891-7894: entering body damage index 2 adds one attached
    /// ZAMBONI_SMOKE burst at raw mPos +(47,77), renderOrder+0. That raw offset is the original
    /// source position and is deliberately NOT re-expressed in reanim space: with the source
    /// Catapult VisualRootOffset (-10,-26) from GetDrawPos 5977-5980 it maps to reanim-local
    /// (57,103), inside the Zombie_catapult_engine canister track (origin ~44,76, 39x47 * .9).
    /// One 20-tick system follows the live body delta; never re-created after expiry.</summary>
    private void UpdateCatapultLowHealthSmoke()
    {
        if (Sprite is null || State.CatapultDamageStage < 2 || !State.IsAlive || State.ImmediateBodyRemoval || State.AshDeathStarted)
            return;
        if (State.Definition.FindComponent("catapult") is not { } profile) return;
        var anchor = new Vector2(State.X + profile.GetFloat("lowHealthSmokeOffsetX", 47f),
            State.Y + profile.GetFloat("lowHealthSmokeOffsetY", 77f));
        if (_catapultLowHealthSmokeNode is not null && GodotObject.IsInstanceValid(_catapultLowHealthSmokeNode))
        {
            if (_catapultLowHealthSmokeAnchorValid && _catapultLowHealthSmokeNode.State is { } smokeState)
            {
                var delta = anchor - _catapultLowHealthSmokeAnchor;
                if (delta.LengthSquared() > 0.0001f) smokeState.Translate(delta.X, delta.Y);
            }
            _catapultLowHealthSmokeAnchor = anchor;
            _catapultLowHealthSmokeAnchorValid = true;
            return;
        }
        if (_catapultLowHealthSmokeCreated) return;
        _catapultLowHealthSmokeNode = null;
        var particle = profile.GetString("lowHealthSmokeParticle", "zamboni_smoke");
        if (!ParticleCatalog.TryGet(particle, out var definition)) return;
        var seed = unchecked((uint)State.Handle * 2654435761u ^ (uint)(Host.Tick + 1) * 2246822519u ^ 0x43415431u);
        var state = new ParticleEffectState(definition, anchor.X, anchor.Y, seed);
        var node = new ParticleEffectNode
        {
            Name = "ParticleEffect_catapult_smoke_damage2",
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
        _catapultLowHealthSmokeNode = node;
        _catapultLowHealthSmokeAnchor = anchor;
        _catapultLowHealthSmokeAnchorValid = true;
        _catapultLowHealthSmokeCreated = true;
    }

    private void ReleaseCatapultLowHealthSmokeAttachment()
    {
        var node = _catapultLowHealthSmokeNode;
        _catapultLowHealthSmokeNode = null;
        _catapultLowHealthSmokeAnchorValid = false;
        if (node is null || !GodotObject.IsInstanceValid(node)) return;
        if (!node.IsQueuedForDeletion())
        {
            if (node.IsInsideTree()) node.GetParent()?.RemoveChild(node);
            node.QueueFree();
        }
    }

    /// <summary>CatapultDeath spike branch (6543-6552): PHASE_ZOMBIE_DYING plays anim_bounce
    /// PLAY_ONCE_AND_HOLD blend10 @12fps seeked from CatapultSpikeDeathElapsed; held at its last
    /// frame while the explosion countdown reaches 0. No anim_death and no corpse fade.</summary>
    private void ApplyCatapultSpikeDeathVisual()
    {
        if (Sprite is null) return;
        if (State.Definition.FindComponent("catapult") is not { } profile) return;
        ApplyCatapultDamageStageImages();
        ApplyCatapultPoleOverride();
        var animation = profile.GetString("spikeBounceAnimation", "anim_bounce");
        var rate = profile.GetFloat("spikeBounceRateFps", 12f);
        Sprite.SeekTimedClipFrame(animation, State.CatapultSpikeDeathElapsed, rate, 10);
    }
}