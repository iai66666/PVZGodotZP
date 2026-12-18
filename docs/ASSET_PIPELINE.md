# 资源提取与转换管线（AssetForge）

本文记录 `tools/assetforge` 的实现边界、格式事实、输出目录与使用规则。只处理用户本机合法拥有的原版安装；仓库不存放任何原版素材。

## 1. 输入与来源策略

| 来源 | 用途 |
| --- | --- |
| EN 1.0.0.1051（`main.pak`，25,020,334 字节） | 唯一像素级像素材质源：`images/`、`reanim/`、`particles/`、`sounds/`、`data/`、`properties/` |
| CN 1.0 汉化第二版图鉴加强（已解包目录） | 仅本地化：GBK `LawnStrings.txt`、6 组中文 DDS 位图字体、可选中文 UI 图 |

- CN 是 EN 的严格超集：2413 个 EN 文件全部存在；2324 个字节相同，89 个为中文重绘，250 个 `compiled/*` 与 EN 逐字节相同。因此动画/粒子管线只读 EN。
- 跨版本（GOTY 1.2 等）资源可能不同；本管线针对 1.0.0.1051，换版本须重跑并重新校验。

## 2. main.pak 格式（v0）

- 整文件按字节 XOR `0xF7`；随后 `u32 magic = 0xBAC04AC0`、`u32 version = 0`。
- 目录项循环：`u8 flags`（`0x80` = FILEFLAGS_END，`0x00` = 普通项）→ `u8 nameLen` → 文件名（ASCII，GBK 回退）→ `u32 size` → `u64 Windows FILETIME`。
- 数据区紧跟在目录表之后，按目录顺序连续存放、无对齐/压缩；`index_bytes + Σsize == 文件大小` 是完整性判据。
- 解包后逐条写文件并复算 size + SHA-256；结果写入 `en_manifest.json`（entry/size/sha256/filetime/offset）。

## 3. compiled 定义格式

`compiled/reanim/*.reanim.compiled`、`compiled/particles/*.xml.compiled`、`compiled/particles/IceTrail.trail.compiled` 共用容器：

- `u32 cookie = 0xDEADFED4`、`u32 uncompressedSize`、zlib 流。
- 解压后：`u32 schemaHash` + 顶层结构原始字节（32 位指针，指针值无意义）+ 按字段表顺序的修复流：
  - 字符串/图片/字体：`i32 len` + 字节；
  - 浮点参数轨道：`i32 nodeCount` + 每个节点 20 字节（`f32 t, f32 lo, f32 hi, i32 curve, i32 dist`）；
  - 数组：`i32 elementSize` + `count × elementSize` 原始字节 + 逐元素修复。
- reanim：`tracks` 数组（每项 12B：name*, transforms*, count）；transform 44B（`x,y,kx,ky,sx,sy,f,a` + image*/font*/text*）。所有轨道共享同一时间轴。
- particle：emitter 元素 356B（`0x164`），含 ImageCol/Row/Frames、Animated、ParticleFlags、EmitterType、Name、OnDuration、22 条轨道、Field/SystemField 数组、16 条轨道；空轨道由引擎默认值补齐（JSON 中以 `default` 标注）。
- trail：`ptr, MaxPoints, MinPointDistance, TrailFlags` + 5 条轨道。

## 4. reanim 坐标与播放规则

- 缺失值 `-10000` 表示“沿用上一帧”；每个轨道初值 `x=y=kx=ky=0, sx=sy=a=1, f=0`。
- 图片以**左上角**锚定在 `(x, y)`，缩放/旋转的支点也是左上角：`p' = R(kx,ky)·S(sx,sy)·(u,v) + (x,y)`，`u∈[0,w], v∈[0,h]`。`kx == ky` 时 `rotation = -kx` 度，`kx != ky` 为剪切，需要 2×3 矩阵绘制。
  推导：DrawTrack 先把矩阵平移 `+cel/2`，而 BltMatrix 的光栅顶点是 `±cel/2`，两项相消后锚点落在左上角；快速路径 `m02 - scale*w/2` 得到同一结果。Godot 用 `Sprite2D.centered=false`（或 centered=true 时 `offset=-size/2`）复现。
- 绘制顺序 = tracks 数组顺序（0 最底）。`parts` / `markers` 字段分别给出可见部件与无图控制轨。
- 具名动画：轨道名以 `anim_` 开头；解析后 `f >= 0` 的首末帧确定 `[start, end]`，帧率取 `fps`，时长 = 帧数 / fps。
- 分体角色（豌豆/寒冰/双发/机枪等）：body 播 `anim_idle`（叶/茎），head 播 `anim_head_idle`（头/脸/嘴），head 挂到 body 的 `anim_stem` 轨。挂接矩阵 = `T_parent(current) × inverse(T_parent(basePose))`，再乘以子轨道矩阵；basePose 默认取父动画起始帧。
- 1.0.0.1051 中 `PeaShooter.reanim` 是**双发射手**，`PeaShooterSingle.reanim` 才是普通豌豆射手（与 PvZ-Portable 的 ReanimationParams 一致）。

## 5. 输出目录（默认在 `assets_local/generated/`，Git 忽略）

```text
assetforge_out/
  en/                     解包后的 EN 树（2413 文件）
  en_manifest.json        EN 清单（sha256/大小/偏移）
  cn_manifest.json        CN 目录清单（可选）
  compare.json            EN/CN 差异明细（可选）
  reanim_all/             143 个 reanim JSON + index.json
  reanim/                 指定角色（含 PeaShooterSingle）样本 JSON
  particles/              106 个 particle JSON + index.json
  IceTrail.trail.json     trail
  fonts/                  20 个 BMFont .fnt + alpha 图集 + index.json
  LawnStrings.zh-CN.utf8.txt
  inventory.json          资源统计
reanim_test/              最小本地测试包（4 角色 + Award + 预览 + manifest.json）
  json/ textures/ previews/ manifest.json
```

测试包 `manifest.json` 描述：资源根（`textures/`）、每个角色的源条目 SHA-256、动画区间、body/head 组合与挂点、需要隐藏的附件轨道前缀、粒子清单、预览帧号。运行时按 `imagePathTemplate = textures/{rel}` 解析图片。

## 6. 命令

```powershell
$Out = "assets_local/generated/assetforge_out"
python tools/assetforge/assetforge.py extract  --en-dir <安装目录> --out $Out
python tools/assetforge/assetforge.py compare  --cn-dir <CN目录> --out $Out
python tools/assetforge/assetforge.py reanim   --en-dir $Out/en --manifest $Out/en_manifest.json --out $Out/reanim_all
python tools/assetforge/assetforge.py particle --en-dir $Out/en --manifest $Out/en_manifest.json --out $Out/particles
python tools/assetforge/assetforge.py trail    --en-dir $Out/en --out $Out/IceTrail.trail.json
python tools/assetforge/assetforge.py fonts    --en-dir $Out/en --out $Out/fonts
python tools/assetforge/assetforge.py strings  --cn-dir <CN目录> --en-dir $Out/en --out $Out/LawnStrings.zh-CN.utf8.txt
python tools/assetforge/assetforge.py inventory --en-dir $Out/en --manifest $Out/en_manifest.json --out $Out
python tools/assetforge/assetforge.py bundle   --en-dir $Out/en --manifest $Out/en_manifest.json --out assets_local/generated/reanim_test
python tools/assetforge/assetforge.py verify   --out assets_local/generated/reanim_test
python tools/assetforge/assetforge.py render   --en-dir $Out/en --manifest $Out/en_manifest.json --compiled PeaShooterSingle.reanim.compiled --attach anim_idle,anim_head_idle,anim_stem --out preview.png
```

或一次执行：`tools/assetforge/run_all.ps1 -EnDir <安装目录> -CnDir <CN目录> -Bundle assets_local/generated/reanim_test`。

## 7. 已知边界

- CN `font/font1-6.bin`（各 27,798 字节，私有格式、无 DEADFED4 头）未解码；中文 DDS 为 DXT3（768×512 / 1792² / 768×640 / 1024×640 / 1024×896）。中文 UI 若需原版字形，需要另行逆向或先用 TTF 回退。
- 粒子只做静态结构解码；`spawnRate` 等空轨道由引擎默认值补齐，运行时行为需在 Godot 侧实现后核对。
- 声音：166 个 OGG 可直接导入；`mainmusic.mo3`、`mainmusic_hihats.mo3` 需 MO3 解码器转码；`diamond.au`、`tapglass.au` 转 WAV；`SunFlower.swf`/`AC_RunActiveContent.js` 非运行时资源。
- reanim 图片锚点为**左上角**；离线预览与 Godot 运行时均按此规则。此前中心锚定造成的头/嘴/茎间隙已修正；修改渲染器时必须保持该锚点规则，不要用逐角色手调偏移。
- 字体图集若为黑底不透明页，转换器会生成“白 RGB + α=亮度”的新页；BMFont 中的空格宽度与 kerning 已从描述符补齐。

## 8. 许可证与素材规则

- `tools/assetforge` 为本次原创实现（MIT 兼容），只借鉴公开的格式事实与 PvZ-Portable/PopStudio 的格式研究结论，不复制其代码。
- 不提交、不发布任何原版素材、截图、转换产物；`assets_local/`、`docs/evidence/` 已在 `.gitignore` 中排除。
- 工具只读取用户指定路径，不联网下载素材；首次启动向导负责让用户选择 EN/CN 目录并在本机生成缓存。
- 详细政策见 `docs/ASSET_POLICY.md`。

## 9. r107 高清贴图包（可选本地层，非 AssetForge 原版管线）

- `tools/prepare_hd_texture_pack.py --pak <用户提供的 植物大战僵尸高清修复贴图.pak>` 将用户提供的
  原版替换式 HD PAK（PopCap PAK v0、XOR 0xF7、2413 条目）按“stem + 同尺寸 + 像素相似度”映射回
  startup_slice 相对路径，只写 `assets_local/generated/hd_texture_pack/`（gitignored）。
- 1492 个映射文件（33,047,334 B，全部 PNG，源 1444 png + 48 jpg）；5 个与 HD 字节相同的保持原版
  （含 `packet_plants.png`、`seeds.png`）；96 个 bundle 本地生成图无 HD 对应，回退原版；16 张预合成透明图
  使用 HD RGB + 原 bundle alpha；不改 `startup_slice/` 或 `widescreen_16x9/`。HD pak 贴图尺寸与原版相同（不是放大）。
- 运行时 `HdTexturePack`（MenuAssets / ReanimAssetLibrary / particles / shadows / coinbank）只在
  More Settings → HD Textures 开启时按 manifest 取 `files/<key>.png`。优先级见 `docs/HD_TEXTURES.md`：
  16:9 专属宽图 > locale > HD 镜像 > 原版。HD pak 来源/许可：`THIRD_PARTY_NOTICES.md`（用户提供，包内未发现独立许可声明，不提交）。
- r108：`HdTexturePack` 对候选根逐一校验有效 manifest（`PVZ_HD_TEXTURE_ROOT` → 实际 startup_slice 根 sibling → `res://assets_local/generated/hd_texture_pack` → exe 旁 `assets/hd_texture_pack`/`<exe>/hd_texture_pack`/legacy `assets_local/generated`）；发布包把镜像放 `assets/hd_texture_pack` 或保留 `assets_local/generated/hd_texture_pack` 均可。关内切换走原地 `ImageTexture.Update` 热刷新（同一 LevelRuntime / RNG / 状态不动）。
