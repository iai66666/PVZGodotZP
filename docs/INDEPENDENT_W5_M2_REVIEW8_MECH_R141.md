# W5-M2 第八轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review8-mech`（W5-M2 第八轮机制/音频只读席；未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review8`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`dfeb5d92fc021b012cb68bc53ab8c86cb4fd032e`（`dfeb5d9`，R99 KERNEL_PULT award art）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 仓外工作目录：`D:\all\项目\DSH工作区\work\w5-m2-review8-mech-r141`（下称 R8DIR）；fresh 运行日志在 `D:\all\项目\DSH工作区\runs\w5r8mech_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读：`docs/FIDELITY_GATES.md` 全文、`docs/WORLD5_SCOPE.md` 的 5-1/5-2/首通/replay deferral/M2 边界、`W5_M2_R93..R99.md`、`INDEPENDENT_W5_M2_REVIEW1..7_{MECH,VISUAL,DATA}_R141.md` 的结论/FAIL/修法、`W5_M1_R49..R93.md` 逐份标题与结论。范围：只验 5-2 / 5-1 边界 / R97–R99 近期改动；首通范围；W5 finished replay 按 R96/W5_SCOPE 明确 deferred，未重扫旧全量。

## 0. 结论（先给 lead）

**PASS（机制/音频席，审定 HEAD dfeb5d9）— 未发现新的产品级 FAIL；R7-DATA-01（5-2 首通 KERNEL_PULT AwardScreen 空包）本轮 fresh 复验已关闭。**

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| `e3ed07c..dfeb5d9` / 工作树 | 开工 clean；production diff（不含 Dev）只有 `src/Data/GameData/actors.json` 51+/2-；无音频、运行时、玩法或关卡数据改动 | `git status --short`、`git diff --stat e3ed07c..HEAD -- src ':!src/Dev'` |
| 官方 `R93W5M2Probe` 800×600（本轮构建） | exit0；**93 pass / 0 fail**；R99 通关全链逐项 PASS | `runs/w5r8mech_official_800/run.log:1754`（2112 行；SHA256 `8D12A125966953719F6187DDE8328397CFBAEF6A5FD198748BA62D49B206F2AD`） |
| 官方 `R93W5M2Probe` 1280×720-Wide（同二进制 -NoBuild） | exit0；**93 pass / 0 fail** | `runs/w5r8mech_official_1280/run.log:1762`（2112 行；SHA256 `9A26F1560B5A33371B32BF9E5190F78980BAD97A840052574D02CFD91FE27F25`） |
| 官方 `R49W5M1Probe` 5-1 边界 800 / 1280-Wide | 各 exit0；**各 144 pass / 0 fail**；VALUES 91/0 同值（25 盆、awardSeed=FLOWER_POT、savedLevel42） | `runs/w5r8mech_m1_800/run.log:536,2425`；`..._1280/run.log:536,2425`（3096/3091 行） |
| Core 全量 `dotnet test --no-build` | exit0；**1958 passed / 0 failed / 0 skipped** | R8DIR `core.out`（本轮终端 22 s） |
| fresh 构建 | exit0；`build.log` 报告 0 errors（solution Debug，runner 先构建） | `runs/w5r8mech_official_800/build.log` |
| **新 FAIL** | **0（确认产品级）** | — |

## 1. 本轮新方法 / 独立证据

不是只复述 R99 自报。除 fresh 真窗双窗运行外，本席用了两项作者未用/未声称的角度：
1. **修复前/后像素差分**：把第七轮真实失败的 AwardScreen 截图（R7 data 产物）与本轮 fresh 800×600 截图对齐做 RGB 差分，统计变化像素及包围盒，并验证变化完全局限在种子包内部；不再依赖探针布尔值。结果见 §2.3。
2. **原版编译资产哈希链独立核对**：从原始 `main.pak`（SHA256 `437ac2f2…d99fbb35`）→ 提取的 `compiled/reanim/Cornpult.reanim.compiled`（11064 B，SHA256 `e2094ffa…6ac39c`）→ `Cornpult.json`（SHA256 `b902aa7f…fa14e8c`）→ startup_slice 的 21 张贴图，逐项核对 proof 与现存文件哈希，21/21 一致。见 §2.1。

另外 fresh 结果重新生成了 800/1280 的 16 张官方截图；本轮 800 的 AwardScreen 截图与作者 R99 截图同 SHA256，1280 亦与作者 `r99_final_1280` 同 SHA256，说明结果可重复。

## 2. KERNEL_PULT art / 全链复验

### 2.1 原版映射与数据（静态）

- 原版 `PvzpLib/Reanimator.cpp:126`：`REANIM_KERNELPULT → reanim/Cornpult.reanim`。`Cornpult.json` 自述 source：pak=`…1051_EN/main.pak`、entry=`compiled/reanim/Cornpult.reanim.compiled`、entrySha256=`e2094ffa…`、entryBytes=11064；format fps=12、timelineFrames=77、trackCount=26；animations：`anim_blink 0..4 (5f)`、`anim_idle 5..23 (19f)`、`anim_shooting 24..57 (34f)`、`anim_full_idle 58..76`、`anim_face 5..76`；images 21、unresolvedImages=0。
- 原版 `Lawn/Plant.cpp:162-184`：body reanim 初始 `mAnimRate=RandRangeFloat(10,15)`、`anim_idle`、`mBlinkCountdown=400+Rand(400)`；`Plant.cpp:453-455` 在 PlantInitialize 对 KERNELPULT `AssignRenderGroupToPrefix("Cornpult_butter", HIDDEN)`；`Plant.cpp:786-812` 的 shooting/30 tick/1/4 butter 是 M3 玩法，本轮**没有**接。`Plant.cpp:2988-3000` 通用 blink 15 fps、`anim_blink` attach `anim_face`；`Plant.cpp:3871-3875` shadow raw (0,47)，`Plant.cpp:3538-3590` 无 Kernel-pult 高度特例。
- 对应项目 HEAD：`src/Data/GameData/actors.json:4115-4131` 新增 `reanim.body=Cornpult/bodyIdle=anim_idle/shoot=anim_shooting/hiddenTracks=[Cornpult_butter]`；`:4139-4160` bodyRate 10..15、blink 15fps/5f/anim_face/hide anim_eye；`:4161-4171` shadow (0,47)；`:4134-4138` components 仍仅 `health`，`:4120-4121,4129-4130` 等元数据不构成 shooter；`:4172-4173` 仍 `status:dataOnly`。`cards.json:5,144-154` 的 actorCardArt 仍为 KERNEL_PULT 的 2× cached-art 路径；`almanac.json:1362-1399` 既有命中状态未改。
- 原版 `Lawn/System/ReanimationLawn.cpp:210-262` 的 `MakeCachedPlantFrame` 对普通植物走 `anim_idle` 首帧；`:85-116` 的 `DrawReanimatorFrame` 对 `REANIM_KERNELPULT` 仅隐藏 `Cornpult_butter`。项目 `RuntimeSeedPacket.cs:833-876` 按 `BodyIdle` 采样、把 `HiddenTracks` 传入 `AppendParts`；`:790-824` 只在 `actor.Reanim==null` 时才退 base+price。当前 P35 有 reanim，因此 R99 让它在此路径解析真实 actor cached art。
- 哈希链：`Cornpult.json` 现文件=proof=`b902aa7f63a44be99722ea80bc784c2730900e790d6b946240694f557fa14e8c`，235680 B；21/21 贴图在 startup_slice 与提取目录均对 proof 哈希一致；原始 pak SHA256 `437ac2f28f26a40b957360d6a78f4c7c6d29dbbb210c4ddc58156b04d99fbb35`，提取日志 entries=2413/bad=0。不是伪造数字图或白底替代。

### 2.2 首通全链 fresh 运行（800 与 1280）

两窗同一顺序均 PASS（行号为 800 log，1280 同号附近）：
1. `:1336` 起始 post-5-1-shaped profile（Level42、35 unlocks、无 KERNEL_PULT）；5-2 Chooser `pool=34 cards=34 firstTime=True replay=False`、无 KERNEL_PULT。
2. `:1349 :1406` 真实选 6 张（SUNFLOWER/FLOWER_POT/CABBAGE_PULT/PEASHOOTER/WALL_NUT/SNOW_PEA），无 warning；Battle `waves=20 pots=20 sun=50 cards6`，BattleCards 不含 KERNEL_PULT。
3. `:1725` `REANIM loaded Cornpult fps=12 frames=77 tracks=26 anims=5` 来自 `assets_local/generated/startup_slice/reanim/json/Cornpult.json`。`:1726` `SEEDPACKET r26 frame card=KERNEL_PULT kind=actor actor=P_35 body=Cornpult/anim_idle@5+0 (animTime=0) ... parts=20 symbols=18 hd=240x240 ... rebuild=first`。**没有** `no plant reanim for card=KERNEL_PULT` 或 `no-reanim:KERNEL_PULT` warning。
4. `:1727` 清场 14929 步（每个存活僵尸 `KillActorWithLoot`）后 `phase=Battle active=True kind=seed seed=KERNEL_PULT ticks=14930`；`:1730` 包落地 `landed=True guard=73`，`:1733` `collected kind=seed seed=KERNEL_PULT`。`:1745` `CollectLevelAward→600 tick→Phase.Won`，`award inactive`。
5. `:1748 :1751` profile Level **42→43**、unlocks **35→36**、KERNEL_PULT 恰 1 次、`AdventureFinished` 保持 false、`finishesAdventure=false`、next=5-3；5-3 仍 unsupported `schemaVersion 2 is legacy; LevelScene needs v3+`（M3 边界未提前打开）。
6. `:1752` AwardScreen at 220t：`phase=Won ticks=220 layer=True seed=KERNEL_PULT title='YOU GOT A NEW PLANT!' name='Kernel-pult' descLen=41`；`pose=null override=True resolved=True body=Cornpult anim=anim_idle hasPlant=True parts=20 frames=True/True/True bounds=3,24,101,96 cornDef=Cornpult textures=21 missing=0`；符号集含 `IMAGE_REANIM_CORNPULT_KERNAL`，不含 `IMAGE_REANIM_CORNPULT_BUTTER`。`_awardPlantPose=null` 是 actorCardArt override 后的设计路径，真实图由 `_packetRenderer` 的 cached-art 提供，不是缺图。
7. 1280 同值：`:1733-1734 :1753 :1759-1760 :1762`；可见带与画面不截断。

截图目检：本轮 `runs/w5r8mech_official_800/w5r8mech_official_800_16_award_screen_kernel_pult_real_art.png`（SHA256 `27C557ABE275C4D6FF33A9E0790C5EF1FFE6F5D1E1E8859C6CAD97A45A65FC13`）和 `runs/w5r8mech_official_1280/w5r8mech_official_1280_16_award_screen_kernel_pult_real_art.png`（SHA256 `9813ADFA7466C3DEBBECF99E6DA2FB4502E2E5CAC90F026D5BF716620B35198C`）：中央 2× 种子包内有真实 Kernel-pult 插画（黄色玉米粒、投臂、绿叶/茎），标题/植物名/两行说明/100 价/边框完整。

### 2.3 修复前/后像素差分（新角度）

- 旧失败基线：`runs/w5r7data_800/w5r7data_800_03_award_screen_kernel_pult.png`（SHA256 `65E6B331…A03BE39`，R7 DATA 空包截图）。
- fresh R99：`runs/w5r8mech_official_800/w5r8mech_official_800_16_award_screen_kernel_pult_real_art.png`（SHA256 `27C557AB…5A65FC13`）。
- `R8DIR/pixdiff8b.py` → `R8DIR/pixdiff.out`：两图 800×600 RGB 差分共 **2107 个变化像素**，包围盒（inclusive）**(362,162)..(440,219)**；**种子包内部 changed=2107，包外 changed=0**。即修复只是在原空包内部补出了植物图，标题/文字/按钮/背景没有任何位移或额外覆盖。变化区新图有 2869 种唯一色、旧图 1246 种，说明是真实多色渲染而非单色块。

## 3. 机制 / 音频影响面复核（无新问题）

- 生产 diff 仅 `actors.json` 的 P35 art metadata（+51/-2）；`LevelRuntime*`、`LevelScene*`、`LevelAudioBridge`、`AudioDirector`、`FoleyCueTable`、5-1/5-2 JSON、既有 assert 的 gameplay 计数均未改。R99 没有新增任何 `PlaySfx/PlaySample/PlayCue/PlayMusic`。所以音频侧不存在由 R99 引入的新调用错位。
- 本轮官方两窗 fresh 重跑保留 R96/R97/R98 的全部旧断言（例如 800 log `:188` Start→SUN warning 只 down 1 tap、up 0、无 buzzer；`:439-465` modal 键盘静默）；通过。800 fresh log `:1731-1743` 也保留奖励阶段音乐转移：collect 后 `[AUDIO] music stop track=grazetheroof_layers` 到 Won 后 `award music start track=zen_garden`。**未取得/未断言** reward 阶段的逐条 CueLog（见 §4）。
- 静态检查 P35 新 art metadata 的运行时消费者：`ActorCatalog.cs:232-245,496-520` 只校验/产生既有 warning；`PlantAnimationRates.cs:42-56`、`PlantBlink.cs:183`、`PlantSleep.cs:100` 仅在真实 plant actor 存在时用到，P35 仍 dataOnly 且没有 shooter/plant component 路径进入 Battle；`RuntimeSeedPacket.cs:790-876` 只读 reanim/body idle/hiddenTracks 作出图。无可据此声称的新增玩法启用或 RNG/cue 顺序变化。
- 所有 P35 新字段均与原版线条相符：bodyRate 10..15、blink 15fps 5f anim_face、hidden butter（kernal 在）、shadow (0,47)、无高度特例。既有 `BlinkClipsR58Tests` 等快照数 +1 是 test expectations，非放宽 gameplay 断言；Core 全量 1958/0 通过。

## 4. 诚实边界 / 未做

- 受 lead「尽快收敛」指示，本轮没有再写/跑新 seed 的自定义 probe；动态复验是 fresh 官方 `R93W5M2Probe` 双窗 93/0（R99 段复用作者探针，但本席逐项核对了断言、日志/截图并做了独立像素差分与资产哈希链）。
- 未自然手动打 20 波；通关是官方探针的 `KillActorWithLoot` 确定性清场（14929 步）。未测 HD/1920×1080/全屏/CN AwardScreen、未点 AwardScreen 的 NEXT LEVEL 实际转场、未听感/录波（runner `--mute`）。reward 阶段只有音乐转移日志，无本轮独立 CueLog 逐条断言；不把「无音频 diff」说成独立听感通过。
- 未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（本轮未作本席 fresh PASS 声称）；未验 5-3..5-10、未重扫 pre-4-1/W4；W5 finished replay/pool49 仍按范围 deferred。P35 仍 dataOnly/M3，不把本轮 art 修复写成 Kernel-pult 可玩。
- 仓内未改 production/test、未 commit；仓内只新增本报告。仓外 scratch：R8DIR、`work/r142-chooser-rerun-r8mech.ps1`（任务 runner 的无 locale 覆盖副本，SHA256 `B3A815B805E3AD467AF361CFD026472001B925FE6A75C0A102F760B338E84439`，去掉 `--locale/--lang` 以免官方探针内 CN 段被 CLI 覆盖的已知 3 条假 FAIL）、fresh 构建/运行目录。

## 5. 证据索引 / 复现

- HEAD `dfeb5d92fc021b012cb68bc53ab8c86cb4fd032e`；开工/落盘前 `git status --short` 为空（落盘后只有本报告）。
- 官方 800：`runs/w5r8mech_official_800/run.log`（1754 SUMMARY 93/0；截图 16 张含 `..._16_award_screen_kernel_pult_real_art.png`）。
- 官方 1280：`runs/w5r8mech_official_1280/run.log`（1762 SUMMARY 93/0；截图 16 张含同名）。
- R49 800/1280：`runs/w5r8mech_m1_800/run.log`、`runs/w5r8mech_m1_1280/run.log`（各 :536 VALUES 91/0、:2425 SUMMARY 144/0）。
- R8DIR：`core.out`（1958/0）、`pixdiff8b.py`/`pixdiff.out`（2107 inside / 0 outside）；fresh 构建日志 `runs/w5r8mech_official_800/build.log` 成功；资产 proof 在 `work/w5-r99-assets/proof/cornpult-assets.json` 及 `work/w5-r99-assets/{manifest.json,export.log,extract.log}`。
- 原版锚点：PvZ `PvzpLib/Reanimator.cpp:126`、`Lawn/Plant.cpp:162-184,453-455,786-812,2988-3000,3871-3875`、`Lawn/System/ReanimationLawn.cpp:85-116,210-262`。
- 复现命令（仓外 scratch runner；800 先构建、1280 -NoBuild）：
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r8mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r8mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r8mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r8mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
python D:\all\项目\DSH工作区\work\w5-m2-review8-mech-r141\pixdiff8b.py
```

**最终判定：W5-M2 第八轮机制/音频席，审定 HEAD dfeb5d9，首通范围：PASS；新 FAIL=0。R7-DATA-01 已修复 — 5-2 首通 KERNEL_PULT AwardScreen 2× 包真实 Cornpult art 成立，状态仍 dataOnly，不开放 M3。未改 production/test、未 commit；仓内只新增本报告。**
