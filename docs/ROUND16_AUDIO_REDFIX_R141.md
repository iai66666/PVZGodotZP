# Round16 音频旧红修复（r141，HEAD a6f84d3）

> 日期：2026-12-24（+08:00）。任务来源：lead Round16；审计：`docs/INDEPENDENT_REVIEW7_MECHANISM_R141.md` §0/§4（audio 派 R7 旧红）。
> 快照：HEAD `a6f84d34b7186a8faccad325cae6a758595e3d40`，开工时 worktree 干净（之后其他代理并发改的文件不属本轮）。
> 本席只改：`src/UI/Audio/AudioDirector.cs`、`src/Dev/FoleyLiveProgressR50Probe.cs`、docs。不 commit。

## 0. 结论

| 项 | 修前 | 修后 | 说明 |
| --- | --- | --- | --- |
| `AudioRngR45Probe` | 33 checks / **1 fail**，exit1 | **33/0，exit0**（连跑 3 次） | 3 个 W4 cue 缺在 `AudioDirector.Cues` 诊断表；已按 `FoleyCueTable` 登记 |
| `FoleyLiveProgressR50Probe` | 20 checks / **4 fail**，exit1 | **20/0，exit0**（连跑 3 次） | 探针硬写 300ms pause / 自愈采样 >0.05s 的墙钟假设；**非产品 bug**，改为等真实 voice 播完 |

- build：exit0，**0 errors**（108 既有 warnings）。
- Core：**1860 passed / 0 failed / 0 skipped**，exit0。
- `--validate-data`：exit0，`LEVELS OK levels=50 … crossIssues=0`。
- CoordinateGate：PASS（189 files）；LevelIdGate：PASS（170 files）。
- 1-1 selftest：隔离 APPDATA **239 pass / 0 fail**，exit0；未隔离 APPDATA 会因**共享 user:// 的 menu_settings auto_collect=true** 得到 237/2（见 §3.1，非产品）。
- 日志全部在 `D:\all\项目\PVZGodotZP\work\r16-*`（见 §4）。

## 1. AudioRngR45Probe：33/1 → 33/0

### 1.1 修前复现（HEAD a6f84d3）
- `work/r16-audio-rngr45-before.log`：`AUDIORNG45 FAIL r45 all 73 catalog cues registered in AudioDirector.Cues with exact type/candidates/pitchRange/preCore/0dB | bad=[vase_breaking:missing,pogo_zombie:missing,magnetshroom:missing]`，`AUDIORNG45 SUMMARY checks=33 failures=1`，exit1。
- 静态对比 `FoleyCueTable.ByCue` 73 项 vs `AudioDirector.Cues`：仅这 3 个缺失（其余 70 全有）。

### 1.2 判定：三行均为既有的**原版 Foley 行**，资产已就位，仅漏登记 diagnostics map
| cue | FoleyType (PvzpFoley enum) | pitchRange | 候选（FoleyCueTable） | 资产 | 原版调用 |
| --- | ---: | ---: | --- | --- | --- |
| `vase_breaking` | **35** `FOLEY_VASE_BREAKING` | **−5** | vase_breaking.ogg，1 候选 | startup_slice/sounds/vase_breaking.ogg，11,776 B | 4-5 `Challenge::ScaryPotterOpenPot` 3919 PlayFoley(FOLEY_VASE_BREAKING)（`FoleyCueTable.cs:167,183-185`） |
| `pogo_zombie` | **26** `FOLEY_POGO_ZOMBIE` | **4** | pogo_zombie.ogg，1 候选 | 10,763 B | `Zombie::UpdateZombiePogo` pc==5 PlayFoley(FOLEY_POGO_ZOMBIE)（`FoleyCueTable.cs:81-82,280-281`） |
| `magnetshroom` | **42** `FOLEY_MAGNETSHROOM` | **2** | magnetshroom.ogg，1 候选 | 31,126 B | `MagnetShroomAttactItem` PlayFoley(FOLEY_MAGNETSHROOM)（`FoleyCueTable.cs:84-85,282-283`） |

- 三行均 `PitchBeforeCore=true`、0 dB、flags 0（非 loop）。
- 缺失只影响 `Cues` 旧诊断表：实际 `PlayCueWithBoardRandom`/`PlayCue(string)` 路径本先查 `FoleyCueTable`，所以 CueLog 里的名字本来就记录，且共享 RNG 的 pitch/候选抽取原本也正确；R45 的 exhaustive metadata 检查挂在这张表。

### 1.3 修
- `src/UI/Audio/AudioDirector.cs` 889-898：在 `Cues` 末尾加
  - `["vase_breaking"] = Foley("vase_breaking"),`
  - `["pogo_zombie"] = Foley("pogo_zombie"),`
  - `["magnetshroom"] = Foley("magnetshroom"),`
- `Foley(..)` 工厂直接读 `FoleyCueTable`：候选序列/ PitchRange / PitchBeforeCore / FoleyType / 0 dB 完全一致（与其它 Foley 行同一入口）；没有复制魔法数，也没改资产或事件调用。
- 修后：run1 `work/r16-audio-rngr45.log`、run2 `work/r16-audio-rngr45-run2.log`、run3 `work/r16-audio-rngr45-run3.log` 均 **`SUMMARY checks=33 failures=0`，exit0**。probe 的 CueLog 场景（resume 后 hit 恰一条、replay 期间 CueLog 空）全部通过。

## 2. FoleyLiveProgressR50Probe：20/4 → 20/0（**探针墙钟假设，不是产品 bug**）

### 2.1 修前复现（`work/r16-foleylive-r50-before.log`，exit1）
- `M2 SNAP … posN2=0.282 tickImplied=0.025 …`（0.755 s 的 FOLEY_PLANT clip）。
- `M2 REPLAY ok=True … replayMs=3 … normalPos=0.282 resumedPos=0.285 posDelta=0.004` —— **normal 与 resumed 一致**（差 4 ms）。
- `M2 AFTER-SECOND-PAUSE nEnd=False rEnd=False candN=True candR=True pendN=False pendR=False` —— 两个 voice 都**没结束**（不是一真一假的 split），且在暂停起点都被正确标为 PauseCandidate。
- 随后 3 项失败全部级联：M2 next plant（并未 PendingRelease → guard 拦，无 released/started）、CHAIN（rem72 不是 75）、legacy migration self-heal（`pos=0.008` 小于 0.05，但 `HasRecordedProgress` 已真）。

### 2.2 根因
- 探针 `M2` 在 `GetTree().Paused = true` 后**写死等 300 ms**，并断言两个 voice 都已结束。真实 voice 原版语义是“暂停仍播（SFX 不停）”，所以它需要的是**剩余真实播放时长**。
- 本次 `ReplayMidlevelSnapshot` 仅 3 ms（历史通过日志约 270 ms）：M2 捕获时 voice 实际已播 0.282 s，剩余约 **0.473 s**；300 ms 不够 → `nEnd=False/rEnd=False`。历史 270 ms 时 replay 期间 wall time 让恢复点/正常点都走到 ~0.55 s，300 ms 才足够。
- 这不是“修复回退”：resumed 与 normal 的 hash/tick（`tick=4/4`，hash 相同）、`posDelta=0.004`、candidate 与 pending 行为完全一致；只是探针对 “replay 耗时” 做了墙钟假设。
- `legacy migration self-heal` 同因：replay 3 ms 后恢复的 paused voice 刚起播（实测实际位置 0.008 s），立刻重捕获自然 <0.05；自愈字段（measured progress/PausedAtCapture/PauseCandidateAtCapture/timestamp）已经正确出现。

### 2.3 修（只改探针 wait，不改产品、不放松关系断言）
1. `src/Dev/FoleyLiveProgressR50Probe.cs` ~286-299：M2 第二次 pause 的固定 `WaitUntil(ps2b, 300)` 改为**等两个真实 AudioStreamPlayer 都 `.Playing==false`，上限 1200 ms**（约 1.6 个 clip 长）。若产品错误地冻结 voice/永不结束，会超时仍 fail；没改 “both ended / candidate 相同 / pending 相同” 的断言。
2. 同文件 ~401-407：synthetic r48 的 legacy replay 后、重捕获 `healSnap` 前 `await WaitUntil(healWait0, 120)`，让真实墙钟把 measured position 从 0.008 推到 >0.05 s（仍在 0.755 s clip 内）；没有改 `>0.05`、`HasRecordedProgress`、paused/candidate 的检查。
3. 其余断言（包括 M2 next / CHAIN / legacy 的 RNG/journal/pool 等价）一分未改。

### 2.4 修后
- run1 `work/r16-foleylive-r50.log`：`M2 REPLAY … replayMs=3 … posDelta=0.004`，`FOLEYLIVEPROGRESS50 SUMMARY checks=20 failures=0`，exit0。
- run2 `work/r16-foleylive-r50-run2.log`、run3 `work/r16-foleylive-r50-run3.log` 同样 **20/0，exit0**。
- 即修复后 replayMs 仍约 3 ms，但测试通过 → 证明不再依赖 replay 耗时。

## 3. 回归

| 项 | 命令 | 结果 | 日志 |
| --- | --- | --- | --- |
| build | `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0，0 errors，108 warnings | `work/r16-build.log` |
| Core | `dotnet test tests/PVZGodotZP.Core.Tests/... --nologo -v q` | **1860 passed / 0 failed / 0 skipped**，exit0 | `work/r16-core.log` |
| validate | `godot --headless --path . -- --validate-data` | exit0，`LEVELS OK levels=50 … crossIssues=0` | `work/r16-validate-data.log` |
| CoordinateGate | `pwsh tools/fidelity/CoordinateGate.ps1` | PASS（189 files） | 命令输出 |
| LevelIdGate | `pwsh tools/fidelity/LevelIdGate.ps1` | PASS（170 files） | 命令输出 |
| 1-1 selftest（隔离 APPDATA） | `godot --headless --path . -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | **239 pass / 0 fail**，exit0 | `work/r16-selftest-1-1-isolated.log` |
| AudioRngR45Probe | `godot --headless --path . res://src/Dev/AudioRngR45Probe.tscn` | **33/0** ×3，exit0 | `work/r16-audio-rngr45*.log` |
| FoleyLiveProgressR50Probe | `godot --headless --path . res://src/Dev/FoleyLiveProgressR50Probe.tscn` | **20/0** ×3，exit0 | `work/r16-foleylive-r50*.log` |

### 3.1 1-1 selftest 237/2 与 239/0 的差别（已查明，非产品）
- 不隔离 APPDATA 跑：237 pass / 2 fail，失败仍是 `sun click starts flight without adding` 与 `r14 snapshot captures Battle tick/sun/plant/actions and JSON round-trips`。日志 `work/r16-selftest-1-1.log`（复跑 `-run2.log` 同）。
- 共享 user://（`%APPDATA%\Godot\app_userdata\PVZGodotZP\menu_settings.cfg`）里存着 `[gameplay] auto_collect=true`（及 `widescreen16x9=true` 等），selftest 的太阳点击/快照期望是在默认手动收集下写的，自动收集会在点击前把它收掉 → 2 项失败。
- 把 `APPDATA` 指向空临时目录后同一 HEAD/同一构建/同一命令 → **239 pass / 0 fail, exit0**（`work/r16-selftest-1-1-isolated.log`）。与 lead 报告 239/0 一致；我们的代码没有改 selftest 或收集逻辑。

## 4. 改动文件 / 日志

- 生产：`src/UI/Audio/AudioDirector.cs`（+10 行：Cues 3 个 Foley 入口 + 证据注释）。
- 探针：`src/Dev/FoleyLiveProgressR50Probe.cs`（仅 M2 pause 有界等 voice 结束 + legacy self-heal 前 120 ms；+16/- 行）。
- 文档：本文件；`docs/AUDIO_W4_R141.md` 末尾加 r16 指向。
- 日志：`work/r16-audio-rngr45-before.log`、`work/r16-audio-rngr45.log`、`-run2.log`、`-run3.log`；`work/r16-foleylive-r50-before.log`、`work/r16-foleylive-r50.log`、`-run2.log`、`-run3.log`；`work/r16-build.log`、`work/r16-core.log`、`work/r16-validate-data.log`、`work/r16-selftest-1-1*.log`。
- 不 commit；未改任何关卡 JSON、RNG、foley 规则或资产。

## 5. 边界

- 本报告只关闭 Round16 点名的两个音频旧红；R7-01/R7-02 与本轮无关，未动。
- 两次探针均 headless（Dummy audio / 状态层）；不是人耳波形验证。
- selftest 必须隔离 APPDATA（FIDELITY_GATES 已要求）；未隔离时共享设置会污染，不是发布阻断。
