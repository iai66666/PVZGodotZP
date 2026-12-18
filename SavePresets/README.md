# SavePresets · PVZGodotZP 1-1..1-10 独立存档预设（r102）

本文件夹是一套**独立**的存档预设工具：为 1-1 到 1-10 各准备一份真实的 `UserProfileStore` 花名册 JSON，并可按关卡选择启动游戏。
它不修改任何根目录/发行目录的原有 `.bat`、游戏文件或脚本；不读取、不写入真实 `user://profile.json`；十份快照互不覆盖。

两份内容是**同一套文件**（r41 打包时把整个 `SavePresets` 复制进新 release 即可）：
- 项目根：`SavePresets/`（没有 exe 时自动选 `release/` 下数值最大的 `PVZGodotZP-LevelScene-r*`，本轮是 r40）
- 本轮手动验收入口：`release/PVZGodotZP-LevelScene-r40/SavePresets/`（上一级就是 r40 的 `PVZGodotZP.exe` 与 `assets`）

> 本文件描述的是实现代理的自测与用法，不代替 lead / fresh critic 的独立验收。

## 1. 一分钟上手

1. **创建/更新十份快照**：双击 `Create-Presets.bat`（默认 `zh-Hans`）。已有快照时可重复运行；会原子更新 `profiles/` 的十份文件。英文界面用 `Create-Presets.bat -Locale en`。
   - 本包**已经附带生成好的 `profiles/`**，不先运行创建脚本也能直接启动。重跑创建脚本用于重置/切换语言。
2. **选关卡并启动**：双击 `Play-Preset.bat`，输入 `8` 或 `1-8` 回车（可输入 `1`..`10` 或 `1-1`..`1-10`）。
   - 默认 `Direct` 模式：直接用 Preset 08 的独立副本启动真实 `LevelScene` 的 1-8（直接看到 6 槽选卡）。1-5、1-10 会直接进入传送带战斗。
   - 也可用命令行：`Play-Preset.bat 8`、`Play-Preset.bat 1-10`。
3. **想走正常产品流程**（标题 → 选关 → Adventure，牌面显示 `1-N`）：运行 `Play-Preset-Adventure.bat`（或 `Play-Preset-Adventure.bat 1-8`），在标题画面点击/按 Enter/Space，等选关出现后点 Adventure。1-1 的首次新档会按原版先播 1-0 过场。
4. **校验**：双击 `Test-Presets.bat`（或 `Test-Presets.bat -Quiet`）。它只做静态校验并回读真实关卡数据，不启动游戏。
5. 看完游戏直接关闭窗口即可。再次从同一关启动时，启动器会重新从 `profiles/` 快照复制该关的 runtime 副本，所以 Preset 08 下次仍是 1-8。

## 2. 十份预设一览（全部为实际 r40 数据）

| # | 快照文件（`profiles/…`） | Profile.Name | Level | 累计 `Unlocks`（仅之前通关所得） | 可用植物数 | 卡槽流程（默认 `unlock-count`） | 铲子 |
|---:|---|---|---:|---|---:|---|---|
| 01 | preset-01-level-1-1.json | Preset 01 | 1 | （空） | 1 | 自动带 1 张：`PEASHOOTER` | 不可用（无 `SHOVEL` token） |
| 02 | preset-02-level-1-2.json | Preset 02 | 2 | `SUNFLOWER` | 2 | 自动带 2 张（以上 + SUNFLOWER） | 不可用 |
| 03 | preset-03-level-1-3.json | Preset 03 | 3 | `SUNFLOWER, CHERRY_BOMB` | 3 | 自动带 3 张（+ CHERRY_BOMB） | 不可用 |
| 04 | preset-04-level-1-4.json | Preset 04 | 4 | `SUNFLOWER, CHERRY_BOMB, WALL_NUT` | 4 | 自动带 4 张（+ WALL_NUT） | 不可用（1-4 奖励尚未到手） |
| 05 | preset-05-level-1-5.json | Preset 05 | 5 | `SUNFLOWER, CHERRY_BOMB, WALL_NUT, SHOVEL` | 4 | **传送带**（`conveyor`；`wallnut_bowling` 保龄球，无选卡） | 可用（1-5 `shovelAccess=always`） |
| 06 | preset-06-level-1-6.json | Preset 06 | 6 | `SUNFLOWER, CHERRY_BOMB, WALL_NUT, SHOVEL, POTATO_MINE` | 5 | 自动带 5 张（+ POTATO_MINE） | 可用（凭 1-4 的 `SHOVEL`） |
| 07 | preset-07-level-1-7.json | Preset 07 | 7 | `SUNFLOWER, CHERRY_BOMB, WALL_NUT, SHOVEL, POTATO_MINE, SNOW_PEA` | 6 | 自动带 6 张（+ SNOW_PEA） | 可用 |
| 08 | preset-08-level-1-8.json | Preset 08 | 8 | `SUNFLOWER, CHERRY_BOMB, WALL_NUT, SHOVEL, POTATO_MINE, SNOW_PEA, CHOMPER` | 7 | **选卡 7 选 6**（池 7、required=6、容量 6） | 可用 |
| 09 | preset-09-level-1-9.json | Preset 09 | 9 | `SUNFLOWER, CHERRY_BOMB, WALL_NUT, SHOVEL, POTATO_MINE, SNOW_PEA, CHOMPER, REPEATER` | 8 | **选卡 8 选 6**（池 8、required=6、容量 6） | 可用 |
| 10 | preset-10-level-1-10.json | Preset 10 | 10 | 同 Preset 09（1-9 无植物奖励，累计 8 项） | 8 | **传送带**（`conveyor`；无选卡） | 可用 |

十份档案除 `Name` / `Level` / `Unlocks` 外都相同：`Version=1, Current="Preset NN", NextProfileId=2, NextUseSeq=2, Profiles=[{Language=zh-Hans, AdventureFinished=false, Purchases=0, Id=1, UseSeq=1}]`。
没有任何一份包含 `MidlevelResume`（都是关卡开始前的干净进度）。

### 2.1 每关的真实奖励与累计规则

`src/Data/Levels/1-1.json .. 1-10.json` 的 `reward`，按 `LevelRewardDefinition.GetUnlockIds()`（`LevelScene.PersistLevelCompletion` 写档实际调用的同一函数）：

| 通关关卡 | 写入 `Unlocks` 的 token | 来源 |
|---|---|---|
| 1-1 | `SUNFLOWER` | reward.kind=seed，seedId/seeds |
| 1-2 | `CHERRY_BOMB` | seed |
| 1-3 | `WALL_NUT` | seed |
| 1-4 | `SHOVEL` | reward.kind=shovel / unlockIds=[SHOVEL]（隐式再写 SHOVEL，去重） |
| 1-5 | `POTATO_MINE` | seed |
| 1-6 | `SNOW_PEA` | seed |
| 1-7 | `CHOMPER` | seed |
| 1-8 | `REPEATER` | seed |
| 1-9 | （无） | reward.kind=note，seeds=[]，unlockIds 缺省 |
| 1-10 | `PUFF_SHROOM` | seed（不属于 1-10 预设，只有通关 1-10 后才得到） |

因此 Preset N 的 `Unlocks` = 通关 1-1..1-(N-1) 依次追加的结果；**不包含目标关自己的奖励**，也不含商店植物、后续章或模式 token。

### 2.2 为什么 Level=N 而不是 N-1

- `UserProfile.Level` 是‘下一关’的冒险序号（1..50）；`SelectorMenuScreen` 把 `profile.Level` 显示成 `(Level-1)/10+1` 章、`(Level-1)%10+1` 关，并在点 Adventure 时 `RequestBattle("1-N")`。
- `LevelScene.PersistLevelCompletion` 在通关时把 `profile.Level` 设为下一关的 `Index`（1-1 胜利→2），同时追加该关奖励。所以‘停在 1-5 开始前’的真实存档是 Level=5、Unlocks=1-1..1-4 的累计。
- 与本地 1.0.0.1051 原版对照：`PlayerInfo.mLevel` 是下一关；`LawnApp::UpdatePlayerProfileForFinishingLevel()` 通关后 `mPlayerInfo->SetLevel(mBoard->mLevel + 1)`（终关除外）；`GetSeedsAvailable()` 按 `mLevel` 算可用种子，首轮 mLevel>7 才进入选卡，1-8 时 7 个可用、`6 + mPurchases[PACKET_UPGRADE]` 个槽。本项目保留同一语义（本项目花名册用显式 `Unlocks` token 表示已解锁植物/能力，`Purchases` 表示卡槽升级）。

### 2.3 为什么 1-8 / 1-9 是 6 槽选卡，1-5 / 1-10 是传送带

r40 项目默认策略是 `unlock-count`（不是原版的 first-time，两者不要混淆；见 `src/Data/SeedChooserPolicy.cs` 与 `source-r40-ui.md` §1.1）：
- 可用植物 = `PEASHOOTER` ∪ `Unlocks` 中存在于 `plants.json` 的植物，按 seedIndex 排序。
- 有效槽数 = `min(seedBank.capacity, 6 + Purchases)` = `min(10, 6+0)` = **6**。
- 可用数 > 有效槽数才打开选卡，`required=有效槽数`；否则自动带入全部可用植物。

| 关卡 | 可用植物（序） | 可用/槽 | 结果 |
|---|---|---:|---|
| 1-1..1-4 | 依次 PEA、+SUNFLOWER、+CHERRY_BOMB、+WALL_NUT | 1/2/3/4 ≤ 6 | 自动带全部（1..4 张） |
| 1-5 | PEA, SUNFLOWER, CHERRY_BOMB, WALL_NUT | 4（但关卡 seedBank.mode=conveyor） | 传送带，无选卡决策 |
| 1-6 | 以上 4 + POTATO_MINE（完成 1-5 所得） | 5 ≤ 6 | 自动带 5 张 |
| 1-7 | 以上 5 + SNOW_PEA（完成 1-6） | 6 ≤ 6 | 自动带 6 张（CHOMPER 要通关 1-7 才有） |
| 1-8 | 以上 6 + CHOMPER（完成 1-7） | **7 > 6** | 选卡池 7、**required=6**（`seedBank.mode=chooser`） |
| 1-9 | 以上 7 + REPEATER（完成 1-8） | **8 > 6** | 选卡池 8、**required=6**（`seedBank.mode=chooser`） |
| 1-10 | 同上 8（1-9 不发植物） | 8（但 seedBank.mode=conveyor） | 传送带，无选卡决策 |

- 1-5 的真实 JSON：`seedBank.mode=conveyor`、`isMinigame=true`、`minigameMode=wallnut_bowling`、`presentation.showShovel=true`、`presentation.shovelAccess=always`。运行时日志 `LEVEL mode board=wallnut_bowling isMinigame=True conveyor=weighted_pool`、`LEVEL mode skips seed chooser board=wallnut_bowling conveyor=True`，并出现 `LEVEL conveyor add card=...`。
- 1-10 的真实 JSON：`seedBank.mode=conveyor`，有 `conveyor` 段（`enabled/free/slotCapacity/.../pool`）；运行时 `LEVEL mode skips seed chooser board=adventure conveyor=True`；无选卡决策。
- 1-8/1-9 真实 JSON 的 `seedBank.mode=chooser`、`seedBank.chooser.required=6`；运行时 `show=True available=7/8 cap=6 required=6`，并实际打开选卡 UI：`LEVEL chooser UI open pool=7/8 required=6 ...`、`LEVEL chooser UI ready age=25 seeds=7/8 required=6`。
- `Purchases=0` 是有意为之：一旦 `Purchases≥1`，有效槽会变 7，1-8 就会变成 7 选 7 而不是 6 槽。`AdventureFinished=false` 也是真实进度：通关第一章前九关并非通关整个冒险（原版要终关才 `mFinishedAdventure++`；本项目的 `AdventureFinished` 只在整轮完成时置真）。

### 2.4 铲子 token

r40 全部 1-1..1-10 的 `presentation.showShovel` 都是 true；是否真的可用由 `ShovelPolicy.IsAvailable` = `showShovel && (shovelAccess == always || Unlocks 含 SHOVEL)` 决定：
- Preset 01..04：还没拿到 1-4 的奖励，没有 `SHOVEL` → 不可用（正确）。
- Preset 05：1-5 的 `shovelAccess=always` 且累计已含 1-4 的 `SHOVEL` → 可用。
- Preset 06..10：已含 1-4 的 `SHOVEL`，`shovelAccess` 缺省按 `unlock` → 可用。

### 2.5 Locale

`Language` 是每份 profile 的展示语言，规范值只有 `zh-Hans` 与 `en`（见 `StartupLanguage.Normalize`；任何 `zh*` 归一成 `zh-Hans`，其余成 `en`）。生成本包时默认 `zh-Hans`；`Create-Presets.bat -Locale en` 可把十份统一改成英文。`Start-SavePreset.ps1` 不传 `--locale/--startup-locale`，所以 `Language` 原样被标题/选关/关卡读取，不被会话覆盖。

## 3. 文件清单与工作原理

| 文件 | 作用 |
|---|---|
| `Create-Presets.bat` | 双击入口：调用 `Create-SavePresets.ps1`（无参数时结束后停住看输出）。 |
| `Create-SavePresets.ps1` | 生成/更新十份 roster JSON；内存中生成并严格校验全部 10 份 → 各自写同目录临时文件 → `File.Replace/Move` 原子替换。只写 `profiles/` 自己的十个文件。 |
| `PresetModel.ps1` | 唯一数据源：真实奖励表（与关卡 JSON 对齐）、`Preset NN`/文件名规则、累计 Unlocks、locale 与关卡编号解析。 |
| `Test-Presets.bat` / `Test-SavePresets.ps1` | 只读静态校验：严格 JSON、字段/类型、累计奖励、真实数据交叉核对，并复算选卡/传送带/铲子决策。 |
| `Play-Preset.bat` | 双击入口：选择关卡并启动（默认 `Direct`；参数传给 `Start-SavePreset.ps1`）。 |
| `Play-Preset-Adventure.bat` | 与上相同，但默认 `-Mode Adventure`：走标题→选关的正常产品流程。 |
| `Start-SavePreset.ps1` | 选关、复制快照到 runtime 工作副本、设置隔离环境、启动 `PVZGodotZP.exe`。 |
| `profiles/preset-NN-level-1-N.json` | 十份独立的标准快照（只读源；启动/游玩不写它们）。 |
| `runtime/`（首次启动时创建） | 每关一个 `preset-NN-level-1-N.active.json` 工作副本，游戏实际通过 `PVZ_PROFILE_PATH` 读写它。 |

### 3.1 隔离与不覆盖（重点）

- 每关有**自己的**快照文件与**自己的** runtime 文件：`runtime/preset-08-level-1-8.active.json`、`runtime/preset-09-level-1-9.active.json`……彼此不同；启动前用 `Copy-FileAtomically` 从对应快照重新覆盖**该关自己的** runtime 文件。
- 启动器只为自己的子进程设置 `PVZ_PROFILE_PATH=<该关 runtime 绝对路径>` 与 `PVZ_STARTUP_ASSET_ROOT=<游戏目录>\assets\startup_slice`，启动后/退出前恢复调用者环境。`UserProfileStore.ProfilePath` 读 `PVZ_PROFILE_PATH` 覆盖默认 `user://profile.json`，因此整个 Title/Selector/LevelScene 的读写都落在工作副本。
- 启动器**不传** `--startup-new-profile`，**不传** `--locale`，也从不读写 `%APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json`。
- 游戏通关/中途保存/自动保存只会改写该关 runtime 副本；`profiles/` 里的十份原始快照在全部真实启动后逐字节不变（见 §5 的 SHA 核对）。下一次启动同一关时再次从快照复制，所以之前玩到哪不影响下一次选择。
- 不要同时启动两份**同一关**的预设：它们会共用同一个 runtime 文件；不同关的 runtime 文件不同，可独立使用。

### 3.2 三种 Mode

| Mode | 传参（在 `--` 之后） | 说明 |
|---|---|---|
| `Direct`（默认） | `--scene=res://src/Scenes/LevelScene.tscn --resolution 800x600 --level=1-N` | 直接进真实 LevelScene。它照常读取 `PVZ_PROFILE_PATH` 的存档做选卡/铲子/传送带决策；适合一键验收单关。不播 1-0 标题过场。 |
| `Adventure` | `--scene=res://src/Scenes/TitleScene.tscn --resolution 800x600` | 正常入口：标题点击 → MainMenu/Selector（读 `profile.Level` 显示 `1-N`）→ Adventure → `RequestBattle(1-N)`。需自己点击/回车。 |
| `AdventureAuto` | 同上 + `--startup-auto-click=0.3 --startup-auto-adventure --startup-auto-adventure-delay=0.3` | 验收用：自动走完 Title→Selector→Adventure 正常流程。 |

`-ScreenshotPath/-ScreenshotDelayFrames` 只在 `Direct` 可用：它把游戏自身的 `--screenshot=… --screenshot-delay-frames=N` 交给 LevelScene，到帧后截图并退出。`Adventure*` 从 TitleScene 进入，Title 的 MenuCapture 也会消费 `--screenshot` 并在标题截图后退出，所以启动器对非 Direct 组合会直接报错，避免误以为到达关卡。

## 4. 命令行用法

```bat
:: 创建/更新（默认 zh-Hans；en 会同时改十份 profile 的 Language）
Create-Presets.bat -Locale zh-Hans
Create-Presets.bat -Locale en -Quiet

:: 选择启动
Play-Preset.bat                       :: 交互菜单，输入 8 或 1-8
Play-Preset.bat 8                     :: Direct 直进 1-8（等同 1-8）
Play-Preset.bat 1-10                  :: Direct 直进 1-10（传送带）
Play-Preset-Adventure.bat 1-8         :: 正常标题→选关→Adventure 流程
Play-Preset.bat 1-8 -Mode AdventureAuto -LogPath D:\temp\adv.log   :: 自动走正常流程；关闭游戏窗口结束

:: 验收/自动化（Direct；-Wait 等游戏退出并返回退出码）
Play-Preset.bat -Level 1-8 -Mode Direct -Wait -LogPath D:\temp\d18.log -ScreenshotPath D:\temp\d18.png -ScreenshotDelayFrames 500

:: 静态校验
Test-Presets.bat
Test-Presets.bat -Quiet -ExpectedLocale zh-Hans
```

- `-GameDir <dir>`：手动指定包含 `PVZGodotZP.exe` 和 `assets/` 的目录；否则先看本文件夹上一级，再看上一级 `release/` 下数值最大的 `PVZGodotZP-LevelScene-r*`。发行包副本（`release\...\SavePresets`）直接命中上一级 exe。
- `Create-SavePresets.ps1`：`-Locale`、`-OutputDirectory`、`-Quiet`。
- `Start-SavePreset.ps1`：`-Level`、`-Mode Direct|Adventure|AdventureAuto`、`-GameDir`、`-LogPath`、`-Wait`、`-ScreenshotPath`、`-ScreenshotDelayFrames`、`-?`/`Get-Help`。
- `Test-SavePresets.ps1`：`-ProfilesDirectory`、`-LevelsDirectory`、`-ExpectedLocale`、`-Quiet`；退出码 0=通过，1=有失败。
- 所有 `.bat` 优先用 `pwsh.exe`，没有就回退系统自带的 `powershell.exe`；脚本同时兼容 PowerShell 5.1 与 7.x（含中文 UTF-8 BOM 源码）。

## 5. 本轮实测（2026-12-16，r40 release exe）

环境：Windows；`release\PVZGodotZP-LevelScene-r40\PVZGodotZP.exe`（Godot 4.8 stable mono 导出）；PowerShell 7.6.11；另用 Windows PowerShell 5.1.19041.7940 复验。原始日志/截图在项目 `work\savepresets-r41\evidence\`（不属于 SavePresets 包）：

1. **静态校验**：根 `SavePresets` 与发行 r40 `SavePresets` 的 `Test-Presets.bat` 都输出 `SUMMARY checks passed=164 failed=0 dataCrossCheck=True`（exit 0）。它从 `src/Data/Levels/1-1..1-10.json` 与 `plants.json` 回读真实数据，确认 PresetModel 奖励表与 `GetUnlockIds()` 对齐、Unlocks 顺序正确、字段/类型精确、默认决策与铲子可用性符合 §2。
2. **创建/更新**：通过发行副本 `Create-Presets.bat -Locale zh-Hans -Quiet` 重跑（十份已存在 → 走原子替换）exit 0；十份快照 SHA-256 与重跑前完全相同（幂等），无残留临时文件。PS 5.1 创建输出与 PS 7 逐字节相同；`-Locale en` 与 `-Locale zh_CN`（归一 zh-Hans）在临时输出目录也各通过 164/0。
3. **十关真实启动**（全部通过发行 r40 `SavePresets\Play-Preset.bat -Level N -Mode Direct -Wait …`；exit 0；每次 `LEVEL screenshot … result=Ok` 并正常退出）：

| 关卡 | 实测日志关键行（节选） |
|---|---|
| 1-1 | `PROFILE loaded name=Preset 01 … level=1 unlocks=0 path=…\runtime\preset-01-level-1-1.active.json id=1 profiles=1 resume=-`；`LEVEL chooser decision policy=unlock-count show=False available=1 cap=6 … required=0 … auto=[PEASHOOTER]`；`LEVEL scene level=1-1 …` |
| 1-2 | `Preset 02 … level=2 unlocks=1`；`show=False available=2 cap=6 required=0 auto=[PEASHOOTER,SUNFLOWER]` |
| 1-3 | `Preset 03 … level=3 unlocks=2`；`show=False available=3 … auto=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB]` |
| 1-4 | `Preset 04 … level=4 unlocks=3`；`show=False available=4 … auto=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT]` |
| 1-5 | `Preset 05 … level=5 unlocks=4`；`LEVEL mode board=wallnut_bowling isMinigame=True conveyor=weighted_pool free=True`；`LEVEL mode skips seed chooser board=wallnut_bowling conveyor=True`；无 chooser decision |
| 1-6 | `Preset 06 … level=6 unlocks=5`；`show=False available=5 … auto=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE]` |
| 1-7 | `Preset 07 … level=7 unlocks=6`；`show=False available=6 cap=6 … auto=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA]` |
| 1-8 | `Preset 08 … level=8 unlocks=7 path=…preset-08-level-1-8.active.json`；`show=True available=7 cap=6 required=6 … pool=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA,CHOMPER] auto=[]`；`LEVEL chooser UI open pool=7 required=6 …`、`LEVEL chooser UI ready age=25 seeds=7 required=6`；截图 `shot-level-8.png` 可见 7 张卡与 6 个卡槽 |
| 1-9 | `Preset 09 … level=9 unlocks=8`；`show=True available=8 cap=6 required=6 … pool=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA,CHOMPER,REPEATER] auto=[]`；`LEVEL chooser UI ready age=25 seeds=8 required=6`；截图 `shot-level-9.png` 可见 8 张卡与 6 个卡槽 |
| 1-10 | `Preset 10 … level=10 unlocks=8`；`LEVEL mode skips seed chooser board=adventure conveyor=True`；无 chooser decision；`shot-level-10.png` 可见传送带与铲子 |

4. **正常产品流程（Profile 驱动）**：`Play-Preset.bat -Level 8 -Mode AdventureAuto -LogPath …`（不加 `-Wait` 的脱离启动）真实日志：`STARTUP selector ready profile=advanced level=1-8` → `event=adventure_start_done -> RequestBattle(1-8)` → `STARTUP RequestBattle levelId=1-8 …` → `LEVEL scene level=1-8 …` → `LEVEL chooser decision … show=True available=7 … required=6` → `LEVEL chooser UI ready age=25 seeds=7 required=6`；该次测试在到达选卡后由验证脚本结束进程。日志：`evidence\adventure-auto-1-8.log`。
5. **隔离**：全部启动前后，真实 `%APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json` 的 SHA-256 与 mtime 完全不变；十份根快照与十份 r40 快照的 SHA-256 也全部不变；各次日志的 `PROFILE loaded ... path=` 均指向自己关卡的 `release\…\SavePresets\runtime\*.active.json`（如 1-8 的见上）。完整逐项结果：`work\savepresets-r41\evidence\verification-report.json`（本轮验证 harness 126/126 项 PASS，另有静态校验 164/164）。

说明：自测截图通过游戏自身的 `--screenshot … --screenshot-delay-frames=N` 自动退出机制取证；正常 `Direct` 启动不加这些参数，不会自动退出。

## 6. r41 同步与维护

- 根 `SavePresets/` 是源；打包 r41 时把整个文件夹复制到新 release 的 `SavePresets/`（**不要**复制根目录的 `runtime/` 运行残料；通常根 `runtime/` 也不需要在包里）。新 release 文件夹里的启动器会优先用上一级 exe。
- 若 r41 的关卡奖励/选卡策略/铲子规则有变：更新 `PresetModel.ps1` 的奖励表，然后在新的 release 副本中运行 `Create-Presets.bat` 重新生成十份 JSON，再运行 `Test-Presets.bat`（`dataCrossCheck` 会回读新源码的数据并指出差异）。
- 本代理未 commit；没有修改 `src/`、`project.godot`、原有 `release\…\Play-PVZ*.bat` 或 `test-profiles/`。改动范围仅为项目根 `SavePresets/`、`release\PVZGodotZP-LevelScene-r40\SavePresets/` 与工作证据 `work\savepresets-r41/`。
