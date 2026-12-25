# R143 Release 发布包记录（2026-12-25）

- 源码 HEAD：`6c5431f2c3d4c47fea9e41a247eeedcea7562357`（R142b，紧接 R140/141 bugfix 与 R142/142b UI HD）
- 构建：`scripts/export.ps1 -Configuration Release -OutputDir build/release-r143-export -Verify`，Godot 4.8 stable mono / .NET 10，Windows x64。
- 发布目录：`release/PVZGodotZP-LevelScene-r143`（**6298 文件 / 493,232,266 B**）；zip：`release/PVZGodotZP-LevelScene-20261225-r143.zip`（**330,216,980 B，SHA-256 `78531e8d5d4337ad11fcdcd141aeff3edbd07366b1feb811b236cc13b61ff5f1`**）。
- 该包是 r142 验收包的更新版，包含之后的四个用户反馈修复、3-10 行权重修正、卡包/商店 HD 优化。

## R143 相对 R142 的改动

- 冰车 Zamboni：低血/爆胎死亡烟雾在 `PrepareForRemoval`（`_limbParticles` early-return 之前）+ `AshDeath` 离树 `QueueFree` 并清 ref；`R140ZamboniSmokeProbe` 5/0。
- 商店中文弹窗：删除 `StoreScreenOverlay.LoadStrings` 的中文 6 键英文硬覆盖，改用 `store_strings.json` 的 zh；`R140StoreZhProbe` 8/0。
- 16:9 迷雾：`DrawFog` 宽屏右边界安全余量 +1px；`R141FogWideProbe` 3/0（4-2 真实 intro→chooser→battle 逐帧 maxMargin -3.55px）。
- 3-10 同排行偏置：`WaveRowPicker.SmoothWeight` 按源 `PvzpCommon.cpp:180-195` 重写。2048-seed 575,897 spawn 统计：相邻同排 13.265%→1.285%，同波三连 84.72%→1.03%；Core 3,087 状态 bit-exact 0 mismatch；golden 1-10 行为 hash 更新、golden30/0。
- 种子包高清：`RuntimeSeedPacketRenderer` 1x 底图使用 `SeedPacket_Larger.png` 100x140 2x 图 + alpha 加权 2×2 box mip（50x70/25x35）；chooser/bank/conveyor/store 共用路径。`R142HdSeedProbe` 800/1280 各 4/0。
- 商店 HD：`StoreScreenOverlay` 的 Store 背景/车体/按钮/价格/PacketUpgrade 优先使用 `hd_texture_pack` 镜像（与全局 HdTextures 开关无关），中文 Sign 仍用本地化中文。`R140StoreZhProbe` 800/1280 各 8/0。
- Tradeoff：所有种子包统一绿底后 Imitater 灰底/升级紫底不再显示（插画、费用、装备状态数值仍保留）；如需保留特殊底可后续加回。
- 详细报告：`docs/W5_BUGFIX_R140.md`、`docs/W5_BUGFIX_R141.md`、`docs/W5_HDSEED_R142.md`。

## 验证（同 HEAD / 导出前）

- build 0 errors；Core 2028/0；validate exit0；golden 30/0；selftest 239/0。
- R140ZamboniSmokeProbe 5/0；R140StoreZhProbe 800/1280 各 8/0；R142HdSeedProbe 各 4/0；R141FogWideProbe 3/0。
- `scripts/export.ps1 -Configuration Release ... -Verify` 返回 EXPORT OK，headless smoke exit0。

## 运行时文件（fresh Release export）

| 文件 | 大小 (bytes) | SHA-256 |
| --- | ---: | --- |
| `PVZGodotZP.exe` | 104,656,896 | `0ffa1e8918448a1e578d3af414dedc597d91f0a5ac0281aba9f391839e80ba52` |
| `PVZGodotZP.pck` | 2,377,136 | `ea0c7a1d25e53f2b3e37c42c8c4f910478d67fcf32cf8dd10cb396915fa71400` |
| `data_PVZGodotZP_windows_x86_64/PVZGodotZP.dll` | 12,637,184 | `6ca1f56a547ae9300ae24e15b3469d3cd0003e19fe5a8d996230dfb80efe7b8f` |
| `data_PVZGodotZP_windows_x86_64/PVZGodotZP.Core.dll` | 3,398,144 | `64c362ae85e718b28e432a5bf796594ced1389924c1288f69da8141c410d753a` |
| `PVZGodotZP.console.exe`（沿用 r141 wrapper） | 54,473 | `eb92fb464607d53b3054b1031640c297dfb7b732f1429fe435e2d0ca5f0056a0` |

- 外部素材目录来自当前仓库：`assets/startup_slice` 4440 文件、`assets/hd_texture_pack` 1495、`assets_local/generated/widescreen_16x9` 20。
- staging 由 r142 全量底子 + 新 Release 运行时/素材覆盖；SHA256SUMS.txt **6297 行**，除自身外全部文件。
- zip 解压复核（`build/r143-release-zipcheck`）：6298 文件 / 493,232,266 B；manifest 6297 行，badHash=0 missing=0；zip 顶层唯一目录 `PVZGodotZP-LevelScene-r143/`。
- 包内 `PVZGodotZP.console.exe --headless --selftest`（隔离 APPDATA）：**239/0，exit0**。

## 已知未完成 / 未证（继承 r142）

- 未做无辅助自然逐关清完 50 关；未从 40000 满血自然打完整场 Boss 战。
- Boss 全技能自然命中、专属 Boss 音乐/血条/head 动画/特效、部分未接粒子与 Foley、部分视觉 polish、W5 通关后 replay 仍为已知延期债务。
- 3-10行修正为源式公式后，原先基于错误oracle的旧阈值测试已更新；golden 1-10行为hash更新是预期修复结果。
