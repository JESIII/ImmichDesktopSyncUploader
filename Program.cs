using System.Diagnostics;
using System.Drawing;
using System.Text;

namespace ImmichUploader;

internal static class Program
{
    /// <summary>
    /// Single-instance mutex. Must match <c>AppMutex</c> in ImmichUploader.iss so
    /// the installer can detect and close the running app before replacing the exe.
    /// </summary>
    public const string SingleInstanceMutexName = "ImmichUploader.SingleInstance";

    private const string ShowDashboardEventName = "ImmichUploader.ShowDashboard";

    [STAThread]
    private static int Main(string[] args)
    {
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowDashboardEventName);
        using var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            // Another instance already owns the tray; ask it to surface the
            // dashboard instead of silently doing nothing.
            try { showEvent.Set(); } catch { }
            return 0;
        }

        var startMinimized = args.Any(a => string.Equals(a, AutoStart.TrayArgument, StringComparison.OrdinalIgnoreCase));
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayAppContext(startMinimized, showEvent));
        return 0;
    }
}

/// <summary>
/// Owns the tray icon and the main window. Implements <see cref="IMainFormHost"/>
/// so the window and the tray menu expose exactly the same actions.
/// </summary>
public sealed class TrayAppContext : ApplicationContext, IMainFormHost
{
    private readonly SynchronizationContext _uiContext;
    private readonly NotifyIcon _tray;
    private readonly AppConfig _cfg;
    private readonly UploadOrchestrator _orchestrator;
    private readonly FolderWatcher _watcher;
    private readonly Scheduler _scheduler;
    private readonly MainForm _mainForm;
    private readonly EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _showEventWait;
    private string? _startupWarning;

    private readonly ToolStripMenuItem _runNowItem;
    private readonly ToolStripMenuItem _runFullItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _cancelItem;
    private readonly ToolStripMenuItem _watcherItem;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _watcherStatusItem;

    private readonly Icon _iconIdle;
    private readonly Icon _iconRunning;
    private readonly Icon _iconRunningDim;
    private readonly Icon _iconPaused;
    private readonly Icon _iconError;
    private readonly System.Windows.Forms.Timer _iconTimer;
    private bool _blinkOn;
    private bool _lastRunFailed;
    private bool _hiddenHintShown;
    private int _folderFailureToasts;
    private string _lastStatusText = "Idle";

    public event Action<string>? LogReceived;
    public event Action<UploadOrchestrator.RunSummary>? RunFinished;
    public event Action? StateChanged;

    public TrayAppContext(bool startMinimized, EventWaitHandle? showEvent = null)
    {
        _uiContext = WindowsFormsSynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _showEvent = showEvent;

        _cfg = ConfigStore.Load();
        if (string.IsNullOrWhiteSpace(_cfg.ApiKey))
            _cfg.ApiKey = Environment.GetEnvironmentVariable("IMMICH_API_KEY") ?? "";
        if (string.IsNullOrWhiteSpace(_cfg.AdminApiKey))
            _cfg.AdminApiKey = Environment.GetEnvironmentVariable("IMMICH_ADMIN_API_KEY") ?? "";
        _cfg.Normalize();

        // Reconcile the Windows Run entry with the saved setting: repair a
        // missing/stale entry on every launch, and adopt an installer-created
        // entry when it points at this executable.
        if (!_cfg.LaunchOnWindowsStartup && AutoStart.IsEnabledForCurrentExecutable())
            _cfg.LaunchOnWindowsStartup = true;
        try { ConfigStore.Save(_cfg); } catch { }
        if (_cfg.LaunchOnWindowsStartup)
        {
            try { AutoStart.Apply(true, _cfg.StartMinimizedToTray); }
            catch (Exception ex) { _startupWarning = $"[warn] Windows autostart could not be updated: {ex.Message}"; }
        }

        _iconIdle = TrayIcons.CreateIdle();
        _iconRunning = TrayIcons.CreateRunning();
        _iconRunningDim = TrayIcons.CreateRunningDim();
        _iconPaused = TrayIcons.CreatePaused();
        _iconError = TrayIcons.CreateError();

        _orchestrator = new UploadOrchestrator();
        _orchestrator.Log += OnLog;
        _orchestrator.RunCompleted += OnRunCompleted;
        _orchestrator.FolderCompleted += OnFolderCompleted;

        _watcher = new FolderWatcher(_cfg);
        _watcher.Log += OnLog;
        _watcher.BatchReady += OnWatcherBatch;

        _scheduler = new Scheduler(_cfg, _orchestrator);
        _scheduler.Start();

        // The main window provides the full GUI (settings + run controls).
        _mainForm = new MainForm(this);

        var menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem("Status: Idle") { Enabled = false };
        _watcherStatusItem = new ToolStripMenuItem("Watcher: starting...") { Enabled = false };
        menu.Items.Add(_statusItem);
        menu.Items.Add(_watcherStatusItem);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(new ToolStripMenuItem("Open dashboard", null, (_, _) => _mainForm.ShowDashboard()));
        menu.Items.Add(new ToolStripMenuItem("Settings...", null, (_, _) => _mainForm.ShowSettings()));
        menu.Items.Add(new ToolStripSeparator());

        _runNowItem = new ToolStripMenuItem("Run now", null, (_, _) => RequestRun(full: false, trigger: "manual"));
        menu.Items.Add(_runNowItem);

        _runFullItem = new ToolStripMenuItem("Run full rescan now", null, (_, _) => RequestRun(full: true, trigger: "manual-full"));
        menu.Items.Add(_runFullItem);

        _pauseItem = new ToolStripMenuItem("Pause", null, (_, _) =>
        {
            if (!_orchestrator.IsRunning) return;
            _orchestrator.TogglePause();
        });
        menu.Items.Add(_pauseItem);

        _cancelItem = new ToolStripMenuItem("Cancel current run", null, (_, _) => _orchestrator.Cancel());
        menu.Items.Add(_cancelItem);

        _watcherItem = new ToolStripMenuItem("Watch folders in real time", null, (_, _) => SetWatcherEnabled(!_cfg.WatcherEnabled))
        {
            CheckOnClick = false,
            Checked = _cfg.WatcherEnabled
        };
        menu.Items.Add(_watcherItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Open log folder", null, (_, _) => OpenLogFolder()));
        menu.Items.Add(new ToolStripMenuItem("Open state file", null, (_, _) => OpenStateFile()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Quit", null, (_, _) => ExitThread()));

        _tray = new NotifyIcon
        {
            Icon = _iconIdle,
            Text = "Immich Uploader",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => _mainForm.ShowDashboard();

        _iconTimer = new System.Windows.Forms.Timer { Interval = 700 };
        _iconTimer.Tick += (_, _) =>
        {
            _blinkOn = !_blinkOn;
            UpdateTrayIcon();
        };

        // Start the watcher against the saved config (no-op when disabled).
        _watcher.Refresh(_cfg);
        UpdateWatcherStatus();
        _mainForm.RefreshFromConfig();

        if (_showEvent is not null)
        {
            _showEventWait = ThreadPool.RegisterWaitForSingleObject(
                _showEvent,
                (_, _) => _uiContext.Post(_ => _mainForm.ShowDashboard(), null),
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }

        if (_startupWarning is not null) OnLog(_startupWarning);

        if (startMinimized)
        {
            _tray.ShowBalloonTip(4000, "Immich Uploader", "Running in the system tray. Double-click to open the dashboard.", ToolTipIcon.Info);
        }
        else
        {
            _mainForm.ShowDashboard();
        }
    }

    // ── IMainFormHost ──────────────────────────────────────────

    AppConfig IMainFormHost.Config => _cfg;
    bool IMainFormHost.IsRunning => _orchestrator.IsRunning;
    bool IMainFormHost.IsPaused => _orchestrator.IsPaused;
    bool IMainFormHost.LastRunFailed => _lastRunFailed;
    string IMainFormHost.CurrentTrigger => _orchestrator.CurrentTrigger;
    bool IMainFormHost.WatcherEnabled => _cfg.WatcherEnabled;
    bool IMainFormHost.WatcherRunning => _watcher.IsRunning;
    int IMainFormHost.WatcherFolderCount => _watcher.WatchedFolderCount;

    void IMainFormHost.RequestRun(bool full, string trigger) => RequestRun(full, trigger);

    void IMainFormHost.TogglePause() => _orchestrator.TogglePause();

    void IMainFormHost.CancelRun() => _orchestrator.Cancel();

    void IMainFormHost.SetWatcherEnabled(bool enabled) => SetWatcherEnabled(enabled);

    void IMainFormHost.OpenLogFolder() => OpenLogFolder();

    void IMainFormHost.OpenStateFile() => OpenStateFile();

    void IMainFormHost.Quit() => ExitThread();

    void IMainFormHost.NotifyHiddenToTray()
    {
        if (_hiddenHintShown) return;
        _hiddenHintShown = true;
        _tray.ShowBalloonTip(2600, "Immich Uploader",
            "Still running in the system tray. Double-click the tray icon to reopen, or right-click it to quit.",
            ToolTipIcon.Info);
    }

    void IMainFormHost.ApplySettings(AppConfig updated)
    {
        var wasAutostart = _cfg.LaunchOnWindowsStartup;
        var watcherChanged = _cfg.WatcherEnabled != updated.WatcherEnabled
            || _cfg.WatcherDebounceSeconds != updated.WatcherDebounceSeconds
            || !_cfg.Folders.SequenceEqual(updated.Folders, StringComparer.OrdinalIgnoreCase);
        _cfg.CopyFrom(updated);

        try { ConfigStore.Save(_cfg); }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save settings: {ex.Message}", "Immich Uploader", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        try
        {
            if (_cfg.LaunchOnWindowsStartup) AutoStart.Apply(true, _cfg.StartMinimizedToTray);
            else if (wasAutostart) AutoStart.Apply(false, _cfg.StartMinimizedToTray);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not update Windows startup: {ex.Message}", "Immich Uploader", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        _scheduler.OnConfigChanged();
        if (watcherChanged) _watcher.Refresh(_cfg);
        _watcherItem.Checked = _cfg.WatcherEnabled;
        UpdateWatcherStatus();
        RaiseStateChanged();
    }

    string IMainFormHost.CommandPreview() => BuildCommandPreview();

    // ── Run helpers ────────────────────────────────────────────

    private void RequestRun(bool full, string trigger)
    {
        // A fresh run should always be able to show its failure toast even if
        // the previous run had one.
        Interlocked.Exchange(ref _folderFailureToasts, 0);
        // Coalescing lives in the orchestrator; a request while busy is merged.
        _orchestrator.RequestRun(_cfg, new UploadOrchestrator.RunOptions
        {
            FullRescan = full,
            Trigger = trigger
        });
    }

    private void SetWatcherEnabled(bool enabled)
    {
        _cfg.WatcherEnabled = enabled;
        ConfigStore.Save(_cfg);
        _watcherItem.Checked = enabled;
        _watcher.Refresh(_cfg);
        UpdateWatcherStatus();
        RaiseStateChanged();
        _tray.ShowBalloonTip(3000, "Immich Uploader",
            enabled ? "Real-time watching enabled." : "Real-time watching disabled.",
            ToolTipIcon.Info);
    }

    private string BuildCommandPreview()
    {
        var folder = _cfg.Folders.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(folder)) folder = @"<source folder>";

        var since = DateTime.UtcNow.AddDays(-Math.Max(1, _cfg.DaysBack));
        var invocation = ImmichGoRunner.BuildInvocation(_cfg, folder, since);

        var sb = new StringBuilder();
        sb.AppendLine(invocation.DisplayCommand);
        foreach (var warning in invocation.Warnings)
        {
            sb.AppendLine();
            sb.AppendLine("WARNING: " + warning);
        }
        sb.AppendLine();
        sb.AppendLine("Secrets are injected via environment variables (never argv):");
        sb.AppendLine(
            string.IsNullOrWhiteSpace(_cfg.ApiKey)
                ? "  IMMICH_GO_UPLOAD_API_KEY = (not set)"
                : "  IMMICH_GO_UPLOAD_API_KEY = <hidden>");
        sb.AppendLine(
            string.IsNullOrWhiteSpace(_cfg.AdminApiKey)
                ? "  IMMICH_GO_UPLOAD_ADMIN_API_KEY = (not set)"
                : "  IMMICH_GO_UPLOAD_ADMIN_API_KEY = <hidden>");
        return sb.ToString();
    }

    private void OnWatcherBatch(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;

        var folders = files
            .Select(f => PathFilters.FindOwningFolder(_cfg.Folders, f))
            .Where(f => f is not null)
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (folders.Count == 0) return;

        // Include the changed files' write times so immich-go's date range sees them.
        var earliest = files
            .Select(f =>
            {
                try { return File.GetLastWriteTimeUtc(f); }
                catch { return DateTime.UtcNow; }
            })
            .DefaultIfEmpty(DateTime.UtcNow)
            .Min();

        OnLog($"[watch] {files.Count} changed file(s) in {folders.Count} folder(s)");
        _orchestrator.RequestRun(_cfg, new UploadOrchestrator.RunOptions
        {
            FullRescan = false,
            Trigger = "watcher",
            TargetFolders = folders,
            SinceOverrideUtc = earliest.AddSeconds(-1)
        });
    }

    // ── Status plumbing ────────────────────────────────────────

    private void OnLog(string msg)
    {
        _uiContext.Post(_ =>
        {
            UpdateStatusFromLog(msg);
            LogReceived?.Invoke(msg);
        }, null);
    }

    private void UpdateStatusFromLog(string msg)
    {
        string? next = null;
        if (msg.StartsWith("[start]")) next = "Running";
        else if (msg.StartsWith("[pause]")) next = msg.Contains("Paused") ? "Paused" : "Running";
        else if (msg.StartsWith("[queue]")) next = "Running (queued)";
        else if (msg.StartsWith("[done]")) next = "Idle";
        else if (msg.StartsWith("[cancel]")) next = "Cancelling";
        else if (msg.StartsWith("[error]")) next = "Error";
        if (next is null || next == _lastStatusText) return;

        _lastStatusText = next;
        _statusItem.Text = $"Status: {_lastStatusText}";
        _tray.Text = Truncate($"Immich Uploader - {_lastStatusText}", 63);
        UpdateTrayIcon();
        RaiseStateChanged();
    }

    private void UpdateWatcherStatus()
    {
        _watcherStatusItem.Text = _cfg.WatcherEnabled
            ? (_watcher.IsRunning ? $"Watcher: active ({_watcher.WatchedFolderCount} folder(s))" : "Watcher: inactive (no existing folders)")
            : "Watcher: disabled";
    }

    private void OnFolderCompleted(UploadResult result)
    {
        _uiContext.Post(_ =>
        {
            if (!result.Success && Interlocked.Increment(ref _folderFailureToasts) == 1)
            {
                var folder = string.IsNullOrWhiteSpace(result.SourceFolder)
                    ? "Folder"
                    : Path.GetFileName(result.SourceFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                _tray.ShowBalloonTip(5000, "Immich Uploader - Folder failed", $"{folder}: {result.Message}", ToolTipIcon.Warning);
            }
        }, null);
    }

    private void OnRunCompleted(UploadOrchestrator.RunSummary summary)
    {
        _uiContext.Post(_ =>
        {
            _iconTimer.Stop();
            Interlocked.Exchange(ref _folderFailureToasts, 0);
            _lastRunFailed = !summary.Cancelled && summary.FailCount > 0;
            UpdateTrayIcon();
            var icon = summary.FailCount == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning;
            var title = summary.Cancelled
                ? "Run cancelled"
                : summary.FailCount == 0 ? "Run succeeded" : "Run finished with errors";
            var kind = summary.WasTargeted ? "partial" : summary.WasFullRescan ? "full" : "incremental";
            var body = $"{summary.Trigger} ({kind}): {summary.SuccessCount} ok / {summary.FailCount} failed. Log: {summary.LogFile}";
            _tray.ShowBalloonTip(6000, title, body, icon);
            RunFinished?.Invoke(summary);
            RaiseStateChanged();
        }, null);
    }

    private void RaiseStateChanged() => StateChanged?.Invoke();

    private void UpdateTrayIcon()
    {
        if (_orchestrator.IsRunning)
        {
            _lastRunFailed = false;
            if (_orchestrator.IsPaused)
            {
                _tray.Icon = _iconPaused;
            }
            else
            {
                // Blink between the bright and dim frames: the glyph now carries the
                // mark itself, so it never falls back to the idle (blue) colour.
                _tray.Icon = _blinkOn ? _iconRunning : _iconRunningDim;
                if (!_iconTimer.Enabled) _iconTimer.Start();
            }
        }
        else
        {
            _iconTimer.Stop();
            _tray.Icon = _lastRunFailed ? _iconError : _iconIdle;
        }
        _pauseItem.Text = _orchestrator.IsPaused ? "Resume" : "Pause";
    }

    // ── Settings ───────────────────────────────────────────────

    private void OpenLogFolder()
    {
        var dir = _cfg.DefaultLogDir;
        Directory.CreateDirectory(dir);
        OpenInDefaultApp(dir);
    }

    private void OpenStateFile() => OpenInDefaultApp(StateStore.ResolvePath());

    private static void OpenInDefaultApp(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open {path}: {ex.Message}", "Immich Uploader", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value.Substring(0, max);

    protected override void ExitThreadCore()
    {
        try { _showEventWait?.Unregister(null); } catch { }
        try { _scheduler.Stop(); } catch { }
        try { _watcher.Dispose(); } catch { }
        try { _orchestrator.Dispose(); } catch { }
        try
        {
            _mainForm.AllowClose = true;
            _mainForm.Close();
            _mainForm.Dispose();
        }
        catch { }
        try { _tray.Visible = false; } catch { }
        try { _iconIdle.Dispose(); } catch { }
        try { _iconRunning.Dispose(); } catch { }
        try { _iconRunningDim.Dispose(); } catch { }
        try { _iconPaused.Dispose(); } catch { }
        try { _iconError.Dispose(); } catch { }
        base.ExitThreadCore();
    }
}
