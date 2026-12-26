# R164 修复与两轮独立验收总报告

冻结 HEAD：f604ffb（R164修复提交）；build 0 errors；干净 APPDATA 1-1 selftest 239 pass / 0 fail。
最终视频：D:/all/项目/DSH工作区/deliverables/R164_final_evidence_videos.zip
（14 MP4，4:41.8，6 条真实连续视口帧 + 8 条总览/验证截图读数组片；索引逐条标注）。

## 本轮修复/确认
- 大蒜：第170 tick 只改 Row 到B，不瞬移Y；下一tick开始1px/tick滑行（100t）；YuckyFace 计数/动画停表、EatPlant early-return、grossout 脸图70..270；寒冰冻结时Y停途中但Row已B，脚底icetrap back/front显示，解冻继续。
- 灰烬爆前：巨人.64锤→DoSpecial压炸不砸扁；真Z_23篮球打死→不爆炸；啃咬零伤、Driven/SquishAllInSquare直压会爆炸；Jack爆炸杀灰烬但自身不爆；真墓碑顶掉；Cherry r115/Doom r250 的原版圆-矩形半径判定实测（0 mismatch，非3x3）。
- 舞王：偏右(+5.15px)原本已符合原版；无草皮行/池行不召；魅惑舞王重召伴舞继承魅惑；接触植物提前召唤；倒走遇魅惑僵尸先互啃再召；魅惑舞王月步仍向左；群组/黄油回归。
- 僵王：去掉R163的非原版BossReanimRepair；补upper/neck alpha伴生mask、innerjaw黑键、蓝眼/蓝口发光；正版俯身/吐球动作；机器人口/球时序与尺寸（169px原图scale）；球ground trace；屏幕四组Boss渲染层；右下FlagMeter Boss血条；完整机制回归（冰火互解、单行魅惑、站立免伤、清场、吐球冻结1HP等）。
- 魅惑：A切换啃魅惑僵尸；扶梯特例；互啃二类手持防具不吃伤、一类头盔吃伤；普通/魅惑巨人都不砸魅惑僵尸（恢复原版else分支，移除PVZP_DO_FIX_BUGS可选分支）；魅惑小丑只杀敌不伤魅惑植物。
- 杂项：5行气球影/身体偏移(+17)对行；空降蹦极手图层在cargo上方（10/11/12）；矿工磁吸后34→35→38、仍向左可进家；雪人掉4钻石(value100)、KilledYeti true；IMP行走用真_ground33点/62.9，live rate7.238。
- 爆炸范围：保持原版圆心+半径/行跨度，未写3x3特例；Zomboni CheckSquish 的 CanTargetPlant 门按原版（清醒灰烬不被车选）、巨人砸/僵王球 SquishAllInSquare 才压炸。

## 两轮独立验收
- 第1轮（r164-verify-a，自写6套真窗端到端探针）：218 PASS / 0 FAIL；clean selftest 239/0；R163Mower 53/0；93文件/54图。
- 第2轮（r164-verify-b，重新写7套真窗探针，独立于第1轮）：155 checks，154 PASS / 1 FAIL；clean selftest 239/0；R163Mower 53/0；100文件/51图。
- 第2轮唯一 FAIL：雪人“极低概率进家”未获源码/实测支持。自然timer 1500..2000、自然spawnX780..819；满排9列Wall-nut全梯 x0=780 T=2000 仍 minX≈-69.70（差30.3px到-100），tick2000折返；T_min≈2170>2000；全自然X 40值全扫 houses=0；梯子skip是原版源码几何必然。未改Yeti以避免造伪原版行为；需要用户给具体条件/实拍再复核。
- 未端到端验证（不计PASS）：ZOMBIE_PEA植物僵尸子弹（该树只有HEAD，无射手/弹定义）；已用真篮球同伤害路径覆盖。

## 复核细节/残余
- 第1轮文件 docs/evidence/R164/independent_verify_1；第2轮 docs/evidence/R164/independent_verify_2。
- 最终视频 docs/evidence/R164/FINAL_VIDEO/ + 交付目录 zip；索引说明连续与否。
- 其他小缺口（不阻本轮点名项）见各线 README：例如大蒜未逐10脸型sweep、Boss独立口部火星粒子未接、非点名Boss事件未逐条重测。
