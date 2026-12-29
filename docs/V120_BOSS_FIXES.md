# v1.0.20 Boss三项：stand瞬移 / chilled黑龙 / 宽屏无手参考

tree=tree-affe40b3447758ab，tasks v120-boss-stand-transition / v120-chilled-fireball / v120-widescreen-noarm-reference。未commit。

## 1 v120-boss-stand-transition — 已修（wide外臂offset）
- 根因不是1051 anim_spawn→idle位置；是v1.0.15自造wide-only entrance残留：PlantZombieActors.Boss.cs 原代码 outerArm.Position = extra * k，k = State==Spawning ? clamp(1-PhaseTicks/80) : 1f。Spawning前80t由extra滑到0；任何非Spawning(Idle等)却k=1→外臂再次被推 extra=viewportWidth-800。真宽屏wrapper为1280x720、logical1066x600，extra=266px（不是133）。所以在anim_spawn结束GoIdle的一瞬外臂瞬移266px/靠右消失，且后续Bungee/RV等所有状态都带着266偏移；4:3 extra=0所以仅wide。
- 修：非Spawning k=0f。只有Spawning PhaseTicks0..80有entrance slide；正常游戏其余状态外臂Position.X=0（原版4:3 offset）。
- 真窗1280x720：idle outer=(0,0) extra=266；Spawning tick1偏移=extra*79/80；t80..95 abs=0；动画自然转Idle后连续12个采样全部0，无瞬移。日志V120 IDLE/SPAWN_TO_IDLE，截图v120_spawn_to_idle_wide.png。

## 2 v120-chilled-fireball — 已修（ball不能继承body chilled tint）
- 1051 DrawReanim 5620-5623 chilled aColorOverride=(75,75,255)+aExtraAdditiveColor同值/enable；5637-5639只设置aBodyReanim->mColorOverride/mExtraAdditiveColor。DrawBossFireBall 9696-9709单独DrawRenderGroup mBossFireBallReanimID，从无把aBodyReanim的chilled色复制给ball/其additive组。
- 旧port SyncBossTints把body.Tint赋给_bossBallPlayer与_bossBallGlowPlayer（320-323）；SyncBossBall line561又对glowPlayer.Tint=Sprite.Body.Tint——chilled蓝(0.294,0.294,1)乘橙色火球→暗/黑龙。
- 修：SyncBossTints不再碰ball；SyncBossBall明确player.Tint=Colors.White，glowPlayer.Tint=Colors.White；body自身chilled蓝tint保持不变。
- 真窗：chilled boss bodyTint=(0.294,0.294,1)，ballTint=(1,1,1)，glowTint=(1,1,1)，ballVisible=true，clip=anim_head_attack_3；截图v120_chilled_fireball_white.png：蓝体boss旁火球仍亮橙金。

## 3 v120-widescreen-noarm-reference — 参考结论：不是官方Boss修复，而是宽屏实现保原右边 clipping（不改Boss/动画）
- 已核参考：Her220/PvZ-Portable (github.com/Her220/PvZ-Portable, commit 0b2c4da, “PvZ-Portable — Widescreen”，wszqkzqk/PvZ-Portable fork) 本地work/v120_wide_ref。
  - README: 世界坐标不变，lawn40/right edge800；logical width=600*aspect；view从(800-visibleWidth)到800。GameConstants.h:32 WIDE_BOARD_WIDTH=800；:41 BOARD_VIEW_MAX_WIDTH=800+220=1020。LawnApp.cpp:1842-1851 mWidth=aspect宽、mBoardViewWidth=clamp(width,800,1020)；:1872-1879 BoardViewLeft()=WIDE_BOARD_WIDTH - mBoardViewWidth（16:9为-220），注释明说右缘永远是原版800，只把左缘向房子方向扩。
  - LawnApp.cpp:1905-1910 BeginBoardView SetProjectionX(left,left+viewWidth)（把view拉伸铺满屏）。Board.cpp:87-100 BoardViewScope把mClipRect/mFullClipRect设成(left,viewWidth) → 右界仍800（不只是screen宽）；Board.cpp:7635-7667 Board::Draw整场在BoardViewScope内DrawGameObjects；Board.cpp:6512-6520 BOSS_PART仍直接aBossZombie->DrawBossPart，无任何Boss/outerarm特判。git grep全仓Boss相关无改写（仅DrawBossPart调用），源码里DrawBossBackArm/DrawBossFireBall仍是1051原版。
  - 结论：宽屏参考根本没有“补手”/重画Boss；它只扩左侧并把世界右缘固定800+clip，所以原版4:3看不到的Boss右侧部分（包括趴下/伸展pose的缺手）仍照原样被裁掉，不暴露。
- 其他参考：MoeLuoYu/PVZWidescreenCN (work/r142-wide-ref) 是Rust二进制patch，全部是Board mX/mWidth等，O Boss patch；wszqkzqk/PvZ-Portable本地upstream commit d8be0dc明确4:3 letterbox，不支持16:9。
- 对port含义：我方wide是真正扩大right world edge133/266（非参考的left-only+stretch），因此会暴露原版屏外姿势；不应照搬参考改全球坐标/拉伸。此次修#1把Idle后的outerarm偏移恢复0已让wide 16:9重新显示完整手臂（v120_spawn_to_idle_wide.png），即“趴下后没手”的直接port根因（不是源缺素材）。若后续要把wide改成参考的right-clip模型，属于全局wide布局/坐标改造，需另立任务，不应在Boss处擅自clip伪造。

## 真窗/回归
- 1280x720窗口/logical1066x600 V114BossProbe（含旧v114/v115/v116 + V120）：SUMMARY pass=66 fail=0，exit0，无SCRIPT ERROR/FATAL/BOSS setup warning。V120 5 checks全PASS。
- 探针：src/Dev/V120BossSuite.cs（untracked）；日志work/v120_probe_wide.log；截图work/v114_boss/out/v120_chilled_fireball_white.png、v120_spawn_to_idle_wide.png。


## v1.0.20 follow-up：wide all-phase outerarm/keyframe 全量复验（可收口）
- 追加修正：完全移除v1.0.15自造wide-only outerarm滑入偏移（上一版仅非Spawning归零，Spawning前80帧仍会偏extra）。现在 `_bossOuterArm.Position = Vector2.Zero` 恒定；wide与4:3都使用1051原始外臂变换，不再有port自造offset。
- `V121ArmSweep`（src/Dev/V120BossSuite.cs）：wide1066从Zombie_boss.json枚举全部23 animations，逐帧共791 authored frames；每帧同时驱动body、outerarm、backarm三个实际player到同一clip/frame，取三者GetVisibleTrackNames()排序并集，计算SHA256。4:3 viewport800时outerSplit=False、bodyHiddenHasOuter=False（body本身含outerarm）；同一791帧的并集hash：
  - wide1066: AD0D5DF489DD2262B131B2F878534964323E72FD28A04933CA9BAB6B16C38230
  - 4:3 800: AD0D5DF489DD2262B131B2F878534964323E72FD28A04933CA9BAB6B16C38230
  → 两模式全clip全帧可见track集合逐帧一致，4:3未变、wide无任何port造成缺手/偏位。
- outerarm源数据透明/空白统计（非port丢失）：14 outerarm tracks，全23clips中284/791帧outerarm为空（Idle/RV/Bungee/Stomp1/2/部分head_leave等），anyArm(inner+outer)为空205帧（Enter/Idle/Stomp1/2等原版作者就没有手臂track）；wide在非空帧全部绘制，包括Spawning5 clips 106帧(outer 14 tracks除anim_spawn_1末帧source f=-1)、Stomp3/4、HeadEnter/HeadIdle/Spit、HeadLeave、death等。见V121 CLIP日志行。
- 26种state/variant映射全PASS：Enter,Idle,Spawning r0..4,Stomping r0..3,BungeesEnter,Drop,Leave,DropRv,HeadEnter,HeadIdleBefore/After,HeadSpit r0..4,HeadLeave normal/lethal,Defeated → outer.Position=(0,0)、outer.Visible=true、outer.CurrentAnimation.Name==bodyclip==期望clip；outerAuthoredVisibleAtEntry=16/26（另10个源本来outerarm空，仍不应画手）。
- 真窗：1280x720/logical1066 **V114BossProbe pass=69 fail=0**（含V120 5 checks+V121 sweep/state checks），800x600/logical800 **pass=62 fail=0**（4:3仅跳过6项wide-only V120；V121 MODE wide=False outerSplit=False hash同wide）；两次 exit0，无SCRIPT ERROR/FATAL/BOSS setup warning。
- 证据：docs/evidence/v1.0.20/boss/logs/v120_arm_audit_wide.log / v120_arm_audit_43.log；V120BossSuite.cs；截图v120_spawn_to_idle_wide.png（slide移除后）与v120_chilled_fireball_white.png。
- 参考left-only clipping结论见上；本follow-up只移除Boss局部自造offset，不全局改布局。
