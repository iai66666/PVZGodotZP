# 高清模式（r107，r108 修复，可选本地层）

用户提供的**原版替换式高清修复 PAK**可让本工程在原版素材上叠加一套"高清修复"贴图。
该层完全本地、默认关闭、可随时关闭回退；仓库不提交任何 HD 贴图。

## 0. 开关与生效

- **位置**：主菜单/暂停 → Options（保持 r106 原 4 项，无新增）→“更多设置”普通页 → 第 2 行 **HD Textures / 高清模式** checkbox。
  - 第 1 行仍是 16:9 Widescreen（原 rect 471,241,46,45，不动）。HD 行 rect = **(471, 296, 46, 45)**（同尺寸，10px 间距，不压 Back (218,432,360,100)）。
  - 页面数据驱动行顺序：`widescreen16x9` → `hdTextures`（`MoreSettingsPage.SettingRowCount == 2`, `LastSettingRowId == "hdTextures"`）。
- **持久化**：`user://menu_settings.cfg` 的 `[video] hd_textures=true|false`（`MenuSettings.HdTextures`，默认 **false**）。`widescreen16x9` / 音频 / 全屏 / 3D 加速不动。
- **生效时机**：
  - **主菜单即时**：在 MoreSettings 点 HD → 页面自己的背景/checkbox 立刻换新；点 Back 关闭页面时 `SelectorMenuScreen.RefreshAssetsForHdChange()` 重新创建 `StartupAssets/MenuAssets/ReanimAssetLibrary` 并用与 16:9 切换相同的重建路径刷新菜单；返回值后 Options 也是新的 HD 资产。16:9 开关与 HD 可任意组合、互不覆盖。
  - **关卡内即时（r108）**：暂停 Options → MoreSettings 点 HD 时，`HdTexturePack.RefreshRegisteredTextures()` 对已经加载的同一批 `ImageTexture` 原地 `ImageTexture.Update`（HD 开/关双向）。登记点覆盖 `MenuAssets.TextureAbsolute`（菜单/UI/背景）、`ReanimAssetLibrary.TryAttachImage`（同时重跑 `SandAlphaEdges`）、`ActorShadow`、`LimbParticleTextures`、金币图；`MoreSettingsPage` 之后 Back 关页时 `LevelScene` 还会调 `RuntimeSeedPacketRenderer.InvalidateCache()` 清掉已光栅化帧与 `_sourceImages` 副本。**同一 LevelScene / 同一 LevelRuntime 的 Tick/BattleTick/阳光/RNG state 都不前进**，不重进/不重开；`MenuAssets.HdTexturesEnabled` / `ReanimAssetLibrary.HdTexturesEnabled` 改为实时读 `HdTexturePack.Active`，后续按需加载的图直接取当前模式。
  - **边界**：16:9 专属宽图、locale overlay、字体页、未映射的 bundle 生成图不被 HD 替换（原优先级不变）；主菜单 Back 仍走原有 `RefreshAssetsForHdChange` 整层重建。r107 的“只在新进关生效”已被上述原地刷新取代。
  - **镜像根候选（r108）**：依次探测 `PVZ_HD_TEXTURE_ROOT`（如设置）→ 当前实际 startup_slice 根（`PVZ_STARTUP_ASSET_ROOT` 优先，否则 `MenuAssets.ResolveRoot(null)`）的父目录 `hd_texture_pack` → 默认/source 布局（含 `res://assets_local/generated/hd_texture_pack`，导出后即 `<exe>/assets_local/generated/hd_texture_pack`）→ exe 旁 `assets/hd_texture_pack`、`<exe>/hd_texture_pack`、`<exe>/assets_local/generated/hd_texture_pack`。每个候选必须通过 `IsValidManifestRoot`（`kind == "hd_texture_pack"`、`files` 含非空 `mirror`、存在 `files/`）；第一个有效者胜出，无效/不存在的候选被跳过。开发树默认 `assets_local/generated/hd_texture_pack` 与发布包旧布局（r107 zip）都无需额外配置；推荐发布包再复制一份到 `assets/hd_texture_pack`（与 startup 同级，优先于 legacy 路径）。
  - 任何缺失/缺 manifest/加载失败都回退原版 startup_slice 贴图，不阻止启动；不会读 `widescreen_16x9` 目录充当 HD。
- `HdTexturePack.Describe()` 日志输出 root / requested / installed / active / generation / files / hits / misses，便于探针对账。

## 1. 用户提供的 HD PAK（分析结论）

- 文件名：**植物大战僵尸高清修复贴图.pak**（用户提供）；**51,886,468 字节**；
  SHA-256 = `e6f5fab83d6a4d1072ee0951affc05e009d0aad9066c30a8998f6c8290325394`。
- **PopCap PAK v0**：整文件逐字节 XOR `0xF7` → u32 magic `0xBAC04AC0`、u32 version `0`、条目表
  (flags/nameLen/name/size/filetime，`0x80` END)、随后为顺序数据区。不是压缩包；条目名全 ASCII。
- 索引：**2413 条目** = 1961 png + 250 compiled + 166 ogg + 21 txt + 8 gif + 2 au + 2 mo3 + 1 xml + 1 js + 1 swf；
  index 109,028 B，payload 51,777,440 B，各项 size 之和 == payload（无重叠、无遗漏、无重名）。解析只读用户指定的 pak 路径。
- 布局：`reanim/`、`images/`、`particles/`、`data/`、`sounds/`、`compiled/reanim`、`compiled/particles`。
  本工程 bundle（startup_slice）把原版 pak 重新整理过（`reanim/textures/reanim/**`、`images/**`、`locale/**`、
  生成字体/JSON 等），所以 HD 侧不是逐路径直接拷贝，而是**按 文件名 stem + 同尺寸 + 像素相似度校验**映射回
  startup_slice 的相对路径（`tools/prepare_hd_texture_pack.py`）。
- **重要：HD pak 的贴图尺寸与原版相同（不是 2× 放大）**。它是颜色/边缘 alpha/无损化修复：mapped 中 48 个原
  bundle JPG（`background1.jpg`, `titlescreen.jpg`, `Almanac_*Back.jpg`, `Challenge_Background.jpg` 等）在 HD
  侧是 PNG；PNG 的 RGB/alpha 边缘也有修复（例：HypnoShroom_head / Chomper_topjaw / PotatoMine_body 透明区
  的可见像素平均差 ~10-14/255，背景图 ~6-9/255）。渲染尺寸、坐标、裁切、布局一律沿用原逻辑，不改。
- 音频：HD 的 170 个 sounds 与 bundle 同名的 103 个**全部字节相同** → 不覆盖音频。
- 字体：HD `data/*.png` 中与 bundle 页同名的（DwarvenTodcraft12/15/18/…/HouseofTerror28）**逐像素相同**；
  `_BrianneTod*`、`_Pico129` 等下划线页是转换器输入的黑底原图，不是可直接用的 BMFont 页 → 字体覆盖无收益，不映射。
- HD pak 内未发现独立许可/作者说明文件（只有 credits 的编译动画）；来源/许可说明见
  [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)。

## 2. 本地镜像（不提交）

`tools/prepare_hd_texture_pack.py --pak <用户 pak>` 只写：

```
assets_local/generated/hd_texture_pack/     (gitignored, .gdignore; 1492 PNG = 33,047,334 B)
  manifest.json          schemaVersion/kind/sourcePak{sha256,bytes,entries}/files{...}/counts/...
  files/<startup_slice 原相对路径>.png   ← 每个 lookup key 的 1492 个实际文件 (全部 PNG 字节)
  .gdignore   README.md
```

- **lookup key = 它替换的 startup_slice 原相对路径**（含原扩展名）；`manifest.files[key].mirror` 是
  `files/<key>.png` 实际文件。运行时的 `HdTexturePack` 读 manifest 得到 key→文件的映射。
  这样 JPG→PNG（如 `images/background1.jpg` → key 不变，内容为 HD PNG）与 alpha 合成变体互不冲突。
- 只抽/映射需要的贴图；**不写** `startup_slice/`、`widescreen_16x9/`、不改任何原版文件；不把整个 pak 解到工程。
- 当前映射统计（builder 每次打印并写 manifest）：
  - 扫描原始 bundle 贴图 1593（排除 `locale/`、`fonts/`、`previews/`、`reference/`、`sounds/`、`text/`、`reanim/json/`）。
  - **mapped 1492**（reanim 1148、images 261、root 83；源 1444 png + 48 jpg → 全部存为 PNG；大小合计 33,047,334 B）。
  - **identical skipped 5**：`images/Fertilizer.png`、`FlagMeterLevelProgress.png`、`FlagMeterParts.png`、
    **`images/packet_plants.png`**、**`images/seeds.png`**（HD 与原版字节相同 → 直接用原版，不复制）。
  - **unmapped 96**：全部是"HD pak 无同名 stem"的 bundle 本地生成图（`menu_*.png`、`options_*.png`、`packet_*.png`、
    `title_*.png/jpg`、`seed_chooser_*.png`、`sod*row_masked.png` 等）→ HD 模式下回退原版图，不缺图。
  - 0 ambiguous / 0 尺寸不一致；同名多候选用预乘 RGBA 缩略相似度选最近，>44/255 则拒绝（本次无一条触发）。
- **alpha 保留合成（16 张）**：bundle 有 16 张是"原版 JPG 颜色 + 下划线灰度 alpha mask"预合成的透明图
  （`SelectorScreen_BG_Left/Center/Right`、`CrazyDave_body1`、`ZombieNote*.png/Zombiefinalnote` 等）。
  HD 侧的颜色文件是不透明 PNG（对应原 JPG），如果直接替换会把透明 sprite 变成不透明矩形。
  builder 对"原图有透明 && HD 全不透明"的条目采用 **HD RGB + 原 bundle alpha**（manifest `alphaFromOriginal=true`），
  保持原形状/透明边；其余贴图保留 HD 自己的（已修复的）alpha。
- 重跑：`python -X utf8 tools/prepare_hd_texture_pack.py --pak "<pak 路径>" [--asset-root ...] [--out ...] [--dry-run] [--report ...]`。
  需要 Pillow（numpy 仅用于歧义相似度）。不联网、不依赖外部 PAK 库；PAK v0 解析实现于该脚本。

## 3. 优先级（代码位置即约束）

**16:9 专属宽图 > 本地化 locale 覆盖 > HD 镜像 > 原版 startup_slice。**

1. **16:9 专属优先 HD**：`WidescreenArt` 的 3 张主菜单宽图（`widescreen_16x9/main_menu/selectorscreen_bg.png` 1066×600、
   `_left` 609×680、`_right` 863×560）在 `TryBuildWideSelector` 里于原版/HD 定义之后强制覆盖
   `IMAGE_REANIM_SELECTORSCREEN_BG/_BG_LEFT/_BG_RIGHT`。所以 16:9 时三张宽图永远是宽图（HD 的原版 BG 仅 100×75，
   Left 476×680，Right 730×560，无法冒充）；宽 variant 的其它 45 个非专属符号照旧从（HD 的）原定义复制 →
   `wideHdSymbols=30`（探针），非专属云/花/中心图可 HD。r108 另恢复 Title 专用的 `widescreen_16x9/title/titlescreen.jpg`
   1066×600：TitleScreen 在 16:9 active 时直接画它，优先于 HD/原版 800x600 `_titleBackground`；4:3 或非 16:9 仍用
   （HD 开启时的）原版 800x600 title。除此之外 16:9 没有其它专属位图（MoreSettings 9-slice、Almanac/Award 与
   MoreSettings 的 r106/r107 派生都由原版 800 图运行时处理，HD 开启时它们自然用 HD 的同一张原版图作为输入，形状/坐标不变）。
2. **本地化优先 HD**：`locale/**` 永不进 HD 映射（`HdTexturePack.IsExcluded`）；`StartupLocalization.Texture`、
   `StartupLocalization.TryLoadLocalizedArt`、`LevelAssets.TextureLocalized` 仍先取 CN overlay；
   中文专属贴图/文字图不会被英文 HD 原图替换。`fonts/**` 同理排除。
3. **HD 镜像**：`MenuSettings.HdTextures == true` 且候选目录中存在有效 manifest 才启用（`HdTexturePack.Active`）。
   `MenuAssets`/`ReanimAssetLibrary` 的 `HdTexturesEnabled` 实时读该值；切换时已加载的 `ImageTexture` 由 `RefreshRegisteredTextures()` 原地 `Update`，未加载的图之后按需取当前模式。
4. **原版**：任何缺 key/缺文件/读图失败都回退原版。

### 3.1 覆盖入口（从原版 asset root 查找贴图的地方）

| 入口 | 位置 | HD 行为 |
|---|---|---|
| 菜单/UI/关卡图片统一入口 | `MenuAssets.Texture(relative)` → `TextureAbsolute(RootPath + relative)` | 全部走 HD（images/、reanim textures、root 图、选项/按钮/背景等） |
| 绝对路径贴图（字体页、store reanim 图标、CN overlay） | `MenuAssets.TextureAbsolute(fullPath)` | 仅 `RootPath` 内且非 locale/fonts 前缀才 HD；字体页/本地化原样 |
| reanim 部件 | `ReanimAssetLibrary.ResolveImagePath` → `ResolveOriginalImagePath` 后 `HdTexturePack.ResolveUnderIfEnabled(_hdTextures,...)` | 例如 `HypnoShroom_head`、`Chomper_topjaw`、`PotatoMine_body`、`SelectorScreen_BG.jpg` 等 1148 个 reanim PNG；`TryAttachImage` 的 `SourcePath` 即 HD 路径（已过 SandAlphaEdges 同管线） |
| reanim 外部加载器（金币光、粒子图） | 同 `ResolveImagePath`（`LevelScene.LoadReanimFileTexture`） | 返回 HD 路径 |
| 断肢/粒子 | `LimbParticleTextures.Load(relative, library)` | 先走 `library.ResolveImagePath`（reanim 符号 HD）；若返回 null（`images/spotlight2.png`、`icetrap.png` 等不在 reanim index）则对根相对路径再查 HD——有 library 用其当前模式、无 library 用全局实时开关；如 spotlight/icetrap 等 34 张 particles 映射。探针对 `spotlight2`（无 library）与 `icetrap`（传 library）两路都验证 hash |
| 植物/僵尸地面阴影 | `ActorShadow.LoadTexture(reanimRoot, "images/plantshadow.png")` | HD 候选优先（`images/plantshadow.png` 等） |
| 金币银行 | `LevelScene.EnsureCoinTextures` | `images/coinbank.png` 走 `HdTexturePack.Resolve`（HD 有映射） |
| 商店/F9 等通过绝对路径的图 | `StoreScreenOverlay.ItemTexture("reanim:...") → TextureAbsolute` | 走 HD（reanim 图标） |
| 字体 | `MenuFont.Load → TextureAbsolute(fonts/*_page.png)` | 排除 fonts/，原页（HD data 字体页相同/转换源，不映射） |
| 16:9 专属 | `WidescreenArt` 3 张宽图 | 永不被 HD 覆盖，优先级最高 |
| 种子卡包 | `RuntimeSeedPacketRenderer.DrawCore`（§4） | r115 起有 reanim 的卡在 HD 开/关都用缓存 reanim 首帧（HD 开为 HD 贴图光栅化）；sheet 仅无 reanim 时兜底 |

本地化 overlay 的 `TextureAbsolute(locale/...)` 因前缀排除不受 HD 影响。

### 3.2 种子卡包：魅惑菇 / 大嘴花 / 土豆雷

- **r115 用户规则（现行）**：有 reanim 的卡在选卡/图鉴/战斗 bank/传送带/掉落等所有卡包位置、所有 scale、HD 开/关，
  都优先使用缓存 reanim 首帧 `HighResolutionFrame`（240×240，图鉴里卡包同源；几何仍由
  `ResolveActorArtLayout` 与原 actorCardArt 数据决定，不重排/不缩放公式改动）。因此
  CHOMPER / HYPNO_SHROOM / POTATO_MINE 在 HD 关闭的 1-8 选卡里不再走旧的 50×70 `packet_plants.png` cel，
  与图鉴/其他 reanim 卡包一样清晰；其余原本就走 reanim 的卡不变。
- 历史背景：r95/r97 曾按原版 ≤1× 分支让 `packet_plants.png` 的 13 个预烘焙 cel（Chomper cel1、Hypno cel2、
  PotatoMine cel0）优先，r107 只把 HD ON 的三张改回 reanim；用户确认 r95 的“复古 cel”方向不是本作想要的，r115 统一撤销该优先。
  本 HD pak 的 `images/packet_plants.png` 与原版字节相同；真正被 HD 修复的是三株的 reanim 贴图
  （`HypnoShroom_*` / `Chomper_*` / `PotatoMine_*`）。HD ON 时同一缓存帧由 HD reanim 贴图光栅化（切 HD 后纹理实例 id 变，帧缓存自动失效重建）；
  HD OFF 时用原版 reanim 贴图光栅化，两者都比 50×70 预烘焙 cel 清晰。
- `packet_plants.png` 只做最后兜底：无可用缓存 reanim 的 sheet-only Actor（如 TALL_NUT）或 reanim 缓存构建失败时仍画原 cel（不空白）；
  非 Actor 的 Image 卡继续走图片路径。`TALL_NUT` 无 reanim，HD 开/关仍为 `sheet`。
- 探针 `R107HdTexturesProbe --case=cards` 记录每张卡的 `LastIllustrationSource` 与 240×240 帧 digest（r115 更新断言）：
  - HD OFF：HYPNO_SHROOM/CHOMPER/POTATO_MINE = `reanim`，SUNFLOWER = `reanim`，TALL_NUT = `sheet`。
  - HD ON：三张 = `reanim`，SUNFLOWER = `reanim`，TALL_NUT = `sheet`；4 张 reanim 帧 digest 全部随 HD 改变（240×240）。
  - `R115SeedPacketVisualProbe` 真窗矩阵（4:3 800×600 / 16:9 1280×720 × HD off/on）：1-8 选卡 enters Chooser、pool=49、
    三张 + SUNFLOWER=`reanim`、TALL_NUT=`sheet`，4×7 checks/7 pass；真实 1-8 选卡截图见工作目录。r95/r97 旧截图与旧“HD OFF 期望 sheet”的记录为历史，不再作为当前验收期望。

## 4. 失败/边界

- `HdTexturePack.Active == false`（默认/off/无 manifest）时所有入口与 R106 基线逐字节同路径（不读 HD 目录）。
- HD 开着但文件缺失 → 逐 key 回退（`misses` 计数）。缺 manifest → 警告一次并使用原版。
- **不做**贴图重采样/放大；HD pak 的贴图尺寸与原版相同，本工程保持所有布局、裁切、坐标、9-slice、缩放公式不变。
- **不改** 原版 Options 的 4 项、16:9 在更多设置、r106 MoreSettings 普通页/9-slice/Almanac 柔化等逻辑；
  HD 行只加在原 16:9 行下方。
- 只验证 4:3 800×600 与 16:9 1280×720；1920×1080 的 r102 套件继续覆盖。
- 历史：r95 种子包 `work/r95-seedpacket/REPORT.md`，r97 `work/r97-chooser-slots/REPORT.md`，
  r106 宽屏 `work/r106-widescreen/REPORT.md`，r107 `work/r107-hd-pak/REPORT.md`，
  r108 根候选/有效 manifest 校验 + 关内原地热刷新 `work/r108-hd-fix/REPORT.md`。