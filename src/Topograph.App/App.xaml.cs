using System.IO;
using System.Windows;
using System.Windows.Threading;
using Topograph.App.SelfTest;
using Topograph.App.ViewModels;

namespace Topograph.App;

public partial class App : Application
{
    private bool _isSelfTest;
    private readonly List<string> _unhandledErrors = [];
    private readonly List<MainWindow> _openWindows = [];
    private readonly Topograph.Core.PlantUmlRenderService _sharedRenderService = new();

    public MainWindow OpenNewWindow(string? initialPath = null, bool restoreLastWorkspace = false)
    {
        var vm = new StudioViewModel(
            sharedRenderService: _sharedRenderService,
            ownsRenderService: false,
            restoreLastWorkspace: restoreLastWorkspace);
        var window = new MainWindow(initialPath, vm);
        if (_openWindows.Count > 0)
        {
            var last = _openWindows[^1];
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = last.Left + 28;
            window.Top = last.Top + 28;
        }
        _openWindows.Add(window);
        window.Closed += (_, _) => _openWindows.Remove(window);
        MainWindow = window;
        window.Show();
        return window;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        for (int i = 0; i < e.Args.Length; i++)
        {
            if (string.Equals(e.Args[i], "--self-test-ui", StringComparison.OrdinalIgnoreCase))
            {
                _isSelfTest = true;
                break;
            }
        }

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                LogCrash("AppDomain", ex);
                if (_isSelfTest)
                {
                    lock (_unhandledErrors) _unhandledErrors.Add($"[AppDomain] {ex}");
                }
            }
        };
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        AppDomain.CurrentDomain.ProcessExit += (_, _) => Topograph.Core.PlantUmlRenderService.TerminateAllActiveSynchronously();
        Topograph.Core.PlantUmlRenderService.CleanupOrphanedPicoWebProcesses();

        base.OnStartup(e);

        if (_isSelfTest)
        {
            string? reportPath = null;
            for (int i = 0; i < e.Args.Length - 1; i++)
            {
                if (string.Equals(e.Args[i], "--report", StringComparison.OrdinalIgnoreCase))
                {
                    reportPath = e.Args[i + 1];
                    break;
                }
            }
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = RunSelfTestAndExitAsync(reportPath);
            return;
        }

        var initialPath = e.Args.Length > 0 ? e.Args[0] : null;
        ShutdownMode = ShutdownMode.OnLastWindowClose;
        OpenNewWindow(initialPath, restoreLastWorkspace: string.IsNullOrEmpty(initialPath));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _sharedRenderService.TerminateSynchronously();
        Topograph.Core.PlantUmlRenderService.TerminateAllActiveSynchronously();
        base.OnExit(e);
    }

    private async Task RunSelfTestAndExitAsync(string? reportPath)
    {
        int exitCode = 1;
        try
        {
            exitCode = await UiSelfTestRunner.RunAsync(reportPath, _unhandledErrors);
        }
        catch (Exception ex)
        {
            LogCrash("SelfTest", ex);
            if (!string.IsNullOrEmpty(reportPath))
            {
                try
                {
                    File.AppendAllText(reportPath, $"\r\nFATAL SELFTEST ERROR: {ex}\r\n");
                }
                catch { }
            }
            exitCode = 1;
        }
        finally
        {
            Shutdown(exitCode);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogCrash("Dispatcher", e.Exception);
        if (_isSelfTest)
        {
            lock (_unhandledErrors) _unhandledErrors.Add($"[Dispatcher] {e.Exception}");
            e.Handled = true;
            return;
        }

        MessageBox.Show(
            $"An unexpected error occurred:\n\n{e.Exception.Message}",
            "Topograph Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void LogCrash(string source, Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Topograph");
            Directory.CreateDirectory(dir);
            var logPath = Path.Combine(dir, "crash.log");
            File.AppendAllText(logPath, $"[{DateTimeOffset.Now:O}] [{source}] {ex}\r\n\r\n");
        }
        catch { }
    }
}
