# R141 Release 发布包记录（2026-12-24）

- 源码 HEAD：`a0b63a0db30435095492f218006c77a3058f02f2`（`test(r141): R175...`，release 前工作树 clean）。
- 构建：`scripts/export.ps1 -Configuration Release -OutputDir build/release-r141-export -Verify`，Godot 4.8 stable mono / .NET 10，Windows x64。
- 发布目录：`D:\all\项目\PVZGodotZP\release\PVZGodotZP-LevelScene-r141`（ignored，未提交）。
- 同日 zip：`D:\all\项目\PVZGodotZP\release\PVZGodotZP-LevelScene-20261224-r141.zip`（顶层目录 `PVZGodotZP-LevelScene-r141/`）。

## 包/zip 大小与哈希

| 对象 | 大小 (bytes) | SHA-256 |
|---|---:|---|
| `PVZGodotZP-LevelScene-20261224-r141.zip` | 322,880,886 | `176a1c46dd93992c60645da5faeba901b0b6ff7a0e5d878102fd37490fd14235` |
| 发布目录（6223 文件） | 484,499,787 | 目录无单一 hash；逐文件见包内 `SHA256SUMS.txt` |
| 包内 `SHA256SUMS.txt`（6222 行，835,295 B） | 835,295 | `9a3b7f199f1c39c2faa92e388500472879a77f965e288e301d1aa41da40ce11d` |
| `README.txt` | 5,365 | `506cbf71caafc20c5fadc8ca42023cf085dcfff24772998b400d565987209f3e` |

## 运行时文件（fresh Release export，与 staging 逐 hash 一致）

| 文件 | 大小 (bytes) | SHA-256 |
|---|---:|---|
| `PVZGodotZP.exe` | 104,656,896 | `0ffa1e8918448a1e578d3af414dedc597d91f0a5ac0281aba9f391839e80ba52` |
| `PVZGodotZP.pck` | 2,236,636 | `a04fb89868211775ae4445d60b3589298f31e8533677c5b6fa0d8b7ff713ab7a` |
| `data_PVZGodotZP_windows_x86_64/PVZGodotZP.dll` | 11,698,688 | `503d2e82b4f23417a5c9ff3d840fe0c32a6fa026e9116d679500653f07094118` |
| `data_PVZGodotZP_windows_x86_64/PVZGodotZP.Core.dll` | 3,183,104 | `09e61044063553aa3a30175f6259a9268db90f5b32a51238b41b28333f38bed7` |
| `data_PVZGodotZP_windows_x86_64/GodotSharp.dll` | 6,158,336 | `ba7312b7b365cf94c90637726985ea275b6fc1cb3826273bf941efc85c96baaa` |
| `PVZGodotZP.console.exe`（沿用 r140 的通用 wrapper，hash 与现有 build console 相同） | 54,473 | `eb92fb464607d53b3054b1031640c297dfb7b732f1429fe435e2d0ca5f0056a0` |

- `data_PVZGodotZP_windows_x86_64/` 共 **194 文件 / 106,055,017 B**；与 staging fresh export：mismatched=0、stageOnly=0。
- `PVZGodotZP.exe`/`PVZGodotZP.pck` target 与 staging SHA-256 相等（见上）。
- Release 导出只生成 exe/pck/data；`PVZGodotZP.console.exe` 是 r140 同布局保留的通用 console wrapper（`PVZGodotZP.console.exe --headless --quit-after 60` exit0，日志显示从本包 assets root 启动）。
- 原始导出日志 `work/r141-release-export.log`：`EXPORT OK (Release) -> ...build\release-r141-export`、`smoke test : exit 0 (PVZGodotZP.exe)`。

## 包内文件清单（顶层）

- 运行时：`PVZGodotZP.exe`, `PVZGodotZP.pck`, `PVZGodotZP.console.exe`, `data_PVZGodotZP_windows_x86_64/`（194 文件）。
- 资产：`assets/startup_slice/` **4371** 文件；`assets/hd_texture_pack/` **1495** 文件；`assets_local/generated/widescreen_16x9/` **20** 文件。
- 其他既有 r140 文件全部保留：`docs/ZAMBONI_R143.md`、`SavePresets/`（26）、`screenshots/`（102）、`test-profiles/`（1）、`videos/`（2）、`Play-PVZ*.bat`（4）、`LICENSE`、`THIRD_PARTY_NOTICES.md`。
- 新写：`README.txt`（r141 简明版，5365 B）、`SHA256SUMS.txt`（6222 行，每行 `<sha256>  <相对路径>`，覆盖除自身外全部文件）。
- **完整逐文件清单 + 哈希 = 包内 `SHA256SUMS.txt`**；发布目录总计 **6223 文件 / 484,499,787 B（462.06 MiB）**。

## 资产合并/对比（r140 → r141 当前仓库）

- 合并策略：先以 r140 发布目录为基保留全部旧文件；再用当前仓库 `assets_local/generated/startup_slice` 覆盖映射到 `assets/startup_slice`、`hd_texture_pack` 映射到 `assets/hd_texture_pack`、`widescreen_16x9` 映射到 `assets_local/generated/widescreen_16x9`。
- `assets/startup_slice`：r140 **4185** → r141 **4371**；r140 的 4185 个旧文件 **missing=0**、仅 `manifest.json` 1 个文件内容更新（其余逐 hash 一致）；当前仓库覆盖/新增了 W4 所需全部素材：Rake（json/贴图）、ZombieYetiHead、Zombie_catapult_pole_damage、Digger/Pumpkin/Pogo/Balloon 部件、Rain_splash/Rain_circle、fog/pool night 背景、Taco、全部 W4 音频/字体等。最终 `assets/startup_slice` 4371 文件逐个 SHA-256 == 当前 repo 对应目录（bad=0）。
- `assets/hd_texture_pack`：1495 文件，逐个 SHA-256 == repo（bad=0）；与 r140 文件集合/哈希相同。
- `assets_local/generated/widescreen_16x9`：20 文件，逐个 SHA-256 == repo（bad=0）；与 r140 相同。
- 注：MowerCloud 等粒子数据在 pck 内的 `src/Data/GameData/particles.json`，不是额外外部文件；本包无需额外 MowerCloud 贴图。
- r140 对照日志：`work/r141-release-compare.log`；最终相等性日志：`work/r141-release-verify-assets.log`。

## 验证（导出前/同 HEAD 与最终包）

| 检查 | 结果 | 日志 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | **0 errors**（109 个 warning 为存量） | `work/r141-release-build-preexport.log` |
| Core 全量 | **1881 passed / 0 failed / 0 skipped** | `work/r141-release-core.log` |
| golden | **GOLDEN SAVE SUMMARY pass=30 fail=0**，exit0 | `work/r141-release-golden.log` |
| `scripts/export.ps1 -Configuration Release -OutputDir build/release-r141-export -Verify` | exit0；EXPORT OK；smoke exit0 | `work/r141-release-export.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 ... cards=50 crossIssues=0` | `work/r141-release-validate.log` |
| CoordinateGate / LevelIdGate | PASS **196** files / PASS **177** files | `work/r141-release-coordinate-gate.log`, `work/r141-release-levelid-gate.log` |
| 1-1 selftest（源码构建，隔离 APPDATA） | **passes=239 failures=0** | `work/r141-release-selftest.log` |
| 发布包内 `PVZGodotZP.exe --headless --quit-after 60` | exit0（Release GUI exe 无 stdout） | `work/r141-release-packaged-smoke.log` |
| 发布包内 `PVZGodotZP.console.exe` 1-1 selftest | **passes=239 failures=0**；assets root 为发布包 `assets/startup_slice` | `work/r141-release-packaged-selftest-console.log` |
| 发布包 zip 解压验证 | 解压到 `build/r141-release-zipcheck/PVZGodotZP-LevelScene-r141`：**6223 文件 / 484,499,787 B**；manifest 6222 行，**badHash=0 missing=0**；zip 顶层唯一目录正确 | `work/r141-release-zipcheck.log` |

- 解压验证后包内 exe/pck/dll/manifest 均在；zip 里的每个文件 SHA-256 与发布目录包内 manifest 一致。
- 发布目录虽被 `.gitignore` 忽略，未提交；`docs/R141_RELEASE.md` 为本次新增记录（可提交 docs）。

## 包内 README 要点

- 源码 a0b63a0；W4 4-1..4-10 严格还原；可路由 1-1..4-10（40/50）；5-1..5-10 仍 legacy/v2 待迁移、不可玩。
- 4-10 双窗真窗 R175 37/0：自然 20 波（waveTicks 200..13109、首波bt200、末波bt13109），真实传送带33条/真 TryPlant 28株/真桥击杀127只；最后僵尸掉 FINAL_SEED_PACKET→真鼠标点击→600 tick→Phase.Won；Award CABBAGE_PULT（Cabbage-pult 新植物页，不是银向日葵/Taco）；Level40→41，解锁 CABBAGE_PULT，AdventureFinished=false。
- Continue 真点击只请求 5-1；实际新 LevelScene 是 rebuild-in-progress（`_notMigrated=true`, `runtime=null`，5-1 schemaVersion2 legacy）——README 明确写 5-1 不可玩。
- ZOMBIES_WON 11000ms 真败局 cutscene 关键时序与 Stormy FLASH3 也验证（详见 `docs/W4_LEVEL410_R141.md` §11、R175 双层场景）。
- 未证/未完成：5-1..5-10、5-10 银向日葵/AdventureFinished、[O] 原版二进制、雨逐像素、midlevel Stormy/rain、成就持久化（仅 runtime flag）、time-stop、全部历史探针全集；README 已诚实列出。
