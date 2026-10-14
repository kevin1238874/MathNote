using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MathNote.Desktop;

public partial class App : System.Windows.Application
{
    static App()
    {
        // The optional WPF WM_POINTER stack crashes on some tablet drivers that
        // expose duplicate HID properties. MathNote reads WM_POINTER itself and
        // has a Wintab fallback, so keep WPF on its stable legacy input stack.
        AppContext.SetSwitch(
            "Switch.System.Windows.Input.Stylus.EnablePointerSupport",
            false);
    }

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            TraceStartup("OnStartup begin");
            MainWindow = new MainWindow();
            TraceStartup("MainWindow constructed");
            _ = new WindowInteropHelper(MainWindow).EnsureHandle();
            TraceStartup("Window handle created");
            MainWindow.Show();
            TraceStartup("Window shown");
            MainWindow.WindowState = WindowState.Normal;
            MainWindow.Activate();
            TraceStartup("OnStartup complete");
        }
        catch (Exception exception)
        {
            WriteError(exception);
            MessageBox.Show(
                $"MathNote could not start. Details were saved to:\n{ErrorLogPath}\n\n{exception.Message}",
                "MathNote", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    internal static void TraceStartup(string message)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("MATHNOTE_STARTUP_TRACE"), "1",
                StringComparison.Ordinal)) return;
        try
        {
            string path = Path.Combine(Path.GetTempPath(), "MathNote-startup-trace.log");
            File.AppendAllText(path, $"[{DateTimeOffset.Now:O}] pid={Environment.ProcessId} {message}\n");
        }
        catch { }
    }

    private static string ErrorLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MathNote", "errors.log");

    private static void WriteError(Exception exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ErrorLogPath)!);
            File.AppendAllText(ErrorLogPath,
                $"[{DateTimeOffset.Now:O}] {exception}\n\n");
        }
        catch { }
    }

    private static void OnDispatcherUnhandledException(
        object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteError(e.Exception);
        MessageBox.Show(
            $"MathNote recovered from an error. Details were saved to:\n{ErrorLogPath}\n\n{e.Exception.Message}",
            "MathNote", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
