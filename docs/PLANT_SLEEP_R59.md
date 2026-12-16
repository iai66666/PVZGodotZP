# r59 / R57-A04 — 夜性植物白天 SetSleeping 的共享 RNG 与睡眠表现

- 树：`tree-5d470a7717e64da6`；实施基线：`528e1f8`；本代理只用窄 apply_patch 保留并发 hunks（lead 汇总提交在 c6af0a7，尾随 probe 扩展见工作区提交）。
- 范围：白天/夜性植物（原版 `Plant::IsNocturnal`）在 `PlantInitialize` 的 `SetSleeping(true)`；不改夜关正常抽取。
- 通用数据：`ActorDefinition.Nocturnal`、`ActorDefinition.PlantSleep`（`PlantSleepDefinition`）；代码没有 actor/legacy/level id 分支。

## 原版依据

- 本地 EN 1.0.0.1051：`FUN_0045db60` PlantInitialize 先 body rate → blink，然后 `ghidra_r21_plantall.txt:868-876` 调用 `FUN_0045e860(1)`（仅夜性植物且 `!StageIsNight`），之后才是 launch/first-sun counter 与 switch 尾的位置抖动（`:1032-1062`）。
- 本地 `FUN_0045e860`（`ghidra_r21_plantall.txt:1222-1316`）：入睡建立 `REANIM_SLEEPING`（`reanim/Z.reanim`），`animRate = RandRangeFloat(6,8)`，`mAnimTime = RandRangeFloat(0,0.9)`；唤醒移除 sleep reanim，body 切回 idle；若 body `mAnimRate < 2` 且 `IsInPlay()` 再抽 `RandRangeFloat(10,15)`。
- GOTY `Plant.cpp:187-188`、`533-603`、`5081-5094`（IsNocturnal）；`Plant::SetSleeping` 偏移：基础 `(mX+50,mY+40)`，Fume `+12 X`，Scaredy `-20 Y`，Gloom `-12 Y`；body 有 `anim_sleep` 时保留 PlantInitialize 的 mAnimRate/时间并 `StartBlend(20)`，无 sleep track 才固定 mAnimRate=1.0；`EndBlink()` 只移除活动 blink，不重置 countdown。

## 共享 RNG 顺序（白天、在场上、非 preview）

```
body rate RandRangeFloat(10,15)            [仅 body reanim]
blink countdown 400 + Rand(400)           [仅 body reanim + Blink data]
sleep animRate RandRangeFloat(6,8)        ← r59 新增，共享 board RNG
sleep mAnimTime RandRangeFloat(0,0.9)     ← r59 新增，共享 board RNG
component OnSpawn: launch Rand(launchRate+1) / Sun first counter RandRangeInt(300..1250)
switch 尾: pea 15..20 / Potato 固定12 / nut blink + switch tail rate/blink overrides
Puff Rand(10)-5 X, Rand(6)-3 Y / Sun Rand(10)-5 X, Rand(10)-5 Y   (r58)
```

夜关不走 `SetSleeping`：无这两笔；`Sleeping=false`、`SleepAnimationRateFps=0`、`SleepReanimX/Y=0`；`PlantRngR58Probe` 30/30、`PlantRateRngR57Probe` 38/38、`PlantRateRngR56Probe` 44/44 全部按原期望通过。

## 数据字段（`PlantSleepDefinition`，10 个 `nocturnal:true` 植物）

- 已实现 7 个：`P_09 Puff`、`P_10 Sun`、`P_11 Fume`、`P_13 Hypno`、`P_14 Scaredy`、`P_15 Ice`、`P_16 Doom`。
- 原版列表中的 dataOnly：`P_25 Sea`、`P_32 Magnet`、`P_43 Gloom` 也声明了相同 `nocturnal/plantSleep` 数据；没有 reanim body 时行为只消耗两笔并置 Sleeping（与通用规则一致），不增加玩法范围。
- `sleepAnimation=anim_sleep`、`idleAnimation=anim_idle`、`sleepReanim=Z`、`sleepReanimAnimation=anim_all`（Z.reanim 无 anim_*，加载器回退 `anim_all`）、`reanimZOffset=2`、`reanimRate 6..8`、`reanimStart 0..0.9`、`hasSleepTrack=true`、`noSleepTrackRateFps=1`、`wakeRateThresholdFps=2`、`wakeRate 10..15`。
- `reanimOffsetX/Y` 每株落数据：Puff/Sun/Hypno/Ice/Doom `(50,40)`，Fume `(62,40)`，Scaredy `(50,20)`，Gloom `(50,28)`；Sea/Magnet 默认 `(50,40)`。

## 行为/表现

- `ActorSimulation.Spawn` 在 blink 后、component `OnSpawn` 前调用 `PlantSleepRules.BeginPlantInitialize`。
- `PlantSleepRules.SetSleeping(actor, bool, host)` / `WakeUp`：幂等；`mIsAsleep==target || !IsAlive` 直接返回不抽；入睡两笔；唤醒仅在 body 被无 sleep-track 分支压到 `<2fps` 且 in-play 时抽 10..15；成功唤醒清掉 sleep 字段。
- Zzz 绝对位置在入睡时按当时的 `X/Y` 存 `SleepReanimX/Y`（Puff/Sun 的 switch 尾抖动之后不会移动它；这正是原版 AddReanimation 的坐标），`PlantActor` 用 `State-finalXY` 计算本地偏移。
- `PlantActor`：睡时 body `anim_sleep` 用 `BodyAnimationRateFps`（不是定义 fps 12），`StartBlend(20)`/保留归一化 mAnimTime；醒来回 `anim_idle`/状态动画读取唤醒后的 body rate；`Z` 用独立 `ReanimPlayer`（`SleepReanimation`，`ZIndex=2`，`AutoAdvance=false`，由 `OnSimulationTick` 每 100Hz `Advance(0.01)`，初始 frame = `SleepAnimationStartTime*(FrameCount-1)`，fps=`SleepAnimationRateFps`）。资源缺失时只报警并保留 body anim_sleep，不崩溃。
- 受击/被啃/铲除/死亡不调用 SetSleeping 也不抽 RNG；睡着的 Hypno 被正常吃掉不魅惑（现有全流程测试），显式唤醒后 Charm 正常；睡着的 Ice/Doom 不触发 special，显式唤醒后才开始原倒计时。
- 舞台 `StageIsNight` 是关卡常量；不再每个 tick 用 `IsNight` 重算 `Sleeping`，所以不会“翻夜自动醒”（已更新 `NightPlantsAR54Tests` 并按原版用显式 `SetSleeping(false)` 代表 Coffee Bean 的终点）。Coffee Bean 仍是 dataOnly/未实现，`mWakeUpCounter` 倒计时不在本次范围。

## 本地素材（assets_local 忽略，当前工作区已安装）

- `assets_local/generated/startup_slice/reanim/json/Z.json` 与 `.../textures/reanim/Z.png`
- `assets_local/generated/battle_all/reanim/json/Z.json` 与 `.../textures/reanim/Z.png`
- 来源：`work/pvz_research/asset-pipeline/out/reanim_all/Z.json`（sha256 `739f526e…7a87`）、`work/pvz_research/asset-pipeline/en/reanim/Z.png`（sha256 `0ba928de…581`）；单 cel 30×34，12fps，17 frames，3 tracks。
- 可复现安装：把上述两个文件复制到两套 bundle 对应目录（Z.json 的 `images.IMAGE_REANIM_Z = reanim/Z.png`）。未改写任何受版本控制的原版素材。

## 验证（本工作区）

- `dotnet build PVZGodotZP.sln`：0 errors（并发 blink 改动同在）。
- `dotnet test tests/PVZGodotZP.Core.Tests ...`：823 passed / 0 failed（含新增 11 个 `PlantSleepR59Tests`）。
- `Godot --headless --path . res://src/Dev/PlantSleepR59Probe.tscn`：**58/58**，exit 0。覆盖真实 `LevelRuntime+TryPlant` 7 株白天、Zzz/ anim_sleep 率/原点/起始帧、5 tick Z 动画、7 株夜关旧序列、显式唤醒（含 Sun/Scaredy 的 stateAnimations 恢复）/再入睡、真实铲除、白天中局快照 replay（live/replay hash `35A71DC8A8549669`，再 20 ticks 仍同 hash/digest）。
- 回归：`PlantRngR58Probe` 30/30、`PlantRateRngR57Probe` 38/38、`PlantRateRngR56Probe` 44/44、`BlinkClipsR58Probe` 240/240、`NightPlantsAR54Probe` 34/34、`NightPlantsBR54Probe` 42/42、`NightShadowR56Probe` 50/50。
- 截图证据（临时窗口探针，已删除源码）：`work/r59-sleep/logs/sleep_day_visual.png`，可见 Puff/Sun/Scaredy 白天睡姿与各自头顶 Zzz。
- 日志目录：`work/r59-sleep/logs/`（`PlantSleepR59Probe.log`、`PlantRngR58Probe.log` 等）。
