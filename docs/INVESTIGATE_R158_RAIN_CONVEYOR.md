# R158 4-10 雷雨传送带：1.0.0.1051 原版 exe 反汇编证据与用户截图量化

> 角色：rain-evidence（只读调查）。未改产品/测试/未 commit。新增本文件与 `D:\all\项目\DSH工作区\work\r158-rain-evidence\` 证据。
> 结论日期：2026-12-26。

## 0. 一句话结论

**原版 EN 1.0.0.1051 的 `Challenge::UpdateConveyorBelt`（0x422CD0）被直接反汇编确认：4-10 的卡池、权重、冷却公式与当前 PvZ-Portable 源码逐项相同；没有任何 1.0.0.1051 专属的更快分支。4-10 正常速度下最快稳态间隔是 4.0 秒/张（首卡 2.0 秒），不是 1 秒/张。用户截图量出来是间距 179 px、卡宽 87 px（中心距 2.06 个卡宽，edge gap 1.05 个卡宽），既不支持“卡间距<卡包宽”，也不包含可推出发卡间隔的时间信息。**

本地唯一“1 秒 1 张”的证据来自 r157 被 revert 的盲改（把 interval 全改 100、entry 225、spacing 25、加 PEASHOOTER 20）。当前 HEAD `cad90a9` 已恢复源匹配的 200 / 400,425,500,1000 / 515 / 51 / 8 卡池。请勿根据该截图再改传送带数据。

## 1. 原版 1.0.0.1051 二进制来源（可复核）

- 用户目标目录 `D:\all\Plants_Vs_Zombies_V1.0.0.1051_EN` 的 `PlantsVsZombies.exe`：1,885,896 B，PE FileVersion/ProductVersion=1.0.0.1051，SHA-256 `9397CA2D…BEE27D`。它是 DRM 包裹壳（既有文档 `docs/WORLD4_EVIDENCE_RESOLUTION.md:12` 的既有结论）。
- 本轮实际分析的 Ghidra 工程：`work/pvz_research/rebuild/r40-ui-evidence/PVZRE.gpr`（只读 `-readOnly`，JDK21，Ghidra 11.0.3）。脚本输出 `work/r158-rain-evidence/ghidra_probe.txt`：`program=popcapgame1_p1.exe`，`imageBase=00400000`，`functions=10386`，**`sha256=f5d947bbc9a9cd7a1ecb137890203df5166f6ccb8a651e22f87e6bc83b43388a`**，`.text 00401000..00651fff`。
- 该 SHA 即既有公开本地研究链反复使用的 **EN 1.0.0.1051 解包镜像**（3,007,800 B；见 `docs/WORLD4_EVIDENCE_RESOLUTION.md:12`、`docs/AUDIO_W4_R141.md:28`）。Ghidra 记录的原始导入路径为 `/D:/all/项目/DSH工作区/samples/popcapgame1_p1.exe`（该原文件已不在现盘，工程内程序仍在，SHA 已由工程验证）。
- 另：`D:\all\Plants_Vs_Zombies_V1.0.0.1051_CN_V2\PlantsVsZombies.exe` 是直接解包 exe（3,007,800 B，FileVersion 1.0.0.1051，SHA-256 `678016E4…04F7A`）。用户截图为中文界面（“菜单/仙人掌”），**截图可能来自 CN 版或带汉化/加速的版本，单凭截图不能认作 EN 1.0.0.1051 的原生画面**。本轮未对 CN 二进制做同深度反汇编。
- PvZ-Portable 版本口径：README 第 9/17 行自述为 *Game of the Year Edition* 的 clean-room 手工重实现、作者未逆向原版（`docs/WORLD4_EVIDENCE_RESOLUTION.md:11` 另记其按 GOTY 1.2.0.1073 设计）。**它不是 1.0.0.1051 反编译**，所以本轮把 1.0.0.1051 二进制本身作为唯一裁决依据。

## 2. 原版 1.0.0.1051 `Challenge::UpdateConveyorBelt` 反汇编（核心证据）

### 2.1 定位

- Ghidra 原始函数：**`FUN_00422cd0`，entry `0x422CD0`，size 1985 B**（工程自动命名，无符号）。证据：`work/r158-rain-evidence/dec_00422cd0.txt`、`dec_helpers_and_dis.txt`。
- 识别依据（与源码语义全部对上）：开头对 `mBoard+0x560c/0x5604/0x5600` 的奖励/暂停门；`CALL 0x489c70`（SeedBank::UpdateConveyorBelt）；`ADD dword ptr [EBX+0x5c],-1; CMP …0; JG return`；随后 `[EBX+0x5c]` 被赋新的倒计时；尾部 `CALL 0x511520`（加权选取）+ `CALL 0x489a50`（SeedBank::AddSeed）+ `mLastConveyorSeedType`（`[this+0x68]`）写回。
- 只有 1 个调用者：`0x4246b0`（`Challenge::Update`）的 `0x424763 CALL 0x422cd0`（`XREF` 输出在 `dec_xrefs_seedbank.txt`）。`0x4246b0` 的访问条件先 `mGameScene==3 (SCENE_PLAYING)` 或 `mGameMode==0x32 (TREE_OF_WISDOM)`，再 `CALL 0x41be50`（`HasConveyorBeltSeedBank`），成立才调 `UpdateConveyorBelt`；与 `Challenge.cpp:1910-1916` 对应。
- `0x4246b0` 的两处调用者 `0x415dff` / `0x41602f` 都在 `Board::Update`（0x415d40）内：前者在 `mPaused` 提前返回分支（`0x415df0 JZ` 后才走 0x415dff，且调用后立即收尾 return），后者是正常路径 `UpdateGame→UpdateFog→mChallenge->Update`（与 `Board.cpp:5740-5746` 的暂停分支、`5813-5815` 的正常顺序对应）。**每个 100 Hz 逻辑 tick 只调用一次 UpdateConveyorBelt。** 证据：`dis_boardupdate_challenge_calls.txt`。

### 2.2 冷却公式原样解码（`dec_helpers_and_dis.txt` 第 190 行起）

```
00422d27 FLD1                          ; speed=1.0f -> [ESP+0xc]
00422d38..422d9a                     ; 仅 FinalBoss/Shovel|Portal/Invisighoul/Column 改 speed
00422d9e MOV ESI,[EBX+4]             ; mBoard
00422da1 MOV EDI,[ESI+0x144]         ; mSeedBank
00422da7 MOV ECX,[EDI+0x24]          ; mNumPackets = 10
00422db0..422dc2 扫描 [EDI+0x5c] 管道… 第一个 -1 之前的数量 = EAX
00422dc4 CMP EAX,0x8                 ; >8 ?
00422dc9 FLD [ESP+0xc]
00422dcd FMUL qword ptr [0x679628]   ; 1000.0
00422dd5..… CALL 0x489b20 (GetNumSeedsOnConveyorBelt)
00422ddc CMP EAX,0x6                 ; >6 ?
00422de5 FMUL qword ptr [0x6795e0]   ; 500.0
00422ded..… CALL 0x489b20 again
00422df8 CMP EAX,0x4                 ; >4 ?
00422dfd FMUL qword ptr [0x6798a0]   ; 425.0
00422e05 FMUL qword ptr [0x6793d8]   ; else 400.0
00422e0b CALL 0x006397d0             ; _ftol(float→int，截断)
00422e12 MOV dword ptr [EBX+0x5c],EAX ; mConveyorBeltCounter = (int)(speed*base)
```

四个基值不是整数立即数，是 `.rdata` 里的 double；`ghidra_readmem.txt` 已逐字节读出：

| 地址 | 类型 | 值 |
|---|---|---|
| 0x679628 | double | **1000.0** |
| 0x6795e0 | double | **500.0** |
| 0x6798a0 | double | **425.0** |
| 0x6793d8 | double | **400.0** |
| 0x6798b0 | float | 0.875（FinalBoss） |
| 0x6793e0 | float | 2.0（Invisighoul / mode 0x15） |
| 0x6798ac | float | 3.0（Column / mode 0x1b） |
| 0x6798a8 | float | 1.5（Shovel 0x2e / PortalCombat 0x1a） |

→ 原版 1.0.0.1051 的公式与 `PvZ-Portable/src/Lawn/Challenge.cpp:1404-1405` 完全相同：
`counter = (int)(speed * (n>8 ? 1000 : n>6 ? 500 : n>4 ? 425 : 400))`。
4-10 的 speed=1.0，所以**没有 0.875 等乘数；最新鲜的稳态间隔就是 400 tick**。

（`0x6397d0` 在本函数里只做 float→int 转换（`__ftol` 类 helper，读 ST0），不是 RNG；旧 Ghidra 伪 C 把它显示成 `FUN_006397d0()` 是因为 FPU 栈未建模。因此不要把它误认为“随机间隔”。）

### 2.3 4-10 分支的 8 个卡与权重（mLevel==0x28，`0x422F4A..0x422FB7`）

原始指令（每组：item, weight 两个 dword；共 8 组，EDI=8）：

| 原版 item | 原版 weight | SeedType（源码枚举） |
|---|---|---|
| 0x10 | 0x19=25 | LILYPAD |
| 0x18 | 0x0A=10 | SEASHROOM |
| 0x1F | 5 | MAGNETSHROOM |
| 0x1B | 5 | BLOVER |
| 0x1A | 0x0F=15 | CACTUS |
| 0x1D | 0x19=25 | STARFRUIT |
| 0x1C | 5 | SPLITPEA |
| 0x1E | 0x0A=10 | PUMPKINSHELL |

与 `Challenge.cpp:1465-1484` 的 `mItem/mWeight` 一一相同；**没有 PEASHOOTER**，数量 8。
分支顺序是 `mLevel==10 → 20 → 30 → 40 → IsFinalBossLevel → IsShovelLevel → … → IsLittleTroubleLevel → IsStormyNightLevel → …`（原版 `0x422e15` 起 mLevel 比较 0xa/0x14/0x1e/0x28；4-10 走完 8 组就 goto 0x4232af，后面所有环境/小游戏分支都不碰）。**原版 1.0.0.1051 同样先判 mLevel==40，所以 IsStormyNightLevel 的 Peashooter 池对 4-10 也不可达，和 PvZ-Portable 一致。**

### 2.4 另外两处同语义确认

- **GetNumSeedsOnConveyorBelt = `FUN_00489b20`**（34 B，`dec_helpers_and_dis.txt`）：从 `mSeedPackets[i].mPacketType`（+0x5c，stride 0x50）找第一个 `-1 (SEED_NONE)`，返回 i；全满返回 mNumPackets。与 `SeedPacket.cpp:1085-1095` 完全一致；所以不存在“槽位/count 含义不同”。原版 `UpdateConveyorBelt` 的 n 就是该返回值（先 inline 数一遍，再调两次该函数比较 >6/>4）。
- **SeedBank::UpdateConveyorBelt = `FUN_00489c70`**（83 B）：`mConveyorBeltCounter++`（[esi+0x34c]），`%4==0` 时每个 `mOffsetX>0` 减 1（带 `&((int)x<1)-1` 的 clamp 0），并 `UpdateToolTip`。与 `SeedPacket.cpp:39,1150-1166` 一致（CONVEYOR_SPEED=4）。
- **SeedBank::AddSeed = `FUN_00489a50`**（110 B）：`mOffsetX = 0x203 - 0x33*i = 515 - 51*i`；若 i>0 且新 offset < 前一张的 `[packet+8]`，则 `= 前一张+0x28 (40)`。与 `SeedPacket.cpp:1021-1051` 一致。
- **SeedBank::RemoveSeed = `FUN_00489ac0`**（85 B，`dec_remove_and_update.txt`）：把后续 packet 左移一位，且 `piVar1[-1] = piVar1[0x13] + 0x33`，即**被移位的后卡 `mOffsetX = 下一张.mOffsetX + 51`**（不是简单补空位）。与 `SeedPacket.cpp:1053-1083` 一致。这一点是解释用户截图大间距的关键。
- **StartLevel 的 stormy 初值 200**：原版 `0x41F8E0..0x41F93E` 的 Stormy/Bungee/Invisighoul 共用块 `MOV ECX,0xC8; MOV [EBX+0x5C],ECX`（`dis_startlevel_41f6e0.txt` 第 148-173 行），与 `Challenge.cpp:233-238` 一致。
- **PvZ-Portable 的 `SeedBank::UpdateConveyorBelt` / `GetNumSeedsOnConveyorBelt` 不是 1.0.0.1051 反编译**，但上述原版函数已逐项核对，不存在漏分支。

### 2.5 由公式得到的正常速度时间表（100 Hz，1 tick=10 ms）

| 发牌前传送带上已有张数 | base | 现实秒 |
|---|---|---|
| 0–4 | 400 | **4.00 s** |
| 5–6 | 425 | 4.25 s |
| 7–8 | 500 | 5.00 s |
| 9–10 | 1000 | 10.00 s |

- 首卡：Battle 开始后 200 tick = **2.0 s**。
- 100 Hz 口径：PvZ-Portable `SexyAppBase.cpp:218` `mFrameTime=10`、230 `mUpdateMultiplier=1`；本项目 `src/Core/SimConstants.cs:9-14` `TickRate=100`、`MaxStepsPerAdvance=100`；`SimClock.cs:29-59` 用真实秒累加 10 ms tick 并在一次 Advance 内最多补 100 tick——**正常模式下帧率降到 10 fps 也不会把模拟时钟拖慢**。
- 社区同口径佐证（仅作辅证）：百度贴吧《尝试研究了下传送带的机制》与 B 站专栏《PVZ原版冒险模式传送带中你不知道的机制》都写 0–4≈4s、5–6≈4.25s、7–8≈5s、9–10≈10s。链接见 §6。

## 3. 用户截图实际量化（`rain-4-10-user-screenshot.jpg`，658×262，SHA-256 `d52fb548…a38ea`）

测量脚本 `work/r158-rain-evidence/shot_edges.py`、`shot_measurements.py`，原始输出 `shot_measurements.txt`。

| 量 | 像素 | 换算（÷1.75） |
|---|---:|---:|
| 第一张亮色卡 bbox | x=153..239 → **87 px**；y=16..138 → **123 px** | 49.7 × 70.3 game px（与源 `mWidth=50,mHeight=70` 一致） |
| 第二张左缘 | **x=332**（右侧被铲子 UI 遮住） | — |
| 两张左缘中心距 pitch | **179 px** | **102.3 game px** |
| 中间空白 gap | 332−240 = **92 px** | **52.6 game px** |
| pitch / 卡宽 | 179/87 = **2.06** | 同比例 |
| gap / 卡宽 | 92/87 = **1.06** | 同比例 |

比例 1.75 的依据：源 `SeedPacket.cpp:48-49` mWidth=50/mHeight=70；`ConveyorBelt_backdrop.png` 516×86（贴图实际 516×86；反推 86×1.75=150.5，截图垂直亮带 y≈4..154=151）；`SEED_PACKET_WIDTH` `GameConstants.h:45`=50。即使不用 1.75 标尺，**pitch/卡宽=2.06、gap/卡宽≈1.05 是纯像素比**。

**可下的结论：**
1. 用户“两卡间距<卡包宽”的表述与这张截图相反：空白缝 ≈1.05 个卡宽，左缘相距 ≈2.06 个卡宽。
2. 原版 `AddSeed` 的初始 pitch 是 `SEED_PACKET_WIDTH+1=51` game px；截图 pitch 102.3 = **2×51**，gap 52.6。源版 `RemoveSeed` 会把后续每张 `mOffsetX` 再 +51（见 §2.4），在“用掉中间/某张后，后续卡右移、旧卡继续左滑”的状态下可出现 102 px 的 gap。因此这张截图与源版 SeedBank 的位置语义**不矛盾**，不能拿它证明更快发牌。
3. 单张截图没有时间戳、帧间隔或连续帧，**不能测出“1 秒 1 张”**；也不能确定截图的 FPS/速度倍率、是 EN 还是 CN 版、是否装了加速补丁。

## 4. “1 秒 1 张”印象的来源：r157 盲改（已 revert）

- `git show 21570c3 -- src/Data/Levels/4-10.json`：把 `startCountdownTicks 200→100`，把 byOnBeltCount 的 4 档 ticks 全部 `400/425/500/1000→100`，加 `PEASHOOTER weight20`，`entryOffsetX 515→225`、`spacingPx 51→25`。这正好同时制造“1 秒 1 张”“卡间距 25<50”“卡池有 Peashooter”三条与用户原话一致的特征。
- `work/w5-research/r157-final/r157-rain-800.log:157-232`：该盲改运行中 `LEVEL conveyor add card … nextCounter=100`，卡片到达 BattleTick 100,200,…,1000，**gap=100 ticks（1.0s）**。这是本地唯一的 1 s/card 证据，来自被 revert 的改动，**不是原版**。
- 当前 HEAD `cad90a9` 已回滚：`src/Data/Levels/4-10.json:491,496-509,557-559` = 200 / 400,425,500,1000 / 515 / 51 / 4；pool 25,10,5,5,15,25,5,10；无 PEASHOOTER。`LevelRuntime.Modes.cs:640-663` 按配置算 counter；因此正常速度下当前版本应当回到 2 s 首卡、4.0/4.25/5.0/10.0 s 的源匹配节奏。

## 5. 如果当前版本实际仍明显更慢：需要排除的候选（未证实，不是改数据依据）

1. **速度循环被留在 Slow（0.3×）**：`src/Core/SpeedCycle.cs:11-29` 定义 Normal(1.0×/100 TPS) → Slow(0.3×/30 TPS) → Fast(2.0×/200 TPS) → Normal；`MenuSettings.cs:53,69` 默认热键是 **Tab**。`PressSpeedCycleHotkey` 会写 `Engine.TimeScale`；Godot 的 `_Process(delta)` 随之缩小 → SimClock 每真实秒只得 30 tick。**Slow 下 400 tick 变 13.3 真实秒**，比正常慢 3.33×。检查运行日志有无 `LEVEL speed cycle stage=Slow`，或按 Tab 循环回 Normal。默认是 Normal 且离场会 reset，所以这只是排查项，不能断定用户处于 Slow。
2. 若用户实际是拿“原版录像/别人高速画面”对比：要求给出带墙钟或 100Hz tick 的原版原始连续录像；单帧无法计时。
3. 若用户看到的是首卡慢：当前 4-10 的 1830 tick ReadySetPlant 期间 conveyor 不 tick（`LevelRuntime.Advance.cs:162-178,245-246` 只在 Battle 调 TickConveyor），原版 `Challenge::Update` 也是 `mGameScene!=SCENE_PLAYING` 就 return（`Challenge.cpp:1910-1911`），首卡同为 2.0 s 后。若这里另有差异需单独量。

## 6. 附带发现（与传送带无关，未改；建议另开核查）

直接反汇编还发现 **原版 1.0.0.1051 与 PvZ-Portable 有一处非传送带差异**：`Challenge::InitLevel`（0x41F380）在 Stormy/Adventure-level40 分支 `0x41F416 MOV dword ptr [EDI+0x58],0x96` = **150**，而 PvZ-Portable `Challenge.cpp:124-128` 写 `mChallengeStateCounter = 100`；本仓库测试 `W4Level410R141Tests.cs:126-130` 也断言 `Initialize` 得到 counter=100。另同函数 raining seeds 分支 0x41F390 写 0x64=100 与源一致。这说明 **PvZ-Portable 不是逐字节等价 1.0.0.1051**（其 README 也自述 GOTY clean-room）。但本轮核心的 conveyor 公式/池是直接从 1.0.0.1051 指令和 double 常量读出的，**不受这条差异影响**。雷雨天气的 100 vs 150 建议后续单独立项验证，勿在本次传送带问题里顺手改。

## 7. 可复核证据文件（均在 `D:\all\项目\DSH工作区\work\r158-rain-evidence\`）

- `ghidra_probe.txt`：Ghidra 只读工程 program/ SHA / blocks / function count。
- `dec_00422cd0.txt`：原版 `UpdateConveyorBelt` 的 Ghidra 反编译（含完整 pool、权重调整、末尾 AddSeed）。
- `dec_helpers_and_dis.txt`：helper 反编译 + 0x422cd0 完整反汇编（含 0x422d25-0x422e12 冷却块）。
- `ghidra_readmem.txt` / `R158ReadMem.java`：double/float 常量读取（1000/500/425/400/…）。
- `dec_xrefs_seedbank.txt`：XREF 0x422cd0、SeedBank 方法地址列表。
- `dec_remove_and_update.txt`：RemoveSeed（0x489ac0）与原版 Challenge::Update（0x4246b0）。
- `dis_boardupdate_challenge_calls.txt`：Board::Update 两个 Challenge::Update 调用点（paused / normal）。
- `dis_startlevel_41f6e0.txt`：StartLevel stormy 初值 200 及 0x41F416=150 的 InitLevel 反汇编不在此文件（见 `r158_original_constants_and_initlevel.txt`）。
- `ghidra_constscan.txt`：全程序 400/425/500/1000 立即数扫描（整数扫描看不到 425，因为它以 double 存在，正是需要读 rdata 的原因）。
- `shot_edges.py`、`shot_measurements.py/.txt`、`rain-4-10-user-screenshot.jpg`：截图像素边界与换算。
- `sim_spacing.py`：按源 `AddSeed/RemoveSeed/每4tick滑1px` 的简易模拟（gap 102 会出现；未消费时典型 pitch≈49-55）。仅作语义健全性检查，不当作原版实测。
- 外部辅证：贴吧《尝试研究了下传送带的机制》https://tieba.baidu.com/p/8508992536 ；B 站专栏《PVZ原版冒险模式传送带中你不知道的机制》https://www.bilibili.com/opus/1280900994509570101 。社区内容仅辅证 4/4.25/5/10 秒口径。

## 8. 给 lead 的行动建议

1. **不改**。当前 4-10 conveyor 数据已经是 1.0.0.1051 原版二进制逐项对应值；截图不能支持“更快/更密”。
2. 若要向用户解释：原版 4-10 正常速度首卡 2 s，之后 4 s 起（最多到 10 s）；1 s/card 只在 r157 盲改版。截图实际两卡 pitch≈2.06 卡宽、gap≈1.05 卡宽，是 RemoveSeed 移位（+51）可产生的正常状态，不能计时。
3. 请用户先看速度档位是否 Slow（Tab 循环；日志 `LEVEL speed cycle stage=…`），并在当前 HEAD 正常速度下用连续录屏（带秒表/系统时钟）测出卡到达时刻；如果那时仍 >4.0 s 且卡≤4，再开新证据任务查实现/观测误差。
4. 附带 100 vs 150 的 stormy `mChallengeStateCounter` 差异另开任务；不影响本次 conveyor 结论。
