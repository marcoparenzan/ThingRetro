using System.Runtime.InteropServices;

namespace ThingRetroEmu.WinForms;

/// <summary>
/// The frame of a computer's window, which has no menu bar: it starts without a title bar, in the middle of the screen, covering at
/// least half of it, with a 4:3 picture and with everything pure black see-through. The "Window" item of the context menu changes
/// these. Without a title bar the window is moved by dragging the picture (unless the PC mouse is plugged into the machine) or the
/// small handle in the top right corner; the handle also opens the menu, as do the Menu key and Shift+F10, which matter when the
/// picture is all black: transparent pixels do not take the mouse, clicks on them reach what is behind the window.
/// A form hosted inside another one (MDI child) is left as it is
/// </summary>
public sealed class WindowChrome : IMessageFilter
{
    const int WM_NCLBUTTONDOWN = 0xA1;
    const int WM_KEYDOWN = 0x100;
    const int WM_SYSKEYDOWN = 0x104;
    const int HTCAPTION = 2;

    const double TvAspect = 4.0 / 3;

    readonly Form form;
    readonly MonitorControl monitor;
    readonly Func<bool> mouseInUse;
    readonly Label handle = new()
    {
        Text = "\u2261", TextAlign = ContentAlignment.MiddleCenter, Size = new Size(28, 22),
        BackColor = Color.FromArgb(40, 40, 40), ForeColor = Color.Silver, Cursor = Cursors.Hand,
    };
    bool titleBar;
    bool transparentBlack = true;
    bool showHandle = true;

    /// <param name="mouseInUse">True while the machine reads the PC mouse: dragging the picture then does not move the window.</param>
    public WindowChrome(Form form, MonitorControl monitor, Func<bool>? mouseInUse = null)
    {
        this.form = form;
        this.monitor = monitor;
        this.mouseInUse = mouseInUse ?? (() => false);
        monitor.ScreenAspect = TvAspect;
        monitor.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || titleBar || Hosted || this.mouseInUse()) return;
            if (e.Clicks == 2) ToggleMaximized();
            else Drag();
        };

        // The handle: drag to move, click for the menu
        Point pressed = default;
        bool down = false;
        handle.MouseDown += (_, e) => (down, pressed) = (e.Button == MouseButtons.Left, e.Location);
        handle.MouseMove += (_, e) =>
        {
            if (!down || Math.Abs(e.X - pressed.X) + Math.Abs(e.Y - pressed.Y) < 4) return;
            down = false;
            Drag();
        };
        handle.MouseUp += (_, e) =>
        {
            if (down || e.Button == MouseButtons.Right) monitor.ContextMenuStrip?.Show(handle, e.Location);
            down = false;
        };
        monitor.Controls.Add(handle);
        monitor.Resize += (_, _) => PlaceHandle();

        Application.AddMessageFilter(this);
        form.FormClosed += (_, _) => Application.RemoveMessageFilter(this);
        form.Load += (_, _) =>
        {
            Apply();
            StartSize();
            PlaceHandle();
        };
    }

    bool IMessageFilter.PreFilterMessage(ref Message m)
    {
        if (m.Msg is not (WM_KEYDOWN or WM_SYSKEYDOWN) || Form.ActiveForm != form) return false;
        var key = (Keys)(int)m.WParam;
        if (key != Keys.Apps && !(key == Keys.F10 && Control.ModifierKeys == Keys.Shift)) return false;
        monitor.ContextMenuStrip?.Show(monitor, new Point(monitor.Width / 2, monitor.Height / 2));
        return true;
    }

    void PlaceHandle() => handle.Location = new Point(monitor.ClientSize.Width - handle.Width, 0);

    void Drag()
    {
        ReleaseCapture();
        SendMessage(form.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
    }

    /// <summary>True when the handle in the top right corner is shown.</summary>
    public bool ShowHandle
    {
        get => showHandle;
        set => handle.Visible = showHandle = value;
    }

    /// <summary>True when the window shows its title bar and borders (and so can be resized by dragging them).</summary>
    public bool TitleBar
    {
        get => titleBar;
        set
        {
            titleBar = value;
            Apply();
        }
    }

    /// <summary>True when the pure black pixels of the window are see-through.</summary>
    public bool TransparentBlack
    {
        get => transparentBlack;
        set
        {
            transparentBlack = value;
            Apply();
        }
    }

    /// <summary>True when the picture is shown 4:3, false with its own proportions.</summary>
    public bool FourByThree
    {
        get => monitor.ScreenAspect is not null;
        set
        {
            monitor.ScreenAspect = value ? TvAspect : null;
            FitWidth();
        }
    }

    // At least half of the screen (90% of its height, more on a very wide one), in the middle of it
    void StartSize()
    {
        if (Hosted || form.WindowState != FormWindowState.Normal) return;
        var area = Screen.FromControl(form).WorkingArea;
        double aspect = monitor.DisplayAspect;
        double half = Math.Sqrt(0.5 * area.Width * area.Height / aspect);
        double height = Math.Min(Math.Max(0.9 * area.Height, half), Math.Min(area.Height, area.Width / aspect));
        form.ClientSize = new Size((int)Math.Ceiling(height * aspect), (int)Math.Ceiling(height));
        form.Location = new Point(area.X + (area.Width - form.Width) / 2, area.Y + (area.Height - form.Height) / 2);
    }

    // The window as wide as the picture at its present height, so that there are no bars at the sides
    void FitWidth()
    {
        if (Hosted || form.WindowState != FormWindowState.Normal) return;
        form.ClientSize = new Size((int)Math.Round(monitor.Height * monitor.DisplayAspect), form.ClientSize.Height);
    }

    bool Hosted => !form.TopLevel || form.MdiParent is not null;

    void Apply()
    {
        if (Hosted) return;
        var size = form.ClientSize;
        form.FormBorderStyle = titleBar ? FormBorderStyle.Sizable : FormBorderStyle.None;
        form.TransparencyKey = transparentBlack ? Color.Black : Color.Empty;
        if (form.WindowState == FormWindowState.Normal) form.ClientSize = size;
    }

    void ToggleMaximized() =>
        form.WindowState = form.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;

    /// <summary>The "Window" menu: a new item for every menu it goes into.</summary>
    public ToolStripMenuItem CreateItem()
    {
        var menu = new ToolStripMenuItem("Window");
        var title = new ToolStripMenuItem("Title bar", null, (_, _) => TitleBar = !TitleBar);
        var transparent = new ToolStripMenuItem("Transparent black", null, (_, _) => TransparentBlack = !TransparentBlack);
        var aspect = new ToolStripMenuItem("4:3 picture", null, (_, _) => FourByThree = !FourByThree);
        var grip = new ToolStripMenuItem("Handle", null, (_, _) => ShowHandle = !ShowHandle);
        var maximize = new ToolStripMenuItem("Maximize", null, (_, _) => ToggleMaximized());
        var minimize = new ToolStripMenuItem("Minimize", null, (_, _) => form.WindowState = FormWindowState.Minimized);
        var close = new ToolStripMenuItem("Close", null, (_, _) => form.Close());
        menu.DropDownItems.AddRange([title, transparent, aspect, grip, new ToolStripSeparator(), maximize, minimize, close]);
        menu.DropDownOpening += (_, _) =>
        {
            title.Checked = titleBar;
            transparent.Checked = transparentBlack;
            aspect.Checked = FourByThree;
            grip.Checked = showHandle;
            maximize.Checked = form.WindowState == FormWindowState.Maximized;
            foreach (ToolStripItem item in menu.DropDownItems) item.Enabled = !Hosted;
        };
        return menu;
    }

    [DllImport("user32.dll")]
    static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
