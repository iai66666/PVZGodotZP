using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic, data-driven actor components. No per-plant/per-zombie class is allowed:
/// behaviour differences come from JSON parameters and projectile ids.
/// </summary>
public static class ActorComponentFactory
{
    public static IActorComponent? Create(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        return definition.Type.ToLowerInvariant() switch
        {
            "health" => new HealthComponent(),
            "armor" => new ArmorComponent(definition),
            "shooter" => new ShooterComponent(definition, actor, catalog),
            "sunproducer" => new SunProducerComponent(definition, actor.AttackInterval),
            "fuseexplosion" => new FuseExplosionComponent(definition),
            "proximitymine" => new ProximityMineComponent(definition),
            "meleeconsume" => new MeleeConsumeComponent(definition),
            "walker" => new WalkerComponent(definition, actor),
            "vault" => new VaultComponent(definition, actor),
            "newspaper" => new NewspaperComponent(definition, actor),
            "dancer" => new DancerComponent(definition, actor),
            "backupdancer" => new BackupDancerComponent(definition, actor),
            "rowareaattack" => new RowAreaAttackComponent(definition, actor),
            "threathide" => new ThreatHideComponent(definition, actor),
            "squash" => new SquashComponent(definition),
            "snorkel" => new SnorkelComponent(definition),
            "tanglekelp" => new TangleKelpComponent(definition),
            "graveconsume" => new GraveConsumeComponent(definition),
            "charmonbite" => new CharmOnBiteComponent(definition),
            "iceblast" => new IceBlastComponent(definition),
            "doomblast" => new DoomBlastComponent(definition),
            "zamboni" => new ZamboniComponent(definition),
            "bobsled" => new BobsledComponent(definition),
            "spikeweed" => new SpikeweedComponent(definition),
            "torchwood" => new TorchwoodComponent(definition),
            "dolphinrider" => new DolphinRiderComponent(definition, actor),
            "tallnut" => new TallNutComponent(definition),
            "jackinthebox" => new JackInTheBoxComponent(definition, actor),
            "plantern" => new PlanternComponent(definition, actor),
            "cactus" => new CactusComponent(definition, actor, catalog),
            "blover" => new BloverComponent(definition, actor),
            "coffeebean" => new CoffeeBeanComponent(definition, actor),
            "catapult" => new CatapultComponent(definition, actor, catalog),
            "umbrella" => new UmbrellaComponent(definition, actor),
            "gargantuar" => new GargantuarComponent(definition, actor, catalog),
            "imp" => new ImpComponent(definition, actor),
            "marigold" => new MarigoldComponent(definition, actor, actor.AttackInterval),
            "boss" => new BossComponent(definition, actor),
            "balloon" => new BalloonComponent(definition, actor),
            "splitpea" => new SplitPeaComponent(definition, actor, catalog),
            "starfruit" => new StarfruitComponent(definition, actor, catalog),
            "digger" => new DiggerComponent(definition, actor),
            "pumpkin" => new PumpkinComponent(definition, actor),
            "pogo" => new PogoComponent(definition, actor),
            "yeti" => new YetiComponent(definition, actor),
            "magnetshroom" => new MagnetShroomComponent(definition, actor),
            "goldmagnet" => new GoldMagnetComponent(definition, actor),
            "cobcannon" => new CobCannonComponent(definition, actor, catalog),
            "imitater" => new ImitaterComponent(definition),
            "flowerpot" => new FlowerPotComponent(),
            "bungee" => new BungeeComponent(definition),
            "ladder" => new LadderComponent(definition, actor),
            "zombotanyshooter" => new ZomBotanyShooterComponent(definition, actor, catalog),
            "zombotanyjalapeno" => new ZomBotanyJalapenoComponent(definition, actor, catalog),
            "zombotanysquash" => new ZomBotanySquashComponent(definition, actor, catalog),
            _ => null,
        };
    }
}
