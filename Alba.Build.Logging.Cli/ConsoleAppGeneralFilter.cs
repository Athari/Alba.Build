using System.ComponentModel.DataAnnotations;
using ConsoleAppFramework;

namespace Alba.Build.Logging.Cli;

internal class ConsoleAppGeneralFilter(ConsoleAppFilter next) : ConsoleAppFilter(next)
{
    public override async Task InvokeAsync(ConsoleAppContext context, CancellationToken ct)
    {
        ConsoleApp.Log($"Executing {context.CommandName} ({string.Join(", ", context.CommandArguments.ToArray())})");
        try {
            await Next.InvokeAsync(context, ct);
            ConsoleApp.Log("Done");
        }
        catch (Exception ex) {
            switch (ex) {
                case OperationCanceledException:
                    ConsoleApp.Log("Cancelled");
                    break;

                case ValidationException or ArgumentParseFailedException:
                    ConsoleApp.LogError($"Error: {ex.Message}");
                    break;

                default:
                    Environment.ExitCode = 1;
                    ConsoleApp.LogError($"Error: {ex}");
                    break;
            }
        }
    }
}