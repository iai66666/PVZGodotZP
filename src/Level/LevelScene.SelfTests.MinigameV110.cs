using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>v1.1.0 M33-M36 second-round minigame assertions + V110-18/V110-24 presence checks.
/// UI-only visuals (grayed packet pixels, tooltip text) are verified by the 1x chooser probe.</summary>
public sealed partial class LevelScene
{
    private void RunMiniGameV110SelfTests()
    {
        // M35: 1051 SeedChooserScreen::Has7Rows 255-262 reads the profile, not the chooser pool.
        Check("v110 M35 chooser rows = 1051 Has7Rows profile predicate (finished / Gatling / Twin..Gold; Spikerock/Cob/Imitater excluded)",
            SeedChooserLayout.Has7Rows(true, Array.Empty<string>()) &&
            !SeedChooserLayout.Has7Rows(false, new[] { "PEASHOOTER", "SPIKEROCK", "COB_CANNON", "IMITATER" }) &&
            !SeedChooserLayout.Has7Rows(false, new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            SeedChooserLayout.Has7Rows(false, new[] { "GATLING_PEA" }) &&
            SeedChooserLayout.Has7Rows(false, new[] { "TWIN_SUNFLOWER" }) &&
            SeedChooserLayout.Has7Rows(false, new[] { "GLOOM_SHROOM" }) &&
            SeedChooserLayout.Has7Rows(false, new[] { "CATTAIL" }) &&
            SeedChooserLayout.Has7Rows(false, new[] { "WINTER_MELON" }) &&
            SeedChooserLayout.Has7Rows(false, new[] { "GOLD_MAGNET" }));

        // M33: 1051 SeedNotAllowedToPick 319-323 keeps the 5 sun producers in the chooser; the
        // policy pool must still contain them so the grid draws grayed 115 unclickable packets.
        var lastStand = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.LastStandLevelId, _data, false)!;
        var banned = lastStand.LastStand?.BannedSeeds ?? new List<string>();
        var lastStandProfile = new SeedChooserProfile
        {
            AdventureFinished = true, Level = 50,
            Unlocks = new List<string>
            {
                "PEASHOOTER", "SUNFLOWER", "SUN_SHROOM", "TWIN_SUNFLOWER", "SEA_SHROOM", "PUFF_SHROOM", "WALL_NUT",
            },
        };
        var lastStandDecision = SeedChooserPolicy.Evaluate(_data, lastStand, lastStandProfile);
        Check("v110 M33 Last Stand chooser keeps 5 banned sun-producer packets in pool (grayed/unclickable) + target min(cap, GetSeedsAvailable)",
            banned.Count == 5 &&
            banned.Contains("SUNFLOWER") && banned.Contains("SUN_SHROOM") && banned.Contains("TWIN_SUNFLOWER") &&
            banned.Contains("SEA_SHROOM") && banned.Contains("PUFF_SHROOM") &&
            lastStandDecision.ShowChooser && lastStandDecision.Pool.Count == 7 &&
            banned.All(id => lastStandDecision.Pool.Contains(id)) &&
            lastStandDecision.Required == Math.Min(lastStandDecision.EffectiveCapacity, lastStandDecision.RetailSeedsAvailable) &&
            lastStandDecision.Required == 6);

        // M34: the gray-115 source flags: non-night Puff-shroom is NOCTURNAL; Instant Coffee clears
        // ONLY the nocturnal flag (SeedChooserScreen.cpp 310-323, 390-393).
        var seeingStars = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.SeeingStarsLevelId, _data, false)!;
        var puffAlone = SeedChooserAdvisor.NotRecommendedToPick(seeingStars, "PUFF_SHROOM", Array.Empty<string>());
        var puffWithCoffee = SeedChooserAdvisor.NotRecommendedToPick(seeingStars, "PUFF_SHROOM", new[] { "COFFEE_BEAN" });
        Check("v110 M34 not-recommended gray source flags: day Puff-shroom nocturnal; Instant Coffee clears only nocturnal",
            (puffAlone & SeedRecommendationFlags.Nocturnal) != 0 &&
            (puffWithCoffee & SeedRecommendationFlags.Nocturnal) == 0 &&
            SeedChooserAdvisor.NotRecommendedToPick(seeingStars, "SUNFLOWER", Array.Empty<string>()) == SeedRecommendationFlags.None);

        // M36: non-adventure ChooseSeedsOnCurrentLevel (Board.cpp 1666-1681) is always true for the
        // three banked minigames whose builder used to lose the chooser flow in BaseClone.
        var smallProfile = new SeedChooserProfile { Level = 2, Unlocks = new[] { "PEASHOOTER", "SUNFLOWER" } };
        var bobsled = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.BobsledBonanzaLevelId, _data, false)!;
        var speed = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.ZombiesOnSpeedLevelId, _data, false)!;
        var pogo = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.PogoPartyLevelId, _data, false)!;
        var bobsledDecision = SeedChooserPolicy.Evaluate(_data, bobsled, smallProfile);
        var speedDecision = SeedChooserPolicy.Evaluate(_data, speed, smallProfile);
        var pogoDecision = SeedChooserPolicy.Evaluate(_data, pogo, smallProfile);
        Check("v110 M36 Bobsled/Speed/Pogo chooser always opens on low-unlock non-adventure profiles",
            bobsledDecision.ShowChooser && speedDecision.ShowChooser && pogoDecision.ShowChooser &&
            bobsledDecision.Required == 2 && speedDecision.Required == 2 && pogoDecision.Required == 2 &&
            bobsledDecision.Pool.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            string.Equals(bobsled.Chooser?.Policy, "first-time", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(speed.Chooser?.Policy, "first-time", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(pogo.Chooser?.Policy, "first-time", StringComparison.OrdinalIgnoreCase));

        // V110-18: WNB conveyor cards are registered seed packets (SeedPacket::Draw path),
        // cel 2 / no price; WNB pool 85/15, WNB2 adds GIANT_WALLNUT 15 at 0.75 card art.
        var cards = CardCatalog.LoadEmbedded(_data);
        var wnb = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.WallnutBowlingLevelId, _data, false)!;
        var wnb2 = MiniGameCatalog.ResolveDefinition(MiniGameCatalog.WallnutBowling2LevelId, _data, false)!;
        cards.TryGet("EXPLODE_O_NUT", out var explode);
        cards.TryGet("GIANT_WALLNUT", out var giant);
        cards.TryGet("WALL_NUT", out var wallnut);
        Check("v110 V110-18 WNB/WNB2 conveyor packets registered (EXPLODE/GIANT cel2 no price, pools 85/15 and +GIANT 15, initial WALL_NUT 400 ticks)",
            explode.PacketBackgroundCel == 2 && !explode.ShowPrice && explode.Cost is null &&
            giant.PacketBackgroundCel == 2 && !giant.ShowPrice && giant.Cost is null &&
            // v1.1.0 M37: 1051 Plant.cpp 4196-4200 giant packet art = raw IMAGE_REANIM_WALLNUT_BODY
            // at 0.5*0.75*1.4 = 0.525 from (52-53, 59-56) = card-local (-1, 3) 52.5x52.5.
            giant.ArtKind == CardArtKind.Image && giant.ImageFile.EndsWith("Wallnut_body.png", StringComparison.OrdinalIgnoreCase) &&
            giant.ImageX == -1f && giant.ImageY == 3f && giant.ImageWidth == 52.5f && giant.ImageHeight == 52.5f &&
            wallnut.PacketBackgroundCel == 2 &&
            wnb.Conveyor.InitialCards.SequenceEqual(new[] { "WALL_NUT" }) && wnb.Conveyor.StartCountdownTicks == 400 &&
            wnb.Conveyor.Pool.Select(p => (p.CardId, p.Weight)).SequenceEqual(new[] { ("WALL_NUT", 85), ("EXPLODE_O_NUT", 15) }) &&
            wnb2.Conveyor.Pool.Select(p => (p.CardId, p.Weight)).SequenceEqual(new[] { ("WALL_NUT", 85), ("EXPLODE_O_NUT", 15), ("GIANT_WALLNUT", 15) }) &&
            wnb2.Conveyor.InitialCards.SequenceEqual(new[] { "WALL_NUT" }) && wnb2.Conveyor.StartCountdownTicks == 400);

        // V110-24: Zombiquarium height uses its own scene zombie with the exact 1051 rule
        // (Zombie::IsWalkingBackwards 4985-4991: velZ < PI/2 or > 3PI/2); Z_20 YETI is handled by
        // Definition.Yeti && !HasObject in ZombieAttackRules.IsWalkingBackwards (World4Yeti sets it).
        Check("v110 V110-24 Zombiquarium height flip = 1051 velZ rule (pi/2..3pi/2 faces left)",
            new ZombiquariumZombie { VelZ = 0f }.IsWalkingBackwards &&
            new ZombiquariumZombie { VelZ = MathF.PI * 0.5f - 0.001f }.IsWalkingBackwards &&
            !new ZombiquariumZombie { VelZ = MathF.PI * 0.5f }.IsWalkingBackwards &&
            !new ZombiquariumZombie { VelZ = MathF.PI }.IsWalkingBackwards &&
            !new ZombiquariumZombie { VelZ = MathF.PI * 1.5f }.IsWalkingBackwards &&
            new ZombiquariumZombie { VelZ = MathF.PI * 1.5f + 0.001f }.IsWalkingBackwards);

        // V110-24 Z_20 YETI: 1051 Zombie::IsWalkingBackwards 5007 = ZOMBIE_YETI && !mHasObject.
        // Real actor catalog entry Z_20; HasObject starts true (Zombie::Initialize 210-214),
        // World4Yeti clears it for the running phase. The shared rule must flip only after that.
        var actors = ActorCatalog.LoadEmbedded();
        var yetiDef = actors.Get("Z_20");
        if (yetiDef is not null)
        {
            var host = new SurvivalSelfTestHost(20261231u);
            var yeti = ActorSimulation.Spawn(actors, yetiDef, 0x5A20, 600f, 180f, 0, 0, aiEnabled: false, host: host);
            var startsForward = !ZombieAttackRules.IsWalkingBackwards(yeti);
            yeti.HasObject = false;
            var runsBackwards = ZombieAttackRules.IsWalkingBackwards(yeti);
            yeti.HasObject = true;
            var forwardAgain = !ZombieAttackRules.IsWalkingBackwards(yeti);
            Check("v110 V110-24 Z_20 YETI IsWalkingBackwards: forward while HasObject, backwards once cleared (Zombie.cpp 5007)",
                yetiDef.Yeti is not null && startsForward && runsBackwards && forwardAgain);
        }
        else Check("v110 V110-24 Z_20 YETI actor catalog entry", false);
    }
}
