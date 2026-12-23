# DIGGER tunnel / rise attached particle lifecycle — Round6 r152

- Timeline: tree-cfd2d76d909797a1 / task=w4-actor-splitstar-digger; base HEAD 3ebc31a; working tree only, no commit.
- This round closes the remaining Digger residual listed in docs/INDEPENDENT_REVIEW2_DATA_R141.md §7: PARTICLE_DIGGER_TUNNEL was reported once at spawn as a world particle and did not follow the actor.
- Sources: PvZ-Portable Zombie.cpp 353-378 (Initialize 371), 2700-2715 (DiggerLoseAxe), 2717-2813 (UpdateZombieDigger), 4399 (AttachmentUpdateAndMove), 8349-8364 (AddAttachedParticle); PvzpLib/Attachment.cpp 403-422 (SetMatrix -> SystemMove), 709-725 (AttachmentUpdateAndSetMatrix), 793-825 (AttachmentDetachCrossFadeParticleType(nullptr) -> ParticleSystemDie), 985-996 (AttachParticle offset), PvzpLib/PvzpParticle.cpp 1077-1084 (SystemMove); particles.json digger_tunnel / digger_rise definitions (verbatim EN data, sourceEntrySha preserved).

## 1. Original semantics captured

1. Initialize (on-board DIGGER, 370-371): phase TUNNELING; AddAttachedParticle(60, 100, PARTICLE_DIGGER_TUNNEL). AddAttachedParticle 8357 calls AddPvzpParticle(mX+60, mY+100, renderOrder 0, DIGGER_TUNNEL); 8360 AttachParticle(mAttachmentID, system, 60, 100). While attached it is drawn by AttachmentDraw inside Zombie::Draw (6322-6345), i.e. same layer as the zombie, after its body.
2. Every 100 Hz update Zombie::Update calls AttachmentUpdateAndMove(mAttachmentID, mPosX, mPosY) (4399). Attachment::SetMatrix computes matrix*offset and calls SystemMove(x,y) (403-422), moving the system centre, emitters AND every live particle; the particle therefore tracks the live actor + fixed (60,100) offset. It has no auto lifetime (systemDuration absent/default 0): it stays until detached/destroyed.
3. TUNNELING→RISING (2719-2736): detach DIGGER_TUNNEL with AttachmentDetachCrossFadeParticleType(..., nullptr) -> ParticleSystemDie (Attachment.cpp 816-824); immediately after, AddPvzpParticle(mX+60, mY+118, mRenderOrder+1, DIGGER_RISE) (world-position one-shot, not attached) + AddReanimation DIRT at (mX+13,mY+97) rate24 (already implemented).
4. DiggerLoseAxe (2700-2710, called when phase TUNNELING): → PAUSE_WITHOUT_AXE(34) pc200, detach DIGGER_TUNNEL (same immediate die), StopZombieSound; mHasObject=false + hide pickaxe/dirt tracks (already). No DIGGER_RISE here.
5. PAUSE_WITHOUT_AXE reaches 0 (2768-2779) → RISE_WITHOUT_AXE(35) pc130; AddPvzpParticle(mX+60, mY+118, mRenderOrder+1, DIGGER_RISE) + dirt reanim. No tunnel particle is ever recreated after detach.
6. Death/removal: the attached particle belongs to the zombie's attachment (AttachmentDie on DieNoLoot/etc, 7429/8035); a dying Digger must not leave an infinite tunnel particle behind.
7. Pogo/other world particles are untouched.

## 2. Implementation (this round)

- src/Actors/World4Digger.cs:
  - Removed the spawn-time context.ReportParticle(tunnel...) from DiggerComponent.OnSpawn (it was a one-shot world-particle approximation).
  - Added pure lifecycle helpers used by presentation and Core tests:
    - DiggerComponent.HasAttachedTunnelParticle(ActorInstance): true only when Definition.Digger != null && !IsPreview && IsAlive && !RemoveRequested && State==TUNNELING(32). False for RISING(33), PAUSE_WITHOUT_AXE(34), RISE_WITHOUT_AXE(35), STUNNED(36), WALKING(37), WALKING_WITHOUT_AXE(38), CUTSCENE(39), death/removal.
    - DiggerComponent.TunnelParticleAnchor(actor): (actor.X + spec.TunnelParticleOffsetX=60, actor.Y + spec.TunnelParticleOffsetY=100).
  - World-position DIGGER_RISE reports and dirt OneShotReanim stay where source says (EnterRising / EnterRiseWithoutAxe), now asserted as real ParticleEffectNode.
- src/Presentation/Actors/PlantZombieActors.World4R150.cs (ZombieActor partial):
  - Fields _diggerTunnelNode / _diggerTunnelAnchor / _diggerTunnelAnchorValid; public DiggerTunnelParticleNode diagnostic property.
  - AdvanceDiggerVisualTick() now starts with UpdateDiggerTunnelAttachment(spec) on EVERY 100 Hz actor tick (before the clip-only early returns), so it also sees transitions out of TUNNELING and death.
  - Attach: SpawnActorParticle(spec.TunnelParticle, X+60, Y+100, State.Row*10+1). Node is a sibling ParticleEffectNode with the same CanvasItem ZIndex as the zombie (AddAttachedParticle renderOrder 0 + AttachmentDraw inside Zombie::Draw). It uses the real particles.json digger_tunnel system (verbatim emitters), not a fake sprite.
  - Follow: each tick computes anchor from DiggerComponent.TunnelParticleAnchor and calls ParticleEffectState.Translate(anchor - previousAnchor), matching Attachment::SetMatrix/SystemMove: moves emitters and existing particles by the actor delta. Same node persists for the whole tunnel phase; no respawn.
  - Detach/die: ReleaseDiggerTunnelAttachment() sets Visible=false and QueueFree immediately and clears the reference when HasAttachedTunnelParticle becomes false (RISING, DiggerLoseAxe pause, death, removal). There is no fade/lingering world node.
  - ZombieActor.PrepareForRemoval() (PlantZombieActors.cs) calls ReleaseDiggerTunnelAttachment() before its early return; ZombieActor._ExitTree() override also calls it to cover direct QueueFree/Clear/scene teardown.
- No board RNG is touched; particle randomness uses the standard project presentation-only SpawnActorParticle deterministic seed (independent of board Mt19937), same as all other visual particle systems.

## 3. Core / real-window assertions

Core (tests/PVZGodotZP.Core.Tests/W4SplitStarDiggerR150Tests.cs, now 18 facts):
- Updated old spawn test: no Particle digger_tunnel event at spawn; HasAttachedTunnelParticle true, anchor (X+60,Y+100).
- New fact Digger_TunnelParticleAttachment_LivesOnlyWhileTunneling_AndAnchorFollowsMotion:
  TUNNELING attachment true + anchor follows -Speed movement; after X<10→RISING false; fresh Digger DiggerLoseAxe→PAUSE false; DieWithLoot death false; preview CUTSCENE false.
Real window R151 (src/Dev/R151SplitStarDiggerProbe.cs, 49 checks/window, 4:3 & 16:9 both PASS):
- r152 spawn: attached ParticleEffectNode State.Name=="digger_tunnel" at (X+60,Y+100), ZIndex==actor ZIndex, node visible.
- r152 tunnel follow after 40 ticks: same node ReferenceEquals; center tracks (X+60,Y+100); delta centre == delta actor X; live particles 8+1 > 0.
- r152 TUNNELING→RISING: old node hidden/freed, no visible digger_tunnel nodes; exactly one world DIGGER_RISE ParticleEffectNode at (X+60,Y+118), ZIndex=actor+1 (69.5,508 for actor (9.5,390) row4), no tunnel attach.
- r152 digger_rise remains at the original world position with Updates>0 while Digger rises; no tunnel recreated.
- Second Digger (DiggerLoseAxe): fresh attached node exists/follows one tick (delta -0.664 = actor delta); TryLoseAxeForMagnet true → PAUSE_WITHOUT_AXE(34), attached node hidden/freed, visible tunnel count 0; after pause 199 ticks → RISE_WITHOUT_AXE(35) timer130, world digger_rise at (pauseX+60,Y+118) (558.671,508), still no tunnel attach.
- Third Digger: death/removal while TUNNELING via ActorSimulation.DieWithLoot → actor removed, attached tunnel hidden/freed, visible tunnel count 0.
- Screenshot: work/w4-research/r151-splitstar-digger-probe/r151_{43,169}_digger_tunnel_attached_following.png (plus previous shots).
- DIGEST (both windows identical): tick=1085 spX=200 spMuzzle=61.6 frontHealth=0 backHealth=0 starX=280 diggerX=100 diggerState=37. (tick grew from 881 because this round adds the tunnel follow/LoseAxe/death steps.)

## 4. Final verification + honest remaining Digger residuals

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session, also after concurrent RAKE changes |
| Core full dotnet test | 1828 passed / 0 failed (our class 18/18) | this session; includes concurrent other-agent tests (base 3ebc31a 1811) |
| R151 4:3 800x600 Windows | 49 PASS / 0 FAIL exit0 | D:/all/项目/DSH工作区/work/r151-probe-43.log |
| R151 16:9 1280x720 (visible1066x600) | 49 PASS / 0 FAIL exit0 | .../work/r151-probe-169.log |
| godot --headless -- --validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 projectiles=8 crossIssues=0 | .../work/r151-validate-data.log |
| CoordinateGate / LevelIdGate | exit0 PASS 187 files / 168 files | .../work/r151-coordinate-gate.log / ...-levelid.log |
| 1-1 selftest | exit0 passes=239 failures=0 | .../work/r151-selftest.log |

Other Digger residuals still open (honest list; NOT fixed in r152):
1. **DrawShadow Digger branch 9452-9462**: source adds OffsetY+=5 and OffsetX+=17 forward / +14 when IsWalkingBackwards. Z_18 shadow data still uses the Z_01 default actor-local (+8,+100, backwardsOffsetX -4), and ActorDefinition.GroundShadowWorldX only selects BackwardsOffsetX from mindControlled, not Digger's RISING/STUNNED/WALKING. So Digger ground shadow anchor is not source-exact (not covered by review2; needs data fields for source type branch + IsWalkingBackwards-aware shadow anchor).
2. **GetDrawPos Digger rising clip 6135-6147**: mBodyY=-mAltitude and, while mPhaseCounter>20, mClipHeight=-mAltitude (ground clipping while emerging). Presentation only applies altitude translation (SetAltitude); no Digger rising ClipBottomLocal path was found. Rising screenshots/altitude were checked, but the underground clip edge is not implemented/verified.
3. **mRenderOrder type offset**: Initialize sets aRenderOffset=7 for Digger (vs default 4; many types differ). Project ActorRenderOrderRules compresses all zombies to row*10+1; the attached tunnel node uses the same compressed slot and DIGGER_RISE uses +1. Relative order against other row render items is therefore the project-wide compressed approximation, not the exact source row*10000+layer+offset ordering.
4. **IsWalkingBackwards dying phases**: source 5094-5103 returns mHasObject for Digger DYING/BURNED/MOWERED; DiggerComponent.IsWalkingBackwards only models mMindControlled and live RISING/STUNNED/WALKING. It does not affect this round's live targeting/hit paths; dying mirror/shadow presentation is not claimed.
5. **Digger surprise attached reanim**: AddAttachedReanim(23,93,Zombie_surprise) is emitted as a world-position OneShotReanim at the same coordinate; the Digger is stationary during PAUSE_WITHOUT_AXE, so positions coincide while that reanim plays, but it is not a generic follow-attached reanim.
6. Dirt reanim AddReanimation(x+13,y+97,rate24) is likewise world-position (source is world AddReanimation, not attached) — correct as-is; no further gap.


## Round8 r153 supersedes §4 items 1-4

All four Digger residuals that §4 listed as open at r152 were fixed in Round8 after independent review3: R3-V1 shadow data/anchor, R3-V2 rising clip, R3-V3 full-body mirror +90, and dying mHasObject backwards; see docs/DIGGER_YETI_REVIEW3_R153.md. Remaining honest items after r153: renderOffset7 compression, world-position Zombie_surprise equivalent, and pixel-mask-level DIGGER_TUNNEL draw attribution UNVERIFIED.
