# Digger / Yeti Round8 (independent review3) fixes — r153

- Timeline: tree-cfd2d76d909797a1 / task=w4-actor-splitstar-digger; base HEAD 476aaa1; working tree only, no commit.
- Reviewed docs: INDEPENDENT_REVIEW3_VISUAL_R141.md (R3-V1/V2/V3), INDEPENDENT_REVIEW3_MECHANISM_R141.md (R3-01/R3-02/R3-03 + dying mHasObject).
- Sources: PvZ-Portable Zombie.cpp 9383-9384/9452-9462/9559 (Digger DrawShadow), 6135-6146 (Digger GetDrawPos clip), 5333-5368 (full-body overlay mirror +90), 5081-5109 (IsWalkingBackwards incl. dying mHasObject + Yeti tail), 4544-4550 (CheckForBoardEdge all-backwards DieNoLoot), 4061-4072 (Yeti UpdateYeti), 7429/8035/2708/2730 (attachment die/detach).

## R3-V1 — Digger ground shadow uses the Digger DrawShadow branch

Source: DrawShadow starts at aDrawPos.mImageOffsetX/Y + mBodyY; Digger branch 9452-9462 adds Y+5 and X+17 forward / X+14 when IsWalkingBackwards(); final center call adds +92 Y (9559). At actor-local model: 15,-8 visual root + offsets => world param X+17 (forward) / X+14 (backwards), Y+97.
- src/Data/GameData/actors.json Z_18 shadow changed from Z_01 defaults (8,-4,100) to OffsetX=2.0, BackwardsOffsetX=-1.0, OffsetY=105.0; evidence text now cites 9452-9462. With VisualRootOffset (15,-8): 15+2=+17, backwards 15-1=+14, -8+105=+97. Other zombie data untouched.
- ActorDefinition.GroundShadowWorldX renamed parameter walkingBackwards (same bool semantics, all positional callers): uses Shadow.BackwardsOffsetX when true, ScaleSlope branch selected from it.
- ActorSceneBridge.BuildGroundShadowItems and LevelScene.HouseEntryShadowSource now pass ZombieAttackRules.IsWalkingBackwards(state), not only MindControlled/Yeti. Therefore Digger 33/36/37 (and Yeti running/MC) select the backward shadow branch; Digger forward (TUNNELING/PAUSE/RISE_WITHOUT_AXE/WALKING_WITHOUT_AXE) gets X+17,Y+97.
- Core: Digger_GroundShadowData_UsesSourceDiggerBranch_ForwardAndBackwards checks fields and 4 forward + 3 backward states + MC.
- Real R151: actual BuildGroundShadowItems item for STUNNED(36) = (state.X+14,state.Y+97) item (23.5,487); WALKING(37) item (24.528,487); forward formula = X+17,Y+97. (The old values were X+23,Y+92.)

## R3-V2 — Digger RISING/RISE_WITHOUT_AXE clip

Source Zombie::GetDrawPos 6135-6146: during DIGGER_RISING/RISE_WITHOUT_AXE mBodyY=-mAltitude; if mPhaseCounter>20 mClipHeight=-mAltitude, else CLIP_HEIGHT_OFF.
- PlantZombieActors.ZombieActor.ApplyVisualState: after the snorkel branch, new else-if for State.IsAlive && Definition.Digger != null && State in RISING/RISE_WITHOUT_AXE && StateTimer>20: computes diggerClipHeight=-State.Altitude; with zombieScale = (Reanim.ScaleY ?? 1)*State.ZombieScale, bodyClip = scale1 ? 121-clipHeight : 120+(1-clipHeight)/scale (same local-bottom math as pool waterline); Sprite.SetGraveRiseClip(bodyClip) then clears at <=20 and at Dying (IsAlive gate, matching GraveRising).
- Core: no new fact specifically for clip (it is Godot presentation); real R151 checks the actual ReanimPlayer.ClipBottomLocal:
  - entry timer130 alt-120: ClipBottomLocal=1 (only top sliver visible);
  - pc30 alt20: local bottom=141 (121+alt; clip no longer restricting visible cel);
  - pc20: ClipBottomLocal=null; STUNNED: null; dying drops clip via IsAlive gate.
- Clip only applies to living rising; TUNNELING/noaxe pause are still hidden via Digger shadow/clip rules as before.

## R3-V3 — full-body mirror +90 overlay for Digger 33/36/37 and Yeti 91

Source UpdateReanim 5333-5368: anOpposite = IsWalkingBackwards() first; dancer/backup special resets and uses DANCING_IN/!mIsEating then toggles on mMindControlled; if opposite: anOffsetX += 90*mScaleZombie and overlay m00=-mScaleZombie. For Digger 33/36/37 and Yeti running 91 this is independent of mind control.
- PlantZombieActors.ZombieActor.ApplyMindControlPose now computes isDancer = Definition.Dancer!=null && HasComponent("dancer"); opposite = isDancer ? (dancingIn ^ MindControlled) : ZombieAttackRules.IsWalkingBackwards(State). The old only-dancer+MC test was the gap.
- When opposite: Sprite.Scale.X=-abs(_charmBaseScale.X) (full ActorSprite incl. body/attachments); Sprite.Position.X = base + 90*abs(baseScaleX). On non-opposite it restores positive scale (and position is reset each ApplyVisualState by SetAltitude/SetDrawOffset).
- This automatically covers Digger RISING/STUNNED/WALKING and Yeti PHASE_YETI_RUNNING(91) (and MC versions), plus dying Digger mHasObject (see below).
- Real R151: TUNNELING pre-state scale +1,posX15 → RISING/STUNNED/WALKING scale -1,posX105 (=15+90). Real R160: Yeti walk-in baseline scale1,posX15 → running91 scale -1,posX105; mind-controlled running Yeti also scale -1,posX105. New screenshots from both probes reflect mirror.

## R3-01 — all IsWalkingBackwards x>850 exits are DieNoLoot

Source Zombie::CheckForBoardEdge 4544-4550: if IsWalkingBackwards() && mPosX>850 -> DieNoLoot(); return. No type exception.
- ActorSimulation.Step: replaced the Yeti-only DieNoLoot / else DieWithLoot with unconditional DieNoLoot(actor,host) inside the same predicate (ZombieAttackRules.IsWalkingBackwards). This removes the DropLoot request/RNG from mind-controlled ordinary zombies and backward Diggers; Yeti escaping still DieNoLoot as before.
- Core: BackwardsBoardEdgeExit_UsesDieNoLoot_NoLootRequestOrRng_ForMindControlAndDigger (MC Z_01 X851 and WALKING Digger X851): RemoveRequested, no LootRequests delta, host RNG hash unchanged, Died event present. W4YetiReplayR160Tests.RunningYeti_MindControlled_StillMovesRight_AndBoardEdgeUsesDieNoLoot also verifies running MC Yeti.
- Real R160: running Yeti escape check already asserted no diamonds/KilledYeti; new MC running Yeti check uses rightward movement and MC and is cleaned up.

## R3-02 — mind-controlled running Yeti (and Digger) direction is an OR, not XOR

Source IsWalkingBackwards 5081-5109: MC returns true first; Yeti running (!mHasObject) / Digger 33/36/37 also true. Zombie::UpdateZombieWalking/UpdateNormalMotion uses the same predicate; so WalkReverse=true + MC=true must still be rightward.
- WalkerComponent (both direction sites: no-walk-clip path line ~352 and AdvanceGait line ~914) now uses `var direction = ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f;` instead of `(WalkReverse ^ MindControlled) ? -1:1`.
- World4BloverBalloon.MoveFlying and World4Pogo.UpdatePogo direction expressions use the same shared predicate (equivalent for their non-WalkReverse states; MC still rightward).
- Core W4YetiReplayR160Tests new fact: running Yeti (91) then StartMindControlled → still 91, X strictly increases after Tick, IsWalkingBackwards true; board-edge escape no loot/RNG. Digger 33/36/37 direction is also covered by existing walking test and new MC direction below? (Walker path shared).
- Real R160: new MC running Yeti x 300.697→301.437 (right) state91, ghost? no, mirror retained; new probe check PASS both windows.

## R3-03 — tunnel attachment persists through Dying, dies at death end

Source: AddAttachedParticle attaches to zombie; detachment only on TUNNELING→RISING (2730) and DiggerLoseAxe (2708); Digger death attachment is released by DieNoLoot/AttachmentDie (7429/8035) at the end of the dying timeline. DieWithLoot immediate removal also dies at once.
- DiggerComponent.HasAttachedTunnelParticle no longer requires IsAlive. It is true for Definition.Digger && !IsPreview && !RemoveRequested && State==TUNNELING. Thus a normal lethal hit (Phase=Dying, health0, IsAlive false, RemoveRequested false) keeps the existing attached digger_tunnel node alive/following until StepDeath completes and sets RemoveRequested; immediate DieWithLoot still clears at once.
- Dying mHasObject branch (source 5094-5103) also added: DiggerComponent.IsWalkingBackwards returns true for STATE 33/36/37, or for (HasObject && Phase Dying/Dead). HasObject is set true at Digger Initialize and cleared by DiggerLoseAxe (TryLoseAxeForMagnet). ZombieAttackRules.IsWalkingBackwards consumes this, so dying Digger with pickaxe mirrors/Cast +90, as source; dying noaxe (HasObject=false) does not.
- Core: Digger_Dying_KeepsTunnelAttachment_AndBackwardsHasObject_UntilRemoval: lethal Normal damage → Phase Dying, !IsAlive, HasObject true, IsWalkingBackwards true, HasAttachedTunnelParticle true; loop death timeline until RemoveRequested then HasAttached false; noaxe Digger (TryLoseAxe) → dying HasObject=false IsWalkingBackwards=false, no attachment; immediate DieWithLoot → RemoveRequested, HasAttached false.
- Real R151: fourth Digger at x470 TUNNELING, actual node visible/following center (529.323,490) after lethal damage, Phase Dying, RemoveRequested false, IsWalkingBackwards true; after death timeline finishes (guard 321 ticks) RemoveRequested true, attachment hidden/freed, visible tunnel count 0. Existing immediate DieWithLoot third Digger still hidden/freed.

## Verification (final, this round)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| Core full dotnet test | **1836 passed / 0 failed** (includes concurrent other-agent tests; W4SplitStarDiggerR150Tests 21/21; W4YetiReplayR160Tests 10/10) | this session |
| R151 4:3 800x600 Windows | **60 PASS / 0 FAIL** exit0; DIGEST tick=1408 spX=200 spMuzzle=61.6 frontHealth=0 backHealth=0 starX=280 diggerX=100 diggerState=37 | D:/all/项目/DSH工作区/work/r151-probe-43.log |
| R151 16:9 1280x720 (visible1066x600) | **60 PASS / 0 FAIL** exit0; same DIGEST | .../work/r151-probe-169.log |
| R160 4:3 (isolated APPDATA/LOCALAPPDATA; default settings) | **47 PASS / 0 FAIL** exit0 | .../work/r160-probe-43.log |
| R160 16:9 (isolated APPDATA/LOCALAPPDATA) | **47 PASS / 0 FAIL** exit0 | .../work/r160-probe-169.log |
| godot --headless -- --validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 projectiles=8 crossIssues=0 | .../work/r151-validate-data.log |
| CoordinateGate / LevelIdGate | exit0 PASS 187 files / 168 files | .../work/r151-coordinate-gate.log / ...-levelid.log |
| 1-1 selftest | exit0 passes=239 failures=0 | .../work/r151-selftest.log |

R160 appdata note: with this machine's shared Godot profile MenuSettings.AutoCollect was true, which auto-collects the 4 dropped diamonds and breaks the probe's count-after-death check (not a product bug). Fresh isolated APPDATA/LOCALAPPDATA (default AutoCollect=false), as independent review uses, gives 47/0 both windows. R151 has no coin check and 60/0 both windows with/without shared profile.
Also note R151 digest tick grew 1085→1408 because the new R3-03 normal-death test steps through the ~321-tick death timeline; both windows identical.

## Remaining honest residuals (after r153)

1. `aRenderOffset=7` per-type source row render offset is still not modeled: ActorRenderOrderRules compresses all zombies to row*10+1 (project-wide). Tunnel particle follows actor slot; DIGGER_RISE uses actor z+1.
2. Zombie_surprise is still a world-position OneShotReanim at the same (23,93) coordinate (Digger is stationary during PAUSE_WITHOUT_AXE; position-equivalent, not generic follow-attached reanim).
3. DIGGER_TUNNEL real drawn-particle pixel mask was not independently checked (state/node/follow/detach/live particles all asserted; review3 noted screenshot pixel attribution UNVERIFIED).
4. The old generic limitation of compressed CanvasItem Z ordering (all row actors share row*10+1) still applies.
