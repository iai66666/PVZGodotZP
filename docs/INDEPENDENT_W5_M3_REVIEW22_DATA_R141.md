# W5-M3 第二十二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review22-data`（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review22`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`bfa87cd44fa78bfa947647769c54821aeb4b93eb`（`bfa87cd`，第21轮三席 PASS 后 docs-only；生产代码仍为 R124 `5a9c6eb`）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R121–R124 近期改动**；**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8 第11条、磁力吸 Z22 Ladder 按 §8 第12条继续 **deferred**，不阻断 M3、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review22-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 全文；`docs/W5_M3_R105.md`–`W5_M3_R124.md` 全文；`INDEPENDENT_W5_M3_REVIEW1..21_{DATA,MECH,VISUAL}_R141.md` 全部结论/FAIL/边界，其中 R18–R21 DATA、R19–R21 VISUAL/MECH 重点全文；本席又现场读源 `Zombie.cpp`、`AlmanacDialog.cpp` 与项目 `AlmanacOverlay.cs`、`AlmanacCatalog.cs`、`almanac.json`、`actors.json`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十二轮数据 / 交互 / 预览席（审定 HEAD `bfa87cd`，首通范围）：新 FAIL = 1，`W5-M3-R22-DATA-01`（低–中，G4/G6：图鉴 live 模型显示次序；5-3 首通可自然到达）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R22-DATA-01** | 低–中（G4 图鉴 / G6 绘制层次；不改战斗判定/RNG） | **Almanac 选中 LADDER_ZOMBIE(typeIndex 21) 时，`almanac.json` 的 Z22 条目缺少 `liveShieldTrackPrefixes` / `liveOverShieldTrackPrefixes`；`AlmanacOverlay.AddLiveZombie` 因而从不给图鉴 live ReanimPlayer 配置源 AttachShield 的 SHIELD / OVER_SHIELD 组。** 真窗实测该 live 模型的 `anim_idle` 中 ladder/hand/lower/upper/innerHand2 五轨全为 BASE(0)，实际绘制顺序 `ladder → hand/lower → upper/inner`，而源应为 `upper/inner(BASE) → ladder(SHIELD) → hand/lower(OVER_SHIELD)`。800/1280 同帧 RGBA 与源分组对照分别差 **161 / 241** 像素（alphaChanged=0；示例像素 alpha=255），把源组应用到同一个 live player 后顺序正确，再清组后画面逐像素回到实际基线（0 diff）。 |

- **根因是数据遗漏，不是 R124 的 `ResetShieldRenderGroupPrefixToNormal` 算法本身。** R123/R124 只在 gameplay Actor 的 `armorAppearance.shield` + `Actor.SyncVisualFrame` 链修好；图鉴 live 走独立的 `AlmanacOverlay.AddLiveZombie` → `ReanimPlayer.SetShieldGroupTracks`，使用 `AlmanacZombieDef` 自己的两个前缀列表。Z22 图鉴条目两列表均缺失（默认空），这条 UI 路径仍坏。
- **R121–R124 gameplay 回归与六次官方真窗全绿，但不构成反证**：fresh 官方 R105 5-3 **125/0 ×2**、R93 5-2/选卡 **142/0 ×2**、R49 5-1 **144/0 ×2**（digest `9C054AD5209480E2` len1068 未变）；R105 探针全文不含 Almanac；R49 只在注释提 Almanac；R93 的 Almanac 检查只验证 `SelectedZombieType` 为 BUCKETHEAD(4)/BUNGEE(20) 的命中，不读 Z22 图鉴 live 分组。既有 `R108AlmanacNightProbe` 遍历所有可见僵尸只断言位置/缩放/阴影，不读 `TrackRenderGroup`。故旧全绿与这条首次被覆盖的路径不矛盾。
- `W5-M3-R22-DATA-01` 是本轮新确认的产品级 FAIL，不是已登记的视觉 OBS；只读未修、未声称已修。按 FIDELITY_GATES §4，需制作补图鉴数据/断言后重新走三遍验证，本席不能给 PASS。

## 1. 新 FAIL — W5-M3-R22-DATA-01：图鉴 detail 的 Ladder live 模型没有 AttachShield 分组

### 1.1 源应然（现场读源）

- `源/Lawn/Widget/AlmanacDialog.cpp:157-165` `AlmanacDialog::SetupZombie()`：`mZombie->ZombieInitialize(0, mSelectedZombie, false, nullptr, Zombie::ZOMBIE_WAVE_UI)`，仅此；图鉴详情不是缓存的缩略图，而是真正 `Zombie` 对象。`AlmanacDialog.cpp:434-455` 的 `DrawZombies` 调用 `mZombie->Draw(&aZombieGraphics)` 画这个 live 模型。
- `源/Lawn/Zombie.cpp:291-301` `ZombieInitialize` 的 `case ZOMBIE_LADDER`：先设 `mShieldHealth=500`、`mShieldType=SHIELDTYPE_LADDER`，`if (IsOnBoard())` 里只包住 `PHASE_LADDER_CARRYING` 与 `StartWalkAnim(0)`；**`AttachShield()` 在 if 外、对 UI 图鉴也无条件执行**（line 301）。所以图鉴 live 的 Ladder 不是“无盾的普通展示模型”。
- `源/Lawn/Zombie.cpp:8818-8844` `Zombie::AttachShield()` 的 `case SHIELDTYPE_LADDER`：`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)`（8833-8834），再 `AssignRenderGroupToTrack("Zombie_ladder_1", RENDER_GROUP_SHIELD)`（8835, 8843）。按当前 `Zombie_ladder.json` 的轨名，`Zombie_outerarm` 前缀恰匹配 `Zombie_outerarm_hand`、`Zombie_outerarm_lower`；`Zombie_ladder_outerarm_upper`、`Zombie_ladder_innerarm_hand2` 是别的前缀，留 BASE。
- 因此源图鉴 `anim_idle` 的分组应为 **`Zombie_ladder_1 = SHIELD(1)`；`Zombie_outerarm_hand / Zombie_outerarm_lower = OVER_SHIELD(2)`；`Zombie_ladder_outerarm_upper / Zombie_ladder_innerarm_hand2 = BASE(0)`**；绘制序为 BASE 的 upper/inner → ladder shield → over-shield 的 hand/lower。这不是对 R123 结论的转述，本轮重新读开源的 `ZOMBIE_WAVE_UI` 调用和 Ladder 初始化确认它对图鉴同样成立。

### 1.2 项目实然（数据 / 调用链）

- `src/Data/GameData/almanac.json:2791-2823` 是 `typeIndex: 21`、`id: LADDER_ZOMBIE`、`reanim: Zombie_ladder` 的完整条目；其中**没有** `liveShieldTrackPrefixes` 也没有 `liveOverShieldTrackPrefixes`。全文只有 `:2284-2289` 的 ScreenDoor 条目有这两字段。
- `src/Data/AlmanacCatalog.cs:237-240`：`LiveShieldTrackPrefixes`、`LiveOverShieldTrackPrefixes` 都默认 `new()`（空）。所以 Z22 载入后两列表都是 0 项；本席真窗读 `AlmanacCatalog.Embedded.GetZombie(21)` 也实测 `liveShield=[] liveOver=[]`（`w5r22d_800b/run.log:79`，1280 同 `:84`）。
- `src/UI/Menus/AlmanacOverlay.cs:916-918` 为 detail 建 `body = AddLivePlayer(definition, liveAnim, hidden, bodyOrigin, ...)`（Z22 `liveAnim` 回退 `anim_idle`）；`:927-934` **只有** `if (zombie.LiveShieldTrackPrefixes.Count > 0 || zombie.LiveOverShieldTrackPrefixes.Count > 0)` 才调用 `body.SetShieldGroupTracks(ExpandTrackPrefixes(...), ExpandTrackPrefixes(...))`。Z22 的两列表为空 → 从未设置分组。
- `src/Presentation/Reanim/ReanimPlayer.cs:855-866`：`TrackRenderGroup` 默认返回 BASE(0)；`:890-901` 的 `SetShieldGroupTracks` 也只会被上述调用触发。空组下轨道只按普通层序；实测 `AdditiveLayerTrackOrder` 为 `ladder=15, hand=16, lower=17, upper=18, innerHand2=19`（见 §1.3），即 ladder 反而压在 upper/inner 之下，hand/lower 也在 upper/inner 之前。
- 对照 `src/Data/GameData/actors.json` 的 Z22 gameplay `armorAppearance.shield` 已有 `shieldGroupTracks=[Zombie_ladder_1]`、`overShieldGroupTracks=[Zombie_outerarm_hand,Zombie_outerarm_lower]`（R123 修的是这个数据消费点）；`src/Presentation/Actors/Actor.cs:291-298` / `ActorSprite.cs:509-514` / `ReanimPlayer.cs:922-938` 也只服务 gameplay Actor 的 `SyncVisualFrame` 及 `DetachShield` 后复位。`src/UI/Menus/AlmanacOverlay.cs:939-971` 的 `RebuildLive` 直接重建自己的 `ReanimPlayer`，不实例化 `Actor`，不调用 `Actor.SyncVisualFrame`。`src/Level/LevelScene.Almanac.cs:16,28` 还明说主菜单/关内 Almanac 共用同一个 `AlmanacOverlay` 和 data，所以主菜单与关内图鉴都中；R124 的 Sync reset 当然也到不了这条路径。

### 1.3 独立真窗复现（自写 scratch；800×600 与 1280×720-Wide）

证据入口：`work\w5-m3-review22-data-r141\run-scratch.ps1` → 仓外 scratch 工程（全量镜像主仓 HEAD src，仅额外加入 `src\Dev\W5Review22DataProbe.cs/.tscn`；主仓未动）；Godot 真实窗口、`--mute`；新 profile `Level=43, Language=en, AdventureFinished=false, SeenZombies=all, SeenPlants=all`，**真实的 `MainMenu.tscn` → `OpenAlmanac(false)` → `ShowZombie(21)`**，不是手工伪造 ReanimPlayer。随后 `Engine.TimeScale=0` 冻结同一 live 画面；同一帧设置源组前后对照再清组恢复。

| 检查（两窗同值） | 800×600 实测 | 1280×720-Wide 实测 | 源应然 |
| --- | --- | --- | --- |
| 自然可达 | `VisibleZombies=[0..21]` 含 type21；主菜单→Almanac 实际打开；LiveClip 可见 | 同左（visible 1066×600，root offset 133,0） | 5-3 startingLevel43；首通图鉴可见 |
| Live 模型 | `clip=anim_idle`，节点 `.../AlmanacOverlay/AlmanacLive/Zombie_ladder_anim_idle`；五轨 ladder/hand/lower/upper/innerHand2 均可见 | 同左 | `SetupZombie` 建 live Z22，`AttachShield` 生效 |
| 实际 `TrackRenderGroup`（五轨 seq） | **ladder=0 hand=0 lower=0 upper=0 innerHand2=0 body=0** | **同左** | **ladder=1 hand=2 lower=2 upper=0 innerHand2=0** |
| 实际分组后物化序（`AdditiveLayerTrackOrder` 位置） | **upper=18 innerHand2=19 ladder=15 hand=16 lower=17** | **同左** | **upper=15 innerHand2=16 ladder=17 hand=18 lower=19** |
| 同帧实际 vs 显式源分组（同 live player `SetShieldGroupTracks(Shield,Over)`） | **changed=161**，bbox `(573,231)..(631,246)`，alphaChanged=0 | **changed=241**，bbox `(848,276)..(917,295)`，alphaChanged=0 | 应 0 |
| 冻结基线 actual A vs actual B | changed=0 | changed=0 | 稳定基准 |
| 清空组恢复后 vs actual A | changed=0（PNG SHA256 同 actual_A） | changed=0（PNG SHA256 同 actual_A） | 控制成立 |

- 日志：`work/w5-m3-review22-data-r141/runs/w5r22d_800b/run.log:98-114`（800）、`.../runs/w5r22d_1280/run.log:103-119`（1280）；两窗都是 **14 pass / 2 fail**，两条 FAIL 分别就是 `TrackRenderGroup` 数值断言与 `AdditiveLayerTrackOrder` 顺序断言（同一根因计 **1 个产品 FAIL**，不是 2 个）。
- 控制：对同一个 live player 只调用 `SetShieldGroupTracks([Zombie_ladder_1], [Zombie_outerarm_hand, Zombie_outerarm_lower])`，组值即 `1/2/2/0/0`，序 `upper15<innerHand2 16<ladder17<hand18<lower19`，与源 `AttachShield` 一致；随后把组清成空，画面回到实际基线 0 diff（`.../run.log:106-114` / `111-119`）。所以差异只来自分组缺失，不是动画相位、探针时序或背景。
- 像素样例（800 actual vs source groups）：`(575,231) (131,134,132,255) -> (175,183,182,255)`，`(577,231) (68,68,65,255) -> (88,94,98,255)`；alphaChanged=0。变化区域在 Almanac 详情卡的 Z22 模型上半身/梯子区域，是真实的遮挡着色次序差异，不是抗锯齿噪声。
- 截图（800）：`.../runs/w5r22d_800b/w5r22d_800b_almanac_z22_actual_A.png`、`..._source_groups.png`、`..._restored_actual.png`。1280 同名三张在 `.../runs/w5r22d_1280/`。已目检 800 两张：图鉴 Title `Ladder Zombie`、详情卡与模型正常显示，实际帧梯子上臂/前臂层次与源组帧不同。

### 1.4 可达性 / 影响 / 修复方向（只读，未改）

- **可达**：5-3 的 `intro.streetZombies` 现含 Z22，Profile Level43 的 Almanac `VisibleZombies` 自然含 type21（本席真窗 `VisibleZombies=[0..21]`）；主菜单图鉴及关内 Almanac 共用 `AlmanacOverlay`。不需要任何 C# 修改、截图式探针或战斗失败；首通见 Ladder 后打开图鉴即见。
- **影响**：仅图鉴 detail 的 live 模型绘制层次。`anim_idle` 中同一条 Ladder 盾与 upper/inner/hand/lower 的重叠像素（800 161 / 1280 241）着色次序反过来，玩家看到“盾/手臂前后压错”。不改战斗攻击、命中、RNG、数值、预览 z 或存档；不把它计为战斗严重度，但在 FIDELITY_GATES G4/G6 属产品级 FAIL。
- **修复方向（供制作，不是本席修改）**：在 `src/Data/GameData/almanac.json` 的 Z22 LADDER_ZOMBIE 条目补 `liveShieldTrackPrefixes: ["Zombie_ladder_1"]` 与 `liveOverShieldTrackPrefixes: ["Zombie_outerarm_hand","Zombie_outerarm_lower"]`（或源语义等价的前缀展开）；增加 800/1280 图鉴 Z22 `TrackRenderGroup`/顺序/同帧 RGBA 对照 pin，并回归 R123/R124 的 gameplay 组。只补 `actors.json` 不覆盖此路径。

## 2. 本轮 fresh 实跑（本席自跑，不引用作者/前轮数字）

入口：官方 `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2；前轮同款 locale-neutral 副本，只不传 `--locale/--lang`，不改断言）。六跑串行、真实 Windows 窗口、全 `--mute`。首次 800 由 runner 内部 `dotnet build PVZGodotZP.sln -c Debug`：**0 errors / 255 warnings**（`runs/w5r22data_m3_800/build.log`，已知 nullable 等既有告警）；其余五跑 `-NoBuild` 复用同一 DLL。

| 检查（自跑） | 结果 | 证据（相对 D:/all/项目/DSH工作区） / 大小 / SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 5-3 800×600 | exit0；**125/0**；`run.log:734` SUMMARY；`META exit=0` | `runs/w5r22data_m3_800/run.log`；136585 B；`BB8E2822AA63805D1D7657430B4274A33E74AAC2AA3E548349A4AB54EB3DCEB0` |
| `R105W5M3Probe` 5-3 1280×720-Wide | exit0；**125/0**；`run.log:734`；宽屏 visible 1066×600 | `runs/w5r22data_m3_1280/run.log`；136261 B；`FAE4D5C87668577B97E2D88922E153BBAC2CBDD584AAE8A6CC5711A9330B1E1C` |
| `R93W5M2Probe` 5-2/选卡 800×600 | exit0；**142/0**；`run.log:3318` | `runs/w5r22data_m2_800/run.log`；635580 B；`F91F664BFE10FCD3102E873574B4EA49E26C0EDA33FCB1E46C2B3882047AA49A` |
| `R93W5M2Probe` 5-2/选卡 1280×720-Wide | exit0；**142/0**；`run.log:3326` | `runs/w5r22data_m2_1280/run.log`；635392 B；`C1A2704F0633710F5282D9493EFA20EF24DA4E6054166DC4B58CB51427F00E63` |
| `R49W5M1Probe` 5-1 800×600 | exit0；**144/0**；digest `9C054AD5209480E2` len1068；`run.log:2414` | `runs/w5r22data_m1_800/run.log`；428739 B；`1BB1AD8847B48478B0001AA9687535A98E45D16905AB4B2A13E595B644A6CFF3` |
| `R49W5M1Probe` 5-1 1280×720-Wide | exit0；**144/0**；同 digest；`run.log:2414` | `runs/w5r22data_m1_1280/run.log`；428752 B；`A967EB52327464D0B9C018B63D18058DD470360FE260DE1942B116C5E381C72C` |
| 本席 `W5Review22DataProbe` 800×600（图鉴） | exit1（探针有 2 条产品 FAIL）；**14 pass / 2 fail**；`run.log:98-114` | `work/w5-m3-review22-data-r141/runs/w5r22d_800b/run.log`；21406 B；`02D9FDA6C412BEC93F3A475A54CD39DB5A65F8E3620F2D604D7498A7AFE33D33` |
| 本席 `W5Review22DataProbe` 1280×720-Wide（图鉴） | exit1（同 1 根因）；**14 pass / 2 fail**；`run.log:103-119` | `work/w5-m3-review22-data-r141/runs/w5r22d_1280/run.log`；21837 B；`CBD1B30BFB0DF2F0B5C4FB4F1812A59EF405FCC30150D3C7BE3ADD26B713F436` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1999 通过 / 0 失败 / 0 跳过**；16 s | `work/w5-m3-review22-data-r141/core-full-tests.out`；334 B；`EC4D672E4F127B3E90B67B28CD33AFC7E075384332A4B98B51A29483EA54AA2E` |
| 隔离 `--headless --validate-data`（APPDATA/LOCALAPPDATA/TEMP 隔离，PVZ_STARTUP_ASSET_ROOT=startup_slice） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=11 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0`（`validate-data.log:25`） | `work/w5-m3-review22-data-r141/validate-data.log`；13241 B；`9D6013109F1F66241EF6F28C353E326F4252A7FBD19F28A5B63BC189AE9F71C2` |
| CoordinateGate / LevelIdGate / capability `--check` / `git diff --check` | PASS（205 files）/ PASS（185 files）/ `report is current` / exit0 空 | `work/w5-m3-review22-data-r141/coordinategate.out`（110 B，`8DBEC905…A42F`）、`levelidgate.out`（148 B，`76579964…D955`）、`capability-check.out`（70 B，`C38B88BC…DF7DB`）、`diffcheck.out`（0 B，空文件的 `E3B0C442…B855`） |

图鉴探针截图哈希（全帧 800×600 / 1280×720；actual_A 与 restored_actual 的同帧哈希完全一致）：

| 文件（relative to `work/w5-m3-review22-data-r141/runs/`） | 大小 | SHA256 |
| --- | ---: | --- |
| `w5r22d_800b/w5r22d_800b_almanac_z22_actual_A.png` | 403738 | `189AF972BC3443CA18043D0B946A471EBECDE7868908F60B38968C29DC18F080` |
| `w5r22d_800b/w5r22d_800b_almanac_z22_source_groups.png` | 403773 | `83DE022286CC66A7DBB0676D5232F86B96A848E1877AB4E900458464590FC047` |
| `w5r22d_800b/w5r22d_800b_almanac_z22_restored_actual.png` | 403738 | `189AF972BC3443CA18043D0B946A471EBECDE7868908F60B38968C29DC18F080` |
| `w5r22d_1280/w5r22d_1280_almanac_z22_actual_A.png` | 720462 | `3EA89D0D6F9E13DADA74C18F8C88F67561006B38B0CC587AA3B01B260ED962F6` |
| `w5r22d_1280/w5r22d_1280_almanac_z22_source_groups.png` | 720543 | `4F77DCF80A94D50BA60731FF84F624C27B41587F0EFE4ED116E4D8A6C709F384` |
| `w5r22d_1280/w5r22d_1280_almanac_z22_restored_actual.png` | 720462 | `3EA89D0D6F9E13DADA74C18F8C88F67561006B38B0CC587AA3B01B260ED962F6` |

## 3. 新方法 / 旧全绿为什么漏 / 本轮边界

- **新角度**：第一次把 **主菜单/关卡 Almanac 的 Z22 live `anim_idle`** 从真实入口打开，逐轨读 `TrackRenderGroup`，并用 `AdditiveLayerTrackOrder` 实际物化绘制顺序；不是重述 R21 的 5-3 preview/battle。此前 R19–R21 的组/像素 pin 全部只在 Gameplay Actor 上。R20 MECH 文中只在调用点清单提到 Almanac 初始化有 `SetShieldGroupTracks`，没有检查 Z22 是否有前缀配置；R21 DATA 明确记录的是 preview（Z22 live 组 1/2/2/0）与 battle，不覆盖 Almanac。
- **新的正向/反向控制**：同一冻结 live player，先打乱前后对照（actual 空组 → source 组），再清组恢复 actual；基线两帧 0 diff，恢复帧 0 diff，源组帧差 161/241 alphaChanged=0；排除动画相位/截屏噪声。800/1280 两窗逐项同值（仅实际像素 bbox 随宽屏 offset 平移）。
- **已做了**：fresh 官方六跑（125/142/144 ×2 与 digest）、Core 1999、validate-data、两静态门禁、capability current、diff-check；独立新图鉴双窗真窗 14 pass/2 fail 同根因；读源 `AlmanacDialog.cpp`/`Zombie.cpp` 与项目数据/调用链。
- **未做/不冒称**：未跑完整自然 20 波通关/奖励/存档；未跑 selftest/save-golden（作者旧记绿色不是本席本轮 fresh 证据）；所有 Godot 用 `--mute`，未作听感/录波结论；未重扫 4-1 之前、W4 旧全量、5-4..5-10；finished-adventure replay 与 magnet×Z22 Ladder 按 SCOPE §8.11/§8.12 deferred，未修未计 PASS/FAIL；未改 production/test/data、未 commit。
- **透明记录（不是产品 FAIL）**：scratch 第一次 800 首跑因探针文件漏 `using PVZGodotZP.Data;` 编译失败（日志 `runs/w5r22d_800/build.log`，exit1）；只在仓外 scratch 探针补 using 后，`w5r22d_800b` 才跑出 14/2。`w5r22d_1280/run.log` 是 `-NoBuild` 复用同一 scratch DLL。仓内只新增本报告；所有日志/截图/scratch 都在仓外 `D:\all\项目\DSH工作区`。

## 4. 最终判定

**FAIL — W5-M3 第二十二轮 数据 / 交互 / 预览席（审定 HEAD `bfa87cd`，首通范围）：新 FAIL = 1，`W5-M3-R22-DATA-01`。**

R124 的 gameplay 脱盾/搭梯修、R122 图鉴警告几何、R123/124 gameplay over-shield 组与 fresh 125/142/144 等回归没有复发；但 **Almanac `LADDER_ZOMBIE` live detail 缺 `liveShieldTrackPrefixes/liveOverShieldTrackPrefixes`，从未配置源 AttachShield 组**，真窗双窗以不同绘制顺序和 161/241 个着色差异像素复现，需补数据/断言后重走三遍独立验证。本席只读，未修、未声称修。
