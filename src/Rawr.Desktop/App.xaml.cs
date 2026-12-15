using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Hosting;
using Rawr.Core.Runs;
using Rawr.Desktop.Bootstrap;

namespace Rawr.Desktop;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    private readonly Func<IHost> _createHost;
    private readonly Action<IHost> _initializeStorage;
    private readonly Func<Window> _createMainWindow;
    private IHost? _host;
    private Window? _mainWindow;

    public App()
        : this(
            () => ServiceRegistration.CreateHost(),
            ServiceRegistration.InitializeStorage,
            () => new MainWindow())
    {
    }

    internal App(
        Func<IHost> createHost,
        Action<IHost> initializeStorage,
        Func<Window> createMainWindow)
    {
        ArgumentNullException.ThrowIfNull(createHost);
        ArgumentNullException.ThrowIfNull(initializeStorage);
        ArgumentNullException.ThrowIfNull(createMainWindow);

        _createHost = createHost;
        _initializeStorage = initializeStorage;
        _createMainWindow = createMainWindow;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            base.OnStartup(e);
            StartMainWindow();
        }
        catch (Exception exception)
        {
            DisposeHost();
            RecoverStartup(exception, _mainWindow);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        CloseMainWindow();
        DisposeHost();
        base.OnExit(e);
    }

    private void CloseMainWindow()
    {
        try
        {
            _mainWindow?.Close();
        }
        catch
        {
        }
        finally
        {
            _mainWindow = null;
        }
    }

    private void DisposeHost()
    {
        if (_host is null)
        {
            return;
        }

        try
        {
            _host.StopAsync().GetAwaiter().GetResult();
        }
        catch
        {
        }
        finally
        {
            try
            {
                _host.Dispose();
            }
            catch
            {
            }
            finally
            {
                _host = null;
            }
        }
    }

    internal void RecoverStartup(Exception exception, Window? partialMainWindow)
    {
        Window recoveryWindow = StartupRecoveryWindowFactory.Create(exception, RetryStartup);
        StartupWindowLifecycle.ShowRecovery(
            recoveryWindow,
            window => MainWindow = window,
            mode => ShutdownMode = mode,
            () => CloseWindow(partialMainWindow));
        if (ReferenceEquals(_mainWindow, partialMainWindow))
        {
            _mainWindow = null;
        }
    }

    private void StartMainWindow()
    {
        _host = _createHost();
        _initializeStorage(_host);
        _host.StartAsync().GetAwaiter().GetResult();
        Services = _host.Services;
        _mainWindow = _createMainWindow();
        _mainWindow.Show();
        MainWindow = _mainWindow;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
    }

    private Exception? RetryStartup()
    {
        try
        {
            CloseMainWindow();
            DisposeHost();
            StartMainWindow();
            return null;
        }
        catch (Exception exception)
        {
            CloseMainWindow();
            DisposeHost();
            return exception;
        }
    }

    private static void CloseWindow(Window? window)
    {
        try
        {
            window?.Close();
        }
        catch
        {
        }
    }
}

internal static class StartupRecoveryWindowFactory
{
    internal static Window Create(Exception exception, Func<Exception?> retryStartup)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(retryStartup);

        var message = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = RecoveryMessage(exception),
        };
        var content = new StackPanel
        {
            Margin = new Thickness(24),
        };
        content.Children.Add(message);
        var window = new Window
        {
            Title = "RAWR startup recovery",
            Content = content,
            Height = 280,
            Width = 560,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };

        if (exception is RunStorageException)
        {
            var retry = new Button
            {
                Content = "Retry storage",
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 20, 0, 0),
                Padding = new Thickness(18, 8, 18, 8),
            };
            retry.Click += (_, _) =>
            {
                retry.IsEnabled = false;
                Exception? retryFailure = retryStartup();
                if (retryFailure is null)
                {
                    window.Close();
                    return;
                }

                message.Text = RecoveryMessage(retryFailure);
                retry.IsEnabled = retryFailure is RunStorageException;
            };
            content.Children.Add(retry);
        }

        return window;
    }

    private static string RecoveryMessage(Exception exception) => exception is RunStorageException
        ? $"RAWR could not reach its local run storage. No challenge was changed. Check that the storage location is available, then retry.\n\n{exception.Message}"
        : $"RAWR could not validate its local run history. No challenge was changed. Recovery is required before continuing.\n\n{exception.Message}";
}

internal static class StartupWindowLifecycle
{
    internal static void ShowRecovery(
        Window recoveryWindow,
        Action<Window> designateMainWindow,
        Action<ShutdownMode> configureShutdownMode,
        Action closePartialMainWindow)
    {
        ArgumentNullException.ThrowIfNull(recoveryWindow);
        ArgumentNullException.ThrowIfNull(designateMainWindow);
        ArgumentNullException.ThrowIfNull(configureShutdownMode);
        ArgumentNullException.ThrowIfNull(closePartialMainWindow);

        recoveryWindow.Show();
        designateMainWindow(recoveryWindow);
        configureShutdownMode(ShutdownMode.OnMainWindowClose);
        closePartialMainWindow();
    }
}
