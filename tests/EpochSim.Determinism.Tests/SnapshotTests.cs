using EpochSim.Execution;
using EpochSim.Execution.Middleware;
using EpochSim.Execution.RunArtifacts;
using EpochSim.Kernel.Time;
using EpochSim.Samples.Population;
using EpochSim.Serialization.EventLog;
using EpochSim.Serialization.Snapshots;
using EpochSim.Serialization.State;
using Xunit;

public sealed class SnapshotTests
{
    [Fact]
    public void ReadUsesTopLevelTickAndPreservesRawState()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"state" : {"t":99}, "t" : 42}""");
            var snapshot = SnapshotReader.Read(path);
            Assert.Equal(42, snapshot.Tick);
            Assert.Equal("""{"t":99}""", snapshot.StateJson);

            File.WriteAllText(path, """{"t":42,"state":{}""");
            Assert.Throws<FormatException>(() => SnapshotReader.Read(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MinimalReproIncludesEventsAtTickZero()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var paths = new RunPaths(root.FullName, "original");
            paths.Ensure();
            using (var log = new EventLogWriter(paths.EventsPath))
                log.Write(0, "Start", "{}");

            var dir = MinReproWriter.Create(paths, 0, 1, 0, "test", "failure",
                new JsonStateSerializer<WorldState>(), () => new WorldState());

            Assert.Equal(-1, SnapshotReader.Read(Path.Combine(dir, "snapshot.json")).Tick);
            Assert.Equal(0, Assert.Single(EventLogReader.ReadAll(Path.Combine(dir, RunPaths.EventsFileName))).Tick);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void SaveThenLoad_ProducesSameState()
    {
        var snapshotPath = Path.Combine(Path.GetTempPath(), $"epochsim-snap-{Guid.NewGuid():N}.json");

        try
        {
            var (savedPopulation, savedFires) = RunAndSave(snapshotPath);
            var (loadedPopulation, loadedFires) = Load(snapshotPath);

            Assert.Equal(savedPopulation, loadedPopulation);
            Assert.Equal(savedFires, loadedFires);
        }
        finally
        {
            if (File.Exists(snapshotPath)) File.Delete(snapshotPath);
        }
    }

    private static (int pop, int fires) RunAndSave(string snapPath)
    {
        var codec = new PopulationEventCodec();
        var stateSerializer = new JsonStateSerializer<WorldState>();

        var engine = new SimulationEngine<WorldState>();
        engine.AddSystem(new PopulationSystem());
        engine.RegisterCommandHandler(new GrowPopulationHandler());
        engine.RegisterCommandHandler(new ScheduleFireHandler());

        using var writer = new EventLogWriter(Path.Combine(Path.GetTempPath(), $"epochsim-events-{Guid.NewGuid():N}.jsonl"));
        engine.AddMiddleware(new EventLogMiddleware(writer, codec));

        var world = new WorldState();
        engine.RunTicks(world, seed: 12345, start: SimTime.Zero, endInclusive: new SimTime(60));

        SnapshotWriter.Write(snapPath, tick: 60, stateJson: stateSerializer.Serialize(world));
        return (world.Population, world.Fires);
    }

    private static (int pop, int fires) Load(string snapPath)
    {
        var stateSerializer = new JsonStateSerializer<WorldState>();
        var snap = SnapshotReader.Read(snapPath);
        var world = stateSerializer.Deserialize(snap.StateJson);
        return (world.Population, world.Fires);
    }
}
