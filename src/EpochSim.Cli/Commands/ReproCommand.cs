using System;
using System.Collections.Generic;
using EpochSim.Cli.App;
using EpochSim.Cli.Domain;
using EpochSim.Cli.Parsing;
using EpochSim.Execution;
using EpochSim.Execution.Middleware;
using EpochSim.Execution.RunArtifacts;
using EpochSim.Kernel.Determinism;
using EpochSim.Kernel.Time;
using EpochSim.Kernel.Validation;
using EpochSim.Serialization.EventLog;
using EpochSim.Serialization.Snapshots;

namespace EpochSim.Cli.Commands;

public sealed class ReproCommand : DomainCommandBase
{
    public override string Help => "repro <artifactsRoot> [runId] [failureTick] [seedOverride]";

    protected override int Execute<TState>(IDomainAdapter<TState> adapter, CommandContext ctx, string[] args)
    {
        var runArg = args.Length > 0 ? args[0] : "";

        var codec = adapter.Codec;
        var stateSerializer = adapter.Serializer;

        var runId = CliParsing.ResolveRunIdWithEvents(ctx.Root, runArg);
        var paths = new RunPaths(ctx.Root, runId);
        if (!CheckDomain(adapter, paths.RunDir)) return 1;
        var manifest = RunManifestReader.TryRead(paths.ManifestPath);

        var minRoot = Path.Combine(paths.RunDir, "minrepro");
        if (!Directory.Exists(minRoot))
            throw new DirectoryNotFoundException($"minrepro not found: {minRoot}");

        long? tick = null;
        if (args.Length > 1 && CliParsing.TryParseLong(args[1], out var tickArg))
            tick = tickArg;

        var minDir = tick.HasValue
            ? Path.Combine(minRoot, $"tick-{tick.Value}")
            : CliParsing.ResolveLatestMinRepro(minRoot);

        if (!Directory.Exists(minDir))
            throw new DirectoryNotFoundException($"minrepro dir not found: {minDir}");

        var metaPath = Path.Combine(minDir, RunPaths.MetaFileName);
        var meta = RunMetaReader.Read(metaPath);

        if (!RunMetaReader.TryGetLong(meta, "failureTick", out var failureTick))
            throw new InvalidOperationException($"minrepro meta missing failureTick: {metaPath}");

        if (!RunMetaReader.TryGetLong(meta, "snapshotTick", out var snapshotTick))
            snapshotTick = 0;

        ulong seed;
        if (args.Length > 2 && CliParsing.TryParseUlong(args[2], out var seedOverride))
            seed = seedOverride;
        else if (RunMetaReader.TryGetUlong(meta, "seed", out var seedFromMeta))
            seed = seedFromMeta;
        else if (manifest is not null)
            seed = manifest.Seed;
        else
            seed = 12345UL;

        var snapshotPath = Path.Combine(minDir, "snapshot.json");
        var eventsPath = Path.Combine(minDir, RunPaths.EventsFileName);

        if (!File.Exists(snapshotPath))
            throw new FileNotFoundException($"snapshot.json not found: {snapshotPath}");
        if (!File.Exists(eventsPath))
            throw new FileNotFoundException($"events.jsonl not found: {eventsPath}");

        var snap = SnapshotReader.Read(snapshotPath);
        var world = stateSerializer.Deserialize(snap.StateJson);

        var engine = new SimulationEngine<TState>();
        adapter.ConfigureEngine(engine);

        var memLog = new InMemoryEventLogMiddleware(codec);
        engine.AddMiddleware(memLog);

        var invariants = new List<IInvariant<TState>>();
        invariants.AddRange(adapter.CreateInvariants());
        invariants.Add(new MaxEventsPerTickInvariant<TState>(() => memLog.EventsThisTick, maxEvents: 1000));

        engine.AddMiddleware(new InvariantMiddleware<TState>(world, invariants, checkEveryTicks: 1));

        var options = new RunOptions
        {
            RngVersion = ResolveRngVersion(manifest?.RngVersion)
        };

        try
        {
            var entries = EventLogReader.ReadStream(eventsPath);

            engine.ReplayFromLogStream(
                state: world,
                seed: seed,
                start: new SimTime(checked(snapshotTick + 1)),
                endInclusive: new SimTime(failureTick),
                entries: entries,
                codec: codec,
                options: options,
                cancellationToken: ctx.Cancellation);

            Console.WriteLine($"RunDir={paths.RunDir}");
            Console.WriteLine($"RunId={paths.RunId}");
            Console.WriteLine($"MinReproDir={minDir}");
            Console.WriteLine("ReproFailed_NoViolation");
            return 4;
        }
        catch (InvariantViolationException ex)
        {
            Console.WriteLine($"RunDir={paths.RunDir}");
            Console.WriteLine($"RunId={paths.RunId}");
            Console.WriteLine($"MinReproDir={minDir}");
            Console.WriteLine(ex.Message);

            if (ex.Time.Tick == failureTick)
            {
                Console.WriteLine("ReproOK");
                return 0;
            }

            Console.WriteLine($"ReproMismatch_ExpectedTick={failureTick}_ActualTick={ex.Time.Tick}");
            return 3;
        }
    }

    private static RngVersion ResolveRngVersion(string? raw)
    {
        if (string.Equals(raw, "V1", StringComparison.OrdinalIgnoreCase))
            return RngVersion.V1;

        if (string.Equals(raw, "V2", StringComparison.OrdinalIgnoreCase))
            return RngVersion.V2;

        return RngVersion.V2;
    }
}
