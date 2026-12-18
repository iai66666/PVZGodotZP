# Tools

## capabilities

`tools/capabilities` 生成并校验仓库的当前能力表：从关卡 JSON、`actors.json`、`LevelSceneRoute` / `ActorCatalog` 与功能登记表生成 `docs/CURRENT_CAPABILITIES.md` 和 `docs/CURRENT_CAPABILITIES.json`，并由 `CapabilityReportTests` 逐字校验。用法与事实来源见 [capabilities/README.md](capabilities/README.md) 与 [docs/CURRENT_CAPABILITIES.md](../docs/CURRENT_CAPABILITIES.md)。

## assetforge

`tools/assetforge` 是资源提取/转换工具（Python 3.10+，Pillow + numpy）：

- 读取 EN `main.pak`（XOR 0xF7）并逐条校验 size/sha256；
- 解码 `compiled/reanim`、`compiled/particles` 与 trail；
- 转换 PopCap ImageFont 为 BMFont；
- 转换 CN GBK LawnStrings 为 UTF-8；
- 生成 `assets_local/generated/reanim_test` 本地测试包（4 角色 + Award 粒子）。

用法见 [assetforge/README.md](assetforge/README.md) 与 [docs/ASSET_PIPELINE.md](../docs/ASSET_PIPELINE.md)。

工具只处理用户指定的原版安装，不附带素材，也不联网下载素材；`assets_local/` 被 Git 忽略。
