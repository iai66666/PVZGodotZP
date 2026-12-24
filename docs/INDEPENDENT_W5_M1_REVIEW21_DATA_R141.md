# W5-M1 第二十一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review21-data`（第二十一轮独立只读；未参与 R49–R84 制作，也未参与前二十轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review21`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`c6c219ea70fe4c6a31551059e23501bca0ab20ee`（c6c219e，R84「第20轮2修」）。开工 `git status --short` 为空；本席未改 production/test、未 commit。仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。环境：Windows 真窗、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile，en，800×600 与 1280×720 `-Wide`；HD=false、非全屏、auto_collect=false。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER_W1_W3（§1 K01–K07、§6 V0–V9 及分类底账）、WORLD5_SCOPE（含 §2/§3.3/§5）、W5_M1_R49..R84（含 R84 全文与各轮更正指针）、前 20 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..20}_{DATA,MECH,VISUAL}_R141.md` 的结论 / FAIL / 复核项，以及 R84 的 `de1c0ae..c6c219e` diff。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第二十一轮）— 0 个可复现的新 FAIL。**

HEAD `c6c219e` 的两条 R84 修复在本席 fresh 数据/交互/预览检查中均成立：
1. **FlowerPot 固定种植列**：25 个 5-1 预置盆的 `PlantCellColumn` 全部等于实际格列；真实自然波 Z_01 驱动的 Squash 从 pot(4,3) 跳到 X=441（动态几何已是列 5）仍保留 `PlantCellColumn=4`、原盆 rate=0；在腾空期间捕获的真实 mid-level 快照经 JSON 往返及 fresh-runtime replay 后同 X/同 state/同固定列，随后死亡在共享 RNG 恰一抽下把**原列**盆从 0 重掷到 11.4198。
2. **被覆盖 FlowerPot 呈现冻结**：真实 `ActorSprite.Body.Speed=0`、Cursor 不动；本席新加的**解冻半边**检查也通过：真实铲除 Cabbage-pult 当点原盆 rate=14.0627（=10+oracle nextFloat(5)，hash 恰好一抽），立即 Sync 后 `Body.Speed=1.1719=rate/12`、Cursor 0→0.1298 重新前进，下一普通 Battle tick 不多抽不改 rate。

| 本轮 fresh 检查（HEAD c6c219e） | 实测 | 判定 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 errors | PASS |
| Core tests | **1939 passed / 0 failed / 0 skipped** | PASS |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | PASS |
| capability `--check` | capability report is current | PASS |
| validate-data | **levels=50 plants=49 zombies=33 ... crossIssues=0** | PASS |
| headless 1-1 selftest | **239 pass / 0 failures** | PASS |
| save golden | **30 pass / 0 failed**（原有 KNOWN-REJECT 2-5-whack-loot-r55 仍为已知） | PASS |
| 官方 R49 800×600 | **124 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | PASS |
| 官方 R49 1280×720 Wide | **124 pass / 0 fail**；VALUES 91/0；同 digest | PASS |
| 全 50 关 parse / 5-1 十波重算 | parse 50 文件一致；wave **MISMATCH count=0** | PASS |
| 本轮独立 scratch 探针 `W5Review21DataProbe` | **10 pass / 0 fail**，exit0 | PASS |
| 旧回归 9 条（本轮未并行时有效结果） | R80/R74/R105/R60/R92/R72/R66/R120zh/Sun21 全 exit0；见 §4 与 R139 单次波动说明 | PASS |

**边界**：以上仅 M1 的 5-1 及指定改动；不是整个 W5、HD/CN/全屏、真实听感、整段录屏或全部历史探针的发布签字。

## 1. 改动边界与只读性

- `git show --stat HEAD`：10 files changed，269 insertions / 5 deletions；production/test 变更为 `ActorInstance.cs`、`FlowerPotComponent.cs`、`PlantAnimationRates.cs`、`PlantStackRules.cs`、`ActorSceneBridge.cs`、`PlantZombieActors.cs`、`R49W5M1Probe.cs`、`World5M1CoreTests.cs`，另有 `W5_M1_R83.md` 指针及 `W5_M1_R84.md`。无关卡/角色数据文件变更。
- 关键实现（HEAD 行号）：`src\Actors\ActorInstance.cs:27,588-591` 新增并在 Initialize 保存 `PlantCellColumn`；`src\Actors\PlantStackRules.cs:201-206` `CellColumn(actor)` 优先固定列，只有 ad-hoc 未初始化演员才 fallback 几何；`src\Actors\FlowerPotComponent.cs:73-86` 死亡重掷用 `CellColumn(dying)`；`src\Level\ActorSceneBridge.cs:1540-1567` 盆覆盖/盆存在查询改用固定列；`src\Actors\PlantAnimationRates.cs:33-39` 只对 non-preview FlowerPot rate<=0 返回 0f；`src\Presentation\Actors\PlantZombieActors.cs:898-904` 接入 helper。
- 原版依据核对：`Lawn\Plant.cpp:111` `mPlantCol=theGridX`，`Plant.cpp:2145,2153,2236-2275,2657,4285` 等格查询使用 `mPlantCol`；`Plant.cpp:1533` 仅 Squash 的 `mX` 移动；`Plant.cpp:4955-4963` 死亡按 `mPlantCol` 取顶与盆并 `RandRangeFloat(10,15)`；`Plant.cpp:495-500` 覆盖盆 `mAnimRate=0`。与 R84 实现映射一致。
- 全部自写探针、脚本、profile、日志均在仓库外 `D:\all\项目\DSH工作区\work\w5-review21-data-r141\`、`...\work\runs\w5rev21data_*` 或 `...\runs\w5rev21data_*`；未改扫描器、未豁免。scratch 相对 HEAD：`compare=1051 mismatch=0 missing=0`（tracked src/tests 文件 SHA-256），额外仅仓库外探针。

## 2. R84 两修的 fresh 数据 / 交互 / 预览证据

### 2.1 官方 R49（双窗）

- 800：`D:\all\项目\DSH工作区\runs\w5rev21data_r49_800\run.log`，`:535` VALUES `pass=91 fail=0 potCount=25 ... bungeeWaves=[5,9] sky=2 awardSeed=FLOWER_POT`；`:1546/1553` R84 两断言 PASS；SUMMARY `pass=124 fail=0`；digest `9C054AD5209480E2`。
- 1280 Wide：`...\runs\w5rev21data_r49_1280\run.log` 同 124/0、VALUES 91/0、同 digest。两窗数值相同：
  - Squash：`pot4RateBefore=0 deathStep=285 deathX=447 deathColumn=5 plantCellColumn=4 pot4RateAtDeath=13.778021 decoyRate=1.2345`；`preDeathHash=F534DAD0556EB591`，`deathHash=expectedHash=F534D9D0556EB3DE`（恰好一抽）。
  - FlowerPot 冻结：`simRate=0 potSpeed=0.000000 cursor0=cursor1=0.522614 cursorDelta=0.000000`；对照 Cabbage `cabOriginalRate=12.5778` 人为 rate0 得 `cabRate0Speed=1.000000`（未误冻）。

### 2.2 本轮独立新方法：自然波驱动 + 腾空中存档重放 + 揭盆解冻

仓库外 scratch 探针 `work\w5-review21-data-r141\scratchproj\src\Dev\W5Review21DataProbe.cs/.tscn`；最终有效日志 `work\runs\w5rev21data_p800d\run.log`：**exit0，10 pass / 0 fail**。它不复用官方探针：不手动 Spawn 僵尸、不用 `_battleSun`/冷却字段覆盖，从真实 5-1 Chooser（初选含 SQUASH 的 6 张）进入 Battle，等待**自然波**目标后再真实 `TryPlant`。

| 检查 | 实测值（`w5rev21data_p800d\run.log`） | 结果 |
| --- | --- | --- |
| S0/S1 预置盆固定列 | 25/25 个真实 P_34：`PlantCellColumn` == 几何所在列（0..4），`CellColumn(actor)` 一致，`bad=[]` | PASS |
| S2 自然动作 | 自然 Z_01 在 row3 X=469.9662；真实起始阳光 50→0；`TryPlant(SQUASH,4,3)` 成功，resume actions 1→2（仅 chooser+plant），slot0、Squash handle36、原盆 handle33 | PASS |
| S3 腾空不变列 | Squash alive、X=441.0000、动态 `CellColumn(X.Observed)=5`、`PlantCellColumn=4`、state=3、原盆 rate=0 | PASS |
| S4 mid-level 捕获/往返 | `TryCaptureMidlevelSnapshot` + serialize + parse 成功，len1113 chars，actions=2，payload **不含** `PlantCellColumn`（无需新快照字段；由同一真实 plant 动作重建） | PASS |
| S5 fresh-runtime replay | `ReplayMidlevelSnapshot` 成功；恢复 Squash X=441.0/state3/PlantCellColumn4，原盆 rate0；与捕获时一致 | PASS |
| S6 恢复后自然死亡 | 再走 136 步，死亡 X=445.0，rate `11.4198` == 10+pre-death clone `nextFloat(5)`；实际共享 RNG hash `F5339BD0556C9784` == oracle after exactly one draw，固定列仍 4 | PASS |
| U1 覆盆冻结 + 真实铲除重掷 | 真实卡 Cabbage 种在预置 pot(1,1)，覆盆 `Body.Speed=0.0000`，Cursor 0→0（Advance .01 不动）；真实 `DamageKind.Shovel` 当点 pot rate `14.0627` == oracle，preHash `F534C7D0556E9548` → deathHash==expectedHash `F534C7D0556E9548`（一抽） | PASS |
| U2 揭除后呈现立即解冻 | 铲除当点 Sync：`Body.Speed=1.1719` == rate/12=1.1719；Cursor 0→0.1298（再 Advance .01，+0.1298） | PASS |
| U3 下一普通 tick 不延迟重抽 | rate before=14.0627 / after=14.0627 | PASS |

**探针自纠（不是产品 FAIL）**：初稿 `p800b` 8/2（未放真实目标，Squash 不动；S6无法死）、`p800c` 9/1（只等到 X=431，仍在 col4 的格边界内，误把 col4 当 col5）；修正为等自然目标、并以 X>=440（col5 边界）后，最终 `p800d` 10/0。中间失败是 scratch harness 阈值/输入场景自伤，未改 production/test，未计入产品缺陷。

## 3. 全 50 关数据 / 5-1 波次（fresh）

- `work\w5-review21-data-r141\parse-levels.out`：`TOTAL files=50`；`schema counts=2x8,3x42 cap true=41 false=1 missing=8`。50 JSON 全可解析；未把 pending 5-2..5-10 当已实现。
- `5-1.json`：schema3、cap=true、roof/5行、playable0..4；本席实测与上轮摘要一致：seedBank chooser 33 require6，含 CABBAGE_PULT、不含 FLOWER_POT；waves=10/flag9/first1800/replay1800/music grazetheroof/R49 实跑25 pots；`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`，`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与评审18..20 同）。
- `work\w5-review21-data-r141\wave-check.out`：十波 base/flag/plain/afterFlag/intro/forced 重算 `MISMATCH count=0`；w9 有 `forced=ZOMBIE×4+FLAG+BUNGEE`、`missing=CONEHEAD`，符合既有表。

## 4. 旧数据 / 交互回归（fresh）

`work\w5-review21-data-r141\oldreg-console.out`，最终 `ALL DONE`。以下 9 条 exit0：

| 探针 | 实测摘要 | exit |
| --- | --- | ---: |
| R80CoinRenderProbe | `checks=47 pass=47 fail=0` | 0 |
| R74PunctZProbe --case=all | `checks=262 pass=262 fail=0` | 0 |
| R105LimbCoordsProbe --case=all | `checks=51 failures=0` | 0 |
| R60SunCardProbe | `checks=71 failures=0 skipped=0 windowed=True` | 0 |
| R92GraveCoinProbe | `checks=19 pass=19 fail=0` | 0 |
| R72CoinClickProbe | `checks=67 pass=67 fail=0` | 0 |
| R66CoinsProbe | `checks=48 pass=48 fail=0` | 0 |
| R120ProgressZProbe（zh-CN） | `locale=zh-Hans wide=False ... pass=50 fail=0` | 0 |
| SunflowerR21LiveProbe（既有参数） | `checks=22 failures=0` | 0 |

另有既有旧 golden：save-golden `30/0`。上述探针均按 runner 既有隔离 profile；R120 为 zh-CN，其余 en/800×600。

### 4.1 需向 lead 明示的单次旧探针波动（R139；不计新 FAIL）

- 首次与其它探针同一后台流水并发跑 `R139HealthOverlayProbe`（`runs\w5rev21data_r139_800\run.log`）得到 **159 pass / 1 fail**：唯一失败 `:429 R139 FAIL C PIXELS row5: zombie health text (layer eff 587) is ABOVE its own same-row zombie sprite (eff 515) ... overlap=914 labelVisibleOnCover=571 hiddenByCover=343 strengthRatio=0.441`。该检查要求 `strengthRatio>=0.48`（`src\Dev\R139HealthOverlayProbe.Sections.cs:488-492`）；同轮有效 Z 结构 587>515 已通过、row5 同位其它 plant/projectile 覆盖检查均 PASS（0.825/0.957）。
- **在没有任何 production/test/HEAD 改动、没有其它探针并发时，立即原参数单独重跑** `runs\w5rev21data_r139_retry\run.log`：exit0，**160 pass / 0 fail**。因此这是一次像素差强度阈值在捕获帧上的未复现波动（四次截图之间含动画/采样噪声），未定位为可复现 production 回归；不掩盖、不计作新 FAIL，也不把第一次写成 PASS。供视觉席/lead 判断是否需单独查该旧 oracle 的稳健性。
- 其余旧回归无不一致；没有旧失败被跳过或改写。

## 5. 对前轮 FAIL 的收敛核对

- REVIEW20-MECH-01（Squash 移动列重掷）：R49 124/0 包含官方 `deathStep=285 ... pot4RateAtDeath=13.778021`；本席额外自然波 S1–S6 证明固定列、25 盆初始化、midlevel JSON 重放、随后一抽 oracle 全成立。
- REVIEW20-VIS-01（covered FlowerPot 呈现未冻结）：R49 124/0 `potSpeed=0 cursorDelta=0`，本席 U1–U3 证明死亡当点 rate/RNG 与解冻 Speed/Cursor 恢复。
- R19-MECH-01/02（同步重掷 / lob pre-slope）、R17-R80 oracle、旧 golden 30/0 等既有门禁均继续绿；未发现 R84 引入的数据/预览/目标判定回归。

## 6. 诚实边界 / 未证

- 未跑 HD=true、全屏、CN 的 5-1、真实听感/波形、整段录屏、全 50 关真窗通关；5-2..5-10 仍 pending（5-10 cap=false），不作已验。
- 本轮独立 scratch 仅 800×600；1280×720 Wide 的 R84 数值由官方 R49 124/0 与同 digest 覆盖。未在 1280 另跑新快照重放探针。
- 未重跑 R102/R108/R113/R114/R119 等全部历史探针；只跑 §4 的旧回归与 baseline。R119 既有 probe 自伤非本轮新增，未计 PASS。
- R139 单次阈值波动已在 §4.1 明示，第二次单跑 160/0；这不是隐藏或声称 160/0 从首次得到。

## 7. 复现 / 证据索引

- 主报告（唯一仓库内新增）：`docs\INDEPENDENT_W5_M1_REVIEW21_DATA_R141.md`。
- Baseline：`D:\all\项目\DSH工作区\work\w5-review21-data-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log}`。
- 官方 R49 双窗：`...\runs\w5rev21data_r49_800\run.log`、`...\runs\w5rev21data_r49_1280\run.log`（124/0；VALUES/DIGEST/R84 行见 §2.1）。
- 独立探针：`...\work\w5-review21-data-r141\scratchproj\src\Dev\W5Review21DataProbe.cs/.tscn`；运行 `...\work\w5-review21-data-r141\run-scratch.ps1`；有效日志 `...\work\runs\w5rev21data_p800d\run.log`（10/0；S0–S6、U1–U3、SUMMARY）。
- 数据：`...\work\w5-review21-data-r141\parse-levels.out`、`wave-check.out`。
- 旧回归：`...\work\w5-review21-data-r141\oldreg-console.out` + `...\runs\w5rev21data_{r80_800,r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r139_retry,r120zh_800,sun21c_800}\run.log`。
- 原版锚点：PvZ `Lawn\Plant.cpp:111,495-500,1533,4955-4963`；项目行见 §1。

**最终判定（第二十一轮数据 / 交互 / 预览席）：PASS — 0 个可复现新 FAIL。** R84 两条修复及旧 golden/旧数据回归通过；独立自然波腾空快照重放 10/0、官方 R49 双窗 124/0、Core 1939/0、golden 30/0。R139 单次旧探针阈值波动及重跑 160/0 已透明列明。
