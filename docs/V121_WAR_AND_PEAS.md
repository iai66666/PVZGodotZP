# v1.0.21–v1.0.22 ZomBotany / ZomBotany 2 (WAR_AND_PEAS, WAR_AND_PEAS_2)

Owner: v121-war-peas. Reference: EN 1.0.0.1051 (work/coffee_ref_repo/src/Lawn unless noted).

## Mode rules (MiniGameCatalog partial builders)
- `src/Data/MiniGameCatalog.WAR_AND_PEAS.cs`: `WarAndPeasLevelId = "MG-WAR_AND_PEAS"`, `BuildWarAndPeas(entry, data, canSpawnYetis=false)` (day, base 1-8).
- `src/Data/MiniGameCatalog.WAR_AND_PEAS_2.cs`: `WarAndPeas2LevelId = "MG-WAR_AND_PEAS_2"`, `BuildWarAndPeas2(...)` (pool, base 3-1).
- Challenge::InitZombieWaves 2435-2448 pool; Yeti appended when CanSpawnYetis (2489-2490).
- Board::PickZombieWaves 598-795: 20 / 30 waves; points = wave/3+1; flag waves (9/19 or 9/19/29)
  multiply points x2.5 (int truncation) and do NOT add ZOMBIE_NORMAL or ZOMBIE_FLAG (683-690);
  no mode multiplier; no Adventure introduction; no final PutInMissingZombies. Budgets:
  ZB1 spend = 1,1,1,2,2,2,3,3,3,10,4,4,5,5,5,6,6,6,7,17;
  ZB2 spend = 1,1,1,2,2,2,3,3,3,10,4,4,5,5,5,6,6,6,7,17,7,8,8,8,9,9,9,10,10,25.
- First wave countdown 1800 (Board 1236; Challenge::StartLevel does not override), countdown 2500+Rand(600),
  after-flag 4500. Starting sun 50, coin drops enabled (non-adventure).
- CutScene: scrolling intro, challenge-title house label (WAR_AND_PEAS / WAR_AND_PEAS_2), mower entry 550,
  Ready Set Plant 1830, no Dave (IntroEnd 6000, ReadyStart 6550, BattleStart 8380). Shovel shown.
- Seed chooser: banked seeds, all unlocked plants, policy=first-time with Index>7 => the chooser is always
  shown; target = min(6+purchases, GetSeedsAvailable(), pool) (fresh profile: Peashooter only).
- A13 fix: both builders are `IsMinigame=true` with `MinigameMode="zom_botany"` (registered in
  LevelVocab.MinigameModes; no special board-rule class, so LevelRuntime falls back to AdventureMode:
  banked chooser/sun/mowers). This makes ChooserAdventureReplay/ChooserIsFirstTimeAdventure false:
  1051 SeedChooserScreen 180-181 only runs CrazyDavePickSeeds for AdventureMode, so finished-adventure
  ZomBotany/ZomBotany 2 choosers open empty (no 3 locked Dave picks).
- ZB2 pool street preview: the forced pool-stage DUCKY_TUBE preview is mapped to Z_27 wearing the ducky
  tube (CutScene::PlaceAZombie 131-139). Implemented data-driven via `streetZombies.duckyPreviewActorId`.

## Plant-head zombies (Z_27..Z_32)
- Data: `src/Data/GameData/actors.json` entries Z_27..Z_32 (status=implemented) and projectile `ZOMBIE_PEA`.
  zombies.json values were already 1051-exact and unchanged.
- Visual attachment: `ActorDefinition.ZomBotany` (head reanim, attach track anim_head1 / Zombie_body,
  offset matrix, idle/shoot/jump clips, cracked image stages). Body hidden tracks per Zombie.cpp 712-856.
- Components (`src/Actors/ZomBotanyComponents.cs`):
  - `zomBotanyShooter` (Z_27 Pea / Z_30 Gatling): phase=150; Pea anim_shooting at 35, shot at 0;
    Gatling anim at 100, shots at 18/35/51/68; FOLEY_THROW cue; ZOMBIE_PEA 20dmg/3.33 backwards from the
    raw anim_head1 track translation (-9,+6, altitude subtracted for Pea only); ZOMBIE_PEA hits plants only
    (skips Puff/Sun/Potato Mine/Spikeweed/Spikerock/Lily Pad, overlap>8, TOPPLANT_EATING_ORDER, 20 dmg,
    eaten flash 25, FOLEY_SPLAT, PARTICLE_PEA_SPLAT at (X-3,Y+17), Die).
  - `zomBotanyJalapeno` (Z_29): body 500; counter=(int)((275+Rand(175))/Speed)*2; at 0 cues jalapeno+juicy,
    DoFwoosh(row) with same RNG/params as Jalapeno plant, ShakeBoard(3,-4), kills every on-ground plant in
    the row, DieNoLoot (no corpse/loot).
  - `zomBotanySquash` (Z_31, evaluated before walker): speed .79-.81; on the tick after eating begins:
    StopEating reroll, body anim_idle loop 12fps, head detaches anim_jumpup@24fps; rise 95 ticks
    curve(50,20) to cell centre, anim_jumpdown@60fps 10 ticks curve(10,0) -20..74; SquishAllInSquare at
    counter 2; thump + ShakeBoard(1,4) at 0 (100 ticks); head removed then TakeDamage(1800, 9U).
- Presentation (`src/Presentation/Actors/PlantZombieActors.ZomBotany.cs`, `Actor.ZomBotany.cs`): attached head
  player inline on body track with tint/additive/alpha sync, freeze rate 0 while buttered/ice/burned,
  cracked Wallnut/Tallnut image override, DropHead removes the plant head without PARTICLE_ZOMBIE_HEAD,
  detached Squash head draw with scale .75 and world position from the component.
- Tallnut spawn shift mPosX += 30 via `initializeSpawnXShift` in ZombieSpawnRules.RollInitializeX.

## v1.0.22 hidden-track fix (original zombie head peeking behind plant heads)
- Bug: Z_28/29/32 `hiddenTracks` listed the exact name `anim_head`, which does not exist in the
  Zombie reanim (tracks are `anim_head1`, `anim_head2`, `anim_hair`); 1051 uses
  `ReanimShowPrefix("anim_head", HIDDEN)` which hides `anim_head1` + `anim_head2`. The original gray
  zombie head remained visible behind the Wallnut/Jalapeno/Tallnut heads. Z_27/30/31 additionally hid
  `anim_head1` in data, which 1051 does not (Zombie.cpp 722-725 / 816-819 / 842-845).
- Fix in `src/Data/GameData/actors.json` (Z_27..Z_32, other zombie entries untouched):
  - Z_28 Wallnut, Z_29 Jalapeno, Z_32 Tallnut: tail = `anim_hair`, `anim_head1`, `anim_head2`,
    `Zombie_tie`; `zomBotany.blankBodyTracks = []`. (`anim_head` removed.)
  - Z_27 Pea, Z_30 Gatling, Z_31 Squash: tail = `anim_hair`, `anim_head2` (no `anim_head1`);
    `zomBotany.blankBodyTracks = ["anim_head1"]`.
  - Base generic hides (Zombie_flaghand, screendoor/ducky/whitewater arms, anim_tongue, Zombie_mustache,
    anim_screendoor, anim_cone, anim_bucket) retained.
- Runtime modelling of 1051 `mImageOverride = IMAGE_BLANK` on `anim_head1` (Pea/Gatling/Squash):
  `ZomBotanyVisualDefinition.BlankBodyTracks` (ActorDefinitions.cs); `EnsureZomBotanyHead`
  (PlantZombieActors.ZomBotany.cs) adds each name to the host body's `HiddenTracks` (inline-attached
  plant head still draws). Applied for both battle and street-preview actors.
- Checks: `catalog_check` adds six `v122.hidden <legacyId>` checks (anim_hair + anim_head2 present,
  literal `anim_head` absent, `anim_head1` in hiddenTracks iff Wallnut/Jalapeno/Tallnut, blankBodyTracks
  `anim_head1` iff Pea/Gatling/Squash). Probe adds live checks `zb1.hidden_head_tracks`,
  `zb2.hidden_head_tracks`, `zb1.plant_head_visible`, `zb2.plant_head_visible` and
  `v122.six_heads_closeup_hidden` (six zombies spawned together: live body HiddenTracks contain
  `anim_head1` + `anim_head2` + `anim_hair`, no bogus `anim_head`, head player present/visible).
- Evidence: before `work/v121_war_peas/out/before_v122/stills/zb2_actors.png`,
  `zb2_actors_crop.png` (gray original heads behind Z_28/Z_29/Z_32); after
  `work/v121_war_peas/out/after_v122/stills/six_heads_after.png`, `six_heads_after_crop.png`, all six
  heads clean; `zb2_intro_full_crop.png` (street preview pea-head), `zb2_actors_crop.png` (battle),
  `zb2_pool_ducky.png`; side-by-side `before_after_compare.png`.

## Verification
- Normal `dotnet build PVZGodotZP.sln -c Debug`: 0 errors.
- `work/v121_war_peas/catalog_check`: ALL PASS (45 checks; mode data incl. minigame tag, budgets, pools, composition, chooser, actors, hiddenTracks, projectile). (v1.0.22 adds 6 hidden-track checks.)
- `work/v121_war_peas/sim_check`: ALL PASS (14 headless checks: timings, Jalapeno row kill, Wallnut 1100/55 hits
  and head loss below 90 body, Tallnut 2200 + X shift, Squash launch/rise/fall/squish/thump/death).
- `work/v121_war_peas/probe` real-window Godot probe: 41/41 PASS, 0 failures (A13 finished-adventure checks:
  minigame tag, no adventure chooser flags, seeds=49 crazyPicked=0 bank=0 for both modes; v1.0.22 live
  hidden-track/plant-head checks and six-head closeup). Stills in
  `work/v121_war_peas/out/stills/`: zb1_intro, zb1_chooser, zb1_actors, zb1_battle, zb1_squash_jump,
  zb1_squash_fall, zb2_intro, zb2_chooser (full plant grid + ducky-tube pea-head street preview),
  zb2_actors (all 6 plant heads), zb2_pool_ducky (pea-head on ducky tube in water), zb2_battle.
- In-battle checks: zombie pea reduced a Peashooter 300->260; Squash launched, squished a Wall-nut and died.

## Notes / unverified
- Mind-controlled plant-head zombies always fire projectiles/hit plants like the non-PVZP_DO_FIX_BUGS 1051
  paths; not screenshot-verified.
- Buttered/iced head animation rate 0 is implemented from the source but not screenshot-diffed.
- Probe screenshots use Engine.TimeScale toggles for the chooser slide-in; no product code depends on them.
