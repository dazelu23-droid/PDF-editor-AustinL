using System.Windows;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using PdfEditor.UI.Pages;

namespace PdfEditor.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(IServiceProvider services)
    {
        InitializeComponent();
        Blazor.Services = services;
        Blazor.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(Home),
        });
    }
}
