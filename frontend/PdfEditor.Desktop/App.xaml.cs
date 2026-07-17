using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using Microsoft.Extensions.DependencyInjection;
using PdfEditor.UI.Services;

namespace PdfEditor.Desktop;

public partial class App : Application
{
    private Process? backendProcess;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        backendProcess = BackendHost.Start();
        if (backendProcess is null)
        {
            MessageBox.Show(
                "Could not find a built PdfEditor.Api backend (backend\\PdfEditor.Api\\bin\\Debug\\net8.0\\PdfEditor.Api.exe).\n\n" +
                "Build the backend project first, then relaunch.",
                "Paperfold Editor",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        else
        {
            await BackendHost.WaitUntilReadyAsync(TimeSpan.FromSeconds(10));
        }

        var services = new ServiceCollection();
        services.AddWpfBlazorWebView();
#if DEBUG
        services.AddBlazorWebViewDeveloperTools();
#endif
        services.AddScoped(_ => new HttpClient { BaseAddress = new Uri("http://localhost:5080/api/documents/") });
        services.AddScoped<ApiClient>();

        var window = new MainWindow(services.BuildServiceProvider());
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (backendProcess is { HasExited: false })
        {
            try
            {
                backendProcess.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best-effort cleanup; nothing more we can do if this fails.
            }
        }
        base.OnExit(e);
    }
}
