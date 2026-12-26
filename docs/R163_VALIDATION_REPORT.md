# R163 修复与验证总报告

状态：代码冻结 8fe8e04；build 0 errors；干净 APPDATA 1-1 selftest 239 pass / 0 fail。
最终视频：D:/all/项目/DSH工作区/deliverables/R163_final_evidence_videos.zip（23 MP4，9:28.9，37.5MiB；目录含 R163_FINAL_VIDEO_INDEX.md）。

## 已修 / 已核对主题
- 进家遮挡：HouseEntryClip按背景裁切(day/night -123; pool/fog -172; roof/boss -220,高187)；16:9 pre-1500早退删除，WalkIntoHouse布置从t=0一致；修正初始Y（平地290/roof250）。3-1/4-1/5-1/5-10 × 4:3/16:9 400 checks/0。
- 屋顶/泳池/迷雾门位：WalkIntoHouse StageHasPool X-=80（football -10）、屋顶 X=-180,Y=250,altitude 从0生效；mask坐标/z原本与源一致，修复在clip与入口。
- 火爆辣椒×蹦极：5-10自然Boss的Bungee Spawn用了随机行/错位位置，只改目标列；按原版在指定列重选 PickBungeeZombieTarget，row/X/Y/alt同步。高台JALAPENO同排烧2/3、异行1只不烧；修前0/3。5-5 BungeeBlitz载货Bungee原版免疫。
- 泳池鸭子圈水面：不改；3-1与4-1同配置状态字段一致(ducky/whitewater/clip88/alt-40)；白天对比度低不是缺效果，用户fog图是anim_eat（本无白水花）。最终并排视频02。
- 巨人 GARGANTUAR / REDEYE：walk/smash/throw/imp/land及death动画、影子、投掷条件/冷却、持物三态概率(10/25/65%)、灰烬(1799炭化/1800普通death)、空砸(实时PlantRect:南瓜>高坚果>其他)、南瓜套全植物压扁、地刺/地刺王区别、REDEYE半血、压扁Scale(1,.25)表现等。
- 舞王/伴舞：群组共享chill、一只黄油全团暂停、伴舞黄油恢复离队后不共享减速(原版bug)、暂停动画循环、群组chill动画rate；37/0。
- 全僵尸黄油：27有Sprite类型贴片/锚点/冻结/解冻及不可黄油类型强制显示API；41 episodes(35 pass+6 dataOnly N/A)。
- 屋顶空降/小鬼：冰菇冰消屋顶最后波空降(实测取消)，小鬼影直线，丢掷中可被Cherry/Cob/Doom炸没，Bungee始终在Boss之上(用户明确特例)。
- 小丑/土豆雷/梯子/倭瓜等：小丑早爆、POPPING无敌 vs Cherry/土豆雷/倭瓜/小推车；土豆雷1×2，倭瓜1格且等撑杆落地；撑杆不触发雷但被波及；梯子按格炸/同格雷消/铲/倭瓜等；矿工吃埋雷；跳起倭瓜被小丑；小丑爆心盒子3x3边界。57/0。
- 出怪规则：row0非生存不出Garg（Survival helper未接入口）；边界X补9类；Dancer非泳池相邻可playable。
- 僵王机制：冰火球植物/灰烬/土豆雷/地刺/南瓜、冰球只辣椒消/火球只冰菇消、魅惑啃咬行2一致与俯身植物可伤、站立免伤、击杀清场及第二只Boss、吐球中冻结锁1HP；Boss本体呈现补全；66/0。
- 丢车保护：普通丢车后两波0.01/0.5/1.0、僵王丢1路0.2%理论0.057%（全丢等权）；Boss火球SquishMower不写丢车；Boss HeadCounter死循环修复；53/0。
- 传送带：5-10容量10、完整间隔表、空盆≤2/≤5三投手/5或/3、花盆总数线性55→1、带≥4同卡→1、≥3→5、上一张/2、RV 500；其他传送带只通用规则。window20/0，19×8000统计。
- 雪橇小队：2后2前图层、tick同步、crash速率/同tick、上车altitude、无冰道破损下车；土豆雷整队炸/倭瓜等下车、59/0。
- 灰烬临界：按1051源码保持 >=1800→TakeDamage(1800,18)；普通恰好1800无灰烬无死亡动画（立即移除），巨人/红眼1800普通anim_death；1799炭化；1801剩1HP存活。防具：1800+盔1000盔0/本体1000存活；二类盾1000→死无ash。

## 最终验证
- build: 0 errors； clean APPDATA 1-1 selftest: 239/0
- 各线探针（均最终构建）：house400/0、dancer37/0、boss66/0、mower53/0、rules37/0、interactions2 57/0、conveyor window20/0、bobsled59/0、roof-imp47/0。
- 最终版视频（8fe8e04后录制/重跑）全部可解码；house8条连续片、ducky并排连续、辣椒×蹦极、Garg主片、舞王/黄油代表等为连续真窗视频；其余为明确标注的最终真窗截图组片/数据图组片，不冒充连续录屏。
- 原版依据/截图/探针在 docs/evidence/R163 各线目录；最终视频索引 docs/evidence/R163/FINAL_VIDEO/ 及交付目录。

## 限制
- 视频索引明确：非连续组片是 final HEAD 真窗截图/探针数据，不是录像。
- 生存无尽入口未实现；SurvivalEndlessSpawnRules仅纯规则helper。
- 部分高精度原版细节（火冰球 additive/superglow专用叠加材质、upright Boss上体为静态补位）在 docs/R163_BOSS_MECHANICS.md 和各 README有记录，未冒称像素级完整。
