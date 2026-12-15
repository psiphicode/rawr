using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Hosting;
using Rawr.Core.Runs;
using Rawr.Desktop.Bootstrap;
using Rawr.Infrastructure.Paths;
using Xunit;

namespace Rawr.Desktop.Tests;

public sealed class ApplicationStartupTests
{
    [Fact]
    public void Retryable_storage_failure_exposes_recovery_and_retry_establishes_a_normal_window()
    {
        string testRoot = Path.Combine(
            Path.GetTempPath(),
            "rawr-desktop-startup-recovery-tests",
            Guid.NewGuid().ToString("N"));
        string blockedRoot = Path.Combine(testRoot, "blocked-root");
        Directory.CreateDirectory(testRoot);
        File.WriteAllText(blockedRoot, "blocks destination directory creation");
        Exception? threadFailure = null;
        var thread = new Thread(() =>
        {
            TestableApp? application = null;
            try
            {
                application = new TestableApp(
                    () => ServiceRegistration.CreateHost(new RawrPaths(blockedRoot)),
                    ServiceRegistration.InitializeStorage,
                    () => new MainWindow());

                application.Start();

                Window recoveryWindow = application.MainWindow;
                var content = Assert.IsType<StackPanel>(recoveryWindow.Content);
                Button retry = Assert.Single(content.Children.OfType<Button>());
                Assert.Equal("Retry storage", retry.Content);
                Assert.True(recoveryWindow.IsVisible);

                File.Delete(blockedRoot);
                retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                MainWindow normalWindow = Assert.IsType<MainWindow>(application.MainWindow);
                Assert.True(normalWindow.IsVisible);
                Assert.Equal("RAWR", normalWindow.Title);
                Assert.True(File.Exists(Path.Combine(blockedRoot, "runs.sqlite")));
                Assert.False(recoveryWindow.IsVisible);
                Assert.Equal(ShutdownMode.OnMainWindowClose, application.ShutdownMode);
            }
            catch (Exception exception)
            {
                threadFailure = exception;
            }
            finally
            {
                try
                {
                    application?.Shutdown();
                }
                catch (Exception exception)
                {
                    threadFailure ??= exception;
                }

                Dispatcher.CurrentDispatcher.InvokeShutdown();
                if (Directory.Exists(testRoot))
                {
                    Directory.Delete(testRoot, recursive: true);
                }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "The STA storage recovery test did not finish in time.");
        Assert.False(Directory.Exists(testRoot));
        Assert.Null(threadFailure);
    }

    [Fact]
    public void Operational_startup_recovery_exposes_a_retry_action()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            Window? recoveryWindow = null;
            try
            {
                int retryCount = 0;
                var storageFailure = new RunStorageException(
                    "Local run storage is temporarily unavailable.",
                    new IOException("Injected I/O failure."));
                recoveryWindow = StartupRecoveryWindowFactory.Create(
                    storageFailure,
                    () =>
                    {
                        retryCount++;
                        return null;
                    });
                var content = Assert.IsType<StackPanel>(recoveryWindow.Content);
                Button retry = Assert.Single(content.Children.OfType<Button>());

                Assert.Equal("Retry storage", retry.Content);
                retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(1, retryCount);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                recoveryWindow?.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The STA operational recovery test did not finish in time.");
        Assert.Null(failure);
    }

    [Fact]
    public void Recovery_is_visible_and_designated_for_main_window_shutdown_before_the_partial_main_closes()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            Window? partialMainWindow = null;
            Window? recoveryWindow = null;
            try
            {
                partialMainWindow = new Window { Title = "partial" };
                recoveryWindow = new Window
                {
                    Title = "RAWR startup recovery",
                };
                partialMainWindow.Show();
                Window? designatedMainWindow = partialMainWindow;
                ShutdownMode shutdownMode = ShutdownMode.OnExplicitShutdown;
                bool partialClosed = false;
                Window? designatedWhenPartialClosed = null;
                ShutdownMode shutdownModeWhenPartialClosed = ShutdownMode.OnExplicitShutdown;
                bool recoveryVisibleWhenPartialClosed = false;
                partialMainWindow.Closed += (_, _) =>
                {
                    partialClosed = true;
                    designatedWhenPartialClosed = designatedMainWindow;
                    shutdownModeWhenPartialClosed = shutdownMode;
                    recoveryVisibleWhenPartialClosed = recoveryWindow.IsVisible;
                };

                StartupWindowLifecycle.ShowRecovery(
                    recoveryWindow,
                    window => designatedMainWindow = window,
                    mode => shutdownMode = mode,
                    partialMainWindow.Close);

                Assert.True(partialClosed);
                Assert.Same(recoveryWindow, designatedWhenPartialClosed);
                Assert.True(recoveryVisibleWhenPartialClosed);
                Assert.Equal(ShutdownMode.OnMainWindowClose, shutdownModeWhenPartialClosed);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                partialMainWindow?.Close();
                recoveryWindow?.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The STA recovery test did not finish in time.");
        Assert.Null(failure);
    }

    private sealed class TestableApp : App
    {
        internal TestableApp(
            Func<IHost> createHost,
            Action<IHost> initializeStorage,
            Func<Window> createMainWindow)
            : base(createHost, initializeStorage, createMainWindow)
        {
        }

        internal void Start() => OnStartup(
            (StartupEventArgs)RuntimeHelpers.GetUninitializedObject(typeof(StartupEventArgs)));
    }
}
