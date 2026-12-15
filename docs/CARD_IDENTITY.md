# CardIdentity / CardCatalog（r26）

通用「卡片身份」与运行时卡包插画入口。目标：卡片不再绑定 plants.json 种子表 / Actor 表 / 关卡级烘焙 PNG——普通植物卡与非 Actor 特殊卡（如 Wall-nut Bowling 的 `EXPLODE_O_NUT`）由同一套身份解析、同一套 `RuntimeSeedPacketRenderer` 合成卡面。

## 1. 数据来源

| 来源 | 内容 | 示例 |
|---|---|---|
| `src/Data/GameData/plants.json` | 每个 PlantDef 自动生成一张 Actor 卡（`ArtKind=Actor`，`Cost=plant.Cost`，`RechargeTicks=plant.RechargeTicks`，`ShowPrice=true`，`SeedIndex`，`ActorId`） | `PEASHOOTER`、`WALL_NUT`、`REPEATER`…（49 张） |
| `src/Data/GameData/cards.json`（Core 内嵌 `PVZGodotZP.Data.cards.json`） | 非 Actor 卡：显式 reanim 或 image 插画、名称/说明 key、可选价格与冷却 | `EXPLODE_O_NUT`（当前唯一内建项） |

`cards.json` 条目字段（camelCase）：

```json
{
  "id": "EXPLODE_O_NUT",
  "displayNameKey": "EXPLODE_O_NUT",
  "tooltipKey": "EXPLODE_O_NUT_TOOLTIP",
  "fallbackName": "Explode-o-nut",
  "fallbackTooltip": "Explodes on contact",
  "cost": null,
  "showPrice": false,
  "rechargeTicks": 0,
  "isPlant": false,
  "reanim": "Wallnut",
  "animation": "anim_idle",
  "animTime": 0.0,
  "tint": [255, 64, 64, 255],
  "scaleX": 1.0, "scaleY": 1.0, "offsetX": 0.0, "offsetY": 0.0,
  "image": "", "imageX": 0, "imageY": 0, "imageWidth": 0, "imageHeight": 0
}
```

- `cost` 可空：`null` = 没有价格；`showPrice` 缺省 = `cost.HasValue`。
- `reanim` 与 `image` 二选一：`reanim` → `ArtKind.Reanim`（按 `animation` / `animTime` 采一帧缓存图，再乘 `tint` RGBA）；`image` → `ArtKind.Image`（贴图路径相对 assets 根，如 `images/foo.png`；`imageWidth/Height` 为卡片局部 1x 像素，缺省按比例适配到插画窗口 `(3,12,44,42)` 居中）。
- `scaleX/scaleY/offsetX/offsetY`：缓存帧绕卡片局部 reanim 原点 `(5,9)` 缩放/平移；默认 1/0 即原版 `DrawCachedPlant` 的 60×60 @ `(-5,-1)`。
- 卡 id 归一化为大写 canonical；查询大小写不敏感，并接受原版 `SEED_` 前缀（`SEED_EXPLODE_O_NUT` → `EXPLODE_O_NUT`）。
- 校验：重复/与 plant 冲突的 id、非法 tint 通道、`animTime∉[0,1)`、`reanim` 与 `image` 同时给出、只给一个图片尺寸等会抛 `InvalidDataException`。

### EXPLODE_O_NUT 原版依据

- `Plant.cpp gPlantDefs` 的 `SEED_EXPLODE_O_NUT`（0x31）：`REANIM_WALLNUT`、`mSeedCost=0`、`mRefreshTime=3000`、`mPlantName="EXPLODE_O_NUT"`；不在 plants.json/ActorCatalog 中。
- `ReanimatorCache::MakeCachedPlantFrame` 对 `SEED_EXPLODE_O_NUT` 特判：`SetColorizeImages(true); SetColor(Color(255,64,64)); DrawReanimatorFrame(..., REANIM_WALLNUT, "anim_idle")`（ReanimationLawn.cpp L233-238）。即 **Wallnut 的 anim_idle 首帧 × RGB(255,64,64)**（`tint: [255,64,64,255]`），最终插画与 WALL_NUT 形状相同、R 通道不变、G/B ≈ ×0.25。
- 卡面显示：`SeedPacket::Draw` 在 `HasConveyorBeltSeedBank()` 时 `aDrawCost=false`（不画 Pico129 价格）；`SeedPacket::DrawSeed` 走 `Plant::DrawSeedType` → `DrawCachedPlant`（同一 120×120/-20,-20 几何）。
- 名称/说明：`text/LawnStrings_en.json` 与 `locale/cn_shared/strings/LawnStrings.json` 已有 `EXPLODE_O_NUT`（Explode-o-nut / 爆炸坚果）与 `EXPLODE_O_NUT_TOOLTIP`（Explodes on contact / 僵尸接近后爆炸）。

## 2. Core API（纯 C#，无 Godot 依赖）

`src/Data/CardIdentity.cs`、`src/Data/CardCatalog.cs`，命名空间 `PVZGodotZP.Data`：

```csharp
CardCatalog catalog = CardCatalog.LoadEmbedded(gameData); // plant cards from gameData.Plants + cards.json
CardCatalog.Default;                                      // embedded plants.json + cards.json
CardCatalog.FromPlants(plants);                            // explicit PlantDef list + cards.json
CardCatalog.LoadFromDirectory(dir, plants?);               // dir/cards.json
CardCatalog.Create(identities);                            // pre-built identities (tests / dynamic)
CardCatalog.TryResolve(cardId, out CardIdentity id);       // static convenience → Default
catalog.TryGet(cardId, out CardIdentity id);               // instance, case-insens + SEED_ alias
catalog.Get(cardId); catalog.Contains(cardId); catalog.All; catalog.Count;
```

`CardIdentity` 关键属性：

- `Id`（canonical 大写）、`DisplayNameKey`、`TooltipKey`、`FallbackName`、`FallbackTooltip`
- `Cost`（`int?`，null=无价格）、`ShowPrice`、`HasPrice`、`RechargeTicks`
- `IsPlant`、`SeedIndex`（非 plant=-1）、`ActorId`（非 Actor=""）、`IsActorBacked`、`IsNonActor`
- `ArtKind`（`None/Actor/Reanim/Image`）、`Reanim`、`Animation`、`AnimTime`、`ArtTint`、`ArtScaleX/Y`、`ArtOffsetX/Y`、`ImageFile`、`ImageX/Y/Width/Height`
- `Source`（`plants.json` / `cards.json`）、`Evidence`

显示名称/说明由 Godot 侧 `LevelLocalization` 按 key 查（`loc.Text(identity.DisplayNameKey, identity.FallbackName)` / `loc.Text(identity.TooltipKey, identity.FallbackTooltip)`）；EN/CN 文本均已存在于 LawnStrings，Core 不依赖本地化文件。

## 3. 运行时渲染（Godot）

`src/Level/RuntimeSeedPacket.cs`：

```csharp
var renderer = new RuntimeSeedPacketRenderer(assets, data, catalog?); // catalog 缺省 = LoadEmbedded(data)
renderer.Draw(canvas, identity, origin, scale, style, priceFont);      // CardIdentity overload
renderer.Draw(canvas, cardId, origin, scale, style, priceFont);        // string overload (plant seedId 或非 Actor id)
```

- Actor 卡：`ActorCatalog` → 植物 reanim（body idle 首帧 + 可选 head overlay，`CacheAnimTime` 规则同 r21）。
- Reanim 非 Actor 卡：加载 `identity.Reanim`，取 `identity.Animation` 在 `AnimTime` 处的缓存帧（120×120，原点 20,20），光栅化后乘 `ArtTint`；随后按原版 `DrawCachedPlant` 几何 60×60 @ `(-5,-1)`（× scale）绘制。缓存 key 含 tint。
- Image 非 Actor 卡：`identity.ImageFile` 贴图绘制到 `ResolveImageRect` 决定的卡片局部矩形。
- 灰化/冷却/选中暗化：卡底 + 插画按原版 tint（grayness 128 / base 128 / 顶部 RGB64 clip）统一处理；价格永远最后黑字绘制。
- **价格省略**：`style.DrawCost == false` **或** `identity.ShowPrice == false` **或** `Cost == null` → 不画 Pico129 价格。Plant 卡价格每次从 `GameData.PlantDef.Cost` 实时读取；非 Actor 卡用 `CardIdentity.Cost`。
- conveyor 免费卡调用：`new SeedPacketStyle(0f, SeedPacketLayout.FullGrayness, false)`（无暗化、无灰、无价格）；`WALL_NUT` 直接用 plant identity，`EXPLODE_O_NUT` 自动 red Wallnut 且无价格（即使传 `style.Normal` 也不画价）。
- 保留旧字符串重载：`PEASHOOTER` / `WALL_NUT` / `EXPLODE_O_NUT` 都能查 catalog；未收录的旧 id 仍走 Actor legacy 回退。

## 4. 测试 / 取证

- `tests/PVZGodotZP.Core.Tests/CardIdentityR26Tests.cs`：嵌入式 catalog（49 plant + 1 non-Actor）、EXPLODE_O_NUT 字段、SEED_ 别名、非 Actor 声明校验（tint/animTime/冲突/image 尺寸）、动态数据 cost/recharge、EN/CN 文本键、目录加载校验。
- `tests/PVZGodotZP.Core.Tests/SeedPacketRuntimeTests.cs`：原 r21/r23 布局、Pico129、冷却底层仍通过。
- `src/Dev/CardIdentityR26Probe.cs/.tscn` + `work/r26-cards/`：真实 `RuntimeSeedPacketRenderer` 在 800×600 画板绘制 1-5 / 1-10 全部卡、EXPLODE_O_NUT tint/灰/冷却、无价格（conveyor 与 no-price 身份）、图片卡、30/60fps 与 slide-in 动画帧；`work/r26-cards/analysis.txt` 为像素断言结果。
