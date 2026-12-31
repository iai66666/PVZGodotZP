using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 v113-plantzombie-tongue pure data assertions: 1051 Zombie::ZombieInitialize
/// forces mVariant=false for 21 assignment sites covering 22 ZombieTypes (GARGANTUAR falls
/// through into the REDEYE_GARGANTUAR case). The port data (actors.json appearance) must use
/// variantChance 0 / empty variantTracks for exactly those 22 and keep 0.2+anim_tongue for the
/// 9 types whose Initialize keeps the Board::AddZombieInRow !Rand(5) roll. Per-type
/// ReanimShowPrefix hidden tracks are asserted against 1051. Board::AddZombieInRow 2682 always
/// consumes Rand(5); ActorSimulation.Spawn keeps that draw unconditionally (not testable here
/// without a host) so zeroing the appearance never changes the shared RNG stream.</summary>
public partial class LevelScene
{
    private void RunPlantZombieTongueV113SelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        // 1051 Zombie::ZombieInitialize mVariant=false:
        // BUNGEE 266, FOOTBALL 276, DIGGER 283, POLEVAULTER 311, DOLPHIN_RIDER 332,
        // REDEYE_GARGANTUAR 353 (+ GARGANTUAR 342 fallthrough), ZAMBONI 396, CATAPULT 413,
        // SNORKEL 421, BOBSLED 494, POGO 528, NEWSPAPER 543, BALLOON 572, DANCER 589,
        // BACKUP_DANCER 598, PEA_HEAD 655, WALLNUT_HEAD 677, TALLNUT_HEAD 699,
        // JALAPENO_HEAD 720, GATLING_HEAD 749, SQUASH_HEAD 775.
        var forcedZero = new[]
        {
            "BUNGEE_ZOMBIE", "FOOTBALL_ZOMBIE", "DIGGER_ZOMBIE", "POLE_VAULTING_ZOMBIE",
            "DOLPHIN_RIDER_ZOMBIE", "GARGANTUAR", "REDEYE_GARGANTUAR", "ZOMBONI",
            "CATAPULT_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBIE_BOBSLED_TEAM", "POGO_ZOMBIE",
            "NEWSPAPER_ZOMBIE", "BALLOON_ZOMBIE", "DANCING_ZOMBIE", "BACKUP_DANCER",
            "ZOMBIE_PEA_HEAD", "ZOMBIE_WALLNUT_HEAD", "ZOMBIE_TALLNUT_HEAD",
            "ZOMBIE_JALAPENO_HEAD", "ZOMBIE_GATLING_HEAD", "ZOMBIE_SQUASH_HEAD",
        };
        // Initialize does NOT force false: keeps the AddZombieInRow !Rand(5) variant.
        var allowedRandom = new[]
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "FLAG_ZOMBIE",
            "SCREEN_DOOR_ZOMBIE", "DUCKY_TUBE_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE",
            "ZOMBIE_YETI", "LADDER_ZOMBIE",
        };
        var badForced = new List<string>();
        foreach (var legacy in forcedZero)
        {
            if (!catalog.TryGetByLegacyId(legacy, out var def)) { badForced.Add(legacy + ":missing"); continue; }
            var ap = def.Appearance;
            var hidden = def.Reanim?.HiddenTracks ?? new List<string>();
            // anim_tongue is hidden by the default zombie accessory list (ReanimActor
            // ZombieAccessoryTracks) for every zombie; only the six plant heads additionally
            // carry anim_tongue in their data hiddenTracks. variantChance 0 keeps Actor.Variant
            // false so SetVariant never reveals it (checked live by the 1x tongue driver).
            if (ap is null || Math.Abs(ap.VariantChance) > 1e-6f || ap.VariantTracks.Count != 0 ||
                !ap.ForcedHiddenTracks.Contains("Zombie_mustache"))
                badForced.Add($"{legacy}:vc={ap?.VariantChance}:vt={ap?.VariantTracks.Count}");
        }
        Check("v1.1.3 tongue data: 22 1051 mVariant=false ZombieTypes have variantChance 0 + empty variantTracks (anim_tongue stays hidden, mustache hidden)",
            forcedZero.Length == 22 && badForced.Count == 0);
        GD.Print($"V113TONGUE forcedZero={forcedZero.Length} bad=[{string.Join("; ", badForced)}]");
        var badAllowed = new List<string>();
        foreach (var legacy in allowedRandom)
        {
            if (!catalog.TryGetByLegacyId(legacy, out var def)) { badAllowed.Add(legacy + ":missing"); continue; }
            var ap = def.Appearance;
            if (ap is null || Math.Abs(ap.VariantChance - 0.2f) > 1e-6f ||
                !ap.VariantTracks.SequenceEqual(new[] { "anim_tongue" }))
                badAllowed.Add($"{legacy}:vc={ap?.VariantChance}:vt={string.Join(",", ap?.VariantTracks ?? new List<string>())}");
        }
        Check("v1.1.3 tongue data: 9 Initialize-random types (NORMAL/CONE/PAIL/FLAG/DOOR/DUCKY/JACK/YETI/LADDER) keep 20% anim_tongue (normal zombie regression control)",
            allowedRandom.Length == 9 && badAllowed.Count == 0);
        GD.Print($"V113TONGUE allowedRandom={allowedRandom.Length} bad=[{string.Join("; ", badAllowed)}]");
        var allowedSet = new HashSet<string>(allowedRandom, StringComparer.OrdinalIgnoreCase);
        var unexpected = catalog.Zombies.Where(z => z.Appearance is { VariantChance: > 0f } &&
            !allowedSet.Contains(z.LegacyId)).Select(z => z.LegacyId).ToList();
        Check("v1.1.3 tongue data: no zombie outside the 9 Initialize-random types has a non-zero variantChance (IMP/BOSS remain 0)",
            unexpected.Count == 0 &&
            catalog.TryGetByLegacyId("IMP", out var impDef) && impDef.Appearance is { VariantChance: 0f } &&
            catalog.TryGetByLegacyId("BOSS", out var bossDef) && bossDef.Appearance is { VariantChance: 0f } &&
            catalog.Zombies.Count == 33);
        GD.Print($"V113TONGUE zombies={catalog.Zombies.Count} unexpected=[{string.Join(",", unexpected)}]");
        var helmetOk = false;
        HashSet<string> Hidden(string legacy) => catalog.TryGetByLegacyId(legacy, out var d)
            ? new HashSet<string>(d.Reanim?.HiddenTracks ?? new List<string>(), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var peaOk = new[] { "ZOMBIE_PEA_HEAD", "ZOMBIE_GATLING_HEAD", "ZOMBIE_SQUASH_HEAD" }.All(legacy =>
        {
            var h = Hidden(legacy);
            return h.Contains("anim_hair") && h.Contains("anim_head2") && !h.Contains("anim_head1") &&
                   h.Contains("anim_tongue") && h.Contains("Zombie_mustache");
        });
        var nutOk = new[] { "ZOMBIE_WALLNUT_HEAD", "ZOMBIE_TALLNUT_HEAD", "ZOMBIE_JALAPENO_HEAD" }.All(legacy =>
        {
            var h = Hidden(legacy);
            return h.Contains("anim_hair") && h.Contains("anim_head1") && h.Contains("anim_head2") &&
                   h.Contains("Zombie_tie") && h.Contains("anim_tongue") && h.Contains("Zombie_mustache");
        });
        helmetOk = new[] { "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "FOOTBALL_ZOMBIE" }.All(legacy =>
            Hidden(legacy).Contains("anim_hair"));
        Check("v1.1.3 tongue data: PEA/GATLING/SQUASH hide anim_hair+anim_head2 (not anim_head1); WALLNUT/TALLNUT/JALAPENO hide anim_hair+anim_head1+anim_head2+Zombie_tie",
            peaOk && nutOk);
        Check("v1.1.3 tongue data: CONE/PAIL/FOOTBALL keep 1051 ReanimShowPrefix(anim_hair, HIDDEN); the six plant heads data-hide anim_tongue",
            helmetOk && new[] { "ZOMBIE_PEA_HEAD", "ZOMBIE_WALLNUT_HEAD", "ZOMBIE_TALLNUT_HEAD",
                "ZOMBIE_JALAPENO_HEAD", "ZOMBIE_GATLING_HEAD", "ZOMBIE_SQUASH_HEAD" }
                .All(legacy => Hidden(legacy).Contains("anim_tongue")));
        var componentsOk =
            (catalog.TryGetByLegacyId("ZOMBIE_PEA_HEAD", out var pea) && pea.HasComponent("zomBotanyShooter")) &&
            (catalog.TryGetByLegacyId("ZOMBIE_GATLING_HEAD", out var gat) && gat.HasComponent("zomBotanyShooter")) &&
            (catalog.TryGetByLegacyId("ZOMBIE_JALAPENO_HEAD", out var jal) && jal.HasComponent("zomBotanyJalapeno")) &&
            (catalog.TryGetByLegacyId("ZOMBIE_SQUASH_HEAD", out var sq) && sq.HasComponent("zomBotanySquash"));
        Check("v1.1.3 tongue data: Z_27..Z_32 remain the ZomBotany plant-head zombies (shooter x2, jalapeno, squash components intact)",
            componentsOk);
    }
}
