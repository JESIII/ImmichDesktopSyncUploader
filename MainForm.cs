using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ImmichUploader;

/// <summary>
/// Bridge the main window uses to drive the app. Implemented by the tray
/// context so the window and the tray menu offer exactly the same actions.
/// </summary>
public interface IMainFormHost
{
    AppConfig Config { get; }
    bool IsRunning { get; }
    bool IsPaused { get; }
    bool LastRunFailed { get; }
    string CurrentTrigger { get; }
    bool WatcherEnabled { get; }
    bool WatcherRunning { get; }
    int WatcherFolderCount { get; }

    event Action<string>? LogReceived;
    event Action<UploadOrchestrator.RunSummary>? RunFinished;
    event Action? StateChanged;

    void RequestRun(bool full, string trigger);
    void TogglePause();
    void CancelRun();
    void ApplySettings(AppConfig updated);
    void SetWatcherEnabled(bool enabled);
    string CommandPreview();
    void OpenLogFolder();
    void OpenStateFile();
    void Quit();
    void NotifyHiddenToTray();
}

/// <summary>
/// Primary application window, restyled around the warm-paper reference:
/// left sidebar navigation, metric cards, recent activity, engine status, and
/// side-by-side settings pages.
/// </summary>
public sealed class MainForm : Form
{
    private enum PageKey
    {
        Dashboard,
        Activity,
        Server,
        Folders,
        Options,
        Schedule,
        Startup
    }

    private const int MaxLogLines = 2000;

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int WM_NCHITTEST = 0x84;
    private const int HTCAPTION = 2;
    private const int HTCLIENT = 1;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly IMainFormHost _host;
    private readonly SettingsPanel _settings = new();
    private readonly List<ActivityEntry> _entries = new();
    private readonly Dictionary<PageKey, NavButton> _navButtons = new();
    private readonly ToolTip _tips = new();

    // Chrome / sidebar
    private Panel _sidebar = null!;
    private Panel _content = null!;
    private Panel _titleBar = null!;
    private Panel _pageHost = null!;
    private WindowButton _minButton = null!;
    private WindowButton _maxButton = null!;
    private WindowButton _closeButton = null!;
    private StatusDot _sideDot = null!;
    private Label _sideTitle = null!;
    private Label _sideSub = null!;
    private Label _sideMono = null!;
    private PageKey _currentPage = PageKey.Dashboard;
    private SettingsSection _lastSettingsSection = SettingsSection.Server;

    private Panel _dashboardPage = null!;
    private Panel _dashCanvas = null!;
    private Label _dashTitle = null!;
    private Label _dashSubtitle = null!;
    private PillBadge _watcherPill = null!;
    private StatCard _foldersCard = null!;
    private StatCard _processesCard = null!;
    private StatCard _nextScanCard = null!;
    private CardPanel _activityCard = null!;
    private CardPanel _previewCard = null!;
    private CardPanel _engineCard = null!;
    private CardPanel _runCard = null!;
    private ActivityList _activityList = null!;
    private TextBox _previewBox = null!;
    private PillBadge _enginePill = null!;
    private KeyValueList _engineRows = null!;
    private SwitchCheck _watcherSwitch = null!;
    private Label _watcherStateLabel = null!;
    private ThemedButton _runNowBtn = null!;
    private ThemedButton _runFullBtn = null!;
    private ThemedButton _pauseBtn = null!;
    private ThemedButton _cancelBtn = null!;

    private Panel _activityPage = null!;
    private Panel _activityCanvas = null!;
    private Label _activityTitle = null!;
    private Label _activitySubtitle = null!;
    private CardPanel _logCard = null!;
    private CardPanel _activityPreviewCard = null!;
    private CardPanel _activityActionsCard = null!;
    private TextBox _logBox = null!;
    private TextBox _activityPreviewBox = null!;
    private ThemedButton _copyPreviewBtn = null!;

    private Panel _settingsPage = null!;
    private Panel _settingsHeader = null!;
    private Label _settingsTitle = null!;
    private Label _settingsSubtitle = null!;
    private ThemedButton _saveBtn = null!;
    private Label _savedLabel = null!;

    private readonly System.Windows.Forms.Timer _savedTimer;
    private readonly System.Windows.Forms.Timer _copyTimer;
    private readonly float _scale;
    private string? _lastLogLine;
    private bool _suppressWatcherEvent;
    private bool _suppressDetach;

    /// <summary>Set to true by the app when it is really exiting.</summary>
    public bool AllowClose { get; set; }

    public MainForm(IMainFormHost host)
    {
        _host = host;
        _scale = UiDraw.SystemDpiScale();
        AutoScaleMode = AutoScaleMode.None;
        Icon = TrayIcons.App;
        Text = "Immich Uploader";
        BackColor = UiPalette.Surface;
        Font = UiFonts.Text(10f);
        DoubleBuffered = true;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1020, 660);
        Size = new Size(1180, 812);
        KeyPreview = true;

        BuildUi();
        if (Math.Abs(_scale - 1f) > 0.01f)
        {
            SuspendLayout();
            Scale(new SizeF(_scale, _scale));
            ResumeLayout(true);
        }
        Size = new Size(Px(1180), Px(812));
        MinimumSize = new Size(Px(1020), Px(660));
        WireHost();

        _savedTimer = new System.Windows.Forms.Timer { Interval = 2600 };
        _savedTimer.Tick += (_, _) => { _savedTimer.Stop(); _savedLabel.Visible = false; };
        _copyTimer = new System.Windows.Forms.Timer { Interval = 1800 };
        _copyTimer.Tick += (_, _) =>
        {
            _copyTimer.Stop();
            _copyPreviewBtn.Text = "Copy";
        };

        RefreshFromConfig();
        UpdateStatus();
        ShowPage(PageKey.Dashboard);
    }

    // ── Public surface ─────────────────────────────────────────

    /// <summary>Show the window with the Dashboard selected.</summary>
    public void ShowDashboard()
    {
        ShowPage(PageKey.Dashboard);
        Reveal();
    }

    /// <summary>Show the window with the Settings pages selected.</summary>
    public void ShowSettings()
    {
        ShowPage(PageForSection(_lastSettingsSection));
        Reveal();
    }

    /// <summary>Show the window with a specific settings section selected.</summary>
    public void ShowSettings(SettingsSection section)
    {
        ShowPage(PageForSection(section));
        Reveal();
    }

    /// <summary>Reload all settings controls and dashboard summaries from the live config.</summary>
    public void RefreshFromConfig()
    {
        var cfg = _host.Config;
        _settings.LoadFrom(cfg);
        UpdateCommandPreview();
        UpdateDashboardStatic(cfg);
        UpdateSettingsHeader();
        UpdateStatus();
    }

    /// <summary>Append a line to the on-screen activity log.</summary>
    public void AppendLog(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendLog), message);
            return;
        }
        if (string.IsNullOrEmpty(message)) return;
        if (string.Equals(message, _lastLogLine, StringComparison.Ordinal)) return;
        _lastLogLine = message;

        _entries.Add(new ActivityEntry(DateTime.Now, message));
        if (_entries.Count > MaxLogLines) _entries.RemoveRange(0, _entries.Count - MaxLogLines);
        _activityList.SetEntries(_entries);

        _logBox.AppendText(message + Environment.NewLine);
        if (_logBox.Lines.Length > MaxLogLines)
        {
            _logBox.Lines = _logBox.Lines.Skip(_logBox.Lines.Length - MaxLogLines).ToArray();
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }
    }

    // ── UI construction ────────────────────────────────────────

    private void BuildUi()
    {
        _sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 232,
            BackColor = UiPalette.Surface
        };
        _content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.Surface
        };

        BuildSidebar();

        _titleBar = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = UiPalette.Surface };
        _minButton = new WindowButton(WindowButtonKind.Minimize);
        _maxButton = new WindowButton(WindowButtonKind.Maximize);
        _closeButton = new WindowButton(WindowButtonKind.Close);
        _minButton.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maxButton.Click += (_, _) => ToggleMaximize();
        _closeButton.Click += (_, _) => Close();
        _titleBar.Controls.Add(_minButton);
        _titleBar.Controls.Add(_maxButton);
        _titleBar.Controls.Add(_closeButton);
        _titleBar.Resize += (_, _) => LayoutTitleButtons();
        _titleBar.MouseDown += OnDragMouseDown;
        _titleBar.DoubleClick += (_, _) => ToggleMaximize();
        _tips.SetToolTip(_minButton, "Minimize");
        _tips.SetToolTip(_maxButton, "Maximize");
        _tips.SetToolTip(_closeButton, "Hide to tray");

        _pageHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.Surface,
            Padding = new Padding(8, 4, 26, 12)
        };

        BuildDashboardPage();
        BuildActivityPage();
        BuildSettingsPage();

        _pageHost.Controls.Add(_dashboardPage);
        _pageHost.Controls.Add(_activityPage);
        _pageHost.Controls.Add(_settingsPage);

        _content.Controls.Add(_pageHost);
        _content.Controls.Add(_titleBar);

        Controls.Add(_content);
        Controls.Add(_sidebar);

        Resize += (_, _) => LayoutTitleButtons();
        _dashboardPage.Resize += (_, _) => LayoutDashboard();
        _activityPage.Resize += (_, _) => LayoutActivity();
        _settingsHeader.Resize += (_, _) => LayoutSettingsHeader();
        _settings.Resize += (_, _) => LayoutSettingsHeader();
    }

    private void BuildSidebar()
    {
        var brand = new BrandHeader
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = UiPalette.Surface
        };
        brand.MouseDown += OnDragMouseDown;
        brand.DoubleClick += (_, _) => ToggleMaximize();

        var navFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = UiPalette.Surface,
            Padding = new Padding(0, 6, 0, 0),
            AutoScroll = false
        };

        AddNav(navFlow, PageKey.Dashboard, "Dashboard", IconKind.Home);
        AddNav(navFlow, PageKey.Activity, "Activity", IconKind.Activity);

        var settingsLabel = Ui.MonoLabel("SETTINGS", 7.2f, semibold: true, color: UiPalette.Muted, backColor: UiPalette.Surface);
        settingsLabel.Margin = new Padding(24, 18, 0, 6);
        navFlow.Controls.Add(settingsLabel);

        AddNav(navFlow, PageKey.Server, "Connection", IconKind.Server);
        AddNav(navFlow, PageKey.Folders, "Folders", IconKind.Folder);
        AddNav(navFlow, PageKey.Options, "Upload options", IconKind.Sliders);
        AddNav(navFlow, PageKey.Schedule, "Schedule", IconKind.Calendar);
        AddNav(navFlow, PageKey.Startup, "Startup & logs", IconKind.Startup);

        var bottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 180,
            BackColor = UiPalette.Surface
        };
        var statusCard = new CardPanel
        {
            Padding = new Padding(15, 13, 13, 11),
            FillColor = UiPalette.Card,
            BorderColor = UiPalette.Border,
            Radius = 14
        };
        var statusGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        statusGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var titleFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        _sideDot = new StatusDot { Margin = new Padding(0, 0, 4, 0) };
        _sideTitle = Ui.Label("Ready", 9.8f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        _sideTitle.Margin = new Padding(0, 1, 0, 0);
        titleFlow.Controls.Add(_sideDot);
        titleFlow.Controls.Add(_sideTitle);

        _sideSub = Ui.Label("", 8.3f, color: UiPalette.Muted, backColor: UiPalette.Card);
        _sideSub.MaximumSize = new Size(Px(174), 0);
        _sideSub.Margin = new Padding(0, 4, 0, 2);
        _sideSub.Anchor = AnchorStyles.Left | AnchorStyles.Top;

        _sideMono = Ui.MonoLabel("IMMICH-GO · IDLE", 7.0f, semibold: true, color: UiPalette.Muted, backColor: UiPalette.Card);
        _sideMono.Margin = new Padding(0);

        statusGrid.Controls.Add(titleFlow, 0, 0);
        statusGrid.Controls.Add(_sideSub, 0, 1);
        statusGrid.Controls.Add(_sideMono, 0, 2);
        statusCard.Controls.Add(statusGrid);

        var links = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = UiPalette.Surface,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        var logsLink = Ui.Button("Open logs", ButtonKind.Ghost, 80, 26);
        logsLink.Font = UiFonts.Text(8.3f, semibold: true);
        logsLink.Margin = new Padding(0, 0, 2, 2);
        logsLink.Click += (_, _) => _host.OpenLogFolder();
        var stateLink = Ui.Button("State file", ButtonKind.Ghost, 76, 26);
        stateLink.Font = UiFonts.Text(8.3f, semibold: true);
        stateLink.Margin = new Padding(0, 0, 2, 2);
        stateLink.Click += (_, _) => _host.OpenStateFile();
        var quitLink = Ui.Button("Quit", ButtonKind.Ghost, 46, 26);
        quitLink.Font = UiFonts.Text(8.3f, semibold: true);
        quitLink.Margin = new Padding(0, 0, 2, 2);
        quitLink.Click += (_, _) => _host.Quit();
        links.Controls.Add(logsLink);
        links.Controls.Add(stateLink);
        links.Controls.Add(quitLink);

        bottom.Controls.Add(statusCard);
        bottom.Controls.Add(links);
        bottom.Resize += (_, _) =>
        {
            var side = Math.Max(0, bottom.ClientSize.Width - Px(28));
            statusCard.SetBounds(Px(14), 0, side, Px(116));
            links.SetBounds(Px(14), Px(124), side, Px(46));
        };

        _sidebar.Controls.Add(navFlow);
        _sidebar.Controls.Add(bottom);
        _sidebar.Controls.Add(brand);
    }

    private void AddNav(FlowLayoutPanel navFlow, PageKey key, string text, IconKind icon)
    {
        var button = new NavButton(text, icon)
        {
            Width = 204,
            Height = 40,
            Margin = new Padding(14, 2, 14, 2)
        };
        button.Click += (_, _) => ShowPage(key);
        _navButtons[key] = button;
        navFlow.Controls.Add(button);
    }

    private void BuildDashboardPage()
    {
        _dashboardPage = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.Surface,
            AutoScroll = true,
            Visible = false
        };
        _dashCanvas = new Panel
        {
            BackColor = UiPalette.Surface,
            Location = new Point(0, 0)
        };
        _dashboardPage.Controls.Add(_dashCanvas);

        _dashTitle = new Label
        {
            AutoSize = true,
            Font = UiFonts.Display(20f, semibold: true),
            ForeColor = UiPalette.Ink,
            BackColor = UiPalette.Surface,
            UseMnemonic = false
        };
        _dashSubtitle = new Label
        {
            AutoSize = true,
            Font = UiFonts.Text(9.6f),
            ForeColor = UiPalette.Muted,
            BackColor = UiPalette.Surface,
            UseMnemonic = false
        };
        _watcherPill = new PillBadge { BackColor = UiPalette.Surface };
        _watcherPill.SetBadge("WATCHER OFF", PillTone.Neutral);

        _foldersCard = new StatCard();
        _processesCard = new StatCard();
        _nextScanCard = new StatCard();

        _dashCanvas.Controls.Add(_dashTitle);
        _dashCanvas.Controls.Add(_dashSubtitle);
        _dashCanvas.Controls.Add(_watcherPill);
        _dashCanvas.Controls.Add(_foldersCard);
        _dashCanvas.Controls.Add(_processesCard);
        _dashCanvas.Controls.Add(_nextScanCard);

        BuildActivityCard();
        BuildPreviewCard();
        BuildEngineCard();
        BuildRunCard();
    }

    private void BuildActivityCard()
    {
        _activityCard = new CardPanel
        {
            FillColor = UiPalette.Card,
            Padding = new Padding(20, 16, 20, 12)
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiPalette.Card,
            Margin = new Padding(22),
            Padding = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiPalette.Card,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Recent activity", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        title.Anchor = AnchorStyles.Left;
        var viewAll = Ui.Button("View all", ButtonKind.Ghost, 70, 26);
        viewAll.Font = UiFonts.Text(9f, semibold: true);
        viewAll.Anchor = AnchorStyles.Right;
        viewAll.Margin = new Padding(0);
        viewAll.Click += (_, _) => ShowPage(PageKey.Activity);
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(viewAll, 1, 0);

        _activityList = new ActivityList { Dock = DockStyle.Fill, BackColor = UiPalette.Card };
        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(_activityList, 0, 1);
        _activityCard.Controls.Add(grid);
        _dashCanvas.Controls.Add(_activityCard);
    }

    private void BuildPreviewCard()
    {
        _previewCard = new CardPanel { FillColor = UiPalette.Card, Padding = new Padding(20, 15, 20, 16) };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiPalette.Card,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Command preview", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        title.Anchor = AnchorStyles.Left;
        var note = Ui.MonoLabel("SECRETS OMITTED", 7f, semibold: true, color: UiPalette.Muted, backColor: UiPalette.Card);
        note.Anchor = AnchorStyles.Right;
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(note, 1, 0);

        _previewBox = MakeReadOnlyCodeBox();
        var frame = MakeCodeFrame(_previewBox);
        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(frame, 0, 1);
        _previewCard.Controls.Add(grid);
        _dashCanvas.Controls.Add(_previewCard);
    }

    private void BuildEngineCard()
    {
        _engineCard = new CardPanel { FillColor = UiPalette.Card, Padding = new Padding(20, 16, 20, 12) };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiPalette.Card,
            Margin = new Padding(0, 0, 0, 4),
            Padding = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Engine", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        title.Anchor = AnchorStyles.Left;
        _enginePill = new PillBadge { BackColor = UiPalette.Card };
        _enginePill.SetBadge("READY", PillTone.Good);
        _enginePill.Anchor = AnchorStyles.Right;
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(_enginePill, 1, 0);

        _engineRows = new KeyValueList { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 2) };

        var watcherRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiPalette.Card,
            Margin = new Padding(0, 4, 0, 0),
            Padding = new Padding(0)
        };
        watcherRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        watcherRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _watcherSwitch = Ui.Switch("Watch folders in real time", UiPalette.Card);
        _watcherSwitch.Dock = DockStyle.Fill;
        _watcherSwitch.Margin = new Padding(0);
        _watcherSwitch.CheckedChanged += (_, _) =>
        {
            if (_suppressWatcherEvent) return;
            if (_watcherSwitch.Checked != _host.WatcherEnabled) _host.SetWatcherEnabled(_watcherSwitch.Checked);
        };
        _watcherStateLabel = Ui.MonoLabel("off", 7.2f, semibold: true, color: UiPalette.Muted, backColor: UiPalette.Card);
        _watcherStateLabel.Anchor = AnchorStyles.Right;
        _watcherStateLabel.Margin = new Padding(8, 0, 0, 0);
        watcherRow.Controls.Add(_watcherSwitch, 0, 0);
        watcherRow.Controls.Add(_watcherStateLabel, 1, 0);

        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(_engineRows, 0, 1);
        grid.Controls.Add(watcherRow, 0, 2);
        _engineCard.Controls.Add(grid);
        _dashCanvas.Controls.Add(_engineCard);
    }

    private void BuildRunCard()
    {
        _runCard = new CardPanel { FillColor = UiPalette.Card, Padding = new Padding(20, 15, 20, 14) };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiPalette.Card,
            Margin = new Padding(0, 0, 0, 4),
            Padding = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Run control", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        title.Anchor = AnchorStyles.Left;
        var badge = new PillBadge { BackColor = UiPalette.Card };
        badge.SetBadge("MANUAL", PillTone.Neutral);
        badge.Anchor = AnchorStyles.Right;
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(badge, 1, 0);

        var description = Ui.Label(
            "Start an incremental upload, rescan every folder, or pause new folder processes.",
            8.9f, color: UiPalette.Muted, backColor: UiPalette.Card);
        description.MaximumSize = new Size(Px(292), 0);
        description.Margin = new Padding(0, 0, 0, 8);
        description.Dock = DockStyle.Top;

        var runButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = UiPalette.Card,
            Margin = new Padding(0, 0, 0, 6), Padding = new Padding(0)
        };
        _runNowBtn = Ui.Button("Run now", ButtonKind.Primary, 88, 34);
        _runNowBtn.Margin = new Padding(0, 0, 8, 0);
        _runNowBtn.Click += (_, _) => _host.RequestRun(false, "manual");
        _runFullBtn = Ui.Button("Full rescan", ButtonKind.Secondary, 104, 34);
        _runFullBtn.Margin = new Padding(0);
        _runFullBtn.Click += (_, _) => _host.RequestRun(true, "manual-full");
        runButtons.Controls.Add(_runNowBtn);
        runButtons.Controls.Add(_runFullBtn);

        var actionButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = UiPalette.Card,
            Margin = new Padding(0), Padding = new Padding(0)
        };
        _pauseBtn = Ui.Button("Pause", ButtonKind.Secondary, 74, 30);
        _pauseBtn.Margin = new Padding(0, 0, 8, 0);
        _pauseBtn.Click += (_, _) => _host.TogglePause();
        _cancelBtn = Ui.Button("Cancel", ButtonKind.Ghost, 68, 30);
        _cancelBtn.Margin = new Padding(0);
        _cancelBtn.Click += (_, _) => _host.CancelRun();
        actionButtons.Controls.Add(_pauseBtn);
        actionButtons.Controls.Add(_cancelBtn);

        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(description, 0, 1);
        grid.Controls.Add(runButtons, 0, 2);
        grid.Controls.Add(actionButtons, 0, 3);
        _runCard.Controls.Add(grid);
        _dashCanvas.Controls.Add(_runCard);
    }

    private void BuildActivityPage()
    {
        _activityPage = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.Surface,
            AutoScroll = true,
            Visible = false
        };
        _activityCanvas = new Panel { BackColor = UiPalette.Surface, Location = new Point(0, 0) };
        _activityPage.Controls.Add(_activityCanvas);

        _activityTitle = new Label
        {
            AutoSize = true,
            Font = UiFonts.Display(20f, semibold: true),
            ForeColor = UiPalette.Ink,
            BackColor = UiPalette.Surface,
            UseMnemonic = false,
            Text = "Activity"
        };
        _activitySubtitle = new Label
        {
            AutoSize = true,
            Font = UiFonts.Text(9.6f),
            ForeColor = UiPalette.Muted,
            BackColor = UiPalette.Surface,
            UseMnemonic = false,
            Text = "Everything immich-go has reported this session, plus the exact command line."
        };
        _activityCanvas.Controls.Add(_activityTitle);
        _activityCanvas.Controls.Add(_activitySubtitle);

        _logCard = new CardPanel { FillColor = UiPalette.Card, Padding = new Padding(20, 16, 20, 16) };
        var logGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = UiPalette.Card,
            Margin = new Padding(0), Padding = new Padding(0)
        };
        logGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        logGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var logHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, BackColor = UiPalette.Card, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(0)
        };
        logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var logTitle = Ui.Label("Session log", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        logTitle.Anchor = AnchorStyles.Left;
        var clearBtn = Ui.Button("Clear", ButtonKind.Ghost, 62, 26);
        clearBtn.Font = UiFonts.Text(9f, semibold: true);
        clearBtn.Anchor = AnchorStyles.Right;
        clearBtn.Margin = new Padding(0);
        clearBtn.Click += (_, _) => ClearLog();
        logHeader.Controls.Add(logTitle, 0, 0);
        logHeader.Controls.Add(clearBtn, 1, 0);
        _logBox = MakeReadOnlyCodeBox();
        _logBox.WordWrap = true;
        _logBox.ScrollBars = ScrollBars.Vertical;
        var logFrame = MakeCodeFrame(_logBox);
        logGrid.Controls.Add(logHeader, 0, 0);
        logGrid.Controls.Add(logFrame, 0, 1);
        _logCard.Controls.Add(logGrid);
        _activityCanvas.Controls.Add(_logCard);

        _activityPreviewCard = new CardPanel { FillColor = UiPalette.Card, Padding = new Padding(20, 15, 20, 16) };
        var previewGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = UiPalette.Card,
            Margin = new Padding(0), Padding = new Padding(0)
        };
        previewGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        previewGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var previewHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, BackColor = UiPalette.Card, Margin = new Padding(0, 0, 0, 4), Padding = new Padding(0)
        };
        previewHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        previewHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var previewTitle = Ui.Label("Command preview", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        previewTitle.Anchor = AnchorStyles.Left;
        _copyPreviewBtn = Ui.Button("Copy", ButtonKind.Ghost, 62, 26);
        _copyPreviewBtn.Font = UiFonts.Text(9f, semibold: true);
        _copyPreviewBtn.Anchor = AnchorStyles.Right;
        _copyPreviewBtn.Margin = new Padding(0);
        _copyPreviewBtn.Click += (_, _) => CopyPreview();
        previewHeader.Controls.Add(previewTitle, 0, 0);
        previewHeader.Controls.Add(_copyPreviewBtn, 1, 0);
        var previewNote = Ui.Label("Secrets are injected from environment variables at launch and never appear here.", 8.5f, color: UiPalette.Muted, backColor: UiPalette.Card);
        previewNote.Margin = new Padding(0, 0, 0, 8);
        _activityPreviewBox = MakeReadOnlyCodeBox();
        var previewFrame = MakeCodeFrame(_activityPreviewBox);
        previewGrid.Controls.Add(previewHeader, 0, 0);
        previewGrid.Controls.Add(previewNote, 0, 1);
        previewGrid.Controls.Add(previewFrame, 0, 2);
        _activityPreviewCard.Controls.Add(previewGrid);
        _activityCanvas.Controls.Add(_activityPreviewCard);

        _activityActionsCard = new CardPanel { FillColor = UiPalette.Card, Padding = new Padding(20, 15, 20, 16) };
        var actionsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = UiPalette.Card,
            Margin = new Padding(0), Padding = new Padding(0)
        };
        actionsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) actionsGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        actionsGrid.RowStyles[1] = new RowStyle(SizeType.Percent, 100);
        var actionsTitle = Ui.Label("Logs & state", 11.6f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        actionsTitle.Margin = new Padding(0, 0, 0, 4);
        var actionsNote = Ui.Label("Open the folder of per-run logs or inspect state.json (per-folder last success and schedule markers).", 8.8f, color: UiPalette.Muted, backColor: UiPalette.Card);
        actionsNote.MaximumSize = new Size(280, 0);
        actionsNote.Margin = new Padding(0, 0, 0, 10);
        var actionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = UiPalette.Card,
            Margin = new Padding(0), Padding = new Padding(0)
        };
        var openLogs = Ui.Button("Open log folder", ButtonKind.Primary, 132, 34);
        openLogs.Margin = new Padding(0, 0, 8, 8);
        openLogs.Click += (_, _) => _host.OpenLogFolder();
        var openState = Ui.Button("Open state file", ButtonKind.Secondary, 128, 34);
        openState.Margin = new Padding(0, 0, 8, 8);
        openState.Click += (_, _) => _host.OpenStateFile();
        actionFlow.Controls.Add(openLogs);
        actionFlow.Controls.Add(openState);
        actionsGrid.Controls.Add(actionsTitle, 0, 0);
        actionsGrid.Controls.Add(actionsNote, 0, 1);
        actionsGrid.Controls.Add(actionFlow, 0, 2);
        _activityActionsCard.Controls.Add(actionsGrid);
        _activityCanvas.Controls.Add(_activityActionsCard);
    }

    private void BuildSettingsPage()
    {
        _settingsPage = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.Surface,
            Visible = false
        };
        _settingsHeader = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = UiPalette.Surface };
        _settingsTitle = new Label
        {
            AutoSize = true,
            Font = UiFonts.Display(19f, semibold: true),
            ForeColor = UiPalette.Ink,
            BackColor = UiPalette.Surface,
            UseMnemonic = false
        };
        _settingsSubtitle = new Label
        {
            AutoSize = true,
            Font = UiFonts.Text(9.4f),
            ForeColor = UiPalette.Muted,
            BackColor = UiPalette.Surface,
            UseMnemonic = false
        };
        _saveBtn = Ui.Button("Save changes", ButtonKind.Primary, 118, 36);
        _saveBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _saveBtn.Click += (_, _) => SaveSettings();
        _savedLabel = Ui.Label("Saved", 9f, semibold: true, color: UiPalette.Good, backColor: UiPalette.Surface);
        _savedLabel.Visible = false;
        _savedLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _settingsHeader.Controls.Add(_settingsTitle);
        _settingsHeader.Controls.Add(_settingsSubtitle);
        _settingsHeader.Controls.Add(_savedLabel);
        _settingsHeader.Controls.Add(_saveBtn);

        _settingsPage.Controls.Add(_settings);
        _settingsPage.Controls.Add(_settingsHeader);
        _settings.Dock = DockStyle.Fill;
    }

    private static TextBox MakeReadOnlyCodeBox() => new()
    {
        ReadOnly = true,
        Multiline = true,
        WordWrap = false,
        ScrollBars = ScrollBars.Both,
        BorderStyle = BorderStyle.None,
        BackColor = Color.FromArgb(238, 235, 227),
        ForeColor = UiPalette.InkSoft,
        Font = UiFonts.Mono(8.3f),
        Dock = DockStyle.Fill,
        Margin = new Padding(0)
    };

    private static FieldFrame MakeCodeFrame(Control inner)
    {
        var frame = new FieldFrame
        {
            FrameFill = Color.FromArgb(238, 235, 227),
            Padding = new Padding(12, 9, 12, 8),
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Radius = 10
        };
        inner.BackColor = frame.FrameFill;
        inner.Dock = DockStyle.Fill;
        frame.Controls.Add(inner);
        return frame;
    }

    // ── Layout ─────────────────────────────────────────────────

    private int Px(float logical) => (int)Math.Round(logical * _scale);

    private void LayoutTitleButtons()
    {
        if (_titleBar is null || _minButton is null) return;
        var y = Math.Max(0, (_titleBar.ClientSize.Height - _closeButton.Height) / 2);
        var x = _titleBar.ClientSize.Width - _closeButton.Width - Px(2);
        _closeButton.Location = new Point(x, y);
        x -= _maxButton.Width + Px(2);
        _maxButton.Location = new Point(x, y);
        x -= _minButton.Width + Px(2);
        _minButton.Location = new Point(x, y);
    }

    private void LayoutDashboard()
    {
        if (_dashboardPage is null || _dashCanvas is null || _dashTitle is null) return;
        var headerH = Px(64);
        var statsH = Px(104);
        var gap = Px(12);
        var colH = Px(540);
        var totalH = Px(2) + headerH + gap + statsH + Px(14) + colH + Px(16);

        var pageW = _dashboardPage.ClientSize.Width;
        var pageH = _dashboardPage.ClientSize.Height;
        var needScroll = totalH > pageH;
        var width = Math.Max(Px(520), pageW - (needScroll ? SystemInformation.VerticalScrollBarWidth : 0));
        _dashCanvas.SetBounds(0, 0, width, totalH);

        var top = Px(2);
        _dashTitle.Location = new Point(Px(2), top);
        _dashSubtitle.Location = new Point(Px(3), top + Px(41));
        _watcherPill.Location = new Point(Math.Max(Px(2), width - _watcherPill.Width - Px(4)), top + Px(5));

        var statsY = top + headerH;
        var statW = (width - gap * 2) / 3;
        _foldersCard.SetBounds(0, statsY, statW, statsH);
        _processesCard.SetBounds(statW + gap, statsY, statW, statsH);
        _nextScanCard.SetBounds((statW + gap) * 2, statsY, width - (statW + gap) * 2, statsH);

        var columnTop = statsY + statsH + Px(14);
        var leftW = (int)((width - gap) * 0.63f);
        var rightW = Math.Max(Px(200), width - gap - leftW);
        var rightX = leftW + gap;

        var activityH = Px(332);
        var previewH = colH - gap - activityH;
        _activityCard.SetBounds(0, columnTop, leftW, activityH);
        _previewCard.SetBounds(0, columnTop + activityH + gap, leftW, previewH);
        var engineH = Px(326);
        _engineCard.SetBounds(rightX, columnTop, rightW, engineH);
        _runCard.SetBounds(rightX, columnTop + engineH + gap, rightW, colH - gap - engineH);
    }

    private void LayoutActivity()
    {
        if (_activityPage is null || _activityCanvas is null || _activityTitle is null) return;
        var headerH = Px(62);
        var gap = Px(14);
        var pageH = _activityPage.ClientSize.Height;
        var bodyH = Math.Max(Px(390), pageH - headerH - Px(4));
        var totalH = headerH + bodyH + Px(4);
        var pageW = _activityPage.ClientSize.Width;
        var needScroll = totalH > _activityPage.ClientSize.Height;
        var width = Math.Max(Px(540), pageW - (needScroll ? SystemInformation.VerticalScrollBarWidth : 0));
        _activityCanvas.SetBounds(0, 0, width, totalH);

        _activityTitle.Location = new Point(Px(2), 0);
        _activitySubtitle.Location = new Point(Px(3), Px(41));

        var leftW = (int)((width - gap) * 0.62f);
        var rightW = Math.Max(Px(230), width - gap - leftW);
        var rightX = leftW + gap;
        _logCard.SetBounds(0, headerH, leftW, bodyH);

        var actionsH = Math.Min(Px(174), bodyH - gap - Px(150));
        var previewH = bodyH - gap - actionsH;
        _activityPreviewCard.SetBounds(rightX, headerH, rightW, previewH);
        _activityActionsCard.SetBounds(rightX, headerH + previewH + gap, rightW, actionsH);
    }

    private void LayoutSettingsHeader()
    {
        if (_settingsHeader is null || _settingsTitle is null) return;
        _settingsTitle.Location = new Point(Px(2), 0);
        _settingsSubtitle.Location = new Point(Px(3), Px(38));
        var y = Px(3);
        _saveBtn.Location = new Point(Math.Max(Px(2), _settingsHeader.ClientSize.Width - _saveBtn.Width - Px(4)), y);
        _savedLabel.Location = new Point(Math.Max(Px(2), _saveBtn.Left - _savedLabel.Width - Px(14)), y + Px(10));
    }

    // ── Navigation ────────────────────────────────────────────

    private static SettingsSection SectionForPage(PageKey key) => key switch
    {
        PageKey.Folders => SettingsSection.Folders,
        PageKey.Options => SettingsSection.Options,
        PageKey.Schedule => SettingsSection.Schedule,
        PageKey.Startup => SettingsSection.Startup,
        _ => SettingsSection.Server
    };

    private static PageKey PageForSection(SettingsSection section) => section switch
    {
        SettingsSection.Folders => PageKey.Folders,
        SettingsSection.Options => PageKey.Options,
        SettingsSection.Schedule => PageKey.Schedule,
        SettingsSection.Startup => PageKey.Startup,
        _ => PageKey.Server
    };

    private void ShowPage(PageKey key)
    {
        if (_suppressDetach) return;
        _currentPage = key;
        foreach (var (navKey, button) in _navButtons) button.Selected = navKey == key;

        var isDashboard = key == PageKey.Dashboard;
        var isActivity = key == PageKey.Activity;
        _dashboardPage.Visible = isDashboard;
        _activityPage.Visible = isActivity;
        _settingsPage.Visible = !isDashboard && !isActivity;

        if (isDashboard)
        {
            LayoutDashboard();
            UpdateDashboardStatic(_host.Config);
        }
        else if (isActivity)
        {
            LayoutActivity();
        }
        else
        {
            _lastSettingsSection = SectionForPage(key);
            _settings.SetSection(_lastSettingsSection);
            UpdateSettingsHeader();
        }

        UpdateStatus();
    }

    private void UpdateSettingsHeader()
    {
        if (_settingsTitle is null) return;
        (_settingsTitle.Text, _settingsSubtitle.Text) = _lastSettingsSection switch
        {
            SettingsSection.Folders => ("Source folders", "Choose what to back up and how much parallelism to use."),
            SettingsSection.Options => ("Upload options", "Curated immich-go flags, emitted from typed settings only."),
            SettingsSection.Schedule => ("Schedule & watcher", "Weekly incremental scans, monthly rescans, and real-time watching."),
            SettingsSection.Startup => ("Startup & logs", "Windows startup behavior and where run logs are stored."),
            _ => ("Connection", "Server URL, API keys, and the immich-go executable.")
        };
        _settingsHeader.Visible = true;
        _saveBtn.Visible = true;
        LayoutSettingsHeader();
    }

    // ── State rendering ────────────────────────────────────────

    private string ServerHost(string server)
    {
        if (string.IsNullOrWhiteSpace(server)) return "your server";
        return Uri.TryCreate(server.Contains("://") ? server : "http://" + server, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Authority)
            ? uri.Authority
            : server.Trim();
    }

    private void UpdateDashboardStatic(AppConfig cfg)
    {
        if (_dashTitle is null) return;

        var hour = DateTime.Now.Hour;
        var greeting = hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
        _dashTitle.Text = greeting;

        var folderWord = cfg.Folders.Count == 1 ? "folder" : "folders";
        _dashSubtitle.Text = cfg.Folders.Count == 0
            ? "Add a source folder in Folders to start backing up with immich-go."
            : $"Automated immich-go backups from {cfg.Folders.Count} {folderWord} to {ServerHost(cfg.Server)}.";

        var watcherNote = cfg.WatcherEnabled
            ? (_host.WatcherRunning ? $"Watching {_host.WatcherFolderCount} {(_host.WatcherFolderCount == 1 ? "folder" : "folders")} live." : "Watcher is on but has no existing folders.")
            : "Real-time watcher is off.";
        _foldersCard.SetData("SOURCE FOLDERS", cfg.Folders.Count.ToString(), folderWord, watcherNote);

        var processWord = cfg.MaxParallelProcesses == 1 ? "process" : "processes";
        _processesCard.SetData("PARALLEL PROCESSES", cfg.MaxParallelProcesses.ToString(), processWord,
            $"Tasks per process: {cfg.Concurrency}");

        if (cfg.WeeklyEnabled)
        {
            var next = Scheduler.NextWeeklyAfter(DateTime.Now, cfg.WeeklyDay, cfg.WeeklyHour, cfg.WeeklyMinute);
            var day = next.DayOfWeek.ToString().Substring(0, 3).ToUpperInvariant();
            var monthlyNote = cfg.MonthlyEnabled
                ? $"Monthly full rescan · day {cfg.MonthlyRescanDay} at {cfg.MonthlyRescanHour:00}:{cfg.MonthlyRescanMinute:00}"
                : "Monthly full rescan is off.";
            _nextScanCard.SetData("NEXT WEEKLY SCAN", $"{day} {next.Hour:00}:{next.Minute:00}", "", monthlyNote);
        }
        else if (cfg.MonthlyEnabled)
        {
            _nextScanCard.SetData("NEXT MONTHLY SCAN", $"{cfg.MonthlyRescanDay} · {cfg.MonthlyRescanHour:00}:{cfg.MonthlyRescanMinute:00}", "",
                "Weekly incremental scan is off.");
        }
        else
        {
            _nextScanCard.SetData("SCHEDULE", "OFF", "", "Only manual and watcher runs will upload.");
        }

        var immichGo = string.IsNullOrWhiteSpace(cfg.ImmichGoPath)
            ? System.IO.Path.GetFileName(cfg.DefaultImmichGoPath)
            : System.IO.Path.GetFileName(cfg.ImmichGoPath);
        if (string.IsNullOrWhiteSpace(immichGo)) immichGo = "immich-go";
        _engineRows.SetRows(new[]
        {
            ("Server", ServerHost(cfg.Server)),
            ("immich-go", immichGo),
            ("Tasks per process", cfg.Concurrency.ToString()),
            ("Parallel processes", cfg.MaxParallelProcesses.ToString())
        });

        _suppressWatcherEvent = true;
        _watcherSwitch.Checked = cfg.WatcherEnabled;
        _suppressWatcherEvent = false;

        LayoutDashboard();
    }

    private void UpdateStatus()
    {
        if (InvokeRequired) { BeginInvoke(new Action(UpdateStatus)); return; }
        if (_sideTitle is null) return;

        var running = _host.IsRunning;
        var paused = _host.IsPaused;
        var failed = _host.LastRunFailed;
        var trigger = _host.CurrentTrigger;
        var cfg = _host.Config;

        string sideTitle, sideMono, engineBadge;
        PillTone engineTone;
        Color dot;

        if (running && paused)
        {
            sideTitle = "Paused";
            sideMono = "IMMICH-GO · PAUSED";
            engineBadge = "PAUSED";
            engineTone = PillTone.Warn;
            dot = UiPalette.Warn;
        }
        else if (running)
        {
            sideTitle = "Uploading";
            sideMono = "IMMICH-GO · RUNNING";
            engineBadge = "RUNNING";
            engineTone = PillTone.Accent;
            dot = UiPalette.Accent;
        }
        else if (failed)
        {
            sideTitle = "Needs attention";
            sideMono = "IMMICH-GO · ERROR";
            engineBadge = "ATTENTION";
            engineTone = PillTone.Bad;
            dot = UiPalette.Bad;
        }
        else
        {
            sideTitle = "Ready";
            sideMono = "IMMICH-GO · IDLE";
            engineBadge = "READY";
            engineTone = PillTone.Good;
            dot = UiPalette.Good;
        }

        _sideTitle.Text = sideTitle;
        _sideDot.DotColor = dot;
        _sideMono.Text = sideMono;
        _sideSub.Text = running
            ? (string.IsNullOrWhiteSpace(trigger) ? "Upload run in progress." : $"Trigger: {trigger}")
            : cfg.WatcherEnabled
                ? (_host.WatcherRunning ? $"Watching {_host.WatcherFolderCount} folder(s) live." : "Watcher has no existing folders.")
                : "Watcher off. Run manually or from the tray.";

        _enginePill.SetBadge(engineBadge, engineTone);

        var watcherEnabled = cfg.WatcherEnabled;
        if (watcherEnabled && _host.WatcherRunning)
            _watcherPill.SetBadge("WATCHING", PillTone.Good);
        else if (watcherEnabled)
            _watcherPill.SetBadge("NO FOLDERS", PillTone.Warn);
        else
            _watcherPill.SetBadge("WATCHER OFF", PillTone.Neutral);

        _watcherStateLabel.Text = watcherEnabled
            ? (_host.WatcherRunning ? $"{_host.WatcherFolderCount} live" : "waiting")
            : "off";
        _suppressWatcherEvent = true;
        _watcherSwitch.Checked = watcherEnabled;
        _suppressWatcherEvent = false;

        _runNowBtn.Enabled = !running;
        _runFullBtn.Enabled = !running;
        _pauseBtn.Enabled = running;
        _pauseBtn.Text = paused ? "Resume" : "Pause";
        _cancelBtn.Enabled = running;
    }

    // ── Host wiring ────────────────────────────────────────────

    private void WireHost()
    {
        _host.LogReceived += OnLogReceived;
        _host.RunFinished += OnRunFinished;
        _host.StateChanged += OnStateChanged;
        FormClosing += OnFormClosing;
    }

    private void UnwireHost()
    {
        if (_suppressDetach) return;
        _suppressDetach = true;
        _host.LogReceived -= OnLogReceived;
        _host.RunFinished -= OnRunFinished;
        _host.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged()
    {
        if (InvokeRequired) { BeginInvoke(new Action(OnStateChanged)); return; }
        _settings.SyncWatcherEnabled(_host.Config.WatcherEnabled);
        UpdateStatus();
        if (_currentPage == PageKey.Dashboard) UpdateDashboardStatic(_host.Config);
    }

    private void OnLogReceived(string message)
    {
        AppendLog(message);
    }

    private void OnRunFinished(UploadOrchestrator.RunSummary summary)
    {
        if (InvokeRequired) { BeginInvoke(new Action<UploadOrchestrator.RunSummary>(OnRunFinished), summary); return; }
        var kind = summary.WasTargeted ? "partial" : summary.WasFullRescan ? "full" : "incremental";
        AppendLog($"[ui] Run finished — {summary.Trigger} ({kind}), {summary.SuccessCount} ok / {summary.FailCount} failed.");
        UpdateStatus();
    }

    private void SaveSettings()
    {
        var updated = _host.Config.Clone();
        _settings.ApplyTo(updated);

        if (!_settings.ValidateFolders())
        {
            var choice = MessageBox.Show(
                this,
                "Some source folders are missing or duplicated.\n\nSave anyway?",
                "Immich Uploader",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (choice != DialogResult.Yes) return;
        }

        _host.ApplySettings(updated);
        RefreshFromConfig();
        AppendLog("[ui] Settings saved.");
        _savedLabel.Visible = true;
        _savedLabel.Location = new Point(Math.Max(Px(2), _saveBtn.Left - _savedLabel.Width - Px(14)), _saveBtn.Top + Px(10));
        _savedTimer.Stop();
        _savedTimer.Start();
    }

    private void UpdateCommandPreview()
    {
        try
        {
            var text = _host.CommandPreview();
            if (_previewBox is not null) _previewBox.Text = text;
            if (_activityPreviewBox is not null) _activityPreviewBox.Text = text;
        }
        catch (Exception ex)
        {
            var text = "Could not build preview: " + ex.Message;
            if (_previewBox is not null) _previewBox.Text = text;
            if (_activityPreviewBox is not null) _activityPreviewBox.Text = text;
        }
    }

    private void CopyPreview()
    {
        try
        {
            Clipboard.SetText(_host.CommandPreview());
            _copyPreviewBtn.Text = "Copied";
            _copyTimer.Stop();
            _copyTimer.Start();
        }
        catch { }
    }

    private void ClearLog()
    {
        _entries.Clear();
        _lastLogLine = null;
        _logBox.Clear();
        _activityList.SetEntries(_entries);
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
    }

    private void OnDragMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    private void Reveal()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _host.NotifyHiddenToTray();
        }
    }

    // ── Window behavior ────────────────────────────────────────

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            var round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
        }
        catch { }
        LayoutTitleButtons();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        UpdateMaximizedBounds();
        LayoutTitleButtons();
        LayoutDashboard();
        LayoutActivity();
        LayoutSettingsHeader();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Normal) UpdateMaximizedBounds();
        LayoutTitleButtons();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (WindowState == FormWindowState.Normal) UpdateMaximizedBounds();
    }

    private void UpdateMaximizedBounds()
    {
        try { MaximizedBounds = Screen.FromControl(this).WorkingArea; } catch { }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal && m.Result == (IntPtr)HTCLIENT)
        {
            var x = unchecked((short)(long)m.LParam);
            var y = unchecked((short)((long)m.LParam >> 16));
            var pt = PointToClient(new Point(x, y));
            var edge = Px(7);
            var left = pt.X < edge;
            var right = pt.X >= ClientSize.Width - edge;
            var top = pt.Y < edge;
            var bottom = pt.Y >= ClientSize.Height - edge;
            if (top && left) m.Result = (IntPtr)HTTOPLEFT;
            else if (top && right) m.Result = (IntPtr)HTTOPRIGHT;
            else if (bottom && left) m.Result = (IntPtr)HTBOTTOMLEFT;
            else if (bottom && right) m.Result = (IntPtr)HTBOTTOMRIGHT;
            else if (left) m.Result = (IntPtr)HTLEFT;
            else if (right) m.Result = (IntPtr)HTRIGHT;
            else if (top) m.Result = (IntPtr)HTTOP;
            else if (bottom) m.Result = (IntPtr)HTBOTTOM;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnwireHost();
        _savedTimer.Stop();
        _savedTimer.Dispose();
        _copyTimer.Stop();
        _copyTimer.Dispose();
        _tips.Dispose();
        base.OnFormClosed(e);
    }
}

/// <summary>Sidebar brand row: embedded app artwork plus app name.</summary>
public sealed class BrandHeader : Control
{
    public BrandHeader()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = UiPalette.Surface;
        Cursor = Cursors.SizeAll;
        TabStop = false;
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(BackColor);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = DeviceDpi / 96f;
        var cy = Height / 2f;

        float textX = 20 * sf;
        var artwork = TrayIcons.BrandArtwork;
        if (artwork is not null)
        {
            var iconSize = 24 * sf;
            var iconRect = new RectangleF(12 * sf, (Height - iconSize) / 2f, iconSize, iconSize);
            g.DrawImage(artwork, iconRect);
            textX = 44 * sf;
        }

        var font = UiFonts.Display(10.2f, semibold: true);
        using (font)
        {
            using var brush = new SolidBrush(UiPalette.Ink);
            g.DrawString("Immich Uploader", font, brush, textX, cy - font.GetHeight(g) / 2f - 1 * sf, StringFormat.GenericTypographic);
        }
    }
}
