# 满进度示例档：`full-progress-full-coins-shop-empty.json`

这是一份**单档 roster**、由 `Set-PvzProgress.ps1` 从真实关卡/目录数据生成的测试快照；也可作为手工复制/真机测试的起点。它不会自动被游戏读取，脚本测试和实际运行都不要直接改这个夹具文件。

## 1. 它精确是什么

| 字段 | 值 | 说明 |
|---|---|---|
| `Version` / `Current` | `1` / `"R80 Full"` | 一个档的 roster 当前项。 |
| `NextProfileId` / `NextUseSeq` | `2` / `2` | 仅一个档，`Id=1, UseSeq=1`。 |
| `Name` / `Language` | `"R80 Full"` / `"zh-Hans"` | 中文界面。 |
| `Level` | `50` | 满进度；不是 51。 |
| `AdventureFinished` | `true` | 5-10 的 `completion.finishesAdventure` 已发生。 |
| `Unlocks` | 40 项 | 关卡奖励累计的自然 token：39 个植物 id + `SHOVEL`，按通关奖励顺序。 |
| `SeenPlants` | 40 项 | 与 `Unlocks` 相同（这里的商店为空）；不包含隐式初始 `PEASHOOTER`，也不含 9 个商店植物。 |
| `Purchases` | `0` | 没有买选卡槽升级。 |
| `StorePurchases` | `{}` | JSON 对象，没有任何商店购买。 |
| `DidntPurchasePacketUpgrade` | `0` | 累计婉拒升级计数为 0。 |
| `Coins` | `99999` | 内部 coin 上限；HUD 显示 **$999,990**（×10），不是数学无限。 |
| `CoinsEarnedTotal` | `99999` | 满足 `>= Coins`。 |
| `SeenZombies` | 26 项 | `almanac.json` 的全部僵尸 id，含 `ZOMBIE_YETI` 等特殊条目；是测试便利历史，不代表每一只都由自然流程亲手击败过。 |
| `AlmanacPopupPending` | `false` | 不触发首次自动弹图鉴；由于 `Level=50`，图鉴入口仍已解锁。 |
| `MidlevelResume` | 不存在 | 没有旧半关快照。 |

**自然满进度可见 40/49 个植物，而不是 49/49。** 39 个奖励植物 + 初始 `PEASHOOTER` = 40；空商店还缺 9 个只在商店出售的植物：`GATLING_PEA`、`TWIN_SUNFLOWER`、`GLOOM_SHROOM`、`CATTAIL`、`SPIKEROCK`、`GOLD_MAGNET`、`WINTER_MELON`、`COB_CANNON`、`IMITATER`。脚本和本夹具都不会伪造购买把这 9 个自然加入空商店；`-ResetStore` 还会清掉商店 token。若要验证“买齐 49/49”，应从本档/等价档在实际商店里用金币正常购买。

文件为 UTF-8 无 BOM、约 3 KB。可用 `Get-FileHash .\SavePresets\fixtures\full-progress-full-coins-shop-empty.json -Algorithm SHA256` 校验完整性。

## 2. 安全地试着加载（只动副本）

```powershell
# 在一个独立测试目录放工作副本；fixture 本体保持只读源的地位
New-Item -ItemType Directory -Force D:\pvz-test | Out-Null
Copy-Item .\SavePresets\fixtures\full-progress-full-coins-shop-empty.json D:\pvz-test\full-active.json

# 仅对这个 PowerShell 进程和它启动的游戏设置路径；游戏读写的是副本
$env:PVZ_PROFILE_PATH = 'D:\pvz-test\full-active.json'
& '<游戏发行目录>\PVZGodotZP.exe' -- --scene=res://src/Scenes/TitleScene.tscn --resolution 800x600
```

若发行包缺少素材根，再给子进程设 `PVZ_STARTUP_ASSET_ROOT=<发行目录>\assets\startup_slice`；工程源码运行则按现有开发启动方式。**不要**同时传 `--startup-new-profile`，那会覆盖/新建档而不是加载这份。测试结束可 `Remove-Item Env:PVZ_PROFILE_PATH`（或关掉这个终端）。

预期可见：主菜单名牌 `R80 Full`、关卡牌 `LEVEL 5-10`、冒险/小游戏/解谜/生存解锁、Almanac 书和商店车钥匙出现；图鉴可见 40/49 植物与 26/26 僵尸；钱包内部值 99999（上限，HUD 按 ×10 显示 `$999,990`）；商店可进入且无已购商品。花金币购买任一商店植物会扣款、记入 `StorePurchases` 并把它加入 `Unlocks`，但不会增加 `SeenPlants`；金币不会超过 99999。实际在隔离副本中购买 500 内部币的 `GATLING_PEA` 后：钱包 99499、`StorePurchases={"PLANT_GATLINGPEA":1}`、Unlocks 40→41、SeenPlants 仍 40；重开进程后商店该植物显示售罄，Almanac 仍显示 41 个植物。

## 3. 应用到真实/现有存档（先备份）

**推荐不要用手工整文件覆盖多档真实档**：这份夹具只有 `R80 Full` 一个档，直接覆盖会把你的其他档/名字/language/id 全部换掉。更安全的是用编辑器只把现有 `Current` 档改到同一个进度点，其他档和 roster 元数据会保留：

```powershell
.\SavePresets\Set-PvzProgress.bat -UseDefaultProfile -ClearedThrough 5-10 -MaxCoins -ResetStore -AllZombiesSeen -DryRun
# 看 ProfilePath/Profile 正确、游戏已退出后：
.\SavePresets\Set-PvzProgress.bat -UseDefaultProfile -ClearedThrough 5-10 -MaxCoins -ResetStore -AllZombiesSeen
```

注意 `-ResetStore` 会清掉该档原有商店购买/额外卡槽计数，`-AllZombiesSeen` 会把僵尸历史替换为全 26，`-MaxCoins` 会把钱包设为封顶（原累计收入只增不减）。这些是速度测试的便利预设，不是自然通关证据；不想清商店就不要带 `-ResetStore`。

如确实要在测试机**整档替换**为夹具：先退出游戏，把原 `%APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json` 复制到安全位置并记 SHA；再把本夹具复制为 `profile.json`（或设 `PVZ_PROFILE_PATH` 指向其副本）。这只建议在专用测试档/测试账户上做。

## 4. 恢复

- 用脚本改的：每次成功写入的 stdout 都有 `BACKUP <路径> SHA256=<HASH>`。关闭游戏，核对备份 SHA 后把对应 `.bak-*` 复制回目标 `profile.json`（或在 `PVZ_PROFILE_PATH` 指向的工作副本路径）。连续写多次要选对你要回去的那一版：最新备份是最后一次写入前的状态。
- 手工整档替换的：关闭游戏，用你替换前另存的原始 `profile.json` 覆盖回来；用 `Get-FileHash` 对比替换前记录的 SHA。不要拿本夹具的 `.bak` 当你的原始档——若用编辑器拿本夹具生成，它的备份只是本夹具的原始字节。
- 恢复后重新启动并确认档案名/关卡牌/图鉴/金币。完整的安全说明、参数和行为见 [`../PROGRESS-EDITOR.md`](../PROGRESS-EDITOR.md)。
