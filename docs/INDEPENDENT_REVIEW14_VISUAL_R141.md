# W4 独立验证 #14 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十四轮，成员 `w4-review14-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=0b0d1f40393a466896c02fa2baa30146bcfe7b23`（0b0d1f4，2026-12-24 07:19:01 +0800，`fix(r141): round-13 — Ladder null-walk still rolls Rand2; Snorkel mower bypasses DieNoLoot; Dancer/Backup z slots source-ordered`）。开工 `git status --porcelain` 为空（`work/r14vis/status-before.txt` 0 字节）；落本报告前同轮另两席的 `docs/INDEPENDENT_REVIEW14_*_R141.md` 非本席所写。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本报告。work-only 探针副本、runner、日志只在 `D:/all/项目/DSH工作区/work/r14vis/` 与 `runs/r14vis_*`。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑；`[D]`=读取本仓数据/源码静态核对；`[W]`=只在 work-only HEAD 副本新增的独立探针。未运行原版 exe、未新反编译。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` §0–§6（V0–V9）；前 13 轮 VISUAL 报告（重点 RL13 全文，其余标题/结论）；`W4_REVIEW13_RNG_SNORKEL_DANCERZ_R174.md`、`W4_REVIEW12_MOWER_CUE_ZORDER_R173.md`、`W4_GOLDEN_RECORD_R141.md`、`W4_LEVEL410_R141.md`；本轮 `git show HEAD` 的 production/probe/test diff；[S] 的 Zombie.cpp / Board.cpp / Plant.cpp / LawnMower.cpp / Projectile.cpp / ConstEnums.h 相关段。

## 0. 结论（先给 lead）

**视觉 / 坐标 / 宽屏（本席已跑范围）：FAIL — 新坐实 1 类 Round28 引入的 z 槽回归 `R14-V01`：Dancer/Backup 的 +3/+4/+5 新槽整体高过端口同排的 projectile / hit-particle / mower 层（+2）与 rising Squash 层（+3），与源版层序 30300x < 305000 < 306000 < 307000 相反。Round28 修掉了 R13-V01 的特定对序，但在已路由关卡（2-8/2-9/2-10，4-5 花瓶列表亦含 Dancer）造成新的可见层序错误，不能签发布 PASS。**

1. **R14-V01 [FAIL，新；双窗一致] 高位 z 槽（HighOffsetZombieSlot=4，Dancer head=ParticleSlot=3，arm/Backup head=5）压过同行 projectile/mower/hit 层（+2）且 body 压过 rising Squash（+3）。**
   - [S] `ConstEnums.h:978-988`：`RENDER_LAYER_PLANT=302000 < ZOMBIE=303000 < PROJECTILE=305000 < LAWN_MOWER=306000 < PARTICLE=307000`（row stride 10000）；`Zombie.cpp:244-245/651-671` 普通 offset 4、Dancer 与 Backup offset 8；`:898` `mRenderOrder=MakeRenderOrder(layer,row,offset)`；`:3539/3558-3561` Dancer DropHead=`mRenderOrder-1`；`:3836` DropArm=`mRenderOrder+1`。故 row2：Dancer body=**323008**、Dancer head=**323007**、Dancer arm/Backup head=**323009**、projectile=**325000**、mower=**326000**、rising Squash（`Plant.cpp:1523` = RENDER_LAYER_PARTICLE+row=**327000**）。
   - [D] 端口 `src/Actors/ActorRenderOrderRules.cs:36-69`：`HighOffsetZombieSlot=4`、`ParticleSlot=3`；Dancer/Backup body=`row*10+4`，Dancer head=`actor-1=row*10+3`，arm/Backup head=actor+1=`row*10+5`；`PlantZombieActors.cs:3115` 用该纯规则，`:3244` `node.ZIndex = ZIndex + zIndexOffset`。但端口同行 projectile 层=`row*10+2`（`Core/ProjectileRowLayerRules.cs:25-30/71`，`LevelProjectileLayer` 行子层）、hit-particle 层=`row*10+2`（`Core/ProjectileParticleLayerRules.cs:26-27/71`）、mower 节点=`row*10+2`（`_mowerNodes`，`LawnMower.cpp:38` 源 306000）、rising Squash=`row*10+3`。**源版要求 323008 < 325000，但端口 Dancer body 24 > projectile/mower/hit 22；源 323007 < 325000，端口 head 23 > 22；源 323009 < 325000，端口 arm/Backup head 25 > 22；源 327000 > 323008，端口 Squash 23 < Dancer body 24。** 不是 tie，是严格反向。
   - [P] 独立 work-only 真窗探针 `R141VisualAuditProbe`（HEAD 0b0d1f4 的 git archive 副本）双窗均 **28 PASS / 9 FAIL**（9 条 FAIL 全是本席按源写的 V01 断言；双窗语义 38 行归一后 0 diff，9 条 FAIL 行相同）。实测**有效 Z**（CanvasItem 累加父级；EntityRoot=5）：projectile row layer=27、hit layer=27、Mower2=27；Dancer/Backup body=29、Dancer head=28、Dancer arm / Backup head=30、rising Squash=28；对照普通 Z_01 body=26 < 27 PASS，普通 Z_01+rising Squash：Squash 23>21 PASS。原始值：`A_PRE ord=rel21 eff26 dancer=rel24 eff29 backup=rel24 eff29 oldPlant=rel20 eff25`；`B_PRE mower=rel22 eff27 dancerBody=rel24 eff29 projLayerEff=27`。
   - 后果（正常对局可见）：① 同行豌豆/寒冰菇弹等 projectile 经过 Dancer/Backup 时被身体盖住（源版子弹永远在本行僵尸之上）；② READY mower 压 Dancer 的 51-tick squash 期间，mower（eff27）被 Dancer body（eff29）盖住（源版 306000>303008，推车应在最上）；③ 同行 rising Squash（eff28）低于 Dancer body（eff29），源版 307000+row 压在 Dancer 之上；④ Dancer head（28）/arm（30）/Backup head（30）也高过 projectile/hit（27）。详见 §3。
2. **Round28 三项修复的正面断言确实成立**：R13-V01 的特定对序已修（Dancer head=23 高于普通 body21/普通 head22/旧新植物20，低于自身 body24 与 Backup body24；Backup head=25 高于 Dancer body24）；R13-M01 Snorkel Walking **与 IntoPool** 的 mower 均进入 51-tick squash（T → T+50 → T+51，head `reanim/Zombie_snorkle_head.png` + arm `particles/ZombieArm.png`，两 cues），非 mower 致死仍走立即 DieNoLoot；R13-D01 Ladder walk=null mower 的 RNG 恰为独立 two-draw oracle（PickRandomSpeed + Rand(2)）。但 R14-V01 是在这些正中产生的回归。
3. **基线 fresh 全绿**：build exit0 0 errors；Core **1878 passed / 0 failed / 0 skipped**；CoordinateGate PASS 189 files；LevelIdGate PASS 170 files；capability current；隔离 `--validate-data` exit0 `levels=50 … crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（2-5 仍 KNOWN-REJECT）。
4. **官方 R164 双窗 fresh**：800×600 与 1280×720 -Wide 均 **79 PASS / 0 FAIL** exit0（含 Round28 新 Scene G/I/J/K）。其 Scene G/I 的 z 断言只比较 actor 内部（head vs body/ordinary/plant），**没有**比较同排 projectile/mower/hit 层，故抓不到 R14-V01（与 RL13 指出的「官方探针把自身字面映射写成期望」同型）。
5. **前 13 轮视觉回归（12 个官方视觉探针 ×2 窗，主仓官方 runner）**：24 次首跑 23 次 exit0、每窗 700 checks；唯一 `r14vis_127_169` 首跑 exit1 报 A23（截图差包围盒变为全窗 x=12,y=0,w=1266,h=712 count~89635——明显的全屏瞬时差），**同 tag 重跑隔离** `r14vis_127_169b` exit0 **189/0** 且 BBOX 与 RL13 的 127_169 完全一致（ghost x=597..679 82×92）。按 harness 瞬时假阴性记录，不当作产品 FAIL；其余 12 项全绿。
6. **R129 多 seed fresh 8/8 全绿**：default 404/0、1618033988 404/0、987654321 408/0、HD 424243 412/0，各 × 两窗，全部 exit0、fail=0。

## 1. 实跑基线（HEAD 0b0d1f4，本轮 fresh）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| build `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，0 errors（77 warnings） | `work/r14vis/build.log` |
| Core `dotnet test tests\PVZGodotZP.Core.Tests\… --no-build` | exit0，**1878 passed / 0 failed / 0 skipped**（20s） | `work/r14vis/core.log` |
| CoordinateGate | exit0，PASS 189 files scanned | `work/r14vis/coordinate.log` |
| LevelIdGate | exit0，PASS 170 files scanned | `work/r14vis/levelid.log` |
| capability `--check` | exit0，`capability report is current` | `work/r14vis/capability.log` |
| `--validate-data`（隔离 APPDATA，headless） | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r14vis/r14vis-validate-data.log` |
| 1-1 `--selftest` headless | exit0：`LEVEL SELFTEST done passes=239 failures=0` | `work/r14vis/r14vis-selftest.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0：`GOLDEN SAVE SUMMARY pass=30 fail=0`（2-5 KNOWN-REJECT） | `work/r14vis/r14vis-save-golden.log` |
| HEAD / 开工状态 | `0b0d1f40393a466896c02fa2baa30146bcfe7b23`；`git status --porcelain` 空 | `work/r14vis/head.txt`、`status-before.txt` |

脚本 `work/r14vis/baseline-more.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP，`PVZ_EN_DIR`/`PVZ_CN_DIR` 指原版目录）。

## 2. 官方真窗 R164（本轮 fresh 双窗）

| Tag | 窗口 | 结果 | 日志 |
| --- | --- | --- | --- |
| `r14vis_burn43` | 800×600 | **79 PASS / 0 FAIL**，exit0 | `runs/r14vis_burn43/run.log` |
| `r14vis_burn169` | 1280×720 `-Wide`（visible 1066×600） | **79 PASS / 0 FAIL**，exit0 | `runs/r14vis_burn169/run.log` |

- 官方 runner `work/r142-chooser-rerun.ps1`，Scene=`res://src/Dev/R164BurnReview5Probe.tscn`，en、HD off、非 headless；两窗 `R164 BURN SUMMARY tag=… pass=79 fail=0`；`work/r14vis/r14vis_burn43.out`、`r14vis_burn169.out`。
- Scene G（mower T+51）原文：`… z dancer=23/24-1 backup=25/24+1 generic=22/21+1 plantsOld=20 plantsNew=20 …`；Scene I（normal death，含旧/后种 P_01）：`ordinaryBodyZ=21 ordinaryHeadZ=22 dancerBodyZ=24 dancerHeadZ=23 oldPlantZ=20 newPlantZ=20 dancerHeadIndex=36 newPlantIndex=34`。
- Scene J（Ladder RNG）：`actual=17668866880123566759 expectedTwo=17668866880123566759 expectedOne=17668867979635194970 before=17668869079146823181 speed=0.267 expectedSpeed=0.267`；`ticks=50 removed=False`；`ticks=51 removed=True`。
- Scene K（Snorkel Walking）：T `squash=True phase=Dying removed=False immediate=False hp=0 kills=1/0 mower=Running head=False arm=False cues=0/0`；T+50 `ticks=50 removed=False`；T+51 `removed=True ticks=51 head=True arm=True headNode=reanim/Zombie_snorkle_head.png/g0 armNode=particles/ZombieArm.png/g0 cues=0->2`。
- Scene H（R12-M01 回归）：`newCues=[mower,mower_splat]`、`shield=0/0`、`squash=True phase=Dying kills=1/0`（无 shield_hit）。

## 3. 新 FAIL — R14-V01：Dancer/Backup 高位 z 槽压过同行 projectile / mower / hit 层与 rising Squash

### 3.1 [S] 源版真实层序（判据）

- `ConstEnums.h:976-988`：`RENDER_LAYER_ROW_OFFSET=10000`、`PLANT=302000`、`ZOMBIE=303000`、`PROJECTILE=305000`、`LAWN_MOWER=306000`、`PARTICLE=307000`。
- `Zombie.cpp:244-245` 普通 `aRenderOffset=4`；`:651-653` `ZOMBIE_DANCER aRenderOffset=8`；`:669-671` `ZOMBIE_BACKUP_DANCER aRenderOffset=8`；`:898` `mRenderOrder=MakeRenderOrder(aRenderLayer,mRow,aRenderOffset)`；`Board.cpp:477-479` `row*10000+layer+offset`。
- `Zombie.cpp:3539` DropHead 常规 `mRenderOrder+1`；`:3558-3561` 仅 Dancer 为 `mRenderOrder-1`（Backup 无此特例）；`:3836` DropArm `mRenderOrder+1`。所以 row2：普通 body **323004** / 普通 head **323005** / Dancer head **323007** / Dancer & Backup body **323008** / Dancer arm & Backup head **323009**。
- `Projectile.cpp:964` projectile `MakeRenderOrder(RENDER_LAYER_PROJECTILE,mRow,0)`=**325000**+row；`LawnMower.cpp:38` mower `RENDER_LAYER_LAWN_MOWER`=**326000**+row；`Plant.cpp:1523` Squash 进入 SQUASH_RISING 设 `mRenderOrder=MakeRenderOrder(RENDER_LAYER_PARTICLE,mRow,0)`=**327000**+row。
- 源 strict 链（row2 绝对）：`plant 322505 < ordinary body 323004 < ordinary head 323005 < Dancer head 323007 < Dancer body 323008 < Dancer arm/Backup head 323009 < projectile 325000 < mower 326000 < rising Squash 327000`（本席探针 S1 PASS）。僵尸挂接命中粒子由 `Zombie::Draw` 在 body 之后画（`ProjectileParticleLayerRules.cs:10-14` 引用 `Zombie.cpp:6344`），无僵尸的 splat 用 projectile `mRenderOrder+1`（`Projectile.cpp:935` 引用），都高于 body。

### 3.2 [D] 端口 Round28 实际与回归机制

- `ActorRenderOrderRules.cs:39-69`：新 `HighOffsetZombieSlot=4`、`IsHighOffsetZombie`（Dancer 或 BackupDancer）；`BattleZIndex` 对它们给 `row*10+4`；`ParticleSlot=3` 原为 grave-rise / rising Squash；`DropHeadLimbZOffset` Dancer=-1（head=3）、其它 +1。`PlantZombieActors.cs:3115` 改用该纯规则；`:3188/3244` arm 等仍 +1 → **arm/Backup head=slot5**；`:2946` AshCorpse 也改用 `BattleZIndex`（Dancer/Backup 灰尸同 +4）。
- 但端口压缩槽的既有占用（`ProjectileRowLayerRules.cs:25-30`、`ProjectileParticleLayerRules.cs:26-27`、`HealthOverlayRules.cs:18-28`）：`+0` plant，`+1` ordinary zombie，**`+2` mower / armor-drop & limb particle / hit particle / projectile / splash**，`+3` grave-rise / rising Squash（=本处 Dancer head 新槽），`+4` dust/stage particle（=Dancer/Backup body 新槽），`+5/+6` health overlay。
- **于是**：Dancer/Backup body(4) 与 Dancer head(3) 都 **大于** 同行 projectile/mower/hit(2)；arm/Backup head(5) 更大于；rising Squash(3) 小于 Dancer body(4)。Round28 的备注只说了「+3/+4 与粒子/尘土 band 的 tie 是既有压缩限制」，**漏了它同时越过 +2 的整个 projectile/mower/hit band（不是 tie，是严格反向）**。
- 受影响范围（已路由）：`2-8.json`、`2-9.json`、`2-10.json` 的 allowedZombies/waves 含 `DANCING_ZOMBIE`（4-5.json 的 vase 内容列表也有 `{"kind":"zombie","zombieId":"DANCING_ZOMBIE","count":1}`），所以不是 dataOnly/未路由边界；普通 2-8/2-9/2-10 真打就会遇到（Dancer 同行有豌豆、mower、Squash 都常见）。
- 另：`Plant.cpp:1523` 的 rising Squash 是 `RENDER_LAYER_PARTICLE`，本应高于 Dancer body；`LawnMower.cpp` 的 mower 应压住所有僵尸。两者现在都被 Dancer/Backup 压。

### 3.3 [P] 独立真窗探针（fresh work-only，`work/r14vis/repo` = git archive HEAD 0b0d1f4）

- 探针：`work/r14vis/repo/src/Dev/R141VisualAuditProbe.cs/.tscn`（只在 work-only 副本；真实 `LevelScene.tscn 1-1`、`Engine.TimeScale=0`、`rt.Step()` 100Hz 逐 tick、Windows 非 headless、隔离 profile、en、HD off、seed 20261213）。runner `work/r14vis/probe-runner.ps1`（由 RL13 runner 复制，root/project 指 r14vis repo + Extra 透传；assets_local 从主仓复制进 work-only repo）。
- 结果：`runs/r14vis_probe43c/run.log`（800×600）与 `runs/r14vis_probe169/run.log`（1280×720 -Wide，visible 1066×600）均 **pass=28 fail=9** exit1；归一化语义 38 行 0 diff（`work/r14vis/probe43c.norm.txt`、`probe169.norm.txt`）。9 条 FAIL 全为 V01 断言（`V01a…V01j`，其中编号跳 V01e，9 条）。
- **FAIL 原文（两窗同）**：
  - `V01a Dancer body … dancerBodyEff=29 projLayerEff=27 source=[303008 < 305000]`
  - `V01b Backup Dancer body … backupBodyEff=29 projLayerEff=27 source=[303008 < 305000]`
  - `V01c Dancer body … dancerBodyEff=29 hitLayerEff=27`
  - `V01d Dancer head … dancerHeadEff=28 projLayerEff=27 source=[303007 < 305000]`
  - `V01f Backup head … backupHeadEff=30 projLayerEff=27 source=[303009 < 305000]`
  - `V01g Dancer head … dancerHeadEff=28 hitLayerEff=27`
  - `V01h same-row mower 306000 must be ABOVE Dancer body … mowerEff=27 dancerBodyEff=29 source=[306000 > 303008]`
  - `V01i mower-path Dancer head 303007 / arm 303009 must be BELOW same-row projectile layer … headEff=28 armEff=30 projLayerEff=27`
  - `V01j raised Squash … squashEff=28 dancerBodyEff=29 source=[307000+row > 303008]`（guard=126 到 state=3 RISING）
- 对照 PASS：`A0` projectile layer eff27、hit layer eff27；`A2` 普通 Z_01 body eff26 < 27；`C1` 普通 Z_01 + P_18 RISING：squashZ=23 > ordinaryZ=21；`B2` Dancer mower T+51 head=23 arm=25（head 仍高于普通 body21）；`A3/A4` Dancer head23 > ordinary body21/ordHead22/oldPlant20/newPlant20，< Dancer body24/Backup body24；Backup head25>Dancer body24。
- 实测原始行：`A_PRE ord=rel=21 eff=26 dancer=rel=24 eff=29 backup=rel=24 eff=29 oldPlant=rel=20 eff=25`；`A_DROP lethal=True/True/True ordHead=rel=22 eff=27 danHead=rel=23 eff=28 danArm=none bakHead=rel=25 eff=30 limbs=particles/ZombieDancerHead.png:z23:age0:g90|particles/ZombieBackupDancerHead.png:z25:age0:g90`；`B_PRE mower=rel=22 eff=27 dancerBody=rel=24 eff=29 projLayerEff=27`；`B_END removed=True ticks=51 limbs=particles/ZombieDancerHead.png:z23:age1:g0|reanim/Zombie_Jackson_outerarm_hand.png:z25:age1:g0`。
- 截图（窗口级 PNG，供复核；定序依据是上述严格数值）：`runs/r14vis_probe43c/r14vis_probe43c_{a_dancer_head_after_drop,b_mower_dancer_t20,b_mower_dancer_t51,c_dancer_rising_squash,e_snorkel_walking,e_snorkel_intopool}.png` 及 `runs/r14vis_probe169/` 同名。
- 最小复现：fresh 1-1 Battle，row2，AI off：`Z_01@330 / Z_09@300 / Z_10@360` 后 `Z_09` actor.ZIndex=24 → `ApplyDamage(Normal,10000)` → `ZombieDancerHead` z23，而 `ProjectileLayerRow_2`/hit/mower 有效 z=27（Actor body 有效 29）→ 断言源严格序失败。第二条：`Z_09@350` + `P_18@360` 等 RISING → squash z23 eff28 < Dancer body 24 eff29。命令：`work/r14vis/probe-runner.ps1 -Tag <新名> -Locale en -Resolution 800x600 -Scene res://src/Dev/R141VisualAuditProbe.tscn -TimeoutSec 300 -NoBuild`（-Wide 则 1280x720）。
- 定级：G6「层、阴影…逐对比较」+ FIDELITY_GATES §4「视觉/坐标/宽屏派必须找新 FAIL」。这是 Round28 直接改 `BattleZIndex`/Dancer 槽造成的**新回归**（RL13 的修复建议原话是「增/重排压缩槽…使 Dancer head 高于一切 plant、普通 zombie body/head，并低于自己/Backup body」；实现选了已被 projectile/mower/hit/particle 占用的 +3/+4/+5，没检查新邻居）。**不是**把旧 UNVERIFIED 转正。

## 4. Round28 三项修复的正面对照（均 PASS）

### 4.1 R13-V01 的特定对序已修

- 官方 R164 Scene G（T+51）与 Scene I（normal death）双窗 PASS；本席探针 A3/A4 PASS：Dancer head=23 > ordinary body21 > plant20、> ordinary head22、> old/new plant20；< Dancer body24、< Backup body24；Backup head=25 > Dancer body24（源 Backup 无 −1：303009>303008）。后种 P_01 为 z20（与 Dancer head 差 3，非 tie）。**此对序结论只覆盖 actor 之间；与 projectile/mower/hit/Squash 的翻车见 §3。**

### 4.2 R13-M01 Snorkel mower（Walking + IntoPool）

- 探针 E1–E3 双窗 PASS（Walking 与手动置 `SnorkelPhase.IntoPool` 各一轮）：T `squash=True phase=Dying removed=False immediate=False hp=0 head=False arm=False cues=0->0`；T+50 `ticks=50 removed=False head=False arm=False`；T+51 `removed=True ticks=51`，`head=reanim/Zombie_snorkle_head.png:z22:g0`、`arm=particles/ZombieArm.png:z22:g0`、`cues=0->2`。
- E4 非 Mower lethal（Normal 10000）：`died=True removed=True immediate=True squash=False head=True arm=False` —— 「不是 Mower 不走 MowDown squash、仍 RemoveRequested+ImmediateBodyRemoval」成立。注：`HeadDropped` 标志在源版 `UpdateDamageStates`（`Zombie.cpp:3911-3936`，`mBodyHealth < max/3` 即 DropHead）先置 true 属既有实现；本席不断言该标志、也没把它当本轮新 FAIL（非 Round28 引入）。
- 官方 Scene K 双窗 PASS（Walking）：见 §2 原文。修复路径 `ActorInstance.cs:1078` `if (!mowerKill && … snorkel && SnorkelPhase is Walking or IntoPool)` 与源码一致（源 `PlayDeathAnim 8923-8927` 只在普通死亡；MowDown 8625-8652 直接加 LAWN_MOWERED_ZOMBIE → 51 tick）。

### 4.3 R13-D01 Ladder null-walk RNG

- 探针 D0–D3 双窗 PASS：Z22 fixture `alive=True shield=500/3 walkNull=True`；`ApplyDamage(1800,Mower)` 后 `actual=17668866880123566759 == expTwo(NextFloatRange(.14)+NextBelow(2)) != expOne 17668867979635194970 != before 17668869079146823181`，`speed=0.267 == 0.23+roll`，squash=True；T+50 ticks50 not removed；T+51 removed ticks51。与官方 Scene J 完全一致。
- 静态边界（未当 FAIL）：`WalkerComponent.RollStopEatingForDeath:683-685` 仍 `if (walk is null) return;`（且 eater 分支 :237-243、TangleKelp :252 同样只在 ActiveWalk 非空时 roll）。若未来路由 5-x 的 walk=null dataOnly（Z_22 Ladder 等）吃到一半被致死，源 StopEating→StartWalkAnim(20) 会 PickRandomSpeed+Rand(2) 而端口 0 draw；当前 1-1..4-10 的 allowedZombies 均为 walk!=null 类型（本席只查了 4-1..4-10；5-x 仅数据里出现），故只是 dataOnly/未路由残项，不计本轮新 FAIL，留作后续边界。

## 5. 旧视觉回归 fresh 双窗矩阵（官方 runner，主仓，全新 tag/profile）

| Probe | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| R151 SplitStarDigger | 60 / 0 | 60 / 0 |
| R160 World4YetiReplay | 47 / 0 | 47 / 0 |
| R161 Rake | 33 / 0 | 33 / 0 |
| R162 OrdinaryRake | 14 / 0 | 14 / 0 |
| R163 RakeBobsled | 9 / 0 | 9 / 0 |
| R159 World4Level410 | 61 / 0 | 61 / 0 |
| R141 Fog | 67 / 0 | 67 / 0 |
| R131 HitFxLayer | 103 / 0 | 103 / 0 |
| R142 ChooserStore | 37 / 0 | 37 / 0 |
| R127 ThreepeaterPreviewEdge | 189 / 0 | 188 / 1 → 重跑 189 / 0 |
| R155 PogoMagnet | 29 / 0 | 29 / 0 |
| R153 Pumpkin | 51 / 0 | 51 / 0 |
| **每窗合计** | **700 / 0** | **700 / 0**（用 127_169b 重跑值） |

- 24 run 首跑 23 exit0；`runs/r14vis_127_169/run.log` exit1，唯一 FAIL `R127 FAIL A23 … detail=grid=x=12 y=0 x1=1278 y1=712 w=1266 h=712 count=89622 ghost=x=12 … count=89635`：diff 包围盒骤然变全窗（BODY 只有 55×68）、所有 ghost/grid/data 截图同轮一起全屏差，说明是截图基线与目标间发生全屏瞬态（探针自身 Capture 基线时序/加载 fade）而非 THREEPEATER 预览几何回归（同轮 bodyBBox 仍正常 55×68）。同 tag 独立重跑 `r14vis_127_169b`（单独、无并发）exit0 **189/0**，BBOX `shell=empty body=x=609 y=211 x1=664 y1=279 w=55 h=68 ghost=x=597 y=187 x1=679 y1=279 w=82 h=92 grid=x=603 y=199 x1=685 y1=291 w=82 h=92` 与 `r13vis_127_169` 逐字同 → 按瞬时 harness 假阴性记录。**若严格按首跑则 1 条 FAIL 待复现；本席重跑未复现，不当作产品 FAIL。**
- 逐 run 日志 `runs/r14vis_<probe>_{43,169}/run.log`；汇总 `work/r14vis/matrix-results.txt`（以 MATRIX_DONE 结束）；矩阵脚本 `work/r14vis/matrix.ps1`。全部真窗 Windows 非 headless、en、HD off、非全屏、默认 seed 20261213。
- 这 12 个是 RL11/RL12/RL13 同口径视觉回归集，**不是前 13 轮全部探针**；未跑项不计 PASS。

## 6. R129 多 seed 双窗（8/8 全绿，exit0，fail=0）

| Seed / 配置 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| 20261213 (default) | 404 / 0 exit0 | 404 / 0 exit0 |
| 1618033988 | 404 / 0 exit0 | 404 / 0 exit0 |
| 987654321 | 408 / 0 exit0 | 408 / 0 exit0 |
| 424243 (HD on) | 412 / 0 exit0 | 412 / 0 exit0 |

- 8 个 run 全部 exit0、fail=0；汇总 `work/r14vis/r129-results.txt`（以 R129_KEY_DONE 结束）；逐 run 日志 `runs/r14vis_r129{def,s1618,s987,hd424243}_{43,169}/run.log`。runner `work/r13vis/r13vis-runner.ps1`（官方 runner 复制 + Extra 透传 `--seed=`），脚本 `work/r14vis/r129-matrix.ps1`。

## 7. 未验 / 限制（不计 PASS）

- 未跑前 13 轮全部探针（仅上述 12 视觉探针×2 窗 + R164 + R129 8 run + 独立 probe）；中文/zh-Hans、全屏、1920×1080、高倍速/长跑、自然完整对局 **带 Dancer/Backup 的 2-8/2-9/2-10 全波** 未跑；未覆盖 Dancer 的 burn/chomp/eaten 等其他掉头入口（都走 `DropHeadLimbZOffset`，静态同风险）；未覆盖 `AshCorpse` 新 z 的像素级；未覆盖 high-offset 与 dust/stage particle 的 tie（源 307000>303008，现 +4 tie 由树序决定；文档已承认该类 tie）。
- 未运行原版 EN 1.0.0.1051 exe 或录像；[S] 为本地 PvZ-Portable 源；[O] 二进制/原版执行未新做（沿用项目归档证据口径）。
- 层序结论依据 [S] 完整数序 + [D] 端口 ZIndex + [P] 节点有效 ZIndex 与 Godot 同 Z 树序；**V01 的数值是严格不等式（29>27 等），不依赖同 z 树序**。截图仅窗口级，未做逐像素 alpha 合成定序（RL13 的像素法也不必要于此）。
- E4 只断言 non-Mower lethal Snorkel 的 RemoveRequested/ImmediateBodyRemoval/!MowerSquashStarted；`HeadDropped` 标志（源 UpdateDamageStates 先 DropHead）未断言，不把它算新 FAIL。
- 未复跑其他席位的独立 probe；不重复认领 DATA/MECHANISM 席结论。同轮三席结果请 lead 汇总。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 主仓：`HEAD=0b0d1f40393a466896c02fa2baa30146bcfe7b23`；本席唯一新增 `D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW14_VISUAL_R141.md`；未 commit、未改 production/test。
- 基线：`work/r14vis/build.log`、`core.log`、`coordinate.log`、`levelid.log`、`capability.log`、`r14vis-validate-data.log`、`r14vis-selftest.log`、`r14vis-save-golden.log`、`baseline-more.ps1`、`head.txt`、`status-before.txt`。
- R164：`work/r14vis/r14vis_burn43.out`、`r14vis_burn169.out`；`runs/r14vis_burn43/run.log`、`runs/r14vis_burn169/run.log`。
- R129：`work/r14vis/r129-matrix.ps1`、`r129-results.txt`；`runs/r14vis_r129{def,s1618,s987,hd424243}_{43,169}/run.log`（8 run）。
- 视觉矩阵：`work/r14vis/matrix.ps1`、`matrix-results.txt`；`runs/r14vis_<probe>_{43,169}/run.log`（24 run；R127 169 重跑 `runs/r14vis_127_169b/run.log`）。
- 独立探针：`work/r14vis/repo/src/Dev/R141VisualAuditProbe.cs`、`.tscn`（只在 work-only 副本）；`work/r14vis/probe-runner.ps1`、`probe-build1/2/3.log`；`runs/r14vis_probe43c/run.log`（28/9）、`runs/r14vis_probe169/run.log`（28/9）；`work/r14vis/probe43c.norm.txt`、`probe169.norm.txt`（各 38 行、0 diff）；截图见 §3.3。
- [S] 锚点：`ConstEnums.h:976-988`；`Lawn/Zombie.cpp:244-245,651-671,898,3539,3558-3561,3836,3911-3936,6754-6798,8625-8652,8923-8927`；`Lawn/Board.cpp:477-479`；`Lawn/LawnMower.cpp:38`；`Lawn/Projectile.cpp:964`；`Lawn/Plant.cpp:1523`。
- 端口锚点：`src/Actors/ActorRenderOrderRules.cs:36-69`；`src/Presentation/Actors/PlantZombieActors.cs:2946,3115,3244`；`src/Core/ProjectileRowLayerRules.cs:25-30,71`；`src/Core/ProjectileParticleLayerRules.cs:26-27,71`；`src/Core/HealthOverlayRules.cs:18-28`；`src/Actors/ActorInstance.cs:968,1071-1088`；`src/Actors/ActorSimulation.cs:541-603,636-668`；`src/Actors/WalkerComponent.cs:681-692,776-799,845-861`；`src/Data/GameData/actors.json`（Z_01/Z_09/Z_10/Z_12/Z_22）；`src/Data/Levels/{2-8,2-9,2-10,4-5}.json`。

## 9. 判定

**视觉 / 坐标 / 宽屏（本席、本轮已跑范围）：FAIL — 新坐实 `R14-V01`（Round28 Dancer/Backup 高位 z 槽 3/4/5 越过端口 +2 的同排 projectile / mower / hit-particle 层，且 Dancer body 越过 rising Squash；源 303008/303007/303009 < 305000 < 306000 < 307000+row）。** Round28 对 R13-V01 特定 actor 对序、R13-M01 Snorkel mower、R13-D01 Ladder RNG 的修复经 fresh 双窗独立探针与官方 R164 79/0×2 成立；基线 / 12 探针×2 窗视觉矩阵（R127 wide 首跑瞬时假阴性重跑 189/0）亦绿。但 R14-V01 是 Round28 直接引入的可见回归且在已路由关卡 2-8/2-9/2-10（及 4-5 vase 列表）可遇到，**不能签发布 PASS**；请 lead 合并三席后打回修复并重跑三位独立验证。修向（只建议，本席不改）：不要复用已被 projectile/mower/hit/particle/health 占用的 +3/+4/+5 槽；把 source 的 zombie 子层 offset（4/8 及 Dancer head −1/arm +1）纳入统一的 row band 重排/扩容，保证 Dancer head/body/arm 仍**严格低于**同排 projectile/mower/hit/rising Squash，且高于一切 plant/ordinary zombie/ordinary head；改后必须加「high-offset body/head/arm vs ProjectileLayerRow、HitFx layer、mower、rising Squash」真窗断言，防止再次只对 actor 内部断言。
