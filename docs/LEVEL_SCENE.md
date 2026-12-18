# LevelScene / LevelRuntime（1-1 切片设计文档）

> **当前状态（r99 起）**：关卡路由、可路由范围和功能状态统一以 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md) 为准（由关卡 JSON、actors.json、LevelSceneRoute 与 ActorCatalog 生成，并由 `CapabilityReportTests` 校验）。本文保留 1-1 初版的接口设计、数据示例与验收记录；下文出现“只有 1-1”“130/130”等数字均为当时历史，不再代表当前范围。
>
> 以下为 1-1 切片时期的历史状态原文：
>
> 状态：1-1 已从标题→Adventure→1-0→LevelScene→预览→铺草→战斗跑通（30/60 fps GUI 验收，中文 HUD/街景）。
> 旧 BattleScene/旧 Simulation 已按 legacy-audit C 类删除；本文件记录新架构接口、数据与验收命令。

## 1. 目标与结构

一个场景同时拥有 **预览与关卡**，不再使用独立的 preview overlay：

```
Intro(街道/房屋相机) → 可选选卡(等待) → LawnLay(铺草) → 可选 READY SET PLANT → Battle
```

| 文件 | 职责 |
| --- | --- |
| `src/Level/LevelScene.cs` | Godot 场景根：阶段绘制/输入/阳光/投射物/HUD/截帧/自测 |
| `src/Level/LevelRuntime.cs` | 时间线 + 阶段机；相机 keyframe、铺草、音乐事件、战斗池（阳光/投射物/波次/卡槽） |
| `src/Level/ActorSceneContracts.cs` | `IActorSceneBridge`/`IActorSceneHost`/`IActorCombatBridge` 契约 |
| `src/Level/ActorSceneBridge.cs` | actor-runtime 适配器：Actor.Spawn、Tick、伤害/查询、预览/战斗同路径 |
| `src/Level/LevelAudioBridge.cs` | 全局 AudioDirector 薄桥（不 new 场景内 BGM player） |
| `src/Level/LevelAssets.cs` | 复用 startup_slice：MenuAssets/ReanimAssetLibrary/StartupStrings |
| `src/Level/LevelSceneRoute.cs` | 能力路由（编入 Core）：`schemaVersion>=3`、handler 已实现、`capabilities.levelScene=true` 且解释器可编译成 `LevelPlan` 才进完整流程；无关卡 ID 白名单，v2 仍可加载但不路由 |
| `src/Data/LevelSceneMath.cs` | 纯 C# 相机/街道/铺草/推车锚点/阳光反馈常量（Core 测试覆盖） |
| `src/Data/Levels/1-1.json` | schema v3 数据（相机/街道/铺草/chooser/ready/音乐） |

载入：`StartupTransition.RequestBattle("1-1")` 在 1-0 overlay 到 14.1 s 时切到
`res://src/Scenes/LevelScene.tscn`；overlay 的 1-1 街道段不再绘制（只负责 1-0 与音频淡出）。

> 历史入口说明：这是 1-1 首切片的路径记录；现在 `RequestBattle(levelId)` 由当前档案/解锁决定，可路由范围见[当前能力表](CURRENT_CAPABILITIES.md)。

## 2. 数据（schema v3）

v3 字段全部可选，旧 v2 关卡继续通过 `LevelValidator`：

```jsonc
{
  "schemaVersion": 3,
  "background": { "texture": "background1unsodded.jpg", "offsetX": -220, "offsetY": 0, "cameraX": 0 },
  "intro": {
    "durationTicks": 8550,
    "camera": { "easing": "easeInOut", "keyframes": [{"tick":0,"x":-220}, {"tick":1500,"x":-220}, {"tick":3500,"x":380}, {"tick":4500,"x":380}, {"tick":6000,"x":0}] },
    "streetZombies": { "type": "Z_01", "count": 5, "gridColumns": 5, "gridRows": 5,
                       "originX": 830, "originY": 70, "stepX": 56, "stepY": 90,
                       "oddColumnYOffset": 30, "jitterX": 15, "jitterY": 15,
                       "idleAnimation": "anim_idle", "aiEnabled": false,
                       "removeWhenIntroEnds": true, "hideTracks": ["Zombie_mustache", "anim_tongue", "anim_cone", "anim_bucket"] },
    "houseLabel": { "textKey": "PLAYERS_HOUSE", "x": 385, "y": 500, "fadeOutTick": 2900, "fadeDurationTicks": 800, "scale": 0.85 },
    "music": { "track": "chooseyourseeds", "fromStart": true, "loopOffsetSeconds": 3.598844,
               "fadeOutStartTick": 4550, "fadeOutTicks": 200 },
    "hugeWaveSound": "hugewave.ogg", "sirenSound": "siren.ogg"
  },
  "lawn": {
    "unsoddedRows": [0,1,3,4],
    "sodRows": [{"row":2,"texture":"sod1row_masked.png","x":19,"y":265,"width":771,"height":127}],
    "sodRoll": {"startTick":6000,"endTick":8000,"reanim":"SodRoll","x":0,"y":0,"layer":"top","order":0,
                "foley":"digger_zombie.ogg","foleyVolumeDb":-3},
    "particles": [{"effect":"sod_roll","x":35,"y":348,"layer":"top","order":1}]
  },
  "chooser": { "enabled": false },
  "readySetPlant": {
    "enabled": true, "durationTicks": 1830, "cue": "readysetplant.ogg", "x":400, "y":300,
    "bannerReady": "StartReady.png", "bannerSet": "StartSet.png", "bannerPlant": "StartPlant.png",
    "textZh": "准备！安放！种植！", "textEn": "READY! SET! PLANT!", "subtitleY": 390
  }
}
```

**时间单位**：`tick` 字段沿用原版 CutScene 时间轴（100 Hz 每次 +10，等价毫秒）。
1-1 预览 Intro 6000 ms：0-1500 ms 停房屋，1500-3500 ms 右移街道，3500-4500 ms 停 1000t 看 5 只 Z_01，4500-6000 ms 回 0；
4000-6000 ms 铺草、6000-6250 ms 卡槽滑入、6200-6450 ms mower 滑入；铺草完成 8550 ms 进入 1830 tick 的 READY SET PLANT（数据 `readySetPlant` 驱动），10380 ms Battle。1-2 同一时间轴。

**相机**（源常数 BOARD_OFFSET=220、BOARD_IMAGE_WIDTH_OFFSET=1180、800 宽）：
舞台相机 -220 → 380（600 px / 2000 ms，EASE_IN_OUT）→ 0（380 px / 1500 ms，EASE_IN_OUT），街道停 1000t。
逐段 `smoothstep`（原版 AnimateCurve EASE_IN_OUT），不是固定速度线性；分段中点的峰值速度
是平均速度的 1.5 倍（0.45 px/ms / 0.38 px/ms）。`LevelSceneMath.CameraTrack` 与自测覆盖。

## 3. Actor 运行时接入

- 预览/战斗同一入口：`Actor.Spawn(id, catalog, reanim, x, y, row, aiEnabled, isPreview, ...)`。
  预览：`aiEnabled=false, isPreview=true, idleAnimation="anim_idle"`，5 只 Z_01 按 JSON 5x5
  distinct 落点；intro 结束按 `removeWhenIntroEnds` 移除（原版 RemoveCutsceneZombies）。
- 位置/状态由 ActorInstance 持有；LevelScene 只把 Actor 挂到 entityLayer、每 tick 调 `Tick(host)`。
- `IActorHost`：目标查询、投射物请求、伤害请求、阳光请求、爆炸/啃咬、事件、cue。
- 投射物池归 LevelRuntime：Actor 发 `SpawnProjectileRequest`，运行时移动/命中并回调
  `ApplyDamageToActor`；僵尸吃植物、P_01 射击、Z_01 行走/死亡都走同一 Actor 状态。
- 预览也可被子弹伤害：`Actor.ApplyDamage` 不检查 IsPreview。

## 4. 1-1 战斗切片（P_01 / Z_01）（1-1 首切片历史记录；当前角色覆盖见能力表）

- 卡槽来自 `seedBank`（1-1 locked PEASHOOTER，100 阳光，750 tick 冷却）。
- r111 显示规则（仅表现，不改卡组上限/解锁/玩法）：战斗中标准 bank 始终铺满 `SeedChooserPolicy.EffectiveCapacity` 个槽位（6+已购卡槽升级，受 `seedBank.capacity` 限制；即原版解锁计数策略的 max slots）；没有真实卡的槽画原版淡色 `SeedPacketSilhouette.png`，宽度按原 `SeedBankExtraWidth` 表平铺。槽位不加入 `BattleCards`，hover/点击/tooltip/热键仍只认真实卡；conveyor 自己的 10 格不变。
- 阳光：天空阳光 425-950 ms 后落下；收集 +25，**不生成 +25 文本/粒子**（用户 bug 约束）。
- 教程：种 2 株后解除出怪阻断，首波倒计时 100 tick（数据 tutorial.onEnter）。
- 波次：读取 `waves.points.budgets` 的 forced/missing/spendBudget；1-1 每波 Z_01 1-2 只，
  x=780+Rand(40)、随机可玩行；间隔 2500+Rand(600)。
- 小推车：行 2，mower x=-21、y=rowY+23；阴影 x-7/y+47，idle draw +6/+19 scale 0.85。
- 胜负：僵尸到 x<40 触发小推车；无推车则 Lost；所有波清空 Won。

## 5. 本地化

- `LevelLocalization` 接 `StartupLocalization` + 中文 `LawnStrings.json`；英文回退。
- 街景 `PLAYERS_HOUSE`、HUD `关卡 1-1`、点击种子/草地/阳光、选卡标题/按钮、READY、胜负文案均走本地化。
- 中文使用 cn24b/cn12 字体；数字阳光计数器仍用 DwarvenTodcraft24。

## 6. 音频

- 全局 `/root/AudioDirector`（audio-bgm）：不 new 场景内 BGM player。
- 1-1 预览：`PlayMusic("chooseyourseeds", loopOffset=3.598844, startAt=0, fade=0.6)`，
  **从曲首**播放，前奏只播一次；4550 ms 时 StopMusic(0.2 s)。
- 1-0 Watery：source 10890 ms 淡出 250 ms；14.1 s 交接再 StopMusic(0.8)。
- 战斗音乐：`PlayMusic(mainmusic, 50.050635, -6, 0.5)`，分层/ burst 由 AudioDirector 接管。
- hugewave/siren 走持久槽 / 全局池，跨场景不截断。persistent 槽语义（audio-bgm 确认）：同一 key 再次触发会重启该槽（新事件覆盖旧 tail），但不会因 scene free 停止；正常 1-0/1-1 时序里 Intro 与 Battle 的 hugewave 不重叠。若将来需要两段同时叠响，应使用 PlaySfx 全局池或不同 key。
- 自测在 Intro/Battle 各触发一次只验证 cue/persistent 路径，不把它当作 tail 叠加重叠验收。

## 7. 用户 bug 覆盖（早期 1-1 验收历史）

| bug | 实现 | 证据 |
| --- | --- | --- |
| 相机平滑/速度 | 1500-3500 右移、3500-4500 街道停、4500-6000 左移，EASE_IN_OUT | 自测 camera speeds；flow30/60 phase 时间一致 |
| 预览音乐曲首 | startAt=0 + loopOffset 3.598844 | 日志 `fromStart=True`；AudioDirector 合同 |
| 1-0 Watery 淡出 | 11.0 s 起 3.0 s 归零；14.1 s handoff StopMusic(0.8) | 日志 `music fade-out 3.0 s (11.0 -> 14.0)` / `handoff` |
| hugewave 跨阶段 | AudioDirector persistent 槽；LevelRuntime 不自持 player | 自测 hugewave cue 2 次跨 Intro/Battle |
| 铺草粒子层级 | reanim order 0、粒子 order 1，均在 top 层；粒子 Z 更高 | 自测 SodRenderZ；json 校验 order 关系 |
| 未铺草坪 | unsoddedRows [0,1,3,4]；仅 row2 sod | 自测/截图 |
| 小推车阴影锚点 | x-7 / y+47，idle +6/+19 scale 0.85 | 自测 Mower*；截图 mower |
| 阳光收集无 +25/粒子 | 点击后飞向(15,0)，距离<8 才 AddSunMoney；全程无 +25/粒子 | 自测 `sun click starts flight without adding` / `sun arrives then adds money` |
| 卡槽/价格贴合 | 卡包 x=89+51i/1-1 x95、y8、50x70；价格由原版卡面包含（PICO129 公式用于 fallback）；阴影 +2/+3 | 自测 x95/10槽89..548/截图 |
| 选卡/Ready 时机 | 可选 chooser 在 Intro 后等待；Ready 在 LawnLay 后 | optional fixture 截图 |
| 选卡 1-1 无需 | chooser.enabled=false | 自测 |
| 1-1 Ready 设计覆盖 | readySetPlant.enabled=true、StartReady/Set/Plant 横幅 + readysetplant 音效 + 中英字幕 | 自测/flow 30/60 帧 |
| HUD 原版坐标 | 10 槽 89+51i、1-1 单卡 x95、SunMoney(34,78) CONTINUUMBOLD14、菜单(681,-10,117,46)、WaveMeter(600,575)/字(638,589) 出僵尸后 | 自测/截图 |
| 阳光飞行 | 飞向(15,0)，每 tick 剩余 delta 1/21，距离<8 才加钱 | 自测/GUI 帧 |

## 8. 验收命令（1-1 切片时期；命令仍可复用）

```powershell
# 编译/测试
dotnet build PVZGodotZP.csproj
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj

# LevelScene 自测（GUI，800x600）
& $env:GODOT_BIN --path . --resolution 800x600 -- \
  --scene=res://src/Scenes/LevelScene.tscn --selftest

# 完整标题→Adventure→1-0→LevelScene→1-1 战斗（30/60 fps；capture 10 fps）
& $env:GODOT_BIN --path . --resolution 800x600 -- \
  --scene=res://src/Scenes/TitleScene.tscn \
  --startup-ready --startup-auto-click=0.8 \
  --startup-auto-adventure --startup-auto-adventure-delay=0.8 \
  --auto-demo --max-fps=30 \
  --capture-dir=shots/flow30 --capture-fps=10 --capture-seconds=56
```

可选选卡/Ready 用 `shots/level_1_1_optional.json` 覆盖 + `--auto-chooser`：
`--level-file=shots/level_1_1_optional.json --start-tick=6000`（选卡等待），
`--start-phase=ready --auto-chooser`（READY）。1-1 与 1-2 均按用户要求启用 Ready 设计覆盖（同一数据字段/时间线/音效；原版首通 level<=2 无 Ready）。`reward` 的通用字段见 `LEVEL_FORMAT.md` §10，掉落/Award/解锁全部由 `reward.kind`/`seedId`/`seeds`/`nextLevel` 派生。

历史验证原文（1-1 切片时期，数字已过时；当前测试数以 `dotnet test` 为准）：`dotnet test` 130/130；`LevelScene --selftest` 56/0；flow30r13/flow60r13 各 558 帧，Intro 21.96–27.87（camera 6000ms，含 1000t 街道停），Battle 32.3–56.0s。价格用 source-composed packet；小推车 EASE 入场、front≈-15、底对齐 rowY+42、大部分屏外；教程 PICK_UP→PLANT→REFRESH→PICK_UP→COMPLETED（400/99，hints 不循环）；Ready 中/英单一语言；SOD 原版 roll clip，粒子在卷草，战斗无残留；WaveMeter 原版资源。

## 9. 边界（以下为 1-1 切片时期的历史边界；当前以能力表为准）

> 这些条目保留了当时的范围说明，后续轮次已扩展（例如更多关卡与角色已可路由/已实现）。当前待迁移关卡、已实现角色与范围外项目只看 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md)。

- 旧 BattleScene/Simulation 已删除；`LevelSceneRoute` 由数据能力派生（v3 + implemented handler + 可解释），不再有 ID 白名单。v2 的 1-3..5-10 以及未实现 handler 的关卡进入 LevelScene 后显示“关卡重建中”。
- 选卡 UI 是程序化简化面板，不是原版 Selector 美术；1-1 不使用。
- 战斗只覆盖 1-1 的 P_01/Z_01；其余植物/僵尸组件虽在 actors.json，但未逐关接入。
- 出怪/阳光/冷却公式来自数据与已知常量；逐帧 source 校准留给后续。
- 1-0 overlay 属于已验收 A 类，保留其旧街道段代码但 handoff 模式下不执行；新 LevelScene 不再使用这段表现。
