using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
    /// <summary>Per placed plant (original Plant object + Zen view). The saved plant is looked
    /// up by index on every use because UserProfileStore.Save re-reflects a fresh deep clone
    /// into profile.ZenGarden (the list instance changes after each save).</summary>
    private sealed class ZenPlantView
    {
        public int Index;
        public ZenPlantRuntimeState Runtime = new();
        public ReanimPlayer? Pot;
        public ReanimPlayer? Plant;
        public bool HasPot;
        public bool Dragging;
        public int PixelX, PixelY;
        public string Seed = string.Empty;
        public ZenPlantVisualState VisualState = ZenPlantVisualState.NotReady;
        public bool HappyGlow;
        public ParticleEffectState? HappyFx;
        public ParticleEffectNode? HappyFxNode;
    }

    private readonly List<ZenPlantView> _views = new();

    public IReadOnlyList<int> PlacedIndices
    {
        get
        {
            var list = new List<int>(_views.Count);
            foreach (var v in _views) list.Add(v.Index);
            return list;
        }
    }

    internal ZenPottedPlant? GetPlant(int index)
    {
        var plants = Plants;
        if (plants == null || index < 0 || index >= plants.Count) return null;
        return plants[index];
    }

    private ZenPlantView? FindView(int index)
    {
        foreach (var v in _views) if (v.Index == index) return v;
        return null;
    }

    private ZenPlantView? FindViewAtGrid(int gx, int gy)
    {
        foreach (var v in _views)
        {
            var p = GetPlant(v.Index);
            if (p == null) continue;
            if (p.Garden == _garden && p.X == gx && p.Y == gy) return v;
        }
        return null;
    }

    private ZenPlantView? FindViewAtPixel(Vector2 point)
    {
        if (!ZenGardenGrid.TryPixelToGrid(_garden, Mathf.FloorToInt(point.X), Mathf.FloorToInt(point.Y), out var gx, out var gy))
            return null;
        return FindViewAtGrid(gx, gy);
    }

    /// <summary>ZenGardenInitLevel / GotoNextGarden: create one view per stored plant whose
    /// WhichZenGarden equals the current garden.</summary>
    internal void RebuildViews()
    {
        foreach (var v in _views) DestroyView(v);
        _views.Clear();
        _highlightedPlants.Clear();
        var plants = Plants;
        if (plants == null) return;
        for (var i = 0; i < plants.Count; i++)
        {
            var p = plants[i];
            if (p == null || p.Garden != _garden) continue;
            _views.Add(CreateView(i, p));
        }
    }

    private void DestroyView(ZenPlantView v)
    {
        ReleaseHappyFx(v);
        if (v.Pot != null && GodotObject.IsInstanceValid(v.Pot)) v.Pot.QueueFree();
        if (v.Plant != null && GodotObject.IsInstanceValid(v.Plant)) v.Plant.QueueFree();
        v.Pot = null;
        v.Plant = null;
    }

    private ZenPlantView CreateView(int index, ZenPottedPlant p)
    {
        var origin = ZenGardenRules.GetPlantPixelOrigin(p);
        var aquatic = ZenGardenRules.IsAquaticSeed(p.Seed);
        var v = new ZenPlantView
        {
            Index = index, PixelX = origin.X, PixelY = origin.Y, Seed = p.Seed,
            HasPot = p.Garden == GardenKind.Main || (p.Garden == GardenKind.Mushroom && aquatic),
        };
        var rt = new ZenPlantRuntimeState
        {
            StateCountdown = 0,
            LaunchCounter = ZenGardenRules.SetLaunchCounter(ZenGardenRules.GetMinutesSinceHappy(p, _clock), _rng),
            BodyAnimRate = 15f,
        };
        var initial = ZenGardenRules.ResolveVisualState(p, false, _clock);
        var trans = ZenGardenRules.ResolveStateTransition(null, initial, p.Seed, v.HasPot, aquatic);
        rt.VisualState = initial;
        if (trans.SleepAfter.HasValue) rt.IsAsleep = trans.SleepAfter.Value;
        v.Runtime = rt;
        v.VisualState = initial;
        v.HappyGlow = initial == ZenPlantVisualState.Happy;

        if (v.HasPot)
        {
            var potDef = _assets.Reanim("Pot");
            if (potDef != null)
            {
                var pot = new ReanimPlayer { Name = $"ZenPot{index}", ZIndex = 0 };
                var potAnim = (aquatic && potDef.FindAnimation("anim_waterplants") != null) ? "anim_waterplants" : "anim_zengarden";
                if (potDef.FindAnimation(potAnim) == null) potAnim = potDef.FirstAnimation?.Name ?? "anim_idle";
                pot.Configure(potDef, potAnim, loop: true, speed: 1f);
                _entityLayer.AddChild(pot);
                v.Pot = pot;
            }
        }

        ReanimDefinition? definition;
        string animation;
        if (p.Age == PottedPlantAge.Sprout)
        {
            definition = _assets.Reanim("ZenGarden_sprout");
            animation = string.Equals(p.Seed, "MARIGOLD", StringComparison.OrdinalIgnoreCase) ? "anim_idle" : "anim_idle_noflower";
        }
        else
        {
            definition = ResolvePlantDefinition(p.Seed, out var actor);
            animation = actor?.Reanim?.BodyIdle ?? "anim_idle";
            if (aquatic && p.Garden == GardenKind.Aquarium && definition?.FindAnimation("anim_idle_aquarium") != null)
                animation = "anim_idle_aquarium";
        }
        if (definition != null)
        {
            if (definition.FindAnimation(animation) == null)
                animation = definition.FirstAnimation?.Name ?? "anim_idle";
            var player = new ReanimPlayer { Name = $"ZenPlant{index}", ZIndex = 1 };
            player.Configure(definition, animation, loop: true, speed: rt.BodyAnimRate / MathF.Max(1f, definition.Fps));
            // 1051 DrawVariation: MARIGOLD_WHITE..LIGHT_GREEN recolour the Marigold_petals
            // track via ReanimatorCache::UpdateReanimationForVariation; AUDITORIUM/aquatic
            // variants already select anim_idle_aquarium in the animation chosen above.
            ZenPottedIconRules.ApplyDrawVariation(player, p);
            _entityLayer.AddChild(player);
            v.Plant = player;
        }
        PoseView(v, p, 0f, 0f, false);
        if (v.HappyGlow) EnsureHappyFx(v, p);
        return v;
    }

    private ReanimDefinition? ResolvePlantDefinition(string seed, out ActorDefinition? actor)
    {
        actor = null;
        if (_actorCatalog == null) return null;
        if (_actorCatalog.TryGetByLegacyId(seed, out actor) && actor?.Reanim != null &&
            !string.IsNullOrWhiteSpace(actor.Reanim.Body))
            return _assets.Reanim(actor.Reanim.Body);
        return null;
    }

    /// <summary>Approximate of Plant::UpdateReanim's potted branch (COVERAGE E21): the animated
    /// offset/scale comes from the eased stateCountdown, followed by facing mirror, the
    /// potato-mine offset and ZenGarden::PlantPottedDrawHeightOffset.</summary>
    private void PoseView(ZenPlantView v, ZenPottedPlant p, float dragDx, float dragDy, bool dragging)
    {
        var originX = v.PixelX + dragDx;
        var originY = v.PixelY + dragDy;
        var countdown = Mathf.Clamp(v.Runtime.StateCountdown, 0, 100);
        var k = (100f - countdown) / 100f;
        float startOffX = 0f, startOffY = 0f, endOffX = 0f, endOffY = 0f;
        float startScale = 1f, endScale = 1f;
        switch (p.Age)
        {
            case PottedPlantAge.Small:
                // Plant.cpp:2835-2843: SMALL has offsetX 20, offsetY 40, scale .5 (both ends).
                startOffX = 20f; endOffX = 20f; startOffY = 40f; endOffY = 40f; startScale = 0.5f; endScale = 0.5f;
                break;
            case PottedPlantAge.Medium:
                startOffX = 20f; startOffY = 40f; startScale = 0.5f;
                endOffX = 10f; endOffY = 20f; endScale = 0.75f;
                break;
            case PottedPlantAge.Full:
                startOffX = 10f; startOffY = 20f; startScale = 0.75f;
                endOffX = 0f; endOffY = 0f; endScale = 1f;
                break;
        }
        var scale = Mathf.Lerp(startScale, endScale, k);
        var ox = Mathf.Lerp(startOffX, endOffX, k);
        var oy = Mathf.Lerp(startOffY, endOffY, k);
        if (p.FacingLeft)
        {
            ox += 80f * scale;
        }
        ox += ZenPlantOffsetX(p.Seed, p.FacingLeft);
        oy += PottedPlantHeightOffset(p.Seed, scale);
        if (v.Pot != null)
            v.Pot.Position = new Vector2(originX, originY);
        if (v.Plant != null)
        {
            v.Plant.Position = new Vector2(originX + ox, originY + oy);
            v.Plant.Scale = new Vector2(p.FacingLeft ? -scale : scale, scale);
        }
    }

    /// <summary>ZenGarden::PlantPottedDrawHeightOffset (Z:1163-1249).</summary>
    internal static float PottedPlantHeightOffset(string seed, float scale)
    {
        float height = 0f, fix = 0f;
        switch ((seed ?? string.Empty).ToUpperInvariant())
        {
            case "GRAVE_BUSTER": height = 50f; fix = 15f; break;
            case "PUFF_SHROOM": height = 10f; fix = 24f; break;
            case "SUN_SHROOM": height = 10f; fix = 17f; break;
            case "SCAREDY_SHROOM": height = 5f; fix = 5f; break;
            case "TANGLE_KELP": height = -18f; fix = 20f; break;
            case "SEA_SHROOM": height = -20f; fix = 15f; break;
            case "LILY_PAD": height = -10f; fix = 30f; break;
            case "CHOMPER": fix = 0f; break;
            case "HYPNO_SHROOM": case "MARIGOLD": case "PEASHOOTER": case "REPEATER": case "LEFTPEATER":
            case "SNOW_PEA": case "THREEPEATER": case "SUNFLOWER": fix = 10f; break;
            case "STARFRUIT": height = 10f; fix = 24f; break;
            case "CABBAGE_PULT": case "MELON_PULT": height = 3f; fix = 10f; break;
            case "POTATO_MINE": fix = 5f; break;
            case "TORCHWOOD": fix = 3f; break;
            case "SPIKEWEED": height = -13f; fix = 10f; break;
            case "BLOVER": fix = 10f; break;
            case "PUMPKIN": fix = 20f; break;
            case "PLANTERN": fix = -1f; break;
            default: return 0f;
        }
        return height + (fix * scale - fix);
    }

    /// <summary>ZenGarden::ZenPlantOffsetX (Z:1251-1259): only left-facing potato mines shift -6.</summary>
    internal static float ZenPlantOffsetX(string seed, bool facingLeft) =>
        facingLeft && string.Equals(seed, "POTATO_MINE", StringComparison.OrdinalIgnoreCase) ? -6f : 0f;

    private void TickPlantViews()
    {
        if (_views.Count == 0) return;
        foreach (var v in _views)
        {
            var p = GetPlant(v.Index);
            if (p == null) continue;
            var outcome = ZenGardenRules.TickPottedPlant(p, v.Runtime, _clock, _rng, hasPot: v.HasPot);
            if (outcome.VisualStateChanged && outcome.VisualTransition != null)
                ApplyVisualTransition(v, outcome.VisualTransition);
            if (outcome.Coin is { } kind)
            {
                // ZenGarden.cpp:2215 PlantUpdateProduction: FOLEY_SPAWN_SUN only, then AddCoin.
                PlayZenFoley("spawn_sun", "PlantUpdateProduction");
                AddCoin(kind, Mathf.RoundToInt(v.PixelX), Mathf.RoundToInt(v.PixelY));
            }
        }
    }

    private void ApplyVisualTransition(ZenPlantView v, ZenPlantVisualTransition transition)
    {
        v.VisualState = transition.NewState;
        v.Runtime.VisualState = transition.NewState;
        if (transition.RemoveHappyEffect)
        {
            v.HappyGlow = false;
            ReleaseHappyFx(v);
        }
        if (transition.AddHappyEffect)
        {
            v.HappyGlow = true;
            var potted = GetPlant(v.Index);
            if (potted != null) EnsureHappyFx(v, potted);
        }
        if (transition.PotTopDarkOverride is { } dark && v.Pot != null && GodotObject.IsInstanceValid(v.Pot))
        {
            // ZenGarden.cpp UpdatePlantEffectState: SetImageOverride("Pot_top",
            // IMAGE_REANIM_POT_TOP_DARK) for non-aquatic potted WATERED/NEEDY/HAPPY states,
            // SetImageOverride(...,"") otherwise. The original dark-top PNG is registered as
            // an image alias on the Pot definition (it is not referenced by any track).
            if (dark)
            {
                if (!v.Pot.SetTrackImageOverride("Pot_top", "IMAGE_REANIM_POT_TOP_DARK"))
                    v.Pot.SetTrackColor("Pot_top", new Color(0.42f, 0.42f, 0.42f, 1f));
            }
            else
            {
                v.Pot.ClearTrackImageOverride("Pot_top");
                v.Pot.ClearTrackColor("Pot_top");
            }
        }
    }

    /// <summary>Original AddHappyEffect (Z:706-740): PottedZenGlow sparks (or PottedWaterPlantGlow
    /// ring+sparks for a potted aquatic plant) anchored at plant/pot +(40,60/61/63), renderOrder-1.
    /// The real exported particle system (ParticleEffectState/ParticleEffectNode, 100Hz) runs the
    /// system; this scene only steps/binds it. Un-potted uses PottedZenGlow at X+40,Y+60.</summary>
    private void EnsureHappyFx(ZenPlantView v, ZenPottedPlant p)
    {
        if (v.HappyFx != null) return;
        var aquatic = ZenGardenRules.IsAquaticSeed(p.Seed);
        var name = v.HasPot && aquatic ? "potted_water_plant_glow" : "potted_zen_glow";
        if (!ParticleCatalog.TryGet(name, out var definition))
        {
            GD.PushWarning($"ZEN happy FX missing particle '{name}'");
            return;
        }
        var x = v.PixelX + 40f;
        var y = v.PixelY + (v.HasPot ? (aquatic ? 61f : 63f) : 60f);
        var state = new ParticleEffectState(definition, x, y, _rng.NextUInt32());
        var node = new ParticleEffectNode { Name = $"ZenHappyFx{v.Index}", ZIndex = v.PixelY };
        _entityLayer.AddChild(node);
        node.Configure(state, _assets.ReanimLibrary, null, 0);
        node.ManualStep = true;
        v.HappyFx = state;
        v.HappyFxNode = node;
    }

    private void ReleaseHappyFx(ZenPlantView v)
    {
        if (v.HappyFxNode != null && GodotObject.IsInstanceValid(v.HappyFxNode)) v.HappyFxNode.QueueFree();
        v.HappyFxNode = null;
        v.HappyFx = null;
    }

    private void TickHappyFx()
    {
        foreach (var v in _views)
        {
            if (v.HappyFx == null || v.HappyFxNode == null || !GodotObject.IsInstanceValid(v.HappyFxNode)) continue;
            v.HappyFxNode.AdvanceOneTick();
            if (v.HappyFx.Finished) { v.HappyFx = null; v.HappyFxNode = null; }
        }
    }

    // ---- one-shot PARTICLE_PRESENT_PICKUP (chocolate outcomes, ZenGarden.cpp:865-909) ---------
    private sealed class ZenOneShotFx { public ParticleEffectState State = null!; public ParticleEffectNode Node = null!; }
    private readonly List<ZenOneShotFx> _oneShotFx = new();
    internal int ProbeOneShotFxCount => _oneShotFx.Count;

    private void SpawnPresentPickupFx(float x, float y)
    {
        if (!ParticleCatalog.TryGet("present_pickup", out var definition))
        {
            GD.PushWarning("ZEN present_pickup particle missing");
            return;
        }
        var state = new ParticleEffectState(definition, x, y, _rng.NextUInt32());
        var node = new ParticleEffectNode { Name = "ZenPresentPickupFx", ZIndex = 1500 };
        _entityLayer.AddChild(node);
        node.Configure(state, _assets.ReanimLibrary, null, 0);
        node.ManualStep = true;
        _oneShotFx.Add(new ZenOneShotFx { State = state, Node = node });
    }

    private void TickOneShotFx()
    {
        for (var i = _oneShotFx.Count - 1; i >= 0; i--)
        {
            var f = _oneShotFx[i];
            if (f.Node == null || !GodotObject.IsInstanceValid(f.Node)) { _oneShotFx.RemoveAt(i); continue; }
            f.Node.AdvanceOneTick();
            if (f.State.Finished)
            {
                f.Node.QueueFree();
                _oneShotFx.RemoveAt(i);
            }
        }
    }

    /// <summary>Called every rendered frame: sync the animated pose, sleep/reanim speed and drag.</summary>
    private void UpdateStageVisuals()
    {
        if (_davePlayer != null && GodotObject.IsInstanceValid(_davePlayer))
        {
            var daveTalking = _daveMessageIndex >= 0 || _sellDialogOpen;
            var showDave = daveTalking;
            if (_davePlayer.Visible != showDave) _davePlayer.Visible = showDave;
            if (showDave && _davePlayer.IsFinished)
            {
                // CrazyDaveTalkIndex: while the tutorial line / ZEN_SELL line is up Dave is in
                // the talking state (anim_blahblah); otherwise he returns to idle.
                var def = _davePlayer.Definition;
                var idle = daveTalking && def?.FindAnimation("anim_blahblah") != null
                    ? "anim_blahblah" : (def?.FindAnimation("anim_idle") != null ? "anim_idle" : null);
                if (idle != null) _davePlayer.Play(idle, loop: true, speed: 12f / MathF.Max(1f, def?.Fps ?? 24f));
            }
        }
        UpdateDaveFace();
        UpdateCartIcon();
        UpdateCursorPlantPreviews();
        foreach (var v in _views)
        {
            var p = GetPlant(v.Index);
            if (p == null) continue;
            if (v.Dragging)
            {
                // CursorObject::Draw CURSOR_TYPE_PLANT_FROM_GLOVE removes the plant from the
                // board and paints DrawPottedPlant at the pointer; the rendered cursor preview
                // is _cursorPreview (below). Hide the placed pot/plant while dragging.
                if (v.Plant != null) v.Plant.Visible = false;
                if (v.Pot != null) v.Pot.Visible = false;
                continue;
            }
            PoseView(v, p, 0f, 0f, false);
            if (v.Plant != null && GodotObject.IsInstanceValid(v.Plant))
            {
                var fps = MathF.Max(1f, v.Plant.Definition?.Fps ?? 20f);
                var rate = v.Runtime.IsAsleep ? 5f : MathF.Max(1f, v.Runtime.BodyAnimRate);
                v.Plant.Speed = rate / fps;
                v.Plant.Visible = true;
            }
            if (v.Pot != null && GodotObject.IsInstanceValid(v.Pot))
                v.Pot.Visible = !v.Dragging;
        }
    }

    // ---- cursor potted previews (1051 CursorObject::Update/Draw) -------------------------
    // CursorObject is a Widget at mouse + (-25,-35); these are its DrawPottedPlant local
    // coordinates, so add CursorWidgetOrigin exactly once when placing our root-space view.
    //  - PLANT_FROM_GLOVE / PLANT_FROM_WHEEL_BARROW: main garden DrawPottedPlant(-22,-38,1.0,pot=true);
    //    mushroom/aquarium: (-10,-10,1.0,pot=false).  (No glove image while dragging.)
    //  - WHEEELBARROW with a plant: wheelbarrow image (-20,-23) + ONE preview chosen by age:
    //    SMALL (10,-35,.6), MEDIUM (15,-25,.5), else (21,-15,.4), pot=true.
    //  - WHEEELBARROW empty: wheelbarrow image (-20,-30) only.
    //  - CursorPreview::Draw: separate widget at grid pixel, NOT affected by CursorWidgetOrigin.
    private ZenPottedIconView? _cursorPreview;
    private string _cursorPreviewKey = string.Empty;
    private ZenPottedIconView? _cursorGhost;
    private string _cursorGhostKey = string.Empty;

    private static Vector2 GloveCursorOffset(GardenKind garden) =>
        CursorWidgetOrigin + (garden == GardenKind.Main ? new Vector2(-22f, -38f) : new Vector2(-10f, -10f));

    private void UpdateCursorPlantPreviews()
    {
        var state = State;
        var cartIndex = state == null ? -1 : ZenGardenRules.GetPottedPlantInWheelbarrow(state);
        var alive = _started && !_assetsFailed && _pointerInside;
        int previewIdx = -1;
        float scale = 1f;
        var drawPot = true;
        Vector2 offset = Vector2.Zero;
        string prefix = string.Empty;
        if (alive && _gloveIndex >= 0)
        {
            previewIdx = _gloveIndex;
            offset = GloveCursorOffset(_garden);
            drawPot = _garden == GardenKind.Main;
            prefix = "glove";
        }
        else if (alive && _cursorTool == ZenTool.WheelBarrow && cartIndex >= 0)
        {
            var p = GetPlant(cartIndex);
            if (p != null)
            {
                previewIdx = cartIndex;
                if (_cartCursorFromGlove)
                {
                    offset = GloveCursorOffset(_garden);
                    drawPot = _garden == GardenKind.Main;
                    prefix = "cartglove";
                }
                else
                {
                    prefix = "wheel";
                    if (p.Age == PottedPlantAge.Small) { offset = CursorWidgetOrigin + new Vector2(10f, -35f); scale = 0.6f; }
                    else if (p.Age == PottedPlantAge.Medium) { offset = CursorWidgetOrigin + new Vector2(15f, -25f); scale = 0.5f; }
                    else { offset = CursorWidgetOrigin + new Vector2(21f, -15f); scale = 0.4f; }
                    drawPot = true;
                }
            }
        }

        if (previewIdx >= 0)
        {
            var plant = GetPlant(previewIdx);
            if (plant != null)
            {
                var key = $"{prefix}:{previewIdx}:{plant.Age}:{plant.FacingLeft}:{plant.DrawVariation}:{drawPot}:{scale:0.00}";
                if (_cursorPreview == null || !GodotObject.IsInstanceValid(_cursorPreview))
                {
                    _cursorPreview = new ZenPottedIconView { Name = "ZenCursorPottedPreview", ZIndex = 2400 };
                    _entityLayer.AddChild(_cursorPreview);
                    _cursorPreviewKey = string.Empty;
                }
                if (_cursorPreviewKey != key)
                {
                    _cursorPreview!.Configure(plant, name => _assets.Reanim(name), scale, drawPot);
                    _cursorPreviewKey = key;
                }
                _cursorPreview!.Visible = true;
                _cursorPreview.Position = _pointer + offset;
            }
        }
        else if (_cursorPreview != null && GodotObject.IsInstanceValid(_cursorPreview))
        {
            _cursorPreview.Visible = false;
        }

        // CursorPreview (alpha 100 ghost) on a valid planting target.
        var ghostPlantedAt = Vector2.Zero;
        var showGhost = false;
        if (previewIdx >= 0 && (prefix == "glove" || prefix == "wheel" || prefix == "cartglove"))
        {
            var plant = GetPlant(previewIdx);
            if (plant != null && ZenGardenGrid.TryPixelToGrid(_garden, Mathf.FloorToInt(_pointer.X), Mathf.FloorToInt(_pointer.Y), out var gx, out var gy) &&
                ZenGardenGrid.TryGridToPixel(_garden, gx, gy, out var gpx, out var gpy))
            {
                if (prefix == "glove" && gx == plant.X && gy == plant.Y && plant.Garden == _garden)
                {
                    // dragging over its own original cell is valid too (no-op move)
                    showGhost = true;
                }
                else if (ZenGardenRules.CanPlantInGarden(plant.Seed, _garden) &&
                         ZenGardenRules.FindPottedPlantAt(State!, _garden, gx, gy) < 0)
                {
                    showGhost = true;
                }
                ghostPlantedAt = new Vector2(gpx, gpy);
            }
        }
        if (showGhost)
        {
            var plant = GetPlant(previewIdx)!;
            var ghostPot = _garden == GardenKind.Main;
            var gkey = $"{previewIdx}:{_garden}:{ghostPlantedAt.X},{ghostPlantedAt.Y}:{plant.Age}:{ghostPot}";
            if (_cursorGhost == null || !GodotObject.IsInstanceValid(_cursorGhost))
            {
                _cursorGhost = new ZenPottedIconView { Name = "ZenCursorGhostPreview", ZIndex = 2399 };
                _entityLayer.AddChild(_cursorGhost);
                _cursorGhostKey = string.Empty;
            }
            if (_cursorGhostKey != gkey)
            {
                _cursorGhost!.Configure(plant, name => _assets.Reanim(name), 1f, ghostPot);
                _cursorGhost.Modulate = new Color(1f, 1f, 1f, 100f / 255f);
                _cursorGhostKey = gkey;
            }
            _cursorGhost!.Visible = true;
            _cursorGhost.Position = ghostPlantedAt;
        }
        else if (_cursorGhost != null && GodotObject.IsInstanceValid(_cursorGhost))
        {
            _cursorGhost.Visible = false;
        }
    }

    // ---- wheelbarrow button inner plant (F04 DrawZenWheelBarrowButton) -------------------

    private ZenPottedIconView? _cartIconView;
    private int _cartIconIndex = -1;
    private int _cartIconScaleKey = -1;

    private void UpdateCartIcon()
    {
        var state = State;
        var cartIndex = state == null ? -1 : ZenGardenRules.GetPottedPlantInWheelbarrow(state);
        var show = cartIndex >= 0 && _cursorTool != ZenTool.WheelBarrow && _started && !_assetsFailed;
        if (!show)
        {
            if (_cartIconView != null && GodotObject.IsInstanceValid(_cartIconView)) _cartIconView.Visible = false;
            return;
        }
        var plant = GetPlant(cartIndex);
        if (plant == null) return;
        var rect = ToolRect(ZenTool.WheelBarrow);
        var offsetY = FadeOffsetY;
        var (dx, dy, scale) = plant.Age switch
        {
            PottedPlantAge.Small => (23f, -8f, 0.6f),
            PottedPlantAge.Medium => (28f, 2f, 0.5f),
            _ => (34f, 12f, 0.4f),
        };
        if (_cartIconView == null || !GodotObject.IsInstanceValid(_cartIconView))
        {
            // Part of the bottom HUD (DrawZenWheelBarrowButton), not of top UI.
            _cartIconView = new ZenPottedIconView { Name = "ZenCartIcon", ZIndex = -70 };
            _entityLayer.AddChild(_cartIconView);
            _cartIconIndex = -1;
            _cartIconScaleKey = -1;
        }
        var scaleKey = Mathf.RoundToInt(scale * 100f);
        if (_cartIconIndex != cartIndex || _cartIconScaleKey != scaleKey)
        {
            _cartIconView.Configure(plant, name => _assets.Reanim(name), scale, true);
            _cartIconIndex = cartIndex;
            _cartIconScaleKey = scaleKey;
        }
        _cartIconView.Visible = true;
        _cartIconView.Position = new Vector2(rect.Position.X - WsOffsetX + dx, rect.Position.Y + offsetY + dy);
    }
}