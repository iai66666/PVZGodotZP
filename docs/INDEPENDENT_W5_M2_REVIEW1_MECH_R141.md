# W5-M2 第一轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review1-mech`（W5-M2 第一轮机制/音频只读席；未参与 W5-M1/M2 任何制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review1`。项目 `D:\all\项目\PVZGodotZP`，审定 HEAD=`14257f2d127dad515e45469de8a346188950534b`（`14257f2`，W5-M2 首实现）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 只读边界：本席未改 production/test、未 commit；仓内只新增本文件。新探针/日志在仓外 `work\w5-review-m2-mech-r141\`（完整 scratch 镜像 `scratchproj`，只在镜像里加 `src\Dev\W5M2Review1MechProbe.cs/.tscn`），官方 R93 复跑用 `work\r142-chooser-rerun.ps1` 写 `runs\r1mech_r93_*`。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2.0–§2.4（含 §2.1 5-2 行）/§2.5/§3.3/§6 M2 表/§8；`docs\W5_M2_R93.md` 全文；`W5_M1_R49..R93` 各轮标题/结论（R49/R93 与末轮详读）；前 32 轮 W5_M1 三审末几轮结论。动态对照：`SeedChooserScreen.cpp:208-274,317-323,556-566,610-699,854-945,1036-1064`、`Board.cpp:600-797,799-811,9048-9080`、`Plant.cpp:5081-5136`、`ToolTipWidget.cpp/h`、`MTRand.cpp/h`、`LawnStrings.txt`（EN 原文）。
> 范围：只验 5-2/W5-M2 与 5-1 边界、近期改动；按 lead 新范围未重扫 1-1..4-10 旧全量真窗。

## 0. 结论（先给 lead）

**FAIL — 第一轮机制/音频席在已执行范围内找到 3 个新缺陷（2 个双窗探针实测 + 1 个纯源码不变量）；另有 2 项与 DATA/VISUAL 席各自独立复现后交叉确认。本轮不可 PASS。**

| 编号 | 级别 | 摘要 | 直接证据 |
| --- | --- | --- | --- |
| **MECH-01** | 中 | **带 warning 的选卡 tooltip 高度按 `bodyAscent` 加行，不是原版 `FONT_TINYBOLD->GetAscent()`**。EN 下 `PUFF_SHROOM` warning tooltip 实测 `137×51`，原版公式为 **50**（titleAsc=9，bodyAsc=10，2 行）；所有 warning tooltip 都 +1px。 | §2.1；`runs\r1mech_en_800\run.log:137,139`；`1280\run.log` 同 |
| **MECH-02** | 中 | **Dave-locked 银行卡被点击时缺 `mToolTip->FlashWarning()`**：项目只播 buzzer+log；原版还置 `mWarningFlashCounter=70`，之后每 update 递减，`counter % 20 < 10` 时 warning 字变黑（红↔黑闪）。 | §2.2；`LevelScene.SeedChooser.cs:842-847`；PvZ `SeedChooserScreen.cpp:1057-1063`、`ToolTipWidget.h:58-59`、`ToolTipWidget.cpp:219-222` |
| **MECH-03** | 低（边界） | **`CrazyDavePickSeeds` 的关卡 RNG 未做 `MTRand::SRand(0)→4357`**：`LevelRandSeed==0` 时用 `Mt19937(0)` 得到错误抽卡。实测 boardSeed=4294967153（`--seed` 可取）：actual `[CHOMPER,CACTUS,SNOW_PEA]`；按 4357 应为 `[PEASHOOTER,THREEPEATER,SQUASH]`。 | §2.3；`runs\r1mech_en_800\run.log:302-303` |

**交叉确认（独立复现，不另计新编号）**

- **EN 警告文本 raw key（对齐 VISUAL `W5M2-VIS-01`）**：我的独立探针在 800 和 1280-Wide 都得到 `loc.Text("NOCTURNAL_WARNING","")==''`，实际绘制 `NOCTURNAL_WARNING`；`SPIKEWEED` → `NOT_RECOMMENDED_FOR_LEVEL`；roof 警告 modal 的 body 是自造 fallback `'Are you sure you do not want to use Flower Pots on this level?'`（官方 EN：`Are you sure want to play this level without flower pots?`），按钮 `Pick Again`（官方 `Re-pick`）。证据 `runs\r1mech_en_800\run.log:136-154`；`runs\r1mech_en_1280\run.log` 同；截图 §4。
- **缺 `CheckSeedUpgrade` 升级警告（对齐 DATA FAIL-04）**：我在同一 HEAD、replay pool49、seed 424242 下实走：自动 pick `[TALL_NUT,POTATO_MINE,THREEPEATER]`，再经真实 pointer 加 `SUNFLOWER`、`FLOWER_POT`、`GATLING_PEA`（不选 `REPEATER`）至 6/6 → `SeedChooserAdvisor.CheckStartButton=None`，真 ClickStart 直接 `phase=LawnLay/ui=SlidingOut`、`_chooserWarningKey=''`；源码 `SeedChooserScreen.cpp:688-696` 的 `CheckSeedUpgrade(GATLINGPEA, REPEATER)` 应弹 `SEED_CHOOSER_UPGRADE_WARNING` 并留在 Chooser。证据 `runs\r1mech_en_800\run.log:290-300`。
- 同席范围外但已由 DATA 席报出的 5-2 `intro` 缺失（DATA FAIL-01）与 finished replay 仍 20 波（DATA FAIL-02）**不在本席机制/音频断言的复验范围**；本席未对它们另行取证/不加 PASS 分。

### 0.1 本席实测的绿项（只列真跑过的）

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600，fresh，新 tag | exit0；**39 pass / 0 fail** | `runs\r1mech_r93_800\run.log:372`；META exit=0 `:672` |
| 官方 `R93W5M2Probe` 1280×720 Wide，fresh | exit0；**39 pass / 0 fail** | `runs\r1mech_r93_1280\run.log:372`；META exit=0 `:670` |
| `dotnet test`（主仓，HEAD 14257f2） | **1956 passed / 0 failed / 0 skipped**（15s） | 本席终端记录；同数见 DATA 席报告 |
| 独立 scratch 探针（`W5M2Review1MechProbe`，新 seed **424242**，800×600 EN） | **11 PASS / 8 FAIL**（8 FAIL 全为上表缺陷；见 §1/§2） | `work\w5-review-m2-mech-r141\runs\r1mech_en_800\run.log:304` |
| 独立 scratch 探针同 seed 1280×720 Wide EN | 同 11 PASS / 8 FAIL（逐项同值） | `...\runs\r1mech_en_1280\run.log:304` |
| 独立 JS MT19937 oracle（不再调 `SeedChooserAdvisor`）：seed 424242 replay pool49 | 3 picks **`[TALL_NUT,POTATO_MINE,THREEPEATER]`**；项目 probe 实拿逐项同 | `work\w5-review-m2-mech-r141\oracle-dave-picks.js`；`runs\r1mech_en_800\run.log:281` |
| 同 oracle 交叉 R93 作者 seed 20261225 | `[CHOMPER,MARIGOLD,REPEATER]`，与 R93 报告/作者日志逐字同 → oracle 互证 | 同上 oracle 输出；`runs\r1mech_r93_800\run.log:365` |
| 官方 R93 PASS 细节（本席复跑日志） | 20 盆 cols0..3×rows0..4、base20/maxX280/首 (40,170)；买 FLOWER_POT(4,2) x360 y260 sun50→25；Cabbage 叠种盆存活；Battle `grazetheroof`；replay bank3 + Dave lock | `runs\r1mech_r93_800\run.log:230-240,365-370`（1280 同） |
| fresh 5-2 基线（我的 probe） | `Phase=Chooser`、`IntroEnd=0`、`StreetSlots=0`、pool34/req6、34 seeds、FLOWER_POT index33 InChooser；20 waves、flags[9,19]、budget无 intro、reward KERNEL_PULT、next5-3 | `runs\r1mech_en_800\run.log:134`（PASS baseline 行） |
| 源码静态：推荐 flags 集合/顺序、InstantCoffee 仅清 Nocturnal、tooltip 优先级、5-2 fresh weights（18×1，TORCHWOOD0）、3 次无放回 | 逐项对照 `Board.cpp:9048-9080`、`Plant.cpp:5081-5136`、`SeedChooserScreen.cpp:208-274,317-323,854-909`，未发现除 §2 外的另一处偏差 | 见 §3 |

## 1. 本轮新方法（与作者 R93 不同）

1. **脱离作者探针的 scratch 独立探针**：新 seed **424242**（不是 20261225/20261213），新 profile，不复制作者任何断言；真实 `LevelScene` + 真 pointer 私有 handler 按同路径调，但新写全部 oracle 断言（包括 warning-height 数值、EN 字符串原文、upgrade 分支）。
2. **独立 JS MTRand 31-bit oracle**（`oracle-dave-picks.js`，从 C++ 源逐行转写 `MTRand::NextNoAssert` 的 `&0x7fffffff` 与 `% range`）：直接读 `plants.json` seedIndex 顺序、按源码 flags 重算 49 卡权重，不只自比 `SeedChooserAdvisor`。同时撞 seed 20261225 复核 R93 作者结论（互证）。
3. **按原版 CalculateSize 字面重算尺寸**：读真实 `MenuFont.Base`（Pix118Bold 9 / Pico129 10）与真实 body lines/wrap，按 `ToolTipWidget.cpp:137-149` 算 sourceExpected 再与实际 `_chooserLastTooltipRect` 比，不满足于“矩形非空”。
4. **边界 RNG 种子**：构造 `LevelRandSeed==0` 的 boardSeed，用“同一 weights 下 level seed 4357”的对照组验证原版 `SRand(0)→4357`。
5. **逐句读 `SeedChooserScreen::OnStartButton` 全部 8 个分支和 `MouseUp` 的 lock 分支**，发现未移植的 `FlashWarning`、`CheckSeedUpgrade`（后者与 DATA 席独立同发现）。

## 2. 新 FAIL 细节（file:line / 复现 / 原版原文 / 影响 / 修法）

### 2.1 MECH-01 — warning tooltip 高度多 1px（EN；所有带 warning 卡的 tooltip）

- **原版** `PvZ/Lawn/ToolTipWidget.cpp:137-149`：
  - `int aHeight = 6;`
  - `if (!mTitle.empty()) aHeight = FONT_TINYBOLD->GetAscent() + 8;`
  - `if (!mWarningText.empty()) aHeight += FONT_TINYBOLD->GetAscent() + 2;`  ← **标题字体（TINYBOLD）的 ascent，不是正文 PICO129**
  - `aHeight += aLineCount * FONT_PICO129->GetAscent(); mHeight = aHeight + aLineCount * 2 - 2;`
- **项目** `src/Core/SeedChooserLayout.cs:243-250` 的 `TooltipBoxHeight`：`if (hasWarning) height += bodyAscent + TooltipLineSpacing;`（用 `bodyAscent`）。新 M2 调用 `src/Level/LevelScene.SeedChooser.cs:1561-1562` 把 `ChooserTooltipAscent(titleFont)` 与 `ChooserTooltipAscent(bodyFont)` 传入并存 `hasWarning=true`。此前该 helper 虽早在 r41 带可选 `hasWarning`，但**没有调用者传过 true**；W5-M2 是第一次暴露。
- **实测**（800 和 1280 同值）：hover `PUFF_SHROOM` → `_chooserLastTooltipRect=(137,51)`；title `Puff-shroom`，`titleFont.Base=9`（Pix118Bold.fnt `common base=9`）、`bodyFont.Base=10`（Pico129.fnt `base=10`），body 2 行（`Shoots short-ranged` / `spores at the enemy`）。
  - 原版：`9+8 + 9+2 + 2*10 + 2*2 - 2 = 50`。
  - 项目 helper/实测：`17 + 12 + 20 + 2 = 51`。两者差 **+1px**。
  - `SPIKEWEED` 警告 tooltip 同为 `(185,51)`（我也实测；1 行或更多 body，公式同样多 1）。
  - 中文 `cn12b/cn12` 的 `common base` 都是 10，因此 CN 不会暴露该差值；**EN 专有**。
- **复现日志**：`work\w5-review-m2-mech-r141\runs\r1mech_en_800\run.log:137,139`；wide `runs\r1mech_en_1280\run.log` 同两行；截图 `runs\r1mech_en_800\r1mech_en_800_01_puff_warning_en.png`（与作者 R93 的 02 截图 byte-identical）。
- **修法**：`TooltipBoxHeight` 的 warning 行改用 `titleAscent + TooltipLineSpacing`（原版语义：warning 高度走 TINYBOLD ascent；绘制 pen 的推进仍用 PICO129 ascent，见 `ToolTipWidget.cpp:228`）；或给 helper 增 `warningAscent` 参数由调用方传 `titleAscent`。修后回归非-warning tooltip（39px Split Pea）不能变。

### 2.2 MECH-02 — Dave-locked 点击缺 `FlashWarning()`（原版 70-update 红↔黑闪烁）

- **原版** `PvZ/Lawn/Widget/SeedChooserScreen.cpp:1057-1063`：`if (aChosenSeed.mSeedState==SEED_IN_BANK) { if (aChosenSeed.mCrazyDavePicked) { mApp->PlaySample(SOUND_BUZZER); mToolTip->FlashWarning(); } else ClickedSeedInBank(...) }`。
  - `PvZ/Lawn/ToolTipWidget.h:58-59`：`inline void FlashWarning() { mWarningFlashCounter = 70; }`；`inline void Update() { if (mWarningFlashCounter > 0) mWarningFlashCounter--; }`。
  - `PvZ/Lawn/ToolTipWidget.cpp:219-222`：`if (mWarningFlashCounter > 0 && mWarningFlashCounter % 20 < 10) aWarningColor = Color(0,0,0);`（否则纯红）。`SeedChooserScreen::Update` 每 update 调 `mToolTip->Update()`（`:522`）。
- **项目** `src/Level/LevelScene.SeedChooser.cs:842-847`：CrazyDavePicked 的 InBank 点击只 `_audio.PlaySfx("buzzer.ogg", -8f);` + `GD.Print(...DAVE_LOCKED...)` + return；全仓无任何 `warningFlashCounter`/`FlashWarning` 状态（`grep FlashWarning src` 0 命中）。
- **复现/证据**：官方 R93 探针日志 `runs\r1mech_r93_800\run.log` 的 `LEVEL chooser DAVE_LOCKED seed=CHOMPER slot=0` 与 PASS 行只检查“保持 InBank/Selection 不变 + 之后 hover warning=CRAZY_DAVE_WANTS”，未检查 flash 状态；作者截图 09 自然也没有闪烁（静态红字）。本席静态逐分支比对确认缺调用。
- **影响**：被锁定卡被点击时，玩家只听到 buzzer，tooltip 红字不闪；这是 W5-M2 新引入的 Dave-locked 交互唯一反馈，也是源 `MouseUp` 分支漏掉的一步。严重度中（音频有、视觉 warning 反馈缺失）。
- **修法**：在 `LevelScene.SeedChooser.cs` 新锁点击分支置 `_chooserTooltipWarningFlashCounter=70`（对应 1×update/100Hz 节拍）；chooser update 每 step 递减；`DrawChooserTooltipCard` 的 warning 颜色按 `counter>0 && counter%20<10 ? black : red`；并在 ResetChooserUi/警告 modal 时清零。建议加真实窗口探针：点击后读 counter=70，连跑 10/10/10 步验颜色切换与 70 步归零。

### 2.3 MECH-03 — `CrazyDavePickSeeds` 未照 `MTRand::SRand(0)→4357`（边界输入）

- **原版** `PvZ/SexyAppFramework/misc/MTRand.cpp:115-119`：`void MTRand::SRand(uint32_t seed) { if (seed == 0) seed = 4357; ... }`。`SeedChooserScreen.cpp:255`：`MTRand aLevelRNG = MTRand(mBoard->GetLevelRandSeed());`。
- **项目** `src/Data/SeedChooserAdvisor.cs:187` 直接 `new Mt19937(GravePlacementRules.LevelRandSeed(boardSeed, definition.Index, playerId, finishedAdventure))`；`src/Core/Mt19937.cs:28-37` 没有 0→4357 替换。项目自己知道这条原版规则：`src/Core/StormyNightRules.cs:215-222` 已写 `if (seed == 0u) seed = 4357u;`（注释「MTRand::SRand(0) uses 4357」）。
- **复现**（我的 probe，纯 Core 实测；800/1280 同）：`boardSeed=4294967153`（`unchecked(0u-(101u+42u))`）→ `LevelRandSeed(...)=0`；`CrazyDavePickSeeds(d52,data,4294967153,0,1)` = **`[CHOMPER,CACTUS,SNOW_PEA]`**；对照 `CrazyDavePickSeeds(d52,data,4214,0,1)`（其 levelSeed=4214+143=4357，即原版 `SRand(4357)` 序列）= **`[PEASHOOTER,THREEPEATER,SQUASH]`**。日志 `runs\r1mech_en_800\run.log:302-303`。
- **触发条件**：`LevelScene.ParseArguments` 接受任意 uint `--seed=`（`LevelScene.cs:7755-7757`）；正常默认 seed 20261213（levelSeed 20261356）不触发。故定级低/边界，但 `SeedChooserAdvisor.CrazyDavePickSeeds` 是 M2 新函数，源码等价性应关门。
- **修法**：`var levelSeed = GravePlacementRules.LevelRandSeed(...); if (levelSeed == 0u) levelSeed = 4357u;` 在 `CrazyDavePickSeeds` 内做（不要直接改全局 `Mt19937`，以免碰旧流）。加一个 `boardSeed=4294967153` 的 Core 断言。

## 3. 已核对 PASS / 未发现问题（不把未测项写成 PASS）

- **5-2 数据/路由（静态 + 我的 probe baseline）**：schema3/cap levelScene、index42/roof5/playable[0..4]、sun50、chooser cap10/req6/pool34 = 5-1 pool33 顺序 + FLOWER_POT(末尾, seedIndex33)、不含 KERNEL_PULT、allowed5 = NORMAL/CONE/POLE/BUCKET/BUNGEE、20 waves/flags[9,19]/无 introZombie、first1800/replay1800、music grazettheroof + loopOffset 3.999637188208617、bg5/-220/slots6、lawn550、ready1830、reward KERNEL_PULT、next5-3；与 `WORLD5_SCOPE` §2.1 5-2 行 & §2.4 一致。我另从 `Challenge.h:263-269` 读出 `gZombieWaves[41]=20`、从 `gZombieAllowedLevels` 解析 level42 列 = NORMAL/FLAG/CONE/POLEVAULTER/PAIL/BUNGEE（去 FLAG 即 JSON 的 5 项）。
- **路由与 5-1 边界**：官方 R93 复跑 39/0 已经覆盖（只 5-1+5-2 routed、5-3..5-10 状态、5-1 33 池不含 pot等）；我未另外重跑 5-1 R49 探针（同 HEAD 另一席的复跑可参）。本席不把“未亲跑 5-1 R49”写成我的 PASS。
- **warning 规则（静态逐函数）**：`NotRecommendedForLevel` 的 7 个分支与 `Board.cpp:9048-9080` 同序同条件；Nocturnal 10 项 / Aquatic 4 项 / Upgrade 8 项与 `Plant.cpp:5081-5136` 同名（项目 legacyId 对应）。`NotRecommendedToPick` 只清 Nocturnal 保留其它 flag；`TooltipWarningKey` 的 CRAZY_DAVE_WANTS > NOCTURNAL > 通用优先同 `ShowToolTip` 891-909（未实现 allowed/trial 两支为挑战模式，非 5-2）。`CheckStartButton` 的 Sun→Pool→Roof→Flyer 顺序同源 627-686，其中 Roof 条件 `HasSeedType(FLOWER_POT)` 等价于 5-2 fresh pool 含 pot、5-1 无 pot 不弹（Core test & R93 PASS）。**缺分支/泛化已由 DATA 席报告（NightSun 仅 mLevel 11、CheckSeedUpgrade）**。
- **fresh 5-2 weights**：源码逐分支重算 5-2 34 池 → 18×weight1，TORCHWOOD 屋顶 override 0，SPIKEWEED 0，Nocturnal/Needs*/Aq 全 0（与作者一致）。replay 49 池：24×weight1（含 UMBRELLA_LEAF 因为 BUNGEE allowed→1；Blover 因无 balloon/no fog 仍 0；TORCHWOOD0）；我的 JS oracle 与项目 `CrazyDavePickSeeds` 在 seed 424242 与 20261225 都一致。
- **自动 pick 表现**：replay pool49、bank3、selection==bank slot 顺序、3 张唯一且都非升级/推荐；真实 pointer 点 Dave 银行卡 → 保持 InBank/同 slot；hover → key CRAZY_DAVE_WANTS（`CRAZY_DAVE_WANTS` 在 EN 表内所以实际是官方 `Crazy Dave chose this`）。见官方 R93 复跑 :365-370 与我的 probe :281。
- **5-2 真窗功能（官方 R93 双窗 fresh 复跑，作者探针的原断言）**：无 intro 直接 Chooser（作者 R93 的断言，数据席认为 intro 缺失本身是 FAIL；我不评这条数据结论）；34 卡含 pot、选 6 无 pot → roof warning modal → repick 保留 6 → 实点 FLOWER_POT 入 bank → 确认 → Battle、`grazetheroof`、20 盆 4 列 base、买盆 (4,2) sun 50→25、盆上叠 Cabbage 成功；这些我的复跑逐项 PASS（见 §0.1）。

## 4. 证据文件（均在仓外；不写进主仓）

- 独立探针源码（scratch 镜像内）：`work\w5-review-m2-mech-r141\scratchproj\src\Dev\W5M2Review1MechProbe.cs/.tscn`；runner `work\w5-review-m2-mech-r141\run-mech-review1.ps1`；JS oracle `work\w5-review-m2-mech-r141\oracle-dave-picks.js`。
- 独立探针结果：`work\w5-review-m2-mech-r141\runs\r1mech_en_800\run.log`（11 PASS / 8 FAIL，`:304` SUMMARY；`:137-154` EN/localization/height；`:281-303` replay/upgrade/zero-seed）与 `...\runs\r1mech_en_1280\run.log`（同 11/8，`:304`）。6 张截图 `r1mech_en_{800,1280}_{01..06}_*.png`。
- 官方 R93 复跑：`runs\r1mech_r93_800\run.log`（`:372` 39/0；`:230-240` pots/buy；`:365-370` replay）、`runs\r1mech_r93_1280\run.log`（`:372` 39/0）；exit0 recorded :672/:670。
- 复现命令（核心）：
  - `pwsh work\r142-chooser-rerun.ps1 -Tag r1mech_r93_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -NoBuild`（1280 加 `-Resolution 1280x720 -Wide`）。
  - `pwsh work\w5-review-m2-mech-r141\run-mech-review1.ps1 -Tag r1mech_en_800 -Locale en -NoBuild`（1280 加 `-Resolution 1280x720 -Wide`）。
  - `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --no-restore` → 1956 pass / 0 fail。
- 复跑后 `git status --short`：只多出三份本轮独立报告（另有 DATA/VISUAL 席的；本席只写本文件），无 production/test 改动。

## 5. 诚实边界 / 未证

- 本轮没自然打完 20 波验证通关奖励结算；`KERNEL_PULT` 仍 dataOnly（M3 范围），reward/next 只按数据/validator/Core 与 R93 报告（非本席重测）。
- 未跑 CN locale 的提示文案（只静态确认 CN 两份字体 base 相等，故 MECH-01 高度差不出现；CN `LawnStrings.json` 有这些 key）；未开 HD/全屏；音频全程 runner `--mute`，只做源码 `PlaySfx` 对照，未做听感/实际输出波形。
- 未重扫 1-1..4-10 旧全量/旧探针；未跑 selftest/golden/validate/capability/gates（另一 DATA/VISUAL 席已跑同 HEAD 这些，日志见各自报告；本席只独立跑 Core + 两个 Godot 探针双窗）。
- 5-2 `intro` 缺失与 replay 30 波两项来自 DATA 席的报告，我未作为机制/音频断言独立取证，不把它们计为本席 PASS 或新编号。
- 我的 probe 日志 stderr 有大量既有 `Reanim 'FinalWave': no animations found` 等 warning 堆栈（作者 R93 亦同，非本席改动；probe 结论行不受影响）。
