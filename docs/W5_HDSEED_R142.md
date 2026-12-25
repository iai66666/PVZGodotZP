# W5 HDSEED R142 — 植物卡包统一高清（SeedPacket_Larger）

> 本轮仅主观清晰度优化，不改玩法/数据/数值；未commit。基线含前四 bug 修复的已提交工作树；本轮改动仅 `src/Level/RuntimeSeedPacket.cs`、`src/Dev/R140StoreZhProbe.cs`（截图入口扩大/新增商店页shot）、新 `src/Dev/R142HdSeedProbe.cs/.tscn` 与本报告。证据目录 `work/w5-research/r142-hdseed/`。

## 用户需求与结论

用户：植物卡包低清（原版如此但希望清晰一点），商店/卡槽所有植物卡包统一换成关卡结束捡起卡包用的 `SeedPacket_Larger.png`（100×140，2×）；保留每卡植物插画/灰化/冷却/费用/动态裁剪/card identity，动态缩放平滑别更锯齿；商店其它贴图审视；做800/1280真窗+商店中文购买/挑卡/战斗种子栏截图。

**已实现：RuntimeSeedPacketRenderer 在任意 scale 都优先以 `SeedPacket_Larger.png` 作为卡包底图，1× 使用从该2×源生成的高质量 alpha 加权盒式降采样50×70 mip（不再用低清 seeds.png 50×70 原卡底）。商店/选卡/种子银行/传送带共享同一渲染器路径；插画/费用/灰化/冷却/裁剪均沿用原逻辑。**

## 代码改动 `src/Level/RuntimeSeedPacket.cs`

- `DrawCore` 原逻辑：`Texture2D? larger=null; if(scale>1f) larger=_assets.Texture(LargerTextureName);` → 只有>1×用 Large；1×走 `seeds.png` 9格低清图集。
- 改为：`Texture2D? larger = PacketBackgroundForScale(scale);` 当 `SeedPacket_Larger.png` 存在时始终用它绘制整卡底；只有资产缺失才回退 `seeds.png` 原图集（最后才纯色底）。
- 新增 `EnsureLargerPacketMips(Texture2D source)`：从2×源图的 RGBA8 byte 数据构建 mip 链：100×140→50×70→25×35→12×17→6×8→3×4。用 alpha 加权的2×2 box filter（sum RGB×A / sumA），避免直接平均透明像素把圆角/描边压暗产生黑边。mip按宽度升序缓存。
- `PacketBackgroundForScale(scale)`：目标宽 `50*scale`，选最小且宽度≥目标宽的 mip；所以1×取原生50×70（无重采样）；0.5×取25×35；0.8×取50×70做轻微缩小；>1×取100×140或放大；避免1×下直接对100×140做硬件重采样/小尺寸锯齿。
- 冷却/选中 darkening pass 原逻辑已用 `larger`：现在它自然使用所选 mip；`srcH=lh*(clipH/h)` 源区域、darkTint、clipRect 不变。半透明/灰化/可买/冷却/费用纯黑、`identity.PacketBackgroundCel` 元数据、`HighResolutionFrame` 植物插画、`DrawCost`、传送带 clipRect/dynamic origin/scale 均未改。
- 新增只读诊断：`LastBackgroundSource`（`larger-mip`/`seeds`/`solid`）与 `LastBackgroundTextureWidth`；`R142HdSeedProbe`断言1×为 `larger-mip` 且宽=50。这些不参与逻辑。
- 共享路径确认：`LevelScene._packetRenderer` 用于种子银行/选卡/传送带；`StoreScreenOverlay._packets` 也构造同 `RuntimeSeedPacketRenderer`；商店特殊 `StoreSeedCard` 也走 `_packets.Draw(...,1f,...)`。

### 商店其它贴图取舍（审视结论）

- `StoreScreenOverlay` 自身已设 `TextureFilter = TextureFilterEnum.Linear`；startup_slice 商店资源没有第二套更高清的图标/背景，除 SeedPacket_Larger 外未发现可直接替换的HD/2x商店图。
- 不强行AI放大/重画其它图标，以免改变原版造型与UI布局；保留其它商店图标原资源。`Store_PacketUpgrade.png` 是单独升级卡槽叠卡图标，不是 RuntimeSeedPacketRenderer 的低清植物卡底，本轮未替换。商店植物卡现在全部统一为2×大卡包mip底图；对话框中文译文/按钮/位置不受影响。
- 统一底图后，`PacketBackgroundCel` 为0的Imitater灰底/为1的8个紫色升级卡底也改为同一个奖赏绿色卡包底（符合“所有植物卡包统一换成…那个卡包贴图”）；plant art、灰化/冷却/费用/card id仍在；元数据/catalog未改。

## 真窗截图证据（Windows OpenGL，非headless）

### after（最终HD代码；全Rebuild后重拍）

- 800×600：`800x600_chooser.png`、`800x600_battle_seedbank.png` — 真2-1（night）chooser→确认→Battle；`R142HdSeedProbe`日志 `hd_800.log` **4/0**，chooser与battle最后绘制均 `source=larger-mip texW=50`。
- 1280×720（16:9 wide，visible1066×600）：`1280x720_chooser.png`、`1280x720_battle_seedbank.png`；`hd_1280.log` **4/0**，同样 `larger-mip texW=50`。
- 商店中文（2×分辨率）目录 `store800/` 与 `store1280/`：
  - `store_zh_page.png` — 商店页实际植物卡（PACKET_UPGRADE/POOL_CLEANER/RAKE 后两植物卡）使用统一HD底图；
  - `store_zh_buy_confirm.png` — 中文购买确认“购买这个物品？/你确定要购买这个物品吗？”是/否；
  - `store_zh_not_enough.png` — 中文余额不足；
  - `store_zh_more_slots.png` — 中文更多卡槽；
  - `store_en_buy_confirm.png` — EN确认仍English；每次 `R140S SUMMARY pass=7 fail=0`（store_800.log/store_1280.log）。
- 目检：800挑卡网格所有卡底边框/圆角/太阳徽章更清晰一致，原低清紫色/灰色底消失；战斗种子栏6卡边框/标题更利落且与费用仍对齐、未裁错；1280 wide挑卡/战斗种子栏等比清晰、无拉伸/错位；中文弹窗文字/按钮正常。

### before（旧低清卡底对照，800/1280）

在 `before/` 子目录：`800x600_chooser.png`、`800x600_battle_seedbank.png`、`1280x720_chooser.png`、`1280x720_battle_seedbank.png`。由临时将1×选择切回旧seeds分支的对照构建拍摄（探针按预期报 `source=seeds texW=0` → 2/2 fail）；拍完已从备份恢复HD源码并**强制 `-t:Rebuild`**，最终源码/探针重新确认 `larger-mip texW=50`，legacy分支无残留。before/after同分辨率同场景可比：before卡周/文字为原50×70图集发糊且背景cel不一（紫/灰/绿混杂），after边缘更清晰且统一绿色大卡包。

## 验证

| 项 | 结果 |
| --- | --- |
| dotnet build（最终源码，强制Rebuild） | **0 errors** |
| Core full | **2028 passed / 0 failed** |
| LevelScene --selftest | exit0，**239/0** |
| R142HdSeedProbe real800 | **4/0** |
| R142HdSeedProbe real1280wide | **4/0** |
| R140StoreZhProbe real800（after） | **7/0**，含store_zh_page新shot |
| R140StoreZhProbe real1280wide（after） | **7/0**，含store_zh_page新shot |
| git diff --check | exit0 |

## 未做/边界

- 这是主观清晰度优化，没有做SSIM/锐度指标；目检为主。
- 传送带路径未单独截图（它与种子栏/选卡/商店共享同一 RuntimeSeedPacketRenderer.DrawCore 与本轮同一底图分支；代码路径确认）；本轮截图代表 chooser/bank/store。
- 未替换非植物卡商店ICON或重画背景；`Store_PacketUpgrade.png`低清叠卡图标仍是原资源；未改任何 cost/CPU/RNG/关卡数据/玩法。
- **以上为第一轮；商店专用HD mirror见下方R142b补轮，现商店页全部有镜像的底图（含PacketUpgrade/车体/背景）已实际HD。**
---

# R142b 补轮 — 商店页 HD mirror 真正启用（全局 HdTextures 仍 OFF）

> 用户/lead指出上轮“无HD商店资源”结论不准确：`assets_local/generated/hd_texture_pack/files/images/` 有26张 `Store_*` 高清镜像（背景日/夜、车体 color+mask、Next/Prev按钮、Sign、PriceTag、MainMenuButton、PacketUpgrade、TreeOfWisdom/Aquarium/FirstAid等）。本轮补做商店专属HD，未commit。

## 根因

- HD mirror 的统一入口 `MenuAssets.TextureAbsolute` 走 `HdTexturePack.ResolveUnderIfEnabled(HdTexturesEnabled,...)`；`HdTexturesEnabled=>HdTexturePack.Active=>Requested && IsInstalled`，`Requested`读 `MenuSettings.HdTextures`（默认false）。所以默认截图虽然HD pack已安装，所有 MenuAssets 纹理还是回原始startup_slice低清图。
- `StoreScreenOverlay.BaseTexture`/`ItemTexture` 原来都走 `_assetsMenu?.Texture(...)`，MaskedBaseTexture也直接 `_assetsMenu.Texture`，因此商店整车/背景/按钮/商店图标均受全局HD OFF影响。
- 未改全局默认：不把 `MenuSettings.HdTextures` 默认翻ON，避免动打包/其它屏幕范围；仅商店本地强制HD镜像。

## 修复（仅 StoreScreenOverlay 商店层）

- `StoreScreenOverlay.BaseTexture(relative)`：先用 `HdTexturePack.ResolveUnderIfEnabled(true, Assets.RootPath, fullPath)` 解析镜像；存在则 `Image.LoadFromFile(hdPath)`→`ImageTexture.CreateFromImage`，与全局HdTextures设置无关；缺失/空图/异常回退原 `_assetsMenu.Texture(relative)`。
- `MaskedBaseTexture(colorRelative,maskRelative)`：color+alpha mask都改从本地 `BaseTexture`（HD镜像有 `Store_Car.jpg.png` + `Store_Car_.png.png`、CarClosed同理，同尺寸604×462；镜像缺失即原图回退）。
- `ItemTexture` 的非reanim图标（PacketUpgrade、AquariumGardenIcon、FirstAidWallnutIcon、MushroomGarden、TreeOfWisdom、PvZIcon等）改走本地 `BaseTexture("images/"+relative)`，自动用HD镜像；reanim图标仍走原路径。
- `LocalizedTexture`未改：中文烘焙的 Store_Sign/按钮优先于本商店HD fallback（硬用HD Sign会变英文，不能破坏本地化）；英文时 Localization.Texture 返回 null→BaseTexture 用英文HD Sign。
- 新增只读诊断：`StoreHdTextureCount`、`StoreOriginalTextureCount`、`StoreHdFailedTextureCount`。
- Store self `TextureFilter=Linear` 原本已有；HD镜像全部与原图同尺寸（26张均检过：800×600背景、604×462车体color/mask、508×124 Sign、138×80按钮、65×65 PacketUpgrade等），所以沿用原布局/绘制矩形/alpha compositing，不改尺寸/位置/玩法/数值。

## 验证与对照截图

- 真窗双分辨率，`R140StoreZhProbe` 明确在启动前 `MenuSettings.HdTextures=false; Save()`；两分辨率均新增断言通过：`globalHd=False hdTextures=18 originalFallback=0 failed=0`，总 **8/0**（800/1280各）。日志 `store_800.log`/`store_1280.log`。
- 有HD（本轮新拍，force HD store even global OFF）：
  - `store800/store_zh_page.png`、`store1280/store_zh_page.png` — 背景/车体/阴影/按钮/价格牌/PacketUpgrade等颜色更饱和、边缘更清楚锐利，车体mask对齐无缺失/白边/错位；中国标题Sign保持中文原字体（HD Sign是英文，强行替换会错语言，因此中文priority保留）；植物卡继续用2× SeedPacket_Larger mip。
  - `store800/store_zh_buy_confirm.png`、`store_zh_not_enough.png`、`store_zh_more_slots.png`、`store_en_buy_confirm.png` 及 `store1280/` 同名 — 弹窗中文/按钮/价格/coin钱包仍正常；HD背景日间车体背景更清晰。重跑 R140StoreZhProbe 800/1280 各 **8/0**。
- 无HD/旧商店对照（本轮改代码前同探针刚生成的 `store_zh_page.png` 拷出）：`nohd_store800/store_zh_page.png`、`nohd_store1280/store_zh_page.png`。目检对比：旧版背景/车身轮廓/车灯纹路灰蒙、边缘软；HD版车灯纹理、木纹、树叶、价格标签明显更锐，未见过曝/错色/遮挡。
- 代码范围：仅 `src/UI/Menus/StoreScreenOverlay.cs` + `src/Dev/R140StoreZhProbe.cs`（加诊断断言/强制 global Hd OFF）+本报告更新。未动 `MenuSettings.HdTextures` 默认、未动 `MenuAssets`/`HdTexturePack`、未全局开 HD、未改其它屏幕。

## 本轮补充验证

| 项 | 结果 |
| --- | --- |
| build | 0 errors |
| Core | 2028/0 |
| selftest | 239/0 |
| R140StoreZhProbe real800（HD store on, global OFF） | **8/0**，hdTextures=18 failed=0 |
| R140StoreZhProbe real1280wide（同上） | **8/0**，hdTextures=18 failed=0 |
| R142HdSeedProbe after final rebuild | 800 4/0, 1280wide 4/0（共享渲染器HD卡包不受影响） |
| git diff --check | exit0 |

## 取舍/限制

- 中文本地化烘焙的 `Store_Sign` / dialog button localized art 不用英文HD mirror；这是保留中文正确性的有意优先级。英文store标题用HD mirror。
- HD pack并非每个非Store图标都有镜像（如部分小图标/SeedPacketFlash/coinbank原图可能本就有HD或fallback）；加载诊断originalFallback=0 failed=0说明当前实际渲染用到的18个底图纹理全部有HD镜像；未逐个肉眼比对所有子页icon。
- 不重绘任何资源、不改布局、不改玩法/数值/存档/语言/全局HdTextures。
