namespace BuildToSurviveMonsters.Tests;

public class WaveSpawnerTests
{
    // Short phases so a test can fast-forward to any night without a window or real time.
    static (DayNightCycle dnc, WaveSpawner spawner) Create()
    {
        var dnc = new DayNightCycle { DayDuration = 1f, NightDuration = 1f, WarningLeadTime = 0.5f };
        var spawner = new WaveSpawner(new VoxelWorld(), dnc);
        return (dnc, spawner);
    }

    static void AdvanceToNight(DayNightCycle dnc, int night)
    {
        for (int i = 0; i < 10_000 && !(dnc.NightCount == night && dnc.Phase == DayPhase.Night); i++)
            dnc.Update(0.1f);
        Assert.Equal(night, dnc.NightCount);
        Assert.Equal(DayPhase.Night, dnc.Phase);
    }

    [Fact]
    public void No_zombies_during_the_first_day()
    {
        var (_, spawner) = Create();

        Assert.Empty(spawner.Active);
    }

    [Fact]
    public void Night_one_is_eight_plain_zombies()
    {
        var (dnc, spawner) = Create();

        AdvanceToNight(dnc, 1);

        Assert.Equal(8, spawner.Active.Count);
        Assert.DoesNotContain(spawner.Active, z => z.IsBoss || z.IsArmoured || z.IsCrawler || z.IsGhost || z.IsBoomer);
    }

    [Fact]
    public void Night_five_brings_the_first_boss()
    {
        var (dnc, spawner) = Create();

        AdvanceToNight(dnc, 5);

        var boss = Assert.Single(spawner.Active, z => z.IsBoss);
        Assert.Equal(600 + 5 * 40, boss.MaxHP);
    }

    [Fact]
    public void Night_six_mix_matches_the_wave_formula()
    {
        var (dnc, spawner) = Create();

        AdvanceToNight(dnc, 6);

        // 28 regular zombies: 9 runners, 3 armoured, 3 crawlers, 2 poison, 2 boomers, 9 shamblers
        // plus one boss and one shaman.
        Assert.Equal(30, spawner.Active.Count);
        Assert.Equal(3, spawner.Active.Count(z => z.IsArmoured));
        Assert.Equal(3, spawner.Active.Count(z => z.IsCrawler));
        Assert.Equal(2, spawner.Active.Count(z => z.IsPoison));
        Assert.Equal(2, spawner.Active.Count(z => z.IsBoomer));
        Assert.Equal(1, spawner.Active.Count(z => z.IsBoss));
        Assert.Equal(1, spawner.Active.Count(z => z.IsShaman));
        Assert.Equal(0, spawner.Active.Count(z => z.IsGhost));
    }

    [Fact]
    public void Zombies_are_cleared_when_day_returns()
    {
        var (dnc, spawner) = Create();
        AdvanceToNight(dnc, 1);

        while (dnc.Phase == DayPhase.Night) dnc.Update(0.1f);

        Assert.Empty(spawner.Active);
    }

    [Theory]
    [InlineData(1, 8, 0, 0, 0, false)]
    [InlineData(2, 8, 4, 0, 0, false)]
    [InlineData(5, 11, 8, 3, 2, true)]
    public void Wave_preview_matches_the_spawn_formula(int night, int shamblers, int runners, int armoured, int crawlers, bool boss)
    {
        var (_, spawner) = Create();

        Assert.Equal((shamblers, runners, armoured, crawlers, boss), spawner.GetWavePreview(night));
    }

    [Fact]
    public void Wave_size_caps_at_sixty_regular_zombies()
    {
        var (_, spawner) = Create();

        var (s, r, a, c, _) = spawner.GetWavePreview(100);

        Assert.Equal(60, s + r + a + c);
    }
}
