# R142 Release 发布包记录（2026-12-25）

- 源码 HEAD：`7253ad940d057b0b4737f15662f53f5dbaaf116f`（生产代码最后 `023ae3a`；R139 5-10 Boss 可见性修后）。
- 构建：`scripts/export.ps1 -Configuration Release -OutputDir build/release-r142-export -Verify`，Godot 4.8 stable mono / .NET 10，Windows x64。
- 发布目录：`D:\all\项目\PVZGodotZP\release\PVZGodotZP-LevelScene-r142`（ignored，未提交）。
- 同日 zip：`D:\all\项目\PVZGodotZP\release\PVZGodotZP-LevelScene-20261225-r142.zip`（顶层目录 `PVZGodotZP-LevelScene-r142/`）；**330,150,374 B，SHA-256 `b5ec0a745d14c9c7075e58f37fbde7df9eed92d79d05934f9b655805090d7071`**。

## 发布重点

- 冒险模式 1-1..5-10 共 50 关全部 schemaVersion3、capabilities.levelScene=true、可路由；5-10 后可回 1-1。
- W5 完整主线：5-1、5-2 既有；5-3 KERNEL_PULT/LADDER；5-4 COFFEE_BEAN + WATERING CAN 奖励；5-5 Bungee Blitz 传送带；5-6 GARLIC + CATAPULT；5-7 UMBRELLA_LEAF；5-8 GARGANTUAR + IMP + MARIGOLD；5-9 MELON_PULT + final note；5-10 Zomboss Z_26 + 银向日葵 + AdventureFinished。
- 用户反馈的选卡警告弹窗原版 LawnDialog 皮肤/尺寸、Bungee 预览层序已在主线内。
- 最终验收中修掉：5-10 Award NEXT 空目标（→持久化 1-1）；5-10 Boss Z_26 实际不可见（→R139 重设 reanim offset）。

## 验收数字（导出前/同 HEAD）

- build 0 errors；Core 全量 2027 passed / 0 failed / 0 skipped。
- `--validate-data`：levels=50 actors=82 zombies=33 projectiles=13 crossIssues=0。
- golden 30/0；selftest 239/0；CoordinateGate 214 files PASS；LevelIdGate 194 files PASS。
- R138FinalWalkthrough：1-1→5-10→1-1 全链 50 关 103/0；每关真实 route → Intro/选卡 → Battle → WinLevel 奖励入口 → 自动持久化 → 解锁/NEXT。普通关用真实 WinLevel 结算入口，不是自然清波。
- R138BossPlay：5-10 真实传送带取卡、真实 Cabbage 弹道 −40 HP；探针置 40HP 后下一发真实弹道触发 BossDefeated → Won → 银向日葵 → Persist → NEXT 1-1；5/0。
- 最终独立验收：机制 PASS、数据 PASS；视觉 F-VIS-01（Boss 不可见）R139 修后独立 800×600 / 1280×720 follow-up 8/0 CLOSED；无新阻断。

## 运行时文件（fresh Release export，与 staging 逐 hash 一致）

| 文件 | 大小 (bytes) | SHA-256 |
| --- | ---: | --- |
| `PVZGodotZP.exe` | 104,656,896 | `0ffa1e8918448a1e578d3af414dedc597d91f0a5ac0281aba9f391839e80ba52` |
| `PVZGodotZP.pck` | 2,372,500 | `24747c39cf3a20bb058a476097891e8748d7cfdbfea15f32d412fd21fe0a97b3` |
| `data_PVZGodotZP_windows_x86_64/PVZGodotZP.dll` | 12,575,232 | `801f6a84268775c9729c1196e5541fe7697a096031cbd4aed07417579db511e2` |
| `data_PVZGodotZP_windows_x86_64/PVZGodotZP.Core.dll` | 3,398,144 | `8f230e4cb903d274bba92b8cc687db736e90443279be170a9fe53652734d1550` |
| `PVZGodotZP.console.exe`（沿用 r141 通用 wrapper） | 54,473 | `eb92fb464607d53b3054b1031640c297dfb7b732f1429fe435e2d0ca5f0056a0` |

- 导出日志：`work\r142-release-export.log`：EXPORT OK (Release) / headless smoke exit0。
- `PVZGodotZP.pck` 从 r141 的 2,236,636 增至 2,372,500 B；运行时 DLL 重新 Release 构建。
- 外部素材：`assets/startup_slice` 4440 文件、`assets/hd_texture_pack` 1495、`assets_local/generated/widescreen_16x9` 20，逐文件 SHA-256 == 当前仓库（missing=0 bad=0）。
- 发布目录沿用 r141 全部旧辅助文件（docs、SavePresets、screenshots、test-profiles、videos、Play-PVZ*.bat、LICENSE、THIRD_PARTY_NOTICES、console wrapper）。新增 `docs/R142_RELEASE.md`，README.txt 重写。
- `SHA256SUMS.txt`：6292 行 / 843,998 B，除自身外本目录全部文件。发布目录最终 **6293 文件 / 493,079,429 B**。
- zip 解压复核（`build/r142-release-zipcheck`）：6293 文件 / 493,079,429 B；manifest 6292 行 badHash=0 missing=0；zip 顶层唯一目录 `PVZGodotZP-LevelScene-r142/`。
- 封装后运行：主 exe `--headless --quit-after 60` 隔离 APPDATA exit0；console wrapper 在隔离 APPDATA 下 1-1 selftest **239/0 exit0**。未隔离已有用户设置时 selftest 为 237/2（两条 sun-click/snapshot 断言，源构建同值；属隔离设置差异，不是导出产物特有）。

## 已知未完成 / 未证（不阻断本次主线验收）

- 未做无辅助自然逐关清完 50 关；未从 40000 满血自然打完整场 Boss 战。
- Boss 全技能自然命中、专属 Boss 音乐/血条/head 动画/特效、部分未接粒子与 Foley、部分视觉 polish、W5 通关后 replay 仍为已知延期债务。
- 全部历史 polish debts 保留在 Timeline 中（w5-m3-polish-debt ... w5-m10-polish-debt / w5-replay-deferred）。
