# W5-M3 第二十轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review20-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review20`。
> 项目：`D:\all\项目\PVZGodotZP`；**审定 HEAD=`1a18250`（R123：Z22 over-shield 两轨）**。开工时 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 / R121–R123 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；W5-M3 磁力吸 Z22 Ladder 按 §8.12 defer 到 M4 前，不阻断 M3、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。证据根：`D:\all\项目\DSH工作区`（下文无盘符的相对路径均相对此根）。本轮 work=`work\w5-m3-review20-mech-r141`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十轮机制 / 音频席（HEAD `1a18250`，首通范围）：新 FAIL = 1，`W5-M3-R20-MECH-01`（低，G6 绘制状态 / 生命周期；5-3 首通可达）。**

| 新 FAIL | 严重度 / 门 | 一句话 |
| --- | --- | --- |
| **W5-M3-R20-MECH-01** | 低（G6；不改命中/RNG） | **R123 只补了 Z_22 持梯时的静态 over-shield 数据，缺原版 `DetachShield` 把 `Zombie_outerarm` 前缀恢复到 `RENDER_GROUP_NORMAL` 的同步生命周期。** 真实破盾（500 Normal）后及真实放梯成功后，`Zombie_outerarm_hand` / `Zombie_outerarm_lower` 仍留在项目 over-shield 组 **2**（应回 base **0**）；虽然梯盾轨已隐藏，手臂仍被错误地放在整个 base pass 之后绘制。双窗同帧只把这两轨切回源 base 组作反事实，像素差 **69/105 px（破盾，800/1280）**、**69/99 px（真实放梯后）**，`alphaChanged=0`；恢复组 2 后与现行像素 **0 diff**。这是 5-3 首通持梯受伤或放梯后的必然稳态，不是测试夹具。 |

- **R123 的持梯绘制修复本身成立**：数据恰为 `hand/lower` 两轨、不包 upper；真实 5-3 预览与战斗持梯 Body 均为 `ladder=SHIELD(1)`、`hand/lower=OVER_SHIELD(2)`、`ladder_outerarm_upper=BASE(0)`，inline 绘制顺序 `upper(15) < ladder shield(17) < hand(18) < lower(19)`；官方 fresh 双窗像素 pin 为 301/423 px，恢复后 0 diff。**但持梯组只应在盾存在时覆盖；盾离场后项目没有还原，所以 R123 只修了上半段生命周期。**
- **fresh 主仓官方六跑全绿（本席自跑）**：R105 M3 5-3 **116/0 ×2**；R93 M2 5-2 **142/0 ×2**；R49 M1 5-1 **144/0 ×2**；fresh build 0 error；Core **1999 passed / 0 failed / 0 skipped**；CoordinateGate PASS（205 files）/ LevelIdGate PASS（185 files）；`git diff --check HEAD` exit0。全绿与本条不矛盾：R123 官方新断言在破盾后只数 `hand/lower` visible，**没有读它仍属 group2**（`src/Dev/R105W5M3Probe.cs:491`）。
- **R121 / R122 无回归**：fresh M3 日志的 stale pending 清理 / 无黄油 immediate 20 / 同 tick 黄油仍 20 序列均 PASS（800 `:695,:710,:721`，1280 同号）；fresh M2 的 EN SUN block72、EN ROOF block48 → `413×308@(193,146)`、按钮 y374、bodyCx394.5、CN 254、Bungee 顶行 6<7 全 PASS（800 `:199,:203,:913,:1912,:2254`；1280 对应同值）。
- **仓外独立真窗双窗（本席新探针）**：800×600 `w5r20m_800b` 与 1280×720-Wide `w5r20m_1280b` 各 **23 pass / 0 fail / defects=1**；新增角度是沿 `DetachShield` 的后置状态读 live `TrackRenderGroup`，再做同帧“当前 group2 vs 源 base0”的像素差。**新 FAIL 由这一新角度找到，不是复读作者/上轮 116 项绿灯。**
- **音频**：`git diff 55cc9a9..HEAD -- src ':!src/Dev'` 仅 `actors.json` +4 行；Audio/PlaySfx/PlayFoley/PlaySample/PlayMusic/CueLog/PlayCue/Rng/Random 关键词 **0 命中**。fresh M3 `:255` KERNEL→`[kernel_splat]` only、BUTTER→`[butter]` only；`:485` 放梯完成恰一次 `ladder_zombie` direct sample。全部实跑 `--mute`，未作实声听感；无新音频 FAIL。

## 1. 新 FAIL 详证 — W5-M3-R20-MECH-01（R123 后盾离场未还原 render group）

### 1.1 原版（逐行读源）

- 源 `Lawn\Zombie.cpp:53-55`：`RENDER_GROUP_SHIELD=1`、`RENDER_GROUP_ARMS=2`、`RENDER_GROUP_OVER_SHIELD=3`。
- 源 `Lawn\Zombie.cpp:8833-8843` `Zombie::AttachShield()` LADDER 分支：`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)`，并把 `Zombie_ladder_1` 分到 `RENDER_GROUP_SHIELD`。`AssignRenderGroupToPrefix` 区分前缀大小写，`Zombie_outerarm` 恰命中 `Zombie_outerarm_hand` / `Zombie_outerarm_lower`，**不命中** `Zombie_ladder_outerarm_upper`。
- 源 `Lawn\Zombie.cpp:8859-8868` `Zombie::DetachShield()` LADDER 分支第一句是 **`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`**；之后才置 `PHASE_ZOMBIE_NORMAL`，吃中 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`、否则 `StartWalkAnim(0)`。所以 **护盾打空**（`DropShield`→`DetachShield`）和 **放梯完成**（`UpdateLadder` 的 `AddALadder`→`DetachShield`）两条路都要求 hand/lower 回 base。
- 源 `Lawn\Zombie.cpp:5752,5784,5788-5794`：base pass 后，只有在 `mShieldType != NONE` 才 DrawRenderGroup(SHIELD)；OVER_SHIELD 仅在盾仍为 NEWSPAPER/DOOR/LADDER 时最后绘制。Detach 后手臂属 base，应随 body 的轨道序画，而不是永远最后一组。

### 1.2 项目（HEAD 1a18250）

- `src\Data\GameData\actors.json:13984-13993`：Z_22 `armorAppearance.shield` 新增 `overShieldGroupTracks=[Zombie_outerarm_hand,Zombie_outerarm_lower]`，`shieldGroupTracks=[Zombie_ladder_1]`。数据内容本身正确。
- `src\Presentation\Actors\PlantZombieActors.cs:1685-1692`：`OnBound()` 只在绑定/出生时调用一次 `Sprite.ConfigureShieldGroups(shieldData.ShieldGroupTracks, shieldData.OverShieldGroupTracks)`；→ `src\Presentation\Actors\ActorSprite.cs:509-510`→`src\Presentation\Reanim\ReanimPlayer.cs:890-920` `SetShieldGroupTracks`。这是 **一次性静态写入**。
- 全 `src` 非 Dev 调用点审计：`SetShieldGroupTracks` 仅在 `ReanimPlayer`、`ActorSprite.ConfigureShieldGroups`（被 OnBound 调）和 Almanac 预览初始化出现；破盾/放梯路径没有第二次调用。
- `src\Presentation\Actors\Actor.cs:591-607` `ApplyArmorDepleted()` 只做 `HideTracksWithPrefixLocked`（梯盾）、`HideTracks`、`ShowTracksWithPrefix`、生成破盾粒子；`Actor.cs:599` 的 `ShowTracksWithPrefix`→`ActorSprite.cs:1549-1567` **只从 `HiddenTracks` 移除名称，不改 render group**。`ReanimPlayer` 的 `_overShieldTracks` 实际成员集自 `SetShieldGroupTracks` 后一直未变。
- 因而即使 `ShieldHealth/ShieldType==0` 且 `Zombie_ladder_1` 已隐藏，`TrackRenderGroup(hand/lower)` 仍为项目 over-shield **2**（源 `RENDER_GROUP_NORMAL=0`）。这是 R123 静态数据修复后新暴露的缺口；上轮只讨论了 Attach 阶段，未覆盖 Detach 阶段。

### 1.3 仓外独立真窗动态复现（800×600 / 1280×720-Wide）

探针：`work\w5-m3-review20-mech-r141\scratchproj\src\Dev\W5Review20MechR141Probe.cs`（只在仓外 scratch；主仓 src 1316 文件经 robocopy 同步至本机 HEAD，仅多本席 probe/tscn）。真 Windows 窗、`--mute`、`Engine.TimeScale=0`；真实 5-3 LevelScene，`EnsureChooserState/HandleChooserPointerDown/ChooserStartCenterForTest` 走真 pointer 选 6 卡→Battle，`_waveCountdown=1_000_000` 隔离自然波；真实 `rt.SpawnZombieAtForTest("Z_22",330,0)` 与 `IActorCombatBridge.ApplyDamageToActor`；`Body` 为真实 `Actor.Sprite.Body`。

**(A) 真实破盾（seed `2026122502`）**

- 破盾前：`clip=anim_ladderwalk, shield=500, carrying=true`，组 `ladder=1 hand=2 lower=2 upper=0`，四轨 visible，inline 顺序 `upper=15 < shield=17 < hand=18 < lower=19`（800b `:274` 等）。
- `c.ApplyDamageToActor(handle,500,DamageKind.Normal)` 后 `node.SyncVisualFrame()`（真实下一 Actor.Tick 的 sync 同样）：`hit=False, shield=0/0, carry=False, phase=Walking, clip=anim_walk`，速度由 carry `.7989352` 恢复普通 `.36754596`（与源 `DetachShield` 非吃分支 `StartWalkAnim(0)` 一致）；`ladder` 轨 visible false、`hand/lower` visible true。**但 live groups：`ladder=1, hand=2, lower=2, upper=0`（800b 日志 `:293-294`；1280b 同值 `:293-294`）**。
- 源应 `hand=0, lower=0`。在冻结同一帧只调用 `body.SetShieldGroupTracks(["Zombie_ladder_1"], [])` 作为源后置组的反事实：组变 `hand=0 lower=0`；保存 PNG。再恢复数据两组并重截，现行图与恢复图完全相同。
- **像素差（Pillow 读同尺寸 RGBA PNG，全图逐像素）**：

| 窗口 | 当前 group2 vs 源 base0 | `alphaChanged` | 当前 group2 vs 恢复 group2 |
| --- | --- | ---: | --- |
| 800×600 | **69 px**，bbox `[390,116,403,123)`（x390..402,y116..122） | 0 | **0 px** |
| 1280×720-Wide（viewport1066×600） | **105 px**，bbox `[628,139,643,148)`（x628..642,y139..147） | 0 | **0 px** |

**(B) 非测试注入的真实放梯完成（seed `2026122503`）**

- 真实 `TryPlantSelected(WALL_NUT,2,0)` 种在预置盆上，`SpawnZombieAtForTest("Z_22",330,0)`，`Call(rt,"Step")` 真走到 `rt.HasLadderAt(2,0)==true`；实测 **276 Steps** 后放梯完成。
- 完成时 `hasLadder=True, carry=False, shield=0, clip=anim_walk`，`ladder` 隐藏 / `hand/lower` visible；**live groups 仍 `hand=2 lower=2 upper=0`（800b `:514-515`；1280b `:514-515`）**。这是源 `AddALadder` 后 `DetachShield` 必经的状态，不是仅破盾特例。
- 同样做“当前 group2 vs 源 base0”反事实：800 **69 px** bbox `[301,138,314,145)`；1280-Wide **99 px** bbox `[521,166,536,174)`；`alphaChanged=0`。
- 截图与 PNG：`work\w5-m3-review20-mech-r141\runs\w5r20m_800b\` 和 `...\runs\w5r20m_1280b\` 的 `*_01_after_shield_break_current_group2.png` / `*_02_after_shield_break_source_group0.png` / `*_03_after_shield_break_restored_group2.png` / `*_04_after_real_ladder_placement_current_group2.png` / `*_05_after_real_ladder_placement_source_group0.png`。800 当前/源图 SHA256 分别为 `0E6062DC…998` / `4650EE3D…FB1`；1280 为 `4AA88FDE…1EF` / `DD1BC6DF…C8C`。

**(C) R123 破盾/死亡隐藏的其余断言**

- 真实破盾后 `anim_eat` 场景（官方 M3 800/1280 `:529`）仍 `ladder hidden / hand+lower visible`，无旧梯 clip；本席 800b/1280b 破盾后 `anim_walk` 同样 `ladder hidden`。
- 致死（1,000,000 Normal）后实际 Body：`Zombie_ladder_1=false`、`Zombie_outerarm_hand=false`、`Zombie_outerarm_lower=false`（800b/1280b `:306`）；`Zombie_ladder_outerarm_upper` 仍 visible 是普通 body 上臂，并非 over-shield clip，不记 FAIL。**死亡清理成立；问题是活着但已无盾后的分组未恢复。**

### 1.4 影响 / 修复方向（只读，未改）

- **可达性**：5-3 首通 allowed 含 Z_22，wave10/19 intro，持梯必经；普通直线伤害打空 LADDER 500 盾或让 Z22 正常放梯完成都进入该状态。影响从破盾/放梯一直持续到死亡（此后 rank 排序把 `hand/lower` 放到最后，越过源应在其后的 base 轨间的重叠次序；仅重排 13×7/15×9 小区域像素，不动命中/坐标/RNG）。
- **修法方向（供 R124，未改码）**：把 `DetachShield` 的 group 后置状态实际实现，而不是只靠静态数据：在 LADDER 盾离开（`Actor.ApplyArmorDepleted` 的盾阶段/桥破盾后、以及放梯成功的 `DetachShield` 等价点）对 `Zombie_outerarm_hand`/`lower` 恢复源 NORMAL/base 组（或 `ReanimPlayer` 增按前缀改组的 API），同时保留 `Zombie_ladder_1` 隐藏。持梯时仍要维持 R123 的 1/2/2/0。回归至少加：真实破盾后与真实放梯完成后 `TrackRenderGroup(hand/lower)==0`，并复验本席 01-vs-02 / 04-vs-05 同帧像素差为 0；死亡隐藏与 R121 吃食序列继续绿。

## 2. fresh 主仓官方双窗 / Core / 门禁（本席实跑）

runner：`work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2）；入口 `work\w5-m3-review20-mech-r141\run-official.ps1`。全程真实 Windows 窗、`--mute`、每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile，Locale=en、HD=false；800 默认，1280 用 `-Wide`；`-NoBuild` 复用同 DLL。

| 检查 | 结果 | 日志（相对 DSH工作区；SHA256 全 64 hex） |
| --- | --- | --- |
| R105 5-3 800×600 | **116 pass / 0 fail**，exit0，12.4s | `runs\w5m3r20mech_m3_800\run.log`，134022 B，`5787556EA4256FB44E97551C64269344A0BF715758CAA863454BF9138C1A0C77` |
| R105 5-3 1280×720-Wide | **116 / 0**，exit0，12.2s | `runs\w5m3r20mech_m3_1280\run.log`，133731 B，`2C892017BCD198789AF777534FAAF85403E5B62009F1771EAE23831DD6686493` |
| R93 5-2 chooser 800×600 | **142 / 0**，exit0，46.4s | `runs\w5m3r20mech_m2_800\run.log`，636387 B，`69B104B52C24E5C61053613325E380806B7A897C2092C7784370EF6AAE8F9203` |
| R93 5-2 chooser 1280×720-Wide | **142 / 0**，exit0，54.8s | `runs\w5m3r20mech_m2_1280\run.log`，635812 B，`276FE925FB3F481184296657E55381A9C468D3C3EE924F1A6B88541BA4D62BFE` |
| R49 5-1 边界 800×600 | **144 / 0**，exit0，25.0s | `runs\w5m3r20mech_m1_800\run.log`，429263 B，`22896892A60668068A1BD4BF2D0058483A6AC313B616488DAA96C9A02408AE4D` |
| R49 5-1 边界 1280×720-Wide | **144 / 0**，exit0，35.6s | `runs\w5m3r20mech_m1_1280\run.log`，429277 B，`B66466EBB30FEA8A9EE9F312BCE86903AD7ACC7367DF9E2D5071375E76854AAB` |
| fresh solution build（M3 800 内建） | **0 error / 255 warning** | `runs\w5m3r20mech_m3_800\build.log`（当前 `dotnet build PVZGodotZP.sln -c Debug`，exit0） |
| Core full（`dotnet test ... --no-build --nologo`） | **1999 passed / 0 failed / 0 skipped**，exit0，15s | `work\w5-m3-review20-mech-r141\core-full-tests.out`，`F0730953B3D7A737521E98DFCCDB7FF057B0B352951125AC491FED9BCB544981` |
| CoordinateGate / LevelIdGate | **PASS 205 files** / **PASS 185 files** | `...\coordinategate.out`（`8DBEC905…A42F`）/ `...\levelidgate.out`（`76579964…D955`） |
| `git diff --check HEAD` | exit0，空 | `...\diffcheck.out`（0 B） |

**本轮关键 fresh 官方行（800 日志；1280 同值）**：

- `:96` 预览 Z22 `groups ladder=1 hand=2 lower=2 upper=0`；`:479` 战斗持梯同值且 `order shield=17 hand=18 lower=19 upper=15`，四轨 visible。
- `:483` R123 官方同帧像素 pin：`fixedVsBefore changed=301 bbox=358,116..398,138 alphaChanged=0; fixedVsRestored changed=0`；1280 `:483` 为 changed=423 bbox=589,139..640,166 alphaChanged0、restore0。R19-VIS-01 主修成立。
- `:491` 破盾 eating：`clip=anim_eat visLadder=False visHand=True visLower=True`；`:494` 死亡 `hand=False lower=False`。**这两条只读 visibility；没有读 `TrackRenderGroup` 在破盾后是否应回 0，故未覆盖本席新 FAIL。**
- R121 回归：`:695` 同 tick 破盾+黄油：`afterDamage clip=anim_eat cursor=0 blend=20/True`，after butter 仍 `20/True auto=False counter400`，冻结 `k1=19A..k19=1A,k20=0,k399=0,k400=0,k409=0 bad=False`；`:710` stale pending 清除后新餐 `A0 blend20 active/A1 19`；`:721` 无黄油破盾 immediate `anim_eat cursor0 blend20 pendingFalse`→t1 19→t2 18。
- R122 回归（M2 800）：`:199/:203` EN ROOF block48→`413×308@(193,146)`、YES/NO `(224/400,374,163x46)`、bodyCx394.5、SUN block72；`:913` CN ROOF 仍 `413×254@(193,173)`、block20；`:1912` Bungee preview root5/arms rel1/eff6<minOrd8；`:2254` 顶行 y54 z7 的 seed2026121700 Bungee eff6<7、cord4 在 shadow 后、battleZ 未改。1280 `:203/:913/:1920/:2262` 同值。
- 音频：`:255 kernelHitCues=[kernel_splat] butterHitCues=[butter]`（无 generic hit）；`:485 newCues=[ladder_zombie]` 恰一次。

## 3. 独立 scratch 实跑与自校

- scratch 在 `work\w5-m3-review20-mech-r141\scratchproj`，从主仓 HEAD robocopy（排除 .git/.godot/assets_local/bin/obj/tests/tools 等），`.godot` 独立复制、`assets_local` junction 到主仓；`src` 1316 文件 + 本席 `src\Dev\W5Review20MechR141Probe.cs/.tscn`。不写主仓。
- `work\w5-m3-review20-mech-r141\run-scratch.ps1 -Tag w5r20m_800b -Resolution 800x600`：**23 pass / 0 fail / defects=1**，exit0，8.1s；`runs\w5r20m_800b\run.log` 114640 B，SHA256 `DD7DEE11EC081067D61DFDD088E26706B868B085B0673C6F234A7D255EE2B02F`；关键行 `:293,:294,:306,:514,:515,:518`。
- 同脚本 `-Tag w5r20m_1280b -Resolution 1280x720 -NoBuild -Wide`：**23 pass / 0 fail / defects=1**，exit0，7.3s；`runs\w5r20m_1280b\run.log` 114724 B，SHA256 `26D9143CA9F7ED9026001AD4422E337D2514CEE2A0789A9526EE650D268081DD`；同号行同值。
- **透明自校记录（不是产品 FAIL）**：第一次 `w5r20m_800a`（未计最终证据）为 21 pass / 2 fail，两条都是本席探针自己的期望笔误：① 破盾后未先调用 `SyncVisualFrame` 就读 clip，仍为上一帧 `anim_ladderwalk`（真实下一 Actor.Tick 自带 Sync）；② 死亡隐藏把普通的 `Zombie_ladder_outerarm_upper` 也要求 false，实际它应继续 visible。只修仓外探针两处期望（加一次 Sync、死亡只查 ladder/hand/lower）后在 `800b` 与 1280 重新跑得 23/0/defects1；没有改主仓产品/测试。
- 本席 scratch 的 `defects=1` 是**已确认产品缺陷条数**；`PASS B5D/B11D DEFECT` 是“缺陷条件成立”的断言，不代表产品 PASS。

## 4. 已做 / 未做 / 边界 / 最终判定

- **已做**：读 `FIDELITY_GATES.md` 全文、`WORLD5_SCOPE.md` 相关 §0/§2/§8（§8.11/§8.12）；逐份读 `W5_M3_R105..R123`；读 `INDEPENDENT_W5_M3_REVIEW1..19_{MECH,DATA,VISUAL}_R141.md` 的结论/FAIL 摘要（REVIEW19 MECH/VISUAL 全文重点）；核对源 AttachShield/DetachShield/DrawReanim；fresh 主仓官方六跑、build、Core、两静态门禁、diffcheck；读 HEAD diff 并做音频/RNG 边界审；独立 scratch 双窗 23/0/defects1（含新 FAIL 动态与像素证据）。
- **未做/不冒称 PASS**：未实跑 validate-data/golden/selftest/capability；未自然打完整 20 波/奖励/存档；未跑 HD/全屏/1366 第三窗；未作实声听感/录波、音量限流长跑。W5 finished-adventure replay 与磁力×Z22 Ladder 按 §8.11/§8.12 deferred，未修、未计 PASS/FAIL。未改 production/test/data、未 commit，仓内只新增本文件。
- **最终判定：FAIL — W5-M3 第二十轮机制 / 音频席（HEAD `1a18250`，首通范围）：新 FAIL = 1，`W5-M3-R20-MECH-01`。** R123 持梯 over-shield 修复及 R121/R122 回归成立，官方 fresh 六跑全绿；但盾离场后 hand/lower 未按源 `DetachShield` 回 `RENDER_GROUP_NORMAL`，真实破盾与真实放梯后均 live group2、与源 base0 同帧有 69/105 与 69/99 像素差。按 FIDELITY_GATES §4 有一处即打回修复并重走三遍独立验证。
