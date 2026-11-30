using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AspectShift.Tray;

/// <summary>
/// Win+P style flyout (bottom-right, dark, rounded).
///  - Hotkey opens it with the current resolution highlighted.
///  - Pressing the hotkey again while holding the modifiers moves the highlight;
///    releasing the modifiers applies the highlighted resolution (like Win+P / Alt+Tab).
///  - Otherwise: Up/Down/Tab to move, Enter or click to apply, Esc or click-away to close.
/// </summary>
internal sealed class SwitcherPopup : Form
{
    private List<(int W, int H)> _modes = new();
    private (int W, int H) _current, _native;
    private int _sel, _hover = -1;
    private bool _cycled;
    private readonly System.Windows.Forms.Timer _modifierTimer = new() { Interval = 40 };

    public event Action<int, int>? ResolutionChosen;

    // Layout in 96-DPI units
    private const int W = 320, Pad = 12, HeaderH = 44, RowH = 60, RowGap = 4;

    private static readonly Color Bg = Color.FromArgb(32, 32, 32);
    private static readonly Color RowHover = Color.FromArgb(50, 50, 50);
    private static readonly Color RowSel = Color.FromArgb(61, 61, 61);
    private static readonly Color Accent = Color.FromArgb(76, 194, 255);
    private static readonly Color TextMain = Color.White;
    private static readonly Color TextSub = Color.FromArgb(170, 170, 170);

    public SwitcherPopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Bg;
        KeyPreview = true;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9f);
        _modifierTimer.Tick += (_, _) => { if (_cycled && !ModifiersDown()) Commit(); };
    }

    protected override bool ShowWithoutActivation => false;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW: no Alt+Tab entry
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // DWMWCP_ROUND (Windows 11 rounded corners; ignored on Win10)
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    /// <summary>Called on every hotkey press.</summary>
    public void ShowOrCycle(List<(int W, int H)> modes, (int W, int H) current, (int W, int H) native)
    {
        if (Visible)
        {
            _sel = (_sel + 1) % _modes.Count;
            _cycled = true;
            Invalidate();
            return;
        }

        if (modes.Count == 0) return;
        _modes = modes;
        _current = current;
        _native = native;
        _sel = Math.Max(0, _modes.IndexOf(current));
        _hover = -1;
        _cycled = false;

        int s(int v) => LogicalToDeviceUnits(v);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        var size = new Size(s(W), s(HeaderH + Pad + _modes.Count * (RowH + RowGap)));
        Bounds = new Rectangle(area.Right - size.Width - s(12), area.Bottom - size.Height - s(12), size.Width, size.Height);

        Show();
        Activate();
        SetForegroundWindow(Handle);
        _modifierTimer.Start();
    }

    private void Commit()
    {
        var choice = _modes[_sel];
        HidePopup();
        if (choice != _current) ResolutionChosen?.Invoke(choice.W, choice.H);
    }

    private void HidePopup()
    {
        _modifierTimer.Stop();
        Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Alt+F4 etc. should only hide; the form is reused for the app's lifetime.
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; HidePopup(); }
        base.OnFormClosing(e);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (Visible) HidePopup();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Down or Keys.Right or Keys.Tab:
                _sel = (_sel + 1) % _modes.Count; Invalidate(); break;
            case Keys.Up or Keys.Left:
                _sel = (_sel - 1 + _modes.Count) % _modes.Count; Invalidate(); break;
            case Keys.Enter or Keys.Space:
                Commit(); break;
            case Keys.Escape:
                HidePopup(); break;
        }
        e.Handled = true;
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData is Keys.Tab or Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {
            OnKeyDown(new KeyEventArgs(keyData));
            return true;
        }
        return base.ProcessDialogKey(keyData);
    }

    private int HitTest(Point p)
    {
        for (int i = 0; i < _modes.Count; i++)
            if (RowRect(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = HitTest(e.Location);
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int h = HitTest(e.Location);
        if (h >= 0) { _sel = h; Commit(); }
    }

    private Rectangle RowRect(int i)
    {
        int s(int v) => LogicalToDeviceUnits(v);
        return new Rectangle(s(Pad), s(HeaderH) + i * s(RowH + RowGap), Width - 2 * s(Pad), s(RowH));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        int s(int v) => LogicalToDeviceUnits(v);

        using var headerFont = new Font("Segoe UI Semibold", 11f);
        using var mainFont = new Font("Segoe UI Semibold", 12f);
        using var subFont = new Font("Segoe UI", 8.5f);
        using var subBrush = new SolidBrush(TextSub);
        using var mainBrush = new SolidBrush(TextMain);

        TextRenderer.DrawText(g, "Display resolution", headerFont, new Point(s(Pad + 4), s(14)), TextMain);

        for (int i = 0; i < _modes.Count; i++)
        {
            var (w, h) = _modes[i];
            var r = RowRect(i);
            bool selected = i == _sel, hovered = i == _hover;

            if (selected || hovered)
            {
                using var path = Rounded(r, s(6));
                using var fill = new SolidBrush(selected ? RowSel : RowHover);
                g.FillPath(fill, path);
                if (selected)
                {
                    using var pen = new Pen(Color.FromArgb(90, 90, 90), 1);
                    g.DrawPath(pen, path);
                }
            }

            // Accent pill on the currently active resolution
            if ((w, h) == _current)
            {
                using var accent = new SolidBrush(Accent);
                using var pill = Rounded(new Rectangle(r.X + s(4), r.Y + r.Height / 2 - s(9), s(3), s(18)), s(2));
                g.FillPath(accent, pill);
            }

            string sub = Ratio(w, h) + ((w, h) == _native ? "  ·  Native" : "") + ((w, h) == _current ? "  ·  Current" : "");
            TextRenderer.DrawText(g, $"{w} × {h}", mainFont, new Point(r.X + s(16), r.Y + s(9)), TextMain);
            TextRenderer.DrawText(g, sub, subFont, new Point(r.X + s(17), r.Y + s(35)), TextSub);
        }
    }

    private static string Ratio(int w, int h)
    {
        int a = w, b = h;
        while (b != 0) (a, b) = (b, a % b);
        return $"{w / a}:{h / a}";
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static bool ModifiersDown()
    {
        foreach (int vk in new[] { 0x5B, 0x5C, 0x10, 0x11, 0x12 }) // LWin, RWin, Shift, Ctrl, Alt
            if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
        return false;
    }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
