using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EpochSim.Cli.Commands;
using EpochSim.Cli.Domain;

namespace EpochSim.Cli.App;

public sealed class CliApp
{
    private readonly Dictionary<string, ICliCommand> _commands;

    public CliApp()
    {
        _commands = new Dictionary<string, ICliCommand>(StringComparer.OrdinalIgnoreCase)
        {
            ["init"] = new InitCommand(),
            ["run"] = new RunCommand(),
            ["validate-run"] = new ValidateRunCommand(),
            ["fast-replay"] = new FastReplayCommand(),
            ["verify-run"] = new VerifyRunCommand(),
            ["event-stats"] = new EventStatsCommand(),
            ["timeline"] = new TimelineCommand(),
            ["pretty-inspect"] = new PrettyInspectCommand(),
            ["list-runs"] = new ListRunsCommand(),
            ["inspect-run"] = new InspectRunCommand(),
            ["bisect"] = new BisectCommand(),
            ["repro"] = new ReproCommand(),
            ["fuzz"] = new FuzzCommand(),
            ["failures"] = new FailuresCommand(),
            ["list-adapters"] = new ListAdaptersCommand()
        };
    }

    public Task<int> RunAsync(string[] args)
    {
        if (args.Length > 0 && IsHelpFlag(args[0]))
        {
            PrintUsage();
            return Task.FromResult(0);
        }

        var commandName = args.Length > 0 ? args[0] : "run";
        var root = args.Length > 1 ? args[1] : "artifacts";
        var commandArgs = args.Length > 2 ? args.Skip(2).ToArray() : Array.Empty<string>();

        if (string.Equals(commandName, "fuzz", StringComparison.OrdinalIgnoreCase)
            || string.Equals(commandName, "failures", StringComparison.OrdinalIgnoreCase))
        {
            commandArgs = args.Skip(1).ToArray();
        }

        if (string.Equals(commandName, "init", StringComparison.OrdinalIgnoreCase))
        {
            root = Directory.GetCurrentDirectory();
            commandArgs = args.Length > 1 ? args.Skip(1).ToArray() : Array.Empty<string>();
        }

        if (!_commands.TryGetValue(commandName, out var command))
        {
            PrintUsage();
            return Task.FromResult(2);
        }

        if (args.Skip(1).Any(IsHelpFlag))
        {
            Console.WriteLine(command.Help);
            if (command is DomainCommandBase)
                Console.WriteLine("  --adapter name   Select a registered domain adapter (default: population)");
            return Task.FromResult(0);
        }

        using var cts = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            cts.Cancel();
        }

        Console.CancelKeyPress += Cancel;
        try
        {
            var adapter = DomainAdapterRegistry.Default;
            if (command is DomainCommandBase)
            {
                var index = Array.FindIndex(commandArgs, a => a.Equals("--adapter", StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                {
                    if (index + 1 >= commandArgs.Length || string.IsNullOrWhiteSpace(commandArgs[index + 1]))
                        throw new ArgumentException("--adapter requires a name.");
                    adapter = DomainAdapterRegistry.Resolve(commandArgs[index + 1]);
                    commandArgs = [.. commandArgs[..index], .. commandArgs[(index + 2)..]];
                }
            }

            var ctx = new CommandContext(root, adapter, cts.Token);
            var rc = command.Execute(ctx, commandArgs);
            return Task.FromResult(rc);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return Task.FromResult(2);
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
        }
    }

    private static bool IsHelpFlag(string arg) =>
        string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase);

    private void PrintUsage()
    {
        Console.WriteLine("Usage:");
        foreach (var command in _commands.Values)
        {
            using var lines = new StringReader(command.Help);
            while (lines.ReadLine() is { Length: > 0 } line)
                Console.WriteLine($"  {line}");
        }

        Console.WriteLine();
        Console.WriteLine("Pass --help to any command for detailed usage.");
    }
}
