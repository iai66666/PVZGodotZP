# SPLITSTAR_DIGGER — review1-fix-actors-visible (r151 regression round)

- Timeline: tree-cfd2d76d909797a1 / task=w4-actor-splitstar-digger; base HEAD a5b1f17 (working tree, not committed).
- Scope: only the three actor findings assigned to this task: F-02 Digger IsWalkingBackwards rect mirror, F-04 Starfruit GetZombieRect Y (Altitude/BodyTopOffset), and new FAIL BACK_PEA × Torchwood (unconverted + backwards fireball visual).
- Sources: PvZ-Portable src (D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src), Zombie.cpp 5081-5109 / 8305-8323 / 3961-3995 / 3939-3958 / PogoBreak 1402-1428, Projectile.cpp 1199-1221, Plant.cpp 1378-1403 / 4744-4747.

## F-02 — Digger IsWalkingBackwards mirrors mZombieRect

Source: Zombie::GetZombieRect 8305-8323: if IsWalkingBackwards() then rect.x = mWidth - rect.x - rect.width. IsWalkingBackwards 5081-5109: mMindControlled, or DIGGER RISING(33)/STUNNED(36)/WALKING(37). Digger Melee data mWidth=120, bodyLeft=50, bodyWidth=28 => mirrored left = 120-50-28 = 42 (`mX+42..mX+70`; old `50..78`). The same applies to all ordinary mind-controlled zombies (default 120-36-42 = 42..84).

Single source of truth (no per-caller special-casing):
- `ZombieAttackRules.IsWalkingBackwards(ActorInstance)` delegates to the live-phase `DiggerComponent.IsWalkingBackwards` (mindcontrolled + Digger 33/36/37).
- `ZombieBodySpan.From(ActorInstance)` reads the data/override span then mirrors around `Melee.Width` (120 default) when that predicate is true.
- `ZombieAttackRules.GetWorldBodySpan` now calls `ZombieBodySpan.From(zombie)` (was `From(zombie.Definition)`, the point-blank melee path).
- `ZombieAttackRules.BodyForTarget(ActorTarget, ZombieInstances)` resolves the live actor by Handle for the legacy IActorHost geometric fallbacks (TryGetZombieTargetInAttackSpan / InRange / InAttackRect / NullActorHost copy); if no list/actor exists it keeps the old data-only fallback.
- `SquashTargetRules.IsWalkingBackwards` delegates to the shared helper (the Squash facing OR gate had the old MimdControlled-only copy); `SquashTargetRules.ZombieTargetLeadX` now negates speed with the shared IsWalkingBackwards and zeroes speed with `StarTargetRules.IsNotWalking` too (Digger RISING/PAUSE/RISE_WITHOUT_AXE/STUNNED are ZombieNotWalking, 3961-3995).
- `StarTargetRules.IsWalkingBackwards` delegates to the shared helper; its ZombieTargetLeadX uses the already-mirrored `ZombieBodySpan.From(zombie)` centre.
- `ZombieMeleeRules.HorizontalOverlap` uses the shared predicate for both the attacker attack-rect mirror and the target body mirror.
- All snapshot / target / AoE / cow / mower / magnet / tile callers that already call `ZombieBodySpan.From(ActorInstance)` now receive the mirror automatically:
  ActorSceneBridge.SnapshotActors → MakeActorSnapshot BodyLeft/BodyWidth and SnapshotMatchesCache compare the same From(state) span; TryGetZombieTargetInAttackSpan / InAttackRect / TryGetZombieTargetInRow / TryGetZombieNearPoint; LevelRuntime.Update projectiles (snapshot.Body); LevelRuntime.Mowers (snapshot.BodyLeft); LevelRuntime.Coins (body); World4Magnet.GetZombieRect; World4SplitStar.FindStarFruitTarget + ZombieTargetLeadX; SquashTargetRules; TangleKelpTargetRules; ActorSceneBridge.World3R117 RowAreaDamage; IActorHost.KillAllZombiesInRadiusRequest; ... No mirror was added just to the Starfruit check.
- Actor.X is never modified by the mirror; only the body span.

Core regression (W4SplitStarDiggerR150Tests.Digger_IsWalkingBackwards_MirrorsSharedBodySpan_ForHitsTargetsAndSquashFacing):
- DIGGER 33/36/37: From(zombie) = (42,28), GetWorldBodySpan = (mX+42,mX+70), Squash IsWalkingBackwards true.
- 32/34/35/38/39 and TUNNELING: remain (50,28).
- PEA at X=303 has [288,343]: it overlaps mirrored [342,370] but not unmirrored [350,378].
- Ordinary Z_01 mindcontrolled via ActorSimulation.StartMindControlled => (42,42) width 42 => world 342..384.
- Starfruit P_30 X=40 row0 vs WALKING Digger X=9.5 row0: int mX 9 +42+28 =79 < centerX 80 => target true (old 9+50+28=87 false).
- Squash lead: WALKING center 356 with speed .12 → lead at 100 ticks = 368 (negated); STUNNED → 356 (not-walking).
Real window R151 4:3/16:9: WALKING Digger snapshot BodyLeft=42, BodyWidth=28; a real PEA at X=108 (right edge 148) hits only the mirrored left 142, helmet 100→80, body 270. (Y at row anchor so shadow delta 67 < 90; not a suppressed hit.)

## F-04 — Starfruit target rect includes Altitude and BodyTopOffset

Source Zombie::GetZombieRect 8305-8323: aZombieRect = mZombieRect; Offset(mX, mY + aDrawPos.mBodyY); GetDrawPos general branch mBodyY = -mAltitude (Zombie.cpp 6160-6163 etc); Rect is TRect<int32_t> (SexyAppFramework/misc/Rect.h:36-42,103,128) so integer truncation; PogoBreak 1423 sets mZombieRect=(36,17,42,115), tracked by our ActorInstance.BodyTopOffset (PogoComponent OnSpawn=0, Break=17).
Implementation in StarTargetRules.FindStarFruitTarget:
- body = ZombieBodySpan.From(z) (now mirrored for IsWalkingBackwards).
- rectX = (int)z.X + (int)body.Left; width=(int)body.Width.
- rectY = (int)(z.Definition.Melee?.BodyTop ?? 0f) + (int)(z.Y + z.BodyTopOffset - z.Altitude).
  (static mZombieRect.mY such as Balloon 30) + Offset(mY, mBodyY) in source int arithmetic.
- centerZombieY = rectY + (int)115/2; angle uses that and hitX-derived centerX.
Core regression: P_30 at (120,250) center (160,290), Pogo Z_19 row3 Y=335 X=300 state21 speed0 alt55:
  rectY=335-55=280, centerY=337, dx=197, dy=47, angle 13.4 => false; alt0 control => true (old 27.4 => bug true).
  PogoBreak BodyTopOffset=17: at Y=299 (state0, alt0) rectY=316, centerY=373, dy=83, angle 22.8 => true; BodyTopOffset=0 => angle 18.5 false.
Real window R151: same numbers on real 4-1 actors: plant=(120,250) pogo=(300,335), reach=True withAlt=False control=True.

## BACK_PEA × Torchwood — conversion is by projectile type PEA, not motion/id

Source Plant.cpp 1378-1403 UpdateTorchwood: same row, mProjectileType == PROJECTILE_PEA || PROJECTILE_SNOWPEA, rect overlap>=10, mHitTorchwoodGridX != col → ConvertToFireball/ConvertToPea; no motion test. Plant.cpp 4744-4747: SPLIT_PEA secondary only sets the same PROJECTILE_PEA's mMotionType=MOTION_BACKWARDS; Projectile.cpp 644-647 mPosX -= 3.33. ConvertToFireball 1199-1221: always changes type; if mMotionType==MOTION_BACKWARDS then OverrideScale(-1,1) and aOffsetX += 80 (from -25 to +55). GetDamageFlags: non-fire-resistant splash -> HITS_SHIELD_AND_BODY; fire-resistant falls to BACKWARDS -> BYPASSES_SHIELD.
Implementation:
- `BattleProjectile.IsTorchwoodPeaType` virtual false; `PeaProjectile` override true (covers straight Pea, BackwardsPea, ThreepeaterPea); `SnowPeaProjectile`, `FirePeaProjectile`, `SpikeProjectile` override false. This mirrors source mProjectileType instead of ProjectileId string.
- `LevelRuntime.ApplyTorchwoodConversion`: isSnow = id snowId OR projectile is SnowPeaProjectile; isPea = projectile.IsTorchwoodPeaType. Removed the id-only gate that made BACK_PEA always continue. CanConvertAtTorchwood is true for BackwardsPea (inherited PeaProjectile), false for Fire.
- `BattleProjectile.ConvertTo`: existing branch `Motion == Backwards && definition.Family == Fireball → new BackwardsFirePeaProjectile` now has a live producer; keeps Id/Age/position/velocityX/shadow/RangeFlags, sets HitTorchwoodGridX/fire rate via existing code. The old dead branch is now reachable and regression-tested.
- `BackwardsFirePeaProjectile`: Motion Backwards (X -=3.33 via base AdvanceMotion with negative VelocityX), IsFireball true, FireElapsedTicks increments; DamageFlagsOnHit false => HitsShieldAndBody, true => BypassShield; CanConvertAtTorchwood false, IsTorchwoodPeaType false.
- Visual: `FirePeaProjectile.ReanimOffsetX` = definition.FireReanimOffsetX (-25) + 80 for Motion Backwards = +55; `ReanimMirroredX` true only for Backwards. `LevelScene.World3R118.SyncFirePeaNodes` positions the REANIM_FIRE_PEA player at X+ReanimOffsetX, Y+offsetY and sets `player.Scale=(-1,1)` for backwards (Vector2.One otherwise); `ResolveDraw` uses ReanimOffsetX too. Normal straight fireball stays at -25, no mirror (existing probes/tests).
Core regression: class-type predicate values; ConvertTo returns BackwardsFirePeaProjectile (FIRE_PEA dmg40 motion Backwards HitTorchwoodGridX 2 FireAnimRate63.5 offset55 mirrored true, flags non-resistant HitsShieldAndBody / resistant BypassShield, AdvanceMotion X-3.33 increments Age/Fire ticks, ResolveDraw X+55); straight PEA still converts to normal FirePeaProjectile offset-25; SNOW->PEA branch still returns non-SnowPeaProjectile PEA.
Real window R151 (4-1 fog, row1, real LevelScene/LevelRuntime/ActorSceneBridge):
- P_29 x=360 + Torchwoods x=280 (left) & x=520 (right), Z_01 front x=640/back x=40, AttackCooldown=1; real projectiles.
- Back: live conversion to BackwardsFirePeaProjectile at tick 846, ProjectileId FIRE_PEA, Damage40, VelocityX -3.33, HitTorchwoodGridX = BoardGeometry.PixelToGridX(280) = 3, FireAnimRate 50..80, hp of back zombie still 270 at conversion.
- Front control: normal FirePeaProjectile at tick 881, Motion Straight, offset -25, no mirror, distinct Id; front conversion later than back.
- Live visual node `FirePeaProjectile_{id}`: FirePea reanim anim_all, 3 drawn parts, Position = (265.3903,155.7) = expected (X+55,Y-25) = (265.39,155.7), Scale=(-1,1); screenshot splitpea_backwards_fireball.png. (Old gate produced Unconverted BACK_PEA, so back/front visual branch was dead.)

## Verification (this round, working tree at base a5b1f17 + concurrent other-agent edits)

| Check | Result | Log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | 本会话 (中间曾因其他 agent 正在编辑 R159 探针短暂缺符号，等其完成后重跑 0 error) |
| Core full `dotnet test tests/PVZGodotZP.Core.Tests` | **1811 passed / 0 failed** | 本会话; W4SplitStarDiggerR150Tests 17/17 (14 old + 3 new facts) |
| R151 probe 4:3 800x600 (real Windows) | **39 PASS / 0 FAIL**, exit0 | D:/all/项目/DSH工作区/work/r151-probe-43.log; screenshots work/w4-research/r151-splitstar-digger-probe/r151_43_*.png |
| R151 probe 16:9 1280x720 visible1066x600 | **39 PASS / 0 FAIL**, exit0 | .../work/r151-probe-169.log; screenshots .../r151_169_*.png |
| dual-window DIGEST | identical: tick=881 spX=200 spMuzzle=61.6 frontHealth=0 backHealth=0 starX=280 diggerX=100 diggerState=37 | both logs; digest changed from old tick817 because this round adds PEA boundary + Torchwood stages and cleans old zombies |
| godot --headless --validate-data | exit0: LEVELS OK levels=50 plants=49 zombies=33 projectiles=8 crossIssues=0 | .../work/r151-validate-data.log |
| CoordinateGate.ps1 | exit0 PASS, 185 files | .../work/r151-coordinate-gate.log |
| LevelIdGate.ps1 | exit0 PASS, 166 files | .../work/r151-levelid-gate.log |
| 1-1 selftest headless | exit0, passes=239 failures=0 | .../work/r151-selftest.log |

Note: full Core count includes other agents' concurrent changes/tests in the shared working tree (base a5b1f17 had 1806 total before my new 3 facts). This task's class: 17/17. No commit.

## Files changed by this task in this round
- src/Actors/ZombieAttackRules.cs, src/Actors/SquashTargetRules.cs, src/Actors/World4SplitStar.cs, src/Actors/NightPlantComponents.cs, src/Actors/IActorHost.cs (mirror/lead/aux)
- src/Actors/BattleProjectiles.cs, src/Actors/FirePeaProjectile.cs, src/Level/LevelRuntime.World3R118.cs, src/Level/LevelScene.World3R118.cs (Torchwood/backwards fireball visual)
- src/Dev/R151SplitStarDiggerProbe.cs (39 checks both windows)
- tests/PVZGodotZP.Core.Tests/W4SplitStarDiggerR150Tests.cs (17 facts; 3 new regression facts in this round)
- docs/SPLITSTAR_DIGGER_REVIEW_FIX_R151.md (this file), appended review-fix section to docs/SPLITSTAR_DIGGER_R141.md + work/w4-research/cards/SPLITSTAR_DIGGER.md.
- Not touched: 4-4/4-6 JSON/Store/Taco/reward; other agents' Fog/Stormy/ReanimPlayer/AudioDirector changes; no commit.
- Round6 (r152) note: the earlier DiggerTunnel attached dust residual is FIXED — see docs/DIGGER_TUNNEL_PARTICLE_R152.md; remaining honest Digger residuals are listed there §4.
