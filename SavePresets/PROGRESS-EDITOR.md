# 精确修改 PVZGodotZP 存档进度（Set-PvzProgress）

> **这是离线编辑存档的工具，不是关卡跳转/作弊菜单，也不会启动游戏。** 它改写的是下次游戏启动时真正读取的进度：例如 `-Before 2-4` 会让当前档停在 **2-4 开始前**（已通关 1-1..2-3，`Level=14`）；`-ClearedThrough 2-4` 则是 **2-4 刚通关**（`Level=15`）。

> **先停游戏，再在副本上演练；不要对真实档直接试。** `-DryRun` 只读取和打印推导结果，不备份也不写文件。改真实档请显式加 `-UseDefaultProfile`，或把 `-ProfilePath` 指向确有权限修改的存档。

本目录新增的文件：

- `Set-PvzProgress.ps1`：正式编辑器，兼容 Windows PowerShell 5.1 和 PowerShell 7。
- `Set-PvzProgress.bat`：可选入口，只是转发参数到同目录脚本（有 `pwsh` 用 7，否则用系统自带的 5.1）。
- `Test-SetPvzProgress.ps1`：76 项自测；只在新建的隔离目录里操作副本，不读取/写入真实 `profile.json`。
- `fixtures/full-progress-full-coins-shop-empty.json`：满进度示例档（单档 roster）。字段和用途见 [`fixtures/README.md`](fixtures/README.md)。

---

## 1. 先演练：改一份副本到 2-4 开始前

下面假设当前目录是工程根 `D:\all\项目\PVZGodotZP`，测试副本绝对路径为 `D:\pvz-test\active.json`。

```powershell
# 1) 从现有预设复制一份独立工作档（不要复制到真实 user:// 目录）
New-Item -ItemType Directory -Force D:\pvz-test | Out-Null
Copy-Item .\SavePresets\profiles\preset-08-level-1-8.json D:\pvz-test\active.json

# 2) 演练：不会生成备份、不会改文件
.\SavePresets\Set-PvzProgress.bat -ProfilePath D:\pvz-test\active.json -Before 2-4 -DryRun
# 等价直调（可明确选择 5.1 或 7）：
# powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\SavePresets\Set-PvzProgress.ps1 -ProfilePath D:\pvz-test\active.json -Before 2-4 -DryRun
# pwsh.exe -NoLogo -NoProfile -File .\SavePresets\Set-PvzProgress.ps1 -ProfilePath D:\pvz-test\active.json -Before 2-4 -DryRun

# 3) 确认摘要后正式写入副本：Before 2-4 => Level=14，Unlocks/SeenPlants=12(含 SHOVEL)，finished=false
.\SavePresets\Set-PvzProgress.bat -ProfilePath D:\pvz-test\active.json -Before 2-4

# 4) 正常启动游戏，用 PVZ_PROFILE_PATH 指向这份工作副本（只影响该终端/子进程的游戏）
$env:PVZ_PROFILE_PATH = 'D:\pvz-test\active.json'
& 'D:\all\项目\PVZGodotZP\release\PVZGodotZP-LevelScene-r77\PVZGodotZP.exe' -- --scene=res://src/Scenes/TitleScene.tscn --resolution 800x600
```

如果启动导出包时素材提示缺失，可像该发行包的 `Play-PVZ.bat` / `Start-SavePreset.ps1` 那样临时设 `PVZ_STARTUP_ASSET_ROOT=<发行目录>\assets\startup_slice`；上例的安装目录换成自己的 r77 安装位置。编辑存档本身不需要这个变量。

其他常用目标：

```powershell
# 刚通关 2-4：Level=15；正在首次解锁 Almanac 的档可显式要求下次主菜单自动弹图鉴
.\SavePresets\Set-PvzProgress.bat -ProfilePath D:\pvz-test\active.json -ClearedThrough 2-4 -AlmanacPopupPending

# 满进度（自然 40 token / 可见 40/49 植物）、钱包封顶 $999,990、清空商店、显式填满 26 个僵尸图鉴 id
.\SavePresets\Set-PvzProgress.bat -ProfilePath D:\pvz-test\active.json -ClearedThrough 5-10 -MaxCoins -ResetStore -AllZombiesSeen
```

摘要是一个 JSON（字段见 §3），随后打印 `DRY RUN: ...`，或写入时打印 `WROTE` / `BACKUP ... SHA256=` / `AFTER ... SHA256=`。失败会抛错并以非零退出，不会打印 `WROTE`。

---

## 2. 改真实档：`-ProfilePath` 或显式 `-UseDefaultProfile`

脚本**没有**“不给路径就默认改真实档”的隐式行为；必须二选一：

- `-ProfilePath <文件>`：只编辑这个已有 JSON。文件不存在会报错，不会新建存档。适合测试副本和从 Android 等位置手工拷出的档。
- `-UseDefaultProfile`：显式选择游戏实际使用的默认档，解析顺序与 `UserProfileStore.ProfilePath` 一致：
  1. 当前进程环境变量 `PVZ_PROFILE_PATH` 非空 → 用它的路径（游戏也优先读它）；
  2. 否则 Windows 的 `%APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json`（Godot `user://profile.json`）。

```powershell
# 先看摘要里的 ProfilePath / PathSource 是否是你以为的真实档！
.\SavePresets\Set-PvzProgress.bat -UseDefaultProfile -ClearedThrough 2-4 -DryRun
# 确认已完全退出游戏，再正式写。备份路径/SHA 会打印在 BACKUP 行。
.\SavePresets\Set-PvzProgress.bat -UseDefaultProfile -ClearedThrough 2-4
```

注意：

- 如果 `PVZ_PROFILE_PATH` 指向测试副本，`-UseDefaultProfile` 也会跟随它（与游戏一致）。想确保改 `%APPDATA%` 的默认档，先确认/清除当前终端的该环境变量，并用 `-DryRun` 看 `PathSource`。
- 默认只在 roster 的 `Current` 指向的档上改。`-ProfileName <现有名字>` 可指定另一个已有档；**不会切换 `Current`**，不会新建/删除/重命名档案。找不到、重名或 roster 为空会报错。
- Android APK 的 `user://` 在该应用沙箱内，本脚本不会 `adb` 拉取或直写真机。可对拷出的 roster JSON 使用 `-ProfilePath`，但那是离线副本，需自行同步。
- 脚本不启动/停止游戏，也不能替代“先退出游戏”。若外部在准备或写入期间修改了目标文件，SHA 检查会拒绝继续；不要在游戏运行或云同步回写时编辑。

---

## 3. 参数和精确语义

| 参数 | 默认 | 作用 |
|---|---|---|
| `-ProfilePath <path>` | 无 | 编辑指定的已有 JSON；与 `-UseDefaultProfile` 互斥。 |
| `-UseDefaultProfile` | 关 | 显式允许编辑游戏实际使用的存档（`PVZ_PROFILE_PATH` 或 `%APPDATA%\...\profile.json`）。 |
| `-ProfileName <name>` | roster 的 `Current` | 选择已有目标档（大小写不敏感）；不改变 `Current`。 |
| `-Before <关ID>` | — | 二选一。停在某关开始前：只计入 `index < 目标 index` 的关。`-Before 1-1` 合法（新档，Level=1，无奖励）。 |
| `-ClearedThrough <关ID>` | — | 二选一。刚通关该关：计入 `index <= 目标 index` 的关。 |
| `-LevelsDirectory <dir>` | `..\src\Data\Levels` | 真实关卡 JSON 目录；`store.json`/`almanac.json` 从 `..\GameData` 读取。 |
| `-Coins <0..99999>` | 未给则保留旧值并夹到 0..99999 | 新钱包，单位是内部 coin；HUD 显示值 = 内部值 ×10。 |
| `-MaxCoins` | 关 | `Coins=99999`，即 HUD `$999,990`，是上限不是无限。不能和 `-Coins` 同用。 |
| `-ResetStore` | 关 | `StorePurchases={}`、`Purchases=0`、`DidntPurchasePacketUpgrade=0`，并丢弃只来自商店购买的植物 token。不会重置钱包/等级/僵尸记录。 |
| `-AllZombiesSeen` | 关 | `SeenZombies` = `almanac.json` 中全部僵尸 id（本数据 26 个）。不给则保留旧列表。 |
| `-AlmanacPopupPending` | 关 | 目标档存 `true`，用于首次自动弹图鉴；不给则写 `false`。它只是“下次首次打开”的待办标记，不是解锁开关。 |
| `-BackupDirectory <dir>` | 目标档同目录 | 把原始字节备份写到指定目录（不存在会创建）。 |
| `-DryRun` | 关 | 只推导并输出摘要；不改目标、不创建备份/目录/临时文件。 |

### 3.1 从真实关卡数据推导，不硬编码奖励表

脚本读取 `src/Data/Levels/*.json` 的实际 `index/id/reward/completion`，按 `index` 排序并要求 1..N 连续、id 唯一。当前数据 50 关。

- `Level` 是游戏保存的**下一关序号**，不是已通关数：未完成时 `已通到 index c → Level=c+1`；已通完最后一关则夹为 50。所以 `-Before 5-10` 是 `Level=50, AdventureFinished=false`（停在最后一关前）；`-ClearedThrough 5-10` 才是 `Level=50, true`。
- 奖励顺序与 `LevelRewardDefinition.GetUnlockIds()` / `LevelScene.PersistLevelCompletion` 一致：`reward.seeds` → `reward.unlockIds` → 若 `reward.kind == "shovel"` 再追加 `SHOVEL`。逐 token 去空白、转大写、去重；按照通关时间顺序累计。
- 只计入指定进度**已通关**的关。`2-4` 本身没有新植物奖励，所以 `ClearedThrough 2-4` 仍是 12 个 token，但 `Level` 跨到 15，满足 Almanac 门槛（`Level >= 15` 或已通关冒险）。
- `AdventureFinished` 仅当已计入的关里存在 `completion.finishesAdventure == true` 才为 true（当前仅 5-10）。
- `Unlocks`：先写上述自然 token；**未** `-ResetStore` 时，再追加上现有 `StorePurchases` 中数值 >0 的 `kind=plant` 商品的 `plantId`。不补写消费类道具，也不伪造购买。
- `SeenPlants`：始终写自然累计 token（当前含 `SHOVEL`，这是工程的真实持久化行为）；**不会因为商店购买而增加**。所以保留商店的档可能出现 `Unlocks` 多于 `SeenPlants`，这是预期语义。
- `SeenZombies`：默认保留原值（缺失/null 写出 `[]`）；`-AllZombiesSeen` 才用 `almanac.json` 的 `zombies[].id` 全量覆盖。它不是战败历史的自动推导，不能用来声称“自然打完”。
- `MidlevelResume`：目标档无论旧值是否有效都删除，避免改完等级后还能续玩旧进度的半关快照；其他档的 `MidlevelResume` 原样保留。

### 3.2 钱包、商店和 pending 的细节

- 钱包硬上限来自 `CoinRules.MaxWallet = 99999`，HUD 以 ×10 显示：`99999 → $999,990`。脚本不接受 >99999 的 `-Coins`；它不会制造无限货币，游戏内继续花钱仍会扣减，之后收入再封顶。
- `CoinsEarnedTotal` 是累计收入统计：脚本写 `max(0, 旧值, 新 Coins)`。所以 `-Coins 0` 或较小值不会把已累计收入降下来；`-MaxCoins` 在旧值较小时把它抬到 99999。`-ResetStore` 不改钱包或累计收入。
- 不给金币参数时保留旧钱包并夹到 0..99999（旧值高于上限会被收敛）。
- `-ResetStore` 只清空目标档的 `StorePurchases`（JSON 对象 `{}`）、`Purchases`（选卡额外槽升级档数）和 `DidntPurchasePacketUpgrade`（累计婉拒次数）。如果之前买了商店植物，对应的植物 token 也不再出现在 `Unlocks`/`SeenPlants`。其他档案不受影响。
- 不带 `-ResetStore` 时，目标档的 `StorePurchases`、`Purchases`、`DidntPurchasePacketUpgrade` 保留。只有 `kind=plant` 且已拥有（值 >0）的 `plantId` 会补进 `Unlocks`；已有非植物商品数值和 key 大小写原样保留。
- `AlmanacPopupPending` 不传时总是写 `false`（即使旧值是 true）；传开关写 `true`。游戏首次自动打开图鉴时会把它消费回 `false`。满进度时 Almanac 本来就因为 `Level=50` 可打开，不依赖 pending。
- 目标档的 `Name`、`Language`、`Id`、`UseSeq`（存在时）保留；roster 的 `Version`、`Current`、`NextProfileId`、`NextUseSeq` 和其他档保留（并做写前后语义核对）。旧式单档（根直接是 `Name` 的 JSON）会先包成 `Version=1` 的单档 roster。

### 3.3 **自然满进度不等于 49/49 植物，脚本不支持给空商店白送 9 个商店植物**

自然满进度只有 **40 个 token = 39 个植物奖励 + `SHOVEL`**。`PEASHOOTER` 是初始植物，不在 token 列表里但图鉴/选卡可用，所以空商店的满进度档实际可见 **40/49** 个植物。缺少的 9 个正是 `store.json` 里 `kind=plant` 的商店植物：

`GATLING_PEA`、`TWIN_SUNFLOWER`、`GLOOM_SHROOM`、`CATTAIL`、`SPIKEROCK`、`GOLD_MAGNET`、`WINTER_MELON`、`COB_CANNON`、`IMITATER`。

这是原版的进度语义：它们在 `Unlocks` 的来源是真实商店购买（`StorePurchases` 记下并加 `PlantId`），不是关卡奖励。本脚本**没有** `-UnlockAll`、给空商店填假购买、或把 9 个商店植物塞进自然 `Unlocks` 的选项；`-ResetStore` 反而会清掉它们。要在真实流程里得到 49/49，需要游戏内正常购买/花金币（满钱包可买齐做测试）；全解锁测试夹具应另设并明确标成“非自然进度”，不要拿这个空商店满自然档冒充。

---

## 4. 安全机制：备份、SHA-256、原子替换、回读

真正写入时顺序如下（`-DryRun` 在前一步返回）：

1. 读取关卡/目录数据并在内存中推导、修改目标档；检查 roster/目标身份/其他档快照。
2. 将结果序列化并先解析校验：目标 `Level/AdventureFinished/Unlocks/SeenPlants/SeenZombies/Coins/CoinsEarnedTotal/AlmanacPopupPending`、`MidlevelResume` 不存在、清商店时为空对象且计数器 0、其他档语义不变。
3. 检查目标文件 SHA-256 仍等于最初读取的版本；在**目标档同目录**（`-BackupDirectory` 可另指）复制原始字节为 `<文件名>.bak-yyyyMMdd-HHmmss-fff`。同一毫秒重名会加 `-1` 等后缀，绝不覆盖旧备份。再次检查源 SHA 与备份 SHA 均等于最初 SHA；不一致就停止。
4. 在**目标档同目录**写唯一临时文件 `<文件名>.tmp-<PID>-<GUID>`（UTF-8 无 BOM），解析并再次验证字段；再次确认原档 SHA 没变。
5. 用 `System.IO.File.Replace(temp, target, null)` 做同目录原子替换。**没有用非原子的删除再 Move 兜底**：替换失败会报错，原档保持，临时文件在 `finally` 清理。文件被占用时通常就是这一步失败，所以先关游戏。
6. 最终文件 SHA 必须等于已校验临时文件的 SHA；重新读取最终文件，逐项验证目标字段、其他档压缩 JSON 语义、目标 Name/Language/Id/UseSeq 及 roster 元数据。全部通过才打印 `WROTE` 和 `AFTER` 行。

备份是**当时的原始字节**（可以是旧式无 BOM/不同排版/带旧 MidlevelResume 的档），不是重排后的 JSON。一次写入只新增一个备份；连续写两次时，最新备份是**第二次写入前**的状态，更早的备份才更早。

检查时间：脚本不监听游戏写入；它只在自身执行期间做 SHA 护栏。外部进程若恰好在最后一次检查与 `Replace` 的极短窗口内写入，仍有竞争可能，所以务必关闭游戏并避免同步工具同时回写。

---

## 5. 如何恢复备份 / 撤销

1. 完全退出游戏（以及可能回写存档的同步/模拟器）。
2. 看最后一次成功写入输出里的 `BACKUP <完整路径> SHA256=<HASH>`。若设了 `-BackupDirectory`，去该目录找；先记录目标目录所有 `*.bak-*` 的时间，最新那个只撤销最后一次写入；要回到最初要选最早对应的备份。
3. 用备份的原始字节覆盖当前档，然后校验 SHA：

```powershell
# 示例：按你实际输出/文件名替换下面两行；$backup 必须是你要恢复的那个快照
$profile = 'D:\pvz-test\active.json'
$backup  = 'D:\pvz-test\active.json.bak-20261217-EXAMPLE'
Get-FileHash -LiteralPath $backup -Algorithm SHA256   # 应等于当时 BACKUP 行给出的 SHA256
Copy-Item -LiteralPath $backup -Destination $profile -Force
Get-FileHash -LiteralPath $profile -Algorithm SHA256  # 应再次相等
```

若目标是游戏默认档，`$profile` 就是 DryRun/输出中显示的 `ProfilePath`（通常 `%APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json`）。也可以把备份另存到安全位置后，用资源管理器复制替换；关键是先关游戏并确认源 SHA/路径。手动恢复到**另一份**副本再启动也能保留现状做对照。

---

## 6. 自测与可复核证据

`Test-SetPvzProgress.ps1` 只对新建的隔离目录里的副本调用编辑器（不碰真实档/现有预设/夹具本体）。默认用当前 PowerShell 宿主，运行后清理临时目录；`-KeepArtifacts` 保留 stdout/stderr/副本/备份：

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\SavePresets\Test-SetPvzProgress.ps1
pwsh.exe -NoLogo -NoProfile -File .\SavePresets\Test-SetPvzProgress.ps1 -WorkDirectory D:\pvz-test -KeepArtifacts
```

覆盖：夹具全字段/自然推导、18 个 DryRun 节点（含 1-1/1-4/1-8/1-10/2-3/2-4/2-5/3-4/5-4/5-10）、DryRun 不改字节且不产备份/临时文件、多档写前读后、其他档含其 MidlevelResume 保持、原字节备份和 SHA、UTF-8 无 BOM、连续两次写入不覆盖旧备份、保留商店植物 token、`-ResetStore` 丢商店 token/计数器但默认保留钱包、`-MaxCoins`/`-Coins 0`/`-Coins 777`/累计收入、SeenZombies 保留与 all、pending、旧式单档迁移、`PVZ_PROFILE_PATH`/`%APPDATA%` 路径选择、自定义备份目录、失败参数不落盘、夹具幂等重生成。

开发时已实跑：PowerShell 7.6.11 与 Windows PowerShell 5.1 均为 **76/76 PASS**。真实游戏侧：发布版 r77 读取夹具副本（`PVZ_PROFILE_PATH` 指向工作副本、隔离 APPDATA）的日志显示 `PROFILE loaded name=R80 Full ... level=50 unlocks=40 path=<工作副本> ... resume=-`，主菜单截图可见 `LEVEL 5-10`、Almanac 书、Store 车钥匙及四个模式已解锁。另在私有源码副本中用真实 `UserProfileStore`/主菜单/Store/Almanac 验证：初始加载后 Almanac 可见 40 个植物、26 个僵尸，Store 4 页且 GATLING_PEA 未购可买；用真实指针输入点击商品及确认 YES 后，钱包 99999→99499，`StorePurchases={"PLANT_GATLINGPEA":1}`，Unlocks 40→41，SeenPlants 仍40；重开进程后 Store 显示该植物已售罄、钱包99499，Almanac 仍41（这些是存档/加载/商店状态验证，不声称视觉细节全无已知问题）。本工具不改游戏源码或任何玩法规则。

---

## 7. 常见问题 / 限制

- **`-Before 2-4` 和 `-ClearedThrough 2-4` 差什么？** 前者停在打 2-4 前（14）；后者是 2-4 的奖励/通关已发生（15）。2-4 不发新植物，所以两者 token 数同为 12；Level 和 Almanac 门槛不同。
- **为什么不用 `--level=2-4`？** `--level` 只直接进关卡场景，并不会把冒险进度、奖励、解锁、金币等持久状态改成该节点。本工具改的是正常入口读到的保存进度，之后仍从标题→Adventure 正常进入。
- **会不会自动清空旧关卡中段续玩？** 会，且只清被编辑目标档的 `MidlevelResume`；其他档保留。这样可避免“已经改成新进度却仍提供旧半关续玩”的跨进度提示。
- **金币设成 0 后为什么累计收入还在？** 累计收入是历史统计，脚本只保证它不小于钱包；`-ResetStore` 不动它。要重置历史统计不在本工具范围（且会偏离婚改语义）。
- **脚本会动真实档吗？** 只读/写你选定的那一个 `ProfilePath`；`-UseDefaultProfile` 才会解析到游戏实际档。`Test-SetPvzProgress.ps1` 永远只动隔离副本。真实 `PVZ_PROFILE_PATH` 外的 user:// 日志/设置不在本工具范围。
