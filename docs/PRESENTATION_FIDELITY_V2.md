> **已过时（historical，pre-level-runtime-rebuild）**：文中 BattleScene/BattleViews/WaveDirector/ZombieGaitAnimator/
> GameOverCutscene 已删除；实现映射见 `docs/LEVEL_SCENE.md` 与 `docs/ACTOR_RUNTIME.md`。以下保留为证据摘要。

# Presentation fidelity v2 — evidence → implementation → test

Evidence: work/pvz_research/evidence/presentation.md
No production level-id branches. Assets stay under Git-ignored assets_local.

## 1. Sfx

| cue | evidence | implementation | test |
|---|---|---|---|
| sun | SOUND_POINTS 46, call 0x40C22D | BattleSoundBank sun_collected files points.ogg, SoundId 46 | self-test "sound ids match original" |
| coin | SOUND_COIN 93 | coin_collected cue coin.ogg, id 93 | same |
| shooter | SOUND_THROW 61/62, calls 0x45EC4A/0x460348 | shoot cue throw.ogg/throw2.ogg, ids 61/62 | "shoot cue uses THROW 61/62" |
| puff | SOUND_PUFF 89 | puff cue puff.ogg, id 89 | sound ids |
| chomp | 28/29 | chomp cue chomp/chomp2, ids 28/29 | sound ids; cutscene uses cue |
| scream | 163 | scream cue scream.ogg, id 163 | sound ids |
| losemusic/pause | 41 / 43 | lose/pause cues | sound ids |

Boundary: some coin/puff/scream call sites are indirect; IDs and resources are exact.

## 2. Zombie speed

Evidence PickRandomSpeed @0x524A70: normal/cone/bucket RandRangeFloat(0.23,0.37);
<0.3 -> animTicks12 else 15; flag 0.45; pole 0.66..0.68; initialization order
x then speed.

Implementation: World.SpawnZombie (generation path) sets Speed and
ZombieEntity.AnimTicksPerFrame. WaveDirector draws x before SpawnZombie, so the
speed draw stays in zombie initialization, not wave composition.

Test: five "zombie speed X" self-test checks (range + ticks per type).

## 2b. Zombie walking (UpdateWalking @0x52AA40, Animate @0x52BCA0)

Evidence: fields +0x2C mX, +0x34 mVelX, +0x38 counter, +0x40 animTicks,
+0x44 animFrames, +0x48 frame, +0x4C prevFrame; Zombie.json anim_walk
_ground frames44..90 x=-9.8..40.0 (net49.8); planted platforms61..66/84..90.

Implementation: ZombieEntity carries AnimCounter/AnimTicksPerFrame/AnimFrames/
Frame/PrevFrame and the simulation Animate updates them (eating frameLength6/
chilled12). ZombieGaitAnimator reads the real bundle _ground track; visual mX
advances only by track delta, returns 0 in planted windows; the view seeks the
reanim walk phase from the same cursor. Chilled halves gait rate. --demo=gait
shows the actual frames 44/50/58/61/66/70/84/90.

Test: "zombie _ground gait platform/moving/speed" (loads net49.8, planted delta
0, non-planted delta nonzero, 0.23 vs 0.37 trajectories differ).

Boundary: reanim units -> final pixel scale remains a runtime measurement;
backwards direction math exists but no current zombie walks backwards.

## 3. HUD

Evidence Board::GetSeedPacketPositionX @0x41C210, GetSeedBankExtraWidth
@0x41C290, SeedBank::Draw @0x489630 -> SeedPacket::Draw @0x488220 at 0x4897B2.
ui_coords.json: 3 visible slots first_center132/pitch75/frame72x70/art50x70.
ui_coords_night.json: 6 slots area60..455, shovel460..530 (measured first
packet x95/pitch59); extra width 0/60/76/112/153.
Sun text x=0x22 - StringWidth/2, y=0x4E, CONTINUUMBOLD14; out-of-money
counter%20<10 red.

Implementation: presentation.seedBankSlots selects a data-driven layout:
1-slot 96/frame72/art50 (1-1, one shadow); 2/3-slot 96/75/frame72/art50;
6-slot area60 with first packet95/59/frame59/
art50/shovel460x60; 10-slot 79/51/frame50/extra153/shovel610x72. Every visible
slot has a frame shadow; hit uses frame, packet/cooldown uses art. Sun center
SunCounterCenter=(34,78), DrawCentered uses BitmapFont.Measure; red flash counter.

Test: "seed bank slot layout matches reference", "seed bank extra width matches
layout", "seed card frame/art rects", "sun counter position", pause z-order.

Boundary: CONTINUUMBOLD14 absent from generated fonts (DwarvenTodcraft24
fallback); packet internal shadow layer order still not line-by-line classified.

## 4. Game over

Evidence CutScene::UpdateZombiesWon @0x43C410, constants @0x64FE50:
5100/5600 chomp, 6000 scream, 7000/8000 shake, 11000 GameOver; losemusic 41;
adventure dialog text empty.

Implementation: GameOverCutscene (100 Hz) + BattleScene cutscene state; text
"ZOMBIE ATE YOUR BRAINS!", scream/chomp cues, shake offset, GameOver art and
losemusic at 11000. --demo=lose fast-forwards for the art screenshot.

Test: "gameover cutscene timing"; audio ids; 1-1 lose screenshot.

Boundary: indirect sound calls and exact shake magnitude; adventure dialog stays
empty.

## 5. Pause

Evidence en_05_pause_menu.png; FUN_004502C0 @0x4502C0 creates GAME PAUSED /
Resume Game / Click to resume game; dark layer must cover coins/suns/particles;
bright sun ring is additive glow not selection.

Implementation: modal layer (z above entities/HUD) draws full-screen 0.55 black,
then pause panel; no menu-shaped hole or bright ring. Fallback dialog text is
GAME PAUSED / Click to resume game / RESUME GAME. Self-test asserts z order.
Resume/Restart and panel sliders are retained.

Boundary: original pause alpha/draw order not located; current full-dark order
is the chosen safe fix.

## 6. Music

Evidence audio-music-layers/bgm_layers.json/report:
melody/drums/hihats assets, loop 50.050635/139.724626, 100 Hz, day scheme1:
OFF -> STARTING on >=10 zombies or huge-wave 400 ticks; START 400; hihat
linear 4 s; drums queue 100 then next 32-row mark; ON min 800; <4 FINISH 800;
drum fade 50.

Implementation: three AudioStreamPlayers (melody/drums/hihats) from
sounds/bgm_layers; MusicBurstStateMachine; pause freezes burst; huge event
trigger; audio-test prints bgmLayers.

Test: "bgm layers loaded", "music burst state machine"; audio-test
bgmLayers=melody+drums+hihats bgmOk=True.

Boundary: original UpdateMusicBurst address not located; behavior is explicitly
GOTY-crossed; mark times approximated at 2.084 s.

## 7. Remaining boundaries

- Zombie _ground units -> final pixel scale; no backwards gameplay case.
- Pause alpha/draw order.
- Music UpdateMusicBurst original address/32-row marks.
- Some coin/puff/scream indirect call sites.
- CONTINUUMBOLD14 font asset and packet internal shadow layer order.
