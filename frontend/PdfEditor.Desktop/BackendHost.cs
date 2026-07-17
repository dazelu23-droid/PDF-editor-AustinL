using System.Diagnostics;
using System.IO;
using System.Net.Http;

namespace PdfEditor.Desktop;

// Launches the PdfEditor.Api backend as a child process and waits until it
// accepts connections, so the desktop app is a single thing to start.
internal static class BackendHost
{
    private const string BaseUrl = "http://localhost:5080";

    public static Process? Start()
    {
        var exePath = FindBackendExe();
        if (exePath is null) return null;

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = Path.GetDirectoryName(exePath),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.EnvironmentVariables["ASPNETCORE_URLS"] = BaseUrl;

        return Process.Start(psi);
    }

    public static async Task<bool> WaitUntilReadyAsync(TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                await http.GetAsync(BaseUrl);
                return true; // any HTTP response means Kestrel is accepting connections
            }
            catch
            {
                await Task.Delay(300);
            }
        }
        return false;
    }

    // Walks up from the running app's own folder to find the repo's backend project,
    // then prefers an already-built apphost .exe (Debug, then Release).
    private static string? FindBackendExe()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var apiProjectDir = Path.Combine(dir.FullName, "backend", "PdfEditor.Api");
            if (File.Exists(Path.Combine(apiProjectDir, "PdfEditor.Api.csproj")))
            {
                foreach (var config in new[] { "Debug", "Release" })
                {
                    var exe = Path.Combine(apiProjectDir, "bin", config, "net8.0", "PdfEditor.Api.exe");
                    if (File.Exists(exe)) return exe;
                }
                return null;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
