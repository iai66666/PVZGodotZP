# v1.0.17 Boss 机制核查 A-E

tree=tree-b0c6608ac6ceed10，未commit。

## A v117-trail-size：可测绘制参数与1051一致，未找到额外缩放，未盲改
- 原版 Fireball_Trail.xml：ground ParticleScale .1→[.5 1.1]@20%，ParticleDuration[500 600]，ImageFrames4，SpawnMinActive1，SpawnMaxLaunched1；embers ParticleScale[.2 .7]，SpawnRate15/s 至80%，SystemDuration400，duration[10 40]，Additive1。Iceball_Trail ground .1→[.5 1.5]@20%。
- 原版 resources.xml ZOMBIE_BOSS_FIREBALL_GROUNDPARTICLES / ICEBALL_GROUNDPARTICLES cols=4；PNG208x17 / 152x23→cel52x17 /38x23；additive PNG6x6 cols1。runtime startup_slice三PNG与前管源文件byte相同，particles.json columns相同。
- 原版 TodParticle.cpp 902-904 mParticleScale=aParticleScale*mScaleOverride；RenderParticle950-1015直接取cel并 TodScaleRotateTransformMatrix；EffectSystem.cpp426-441以cel宽高构造四顶点、坐标scale直乘；无额外百分比/全图因子。
- runtime真窗实测(work/v117_final_wide.log)：age520 fire trail nodes39 drawn154=ground39+embers115；ground ScaleX/Y .117..1.034，4帧0/1/2/3都有；embers .205..696，frame0；alpha ground.079..1、embers.125..1（原版fade）。即单粒子scale落在原版公式范围内，ground每system1、embers每system按15/s均活跃~2.95（duration10-40）。
- 加诊断后实测 ParticleEffectNode._Draw（v1.0.17诊断属性 LastSourceRect/LastDestRect/LastDrawScale/LastTextureSize/LastColumns）：tex208x17, cols4, src=(0,0)(52,17), dest=(-26,-8.5)(52,17), scale≈.971, globalScale=(1,1), nodeScale=(1,1), pos0；additive tex6x6 src6x6 scale.568。确认不是整张208x17，无额外canvas缩放。1024/800源图same。
- 结论：runtime粒子尺寸/缩放/帧/纹理/源矩形均逐项等于1051公式；154个是39个ground+115个ember的合法叠加，每物理粒子并无过大。未找到可源证支持的降scale改法，因此没有盲改粒子缩放（只保留诊断属性）。若要判“用户视觉仍大”，需同tick原版真窗截图做像素对照；仅source/model测量显示无差异。

## B v117-spit-chilled：已修+逐tick真窗
- 1051 Reanimation::Update 407-437: mAnimTime+=.01*mAnimRate/frameCount; ShouldTriggerTimedEvent1245-1254按mAnimTime区间。PlayZombieReanim2864-2876→UpdateAnimSpeed6563→ApplyAnimRate6553-6559：IsMovingAtChilledSpeed6507-6510 true若mChilledCounter>0，body mAnimRate*=.5（12→6，36→18等）。UpdateBoss10418-10437 HeadSpit .37/.42/mLoopCount都检查body mAnimTime；BossHeadSpitContact10136把driver改anim_laugh。
- 修：BossComponent HeadSpit用_headSpitAnimTime normalized clock（chill用6，未chill12，清冷恢复12，移冻停表）；driver SyncBossDriver不再用raw PhaseTicks>=140，而按_bossBodyAnimTime>=.42切laugh。
- 真窗row2 test：unchilled effect124/contact140/finish334（旧基线保留）；chilled effect247/contact280/finish667。tick140 bodyAnim=.21 active=False driver=anim_drive；tick247 animTime=.371；tick279 drive→tick280 laugh、body .42；tick281仍laugh。即旧“140t就喷+笑”完全消失。日志v117_final_wide.log。

## C v117-rv-stomp-audio
- 1051 Board::ShakeBoard9860-9864固定mShakeCounter=12（参数只有amountX/Y，无duration）。bundle原调用传ticks8/6错误；已把BossComponent全部Board::ShakeBoard调用改ticks12（intro .24/.79 Shake(1,4)两处、death .93 Shake(1,2)、StompContact Shake(1,4)、RVLanding Shake(1,2)）。
- 1051 BossStompContact9900-9913循环mRow target..target+1 且col>=5全部Squish，无NotOnGround过滤；runtime旧多写!NotOnGround会漏空中植物；已按源移除过滤。BossCanStompRow9886-9897仍保留!NotOnGround用于挑行（与Contact不同）。
- RV: BossRVAttack9737-9750 removes cold, Random targetRow0..3 col0..2, anim_RV_1@16, hydraulic_short；BossRVLanding9753-9777按矩形targetRow..+1 × targetCol..+2 Squish全体（无NotOnGround）、Shake(1,2)、PlaySample RVthrow、counter=500/5000/4000(if mode>=1)/6500(if mode>=2)。runtime现有同，且无“空区失败”分支（原版照常落地音/震/counters）。
- Stomp: BossStompAttack9850-9883 removes cold, counter5500..6500, pick rows with BossCanStompRow? no rows直接return（已置phase/counter但无动画音，runtime同）；选行→anim_stomp_1..4@12+hydraulic_short；Contact .5(row<2)/.55(row>=2) Squish、thump、Shake(1,4)。runtime已保留。
- 音效实际映射核实：thump=Foley gargantuar_thump.ogg pitch2；hydraulic_short=hydraulic_short.ogg pitch3；RVthrow.ogg存在且PlaySampleSfx文件直放（不走Foley变调）。RV/stomp均不 Destroy mower（1051这些函数无割草机调用）；割草机只有fireball sweep另有实现1050-10161未改。

## D v117-bungee-timing：根因是渲染帧漏步，不是.4事件阈值
- 1051 UpdateBoss10355-10361 BUNGEES_ENTER aBodyReanim->ShouldTriggerTimedEvent(.4)→BossBungeeSpawn；anim_bungee_1_enter 25f@12fps：T84起mAnimTime .4032>.4、previous .3984≤.4；runtime SpawnBungees在PhaseTicks84同tick，阈值本身同源，不是早一tick。
- 真根因：v1.0.15起presentation _bossBodyProgress每个渲染调用只+=一个update，而真实60fps render间隔内LevelRuntime可跑多个100Hz Step；so animation cursor永久落后 simulation（tick84 bungee已spawn，但arm pose还在更早帧→穿帮）。现 ApplyBossVisual missed=Host.Tick-_bossBodyProgressHostTick，逐tick用Reanimation::Update同式累积（loop wrap/clamp）；clip初帧也按前次render到当前gap补齐全部updates（非旧固定1）；冻结时PlantZombieActors2590旁调用HoldBossAnimationClocks()把hostTick对齐，thaw后不把冻结tick计入。driver也逐missed tick累积。
- probe模拟低FPS：BungeeAttack后连续84主机步无render→Frames：state83(Drop) phase0 three bungees, bodyAnim .4032=84*.0048（旧只会.0048）；再1 tick .408=85*.0048、clip anim_bungee_1_enter、25f、backArmcursor9.6768=source .4032*24。阈值/手臂帧一致。截图v117_bungee_t84_catchup_wide.png。
- 4:3与wide共用这一纯时序/boss clock路径（本次修改无viewport分支）；wide截图t84原始source pose保留。

## E v117-bungee-full-audit
- 1051 BossBungeeAttack9916-9926：RemoveColdEffects、phaseENTER、counter4000..5000、TargetCol0..2、anim_bungee_1_enter ONCE_HOLD blend20 rate12、FOLEY_HYDRAULIC_SHORT、FOLEY_BUNGEE_SCREAM；runtime同。
- BossBungeeSpawn9929-9940：At .4 → phaseDROP；3只AddZombieInRow(ZOMBIE_BUNGEE,0,0)，每PickBungeeZombieTarget(TargetCol+i)，mAltitude=mPosY-30。runtime同：真窗targetCol2→3只 cols2,3,4 rows4,4,0 x200/280/360 y430/410/50 alt400/380/20(各自Y-30) phase4。
- BungeeLanding1222-1269/UpdateZombieBungee1272-1319：dive8/tick、grassstep@alt<=2596且old>、finalboss无landing scream、umbrella branch、alt<=0落地、无cargo→AtBottom phaseCounter300 anim_idle blend5@24 mAnimTime=.5、grab whencounter<=0、anim_grab ONCE_HOLD@24、mLoopCount>0→LiftTarget+anim_raise@36、Rising+8直到600→DieNoLoot。runtime BungeeComponent已有这些状态/率/冷速(24*.5等)和动画clock。
- BossBungeeLeave9943-9957：phaseLEAVE、对still exiting follower buttered>0 DieWithLoot、anim_bungee_1_leave18f@18fps；BossAreBungeesDone9960-9977 any follower RISING→true（否则remaining==0）。真窗firstRise450，boss Leave451（Board迭代boss tick先于该follower，晚1tick属正常），idle551=leave+100 tick。
- DrawBungeeCord5770-5804：boss level且follower targetCol>bossTargetCol→clipTop默认55；boss phase BUNGEES_LEAVE时aClipAmount=TodAnimateCurveFloatTime(0,0.2,bossBodyReanim.mAnimTime,55,0,linear)。修复：BungeeCordTopClipWorldY不再用(PhaseTicks+1)/100，改读BossComponent.BodyAnimTime（presentation每tick从实际body mAnimTime写入）；chilled减半与漏帧后clip都正确。真窗验证rightcol3 bossCol2 cordnode ClipTopWorldY=55；leave结束回Idle clip默认55按源。
- 其他已核：finalboss无DrawBungeeTarget（5495）/无diving scream（1224）+BossBungeeAttack唯一开场scream（9925）；umbrella boing+umbrella及HitUmbrella anim_drop续播已既有；rope anchor/backrender orders/cargo shared methods已有；未发现额外可证缺口除cord clipping时间基。

## 改动文件/测试
- src/Actors/BossComponent.cs: B chilled HeadSpit clock; C shake12+Stomp filter; BodyAnimTime property for cord.
- src/Presentation/Actors/PlantZombieActors.Boss.cs: driver contact by bodyAnimTime; missed-host-tick catchup body/driver; initial updates; set BodyAnimTime; HoldBossAnimationClocks.
- src/Presentation/Actors/PlantZombieActors.cs: frozen branch HoldBossAnimationClocks; BungeeCordTopClip uses BodyAnimTime.
- src/Presentation/Actors/ParticleEffectNode.cs: A diagnostics properties only + rect locals no draw behavior change.
- src/Dev/V117BossSuite.cs 等探针(untracked不提交)。
- 最终真窗1280x720：V114BOSS SUMMARY pass=73 fail=0 (61旧+v117 12), exit0, no SCRIPT ERROR/FATAL/BOSS presentation warning。


## 回归与兼容补丁
- V114RegressProbe最终 **89 pass / 0 fail**（work/v117_regress.log）。其中旧SPIT 1HP Ice lock测试在thaw后仍带ChilledTicks（Ice-shroom ApplyChill2000），按新source-correct chilled clock：thaw→Defeated共756t（旧raw tick期望400-500是错的）；把untracked probe等待上限与期望改为750-1000后89/0。HeadSpit lazy init现在从PhaseTicks播种（direct-state ArmSpit probes phase100/336语义保留：phase100对应.303、phase336≥1立即finish）；正常自然入口不变（chilled247/280/667仍全PASS）。
- 追加归档：v117_final_wide.log/v117_regress.log；V114RegressProbe.cs(untracked改动)。


## A 追加修正（审计原版实拍定位：PARTICLE_ADDITIVE 256）
- v114-boss-audit 原版1051真机f0360 vs port age520：同逻辑尺度火球bbox 163x162 vs162x162；原版亮金像素1899/bbox177x146，旧port309/90x83。根因不是尺寸：Fireball_Trail_embers particleFlags256=PARTICLE_ADDITIVE（TodParticle.h第8位）；TodParticle.cpp992-993按DRAWMODE_ADDITIVE绘制；旧ParticleEffectNode全部当普通alpha。
- 实现：ParticleRenderItem新增Additive=(def.ParticleFlags&256)!=0；ParticleEffectNode拆normal(self)+additive child CanvasItem，child.Material=CanvasItemMaterial{BlendMode=Add}，共用DrawItemList同cel/scale/clip/color math，先normal后Add；DrawnAdditiveItemCount诊断，DrawnItemCount仍总drawn。ParticleStateLayer也同修（present_pickup/potted glow等走该层的256粒子；Credit原有Add material分离层仍兼容）。catalog含256 emitters: present_pickup3/3,potted_plant_glow2/2,potted_water_plant_glow2/2,fireball_trail1/2,credit_rayswipe10/11，均现在由Add pass处理。
- 真窗 post-additive：V114BossProbe **74 pass/0 fail**（+1 additive断言），V114Regress **89/0**；日志work/v117_additive_final_wide.log、v117_additive_regress.log，证据docs/evidence/v1.0.17/boss-mechanics/{logs,screens}。
- additive断言真窗：39 trail nodes, drawnSum154=normal ground39 + DrawnAdditiveItemCount115(原embers items115)，blend=Add, layerCount39, all39节点有Add child。此前(无Add)旧证据截图docs/evidence/v1.0.17/boss-mechanics/screens/v117_trail_dump.png；修复后新图 work/v114_boss/out/v117_trail_dump.png（已复制 screens/v117_trail_additive_final.png）。
- 同seed同state修复前→后像素measure（审计同ROI 615..810×240..390,先PIL resize1066x600）：changed368 px，全部变亮0变暗；changed mean RGB(149.4,109.3,79.8)→(160.3,117.9,103.4)，Δ=(+10.9,+8.6,+23.7)，maxΔ(56,91,117)。同audit金阈值(R>=150,G>=110,B<=110,R>=G-10): old280→new232（多数亮点B越过110由金变白金所以该严格gold计数下降）；warm放宽B<=210:1344→1356，hot63→65，bright>=150:1482→1493，maxlum232→234。视觉3x zoom: v117_trail_additive_zoom.png(上旧port/中newport/下orig参考)。
- 说明仍未达到原版audit的1899 gold：source-correct Add pass已生效于全部115 ember和所有flag256；本seed port at age520只有39 trail systems/115 embers，原版f360那次运行的spawn RNG/系统数未记录，该跨运行绝对gold差不能当同state像素回归；同state可证的是Add混合已由普通变Add、368像素全变亮。
