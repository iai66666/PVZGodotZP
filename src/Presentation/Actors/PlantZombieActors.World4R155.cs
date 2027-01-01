using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

// W4 R155 presentation: P_32 MAGNET_SHROOM body state clips + magnet item sprites, and
// Z_19 POGO_ZOMBIE anim_pogo bounce clip. Structural data comes from the actor blocks.
public sealed partial class PlantActor
{
    private sealed class MagnetItemVisual
    {
        public Sprite2D? Node;
        public int ItemType = -1;
    }

    private int _magnetVisualState = -1;
    private int _goldMagnetVisualState = -1;
    private readonly List<MagnetItemVisual> _magnetItemVisuals = new();

    private void ResetMagnetVisualState()
    {
        _magnetVisualState = -1;
        _goldMagnetVisualState = -1;
        for (var i = 0; i < _magnetItemVisuals.Count; i++)
        {
            var node = _magnetItemVisuals[i].Node;
            if (node is not null && GodotObject.IsInstanceValid(node)) node.QueueFree();
        }
        _magnetItemVisuals.Clear();
    }

    /// <summary>
    /// Plant.cpp 1858-2159 Magnet-shroom body presentation:
    ///   SUCKING  - PlayBodyReanim(anim_shooting, PLAY_ONCE_AND_HOLD, blend 20, 12 fps),
    ///              tick-driven (AutoAdvance off) by OnSimulationTick exactly once per 100 Hz tick.
    ///   CHARGING - PlayBodyReanim(anim_nonactive_idle2, LOOP, blend 20, 2 fps), tick-driven.
    ///   READY    - PlayBodyReanim(anim_idle, LOOP, blend 30, rolled 10..15) after CHARGING;
    ///              then the ordinary render-advanced idle path (PlayPlantIdle reads the rate).
    /// Returns true when this method owns the body clip. Items are drawn every sync.
    /// </summary>
    private bool ApplyMagnetVisual(MagnetShroomDefinition spec)
    {
        UpdateMagnetItemVisuals(spec);
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDefinition)
            return false;
        if (State.IsPreview)
            return false;
        var baseFps = MathF.Max(0.001f, bodyDefinition.Fps);
        var state = State.State;
        if (state == MagnetShroomComponent.StateSucking)
        {
            var speed = spec.SuckRateFps / baseFps;
            if (_magnetVisualState != state ||
                !string.Equals(body.CurrentAnimation?.Name, spec.SuckAnimation, StringComparison.OrdinalIgnoreCase))
            {
                body.StartBlend(spec.SuckBlendTicks);
                Sprite.PlayBody(spec.SuckAnimation, false, speed, force: true);
                body.SeekFramePosition(0f);
            }
            body.AutoAdvance = false;
            if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
            _magnetVisualState = state;
            return true;
        }
        if (state == MagnetShroomComponent.StateCharging)
        {
            // v1.1.10 I,Zombie: PlayBodyReanim(anim_nonactive_idle2, LOOP, 20, 2f) then
            // explicit mAnimRate=0 in IZ (Plant.cpp 2059-2066); the clip switch still shows
            // the nonactive idle pose at its first frame.
            var speed = State.IZombieFrozenAnimation ? 0f : spec.ChargeRateFps / baseFps;
            if (_magnetVisualState != state ||
                !string.Equals(body.CurrentAnimation?.Name, spec.ChargeAnimation, StringComparison.OrdinalIgnoreCase))
            {
                body.StartBlend(spec.ChargeBlendTicks);
                Sprite.PlayBody(spec.ChargeAnimation, true, speed, force: true);
                body.SeekFramePosition(0f);
            }
            body.AutoAdvance = false;
            if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
            _magnetVisualState = state;
            return true;
        }
        if (state == MagnetShroomComponent.StateReady && _magnetVisualState == MagnetShroomComponent.StateCharging)
        {
            // UpdateMagnetShroom 2024-2039: state READY, aAnimRate=RandRangeFloat(10,15),
            // PlayBodyReanim(anim_idle, LOOP, 30, aAnimRate). The rate was rolled in the
            // simulation (shared board RNG) and stored on ActorInstance.BodyAnimationRateFps.
            body.StartBlend(spec.IdleBlendTicks);
            var fps = State.BodyAnimationRateFps > 0f ? State.BodyAnimationRateFps : baseFps;
            // v1.1.10 I,Zombie: READY idle via PlayIdleAnim → rate 0 (the rolled rate is kept).
            Sprite.PlayBody(spec.IdleAnimation, true, State.IZombieFrozenAnimation ? 0f : fps / baseFps, force: true);
            body.SeekFramePosition(0f);
            _magnetVisualState = state;
            return false;
        }
        _magnetVisualState = state;
        return false;
    }

    /// <summary>Reanimation::Update called at the end of Plant::Update (2876) for the tick-
    /// driven magnet clips. On the transition tick the clip was just started by the component
    /// and still receives this tick's single Advance, exactly like the source order.
    /// </summary>
    private void AdvanceMagnetVisualTick()
    {
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive)
            return;
        if (State.State is not (MagnetShroomComponent.StateSucking or MagnetShroomComponent.StateCharging))
            return;
        if (Sprite?.Body is not { } body || body.AutoAdvance)
            return;
        body.Advance(0.01f);
        Sprite.ApplyShadowStage(State.State, body.SourceAnimTime);
    }

    /// <summary>R147 P46 GOLD_MAGNET: source only gives SUCKING its tick-driven
    /// anim_attract (ONCE_AND_HOLD blend20 @12fps); other states are ordinary idle at the
    /// comp's 14fps rate. Coin item sprites share the MagnetShroom slot engine.</summary>
    private bool ApplyGoldMagnetVisual(GoldMagnetComponent comp)
    {
        UpdateMagnetItemVisualsFor(comp.Items);
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } bodyDefinition)
            return false;
        if (State.IsPreview)
            return false;
        var baseFps = MathF.Max(0.001f, bodyDefinition.Fps);
        if (State.State == GoldMagnetComponent.StateSucking)
        {
            var speed = comp.SuckRateFps / baseFps;
            if (_goldMagnetVisualState != State.State ||
                !string.Equals(body.CurrentAnimation?.Name, comp.SuckAnimation, StringComparison.OrdinalIgnoreCase))
            {
                body.StartBlend(comp.SuckBlendTicks);
                Sprite.PlayBody(comp.SuckAnimation, false, speed, force: true);
                body.SeekFramePosition(0f);
            }
            body.AutoAdvance = false;
            if (MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
            _goldMagnetVisualState = State.State;
            return true;
        }
        if (_goldMagnetVisualState == GoldMagnetComponent.StateSucking)
        {
            // SUCKING ended (CHARGING or READY): PlayIdleAnim(14.0f) → IZ rate 0.
            body.StartBlend(20);
            Sprite.PlayBody("anim_idle", true, State.IZombieFrozenAnimation ? 0f : comp.IdleRateFps / baseFps, force: true);
            body.SeekFramePosition(0f);
            body.AutoAdvance = true;
        }
        _goldMagnetVisualState = State.State;
        return false;
    }

    private void AdvanceGoldMagnetVisualTick()
    {
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive)
            return;
        if (State.State != GoldMagnetComponent.StateSucking)
            return;
        if (Sprite?.Body is not { } body || body.AutoAdvance)
            return;
        body.Advance(0.01f);
        Sprite.ApplyShadowStage(State.State, body.SourceAnimTime);
    }

    private void UpdateMagnetItemVisuals(MagnetShroomDefinition spec)
    {
        _ = spec;
        UpdateMagnetItemVisualsFor(State.GetComponent<MagnetShroomComponent>()?.Items);
    }

    private void UpdateGoldMagnetItemVisuals(GoldMagnetComponent component) =>
        UpdateMagnetItemVisualsFor(component.Items);

    private void UpdateMagnetItemVisualsFor(IReadOnlyList<MagnetItemState>? items)
    {
        if (items is null || State.IsPreview || !State.IsAlive)
        {
            for (var i = 0; i < _magnetItemVisuals.Count; i++)
                if (_magnetItemVisuals[i].Node is { } hidden && GodotObject.IsInstanceValid(hidden))
                    hidden.Visible = false;
            return;
        }
        // v1.0.10 Plant::DrawMagnetItemsOnTop 1986-2018 + Board.cpp 6248-6255:
        //  - GOLD_MAGNET: any live magnet item => ALL its items draw in the separate top pass
        //    MakeRenderOrder(RENDER_LAYER_TOP, 0, -1) (above every plant/zombie, below Fog/HUD).
        //  - MAGNET_SHROOM: the top pass is used only while an item is still > 20px from its
        //    (mX+destOffset, mY+destOffset) target; once within 20px it is drawn inside Plant::Draw.
        var goldMagnetOnTop = State.Definition.HasComponent("goldMagnet");
        var drawMagnetItemsOnTop = false;
        for (var i = 0; i < items.Count && !drawMagnetItemsOnTop; i++)
        {
            var it = items[i];
            if (it.ItemType == MagnetItemType.None) continue;
            if (goldMagnetOnTop) { drawMagnetItemsOnTop = true; break; }
            var vx = State.X + it.DestOffsetX - it.PosX;
            var vy = State.Y + it.DestOffsetY - it.PosY;
            if (vx * vx + vy * vy > 20f * 20f) drawMagnetItemsOnTop = true;
        }
        for (var i = 0; i < items.Count; i++)
        {
            if (_magnetItemVisuals.Count <= i)
                _magnetItemVisuals.Add(new MagnetItemVisual());
            var visual = _magnetItemVisuals[i];
            var item = items[i];
            if (item.ItemType == MagnetItemType.None)
            {
                if (visual.Node is { } hidden && GodotObject.IsInstanceValid(hidden)) hidden.Visible = false;
                continue;
            }
            if (visual.Node is null || !GodotObject.IsInstanceValid(visual.Node))
            {
                visual.Node = new Sprite2D { Name = $"MagnetItem{i}", Centered = false, ZIndex = 0 };
                AddChild(visual.Node);
                visual.ItemType = -1;
            }
            var node = visual.Node;
            if (visual.ItemType != item.ItemType)
            {
                visual.ItemType = item.ItemType;
                if (ResolveMagnetItemSprite(item.ItemType, out var file, out var celColumn, out var celColumns))
                {
                    var texture = LimbParticleTextures.Load(file, Assets);
                    if (texture is not null)
                    {
                        node.Texture = texture;
                        if (celColumns > 1)
                        {
                            node.RegionEnabled = true;
                            var celWidth = texture.GetWidth() / celColumns;
                            node.RegionRect = new Rect2(celColumn * celWidth, 0, celWidth, texture.GetHeight());
                        }
                        else
                        {
                            node.RegionEnabled = false;
                        }
                        // R147 P46 Plant.cpp 3789-3799: coin items 18..20 draw at scale1.0;
                        // every equipment/armor item keeps the original 0.8.
                        var itemScale = item.ItemType is MagnetItemType.SilverCoin or MagnetItemType.GoldCoin or MagnetItemType.Diamond ? 1f : 0.8f;
                        node.Scale = new Vector2(itemScale, itemScale);
                        node.Visible = true;
                    }
                }
            }
            // R156 user: the slot is hidden while empty (ItemType None) but visual.ItemType keeps
            // the last texture id. Re-absorbing the same item type (e.g. a second full pail)
            // skipped the texture-change branch and stayed Visible=false forever. An active slot
            // must always re-show its resolved sprite, not only when the type changes.
            node.Visible = node.Texture != null;
            // v1.0.10 1051 Plant::DrawMagnetItems 3734-3833: the item is drawn in the plant's
            // draw space, i.e. +PlantDrawHeightOffset(aOffsetY). In this port that height (static
            // plant offset + FlowerPot dynamic delta + pool floating) is already inside
            // ActorSprite.Position; the magnet plants' own reanim offset is 0, so Sprite.Position
            // + (item.Pos - State.XY) is the original local position. Before this the coin item
            // ignored the height offset (FlowerPot/pool shifts were wrong).
            node.Position = new Vector2(item.PosX - State.X, item.PosY - State.Y) + (Sprite?.Position ?? Vector2.Zero);
            // Top-pass items: absolute z = MagnetItemsOnTop (source RENDER_LAYER_TOP,0,-1).
            // Non-top items return to the actor-relative layer (current default 0 = plant band).
            if (drawMagnetItemsOnTop)
            {
                node.ZAsRelative = false;
                node.ZIndex = LevelLayerZ.MagnetItemsOnTop;
            }
            else
            {
                node.ZAsRelative = true;
                node.ZIndex = 0;
            }
        }
    }

    /// <summary>Plant::DrawMagnetItems 3703-3800 item image / cel table (all scale 0.8 except
    /// the unused coin types; POGO uses the 3-column ZombiePogo particle sheet with cel column
    /// itemType - MAGNET_ITEM_POGO_1). Returns false for out-of-range/NONE types.</summary>
    private static bool ResolveMagnetItemSprite(int itemType, out string file, out int celColumn, out int celColumns)
    {
        celColumn = 0; celColumns = 1; file = string.Empty;
        switch (itemType)
        {
            case MagnetItemType.Pail1: file = "reanim/Zombie_bucket1.png"; return true;
            case MagnetItemType.Pail2: file = "reanim/Zombie_bucket2.png"; return true;
            case MagnetItemType.Pail3: file = "reanim/Zombie_bucket3.png"; return true;
            case MagnetItemType.FootballHelmet1: file = "reanim/Zombie_football_helmet.png"; return true;
            case MagnetItemType.FootballHelmet2: file = "reanim/Zombie_football_helmet2.png"; return true;
            case MagnetItemType.FootballHelmet3: file = "reanim/Zombie_football_helmet3.png"; return true;
            case MagnetItemType.Door1: file = "reanim/Zombie_screendoor1.png"; return true;
            case MagnetItemType.Door2: file = "reanim/Zombie_screendoor2.png"; return true;
            case MagnetItemType.Door3: file = "reanim/Zombie_screendoor3.png"; return true;
            case MagnetItemType.Pogo1:
            case MagnetItemType.Pogo2:
            case MagnetItemType.Pogo3:
                file = "particles/ZombiePogo.png"; celColumns = 3; celColumn = itemType - MagnetItemType.Pogo1; return true;
            case MagnetItemType.JackInTheBox: file = "reanim/Zombie_jackbox_box.png"; return true;
            case MagnetItemType.Ladder1: file = "reanim/Zombie_ladder_1.png"; return true;
            case MagnetItemType.Ladder2: file = "reanim/Zombie_ladder_1_damage1.png"; return true;
            case MagnetItemType.Ladder3: file = "reanim/Zombie_ladder_1_damage2.png"; return true;
            case MagnetItemType.LadderPlaced: file = "reanim/Zombie_ladder_5.png"; return true;
            case MagnetItemType.PickAxe: file = "reanim/Zombie_digger_pickaxe.png"; return true;
            // R147 P46 GOLD_MAGNET money items (scale is set to 1.0 by the caller).
            case MagnetItemType.SilverCoin: file = "reanim/coin_silver_dollar.png"; return true;
            case MagnetItemType.GoldCoin: file = "reanim/coin_gold_dollar.png"; return true;
            case MagnetItemType.Diamond: file = "reanim/Diamond.png"; return true;
            default: return false;
        }
    }
}

public sealed partial class ZombieActor
{
    private bool _pogoAnimInitialized;

    private void ResetPogoVisualState() => _pogoAnimInitialized = false;

    /// <summary>
    /// W4 Z_19 POGO_ZOMBIE body clip. ZombieInitialize 609-610: PlayZombieReanim(anim_pogo,
    /// PLAY_ONCE_AND_HOLD, 0, 40f) and mAnimTime=1.0 (held last frame, also for off-board
    /// previews and the almanac). UpdateZombiePogo 1456-1461: at phaseCounter==7 mAnimTime=0
    /// and loopType PLAY_ONCE_AND_HOLD again (presentation consumes PogoAnimationResetPending).
    /// While bouncing the clip is tick-driven (one Reanimation::Update per board tick at the
    /// end of ActorSimulation.Step via OnSimulationTick) - never render-delta advanced.
    /// After PogoBreak (state 0) returns false so the shared walker seek takes over.
    /// </summary>
    private bool ApplyPogoVisual(PogoDefinition spec)
    {
        if (Sprite?.Body is not { } body)
            return false;
        if (!PogoComponent.IsBouncingState(State.State))
        {
            if (_pogoAnimInitialized)
            {
                _pogoAnimInitialized = false;
                body.AutoAdvance = true;
            }
            return false;
        }
        var baseFps = MathF.Max(0.001f, Sprite.BodyDefinition?.Fps ?? 12f);
        var speed = spec.BounceAnimationRateFps / baseFps;
        if (State.IsPreview)
        {
            // R145 chooser preview: source anim_pogo is tick-driven at 40 fps. It is held on
            // Initialize (mAnimTime=1), reset to 0 by UpdateZombiePogo at pc==7, then advanced
            // by Zombie::Animate once per 100 Hz preview tick. Deterministic seek from the
            // preview tick cursor (never wall-clock auto-advance); altitude comes from
            // PogoComponent.TickPreview's UpdateZombiePogo equivalent.
            if (!_pogoAnimInitialized || State.PogoAnimationResetPending)
            {
                _pogoAnimInitialized = true;
                State.PogoAnimationResetPending = false;
                Sprite.PlayBody(spec.BounceAnimation, false, speed, force: true);
            }
            body.AutoAdvance = false;
            if (!body.AutoAdvance && MathF.Abs(body.Speed - speed) > 0.0001f) body.Speed = speed;
            var frameCount = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
            if (State.PogoPreviewAnimationTicks < 0)
                body.SeekNormalized(1.0f);
            else
            {
                // Reanimation::Update: mAnimTime += rate*0.01/frameCount; GetFrameTime span
                // = frameCount-1 for PLAY_ONCE_AND_HOLD; clamp at the held last frame.
                var cursor = State.PogoPreviewAnimationTicks * spec.BounceAnimationRateFps * 0.01f
                             * (frameCount - 1) / frameCount;
                body.SeekFramePosition(MathF.Min(cursor, frameCount - 1f));
            }
            return true;
        }
        if (!_pogoAnimInitialized)
        {
            _pogoAnimInitialized = true;
            Sprite.PlayBody(spec.BounceAnimation, false, speed, force: true);
            body.AutoAdvance = false;
            body.SeekNormalized(1.0f);
        }
        else if (State.PogoAnimationResetPending)
        {
            State.PogoAnimationResetPending = false;
            // Reanimation::SetFramesForLayer resets mAnimTime=0 / loopType PLAY_ONCE_AND_HOLD.
            Sprite.PlayBody(spec.BounceAnimation, false, speed, force: true);
            body.AutoAdvance = false;
            body.SeekFramePosition(0f);
        }
        if (!body.AutoAdvance && MathF.Abs(body.Speed - speed) > 0.0001f)
            body.Speed = speed;
        return true;
    }

    /// <summary>Reanimation::Update at the end of the zombie tick for the tick-driven
    /// anim_pogo bounce clip (Zombie::Update 4370-4376 already ran UpdateZombiePogo).
    /// The transition tick's reset is applied by SyncVisualFrame before this call, so the
    /// new clip receives its first Advance on exactly the pc==7 tick, like the source.</summary>
    private void AdvancePogoVisualTick()
    {
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive)
            return;
        if (!PogoComponent.IsBouncingState(State.State) || State.IceTrapTicks > 0)
            return;
        if (Sprite?.Body is not { } body || body.AutoAdvance)
            return;
        body.Advance(0.01f);
        Sprite.ApplyShadowStage(State.State, body.SourceAnimTime);
    }
}