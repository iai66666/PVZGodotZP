# W5 Bugfix R144 — Flag泳池外观核查 / Blover后宽屏Fog固定多一列 / Pool阴影纠正 / 紫卡与SplitPea卡面 / 罐子阴影 / 宽屏Fog额外copy

> 未commit。证据根目录 `work/w5-research/r144-bugfix/`。生产改动：`LevelScene.cs`、`LevelScene.Fog.cs`、`LevelScene.ScaryPotter.cs`、`RuntimeSeedPacket.cs`、`Data/GameData/cards.json`；探针 R144FlagPoolProbe/R144FogBloverProbe/R144PotShadowProbe 及 R141/R142/R143探针小改。

## 1) Flag Z_04 泳池鸭子圈/水面 — 当前HEAD真窗未复现差异；未改代码

`R144FlagPoolProbe.cs/.tscn` 真实3-1泳池，真实 `SpawnZombieAtForTest` 在water row2生成 Z_01@360 与 Z_04@540，冻结wave，真实Step+Sync。
- 12 ticks（入水下降期，二者都 `anim_walk`/Flag因源强制 `anim_walk2`）：两方 `PoolWaterAppearanceActive=True`；`Zombie_duckytube visNow=True hidden=False ignoreClip=True`；`Zombie_whitewater hidden=False`但 walk 帧无cel，故visNow=False（与源 reanim：whitewater只在250..291 swim，ducky 0..177/250..291/429..450/454..791）。
- 120 ticks（入水下降完，`PoolState.Normal` 后StartWalkAnim选泳姿）：Z_04与Z_01 **都** `active=True anim=anim_swim`，ducky visNow=True，whitewater visNow=True，whitewater2 hidden=False 仅death帧无cel；Z04 `ignoreColor/ignoreExtraAdditive=True`仅whitewater（源SetupWaterTrack）。
- 层级/companion：Z_04 `Companion#ReanimPlayer idx0`，`Body#ReanimPlayer idx1`，Companion在Body后面不会盖 ducky；bodyZ=0 spriteZ=0 compZ=0。池row实拍 `pool_flag_before.png`(12t) 与 `pool_flag_after_swim.png`(120t)：Flag与普通僵尸都有黄色鸭子圈、游动后都有白色水花。日志 `flag_before.log` / `flag_after_swim.log`。
- 结论：当前HEAD的Flag池水外观工作正常，没有可修的复现；未改poolWater数据、Flag隐藏tracks或companion顺序。如用户仍见异常，需具体关卡/生成tick/截图（可能是旧包或特定后期phase）。

## 2+C) Blover吹雾后回雾 16:9右侧缺块 — 宽屏固定多画1个copy（4:3保持原样）

- 线索：R142 `DrawFog` 已对宽屏右边界+1px safety margin；R144真实 `Runtime.BlowFogWithBlover()`→`countdown=4000`→完整3900+ticks的逐帧探针（`R144FogBloverProbe` real1280x720，真实4-2、SeekTo chooser、真实ConfirmChooser、Battle，逐步rt.Step + ProcessFrame + FramePostDraw，读 copies/_lastFogCoveredRightX/fogLayer.Position/WsSpan/fogOffset）。
- 修复前：Blow后offset 0.02→4.98→…→max→回0.02完整返回，gapFrames=0；最紧margin只到 **-1.11px**（tick边界过渡，仍只是贴边sub-pixel安全垫，不是用户要的稳覆盖）。
- 按用户/lead明确指令：`LevelScene.Fog.DrawFog` 宽屏 copies = `FogRules.RightColumnCopyCount(...) + 1`；**4:3分支仍恒1**，不改fog网格/opacity/时序/gameplay。R141FogProbe旧期望已同步（wide 2→3，4:3仍1）。
- 修后真窗 `fog_after/`/`fog_blover_after.log`：Battle基线 copies=3 covered=1075.02 span=933；Blover4000→返回全程 **gapFrames=0 maxMargin=-81.11px minMargin=-727px**，PASS；`fog_after/blover_t*.png` 保存全程各阶段（含回雾前中后）。
- 4:3不进入wide分支，源码仍原1 copy；未重跑R141完整双窗门（仅改探针期望并编译）。

## 3) 泳池小推车启动前阴影仍偏左 — R144改为源scale1 top-left直取

- 源 `PvzpDrawImageCelCenterScaledF` 710-724：scaleX==1 && scaleY==1 时走 `g->DrawImageF(posX,posY)`，pos是top-left，**没有cel/2居中**；只有非1缩放才用unscaled centre。
- 源POOL：aShadowX=mPosX-7-17=-24；aShadowY=mPosY-alt+47-8=+39；1×1直接top-left。R144把pool分支改为直接 `rect = new Rect2(_runtime.MowerX(row)-24 - StageCameraX, _runtime.MowerY(row)-MowerAltitude(row)+39, 86,36)`，去掉CenterScaledTopLeft调用（按lead指出上轮center处理错位）。
- Roof scaleY1.2仍保留CenterScaledTopLeft(1,1.2)（R143的liveY-alt+11/Running+36不动），land分支未动。

## 4) 紫卡/特殊卡颜色：恢复packetBackgroundCel语义 + 保持HD

- R142把全部底图统一成绿色SeedPacket_Larger导致 premium8(紫卡) 与 IMITATER(灰特殊卡) 丢色。
- R144在 `RuntimeSeedPacketRenderer`：普通cel2直接使用2× SeedPacket_Larger mip；cel1 premium紫卡、cel0 Imitater灰卡从2× SeedPacket_Larger**实时派生HD变体**（100×140→alpha mip链，1×仍原生50×70），再走原灰化/冷却/dark clip。
- cel1颜色参考原始 seeds.png cel1，按cel2→cel1逐通道比例重着色高清底；保留黄色太阳、阴影细节，不换成低清紫图。cel0按原cel0亮度/灰度映射对HD做灰度（含太阳变灰）。其它未知特殊cel回退原seeds cel（不误染绿）。新增缓存 `_backgroundVariantMips`、诊断 `LastBackgroundVariantCel`。
- 未改 packetBackgroundCel 数据（原本正确），未改植物插画/tint/价格/冷却/clip。
- 真窗（`R142HdSeedProbe --purple=1` real2-1）800/1280各 **4/0**；选卡与战斗种子栏均选入 GATLING_PEA,TWIN_SUNFLOWER,WINTER_MELON,COB_CANNON,IMITATER,SPLIT_PEA。截图：
  - `purple800/800x600_chooser.png`、`purple800/800x600_battle_seedbank.png`；`purple1280/1280x720_chooser.png`、`...battle_seedbank.png`。
  - 目检：GATLING/TWIN/WINTER_MELON/COB_CANNON等为高清紫卡；IMITATER槽为灰度卡；普通卡仍绿；bank里同样紫/灰/绿分明；颜色为饱和浅紫边框/天空，不是全低清原cel放大。
- 商店：`R143StoreStatusProbe` 的sold profile设置为已拥有 GATLING_PEA+RAKE 且4 packet upgrades，真实StoreScreenOverlay页面显示已购卡GATLING为紫色紫卡并覆SOLD_OUT；800 `store/store_en_soldout.png`/`store_zh-Hans_soldout.png`，1280 `store1280/...`；各2/0（字体探针check）。真实买后卡仍紫。

## 5) 4-5 Scary Potter罐子阴影错位 — 已修

- 源 `GridItem::DrawScaryPot`315-322：aXPos=GridToPixelX-5, aYPos=GridToPixelY-15；阴影 param=(aXPos-5, aYPos+72)，`PvzpDrawImageCelCenterScaledF(...,scale=1.3)`。非1缩放保持unscaled86×36中心固定，top-left=param + (43,18)*(1-1.3)=param-(12.9,5.4)。
- 旧代码 `Rect2(x-5 - sw*.5, y+72 - sh*.5, sw,sh)` 用了**scaled**尺寸做center，等于向左多偏43、向上多偏3；屏幕上看阴影跑到罐子左上方。修复用 `ShadowGeometry.CenterScaledTopLeft(x-5,y+72,86,36,1.3,1.3)`，rect宽111.8高46.8。只改ScaryPotter绘制；其他actor/plant/mower shadow未动。
- 真窗 `R144PotShadowProbe` 真实4-5 Scary Potter（level35/terrain Night active pots15），截图 `pot/pots_800.png`；阴影现在落在每个罐子正下方，不再向左错开。

## 6) Split Pea 种子包缺后脑勺/后向豌豆 — 已修

- 原版 ReanimatorCache 对SplitPea卡面画3层：body `anim_idle` + 前头 `anim_head_idle` + 后头/后向豌豆 `anim_splitpea_idle`。Runtime `TryResolveActorParts` 已通过attachment自动画前头；`cards.json actorCardArt.SPLIT_PEA` 之前只有scale/offset无extraAnimations，所以缺第三层。
- 修 `cards.json` actorCardArt.SPLIT_PEA 增 `extraAnimations:["anim_splitpea_idle"]`（不重复加anim_head_idle，因为Actor路径已从Attachment画前头）；store显式Reanim路径仍用almanac已有的两个extra。
- 真窗purple800 bank最后SplitPea槽（真实Level使用它）放大 `purple800/bank_splitpea_zoom.png`：现在可见前头向右、后头向左，不再像单头双发；chooser real480/1280截图也可目检。

## 验证汇总

| 项 | 结果 |
| --- | --- |
| build | 0 errors |
| Core | **2028/0** |
| selftest | **239/0** |
| validate-data | exit0 crossIssues0 cards50 |
| R144FlagPoolProbe | exit0；12t/120t两份真窗日志+图；当前HEAD无差异未改 |
| R144FogBloverProbe real1280，修前/修后 | 修前 gap0但maxMargin -1.11px；修后 copies3，maxMargin **-81.11px**，gap0 |
| R142HdSeedProbe --purple real800 /1280 | 各 **4/0** |
| R143StoreStatusProbe real800 /1280 (GATLING owned) | 各 **2/0**，紫卡soldout截图 |
| R144PotShadowProbe real4-5 | exit0，15 pots截图 |
| scoped git diff --check | exit0 |

## 边界/说明

- 1(Flag)与2(Blover gap metric)没有在本席探针复现到用户描述的正缺块/缺ring；Flag用真窗/状态数据证明当前HEAD行为正确，未改。Fog按用户明确“多加一格”的要求直接宽屏固定+1 copy；不再依赖+1px。
- 紫卡HD变体是runtime以原2x Larger的detail + 原seeds cel色板比例重着色；不是原版官方紫高清重绘，肉眼颜色语义/细节兼顾。
- R144FogBlover全返回采集约3900 ticks耗时~2min；after截图在 `fog_after/`。
- 未commit；未改release。