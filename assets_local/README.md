# assets_local（本地资源，Git 忽略）

此目录存放从你合法拥有的《植物大战僵尸》安装提取/转换而来、仅供本机运行的素材，**不要提交到 Git**。

## 目录

- `generated/startup_slice/` —— 运行时主素材（图、音频、reanim、字体、本地化等）。
- `generated/widescreen_16x9/` —— 16:9 主菜单/标题扩展贴图（HenryJk/PvZWidescreen，GPL-3.0）。
- `generated/hd_texture_pack/` —— 仅商店页使用的 29 张高分辨率贴图（高清模式设置已移除，不是全局 HD 模式）。
- `generated/startup_slice/images/hd/` —— v1.0.18 三模式选关页的 4× 派生高清层（10 张 PNG + `challenge_manifest.json`，由 `tools/prepare_challenge_hd.py` 从 startup_slice 原图生成；原图始终保留，缺失时逐文件回退）。
- `generated/app_icon.ico` —— 从原版 `PlantsVsZombies.exe` 提取的多尺寸应用图标（16/32/48/256），Windows 导出的 exe 图标。

## 获取

在仓库根目录 README 的“资源文件下载”一节找到网盘包，下载后解压到仓库根目录，使 `assets_local/generated/...` 出现即可。

不要提交、不要上传到 GitHub；素材权利归 PopCap/EA，仅供本地同人使用。详见 `docs/ASSET_POLICY.md`。
