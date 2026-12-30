using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace PVZGodotZP.Actors;

/// <summary>JSON shape accepted for one component parameter.</summary>
public enum ComponentParameterKind
{
    /// <summary>JSON integer (no fractional part).</summary>
    Int,
    /// <summary>Any finite JSON number (int or float); GetFloat reads both.</summary>
    Number,
    String,
    Bool,
    StringList,
    IntList,
    Object,
}

/// <summary>One declared parameter: canonical key (case-sensitive), accepted JSON shape, and whether it is a legacy key retained for existing data only.</summary>
public sealed record ComponentParameterSpec(string Name, ComponentParameterKind Kind, bool Legacy = false);

/// <summary>
/// r100: single declaration of the parameter whitelist for the 18 actor component types.
/// Before this table, ComponentDefinition.GetInt/GetFloat/GetString silently fell back to
/// defaults for a misspelled parameter name, and only a hand-picked subset of keys was
/// range-checked in ActorCatalog.ValidateComponents.
///
/// The whitelist is the union of:
///   - every key read by production code (Actors/*.cs and Presentation/Actors/PlantZombieActors.cs),
///   - every key already present in the shipped src/Data/GameData/actors.json (Legacy = true
///     where production no longer reads it, e.g. the per-component 'nocturnal' mirror now
///     superseded by ActorDefinition.Nocturnal, and the unused shake* keys);
///   - documented defaults read with GetX(key, fallback) that are simply absent from some data.
/// Unknown keys (including wrong-case spellings, because GetX does an ordinary dictionary
/// lookup) are rejected. Missing optional keys remain valid because runtime defaults them.
/// </summary>
public static class ComponentParameterRules
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, ComponentParameterSpec>> Rules =
        new Dictionary<string, IReadOnlyDictionary<string, ComponentParameterSpec>>(StringComparer.OrdinalIgnoreCase)
        {
            ["health"] = Specs(),
            ["flowerpot"] = Specs(),
            ["bungee"] = Specs(
                N("initialAltitude"), I("altitudeJitterMax"), N("diveStep"), N("screamAltitude"),
                N("landingThreshold"), N("grassstepAltitude"), N("risingStep"), N("risingExitAltitude"),
                I("atBottomTicks"), I("grabTicks"), I("cutsceneTicks")),
            ["newspaper"] = Specs(),
            ["dancer"] = Specs(),
            ["backupDancer"] = Specs(),
            ["armor"] = Specs(
                I("helmetHealth"), I("shieldHealth"), I("helmetType"), I("shieldType")),
            ["shooter"] = Specs(
                I("burstCount"), I("launchRate"), I("launchResetJitter"), B("holdShotAfterRelease"),
                IntL("shotCounters"), N("attackOffsetX"), N("attackWidth"), I("damageRangeFlags"),
                I("extraLaunchCounter"),
                // W5 M3 P_35 KERNEL_PULT: Rand(4)==0 butter weapon selection at launch.
                S("secondaryProjectile"), I("butterRollModulus"),
                // r116 3-3 P19 THREEPEATER multi-row fire (LaunchThreepeater/Fire).
                B("multiRow"), I("rowSpan"), N("offRowVelocityY"), N("offRowVelocityDecay"),
                N("offRowShadowOffsetY"),
                LegacyBool("nocturnal")),
            ["sunProducer"] = Specs(
                I("intervalMinTicks"), I("intervalMaxTicks"), I("initialMinTicks"), I("initialMaxTicks"),
                I("productionGlowTicks"), I("sunValue"), I("grownSunValue"), I("growthTicks"),
                I("growAnimationTicks"), S("growCue"), N("sunOffsetX"), N("sunOffsetY"),
                I("sunCount"), LegacyBool("nocturnal")),
            ["fuseExplosion"] = Specs(
                I("fuseTicks"), I("damage"), N("centerOffsetX"), N("centerOffsetY"),
                N("radiusPixels"), I("rowSpan"), S("fuseCue"), StringL("detonationCues"),
                B("burn"), I("damageRangeFlags"), S("detonationParticle"), I("detonationParticleZIndex"),
                S("fuseAnimation"), LegacyI("shakeTicks"), LegacyI("shakeX"), LegacyI("shakeY"),
                // r116 3-6 P_21 JALAPENO DoSpecial (rowWideBurn): Board::DoFwoosh flame params,
                // ice timer, whole-row BurnRow. Same component, data-selected mode.
                B("rowWideBurn"), I("iceTimerTicks"),
                S("fwooshReanim"), S("fwooshAnimation"), S("fwooshDoneAnimation"), I("fwooshCount"),
                N("fwooshSpanX"), N("fwooshStartX"), N("fwooshYOffset"), N("fwooshRateMin"),
                N("fwooshRateMax"), N("fwooshScaleMin"), N("fwooshScaleMax"), N("fwooshDoneRateFps"),
                I("fwooshCountdownTicks"), I("fwooshFadeTicks"), I("fwooshZOffset")),
            ["proximityMine"] = Specs(
                I("armTicks"), I("riseTicks"), N("attackOffsetX"), N("attackOffsetY"), N("attackWidth"),
                N("attackHeight"), N("eatingExtraRange"), I("damage"), I("damageFlagsRaw"),
                I("damageRangeFlags"), N("radiusPixels"), I("rowSpan"), N("centerOffsetX"),
                N("centerOffsetY"), S("riseCue"), N("armedRateMinFps"), N("armedRateMaxFps"),
                StringL("detonationCues"), S("armedAnimation"), S("glowAnimation"), S("glowAttachTrack"),
                N("glowRateOffsetFps"), I("glowInitialFrameCount"), S("riseAnimation"), S("riseParticle"),
                N("riseParticleOffsetX"), N("riseParticleOffsetY"), I("riseParticleZIndex"),
                N("riseRateFps"), S("detonationParticle"), N("detonationParticleOffsetX"),
                N("detonationParticleOffsetY"), I("detonationParticleZIndex"),
                // v1.0.27 A07: PotatoMine DoSpecial uses MakeRenderOrder(PARTICLE,row,0),
                // a row-relative particle layer (not RenderLayer::TOP like the other ashes).
                B("detonationParticleRowBand"),
                LegacyI("shakeTicks"), LegacyI("shakeX"), LegacyI("shakeY")),
            ["meleeConsume"] = Specs(
                I("biteTicks"), I("digestTicks"), I("swallowTicks"), I("biteAnimationTicks"),
                N("attackOffsetX"), N("attackWidth"), N("bitingExtraRange"), N("eatingExtraRange"),
                S("biteCue"), IntL("biteResistantLegacyIndices"), I("biteResistantDamage"),
                S("biteResistantCue")),
            ["walker"] = Specs(
                N("speedMin"), N("speedMax"), I("eatIntervalTicks"), I("eatDamage"),
                N("chilledEatIntervalFactor"), N("chilledEatAnimationRateFactor"), I("spawnSpeedRolls"),
                // R164 GOTY Zombie::HasYuckyFaceImage 4695-4711: the 10 zombie types that
                // replace anim_head1 with the grossout head during the garlic yuck face.
                B("hasYuckyFaceImage")),
            // W5 M3 Z_22 LADDER_ZOMBIE: parameters live in top-level actor.ladder block.
            ["ladder"] = Specs(),
            // v1.0.21 ZomBotany plant-head zombies (Z_27..Z_32).
            ["zomBotanyShooter"] = Specs(
                I("initialCounter"), I("shootAnimCounter"), IntL("shotCounters"), I("resetCounter"),
                S("projectileId"), S("bodyTrack"), N("originOffsetX"), N("originOffsetY"),
                B("subtractAltitude"), N("fallbackOriginX"), N("fallbackOriginY"), S("shootCue")),
            ["zomBotanyJalapeno"] = Specs(
                I("distanceBase"), I("distanceRandom"), I("limbSpeedFactor"), I("damageRangeFlags"),
                S("fwooshReanim"), S("fwooshAnimation"), S("fwooshDoneAnimation"), I("fwooshCount"),
                N("fwooshSpanX"), N("fwooshStartX"), N("fwooshYOffset"), N("fwooshRateMin"),
                N("fwooshRateMax"), N("fwooshScaleMin"), N("fwooshScaleMax"), N("fwooshDoneRateFps"),
                I("fwooshCountdownTicks"), I("fwooshFadeTicks"), I("fwooshZOffset"), StringL("detonationCues"),
                I("shakeTicks"), I("shakeX"), I("shakeY")),
            ["zomBotanySquash"] = Specs(
                I("risingTicks"), I("fallingTicks"), I("doneTicks"), I("finalDamage"),
                I("launchShakeTicks"), I("phumpShakeTicks"), StringL("phumpCues")),
            ["vault"] = Specs(I("durationTicks"), I("landOffsetX")),
            ["rowAreaAttack"] = Specs(
                I("burstCount"), I("launchRate"), I("launchResetJitter"), N("attackOffsetX"),
                N("attackWidth"), I("damage"), I("damageFlagsRaw"), B("explosiveDamage"),
                S("hitCue"), S("attackCue"), I("damageRangeFlags"), S("cloudParticle"), I("cloudTick"),
                N("cloudOffsetX"), N("cloudOffsetY"), I("cloudParticleZIndex"),
                IntL("fireTicks"), IntL("cloudTicks"), N("attackOffsetY"), N("attackHeight"),
                LegacyBool("nocturnal")),
            ["squash"] = Specs(
                I("lookTicks"), I("preLaunchTicks"), I("risingTicks"), I("fallingTicks"),
                I("impactAtTimer"), I("doneFallingTicks"), I("risingStartTimer"), I("risingEndTimer"),
                I("jumpHeight"), I("landingOffsetY"), I("plantWidth"), I("plantHeight"),
                I("attackOffsetX"), I("attackWidth"), I("attackHeight"), I("damage"),
                I("damageFlagsRaw"), I("damageRangeFlags"), I("nonEatingRange"), I("eatingRange"),
                I("leadTicks"), N("lookRateFps"), N("jumpUpRateFps"), N("jumpDownRateFps"),
                S("lookLeftAnimation"), S("lookRightAnimation"), S("jumpUpAnimation"), S("jumpDownAnimation"),
                S("lookCue"), S("landCue"), S("waterLandCue"), S("waterSplashCue"),
                S("landParticle"), I("landParticleOffsetX"), I("landParticleOffsetY"), I("roofLandParticleOffsetY"), I("landParticleZOffset"),
                S("waterLandParticle"), I("waterLandParticleOffsetX"), I("waterLandParticleOffsetY"),
                I("waterLandParticleZOffset"), I("shakeX"), I("shakeY"), I("shakeTicks"), N("vaultTargetShift")),
            ["snorkel"] = Specs(
                N("enterPoolMinX"), N("enterPoolMaxX"), N("enterPoolSpeed"), N("intoPoolAltitude"),
                N("splashTime"), S("splashParticle"), N("enterSplashOffsetX"), N("enterSplashOffsetY"),
                I("enterSplashZOffset"), N("enterSplashReanimOffsetX"), N("enterSplashReanimOffsetY"),
                N("enterSplashReanimScaleX"), N("enterSplashReanimScaleY"),
                S("enterCue"), N("exitMinX"), N("exitShiftX"),
                N("backwardsExitX"), N("exitAltitude"), N("outOfPoolAltitudeStep"),
                S("exitSplashParticle"), N("exitSplashOffsetX"), N("exitSplashOffsetY"),
                I("exitSplashZOffset"), N("exitSplashScaleX"), N("exitSplashScaleY"),
                N("exitPlantingOffsetX"), N("exitPlantingOffsetY"),
                S("exitCue"), N("swimSpeed"), S("walkAnimation"),
                N("walkSpeedMin"), N("walkSpeedMax"), S("jumpInPoolAnimation"), I("jumpInPoolFrames"),
                N("jumpInPoolRateFps"), S("swimAnimation"), I("swimFrames"), N("swimRateFps"),
                S("upToEatAnimation"), I("upToEatFrames"), N("upToEatRateFps"), S("eatAnimation"),
                I("eatFrames"), N("eatRateFps"), I("eatDamage"), I("eatIntervalTicks"),
                N("chilledEatIntervalFactor"), N("chillAnimationRateFactor")),
            ["tangleKelp"] = Specs(
                I("grabTicks"), I("dragUnderAtTimer"), I("splashAtTimer"),
                I("attackOffsetX"), I("plantWidth"), I("damageRangeFlags"),
                S("grabCue"), S("splashCue"), S("deathCue"),
                S("splashParticle"), N("splashOffsetX"), N("splashOffsetY"), I("splashZOffset"),
                S("plantingParticle"), N("plantingOffsetX"), N("plantingOffsetY"), I("plantingZOffset"),
                S("deathSplashParticle"), N("deathSplashOffsetX"), N("deathSplashOffsetY"), I("deathSplashZOffset"),
                S("deathParticle"), N("deathParticleOffsetX"), N("deathParticleOffsetY"), I("deathParticleZOffset"),
                S("grabReanim"), S("grabAnimation"), N("grabRateFps"), I("grabFrames"),
                N("grabOffsetX"), N("grabOffsetY"), N("snorkelGrabOffsetX"), N("snorkelGrabOffsetY"),
                N("splashScaleX"), N("splashScaleY"), N("deathSplashScaleX"), N("deathSplashScaleY"),
                N("dolphinGrabOffsetX"), N("dolphinGrabOffsetY")),
            ["zamboni"] = Specs(
                N("speedHighX"), N("speedLowX"), N("speedHigh"), N("speedLow"), N("flatDecel"),
                N("iceOffsetX"), N("iceMinXClamp"), I("lowHealthThreshold"), I("lowHealthDamage"),
                I("lowHealthChance"),
                // r116 3-7 DAMAGE_SPIKE death (ZamboniDeath 6505-6532, UpdateDeath 9258-9276).
                I("spikeDeathTicks"), S("spikeDeathCue"), S("spikeTireParticle"), N("spikeTireOffsetX"),
                N("spikeTireOffsetY"), I("spikeTireZOffset"), I("spikeWheelieChance"), N("spikeWheelie2MaxX"),
                S("spikeExplosion2Particle"), I("spikeExplosionZOffset"), S("spikeWheelie1Animation"),
                N("spikeWheelie1RateFps"), S("spikeWheelie2Animation"), N("spikeWheelie2RateFps"),
                S("spikeSmokeParticle"), S("spikeSmokeTrack"), N("spikeSmokeOffsetX"), N("spikeSmokeOffsetY"),
                // r122 Zombie::UpdateReanim 5310-5327 shake deltas and wheelie clip frame counts.
                N("lowHealthShakeAmplitude"), N("dyingShakeStart"), N("dyingShakeEnd"),
                I("spikeWheelie1Frames"), I("spikeWheelie2Frames")),
            ["bobsled"] = Specs(
                N("slideSpeed"), I("slideTicks"), I("crashTicks"), N("boardingRateFps"),
                I("boardingFrames"), I("followers"), N("crashSpeedMin"), N("crashSpeedMax"),
                N("leaderBodyLeft"), N("leaderBodyWidth")),
            ["spikeweed"] = Specs(
                I("attackTicks"), I("damageAtCountdown"), I("damage"), I("damageFlagsRaw"),
                I("damageRangeFlags"), N("attackOffsetX"), N("attackWidth"), S("attackAnimation"),
                N("attackRateFps"), I("attackAnimationFrames"), N("idleRateMinFps"),
                N("idleRateMaxFps"), S("attackCue"), S("hitCue"), I("attackBlendTicks"),
                IntL("damageAtCountdowns"), I("vehicleSelfDamage"),
                StringL("hiddenTracksBelow300"), StringL("hiddenTracksBelow150")),
            // r116 3-8 P_23 TORCHWOOD (Plant.cpp UpdateTorchwood 1378-1403 / GetPlantAttackRect 5180)
            ["torchwood"] = Specs(
                N("attackOffsetX"), N("attackWidth"), N("attackHeight"), S("peaProjectile"),
                S("snowPeaProjectile"), S("fireProjectile"), S("convertCue"), S("snowConvertCue")),
            // r116 3-8 Z_15 DOLPHIN_RIDER: behaviour parameters live in ActorDefinition.DolphinRider.
            ["dolphinrider"] = Specs(),
            // r116 3-9 P_24 TALL_NUT high blocker: pole-vault / dolphin-jump bonk contract.
            // Timings are source timed events (Zombie.cpp 1755/1886), offsets are the original
            // TALL_NUT_BLOCK particle position (plant+60,-20, renderOrder+1).
            ["tallNut"] = Specs(
                N("vaultBlockStartTime"), N("vaultBlockEndTime"), N("dolphinBlockTime"),
                S("bonkCue"), S("blockParticle"), N("blockParticleOffsetX"), N("blockParticleOffsetY"),
                I("blockParticleZOffset"), N("vaultBlockFallHeight"), N("dolphinBlockOffsetX"),
                N("dolphinBlockAltitude")),
            ["threatHide"] = Specs(
                N("centerOffsetX"), N("centerOffsetY"), N("radiusPixels"), I("rowSpan"),
                I("hideAnimationFrames"), N("hideAnimationFps"), I("raiseAnimationFrames"),
                N("raiseRateMinFps"), N("raiseRateMaxFps"), I("launchRate"),
                LegacyBool("nocturnal")),
            ["graveConsume"] = Specs(
                I("landingTicks"), I("landingAnimationFrames"), I("eatTicks"), S("landingCue"),
                N("eatingSinkOffsetY"), S("startParticle"), N("startParticleOffsetX"),
                N("startParticleOffsetY"), I("startParticleZOffset"), S("clearedParticle"),
                N("clearedParticleOffsetX"), N("clearedParticleOffsetY"), I("clearedParticleZOffset"),
                O("lootDrop"), LegacyBool("nocturnal")),
            ["charmOnBite"] = Specs(
                S("charmCue"), S("controlCue"), N("charmSpeed"), I("animTicksPerFrame"),
                S("particle"), N("particleOffsetX"), N("particleOffsetY"), I("particleZOffset"),
                LegacyBool("nocturnal")),
            ["iceBlast"] = Specs(
                I("delayTicks"), I("chillTicks"), N("chillSpeedFactor"), S("chillCue"),
                I("freezeMinTicks"), I("freezeMaxTicks"), I("coldFreezeMinTicks"), I("coldFreezeMaxTicks"),
                I("damage"), I("damageFlagsRaw"), S("freezeCue"), S("blastParticle"),
                N("blastParticleOffsetX"), N("blastParticleOffsetY"), I("blastParticleZIndex"),
                S("flashKind"), // r114 full-screen explosion flash ("ice")
                LegacyBool("nocturnal")),
            ["doomBlast"] = Specs(
                I("delayTicks"), N("radiusPixels"), I("rowSpan"), N("centerOffsetX"),
                N("centerOffsetY"), I("damage"), B("burn"), I("damageRangeFlags"), S("fuseCue"),
                S("detonationCue"), S("detonationParticle"), I("detonationParticleZIndex"),
                I("craterTicks"),
                // r114: Board::ShakeBoard(3,-4) for 12 ticks + DoomFlash purple full-screen flash.
                I("shakeTicks"), I("shakeX"), I("shakeY"), S("flashKind"),
                LegacyBool("nocturnal")),
            // W4 4-1 P_26 PLANTERN: PlantInitialize 413-426 countdown/attached LANTERN_SHINE
            // + SOUND_PLANTERN; Board::UpdateFog clears fog independently.
            ["plantern"] = Specs(
                I("initialCountdown"), S("particle"), N("particleOffsetX"), N("particleOffsetY"),
                I("particleZIndex"), S("soundCue")),
            // W4 4-1 Z_16 JACK_IN_THE_BOX_ZOMBIE: all behaviour data lives in ActorDefinition.JackInTheBox.
            ["jackInTheBox"] = Specs(),
            // W4 P_27 CACTUS: all behaviour data lives in ActorDefinition.Cactus + Shoot.
            ["cactus"] = Specs(),
            // W4 P_28 BLOVER / Z_17 BALLOON: all behaviour data lives in the top-level blocks.
            ["blover"] = Specs(),
            ["coffeeBean"] = Specs(),
            ["garlic"] = Specs(), // W5 M6 marker: WalkerComponent yuckyFace trigger/food rules
            ["umbrella"] = Specs(I("triggeredCountdown"), I("blockRateFps"), I("blockFrames"), S("blockAnimation")),
            ["gargantuar"] = Specs(N("smashTime"), N("throwTime"), N("smashRateFps"), N("smashFrames"), N("throwRateFps"), N("throwFrames"), S("impActorId"), N("impGravity"), I("smashDamage"), I("poleDefaultLevelIndex")),
            ["imp"] = Specs(N("gravity"), N("landRateFps"), N("landFrames")),
            ["marigold"] = Specs(I("initialMinTicks"), I("initialMaxTicks"), I("intervalMinTicks"), I("intervalMaxTicks"), I("endingTicks"), I("goldChancePercent")),
            ["boss"] = Specs(),
            ["catapult"] = Specs(
                I("summonCounter"), I("launchPhaseCounter"), N("fireTime"), N("shootRateFps"),
                I("shootFrames"), N("fireOriginX"), N("fireOriginY"), S("projectile"),
                S("launchAnimation"), S("idleAnimation"), S("walkAnimation"),
                N("walkRateFps"), N("idleRateFps"),
                // v1.0.16 ZombieInitialize 473-488 (1051 line405) initial anim_walk 5.5 /
                // preview anim_idle 8.0; after anim_shoot-&gt;reload anim_walk 6.0 (1620/1641).
                N("initialWalkRateFps"), N("postShotWalkRateFps"), N("previewIdleRateFps"),
                // v1.0.7 CatapultDeath 6541-6560 / UpdateDeath 9277-9286 / TakeBodyDamage 7877-7896.
                I("spikeDeathTicks"), S("spikeDeathCue"), S("spikeTireParticle"), N("spikeTireOffsetX"), N("spikeTireOffsetY"),
                S("spikeBounceAnimation"), N("spikeBounceRateFps"), I("spikeBounceFrames"),
                S("spikeSmokeParticle"), N("spikeSmokeOffsetX"), N("spikeSmokeOffsetY"),
                S("explosionParticle"), N("explosionOffsetX"), N("explosionOffsetY"), S("explosionCue"),
                S("lowHealthSmokeParticle"), N("lowHealthSmokeOffsetX"), N("lowHealthSmokeOffsetY"),
                N("lowHealthShakeAmplitude"), N("dyingShakeStart"), N("dyingShakeEnd")),
            ["balloon"] = Specs(),
            // W4 P_29 SPLIT_PEA / P_30 STARFRUIT / Z_18 DIGGER: all behaviour data lives in the top-level blocks.
            ["splitpea"] = Specs(),
            ["starfruit"] = Specs(),
            ["digger"] = Specs(),
            // W4 P_31 PUMPKIN: all behaviour data lives in ActorDefinition.Pumpkin + PlantRect.
            ["pumpkin"] = Specs(),
            // W4 Z_19 POGO / P_32 MAGNET_SHROOM: all behaviour data lives in the top-level blocks.
            ["pogo"] = Specs(),
            ["magnetShroom"] = Specs(),
            ["goldMagnet"] = Specs(I("maxItems"), I("suckRateFps"), I("suckAnimationFrames"), I("timedEventTicks"),
                N("timedEventProgress"), N("aboutToSuckProgress"),
                I("chargeMinTicks"), I("chargeMaxTicks"), N("idleRateFps"), S("cue"), S("coinCue"), I("suckBlendTicks")),
            ["cobCannon"] = Specs(S("projectileId"), I("armingTicks"), I("reloadTicks"), I("fireCounter"),
                I("chargeFrames"), I("fireFrames"), N("chargeRateFps"), N("fireRateFps"), I("chargeCueTicks"),
                I("launchCueTicks"), N("chargeCueProgress"), N("launchCueProgress"),
                N("originX"), N("originY"), S("chargeCue"), S("launchCue")),
            ["imitater"] = Specs(I("morphCountdownTicks"), S("explodeAnimation"), I("explodeFrames"),
                N("explodeRateFps"), I("timedEventTicks"), N("timedEventProgress")),
            // W4 Z_20 YETI: all behaviour data lives in ActorDefinition.Yeti's top-level block.
            ["yeti"] = Specs(),
        };

    /// <summary>All component types with a declared parameter whitelist (outer comparer is OrdinalIgnoreCase like ActorCatalog.KnownComponentTypes).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, ComponentParameterSpec>> ByType => Rules;

    public static IEnumerable<string> KnownComponentTypes => Rules.Keys;

    public static bool IsKnownComponentType(string? componentType) =>
        !string.IsNullOrWhiteSpace(componentType) && Rules.ContainsKey(componentType);

    /// <summary>Case-sensitive parameter lookup: ComponentDefinition.GetX uses an ordinary dictionary lookup, so casing matters.</summary>
    public static bool TryGetSpec(string componentType, string parameterName, out ComponentParameterSpec spec)
    {
        if (Rules.TryGetValue(componentType, out var parameters) && parameters.TryGetValue(parameterName, out spec!))
            return true;
        spec = null!;
        return false;
    }

    public static bool MatchesKind(JsonElement value, ComponentParameterKind kind)
    {
        switch (kind)
        {
            case ComponentParameterKind.Int:
                return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _);
            case ComponentParameterKind.Number:
                return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number);
            case ComponentParameterKind.String:
                return value.ValueKind == JsonValueKind.String;
            case ComponentParameterKind.Bool:
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
            case ComponentParameterKind.StringList:
                return value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String);
            case ComponentParameterKind.IntList:
                return value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out _));
            case ComponentParameterKind.Object:
                return value.ValueKind == JsonValueKind.Object;
            default:
                return false;
        }
    }

    /// <summary>Validates the component's type, duplicate parameter keys, unknown keys and value shapes. Messages do not carry an actor id.</summary>
    public static IEnumerable<string> Validate(ComponentDefinition? component)
    {
        if (component is null)
        {
            yield return "component must not be null.";
            yield break;
        }

        if (string.IsNullOrWhiteSpace(component.Type) || !Rules.TryGetValue(component.Type, out var parameters))
        {
            yield return $"unknown component type '{component.Type}'.";
            yield break;
        }

        if (component.Parameters is null)
            yield break;

        foreach (var pair in component.Parameters)
        {
            if (!parameters.TryGetValue(pair.Key, out var spec))
            {
                yield return $"component '{component.Type}' has unknown parameter '{pair.Key}'.";
                continue;
            }

            if (!MatchesKind(pair.Value, spec.Kind))
            {
                yield return $"component '{component.Type}' parameter '{pair.Key}' must be {Describe(spec.Kind)}, got {pair.Value.ValueKind}.";
            }
        }
    }

    private static string Describe(ComponentParameterKind kind) => kind switch
    {
        ComponentParameterKind.Int => "a JSON integer",
        ComponentParameterKind.Number => "a finite JSON number",
        ComponentParameterKind.String => "a JSON string",
        ComponentParameterKind.Bool => "a JSON boolean",
        ComponentParameterKind.StringList => "a JSON array of strings",
        ComponentParameterKind.IntList => "a JSON array of integers",
        ComponentParameterKind.Object => "a JSON object",
        _ => kind.ToString(),
    };

    private static ComponentParameterSpec I(string name) => new(name, ComponentParameterKind.Int);
    private static ComponentParameterSpec N(string name) => new(name, ComponentParameterKind.Number);
    private static ComponentParameterSpec S(string name) => new(name, ComponentParameterKind.String);
    private static ComponentParameterSpec B(string name) => new(name, ComponentParameterKind.Bool);
    private static ComponentParameterSpec StringL(string name) => new(name, ComponentParameterKind.StringList);
    private static ComponentParameterSpec IntL(string name) => new(name, ComponentParameterKind.IntList);
    private static ComponentParameterSpec O(string name) => new(name, ComponentParameterKind.Object);
    private static ComponentParameterSpec LegacyBool(string name) => new(name, ComponentParameterKind.Bool, Legacy: true);
    private static ComponentParameterSpec LegacyI(string name) => new(name, ComponentParameterKind.Int, Legacy: true);

    private static IReadOnlyDictionary<string, ComponentParameterSpec> Specs(params ComponentParameterSpec[] specs)
    {
        var map = new Dictionary<string, ComponentParameterSpec>(StringComparer.Ordinal);
        foreach (var spec in specs)
        {
            if (!map.TryAdd(spec.Name, spec))
                throw new InvalidOperationException($"duplicate component parameter '{spec.Name}' in rule table");
        }

        return map;
    }
}
