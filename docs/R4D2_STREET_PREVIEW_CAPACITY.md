# R4-D2 — 1-10 / 3-10 街道预览容量 18（round9 数据修复）

> 来源：`docs/INDEPENDENT_REVIEW4_DATA_R141.md` §R4-D2（FAIL：1-10 应 15 实 8；3-10 应 16 实 10；2-10 正对照 17 正确）。
> 基准：[S] PvZ-Portable d8be0dc `src/Lawn/CutScene.cpp` 560-569、`src/LawnApp.cpp` 2112-2115 / 2125-2134 / 2147-2153。

## 根因

`LevelStreetZombiesDefinition.Capacity` 缺省 10。`intro.streetZombies.capacity` 必须由数据显式写；原版容量不是统一 10：

- `CutScene.cpp 561`：默认 **10**。
- `562-565`：`IsLittleTroubleLevel()` → **15**；冒险 level 25（3-5）已写 15。
- `566-569`：`(IsStormyNightLevel() && IsAdventureMode()) || IsMiniBossLevel()` → **18**。
- `LawnApp.cpp 2147-2153`：`IsMiniBossLevel() = IsAdventureMode() && (mLevel == 10 || 20 || 30)`。
- `LawnApp.cpp 2125-2134`：stormy night = adventure level 40（4-10，已写 18）。

1-10（index 10）与 3-10（index 30）此前漏写 `capacity`；2-10（18）与 4-10（18）、3-5（15）是对照。

## 改动

- `src/Data/Levels/1-10.json:437`：`intro.streetZombies` 增加 `"capacity": 18`。
- `src/Data/Levels/3-10.json:569`：`intro.streetZombies` 增加 `"capacity": 18`。
- 仅数据；无 production level-id 分支。
- 新增 `tests/PVZGodotZP.Core.Tests/StreetPreviewCapacityR141Tests.cs`：
  - 全 40 路由关容量 oracle：默认 10；index 25 = 15；index 10/20/30/40 = 18；2-5 无街道预览（唯一无 street 的路由关）。39 个有街景的关全部匹配。
  - 1-10/3-10/4-10/3-5 source snapshot（seed 20261213）：1-10 count 15 → `Z_01x6,Z_02x5,Z_05x2,Z_03x2`（total 129）；3-10 count 16 → `Z_13x1,Z_01x7,Z_02x3,Z_03x2,Z_11x1,Z_12x1,Z_15x1`（total 199，含 forced Ducky 1）；4-10 18/122；3-5 14/160。
  - 2-10 夜间 MiniBoss 正对照：capacity 18、count 17（Core 私流 compose 为 104 候选；runtime 实际 post-grave 表为 115，二者 count 都 17）。
- 更新受容量影响的旧期望（按 [S] 重算，不删断言）：
  - `tests/.../PoolStreetPreviewR129Tests.cs`：3-10 快照 10→16 / new mix；3-10 capacity 期望 18；1-10 legacy snapshot `count 8→17`（seed 20261216；Z_01x8,Z_02x4,Z_05x2,Z_03x3）并断言 capacity 18、无 Z_11。
  - `tests/.../NightStreetPreviewR65Tests.cs`：`DayStreetPreviews_FollowSourcePreviewCapacity`，1-10 期望 18；其余日关 10。
  - `tests/.../PreviewRngR45Tests.cs`：1-10 seed 20261216 新 17 预览的 ActorIds / 首末 slot / RNG token（`1790231492`）；循环 count 上界改为 `preview.Capacity`。
  - `src/Dev/R129PoolPreviewProbe.cs`：`ExpectedPoolMix` 按 r144 Ducky + r132 3-5 cap15 + 本 R4-D2 3-10 cap18 重算（3-10=16），补 `Z_11` 的 VisualSpecs（keyTrack `Zombie_duckytube`），1-10 legacy 期望 15 只，implemented reanim 数动态化（不再写死 14）。
- `src/Dev/PreviewRngR45Probe.cs`：1-10 新 capacity 导致 7-seed 总预览 607→**661**、base/final ZIndex bucket 敏感样本 113→**123**（无其它 diff）；重跑 headless `checks=80 failures=0`。
- `docs/LEVEL_FORMAT.md` capacity 行补充完整 source 规则（默认10 / 3-5=15 / 1-10,2-10,3-10,4-10=18）与 R4-D2 记录。
- 能力报告无字段变化（仅数据容量/期望），未改 `docs/CURRENT_CAPABILITIES.*`。

## 验证（本轮，均未 commit）

| 项目 | 结果 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | exit 0；0 warning / 0 error | `work/r9-capacity-build.log` |
| Core 全量 | **1846 passed / 0 failed**（最终 worktree，含并发其它代理新增测试；仅本席改动时点 1840/0；新增容量测试 3 例通过） | `work/r9-capacity-core.log` |
| `--validate-data` | exit 0；LEVELS OK levels=50 … crossIssues=0 | `work/r9-capacity-validate-data.log` |
| CoordinateGate | PASS 187 files，exit 0 | `work/r9-capacity-coordinate.log` |
| LevelIdGate | PASS 168 files，exit 0 | `work/r9-capacity-levelid.log` |
| 1-1 selftest（headless，隔离 APPDATA） | `LEVEL SELFTEST done passes=239 failures=0`，exit 0 | `work/r9-capacity-selftest.log` |
| `PreviewRngR45Probe` headless（1-1..1-10 ×7 seeds） | checks=80 failures=0，exit 0；previews=661 | `work/r9-capacity-previewrng45.log` |
| 全 40 路由关真窗预览 800×600（40 进程） | 40 exit 0；2-5 无街景；其余 39 关容量/公式/mix 全对，**issues=0** | `D:\all\项目\DSH工作区\runs\r9cap_*_43\run.log`；summary `work/r9cap-prev-summary-43.txt`；`work/r9cap-preview-run-43.log` |
| 全 40 路由关真窗预览 1280×720 wide（40 进程） | 40 exit 0；同 800×600 结果，**issues=0** | `D:\all\项目\DSH工作区\runs\r9capw_*_169\run.log`；summary `work/r9cap-prev-summary-169.txt`；`work/r9cap-preview-run-169.log` |

复核脚本：`D:\all\项目\DSH工作区\work\r9-capacity-audit.mjs`（从 run.log 的 layout `candidateCounts` 独立按 CutScene 583-585 + StageHasPool Ducky 重算 count/mix，并检查容量与 pool col0）。

### 关键新鲜双窗行

- 1-10 800×600：`actors=15 types=[Z_01x6(c=49),Z_02x5(c=41),Z_05x2(c=18),Z_03x2(c=21)]`（META exit=0 level=1-10 res=800x600）。
- 1-10 1280×720：同上 15；META exit=0 level=1-10 res=1280x720 wide=True。
- 3-10 800×600：`actors=16 types=[Z_13x1(c=17),Z_01x7(c=84),Z_02x3(c=36),Z_03x2(c=29),Z_11x1(c=0),Z_12x1(c=22),Z_14x0(c=0),Z_15x1(c=11)]`（exit=0）。
- 3-10 1280×720：同上 16；exit=0。
- 对照：2-10 两窗均 17；4-10 两窗均 18；3-5 两窗均 14；4-1 等其余关无回归（审计脚本全 40 关 issues=0）。

## 未证 / 残留

- [O] 1.0.0.1051 exe 的 capacity 分支未逐字反编译（沿用 [S]；review 同样以 [S] 判）。
- `R129PoolPreviewProbe` 旧期望已更新；Round11 修 R5-P3（3-5/3-10 conveyor 无 chooser、3-5 daveShift 捕获点、jitter offset、3-4 Z_05 右缘杆尖容差）后真窗重跑 **双窗 404/0 exit0**（见 docs/ROUND11_PROBE_FIXES_R141.md）。
- 本轮没有重跑其余旧 R-probe/golden；Core/validate/gates/selftest + 双窗 80 次覆盖了 R4-D2 所需范围。
