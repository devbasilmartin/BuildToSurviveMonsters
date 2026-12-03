namespace BuildToSurviveMonsters.Tests;

public class DayNightCycleTests
{
    const float Step = 0.1f;

    static void Run(DayNightCycle dnc, float seconds)
    {
        for (float t = 0; t < seconds; t += Step) dnc.Update(Step);
    }

    [Fact]
    public void Starts_on_day_zero()
    {
        var dnc = new DayNightCycle();

        Assert.Equal(DayPhase.Day, dnc.Phase);
        Assert.Equal(0, dnc.NightCount);
    }

    [Fact]
    public void Warns_before_night_then_starts_night_one()
    {
        var dnc = new DayNightCycle { DayDuration = 10f, WarningLeadTime = 3f };
        int warnings = 0, nights = 0;
        dnc.OnNightWarning += () => warnings++;
        dnc.OnNightStart += () => nights++;

        Run(dnc, 7.5f);
        Assert.Equal(DayPhase.Warning, dnc.Phase);
        Assert.Equal(1, warnings);
        Assert.Equal(0, nights);

        Run(dnc, 3f);
        Assert.Equal(DayPhase.Night, dnc.Phase);
        Assert.Equal(1, dnc.NightCount);
        Assert.Equal(1, nights);
    }

    [Fact]
    public void Night_ends_with_a_new_day()
    {
        var dnc = new DayNightCycle { DayDuration = 5f, NightDuration = 5f, WarningLeadTime = 1f };
        int days = 0;
        dnc.OnDayStart += () => days++;

        Run(dnc, 5.5f);
        Run(dnc, 5.5f);

        Assert.Equal(DayPhase.Day, dnc.Phase);
        Assert.Equal(1, days);
    }

    [Fact]
    public void Fast_forward_runs_ten_times_faster()
    {
        var dnc = new DayNightCycle { DayDuration = 20f, WarningLeadTime = 1f };
        dnc.SetFastForward(true);

        Run(dnc, 2.5f); // 25 game-seconds

        Assert.Equal(DayPhase.Night, dnc.Phase);
    }
}
