using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>Runtime view of one rolling Wall-nut / Explode-o-nut (mode-owned, not a plant actor).</summary>
public sealed class BowlingNutState
{
    public int Id;
    public string CardId = string.Empty;
    public bool Explosive;
    public float X;
    public float Y;
    public int Row;
    /// <summary>0 = no vertical state yet; -1 = BOWLING_UP; +1 = BOWLING_DOWN.</summary>
    public int Direction;
    public float RateFps;
    public float AnimTime;
}

/// <summary>
/// Generic rule/conveyor runtime. The JSON fields isMinigame/minigameMode/conveyorMode select
/// these implementations; no level id/ordinal is consulted here. Adventure semantics
/// (progression, reward, save) remain unchanged for every variant.
/// </summary>
public sealed partial class LevelRuntime
{
    private CardCatalog _cardCatalog = null!;
    private Node2D? _entityLayerForFx;
    private IBoardMode _boardMode = null!;
    private ConveyorBeltRuntime? _conveyor;
    private int _nextBowlingNutId = 1;

    public bool IsConveyorActive => _conveyor != null;
    public bool WallnutBowlingActive => _boardMode is WallnutBowlingMode;
    /// <summary>Standard SeedBank frame/sun counter is replaced by the mode HUD when false.</summary>
    public bool UsesStandardSeedBankHud => _conveyor == null && _boardMode.UsesStandardSeedBankHud;
    public bool UsesSunCounter => _conveyor == null && _boardMode.UsesSunCounter;
    public bool UsesSkySun => _conveyor == null && _boardMode.UsesSkySun;
    public bool UsesSeedChooser => _conveyor == null && _boardMode.UsesSeedChooser;
    public int ConveyorBeltFrame => _conveyor?.BeltFrame ?? 0;
    public LevelWallnutBowlingDefinition WallnutBowlingConfig =>
        Definition.WallnutBowling ?? new LevelWallnutBowlingDefinition();

    public IReadOnlyList<BowlingNutState> BowlingNuts =>
        _boardMode is WallnutBowlingMode bowling ? bowling.Nuts : Array.Empty<BowlingNutState>();

    private void InitializeModes()
    {
        _cardCatalog = CardCatalog.LoadEmbedded(Data);
        _conveyor = Plan.ConveyorMode.Length > 0 && Definition.Conveyor is { Enabled: true } config
            ? new ConveyorBeltRuntime(this, config)
            : null;
        _boardMode = Plan.MinigameMode switch
        {
            "wallnut_bowling" => new WallnutBowlingMode(this),
            _ => new AdventureMode(this),
        };
        GD.Print($"LEVEL mode board={_boardMode.Id} isMinigame={Plan.IsMinigame} " +
                 $"conveyor={Plan.ConveyorMode} free={_conveyor?.IsFree}");
    }

    private void InitializeModeBattle()
    {
        _boardMode.InitializeBattle();
        _conveyor?.InitializeBattle();
    }

    private void TickModeBattle()
    {
        _boardMode.Tick();
        _conveyor?.Tick();
    }

    private interface IBoardMode
    {
        string Id { get; }
        bool UsesStandardSeedBankHud { get; }
        bool UsesSunCounter { get; }
        bool UsesSkySun { get; }
        bool UsesMowers { get; }
        bool UsesSeedChooser { get; }
        void InitializeBattle();
        void Tick();
        bool CanUseCard(int slot, int gridX, int gridY);
        bool TryUseCard(int slot, int gridX, int gridY);
        bool IsCellAllowed(int gridX, int gridY);
    }

    /// <summary>Default adventure board rules (used by ordinary levels and by conveyor plant levels).</summary>
    private sealed class AdventureMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public AdventureMode(LevelRuntime host) => _host = host;
        public string Id => "adventure";
        public bool UsesStandardSeedBankHud => true;
        public bool UsesSunCounter => true;
        public bool UsesSkySun => true;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => true;
        public void InitializeBattle() { }
        public void Tick() { }
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>
    /// Wall-nut Bowling rules: only conveyor ammo is used; a card placed on an allowed column
    /// becomes a rolling nut (not a plant actor). 1-5 uses this variant; any level selecting
    /// isMinigame/minigameMode=wallnut_bowling gets identical rules.
    /// </summary>
    private sealed class WallnutBowlingMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        private readonly LevelWallnutBowlingDefinition _config;
        public readonly List<BowlingNutState> Nuts = new();
        private static readonly HashSet<string> BowlingCards = new(StringComparer.OrdinalIgnoreCase)
        {
            "WALL_NUT", "EXPLODE_O_NUT",
        };

        public WallnutBowlingMode(LevelRuntime host)
        {
            _host = host;
            _config = host.WallnutBowlingConfig;
        }

        public string Id => "wallnut_bowling";
        public bool UsesStandardSeedBankHud => false;
        public bool UsesSunCounter => false;
        public bool UsesSkySun => false;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => false;

        public void InitializeBattle() => Nuts.Clear();

        public bool IsCellAllowed(int gridX, int gridY)
        {
            if (_config.AllowedColumns is { Count: > 0 } && !_config.AllowedColumns.Contains(gridX))
                return false;
            return true;
        }

        public bool CanUseCard(int slot, int gridX, int gridY)
        {
            if (_host.Phase != LevelPhase.Battle || slot < 0 || slot >= _host._battleCards.Count)
                return false;
            if (gridX < 0 || gridX >= BoardGeometry.Columns || gridY < 0 || gridY >= _host.Plan.Rows)
                return false;
            if (!IsCellAllowed(gridX, gridY))
                return false;
            var card = _host._battleCards[slot];
            if (!card.Active || card.CooldownTicks > 0 || !BowlingCards.Contains(card.CardId))
                return false;
            return _host._battleSun >= card.Cost;
        }

        public bool TryUseCard(int slot, int gridX, int gridY)
        {
            if (!CanUseCard(slot, gridX, gridY))
                return false;
            var card = _host._battleCards[slot];
            var rowY = BoardGeometry.GridToPixelY(0, gridY, _host.Plan.Terrain);
            var explosive = string.Equals(card.CardId, "EXPLODE_O_NUT", StringComparison.OrdinalIgnoreCase);
            var rate = 12f + _host.NextRandom(601) * 0.01f; // RandRangeFloat(12,18)
            var nut = new BowlingNutState
            {
                Id = _host._nextBowlingNutId++,
                CardId = card.CardId,
                Explosive = explosive,
                X = BoardGeometry.GridToPixelX(gridX),
                Y = rowY,
                Row = gridY,
                Direction = 0,
                RateFps = rate,
                AnimTime = 0f,
            };
            Nuts.Add(nut);
            _host._selectedCard = -1;
            _host.RemoveBattleCardAt(slot);
            _host._plantsPlaced++;
            if (!_host.ResumeAudioSilent) _host.Audio.PlaySfx("bowling.ogg", -4f);
            _host.LogResumeAction("plant", a: slot, b: gridX, c: gridY);
            GD.Print($"LEVEL bowling launch card={card.CardId} grid=({gridX},{gridY}) " +
                     $"x={nut.X:F1} y={nut.Y:F1} row={nut.Row} rate={nut.RateFps:F2}");
            return true;
        }

        public void Tick()
        {
            if (_host.Phase != LevelPhase.Battle || Nuts.Count == 0)
                return;
            var combat = _host.Bridge as IActorCombatBridge;
            var rows = _host.Plan.Rows;
            for (var i = Nuts.Count - 1; i >= 0; i--)
            {
                var nut = Nuts[i];
                var rowY = BoardGeometry.GridToPixelY(0, nut.Row, _host.Plan.Terrain);
                // Original UpdateBowling order: Y state first, then grid-alignment gate, then X motion.
                if (nut.Direction < 0)
                    nut.Y -= 2f;
                else if (nut.Direction > 0)
                    nut.Y += 2f;
                // _ground track velocity: 224.6..336.9 px/s at 12..18 fps (0.18716 px/tick per fps).
                nut.X += nut.RateFps * 0.18716f;
                nut.AnimTime += nut.RateFps / 100f;
                if (nut.X > 800f)
                {
                    Nuts.RemoveAt(i);
                    continue;
                }

                var distToGrid = rowY - nut.Y;
                if (distToGrid < -2f || distToGrid > 2f)
                    continue;

                var zombie = combat == null ? null : FindTargetZombie(combat, nut);
                var dir = nut.Direction;
                var newDir = dir;
                if (zombie is { } target)
                {
                    if (nut.Explosive)
                    {
                        var cx = nut.X + 40f;
                        var cy = nut.Y + 40f;
                        if (!_host.ResumeAudioSilent)
                        {
                            _host.Audio.PlaySfx("cherrybomb.ogg", -5f);
                            _host.Audio.PlaySfx("bowlingimpact2.ogg", -4f);
                        }
                        combat!.ApplyAreaDamage(new AreaDamageSpec(cx, cy, 90f, nut.Row, 1, 1800,
                            DamageKind.Explosion, DamageFlags.BypassShield));
                        if (_host._entityLayerForFx is { } fxLayer && _host.Bridge is IActorHost actorHost)
                        {
                            ExplosionFx.SpawnPowie(fxLayer, cx, cy, _host.Assets.ReanimLibrary,
                                actorHost, unchecked((uint)(nut.Id * 2654435761u) ^ (uint)_host.Tick));
                        }
                        _host.Report(new ActorSceneEvent("bowling_explode", nut.Id, 90, string.Empty));
                        GD.Print($"LEVEL bowling explode x={cx:F1} y={cy:F1} row={nut.Row}");
                        Nuts.RemoveAt(i);
                        continue;
                    }

                    if (!_host.ResumeAudioSilent) _host.Audio.PlaySfx("bowlingimpact.ogg", -4f);
                    var snapshot = target;
                    if (snapshot.HasHelmet)
                    {
                        var absorbed = combat!.ApplyHelmetOnlyDamage(snapshot.Handle, 900);
                        if (!_host.ResumeAudioSilent && snapshot.HelmetMaxHealth <= 500)
                            _host.Audio.PlaySfx("plastichit.ogg", -4f);
                        GD.Print($"LEVEL bowling helmet-hit handle={snapshot.Handle} absorbed={absorbed} " +
                                 $"helmetLeft={Math.Max(0, snapshot.HelmetHealth - absorbed)}");
                    }
                    else
                    {
                        combat!.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
                        GD.Print($"LEVEL bowling hit handle={snapshot.Handle} damage=1800 kind=Normal");
                    }

                    if (nut.Row >= rows - 1 || dir > 0)
                        newDir = -1;
                    else if (nut.Row <= 0 || dir < 0)
                        newDir = 1;
                    else
                        newDir = _host.NextRandom(2) == 0 ? -1 : 1;
                }
                else
                {
                    if (dir < 0 && nut.Row <= 0)
                        newDir = 1;
                    else if (dir > 0 && nut.Row >= rows - 1)
                        newDir = -1;
                }

                if (newDir < 0)
                {
                    nut.Direction = -1;
                    nut.Row = Math.Max(0, nut.Row - 1);
                }
                else if (newDir > 0)
                {
                    nut.Direction = 1;
                    nut.Row = Math.Min(rows - 1, nut.Row + 1);
                }
            }
        }

        private static ActorSnapshot? FindTargetZombie(IActorCombatBridge combat, BowlingNutState nut)
        {
            ActorSnapshot? best = null;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.Row != nut.Row)
                    continue;
                var zLeft = snapshot.X + ExplosionGeometry.ZombieBodyLeft;
                var zTop = snapshot.Y + ExplosionGeometry.ZombieBodyTop;
                var overlapX = MathF.Min(nut.X + 60f, zLeft + ExplosionGeometry.ZombieBodyWidth) - MathF.Max(nut.X, zLeft);
                var overlapY = MathF.Min(nut.Y + 80f, zTop + ExplosionGeometry.ZombieBodyHeight) - MathF.Max(nut.Y, zTop);
                if (overlapX <= 0f || overlapY <= 0f)
                    continue;
                if (best == null || snapshot.X < best.Value.X)
                    best = snapshot;
            }
            return best;
        }
    }

    /// <summary>Generic weighted-pool conveyor belt (1-5 and 1-10 share this class).</summary>
    private sealed class ConveyorBeltRuntime
    {
        private readonly LevelRuntime _host;
        private readonly LevelConveyorDefinition _config;
        private int _counter;
        private int _beltCounter;
        private string _lastCardId = string.Empty;

        public ConveyorBeltRuntime(LevelRuntime host, LevelConveyorDefinition config)
        {
            _host = host;
            _config = config;
        }

        public bool IsFree => _config.Free;
        public double SpacingPx => _config.SpacingPx;
        public int Capacity => Math.Clamp(_config.SlotCapacity, 1, SimConstants.SeedBankCapacity);
        public int Counter => _counter;
        public int BeltFrame => (_beltCounter / 4) % 6;

        public void InitializeBattle()
        {
            _counter = Math.Max(0, _config.StartCountdownTicks);
            _beltCounter = 0;
            _lastCardId = string.Empty;
            foreach (var cardId in _config.InitialCards)
                AddCard(cardId);
        }

        public void Tick()
        {
            _beltCounter++;
            var slideEvery = Math.Max(1, _config.SlideTicksPerPixel);
            if (_beltCounter % slideEvery == 0)
            {
                foreach (var card in _host._battleCards)
                {
                    if (card.FromConveyor && card.OffsetX > 0f)
                        card.OffsetX = MathF.Max(0f, card.OffsetX - 1f);
                }
            }

            if (_counter > 0)
                _counter--;
            if (_counter > 0)
                return;
            // Source Challenge::UpdateConveyorBelt computes the next interval from the count
            // BEFORE this spawn, then picks/adds even if the belt is already full (AddSeed no-ops).
            _counter = Math.Max(1, (int)Math.Round(
                Math.Max(0.01, _config.SpeedMultiplier) * TicksForOnBeltCount(_host._battleCards.Count)));
            TrySpawn();
        }

        private int TicksForOnBeltCount(int count)
        {
            var rules = _config.SpawnIntervalTicks?.ByOnBeltCount ?? new List<LevelConveyorIntervalRuleDefinition>();
            foreach (var rule in rules.OrderBy(rule => rule.Max))
            {
                if (count <= rule.Max)
                    return Math.Max(1, rule.Ticks);
            }
            return rules.Count > 0 ? Math.Max(1, rules[^1].Ticks) : 400;
        }

        private void TrySpawn()
        {
            var pool = _config.Pool ?? new List<LevelConveyorPoolEntryDefinition>();
            if (pool.Count == 0)
                return;
            var weights = new int[pool.Count];
            var total = 0;
            for (var i = 0; i < pool.Count; i++)
            {
                var entry = pool[i];
                var weight = Math.Max(0, entry.Weight);
                var canonical = CardCatalog.CanonicalizeId(entry.CardId);
                var sameOnBelt = _host._battleCards.Count(card =>
                    string.Equals(card.CardId, canonical, StringComparison.OrdinalIgnoreCase));
                // Original Challenge.cpp: this protection only runs when the pool has >2 entries.
                if (pool.Count > 2 && weight > 0)
                {
                    if (_config.CrowdWeightRule is { } rule && sameOnBelt >= rule.MinCountFor1)
                        weight = 1;
                    else if (_config.CrowdWeightRule is { } rule5 && sameOnBelt >= rule5.MinCountFor5)
                        weight = 5;
                    else if (_config.LastCardHalfWeight && string.Equals(canonical, _lastCardId, StringComparison.OrdinalIgnoreCase))
                        weight /= 2;
                }
                weights[i] = weight;
                total += weight;
            }
            if (total <= 0)
                return;
            var roll = _host.NextRandom(total);
            var pick = pool.Count - 1;
            for (var i = 0; i < pool.Count; i++)
            {
                if (roll < weights[i])
                {
                    pick = i;
                    break;
                }
                roll -= weights[i];
            }
            var cardId = pool[pick].CardId;
            _lastCardId = CardCatalog.CanonicalizeId(cardId);
            AddCard(cardId);
        }

        private bool AddCard(string cardId)
        {
            if (_host._battleCards.Count >= Capacity)
                return false;
            if (!_host._cardCatalog.TryGet(cardId, out var identity))
            {
                GD.PrintErr($"LEVEL conveyor unknown card '{cardId}'");
                return false;
            }
            var n = _host._battleCards.Count;
            var offset = (float)(_config.EntryOffsetX - _config.SpacingPx * n);
            if (n > 0)
            {
                var prev = _host._battleCards[n - 1];
                if (offset < prev.OffsetX)
                    offset = prev.OffsetX + 40f;
            }
            _host._battleCards.Add(new BattleCardState
            {
                Slot = n,
                CardId = identity.Id,
                SeedId = identity.Id,
                SeedIndex = identity.SeedIndex,
                ActorId = identity.ActorId,
                Cost = 0,
                RechargeTicks = 0,
                CooldownTicks = 0,
                ShowPrice = false,
                FromConveyor = true,
                OffsetX = offset,
            });
            GD.Print($"LEVEL conveyor add card={identity.Id} count={n + 1}/{Capacity} offsetX={offset:F1} " +
                     $"nextCounter={_counter}");
            return true;
        }

        /// <summary>Called after a conveyor card was successfully used. Remaining packets shift left by one spacing.</summary>
        public void OnCardUsed(int slot)
        {
            _host.RemoveBattleCardAt(slot);
        }
    }

    private void RemoveBattleCardAt(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count)
            return;
        var wasConveyor = _battleCards[slot].FromConveyor;
        _battleCards.RemoveAt(slot);
        for (var i = 0; i < _battleCards.Count; i++)
            _battleCards[i].Slot = i;
        if (wasConveyor && _conveyor != null)
        {
            var spacing = (float)_conveyor.SpacingPx;
            for (var i = slot; i < _battleCards.Count; i++)
                _battleCards[i].OffsetX += spacing;
        }
        if (_selectedCard == slot)
            _selectedCard = -1;
        else if (_selectedCard > slot)
            _selectedCard--;
    }

    /// <summary>GUI dev autoplay for conveyor levels: use the leftmost belt card on the next valid empty cell.</summary>
    private void UpdateConveyorAutoDemo()
    {
        if (Phase != LevelPhase.Battle || _battleCards.Count == 0)
            return;
        if (BattleTick % 25 != 5)
            return;
        if (_selectedCard < 0)
        {
            SelectBattleCard(0);
            if (_selectedCard < 0)
                return;
        }
        foreach (var row in Plan.PlayableRows.OrderBy(row => row))
        {
            for (var column = 0; column < BoardGeometry.Columns; column++)
            {
                if (!_boardMode.CanUseCard(_selectedCard, column, row))
                    continue;
                _boardMode.TryUseCard(_selectedCard, column, row);
                return;
            }
        }
    }

    /// <summary>GUI dev autoplay for Wall-nut Bowling: select the leftmost belt ammo and launch it into a row.</summary>
    private void UpdateBowlingAutoDemo()
    {
        if (Phase != LevelPhase.Battle || _battleCards.Count == 0)
            return;
        if (BattleTick % 90 != 10)
            return;
        if (_selectedCard < 0)
        {
            SelectBattleCard(0);
            if (_selectedCard < 0)
                return;
        }
        var rows = Plan.PlayableRows;
        var row = rows.Count > 0 ? rows[(int)((uint)_plantsPlaced % (uint)rows.Count)] : 2;
        TryPlantSelected(1, row);
    }
}
