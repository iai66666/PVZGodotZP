# W5-M3 第二十七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh **w5-m3-review27-visual**（未参与 W5-M3 制作）。Timeline：**tree=tree-e9fc03cd373e4dd5；task=w5-m3-review27**；角度=第二十七轮视觉/坐标/宽屏；报告 docs/INDEPENDENT_W5_M3_REVIEW27_VISUAL_R141.md。
> 项目 **D:\\all\\项目\\PVZGodotZP**；审定 HEAD **feed5c498e8b69aa82c750f1306eea1c37601684**（feed5c4，R128）。开工 git status --short 为空；落盘前只见并行席 docs/INDEPENDENT_W5_M3_REVIEW27_DATA_R141.md（非本席）。本席**未改 production/test/data、未 commit**；仓内只新增本文件（另见同轮其他席产物）。
> 仓外 scratch = work/w5-m3-review27-visual-r141（相对 D:\\all\\项目\\DSH工作区；下文相对路径默认此根）；原版源 = work/pvz_research/_src/PvZ-Portable/src（下称「源」）。
> 已读：docs/FIDELITY_GATES.md 全文；docs/WORLD5_SCOPE.md §2.1/2.3（:27-106）与 §8.11/8.12（:316-317）；docs/W5_M3_R127.md、docs/W5_M3_R128.md 全文；docs/W5_M3_R105..R126 各轮标题/最终门禁行；docs/INDEPENDENT_W5_M3_REVIEW26_VISUAL_R141.md 全文、REVIEW25_VISUAL 结论/证据摘要、全部 1–26 视觉席首行判定。lead 提到的合并文件 **docs/W5_M3_R105-R128.md 仓内不存在**，按前轮惯例读逐轮原文；docs/W5_M3_R128.md diff 与当前 ActorInstance/ActorSimulation/ActorSprite/PlantZombieActors/actors.json 相关行已核对。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R127/R128 近期改动**，**首通**。W5 finished-adventure replay 按 WORLD5_SCOPE.md:316（§8.11）deferred；磁力吸 Z22 Ladder 按 :317（§8.12）defer 到 M4 前；二者未修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十七轮 视觉 / 坐标 / 宽屏席（审定 HEAD feed5c4，首通范围）：本席新 FAIL = 2。**

| 新 FAIL | 严重度 / 门禁 | 归属 | 一句话 |
| --- | --- | --- | --- |
| **W5-M3-R27-VIS-01** | 中（G3 音频时点） | **R128 新写入的 Z22 death 字段** | actors.json:14065 填 fallingSoundTime **0.77**，源 Zombie.cpp:9183-9185 的 **ZOMBIE_LADDER 专属 aFallTime = 0.62**（0.77 只属普通 NORMAL 等分支）。双窗真窗同 seed：rate 29.056255、clipTicks 124，zombie_falling 实际在 DeathTicks **97**（区间 [0.7748336,0.7829048)）触发，按 0.62 应为 **77**，**晚 20 tick（约 0.20 s）**。 |
| **W5-M3-R27-VIS-02** | 中（G1/G2 死亡状态/视觉悬空） | **当前死亡时间线缺口；既有路径，非 R128 回归** | 携盾 Z22 爬已有梯到 Altitude **8.000001** 时被 1e6 Normal 打死：DeathStarted anim_death，但 **Falling=False、LadderClimbActive=True、ComponentOwnsWalk=True**，t1/t10/t20 与整个死亡期间 Altitude 恒 8.000001，直到 removedAt 234（=clipTicks135+99）消失。源 PlayDeathAnim:8976-8979 把 HEIGHT_UP_LADDER 转 HEIGHT_FALLING，UpdateDeath:9085-9088→UpdateZombieFalling:3327-3345 每 tick altitude-1 至 0。尸体一直悬在梯子/坚果上方，未落地。 |

- **R128 主时间线本身成立（不因上面两 FAIL 被抹掉）**：Z22 death data 为 anim_death 36f、rate 24..30、alternative/water 空、hold 100 / pool 10 / fadeAlpha 10、cue zombie_falling。fresh **direct BeginDeath**（新 seed）：rate **26.18857** 恰等 24+NextFloatRange(6)，随后**无条件** NextBelow(100)=**26**，ticks **138**=ceil(36/rate*100)，Rng hash **8940872275321313704 → 8940874474344570126**，与只做这两抽的 clone 完全相等且≠抽前。实际 **partial100→lethal 1e6 Normal**：rate **29.056255**、ticks **124**=ceil(36/29.056255*100)、DeathTicks0/CorpseFade-1、body **anim_death AutoAdvance=false、StartBlend20→首 tick19**；**removedAt 223 = 124+99**，DeathTicks223/CorpseFade0/DeathAnimTime1；alpha **10→1.0、9→0.9、5→0.5、1→0.1**（首次<1 在 fade9，与源 clamp(255*fade/10) 一致）；zombie_falling 恰 1 次；shield0/type0/carry false。
- **R127 partial shield 回归成立**：fresh seed 2026123101 carrying 行走 8t 后 shield500/type3、anim_ladderwalk cursor **2.7734032**、groups **1/2/2/0**；partial100 Normal→shield **400/type3**、carrying、speed **0.79853994 不变**、WalkAnimation/WalkFrame/WalkFrameCursor/WalkLocalFrame/WalkDeltaX 全不变、cursor 仍 2.7734032 且下一 active Step→**3.1200786**、仅 1 条 shield_hit、blend0、groups1/2/2/0。两窗逐字相同的值。
- **5-3 选卡/开局 UI 双窗通过**：真实 LevelScene/真实 pointer；Chooser/Interactive pool35 含 KERNEL_PULT 无 COFFEE_BEAN；800 rootPos **(0,0)**=ContentOffset(800x600)，1280-Wide rootPos **(133,0)**=ContentOffset(1066x600)；两窗 **CHOOSERMAP 完全相同**（开始屏幕点逐项同值），wide CHOOSERLOCAL=x−133。真实 pointer 选 6 卡 bank6/no warning，Start→Battle **waves20 pots15 music grazetheroof cards6 含 KERNEL_PULT**，battle root 保持同一 content offset；两窗 15 盆 3 列，截图目检一致。详见 §5。
- **fresh 官方双窗六跑全绿（本席自跑）**：R105 M3 5-3 **154/0 ×2**；R93 M2 5-2 **142/0 ×2**；R49 M1 5-1 **144/0 ×2**，M1 双窗 DIGEST battle=**9C054AD5209480E2** len=1068，VALUES 91/0 同值。全部 exit0、META timedOut=False；800 首跑内建 solution build 0 errors（1 warning）。详见 §1。
- **fresh 自写 scratch 真窗双窗**：800×600 run w5r27v_800b 与 1280×720-Wide run w5r27v_1280a，各 **33 pass / 6 fail**、各 **6 PNG**；**6 条 FAIL 全部是上述两产品 FAIL 的断言**（VIS-01 三条：字段/0.62穿越/应到tick；VIS-02 三条：命中时状态/20t 不下降/minAlt 不到0）。两窗的 WINDOW、CHOOSERMAP、DEATHDIGEST、CLIMBDIGEST 与全部 6 FAIL 值逐项相同。详见 §3–§4。
- **探针自伤完整披露**：首跑 w5r27v_800a = **32 pass / 7 fail**（保留不删，log 154082 B SHA256 6C4E41CCBA28E294980DB89965D342A672898B5493813A148C7EBEFDF7560FAA）。多出的 1 fail 是本席把 Z22 当有 ActorSprite._shadow 的 pre-shadowVisible 断言；Z22 的 data shadow=null（屋顶 ground shadow 是另一层，_shadow 本来就 null），该断言无效，**不是产品缺陷**。删掉该断言后 800b=33/6；同一 6 条产品 FAIL 在 800a 已全部出现。未为变绿改任何生产/测试/数据。

## 1. 本轮 fresh 官方双窗六跑

命令口径：M3/M1 用 work/r142-chooser-rerun.ps1 -Locale en；M2 沿用前轮同口径的 locale-neutral work/r142-chooser-rerun-r13data.ps1（不注入 --locale/--lang）。首跑 M3 800 内建 dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly；其余五跑 -NoBuild。全 exit0、META timedOut=False。

| 检查 | 结果 | 日志 / 证据（相对 D:\\all\\项目\\DSH工作区） / 字节 / SHA256 |
| --- | --- | --- |
| 官方 R105 M3 5-3 800×600（w5r27vis_m3_800） | exit0；**154/0**；17 PNG；12.363 s；SUMMARY :900 | runs/w5r27vis_m3_800/run.log；169784 B；E83399D0F080ACFF5A9DC94ECD061BAACACDE6220950C8961BD4500C82E893A4 |
| 官方 R105 M3 5-3 1280×720-Wide（w5r27vis_m3_1280） | exit0；**154/0**；17 PNG；14.221 s；:900 | runs/w5r27vis_m3_1280/run.log；169733 B；5F0435B2A888347A59EE1765480ABFFC23ADCB7E3248BD54E7E1DF62365E5F57 |
| 官方 R93 M2 5-2 800×600（w5r27vis_m2_800） | exit0；**142/0**；25 PNG；43.077 s；:3318 | runs/w5r27vis_m2_800/run.log；635178 B；80B2EA25084DF320B8B48D23711F1074FD83F4E37DEA3E4585D2ECBDE58CC5B7 |
| 官方 R93 M2 5-2 1280×720-Wide（w5r27vis_m2_1280） | exit0；**142/0**；25 PNG；45.549 s；:3326 | runs/w5r27vis_m2_1280/run.log；635425 B；BAB2D97D0DD92AB03C6F6F7FEAA9958B14268665C6FE246E71D7E99CE255E725 |
| 官方 R49 M1 5-1 800×600（w5r27vis_m1_800） | exit0；**144/0**；37 PNG；19.101 s；:2414；VALUES :536 91/0 | runs/w5r27vis_m1_800/run.log；428477 B；7D16474D3D2B042EA7B1E1A732B27AD41855864AE92D4DE298A658724992588F |
| 官方 R49 M1 5-1 1280×720-Wide（w5r27vis_m1_1280） | exit0；**144/0**；37 PNG；24.842 s；:2414；VALUES :536 91/0 | runs/w5r27vis_m1_1280/run.log；428490 B；9F6E49FBB4704DF7DC8A9AF3CA95432F84CBF9E978E2863B9C5C21690F306652 |
| 主仓 solution build（M3 800 首跑内建） | exit0；1 warning / **0 errors**；12.21s | runs/w5r27vis_m3_800/build.log；84 B；45379336EDFDF5B78B83DDAEAC8D13D2999F4681E7584836D73028C9184B6AAA |

- 六 log 中 R105M3 FAIL / R93M2 FAIL / R49 FAIL / Unhandled exception / FATAL ERROR 行数均 **0**。
- M3 800 与 1280 的官方 R128 行同号同值：:889 direct setup，:890 direct result（rate=29.03362 expectedRate 同，rand100=28，anim_death，ticks=124，rngBefore=12991526094336354739，rngAfter=expectedAfter 且≠before）；:895 actual setup，:898 actual result（partialOk/initialOk/midOk 全真，rate=27.493103，clipTicks=131，midSteps=10 midTicks=230，removedAt=230=131+99，fallingCueCount=1，cues=[shield_hit,zombie_died,zombie_falling]）。官方 probe:1005 只 pin fallingCueCount==1，未 pin 触发时刻，所以 154/0 不覆盖 VIS-01。
- M1 双窗同值：:258 R49 DIGEST battle=9C054AD5209480E2 len=1068；:536 VALUES potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True（800/1280 相同）。

## 2. 自写 scratch 双窗真窗（本轮 fresh）

- scratch 根：work/w5-m3-review27-visual-r141；scratchproj 为主仓 HEAD 文件的硬链镜像（不含 .git）并链入上一轮 .godot 缓存，仅新增 scratch 探针 W5Review27M3VisualProbe.cs/.tscn。新 seed 2026123100（5-3 UI）/ 2026123101（R128 timeline+R127 partial）/ 2026123102（爬梯死亡），两窗同 seed，不与前轮 2026123xxx 重叠。
- 800/1280 真窗：WINDOW wide=0 visible=800x600 window=800x600 display=Windows（800b:16）；wide=1 visible=1066x600 window=1280x720 display=Windows（1280a:16）。均非 headless，各 6 PNG。

| 探针 / 窗口 | 结果 | 日志 / 证据（相对 D:\\all\\项目\\DSH工作区） / 字节 / SHA256 |
| --- | --- | --- |
| w5r27v_800b 800×600 | exit0；**33 pass / 6 fail**；6 PNG；11.673 s；SUMMARY :700 | work/w5-m3-review27-visual-r141/runs/w5r27v_800b/run.log；153509 B；A874DC7B0B18F35C6CC3BEF1CA729B9570D30E2458D8B8A1D5F37685C2B8E749 |
| w5r27v_1280a 1280×720-Wide | exit0；**33 pass / 6 fail**；6 PNG；8.876 s；SUMMARY :700 | work/w5-m3-review27-visual-r141/runs/w5r27v_1280a/run.log；153740 B；CD8F0623907123C56FB39FCAFCF9C0FE88150FC17EE2ED3A35EED6D88960E470 |
| 首跑保留 w5r27v_800a（探针自伤，§0 已披露） | exit0；32 pass / 7 fail；log | work/w5-m3-review27-visual-r141/runs/w5r27v_800a/run.log；154082 B；6C4E41CCBA28E294980DB89965D342A672898B5493813A148C7EBEFDF7560FAA |
| scratch 探针源码 | 37242 B；独立新写（helper 由前轮视觉探针复制，非主仓文件）+ tscn 197 B | scratchproj/src/Dev/W5Review27M3VisualProbe.cs；SHA256 35D7C1C1355778D0485FB40F3FDBC4A079950D96E6319733BC5616C00CCD7186；tscn C8B5D94586E69E5203638ABD171BE899AEB5DF7076D8F7D45C7BC261FCFC1A1E |
| scratch build | exit0；**0 errors** / 169 warnings；21.58 s | work/w5-m3-review27-visual-r141/runs/w5r27v_800b/build.log；86 B；5EB117100949DC15DF1D25400E3C737BFED48A02631999FA28B55DEF2893A8CD |

- 双窗 800b/1280a 的 **CHOOSERMAP、DEATHDIGEST、CLIMBDIGEST 逐字相同**（本席 node 层字符串比较均等）；DEATHDIGEST = seed=2026123101 rate=29.056255 clipTicks=124 holdAt=124 cueAt=97 expCue062=77 cueInterval=0.7748336..0.7829048 removedAt=223 alpha9=0.9 alpha5=0.5 alpha1=0.1；CLIMBDIGEST = seed=2026123102 preAlt=8.000001 fallingAfterHit=False climbAfterHit=True altAfter20=8.000001 minAlt=8.000001 removedAt=234 clipTicks=135 rate=26.74594。
- 截图（两窗同名各 6 张，均在各自 runs/w5r27v_* 下）：w5r27v_800b_R27ChooserUi_5-3_chooser6.png、w5r27v_800b_R27ChooserUi_5-3_battle.png、w5r27v_800b_R27DeathTimeline_death_t30.png、w5r27v_800b_R27DeathTimeline_death_fade5.png、w5r27v_800b_R27ClimbDeath_climb_before_lethal.png、w5r27v_800b_R27ClimbDeath_climb_death_after20.png；1280a 对应同名。
- 目检：800 与 1280 的 5-3 选卡均显示 6 张已选卡（顶置 SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT）和完整选卡桌；battle 均 15 盆（3 列 ×5 行）、宽屏仅平移内容；R27DeathTimeline_death_t30 可见倒地动画帧、death_fade5 可见半透明尸体；R27ClimbDeath_climb_before_lethal 与 _climb_death_after20 均可见尸身在梯子/坚果上方原高度，20t 后未落地（与逐 tick Altitude 同证）。

## 3. R128 主时间线 / R127 回归：通过部分（双窗逐字同值）

### 3.1 数据与源应然

- actors.json:14053-14068（Z_22.death）：animation anim_death；animationFrames 36；alternativeAnimation 空/帧0；threshold50；rateMin24/rateMax30；holdTicks100/poolHoldTicks10/fadeAlphaTicks10；fallingSoundCue zombie_falling；fallingSoundTime 0.77（**错，见 §4.1**）。
- 独立读取 work/pvz_research/asset-pipeline/out/reanim_all/Zombie_ladder.json：anim_death start96 end131 frame_count36，且无 anim_death2 / anim_superlongdeath / anim_waterdeath。
- 源 Zombie.cpp:9013 普通 else → RandRangeFloat(24,30)；9017 无条件 Rand(100)；9029 >50 且 TrackExists(anim_death2) 才换；9034 PlayZombieReanim(anim_death,PLAY_ONCE_AND_HOLD,20,rate)；8951-8970/9076-9090/9287-9290 分别是 POGO 高度清理、DYING 等；hold mZombieFade=100（pool10）在 loopCount>0 后，Draw alpha clamp(255*fade/10)。
- 项目对应：ActorInstance.cs:1546-1575 BeginDeath（NextFloatRange→NextBelow(100)→动画/ceil ticks/重置）；ActorSimulation.cs:525-535 TryTakeDeathFallingCue 在 AdvanceDeathTimeline 前；ActorInstance.cs:1630-1675 hold/fade 与 mAnimTime 浮点推进；PlantZombieActors.cs:2171-2179 走 SeekDeathFrame；ActorSprite.cs:1166-1197（switch 时 StartBlend20，此后每新死亡帧消耗1 blend，AutoAdvance=false，按 normalized*(count-1) seek）；1275-1300 DeathAlpha；ActorSimulation.cs:783-806 lethal 后 DropShieldAtDeath。

### 3.2 fresh 真窗通过读数（800b 行号；1280a 同号同值）

- :447 数据 frames36 rate24..30 alt/water空 hold100 pool10 fade10 cue=zombie_falling；:449 持盾 walking pre clip anim_ladderwalk cursor2.7734032 blend0 groups1/2/2/0。
- :450 R127 partial100：shield400/3 carrying、speed0.79853994 不变、WalkAnimation/WalkFrame/WalkFrameCursor/WalkLocalFrame/WalkDeltaX 不变、no-Step Sync cursor 仍2.7734032、blend0、groups1/2/2/0、1 条 shield_hit；:451 下一 active Step cursor→3.1200786、仍 anim_ladderwalk。
- :454 partial→lethal：rate29.056255、clipTicks124=ceil(36/rate*100)、DeathTicks0、CorpseFade-1、Phase Dying、shield0/type0/carryfalse、health<=0。:455 表现：clip anim_death、AutoAdvance=false、blend0=20/activeTrue、alpha1/composite1、groups ladder1/hand0/lower0/upper0。
- :461 removedAt223=clipTicks124+99、DeathTicks223、CorpseFade0、DeathAnimTime1、fallingDelta1、RemoveRequested；:462 holdAt124=clipTicks、首观察 CorpseFade99（源100当tick减到99）、alpha1、clip anim_death、cursor35（末帧）、blend1=19；:463 alpha10=1、alpha9=.9、alpha5=.5、alpha1=.1、firstBelowAt214/CorpseFade9/alpha.9；:467 死亡 actor 已从 live bridge 移除；:470 direct BeginDeath 两抽 clone 全等（rate26.18857/rand10026/ticks138/rngBefore8940872275321313704→rngAfter8940874474344570126）。
- **新角度（作者 R128 官方 pin 未覆盖的时序量化）**：不是只数 zombie_falling 出现1次，而是逐 Step 记录**触发瞬间的 DeathAnimLastTime/DeathAnimTime/DeathTicks/body.Cursor/alpha**，并用实际 rolled rate 复算 0.62 应到的 tick；另外新增携盾爬梯中 lethal 的真实 bridge 场景，逐 tick 读 Altitude/Falling/LadderClimbActive 并截图。

## 4. 新 FAIL 详证

### 4.1 W5-M3-R27-VIS-01（中；G3；R128 新写入数据/证据）— Z22 落地音效时点用了普通 0.77，源 LADDER 专属 0.62

**源应然（work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp）**

- UpdateDeath 的 per-type switch，ZOMBIE_LADDER 专属 :9183-9185：

~~~cpp
case ZombieType::ZOMBIE_LADDER:
    aFallTime = 0.62f;
    break;
~~~

- :9197-9203：aFallTime >0 且 aBodyReanim->ShouldTriggerTimedEvent(aFallTime) → PlayFoley(FOLEY_ZOMBIE_FALLING)（Ladder 无 Gargantuar 第二声）。普通 0.77 只属 :9116-9140 列出的 NORMAL/FLAG/CONE/PAIL/… 分支；LADDER 不走那里。
- 因此 Z22 普通死亡 anim_death（36f，rate24..30）的落地 cue 应在归一化时间 **0.62** 触发。

**项目现状（file:line）**

- src/Data/GameData/actors.json:14065 Z22 death.fallingSoundTime **0.77**（:14068 evidence 明写 “at default 0.77”）；:14066-14067 alt 0.71 / superlong 0.788 因无对应轨不实际使用。docs/W5_M3_R128.md:12 同写“普通默认 0.77”，也是把 LADDER 误归普通分支。
- src/Actors/ActorDefinitions.cs:1388-1390 默认三值，:1402-1407 FallingSoundTimeFor 只按 superlong/alternative 分，不按僵尸类型；src/Actors/ActorInstance.cs:1610 eventTime = death.FallingSoundTimeFor(DeathAnimation)；:1615-1617 按 [last,current) 判穿越。该字段直接决定真实音效时点。

**fresh 真窗复现（seed 2026123101；800b:448/464-466，1280a 同号同值）**

- rate **29.056255**，step=rate*0.01/36=**0.008071181**，clipTicks124（36/29.056=1.239 s）。
- 实测 zombie_falling 在 **DeathTicks97** 触发，触发时 DeathAnimLastTime **0.7748336**、DeathAnimTime **0.7829048**、body.Cursor **27.401669**、alpha1；区间跨越的是 **0.77**。按源 0.62 应在 **DeathTicks77**（expectedCueAt(0.62)=77），**晚 20 tick = 0.20 s**（0.155 归一化 ×1.239 s =0.192 s 左右）。
- 断言在双窗均 FAIL：① data fallingSoundTime==0.62；② cue 穿越 0.62；③ cueAt==77（实97）。其它 R128 主时间线同 run 全 PASS（§3）→ 定位唯一错值是 fallingSoundTime/evidence，不是主 timeline 实现。
- 影响：5-3 任何 Z22 正常死亡（Ladder 是 allowed 且 intro waves10/19）落地音效晚约两成秒，违反 G3 的时机源常量要求。官方 154/0 未抓住是因 R105W5M3Probe.cs:1005 只断言 fallingCueCount==1（未断言触发 tick/归一化分母）。
- 修复方向（本席未改）：Z22 death.fallingSoundTime 改 **0.62** 并改 evidence/文档措辞；补一个 Core 或真窗 pin 量 0.62 穿越 tick（或 DeathTicks==ceil/floor of 0.62*clipTicks 的精确区间）与 cue 次数，防止只数“有音效”回退。

### 4.2 W5-M3-R27-VIS-02（中；G1/G2；当前死亡时间线缺口，非 R128 新引入）— 爬梯中被致死，尸体悬空不落地

**源应然**

- Zombie.cpp:8976-8979：

~~~cpp
if (mZombieHeight == ZombieHeight::HEIGHT_UP_LADDER)
{
    mZombieHeight = ZombieHeight::HEIGHT_FALLING;
}
~~~

- 死亡期间 Update() 的 DYING 分支（:4340-4343）调 UpdateDeath(); UpdateDeath:9085-9088 对 HEIGHT_FALLING 调 UpdateZombieFalling(); :3327-3345 每 tick mAltitude--，<=0 时清为0并回 HEIGHT_ZOMBIE_NORMAL（-1/tick）。所以爬梯中被杀的 Z22 应立即转 Falling，并在约当前高度数值的 tick 内落地，然后死亡 clip 继续在地面播放到 hold/fade。
- 注意 UpdateDeath 的 per-type aFallTime 与 altitude 下落是两件事：即便改为 Falling，VIS-01 的 0.62 cue 时点仍须单独修。

**项目现状（file:line）**

- src/Actors/ActorInstance.cs:1520-1576 BeginDeath 无 HEIGHT_UP_LADDER→FALLING 的转换，也未清 LadderClimbActive；src/Actors/ActorSimulation.cs:471-536 StepDeath 只做 cue/AdvanceDeathTimeline，从不推进 Falling/Altitude；:331-332 的 StepClimb 与 :364-365 的 StepFalling 都以 actor.IsAlive 为前置，死亡后都不跑。爬梯死亡于是停在原 Altitude、LadderClimbActive 永留 true；表现层仅以 Altitude 抵消 Y，不自己下落。
- 可达性：5-3 首通 Z22 持盾爬已有梯是 R126 已接受并保留的路径（READ R127 说明、REVIEW25 §2.8）；玩家/投射物可在其爬梯中途打死它（本席 1e6 Normal 真实 bridge 或普通子弹累计均可）。不是已 deferred 的 Magnet×Ladder，也不是 finished replay。

**fresh 真窗复现（seed 2026123102；800b:694-699，1280a 同号同值）**

- 搭建：WALL_NUT (2,0) 真种；Z22#1 x330 真实 Step 至 273 tick 放真梯 (2,0)；将其 1e6 Normal 致死，等 R128 完整死亡时间线 removed（goneAt=220；ladder 与 WALL_NUT 仍 alive）——这同时证明 R128 后旧 probe 30t 等不到清除、而真实 clipTicks+99 后清场正确。
- Z22#2 新 spawn（再携 LADDER 盾500/type3），真实 Step climbAt=223 开始爬已有梯；guard=10 后至 **Altitude=8.000001**、x=235.04118、clip anim_ladderwalk cursor34.48748 blend0 groups1/2/2/0、LadderClimbActive+ComponentOwnsWalk true。截图 _climb_before_lethal.png。
- 真桥 ApplyDamageToActor(handle,1_000_000,DamageKind.Normal) 后同 Sync：alive=False、DeathStarted=True、DeathAnimation=anim_death、shield0/type0、carry=False，但 **Falling=False、LadderClimbActive=True、ComponentOwnsWalk=True、Altitude=8.000001 不变**。→ :694 断言（DeathStarted 且 Falling true 且 LadderClimbActive false）FAIL。
- 之后逐 tick：altSeen=t1=8.000001,t10=8.000001,t20=8.000001；minAlt 全程 8.000001；fallingSeen=False；DeathTicks 照常走到 clipTicks135+99=**removedAt234**（:697 PASS 只说明 death timeline 运行）；:696 断言 20t 后下降 FAIL，:697 断言 minAlt<=0.01 FAIL。截图 _climb_death_after20.png 目检尸体在 WALL_NUT/梯子上方，与之前同高度。若源正确：alive 即将转 Falling 且每 tick-1，8 tick 后 altitude0，之后死亡 clip 在地面继续直到 clipTicks+99。
- 归因：不是 R128 新写坏（该路径旧死亡同样缺高度转换），但 R128 让 Z22 第一次拥有完整的 1.24–1.5s clip+hold/fade 时间线，尸体悬空一直持续到 removedAt，**新轮复验必须把它当当前缺陷打回，不能按 PASS 合并**。
- 修复方向（本席未改）：BeginDeath 进入 dying 时若处于爬梯高度（LadderClimbActive/LadderUseCol/Altitude>0），转换到 Falling=true、LadderClimbActive=false（保留 Altitude 与 X），并在 StepDeath 的每 dying tick 调用现有 -1/alt 落地逻辑（顺序按源 UpdateDeath 在 UpdateReanim/cue 之前）；补一条爬梯中 lethal 的真窗 pin：Falling true、Altitude 逐 tick 减至 0 不反弹、clip 继续 anim_death、removedAt==clipTicks+99 或按源落地后的实际 hold。不要只把 Altitude 立即设0（应逐 tick 下落）。

## 5. 5-3 UI 双窗（首通范围）

- 800b:160 / 1280a:160：Chooser/Interactive、pool **35** 含 KERNEL_PULT、无 COFFEE_BEAN；真实 LevelScene（profile level43 maxSeed34）。:161 rootPos=(0,0)=ContentOffset(800x600) / (133,0)=ContentOffset(1066x600)，visible=800x600 /1066x600。
- 两窗 **CHOOSERMAP**（:162 完全相同）：SUNFLOWER@100.00,163.00 WALL_NUT@206.00,163.00 TALL_NUT@418.00,309.00 PUMPKIN@365.00,382.00 KERNEL_PULT@153.00,455.00 FLOWER_POT@100.00,455.00 START@232.00,566.00。即 local+scene.Position→screen 后屏幕锚点逐项同；宽屏 local（:163）SUNFLOWER@-33,163 WALL_NUT@73,163 TALL_NUT@285,309 PUMPKIN@232,382 KERNEL_PULT@20,455 FLOWER_POT@-33,455 START@99,566 = x−133。所有点 in visible rect 均真（:164）。
- 真实 pointer 逐张点选 6 卡→bank6、selection 顺序匹配、warningKey 空（:171）；截图 chooser6。真实 pointer Start→Advance→Battle：wave20、RoofFlowerPotsPlaced15、music grazetheroof、cards6 含 KERNEL_PULT（:226）；battle root 仍同 content offset（:227）；截图 battle 目检 15 盆 3列×5行 与 6 卡含 KERNEL_PULT/FLOWER_POT 齐全。两窗结果同值。
- 对照：本席没有重开 Almanac/商店/存档/奖励流程；这些非本轮 R128/R127 改动，前轮已核（REVIEW25/26 未做项照旧不冒称）。未做 HD/全屏/1366 第三窗；全部 Godot 用 --mute，只量到 Audio.CueLog 的 cue 时点，无实声听感结论。

## 6. 新方法 / 未做 / 限制

- **新方法**：① R128 死亡 cue 从“计数1”升级为**逐 tick 归一化区间**（DeathAnimLastTime/DeathAnimTime/DeathTicks/Cursor/alpha），用本 seed 实际 rate 重算 0.62 应到 tick，双窗同 seed 全等；② 将 R128 死亡测试从地面 carrying 扩到**携盾爬已有梯中 lethal**，真实桥/真实 Steps，逐 tick 量 Altitude/Falling/LadderClimbActive/ComponentOwnsWalk/minAlt/removedAt 并截图；③ 5-3 chooser 用真实 pointer 屏幕映射对照 800/1280-Wide + root ContentOffset，不以 local 代屏幕。
- **已用但未发现新问题的角度**：R127 partial100 回归（与 R128 同 fresh seed）；R128 direct BeginDeath clone 两抽；actual partial→lethal 的 blend20→19/hold99/fade alpha/removal/shield清除/唯一 cue；R105/R93/R49 官方双窗六跑；5-3 chooser 6卡→Start→Battle 15盆。
- **未做 / 不冒称**：按 lead “立即落盘，不再扩跑”未跑 Core full、validate-data、selftest、golden、capability、CoordinateGate/LevelIdGate（这些本轮不引用为本席 fresh PASS；主仓 solution build 0 errors 来自官方 M3 800 首跑 build.log）。未自然打完 20 波/奖励/存档；未重开 Almanac/商店/设置；HD/全屏/第三窗未跑；W5 finished replay §8.11 与 Magnet×Z22 Ladder §8.12 继续 deferred，未计 PASS/FAIL。未重扫 4-1 之前或第四大关。未修改任何 production/test/data。
- 仓内只新增本文件；开工 HEAD=feed5c4，工作树当时 clean；落盘前唯一他人产物为同轮 DATA 报告（untracked）；未 commit。scratch 是主仓 HEAD 的仓外硬链镜像（不是主仓变更），新增独立 scratch probe 并保留首跑 w5r27v_800a 与最终 800b/1280a。

## 7. 最终判定

**FAIL — W5-M3 第二十七轮 视觉 / 坐标 / 宽屏席（审定 HEAD feed5c4，首通范围）：新 FAIL = 2（W5-M3-R27-VIS-01、W5-M3-R27-VIS-02）。**

R128 的 anim_death36f / rate24..30 / rate浮点后无条件Rand100 / hold+fade移除 / alpha / AutoAdvance停用 / 唯一 zombie_falling cue 主时间线与 R127 partial shield 回归经 fresh 双窗真窗独立复验成立，官方六跑 154/0×2 + 142/0×2 + 144/0×2 全绿；5-3 UI 双窗屏幕映射与真实 pointer 通。**但 Z22 death.fallingSoundTime 误用普通 0.77（源 LADDER=0.62），真窗落地 cue 晚20tick；且携盾爬梯中被致死 Z22 不转 Falling、Altitude 恒8.000001 到移除、尸体悬空（既有路径，R128 时间线使其完整暴露）。请打回修复并补按源时点/爬梯中 lethal 的 pin，再重启三席复核。**
