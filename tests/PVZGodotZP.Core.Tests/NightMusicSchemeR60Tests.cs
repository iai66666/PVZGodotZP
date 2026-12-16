using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60: scheme2 night MOONGRAINS burst contract. Expectations are transcribed from the GOTY /
/// PvZ-Portable Music.cpp:382-539 state machine (night branch, 100 Hz ticks) and the 48 kHz
/// mainmusic.mo3 order map (main 48..75, drums 76..91, loop 78).
/// </summary>
public class NightMusicSchemeR60Tests
{
    private static MusicTuneScheme Tune(string track)
    {
        var tune = MusicSchemeCatalog.FindByTrack(track);
        Assert.NotNull(tune);
        return tune!;
    }

    private static MusicBurstScheme2 NewNight()
    {
        var tune = Tune("nightmusic");
        Assert.NotNull(tune.Burst);
        return new MusicBurstScheme2(tune.Burst!);
    }

    private static void Near(double expected, double actual, double eps = 1e-6)
        => Assert.InRange(Math.Abs(expected - actual), 0d, eps);

    [Fact]
    public void Catalog_SelectsSchemeByTrack_WithNightOrderMapsAndTimings()
    {
        var day = Tune("mainmusic");
        Assert.Equal(1, day.Scheme);
        Assert.Equal("bgm_layers", day.LayerDirectory);
        Assert.Equal("melody.ogg", day.MainFile);
        Assert.Equal(new[] { "drums", "hihats" }, day.Stems.Select(s => s.Name).ToArray());
        Assert.Equal(new[] { "drums.ogg", "hihats.ogg" }, day.Stems.Select(s => s.File).ToArray());
        Assert.All(day.Stems, s => Assert.Null(s.OrderJump));

        var night = Tune("nightmusic");
        Assert.Equal(2, night.Scheme);
        Assert.Equal("night_moongrains", night.Tune);
        Assert.Equal("bgm_layers_night", night.LayerDirectory);
        Assert.Equal("melody.ogg", night.MainFile);
        Assert.NotNull(night.MainOrder);
        Assert.Equal(Enumerable.Range(48, 28).ToArray(), night.MainOrder!.Orders);
        Assert.Equal(4.0, night.MainOrder.OrderSeconds);
        Assert.Equal(48, night.MainOrder.LoopOrder);
        Assert.Equal(0.0, night.MainOrder.LoopOffsetSeconds);
        Assert.Equal(112.0, night.MainOrder.TotalSeconds);

        var drums = Assert.Single(night.Stems, s => s.Name == "drums");
        Assert.Equal("drums_orders76_91.ogg", drums.File);
        Assert.NotNull(drums.OrderJump);
        Assert.Equal(Enumerable.Range(76, 16).ToArray(), drums.OrderJump!.Orders);
        Assert.Equal(4.0, drums.OrderJump.OrderSeconds);
        Assert.Equal(78, drums.OrderJump.LoopOrder);
        Assert.Equal(8.0, drums.OrderJump.LoopOffsetSeconds);
        Assert.Equal(64.0, drums.OrderJump.TotalSeconds);
        Assert.Equal(0.0, drums.OrderJump.OffsetOfOrderSeconds(76));
        Assert.Equal(4.0, drums.OrderJump.OffsetOfOrderSeconds(77));
        Assert.Equal(8.0, drums.OrderJump.OffsetOfOrderSeconds(78));
        Assert.Equal(60.0, drums.OrderJump.OffsetOfOrderSeconds(91));
        Assert.Equal(-1.0, drums.OrderJump.OffsetOfOrderSeconds(92));

        var b = night.Burst!;
        Assert.Equal(10, b.StartZombies);
        Assert.Equal(4, b.StopZombies);
        Assert.Equal(400, b.HugeTicks);
        Assert.Equal(800, b.OnMinTicks);
        Assert.Equal(400, b.MainFadeOutTicks);
        Assert.Equal(1100, b.FinishTicks);
        Assert.Equal(800, b.DrumsFadeTicks);
        Assert.Equal(400, b.MainFadeInTicks);
        Assert.Equal(76, b.JumpEvenOrder);
        Assert.Equal(77, b.JumpOddOrder);
    }

    [Fact]
    public void Catalog_ResolvesLayeredStateAndNeverMatchesOtherTracks()
    {
        Assert.Same(Tune("nightmusic"), MusicSchemeCatalog.FindByTrack("nightmusic_layers"));
        Assert.Same(Tune("mainmusic"), MusicSchemeCatalog.FindByTrack("mainmusic_layers"));
        Assert.Same(Tune("mainmusic"), MusicSchemeCatalog.FindByTrack("MAINMUSIC"));
        Assert.Null(MusicSchemeCatalog.FindByTrack("loonboon"));
        Assert.Null(MusicSchemeCatalog.FindByTrack("conveyer"));
        Assert.Null(MusicSchemeCatalog.FindByTrack("crazy_dave"));
        Assert.Null(MusicSchemeCatalog.FindByTrack("menu"));
        Assert.Null(MusicSchemeCatalog.FindByTrack("chooseyourseeds_loop"));
        Assert.Null(MusicSchemeCatalog.FindByTrack(""));
        Assert.Null(MusicSchemeCatalog.FindByTrack(null));
    }

    [Fact]
    public void ShippedNightLevelTracks_AllResolveToScheme2WithZeroLoopOffset()
    {
        var data = GameDataLoader.LoadEmbedded();
        // 2-1..2-9 are the night MOONGRAINS tunes; 2-5 is Whack (loonboon), 2-10 conveyor.
        foreach (var index in new[] { 11, 12, 13, 14, 16, 17, 18, 19 })
        {
            var music = data.GetLevel(index).Definition.Music;
            Assert.Equal("nightmusic", music.Track);
            Assert.Equal(0.0, music.LoopOffsetSeconds);
            Assert.Equal(2, MusicSchemeCatalog.FindByTrack(music.Track)!.Scheme);
        }
        Assert.Equal("loonboon", data.GetLevel(15).Definition.Music.Track);
        Assert.Null(MusicSchemeCatalog.FindByTrack(data.GetLevel(15).Definition.Music.Track));
        Assert.Equal("conveyer", data.GetLevel(20).Definition.Music.Track);
        Assert.Null(MusicSchemeCatalog.FindByTrack(data.GetLevel(20).Definition.Music.Track));
    }

    [Fact]
    public void MainOrderMap_ResolvesEveryFourSecondOrderAndWrapsAt112Seconds()
    {
        var map = Tune("nightmusic").MainOrder!;
        for (var i = 0; i < 28; i++)
        {
            Assert.Equal(48 + i, map.ResolveOrder(i * 4.0));
            Assert.Equal(48 + i, map.ResolveOrder(i * 4.0 + 3.999));
        }
        Assert.Equal(48, map.ResolveOrder(112.0));
        Assert.Equal(48, map.ResolveOrder(113.0));
        Assert.Equal(49, map.ResolveOrder(116.0));
        Assert.Equal(75, map.ResolveOrder(223.999));
        Assert.Equal(48, map.ResolveOrder(224.0));
        Assert.Equal(48, map.ResolveOrder(-5.0));
        Assert.Equal(48, map.ResolveOrder(double.NaN));
        var drums = Tune("nightmusic").FindStem("drums")!.OrderJump!;
        Assert.Equal(76, drums.ResolveOrder(0.0));
        Assert.Equal(77, drums.ResolveOrder(4.0));
        Assert.Equal(78, drums.ResolveOrder(8.0));
        Assert.Equal(91, drums.ResolveOrder(63.999));
        Assert.Equal(76, drums.ResolveOrder(64.0));
        Assert.Equal(78, drums.ResolveOrder(72.0));
    }

    [Fact]
    public void Off_IdlesAtMain1Drums0_UntilTenZombies_ThenQueuesAndWaitsForOrderChange()
    {
        var m = NewNight();
        Assert.Equal(MusicBurstScheme2.BurstOff, m.State);
        Assert.Equal(1f, m.MainVolume);
        Assert.Equal(0f, m.DrumsVolume);
        for (var i = 0; i < 25; i++)
        {
            m.Tick(9, 48);
            Assert.Equal(MusicBurstScheme2.BurstOff, m.State);
            Assert.Equal(1f, m.MainVolume);
            Assert.Equal(0f, m.DrumsVolume);
        }
        m.Tick(10, 48);
        Assert.Equal(MusicBurstScheme2.BurstStarting, m.State);
        Assert.Equal(400, m.Counter);
        Assert.Equal(MusicBurstScheme2.DrumsOff, m.DrumsState); // StartBurst tick only switches OFF -> STARTING
        Assert.Equal(-1, m.QueuedMainOrder);
        Assert.Equal(1f, m.MainVolume);
        Assert.Equal(0f, m.DrumsVolume);
        Assert.Equal(-1, m.DrumsJumpOrder);
        m.Tick(10, 48); // next tick queues the drums at the current main order
        Assert.Equal(MusicBurstScheme2.DrumsOnQueued, m.DrumsState);
        Assert.Equal(48, m.QueuedMainOrder);
        Assert.Equal(400, m.Counter);
        Assert.Equal(0f, m.DrumsVolume);

        // While the main instance stays on the queued order the counter never runs down.
        for (var i = 0; i < 150; i++)
        {
            m.Tick(10, 48);
            Assert.Equal(MusicBurstScheme2.BurstStarting, m.State);
            Assert.Equal(400, m.Counter);
            Assert.Equal(MusicBurstScheme2.DrumsOnQueued, m.DrumsState);
            Assert.Equal(1f, m.MainVolume);
            Assert.Equal(0f, m.DrumsVolume);
            Assert.Equal(-1, m.DrumsJumpOrder);
        }
    }

    [Fact]
    public void OddMainOrderAtJoin_JumpsDrumsTo77_HardOn_ThenMainFadesLinearlyOver400Ticks()
    {
        var m = NewNight();
        m.Tick(10, 48); // trigger + queue main order 48
        m.Tick(10, 48);
        m.Tick(10, 49); // first main order change: 49 is odd -> JumpToOrder 77
        Assert.Equal(77, m.DrumsJumpOrder);
        Assert.Equal(MusicBurstScheme2.DrumsOn, m.DrumsState);
        Assert.Equal(MusicBurstScheme2.BurstStarting, m.State);
        Assert.Equal(400, m.Counter);
        Assert.Equal(1f, m.MainVolume); // original does not fade main until the following tick
        Assert.Equal(1f, m.DrumsVolume);

        for (var k = 1; k <= 399; k++)
        {
            m.Tick(10, 49);
            Assert.Equal(-1, m.DrumsJumpOrder);
            Assert.Equal(MusicBurstScheme2.BurstStarting, m.State);
            Assert.Equal(400 - k, m.Counter);
            Near((400 - k) / 400d, m.MainVolume);
            Assert.Equal(1f, m.DrumsVolume);
            Assert.True(m.MainVolume < 1f);
        }
        m.Tick(10, 49); // 400th fade tick: main reaches 0 and state becomes ON with 800 ticks
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        Assert.Equal(800, m.Counter);
        Assert.Equal(0f, m.MainVolume);
        Assert.Equal(1f, m.DrumsVolume);
    }

    [Theory]
    [InlineData(49, 50, 76)] // queue at odd 49, join at even 50
    [InlineData(75, 48, 76)] // loop wrap 75 -> 48 (even)
    [InlineData(50, 51, 77)] // queue at even 50, join at odd 51
    public void JoinJump_DependsOnMainOrderAtTheOrderChange(int queueOrder, int joinOrder, int expectedJump)
    {
        var m = NewNight();
        m.Tick(10, queueOrder);
        m.Tick(10, queueOrder);
        Assert.Equal(0f, m.DrumsVolume);
        m.Tick(10, joinOrder);
        Assert.Equal(expectedJump, m.DrumsJumpOrder);
        Assert.Equal(1f, m.DrumsVolume);
        Assert.Equal(MusicBurstScheme2.DrumsOn, m.DrumsState);
    }

    [Fact]
    public void On_KeepsMain0Drums1ForAtLeast800Ticks_AndRequiresUnderFourZombies()
    {
        var m = NewNight();
        m.Tick(10, 48);
        m.Tick(10, 48);
        m.Tick(10, 49);
        for (var i = 0; i < 400; i++) m.Tick(10, 49);
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        Assert.Equal(800, m.Counter);

        // 799 more ticks are the minimum ON window; zombies may drop to 0 and it must not finish early.
        for (var i = 0; i < 799; i++)
        {
            m.Tick(0, 49);
            Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
            Assert.Equal(0f, m.MainVolume);
            Assert.Equal(1f, m.DrumsVolume);
        }
        Assert.Equal(1, m.Counter);
        m.Tick(0, 49); // counter hits 0 on this tick -> FINISHING begins
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        Assert.Equal(1100, m.Counter);
        Assert.Equal(MusicBurstScheme2.DrumsFading, m.DrumsState);
        Assert.Equal(800, m.DrumsCounter);
        Assert.Equal(0f, m.MainVolume);
        Assert.Equal(1f, m.DrumsVolume);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(9)]
    [InlineData(100)]
    public void On_DoesNotFinishWhenZombiesStayAtOrAboveFour(int zombies)
    {
        var m = NewNight();
        m.Tick(10, 48); m.Tick(10, 48); m.Tick(10, 49);
        for (var i = 0; i < 400 + 900; i++) m.Tick(zombies, 49);
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        Assert.Equal(1f, m.DrumsVolume);
        Assert.Equal(0f, m.MainVolume);
    }

    [Fact]
    public void Finishing_1100Ticks_DrumsLinear800_MainStays0UntilFinal400TicksThenRises()
    {
        var m = NewNight();
        m.Tick(10, 48); m.Tick(10, 48); m.Tick(10, 49);
        for (var i = 0; i < 400 + 800; i++) m.Tick(10, 49); // ON counter reaches 0 while the zombie count keeps the burst ON
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        Assert.Equal(0, m.Counter);
        m.Tick(0, 49); // ON -> FINISHING
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        Assert.Equal(1100, m.Counter);
        Assert.Equal(MusicBurstScheme2.DrumsFading, m.DrumsState);
        Assert.Equal(800, m.DrumsCounter);
        Assert.Equal(1f, m.DrumsVolume);
        Assert.Equal(0f, m.MainVolume);

        for (var k = 1; k <= 1100; k++)
        {
            m.Tick(0, 49);
            var counter = 1100 - k;
            var drumsCounter = Math.Max(0, 800 - k);
            var expectedMain = Math.Clamp((400 - counter) / 400d, 0d, 1d);
            var expectedDrums = Math.Clamp(drumsCounter / 800d, 0d, 1d);
            Near(expectedMain, m.MainVolume);
            Near(expectedDrums, m.DrumsVolume);
            Assert.Equal(counter, m.Counter);
            if (k < 1100)
            {
                Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
                Assert.Equal(counter >= 400 ? 0d : (400 - counter) / 400d, (double)m.MainVolume, 6);
                Assert.Equal(k < 800 ? MusicBurstScheme2.DrumsFading : MusicBurstScheme2.DrumsOff, m.DrumsState);
            }
            if (k < 800) Assert.Equal(drumsCounter, m.DrumsCounter);
            if (k >= 800) Assert.Equal(0f, m.DrumsVolume);
        }
        // Exact boundaries called out by the original state machine.
        Assert.Equal(MusicBurstScheme2.BurstOff, m.State);
        Assert.Equal(0, m.Counter);
        Assert.Equal(1f, m.MainVolume);
        Assert.Equal(0f, m.DrumsVolume);
        Assert.Equal(MusicBurstScheme2.DrumsOff, m.DrumsState);
    }

    [Fact]
    public void Finishing_DrumsEnd800_MainStartsRisingOnlyAtCounter399()
    {
        var m = NewNight();
        m.Tick(10, 48); m.Tick(10, 48); m.Tick(10, 49);
        for (var i = 0; i < 400 + 800; i++) m.Tick(10, 49);
        m.Tick(0, 49); // FINISHING at counter 1100
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        for (var k = 1; k <= 700; k++)
        {
            m.Tick(0, 49);
            Assert.Equal(0f, m.MainVolume); // counter 1099..400
        }
        Assert.Equal(400, m.Counter);
        Assert.Equal(100, m.DrumsCounter);
        Near(100 / 800d, m.DrumsVolume);
        m.Tick(0, 49); // k=701, counter 399: main begins the last-400-tick return
        Assert.Equal(399, m.Counter);
        Assert.Equal(99, m.DrumsCounter);
        Near(1 / 400d, m.MainVolume);
        Near(99 / 800d, m.DrumsVolume);
        for (var k = 702; k <= 800; k++) m.Tick(0, 49);
        Assert.Equal(300, m.Counter);
        Assert.Equal(MusicBurstScheme2.DrumsOff, m.DrumsState);
        Assert.Equal(0f, m.DrumsVolume);
        Near(0.25, m.MainVolume);
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        for (var k = 801; k <= 1099; k++) m.Tick(0, 49);
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        Near(399 / 400d, m.MainVolume);
        m.Tick(0, 49);
        Assert.Equal(MusicBurstScheme2.BurstOff, m.State);
        Assert.Equal(1f, m.MainVolume);
        Assert.Equal(0f, m.DrumsVolume);
    }

    [Fact]
    public void Finishing_IgnoresNewZombieSurgeUntilOff_ThenCanTriggerAgain()
    {
        var m = NewNight();
        m.Tick(10, 48); m.Tick(10, 48); m.Tick(10, 49);
        for (var i = 0; i < 400 + 800; i++) m.Tick(10, 49);
        m.Tick(0, 49); // enter FINISHING
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        for (var i = 0; i < 500; i++) m.Tick(50, 49);
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
        Assert.Equal(600, m.Counter);
        for (var i = 0; i < 600; i++) m.Tick(50, 49);
        Assert.Equal(MusicBurstScheme2.BurstOff, m.State);
        Assert.Equal(1f, m.MainVolume);
        Assert.Equal(0f, m.DrumsVolume);
        m.Tick(50, 49); // OFF at >=10 immediately starts again; queue order is the current main order 49
        Assert.Equal(MusicBurstScheme2.BurstStarting, m.State);
        Assert.Equal(MusicBurstScheme2.DrumsOff, m.DrumsState);
        Assert.Equal(0f, m.DrumsVolume);
        m.Tick(50, 49);
        Assert.Equal(MusicBurstScheme2.DrumsOnQueued, m.DrumsState);
        Assert.Equal(49, m.QueuedMainOrder);
        m.Tick(50, 50);
        Assert.Equal(76, m.DrumsJumpOrder);
        Assert.Equal(1f, m.DrumsVolume);
    }

    [Fact]
    public void HugeWaveCountdown_TriggersAtZeroZombies_AndHoldsOnUntilItExpires()
    {
        var m = NewNight();
        m.TriggerHuge();
        m.Tick(0, 48);
        Assert.Equal(MusicBurstScheme2.BurstStarting, m.State);
        Assert.Equal(MusicBurstScheme2.DrumsOff, m.DrumsState);
        Assert.Equal(399, m.HugeTicks);
        m.Tick(0, 48);
        Assert.Equal(MusicBurstScheme2.DrumsOnQueued, m.DrumsState);
        Assert.Equal(48, m.QueuedMainOrder);
        m.Tick(0, 49);
        Assert.Equal(77, m.DrumsJumpOrder);
        Assert.Equal(1f, m.DrumsVolume);
        // Reach ON then run the 800-tick minimum with zero zombies. Huge wave has long expired.
        for (var i = 0; i < 400; i++) m.Tick(0, 49);
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        Assert.Equal(0, m.HugeTicks);
        for (var i = 0; i < 500; i++) m.Tick(0, 49);
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        Assert.Equal(300, m.Counter);
        // A new huge wave keeps ON alive even when the 800-tick minimum and <4 zombies are satisfied.
        m.TriggerHuge();
        for (var i = 0; i < 300; i++) m.Tick(0, 49);
        Assert.Equal(0, m.Counter);
        Assert.Equal(100, m.HugeTicks);
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        for (var i = 0; i < 99; i++) m.Tick(0, 49);
        Assert.Equal(1, m.HugeTicks);
        Assert.Equal(MusicBurstScheme2.BurstOn, m.State);
        m.Tick(0, 49);
        Assert.Equal(0, m.HugeTicks);
        Assert.Equal(MusicBurstScheme2.BurstFinishing, m.State);
    }

    [Fact]
    public void TickMultiple_ReportsTheJumpEvenWhenItHappenedInsideTheBatch()
    {
        var m = NewNight();
        Assert.Equal(-1, m.TickMultiple(10, 2, 48)); // tick1 StartBurst, tick2 queue at main order 48
        Assert.Equal(MusicBurstScheme2.DrumsOnQueued, m.DrumsState);
        Assert.Equal(48, m.QueuedMainOrder);
        var jump = m.TickMultiple(10, 200, 49);
        Assert.Equal(77, jump);
        Assert.Equal(MusicBurstScheme2.DrumsOn, m.DrumsState);
        // 1 trigger/queue tick at order 48, then at order 49: 1 join tick + 199 fade ticks.
        Assert.Equal(1f, m.DrumsVolume);
        Assert.Equal(201, m.Counter);
        Near(201 / 400d, m.MainVolume);
    }
}
