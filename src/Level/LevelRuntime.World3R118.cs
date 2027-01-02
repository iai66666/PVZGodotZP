using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>r116 3-8: one transient PROJECTILE_FIREBALL impact REANIM_JALAPENO_FIRE
/// (Projectile.cpp 874-884: at mPos+(38,-20), renderOrder+1, mAnimTime=.25, mAnimRate=24,
/// OverrideScale(.7,.4)).  Presentation-only; stepped on the 100 Hz battle clock.</summary>
public sealed class FireImpactEffect
{
    public int Serial;
    public float X;
    public float Y;
    public int ZIndex;
    public string Reanim = "JalapenoFire";
    /// <summary>r118 residual-b B-06: source Reanimation::mAnimTime (starts at definition .25 and
    /// advances .01*mAnimRate/mFrameCount per 100 Hz EffectSystem update; PLAY_ONCE dies at 1.0).</summary>
    public float AnimTime;
    /// <summary>Reanimation::mFrameCount = definition timelineFrames (13 for JalapenoFire).</summary>
    public int FrameCount = 13;
    public float RateFps = 24f;
    /// <summary>v1.0.16 1051 BossDestroyFireball 10071: REANIM_PLAY_ONCE_FULL_LAST_FRAME uses
    /// mAnimTime*mFrameCount in GetFrameTime (not mFrameCount-1).</summary>
    public bool FullLastFrame;
    public float ScaleX = 0.7f;
    public float ScaleY = 0.4f;
    public int AgeTicks;
    public int LastAgeTicks = -1;
}

public sealed partial class LevelRuntime
{
    private readonly List<FireImpactEffect> _fireImpacts = new();
    private int _nextFireImpactSerial;
    public IReadOnlyList<FireImpactEffect> FireImpacts => _fireImpacts;

    /// <summary>
    /// r116 3-8 P_23 TORCHWOOD / Plant::UpdateTorchwood (Plant.cpp 1378-1403).  Called from
    /// TorchwoodComponent.Tick during Bridge.Tick, i.e. the plant's update precedes the
    /// projectile loop in the same 100 Hz tick, exactly like Board::UpdateGameObjects
    /// (plants -> zombies -> projectiles, Board.cpp 4981-5002).
    ///   aAttackRect = GetPlantAttackRect(WEAPON_PRIMARY): mX+50, mY, 30, mHeight=80.
    ///   for each live projectile in board order: same row, type PEA or SNOW_PEA,
    ///   GetRectOverlap(aAttackRect, projectileRect) >= 10, mHitTorchwoodGridX != mPlantCol ->
    ///     PEA      -> ConvertToFireball(mPlantCol)
    ///     SNOW_PEA -> ConvertToPea(mPlantCol)
    /// ConvertToFireball rolls the attached REANIM_FIRE_PEA mAnimRate RandRangeFloat(50,80).
    /// No actor id, legacy id or level id is inspected.
    /// </summary>
    public void ApplyTorchwoodConversion(ActorInstance source)
    {
        if (source is null || !source.IsAlive || Bridge is not IActorCombatBridge combat)
            return;
        var component = source.Definition.FindComponent("torchwood");
        if (component is null)
            return;
        var column = BoardGeometry.PixelToGridX((int)MathF.Truncate(source.X));
        var x = MathF.Truncate(source.X);
        var attackLeft = x + component.GetFloat("attackOffsetX", 50f);
        var attackRight = attackLeft + component.GetFloat("attackWidth", 30f);
        var peaId = component.GetString("peaProjectile", "PEA");
        var snowId = component.GetString("snowPeaProjectile", "SNOW_PEA");
        var fireId = component.GetString("fireProjectile", "FIRE_PEA");
        var convertCue = component.GetString("convertCue", "firepea");
        var snowCue = component.GetString("snowConvertCue", "throw");
        for (var i = 0; i < _projectiles.Count; i++)
        {
            var projectile = _projectiles[i];
            if (projectile.Dead || projectile.Row != source.Row || !projectile.CanConvertAtTorchwood)
                continue;
            if (projectile.HitTorchwoodGridX == column)
                continue;
            // Plant.cpp 1386-1400 matches mProjectileType PEA/SNOW_PEA, NEVER the motion.
            // BACK_PEA is the same PROJECTILE_PEA body with Motion Backwards (Plant.cpp 4744-4747)
            // and a different data id; id-only matching left it unconverted and made the
            // BackwardsFirePea branch dead. Snow keeps its id/type; every other non-fire
            // PeaProjectile is the source PEA type (Includes BackwardsPea + Threepeater).
            var isSnow = string.Equals(projectile.ProjectileId, snowId, StringComparison.OrdinalIgnoreCase) ||
                         projectile is SnowPeaProjectile;
            var isPea = projectile.IsTorchwoodPeaType;
            if (!isSnow && !isPea)
                continue;
            // Projectile::GetProjectileRect() for PEA/SNOW_PEA: (mX-15, mY, 55, 40).
            var projectileLeft = projectile.X - projectile.CollisionLeftExtend;
            var projectileRight = projectile.X + projectile.CollisionRightExtend;
            var overlap = MathF.Min(attackRight, projectileRight) - MathF.Max(attackLeft, projectileLeft);
            if (overlap < 10f)
                continue;
            if (isSnow)
            {
                if (!combat.TryGetProjectileDefinition(peaId, out var peaDefinition))
                    continue;
                // R89 REVIEW26-MECH-01: source Projectile::ConvertToPea first calls
                // AttachmentDie(mAttachmentID) where AttachmentDie(PARTICLE) calls
                // ParticleSystemDie — immediate no-fade death of the SNOWPEA_TRAIL before
                // the projectile switches to plain PEA on the SAME numeric Id.
                KillProjectileTrail(projectile.Id);
                _projectiles[i] = projectile.ConvertTo(peaDefinition, column);
                if (snowCue.Length > 0)
                    Audio.PlayCue(snowCue);
            }
            else
            {
                if (!combat.TryGetProjectileDefinition(fireId, out var fireDefinition))
                    continue;
                if (convertCue.Length > 0)
                    Audio.PlayCue(convertCue);
                var range = Math.Max(0f, fireDefinition.FireReanimRateMax - fireDefinition.FireReanimRateMin);
                var rate = fireDefinition.FireReanimRateMin + (range > 0f ? (float)_rng.NextFloatRange(range) : 0f);
                _projectiles[i] = projectile.ConvertTo(fireDefinition, column, rate);
            }
        }
    }

    /// <summary>
    /// Projectile::PeaAboutToHitTorchwood (Projectile.cpp 198-224), consulted by
    /// FindCollisionTarget 228-229 for every moving straight PEA/SNOW_PEA after its motion step:
    ///   MOTION_STRAIGHT and type PEA/SNOW_PEA only; for any live torchwood in the row with
    ///   mHitTorchwoodGridX != plantCol: projectileRect shifted 40px right;
    ///   GetRectOverlap(torchwoodAttackRect, shiftedRect) > 10 (strict) -> skip zombie collision
    ///   this tick (the "torchwood clip" trick).
    /// </summary>
    private static bool PeaAboutToHitTorchwood(IActorCombatBridge combat, BattleProjectile projectile)
    {
        // r143: this helper is ONLY Projectile::PeaAboutToHitTorchwood's collision skip. It is
        // gated on MOTION_STRAIGHT; Plant::UpdateTorchwood's actual conversion has no motion gate
        // and now allows Threepeater's off-row pea (see ApplyTorchwoodConversion).
        if (projectile.Motion != ProjectileMotionKind.Straight || projectile.IsFireball ||
            !projectile.CanConvertAtTorchwood)
            return false;
        var zones = combat.TorchwoodZones();
        for (var i = 0; i < zones.Count; i++)
        {
            var zone = zones[i];
            if (zone.Row != projectile.Row || projectile.HitTorchwoodGridX == zone.Column)
                continue;
            if (!string.Equals(projectile.ProjectileId, zone.PeaProjectileId, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(projectile.ProjectileId, zone.SnowPeaProjectileId, StringComparison.OrdinalIgnoreCase))
                continue;
            var left = projectile.X - projectile.CollisionLeftExtend + 40f;
            var right = projectile.X + projectile.CollisionRightExtend + 40f;
            if (MathF.Min(zone.AttackRight, right) - MathF.Max(zone.AttackLeft, left) > 10f)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Projectile::DoImpact for PROJECTILE_FIREBALL (Projectile.cpp 825-940):
    ///   PlayImpactSound 794-799: FOLEY_IGNITE when IsSplashDamage(theZombie) (always for a
    ///     fireball; no helm/splat cue).
    ///   831-834: direct target RemoveColdEffects() (chilled + ice trap cleared).
    ///   DoSplashDamage 462-509: every living same-row zombie (row deviation == 0 for FIREBALL,
    ///     447-453) passing EffectedByDamage(mDamageRangeFlags) whose rect overlaps the fireball
    ///     rect widened to 100px (GetRectOverlap >= 0) is hit: the direct target takes 40,
    ///     every other target 13 = 40/3; if 13 * splashedOthers > 40 the splash is reduced to
    ///     max(1, 40*40/(13*others*3)) (integer arithmetic).  GetDamageFlags 403-426:
    ///     HITS_SHIELD_AND_BODY (2) for every splash target.  No freeze, no burn flag.
    ///   874-884: REANIM_JALAPENO_FIRE at (mPosX+38,mPosY-20), animTime .25, rate 24, scale .7,.4.
    /// </summary>
    private void ApplyFireballImpact(IActorCombatBridge combat, FirePeaProjectile projectile, ActorSnapshot? hit)
    {
        var definition = projectile.Definition;
        // Projectile.cpp 392-401/403-426/428-460/825-842: a fire-resistant direct target
        // makes IsSplashDamage(FIREBALL) false. DoImpact then takes the NON-splash branch:
        // no ignite cue, no RemoveColdEffects, no DoSplashDamage (so nearby zombies are not
        // splashed either), direct TakeDamage(40) with GetDamageFlags=0.
        var directResistant = hit is { FireResistant: true };
        if (!directResistant)
        {
            // v1.3.0 Projectile::PlayImpactSound 779-784: a splash FIREBALL emits FOLEY_IGNITE
            // only (helmet + splat suppressed); definition.ImpactCue is "ignite". The shared
            // ArmorFoley truth table is the single rule used by the selftest.
            var splashCues = new List<string>(2);
            ArmorFoley.AppendProjectileImpactCues(splashCues, hit?.HelmetType ?? 0, projectile.ProjectileId, fireResistant: false);
            foreach (var splashCue in splashCues)
                Audio.PlayCue(splashCue);
            if (hit is { } direct && definition.ClearColdOnHit)
                combat.RemoveColdEffectsFromActor(direct.Handle);

            var targets = new List<ActorSnapshot>();
            var others = 0;
            var snapshots = combat.SnapshotActors();
            for (var i = 0; i < snapshots.Count; i++)
            {
                var zombie = snapshots[i];
                // R162 B09 (lead P1): Projectile::IsZombieHitBySplash 428-460 computes the row
                // deviation first and forces it to 0 for ZOMBIE_BOSS (443-446) BEFORE the
                // FIREBALL branch `if (aRowDeviation != 0) return false` (447-453). A fireball's
                // direct/splash list therefore accepts the BOSS from any row; normal zombies
                // must still be exactly same-row. Shared plant-side predicate (one rule).
                if (!zombie.IsZombie || !zombie.IsAlive ||
                    !ZombieAttackRules.TargetRowMatches(zombie.Row, zombie.IsBoss, projectile.Row))
                    continue;
                // IsZombieHitBySplash 438-441: fire-resistant candidates never enter the
                // splash list; the direct target was already classified above.
                if (zombie.FireResistant)
                    continue;
                if (!zombie.EffectedByDamage(projectile.RangeFlags))
                    continue;
                // GetProjectileRect() for FIREBALL = (X, Y, 30, 40); IsZombieHitBySplash widens to 100.
                var left = projectile.X;
                var right = projectile.X + (definition.SplashRadiusX > 0f ? definition.SplashRadiusX : 100f);
                var zombieLeft = zombie.X + zombie.Body.Left;
                var zombieRight = zombieLeft + zombie.Body.Width;
                if (MathF.Min(right, zombieRight) - MathF.Max(left, zombieLeft) < 0f)
                    continue;
                targets.Add(zombie);
                if (hit is { } h && zombie.Handle == h.Handle)
                    continue;
                // Projectile::DoSplashDamage 466-475: aZombiesGetSplashed counts every hit
                // candidate except the direct target. For DoImpact(nullptr) (the fireball's
                // CheckForHighGround / ground impact) there is no direct target, so every
                // candidate counts toward the 40-damage cap (13*n > 40 -> reduced).
                others++;
            }

            var directDamage = projectile.Damage;
            var splashDamage = FirePeaProjectile.ComputeSplashDamage(directDamage, definition.SplashDamage,
                definition.MaxSplashDamage, others);
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                var damage = hit is { } main && target.Handle == main.Handle ? directDamage : splashDamage;
                combat.ApplyDamageToActor(target.Handle, damage, DamageKind.Normal, projectile.DamageFlagsOnHit(target.FireResistant));
            }
        }
        else if (hit is { } directTarget)
        {
            // PlayImpactSound 791-807: a fire-resistant target makes IsSplashDamage false, so
            // ignite is skipped; the ordinary helmet/splat cue rows run (PAIL shield_hit only,
            // CONE/DIGGER/FOOTBALL plastic+splat, otherwise splat).
            var impactCues = new List<string>(2);
            ArmorFoley.AppendProjectileImpactCues(impactCues, directTarget.HelmetType, projectile.ProjectileId, fireResistant: true);
            foreach (var impactCue in impactCues)
                Audio.PlayCue(impactCue);
            combat.ApplyDamageToActor(directTarget.Handle, projectile.Damage, DamageKind.Normal,
                projectile.DamageFlagsOnHit(true));
        }

        if (definition.ImpactReanim.Length > 0)
        {
            _fireImpacts.Add(new FireImpactEffect
            {
                Serial = ++_nextFireImpactSerial,
                X = projectile.X + definition.ImpactReanimOffsetX,
                Y = projectile.Y + definition.ImpactReanimOffsetY,
                ZIndex = RowBandZ.HighestEffect(projectile.Row),
                Reanim = definition.ImpactReanim,
                RateFps = definition.ImpactReanimRateFps > 0f ? definition.ImpactReanimRateFps : 24f,
                ScaleX = definition.ImpactReanimScaleX,
                ScaleY = definition.ImpactReanimScaleY,
                AnimTime = definition.ImpactReanimTime,
                FrameCount = definition.ImpactReanimFrames > 0 ? definition.ImpactReanimFrames : 13,
                AgeTicks = 0,
            });
            // Projectile::Update runs inside Board::UpdateGameObjects; mApp->EffectSystem->Update()
            // (Board::Update 5760) runs the same tick right after it, so the freshly added
            // Reanimation gets its first Update NOW: mAnimTime=.25 -> .25+.01*24/13=0.2684615.
            StepFireImpact(_fireImpacts[^1]);
        }
    }

    private static void StepFireImpact(FireImpactEffect effect)
    {
        effect.AgeTicks++;
        effect.AnimTime += 0.01f * effect.RateFps / Math.Max(1, effect.FrameCount);
    }

    /// <summary>Reanimation::Update (Reanimator.cpp 427-456): REANIM_PLAY_ONCE sets mDead at
    /// mAnimTime >= 1.0. GetFrameTime (908-928) maps a non-FULL loop type over mFrameCount-1
    /// intervals. The visible lifetime is therefore ceil((1-.25)/(0.01*24/13)) = 41 Updates
    /// starting with the spawn-tick update; the last drawn AnimTime is .9884615 (k=40).</summary>
    private void AdvanceFireImpacts()
    {
        for (var i = _fireImpacts.Count - 1; i >= 0; i--)
        {
            var effect = _fireImpacts[i];
            StepFireImpact(effect);
            if (effect.AnimTime >= 1f)
                _fireImpacts.RemoveAt(i);
        }
    }

    private void ClearFireImpacts() => _fireImpacts.Clear();

    /// <summary>1051 Zombie::BossDestroyFireball 10058-10079 (called by Plant::IceZombies
    /// after the HitIceTrap loop): six REANIM_JALAPENO_FIRE explosions on a radius-60 ring around
    /// (ballOverlayX+80, ballOverlayY+40), z=400000 TOP, mAnimTime=.2, PLAY_ONCE_FULL_LAST_FRAME,
    /// mAnimRate=RandRangeFloat(20,25) each in i=0..5 order. The destroyed reanim/trail cleanup
    /// is performed by the bridge at its original place after these six RNG draws.</summary>
    public int SpawnBossFireMeltExplosions(float fireballX, int fireRow)
    {
        if (fireRow < 0 || fireRow >= Plan.Rows) return 0;
        var overlayY = BoardGeometry.GetPosYBasedOnRow(fireballX + 75f, fireRow, Plan.Terrain) - 90f;
        var centerX = fireballX + 80f;
        var centerY = overlayY + 40f;
        for (var i = 0; i < 6; i++)
        {
            var angle = 2f * MathF.PI * i / 6f + MathF.PI / 2f;
            var rate = 20f + (float)_rng.NextFloatRange(5f);
            _fireImpacts.Add(new FireImpactEffect
            {
                Serial = ++_nextFireImpactSerial,
                X = centerX + 60f * MathF.Sin(angle),
                Y = centerY + 60f * MathF.Cos(angle),
                ZIndex = LevelLayerZ.TopParticleLocal,
                Reanim = "JalapenoFire",
                RateFps = rate,
                ScaleX = 1f,
                ScaleY = 1f,
                AnimTime = 0.2f,
                FullLastFrame = true,
                FrameCount = 13,
                AgeTicks = 0,
            });
        }
        return 6;
    }

}
