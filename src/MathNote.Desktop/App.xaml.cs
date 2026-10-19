using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MathNote.Desktop.Services;
using MathNote.Update;
using System.Reflection;

namespace MathNote.Desktop;

public partial class App : System.Windows.Application
{
    internal UiPreferencesService UiPreferences { get; } = new();
    internal ThemeService ThemeService { get; } = new();
    internal SafeUpdateService? UpdateService { get; }
    internal string UpdateConfigurationMessage { get; }
    private readonly HttpClient _updateHttpClient = new();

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
        (UpdateService, UpdateConfigurationMessage) = CreateUpdateService();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnWindowLoaded));
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Window window) return;
        window.SetResourceReference(Window.ForegroundProperty, "TextPrimaryBrush");
        if (window != MainWindow && !window.AllowsTransparency)
            window.SetResourceReference(Window.BackgroundProperty, "AppBackgroundBrush");
        ThemeService.ApplyWindowBackdrop(window);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            UiPreferences.Load();
            ThemeService.SetTheme(UiPreferences.Current.Theme);
            TraceStartup("OnStartup begin");
            MainWindow = new MainWindow();
            TraceStartup("MainWindow constructed");
            _ = new WindowInteropHelper(MainWindow).EnsureHandle();
            TraceStartup("Window handle created");
            ThemeService.ApplyWindowBackdrop(MainWindow);
            MainWindow.Show();
            TraceStartup("Window shown");
            MainWindow.WindowState = WindowState.Normal;
            MainWindow.Activate();
            _ = ConfirmHealthyUpdateAsync();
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

    protected override void OnExit(ExitEventArgs e)
    {
        _updateHttpClient.Dispose();
        ThemeService.Dispose();
        base.OnExit(e);
    }

    private (SafeUpdateService? Service, string Message) CreateUpdateService()
    {
        var metadata = Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .ToDictionary(value => value.Key, value => value.Value ?? string.Empty,
                StringComparer.Ordinal);
        if (!metadata.TryGetValue("MathNoteUpdateKeyId", out string? keyId) ||
            !metadata.TryGetValue("MathNoteUpdatePublicKey", out string? encodedKey))
            return (null, "This development build has no pinned release key. Secure update checking is disabled.");
        try
        {
            byte[] key = Convert.FromBase64String(encodedKey);
            if (key.Length != 32) throw new FormatException();
            string dataDirectory = Environment.GetEnvironmentVariable("MATHNOTE_DATA_DIR") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MathNote");
            var revokedKeyIds = metadata.GetValueOrDefault("MathNoteRevokedUpdateKeyIds", string.Empty)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.Ordinal);
            return (new SafeUpdateService(
                    _updateHttpClient,
                    new Uri("https://github.com/kevin1238874/MathNote/releases/latest/download/version.json"),
                    new Dictionary<string, byte[]> { [keyId] = key },
                    new WindowsAuthenticodeVerifier(), dataDirectory, revokedKeyIds),
                "Secure update verification is ready.");
        }
        catch (FormatException)
        {
            return (null, "The pinned release key in this build is invalid. Update checking is disabled.");
        }
    }

    private async Task ConfirmHealthyUpdateAsync()
    {
        if (UpdateService is null) return;
        try
        {
            string versionText = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            string semanticVersion = versionText.Split('+', 2)[0];
            await UpdateService.MarkCurrentVersionHealthyAsync(SemanticVersion.Parse(semanticVersion));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException)
        {
            WriteError(exception);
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
