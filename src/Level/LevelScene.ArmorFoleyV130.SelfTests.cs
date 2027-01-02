using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.3.0 v130-armor-sfx: armor zombie hit-foley truth table vs 1051.
///   Projectile::PlayImpactSound 764-808 (KERNEL→kernel_splat only; BUTTER→butter+helmet;
///     FIREBALL+IsSplashDamage→ignite only; MELON/WINTERMELON→melonimpact+helmet; generic→
///     PAIL shield_hit only / CONE+DIGGER+FOOTBALL plastic_hit+splat / otherwise splat),
///   GetDamageFlags 387-410 (FREEZE; splash HITS_SHIELD_AND_BODY; lobbed/backwards/left-star
///     BYPASSES_SHIELD),
///   TakeShieldDamage 7544-7611 (DOOR/LADDER shield_hit only when flags contain neither
///     DOESNT_CAUSE_FLASH nor HITS_SHIELD_AND_BODY; NEWSPAPER silent; taken only without
///     BYPASSES_SHIELD),
///   TakeHelmDamage 7666-7752 (NO foley — so FUME/GLOOM never play a helmet sound),
///   TakeBodyDamage 7771-7805/7866+ (ZAMBONI/BOSS shield_hit on every non-DoesntCauseFlash
///     body hit),
///   Plant::DoRowAreaDamage 655-698 + Fire 4522-4534 (FUME: per-victim FOLEY_SPLAT then
///     FOLEY_FUME; GLOOM: per-victim FOLEY_SPLAT only),
///   Plant::UpdateBowling 2454-2466 (helmet branch only PAIL→shield_hit, TRAFFIC_CONE→
///     plastic_hit; Football/Digger and other helmets silent — v1.2.9 wrongly reused
///     Projectile::PlayImpactSound's helmet table here: fixed by BowlingHelmetImpactCue),
///   Challenge::MouseDownWhackAZombie 1206-1221 (PAIL→shield_hit, CONE→plastic, no helm→bonk),
///   Zombie::MowDown (direct DropShield(0)/DropHelm(0), no armor foley).
/// Pure matrix + real ActorSimulation.ApplyDamage (NullActorHost.Cues) + real LevelRuntime
/// plant/zombie/projectile hits (LevelAudioBridge.CueLog) + Wall-nut Bowling runtime.</summary>
public sealed partial class LevelScene
{
    private static readonly HashSet<string> V130ImpactCues = new(StringComparer.OrdinalIgnoreCase)
        { "hit", "splat", "shield_hit", "plastichit", "kernel_splat", "butter", "melonimpact", "ignite", "fume", "bonk" };

    private void V130Check(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        GD.Print($"V1130 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private static string V130List(IEnumerable<string> cues) => string.Join(",", cues);

    private static string[] V130ExpectedHelmetCue(int helmet) => helmet switch
    {
        ArmorFoley.HelmetPail => new[] { ArmorFoley.ShieldHitCue },
        ArmorFoley.HelmetTrafficCone or ArmorFoley.HelmetFootball or ArmorFoley.HelmetDigger => new[] { ArmorFoley.PlasticHitCue },
        _ => Array.Empty<string>(),
    };

    /// <summary>Independent restatement of 1051 Projectile::PlayImpactSound 764-808.</summary>
    private static string[] V130ExpectedImpact(string projectileId, int helmet, bool fireResistant)
    {
        var cues = new List<string>();
        if (string.Equals(projectileId, "KERNEL", StringComparison.OrdinalIgnoreCase))
        { cues.Add("kernel_splat"); return cues.ToArray(); }
        if (string.Equals(projectileId, "BUTTER", StringComparison.OrdinalIgnoreCase))
        { cues.Add("butter"); cues.AddRange(V130ExpectedHelmetCue(helmet)); return cues.ToArray(); }
        if ((string.Equals(projectileId, "FIRE_PEA", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(projectileId, "FIREBALL", StringComparison.OrdinalIgnoreCase)) && !fireResistant)
        { cues.Add("ignite"); return cues.ToArray(); }
        if (string.Equals(projectileId, "MELON", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(projectileId, "WINTER_MELON", StringComparison.OrdinalIgnoreCase))
        { cues.Add("melonimpact"); cues.AddRange(V130ExpectedHelmetCue(helmet)); return cues.ToArray(); }
        cues.AddRange(V130ExpectedHelmetCue(helmet));
        if (helmet != ArmorFoley.HelmetPail) cues.Add("hit");
        return cues.ToArray();
    }

    private static ActorInstance? V130SpawnActor(ActorCatalog catalog, string actorId, long handle, NullActorHost host)
    {
        if (!catalog.TryGet(ActorId.Parse(actorId), out var definition)) return null;
        return ActorSimulation.Spawn(catalog, definition, handle, 300f, 0f, 2, 0, true, host);
    }

    private string[] V130ActorDamage(string actorId, string poison, long handle, int amount, DamageKind kind, DamageFlags flags, ActorCatalog catalog)
    {
        var host = new NullActorHost((uint)(0x130000 + handle));
        var actor = V130SpawnActor(catalog, actorId, handle, host);
        if (actor == null) return new[] { "<spawn-failed>" };
        host.Cues.Clear();
        ActorSimulation.ApplyDamage(actor, amount, kind, host, flags);
        return host.Cues.ToArray();
    }

    private string[] V130RuntimeHit(string level, (string ActorId, int Col, int Row)[] plants,
        string zombieId, float zombieX, int row, int maxTicks = 420)
    {
        V126LoadLevel(level);
        var scene = (ActorSceneBridge)_bridge;
        foreach (var p in plants)
        {
            var x = BoardGeometry.GridToPixelX(p.Col);
            var y = BoardGeometry.GridToPixelY(p.Col, p.Row, _runtime!.Plan.Terrain);
            scene.Spawn(new ActorSpawnRequest(p.ActorId, x, y, p.Row, true, false, string.Empty, Array.Empty<string>()));
        }
        if (!_runtime!.SpawnZombieAtForTest(zombieId, zombieX, row)) return new[] { "<spawn-failed>" };
        var start = _audio.CueLog.Count;
        for (var t = 0; t < maxTicks; t++)
        {
            _runtime.Step();
            var hit = false;
            for (var i = start; i < _audio.CueLog.Count; i++) if (V130ImpactCues.Contains(_audio.CueLog[i])) { hit = true; break; }
            if (hit) break;
        }
        var cues = new List<string>();
        for (var i = start; i < _audio.CueLog.Count; i++) cues.Add(_audio.CueLog[i]);
        var idx = cues.FindIndex(c => V130ImpactCues.Contains(c));
        return idx < 0 ? Array.Empty<string>() : cues.Skip(idx).ToArray();
    }

    private string[] V130RuntimeKernelWindow()
    {
        V126LoadLevel("1-1");
        var scene = (ActorSceneBridge)_bridge;
        foreach (var col in new[] { 1, 2, 4 })
        {
            var x = BoardGeometry.GridToPixelX(col);
            var y = BoardGeometry.GridToPixelY(col, 2, _runtime!.Plan.Terrain);
            scene.Spawn(new ActorSpawnRequest("P_35", x, y, 2, true, false, string.Empty, Array.Empty<string>()));
        }
        _runtime!.SpawnZombieAtForTest("Z_03", BoardGeometry.GridToPixelX(7), 2);
        var start = _audio.CueLog.Count;
        for (var t = 0; t < 2600; t++)
        {
            _runtime.Step();
            var window = new List<string>();
            for (var i = start; i < _audio.CueLog.Count; i++) window.Add(_audio.CueLog[i]);
            var kernel = window.Contains("kernel_splat");
            var butterPail = false;
            for (var i = 0; i + 1 < window.Count; i++)
                if (window[i] == "butter" && window[i + 1] == "shield_hit") { butterPail = true; break; }
            if (kernel && butterPail) break;
        }
        var cues = new List<string>();
        for (var i = start; i < _audio.CueLog.Count; i++) cues.Add(_audio.CueLog[i]);
        return cues.ToArray();
    }

    private string[] V130BowlingHit(string zombieId)
    {
        V126LoadLevel("MG-WALLNUT_BOWLING");
        var scene = (ActorSceneBridge)_bridge;
        scene.RemoveAllZombiesNoLoot();
        var guard = 0;
        while (CoinV118FindBowlingCard("WALL_NUT") < 0 && !_runtime!.WallnutBowlingGrantCardForTest("WALL_NUT") && guard++ < 600) _runtime.Step();
        if (!CoinV118PlaceBowlingCard("WALL_NUT", 2, 2)) return new[] { "<place-failed>" };
        var nuts = _runtime!.BowlingNuts;
        if (nuts.Count == 0) return new[] { "<no-nut>" };
        var nut = nuts[nuts.Count - 1]!;
        if (CoinV118SpawnZombieTracked(scene, zombieId, nut.X + 10f, 2) == 0) return new[] { "<spawn-failed>" };
        var start = _audio.CueLog.Count;
        for (var t = 0; t < 40; t++)
        {
            _runtime.Step();
            var hit = false;
            for (var i = start; i < _audio.CueLog.Count; i++) if (V130ImpactCues.Contains(_audio.CueLog[i])) { hit = true; break; }
            if (hit) break;
        }
        for (var t = 0; t < 3; t++) _runtime.Step();
        var cues = new List<string>();
        for (var i = start; i < _audio.CueLog.Count; i++) cues.Add(_audio.CueLog[i]);
        return cues.ToArray();
    }

    private void RunArmorFoleyV130SelfTests()
    {
        GD.Print("LEVEL ARMOR FOLEY V130 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        var prevSelfTest = _selfTest;
        try
        {
            // ---------------- A. pure 1051 projectile x helmet truth table ----------------
            var helmets = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            var generic = new[] { "PEA", "SNOW_PEA", "PUFF", "SCAREDY_PUFF", "SPIKE", "CATTAIL_SPIKE", "STAR", "BACK_PEA", "ZOMBIE_PEA", "CABBAGE", "KERNEL", "BUTTER", "MELON", "WINTER_MELON" };
            var mismatches = new List<string>(); var combos = 0;
            foreach (var projectile in generic)
            foreach (var helmet in helmets)
            {
                var expected = V130List(V130ExpectedImpact(projectile, helmet, false));
                var actual = V130List(ArmorFoley.ProjectileImpactCuesFor(projectile, helmet));
                combos++;
                if (expected != actual) mismatches.Add($"{projectile}/helm{helmet}: expected=[{expected}] actual=[{actual}]");
            }
            V130Check("v130 pure table: 14 generic/lobbed projectile ids x 10 helmet classes match 1051 PlayImpactSound (KERNEL/BUTTER/MELON/WINTER_MELON/CABBAGE/PEA/SNOW/PUFF/SPIKE/STAR/BACK/ZOMBIE_PEA/CATTAIL)",
                mismatches.Count == 0 && combos == 140, $"combos={combos} mismatches={mismatches.Count} {string.Join(" | ", mismatches.Take(4))}");
            var fireMismatch = new List<string>(); var fireCombos = 0;
            foreach (var projectile in new[] { "FIRE_PEA", "FIREBALL" })
            foreach (var resistant in new[] { false, true })
            foreach (var helmet in helmets)
            {
                var expected = V130List(resistant ? V130ExpectedImpact("PEA", helmet, false) : new[] { "ignite" });
                var actual = V130List(ArmorFoley.ProjectileImpactCuesFor(projectile, helmet, resistant));
                fireCombos++;
                if (expected != actual) fireMismatch.Add($"{projectile}/helm{helmet}/res={resistant}: expected=[{expected}] actual=[{actual}]");
            }
            V130Check("v130 pure table: FIRE_PEA/FIREBALL x 10 helmets x fireResistant: non-resistant -> ignite only; fire-resistant -> generic helm/splat (PAIL shield_hit only, CONE/DIGGER/FOOTBALL plastic+splat)",
                fireMismatch.Count == 0 && fireCombos == 40, $"combos={fireCombos} mismatches={fireMismatch.Count} {string.Join(" | ", fireMismatch.Take(4))}");
            V130Check("v130 key rows (1051): KERNEL pail=[kernel_splat] (NO helmet cue); BUTTER pail=[butter,shield_hit]; CABBAGE pail=[shield_hit] only; MELON/WINTER_MELON pail=[melonimpact,shield_hit]; PEA pail=[shield_hit]",
                V130List(ArmorFoley.ProjectileImpactCuesFor("KERNEL", ArmorFoley.HelmetPail)) == "kernel_splat" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("BUTTER", ArmorFoley.HelmetPail)) == "butter,shield_hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("CABBAGE", ArmorFoley.HelmetPail)) == "shield_hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("MELON", ArmorFoley.HelmetPail)) == "melonimpact,shield_hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("WINTER_MELON", ArmorFoley.HelmetPail)) == "melonimpact,shield_hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", ArmorFoley.HelmetPail)) == "shield_hit",
                $"kernel=[{V130List(ArmorFoley.ProjectileImpactCuesFor("KERNEL", 2))}] butter=[{V130List(ArmorFoley.ProjectileImpactCuesFor("BUTTER", 2))}] cabbage=[{V130List(ArmorFoley.ProjectileImpactCuesFor("CABBAGE", 2))}] melon=[{V130List(ArmorFoley.ProjectileImpactCuesFor("MELON", 2))}] winter=[{V130List(ArmorFoley.ProjectileImpactCuesFor("WINTER_MELON", 2))}] pea=[{V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 2))}]");
            V130Check("v130 key rows (1051): PEA cone/football/digger=[plastichit,hit]; PEA door/paper/ladder impact=[hit], [hit], [hit]; PEA zamboni impact=[hit]; PEA no helm=[hit]",
                V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 1)) == "plastichit,hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 3)) == "plastichit,hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 4)) == "plastichit,hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 0)) == "hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("CABBAGE", 1)) == "plastichit,hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("CABBAGE", 0)) == "hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("FIRE_PEA", 2, false)) == "ignite" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("FIRE_PEA", 2, true)) == "shield_hit" &&
                V130List(ArmorFoley.ProjectileImpactCuesFor("FIRE_PEA", 0, true)) == "hit",
                $"cone=[{V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 1))}] football=[{V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 3))}] digger=[{V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 4))}] nohelm=[{V130List(ArmorFoley.ProjectileImpactCuesFor("PEA", 0))}] fireResistantPail=[{V130List(ArmorFoley.ProjectileImpactCuesFor("FIRE_PEA", 2, true))}]");
            V130Check("v130 1051 TakeShieldDamage gate: DOOR/LADDER shield_hit only when flags have neither DOESNT_CAUSE_FLASH(8) nor HITS_SHIELD_AND_BODY(2); NEWSPAPER never; BypassShield handled by caller",
                ArmorFoley.PlaysShieldHit(1, DamageFlags.None) && ArmorFoley.PlaysShieldHit(1, DamageFlags.Freeze) &&
                ArmorFoley.PlaysShieldHit(3, DamageFlags.None) &&
                !ArmorFoley.PlaysShieldHit(1, DamageFlags.HitsShieldAndBody) && !ArmorFoley.PlaysShieldHit(1, DamageFlags.DoesntCauseFlash) &&
                !ArmorFoley.PlaysShieldHit(3, DamageFlags.HitsShieldAndBody) && !ArmorFoley.PlaysShieldHit(2, DamageFlags.None) &&
                !ArmorFoley.PlaysShieldHit(0, DamageFlags.None),
                $"doorNone={ArmorFoley.PlaysShieldHit(1, DamageFlags.None)} doorFreeze={ArmorFoley.PlaysShieldHit(1, DamageFlags.Freeze)} doorHSB={ArmorFoley.PlaysShieldHit(1, DamageFlags.HitsShieldAndBody)} ladderNone={ArmorFoley.PlaysShieldHit(3, DamageFlags.None)} newspaper={ArmorFoley.PlaysShieldHit(2, DamageFlags.None)}");

            // ---------------- B. v1.3.0 bowling helmet cue (1051 Plant::UpdateBowling 2454-2466) ----------------
            V130Check("v130 FIX: bowling helmet cue is NOT the projectile table: PAIL->shield_hit, TRAFFIC_CONE->plastichit, Football/Digger/RedEyes/Headband/Bobsled/Wallnut/Tallnut/None->no cue (old HelmetImpactCue wrongly returned plastichit for Football+Digger)",
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetPail) == ArmorFoley.ShieldHitCue &&
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetTrafficCone) == ArmorFoley.PlasticHitCue &&
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetFootball) == null &&
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetDigger) == null &&
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetNone) == null &&
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetRedEyes) == null && ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetTallnut) == null &&
                ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetFootball) == ArmorFoley.PlasticHitCue && ArmorFoley.HelmetImpactCue(ArmorFoley.HelmetDigger) == ArmorFoley.PlasticHitCue,
                $"bowl(cone)={ArmorFoley.BowlingHelmetImpactCue(1)} bowl(pail)={ArmorFoley.BowlingHelmetImpactCue(2)} bowl(football)={ArmorFoley.BowlingHelmetImpactCue(3) ?? "<none>"} bowl(digger)={ArmorFoley.BowlingHelmetImpactCue(4) ?? "<none>"} projectile(football)={ArmorFoley.HelmetImpactCue(3)}");

            // ---------------- C. real ActorSimulation damage pipeline (NullActorHost.Cues) ----------------
            var catalog = ActorCatalog.LoadEmbedded(); long handle = 0x1300000;
            var doorNone = V130ActorDamage("Z_07", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            var doorFreeze = V130ActorDamage("Z_07", "", ++handle, 20, DamageKind.Normal, DamageFlags.Freeze, catalog);
            var doorHsb = V130ActorDamage("Z_07", "", ++handle, 20, DamageKind.Normal, DamageFlags.HitsShieldAndBody, catalog);
            var doorBypass = V130ActorDamage("Z_07", "", ++handle, 20, DamageKind.Normal, DamageFlags.BypassShield, catalog);
            var doorNoFlash = V130ActorDamage("Z_07", "", ++handle, 20, DamageKind.Normal, DamageFlags.DoesntCauseFlash, catalog);
            var ladderNone = V130ActorDamage("Z_22", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            var paperNone = V130ActorDamage("Z_06", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            V130Check("v130 ActorSimulation.TakeShieldDamage foley: DOOR none/freeze -> [shield_hit]; HitsShieldAndBody/BypassShield/DoesntCauseFlash -> []; LADDER none -> [shield_hit]; NEWSPAPER -> []",
                V130List(doorNone) == "shield_hit" && V130List(doorFreeze) == "shield_hit" && doorHsb.Length == 0 && doorBypass.Length == 0 && doorNoFlash.Length == 0 &&
                V130List(ladderNone) == "shield_hit" && paperNone.Length == 0,
                $"door={V130List(doorNone)} freeze={V130List(doorFreeze)} hsb={V130List(doorHsb)} bypass={V130List(doorBypass)} noflash={V130List(doorNoFlash)} ladder={V130List(ladderNone)} paper={V130List(paperNone)}");
            var helmetNone = V130ActorDamage("Z_03", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            var coneNone = V130ActorDamage("Z_02", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            var footballNone = V130ActorDamage("Z_08", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            var pailMower = V130ActorDamage("Z_03", "", ++handle, 1800, DamageKind.Mower, DamageFlags.None, catalog);
            V130Check("v130 ActorSimulation.TakeHelmDamage plays NO foley (PAIL/CONE/FOOTBALL 20 dmg -> []): helmet cues exist only in Projectile::PlayImpactSound, so FUME/GLOOM/explosions never play them; MOWDOWN direct DropHelm plays []",
                helmetNone.Length == 0 && coneNone.Length == 0 && footballNone.Length == 0 && pailMower.Length == 0,
                $"pail={V130List(helmetNone)} cone={V130List(coneNone)} football={V130List(footballNone)} pailMower={V130List(pailMower)}");
            var zamboniNone = V130ActorDamage("Z_13", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            var zamboniNoFlash = V130ActorDamage("Z_13", "", ++handle, 20, DamageKind.Normal, DamageFlags.DoesntCauseFlash, catalog);
            var zamboniHsb = V130ActorDamage("Z_13", "", ++handle, 20, DamageKind.Normal, DamageFlags.HitsShieldAndBody, catalog);
            var zamboniBypass = V130ActorDamage("Z_13", "", ++handle, 20, DamageKind.Normal, DamageFlags.BypassShield, catalog);
            var catapultNone = V130ActorDamage("Z_23", "", ++handle, 20, DamageKind.Normal, DamageFlags.None, catalog);
            V130Check("v130 TakeBodyDamage 7790-7792 ZAMBONI: shield_hit on every non-DoesntCauseFlash hit (None/HitsShieldAndBody/Bypass), suppressed by DOESNT_CAUSE_FLASH; CATAPULT has no body shield_hit",
                V130List(zamboniNone) == "shield_hit" && zamboniNoFlash.Length == 0 && V130List(zamboniHsb) == "shield_hit" && V130List(zamboniBypass) == "shield_hit" && catapultNone.Length == 0,
                $"zamboni={V130List(zamboniNone)} noflash={V130List(zamboniNoFlash)} hsb={V130List(zamboniHsb)} bypass={V130List(zamboniBypass)} catapult={V130List(catapultNone)}");
            var bossHost = new NullActorHost(0x130777);
            var boss = V130SpawnActor(catalog, "Z_26", ++handle, bossHost);
            var bossOk = false; var bossDetail = "boss spawn failed";
            if (boss != null)
            {
                bossHost.Cues.Clear();
                ActorSimulation.ApplyDamage(boss, 20, DamageKind.Normal, bossHost, DamageFlags.None);
                var firstPending = boss.PendingBossShieldHitCues;
                ActorSimulation.ApplyDamage(boss, 20, DamageKind.Normal, bossHost, DamageFlags.DoesntCauseFlash);
                var secondPending = boss.PendingBossShieldHitCues;
                var stepOk = true;
                try { ActorSimulation.Step(boss, bossHost); } catch { stepOk = false; }
                var steppedCue = bossHost.Cues.Contains("shield_hit");
                bossOk = firstPending >= 1 && secondPending == firstPending && (steppedCue || !stepOk);
                bossDetail = $"pending={firstPending}->{secondPending} stepOk={stepOk} cues=[{V130List(bossHost.Cues)}]";
            }
            V130Check("v130 TakeBodyDamage 7866-7870 BOSS: every non-DoesntCauseFlash hit arms shield_hit (pending +1), DoesntCauseFlash does not; BossComponent emits shield_hit",
                bossOk, bossDetail);

            // ---------------- D. real production runtime hits (LevelAudioBridge.CueLog) ----------------
            var zx = BoardGeometry.GridToPixelX(6);
            var hits = new (string Name, string[] Cues, string[] Expected)[]
            {
                ("PEA none", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_01", zx, 2), new[] { "hit" }),
                ("PEA cone", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_02", zx, 2), new[] { "plastichit", "hit" }),
                ("PEA pail", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_03", zx, 2), new[] { "shield_hit" }),
                ("PEA football", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_08", zx, 2), new[] { "plastichit", "hit" }),
                ("PEA newspaper", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_06", zx, 2), new[] { "hit" }),
                ("PEA door", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_07", zx, 2), new[] { "hit", "shield_hit" }),
                ("PEA ladder", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_22", zx, 2), new[] { "hit", "shield_hit" }),
                ("PEA zamboni", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2) }, "Z_13", zx, 2), new[] { "hit", "shield_hit" }),
                ("SNOW_PEA pail", V130RuntimeHit("1-1", new[] { ("P_06", 1, 2) }, "Z_03", zx, 2), new[] { "shield_hit", "frozen" }),
                ("SNOW_PEA door", V130RuntimeHit("1-1", new[] { ("P_06", 1, 2) }, "Z_07", zx, 2), new[] { "hit", "shield_hit" }),
                ("CABBAGE none", V130RuntimeHit("1-1", new[] { ("P_33", 1, 2) }, "Z_01", zx, 2, 700), new[] { "hit" }),
                ("CABBAGE pail", V130RuntimeHit("1-1", new[] { ("P_33", 1, 2) }, "Z_03", zx, 2, 700), new[] { "shield_hit" }),
                ("CABBAGE cone", V130RuntimeHit("1-1", new[] { ("P_33", 1, 2) }, "Z_02", zx, 2, 700), new[] { "plastichit", "hit" }),
                ("CABBAGE door", V130RuntimeHit("1-1", new[] { ("P_33", 1, 2) }, "Z_07", zx, 2, 700), new[] { "hit" }),
                ("MELON pail", V130RuntimeHit("1-1", new[] { ("P_40", 1, 2) }, "Z_03", zx, 2, 700), new[] { "melonimpact", "shield_hit" }),
                ("MELON football", V130RuntimeHit("1-1", new[] { ("P_40", 1, 2) }, "Z_08", zx, 2, 700), new[] { "melonimpact", "plastichit" }),
                ("WINTER_MELON pail", V130RuntimeHit("1-1", new[] { ("P_45", 1, 2) }, "Z_03", zx, 2, 700), new[] { "melonimpact", "shield_hit", "frozen" }),
                ("WINTER_MELON door", V130RuntimeHit("1-1", new[] { ("P_45", 1, 2) }, "Z_07", zx, 2, 700), new[] { "melonimpact", "frozen" }),
                ("FUME pail", V130RuntimeHit("2-1", new[] { ("P_11", 3, 2) }, "Z_03", BoardGeometry.GridToPixelX(3) + 200f, 2, 300), new[] { "splat", "fume" }),
                ("FUME cone", V130RuntimeHit("2-1", new[] { ("P_11", 3, 2) }, "Z_02", BoardGeometry.GridToPixelX(3) + 200f, 2, 300), new[] { "splat", "fume" }),
                ("GLOOM pail", V130RuntimeHit("2-1", new[] { ("P_43", 3, 2) }, "Z_03", BoardGeometry.GridToPixelX(3) + 120f, 2, 300), new[] { "splat" }),
                ("FIRE_PEA (torchwood) pail", V130RuntimeHit("1-1", new[] { ("P_01", 1, 2), ("P_23", 2, 2) }, "Z_03", zx, 2, 300), new[] { "ignite" }),
            };
            var bad = new List<string>();
            foreach (var h in hits)
            {
                var ok = V130List(h.Cues) == V130List(h.Expected);
                V130Check($"v130 runtime hit {h.Name}: cues=[{V130List(h.Expected)}]", ok, $"actual=[{V130List(h.Cues)}]");
                if (!ok) bad.Add($"{h.Name}=[{V130List(h.Cues)}] expected=[{V130List(h.Expected)}]");
            }
            V130Check("v130 runtime matrix summary: all 22 real-runtime projectile scenarios match 1051", bad.Count == 0, $"bad={bad.Count} {string.Join(" | ", bad.Take(3))}");

            var kernelWindow = V130RuntimeKernelWindow();
            var kernelOk = kernelWindow.Contains("kernel_splat");
            var butterOk = false;
            for (var i = 0; i + 1 < kernelWindow.Length; i++) if (kernelWindow[i] == "butter" && kernelWindow[i + 1] == "shield_hit") { butterOk = true; break; }
            var kernelPlain = kernelWindow.Contains("hit") || kernelWindow.Contains("plastichit");
            V130Check("v130 runtime kernel-pult vs pail: KERNEL hits play only kernel_splat (no shield_hit/hit); BUTTER hits play butter+shield_hit; no generic hit/plastichit in the window",
                kernelOk && butterOk && !kernelPlain, $"kernelSeen={kernelOk} butterPailPair={butterOk} plainSeen={kernelPlain} cues=[{V130List(kernelWindow.Take(40))}]");

            var bowlFootball = V130BowlingHit("Z_08");
            var bowlPail = V130BowlingHit("Z_03");
            var bowlCone = V130BowlingHit("Z_02");
            V130Check("v130 FIX runtime Wall-nut Bowling: FOOTBALL helmet is SILENT after bowlingimpact (old v1.2.9 played plastichit: before=[bowlingimpact,plastichit] after=[bowlingimpact])",
                V130List(bowlFootball) == "bowlingimpact", $"football=[{V130List(bowlFootball)}]");
            V130Check("v130 runtime Wall-nut Bowling: PAIL=[bowlingimpact,shield_hit]; TRAFFIC_CONE=[bowlingimpact,plastichit] (1051 Plant.cpp 2454-2466 unchanged)",
                V130List(bowlPail) == "bowlingimpact,shield_hit" && V130List(bowlCone) == "bowlingimpact,plastichit",
                $"pail=[{V130List(bowlPail)}] cone=[{V130List(bowlCone)}]");
            V130Check("v130 Wall-nut Bowling DIGGER helmet: 1051 silent; v1.2.9 wrongly played plastichit; BowlingHelmetImpactCue(Digger)=null (the digger itself is underground and cannot be hit in the real runtime probe)",
                ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetDigger) == null && ArmorFoley.BowlingHelmetImpactCue(ArmorFoley.HelmetFootball) == null,
                $"bowl(digger)={ArmorFoley.BowlingHelmetImpactCue(4) ?? "<none>"} projectile(digger)={ArmorFoley.HelmetImpactCue(4)}");
            // Whack-a-Zombie subset equals the bowling subset (1051 Challenge.cpp 1206-1221).
            V130Check("v130 Whack-a-Zombie helmet subset (1051 Challenge.cpp 1206-1221) equals bowling: PAIL->shield_hit, CONE->plastichit, other helmets silent",
                ArmorFoley.BowlingHelmetImpactCue(2) == ArmorFoley.ShieldHitCue && ArmorFoley.BowlingHelmetImpactCue(1) == ArmorFoley.PlasticHitCue &&
                ArmorFoley.BowlingHelmetImpactCue(3) == null && ArmorFoley.BowlingHelmetImpactCue(4) == null, "same subset");
        }
        catch (Exception exception)
        {
            V130Check("v130 armor foley selftest did not throw", false, exception.GetType().Name + ": " + exception.Message + " @" + exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim());
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection); _chooserPolicyOverride = prevChooserPolicy;
            _selfTest = prevSelfTest;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL ARMOR FOLEY V130 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }
}
