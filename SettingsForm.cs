using System.Drawing;
using System.Windows.Forms;

namespace ImmichUploader;

/// <summary>
/// Modal settings dialog. Hosts the shared <see cref="SettingsPanel"/> so the
/// dialog and <see cref="MainForm"/> always present identical controls.
/// </summary>
public sealed class SettingsForm : Form
{
    private readonly AppConfig _cfg;
    private readonly AppConfig _original;
    private readonly SettingsPanel _panel = new();
    private readonly Dictionary<SettingsSection, ThemedButton> _sectionButtons = new();
    private readonly float _scale;

    public SettingsForm(AppConfig cfg)
    {
        _cfg = cfg.Clone();
        _cfg.Normalize();
        _original = _cfg.Clone();

        _scale = UiDraw.SystemDpiScale();
        AutoScaleMode = AutoScaleMode.None;
        Icon = TrayIcons.App;
        Text = "Immich Uploader - Settings";
        Width = 900;
        Height = 780;
        MinimumSize = new Size(760, 540);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = false;
        BackColor = UiPalette.Surface;
        Font = UiFonts.Text(10f);

        var sectionRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 50,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = UiPalette.Surface,
            Padding = new Padding(12, 8, 12, 4),
            WrapContents = false
        };
        AddSectionButton(sectionRow, SettingsSection.Server, "Connection");
        AddSectionButton(sectionRow, SettingsSection.Folders, "Folders");
        AddSectionButton(sectionRow, SettingsSection.Options, "Options");
        AddSectionButton(sectionRow, SettingsSection.Schedule, "Schedule");
        AddSectionButton(sectionRow, SettingsSection.Startup, "Startup & logs");

        var host = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 4, 14, 8),
            BackColor = UiPalette.Surface
        };
        _panel.Dock = DockStyle.Fill;
        host.Controls.Add(_panel);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = UiPalette.Surface,
            Padding = new Padding(14, 10, 14, 10)
        };
        var cancel = Ui.Button("Cancel", ButtonKind.Secondary, 88, 34);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        var ok = Ui.Button("Save", ButtonKind.Primary, 88, 34);
        ok.Click += OnSave;
        footer.Controls.Add(cancel);
        footer.Controls.Add(ok);

        Controls.Add(host);
        Controls.Add(footer);
        Controls.Add(sectionRow);
        AcceptButton = ok;
        CancelButton = cancel;

        if (Math.Abs(_scale - 1f) > 0.01f)
        {
            SuspendLayout();
            Scale(new SizeF(_scale, _scale));
            ResumeLayout(true);
        }
        Size = new Size(Px(900), Px(780));
        MinimumSize = new Size(Px(760), Px(540));

        ShowSection(SettingsSection.Server);
        _panel.LoadFrom(_cfg);
    }

    public bool AutostartChanged { get; private set; }

    public AppConfig UpdatedConfig => _cfg;

    private int Px(float logical) => (int)Math.Round(logical * _scale);

    public void ShowSection(SettingsSection section)
    {
        _panel.SetSection(section);
        foreach (var (key, button) in _sectionButtons)
            button.Kind = key == section ? ButtonKind.Primary : ButtonKind.Ghost;
    }

    private void AddSectionButton(FlowLayoutPanel row, SettingsSection section, string text)
    {
        var button = Ui.Button(text, ButtonKind.Ghost, 108, 32);
        button.Margin = new Padding(0, 0, 4, 0);
        button.Click += (_, _) => ShowSection(section);
        _sectionButtons[section] = button;
        row.Controls.Add(button);
    }

    private void OnSave(object? sender, EventArgs e)
    {
        _panel.ApplyTo(_cfg);
        var autostartChanged = _cfg.LaunchOnWindowsStartup != _original.LaunchOnWindowsStartup;
        var minimizedChanged = _cfg.StartMinimizedToTray != _original.StartMinimizedToTray;
        if (autostartChanged || (_cfg.LaunchOnWindowsStartup && minimizedChanged))
        {
            try
            {
                AutoStart.Apply(_cfg.LaunchOnWindowsStartup, _cfg.StartMinimizedToTray);
                AutostartChanged = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not update Windows startup: {ex.Message}", "Immich Uploader",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
