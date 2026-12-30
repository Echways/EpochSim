using EpochSim.Execution;
using EpochSim.Execution.Middleware;
using EpochSim.Kernel.Time;
using EpochSim.Samples.Population;

public sealed class SimulationSessionTests
{
    [Fact]
    public void RunEndReportsLastCompletedTickAfterMixedSteps()
    {
        var engine = CreateEngine();
        var probe = new EndProbe();
        engine.AddMiddleware(probe);
        using (var session = engine.CreateSession(new WorldState(), 1))
        {
            session.RunUntil(2);
            session.TickOnce();
            session.RunUntil(1);
        }

        Assert.Equal(3, probe.EndTick);
    }

    private sealed class EndProbe : IExecutionMiddleware
    {
        public long EndTick { get; private set; }

        public void OnRunEnd(RunInfo info) => EndTick = info.EndTickInclusive.Tick;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Session_ProcessesMaximumTickOnce(bool useRunUntil)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var session = new SimulationEngine<WorldState>().CreateSession(new WorldState(), seed: 12345,
            start: new SimTime(long.MaxValue - 1));
        Assert.True(session.TickOnce(cancellation.Token));
        Assert.Equal(long.MaxValue, session.CurrentTime.Tick);

        if (useRunUntil)
            session.RunUntil(long.MaxValue, cancellation.Token);
        else
            Assert.True(session.TickOnce(cancellation.Token));

        Assert.Equal(long.MaxValue, session.CurrentTime.Tick);
        Assert.False(session.TickOnce(cancellation.Token));
        session.RunUntil(long.MaxValue, cancellation.Token);
        Assert.False(session.TickOnce(cancellation.Token));
    }

    [Fact]
    public void SessionRunUntil_MatchesRunTicks_ForDeterministicScenario()
    {
        var runTicksState = new WorldState();
        var runTicksEngine = CreateEngine();
        runTicksEngine.RunTicks(runTicksState, seed: 12345, start: SimTime.Zero, endInclusive: new SimTime(60));

        var sessionState = new WorldState();
        var sessionEngine = CreateEngine();

        using (var session = sessionEngine.CreateSession(sessionState, seed: 12345, start: SimTime.Zero))
        {
            session.RunUntil(new SimTime(60));
            Assert.Equal(61, session.CurrentTime.Tick);
        }

        Assert.Equal(runTicksState.Population, sessionState.Population);
        Assert.Equal(runTicksState.Fires, sessionState.Fires);
    }

    [Fact]
    public void TickOnce_AdvancesCurrentTime()
    {
        var state = new WorldState();
        var engine = CreateEngine();

        using var session = engine.CreateSession(state, seed: 12345, start: SimTime.Zero);

        Assert.True(session.TickOnce());
        Assert.Equal(1, session.CurrentTime.Tick);

        Assert.True(session.TickOnce());
        Assert.Equal(2, session.CurrentTime.Tick);
    }

    [Fact]
    public void TickOnceLoop_MatchesRunTicks_ForDeterministicScenario()
    {
        var runTicksState = new WorldState();
        var runTicksEngine = CreateEngine();
        runTicksEngine.RunTicks(runTicksState, seed: 777, endTickInclusive: 20);

        var sessionState = new WorldState();
        var sessionEngine = CreateEngine();
        using (var session = sessionEngine.CreateSession(sessionState, seed: 777, startTick: 0))
        {
            while (session.CurrentTime.Tick <= 20)
                session.TickOnce();
        }

        Assert.Equal(runTicksState.Population, sessionState.Population);
        Assert.Equal(runTicksState.Fires, sessionState.Fires);
    }

    private static SimulationEngine<WorldState> CreateEngine()
    {
        var engine = new SimulationEngine<WorldState>();
        engine.AddSystem(new PopulationSystem());
        engine.RegisterCommandHandler(new GrowPopulationHandler());
        engine.RegisterCommandHandler(new ScheduleFireHandler());
        return engine;
    }
}
