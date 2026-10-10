using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace MathNote.Desktop;

public partial class App : System.Windows.Application
{
    public App() => DispatcherUnhandledException += OnDispatcherUnhandledException;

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
