using System.Windows;
using System;
using System.IO;
using Rawr.Desktop.Bootstrap;

namespace Rawr.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        BlazorWebView.HostPage = Path.GetRelativePath(AppContext.BaseDirectory,
            DesktopContent.ResolveContentPath(AppContext.BaseDirectory, "wwwroot/index.html"));
        BlazorWebView.Services = App.Services;
    }
}
