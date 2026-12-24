# W5-M1 第十七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review17-visual`（独立只读；未参与 R49–R81 制作，也未参与前十六轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review17`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`9c01b595ac3a6467598b870f7e1d182988c86c86`（9c01b59，R81）。开工/收尾 `git status --porcelain` 均为空；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定 `work\r142-chooser-rerun.ps1`；本席的仓库外独立探针 runner `work\r142-review17-visual-scratch.ps1`（project=`work\w5-review17-visual-r141\scratchproj`，其 `src` 与主仓 HEAD 的 559 个 .cs 逐文件 SHA-256 相同）与 `work\r142-review17-extra.ps1`（旧探针）。所有探针、日志、截图均在 `work\w5-review17-visual-r141`、`runs\w5rev17vis_*`，不在被审仓库。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、无 HD、非全屏；独立探针 `Engine.TimeScale=0` 手动 Step，真实渲染循环慢速段 `Engine.TimeScale=0.3`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1 契约、§6 V0–V9（及 A/F/G 相关条目）；WORLD5_SCOPE §0/§1/§2.1；W5_M1_R79、R81 全文（R49..R78 结论/摘要）；前 16 轮 VISUAL 的结论/FAIL/复核项；本轮 R81 diff 全文与 PvZ `Lawn\Coin.cpp` 采集/Draw/GetColor 段（670-789、802-920、1047-1055、1386-1450）。

## 0. 结论（先给 lead）

**总判定：FAIL（仅门禁级、非生产缺陷）——生产视觉 / 坐标 / 宽屏行为本轮 0 个新 FAIL；R81 的 `HasCollectionDistance` 首帧修复双窗独立复验 PASS。但旧视觉探针 `R80CoinRenderProbe` 在 9c01b59 上由 47/0 变为 45 pass / 2 fail：该探针的手工 `CoinToken` 夹具没有随 R81 写上 `HasCollectionDistance=true`，且 tick0 采样的期望仍是旧公式（R81 报告 §5 已自认 R60/R80 未重跑）。按 FIDELITY_GATES G7「旧探针不能回归」，本轮不能判全绿。最小修复只动该 dev 探针的夹具/期望（不改生产）；若 lead 认定该 dev 探针不属门禁，则视觉席生产结论为 PASS。**

| 本轮 fresh 检查（9c01b59） | 结果 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600 | exit0；**117 pass / 0 fail**；VALUES 91/0 | `runs\w5rev17vis_800\run.log:536,1400`；`…\build.log` 0 err/0 warn |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**117 pass / 0 fail**；VALUES 91/0 | `runs\w5rev17vis_1280\run.log:536,1400` |
| **本轮独立探针 `W5Review17VisualProbe`** | 双窗各 exit0：**91 pass / 0 fail**（A/B 全飞行逐 tick + C 首帧 gap + D/E 真实 `_Process` 慢速循环） | `runs\w5rev17vis_p800\run.log:945`、`…p1280\run.log:945` |
| 旧 `R74PunctZProbe --case=all` 800 | exit0；**262 / 0**（R16 曾 260/1） | `work\w5-review17-visual-r141\runs\w5rev17vis_r74_800.log:2783` |
| 旧 `R105LimbCoordsProbe --case=all` 双窗 | 各 exit0；**51 / 0** | `…\runs\w5rev17vis_r105_{800,1280}.log:176` |
| 旧 `R60SunCardProbe` 800 | exit0；**71 / 0** | `…\runs\w5rev17vis_r60_800.log:397` |
| **旧 `R80CoinRenderProbe` 800** | **exit1；47 checks / 45 pass / 2 FAIL**（上一轮 47/0）→ 见 §3 | `…\runs\w5rev17vis_r80_800.log:192,231,233` |
| build（official runner 内 `dotnet build PVZGodotZP.sln -c Debug`） | exit0；0 warning / 0 error | `runs\w5rev17vis_800\build.log` |
| 工作树 / 提交 | 本席未改 production/test、未 commit；仓库内只新增本文档 | 本会话 `git status --porcelain` 空 |

## 1. R81 首帧 gap 修复双窗独立复验（PASS）

### 1.1 口径（只读核对）
- `src\Actors\SunCoin.cs:150-157`、`src\Level\LevelRuntime.Coins.cs:49-50`：在 `CollectionDistance` 后新增 optional `bool HasCollectionDistance = false`；仅在 `UpdateSuns`（`LevelRuntime.Update.cs:194-200`）与 `UpdateCoins`（`LevelRuntime.Coins.cs:698`）真正算出 pre-move 距离的同一 `with` 内置 true；点击/`BeginCoinCollection`/AutoCollect 入口保持 false。
- `src\Presentation\Actors\SunSprite.cs:63-70`：`hasDistance = Collected && HasCollectionDistance`；has=false 的 gap 帧 `scale = max(.01, sun.Scale)`、alpha 走 `distance=0 → .35`；has=true 才用 `CollectedScaleForValue(value, CollectionDistance)`。`CoinSprite.cs:85-94` 同构（gap 用 `coin.Scale`）。
- 源对照：PvZ `Coin::Collect()`（`Coin.cpp:1047-1055`）只置 `mIsBeingCollected` 不改 `mScale`；`mScale` 只在 `UpdateCollected`（`:728-729`）由 pre-move `mCollectionDistance` 写；`GetColor`（`:775-780`）在 `mIsBeingCollected` 时用 `mCollectionDistance`（0）→ `.35`；`Coin::Draw`（`:802-804`）每帧 `SetColor(GetColor())`。因此 R81 的「站立 scale + alpha .35 一帧 → 下一 tick 换 pre-move 公式」与原版 gap 语义一致（alpha .35 系第十六轮已认可的 GetColor 口径，本轮不重开）。

### 1.2 本轮独立探针 C：gap 帧（`Collected=true, HasCollectionDistance=false`）双窗逐项
以下 800 与 1280-Wide 的数值**逐字相同**（1280 行号相同）。`R17V OBS C…` 行号来自 `runs\w5rev17vis_p800\run.log`（`…p1280\run.log` 同行号）。

| 场景（真实 production API） | gap 前 | gap 帧（零 tick，未 Update） | 下一真实 Step 后 | 证据行 |
| --- | --- | --- | --- | --- |
| 手动点击 `CollectSunAt` Sun 15 | scale .5 / α1 | **.5 / .349999994**（token.Scale .5，Has=false，CD=0） | Has=true；CD=pre 446.010101；scale .5 / α1 | :535 及相邻 PASS |
| 同 Sun 25 | 1 / 1 | **1 / .349999994** | Has=true；scale 1 / α1 | :554 |
| 同 Sun 50 | 2 / 1 | **2 / .349999994** | Has=true；scale 2 / α1 | :562 |
| 同 Sun 123 | 4.92 / 1 | **4.92 / .349999994** | Has=true；scale 4.92 / α1 | :568 |
| 真实 `SpawnProducedSun(25…)` 生长 6 tick 后点击 | .520000041 / 1 | **.520000041 / .349999994** | Has=true；按 pre-move 公式 | :575 |
| 手动点击 Gold / Silver / Diamond（`SpawnCoinForTest`+`CollectCoinAt`） | 1 / 1 | **1 / .349999994**（Has=false；Diamond reanim 可见且 scale1/opacity .35；Gold/Silver UsesDollarFace=true、reanim 隐藏） | Has=true；CD=pre；clamp(pre*.05,.5,1) / clamp(pre*.035,.35,1) | :581 / :590 / :598 |
| **AutoCollect ON 自然天空阳光**（`_skySunCountdown=1`→生产 `UpdateSuns` 尾部 spawn） | — | 生成帧 id6 value25 Falling=true Collected=true Has=false：tokenScale **1**，viewScale **1**，viewAlpha **0.349999994** | 下一 Step Has=true，CD=pre，scale/α=公式 | :604 |
| AutoCollect ON produced sun（`SpawnProducedSun` 初始 .4） | — | Has=false：tokenScale **.400000006**，viewScale **.400000006**，α .349999994（不是 .2 也不是 .5） | 下一 Step Has=true；value25 满 scale=1 | :609 |
| AutoCollect ON `AddCoin` Gold | — | Collected=true Has=false：tokenScale 1，AppliedScale **1**，α **.349999994** | 下一 Step Has=true，CD=pre | :612 |
| `FROM_PRESENT` Gold，age 80 自动 `BeginCoinCollection` | — | Has=false：tokenScale 1，AppliedScale **1**，α **.349999994** | 下一 Step Has=true，CD=pre | :616 |

另外两组（双窗同）：gap 帧的 view 仍在 token 坐标（800 `(400,300)`；wide 同 token，view `(400,300)` content-local；尚未吃 HUD shift，rootX=133），重复 `Sync`（无 tick）仍为站立 scale / α .35；Has 变 true 的那一 tick 两个窗口一致按 pre-move 距离公式走。

### 1.3 真实 `_Process` 慢速循环（非合成；`Engine.TimeScale=0.3`，60fps）
- **D 点击零 tick**（双窗）：await 一帧后若 `BattleTick` 未变即真实 `_Process` 的 `AdvanceRuntime` 得 0 tick：`trials=5 zeroTick=4 zeroOk=4 stepped=1 stepOk=1 skip=0`（`…p800\run.log:779`、`…p1280\run.log:779`）。4 个零 tick 帧实际读到 `Has=false, scale=1, alpha=.349999994`；1 个走了 tick 的帧读到 pre-move 公式（scale 1/α1）。没有 .5 闪烁。
- **E AutoCollect 自然天空阳光生成帧**（双窗）：真实 `_Process` 中置 countdown=1 后等帧；800 `attempts=9 spawnGap=3 spawnGapOk=3 spawnAdvanced=0`（`:943`；3 个生成帧为 :938,:940,:942），1280 `attempts=8 spawnGap=3 spawnGapOk=3 spawnAdvanced=0`；每个生成帧均 `Has=false tokenScale=1 viewScale=1 viewAlpha=.349999994`。

### 1.4 截图实看（非只读属性）
- `runs\w5rev17vis_p800\w5rev17vis_p800_c_sun25_standing.png` / `…_c_sun25_gap_zero_tick.png` / `…_c_sun25_after_first_step.png` 与 1280 同名文件（另有 `c_coin_gold_gap_zero_tick.png`、`c4_autocollect_sky_sun_spawn_gap.png`）。
- 像素差（阈值 L>8）：800 standing→gap 改动区 bbox `(356,259)-(440,344)` = **84×85**，是整枚站立太阳的 footprint；1280 为 `(588,311)-(689,413)` = **101×102** ≈ 84×1.2（1280 窗口为 1066×600 可见逻辑×1.2），同样整枚。也就是 gap 帧只把亮度压到 α .35，尺寸未缩到一半（旧 R79 的 .5 半尺寸已消失）。裁剪/差图：`work\w5-review17-visual-r141\crop_800_gap.png`、`crop_wide_gap.png`、`crop_wide_stand.png`、`diff_wide_crop.png`。

## 2. 全飞行逐 tick 独立重导（PASS，双窗 hash 逐字同）
不读 `CollectionDistance` 做期望：每帧用**上一帧 token 位置**到 runtime 目标重算 pre-move 距离，再套源 clamp（sun `CollectedScaleForValue(value,pre)`；coin `clamp(pre*.05,.5,1)` / `clamp(pre*.035,.35,1)`），并独立重导 wide 的 `view/token = −rootX*p`（p 用 post-move 距离归一）。

| 轨迹 | 帧数 | 双窗 FNV hash | 末帧 pre / post | 末帧 scale / alpha | 800 view；1280 view |
| --- | ---: | --- | --- | --- | --- |
| 自然首枚 sky sun（真实点击） | 79 | **DF0B209726244212** | 8.16901684 / 7.78001785 | .5 / .349999994 | (52.7540131,30.6355762)；(-80.2459869,30.6355762) rootX=133 |
| Gold（AddCoin→CollectCoinAt） | 71 | **5D50A1668E4B3B44** | 12.0200968 / 11.4476995 | .601004839 / .420703381 | parentX 0；−133 |
| Silver | 71 | **5D50A1668E4B3B44** | 同 Gold | 同 Gold | parentX 0；−133 |
| Diamond | 71 | **8AF46B85783AF84C** | 12.077774 / 11.5026512 | .60388869 / .422722101 | parentX 0；−133 |

- 逐帧 miss=0 / viewMiss=0（800 全三项 maxErr=0；wide maxViewErr 最大 1.335e-05）；`p1=1` 仅末帧；`firstBelow=60` 两窗同（sun 与三币）；`minScale` 见上。证据：`…p800\run.log:180-186,350-389` 与 `…p1280\run.log` 同行号。
- 末帧锚点与 R79/R16 相同：sun pre 8.169018/post 7.7800179；Gold/Silver pre 12.0200968/post 11.4476995=scale .60100484/alpha .420703388；wide 到 `−133` 且可见距离==runtime post 距离。

## 3. 新 FAIL（门禁级、非生产）：`REVIEW17-VIS-01` — 旧探针 R80CoinRenderProbe 的手工夹具未随 R81 `HasCollectionDistance` 更新

### 3.1 实测
- 在 HEAD 9c01b59 上 fresh 跑 800×600 `R80CoinRenderProbe`：exit1，**47 checks / 45 pass / 2 fail**（`work\w5-review17-visual-r141\runs\w5rev17vis_r80_800.log:233`）；上一轮 7679d3d 时 47/0（`work\w5-review16-visual-r141\runs\w5rev16vis_r80_800.log:232`）。
- FAIL 1（`:192`）：`collected flight: CoinSprite.AppliedScale/AppliedAlpha match the runtime formula at every sampled tick`。根因行 `:166`：`tick=0 … dist=0.0000 viewScale=1.00000 expScale=0.50000 viewAlpha=0.35000 expAlpha=0.35000`——这是点击后零 tick 的 gap 帧，R81 后按源应保持 `scale=1, α=.35`，而旧探针仍按 `clamp(CD*.05)=.5` 期望。
- FAIL 2（`:231`）：`overlay collected Apply(distance=16): AppliedScale=0.8, AppliedAlpha=0.56 … | scale=1.000 alpha=0.350 usesFace=True reanimVisible=False`。探针在 `src\Dev\R80CoinRenderProbe.cs:430-435` 的 `ProbeToken(... collected)` 手工 `new CoinToken(... CollectionDistance: …)` **没有**写 `HasCollectionDistance: true`；R81 把「CD 有值」改为还必须 `HasCollectionDistance=true` 才走采集公式，于是该合成 token 落入 gap 语义 → 1/.35。真实 runtime 生成的 token 在首次 collected Update 必被写 `Has=true`（本轮探针 C/D/E 证实），故此状态生产不可达。

### 3.2 判定与最小修复
- 这是 **dev 探针夹具/期望过期**，不是生产视觉 / 坐标 / 宽屏缺陷（本轮独立探针 91/0 ×2、R49 117/0 ×2、R74 262/0、R105 51/0 ×2、R60 71/0，均证生产行为正常）。R81 报告 §5 自认「R60SunCardProbe/R80CoinRenderProbe 未重跑」；16 轮曾把这两探针跑到 71/0、47/0。
- 但按 FIDELITY_GATES G7「旧 bug 探针不能回归」，一个仓库内旧视觉探针现在红，必须有人闭环：`R80CoinRenderProbe.ProbeToken` 在 collected 时补 `HasCollectionDistance: true`；其 `TestRuntimeCollection` 的 `dist/expScale`（`:384-393`）在 `!c.HasCollectionDistance` 的 tick0 gap 帧改为「scale=standing、alpha=.35」的期望（或跳过 gap 帧，从下一 tick 起采）。只改 dev 探针，**不需要改 production**。修复后应重跑 R80→47/0 再判绿。

## 4. 本轮换的新方法 / 新角度（gate §0.6）
1. **gap 帧按 sun 值曲线全面化**：不只 R49 的 Sun25，独立探针在 Sun 15/25/50/123 四条曲线逐个造「点击→零 tick Sync」：gap scale 必须等于各自的 standing mScale（.5/1/2/4.92），排除任何「0→clamp 下限」的固化。
2. **produced sun 生长中间态**：真实 `SpawnProducedSun` 生长 6 tick 到 scale .520000041 再点，gap 必须保持 .52（不是 .4、不是 .5）；AutoCollect 生成 produced sun 必须 .4/.35（不是 .2、不是 .5）。
3. **AutoCollect 的真实生产路径**：自然天空阳光（`_skySunCountdown=1` 由 `UpdateSuns` 尾部 `AutoCollectSunIfEnabled` 生成）、`AddCoin` 的 auto hook、以及 `FROM_PRESENT` age=80 的 auto `BeginCoinCollection`，都逐个在「生成/翻转那帧」读到 Has=false、站立 scale、α.35；下一 tick 才 Has=true 的 pre-move 公式。
4. **真实 `_Process` 循环而非合成状态**：`Engine.TimeScale=0.3` 真窗循环里等 `process_frame`，统计真实 0-tick 点击帧（4/4 零 tick 帧 scale=1/α.35）与真实 AutoCollect spawn 帧（双窗各 3/3）；不是直接调 `Sync` 的合成。
5. **截图整枚 footprint 像素差**：standing→gap 的差异区 bbox 在 800 为 84×85、1280 为 101×102（×1.2 窗口），证视觉上是「整枚变淡」而非「缩到一半」；仅数据属性外再给像素证据。
6. **逐 tick 独立重导 + 双窗 hash**：全飞行不是读 token 的 `CollectionDistance`，而是从上一帧 token 位置重算；800/wide 79+71×3 帧 hash 逐字相同（DF0B… / 5D50… / 8AF4…）。

## 5. 残余 / 未证（不写成 PASS）
- **未跑**（lead 收尾指示「不扩跑」）：Core `dotnet test`、validate-data、selftest、save golden、capability、CoordinateGate/LevelIdGate（均为前轮记录，本轮未 fresh）；未跑 1920×1080、HD 开、中文、全屏；未跑 5-2..5-10、自然通关整关、录屏/人耳。
- gap 帧 alpha .35 依据源 `GetColor` 与 R16 结论；源 reanim attachment 的 color override 上一次 Update 才写（PvZ `Coin.cpp:765`）这条理论 nuance 本轮不重开（源无零 tick 帧，不可直接对录）；这是口径声明、非本轮新 FAIL。
- R80CoinRenderProbe 只有 800 这次 fresh（探针原设计 800 像素 oracle）；R80 未跑 wide。R60/R74 只跑 800；R105 双窗。
- 本轮未重新证明 R81 之外的其它 W5-1 视觉区（层序/动画/音效）全部；只 fresh 重跑 R49 117/0 ×2（含既有层序/预览/动画项）、R74、R105、R60。

## 6. 复现命令与证据索引

```powershell
# 官方 R49 双窗（9c01b59，800 内含 build sln）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev17vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1200
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev17vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1200 -NoBuild
# 本轮独立探针（仓库外 scratchproj，src 与 HEAD 559 .cs 同 hash）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-visual-scratch.ps1 -Tag w5rev17vis_p800 -Locale en -Resolution 800x600 -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-visual-scratch.ps1 -Tag w5rev17vis_p1280 -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
# 旧探针 800/双窗
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-extra.ps1 -Tag w5rev17vis_r74_800 -Scene res://src/Dev/R74PunctZProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all'
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-extra.ps1 -Tag w5rev17vis_r105_800 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all'
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-extra.ps1 -Tag w5rev17vis_r105_1280 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 1280x720 -Wide 1 -Extra '--case=all'
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-extra.ps1 -Tag w5rev17vis_r60_800 -Scene res://src/Dev/R60SunCardProbe.tscn -Res 800x600 -Wide 0
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review17-extra.ps1 -Tag w5rev17vis_r80_800 -Scene res://src/Dev/R80CoinRenderProbe.tscn -Res 800x600 -Wide 0
```

| 证据 | 路径 / 行 |
| --- | --- |
| 官方 R49 800 / 1280（117/0） | `runs\w5rev17vis_800\run.log:536,1400`；`runs\w5rev17vis_1280\run.log:536,1400`；build `runs\w5rev17vis_800\build.log` |
| 独立探针 800 / 1280（91/0） | `runs\w5rev17vis_p800\run.log`（:180-186 A；:350-389 B；:535/554/562/568 C sun；:575 C2；:581/590/598 C3；:604/609/612/616 C4-C7；:779 D；:938-943 E；:945 SUMMARY）；`…p1280\run.log` 同行号 |
| 探针源码（仓库外） | `work\w5-review17-visual-r141\scratchproj\src\Dev\W5Review17VisualProbe.cs` / `.tscn` |
| R74 / R105 / R60 / R80 | `work\w5-review17-visual-r141\runs\w5rev17vis_r74_800.log:2783`；`…r105_{800,1280}.log:176`；`…r60_800.log:397`；`…r80_800.log:166,192,231,233` |
| R81 生产源 | `src\Actors\SunCoin.cs:150-157`；`src\Presentation\Actors\SunSprite.cs:60-70`；`CoinSprite.cs:83-94`；`src\Level\LevelRuntime.Update.cs:191-200`；`LevelRuntime.Coins.cs:49-50,695-698`；`src\Dev\R49W5M1Probe.cs:1740-1828` |
| R80 探针过期夹具 | `src\Dev\R80CoinRenderProbe.cs:384-393`（tick0 旧期望）、`:430-435`（ProbeToken 未写 HasCollectionDistance）；`docs\W5_M1_R81.md` §5（自认未重跑 R60/R80） |
| 原版 | `PvZ\Lawn\Coin.cpp:53-69,594-605,608-731,775-789,802-804,1047-1055,1386-1403` |

**最终判定：第十七轮视觉 / 坐标 / 宽屏门禁 FAIL（仅 `REVIEW17-VIS-01`：旧 dev 探针 R80CoinRenderProbe 45/47，夹具未随 R81 `HasCollectionDistance` 更新，非生产缺陷）。R81 首帧 gap 修复在本轮双窗真窗独立探针（91/0 ×2）和官方 R49（117/0 ×2）中逐项 PASS；全飞行逐 tick pre-move 重导双窗 hash 逐字相同（DF0B… / 5D50… / 8AF4…）；R74 262/0、R105 51/0×2、R60 71/0。**
