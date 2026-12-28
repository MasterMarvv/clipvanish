using System.ComponentModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using ClipVanish.Core;
using ClipVanish.Platform;

namespace ClipVanish.Ui;

internal sealed partial class SettingsWindow : Window
{
    private const int Escape = 0x1B;

    private readonly AppController _controller;
    private HotkeyRow? _recording;
    private KeyRecorder? _keys;

    public SettingsWindow(AppController controller)
    {
        _controller = controller;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Rebuild();
        Activated += (_, _) =>
        {
            if (_recording is null && _controller.RetryRefusedHotkeys()) Model.RefreshRows();
        };
        Deactivated += (_, _) => EndRecordingAtOnce();
        _controller.Updates.Changed += RefreshUpdate;
        Closed += (_, _) =>
        {
            _controller.Updates.Changed -= RefreshUpdate;
            EndRecordingAtOnce();
        };
    }

    private SettingsViewModel Model => (SettingsViewModel)DataContext;

    /// <summary>Also switches the language, because all texts come from the view model.</summary>
    private void Rebuild() => DataContext = new SettingsViewModel(_controller, languageChanged: Rebuild, Confirm);

    private bool Confirm(string question) =>
        MessageBox.Show(this, question, "ClipVanish", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void RefreshUpdate() => Model.RefreshUpdate();

    private void OnUpdateClick(object sender, RoutedEventArgs e) => Model.RunUpdateAction();

    private void OnIgnoreUpdateClick(object sender, RoutedEventArgs e) => _controller.Updates.Ignore();

    private static HotkeyRow RowOf(object sender) => (HotkeyRow)((FrameworkElement)sender).DataContext;

    private void OnRecordClick(object sender, RoutedEventArgs e)
    {
        HotkeyRow row = RowOf(sender);
        bool again = _recording == row;
        StopRecording();
        if (again) return;
        _keys?.Dispose();
        try
        {
            _keys = new KeyRecorder(OnKeysPressed);
        }
        catch (Win32Exception error)
        {
            row.ShowError(string.Format(Model.T.ErrorRecording, error.Message));
            return;
        }
        _controller.PauseHotkeys();
        _recording = row;
        row.StartRecording();
    }

    private void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        StopRecording();
        _controller.Change(_controller.Settings.WithHotkey(RowOf(sender).Action, null));
        Model.RefreshRows();
    }

    private void OnRestoreDefaultsClick(object sender, RoutedEventArgs e)
    {
        StopRecording();
        _controller.Change(_controller.Settings with { Hotkeys = AppSettings.DefaultHotkeys });
        Model.RefreshRows();
    }

    private void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        string current = _controller.SaveFolder;
        var dialog = new OpenFolderDialog
        {
            Title = Model.T.SaveFolder,
            InitialDirectory = Directory.Exists(current) ? current : "",
        };
        if (dialog.ShowDialog(this) == true) Model.SetSaveFolder(dialog.FolderName);
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e) => _controller.OpenSaveFolder();

    /// <summary>The keyboard belongs to another window now.</summary>
    private void EndRecordingAtOnce()
    {
        StopRecording();
        _keys?.Dispose();
    }

    private void StopRecording()
    {
        if (_recording is null) return;
        _recording = null;
        _keys?.Finish();
        _controller.ResumeHotkeys();
        Model.RefreshRows();
    }

    private void OnKeysPressed(Hotkey hotkey)
    {
        if (_recording is not { } row) return;
        if (hotkey is { Modifiers: HotkeyModifiers.None, VirtualKey: Escape })
        {
            StopRecording();
            return;
        }
        if (!Hotkey.IsSupportedKey(hotkey.VirtualKey)) return;

        string? error = _controller.Validate(row.Action, hotkey, out bool taken);
        if (error is null)
        {
            _controller.Change(_controller.Settings.WithHotkey(row.Action, hotkey));
            StopRecording();
        }
        else if (taken)
        {
            StopRecording();
            row.ShowTaken(hotkey, error);
        }
        else
        {
            // Recording goes on, so the user can try another combination right away.
            row.ShowError(error);
        }
    }

    private void OnSuggestionClick(object sender, RoutedEventArgs e)
    {
        var (row, hotkey, _) = (Suggestion)((FrameworkElement)sender).DataContext;
        StopRecording();
        // It was free a moment ago, but another program may have been faster.
        _controller.PauseHotkeys();
        string? error = _controller.Validate(row.Action, hotkey, out _);
        if (error is null) _controller.Change(_controller.Settings.WithHotkey(row.Action, hotkey));
        else _controller.ResumeHotkeys();
        Model.RefreshRows();
        if (error is not null) row.ShowTaken(hotkey, error);
    }

    private async void OnFindOwnerClick(object sender, RoutedEventArgs e)
    {
        StopRecording();
        await RowOf(sender).FindOwnerAsync();
    }
}
