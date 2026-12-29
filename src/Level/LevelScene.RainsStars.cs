using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 presentation for It's Raining Seeds (creates the shared usable seed-packet layer)
/// and Seeing Stars (14 ghost Starfruit outlines + forced chooser slot 0).
/// Challenge::DrawArtChallenge 2062-2085: tint Color(255,255,255,100) (ColorizeImages) and
/// draw Plant::DrawSeedType(STARFRUIT) at GridToPixelX/Y for every outlined cell with no
/// normal-position plant. SeedChooserScreen ctor 192-202 pre-banks Starfruit in slot 0.
/// </summary>
public sealed partial class LevelScene
{
    private readonly List<(ReanimPlayer Player, int Column, int Row)> _seeingStarsGhosts = new();
    private bool _seeingStarsGhostMissingLogged;
    private ParticleStateLayer? _seeingStarsFlashLayer;

    /// <summary>Called from EnsureScaryPotterLayers before its ScaryPotter-only early return.</summary>
    private void EnsureRainsStarsLayers()
    {
        if (string.Equals(_plan.MinigameMode, "raining_seeds", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(_plan.MinigameMode, "slot_machine", StringComparison.OrdinalIgnoreCase))
        {
            // COIN_USABLE_SEED_PACKET renders at RENDER_LAYER_FOG, same layer/positioning as
            // the Scary Potter usable packet layer.
            _usableSeedLayer = new LevelDrawLayer
            {
                Name = "RainSeedsUsableSeedPacketLayer",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                ZIndex = LevelLayerZ.Fog,
                DrawAction = DrawUsableSeedPackets,
            };
            AddChild(_usableSeedLayer);
        }
        if (!string.Equals(_plan.MinigameMode, "seeing_stars", StringComparison.OrdinalIgnoreCase))
            return;
        // Static Starfruit sprite (anim_idle frame 0) per outlined cell. ZIndex below the
        // ice/ground-item band mirrors DrawBackdrop drawing before every board entity.
        var definition = _assets.Reanim("Starfruit");
        var animation = definition?.FindAnimation("anim_idle");
        if (definition is null || animation is null)
        {
            if (!_seeingStarsGhostMissingLogged)
            {
                _seeingStarsGhostMissingLogged = true;
                GD.PushWarning("LEVEL seeing stars ghost Starfruit/anim_idle is unavailable");
            }
            return;
        }
        foreach (var (column, row) in SeeingStarsRules.Cells)
        {
            var player = new ReanimPlayer
            {
                Name = $"SeeingStarsGhost_{column}_{row}",
                AutoAdvance = false,
                Visible = false,
                ZIndex = RowBandZ.IceOffset - 1,
                Position = new Vector2(BoardGeometry.GridToPixelX(column),
                    BoardGeometry.GridToPixelY(column, row, _plan.Terrain)),
            };
            _entityLayer.AddChild(player);
            player.Configure(definition, animation.Name, loop: false, speed: 0f);
            player.AutoAdvance = false;
            player.SeekFramePosition(0f);
            // Original SetColorizeImages(true) + Color(255,255,255,100): white alpha 100/255.
            player.SetColorOverride(new Color(1f, 1f, 1f, 100f / 255f), Colors.Black);
            _seeingStarsGhosts.Add((player, column, row));
        }
        GD.Print($"LEVEL seeing stars ghost layer cells={_seeingStarsGhosts.Count} reanim=Starfruit/{animation.Name} alpha=100");
        // Challenge::SpawnLevelAward 2019: PARTICLE_SCREEN_FLASH at RENDER_LAYER_TOP (below FOG/HUD).
        _seeingStarsFlashLayer = new ParticleStateLayer
        {
            Name = "SeeingStarsScreenFlash",
            ZIndex = LevelLayerZ.TopParticle,
            // EN1051 SpawnLevelAward's PARTICLE_SCREEN_FLASH is particleFlags 512 (FULLSCREEN);
            // the layer skips it unless this opt-in is set (same as Slot/Beghouled).
            IncludeFullscreenParticles = true,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.ScaryPotterShatterParticles,
        };
        AddChild(_seeingStarsFlashLayer);
    }

    /// <summary>Per-frame sync called from SyncScaryPotterViews before its mode guards.</summary>
    private void SyncRainsStarsViews()
    {
        if (_runtime is null)
            return;
        if (_runtime.RainingSeedsActive && _usableSeedLayer is not null)
        {
            _usableSeedLayer.Position = _plantPreviewLayer.Position;
            _usableSeedLayer.QueueRedraw();
        }
        if (_seeingStarsGhosts.Count == 0)
            return;
        var active = _runtime.SeeingStarsActive;
        foreach (var (player, column, row) in _seeingStarsGhosts)
        {
            if (!GodotObject.IsInstanceValid(player))
                continue;
            player.Visible = active && _runtime.SeeingStarsGhostVisibleAt(column, row);
        }
    }

    /// <summary>SeedChooserScreen ctor 192-202: Seeing Stars pre-banks STARFRUIT in bank slot 0
    /// (mSeedType=STARFRUIT, mSeedState=SEED_IN_BANK, mSeedIndexInBank=0, mSeedsInBank++).
    /// The card remains a normal, removable bank seed (not CrazyDavePicked). Skipped when a
    /// resumed chooser selection was already restored.</summary>
    private void ApplySeeingStarsChooserPreselection()
    {
        if (_runtime is null || !_runtime.SeeingStarsActive)
            return;
        if (_chooserSelection.Count > 0)
            return;
        var required = RequiredChooserCount();
        if (required <= 0 || _chooserSeedsInBank >= required)
            return;
        var match = ChooserFindSeedById(SeeingStarsRules.TargetSeedId);
        if (match is null || match.State != ChooserSeedState.InChooser)
            return;
        var (bankX, bankY) = SeedChooserLayout.BankPosition(_chooserSeedsInBank, required);
        match.State = ChooserSeedState.InBank;
        match.SeedIndexInBank = _chooserSeedsInBank;
        match.StartX = match.EndX = match.X = ChooserAnchorXi(bankX);
        match.StartY = match.EndY = match.Y = bankY;
        match.TimeStartMotion = 0;
        match.TimeEndMotion = 0;
        _chooserSelection.Add(match.SeedId);
        _chooserSeedsInBank++;
        GD.Print($"LEVEL chooser SEEING_STARS preselected {match.SeedId} slot=0 " +
                 $"bank={_chooserSeedsInBank}/{required}");
    }
}
