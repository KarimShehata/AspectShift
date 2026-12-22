using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AspectShift.Tray;

/// <summary>
/// First-run and "Manage Resolutions..." dialog.
/// Shows the pinned native resolution as default and lets the user check/uncheck
/// any other supported resolutions on the target display.
/// </summary>
internal sealed class ResolutionSetupForm : Form
{
    private readonly bool _isFirstRun;
    private readonly List<(int W, int H, int MaxHz)> _candidates = new();
    private readonly CheckedListBox _list;
    private readonly Label _countLabel;
    private bool _saved;

    public event Action? ResolutionsSaved;

    private static readonly Color Bg = Color.FromArgb(32, 32, 32);
    private static readonly Color Surface = Color.FromArgb(38, 38, 38);
    private static readonly Color BannerBg = Color.FromArgb(45, 45, 48);
    private static readonly Color BorderColor = Color.FromArgb(70, 70, 70);
    private static readonly Color Accent = Color.FromArgb(76, 194, 255);
    private static readonly Color TextMain = Color.White;
    private static readonly Color TextSub = Color.FromArgb(180, 180, 180);

    public ResolutionSetupForm(string display, bool isFirstRun, Icon? icon = null)
    {
        _isFirstRun = isFirstRun;

        Text = isFirstRun ? "AspectShift - Initial Setup" : "AspectShift - Manage Resolutions";
        if (icon != null) Icon = icon;
        BackColor = Bg;
        ForeColor = TextMain;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(460, 500);
        MinimumSize = new Size(380, 360);
        MaximizeBox = false;
        MinimizeBox = false;

        var native = Display.GetNativeResolution(display);
        var supported = Display.GetDistinctSupportedResolutions(display);
        var nativeHz = supported.FirstOrDefault(m => (m.W, m.H) == native).MaxHz;
        var configured = Config.LoadResolutions().ToHashSet();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Bg
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var titleLabel = new Label
        {
            Text = isFirstRun ? "Welcome to AspectShift" : "Manage Resolutions",
            Font = new Font("Segoe UI Semibold", 13f),
            ForeColor = TextMain,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        var subtitleLabel = new Label
        {
            Text = isFirstRun
                ? "Select the resolutions you want to switch between. You can add or remove resolutions anytime from the system tray."
                : "Check the supported resolutions to include in your switcher.",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = TextSub,
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            Margin = new Padding(0, 0, 0, 12)
        };

        var bannerPanel = new Panel
        {
            BackColor = BannerBg,
            Padding = new Padding(12, 8, 12, 8),
            Dock = DockStyle.Fill,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10)
        };
        var bannerLabel = new Label
        {
            Text = $"\u2713  {native.W} \u00D7 {native.H}   ({Display.FormatAspectRatio(native.W, native.H)} \u00B7 {nativeHz} Hz)  \u2014  Native (default)",
            ForeColor = Accent,
            Font = new Font("Segoe UI Semibold", 9.5f),
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        bannerPanel.Controls.Add(bannerLabel);

        var borderPanel = new Panel
        {
            BackColor = BorderColor,
            Padding = new Padding(1),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12)
        };

        _list = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = Surface,
            ForeColor = TextMain,
            Font = new Font("Segoe UI", 10f)
        };

        foreach (var m in supported)
        {
            if ((m.W, m.H) == native) continue;
            _candidates.Add(m);
            string label = $"{m.W} \u00D7 {m.H}   ({Display.FormatAspectRatio(m.W, m.H)} \u00B7 {m.MaxHz} Hz)";
            _list.Items.Add(label, configured.Contains((m.W, m.H)));
        }

        _list.ItemCheck += (_, _) =>
        {
            if (IsHandleCreated) BeginInvoke(UpdateCount);
        };

        borderPanel.Controls.Add(_list);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _countLabel = new Label
        {
            ForeColor = TextSub,
            Font = new Font("Segoe UI", 9f),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 8, 0)
        };

        var cancelBtn = CreateButton(isFirstRun ? "Skip" : "Cancel", Color.FromArgb(55, 55, 58), TextMain);
        cancelBtn.Margin = new Padding(0, 0, 8, 0);
        cancelBtn.Click += (_, _) => Close();

        var saveBtn = CreateButton("Save", Color.FromArgb(0, 120, 212), Color.White);
        saveBtn.Click += (_, _) => SaveAndClose();

        footer.Controls.Add(_countLabel, 0, 0);
        footer.Controls.Add(cancelBtn, 1, 0);
        footer.Controls.Add(saveBtn, 2, 0);

        root.Controls.Add(titleLabel, 0, 0);
        root.Controls.Add(subtitleLabel, 0, 1);
        root.Controls.Add(bannerPanel, 0, 2);
        root.Controls.Add(borderPanel, 0, 3);
        root.Controls.Add(footer, 0, 4);

        Controls.Add(root);
        AcceptButton = saveBtn;
        CancelButton = cancelBtn;

        UpdateCount();
    }

    private static Button CreateButton(string text, Color back, Color fore)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = back,
            ForeColor = fore,
            FlatStyle = FlatStyle.Flat,
            AutoSize = true,
            MinimumSize = new Size(84, 32),
            Padding = new Padding(12, 4, 12, 4),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private void UpdateCount()
    {
        int count = _list.CheckedIndices.Count;
        _countLabel.Text = count == 0
            ? "Native resolution only"
            : $"{count} extra resolution{(count == 1 ? "" : "s")} selected (+ native)";
    }

    private void SaveAndClose()
    {
        var selected = _list.CheckedIndices
            .Cast<int>()
            .Select(i => (_candidates[i].W, _candidates[i].H));

        Config.SaveResolutions(selected);
        _saved = true;
        ResolutionsSaved?.Invoke();
        Close();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_isFirstRun && !_saved && !Config.Exists)
        {
            Config.SaveResolutions(Array.Empty<(int, int)>());
            ResolutionsSaved?.Invoke();
        }
        base.OnFormClosed(e);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
