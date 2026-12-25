# W5-M3 第十八轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review18-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review18`。
> 项目：`D:\all\项目\PVZGodotZP`；**审定代码 HEAD=`c8440bb625caae6e80fef5efe390950a6897bd51`（c8440bb，R122 = 第十七轮 2 项 FAIL 的修）**。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件（落盘时主仓另见并行 DATA/VISUAL 席新增的未跟踪 review18 报告，不属本席）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R122 全链**，**首通**。W5 finished-adventure replay 按 WORLD5_SCOPE §8.11 明确 deferred；W5-M3 磁力吸 Z22 Ladder 按 §8.12 defer 到 M4 前，均不阻断 M3、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」，行号基于该快照）。证据根：`D:\all\项目\DSH工作区`（未写全路径的相对此根）。本轮 scratch=`work\w5-m3-review18-mech-r141\scratchproj`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0/§2/§8（含 §8.11/§8.12）；`docs/W5_M3_R122.md`、`R121.md` 全文；W5_M3_R105..R120 关键修法/结论；`INDEPENDENT_W5_M3_REVIEW1..17_{MECH,DATA,VISUAL}_R141.md` 的结论/判定，REVIEW17 MECH 全文与 REVIEW17 VISUAL/DATA 的相关 §2/§4；`git show HEAD` 全部 7 文件 diff；源 `LawnDialog.cpp:99-155,237-383`、`Graphics.cpp:748-763,851-1050`、`CutScene.cpp:181-189`、`Widget.cpp:274-283`、原版 `DwarvenTodcraft15.txt` 层度量。仓内/常用 work 目录未定位到题述合并文件 `W5_M3_R105-R122.md`，本席改读逐轮原文及上轮报告，不伪称读取该合并文件。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十八轮机制 / 音频席（HEAD c8440bb，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- **R122 的 EN 警告对话框几何经源公式对账 + fresh 官方双窗 + 本席新 scratch 双窗三重复验成立**：EN SUN 3 行 block **72**、EN ROOF 2 行 block **48**（不是 30）；两者 dialog **`(193,146) 413×308`**，YES **`(224,374) 163×46`**、NO/Re-pick **`(400,374) 163×46`**，`_chooserLastWarningBodyCenterX=394.5 = dialogCenter 399.5 − 5`。CN ROOF 仍 **`413×254@(193,173)`**、y347、block20、bodyCx394.5。R17-DATA-01 / R17-VIS-01 的根因（源 `GetWordWrappedHeight` 少算一个 24px 行块→短 54px center tile）已不通。
- **R122 的 Bungee 预览层修经实际 Node Z 成立**：真 5-2 chooser seed **2026121700**：previews=9 / ordinary=8，`topRowY54=1` 且 z **7**、min ordinary z **7**、全部 ordinary 仍 `5+int(clamp(Y/20))`；Bungee `State.Row=0/Y=50/X=950`、root **5**、可见 `BungeeArmsOverlay` relative **1** → 有效 **6 < 7**；`BungeeCord` relative −1 → 有效 **4**；`GroundShadowPreviewLayer` z4 index **55 < Bungee 64**、无其它 z4..6 later sibling；`BungeeTarget` 隐藏；遍历 Bungee 全部可见 CanvasItem 后最大相对 z 恰为 +1（arms），不存在更高子层。战斗 Bungee 未被波及：真 5-2 Battle spawn Z_21 后 `IsPreview=false`，PickTarget 把 row 置为 1（`BungeeComponent.cs:206`）→ rootZ **93 = RowBandZ.BungeeInitial(1) = BattleZIndex**，arms relative **2** → 有效 **95**；非预览常量未泄漏。
- **R121 原版警告窗 / 吃食修在 R122 上无回归**：fresh 官方 M3 双窗 108/0 中 R120/R121 全部 pin 仍 PASS；本席新 seed 2026122503–2506 独立真窗复验「无黄油 immediate 20」「黄油同 tick 仍 20、冻结 k1..k20=19..0」「stale pending 由 StopEating 先清、下一餐首拍 20」均成立。官方 M2 142/0 中 R121 警告 native 皮肤/字体/按钮/命中/仅 down 的 gravebutton 音频、键盘静音全 PASS。
- **fresh 主仓六跑全绿（本席自跑）**：R105 5-3 **108/0 ×2**；R93 5-2 **142/0 ×2**；R49 5-1 **144/0 ×2**，battle digest `9C054AD5209480E2` len1068 同；fresh solution build **0 warn / 0 err**；Core **1999/0/0**；CoordinateGate / LevelIdGate PASS（205/185 files）；`git diff --check HEAD` exit0 空。
- **本轮新角度（非复读作者）**：仓外 scratch 从 HEAD 全量 mirror 源码（排除 bin/obj 后 source mismatches=0），新写 `W5Review18MechR122Probe`（源码探针非仓内），用 fresh seeds 2026122501–2506 真窗双分辨率各 **64 pass / 0 fail**；另由源字体度量独立重算 `GetWordWrappedHeight`/CalcSize 几何再逐项对实现字段；并专门查了可见复合 z 的最大值、BattleZ、以及 warning 清空后的状态。
- **音频**：`git diff HEAD~1 HEAD -- src ':!src/Dev'` 对 Audio/PlaySfx/PlayFoley/PlaySample/PlayMusic/CueLog/PlayCue/Rng/Random **0 命中**；R122 production 改动仅布局/绘制/Z。fresh M3 R108 命中/落地 cue（`run.log:254,:479`）、M2 R97/R98 警告 pointer-down-only gravebutton/tap 断言全 PASS。全部 Godot 跑 `--mute`，未作实声听感，本轮无新音频 FAIL。
- **2 条非阻断 OBS（不计 FAIL；详见 §4）**：`OBS-18-M-01` R122 正文垂直居中仍用 float `*0.5f`，源 `LawnDialog::Draw` 是 C++ 整数除法 → EN SUN/ROOF baseline ±0.5px；源 `WriteString` 整数居中 vs 项目 float 居中 → ROOF 两行偶宽各 +0.5px。`OBS-18-M-02` R122 新诊断字段 `_chooserLastWarningBodyBlockHeight/_chooserLastWarningBodyCenterX` 在 `ClearChooserWarningState()` 未归零（清后仍 48/394.5；无产品读者，Show 时重新 Layout）。与并行 DATA 席的 ±0.5px OBS 独立同结论。

## 1. R122 改动 / 原版规则静态对账（HEAD c8440bb，基线 13b9012）

### 1.1 R17-DATA-01 / R17-VIS-01：`GetWordWrappedHeight` 换成源 n 行块高
- 源 `Graphics.cpp:863` `aYOffset = ascent - ascentPadding`；每写一行 `aYOffset += lineSpacing`（:995,:1013）；`:1029` 返回 `aYOffset + GetDescent() - lineSpacing` → 对 n 行 = **`(n-1)*lineSpacing + height - ascentPadding`**（`GetDescent()=height−ascent`，`Font.cpp:59-77` `GetHeight=mHeight`、`GetLineSpacing=mHeight+LineSpacingOffset`）。源 `DwarvenTodcraft15.txt:98,104-105`：Ascent18、AscentPadding0、LineSpacingOffset0、无 `LayerSetHeight` → mHeight=mDefaultHeight **24**（`ImageFont.cpp:1318-1327`），fnt `lineHeight=24 base=18` 与本席 scratch 实读 `body=24/18` 同。故 2 行块 **48**、3 行 **72**。
- 项目 `src\Level\LevelScene.SeedChooser.cs:1205-1210`：`wrappedHeight = lines.Count * bodyFont.LineHeight` → 24n（EN），`height += Ceil(block)+30`。`height` 初值 35+36+45=116；header `DwarvenTodcraft24` `LineHeight36`+10=46；body 后 +24（Dialog null button mButtonHeight）→ 2 行 `116+46+78+24=264`，`(264−254)%54=10` 补 44 → **308**；3 行 `116+46+102+24=288`→**308**。与源 `LawnDialog.cpp:99-155` 的 `CalcSize`/`IMAGE_DIALOG_CENTERLEFT.mHeight=54` 向上取整一致。
- 宽度链未改：初始 82+`DwarvenTodcraft24`「Warning」实测 119=201 ≤ minImageWidth 320 → 320；body 再加 93 → **413**；x=(800−413)/2=**193**、y=(600−308)/2=**146**。按钮 `LawnDialog::Resize`：areaX=31、areaY=H−36−46+2=**228→abs374**、areaW=413−74=339；`(339−10)/2−46−(36+35)+1=48→46*2=92` → 宽 163，YES x=224、NO x=400；全部与 fresh 实测逐字段相等。
- CN 路径也改为 `lines.Count*20`（cn15 lineHeight20），官方双窗 CN ROOF 仍 `413×254@193,173`、block20、bodyCx394.5、DTC 路径不变。CN 属本地化字体约定（源无 CN 字体），本席未以 CN 新几何计机制 PASS/FAIL。

### 1.2 正文 rect 中心 dialog−5（R17-MECH OBS 的源应然）
- 源 `LawnDialog.cpp:370-382`：`aLinesAreaWidth = width − contentLeft − contentRight − 4 = 413−36−46−4 = 327`，`aRect.x = contentLeft+2 = 38`（背景 inset 0）→ 中心 `38+327/2=201.5`（相对 dialog）→ 绝对 **394.5 = 399.5−5**。项目 `SeedChooser.cs:1234-1236` 字段与 `:1275` 绘制 `bodyCenterX=centerX−5f` 双窗读得 **394.5**；title 仍 dialog 中心（源 `WriteCenteredLine` 以 mWidth 居中是 dialog 中心；本席按 DTC24 fnt 算 title 宽 119，413−119=294 偶数 → 源整数 x=147 与项目 x=147 同，无 parity 差）。
- 源 `aLinesAreaHeight = height − contentBottom − bg − mButtonHeight − aFontY − 55 = 308−36−24−126−55 = 67`，`aFontY` = 80 + (−0+36+10) = 126。源 `(aLinesAreaHeight − aLinesHeight)/2` 是 **int 除法**；项目 `*0.5f` 是 float → §4 OBS。

### 1.3 R17-VIS-02：preview arms 相对 +1，严格 < 顶行 ordinary z7
- `src\Actors\ActorRenderOrderRules.cs:46-50` 新增 `PreviewBungeeArmsRelativeZIndex=1`，`PreviewBungeeMaxRelativeOverlayZIndex := 1`，`PreviewZIndexFor` 未改（Bungee preview 5，ordinary 5+clamp(Y/20,0,40)）。`src\Presentation\Actors\PlantZombieActors.cs:2783-2815` `SyncBungeeAux` 用 `State.IsPreview ? 1 : 2` 同时设创建与每次同步的 `_bungeeArmsPlayer.ZIndex`。cord −1、target 仅 `!IsPreview` 可见（`:2826-2835`）未改；`BattleZIndex`/SyncVisualFrame 非预览分支未改（`Actor.cs:262-269`）。
- 源 `CutScene.cpp:181-189`：普通 preview LAWN、Bungee 明确 GROUND→全复合在普通 preview 下，未改；R121 的 root5 仍高于 PreviewLayer shadow4。
- 本席 scratch 实测见 §3.2；不依赖官方 seed20261277（minOrd=8）或作者截图，使用题定 **seed2026121700** 的 top-row ordinary y54 z7 直接暴露旧 tie 并验新 6<7。

### 1.4 R121 吃食修的覆盖（R122 无 revisiting）
- `git diff --name-only HEAD~1 HEAD` = docs R121/R122、`ActorRenderOrderRules.cs`、`LevelScene.SeedChooser.cs`、`PlantZombieActors.cs`、`R93W5M2Probe.cs`、`W5M3R121Tests.cs`；R121 的 `ActorInstance.cs` / `WalkerComponent.cs` / `LadderComponent.cs` / `ActorSceneBridge.cs` 一行未动。
- 源码规则（`Zombie.cpp:8869-8877` DetachShield LADDER：吃中 `PlayZombieReanim("anim_eat",LOOP,20,0)`；否则 StartWalkAnim(0)）与 R119–R121 的 bridge immediate Sync / StopEating 清 pending / frozen 冻结 blend 规则沿用；本席以完全新的 seeds 重新实跑，不引用旧日志（§3.3）。

## 2. 本轮 fresh 主仓实跑（本席自跑，不是引用作者/并行席）

工作根 `D:\all\项目\DSH工作区`；全程真 Windows 窗（非 headless）、`--mute`、每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile、Locale en、HD=false、非全屏；800×600 默认，1280×720 `-Wide`。runner：`work\r142-chooser-rerun.ps1`（M3/M1）和 `work\r142-chooser-rerun-r13data.ps1`（M2，同前轮 CN/profile 夹具；通用 runner 的 locale/en 注入会覆盖 CN 段故不用于 M2）。入口 `work\w5-m3-review18-mech-r141\run-official.ps1`；全部 exit0、timedOut=False。

| 检查 | 结果 | 日志（相对 DSH工作区）及 SHA256（全 64 hex） |
| --- | --- | --- |
| fresh solution build（M3 800 内） | **0 warning / 0 error**，84 B | `runs\w5m3r18mech_m3_800\build.log`；`ADB916CFE0A2C8498575CAC2221055BBF3D431E46E445EF3B9EB6B8081B31DFC` |
| R105 5-3 800×600 | **108 pass / 0 fail**；`:717`；9.05 s | `runs\w5m3r18mech_m3_800\run.log`；132663 B；`956BFB65DBB650FF1407894598FA4B0A9E73F7120599386225AB8B6B0895C90F` |
| R105 5-3 1280×720-Wide | **108 / 0**；`:717`；9.11 s | `runs\w5m3r18mech_m3_1280\run.log`；132360 B；`8838911E98A7F5C4EF9FE2701E55F6A6873051063980228683755386554BCB11` |
| R93 5-2 chooser 800×600 | **142 / 0**；`:3318`；44.22 s | `runs\w5m3r18mech_m2_800\run.log`；636387 B；`42DDD56F5CC42705C1DB8B8667D0EFAAA3874150472572992EB3B183F91769BE` |
| R93 5-2 chooser 1280×720-Wide | **142 / 0**；`:3326`；58.78 s | `runs\w5m3r18mech_m2_1280\run.log`；636247 B；`E4AA73B85CFAEE76B206F87F2B1D8A987904CC1B4D46E463072677E6652F6043` |
| R49 5-1边界 800×600 | **144 / 0**；`:2414`；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5m3r18mech_m1_800\run.log`；429070 B；`EFE37311BDED9D18D2A4AC959611354EB4CB3CEE1FB4AA79CA2DC6C5EDD61058` |
| R49 5-1边界 1280×720-Wide | **144 / 0**；`:2414`；同 digest | `runs\w5m3r18mech_m1_1280\run.log`；429276 B；`69EFFE753D38583EB527CAAD14B7BDEFFF4E3446DDBE7AC9B5C6702528378A49` |
| Core full（`dotnet test ... -c Debug --no-build --nologo`） | **1999 passed / 0 failed / 0 skipped**，exit0，16 s | `work\w5-m3-review18-mech-r141\core-full-tests.out`；334 B；`EC4D672E4F127B3E90B67B28CD33AFC7E075384332A4B98B51A29483EA54AA2E` |
| CoordinateGate / LevelIdGate | PASS（205 files）/ PASS（185 files） | `...\coordinategate.out`（110 B，`8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`）、`...\levelidgate.out`（148 B，`76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955`） |
| `git diff --check HEAD` | exit0，空 | `...\diffcheck.out`（0 B） |

- fresh 官方 M2 的 R122 pin（800 `:203`/`:2254`；1280 `:203`/`:2262`）：`lines=2 block=48 bodyCx=394.5 ... dialog=(193,146,413x308) yes=(224,374,163x46) no=(400,374,163x46) sunBlock=72`；`previews=9 ordinary=8 topRowY54=1 topZ=[7] minOrd=7 formula=True ... rootZ=5 armsRel=1 armsVis=True armsEff=6 cordRel=-1 cordEff=4 ... shadowIdx=55 bungeeIdx=64 shadowTree=True`。CN 800 `:913` / 1280 `:920`：`dialog=(193,173,413x254) yes=(224,347,163x46) ... block=20 bodyCx=394.5 cxOk=True`。
- fresh 官方 M3 的 R121 内核 pin 仍 PASS（双窗）：`:687` 同 tick 破盾→黄油；`:702` stale pending→下一餐 A0=20；`:713` 无黄油 immediate→t1=19。`git diff HEAD~1 HEAD` 未动这些生产文件。
- M1 两窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 同 R121/R122 作者基线（R122 无 5-1/数据改动，仅回归）。

## 3. 本轮新角度：仓外独立 scratch 双窗真窗（fresh seeds 2026122501–2506）

- scratch `work\w5-m3-review18-mech-r141\scratchproj`：复制 review17 scratch 的 csproj/project.godot，`.godot` 与 `assets_local` 为 junction，`src` 用 robocopy `/MIR` 从主仓 HEAD 全量镜像；只新增 scratch 内 `src\Dev\W5Review18MechR122Probe.cs/.tscn`。本席比对：排除 `bin/obj` 后 **source mismatches=0**，仅 2 个 scratch-only 探针文件；7 个关键生产文件 SHA 前16：SeedChooser `A174A1F6AB70C53C`、ActorRenderOrderRules `6FE28D63A74E9ABA`、PlantZombieActors `61A300CAA0381B23`、ActorSceneBridge `1168826CC291D830`、ActorInstance `BD6433D2FDA725EC`、Walker `5284C5EE840B6DA7`、BungeeComponent `2FE1771B5BD1BC6C`（均与主仓 HEAD 同）。
- 独立 runner `work\w5-m3-review18-mech-r141\run-scratch.ps1`，同一隔离口径，场景 `res://src/Dev/W5Review18MechR122Probe.tscn`；真实 5-2/5-3 `LevelScene`、真 pointer 选六卡/Start/YES/NO、真 `rt.Step()`、真 `IActorCombatBridge`，读真实 Actor Node Z/子节点、`Actor.Sprite.Body.CurrentAnimation/Cursor/MaxBlendCounter/HasActiveBlend/AutoAdvance`。scratch build exit0、**168 warnings / 0 errors**（86 B，`BEBD001511F00EA19164021B8E5F062C8CF8156FBB00160FF63FD53972272B9C`）。

| tag | 结果 | 日志与 SHA256 |
| --- | --- | --- |
| `w5m3r18mech_indep_800d` 800×600 | **64 pass / 0 fail**，exit0，17.9 s，`:1431` | `work\w5-m3-review18-mech-r141\runs\w5m3r18mech_indep_800d\run.log`；316190 B；`6C69E9BF6AE01BA037BD625B4FB8C8A6B1E486E1FACE78A0BF33388F66876F05` |
| `w5m3r18mech_indep_1280b` 1280×720-Wide | **64 / 0**，exit0，16.7 s，`:1431` | `...\runs\w5m3r18mech_indep_1280b\run.log`；316090 B；`805A58771F583E51F615CCA17704BEE26F18F78CB92F4682FF3BEB8E1347042D` |

**实读（两窗同值；下列为 800d 行号，1280b 行号逐项 +0，SUMMARY 同为 `:1431`）**：

### 3.1 EN 警告几何（seed 2026122501；独立源 oracle，不读作者 check 的真值）
- 字体实读：`body=24/18 title=36/27`（DTC15 height/lineSpacing24 base18；DTC24 36/27）。用源公式自行算：SUN `block=(3−1)*24+24−0=72 → raw 116+46+(72+30)+24=288 → 308`；ROOF `block=48 → raw 264 → (264−254)%54=10 补44 → 308`；413x308@(193,146)，按钮 163x46 y374，x=224/400，bodyCx=394.5。
- 800d `:175`：`PASS R122 EN SUN 3-line source ... lines=3 block=72/src=72 raw=288 h=308 dialog=(193,146) 413x308 yes=(224,374) 163x46 no=(400,374) 163x46`；`:183`：`PASS R122 EN ROOF 2-line source ... lines=2 block=48/src=48 raw=264 h=308 dialog=(193,146) 413x308 yes=(224,374) no=(400,374)`。`:176/:184` bodyCx=394.5=exp=394.5（dialogCx399.5）。`:177` title/body/frame 字体名与 9 片 dialog_* + header。1280b 同值。
- 交互/音频链（真 pointer）：`:174` Start down 恰一次 `sfx:tap.ogg`、up 无 cue → SUN；`:182` YES SUN down 恰一次 `sfx:gravebutton.ogg`、up 无 cue → ROOF index1；`:193` ROOF YES 后队列耗尽 → `phase=LawnLay`、`ChooserSelected` 同六张、warning key 清空、只有 down cue（cues 8→9→9）。`WARNING_LAYOUT` 双窗均 413×308; CN 由官方 M2 142/0 覆盖（本席 scratch 只跑 en）。

### 3.2 Bungee seed2026121700（题定顶行 layout）+ BattleZ
- 800d `:338`（1280b 同）：`previews=9 ordinary=8 topRowY54=1 topZ=[7] minOrd=7 maxOrd=27 formula=True bungeeRow=0 X=950 Y=50 rootZ=5 armsRel=1 armsVis=True armsEff=6 cordRel=-1 cordEff=4 targetVis=False`。即 top-row ordinary 恰为 `ZOMBIE z7`，Bungee root5/arms+1=6<7、cord−1=4。
- `:339`：`shadowZ=4 shadowIdx=55 bungeeIdx=64 cordEff=4 rootZ=5`（同层同 z 时 child 后画者在后；shadow 层是 earlier sibling，故 cord 仍压在自己 shadow 上）。`:340`：遍历全部可见 CanvasItem 得 `maxRel=1 name=BungeeArmsOverlay abs=6 nonRelative=[]`。`:341`：`laterSiblingsZ4to6=[]`（没有晚于 Bungee 的其他同 z 兄弟可覆盖它）。`:342`：ACTUAL ordering conclusion PASS。
- BattleZ：5-2 真 Battle（seed 2026122502）先真种 SUNFLOWER(2,2) 再 `SpawnZombieAtForTest("Z_21",700,2)`；日志 `BATTLE-NEWCOUNT 1 52:Z_21:zombie=True:alive=True:row=1:x=120:y=195`——Bungee `PickTarget` 按源把 row 改为目标行（`BungeeComponent.cs:206`），所以不是 probe 初始的 row2；`:565`：`not preview, root Z = BattleZIndex = RowBandZ.BungeeInitial(targetRow)=93, arms relative +2 (eff95)`，`isPreview=False phase=4 flag=False row=1 stateY=195 rootZ=93 battleZ=93 bungeeInitial=93 armsRel=2 armsVis=True armsEff=95`，常量 `PreviewBungeeRootZIndex=5 / PreviewBungeeArmsRelativeZIndex=1` 未泄漏。
- **探针自校透明记录（不计产品 FAIL）**：首次 `indep_800` 21 pass + 异常，异常是因本席先 `SpawnZombieAtForTest` 时 5-2 无植物目标（Bungee PickTarget 无目标→下一帧移除）；先在 (2,2) 真种 SUNFLOWER 后修复。随后 `800b` 63/1：本席错误要求 row 仍为 2/z193，实际 PickTarget 置 row1/z93（公式正确），改断言按当前 targetRow 后 `800c` 未重 build 旧 DLL 仍 63/1，最终重 build `800d` 64/0；`1280` 是旧 DLL，重 build 后 `1280b` 64/0。中间 tags 均只留在 scratch runs，不作产品证据。

### 3.3 R121 吃食修 fresh-seed 真窗（800d；1280b 同值）
- **无黄油 immediate**（R18NoButterA seed2026122503；B seed2026122506）：steady `anim_laddereat` blend0 → 仅 bridge `ApplyDamageToActor(500,Normal)`（不手动 Sync）返回即 `:774` `clip=anim_eat cur=0 blend=20/True pending=False eat=0 stateOk=True`（EatingActive/Attacking、shield0、carryFalse、speed/walk 不变）；额外同 tick Sync×2 仍 20。`:777` 下一自然 Step `clip=anim_eat blend=19/True eat=.015 cur=.345 frames=24 pending=False butter=0`。`:778` k1..k24 = `19,18,17,...,1,0,0,0,0,0`（前20个 19..0，k21+ 0），`eat=.3599999`。两 seed 同。
- **同 tick 破盾→黄油**（R18ButterA seed2026122504）：`:989` `dmgClip=anim_eat dmgCur=0 dmgBlend=20/True` → butter 后 `postClip=anim_eat cur=0 postBlend=20/True auto=False counter=400`；`:992` `k1=19 k2=18 k18=2 k19=1 k20=0 k30=0 frozenBad=False counter=370 c30=anim_eat`，k<20 all anim_eat/cursor0/time0/400−k。
- **stale pending**（R18StaleA seed2026122505）：直接 `ActorSimulation.ApplyDamage(z,500,Normal,br)` 置 `pending=True`（无 bridge Sync）→ 同 tick 清整格 SUNFLOWER+POT → 直接 `ActorSimulation.Step` 得 `:1209` `afterStep phase=Walking eating=False pending=False eat=0 last=-1`；`:1213` 下一自然餐首 Attacking `clip=anim_eat blend=20/True cursor=.345 eat=.015 pending=False`（不是 19），`:1215` 下一 tick `blend=19/True`。Note source R112 的 pre-beat Attacking `EatingActive=False` 语义与 review17 相同，非偏差。

## 4. 非阻断观察（交 VISUAL/lead，不计本席 MECH FAIL）

- **OBS-18-M-01：R122 正文居中照搬源块高但没照搬源整数除法（±0.5px，两窗同值）。** 源 `LawnDialog.cpp:374-382` `int aLinesAreaHeight/aLinesHeight; aRect.mY += (aLinesAreaHeight − aLinesHeight)/2;` 是 C++ 整数向零取整；项目 `SeedChooser.cs:1269-1278` 用 `float...*0.5f`，`baseline = dialogY+areaY+Base+i*spacing` 无取整。本席 scratch 行 `:178`：EN SUN `areaH=67 srcAreaY=124 projAreaY=123.5 srcBaselineRel=142 proj=141.5 d=−0.5`（项目偏上 0.5px）；`:185`：EN ROOF `srcAreaY=135 proj=135.5 srcBaselineRel=153 proj=153.5 d=+0.5`（偏下 0.5px）。横向源 `Graphics.cpp:755-763` `WriteString` justif0 `theX += (theWidth−width)/2` 整数，项目 `DrawFontBaselineCentered` float：SUN 三行宽 243/307/161 均奇 → 0/3 parity diff；ROOF 两行宽 284/238 均偶 → 2/2 项目起点均比源右 0.5px（`:186`）。标题 119 奇→无差。与并行 DATA 席 OBS-R18-DATA-01 独立同结论。属 ≤0.5px 亚像素取整，不是 R17 的 54px/5px 产品偏差；参考 review2 VIS OBS-01 的 0.5px 先例记 OBS。若 lead 要像素精确，可把 `areaY` 改 `MathF.Truncate((linesAreaHeight−linesHeight)*0.5f)`（C++ 负奇数向零），水平居中按整数起点；本席不因它给 FAIL。
- **OBS-18-M-02：R122 新增诊断字段未在 `ClearChooserWarningState()` 清理。** `SeedChooser.cs:1061-1067` 清 `_chooserWarningLines/_chooserLastWarningLineCount/_chooserLastWarningMaxLineWidth` 但未清新 `_chooserLastWarningBodyBlockHeight/_chooserLastWarningBodyCenterX`；scratch `:194`：ROOF YES 确认后 `key=''` 而 `fieldsNow block=48 cx=394.5`（ResetChooserUi 才归零）。仓内只 R93/R122 探针读这两个字段；每次 `ShowChooserStartWarning` 都 `LayoutChooserWarningDialog` 重算，无产品可见后果，仅卫生问题。
- 注释 nit：`ActorRenderOrderRules.cs:39-40` 旧注释仍写 “every street row has originY>=70 => ordinary previews are >=8”，与紧邻 `:41-42` R122 的 y54 z7 新注释矛盾（只是注释，代码/常量正确）。R121 报告“13片 dialog_*”是误计（实际 9 片+header）沿用未改，非功能。

## 5. 音频面（本轮静态 + fresh 断言）
- `git diff HEAD~1 HEAD -- src ':!src/Dev'` 只改 `ActorRenderOrderRules.cs`/`LevelScene.SeedChooser.cs`/`PlantZombieActors.cs`，搜 Audio/PlaySfx/PlayFoley/PlaySample/PlayMusic/CueLog/PlayCue/Rng/Random **0 命中**；无音频/随机数变化，`src/Dev` 里的命中只是 R93 新 pin。
- fresh 官方 M3 800/1280：`:254` R108 KERNEL hit 仅 `kernel_splat` / BUTTER hit 仅 `butter`（无 generic hit，targetless ground 同）；`:479` R106 `ladder_zombie.ogg` 摆放完成恰一次；旧 R107 butter 冻结等音频/状态断言全在 108/0 内。fresh M2 800/1280 142/0：`:186` R98 Start down 恰一次 `sfx:tap.ogg`、up 不新增、不进 buzzer；`:195` R97 YES SUN down 仅 once `sfx:gravebutton.ogg`、release-outside 取消、键盘 Y/N/Space/Esc 静音全 PASS。
- 本席 scratch 额外读 CueLog：Start 6→7 tap、up 7；YES SUN 7→8 gravebutton、up 8；ROOF YES 8→9 gravebutton、up 9；无 tap 混入。全部 `--mute`，未作实声/录波/音量限流长跑；无新音频 FAIL，不把 mute 当听感 PASS。

## 6. 已做 / 未做 / 最终判定
- **已做**：读 FIDELITY_GATES/R121/R122/WORLD5_SCOPE 范围/1..17 结论；`git show HEAD` 全部 diff；源 GetWordWrappedHeight/LawnDialog.Draw/WriteString/WriteCenteredLine/字体度量逐项对账；fresh 官方 M3/M2/M1 双窗六跑（exit0）+ Core 1999 + 两门禁 + diffcheck；仓外 scratch HEAD mirror（source mismatches=0）+ 新探针 fresh seeds 双窗 64/0；音频 diff/断言；可见 z 全子树枚举/BattleZ。
- **未做/不冒称 PASS**：未实跑 validate-data/golden/selftest/capability（R122 作者报告中的这些数字不是本席实跑）；未自然 20 波打完整关/奖励/存档；未跑 HD/全屏/1366 第三窗；scratch 未跑 CN（官方 M2 142/0 含 CN 段）；未重扫 pre-4-1/W4 旧全量；未实声听感。scope 外 finished W5 replay 与磁力×Z22 Ladder 继续 deferred，未修未计 PASS/FAIL。
- **最终判定：PASS — W5-M3 第十八轮机制 / 音频席（HEAD c8440bb，首通范围），新 FAIL=0。** R122 的 EN ROOF/ SUN 源块高与 −5 body 中心、preview Bungee arms eff6<顶行 ordinary z7（seed2026121700）及 BattleZ 不变、R121 警告窗/吃食修回归均经源对账 + fresh 双窗成立；无新音频 FAIL。OBS-18-M-01 的 ±0.5px 取整与 OBS-18-M-02 诊断字段卫生交 lead/VISUAL 裁定，不阻断。本席未改 production/test/data、未 commit，仓内只新增本文件。
