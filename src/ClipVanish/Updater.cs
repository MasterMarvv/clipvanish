using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using ClipVanish.Core;
using ClipVanish.Platform;
using ClipVanish.Ui;

namespace ClipVanish;

internal enum UpdateState
{
    /// <summary>Not searched yet.</summary>
    Unknown,
    Searching,
    SearchFailed,
    UpToDate,
    Available,
    Downloading,
    Installing,
}

/// <summary>Looks for new versions and installs them if the user agrees. Everything runs on the UI thread.</summary>
internal sealed class Updater : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private readonly AppController _controller;
    private readonly Action _exit;
    private readonly ReleaseClient _client = new(new SocketsHttpHandler());
    private readonly NoticeWindow _notice = new();
    private Task _cleanUp = Task.CompletedTask;
    private CancellationTokenSource? _download;
    private ulong _nextSearch;

    public Updater(AppController controller, Action exit)
    {
        _controller = controller;
        _exit = exit;
    }

    /// <summary>The state, the progress or the found version is different now.</summary>
    public event Action? Changed;

    public UpdateState State { get; private set; }
    public int Percent { get; private set; }
    /// <summary>The latest version if it is newer than this one.</summary>
    public Release? Found { get; private set; }

    public bool IsBusy => State is UpdateState.Searching or UpdateState.Downloading or UpdateState.Installing;

    /// <summary>To be offered without being asked, that is, not ignored.</summary>
    public Release? Offer => Found is { } release && !release.IsIgnored(_controller.Settings.IgnoredVersion) ? release : null;

    private Texts Texts => _controller.Texts;

    /// <param name="updated">True or false right after an update that worked or failed, otherwise null.</param>
    public void Start(bool? updated)
    {
        _cleanUp = Task.Run(UpdateInstaller.CleanUpAsync);
        if (updated == true)
            _notice.Show(string.Format(Texts.NoticeUpdated, UpdateInstaller.CurrentVersion), Texts.NoticeUpdatedHint, isError: false,
                () => OpenPage(new Release(UpdateInstaller.CurrentVersion, null)));
        else if (updated == false)
            _notice.Show(Texts.NoticeUpdateFailed, Texts.NoticeUpdateFailedHint, isError: true);
        // Do not offer the same update again right after it has failed.
        if (updated == false) _nextSearch = Native.GetTickCount64() + (ulong)Interval.TotalMilliseconds;
        else SearchIfDue();
    }

    /// <summary>Once a day. After a failed search, for example without a network, the next call tries again.</summary>
    public async void SearchIfDue()
    {
        if (!_controller.Settings.CheckForUpdates || IsBusy || Native.GetTickCount64() < _nextSearch) return;
        await SearchAsync();
        // Not in the middle of a selection.
        while (_controller.IsCapturing) await Task.Delay(200);
        // The user may have turned it off in the meantime.
        if (State == UpdateState.Available && _controller.Settings.CheckForUpdates && Offer is { } release) Announce(release);
    }

    public async Task SearchAsync()
    {
        if (IsBusy) return;
        Set(UpdateState.Searching);
        try
        {
            Release latest = await _client.FindLatestAsync(UpdateInstaller.Variant);
            _nextSearch = Native.GetTickCount64() + (ulong)Interval.TotalMilliseconds;
            Found = latest.IsNewerThan(UpdateInstaller.CurrentVersion) ? latest : null;
            Set(Found is null ? UpdateState.UpToDate : UpdateState.Available);
        }
        catch (Exception e) when (IsNetworkError(e) || e is JsonException)
        {
            Set(UpdateState.SearchFailed);
        }
    }

    private void Announce(Release release) =>
        _notice.Show(string.Format(Texts.UpdateAvailable, release.Version),
            string.Format(Texts.NoticeUpdateHint, UpdateInstaller.CurrentVersion), isError: false,
            () => OpenPage(release), untilHidden: true,
            [new(Texts.UpdateNow, Install), new(Texts.IgnoreVersion, Ignore), new(Texts.UpdateLater, () => { })]);

    /// <summary>No more notices about this version.</summary>
    public void Ignore()
    {
        if (Found is not { } release) return;
        _notice.Hide();
        _controller.Change(_controller.Settings with { IgnoredVersion = release.Version.ToString() });
        Changed?.Invoke();
    }

    public bool NoticeIsVisible => _notice.IsVisible;

    /// <summary>A capture must not show the notice. The menu and the settings still offer the update.</summary>
    public void HideNotice() => _notice.Hide();

    public void Cancel() => _download?.Cancel();

    public async void Install()
    {
        if (IsBusy || Found is not { } release) return;
        if (release.File is null || !UpdateInstaller.CanReplaceProgram())
        {
            _notice.Show(Texts.NoticeUpdateByHand, Texts.NoticeUpdateByHandHint, isError: true);
            OpenPage(release);
            return;
        }

        using var download = new CancellationTokenSource();
        _download = download;
        Percent = 0;
        Set(UpdateState.Downloading);
        _notice.Show(string.Format(Texts.UpdateDownloading, 0), Texts.NoticeWaitingHint, isError: false, Cancel, untilHidden: true);
        try
        {
            await _cleanUp;
            await _client.DownloadAsync(release, UpdateInstaller.DownloadPath, new Progress<int>(ShowProgress), download.Token);
            _download = null;
            Set(UpdateState.Installing);
            _notice.Show(Texts.UpdateInstalling, "", isError: false, untilHidden: true);
            // Let the user finish a screenshot first.
            while (_controller.IsCapturing) await Task.Delay(200);
            if (await UpdateInstaller.HandOverAsync())
            {
                _exit();
                return;
            }
            ShowFailure(release, "");
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            _notice.Hide();
        }
        catch (InvalidDataException)
        {
            ShowFailure(release, Texts.NoticeUpdateDamaged);
        }
        catch (Exception e) when (IsNetworkError(e) || UpdateInstaller.IsFileError(e) || e is Win32Exception)
        {
            ShowFailure(release, e.Message);
        }
        _download = null;
        _cleanUp = Task.Run(UpdateInstaller.CleanUpAsync);
        Set(UpdateState.Available);
    }

    private void ShowProgress(int percent)
    {
        // Reports arrive with a delay, maybe after the end.
        if (State != UpdateState.Downloading) return;
        Percent = percent;
        _notice.SetHeading(string.Format(Texts.UpdateDownloading, percent));
        Changed?.Invoke();
    }

    private void ShowFailure(Release release, string reason) =>
        _notice.Show(Texts.NoticeUpdateFailed, (Texts.NoticeUpdateFailedHint + "\n" + reason).Trim(), isError: true, () => OpenPage(release));

    private void OpenPage(Release release)
    {
        try
        {
            Process.Start(new ProcessStartInfo(release.PageUrl.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception e)
        {
            _notice.Show(release.PageUrl.AbsoluteUri, e.Message, isError: true);
        }
    }

    private void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }

    /// <summary>A timeout is reported as a cancelled task.</summary>
    private static bool IsNetworkError(Exception e) => e is HttpRequestException or IOException or TaskCanceledException;

    public void Dispose() => _client.Dispose();
}
