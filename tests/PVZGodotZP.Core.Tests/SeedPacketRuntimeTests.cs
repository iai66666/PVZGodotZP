using System.Globalization;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r21/r22 original DrawSeedPacket geometry/style math. These tests pin the source constants
/// and prove that cost is read from PlantDef (so editing plants.json changes the card),
/// that Pico129's native ascent/advances drive the price placement, and that
/// selected/grayed/cooldown styles resolve to the original darkening and grayness.
/// </summary>
public class SeedPacketRuntimeTests
{
    [Fact]
    public void Layout_MatchesOriginalDrawSeedPacket()
    {
        Assert.Equal(50, SeedPacketLayout.Width);
        Assert.Equal(70, SeedPacketLayout.Height);
        // seeds.png: 9 cels of 50x70, cel 2 = normal day packet (with the original sun badge).
        Assert.Equal(2, SeedPacketLayout.NormalDayPacketCel);
        Assert.Equal(100f, SeedPacketLayout.NormalDayPacketCel * SeedPacketLayout.SeedsCelWidth);
        Assert.Equal(50, SeedPacketLayout.SeedsCelWidth);
        Assert.Equal(70, SeedPacketLayout.SeedsCelHeight);

        // ReanimatorCache frame: 120x120, reanim origin (20,20); card draw scale 0.5.
        Assert.Equal(120, SeedPacketLayout.CachedFrameSize);
        Assert.Equal(20f, SeedPacketLayout.CachedFramePadding);
        Assert.Equal(0.5f, SeedPacketLayout.PlantScale);
        Assert.Equal(5f, SeedPacketLayout.PlantOffsetX);
        Assert.Equal(9f, SeedPacketLayout.PlantOffsetY);
        // SeedPacketDrawSeed at 1x: cached frame drawn at (x-5, y-1) with size 60x60.
        Assert.Equal(-5f, SeedPacketLayout.PlantFrameOriginX);
        Assert.Equal(-1f, SeedPacketLayout.PlantFrameOriginY);
        Assert.Equal(60f, SeedPacketLayout.PlantFrameScreenWidth);
        Assert.Equal(60f, SeedPacketLayout.PlantFrameScreenHeight);
        // At 2x the same formula puts the 120x120 frame at (2x-10, 2y-2), reanim origin (2x+10, 2y+18).
        var paddingScreen = SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * 2f;
        Assert.Equal(340f, 350f + SeedPacketLayout.PlantFrameOriginX * 2f);
        Assert.Equal(360f, 350f + SeedPacketLayout.PlantFrameOriginX * 2f + paddingScreen);
        Assert.Equal(147f, 129f + SeedPacketLayout.PlantFrameOriginY * 2f + paddingScreen);

        // Pico129 price origin: x = packetX + 32 - StringWidth(cost); baseline = packetY + ascent + 54.
        // Native Pico129 ascent is 10 (BMFont lineHeight=12 must not be used here).
        Assert.Equal(10f, SeedPacketLayout.CostAscent);
        Assert.Equal(32f, SeedPacketLayout.CostRight);
        Assert.Equal(54f, SeedPacketLayout.CostBaselineOffset);
        Assert.Equal(64f, SeedPacketLayout.CostBaselineY(0f, SeedPacketLayout.CostAscent));
        Assert.Equal(72f, SeedPacketLayout.CostBaselineY(8f, SeedPacketLayout.CostAscent));
        Assert.Equal(95f + 32f - 20f, SeedPacketLayout.CostOriginX(95f, 20f));
        Assert.Equal(8f + 10f + 54f, SeedPacketLayout.CostBaselineY(8f, SeedPacketLayout.CostAscent));
        Assert.Equal(350f + (32f - 20f) * 2f, SeedPacketLayout.CostOriginX(350f, 20f, 2f));
        Assert.Equal(129f + (10f + 54f) * 2f, SeedPacketLayout.CostBaselineY(129f, SeedPacketLayout.CostAscent, 2f));
        Assert.Equal(257f, SeedPacketLayout.CostBaselineY(129f, SeedPacketLayout.CostAscent, 2f));
    }

    [Fact]
    public void Pico129PriceMetrics_UseNativeAscent10_AndActualGlyphAdvances()
    {
        // Load the same active font metadata the runtime uses by default
        // (MenuAssets.DefaultRoot = assets_local/generated/startup_slice). The raw BMFont
        // lineHeight is 12, but the original Pico129 ascent is 10; price y must not follow 12.
        var font = LoadActivePico129Metrics();
        Assert.Equal(12, font.LineHeight);
        Assert.Equal(10, font.Base);
        Assert.Equal(10f, SeedPacketLayout.CostAscent);
        Assert.Equal(72f, SeedPacketLayout.CostBaselineY(8f, SeedPacketLayout.CostAscent));
        Assert.NotEqual(
            SeedPacketLayout.CostBaselineY(8f, SeedPacketLayout.CostAscent),
            SeedPacketLayout.CostBaselineY(8f, font.LineHeight));
        Assert.Equal(2f, SeedPacketLayout.CostBaselineY(8f, font.LineHeight) -
            SeedPacketLayout.CostBaselineY(8f, SeedPacketLayout.CostAscent));

        // Pico129 advances: '1'=6, '5'=7, '0'=7. Therefore '100' is 6+7+7=20,
        // '50' is 7+7=14, and '125' is 6+7+7=20 (not three 7-px advances).
        Assert.Equal(6, font.Advance('1'));
        Assert.Equal(7, font.Advance('5'));
        Assert.Equal(7, font.Advance('0'));
        Assert.Equal(14, font.Measure("50"));
        Assert.Equal(20, font.Measure("100"));
        Assert.Equal(20, font.Measure("125"));

        // 1x packet x=95 (Peashooter 100): right edge 95+32=127, origin 127-20=107.
        var peashooterOrigin = SeedPacketLayout.CostOriginX(95f, font.Measure("100"));
        Assert.Equal(107f, peashooterOrigin);
        Assert.Equal(95f + 32f, peashooterOrigin + font.Measure("100"));
        // 1x packet x=154 (Sunflower 50): right edge 186, origin 186-14=172.
        var sunflowerOrigin = SeedPacketLayout.CostOriginX(154f, font.Measure("50"));
        Assert.Equal(172f, sunflowerOrigin);
        Assert.Equal(154f + 32f, sunflowerOrigin + font.Measure("50"));
    }

    [Fact]
    public void CostText_IsReadFromPlantDefinition_AndChangesWhenCostChanges()
    {
        var data = GameDataLoader.LoadEmbedded();
        var font = LoadActivePico129Metrics();
        var peashooter = data.GetPlant("PEASHOOTER");
        var sunflower = data.GetPlant("SUNFLOWER");
        Assert.Equal(100, peashooter.Cost);
        Assert.Equal(50, sunflower.Cost);
        Assert.Equal("100", SeedPacketLayout.CostText(peashooter.Cost));
        Assert.Equal("50", SeedPacketLayout.CostText(sunflower.Cost));
        var width100 = font.Measure(SeedPacketLayout.CostText(peashooter.Cost));
        Assert.Equal(20, width100); // Pico129 "100": 6+7+7
        Assert.Equal(95f + 32f - 20f, SeedPacketLayout.CostOriginX(95f, width100));
        Assert.Equal(154f + 32f - 20f, SeedPacketLayout.CostOriginX(154f, width100));
        var widthBefore = font.Measure(SeedPacketLayout.CostText(sunflower.Cost));
        Assert.Equal(14, widthBefore); // Pico129 "50": 7+7
        var originBefore = SeedPacketLayout.CostOriginX(154f, widthBefore);
        Assert.Equal(154f + 32f - 14f, originBefore);
        Assert.Equal(154f + 32f, originBefore + widthBefore);

        // Simulate an edited plant definition: the price text and its right-aligned origin
        // follow Cost on the next draw (no card texture is edited or regenerated).
        sunflower.Cost = 125;
        Assert.Equal("125", SeedPacketLayout.CostText(sunflower.Cost));
        var widthAfter = font.Measure(SeedPacketLayout.CostText(sunflower.Cost));
        Assert.Equal(20, widthAfter); // Pico129 "125": 6+7+7, not 7+7+7
        var originAfter = SeedPacketLayout.CostOriginX(154f, widthAfter);
        Assert.Equal(154f + 32f - 20f, originAfter);
        Assert.NotEqual(originBefore, originAfter);
        Assert.Equal(154f + 32f, originAfter + widthAfter);
        // Right edge stays fixed while only the leading x moves.
        Assert.Equal(originBefore + widthBefore, originAfter + widthAfter);
        // GameData returns the same PlantDef instance: reading Cost per frame sees the edit.
        Assert.Equal(125, data.GetPlant("SUNFLOWER").Cost);
    }

    [Fact]
    public void Style_NormalGrayedSelectedAndCooldown_FollowSeedPacketDraw()
    {
        // affordable, idle, not selected → bright, no darkening clip.
        var normal = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 100, cost: 100, selected: false,
            remainingCooldownTicks: 0, rechargeTicks: 750);
        Assert.Equal(0f, normal.PercentDark);
        Assert.Equal(255, normal.Grayness);
        Assert.Equal(255, normal.BaseGrayness);
        Assert.Equal(0f, SeedPacketLayout.DarkHeight(normal.PercentDark));
        Assert.True(normal.DrawCost);

        // sun < cost → grayness 128 (multiplies bg/plant by 128/255); price stays black.
        var grayed = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 50, cost: 100, selected: false,
            remainingCooldownTicks: 0, rechargeTicks: 750);
        Assert.Equal(0f, grayed.PercentDark);
        Assert.Equal(128, grayed.Grayness);
        Assert.Equal(128, grayed.BaseGrayness);

        // selected → Deactivate() (refreshTime=0) → percentDark 1.0 → full 70 px dark clip.
        var selected = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 50, cost: 100, selected: true,
            remainingCooldownTicks: 0, rechargeTicks: 750);
        Assert.Equal(1f, selected.PercentDark);
        Assert.Equal(70f, SeedPacketLayout.DarkHeight(selected.PercentDark));
        Assert.Equal(128, selected.Grayness);

        // cooldown half: FloatRoundToInt(68*0.5)+2 = 36 px (not the whole card).
        var half = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 500, cost: 100, selected: false,
            remainingCooldownTicks: 375, rechargeTicks: 750);
        Assert.Equal(0.5f, half.PercentDark);
        Assert.Equal(36f, SeedPacketLayout.DarkHeight(half.PercentDark));
        Assert.Equal(255, half.Grayness);
        // Even while affordable (grayness 255) the original DrawSeedPacket colors the whole
        // base packet + plant RGB 128 when percentDark > 0, before the RGB 64 top clip.
        Assert.Equal(128, half.BaseGrayness);

        // selected always wins over a remaining cooldown (original Deactivate() clears refresh).
        Assert.Equal(70f, SeedPacketLayout.DarkHeight(
            SeedPacketLayout.PercentDark(selected: true, remainingCooldownTicks: 375, rechargeTicks: 750)));

        // before battle affordability is not applied (packet bank slides in bright).
        var prebattle = SeedPacketLayout.ResolveStyle(inBattle: false, sun: 0, cost: 100, selected: false,
            remainingCooldownTicks: 0, rechargeTicks: 0);
        Assert.Equal(255, prebattle.Grayness);
        Assert.Equal(0f, prebattle.PercentDark);
        Assert.Equal(255, prebattle.BaseGrayness);

        // cost 0 is always affordable; no drawn cost disables graying in the source branch.
        Assert.Equal(255, SeedPacketLayout.Grayness(canAfford: true, drawCost: true));
        Assert.Equal(255, SeedPacketLayout.Grayness(canAfford: false, drawCost: false));
        Assert.Equal(128, SeedPacketLayout.Grayness(canAfford: false, drawCost: true));
    }

    [Fact]
    public void DarkHeight_RoundsLikeFloatRoundToInt_AndClampsToPacket()
    {
        Assert.Equal(0f, SeedPacketLayout.DarkHeight(0f));
        Assert.Equal(0f, SeedPacketLayout.DarkHeight(-0.5f));
        Assert.Equal(2f, SeedPacketLayout.DarkHeight(0.001f));      // floor(0.068+0.5)+2
        Assert.Equal(2f, SeedPacketLayout.DarkHeight(0.0073f));     // 68p=0.4964 → rounds 0 → 2
        Assert.Equal(3f, SeedPacketLayout.DarkHeight(0.0074f));     // 68p=0.5032 → rounds 1 → 3
        Assert.Equal(36f, SeedPacketLayout.DarkHeight(0.5f));
        Assert.Equal(70f, SeedPacketLayout.DarkHeight(1f));
        Assert.Equal(70f, SeedPacketLayout.DarkHeight(1.5f));       // clamped to the 70 px packet
        Assert.Equal(0f, SeedPacketLayout.CooldownPercentDark(0, 750));
        Assert.Equal(0f, SeedPacketLayout.CooldownPercentDark(375, 0));
        Assert.Equal(0f, SeedPacketLayout.CooldownPercentDark(-5, 750));
        Assert.Equal(1f, SeedPacketLayout.CooldownPercentDark(900, 750));
        Assert.Equal(0.5f, SeedPacketLayout.CooldownPercentDark(375, 750));
    }

    [Fact]
    public void CooldownBaseTint_IsOriginalDrawSeedPacketGray128_AndIsPlantIndependent()
    {
        // DrawSeedPacket L274-283: grayness != 255 wins; else percentDark > 0 colorizes
        // the whole packet base (background + cached plant) to RGB 128, before the
        // RGB 64 clip redrawn over floor(68p+0.5)+2 top rows (L523-535).
        Assert.Equal(255, SeedPacketLayout.BaseGrayness(255, 0f));
        Assert.Equal(128, SeedPacketLayout.BaseGrayness(255, 0.0001f));
        Assert.Equal(128, SeedPacketLayout.BaseGrayness(255, 0.5f));
        Assert.Equal(128, SeedPacketLayout.BaseGrayness(255, 1f));
        Assert.Equal(128, SeedPacketLayout.BaseGrayness(128, 0f));       // unaffordable idle
        Assert.Equal(128, SeedPacketLayout.BaseGrayness(128, 0.5f));     // unaffordable cooldown
        Assert.Equal(200, SeedPacketLayout.BaseGrayness(200, 1f));       // cutscene gray wins

        var data = GameDataLoader.LoadEmbedded();
        foreach (var id in new[] { "PEASHOOTER", "SUNFLOWER" })
        {
            var plant = data.GetPlant(id);
            // Same stock recharge for both 1-1 Pea and 1-2 Sunflower, read from plants.json.
            Assert.Equal(750, plant.RechargeTicks);
            var affordableHalf = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 500, cost: plant.Cost,
                selected: false, remainingCooldownTicks: plant.RechargeTicks / 2, rechargeTicks: plant.RechargeTicks);
            var unaffordableHalf = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 0, cost: plant.Cost,
                selected: false, remainingCooldownTicks: plant.RechargeTicks / 2, rechargeTicks: plant.RechargeTicks);
            Assert.Equal(255, affordableHalf.Grayness);
            Assert.Equal(128, unaffordableHalf.Grayness);
            // The cooldown base color is the same 128 whether or not the card is affordable.
            Assert.Equal(128, affordableHalf.BaseGrayness);
            Assert.Equal(128, unaffordableHalf.BaseGrayness);
            // Same dark clip path for both seeds: floor(68 * 0.5 + 0.5) + 2 = 36 rows @ 64.
            Assert.Equal(0.5f, affordableHalf.PercentDark);
            Assert.Equal(36f, SeedPacketLayout.DarkHeight(affordableHalf.PercentDark));
            Assert.Equal(SeedPacketLayout.DarkHeight(affordableHalf.PercentDark),
                SeedPacketLayout.DarkHeight(unaffordableHalf.PercentDark));
            // Unaffordable does not cancel the clip: same percentDark, base stays 128.
            Assert.Equal(0.5f, unaffordableHalf.PercentDark);
            Assert.Equal(128, unaffordableHalf.BaseGrayness);
            // Ready/not on cooldown returns to the ordinary affordability gray only.
            var readyAffordable = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 500, cost: plant.Cost,
                selected: false, remainingCooldownTicks: 0, rechargeTicks: plant.RechargeTicks);
            Assert.Equal(0f, readyAffordable.PercentDark);
            Assert.Equal(255, readyAffordable.BaseGrayness);
        }
    }

    [Fact]
    public void CooldownDurationAndClip_AreDrivenByEachPlantsRechargeTicks()
    {
        var data = GameDataLoader.LoadEmbedded();
        var sunflower = data.GetPlant("SUNFLOWER");
        Assert.Equal(750, sunflower.RechargeTicks);
        // Simulate editing the plant data: no hard-coded 750 anywhere in the layout math.
        sunflower.RechargeTicks = 1250;
        foreach (var id in new[] { "PEASHOOTER", "SUNFLOWER" })
        {
            var plant = data.GetPlant(id);
            var recharge = plant.RechargeTicks;
            // SeedPacket::Draw: percentDark = (refreshTime - refreshCounter) / refreshTime.
            // At planting the runtime's remaining cooldown is RechargeTicks -> 1.0.
            Assert.Equal(1f, SeedPacketLayout.CooldownPercentDark(recharge, recharge));
            Assert.Equal(70f, SeedPacketLayout.DarkHeight(SeedPacketLayout.CooldownPercentDark(recharge, recharge)));
            Assert.Equal(0.5f, SeedPacketLayout.CooldownPercentDark(recharge / 2, recharge));
            Assert.Equal(36f, SeedPacketLayout.DarkHeight(SeedPacketLayout.CooldownPercentDark(recharge / 2, recharge)));
            // 1 tick before ready: percentDark = 1/recharge > 0 -> base already gray128, clip 2px.
            // (floor(68/recharge + 0.5) + 2 = 2 for any recharge > 68.)
            var lastTick = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 500, cost: plant.Cost,
                selected: false, remainingCooldownTicks: 1, rechargeTicks: recharge);
            Assert.Equal(128, lastTick.BaseGrayness);
            Assert.Equal(2f, SeedPacketLayout.DarkHeight(lastTick.PercentDark));
            // Zero remaining -> no cooldown style at all.
            Assert.Equal(0f, SeedPacketLayout.CooldownPercentDark(0, recharge));
            Assert.Equal(0f, SeedPacketLayout.DarkHeight(0f));
        }
        // Peashooter's own data value is untouched; only the edited plant changed.
        Assert.Equal(750, data.GetPlant("PEASHOOTER").RechargeTicks);
        Assert.Equal(1250, data.GetPlant("SUNFLOWER").RechargeTicks);
        // At 1/4 of a 1250-tick recharge, percentDark = 0.2 -> floor(13.6+0.5)+2 = 16 px.
        Assert.Equal(0.2f, SeedPacketLayout.CooldownPercentDark(250, 1250));
        Assert.Equal(16f, SeedPacketLayout.DarkHeight(SeedPacketLayout.CooldownPercentDark(250, 1250)));
    }

    [Fact]
    public void CachedPlantFrame_SamplingTime_IsDeclaredInActorData()
    {
        // ReanimatorCache::MakeCachedPlantFrame draws anim_idle at mAnimTime=0 (first frame);
        // ReanimatorCache::DrawReanimatorFrame sets mAnimTime=0.15 for REANIM_SUNFLOWER
        // (PvZ-Portable ReanimationLawn.cpp L98-101). That is actor data, not a level branch,
        // and not a baked card image: frame position = 0.15 * (25 - 1) = 3.6 after frame 4.
        var catalog = ActorCatalog.LoadEmbedded();
        Assert.True(catalog.TryGetByLegacyId("SUNFLOWER", out var sunflower));
        Assert.NotNull(sunflower.Reanim);
        Assert.Equal("SunFlower", sunflower.Reanim!.Body);
        Assert.Equal("anim_idle", sunflower.Reanim.BodyIdle);
        Assert.Equal(0.15f, sunflower.Reanim.CacheAnimTime, 6);
        Assert.True(catalog.TryGetByLegacyId("PEASHOOTER", out var peashooter));
        Assert.Equal("PeaShooterSingle", peashooter.Reanim!.Body);
        Assert.Equal(0f, peashooter.Reanim.CacheAnimTime);
    }

    [Fact]
    public void Levels11And12_UseTheSameRuntimeCardPipeline_WithNoBakedPacketMetadata()
    {
        var data = GameDataLoader.LoadEmbedded();
        foreach (var index in new[] { 1, 2 })
        {
            var level = data.GetLevel(index);
            Assert.Empty(level.Definition.Ui.CardPackets);
        }
        // Both levels' plants carry costs and actor ids; the runtime renderer resolves
        // actor/reanim by the seed id, so one pipeline covers both cards.
        Assert.Equal("P_01", data.GetPlant("PEASHOOTER").ActorId);
        Assert.Equal("P_02", data.GetPlant("SUNFLOWER").ActorId);
        Assert.Equal(new[] { "PEASHOOTER" }, data.Levels[0].Definition.SeedBank.Seeds.ToArray());
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, data.Levels[1].Definition.SeedBank.Seeds.ToArray());
    }

    private sealed class Pico129Metrics
    {
        public int LineHeight { get; init; }
        public int Base { get; init; }
        public Dictionary<int, int> Advances { get; } = new();

        public int Advance(char character) => Advances[character];

        public int Measure(string text)
        {
            var width = 0;
            foreach (var character in text)
                width += Advances[character];
            return width;
        }
    }

    private static Pico129Metrics LoadActivePico129Metrics()
    {
        var relativePath = Path.Combine("assets_local", "generated", "startup_slice", "fonts", "Pico129.fnt");
        var fontPath = FindUpward(relativePath);
        var lineHeight = 0;
        var baseLine = 0;
        var advances = new Dictionary<int, int>();
        foreach (var rawLine in File.ReadAllLines(fontPath))
        {
            var line = rawLine.Trim();
            var space = line.IndexOf(' ');
            var tag = space < 0 ? line : line[..space];
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            if (space >= 0)
            {
                foreach (var token in line[(space + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var equals = token.IndexOf('=');
                    if (equals > 0)
                        fields[token[..equals]] = token[(equals + 1)..];
                }
            }
            if (tag == "common")
            {
                lineHeight = int.Parse(fields["lineHeight"], CultureInfo.InvariantCulture);
                baseLine = int.Parse(fields["base"], CultureInfo.InvariantCulture);
            }
            else if (tag == "char" && fields.TryGetValue("id", out var id) &&
                     fields.TryGetValue("xadvance", out var advance))
            {
                advances[int.Parse(id, CultureInfo.InvariantCulture)] =
                    int.Parse(advance, CultureInfo.InvariantCulture);
            }
        }
        Assert.Equal(12, lineHeight);
        Assert.Equal(10, baseLine);
        var metrics = new Pico129Metrics { LineHeight = lineHeight, Base = baseLine };
        foreach (var pair in advances)
            metrics.Advances[pair.Key] = pair.Value;
        return metrics;
    }

    private static string FindUpward(string relativePath)
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        throw new FileNotFoundException($"Could not locate {relativePath} above the test output directory");
    }
}
