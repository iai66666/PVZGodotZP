# W4 音频基础 r141 — 浓雾 Rigor Mormist / Cerebrawl / Stormy Night Foley

> 任务：`tree-cfd2d76d909797a1` / `w4-level-4-1-audio`（实现子代理 w4-audio-music）。
> 范围：第四大关的音乐/天气音效**基础**——FOG 曲的分层资产、`music_schemes.json`、通用 scheme1 burst/loop 的验证与两处原版差异修复、4-5 Cerebrawl 单曲、4-10 雨雷 Foley 行与资产、4-1 first-time Dave 的音乐路径验证、证据卡。
> 不改关卡 JSON、fog、actors41 角色逻辑；不改任何旧音乐/音效文件（只新增文件）；不 commit，留工作区。
> 状态：音频基础 implemented + 制作自审完成；**天气状态机（LevelRuntime）不在本轮实现**（只给原版 timing/证据）；三遍独立验证未做。

## 0. 给 lead 的结论

1. **FOG 曲（MUSIC_TUNE_FOG_RIGORMORMIST）已可放**：`mainmusic.mo3` subsong 6，原版 `PlayMusic` 从 order 125（0x7D）起播，模块 restart order 126。实测（mptrender 逐帧扫 order）：
   - order 125 起点 = 0，长度 **96,320 样本 = 2.184126984 s**（order 126 起点即 loop start）；
   - order 126..150 共 25 个 order，每个 **192,640 样本 = 4.368253968 s**；order 150 结束后在 **4,912,320 样本 = 111.390476190 s** 回到 order 126；
   - 交付 OGG 从 order 125 开始、长 4,912,320 帧，`LoopOffsetSeconds=2.184127`，循环体 4,816,000 帧 = 109.206349206 s。
   - 4-1.json 已（lead）改为 `music.track="fog_rigormormist"`、`music.loopOffsetSeconds=2.184127`。**4-2..4-4、4-6..4-9 的 JSON 迁移时同样必须用 `fog_rigormormist` + `2.184127`**；`0` 会从 order125 的 intro 处错误重播。
2. **三通道切分按原版 A 证据**（`SetupVolumeForTune @0x45A6C0`，Fog tune 4）：melody=0..15，drums=16..22，hihats=23，channels 24..29 **恒 0**。已出 3 个 44.1 kHz stereo OGG 到 `assets_local/generated/startup_slice/sounds/bgm_layers_fog/`。全通道 24..29 solo 全程 peak=0；三层和与 full 最大误差 1.21e-6。
3. **`music_schemes.json` 新条目 `fog_rigormormist` scheme 1**（dir=`bgm_layers_fog`，main=`melody.ogg`，stems drums.ogg/hihats.ogg），`loopOffsetSeconds=2.184126984`，`burstMarksSeconds` 52 点（每 32 行 = 2.184126984 s，最后 = 111.390476190 = 文件总长）——这是原版 scheme1 的 32-row mark 口径，也是既有 day/pool 的接法。
4. **通用 scheme1 实测发现并修复两处原版差异**（对所有 day/pool/fog 生效）：
   - 层增益没乘 song volume：原 `SetLayerVolume(drums, gain)` 把 drums/hihats 设成绝对 0 dB，melody 是 `state.VolumeDb`=-6 dB → 层比原版高 6 dB。已改为 `baseLinear × channelGain`（与 scheme2 的 `ApplyNightBurstVolumes` 一致；原版 `SetupVolumeForTune` 设的是通道相对音量，`SetMusicVolume→MusicInterface::SetVolume` 另乘）。
   - scheme1 drums 50-tick fade 起始早 1 tick：原版 order 变化这一 tick 还写 `aDrumsVolume=1.0`（`OFF_QUEUED` 分支先赋值，之后切 FADING/counter=50），下一 tick 才 49/50。已按原版把起始 tick 调回 1.0。
   - 对应更新了旧探针的期望（`R118PoolAudioProbe` 的 LayerLinear 改为按 `CurrentMusic.VolumeDb` 归一 + ON 时绝对=base；`NightMusicR60Probe` day 回归改 -6 dB）。`NightMusicR60Probe` 重跑 36/0，scheme2 未破坏。
5. **4-5 Cerebrawl**：原版 order 0xB1=177，subsong 10（start 176 / restart 177）。实测从 order 177 起：边界 0,740544,1481088,2221632,2644800,3491136，回绕 **4,337,472 样本 = 98.355374150 s**。全 30 通道 full mix、`LoopOffset=0` 的单曲已交付 `bgm/cerebrawl.ogg`（无 music_schemes 条目，不走 burst）；迁移时 4-5 用 `music.track="cerebrawl"`, `loopOffsetSeconds=0`。
6. **4-10 Stormy Night**：原版 `StartGameMusic` 在 `IsStormyNightLevel()` 分支 **`StopAllMusic()`**（无战斗 BGM）；intro 阶段仍是 CutScene 的音乐分支（`chooseyourseeds`，有 Dave 时 `crazy_dave`；4-10 是 Dave 1101 → `mCrazyDaveTime>0` → crazy_dave）。本轮已新增原版 `rain.ogg`/`thunder.ogg`（byte-identical）并注册 Foley 行（`rain` type 49, pitch 0, loop=true；`thunder` type 17, pitch 10）。**LevelRuntime 的 storm 状态机未实现**（给 lead 的 timing 见 §6）。
7. **4-1 first-time Dave 801 intro 的音乐已被现有通用 Dave 路径正确处理**（未改数据）：实际 `LevelScene` 4-1 启动——first-adventure profile → variant `first-801`、`DaveMusicOverrideActive=true`、`Audio.LastMusicTrack="crazy_dave"` loop 0 start 0；replay profile → 无 override → `chooseyourseeds` loop 3.598844。原版 `CutScene.cpp:921-931,1562`。
8. **r141 follow-up（lead 整合发现）：层启动同步竞态已修**。`PlayMusic` 原先先 `_music.Play()` 再在 `StartLayers` 逐个 `LoadMusicStream`+创建 player+`Play`；首次加载/建节点耗时让 drums/hihats 晚一个 AudioServer mix block（4096 frames = 92.9 ms @44.1k）甚至只掉一轨（实测 main=1.025 drums=1.025 hihats=0.932 / main=1.025 drums=0.932 hihats=0.932）。现在 `PrepareLayers` 启动前预载所有层 stream 并创建 player；`AudioServer.Lock()` 内 `_music.Play(startAt)` → 读主 player 当前位置（若在 [startAt,startAt+0.5) 则用 mainNow 对齐）→ `StartPreparedLayers` 全部层 `Play(layerStartAt)` → finally `AudioServer.Unlock()`。主与所有层在同一 mixer block、同一 from_position。**实测 R141AudioProbe 连跑 3 次 67/0（syncTries=1；main=0.746 drums=0.749 hihats=0.749；drums join tick 148 pos 2.232018），NightMusicR60Probe 36/0，R118PoolAudioProbe 真窗 24/0（含四流同步检查）**。

## 1. 原版证据（版本/哈希）

- EN 1.0.0.1051 解包版 `samples/popcapgame1_p1.exe` 3,007,800 B，SHA-256 `F5D947BBC9A9CD7A1ECB137890203DF5166F6CCB8A651E22F87E6BC83B43388A`。
- `mainmusic.mo3`：`work/pvz_research/asset-pipeline/en/sounds/mainmusic.mo3`，SHA-256 `AFBD1A0CD7FD9E641A425355B6560EB9BF25BF901E99F163AB3BB1C37DB49F59`。
- 参照实现 `work/pvz_research/_src/PvZ-Portable` HEAD `d8be0dc0223d95e0758337a4bf2f091cc1441bfd`；`Lawn/System/Music.cpp` SHA-256 `CCB6E2B5197742610405559436E2FA0251CBA72F2CFCB3A9093443287FF29372`。**PvZ-Portable 是 community reimplementation（GOTY 口径），不是原版反编译**；A 级原版锚点单列。
- 本地原版静态证据（已在 `work/pvz_research/rebuild/source-r2.md §7.1` 记录）：`SetupVolumeForTune @0x45A6C0` 设 30 条通道音量；Fog tune4 主 0..15、鼓 16..22、镲 23。
- 本轮直接读 EN 1051 exe 的 Foley 表 `0x69fad0`（stride 0x34）：row 17 type17 pitch 10.0 flags 0 count1；row 49 type49 pitch 0.0 flags 0x05 count1（`work/pvz_research/audio-w4/read_fog_foley_rows.py`）。PvZ-Portable `PvzpFoley.cpp:50,82` 给出候选 `SOUND_THUNDER`/`SOUND_RAIN`；flags 5 = LOOP|MUTE_ON_PAUSE（`source-r5.md:272-284`）。

| 原版函数/文件 | 行号 | 常量/分支 | 备注 |
| --- | ---: | --- | --- |
| `Music.cpp::SetupVolumeForTune` | 103-157 | FOG: `aMainEnd=15`; drums 16..22; hihats 23; 其余 0；31-156 循环 30 track 写 volume | 对应 A 0x45A6C0 |
| `Music.cpp::PlayMusic` | 282-287 | FOG: `theOffset=-1 → 0x7D (125)`; `PlayFromOffset(MAIN, offset, 1.0)` | subsong 6 |
| 同上 | 317-322 | CEREBRAWL: `theOffset=-1 → 0xB1 (177)` | 单曲 full mix |
| `Music.cpp::UpdateMusicBurst` | 382-539 | scheme1 = DAY/POOL/FOG/ROOF (390-392); ≥10 zombies→STARTING (409-411); 400 tick STARTING, counter==100 queue drums (413-427); ON 800 (449-470); FINISHING 800 (471-478); drums ON_QUEUED/ON/OFF_QUEUED/FADING 50 tick (494-526); `SetupVolumeForTune(tune, drumsVolume, fadeTrackVolume)` 528-531 | scheme2 是 NIGHT，另案 |
| `Music.cpp::MusicUpdate` | 541-559 | 暂停时不更新 burst (555-558) | 现有 TickMusicBurst(paused) 已照 |
| `Music.cpp::StartGameMusic` | 570-601 | 584-585 Stormy→`StopAllMusic()`；586-587 ScaryPotter→CEREBRAWL；588-594 night&&pool→FOG | 4-10 无战斗 BGM |
| `Music.cpp::StopAllMusic` | 188-215 | 清 tune/file state/counter | |
| `CutScene.cpp::StartLevelIntro` | 780 (801), 828-835, 921-923, 931 | 4-1 first-time `mCrazyDaveDialogStart=801` → `mCrazyDaveTime>0` → `TITLE_CRAZY_DAVE_MAIN_THEME`；否则 `CHOOSE_YOUR_SEEDS` | probe 实测 |
| `CutScene.cpp` | 1560-1562 | Dave 离开后 `ChooseSeedsOnCurrentLevel()` → `CHOOSE_YOUR_SEEDS` | 现有 DaveLeave 793 同义 |
| `Challenge.cpp::InitLevel` | 124-129 | Stormy: state=FLASH_2, counter=100, `PlayFoley(FOLEY_RAIN)` | |
| `Challenge.cpp::StartLevel` | 200-204 | Stormy: state=FLASH_1, counter=400 | |
| `Challenge.cpp::UpdateStormyNight` | 1712-1762 | 暂停 1714-1724；thunder 条件 1726-1731；WON / 非 PLAYING / PLAYING 分支 1735-1760 | §6 draft |
| `Board.cpp::DisposeBoard` | 271 | `StopFoley(FOLEY_RAIN)` | 离场停雨 |
| `ContinueDialog.cpp::RestartLoopingSounds` | 137-142 | Stormy/RainingSeeds 恢复时 `PlayFoley(FOLEY_RAIN)` | |
| `PvzpFoley.cpp` / local Foley 表 | 50,82 / 0x69fad0+17*0x34,+49*0x34 | THUNDER 17 pitch10 flags0；RAIN 49 pitch0 flags5 | 候选 SOUND_THUNDER/SOUND_RAIN |
| `Music.cpp::PlayFromOffset` / `SexyAppBase::SetMusicVolume` | 217-230 / 3439-3444 | channel volume 是相对增益；`SetVolume(mMusicVolume)` 全局再乘 → **song volume × channel volume** | r141 scheme1 修正依据 |

## 2. 植吧 / 轨道读本 / wiki 检索记录

- 直接对 23 页 PDF `work/pvz_research/贴吧轨道读本提要V3.0.离线第叁版.pdf` 逐页 `pypdf.extract_text` 检索（脚本 `work/pvz_research/audio-w4/tieba_audio_search.py`）：`音乐,BGM,鼓,浓雾,暴风雨,雷声,雨声,音效,Rigor,Cerebrawl,Scary` **全部 0 命中**；`雨伞` 仅第 16 页“第10波小偷降落,雨伞保护”，是雨伞/小偷不是天气雨。提取文本 `tieba_track_reading.txt`（101,749 B）同结果（`雨` 仅第 1488 行同句）。
- wiki.gg `Plants vs. Zombies Original Soundtrack`（https://plantsvszombies.wiki.gg/wiki/Plants_vs._Zombies_Original_Soundtrack）："#26 Rigor Mormist IN-GAME 03:59 ... This track plays during the Fog levels."；"#27 Cerebrawl IN-GAME 01:55 ... plays during the Vasebreaker and I, Zombie levels, including Level 4-5." → 仅佐证曲目/用途；专辑时长不是循环长度，以源码/渲染为准。
- wiki.gg `Level 4-10`（https://plantsvszombies.wiki.gg/wiki/Level_4-10）："a storm takes place and rain is shown, and the screen will remain dark until lightning flashes"；无 sound id/时序，以原文源码为准。
- 通用 web search 命中 discogs/musicbrainz 的 RIGOR MORMIST 曲目表，仅索引；不采用。

## 3. 实现映射（本轮改/加的文件）

| 文件 | 行 | 内容 |
| --- | ---: | --- |
| `src/Data/GameData/music_schemes.json` | 179-250 | 新 tune `fog_rigormormist`：scheme1, dir `bgm_layers_fog`, main melody.ogg, stems drums.ogg/hihats.ogg, `loopOffsetSeconds` 2.184126984, 52 marks |
| `src/Data/MusicSchemeCatalog.cs` | 74,160-161 | 可选 `LoopOffsetSeconds` 字段 + 非负/有限校验 |
| `src/UI/Audio/AudioDirector.cs` | 69 | MusicTracks 补 `fog_rigormormist`,`cerebrawl`（diagnostic list） |
| 同上 | 812-813 | Cues.register `thunder`,`rain` → `Foley(...)` |
| 同上 | 1264-1280 | scheme1 层增益 `baseLinear × burst gain`（drums/hihats/shared） |
| 同上 | ~698-720 | scheme1 FINISH drums fade：order-change tick 保持 1.0，下一 tick 起 49/50→0（50 tick） |
| 同上 | 1427-1434 | catalog `loopOffsetSeconds` 与调用方不符时 PushWarning（只告警，不改数据） |
| 同上 | 1093-1135,1527-1570 | **r141 follow-up 同步启动**：`PrepareLayers` 预载 stream/建 player（不 Play）→ `AudioServer.Lock()` 内 main.Play(startAt) + 读 main 位置 + `StartPreparedLayers` 全部层 Play(同 layerStartAt) → finally Unlock。删除旧 StartLayers |
| `src/Actors/FoleyCueTable.cs` | 103-104, 210-211 | `Thunder=17`,`Rain=49` 常量；cues `rain`(loop), `thunder`(pitch 10) |
| `src/Dev/R141AudioProbe.cs` + `.tscn` | — | 新 headless 音频探针（数据/回放/burst/loop/RNG/intro） |
| `tests/PVZGodotZP.Core.Tests/World4AudioR141Tests.cs` | — | 4 个新测试（catalog、旧三曲未扰、Foley rows、RNG plan/loop guard） |
| `src/Dev/R118PoolAudioProbe.cs` | 112-119, 252-255, 86-104 | 旧 scheme1 pool 期望改为相对 gain；follow-up 修 probe 陈旧 profile：`AdventureFinished=true`、`StorePurchases["POOL_CLEANER"]=1`（3-1 first-501/未购 PoolCleaner 会让探针卡 Intro 或走 land mower）；ON 不再比 fading main 绝对值；land mower cue 断言不绑最后 cue。真窗 24/0 |
| `src/Dev/NightMusicR60Probe.cs` | 448-454 | 旧 day scheme1 期望改为 -6 dB，“legacy absolute setter”注释更新 |
| `assets_local/generated/startup_slice/sounds/bgm_layers_fog/{melody,drums,hihats}.ogg` | — | 新文件，44.1k stereo Vorbis q7 |
| `assets_local/generated/startup_slice/sounds/bgm/cerebrawl.ogg` | — | 新文件，full mix |
| `assets_local/generated/startup_slice/sounds/{rain,thunder}.ogg` | — | 新文件，从源资产 byte-identical |

**文件明细（SHA-256 见 `work/w4-research/audio-r141/manifest.json`）**

- fog melody.ogg 2,181,248 B SHA `957EA036…4989B`；drums.ogg 1,968,278 B `4FDE1DE3…DEB23F`；hihats.ogg 1,929,150 B `CD5DAFA5…B51345D`。均 4,912,320 帧，111.390476 s，LOOPSTART=96320，LOOPEND=4912320，LOOPLENGTH=4816000，LOOPSTART_SECONDS=2.184127。
- cerebrawl.ogg 1,865,885 B SHA `BEF70D3F…5A01E2`，4,337,472 帧，98.355374 s，LOOPSTART=0。
- rain.ogg 34,279 B SHA `B1F88C38635F2D8BD780185B477C76DA848FF6ABE599A201BCDE352B4205D45F`；thunder.ogg 43,401 B SHA `E8B843D590AAD621A3D5B83879FA52332CE05482AAE7BDF134BCEA52FA8B2180`（与源完全相同）。

## 4. 渲染流程 / 复现（libopenmpt 0.8.10 → ffmpeg libvorbis q7）

脚本（会话工作区）：`work/pvz_research/audio-w4/render_fog_cerebrawl.ps1`。关键命令：

```powershell
# 逐帧 order 边界（mptrender 本轮加了 --order-boundaries / --order-times / --max-frames）
mptrender.exe mainmusic.mo3 --subsong 6 --start-order 125 --order-boundaries boundaries_fog.json --max-seconds 113
mptrender.exe mainmusic.mo3 --subsong 6 --start-order 125 --max-frames 4912320 --solo 0-15 --out melody.f32   # 16-22 drums; 23 hihats; 无 solo = all
ffmpeg -f f32le -ar 44100 -ac 2 -i melody.f32 -c:a libvorbis -q:a 7   -metadata LOOPSTART=96320 -metadata LOOPEND=4912320 -metadata LOOPLENGTH=4816000   -metadata LOOPSTART_SECONDS=2.184127 bgm_layers_fog/melody.ogg
mptrender.exe mainmusic.mo3 --subsong 10 --start-order 177 --max-frames 4337472 --out cerebrawl.f32
```

- `--order-times`（`openmpt_module_get_time_at_position` 6 位小数）给 4.366667 s/order，**与实际逐帧边界 192,640 样本（4.368253968 s/order）有约 70 样本/order 偏差**（该 API 是估计）；本交付全部用 `--order-boundaries` 的逐帧扫描值为准（`evidence/boundaries_fog.json`、`boundaries_cerebrawl.json`）。subsong 6 的 `openmpt_module_get_duration_seconds`=115.716667（subsong 从 order124 起，含未用的 order124）；本交付从 order125 起，实测 96,320（order125）+ 25×192,640（order126..150）= 4,912,320 帧 = 111.390476 s。
- `--repeat 1` 从 order 125 起实测 9,732,730 帧 = 4,912,320（先 pass：125+126..150）+ 4,816,000（下一轮 126..150）+ 4,410 尾；与 4,912,320 的 wrap 边界拟合。
- **loop 接缝 nuance**：libopenmpt 自己第 2 遍与第 1 遍只在循环起点后约 0.75 s 有差异（上一遍 order150 尾音 ring-in；500 ms 后 ~ -60 dB，1 s 后完全相同）；交付跟既有 day/pool 同法使用第一遍 126..150 的 render 做循环体（每次 wrap 都是清过尾音的稳定循环体）。接缝跳变 melody 0.0767 / drums 0.0554 / hihats 0.0002（L），无削波；未做跨接淡入淡出（原版也是重跳 order，没有 fade）。
- 未裁掉的 libopenmpt loop 后 tail（约 4,410 样本）没有写进 OGG（max-frames 精确裁）；OGG 解码帧数=4,912,320 已验。
- 通道校验：24..29 全程 solo 输出 peak=0.0（rms 0）；`all − (melody+drums+hihats) max|diff|=1.21e-6`（float32 级）；OGG 解码各 4,912,320 帧；解码三层相加 vs raw all 相对 RMS −33.8 dB（有损编码正常范围）。
- GODOT 实际回绕：`AudioStreamOggVorbis` Loop=true LoopOffset=2.184127，pitch 20× 跑 5.71 s 后位置由 110.571 → **2.252**（低于 15），证回绕到 loop offset（非 0）；之后仍在 [2.184,111.390) 内。log `probe/headless.log` LOOPWRAP 行。

## 5. 通用 scheme1 修复（原版对照）

- 原版 `SetupVolumeForTune` 每个 channel 写 `1.0/0.0` 或 burst gain 0..1；`PlayFromOffset` 只 SetSongVolume=1.0；全局 `SexyAppBase::SetMusicVolume → mMusicInterface->SetVolume`（SexyAppBase.cpp:3439-3444）另乘整个音乐。项目把“全局音乐音量”折成 `state.VolumeDb`（−6 dB），因此层应 **baseLinear × gain**。scheme2 的 `ApplyNightBurstVolumes` 已这样做；scheme1 的 `TickMusicBurst` 旧代码直接 `SetLayerVolume(..., gain)` → gain=1 时 0 dB（比 melody −6 dB 高 6 dB）。
- 修：`TickMusicBurst` 中 `baseLinear = DbToLinear(_state.VolumeDb)`，drums/hihats/shared 全部 × baseLinear（AudioDirector ~1264-1280）。
- 次差异：scheme1 FINISH 的 drums fade。原版在 OFF_QUEUED tick 已设 `aDrumsVolume=1.0`，之后才切 FADING+counter=50；下一 tick 才 49/50。旧 `Burst` 在 mark 变化 tick 立即把 DrumsVolume 设 49/50。修成 `else if` 下一 tick 才递减。probe：order-change tick drums −6.00 dB，下一 tick −6.18（49/50），+50 tick 到 −80。
- 更新旧探针（都有注释+原版行号）：R118 LayerLinear 现除以 `CurrentMusic.VolumeDb` 归一，ON 时另断言绝对=base；NightMusic day 回归的两层绝对期望由 0 → −6 dB。**没有为了变绿而改**：改前 probe 实测 hihat +50 ticks −18.06（期望 −24.06），ON drums 0.00（期望 −6），修改后全部吻合。NightMusicR60Probe 重跑 36/0（scheme2 D1/D2 oracle 未变）。

## 6. Stormy Night Foley 与状态机 draft（未写 LevelRuntime）

原版音效只有 **RAIN** 与 **THUNDER**（`SOUND_RAIN`,`SOUND_THUNDER`）；`rain_circle`/`rain_splash` 是 `REANIM_RAIN_CIRCLE`/`REANIM_RAIN_SPLASH`（Reanimator.cpp:165-166；CutScene.cpp:420-424 预载），**不是音频**，故没有造假 Foley 行。`Challenge.cpp` 中 PlayFoley 仅 3 处：122(raining seeds)/128(storm InitLevel)=RAIN，1730=THUNDER。

- RAIN：Foley type **49**，pitchRange 0，flags 0x05 = LOOP|MUTE_ON_PAUSE；单候选 `rain.ogg`（22,050 Hz mono，4.341270 s）。`FoleyCueTable["rain"]` loop=true。Loop 行跳过 10-update guard（FoleyRules）。
- THUNDER：type **17**，pitchRange 10（`RandFloat(10)` semitones 在 core 前），flags 0；单候选 `thunder.ogg`（44,100 Hz mono，4.086712 s）。`FoleyCueTable["thunder"]`。
- **未建模**：flags 的 MUTE_ON_PAUSE（对 rows 14/33/49/54/100 都存在；项目 FoleyCueSpec 只有 Loop/OneAtATime）。GamePause 会 Stop 这 5 类、恢复时重新 Play；项目当前不 Stop 任何 foley（历史 policy “SFX 不停”）。这是既有缺口，本轮未动，记录给 weather/暂停 owner。
- 状态机 draft（Challenge.cpp:117-129,200-204,1712-1762；STORM_FLASH_TIME=150 at Challenge.cpp:65）：
  - 进入 stormy：state=FLASH_2，counter=100，`PlayFoley(RAIN)` → 之后 StartLevel: state=FLASH_1，counter=400。
  - 每 100Hz tick：若 paused：counter==1 → 不递减直接 return；若 counter==150 且 state==FLASH_1 → counter=1，return。否则 counter--。
  - 若 `(counter==300 && state∈{FLASH_1,FLASH_2}) || (counter==150 && state∈{FLASH_1,FLASH_3})` → `PlayFoley(THUNDER)`。
  - counter>0 → return；否则：WON → state=FLASH_3，counter=150+RandRangeInt(−50,50)；其他非 PLAYING → NORMAL,0；PLAYING → 有 Yeti? counter=150+RandRangeInt(200,300) : `aMaxDur=Rand(2)?400:750`; counter=150+RandRangeInt(300,aMaxDur)；state=RandRangeInt(1,3)。
  - 退出：Board::DisposeBoard → StopFoley(RAIN)（Board.cpp:271）；ContinueDialog::RestartLoopingSounds → Stormy 再 PlayFoley(RAIN)（137-142）。
  - 注意这些 Rand 用共享 RNG（与原版 Sexy::Rand 相同序列），Lead 接 LevelRuntime 时要按原调用顺序消费；不要自己发明 fake 定时。
- 4-10 战斗 BGM：`StartGameMusic` Stormy 先于 Scary/Potter→`StopAllMusic`（584-585）；intro 仍 CutScene 的音乐分支：4-10 Dave 1101→`mCrazyDaveTime>0`→`crazy_dave`；没有 Dave 的 replay 走 `chooseyourseeds`。当前 4-10.json 仍是 legacy mainmusic，等 lead 迁移时 music 改“无战斗 BGM/StopAllMusic”+ intro 沿 chooseyourseeds/crazy_dave。

## 7. 验证

| 项 | 结果 | 日志/位置 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | 0 errors（92 warnings 既有） | — |
| `dotnet test tests/PVZGodotZP.Core.Tests/...` | **1677 passed / 0 failed**（最终复跑，含新 4 个 audio 测试；并发其他代理加了测试，早前为 1661/0） | — |
| Godot `--headless -- --validate-data` | exit 0，LEVELS OK levels=50 … crossIssues=0 | `work/w4-research/audio-r141/validate-data.log` |
| `pwsh tools/fidelity/CoordinateGate.ps1` | PASS 171 files | — |
| `pwsh tools/fidelity/LevelIdGate.ps1` | PASS 152 files | — |
| **R141AudioProbe headless（新，同步修复后连跑 3 次）** | **67 pass / 0 fail ×3**，exit0；`syncTries=1`、main 0.746 / drums 0.749 / hihats 0.749；drums join tick148 pos2.232018 | `work/w4-research/audio-r141/probe/headless.log`, `headless-run1..3.log`, `probe-result.json` |
| R141AudioProbe **真窗 WASAPI**（follow-up 追加） | **67 pass / 0 fail**，exit0；syncTries=1，main 0.711 / drums 0.714 / hihats 0.714 | `work/w4-research/audio-r141/probe-window.log` |
| NightMusicR60Probe headless 回归（scheme2） | 36 checks / 0 failures，exit 0 | `work/w4-research/audio-r141/nightmusic-probe/headless.log` |
| 1-1 selftest headless | lead 复跑 **239/0**；本代理早前在并发改动期间跑过 237/2（后续已不复现；与音频无关） | `work/w4-research/audio-r141/selftest-1-1.log` |
| R118PoolAudioProbe 真窗（r141 follow-up） | **24 pass / 0 fail**，exit0（800×600 WASAPI 真窗）：修探针陈旧 profile 后通过，见 §7.1 | `work/w4-research/audio-r141/pool-probe/window-r141e.log` |
| golden | 未由我重跑；`build/save-golden-run/stdout.log` 19:01 由其他代理运行：`GOLDEN SAVE SUMMARY pass=30 fail=0` | 该日志 |

**R141AudioProbe 测了什么（真实 autoload AudioDirector，headless Dummy audio，实时播放时钟确实推进）**

- 资产存在 & sha；fog route→`fog_rigormormist_layers` scheme1，layers 恰为 drums,hihats；三 OGG Loop=true, len 111.390472, LoopOffset 2.184127；初始 main −6 dB、layers −80；三流 Playing，0.7 s 后 main/drums/hihats clock 0.746 完全同步。
- BurstMarkIndex: 0→0; 2.1839→0; 2.18413→1; 4.3683→2; 109.2064→50; 111.390476+2.18413→1（回绕后相位）。
- 真实 scheme1 全程（100Hz 实时，tick=1）：trigger@10z → hihat线性 400 tick（+50 −24.06=期望；+200 −12.02）→ drums 在首个 32-row mark 硬切入 −6 dB（pos 2.232 s，另一次 2.232）→ ON 时 hihats/drums/main 全 −6.00 → ON 800 tick 后 FINISHING → hi−100 −7.16、hi−400 −12.02 → drums fade 起始 tick 仍 −6.00、下一 tick −6.18、+50 tick −80 → FINISH+800 tick OFF，main −6，drums/hi −80。与源码逐 tick 对齐；日志 `BURST …` 行。
- loop wrap：见 §4；Cerebrawl 单曲 98.355377 s Loop=true off0，TickMusicBurst 不改（state0）；4-1 first/replay intro 两 profile 实测（§0.7）。
- Stormy Foley via production `LevelAudioBridge`：`CueLog=["rain","thunder"]`；rain type49/rain.ogg/loop/pitch未抽/started；thunder 17/thunder.ogg/非loop/pitch 9.5049 在0..10/started；两次都改变共享 `Mt19937` StateHash。`ResolveSfxPath` 均可从 startup_slice 找到。
- **day/pool/fog 直接回归**：pool 4层（main/drums/hihats/shared）101.355103s Loop0；pool +50 hihats/shared −24.06、drums −80；drums join −6；ON 全 −6.00；FINISH +100 hihat −7.16、drums −6、shared −6（max=1 而非 .875）。day 2层 189.775s offset 50.050635；初始 main −6 layers −80；10z＋400 ticks → ON，drums/hi/main 全 −6.00。

**自审 3 法**：① 原版通道/offset 对照：A 0x45A6C0 通道表、Music.cpp 行、本地 Foley 表直接读、逐帧扫 order 边界 vs `--order-times` 估计（发现 70 样本偏差，采用实测）；② 实际音轨回放/波形：解码帧数、三层求和 1.21e-6、Godot loop 实际回绕 110.571→2.252、时长/loop offset；③ 新旧回归与红队：Core 全套、NightMusic R60、day/pool/fog 直接回放、4-1 intro 两 profile、validate、gate。**新方法**：逐帧 order 边界扫描、20× pitch 的真实回绕位置观察、相对音量归一预期；playback 同步检查用 500ms 有界轮询识别出真实 persistent 93ms 偏移后改为预加载+AudioServer 锁内同 block 启动并连跑 3 次。

**4:3 / 16:9**：音频层不使用 viewport/window API（CoordinateGate 171 文件 PASS）；AudioDirector 状态机与播放时钟与分辨率无关。本轮没有新增双窗截图/窗口音频探针（R141AudioProbe 是 headless；R141FogProbe 旧双窗日志 18:43 是在 4-1 仍 mainmusic 时生成的，不能当新 fog 曲的双窗证据）。双窗视觉回归由 fog/lead 负责。

### 7.1 R118PoolAudioProbe 3-1 卡 Intro=2750 调查（r141 follow-up）

- **是探针/测试数据陈旧，不是真实流程 bug**。`R118PoolAudioProbe.WriteProfile` 当时写 `AdventureFinished=false`，使 3-1（现 JSON `dave.variants[0]=first-501 when.firstAdventure`）选中 first-adventure Dave 501，`mCrazyDaveTime=2500` 冻结 Intro 直到点击；该探针用 `while (...) rt.Step()` 不点击 Dave 对话，所以卡在 `TimelineTick=2750`。`window.log` 明写 `LEVEL dave variant=first-501 startKey=501 shift=2500 profileFirst=1`、`LEVEL dave enter tick=2000`、`LEVEL dave msg=501 ...`，`track=crazy_dave`。真实 Dave 流程要求等待/点击（R67DaveProbe 覆盖）；fresh 1-1 selftest lead 复跑 239/0。
- 修 probe 数据（未改产品流程）：profile `AdventureFinished=true`（post-adventure/replay，3-1 走 chooseyourseeds）；加 `StorePurchases["POOL_CLEANER"]=1`——r118 `LawnMowerInitialize` 只给已购 PoolCleaner 的水行池清洁车（`LevelScene.cs:1173-1177`），否则水行是普通 mower 会洒水死。然后修探针两个陈旧断言：① burst ON 时 melody 仍在 startup fade→不再比 main 的绝对 dB（层绝对仍=base）；② replay profile 会掉 coin/sun，mower_splat 后可跟其它 cue→不要求 LastFoleyFile 仍是 splat，只要求 mower+mower_splat 存在且无 pool_cleaner/shoop。
- 结果：`window-r141e.log` **24 pass / 0 fail**，exit0（800×600 WASAPI 真窗）。含 “4 streams advance in sync while window renders” 与 scheme1 相对层增益全部通过。**答案为探针数据问题；没有产品代码为此修改。**

## 8. 未证 / 未解（不要称整项 W4 音频验收完成）

1. **Stormy Night LevelRuntime 状态机没实现**——timing 仅 §6 draft；4-10 迁移数据（无战斗 BGM、intro）由 lead 做。
2. **MUTE_ON_PAUSE** 没建模（rain flags5，历史 row 14/33/54/100 同）；恢复时 RAIN 重播、Dispose 停 RAIN 的调用时机也没有 runtime 接线。
3. 4-2..4-4,4-6..4-9,4-5,4-10 的 JSON 尚未迁到本曲表（不是本任务改 JSON）；只有 4-1 已用 fog_rigormormist+2.184127。其他关迁移时必须写入该 track/offset，否则会走 mainmusic/0 错曲。
4. scheme1 “32-row mark” 的 Windows 原版 BASS `GetMusicOrder` 打包缩放依据来自既有 [S]+pvz-remake（ModuleTune.ts:23,308-311）研究，不是本轮重新反编译原版 exe 的独立结论；本项目 day/pool 既有惯例一致。
5. loop 以第 1 遍 render 为循环体（libopenmpt 第 2 遍首 0.75 s 有 tail ring-in 差；实测 0.75s 后差归 0）；无交叉淡化（原版重跳 order 本身也无 fade）。以第一遍 render 做循环与既有 day/pool 方法一致。
6. ~~R118PoolAudioProbe 因 3-1 Intro 未前进失败~~ → 已查明是**探针陈旧 profile/断言**，不是真实流程 bug；修后真窗 24/0（§7.1）。1-1 selftest lead 复跑 239/0。golden 30/0 的日志是别的代理 19:01 运行，未由我重跑。三遍独立验证未做。
7. 4:3/16:9 新 fog 曲的真窗回放未单独跑（headless 已测；无 viewport 依赖，gate PASS）。

## 9. Round16 r141 follow-up（2026-12-24，HEAD a6f84d3）

- 关闭两个旧红：**AudioRngR45Probe 33/1 → 33/0**（`AudioDirector.Cues` 补登记既有 Foley 行 `vase_breaking` type35/−5、`pogo_zombie` type26/4、`magnetshroom` type42/2，均由 `Foley(...)` 从 FoleyCueTable 读取；`AudioDirector.cs:889-898`）；**FoleyLiveProgressR50Probe 20/4 → 20/0**（探针墙钟假设：ReplayMidlevelSnapshot 现 3ms 而历史 270ms；M2 手写 300ms 等 voice 结束不够 → 改为等真实 voice 结束有界 1200ms；legacy self-heal 前等 120ms 让 measured pos >0.05。非产品 bug）。
- 新文档 [ROUND16_AUDIO_REDFIX_R141.md](./ROUND16_AUDIO_REDFIX_R141.md)。
- 复跑：build 0 errors；Core 1860/0；validate exit0 crossIssues=0；CoordinateGate 189 PASS / LevelIdGate 170 PASS；1-1 selftest 隔离 APPDATA 239/0（未隔离时共享 menu_settings auto_collect=true 导致 237/2，非产品）；R45 33/0 ×3；R50 20/0 ×3。
