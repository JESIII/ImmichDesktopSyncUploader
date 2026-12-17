using System.Drawing;
using System.Windows.Forms;

namespace ImmichUploader;

public enum SettingsSection
{
    Server,
    Folders,
    Options,
    Schedule,
    Startup
}

/// <summary>
/// All settings controls live here, grouped into the five sections selected by
/// the main window's sidebar (or the SettingsForm host). Contains no nested
/// TabControl of its own.
/// </summary>
public sealed class SettingsPanel : UserControl
{
    private static readonly Color InputFill = Color.FromArgb(251, 249, 244);

    // Server
    private TextBox _serverBox = null!;
    private TextBox _apiKeyBox = null!;
    private CheckBox _showApiKeyCheck = null!;
    private TextBox _adminKeyBox = null!;
    private CheckBox _showAdminKeyCheck = null!;
    private TextBox _immichGoPathBox = null!;

    // Folders & concurrency
    private ListBox _foldersList = null!;
    private TextBox _newFolderBox = null!;
    private Label _folderValidationLabel = null!;
    private NumericUpDown _processesBox = null!;
    private NumericUpDown _concurrencyBox = null!;
    private NumericUpDown _daysBackBox = null!;

    // immich-go options: simple
    private ComboBox _folderAsAlbumCombo = null!;
    private TextBox _intoAlbumBox = null!;
    private ComboBox _manageBurstCombo = null!;
    private ComboBox _manageRawJpegCombo = null!;
    private ComboBox _manageHeicJpegCombo = null!;

    // immich-go options: advanced
    private CheckBox _recursiveCheck = null!;
    private CheckBox _dateFromNameCheck = null!;
    private CheckBox _ignoreSidecarCheck = null!;
    private CheckBox _epsonFastFotoCheck = null!;
    private CheckBox _folderAsTagsCheck = null!;
    private CheckBox _sessionTagCheck = null!;
    private CheckBox _apiTraceCheck = null!;
    private CheckBox _skipSslCheck = null!;
    private CheckBox _overwriteCheck = null!;
    private CheckBox _dryRunCheck = null!;
    private CheckBox _pauseJobsCheck = null!;
    private Label _pauseJobsHint = null!;
    private TextBox _deviceUuidBox = null!;
    private TextBox _timeZoneBox = null!;
    private TextBox _albumPathJoinerBox = null!;
    private ComboBox _onErrorsCombo = null!;
    private NumericUpDown _clientTimeoutBox = null!;
    private TextBox _includeExtBox = null!;
    private TextBox _excludeExtBox = null!;
    private ComboBox _includeTypeCombo = null!;
    private ComboBox _logLevelCombo = null!;
    private TextBox _banFilesBox = null!;
    private TextBox _tagsBox = null!;

    // Schedule & watcher
    private CheckBox _weeklyEnabledCheck = null!;
    private ComboBox _weeklyDayCombo = null!;
    private NumericUpDown _weeklyHourBox = null!;
    private NumericUpDown _weeklyMinuteBox = null!;
    private CheckBox _monthlyEnabledCheck = null!;
    private NumericUpDown _monthlyDayBox = null!;
    private NumericUpDown _monthlyHourBox = null!;
    private NumericUpDown _monthlyMinuteBox = null!;
    private CheckBox _watcherEnabledCheck = null!;
    private NumericUpDown _watcherDebounceBox = null!;

    // Startup & logs
    private CheckBox _autostartCheck = null!;
    private CheckBox _startMinimizedCheck = null!;
    private TextBox _logDirBox = null!;

    private readonly Dictionary<SettingsSection, Panel> _pages = new();

    public SettingsPanel()
    {
        InitializeComponent();
    }

    // ── Construction ───────────────────────────────────────────

    private void InitializeComponent()
    {
        Dock = DockStyle.Fill;
        BackColor = UiPalette.Surface;
        Font = UiFonts.Text(10f);
        DoubleBuffered = true;

        _pages[SettingsSection.Server] = BuildPage(BuildServerPage);
        _pages[SettingsSection.Folders] = BuildPage(BuildFoldersPage);
        _pages[SettingsSection.Options] = BuildPage(BuildOptionsPage);
        _pages[SettingsSection.Schedule] = BuildPage(BuildSchedulePage);
        _pages[SettingsSection.Startup] = BuildPage(BuildStartupPage);

        Controls.AddRange(_pages.Values.Cast<Control>().ToArray());
        SetSection(SettingsSection.Server);
    }

    public void SetSection(SettingsSection section)
    {
        foreach (var (key, page) in _pages)
        {
            page.Visible = key == section;
            if (key == section) page.AutoScrollPosition = Point.Empty;
        }
    }

    private Panel BuildPage(Action<TableLayoutPanel> build)
    {
        var page = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = UiPalette.Surface,
            Visible = false
        };
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 0,
            BackColor = UiPalette.Surface,
            Padding = new Padding(0, 0, 10, 12),
            Margin = new Padding(0)
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        build(stack);
        page.Controls.Add(stack);
        return page;
    }

    private static void AddCard(TableLayoutPanel stack, Control card)
    {
        card.Margin = new Padding(0, 0, 0, 12);
        card.Dock = DockStyle.Top;
        var row = stack.RowCount++;
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(card, 0, row);
    }

    private static CardPanel MakeCard(string title, string? subtitle, out TableLayoutPanel body)
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(22, 18, 22, 18),
            Margin = new Padding(0),
            FillColor = UiPalette.Card,
            BorderColor = UiPalette.Border
        };
        body = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 0,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var titleLabel = Ui.Label(title, 12f, semibold: true, color: UiPalette.Ink, backColor: UiPalette.Card);
        titleLabel.Margin = new Padding(0, 0, 0, subtitle is null ? 12 : 4);
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(titleLabel, 0, body.RowCount++);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subLabel = Ui.Label(subtitle, 9f, color: UiPalette.Muted, backColor: UiPalette.Card);
            subLabel.MaximumSize = new Size(760, 0);
            subLabel.Margin = new Padding(0, 0, 0, 14);
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.Controls.Add(subLabel, 0, body.RowCount++);
        }

        card.Controls.Add(body);
        return card;
    }

    private static void AddBodyRow(TableLayoutPanel body, Control control, int bottom = 10)
    {
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(0, 0, 0, bottom);
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(control, 0, body.RowCount++);
    }

    private static TableLayoutPanel FormTable()
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 0,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return table;
    }

    private static void AddFormRow(TableLayoutPanel table, string label, Control field, bool fill = true, int width = 0, string? hint = null, int bottom = 10)
    {
        var hasHint = !string.IsNullOrEmpty(hint);
        field.BackColor = UiPalette.Card;
        field.Margin = new Padding(0);

        Control cellControl;
        int fieldHeight;
        if (fill)
        {
            field.Dock = DockStyle.Fill;
            cellControl = field;
            fieldHeight = Math.Max(field.Height, 28);
        }
        else
        {
            var naturalHeight = field is FlowLayoutPanel || field.AutoSize
                ? Math.Max(field.PreferredSize.Height, 28)
                : Math.Max(field.Height, 28);
            fieldHeight = naturalHeight;
            var holder = new Panel
            {
                BackColor = UiPalette.Card,
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Height = fieldHeight
            };
            var w = width > 0 ? width : Math.Max(field.Width, 80);
            field.Dock = DockStyle.None;
            field.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            field.Size = new Size(w, field.Height > 0 ? field.Height : fieldHeight);
            field.Location = new Point(0, 0);
            holder.Controls.Add(field);
            cellControl = holder;
        }
        cellControl.Margin = new Padding(0, 0, 0, hasHint ? 4 : bottom);

        var labelControl = Ui.Label(label, 9.5f, color: UiPalette.InkSoft, backColor: UiPalette.Card);
        labelControl.Margin = new Padding(0, field is SwitchCheck ? 5 : 9, 16, hasHint ? 4 : bottom);
        labelControl.Anchor = AnchorStyles.Left | AnchorStyles.Top;

        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(labelControl, 0, row);
        table.Controls.Add(cellControl, 1, row);

        if (hasHint)
        {
            var hintLabel = Ui.Label(hint!, 8.5f, color: UiPalette.Muted, backColor: UiPalette.Card);
            hintLabel.MaximumSize = new Size(640, 0);
            hintLabel.Margin = new Padding(0, 0, 16, bottom);
            hintLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            var hintRow = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(hintLabel, 1, hintRow);
        }
    }

    private static TableLayoutPanel SwitchGrid(params CheckBox[] switches)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 0,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < switches.Length; i += 2)
        {
            int row = grid.RowCount;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowCount++;
            for (int col = 0; col < 2 && i + col < switches.Length; col++)
            {
                var sw = switches[i + col];
                sw.BackColor = UiPalette.Card;
                sw.Dock = DockStyle.Fill;
                sw.Margin = new Padding(0, 0, 10, 6);
                grid.Controls.Add(sw, col, row);
            }
        }
        return grid;
    }

    private void BuildServerPage(TableLayoutPanel stack)
    {
        _serverBox = MakeText();
        _apiKeyBox = MakeText(password: true);
        _showApiKeyCheck = Ui.Switch("Show", UiPalette.Card);
        _showApiKeyCheck.CheckedChanged += (_, _) => _apiKeyBox.UseSystemPasswordChar = !_showApiKeyCheck.Checked;
        _adminKeyBox = MakeText(password: true);
        _adminKeyBox.TextChanged += (_, _) => UpdatePauseAvailability();
        _showAdminKeyCheck = Ui.Switch("Show", UiPalette.Card);
        _showAdminKeyCheck.CheckedChanged += (_, _) => _adminKeyBox.UseSystemPasswordChar = !_showAdminKeyCheck.Checked;

        var connection = MakeCard("Connection", "Where immich-go uploads and how it signs in.", out var connBody);
        var connTable = FormTable();
        AddFormRow(connTable, "Server URL", Ui.WrapInput(_serverBox), fill: true, hint: "Full Immich URL including http/https and port.");
        AddFormRow(connTable, "API key", TrailingRow(Ui.WrapInput(_apiKeyBox), _showApiKeyCheck), fill: true);
        AddFormRow(connTable, "Admin API key", TrailingRow(Ui.WrapInput(_adminKeyBox), _showAdminKeyCheck), fill: true,
            hint: "Only needed to pause Immich background jobs. Keys are passed by environment variable and never written to logs.", bottom: 0);
        AddBodyRow(connBody, connTable, 0);
        AddCard(stack, connection);

        _immichGoPathBox = MakeText();
        var engine = MakeCard("immich-go", "The binary this app shells out to for every upload.", out var engineBody);
        var engineTable = FormTable();
        var browseGo = Ui.Button("Browse", ButtonKind.Secondary, 88, 38);
        browseGo.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "immich-go.exe|immich-go.exe|All files (*.*)|*.*" };
            if (ofd.ShowDialog() == DialogResult.OK) _immichGoPathBox.Text = ofd.FileName;
        };
        AddFormRow(engineTable, "Executable", TrailingRow(Ui.WrapInput(_immichGoPathBox), browseGo), fill: true,
            hint: "Leave blank to use immich-go.exe next to this app, or immich-go from PATH.", bottom: 0);
        AddBodyRow(engineBody, engineTable, 0);
        AddCard(stack, engine);
    }

    private void BuildFoldersPage(TableLayoutPanel stack)
    {
        var folders = MakeCard("Source folders", "Each folder is backed up independently with its own last-success timestamp.", out var foldersBody);

        _foldersList = new ListBox
        {
            Dock = DockStyle.Fill,
            SelectionMode = SelectionMode.MultiExtended,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = InputFill,
            ForeColor = UiPalette.Ink,
            Font = UiFonts.Text(10f),
            ItemHeight = 25
        };
        _foldersList.SelectedIndexChanged += (_, _) => ValidateFolders();
        var listFrame = new FieldFrame { Height = 188, Padding = new Padding(8, 8, 8, 8), Margin = new Padding(0) };
        _foldersList.Enter += (_, _) => listFrame.FocusedState = true;
        _foldersList.Leave += (_, _) => listFrame.FocusedState = false;
        listFrame.Controls.Add(_foldersList);
        AddBodyRow(foldersBody, listFrame, 10);

        _newFolderBox = MakeText("Add a folder path...");
        var browseFolder = Ui.Button("Browse", ButtonKind.Secondary, 88, 38);
        browseFolder.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() == DialogResult.OK) _newFolderBox.Text = fbd.SelectedPath;
        };
        var addBtn = Ui.Button("Add", ButtonKind.Primary, 76, 38);
        addBtn.Click += (_, _) => AddFolderFromBox();
        _newFolderBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { AddFolderFromBox(); e.SuppressKeyPress = true; }
        };
        var addRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3, RowCount = 1, BackColor = UiPalette.Card, Margin = new Padding(0)
        };
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var newFolderFrame = Ui.WrapInput(_newFolderBox);
        newFolderFrame.Dock = DockStyle.Fill;
        newFolderFrame.Margin = new Padding(0, 0, 8, 0);
        addRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        browseFolder.Margin = new Padding(0, 0, 8, 0);
        addBtn.Margin = new Padding(0);
        addRow.Controls.Add(newFolderFrame, 0, 0);
        addRow.Controls.Add(browseFolder, 1, 0);
        addRow.Controls.Add(addBtn, 2, 0);
        AddBodyRow(foldersBody, addRow, 10);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = UiPalette.Card, Margin = new Padding(0)
        };
        var removeBtn = Ui.Button("Remove selected", ButtonKind.Secondary, 132, 34);
        removeBtn.Margin = new Padding(0, 0, 8, 0);
        removeBtn.Click += (_, _) =>
        {
            var selected = _foldersList.SelectedItems.Cast<object>().ToList();
            foreach (var item in selected) _foldersList.Items.Remove(item);
            ValidateFolders();
        };
        var validateBtn = Ui.Button("Validate", ButtonKind.Ghost, 86, 34);
        validateBtn.Margin = new Padding(0);
        validateBtn.Click += (_, _) => ValidateFolders();
        actions.Controls.Add(removeBtn);
        actions.Controls.Add(validateBtn);
        AddBodyRow(foldersBody, actions, 6);

        _folderValidationLabel = new Label
        {
            AutoSize = true,
            Font = UiFonts.Text(9f),
            ForeColor = UiPalette.Muted,
            BackColor = UiPalette.Card,
            MaximumSize = new Size(700, 0),
            Margin = new Padding(0),
            UseMnemonic = false
        };
        AddBodyRow(foldersBody, _folderValidationLabel, 0);
        AddCard(stack, folders);

        _processesBox = MakeNumeric(1, 32, 3);
        _concurrencyBox = MakeNumeric(1, 20, 4);
        _daysBackBox = MakeNumeric(1, 3650, 7);
        var concurrency = MakeCard("Concurrency & history", "Two independent knobs: folder-level process parallelism and per-process tasks.", out var concurrencyBody);
        var concurrencyTable = FormTable();
        AddFormRow(concurrencyTable, "Parallel processes", Ui.WrapInput(_processesBox), fill: false, width: 132,
            hint: "How many immich-go processes may run at once (one per source folder).");
        AddFormRow(concurrencyTable, "Tasks per process", Ui.WrapInput(_concurrencyBox), fill: false, width: 132,
            hint: "Passed as --concurrent-tasks to each immich-go process (1–20).");
        AddFormRow(concurrencyTable, "Days back on first run", Ui.WrapInput(_daysBackBox), fill: false, width: 132,
            hint: "Only used for a folder that has no recorded successful run yet.", bottom: 0);
        AddBodyRow(concurrencyBody, concurrencyTable, 0);
        AddCard(stack, concurrency);
    }

    private void BuildOptionsPage(TableLayoutPanel stack)
    {
        var org = MakeCard("Organization", "Simple upload options. Left at their values, immich-go applies its own defaults where supported.", out var orgBody);
        var orgTable = FormTable();
        _folderAsAlbumCombo = MakeCombo(AppConfig.AlbumChoices, width: 250);
        _intoAlbumBox = MakeText("e.g. Family Archive");
        _manageBurstCombo = MakeCombo(AppConfig.BurstChoices, width: 250);
        _manageRawJpegCombo = MakeCombo(AppConfig.RawJpegChoices, width: 250);
        _manageHeicJpegCombo = MakeCombo(AppConfig.HeicJpegChoices, width: 250);
        AddFormRow(orgTable, "Album organization", Ui.WrapInput(_folderAsAlbumCombo), fill: false, width: 252);
        AddFormRow(orgTable, "Put all into album", Ui.WrapInput(_intoAlbumBox));
        AddFormRow(orgTable, "Burst photos", Ui.WrapInput(_manageBurstCombo), fill: false, width: 252);
        AddFormRow(orgTable, "RAW + JPEG pairs", Ui.WrapInput(_manageRawJpegCombo), fill: false, width: 252);
        AddFormRow(orgTable, "HEIC + JPEG pairs", Ui.WrapInput(_manageHeicJpegCombo), fill: false, width: 252, bottom: 0);
        AddBodyRow(orgBody, orgTable, 0);
        AddCard(stack, org);

        var behavior = MakeCard("Behavior & safety", "Advanced switches are emitted only when they differ from immich-go defaults.", out var behaviorBody);
        _recursiveCheck = Ui.Switch("Scan subdirectories (recursive)", UiPalette.Card);
        _dateFromNameCheck = Ui.Switch("Use date from filename", UiPalette.Card);
        _ignoreSidecarCheck = Ui.Switch("Ignore sidecar files", UiPalette.Card);
        _epsonFastFotoCheck = Ui.Switch("Manage Epson FastFoto", UiPalette.Card);
        _folderAsTagsCheck = Ui.Switch("Folder names as tags", UiPalette.Card);
        _sessionTagCheck = Ui.Switch("Session tag", UiPalette.Card);
        _apiTraceCheck = Ui.Switch("API trace", UiPalette.Card);
        _skipSslCheck = Ui.Switch("Skip SSL verification", UiPalette.Card);
        _overwriteCheck = Ui.Switch("Overwrite existing assets", UiPalette.Card);
        _dryRunCheck = Ui.Switch("Dry run (no upload)", UiPalette.Card);
        _pauseJobsCheck = Ui.Switch("Pause Immich jobs (needs admin key)", UiPalette.Card);
        _pauseJobsCheck.CheckedChanged += (_, _) => UpdatePauseAvailability();
        AddBodyRow(behaviorBody, SwitchGrid(
            _recursiveCheck, _dateFromNameCheck, _ignoreSidecarCheck, _epsonFastFotoCheck,
            _folderAsTagsCheck, _sessionTagCheck, _apiTraceCheck, _skipSslCheck,
            _overwriteCheck, _dryRunCheck, _pauseJobsCheck), 6);
        _pauseJobsHint = Ui.Label("", 8.5f, color: UiPalette.Muted, backColor: UiPalette.Card);
        AddBodyRow(behaviorBody, _pauseJobsHint, 0);
        AddCard(stack, behavior);

        var naming = MakeCard("Naming & time", "Advanced flag values for device identity, time zone, and error handling.", out var namingBody);
        var namingTable = FormTable();
        _deviceUuidBox = MakeText();
        _timeZoneBox = MakeText("UTC or America/New_York");
        _albumPathJoinerBox = MakeText(" / ");
        _onErrorsCombo = MakeCombo(new[] { "continue", "stop", "0", "1", "5", "10" }, editable: true, width: 180);
        _clientTimeoutBox = MakeNumeric(1, 1440, 60);
        AddFormRow(namingTable, "Device UUID", Ui.WrapInput(_deviceUuidBox));
        AddFormRow(namingTable, "Time zone", Ui.WrapInput(_timeZoneBox), hint: "Examples: UTC or America/New_York. Blank uses immich-go's default.");
        AddFormRow(namingTable, "Album path joiner", Ui.WrapInput(_albumPathJoinerBox), fill: false, width: 252);
        AddFormRow(namingTable, "On errors", Ui.WrapInput(_onErrorsCombo), fill: false, width: 200,
            hint: "continue, stop, or a maximum error count.");
        AddFormRow(namingTable, "Client timeout (minutes)", Ui.WrapInput(_clientTimeoutBox), fill: false, width: 132, bottom: 0);
        AddBodyRow(namingBody, namingTable, 0);
        AddCard(stack, naming);

        var filters = MakeCard("Filters & logging", "Extension filters, media type, skip patterns, and custom tags.", out var filtersBody);
        var filtersTable = FormTable();
        _includeExtBox = MakeText(".jpg,.heic,.mp4");
        _excludeExtBox = MakeText(".thm,.xmp");
        _includeTypeCombo = MakeCombo(AppConfig.IncludeTypeChoices, width: 180);
        _logLevelCombo = MakeCombo(new[] { "", "INFO", "DEBUG", "WARN", "ERROR" }, width: 180);
        _banFilesBox = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            PlaceholderText = "@eaDir/\n.DS_Store",
            Font = UiFonts.Text(10f),
            ForeColor = UiPalette.Ink,
            BackColor = InputFill,
            BorderStyle = BorderStyle.None,
            Margin = new Padding(0)
        };
        _tagsBox = MakeText("vacation, family/reunion");
        AddFormRow(filtersTable, "Include extensions", Ui.WrapInput(_includeExtBox));
        AddFormRow(filtersTable, "Exclude extensions", Ui.WrapInput(_excludeExtBox));
        AddFormRow(filtersTable, "Media type", Ui.WrapInput(_includeTypeCombo), fill: false, width: 200);
        AddFormRow(filtersTable, "Log level", Ui.WrapInput(_logLevelCombo), fill: false, width: 200, hint: "Blank leaves immich-go's default log level in place.");
        AddFormRow(filtersTable, "Skip file patterns", Ui.WrapInput(_banFilesBox, 84, 8, 11), fill: true, hint: "One pattern per line.");
        AddFormRow(filtersTable, "Custom tags", Ui.WrapInput(_tagsBox), hint: "Comma-separated; each becomes a --tag entry.", bottom: 0);
        AddBodyRow(filtersBody, filtersTable, 0);
        AddCard(stack, filters);
    }

    private void BuildSchedulePage(TableLayoutPanel stack)
    {
        var weekly = MakeCard("Weekly incremental scan", "Uploads changes since each folder's last successful run.", out var weeklyBody);
        var weeklyTable = FormTable();
        _weeklyEnabledCheck = Ui.Switch("Enabled", UiPalette.Card);
        _weeklyDayCombo = MakeCombo(Enum.GetNames(typeof(DayOfWeek)), width: 180);
        AddFormRow(weeklyTable, "Weekly scan", _weeklyEnabledCheck, fill: false,
            hint: null);
        AddFormRow(weeklyTable, "Day", Ui.WrapInput(_weeklyDayCombo), fill: false, width: 200);
        AddFormRow(weeklyTable, "Time", TimeRow(out _weeklyHourBox, out _weeklyMinuteBox, 3, 0), fill: false, width: 250, bottom: 0);
        AddBodyRow(weeklyBody, weeklyTable, 0);
        AddCard(stack, weekly);

        var monthly = MakeCard("Monthly full rescan", "Scans every folder from scratch, even unchanged files.", out var monthlyBody);
        var monthlyTable = FormTable();
        _monthlyEnabledCheck = Ui.Switch("Enabled (also auto-full after 30 days)", UiPalette.Card);
        _monthlyDayBox = MakeNumeric(1, 28, 1);
        AddFormRow(monthlyTable, "Monthly rescan", _monthlyEnabledCheck, fill: false);
        AddFormRow(monthlyTable, "Day (1–28)", Ui.WrapInput(_monthlyDayBox), fill: false, width: 132);
        AddFormRow(monthlyTable, "Time", TimeRow(out _monthlyHourBox, out _monthlyMinuteBox, 4, 0), fill: false, width: 250, bottom: 0);
        AddBodyRow(monthlyBody, monthlyTable, 0);
        AddCard(stack, monthly);

        var watcher = MakeCard("Real-time watcher", "Batches changes in a fixed window, then uploads only the affected folders.", out var watcherBody);
        var watcherTable = FormTable();
        _watcherEnabledCheck = Ui.Switch("Watch folders for new or changed media", UiPalette.Card);
        _watcherDebounceBox = MakeNumeric(1, 3600, 30);
        AddFormRow(watcherTable, "Real-time watcher", _watcherEnabledCheck, fill: false);
        AddFormRow(watcherTable, "Debounce (seconds)", Ui.WrapInput(_watcherDebounceBox), fill: false, width: 132, bottom: 0,
            hint: "Fixed window; later files do not reset the timer.");
        AddBodyRow(watcherBody, watcherTable, 0);
        AddCard(stack, watcher);
    }

    private void BuildStartupPage(TableLayoutPanel stack)
    {
        var startup = MakeCard("Windows startup", "Keep the tray helper ready after you sign in.", out var startupBody);
        var startupTable = FormTable();
        _autostartCheck = Ui.Switch("Launch Immich Uploader when Windows starts", UiPalette.Card);
        _startMinimizedCheck = Ui.Switch("Start minimized to the system tray", UiPalette.Card);
        AddFormRow(startupTable, "Autostart", _autostartCheck, fill: false);
        AddFormRow(startupTable, "Startup window", _startMinimizedCheck, fill: false,
            hint: "When enabled, the Windows startup launch stays in the tray. Launching the app yourself still opens this window.", bottom: 4);
        var repair = Ui.Label("The Windows startup entry is verified and repaired on every launch, so moving the app cannot silently break autostart.", 8.5f, color: UiPalette.Muted, backColor: UiPalette.Card);
        repair.MaximumSize = new Size(700, 0);
        repair.Margin = new Padding(0, 4, 0, 0);
        startupTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        startupTable.Controls.Add(repair, 1, startupTable.RowCount++);
        AddBodyRow(startupBody, startupTable, 0);
        AddCard(stack, startup);

        var logs = MakeCard("Logs", "Per-run logs include immich-go stdout and stderr.", out var logsBody);
        _logDirBox = MakeText();
        var browseLog = Ui.Button("Browse", ButtonKind.Secondary, 88, 38);
        browseLog.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() == DialogResult.OK) _logDirBox.Text = fbd.SelectedPath;
        };
        var logsTable = FormTable();
        AddFormRow(logsTable, "Log folder", TrailingRow(Ui.WrapInput(_logDirBox), browseLog), fill: true,
            hint: "Leave blank to keep Logs next to ImmichUploader.exe.", bottom: 0);
        AddBodyRow(logsBody, logsTable, 0);
        AddCard(stack, logs);
    }

    private static Control TrailingRow(Control main, Control trailing)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiPalette.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        main.Margin = new Padding(0, 0, 8, 0);
        main.Dock = DockStyle.Fill;
        trailing.BackColor = UiPalette.Card;
        trailing.Margin = new Padding(0, trailing is SwitchCheck ? 5 : 0, 0, 0);
        trailing.Dock = DockStyle.None;
        trailing.Anchor = AnchorStyles.Left;
        row.Controls.Add(main, 0, 0);
        row.Controls.Add(trailing, 1, 0);
        return row;
    }

    private static Control TimeRow(out NumericUpDown hour, out NumericUpDown minute, int hourValue, int minuteValue)
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiPalette.Card,
            Margin = new Padding(0)
        };
        hour = MakeNumeric(0, 23, hourValue);
        minute = MakeNumeric(0, 59, minuteValue);
        var hourFrame = Ui.WrapInput(hour);
        hourFrame.Width = 94;
        hourFrame.Margin = new Padding(0, 0, 0, 0);
        var colon = Ui.Label(":", 10f, color: UiPalette.Muted, backColor: UiPalette.Card);
        colon.Margin = new Padding(7, 6, 7, 0);
        var minuteFrame = Ui.WrapInput(minute);
        minuteFrame.Width = 94;
        minuteFrame.Margin = new Padding(0);
        panel.Controls.Add(hourFrame);
        panel.Controls.Add(colon);
        panel.Controls.Add(minuteFrame);
        return panel;
    }

    // ── Small control factories ────────────────────────────────

    private static TextBox MakeText(string? placeholder = null, bool password = false) => new()
    {
        Font = UiFonts.Text(10f),
        ForeColor = UiPalette.Ink,
        BackColor = InputFill,
        BorderStyle = BorderStyle.None,
        PlaceholderText = placeholder ?? "",
        UseSystemPasswordChar = password,
        Margin = new Padding(0)
    };

    private static ComboBox MakeCombo(IEnumerable<string> items, bool editable = false, int width = 210)
    {
        var combo = new ComboBox
        {
            Font = UiFonts.Text(10f),
            ForeColor = UiPalette.Ink,
            BackColor = InputFill,
            FlatStyle = FlatStyle.Flat,
            DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
            Width = width,
            Margin = new Padding(0)
        };
        combo.Items.AddRange(items.Cast<object>().ToArray());
        return combo;
    }

    private static NumericUpDown MakeNumeric(decimal minimum, decimal maximum, decimal value, int width = 110) => new()
    {
        Minimum = minimum,
        Maximum = maximum,
        Value = Math.Clamp(value, minimum, maximum),
        Font = UiFonts.Text(10f),
        ForeColor = UiPalette.Ink,
        BackColor = InputFill,
        BorderStyle = BorderStyle.FixedSingle,
        Width = width,
        TextAlign = HorizontalAlignment.Left,
        Margin = new Padding(0)
    };

    private void AddFolderFromBox()
    {
        var path = _newFolderBox.Text?.Trim();
        if (string.IsNullOrEmpty(path)) return;
        if (!_foldersList.Items.Cast<string>().Any(f => f.Equals(path, StringComparison.OrdinalIgnoreCase)))
            _foldersList.Items.Add(path);
        _newFolderBox.Clear();
        ValidateFolders();
    }

    // ── Load / Apply ───────────────────────────────────────────

    public void LoadFrom(AppConfig cfg)
    {
        _serverBox.Text = cfg.Server;
        _apiKeyBox.Text = cfg.ApiKey;
        _adminKeyBox.Text = cfg.AdminApiKey;
        _immichGoPathBox.Text = cfg.ImmichGoPath;

        _foldersList.Items.Clear();
        _foldersList.Items.AddRange(cfg.Folders.ToArray());
        _processesBox.Value = Math.Clamp(cfg.MaxParallelProcesses, 1, 32);
        _concurrencyBox.Value = Math.Clamp(cfg.Concurrency, 1, 20);
        _daysBackBox.Value = Math.Clamp(cfg.DaysBack, 1, 3650);

        _folderAsAlbumCombo.SelectedItem = cfg.FolderAsAlbum;
        _intoAlbumBox.Text = cfg.IntoAlbum;
        _manageBurstCombo.SelectedItem = cfg.ManageBurst;
        _manageRawJpegCombo.SelectedItem = cfg.ManageRawJpeg;
        _manageHeicJpegCombo.SelectedItem = cfg.ManageHeicJpeg;

        _recursiveCheck.Checked = cfg.Recursive;
        _dateFromNameCheck.Checked = cfg.DateFromName;
        _ignoreSidecarCheck.Checked = cfg.IgnoreSidecarFiles;
        _epsonFastFotoCheck.Checked = cfg.ManageEpsonFastFoto;
        _folderAsTagsCheck.Checked = cfg.FolderAsTags;
        _sessionTagCheck.Checked = cfg.SessionTag;
        _apiTraceCheck.Checked = cfg.ApiTrace;
        _skipSslCheck.Checked = cfg.SkipSslVerify;
        _overwriteCheck.Checked = cfg.Overwrite;
        _dryRunCheck.Checked = cfg.DryRun;
        _pauseJobsCheck.Checked = cfg.PauseImmichJobs;
        _deviceUuidBox.Text = cfg.DeviceUuid;
        _timeZoneBox.Text = cfg.TimeZone;
        _albumPathJoinerBox.Text = cfg.AlbumPathJoiner;
        _onErrorsCombo.Text = cfg.OnErrors;
        _clientTimeoutBox.Value = Math.Clamp(cfg.ClientTimeoutMinutes, 1, 1440);
        _includeExtBox.Text = cfg.IncludeExtensions;
        _excludeExtBox.Text = cfg.ExcludeExtensions;
        _includeTypeCombo.SelectedItem = cfg.IncludeType;
        _logLevelCombo.SelectedItem = cfg.LogLevel;
        _banFilesBox.Text = cfg.BanFiles;
        _tagsBox.Text = cfg.Tags;

        _weeklyEnabledCheck.Checked = cfg.WeeklyEnabled;
        _weeklyDayCombo.SelectedItem = cfg.WeeklyDay.ToString();
        _weeklyHourBox.Value = Math.Clamp(cfg.WeeklyHour, 0, 23);
        _weeklyMinuteBox.Value = Math.Clamp(cfg.WeeklyMinute, 0, 59);
        _monthlyEnabledCheck.Checked = cfg.MonthlyEnabled;
        _monthlyDayBox.Value = Math.Clamp(cfg.MonthlyRescanDay, 1, 28);
        _monthlyHourBox.Value = Math.Clamp(cfg.MonthlyRescanHour, 0, 23);
        _monthlyMinuteBox.Value = Math.Clamp(cfg.MonthlyRescanMinute, 0, 59);
        _watcherEnabledCheck.Checked = cfg.WatcherEnabled;
        _watcherDebounceBox.Value = Math.Clamp(cfg.WatcherDebounceSeconds, 1, 3600);

        _autostartCheck.Checked = cfg.LaunchOnWindowsStartup;
        _startMinimizedCheck.Checked = cfg.StartMinimizedToTray;
        _logDirBox.Text = cfg.LogDir;

        UpdatePauseAvailability();
        ValidateFolders();
    }

    /// <summary>Copy the control values into <paramref name="cfg"/> and normalize.</summary>
    public void ApplyTo(AppConfig cfg)
    {
        cfg.Server = _serverBox.Text.Trim();
        cfg.ApiKey = _apiKeyBox.Text.Trim();
        cfg.AdminApiKey = _adminKeyBox.Text.Trim();
        cfg.ImmichGoPath = _immichGoPathBox.Text.Trim();
        cfg.Folders = _foldersList.Items.Cast<string>().ToList();
        cfg.MaxParallelProcesses = (int)_processesBox.Value;
        cfg.Concurrency = (int)_concurrencyBox.Value;
        cfg.DaysBack = (int)_daysBackBox.Value;

        cfg.FolderAsAlbum = _folderAsAlbumCombo.SelectedItem as string ?? "NONE";
        cfg.IntoAlbum = _intoAlbumBox.Text.Trim();
        cfg.ManageBurst = _manageBurstCombo.SelectedItem as string ?? "Stack";
        cfg.ManageRawJpeg = _manageRawJpegCombo.SelectedItem as string ?? "StackCoverRaw";
        cfg.ManageHeicJpeg = _manageHeicJpegCombo.SelectedItem as string ?? "NoStack";

        cfg.Recursive = _recursiveCheck.Checked;
        cfg.DateFromName = _dateFromNameCheck.Checked;
        cfg.IgnoreSidecarFiles = _ignoreSidecarCheck.Checked;
        cfg.ManageEpsonFastFoto = _epsonFastFotoCheck.Checked;
        cfg.FolderAsTags = _folderAsTagsCheck.Checked;
        cfg.SessionTag = _sessionTagCheck.Checked;
        cfg.ApiTrace = _apiTraceCheck.Checked;
        cfg.SkipSslVerify = _skipSslCheck.Checked;
        cfg.Overwrite = _overwriteCheck.Checked;
        cfg.DryRun = _dryRunCheck.Checked;
        cfg.PauseImmichJobs = _pauseJobsCheck.Checked && HasAdminKey;
        cfg.DeviceUuid = _deviceUuidBox.Text.Trim();
        cfg.TimeZone = _timeZoneBox.Text.Trim();
        cfg.AlbumPathJoiner = _albumPathJoinerBox.Text.Trim();
        cfg.OnErrors = AppConfig.NormalizeOnErrors(_onErrorsCombo.Text);
        cfg.ClientTimeoutMinutes = (int)_clientTimeoutBox.Value;
        cfg.IncludeExtensions = _includeExtBox.Text.Trim();
        cfg.ExcludeExtensions = _excludeExtBox.Text.Trim();
        cfg.IncludeType = _includeTypeCombo.SelectedItem as string ?? "all";
        cfg.LogLevel = _logLevelCombo.SelectedItem as string ?? "";
        cfg.BanFiles = _banFilesBox.Text.Trim();
        cfg.Tags = _tagsBox.Text.Trim();

        cfg.WeeklyEnabled = _weeklyEnabledCheck.Checked;
        if (_weeklyDayCombo.SelectedItem is string day && Enum.TryParse<DayOfWeek>(day, out var parsed)) cfg.WeeklyDay = parsed;
        cfg.WeeklyHour = (int)_weeklyHourBox.Value;
        cfg.WeeklyMinute = (int)_weeklyMinuteBox.Value;
        cfg.MonthlyEnabled = _monthlyEnabledCheck.Checked;
        cfg.MonthlyRescanDay = (int)_monthlyDayBox.Value;
        cfg.MonthlyRescanHour = (int)_monthlyHourBox.Value;
        cfg.MonthlyRescanMinute = (int)_monthlyMinuteBox.Value;
        cfg.WatcherEnabled = _watcherEnabledCheck.Checked;
        cfg.WatcherDebounceSeconds = (int)_watcherDebounceBox.Value;

        cfg.LaunchOnWindowsStartup = _autostartCheck.Checked;
        cfg.StartMinimizedToTray = _startMinimizedCheck.Checked;
        cfg.LogDir = _logDirBox.Text.Trim();

        cfg.Normalize();
    }

    /// <summary>Keep the watcher switch in sync when it is toggled outside settings.</summary>
    public void SyncWatcherEnabled(bool enabled)
    {
        if (_watcherEnabledCheck.Checked != enabled) _watcherEnabledCheck.Checked = enabled;
    }

    private bool HasAdminKey => !string.IsNullOrWhiteSpace(_adminKeyBox.Text);

    private void UpdatePauseAvailability()
    {
        var hasKey = HasAdminKey;
        _pauseJobsCheck.Enabled = hasKey;
        if (!hasKey)
        {
            _pauseJobsCheck.Checked = false;
            _pauseJobsHint.Text = "Requires an Admin API key on the Connection page.";
            _pauseJobsHint.ForeColor = UiPalette.Bad;
        }
        else
        {
            _pauseJobsHint.Text = "Uses the Admin API key to pause Immich background jobs during an upload.";
            _pauseJobsHint.ForeColor = UiPalette.Muted;
        }
    }

    /// <summary>Report folder existence problems without blocking the user.</summary>
    public bool ValidateFolders()
    {
        var folders = _foldersList.Items.Cast<string>().ToList();
        if (folders.Count == 0)
        {
            _folderValidationLabel.Text = "No source folders configured yet.";
            _folderValidationLabel.ForeColor = UiPalette.Bad;
            return false;
        }

        var missing = folders.Where(f => !Directory.Exists(f)).ToList();
        var duplicates = folders
            .GroupBy(f => f, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (missing.Count == 0 && duplicates.Count == 0)
        {
            _folderValidationLabel.Text = $"All {folders.Count} folder(s) exist.";
            _folderValidationLabel.ForeColor = UiPalette.Good;
            return true;
        }

        var parts = new List<string>();
        if (missing.Count > 0) parts.Add($"missing: {string.Join("; ", missing)}");
        if (duplicates.Count > 0) parts.Add($"duplicates: {string.Join("; ", duplicates)}");
        _folderValidationLabel.Text = string.Join(" | ", parts);
        _folderValidationLabel.ForeColor = UiPalette.Bad;
        return false;
    }
}
