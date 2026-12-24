# W5-M2 第十七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review17-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review17`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`7c34b89a4878ec65883178dd7679ec642932113f`（`7c34b89`）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit，工作树内只改本报告。落盘校订期间 lead 已于 06:32:01 将本轮三席报告提交为 docs-only `f4e80ec`（含本报告较早稿，生产代码未变）；本席随后对最终稿的文字/证据校订仍是未暂存修改，最终稿以工作树为准。仓外证据根=`D:\all\项目\DSH工作区`（下文相对此根）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0–§2/§5–§8（首通范围、W5 finished replay deferred）；`docs\W5_M2_R93..R104.md` 全文；`docs\INDEPENDENT_W5_M2_REVIEW1..16_{DATA,MECH,VISUAL}_R141.md` 逐份标题/结论/FAIL 摘要（R16 VISUAL、R15 VISUAL 等本轮相关报告重点）；`docs\W5_M1_R49..R93.md` 共 29 份逐份标题/修法/结论摘要。
> 范围：只验 5-2 / 5-1 / 近期改动（R104 为主）；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 之前或 W4 旧全量。

## 0. 结论（先给 lead）

**PASS（产品级，必需的 800×600 与 1280×720-Wide 双窗）— 未发现新的视觉 / 坐标 / 宽屏产品 FAIL（新 FAIL=0）。**

- HEAD `7c34b89` 相对 R15 PASS 的代码 `157ca67` 只有 **6 个 A、全在 `docs/`**：REVIEW15 三份 + REVIEW16 三份，共 672 insertions；`git diff 157ca67..HEAD -- src tests tools` 为空。被审生产代码仍为 R104 后的 `157ca67` 版本。
- 本轮在 HEAD 新构建并 fresh 重跑 locale-neutral 官方双窗：`R93W5M2Probe` 800×600 / 1280×720-Wide 各 **136 pass / 0 fail**（各 24 PNG）；`R49W5M1Probe` 5-1 边界双窗各 **144 pass / 0 fail**、`VALUES` 各 **91/0**、digest 同 `9C054AD5209480E2` len1068、各 37 PNG。四跑 exit0。
- 截图跨轮确定性：本轮官方 24+24+37+37 张 PNG 对 R16 fresh 对应目录 **24/24、24/24、37/37、37/37 SHA256 全同**。
- 新角度独立视觉探针：**新 seed 20261317**，对 5-2 与 5-1 的 slide-on/entry 边界做 **20+16 个 fresh-scene 单帧定点扫描**，并做多帧率 jitter 自然 `_Process` 验证。修正探针自身一个采样数阈值后，800×600 最终 **83 pass / 0 fail**、exit0、42 PNG；所有产品断言 PASS。**按 lead“立即落盘、不再扩跑”指令，本次新角度探针的 1280 版本未跑，不把 800 结果外推为 1280 独立探针通过；双窗产品判断只由上面 fresh 官方双窗的实跑数据支撑。**

| 本轮 fresh 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| 主仓 fresh Debug solution build（官方 800 runner 内） | exit0；0 warnings / 0 errors；5.06 s；`build.log` SHA256 `BE09DE80…7B66` | `work\runs\w5r17vis_m2_800\build.log` |
| 官方 `R93W5M2Probe` 800×600 | exit0；**136/0**；24 PNG；`run.log` SHA256 `3E8BDC6F14BA520ADD3EE303F32754A8B2E5D902748D00880203C6F4E535B16D` | `work\runs\w5r17vis_m2_800\run.log`；SUMMARY `:3159`；META `:3946` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 DLL `-NoBuild`） | exit0；**136/0**；24 PNG；`run.log` SHA256 `B32768E41E7733E66BC813D309939BB40C14E8D0E8A5D1DA36A1A81061FB3205` | `work\runs\w5r17vis_m2_1280\run.log`；SUMMARY `:3167`；META `:3952`；root=(133,0) |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144/0**；VALUES **91/0**；25 pots、reward FLOWER_POT、savedLevel42；37 PNG；SHA256 `938D449B7D873284A20B2630F7D05CB7E35A884ADD88A7260B0B397E8A3D5554` | `work\runs\w5r17vis_m1_800\run.log`；VALUES `:536`；DIGEST `:537`；SUMMARY `:2425` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144/0**；VALUES **91/0**；同 digest `9C054AD5209480E2` len1068；37 PNG；SHA256 `A60B654EA65A65354FE0561F81F55BF1C159A380148579CC437C8A5D32A8714F` | `work\runs\w5r17vis_m1_1280\run.log`；VALUES `:536`；DIGEST `:537`；SUMMARY `:2425` |
| 新角度 R17 视觉探针（scratch，800×600，新 seed20261317） | exit0；**83/0**；42 PNG；`run.log` SHA256 `51B534DC8A78D7BEA635AA7F93BE56F4E67373FCFD3B34F422331DD0DFA2CB9F`；1,765,788 B / 9568 行 | `runs\w5r17vis_final_800\run.log`；ENV `:14`；SUMMARY `:7441`；META `:9569` |
| 同探针原始 attempt（保留） | exit1；raw 82 pass / 1 fail；唯一 FAIL=J52-2 的**探针自身** `audit.Seen>=10` 门槛（实际 `seen=5`，其余产品计数器已全 0）；见 §4 | `runs\w5r17vis_natural_800\run.log`；FAIL `:7186`；SUMMARY `:7433`；SHA256 `D53D59F75BF54FEE1C29A25C988365E7745DB4B08402A04258134A65CE24A32B` |
| scratch Debug build（仓外） | exit0；0 errors / 164 warnings；9.89 s；`scratch-build.log` SHA256 `009C67A627F91AB77E1D60B3841EB92D3FEEBE758113955C6E8D569ACEA28671` | `work\w5-m2-review17-visual-r141\scratch-build.log` |
| **新的产品级视觉 / 坐标 / 宽屏 FAIL** | **0（必需双窗）** | — |

## 1. 官方双窗 fresh 的 R104 / 近期视觉-坐标核对

- 官方 800 的 R104 场景（本轮新日志，帧落点与 R16 不同）：5-1 首通自然 `first-1201 shift2500`，首可见 chooser UI 在 Timeline6500/Effective4000 为 **Intro/SlidingIn/age0/offY516**（clock655），并非 age25/Interactive；首个 PhaseChooser 在6750/4250，**clock681 entryClock680 age26**，`25+(681−680)=26`。真实 SUNFLOWER 点击在滑入期被拒、到 Chooser 后接受，bank1。[800 run.log:2860-2861]
- 官方 1280 同两行：首可见 UI 在6500/4000 为 **SlidingIn age0 offY516**（clock655），首 Chooser **clock680 entryClock680 age25**，`===clock−slideStart(655)`；点卡门同样先拒后收。[1280 run.log:2868-2869]
- 单帧 `+0.30 s` 跨过整段滑入+入场：双窗均 `SimClock30 → entryClock28 → age27=clock−3、Interactive、offY0、elapsed/preview427`；下一 tick `clock31 age28 elapsed428`，runtime仍Tick425/TL4250/Battle0。[800:2940-2941；1280:2948-2949]
- `Engine.TimeScale=20` 从 tick0 起自然 `_Process`（无 seek/helper）：本轮800首可见 `clock410 age10 SlidingIn`、首 Chooser `clock510 age110 Interactive`，`elapsed=simClock=550`；1280首可见 `clock408 age8 SlidingIn`、首 Chooser `clock508 age108 Interactive`，`elapsed=simClock=541`；两窗 `entryClock425`、边界审计 `bad=False mono=True entries=1`、从未 SlidingOut/None/重入，runtime仍Tick425/TL4250/Battle0。[800:3156；1280:3164]
- 官方 PNG 全同 R16 的同时，日志中 R104 的 TimeScale20 采样时钟与 R16 文档摘录不同（本轮800 age10并非R16的16；1280 age8同R16），说明本轮确实重新取得新帧相位，而非转抄旧日志。
- 官方 5-2 的34卡末位FLOWER_POT、候选卡警告/tooltip、20盆/买盆/叠种、Bungee 动态 rect/tooltip/max-mY、5-2首通20波奖励KERNEL_PULT art、finished→首通fallback与SHOP→Back仍全部在136项内通过；这些是回归，不充作本轮新发现。

## 2. 画面/像素证据（本轮官方）

- 官方双窗每窗24张 M2 PNG、37张 M1 PNG；本轮未逐张目检全部。实际目检三张本轮 fresh 图：官方 1280 `w5r17vis_m2_1280_01_chooser34_flowerpot.png`（面板贴左、34卡及FLOWER_POT末位/价格完整，右侧屋顶街景与僵尸预览存在，未见新白边、拉伸或文字越框）；独立800 `w5r17vis_final_800_S51_n033.png`（5-1 age23近入位、左锚面板与右侧预览完整）及 `w5r17vis_final_800_S52_n029.png`（5-2 age26稳态34卡）。另做程序化哈希确定性：四组官方 PNG 对 R16 fresh 对应目录逐张 SHA256 **24/24、24/24、37/37、37/37 全同**（文件均在 `work\runs\w5r17vis_*` 与 `work\runs\w5r16vis_*`）。
- 支持 R104 的可见证据链：800 首可见滑入 age0 offY516 属“面板自屏底下方入”，offY符合独立 double-smoothstep；宽屏 root offset=(133,0)、visible=(1066,600)，官方场景保持该宽屏映射。R16 的目检/像素带结论不作为本轮新证据，只作跨轮截图哈希对照。
- 独立新角度800像素核对：滑入中预测面板顶 `phys=87+offY`，实测深色带与pred相交在容差2.5px内。例：S52 n26 age23 offY0.505 pred87.505，bands含[82..86]及[88..88]；n27 age24 offY0.034 pred87.034→[82..87]；n28 age25 pred87→[82..87]；S51 n33 age23 offY0.505→同S52，n35 age25 offY0→87。起始N=3/4/5与S51 N=10/11/12的面板pred603/602.966/602.495在屏下（>h−3），按既有 PixelCheck 规则记 `PIXEL_SKIP`，不是FAIL；一旦pred入屏后新角度全部像素检查PASS。42 PNG含继承场景图；新增jitter最终图为settled offY0 pred87→band82..87。

## 3. 新方法 A：逐 tick 的 fresh-scene 单帧边界密集扫描（新 seed 20261317）

此前 R15/R16 的做法是少数 delta 采样（如0.10/0.15/0.30）与自然 TimeScale20；本轮换成**每个采样新建 LevelScene+全新profile，只调用一次 `_Process(N×0.01)`**，在两端边界前后逐点验证，避开重复使用同一场景的残留状态。scratch项目是本轮从 R16 仓外探针目录复制的独立副本，类/文件改名为 `W5Review17VisualProbe`，并校验关键源与主仓哈希相等（§5）。

### 3.1 5-2 无 DaveShift（20 点：N=2,3,4,5,6,10,19,24,25,26,27,28,29,30,31,35,40,50,74,100）

从 `SeekTo3970` 基线（Tick397/TL3970/SimClock0/UI None）起，每点只推进一次 N tick：
- N=2：仍无 UI、Intro、age0；N=3：首次 UI，`SlidingIn age0 offY516`；N=4/5/6/10/…/27 全部 `Intro + SlidingIn`，`age=N−3`，`Effective=3970+10N=4000+10age`，面板/bank/menu/Start 位置逐项等于独立 double-smoothstep oracle；`entryClock=0`。
- N=28：`PhaseChooser` 同一逻辑 tick 切 `Interactive`，`age25=clock28−3`、`Tick425/TL4250/entryClock28`、offY0/bankOff0/menuOff−10；N=29,30,31,35,40,50,74,100 全部 `age=N−3=25+(N−28)`，不再少/多计；Tick冻结425/TL4250/Battle0。
- 全20点：`preview elapsed==397+N==SimClock.Tick`，pool34、daveShift0、battle0。0 bad。日志 `[R17V S52_SWEEP ...]` 20行 + `[R17V PASS S52-1 :4600]`。

### 3.2 5-1 DaveShift2500（16 点：N=9,10,11,12,17,29,33,34,35,36,37,40,45,60,74,100）

fresh5-1 profile（pool33），`SeekTo6400` 后 `Effective3900`、`DaveShift2500`、`SimClock0`、UI None；同法每次只调用 `_Process(N×.01)`：
- N=9：无 UI；N=10首次 `SlidingIn age0`；N=10,11,12,17,29,33,34 全部 `Intro+SlidingIn age=N−10`，`Effective=3900+10N=4000+10age`，`Timeline=6400+10N=6500+10age`，曲线/按钮Y与oracle一致。R104原先被跳过的正是这里的Effective窗口，本轮逐点验证通过。
- N=35首次 `PhaseChooser/Interactive age25=clock35−10`，entryClock35、Tick=基线+35、TL6750/Effective4250；N=36,37,40,45,60,74,100全部 `age=N−10=25+(N−35)`，runtime Tick/TL/Battle冻结。
- 全16点：`preview elapsed=基线elapsed+N`，pool33、daveShift2500、battle0，0 bad。日志 `R17V S51_SWEEP` 16行 + `[R17V PASS S51-1 :6993]`。

## 4. 新方法 B：多帧率 frame-jitter 自然 `_Process`（新 seed 20261317，800×600 独立探针）

- **J52（5-2）**：AddChild前TimeScale1起，随后每帧切换 `{7.0,0.75,12.5,2.0,0.25,8.0,1.0,3.0,17.0,4.0}`，仅 `await ProcessFrame`，不seek/helper。51个快照；`firstUi clock403 age3 SlidingIn tick403 TL4030`（真实跨了2个tick到age3，未整帧污染）；`firstChooser clock462 age62 Interactive Tick425/TL4250/entry425/elapsed462`；final clock522 age122 elapsed522。可见样本 `seen=11`，`badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badAgeNeg=0`；runtime post-entry Tick425/TL4250/Battle0；preview每帧 elapsed==SimClock。`J52-1..4 PASS`（:7193-7196）。J52-PIX :7140 settled offY0 pred87 band82..87。
- **J51（5-1 DaveShift2500）**：fresh41/pool33；TimeScale周期 `{4.0,1.25,9.0,0.5,14.0,2.5,6.0,0.75,11.0,3.0}`；每帧仅ProcessFrame，Dave对话用玩家入口 `AdvanceDaveDialogue()` 清掉（clicks=4；前段冻结timeline属源语义）。首可见 `clock669 Effective4130 Timeline6630 SlidingIn age13 offY234.82`（slideStartClock656），故R104播种按Effective/逻辑钟而非raw：`age==clock−slideStart=13`；首Chooser `clock687 Timeline6750 Effective4250 entryClock681 age31`，`25+(687−681)=31`，`EntryClock==slideStart+25=681`。final clock715 age59 elapsed715；runtime Tick==EntryClock681冻结；可见样本seen6，所有审计计数器0，`uiIntro=1`且`introBad=0`，intro/entry后 age==clock−slideStart 全程成立，preview每帧delta elapsed==delta clock（abs elapsed==clock）。`J51-1..5 PASS`（:7434-7438），`J51_AUDIT` :7430。
- **探针自身误报透明记录**：首次 `runs\w5r17vis_natural_800`（SHA `D53D59F7…A32B`）exit1，唯一 FAIL `J52-2` 是本人把“可见采样数”门槛写成 `audit.Seen>=10`，实际该快慢混合周期只采到 seen=5；同一行 `badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badAgeNeg=0`，产品不变量并未失败。仅将探针门槛改为 `Seen>=3 且同时观察到SlidingIn与Chooser/Interactive` 后重编跑最终 `w5r17vis_final_800`（新tag、新日志、83/0），未改任何产品源码/断言或用旧结果冒充。原始失败日志原样保留。

## 5. 复现、源码身份与边界

- 官方 runner 为本轮使用的 locale-neutral 副本 `work\w5-m2-review17-visual-r141\runner-nolocale-r141vis.ps1`（从 R15 同名 runner 复制；SHA256 `6D0B2386AEC4C3863F716A6CC43700F30E03B8CF657A4B275458D7E2BF9DBBFF`）；与原 `work\r142-chooser-rerun.ps1` 仅少 `--locale/--lang` 两条CLI override（Compare-Object确认；避免已知R93内部profile=CN段被覆盖的非产品OBS）。
- 本席新角度 runner：`work\w5-m2-review17-visual-r141\run-scratch17vis.ps1`（SHA256 `B56439C6F8EF9E657BAFBA3E52B7A4CCF860BF406E8B7D95413BAAEE7CBB4B7E`），scratch=`work\w5-m2-review17-visual-r141\scratchproj`；探针 `src\Dev\W5Review17VisualProbe.cs`（72,850 B，SHA256 `886F4A346F9E6A8E6E7EFE1778410CADD44E89AD9B2718C6BBC7AAE61FE34CD9`）/`.tscn`（SHA256 `6D4A107AEA8AEDD702C728DA44680D3C455870874D6572F72A3514BB30290686`）。scratch关键生产源与主仓HEAD SHA256相等：`LevelScene.SeedChooser.cs 4AC69E21…0638A2`、`LevelRuntime.cs 25B9F4BA…9B1C7C`、`LevelRuntime.Advance.cs EA593931…BBEFAE`、`ActorSimulation.cs 7220C221…E7F476`、`SeedChooserLayout.cs 914DB5E9…A344747`、`5-1.json 3E1D9977…C048D8`、`5-2.json 171DC3D9…C116D8`。scratch为仓外副本，其中保留R16旧探针并新增W5Review17探针；未改主仓production/test。
- 复现命令（官方，均为本轮实际执行）：

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review17-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r17vis_m2_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review17-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r17vis_m2_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review17-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r17vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review17-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r17vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review17-visual-r141\run-scratch17vis.ps1 -Tag w5r17vis_final_800 -Resolution 800x600 -TimeoutSec 300 -NoBuild
```

- **边界**：① 新角度独立探针最终仅800×600；1280×720-Wide 本轮的PASS来自重新实跑的官方 `R93W5M2Probe`/`R49W5M1Probe`（各136/0、144/0），不声称本席新的S52/S51/J52/J51 场景在1280实跑；按lead收尾令未再扩跑。② 未重扫4-1之前/W4旧全量；未自然打穿20/10波；未重跑Core/golden/selftest/validate/gates/capability，不冒称。③ 未跑CN/HD/全屏；未重开W5 finished replay（deferred）；未把REVIEW15/16的旧日志当本轮fresh证据，只对它们做PNG跨轮哈希对照。④ 开工 `7c34b89` clean；审定的生产代码=`157ca67`，本轮仅 docs 提交。lead 收尾期间已把本轮报告 docs-only 落盘（含本报告的较早稿）；本席对最终稿最后的文字/证据校订仍以未暂存修改留在工作树，最终内容以工作树为准；本席未改 production/test/data、未暂存、未 commit。

## 6. 最终判定

**W5-M2 第十七轮视觉 / 坐标 / 宽屏席，审定 HEAD `7c34b89`（代码=`157ca67` R104，后续仅 docs），首通范围：PASS（产品级，必需双窗 800×600 + 1280×720-Wide）— 新视觉 / 坐标 / 宽屏产品 FAIL = 0。** 官方 `R93` 双窗各136/0（24 PNG×2），官方 `R49` 双窗各144/0、VALUES91/0、同digest（37 PNG×2），四组PNG对R16 fresh SHA256全同。新 seed20261317 的独立800探针最终83/0，首次以逐 tick fresh-scene 边界密集扫描证明 5-2 的 3→27→28 与 5-1 DaveShift2500 的 10→34→35 边界逐点对齐、无跳帧/漏tick/错位；多帧率 jitter 下 `age==SimClock−slideStartClock`、单次进入Interactive、零SlidingOut/重入、preview单钟守恒均成立。原始一次探针门槛误报已保留并解释，不是产品FAIL。
