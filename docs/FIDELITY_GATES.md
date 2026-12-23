# 还原度防复发门禁（从 r141 / 第四大关起强制执行）

依据：前三关 163 条真实用户消息（seq=8..57985，已提取到 work/user-messages-all.txt）的教训。任何制作、返工、审计都要先读 docs/USER_BUG_LEDGER_W1_W3.md 和本文件。用户明确要求：准确第一、不要速度、禁止近似表现、16:9 与 4:3 下玩法判定必须用原版绝对坐标、绝不能再漏动画/音乐/音效/预览/互动。

## 0. 铁律

1. **先查植吧/wiki，再回原版代码。** 用户给的《贴吧轨道读本提要V3.0.离线第叁版.pdf》（本地副本 work/pvz_research/贴吧轨道读本提要V3.0.离线第叁版.pdf，提取文本 work/pvz_research/tieba_track_reading.txt）是仅次于原版代码的证据；先搜索该特性/冷门机制的植吧说法和 wiki 说法，带着它回 PvZ-Portable 或原版反编译源码找对应函数/常量。找不到原版证据就不能说“已经还原”；有原版证据就按原版算，即使 wiki 与它冲突。
2. **不接受“看起来差不多”。** 运动曲线、blend 时长、粒子发射函数、动画帧率、音量/rng、阴影偏移、层号，逐项要原版常量/函数/数据；不能自己套 ease/lerp/一感觉的数值。不能写“近似实现”作为交付状态。
3. **任何玩法/运动/碰撞/生成/消隐/层级/预览坐标都用舞台绝对坐标**（BoardGeometry、actor.X/Y、row band、stageWidth 等）。严禁用屏幕像素、GetViewport 尺寸、窗口宽、ContentOffset、WidescreenLayout 的屏幕偏移来决定游戏逻辑（1.0.0.1051 原版绝对坐标逻辑）。宽屏只允许改变渲染内容根的显示偏移与 UI 的屏幕锚定；同一场景同一 seed 在 800x600 和 1280x720（16:9）下，非 UI 事件/坐标/digest 必须完全相等。
4. **禁止按关卡 id 写专有分支。** 所有机制都是可配置数据+通用解释器；1-5/1-10/3-5/3-10/4-5/4-10 等特殊类型必须由数据字段切换。发现 Runtime 里出现 "4-1"/"4-5" 等字面量即 blocked。
5. **一处还原，所有角色一起证明。** 新植物必须查它和全部已实现植物/僵尸的互动；新僵尸也要和其它植物/子弹/冰冻/灰烬/磁力/变形/冰消等互动。只自测新内容不算完成。
6. **任何“未找到 bug”都要给出你换了什么新方法**（新观察角度、新对照源、新随机种子、4:3/16:9 两窗、4倍/16倍速长跑、逐帧截图、解析原版数据等）。如果方法没变，不能把“没找到”当通过。
7. 用户说“不要速度只准确”：不得为了交差少做验证、少报失败、留 TODO、把未实现内容标 implemented；没完成就保持未完成，不发布半成品。

## 1. 开工前的证据卡（每项功能必填）

在 work/w4-research/cards/ 建立证据卡（模板 docs/FIDELITY_CARD_TEMPLATE.md）。没有证据卡不得写行为代码；能写的数据临时草稿不算完成。

字段：
- 对象/关卡/行为（例如 4-1 / PLANTERN / 4-5 Vasebreaker）
- 原版证据：函数名、源文件、行号/地址、常量、枚举分支、数据结构
- 植吧 / PDF / wiki：链接、PDF 页、摘录（如没有找到，写检索词与为何不适用）
- 冷门特性核对：列出你认为可能漏掉的点，逐项给“原版有/没有”的证据
- 我们的映射：文件、类、方法、常量的路径
- 完整表现清单：正常动画/动画过渡/影子/粒子/命中/死亡/特殊状态/音乐音效/预览/悬停提示
- 验证：自动化测试名 / 真窗探针 / 4:3+16:9 双窗记录
- 未知/未证：只能是0 项；否则 blocked，不准交付

## 2. 七道准入门禁（每关/每个新角色都要过）

### G1 坐标与宽屏（ANTI-SCREEN-PIXEL）
- 检查所有新代码：有无 GetViewport/GetVisibleRect/WindowGetSize/ContentOffset/WidescreenLayout 参与玩法、速度、碰撞、消失线、生成 X、层级、Y 行高、阴影、粒子发射。 
- 处理：只允许在 UI 锚定/内容根平移/屏幕区域裁剪/调试截图。
- 验证：同一场景同一 seed 在 800x600 与 1280x720 执行 N tick，比较 actor/tick/X/Y、生成队列、伤害、快照 digest（非 UI 部分全等）；探针报告两分辨率 results 逐项对比。不要只挑一帧看。
- 反面教材：16:9 下断肢错位、弹丸/保龄球在屏幕边缘提前消失、超宽下 Dave 位置、商店按钮、冰车降速用屏幕像素。本次第四关所有 fog/lightning/行位/新角色/弹道/预览都过双窗。

### G2 动画衔接 / 状态机（本轮最重）
- 先枚举角色所有状态/转换（不凭感觉）：idle/呼吸/眨眼/睡眠/苏醒/走路/吃/攻击/出/入水/跳/落地/被冻/解冻/被催眠/减速/掉头/断手/失去防具/死亡:普通/灰烬/压扁/小推车/被吃/水死/无头...；逐项写“clip + 起始 mAnimTime + rate + loop + blend 参数 + 开始/结束条件”。
- 不统一用 blend20；每个转换从原版 PlayZombieReanim/StartWalkAnim/StartBlend 的具体参数抄。强制检查 on-spawn 初始帧（首 tick 前）与首次 Sync。
- 验证：真实窗口逐 tick 读 CurrentAnimation/Clip、MaxBlendCounter序列、cursor/rate、Body/Sprite offsets、ShadowY、Z；每个转换后各断言一次。不能只看静态截图。硬切=0 blend；若有 20 blend 必须说明原版调用。
- 状态被打断（冰冻/催眠/吃中打死/掉头/灰烬/拔防具/铲子、死亡）必须检查不会残留旧 clip/旧 blend/旧 cursor。暂停、失焦、被 UI 冻结、高倍速下照原版停/走。
- 禁止“只有一帧动画 OK”：检查 idle 多态随机、眨眼、生成、吃、跪、掉头、死亡的全部原版 clip。
- 已发生过：海豚 IN_TO_POOL 平移/4处错误 blend20/落地多抽 Rnd2/chill rate；舞王冻结仍动；南瓜/睡莲缺动画；三线头脱颈；寒冰射手图鉴分头；胆小菇缩起/射击缺；舞王伴舞大小/灯光；土豆雷出土/影子/爆炸；海豚所有衔接；秋葵(?) 等。全都要作为独立验证逐条查。

### G3 音频/音乐/粒子/视效全扫
- 每个行为逐项列原版声音调用：PlayFoley / PlaySample / PlayMusic / StopMusic / 语音 / 金币音效。无音效也必须写“源函数没有调用”；漏一个都算 bug。
- 检查时机（动画中/结束时/碰到目标时）、RNG 顺序、Foley槽位/限流、暂停/恢复、场景退出后是否继续/淡出、同音/多音/变调。
- 音乐：base/drums/pool layers/夜间/加速；何时切歌、何时淡出、crossfade 时长、暂停偏移、商店/图鉴/菜单是否继承。
- 粒子/轨迹：使用原版 Particle 数据/发射函数，不许自创运动函数；逐帧测 x/y/alpha/scale、发射次数、停止/残留、z层、与 actor 对齐。
- 验证：Audio.CueLog 与源函数对照表逐项勾；粒子真窗按 tick 记录位置并与原版公式一致；长跑后无残留粒子/音乐不禁声。

### G4 预览 / 选卡 / 悬停 / 种植预览
- 每关：预览僵尸来自该关真实 allowedZombies/原始出怪表，数量/种类/比例对（不能只显示路障铁桶）；有预览音乐/音效；镜头、暂停点、音乐淡出、RNG 次序正确；preview actor 可收子弹/投影阴影/受击。
- 选卡界面：解锁植物池、必选数、槽位位置、空槽、拖选动画、取消、重选上次、商店按钮；3-10 等特殊关没有 chooser。
- 植物预览：鼠标 ghost 与地面 ghost 必与真实种植对象同结构/层/头，能看出全部头/盖/底座/阴影；水下/水面/陆地各自合法性提示（原版文字）。
- 悬停 tooltip：字体、换行、宽度、数值、名字加粗；Mouse over tooltip 不能丢。
- Almanac/SeedPacket/Store 缓存图：不能用错帧/太大/太小/白边；与真实 actor 同步。

### G5 新植物×旧植物 / 新僵尸×全植物 互动矩阵
- 每新角色建立 N×M 矩阵，至少覆盖：Torchwood 转换（每种子弹/每一排/边路/三线/Split Pea前后向）、Ice/Chill、Spike/Spike weed/Cactus/Balloon、Magnet 吸铁器/跳跳、Blover（飞行/跳/挖地/气球/蹦极/扶梯/投石车）、Pumpkin/保护、食人花、倭瓜、土豆雷、地刺、清障、催眠、冰消珊瑚、鸭子/潜水、小推车、爆炸抗性、防具类别、防具击毁。
- 每格有“有/无/原版证据/测试”而不是空。新植物之间尤其查：Threepeater+Torchwood（之前边路豌豆没点燃）；Split Pea 前后两发；Starfruit+Torchwood；Magnet+Torchwood铁；Cactus spike+Torchwood? 等。对未知先搜植吧再源码确认。
- 验证：真窗 probe 每项至少一个事件/命中/伤害/音效证据，不能只单元测试。

### G6 层、阴影、贴图/白边/错位
- 层公式固定：row base = row*10; actor/effects within; HUD/under; 跨行关系必须原版：row r 的弹丸在 r 的 actor/plant 上方但低于 r+1 的所有内容；mower row o...等等。逐对比较。
- 阴影：所有植物/僵尸/飞弹/硬币/粒子是否有 shadow，位置是原版，不缺失。尺寸/偏移用绝对X/Y，4:3/16:9同。灰烬/水/冰冻/死亡/预览/图鉴里的影子也不能丢。
- 贴图：原版解包真实贴图，不截图/不自己P数字；白边/切割/透明边缘要修；图鉴/卡包同 source；错位要查 pivot/origin。
- 角色在格子上“脚=格底线”的Y也要验；枪头/嘴/脖子/头 attach 与挂件同步；全部以绝对坐标。

### G7 关卡数据、特殊模式、流程与回归
- v3 schema（schema>=3、capabilities.levelScene、完整 intro/lawn/readySetPlant/presentation/background/music/waves/firstCountdown 等）。从 legacy数据迁移不能缺字段；不得草率全改成 normal。
- 特殊关原版：x-5/x-10 特殊没有普通 chooser；4-5=Vasebreaker；4-10=Stormy Night 传送带；5-5 Bungee Blitz；5-10 Final Boss（后期）。按原版数据源头切换，不是按 id 判断。
- 修改数据后重新生成 CURRENT_CAPABILITIES；保持 golden 30/30、selftest、validate、Core 全过；允许更新旧测试期望但必须给原版证据。
- 全路径回归：1-1..3-10全部旧 bug 探针（R116 旧探针的 Dolphin区/R122/R127/R137/R139/R140 等）不能回归；旧失败若与本轮无关也需说明，绝不能掩盖新增。
- 关卡推进/解锁/存档/奖励/图鉴/商店/16:9 等原版行为不得因新关损坏。

## 3. 制作后自审（还没到独立验证）

在叫独立验证前，负责制作的子代理必须做三连自攻：
- Attack A 资料对照：拿原版源码逐函数 diff；植吧查漏；查该 actor 全部 PlayFoley/PlaySample/PlayMusic；查所有 reanim 动画和 transition。
- Attack B 双窗/双速：800x600 与 1280x720 各跑完整关，4x与16x/高倍速长跑；找 freeze、漂移、残留、遗漏音效、越界、白边、阴影。
- Attack C “新内容肯定有错”红队：明知有 bug 的态度，用新的方法找（换种子、全状态矩阵、与旧角色交叉、断网/重启存档、倒置操作顺序、强制打断等）。找不到时写“已用方法清单”并且换第三种方法，不能提交“无问题”。

自审报告必须列出：测试命令、截图/日志路径、发现的问题、修复 commit、未解决项=0。未完成不准交给独立验证。

## 4. 三遍独立验证

- 三遍必须是三个不同的、fresh 的只读子代理（不复用之前写过这部分代码的代理），且先给它们 USER_BUG_LEDGER 与完整历史 bug 清单（不能只说“请检查”）。
- 三遍角度固定但不可省略：
  1. **原版等价/机制/音频派**：逐函数对源码，逐行为播；找漏掉的 Calling、原版怪特性、状态机、音效与RNG顺序；自己运行游戏/探针。
  2. **视觉/坐标/宽屏派**：真窗双分辨率逐帧，检查动画衔接/首帧/影子/层/贴图白边/错位/粒子；严禁 screen pixel；检查所有历史视觉 bug 是否复现。
  3. **完整性/交互/数据/预览派**：全50关数据、特殊关、新植物与旧/新僵尸互动矩阵、预览真实出怪表、图鉴/商店/种子卡、存档；巡一遍3大关旧bug。
- 每个审计必须“带着新内容肯定有问题的心态”找，不能只复述实现者的结论；必须给文件:行、复现、证据原文(原版函数/PDF页)或截图。
- 发现任何一处 → 打回修复 → 重新跑自审 + 三遍独立验证（全部，不可只重跑发现的那一位）；直到连续三遍均零新问题。之后才可发布。

## 5. 发布 Definition of Done

- evidence cards 全部齐全；未证=0；原版/植吧对照表归档。
- build 0 error；Core 0 fail；validate crossIssues=0；capability current；selftest 0 fail；golden 30/30；新关与旧关真窗 R-probe 4:3+16:9全绿。
- docs: 用户错误底账、防复发门禁、第四大关证据、README、capabilities、release zip、screenshots、hash。
- 三遍独立验证均通过且附在日志；如有一处失败未修复，不发布。

## 6. 快速可执行命令（每轮都用）

- dotnet build PVZGodotZP.csproj --nologo
- dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo
- godot headless --path . -- --validate-data（隔离 APPDATA, PVZ_STARTUP_ASSET_ROOT）
- godot --headless --path . -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute
- dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check
- pwsh tools\save_golden\run-save-golden.ps1
- 既有原版对照探针：R122ZombieAnimAudit（164项）、R127、R137、R139、R140、R132、R115 等（分别做4:3 / 宽屏）
- 每次新关的 Godot probe 必须写实测 log 的路径/摘要，不写“passed”。
- 静态门禁（每次新内容提交前必须0）：pwsh tools/fidelity/CoordinateGate.ps1 ； pwsh tools/fidelity/LevelIdGate.ps1
  （坐标门禁扫描 Actors/Core/Simulation/Data 与 LevelRuntime*，出现 GetViewport/GetVisibleRect/ContentOffset/WidescreenLayout./WindowGetSize 直接FAIL；关卡ID门禁扫描通用规则代码，出现 "4-1"等字面量直接FAIL。只准通过证据卡+移入呈现层，不准添加静默豁免。）

（更细的历史 bug 清单见 docs/USER_BUG_LEDGER_W1_W3.md。）

## 7. 子代理派工必须附带的固定简报

每次给制作/审计子代理的 prompt 至少包含：
1. Timeline: tree=tree-cfd2d76d909797a1; tasks=<任务ID>；项目 D:\all\项目\PVZGodotZP。
2. 强制先读 docs/USER_BUG_LEDGER_W1_W3.md、docs/FIDELITY_GATES.md、docs/FIDELITY_CARD_TEMPLATE.md；明确“先植吧/轨道读本→wiki→原版源码确认”的证据顺序。
3. 写清：允许改的文件/范围、不得按关卡 id、不得拿屏幕像素做玩法、不得用近似曲线、必须补全证据卡；未实现就 blocked，不许 release。
4. 写清：做完后先做三连自攻（原版源码逐函数、双窗双速、新内容肯定有错换新法），把失败和修复列出；未过自审不得叫独立验证。
5. 写清：验收标准/需要产出的测试+真窗探针+日志摘要；明确“找不出问题也要说明用了什么新方法”。
6. 独立验证者 prompt 还要附完整历史 bug 清单（USER_BUG_LEDGER 的 §6 V0–V9）与本次改动清单；必须 fresh、只读、尽量自己运行；发现任一问题都要列 file:line/复现/证据。

如果任务只是只读研究，必须保持只读；如需要并行写码，先声明文件所有权，避免冲突；主代理最后审查 diff、亲自跑门禁与合并。
