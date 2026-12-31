using System.Diagnostics;
using System.Reflection;

namespace WebSnap.Tests;

public sealed record RunResult(int ExitCode, string Output, string Error);

/// Runs the built websnap app as a separate process in its own temporary folder.
public sealed class WebSnapRunner : IDisposable
{
    private static readonly string AppPath = typeof(WebSnapRunner).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "WebSnapAppPath").Value!;

    public string Folder { get; } = Directory.CreateTempSubdirectory("websnap-tests-").FullName;

    public string[] Screenshots =>
        [.. Directory.GetFiles(Folder, "*.png").Select(f => Path.GetFileName(f))];

    /// configuredUrl stands in for the Url setting in appsettings.json, so a
    /// test never reaches the real site configured there.
    public async Task<RunResult> RunAsync(string configuredUrl, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(AppPath);
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["WEBSNAP_WebSnap__Url"] = configuredUrl;

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return new RunResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    public void Dispose() => Directory.Delete(Folder, recursive: true);
}
