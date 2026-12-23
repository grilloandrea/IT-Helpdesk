using System.Diagnostics;

namespace Helpdesk.E2ETests.Infrastructure;

internal sealed record E2EProcessResult(int ExitCode, string StandardOutput, string StandardError);

internal static class E2EProcessRunner
{
    public static async Task<E2EProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string?>? environment = null,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";

        if (environment is not null)
        {
            foreach (var (key, value) in environment)
            {
                if (value is null)
                {
                    startInfo.Environment.Remove(key);
                }
                else
                {
                    startInfo.Environment[key] = value;
                }
            }
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Impossibile avviare il processo '{fileName}'.");

        var standardOutputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var standardErrorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout ?? TimeSpan.FromMinutes(5));

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw new TimeoutException($"Il processo '{fileName}' non è terminato entro il tempo previsto.");
        }

        // MSBuild child nodes can keep inherited output handles open briefly after
        // the main process exits; never block forever on the pipe readers.
        await Task.WhenAny(
            Task.WhenAll(standardOutputTask, standardErrorTask),
            Task.Delay(TimeSpan.FromSeconds(5), cancellationToken));

        var standardOutput = standardOutputTask.IsCompletedSuccessfully
            ? standardOutputTask.Result
            : string.Empty;
        var standardError = standardErrorTask.IsCompletedSuccessfully
            ? standardErrorTask.Result
            : string.Empty;

        return new E2EProcessResult(process.ExitCode, standardOutput, standardError);
    }

    public static void TryKill(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // The process already exited or is no longer associated with this handle.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // The process could not be terminated; cleanup continues best effort.
        }
    }
}
