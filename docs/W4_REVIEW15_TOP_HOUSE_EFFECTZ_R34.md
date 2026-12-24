# Round34 — review15 TOP / Intro / house / zombie-effect layer restoration (r34)

- Timeline/task w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 70b50c8; working tree only, no commit.
- Inputs: INDEPENDENT_REVIEW15_VISUAL/MECHANISM/DATA (§R15-D01..D05, M03/M04, V01/V02).

## TOP particles (R15-D01/D02/D04/M04 a-d)

- LevelLayerZ adds TopParticle = CursorPreview =591 effective (above HighestBoardZ590, below TopUi592, Fog shares 591 by tree order) and TopParticleLocal = TopParticle - EntityRoot =586 for children of EntityRoot/EntityLayer.
- LevelScene PlantingParticles / PoolPlantingParticles / ProjectileTrailParticles now Z=TopParticleLocal586 under EntityRoot → effective591 (was45/50). ScaryPotterMalletLayer under EntityLayer → same586/effective591. SodRollLayer / SodParticles are root-level children → Z=TopParticle591 (was30/31); particles added after roll layer preserve top+1 order by tree.
- Actor.ParticleCanvasZ: source absolute z >= ZOrder.UiBottom(100000) and legacy stride10 TOP sentinels 44/45 now return LevelLayerZ.TopParticle591 (was64). All three spawn paths (Actor OneShotReanim, Actor ParticleEffect, PlantZombieActors SpawnParticleEffect) set ZAsRelative=false for top nodes, so they are truly viewport/root-level at effective591 without inheriting EntityRoot +5 or a higher parent offset. Row-relative z stays local relative.
- actors.json top data migrated by source layer (not blindly same value): P03/P05/P16/P21 detonationParticleZIndex, P09/P14 shoot.fireParticleZIndex, P15 blastParticleZIndex, P16 doom detonation all 45→400000 (source RENDER_LAYER_TOP: POWIE/DOOM/ICE_TRAP/muzzle); P26 stays source500001 FOG+1; P11 cloudParticleZIndex45→307000 source RENDER_LAYER_PARTICLE and RowAreaAttackComponent now emits RowBandZ.Particle(actor.Row)=70 band; P04/P24 chewFeedback particleZIndex44→305000 source PROJECTILE row and PlantZombieActors now emits RowBandZ.Projectile(State.Row)=50 band. Defaults/other old45 consumers route through ParticleCanvasZ top if still present; Fume/chew do not pass raw layer numbers as top.
- R164 Scene M true-window both windows: static TOP layers eff591 each; PCZ(400000/500001/45)=591; real P_03 CherryBomb Powie node rel591 eff591 ZAsRelative=false above row2 P_01 ctrl205 (guard101).

## Intro10 (R15-D01/M04(e))

- Intro10 _projectileLayer ZIndex 44→RowBandZ.Projectile(5)=550 under EntityRoot → effective555: above measured max shooter Actor305 and max diorama actor515, below overlay foreground. Row0-5 actor/row layout itself remains RowBandZ.
- StartupIntroOverlay new RaiseForegroundAbove(minZ): shifts only existing foreground children (logoDarken90/logo100/sodRoll120/flash200/fade210, all >=90) by the same delta, preserving relative order. Overlay board background (_Draw at Z0) stays behind diorama actors. Intro10 calls it after AddChild(Initialize) with LevelLayerZ.HighestBoardZ+1=591: measured foreground min591, 5 children.
- Intro10 selftest now creates the real overlay before RunSelfTest and, after LoadIntroBoard, reads real synced plant/zombie Actor.Z nodes (no old maxGridY*10 formula): measured maxShooterActorEff=305, maxDioramaActorEff=515, projectileEff555, overlayForegroundMin591. New z check PASSES. Intro10 selftest final 31 pass /1 fail — only pre-existing live pea ground shadow projectiles=0 shadowItems=0 (review15 confirms same on base; unrelated). No visible-window Intro10 screenshot/probe was newly captured in this round; this is selftest measured z only.

## House / door (R15-V02/M04 d + B6)

- RowBandZ.HouseEntryZombieSlot=5 (between plant0 and ordinary body10). UpdateHouseEntryZombie sets actor.ZIndex=RowBandZ.At(2,HouseEntryZombieSlot)=205 both hidden and visible (after SyncVisualFrame), no more 21 override; effective=210 > row2 plant205, < ordinary row2 zombie215.
- HouseDoorTopLayer local under EntityRoot = RowBandZ.Grave(3)+2=299 rel / effective304: above row2 highest290, above row3 grave302, below row3 plant305. No longer29/34.
- LevelScene.SelfTests hidden/visible/door assertions now use helpers consistently. R107CraterHouseProbe old actor==21 static expectation updated to HouseEntryZombieSlot (not rerun).
- R164 Scene M both windows: after pending spawn guard and UpdateHouseEntryZombie to ticks1610 active, actor rel205 eff210 visible, row2 plant205, ordinary body215; door rel299 eff304 vs row2Highest290,row3Grave302,row3Plant305.

## R15-M03 — mRenderOrder+1/attached effects restored to zombie band

- ActorRenderOrderRules.ZombieEffectZ(actor, offset=1): source live zombie mRenderOrder = ordinary body slot10 / Lead Dancer body13; +1 = ordinary ZombieLimb11 / DancerArm14; offset0 = attached body (ordinary10/Dancer13). No longer Particle70/Dust75.
- Reverted +1 effects: WalkerComponent pool splash z; World3TallNut / Dolphin block particle; World4Pogo block & PogoBreak; World4Digger DIGGER_RISE/DIRT particles + reanim events (4 places); ActorSimulation mind-control; Zamboni tire/explosion2/spike explosion; ActorSimulation zamboni explosion; World3R117 spike tire/explosion; LevelRuntime.Mowers Catapult/Zamboni explosion + mower_cloud (+1→ZombieLimb11) and Puff reanim(+2→ZombieLimbSlot+1=12 ordinary); Snorkel enter/exit splashes both particle+reanimated entries; Dolphin jump/exit splashes; TangleKelp target PoolSplash/reanim+planting_pool (but TangleKelp's own death splash stays Particle70); LevelRuntime.IceTrap pool grave rise RequestSplash now ZombieLimb(row) (rising actor normal offset).
- AttachedParticle effects (source inside Zombie::Draw body order, offset0): ActorSimulation ice-trap release uses ZombieEffectZ(actor,0)=ordinary body210 (new Core expected); Zamboni attached smoke World3R116/117 uses ZombieEffectZ(State,0)=body; Digger tunnel already same body slot. Note review described these as zombie band (attachment=body); hidden checks of "≤214 / <hit45" are satisfied.
- Kept at source Plant/PARTICLE layer: Squash water landing/land dust; TangleKelp own death splash/particles; grave-rise plant layer; dust/stage; fire/fwoosh. Fume cloud row Particle70; Wallnut chew row Projectile50.

## Tests / verification

- Core expectation updates: TallNut/Pogo/R39/R24/PuffFume/NightPlants/Kelp/Snorkel/ResidualBR/AR/Spikeweed data and zombie-effect z updated to ZombieEffectZ/TOP data (night ice release body210, mind control211, fume cloud270, Ice blast/Doom data400000, chew data305000 etc). **Core 1878/0**.
- R164 probe extended Scene M; **R164 4:3 85/0 and 16:9 85/0** exit0 (work/r164-burn-probe-{43,169}.log).
- R131 official matrix probe 4:3 assertions updated for TOP layers and **103/0** exit0 (work/r14-r131-probe-43.log). R134 TOP45 and R107 house21 probe expectations updated statically (not separately rerun). Other matrix probes R151/R161/R162 had Round30 helper updates; not rerun this slot.
- Intro10 selftest: new measured z-order check PASS (shooter305/maxActor515/projectile555/foregroundMin591); total 31/1, sole fail pre-existing live pea shadow.
- 1-1 selftest **239/0**; validate crossIssues0; CoordinateGate PASS190; LevelIdGate PASS171; capability current; save-golden **30/0**; build0.

## Residuals / not claimed

- No visible-window Intro10 screenshot was captured this slot; only real-overlay selftest effective-z measurement. Independent R15 visual probe was not available as an in-repo probe and was not rerun here.
- R134/R107 probe numeric expectations updated but not rerun; some older probes may still pin pre-Round34 values (e.g. R107 other assertions not exhaustively checked).
- IceTrap release / attached smoke mapped to zombie body offset0 per AddAttachedParticle source rather than +1; PoolSplash/mind-control/tire/etc +1 mapped to ZombieLimb11/DancerArm14. Puff reanim mRenderOrder+2 uses ordinary slot12; Dancer mower-puff +2 (slot15) is not separately represented because snapshot has no Dancer discriminator, but Dancer normal walking path is not a puff row. This limitation is existing and disclosed.
- SpawnAsset top mapping uses ZAsRelative=false; any external code reading only local ZIndex must add 0 (it is591 already), not parent +5.
