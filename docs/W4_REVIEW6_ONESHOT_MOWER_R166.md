# Round13 — independent review6 R6-V1/R6-01/R6-02/R6-D1 fixes (r166)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 85c6e5a; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW6_VISUAL_R141.md (R6-V1), MECHANISM (R6-01/R6-02), DATA (R6-D1).
- Source: PvZ-Portable Zombie.cpp 8586-8617 (MowDown Puff table), 3493-3505/3514-3530/3885-3909/7546-7616/7673-7700 (DropHead/Arm/Helm/Shield guards), 8603-8613 (Puff/cloud/Drop*/DieWithLoot order), LawnMower.cpp 204-235 (mDead/Boss/row/MOWERED/TangleKelp/EffectedByDamage(127)/Balloon overlap), 8088-8105 (EffectedByDamage mincontrolled exclusion); port Actor.cs SpawnOneShotReanim and ReanimPlayer.Configure/TryPlay/PlayFrameRange.

## R6-V1 — OneShotReanimEffect actually binds its definition and draws

- src/Presentation/Reanim/OneShotReanimEffect.cs Configure:
  - Named animation: validates def.FindAnimation, then calls `player.Configure(def, anim.Name, loop, 1f)` before scheduling (previous code called TryPlay with _definition==null → every call false and node QueueFree).
  - Empty animation (Digger_rising_dirt, Zombie_surprise): calls `player.ConfigureFrameRange(def, "full", 0, _frameCount-1, loop, 1f)` (previous PlayFrameRange returned false with null _definition).
- True-window R164 probe (real LevelScene 1-1 Battle, both windows) now checks actual nodes, not only event counts:
  - Mower Puff event creates OneShotReanim_Puff_*: child count1, child ReanimPlayer Definition.Name=Puff, CurrentAnimation=anim_puff, Visible, LastDrawnPartCount=1, cursor 0→0.36 after 3 ticks (both windows).
  - Direct Actor.OnActorEvent (same public path as bridge dispatch) for Digger_rising_dirt||24|0 and Zombie_surprise||12|0 creates OneShotReanim_Digger_rising_dirt_* / OneShotReanim_Zombie_surprise_*: child count1, ReanimDefinition bound, animation "full" (source full timeline, animations map empty), Visible, LastDrawnPartCount=1, cursor advances 0→0.72 (dirt, 3 ticks at 24fps) / 0→1.44 (surprise, 12 ticks at 12fps; frame1 is first visible source frame). No "not found in '<none>'" warnings remain in probe logs.
- Probe R6-V1 direct event is on a real ZombieActor; Mower Puff comes through the actual bridge event path.

## R6-01 — full MowDown Puff predicate for alive special zombies

- New pure `CombatEligibility.IsMowDownPuff(isAlive, puffType, graveRising, inPool, flying, isBobsledWithSled, phase)`: !IsAlive OR data type Puff OR GraveRising OR InPool OR Flying OR IsBobsledTeamWithSled OR Phase Vaulting/EnteringPool/BalloonPopping/Dying. `ActorInstance.IsMowDownPuffType` = Digger/Yeti/DolphinRider + legacy GARGANTUAR/REDEYE_GARGANTUAR/BUNGEE_ZOMBIE/IMP; `IsBossZombie` added (MowDown skips boss).
- ActorSnapshot new fields (and cache compare): GraveRising, InPool, IsTangleKelpTarget, MowDownPuffType, IsBoss. MakeActorSnapshot passes state values; IsMowDownPuff property delegates to pure predicate.
- LevelRuntime.Mowers.MowZombie puff branch now selects `snapshot.IsMowDownPuff` instead of only !snapshot.IsAlive. Alive Digger/Yeti/Dolphin/Flying/sled/InPool/Vault/grave/etc. now emit Puff + mower_cloud + Drop* + immediate DieWithLoot (no 51-tick LawnMowered squash / Mower damage).
- True-window R164 probe: alive Z_18 Digger (Tunneling) hit by running mower → RemoveRequested, Phase Dead, ImmediateBodyRemoval, !MowerSquashStarted, kills+1, HeadDropped false→true, ArmDropped false→true, HelmetHealth/Type 4→0/0, Puff node exists.
- Core: R6_01_MowDownPuffPredicate_CoversAliveSpecialTypesAndPhases covers plain alive false, each phase, grave/inPool/flying/sled/!alive and catalog Z_18/Z_20/Z_15 type flags.

## R6-02 — mower target gates: EffectedByDamage(127) + !IsTangleKelpTarget

- ActorSnapshot new IsTangleKelpTarget (state.IsTangleKelpTarget => TangleKelpGrabberHandle!=0 || TangleKelpDraggedUnder) and IsBoss.
- LevelRuntime.Mowers.MowerOverlapsZombie now skips: non-zombie, Phase Dead, IsBoss, MowerSquashStarted, wrong row, IsTangleKelpTarget, and !zombie.EffectedByDamage(DamageRangeFlags.All /*127*/). MindControlled targets are rejected by CombatEligibility (127 lacks OnlyMindControlled bit); TangleKelp targets are rejected explicitly.
- Core: R6_02_MowerRangeGate_ExcludesMindControlled_AndTangleKelpIsMarked.
- True-window R164 Scene D (fresh 1-1 row2 mower Idle): Z_01 at x=-30 in overlap, StartMindControlled true → 12 steps, mower stays Idle, kills0, zombie alive/not removed. Then remove MC via DieWithLoot, spawn Z_01 x=-30 same active row with TangleKelpGrabberHandle=424242 + TangleKelpDraggedUnder=true (AiEnabled=false) → 6 steps, mower stays Idle/kills0, target alive/not removed both windows.
- Note probe check titles mention old row1/row0 from pre-run draft but they use the actual active mowerRow (2); detail shows mower=Idle/kills=0.

## R6-D1 — DropHead(0)/DropArm(0)/DropHelm(0)/DropShield(0) and PARTICLE_MOWER_CLOUD

- ActorInstance new guarded methods:
  - CanLoseBodyPartsForDrop (DamageStates exists, !Flying, !IsBobsledTeamWithSled, not zamboni/catapult/bungee/gargantuar/redeye/boss).
  - DropHeadForMowDownPuff: sets HeadDropped + HeadDropPending + HeadDropParticleRequested + flag-drop trigger (if companion).
  - DropArmForMowDownPuff: blocks DOOR/NEWSPAPER attached shields (ArmorFoley.BlocksArmDrop), Snorkel IntoPool, DolphinRider phases, Newspaper reading; otherwise sets ArmDropped + pending + particle requested.
  - DropHelmForMowDownPuff / DropShieldForMowDownPuff: clear HelmetHealth/Type or ShieldHealth/Type and unsuppress drop particle so ApplyArmorAppearance detects depletion.
- ActorSimulation.ApplyMowDownPuffDropParts: non-pool rows only (host.IsWaterRow false) runs Head→Arm→Helm→Shield in source order, reports HeadDropped/ArmDropped events and DamageStates.SoundCue limb-pop, PogoBreak for pogo; returns any. IActorCombatBridge new default ApplyMowDownPuffDropParts(int) implemented by ActorSceneBridge: applies flags/events on live Actor then SyncVisualFrame BEFORE KillActorWithLoot, so head/arm limb particles and armor depleted particles are created while body tracks are still alive; they outlive same-tick ImmediateBodyRemoval. MowZombie calls it before KillActorWithLoot for every MowDown puff target.
- MowZombie emits `Particle` ActorEvent text `mower_cloud` at (X+110,Y,z=row*10+1) after Puff OneShot (source 8603-8605 order).
- particles.json data: imported decoded local research `asset-pipeline/out/particles/MowerCloud.json` (from EN `MowerCloud.xml.compiled`, entrySha256 preserved) verbatim emitters as system `mower_cloud` (2 emitters PowieSmallClouds/PowieBigClouds, IMAGE_EXPLOSIONCLOUD; texture already exists at startup_slice/images/particles/ExplosionCloud.png). Top-level source provenance appended. Now 40 systems.
- True window: mower puff creates visible ParticleEffect_mower_cloud_* node named mower_cloud, DrawnItemCount=9 after Frames2; dying arm drop HeadDropped kept true, ArmDropped false→true + ArmDropped event; burning puff ArmDropped false→true; alive Digger drops head/arm/helmet as above. Puff node actual child/draw/cursor asserted (R6-V1).
- Core: R6_D1_MowDownPuffDrops_LethalHeadDroppedAddsArmDropBeforeDieWithLoot, R6_D1_MowDownPuffDrops_AliveHelmetAndShieldClearWithArmGuard (Z_02 cone helmet0/type0; Z_07 screen-door DropArm blocked before DropShield so ArmDropped false, Shield0/type0; ParticleCatalog.TryGet("mower_cloud") true).

## Verification (Round13, current tree)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1856 passed / 0 failed** (W4Burn class now 15 facts) | this session |
| R164 burn review probe 4:3 800x600 | **41 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 1280x720(visible1066x600) | **41 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r166-validate-data.log |
| CoordinateGate | exit0 PASS 188 files scanned | work/r166-coordinate-gate.log |
| LevelIdGate | exit0 PASS 169 files scanned | work/r166-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r166-selftest.log |

## Remaining honest residuals

- Source MowDown 8570-8584 Catapult/Zamboni special explosion branches remain outside this round's Puff table (not newly flagged R6 items); their mower behavior is not asserted.
- Newspaper DropShield's MADDENING subphase is not separately entered because the same-tick DieWithLoot removes the actor; shield depletion state/particle path is implemented via ArmorAppearance.
- R164 probe's direct dirt/surprise checks use public Actor.OnActorEvent on the real ZombieActor (same bridge dispatch path as actual Digger events); the full R151 60-check prose was not rerun this round. Full Core includes existing Digger/Yeti suites.
- Prior residuals remain: Digger aRenderOffset=7 compression; normal-death sound stop timing nuance; some Probe/other-agent scope outside our task untouched.


## Round16 r167 supersedes the R7 residuals listed above

Catapult/Zamboni MowDown explosion specials are now implemented (catapult_explosion decoded system imported; Z_13/Z_23 true-window tests pass). OneShot frame-position mapping fixed to source PLAY_ONCE formula (R7-V1); mower READY head/Bungee + Balloon>20 gates and newspaper rip/surprise fixed (R7-01/R7-02/R7-D1). Details docs/W4_REVIEW7_ONESHOT_MOWER_R167.md.
