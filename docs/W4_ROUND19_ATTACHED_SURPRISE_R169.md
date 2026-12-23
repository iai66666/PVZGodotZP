# Round19 — attached follow semantics for normal Newspaper Zombie_surprise (r169)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD a62c8b3; working tree only, no commit.
- Follow-up to docs/W4_REVIEW8_NEWSPAPER_SURPRISE_R168.md residual: normal Newspaper DropShield surprise was a static world-position OneShotReanimEffect; source Zombie.cpp 7589 AddAttachedReanim(-11,0) is an AttachedReanim that follows the zombie until disappearance. Round19 implements that follow for the three normal DropShield paths only.

## Design — explicit Attached flag, no effect on ordinary OneShots

- ActorEvent (Actors/ActorEvents.cs) new trailing optional field `bool Attached = false`. It defaults false for every existing caller: Digger_rising_dirt, Digger surprise, Puff, custom debris, etc. Only ActorSimulation.ReportNewspaperSurprise sets `Attached: true` (used by the three normal Newspaper DropShield paths: normal shield break, DropShieldAtDeath, ShieldOnly break). MowDown puff still emits NO surprise event at all (R8-V2 remains).
- Actor.OnActorEvent OneShotReanim case passes `evt.Attached` to SpawnOneShotReanim(..., bool attached=false).
  - Non-attached one-shots keep the old sibling/world-position behavior exactly.
  - Attached one-shots call `node.Follow(this, new Vector2(worldX - State.X, worldY - State.Y))` (raw offset = -11,0 for normal surprise) and are registered in Actor._attachedOneShots.
- Actor.SyncVisualFrame, immediately after `Position = new Vector2(State.X, State.Y)`, calls SyncAttachedOneShots: prunes freed/queued nodes and calls SyncFollowNow for every tracked attached node. Thus the node is already at raw `actor.X-11, actor.Y` on every 100 Hz bridge tick, not only at render frames.
- OneShotReanimEffect new fields _followSource/_followOffset and public `IsFollowAttached`; Follow/SyncFollowNow sets Position = follow source.Position + raw offset (or relative offset for the not-in-tree fallback child). _Process also calls SyncFollowNow so render frames stay attached. If the source becomes invalid/queued for deletion, the effect QueueFrees itself (AttachmentDie); otherwise the existing _totalUpdates=ceil(15*100/12)=125 tick lifetime and R7-V1 frame mapping are unchanged.

## Verification

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1864 passed / 0 failed** (W4Burn class 22 facts; 3 normal facts assert ev.Attached=true, new R19_OrdinaryOneShotEvents_AreNotAttached asserts default false) | this session |
| R164 burn review probe 4:3 800x600 | **56 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 1280x720(visible1066x600) | **56 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r169-validate-data.log |
| CoordinateGate | exit0 PASS 189 files scanned | work/r169-coordinate-gate.log |
| LevelIdGate | exit0 PASS 170 files scanned | work/r169-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r169-selftest.log |

### True-window R164 both windows (identical values)

- Normal shield break fixture Z_06 at state (1500,350), vroot (15,-8): initial attached node at (1489,350) = raw actor.X-11, actor.Y (not vroot). With AiEnabled=false, each of 10 sequential ticks moved State.X by -2; after every rtd.Step + render frames the node Position equaled current (actor.X-11, actor.Y): moved 1500→1480, node=(1469,350), perTick=True, IsFollowAttached=True; cursor=1.12, LastDrawnPartCount=1 after 10 ticks.
- Lifetime unchanged: attached node alive through elapsed124 with cursor=13.8889 (N15 rate12), still at (1469,350); elapsed125 node freed. (Total 125 ticks.)
- Death DropShieldAtDeath fixture Z_06: moved X 320→317, node=(306,450), expected (306,450), Phase Dying, valid=True, IsFollowAttached=True.
- ShieldOnly fixture Z_06: moved X 320→316, node=(305,150), expected (305,150), valid=True, IsFollowAttached=True.
- Ordinary OneShots remain non-attached and static: probe now also asserts !IsFollowAttached for Digger_rising_dirt, direct Actor.OnActorEvent Zombie_surprise, and Puff; their previous R6/R7 positional/timing checks still pass.
- MowDown burning newspaper remains no visible surprise node (0→0) with rip cue + shield clear still PASS (R8-V2).

## Files changed (Round19)

- src/Actors/ActorEvents.cs — Attached optional field/doc.
- src/Actors/ActorSimulation.cs — ReportNewspaperSurprise sets Attached:true (raw coords unchanged).
- src/Presentation/Actors/Actor.cs — pass attached flag, Follow + tracking, SyncAttachedOneShots in SyncVisualFrame.
- src/Presentation/Reanim/OneShotReanimEffect.cs — Follow/SyncFollowNow/IsFollowAttached, source-disappear free, _Process sync.
- src/Dev/R164BurnReview5Probe.cs — R19 follow/lifetime checks + non-attached ordinary checks.
- tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs — Attached assertions/default fact.
- docs (this file + SPLITSTAR/card/R8 residual superseded note). No commit.

## Residuals

- Attached follow applies only to the three normal Newspaper DropShield Zombie_surprise events by explicit flag; all other OneShot events keep existing static/add-reanimation behavior (review scope).
- Source AttachmentDie kills the attachment with the zombie; port frees attached nodes when the actor is invalid/queued (SyncVisualFrame or _Process next check). No separate new unresolved visible gap identified in this round.


## Round20 r170 supersedes the follow-only residual above

Death now invokes PlayDeathAnim 8956 AttachmentReanimTypeDie for Zombie_surprise: BeginDeath kills old attached surprise nodes immediately; lethal same-hit shield-break surprise is suppressed (source same-stack death); ordinary Z_06 mower path now has source mowerSquash and 51-tick squash. See docs/W4_REVIEW9_ATTACHED_DEATH_MOWER_R170.md.
