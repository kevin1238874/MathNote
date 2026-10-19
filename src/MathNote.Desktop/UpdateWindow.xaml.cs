using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MathNote.Update;

namespace MathNote.Desktop;

public partial class UpdateWindow : Window
{
    private readonly SafeUpdateService? _service;
    private readonly SemanticVersion _currentVersion;
    private UpdateManifest? _manifest;
    private string? _verifiedInstaller;
    private CancellationTokenSource? _operationCancellation;

    public UpdateWindow(SafeUpdateService? service, string configurationMessage)
    {
        InitializeComponent();
        _service = service;
        string version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        _currentVersion = SemanticVersion.Parse(version.Split('+')[0]);
        VersionText.Text = $"Installed version {_currentVersion}";
        StatusText.Text = configurationMessage;
        CheckButton.IsEnabled = service is not null;
        if (service is null) StatusTitle.Text = "Secure updates are unavailable in this build";
    }

    private UpdateChannel SelectedChannel =>
        ChannelCombo.SelectedItem is ComboBoxItem { Tag: string tag } &&
        Enum.TryParse(tag, true, out UpdateChannel channel) ? channel : UpdateChannel.Stable;

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_service is null) return;
        UpdateState state = await _service.GetStateAsync();
        switch (state.Stage)
        {
            case UpdateStage.AwaitingConsent when !string.IsNullOrWhiteSpace(state.InstallerPath) &&
                                                   File.Exists(state.InstallerPath):
                _verifiedInstaller = state.InstallerPath;
                StatusTitle.Text = $"MathNote {state.Version} is ready to install";
                StatusText.Text = "The verified installer was kept after restart. MathNote will verify its publisher again before launch.";
                InstallButton.Visibility = Visibility.Visible;
                break;
            case UpdateStage.Downloading or UpdateStage.Verified:
                StatusTitle.Text = "Previous download was interrupted";
                StatusText.Text = "No installer was launched. Check again to restart the secure download from a clean partial file.";
                break;
            case UpdateStage.Installing:
                StatusTitle.Text = "Finishing the previous update";
                StatusText.Text = "MathNote will mark the update healthy after the newly installed version starts successfully. The installer is not launched twice.";
                break;
            case UpdateStage.Completed:
                StatusTitle.Text = "Previous update completed";
                StatusText.Text = $"MathNote {state.Version} started successfully after installation.";
                break;
            case UpdateStage.Failed:
                StatusTitle.Text = "Previous update did not complete";
                StatusText.Text = string.IsNullOrWhiteSpace(state.Error)
                    ? "Your notebooks and settings were not changed. You can check again safely."
                    : $"{state.Error}\n\nYour notebooks and settings were not changed. You can check again safely.";
                break;
        }
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null) return;
        _operationCancellation = new CancellationTokenSource();
        SetBusy(true, "Checking securely…", "Downloading and verifying the signed release manifest.");
        try
        {
            UpdateCheckResult result = await _service.CheckAsync(
                _currentVersion, SelectedChannel, _operationCancellation.Token);
            _manifest = result.Manifest;
            StatusTitle.Text = result.Availability switch
            {
                UpdateAvailability.Available => $"MathNote {result.Manifest.Version} is available",
                UpdateAvailability.ManualUpgradeRequired => "A manual upgrade is required",
                UpdateAvailability.ChannelMismatch => "No release on this channel",
                _ => "MathNote is up to date"
            };
            StatusText.Text = result.Availability switch
            {
                UpdateAvailability.Available => "The release metadata is signed and trusted. Download remains separate until you choose it.",
                UpdateAvailability.ManualUpgradeRequired => "This version is older than the supported automatic-upgrade range. Download the current installer from the official GitHub release page.",
                UpdateAvailability.ChannelMismatch => "The newest signed release belongs to another channel.",
                _ => "You already have the newest signed release for this channel."
            };
            ReleaseNotesTitle.Visibility = Visibility.Visible;
            ReleaseNotesText.Visibility = Visibility.Visible;
            ReleaseNotesText.Text = string.IsNullOrWhiteSpace(result.Manifest.ReleaseNotesVi)
                ? result.Manifest.ReleaseNotesEn : result.Manifest.ReleaseNotesVi;
            DownloadButton.Visibility = result.Availability == UpdateAvailability.Available
                ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
            StatusTitle.Text = "Update check cancelled";
            StatusText.Text = "Nothing was installed or changed.";
        }
        catch (Exception exception)
        {
            StatusTitle.Text = "Could not verify updates";
            StatusText.Text = exception.Message;
        }
        finally { EndOperation(); }
    }

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null || _manifest is null) return;
        _operationCancellation = new CancellationTokenSource();
        SetBusy(true, "Downloading update…", "The installer will be accepted only if its size, SHA-256 and Windows publisher signature all match.");
        DownloadProgress.Visibility = Visibility.Visible;
        var progress = new Progress<double>(value => DownloadProgress.Value = value * 100);
        try
        {
            _verifiedInstaller = await _service.DownloadAndVerifyAsync(
                _manifest, progress, _operationCancellation.Token);
            StatusTitle.Text = "Update verified and ready";
            StatusText.Text = "MathNote verified the complete download and its trusted Windows publisher. Installation starts only with your confirmation.";
            DownloadButton.Visibility = Visibility.Collapsed;
            InstallButton.Visibility = Visibility.Visible;
        }
        catch (OperationCanceledException)
        {
            StatusTitle.Text = "Download cancelled";
            StatusText.Text = "The incomplete file was removed. You can safely download it again later.";
        }
        catch (Exception exception)
        {
            StatusTitle.Text = "Update download was rejected";
            StatusText.Text = exception.Message;
        }
        finally { EndOperation(); }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null || _verifiedInstaller is null) return;
        if (MessageBox.Show(this,
                "MathNote will close after starting the verified installer. Your notebooks and settings remain in their data folder. Continue?",
                "Install MathNote update", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        SetBusy(true, "Starting verified installer…", "MathNote is checking the publisher one final time.");
        CancelOperationButton.Visibility = Visibility.Collapsed;
        try
        {
            await _service.LaunchInstallerWithConsentAsync(_verifiedInstaller);
            System.Windows.Application.Current.Shutdown();
        }
        catch (Exception exception)
        {
            StatusTitle.Text = "Installer could not be started";
            StatusText.Text = $"{exception.Message}\n\nYour notebooks and settings were not changed.";
            EndOperation();
        }
    }

    private void SetBusy(bool busy, string? title = null, string? message = null)
    {
        CheckButton.IsEnabled = !busy && _service is not null;
        DownloadButton.IsEnabled = !busy;
        InstallButton.IsEnabled = !busy;
        ChannelCombo.IsEnabled = !busy;
        CancelOperationButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (title is not null) StatusTitle.Text = title;
        if (message is not null) StatusText.Text = message;
    }

    private void EndOperation()
    {
        SetBusy(false);
        _operationCancellation?.Dispose();
        _operationCancellation = null;
    }

    private void CancelOperation_Click(object sender, RoutedEventArgs e) =>
        _operationCancellation?.Cancel();

    private void Window_Closed(object? sender, EventArgs e) =>
        _operationCancellation?.Cancel();
}
