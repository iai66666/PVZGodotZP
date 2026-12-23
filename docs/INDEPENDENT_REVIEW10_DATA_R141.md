# W4 独立验证 #10 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review10-data（fresh 第十轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告。其他同轮席位新出现的两份未跟踪报告不是本席产物。
> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review。
> 受审快照：D:/all/项目/PVZGodotZP，HEAD=e291b6bcd9ec9031680ca3b98f085914a03feadf（e291b6b，Round20 修第九轮 review：死亡清 attached surprise、lethal 比盾0帧、Z06 mowerSquash 单派发）。开工时 git status --short 为空（收尾时仅三份第十轮未跟踪报告）。
> 时间：2026-12-24 05:44–05:57 +08:00。en、非全屏；默认 seed=20261213、HD off；800×600 与 1280×720 -Wide（visible 1066×600）双窗。
> 口径：[S]=本地 D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src；[P]=本席本轮新 tag/隔离 profile 实跑、独立复算或 work-only 真窗探针。未运行 EN 1.0.0.1051 exe、未新做 [O]。
> 证据根：D:/all/项目/DSH工作区（work/…、runs/… 相对此根；仓内路径相对 D:/all/项目/PVZGodotZP）。已读 FIDELITY_GATES、USER_BUG_LEDGER_W1_W3 全 440 行、前九轮报告（DATA 全文/结论，RL9 三席以及前轮 MECH/VIS 的结论与相关项）、W4_REVIEW9_ATTACHED_DEATH_MOWER_R170、W4_ROUND19_ATTACHED_SURPRISE_R169、W4_REVIEW8_NEWSPAPER_SURPRISE_R168、W4_GOLDEN_RECORD_R141、W4_LEVEL410_R141。

## 0. 结论（先给 lead）

**FAIL（本轮数据/交互席发现 1 条与 Round20 新 mowerSquash 直接相关的新产品缺口 R10-D1）。** Round20 的 R9-V、R9-V2 以及 Z_06 51-tick 压扁/单次派发/attached surprise 主链经 fresh 双窗 R164 63/0 确已生效；golden、Core、数据、全预览也绿。但 R9-M01 的修复只复制了 Z_01 通用 mowerSquash 数据，漏了源普通 MowDown 对 NEWSPAPER 的类型特判：**命中当 tick 应即 DropHead(0) 并产生 ZOMBIE_NEWSPAPER_HEAD 两 emitter，端口直到 T+51 UpdateMowered 才掉头/掉臂；T+51 还错发了 generic MoweredZombieHead/ZombieArm 图，未用报纸左臂图覆盖。** 这不是探针假设问题，[S] 与端口静态逐行、[P] 真窗状态/粒子双窗均一致确认。

**整体仍不能签发布 PASS**：除 R10-D1 外，既有未证清单仍在（5-1..5-10 未迁移、4-10 自然全流程 E2E、W4 全互动矩阵、W1–W3 全旧探针等，见 §6）。本节不是给整体背书。

关键 fresh 数：
- build exit0（0 errors）；Core **1867 passed / 0 failed / 0 skipped**；capability current；CoordinateGate PASS 189 files；LevelIdGate PASS 170 files。
- 隔离 validate-data exit0：levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0；隔离 1-1 selftest **239/0**。
- save golden **pass=30 fail=0** exit0（30 个 PASS 行 + 1 个已知 2-5 reject）；tests/fixtures/saves 自 f8f3ec5 至 HEAD diff 为空。
- 官方 R164 双窗均 **63 pass / 0 fail**；本轮独立 work-only 真窗 R10DataMowerProbe 双窗均 **1 pass / 4 fail（4 条同根 R10-D1）**。
- 全 40 关预览 × 两窗：**80/80 exit0、80 PNG、39 有街景（2-5 正确无街景）**；PREVIEW_LINE_DIFF=0 ... BAD=0；按 [S] 复算两窗 PREVIEW_43/169 issues=0。全 50 关身份/160 波预算/chooser/奖励/街道容量 0 diff；7 条既有 allowedZombies 差异仍在，不算通过。
- 交互/特殊回归 fresh：R142ChooserStore 37/0×2；R137StoreWide 61/0（wide）；R129 default 404/0×2；R159 4-10 61/0×2；R160 Yeti replay 47/0×2。R129 新 seed 1618033988 双窗 402/2，仅探针自设边界假设误报（R10-P1，非产品 FAIL，见 §4.3）。

### 本轮换的方法（相对前九轮的增量）
- 没有停在 R164 63/0：读新增断言后发现它只查 squash 标志、时长、kills、surprise，没有检查源普通 MowDown 对 NEWSPAPER 的 DropHead/粒子类型。用 git archive HEAD 的 work-only 真窗副本新增 R10DataMowerProbe，在真实 1-1 Battle 的 READY mower、满血 270/满盾 150 Z_06 上逐阶段读 HeadDropped/ArmDropped 与全局 LimbParticleNode 的 Definition.Image，并对照 [S] 8625-8650、DropHead 3562、SetupReanimForLostArm 3828-3848。
- 独立解析 actors.json，逐字段（除 evidence 文本）比对 Z_06.mowerSquash 与 Z_01.mowerSquash，确认复制完全一致（json 结构 0 diff）；同时把 Z_06 自身已有 damageStates 的报纸头/左臂粒子与通用 mowerSquash 粒子对照，定位“数据看似完整但类型粒子错”的根因。
- 全部 fresh tag r10data_*、独立 APPDATA/LOCALAPPDATA/TEMP/profile；不引用旧轮 PASS 行。R129 另用此前九轮未用过的 seed 1618033988。

## 1. FAIL 明细 — R10-D1（Round20 新 mowerSquash 遗漏 Newspaper 类型 DropHead 与粒子选择）

### 1.1 源 [S] 到端口映射

1. [S] Lawn/Zombie.cpp:8625-8626：普通（非 Puff）MowDown 先 DropShield(0U)、DropHelm(0U)；:8635-8638 对 ZOMBIE_NEWSPAPER（或 BALLOON）在同一调用栈立即 DropHead(0U)；:8645-8650 才 AddReanimation(REANIM_LAWN_MOWERED_ZOMBIE)、mAnimRate=8、mIsAttachment=false、PLAY_ONCE_AND_HOLD、phase=MOWERED、DropLoot()。故 DropHead 是命中 tick 的同步副作用，不是 51 tick 后。
2. [S] Lawn/Zombie.cpp:7564-7590（DropShield NEWSPAPER）：StopEating、phase=MADDENING、PlayZombieReanim("anim_gasp", hold, 10, 8)、DetachShield、盾纸粒子、FOLEY_NEWSPAPER_RIP、AddAttachedReanim(-11,0,Zombie_surprise)。所以 DropHead 时 mZombiePhase 已是 MADDENING，mHasHead 仍真、ShieldType 已清。
3. [S] Lawn/Zombie.cpp:3493-3505, 3514-3517, 3562-3565：DropHead 对普通 Z_06 可执行；设置 mHasHead=false、隐藏 anim_head/hair/tongue，并因 mZombieType==ZOMBIE_NEWSPAPER 选 PARTICLE_ZOMBIE_NEWSPAPER_HEAD（不是 MOWERED_ZOMBIE_HEAD）。项目现有 actors.json 的 Z_06 damageStates.headParticleExtras 记录该粒子两个 emitter：particles/ZombieHead.png 与 reanim/Zombie_paper_glasses.png；主粒子的 groundOffsetY=90、角度 150..185，也不同于 mowerSquash.headParticle 的 groundOffsetY=0、190..220。
4. [S] Lawn/Zombie.cpp:9293-9301：UpdateMowered 完成时再 DropHead(0)、DropArm(0)、DieWithLoot。此时 mHasHead 已 false，DropHead 完整 no-op；只剩 DropArm。SetupReanimForLostArm :3828-3848 在 MOWERED phase 选 PARTICLE_MOWERED_ZOMBIE_ARM，再对 ZOMBIE_NEWSPAPER OverrideImage(nullptr, IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_LOWER)。正确完成图是报纸左臂 reanim/Zombie_paper_leftarm_lower.png，不是 generic particles/ZombieArm.png。
5. 端口数据：src/Data/GameData/actors.json:7456-7572 的 Z_06.mowerSquash 与 Z_01 功能字段逐项相等（work/r10data-mower-data-check.log：Z06_COPY_FUNCTIONAL_DIFFS 0、evidence 也相等）。通用 mowerSquash.headParticle 是 particles/ZombieHead.png angle190..220/ground0，armParticle 是 particles/ZombieArm.png。
6. 端口行为：src/Actors/ActorInstance.cs:944-987 中 kind=Mower 且 Definition.MowerSquash!=null 时 mowerKill=true，整段普通 DropArm/DropHead 阈值跳过；:623-629 进入 BeginMowerSquash 后直接 return；BeginMowerSquash :1456-1476 只清 pogo/vault，不执行 NEWSPAPER 的 DropHead(0)。因此只到 CompleteMowerSquash :1517-1538 才设 HeadDropped/ArmDropped 与 pending。
7. 呈现：src/Presentation/Actors/PlantZombieActors.cs:3072-3078 的 mowerDrop 分支选/MowerSquash.ArmParticle；:3090-3107 的 mowerDrop 分支选 MowerSquash.HeadParticle 并显式不 spawn headParticleExtras。于是 T+51 只能得到 generic head+generic arm。注意这里不是“只少视觉效果”：HeadDropped 交互状态也晚 51 tick，且类型粒子数据错误。

### 1.2 独立真窗复现 [P]

探针（不在主仓）：work/r10data/repo/src/Dev/R10DataMowerProbe.cs（work-only git archive HEAD 副本，仅新增此探针/.tscn）。场景：真实 LevelScene 1-1，Windows 真窗，默认 seed 20261213，全部 100Hz rte.Step；初始 Z_06 (X=-17,Y=250) row2，hp270/shield150 type2，row2 mower Idle，无其他测试 actor；只 Step 一 tick 触发 Idle→READY mower（命中后 X=-17.058），随后逐 tick。首次读状态即命中 tick（MowerSquashTicks=0），50 步后 ticks=50/updates=100，再 1 步 ticks=51。

| 时刻 | 双窗实测（43=169，除 META/像素坐标外字段相同） | 源期望 |
| --- | --- | --- |
| 命中 tick T | phase=Dying, MowerSquashStarted=True, ticks=0, hp0/shield0 type0, rip 0→1, **HeadDropped=False, ArmDropped=False, headPending=False, armPending=False**；全局新增 limb 图仅 [reanim/Zombie_paper_paper3.png]（盾纸）；view=[] | 同 tick DropShield(0)→rip/盾纸，随后 **DropHead(0) 同步执行**；HeadDropped=true，并新增报纸头两 emitter [particles/ZombieHead.png, reanim/Zombie_paper_glasses.png]（另保留盾纸） |
| T+50 | phase=Dying, ticks=50, updates=100, **HeadDropped=False, ArmDropped=False**；group=[]（51 tick 尚未完成） | 头已在 T 掉下；仅等待 overlay 结束，end 时只掉臂 |
| T+51 | RemoveRequested=True, phase=Dead, ticks=51, head=True/arm=True；beforeGroup=[]，**afterGroup=[particles/ZombieHead.png, particles/ZombieArm.png]**，addedFinal 同此二项 | DropHead no-op；T 时已生成的头/眼镜仍在寿命内；**T+51 新增仅 reanim/Zombie_paper_leftarm_lower.png**（形状参数为 mower arm），不应再增发 generic 头或无覆盖的 generic arm |

- 日志：runs/r10data_mower43/run.log:14,106-114；runs/r10data_mower169/run.log:14,106-114。META 分别 display=Windows, visible=800x600 / 1066x600；HIT 行 :106、T+50 :109、T+51 :110；两条各自 R10DATA MOWER SUMMARY pass=1 fail=4，exit1。
- 探针 4 条 FAIL 是同一根因的四个可核点：D1 命中 tick HeadDropped 应为 true（实际 false）；D2 命中 tick 两个报纸头 emitter 存在（实际只盾纸）；D3 T+51 应有 newspaper lower-arm 覆盖图（实际 generic ZombieArm）；D4 头已提前掉，不应在 T+51 才发 generic head（实际延迟发 generic ZombieHead）。
- 第一方 R164 双窗 63/0 中的 R20 行只打印 squash/phase/hp/shield/kills/puff/surprise，并未读/断言 HeadDropped 或 limb 图，因此 63/0 与上述 FAIL 不矛盾：它验证了 R9-M01 的 squash 时长/单次派发/attached surprise 主链，未覆盖 Newspaper 的 MowDown 类型特判。

### 1.3 判定/影响/最小行动

- **R10-D1 = 产品 FAIL（Round20 新修复的遗漏，非新回归替代原本正确行为）。** 症状在普通 1-1 READY mower 命中的满血满盾 Z_06 即可复现，也适用于所有走普通 MowDown 的 Z_06；不限于罕见 flag。玩家会看到头在压扁全程仍留在身上，T+51 才与通用手臂一起弹出，且弹出的是普通僵尸头/臂图而非报纸头(含眼镜)/报纸左臂；交互层 HeadDropped 晚 51 tick。
- R9-M01 不能按“数据补齐即完全还原”关闭：数据 mowerSquash 帧/时长/单派发是对的，类型 DropHead 与粒子合同仍不等价。建议只按源补类型分派：普通 MowDown 的 NEWSPAPER 在 overlay 前同步 DropHead(0)，选 ZOMBIE_NEWSPAPER_HEAD 两 emitter；UpdateMowered 时头已无、只 DropArm 并用 MOWERED arm + 报纸左臂图覆盖；不要把通用 mowerSquash 的 generic 头/臂直接套给 Z_06。修后需同时加真窗/核心断言（HeadDropped at T、T+51 仅报纸臂图、click interactions 不回退）并 fresh 全量复验。
- RL9 §6.8 已列的 Newspaper DropShield 的 MADDENING/anim_gasp/StopEating 子相位残项本轮未单独重开；本轮新增确认的是 Round20 引入 squash 路径后可直接观察到的 DropHead/粒子类型不等价，不把旧残项冒充新发现。

## 2. 本席 fresh 门禁

| 项 | 实测 | 日志（D:/all/项目/DSH工作区/work/r10data/…） |
| --- | --- | --- |
| build | dotnet build PVZGodotZP.csproj --nologo -v q：exit0，0 errors（本次增量 0 warnings） | build.log |
| Core 全量 | **1867 passed / 0 failed / 0 skipped**，16 s | core.log |
| capability | exit0；capability report is current | capability.log |
| CoordinateGate / LevelIdGate | exit0；189 files / 170 files PASS | coordinate-gate.log、levelid-gate.log |
| validate-data（隔离 env） | exit0；LEVELS OK levels=50 … crossIssues=0 | validate-data.log |
| 1-1 selftest（隔离 APPDATA） | exit0；passes=239 failures=0 | selftest.log |
| save golden | exit0；GOLDEN SAVE SUMMARY **pass=30 fail=0**（30 个 PASS 行） | save-golden.log、golden-stdout.log、golden-stderr.log |

- golden 额外：git diff --exit-code f8f3ec5..HEAD -- tests/fixtures/saves 为空（未改 expected/fixture）；2-5 known-reject 仍 rejected，不是被忽略。
- 主仓未写：本轮读写/构建产生的 evidence、profile、work-only 探针均在 D:/all/项目/DSH工作区/work/r10data 与 runs/r10data_*；主仓新增仅本报告。HEAD 开工时 full status clean；结束时另有 peer 的 INDEPENDENT_REVIEW10_MECHANISM/VISUAL 未跟踪，不属于本席。

## 3. Round20 / Round19 修复正向复核（数据/事件层）

- 官方 R164 BurnReview5 双窗 fresh 均 exit0：**63 pass / 0 fail**。日志 runs/r10data_burn43/run.log:574 wide=False；runs/r10data_burn169/run.log:574 wide=True。两窗关键 R20 行同值：
  - :564 R20/R9-M01 full-shield Z_06 READY mower：squash=True phase=Dying removed=False immediate=False hp0 shield0/0 kills=1/0 puffNodes=0 surprise attached=True pos=-28.058,250 expected同；
  - :566 T+51：removed=True phase=Dead ticks=51 kills=1/0 surpriseNodes=0 surpriseValid=False；
  - :568 R20/R9-V：death PlayDeathAnim 立即清旧 surprise：base=0 beforeDeath=1 atDeath=0 oldQueuedOrInvalid=True cursorBefore=1.344；:569 随后 12 tick 仍 0；
  - :571 R20/R9-V2：hit 前 hp1/shield150，普通 lethal HitsShieldAndBody 150：died=True phase=Dying hp0/shield0/0，base=0 atDeath=0，rip 2→3；:572 随后 12 tick 仍 0。
- 这两个主修复的数据/状态/事件断言本轮 fresh 通过：R9-M01 不再同 tick 双派发/普通死亡/Puff；R9-V 与 R9-V2 的旧 surprise 节点在 death tick 立即离树且不再可见；R9-V 的旧 surprise 在 12 个 dying tick 后仍 invalid。R164 未覆盖的类型 DropHead 遗漏见 §1，不能据此把 R9-M01 写成全项 PASS。
- 未在本轮重做 R131/其它视觉席探针，也没有新 [O] 实机录像；本席不对其结论冒充独立实测。

## 4. 全 50 关数据 / 全 40 关真窗预览 [P]

### 4.1 全量复算
work/r10data-audit.mjs（从 [S] 表/公式独立复算，只改自己的 tag/日志名）分别处理 43/169，两份 console 输出除 wide 参数外相同：
- TABLE defs=33 allowed=33 waves=50 levels=50 plants=49 zombies=33；IDENTITY issues=0 schema={v2:9,v3:41,other:0} caps={true:40,false:1,none:9} routed=40 nextBad=0 rewardBad=0；WAVE_COUNT_DIFFS 0。
- W4_BUDGET_DIFFS 0 wavesChecked=160；W4_CHOOSER_DIFFS 0；STREET_CAPACITY issues=0；PREVIEW_43 issues=0 present=39；PREVIEW_169 issues=0 present=39。
- 4-1→4-2 PLANTERN、4-2→4-3 CACTUS、4-3→4-4 BLOVER、4-4→4-5 taco、4-5→4-6 SPLIT_PEA、4-6→4-7 STARFRUIT、4-7→4-8 PUMPKIN、4-8→4-9 MAGNET_SHROOM、4-9→4-10 seeds=[]、4-10→5-1 CABBAGE_PULT；4-5 pots=[15,20,25] disabled=[[0..5],[0..4],[0..3]] leaf=[0,2,3]；4-10 conveyor 8 项 LILY_PAD25,SEA_SHROOM10,MAGNET_SHROOM5,BLOVER5,CACTUS15,STARFRUIT25,SPLIT_PEA5,PUMPKIN10、start/first/replay=200、slotCap=10 全对。
- 既有 ALLOWED_DIFFS 7（前八轮/RL9 相同，不算通过）：2-5 miss POLE_VAULTING/NEWSPAPER（whack 专用表）；2-8/2-9/2-10 miss BACKUP_DANCER（生成型）；5-8/5-9/5-10 miss IMP（未迁移）。

### 4.2 全 40 关 × 两窗预览
- work/r10data-preview-run.ps1：新 tag r10data_prev_*、每关独立隔离 profile、每窗 40 进程；work/r10data-prev-43.out / -169.out 各 40 行全 exit0、hasLayout=True、hasActors=True；无超时/无异常行。
- work/r10data-prev-compare.mjs → r10data-prev-compare.log：**PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0 exit_ok=true**；2-5 正确无街景；count：1-10=15、2-10=17、3-5=14、3-10=16、4-10=18；39 个有街景关两窗 layout/actors 逐字同。
- 80 PNG 分布在 runs/r10data_prev_*（每关每窗各一）；全量日志、profile 与 PNG 均未写主仓。

### 4.3 R10-P1（仅探针边界假设，不记产品 FAIL）
- 为“新 seed”覆盖另跑 R129PoolPreviewProbe seed=1618033988：43/169 各 **402 pass / 2 fail、exit1**。唯一 actor 是 3-7 的 Z_12#10（SNORKEL_ZOMBIE，street slot col3）：43 pixels=4275 bbox=(647,474)-(722,599)，bottom=599；169 pixels=6183 bbox=(1096,568)-(1189,719)，bottom=719。两窗 boundaryHits=15/17、全部落在底边、rightHits=0；其余 10 关 mix/totals/reopen 均 PASS。
- 原因：src/Dev/R129PoolPreviewProbe.cs:222-235 的 PreviewBoundaryAllowed 只允许“最右列的右边缘接触视口”，把底边任何接触判失败；但 [S] CutScene/PlaceAZombie 没有“底部轮廓不得到视口边界”的规则，底部正是舞台脚底线，合法行的 Snorkel 轮廓到 599/600 是正常贴底。该 seed 只是把既有探针假设不覆盖池角色底边暴露出来（类似 R7-P1 的右边沿 probe-only）。本席未改探针（只读），故这两个 run 保留 exit1，**不写成绿色，也不把它当产品差异**；default seed 双窗均 404/0。
- 这不是 R10-D1 之外的另一个产品 FAIL，但若要引用“任意 seed 全绿”必须说明该 R129 边界假设尚未修。

## 5. 其它 fresh 交互/预览/回归探针

| 探针 | 800×600 | 1280×720 -Wide | 备注 |
| --- | ---: | ---: | --- |
| R164BurnReview5（Round20 主检） | 63/0 exit0 | 63/0 exit0 | §3；附加 R10DataMowerProbe 双窗各 1/4，见 §1 |
| R142ChooserStore | 37/0 exit0 | 37/0 exit0 | 选卡/商店真实交互状态 |
| R137StoreWide | — | 61/0 exit0 | 探针本身仅支持 wide（16:9） |
| R129PoolPreview default seed | 404/0 exit0 | 404/0 exit0 | 预览/mix/重开 |
| R129PoolPreview seed1618033988 | 402/2 exit1 | 402/2 exit1 | R10-P1 探针底边假设；非产品结论 |
| R159World4Level410（Stormy 4-10） | 61/0 exit0 | 61/0 exit0 | 数据/雨雷/传送带专项窗口，不等于自然通关 E2E |
| R160World4YetiReplay | 47/0 exit0 | 47/0 exit0 | 4-10 重玩预览/Yeti 回归 |

- 这些只是各探针当轮断言的 [P]；不把 R159/R160 写成自然整关 E2E，不把 R142 写成所有页面按钮全扫。其它 W1–W3 探针/音频等未全量重跑。
- 证据：work/r10data-extra-summary.txt / r10data-extra-suite.out；runs/r10data_{r142,r137,r129,r159,r160}_*/run.log；work/r10data-extra-suite.ps1。

## 6. 未证 / 仍不能算 PASS（本轮结束状态）

1. **5-1..5-10 未迁移**，只路由 40 关；4-10 从第 0 波自然打到 20/30 波→FINAL_SEED_PACKET→CABBAGE_PULT→Award→持久化→5-1 的完整 UI E2E 仍未做。R159/R160 是专项窗口/fixture。
2. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/香蒲/地刺的完整互动矩阵未全量跑**。本席自己只新做了 Z_06 mower 类型交互（并发现 R10-D1）；其他格子不能因 R164/专项探针绿就判通过。
3. **W1–W3 全套旧探针未全跑**：本轮 fresh 只跑上表、门禁、预览、数据与自己的 work-only 探针；R131、R139/R140、旧 R122/R116 系列、音频 R45/R50 等未由本席重新跑，不能引用旧轮绿当本轮证据。
4. 环境边界：en、非全屏、HD off（仅默认配置），800×600 与 1280×720 -Wide；未跑 1920×1080、zh-Hans、全屏、高倍速长时间。预览全量为 default seed；R129 新 seed 仅额外一次且边界探针 R10-P1 未改。
5. 音频全部 runner --mute，未人耳/波形；本席没有做音频结论。
6. 未运行原版 EN 1.0.0.1051 exe/录屏、未做新 [O]；[S] 是本地 PvZ-Portable GOTY 等价参照，不是实机录像。
7. 既有 allowedZombies 7 条差异仍在（§4.1），不算通过，也不冒充新回归。
8. 既有自列残项未重新判 PASS：Digger aRenderOffset=7 压缩；normal-death 停声时序细节；Newspaper DropShield 的 MADDENING/anim_gasp/StopEating 子相位（RL9 §6.8）；R19 自然 live 断盾后 MADDENING gasp 163>125 tick 的原路径边界（本轮只复跑官方 R164 的 attached follow/寿命，不将定向位移写成自然走动）；Z_23 CATAPULT dataOnly（非新）等。
9. golden 只做全量 manifest 顺序 30/0，未重测单个 case 独立顺序；fixture 未改。
10. R10-P1 的两个 R129 run 为探针自身底边假设红，不能写“全 seed 全绿”；未修改它，也不影响 R10-D1 的独立 FAIL 判定。

## 7. 证据索引与最小行动单

- 门禁：work/r10data/build.log、core.log、capability.log、coordinate-gate.log、levelid-gate.log、validate-data.log、selftest.log、save-golden.log、golden-stdout.log/golden-stderr.log；仓内 build/save-golden-run/stdout.log 为本轮 golden 原始输出。
- 官方探针：runs/r10data_burn43/run.log、runs/r10data_burn169/run.log；work/r10data-extra-summary.txt、r10data-extra-suite.out 与 runs/r10data_{r142,r137,r129,r159,r160}_*/run.log。
- 独立探针（均只在 work-only 副本，非主仓）：work/r10data/repo/src/Dev/R10DataMowerProbe.cs/.tscn；work/r10data/r10-runner.ps1；copy-build-probe.log；runs/r10data_mower43/run.log、runs/r10data_mower169/run.log；work/r10data-mower-data-check.mjs/.log。
- 数据/预览：work/r10data-audit.mjs、r10data-audit-{43,169}-console.log / r10data-audit-{43,169}.log；work/r10data-preview-run.ps1、r10data-prev-43.out、r10data-prev-169.out、r10data-prev-compare.mjs/.log、runs/r10data_prev_*（80 PNG+run.log）。
- 输入 [S]：Lawn/Zombie.cpp:3488-3517,3514-3586,3828-3848,7564-7590,8565-8652,8907-8962,9293-9301；PvZ-Portable 源根 work/pvz_research/_src/PvZ-Portable/src。端口：src/Data/GameData/actors.json:7456-7572；src/Actors/ActorInstance.cs:944-987,1299-1307,1456-1476,1517-1538；src/Actors/ActorSimulation.cs:558-586,620-629,683-702；src/Presentation/Actors/PlantZombieActors.cs:3072-3107；src/Presentation/Reanim/OneShotReanimEffect.cs:32-40,100-125；src/Presentation/Actors/Actor.cs:202-220。

**给 lead 的最小行动单**
1. 把本轮数据席记为 **FAIL（R10-D1）**，不要将 R9-M01 关闭为全项还原通过；主链时长/单派发/attached surprise 已经 fresh 双窗验证，但 NewsPaper 类型 DropHead 与头/臂粒子仍需按 §1.3 修并重新交 fresh 验证。
2. golden、数据、80 预览、Core、R164 主链等绿色可作为其它范围证据保留；R129 新 seed 的 R10-P1 只修正探针边界或删除“任意 seed 全绿”的断言，不能算产品回归，也不能写成 404/0。
3. 保留 §6 未证清单；不要用本轮“未见其它新 FAIL”签整体发布 PASS。
