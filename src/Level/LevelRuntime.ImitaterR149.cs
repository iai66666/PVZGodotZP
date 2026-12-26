using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    // R149 P49: one IMITATER slot per chooser bank. Chosen target seed id (canonical data id).
    private string _chooserImitaterTargetId = string.Empty;
    private string _restoredChooserImitaterTargetId = string.Empty;
    public string ChooserImitaterTargetId => _chooserImitaterTargetId;
    public string RestoredChooserImitaterTargetId => _restoredChooserImitaterTargetId;

    private string NormalizeImitaterTarget(IReadOnlyList<string> selected, string targetId)
    {
        if (string.IsNullOrWhiteSpace(targetId) ||
            !selected.Any(s => string.Equals(s, "IMITATER", StringComparison.OrdinalIgnoreCase))) return string.Empty;
        try
        {
            var target = Data.GetPlant(targetId);
            return target.SeedIndex >= 0 && target.SeedIndex <= 39 && !string.Equals(target.Id, "IMITATER", StringComparison.OrdinalIgnoreCase)
                ? target.Id : string.Empty;
        }
        catch (KeyNotFoundException) { return string.Empty; }
    }

    /// <summary>R149 P49 Plant::ImitaterMorph. Die() the Imitater (no loot/score, no new plant
    /// count); AddPlant at the same mPlantCol/mRow using the target definition. New actor is
    /// marked IsImitaterCopy + ImitaterTargetId so presentation applies the washed-out filter.
    /// The card cost/cooldown was spent at the initial Imitater planting and is not touched.</summary>
    /// <summary>R149 P49: Imitater placement uses the chosen target definition (source
    /// Board::GetSeedTypeInCursor returns mImitaterType), while the spawned actor remains P_49.</summary>
    private string EffectivePlacementActorId(BattleCardState card)
    {
        if (!string.Equals(card.SeedId, "IMITATER", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(card.ImitaterTargetId)) return card.ActorId;
        try
        {
            var target = Data.GetPlant(card.ImitaterTargetId);
            return Bridge.TryGetActorIdForSeed(target.SeedIndex, out var actorId) ? actorId : card.ActorId;
        }
        catch (KeyNotFoundException) { return card.ActorId; }
    }

    public void ReplaceImitaterActor(ActorInstance old)
    {
        if (old is null || !old.IsPlant || !old.IsAlive || old.IsImitaterCopy) return;
        var targetSeed = old.ImitaterTargetId;
        if (string.IsNullOrWhiteSpace(targetSeed)) return;
        try
        {
            var targetPlant = Data.GetPlant(targetSeed);
            if (targetPlant.SeedIndex < 0 || targetPlant.SeedIndex > 39) return; // dialog 0..GATLINGPEA-1 only
            if (!Bridge.TryGetActorIdForSeed(targetPlant.SeedIndex, out var targetActorId)) return;
            var handle = Bridge.Spawn(new ActorSpawnRequest(targetActorId, old.X, old.Y, old.Row,
                true, false, string.Empty, Array.Empty<string>(), ImitaterTargetId: targetPlant.Id, IsImitaterCopy: true));
            if (handle.Id == 0) return;
            if (Bridge is IActorCombatBridge combat)
                combat.ApplyDamageToActor((int)old.Handle, 1_000_000, DamageKind.Shovel);
            for (var i = 0; i < _plantHandles.Count; i++)
                if (_plantHandles[i].Id == old.Handle) { _plantHandles[i] = handle; break; }
            GD.Print($"LEVEL imitater morph old={old.ActorId} handle={old.Handle} -> target={targetPlant.Id} actor={targetActorId} newHandle={handle.Id}");
        }
        catch (Exception e)
        {
            GD.PushWarning($"LEVEL imitater morph failed target={targetSeed}: {e.Message}");
        }
    }
}
