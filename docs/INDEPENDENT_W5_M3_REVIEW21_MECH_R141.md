# W5-M3 第二十一轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review21-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review21`。
> 项目：`D:\all\项目\PVZGodotZP`；**审定 HEAD=`5a9c6eb0836f31b632d7ae336e721700e486db95`（5a9c6eb，R124）**。开工及落盘前本席看到的 `git status --short` 为空；未改 production/test/data，未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界与 R124（并回归 R123/R122/R121）**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 **deferred**；磁力吸 Z22 Ladder 按 §8.12 **defer 到 M4 前**，均未修、不阻断 M3、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。证据根：`D:\all\项目\DSH工作区`；本轮 work=`work\w5-m3-review21-mech-r141`。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十一轮机制 / 音频席（HEAD `5a9c6eb`，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- **R20-MECH-01（及同根 VISUAL/DATA FAIL）的 R124 修成立。** 源 `Zombie::DetachShield()` 的 LADDER 分支先 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)` 再恢复 walk/eat；项目现在在 `Actor.SyncVisualFrame` 的 `ApplyArmorAppearance()` 之后，仅对 **有 Ladder 定义且 ShieldHealth<=0** 的 Z22 清掉 `Zombie_outerarm` 前缀在 SHIELD/OVER_SHIELD 两集合中的成员资格，并在有序 inline 层活跃时重建。真实破盾与真实放梯完成后都不是 2，而是 `hand=0 / lower=0 / upper=0`；被隐藏的 `Zombie_ladder_1` 留 group1 不影响像素。
- **不是只信作者「green」**：fresh 官方六跑实跑全绿；本席另写仓外真窗探针，以 **ChilledTicks=500 的 40 层有序 inline additive 路径** 做新角度，在 800×600 与 1280×720-Wide 各 **30 pass / 0 fail**。真实破盾（带冻结叠色）与真实 `AddALadder→DetachShield` 放梯后，实际帧与本席独立的 `SetShieldGroupTracks(..., [])` 源基准画帧 **逐像素 0 diff、PNG SHA256 相同**；反事实旧 group2 分别差 **67/104 px** 与 **66/97 px**，`alphaChanged=0`。
- **R123 持梯修复、R122 UI/预览层、R121 吃食 pending 清理与同 tick 恢复均无回归**：新跑官方 M3 双窗 `125/0`、M2 `142/0`、M1 `144/0`（digest `9C054AD5209480E2` 不变）；Core **1999 passed / 0 failed / 0 skipped**，两静态门禁 PASS，fresh build 0 warning / 0 error，`git diff --check HEAD` exit0。
- **音频/RNG 边界**：R124 的生产差仅 `Actor.cs` / `ActorSprite.cs` / `ReanimPlayer.cs` +29 行，均 presentation；`Audio|PlaySfx|PlayFoley|PlaySample|PlayMusic|CueLog|PlayCue|Rng|Random` 在 `1a18250..HEAD` 非 Dev diff **0 命中**。官方 M3 双窗仍实测 `kernel_splat` / `butter` 唯一命中与放梯完成恰一次 `ladder_zombie`。全为 `--mute`，未作实声听感，不冒称实声 PASS。

| 复验项 | 结论 | 关键证据 |
| --- | --- | --- |
| R20-MECH-01：破盾/放梯后 prefix 回 NORMAL0 | **通过** | 官方 M3 800 `:488,:492,:534,:538`；本席 scratch 800 `:291,:297,:515,:519` |
| R123 持梯仍为 1/2/2/0 + over-shield 排序 | **通过** | 官方 M3 800 `:479,:483`；scratch 800 `:81,:290,:292` |
| 旧 group2 像素后遗症消失 | **通过** | 实际 vs 独立 base0 0 diff；旧 group2 反事实 67/66(800) 与104/97(1280) px |
| R121 / R122 回归 | **通过** | 官方 fresh 日志所在行见 §2；双窗摘要全绿 |
| 新 FAIL | **0** | 音频/RNG 无新增；只读全链与独立探针均未确认新缺陷 |

## 1. R124 源/项目映射与静态复核

- 源 `Lawn\Zombie.cpp:8833-8844` `AttachShield()` LADDER：`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)`，且只把 `Zombie_ladder_1` 分到 `RENDER_GROUP_SHIELD`。
- 源 `Lawn\Zombie.cpp:8859-8867` `DetachShield()` LADDER：默认分支先 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`，随后 8869-8877 才是正常/吃相 walk 恢复；8885-8886 清 shield type/health。`Lawn\Zombie.cpp:8889-8895` 调 `AssignRenderGroupToPrefix`；`PvzpLib\Reanimator.cpp:1306-1314` 为 **大小写不敏感**的 `StrStartsWithIgnoreCase` 全轨前缀赋值。项目 `ResetShieldRenderGroupPrefixToNormal` 用 `StringComparison.OrdinalIgnoreCase`，语义吻合。
- 本席静态核对：`actors.json:13984-13993` Z_22 的 `shieldGroupTracks=[Zombie_ladder_1]`、`overShieldGroupTracks=[Zombie_outerarm_hand,Zombie_outerarm_lower]`；`Zombie_ladder.json` 的 28 轨中 `Zombie_outerarm` 前缀恰只匹配 index24 hand 与 index25 lower（upper 的全名是 `Zombie_ladder_outerarm_upper`，不在前缀内）。runtime `ActorCatalog` D1 也断言所有僵尸中仅 `Z_22` 有 `Ladder` 定义，故 R124 的 Ladder-only 门不会误伤 Z06/Z07 等其它盾。
- 项目 `src\Presentation\Actors\Actor.cs:291-298`：`ApplyArmorAppearance()` 后 `if (State.Definition.Ladder is not null && State.ShieldHealth <= 0) Sprite?.ResetShieldRenderGroupPrefixToNormal("Zombie_outerarm");`。覆盖普通受击破盾（`ActorInstance` 把 ShieldHealth 置 0 / 清类型）、`LadderComponent.cs:188-201` 真实放梯成功（清 health/max/type 后 walk+climb）；按门条件也覆盖死亡/其它清盾路径（本席动态验证的是破盾、放梯、致死隐藏，未做 mower 专项）。放梯 path 的 ShieldMaxHealth=0 使 `ApplyArmorLayer` 可早退，但该 R124 门只看 `ShieldHealth <= 0`，所以仍执行（实测见 §3）。
- 项目 `src\Presentation\Reanim\ReanimPlayer.cs:929-937`：分别 `RemoveWhere` 两集合，`removed==0` 立即返回；否则先把剩余集合 `ToArray()` 再 `SetShieldGroupTracks`，避免自清空。`SetShieldGroupTracks` 对 `_trackLayers` 全部先置不可见/停 process/QueueFree，清空后 `SyncAdditivePass` 按新组序重建；`ActorSprite.cs:509-514` 只转发 Body，`PlantZombieActors.cs:1692` 仍仅 OnBound 配置一次。全非 Dev `src` 审计：`ConfigureShieldGroups` 只有 OnBound，`SetShieldGroupTracks` 仅实现/Almanac 初始化/上述 reset 调用，没有二次把旧组写回的隐藏路径。
- 提前返回使持梯/预览（ShieldHealth=500）不触发；自动复位后每帧再调 removed=0，不持续拆层。真实 `AddALadder` 路径 `Zombie_ladder_1` 保持 group1 但被隐藏，hand/lower 回 base0；这与源只把匹配前缀归 NORMAL、其余轨不动一致。

## 2. fresh 主仓官方双窗 / build / Core / 门禁（本席实跑）

runner：`work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2）；编排=`work\w5-m3-review21-mech-r141\run-official.ps1`。全程真实 Windows 窗、`--mute`、各 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile，Locale=en、HD=false；1280 用 `-Wide`，后五跑 `-NoBuild` 复用首次 fresh build。

| 检查 | 结果 | 日志（相对 DSH工作区；SHA256 全 64 hex） |
| --- | --- | --- |
| R105 5-3 800×600 | **125 pass / 0 fail**，exit0 | `runs\w5m3r21mech_m3_800\run.log`，136423 B，`129A212C6F64F09C4C75D36A60661218279C7C11B05A7F5C0D3E503716FD5EED` |
| R105 5-3 1280×720-Wide | **125 / 0**，exit0 | `runs\w5m3r21mech_m3_1280\run.log`，136439 B，`BCEBEBE6F3DBC2CC2906A79D33D1EB329628C447C4E1989CBFA3AD0E69E313E7` |
| R93 5-2 800×600 | **142 / 0**，exit0 | `runs\w5m3r21mech_m2_800\run.log`，640649 B，`6923502CE3C374D4AA4B91FEE7F2C2EBA6DDACF4EE75083D22703755653FA758` |
| R93 5-2 1280×720-Wide | **142 / 0**，exit0 | `runs\w5m3r21mech_m2_1280\run.log`，635862 B，`294700DA11A0C2A7D341CB966304CC75FF3803B8D33C7BF0D3F43A01D334DC7F` |
| R49 5-1 800×600 | **144 / 0**，exit0 | `runs\w5m3r21mech_m1_800\run.log`，429263 B，`8CF30D1E812E1E31792E41307E54716CDADCD32A85182062B319A28A7F5933F6` |
| R49 5-1 1280×720-Wide | **144 / 0**，exit0 | `runs\w5m3r21mech_m1_1280\run.log`，429276 B，`896C43F458DAC96838D1D0DD1CB1430FE7F4BFC789EAF330728B33E715174351` |
| fresh solution build（首跑内建） | **0 error / 0 warning**，exit0 | `runs\w5m3r21mech_m3_800\build.log`（84 B，仅成功摘要） |
| Core full（`--no-build`） | **1999 passed / 0 failed / 0 skipped**，exit0 | `work\w5-m3-review21-mech-r141\core-full-tests.out`，334 B，`EC4D672E4F127B3E90B67B28CD33AFC7E075384332A4B98B51A29483EA54AA2E` |
| CoordinateGate | **PASS 205 files** | `...\coordinategate.out`，110 B，`8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F` |
| LevelIdGate | **PASS 185 files** | `...\levelidgate.out`，148 B，`76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| `git diff --check HEAD` | exit0，空 | `...\diffcheck.out`，0 B，SHA256 `E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

**关键 fresh 官方行（M3 800；1280 相应值同绿）**

- `:479` 持梯：clip=`anim_ladderwalk`, groups ladder=1/hand=2/lower=2/upper=0，四 visible；`upper=15 < shield=17 < hand=18 < lower=19`。`:483` 同帧 pixel pin：禁用 over 组即差 **301 px**（1280 **423 px**），`alphaChanged=0`；恢复差0。**R123 持梯修复在 R124 之后仍成立。**
- `:488` 真实放梯成功：clip=`anim_walk`, carry=false/placing=false, shield/max/type=0/0/0, groups ladder1/hand0/lower0/upper0, ladder hidden、hand/lower visible。`:492` actual group0 vs 旧 group2 反事实 **68 px**（1280 **98 px**），alpha0；实际 vs source-normal **0**。对应 800 `04a` 与 `04c` PNG SHA256 相同、`04b` 不同（1280 同）。
- `:534` 真实破盾-eating：clip=`anim_eat`, groups ladder1/hand0/lower0/upper0, ladder hidden、hand/lower visible；`:538` actual vs 旧group2 **87 px**（1280 **124 px**），alpha0；actual vs source-normal **0**。800 `05a==05c`、`05b` 不同（1280 同）。
- `:712/:730` R121 回归：stale pending 清除后新餐 `A0 clip=anim_eat blend20 active / A1=19`；无黄油破盾 immediate `anim_eat cursor0 blend20 active`→t1 cursor≈.345 blend19→t2 blend18，速度不变。M3 800/1280 两行均 PASS。
- `:255-257` 音频：KERNEL→`kernel_splat` only、BUTTER→`butter` only（含明确 impact/ground 矩阵）；`:485` 放梯完成 `newCues=[ladder_zombie]` 恰一次。
- M2 800 `:203` EN ROOF 2 行 `block=48`、ROOF dialog `(193,146) 413×308`、YES/NO y374、SUN block72/bodyCx394.5；`:913` CN ROOF 仍 `(193,173) 413×254`；`:1912/:2254` Bungee 预览 root5+arms rel1 有效6，严格低于 minOrd8 / top-row ordinary z7（cord4 在 shadow4 之后），1280 同套检查全PASS。**R122 无回归。**
- M1 800/1280 均 `R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:258`,`:537`），与 R124 报告及上轮同值。**5-1 边界无回归。**

## 3. 仓外独立 scratch（新角度：inline additive 活跃时 DetachShield）

- scratch=`work\w5-m3-review21-mech-r141\scratchproj`，从 HEAD 同步 `src` 后只多本席 `W5Review21MechR141Probe.cs/.tscn`；`assets_local` 为指向主仓的 junction，不改主仓。探针实体：真实 5-3 LevelScene、真实 pointer 选6卡→Battle、`SpawnZombieAtForTest("Z_22",330,row)`、`IActorCombatBridge.ApplyDamageToActor`、真实 `Actor.Sprite.Body.TrackRenderGroup`；`Engine.TimeScale=0`，每一步手动与正常 `Actor._Process` Sync 交错。
- `work\...\run-scratch.ps1 -Tag w5r21m_800b -Resolution 800x600` → **30 pass / 0 fail**, exit0，9621 ms；`runs\w5r21m_800b\run.log`，115968 B，SHA256 `EA64BD8E349E7826E4F1FC8957AAC17445A2B7A923A0422AE083F1C20006D1F2`。
- 同脚本 `-Tag w5r21m_1280 -Resolution 1280x720 -Wide -NoBuild` → **30 pass / 0 fail**, exit0，8032 ms；`runs\w5r21m_1280\run.log`，115899 B，SHA256 `FB7EF3F2785B3ADFD8E4C40D7F79F253D5AA4CF617B7A12F9A46249D52D80E8A`。

### 3.1 新方法为什么覆盖 R124 以前没测到的路径

官方 R124 断言证明了单体无叠色的实际 group0 与调用 reset 的 source-normal 重画0差，但主要走普通单 pass；R124 新实现如果只清集合却未在 `_trackLayers` 活跃时正确重建，旧层仍会按 `upper→shield→hand→lower` 绘制。故本席不直接调被测 reset 当基准，而是在 **ChilledTicks=500**（`extraPass=True`, 40 个 inline ordered layers）时做真实 500 Normal 破盾，再以 `SetShieldGroupTracks(["Zombie_ladder_1"], [])` 独立构造源 NORMAL base 组作像素基准：

| 场景 / 窗口 | 破盾前或基态 | 破盾/放梯后 live groups | 实际 vs 独立 base0 | 旧 group2 反事实 |
| --- | --- | --- | --- | --- |
| 带冻结破盾 800×600 | 500 carrying, `hand/lower=2`, 40层活跃；层序 h/lo/u/sh=`18/19/15/17` | shield0/carryfalse/clip=`anim_walk`; `ladder1 hand0 lower0 upper0`; ladder隐藏 hand/lower可见 | **0 px diff**, alpha0；PNG SHA256 同为 `7B04EC06951D584AD51F0ED3FE90DCE87E6EA9156070BC5532B4FCD26E40F58C` | **67 px**，bbox x390..402,y116..122，alpha0；SHA256 `D93BC604…` 不同 |
| 带冻结破盾 1280×720-Wide | 同上，viewport 1066×600 | 同值 | **0 px**, alpha0；PNG SHA256 同为 `717397C7C0AC005AFDDF6E821D3D79F55C7D7D7F4157A8F48771E45377EFED53` | **104 px**，bbox x628..642,y139..147，alpha0 |
| 真实放梯 800×600 | seed `2026122527`，WALL_NUT@(2,0)，真实 Step **275** 后 HasLadderAt true | shield0/0/0, clip=`anim_walk`, `ladder1 hand0 lower0 upper0`; hidden/visible 正确 | **0 px**, alpha0；PNG SHA256 同为 `C6A526DCFBB81E496938A501D01BC3648E262F5CBE572561838E0721356F7D42` | **66 px**，bbox x301..312,y138..144，alpha0 |
| 真实放梯 1280×720-Wide | 同 seed/同 275 Steps | 同值 | **0 px**, alpha0；PNG SHA256 同为 `D218F53063BEF475F622E49394E864341F0208BB02FC66B8A2F19AC449CDD5C6` | **97 px**，bbox x521..535,y165..173，alpha0 |

- **inline 顺序确已改变**（scratch 800 `:290-292`，1280 同号）：破盾前 chilled 活跃层序 h/lo/u/sh=18/19/15/17；Sync 复位后同 40 层活跃，层序 **h/lo/u/sh=15/16/17/19**，即 hand24/lower25/upper26 都回 base 轨序，shield ladder23 留最后一组且隐藏；`HasExtraAdditivePass=True`、`InlineAdditiveLayerCount=40`。证明 R124 不只是写回集合，也真正重建 inline 层。
- **幂等与正常 Processing**：关闭 `_Process` 只为截反事实帧；重新打开后下一次真实 `SyncVisualFrame` 保持/恢复 group0，actual vs restored **0 diff**；自动复位后再调 reset 返回 `removed=0`、组不变（`:299-300`）。 lethal 后 ladder/hand/lower 三轨 hidden，`upper` 普通体轨仍 visible，R123 死亡清理无回归（`:307` B11 PASS）。
- **预览/持梯无副作用**：5-3 预览 Z22 `anim_idle`、groups ladder1/hand2/lower2/upper0，四visible（`:81`）；战斗持梯 `anim_ladderwalk`、shield500、carrying=true、同组（`:289` B3）；chilled 后破盾前仍 groups2 并 active overlay（`:290`）。
- **离线像素复核**：用 Pillow 直接读 scratch 成对 RGBA PNG，独立重算 changedPixels=0/67/66（800）与0/104/97（1280），alphaChanged全0，bbox 与探针 C# 结果完全一致；实际与独立 base PNG 文件 SHA256 逐对相同、与旧group2 PNG 不同。不是只复述 `DiffImages` 日志。

### 3.2 探针自校（不是产品 FAIL）

第一次校准 `w5r21m_800a` 为 29 pass / 1 fail：本席 B5 把 `ApplyDamageToActor` 返回布尔误当「命中」。该接口返回的是 body 是否死亡；500 Normal 只打空 Ladder 500 盾，body 存活故为 false，而同一行 state 已显示 `clip=anim_walk, ladder=1 hand=0 lower=0 upper=0, ladder hidden, hand/lower visible`。只改仓外探针该一条断言，把「是否命中」改为 state/health/group 判据；重建后 `w5r21m_800b` 与 `w5r21m_1280` 均 30/0。未改主仓任何产品/测试/数据。

## 4. 已做 / 边界 / 最终判定

- **已做**：读 `docs/FIDELITY_GATES.md` 全文、`WORLD5_SCOPE.md` 全文（含首通与 §8.11/§8.12）、`W5_M3_R124.md` 全文及 R105..R123 逐轮标题/修法/结论、`INDEPENDENT_W5_M3_REVIEW1..20_{MECH,DATA,VISUAL}_R141.md` 各轮结论/FAIL 摘要及 R20 重点全文；仓内/常用 work 未定位题述合并文件 `W5_M3_R105-R124.md`，本席读逐轮原文，不伪称读过该合并文件。逐行读源 AttachShield/DetachShield/ReanimShowPrefix/AssignRenderGroupToPrefix；审 R124 diff 与全非Dev调用点；fresh 官方六跑、build、Core、两静态门禁、diffcheck；独立 scratch 双窗 30/0（含新角度动态 group/有序层/像素/幂等）。
- **未做/不冒称 PASS**：未实跑 validate-data / selftest / golden / capability check（由制作/其它席覆盖）；未自然打完整 20 波/奖励/存档；未跑 HD/全屏/1366 第三窗；未作实声听感/录波、音量限流长跑。W5 finished-adventure replay 与磁力×Z22 Ladder 按 §8.11/§8.12 deferred，未修、未计 PASS/FAIL。
- **最终判定：PASS — W5-M3 第二十一轮机制 / 音频席（HEAD `5a9c6eb`，首通范围）：新 FAIL = 0。** R124 在真实破盾/真实放梯及新增的 chilled ordered-inline 活跃路径均回 group0、像素0差；R123 持梯仍正确，R121/R122/R123 回归与音频/RNG边界无新增问题。
