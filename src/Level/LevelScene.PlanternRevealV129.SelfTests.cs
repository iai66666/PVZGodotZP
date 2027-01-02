using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.2.9 v1129-plantern-reveal selftest. Runs from the clean 1-1 selftest with the
/// real P-SP-9 ScaryPotter fixture. Pins: the old PotReveal SubViewport / live ReanimPlayer
/// path is gone; all 8 allowed SP zombie contents resolve to the fixed 200x210 ReanimatorCache
/// frame (r95 TryGetZombieCacheFrame; same texture object as the I,Zombie seed packet art for
/// the 7 card-backed zombies, JACK_IN_THE_BOX_ZOMBIE via the non-card cache); 1051 geometry
/// scale 0.4 / Gargantuar 0.3 with offsets (6,19) / Football (1,16) / Gargantuar (15,26) and
/// destinations 80x84 / 60x63; the front-cel alpha curve 0/25/50 -> 255/156.5/58; content only
/// while counter>0; seed reveal 0.7 at (x+23,y+33) with LEFTPEATER MirrorX untouched; the
/// REANIM_SUN reveal offsets incl. case 4 and the real Sun frame-0 parts at 0.5; the Plantern
/// gone decay 50->0 -> ordinary pot; and unknown/empty zombie keys miss safely with a logged
/// reason instead of throwing or drawing garbage.</summary>
public sealed partial class LevelScene
{
    private void V129Check(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        GD.Print($"V1129 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private static int V129CountNodes<T>(Node root, Func<Node, bool>? filter = null) where T : Node
    {
        var count = 0;
        foreach (var child in root.GetChildren())
        {
            if (child is T && (filter == null || filter(child))) count++;
            count += V129CountNodes<T>(child, filter);
        }
        return count;
    }

    private void RunPlanternRevealV129SelfTests()
    {
        GD.Print("LEVEL PLANTERN REVEAL V129 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        var prevSelfTest = _selfTest;
        try
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            // ---------------- A. old SubViewport / live ReanimPlayer path removed ----------------
            V129Check("v1129 old PotReveal SubViewport cache field _scaryPotZombieViewports removed",
                typeof(LevelScene).GetField("_scaryPotZombieViewports", any) == null,
                "field=" + (typeof(LevelScene).GetField("_scaryPotZombieViewports", any)?.Name ?? "<null>"));
            V129Check("v1129 old GetScaryPotterZombieViewport method removed",
                typeof(LevelScene).GetMethod("GetScaryPotterZombieViewport", any) == null,
                "method=" + (typeof(LevelScene).GetMethod("GetScaryPotterZombieViewport", any)?.Name ?? "<null>"));
            V126LoadLevel("P-SP-9");
            var rt = _runtime!;
            var pots = rt.ScaryPots.Where(p => p.IsAlive).ToList();
            V129Check("v1129 P-SP-9 fixture: Battle ScaryPotter with 35 live pots",
                rt.Phase == LevelPhase.Battle && rt.ScaryPotterActive && pots.Count == 35,
                $"phase={rt.Phase} active={rt.ScaryPotterActive} pots={pots.Count}");
            var revealNodes = V129CountNodes<Node>(this, n => n.Name.ToString().Contains("PotReveal", StringComparison.OrdinalIgnoreCase));
            var revealPlayers = V129CountNodes<Node>(this, n => n.Name.ToString().Contains("RevealZombie", StringComparison.OrdinalIgnoreCase));
            V129Check("v1129 scene tree has zero PotReveal* SubViewport/ReanimPlayer nodes (old reveal path deleted)",
                revealNodes == 0 && revealPlayers == 0, $"potRevealNodes={revealNodes} revealZombieNodes={revealPlayers}");
            V129Check("v1129 draw entry points exist: DrawPlanternZombieReveal (cached frame) and DrawPlanternSunReveal (REANIM_SUN)",
                typeof(LevelScene).GetMethod("DrawPlanternZombieReveal", BindingFlags.Instance | BindingFlags.NonPublic) != null &&
                typeof(LevelScene).GetMethod("DrawPlanternSunReveal", BindingFlags.Instance | BindingFlags.NonPublic) != null &&
                typeof(LevelScene).GetMethod("DrawScaryPotRow", BindingFlags.Instance | BindingFlags.NonPublic) != null, "entry points present");

            // ---------------- B. 8 zombie contents -> cache frame + 1051 geometry ----------------
            var ids = new[] { "ZOMBIE", "BUCKETHEAD_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "DANCING_ZOMBIE", "FOOTBALL_ZOMBIE", "POLE_VAULTING_ZOMBIE", "POGO_ZOMBIE", "GARGANTUAR" };
            var types = new[] { 0, 4, 15, 8, 7, 3, 18, 23 };
            var actorIds = new[] { "Z_01", "Z_03", "Z_16", "Z_09", "Z_08", "Z_05", "Z_19", "Z_24" };
            const float x = 275f; const float y = 265f;
            _planternZombieRevealAttempts = 0; _planternZombieRevealHits = 0; _planternZombieRevealMisses = 0;
            _planternZombieRevealWarned.Clear(); _planternZombieRevealLastError = string.Empty;
            for (var i = 0; i < ids.Length; i++)
            {
                var pot = pots[i];
                pot.IsSeed = false; pot.IsSun = false; pot.ZombieId = ids[i]; pot.ZombieTypeIndex = types[i];
                var isFootball = ids[i] == "FOOTBALL_ZOMBIE";
                var isGarg = ids[i] == "GARGANTUAR";
                var expScale = isGarg ? 0.3f : 0.4f;
                var expOx = isFootball ? 1f : isGarg ? 15f : 6f;
                var expOy = isFootball ? 16f : isGarg ? 26f : 19f;
                var expW = isGarg ? 60f : 80f;
                var expH = isGarg ? 63f : 84f;
                var resolved = ResolvePlanternZombieReveal(pot, x, y, out var key, out var scale, out var ox, out var oy,
                    out var topLeft, out var size, out var art);
                var actorOk = _bridge.TryGetActorIdForZombie(types[i], out var actorId) && actorId == actorIds[i];
                var frameOk = art != null && art.NativeWidth == 200 && art.NativeHeight == 210 && art.NativeFrame != null &&
                    art.NativeFrame.GetWidth() == 200 && art.NativeFrame.GetHeight() == 210 &&
                    art.HighResolutionFrame != null && art.HighResolutionFrame.GetWidth() == 400 && art.HighResolutionFrame.GetHeight() == 420 &&
                    art.CachePadLeft == 0 && art.CachePadTop == 0 && art.CachePadRight == 0 && art.CachePadBottom == 0;
                var actorKeyOk = _packetRenderer.TryGetZombieCacheFrame(actorIds[i], out var actorArt, out var actorErr) &&
                    actorArt != null && ReferenceEquals(actorArt.NativeFrame, art?.NativeFrame);
                // 7 of the 8 pot zombies have an I,Zombie seed-packet card identity; JACK_IN_THE_BOX_ZOMBIE has none.
                var cardOk = true; var cardDetail = "";
                if (i == 2)
                {
                    // JACK_IN_THE_BOX_ZOMBIE has no IZ card row. The legacy string overload of
                    // TryGetCardArt resolves the content id through the actor legacy-id fallback
                    // (a 120x120 plant-packet style art) — that is NOT the 200x210 zombie cache.
                    var legacyCardArt = _packetRenderer.TryGetCardArt(ids[i], out var legacyArt);
                    var legacyIsCache = legacyCardArt && legacyArt != null && legacyArt.NativeWidth == 200 && legacyArt.NativeHeight == 210 &&
                        ReferenceEquals(legacyArt.NativeFrame, art?.NativeFrame);
                    cardOk = !legacyIsCache;
                    cardDetail = $"no-card(legacy={legacyCardArt},{(legacyArt != null ? legacyArt.NativeWidth + "x" + legacyArt.NativeHeight : "null")})";
                }
                else
                {
                    var hasCardArt = _packetRenderer.TryGetCardArt(ids[i], out var cardArt);
                    cardOk = hasCardArt && cardArt != null && ReferenceEquals(cardArt.NativeFrame, art?.NativeFrame);
                    cardDetail = hasCardArt ? "same-cache-texture" : "card-art-missing";
                }
                var geomOk = resolved && key == ids[i] &&
                    Math.Abs(scale - expScale) < 1e-6 && Math.Abs(ox - expOx) < 1e-6 && Math.Abs(oy - expOy) < 1e-6 &&
                    Math.Abs(topLeft.X - (x + expOx)) < 1e-4 && Math.Abs(topLeft.Y - (y + expOy)) < 1e-4 &&
                    Math.Abs(size.X - expW) < 1e-4 && Math.Abs(size.Y - expH) < 1e-4;
                V129Check($"v1129 zombie reveal {ids[i]}: cache frame 200x210 (HD 400x420, pads 0) scale={expScale} offset=({expOx},{expOy}) dest={expW}x{expH} at ({x + expOx},{y + expOy}) actor={actorIds[i]} same-texture card={cardDetail}",
                    geomOk && frameOk && actorOk && actorKeyOk && cardOk,
                    $"resolved={resolved} key={key} scale={scale} off=({ox},{oy}) topLeft=({topLeft.X},{topLeft.Y}) size=({size.X},{size.Y}) actorOk={actorOk} frameOk={frameOk} actorKeyOk={actorKeyOk} cardOk={cardOk} err={_planternZombieRevealLastError}");
            }
            V129Check("v1129 8 zombie reveals all hit the cache-frame path via ResolvePlanternZombieReveal (attempts=8 hits=8 misses=0, no warnings)",
                _planternZombieRevealAttempts == 8 && _planternZombieRevealHits == 8 && _planternZombieRevealMisses == 0 && _planternZombieRevealWarned.Count == 0,
                $"attempts={_planternZombieRevealAttempts} hits={_planternZombieRevealHits} misses={_planternZombieRevealMisses} warned={_planternZombieRevealWarned.Count}");
            ResolvePlanternZombieReveal("Z_08", out var actorFScale, out var actorFOx, out var actorFOy);
            ResolvePlanternZombieReveal("Z_24", out var actorGScale, out var actorGOx, out var actorGOy);
            V129Check("v1129 actor-id keys give the same 1051 geometry (Z_08 football 0.4/(1,16), Z_24 Gargantuar 0.3/(15,26))",
                Math.Abs(actorFScale - 0.4f) < 1e-6 && Math.Abs(actorFOx - 1f) < 1e-6 && Math.Abs(actorFOy - 16f) < 1e-6 &&
                Math.Abs(actorGScale - 0.3f) < 1e-6 && Math.Abs(actorGOx - 15f) < 1e-6 && Math.Abs(actorGOy - 26f) < 1e-6,
                $"Z_08=({actorFScale},{actorFOx},{actorFOy}) Z_24=({actorGScale},{actorGOx},{actorGOy})");
            var destNormal = PlanternZombieRevealDest(x, y, 0.4f, 6f, 19f);
            var destFootball = PlanternZombieRevealDest(x, y, 0.4f, 1f, 16f);
            var destGarg = PlanternZombieRevealDest(x, y, 0.3f, 15f, 26f);
            static bool V129RectNear(Rect2 r, float px, float py, float w, float h) =>
                Math.Abs(r.Position.X - px) < 1e-3f && Math.Abs(r.Position.Y - py) < 1e-3f &&
                Math.Abs(r.Size.X - w) < 1e-3f && Math.Abs(r.Size.Y - h) < 1e-3f;
            V129Check("v1129 PlanternZombieRevealDest: normal (x+6,y+19,80x84), football (x+1,y+16,80x84), Gargantuar (x+15,y+26,60x63)",
                V129RectNear(destNormal, x + 6f, y + 19f, 80f, 84f) && V129RectNear(destFootball, x + 1f, y + 16f, 80f, 84f) &&
                V129RectNear(destGarg, x + 15f, y + 26f, 60f, 63f),
                $"normal={destNormal} football={destFootball} garg={destGarg}");
            V129Check("v1129 1051 cache constants: 200x210 whole frame, graphics scale 0.4 normal/football and 0.3 Gargantuar",
                PlanternZombieCacheWidth == 200f && PlanternZombieCacheHeight == 210f,
                $"cache={PlanternZombieCacheWidth}x{PlanternZombieCacheHeight}");

            // ---------------- C. front cel alpha, content predicate, seed, sun ----------------
            var a0 = PlanternPotFrontAlpha(0); var a25 = PlanternPotFrontAlpha(25); var a50 = PlanternPotFrontAlpha(50);
            V129Check("v1129 front cel alpha TodAnimateCurve(0,50,counter,255,58,LINEAR): 0/25/50 -> 255/156.5/58, clamped outside 0..50",
                Math.Abs(a0 - 255f) < 1e-4 && Math.Abs(a25 - 156.5f) < 1e-4 && Math.Abs(a50 - 58f) < 1e-4 &&
                Math.Abs(PlanternPotFrontAlpha(-3) - 255f) < 1e-4 && Math.Abs(PlanternPotFrontAlpha(60) - 58f) < 1e-4,
                $"a(0)={a0} a(25)={a25} a(50)={a50} a(-3)={PlanternPotFrontAlpha(-3)} a(60)={PlanternPotFrontAlpha(60)}");
            V129Check("v1129 reveal predicate: counter 0 draws the ordinary closed pot (no content); 1/25/50 draw content + front fade",
                !PlanternPotRevealsContent(0) && PlanternPotRevealsContent(1) && PlanternPotRevealsContent(25) && PlanternPotRevealsContent(50),
                $"0={PlanternPotRevealsContent(0)} 1={PlanternPotRevealsContent(1)} 25={PlanternPotRevealsContent(25)} 50={PlanternPotRevealsContent(50)}");
            var seedIdentityOk = _packetRenderer.TryGetIdentity("LEFTPEATER", out var leftIdentity) && leftIdentity != null && leftIdentity.MirrorX &&
                _packetRenderer.TryGetPlantArt("LEFTPEATER", out var leftArt) && leftArt.HasPlant;
            V129Check("v1129 seed reveal unchanged: graphics scale 0.7 at (x+23,y+33); LEFTPEATER MirrorX packet art still present",
                PlanternSeedRevealScale == 0.7f && PlanternSeedRevealOffsetX == 23f && PlanternSeedRevealOffsetY == 33f && seedIdentityOk,
                $"scale={PlanternSeedRevealScale} offset=({PlanternSeedRevealOffsetX},{PlanternSeedRevealOffsetY}) leftpeaterMirror={seedIdentityOk}");
            var expSun = new[] { new Vector2(42, 62), new Vector2(45, 42), new Vector2(36, 52), new Vector2(48, 57), new Vector2(47, 47), new Vector2(42, 62) };
            var sunOffsetsOk = true; var sunDetail = "";
            for (var i = 0; i < expSun.Length; i++)
            {
                var o = PlanternSunRevealOffset(i);
                sunOffsetsOk &= Math.Abs(o.X - expSun[i].X) < 1e-4f && Math.Abs(o.Y - expSun[i].Y) < 1e-4f;
                sunDetail += $"{i}:({o.X},{o.Y}) ";
            }
            var sunDef = _assets.Reanim("Sun");
            var sunAnim = sunDef?.FindAnimation("anim_all") ?? sunDef?.FirstAnimation;
            var sunFrameOk = sunDef != null && sunAnim != null && sunAnim.StartFrame == 0 && sunDef.Tracks.Count == 3;
            if (sunDef != null && sunFrameOk)
            {
                foreach (var track in sunDef.Tracks)
                {
                    if (track.IsAnimationMarker) continue;
                    var fr = track.Frames[0];
                    sunFrameOk &= !string.IsNullOrEmpty(fr.Image) && Mathf.RoundToInt(fr.F) >= 0 && sunDef.GetTexture(fr.Image) != null;
                }
            }
            var sunTex1 = sunDef?.GetTexture("IMAGE_REANIM_SUN1"); var sunTex2 = sunDef?.GetTexture("IMAGE_REANIM_SUN2"); var sunTex3 = sunDef?.GetTexture("IMAGE_REANIM_SUN3");
            V129Check("v1129 sun reveal uses the real REANIM_SUN frame 0 (3 parts Sun1/Sun2/Sun3 36x36/77x79/117x116) at graphics scale 0.5 and offsets (42,62)+case 1..4 incl. case 4 (+5,-15)",
                sunOffsetsOk && PlanternSunGraphicsScale == 0.5f && sunFrameOk &&
                sunTex1 != null && sunTex1.CelWidth == 36 && sunTex1.CelHeight == 36 &&
                sunTex2 != null && sunTex2.CelWidth == 77 && sunTex2.CelHeight == 79 &&
                sunTex3 != null && sunTex3.CelWidth == 117 && sunTex3.CelHeight == 116,
                sunDetail + $"scale={PlanternSunGraphicsScale} def={(sunDef != null)} tracks={(sunDef?.Tracks.Count ?? -1)} start={(sunAnim?.StartFrame ?? -1)} tex=({sunTex1?.CelWidth}x{sunTex1?.CelHeight},{sunTex2?.CelWidth}x{sunTex2?.CelHeight},{sunTex3?.CelWidth}x{sunTex3?.CelHeight})");

            // ---------------- D. Plantern gone -> ordinary pot ----------------
            var pot0 = pots[0];
            pot0.IsSeed = false; pot0.IsSun = false; pot0.ZombieId = "ZOMBIE"; pot0.ZombieTypeIndex = 0; pot0.TransparentCounter = 50;
            var beforeGone = PlanternPotRevealsContent(pot0.TransparentCounter);
            var update = typeof(LevelRuntime).GetMethod("UpdateScaryPotterPlanternReveal", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new MissingMethodException("UpdateScaryPotterPlanternReveal");
            for (var i = 0; i < 50; i++) update.Invoke(rt, null);
            V129Check("v1129 after the Plantern is gone the production UpdateScaryPotterPlanternReveal decays the counter 50 -> 0 and the pot returns to the ordinary closed-pot draw (no content)",
                beforeGone && pot0.TransparentCounter == 0 && !PlanternPotRevealsContent(pot0.TransparentCounter),
                $"before=50 after={pot0.TransparentCounter} predicate={PlanternPotRevealsContent(pot0.TransparentCounter)}");

            // ---------------- E. unknown / empty zombie key: safe miss + log ----------------
            var unknown = pots[1];
            unknown.IsSeed = false; unknown.IsSun = false; unknown.ZombieId = "NOT_A_REAL_ZOMBIE"; unknown.ZombieTypeIndex = -1;
            var missesBefore = _planternZombieRevealMisses;
            var unknownResolved = true; var unknownThrew = false;
            try { unknownResolved = ResolvePlanternZombieReveal(unknown, x, y, out _, out _, out _, out _, out _, out _, out _); }
            catch (Exception exception) { unknownThrew = true; _planternZombieRevealLastError = exception.GetType().Name; }
            V129Check("v1129 unknown zombie key: no exception, cache-frame miss increments, a reason is recorded and the key is marked for the warning log (nothing drawn)",
                !unknownThrew && !unknownResolved && _planternZombieRevealMisses == missesBefore + 1 &&
                _planternZombieRevealWarned.Contains("NOT_A_REAL_ZOMBIE") && !string.IsNullOrEmpty(_planternZombieRevealLastError) &&
                _planternZombieRevealLastKey == "NOT_A_REAL_ZOMBIE",
                $"threw={unknownThrew} resolved={unknownResolved} misses={missesBefore}->{_planternZombieRevealMisses} warned={_planternZombieRevealWarned.Contains("NOT_A_REAL_ZOMBIE")} error='{_planternZombieRevealLastError}'");
            var emptyPot = new ScaryPotRuntime { Id = 999, ZombieId = string.Empty, ZombieTypeIndex = -1 };
            var emptyResolved = ResolvePlanternZombieReveal(emptyPot, x, y, out _, out _, out _, out _, out _, out _, out _);
            V129Check("v1129 pot with neither ZombieId nor a resolvable ZombieTypeIndex: safe fallback + logged reason (no throw, no draw)",
                !emptyResolved && _planternZombieRevealWarned.Contains("<empty>") && !string.IsNullOrEmpty(_planternZombieRevealLastEmptyKeyReason),
                $"resolved={emptyResolved} warned={_planternZombieRevealWarned.Contains("<empty>")} reason='{_planternZombieRevealLastEmptyKeyReason}'");
        }
        catch (Exception exception)
        {
            V129Check("v1129 Plantern reveal selftest did not throw", false, exception.GetType().Name + ": " + exception.Message + " @" + exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim());
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection); _chooserPolicyOverride = prevChooserPolicy;
            _selfTest = prevSelfTest;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL PLANTERN REVEAL V129 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }
}
