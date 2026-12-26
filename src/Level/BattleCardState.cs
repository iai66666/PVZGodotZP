namespace PVZGodotZP.Level;

/// <summary>战斗卡槽状态（由 LevelDefinition seedBank / chooser 选择生成）。</summary>
public sealed class BattleCardState
{
    public int Slot { get; set; }
    /// <summary>CardCatalog canonical id (plant seedId or non-Actor card id like EXPLODE_O_NUT).</summary>
    public string CardId { get; init; } = string.Empty;
    public string SeedId { get; init; } = string.Empty;
    public int SeedIndex { get; init; }
    public string ActorId { get; init; } = string.Empty;
    public int Cost { get; init; }
    public int RechargeTicks { get; init; }
    public int CooldownTicks { get; set; }
    /// <summary>R149 P49: seed id this IMITATER card copies (e.g PEASHOOTER); empty otherwise.
    /// Cost/RechargeTicks already hold the target's dynamic values at AddBattleCard.</summary>
    public string ImitaterTargetId { get; set; } = string.Empty;
    public bool ShowPrice { get; init; } = true;
    public bool FromConveyor { get; init; }
    /// <summary>Conveyor entry slide offset (drawn at 91 + 50*slot + OffsetX); 0 for normal seed bank.</summary>
    public float OffsetX { get; set; }
    public bool Active => !string.IsNullOrEmpty(CardId) || !string.IsNullOrEmpty(ActorId);
    public bool Ready => Active && CooldownTicks <= 0;
}
