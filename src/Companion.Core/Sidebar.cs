using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Companion;

// Sidebar mode: the popup docks to the left or right edge of the screen as a Windows appbar.
// "Always visible" reserves screen space like the taskbar. "Auto-hide" claims the screen edge as
// that monitor's auto-hide appbar and shows the sidebar when the mouse rests on the edge; if
// another auto-hide bar already owns the edge, it stays always visible. Drag the inner edge to
// change the width.
public sealed partial class PopupForm
{
    const int ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABM_ACTIVATE = 6, ABM_WINDOWPOSCHANGED = 9, ABM_SETAUTOHIDEBAREX = 0x0C;
    static readonly int AppBarMessage = RegisterWindowMessage("CompanionAppBar");

    readonly System.Windows.Forms.Timer hover = new() { Interval = 100 };
    string dock = ""; // "", "left" or "right"
    bool autoHide, registered, collapsed;
    int dockWidth = 420; // in 96-DPI pixels
    DateTime? pendingSince;

    public string DockSide => dock;
    public bool DockAutoHide => autoHide;
    bool Docked => dock != "";
    RegistryKey Settings => Registry.CurrentUser.CreateSubKey($@"Software\{app.Id}");

    void LoadDock()
    {
        hover.Tick += (_, _) => OnHover();
        using var key = Settings;
        if (key.GetValue("DockWidth") is int width) dockWidth = width;
        autoHide = key.GetValue("DockAutoHide") is 1;
        if (key.GetValue("Dock") is string side and ("left" or "right")) SetDock(side, autoHide);
    }

    void SaveDock()
    {
        using var key = Settings;
        key.SetValue("Dock", dock);
        key.SetValue("DockAutoHide", autoHide ? 1 : 0);
        key.SetValue("DockWidth", dockWidth);
    }

    // side: "left", "right", or "" to turn back into the popup.
    public void SetDock(string side, bool autoHide)
    {
        Unregister();
        hover.Stop();
        (dock, this.autoHide) = (side, autoHide);
        var corner = Docked ? 1 : 2; // DWMWCP_DONOTROUND : DWMWCP_ROUND
        DwmSetWindowAttribute(Handle, 33, ref corner, sizeof(int));
        TopMost = true;
        if (!Docked)
        {
            Padding = Padding.Empty;
            Cursor = Cursors.Default;
            BackColor = Color.FromArgb(0x1F, 0x1F, 0x1F);
            SetCollapsed(false);
            SaveDock();
            Post(new { type = "dock", side, autoHide });
            ShowPopup();
            return;
        }

        Cloak(true);
        restoring = true;
        if (!Visible) Show();
        WindowState = FormWindowState.Normal;
        restoring = false;
        Location = Screen.FromPoint(Cursor.Position).WorkingArea.Location; // dock on the screen in use
        AppBar(ABM_NEW); // even when auto-hiding, so full-screen apps can cover us
        registered = true;
        if (autoHide && AppBar(ABM_SETAUTOHIDEBAREX, 1) == 0) this.autoHide = false; // edge taken: stay visible
        // The strip of the form not covered by the WebView is the resize grip.
        var grip = (int)(4 * DeviceDpi / 96.0);
        Padding = side == "left" ? new Padding(0, 0, grip, 0) : new Padding(grip, 0, 0, 0);
        Cursor = Cursors.SizeWE;
        var light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is 1;
        BackColor = light ? Color.FromArgb(0xD1, 0xD1, 0xD1) : Color.FromArgb(0x3F, 0x3F, 0x3F);
        Reposition();
        SetCollapsed(false);
        if (this.autoHide) hover.Start();
        SaveDock();
        Post(new { type = "dock", side, autoHide = this.autoHide });
    }

    // Fills the screen edge from top to bottom, next to the taskbar and any other appbars.
    void Reposition()
    {
        var screen = Screen.FromHandle(Handle);
        var w = (int)(dockWidth * DeviceDpi / 96.0);
        var d = Bar();
        d.rc = new RECT { L = screen.Bounds.Left, T = screen.WorkingArea.Top, R = screen.Bounds.Right, B = screen.WorkingArea.Bottom };
        if (!autoHide) SHAppBarMessage(ABM_QUERYPOS, ref d);
        if (dock == "left") d.rc.R = d.rc.L + w; else d.rc.L = d.rc.R - w;
        if (!autoHide) SHAppBarMessage(ABM_SETPOS, ref d);
        Bounds = Rectangle.FromLTRB(d.rc.L, d.rc.T, d.rc.R, d.rc.B);
    }

    // Auto-hide: show once the mouse rests on the screen edge; hide once it has left and we're not in use.
    void OnHover()
    {
        var c = Cursor.Position;
        var edge = Screen.FromHandle(Handle).Bounds;
        var toggle = collapsed
            ? c.Y >= Top && c.Y < Bottom && (dock == "left" ? c.X <= edge.Left : c.X >= edge.Right - 1)
            : !Bounds.Contains(c) && ActiveForm != this;
        if (!toggle) pendingSince = null;
        else if ((pendingSince ??= DateTime.UtcNow) < DateTime.UtcNow.AddMilliseconds(-SystemInformation.MouseHoverTime))
        {
            SetCollapsed(!collapsed);
            pendingSince = null;
        }
    }

    void SetCollapsed(bool on)
    {
        collapsed = on;
        Cloak(on);
    }

    // Appbar notifications and grip dragging. Returns true when the message is handled.
    bool DockWndProc(ref Message m)
    {
        if (!registered) return false;
        if (m.Msg == AppBarMessage)
        {
            if (m.WParam == 1) Reposition();                 // ABN_POSCHANGED
            else if (m.WParam == 2) TopMost = m.LParam == 0; // ABN_FULLSCREENAPP
            return true;
        }
        if (m.Msg == 0x0006) AppBar(ABM_ACTIVATE);           // WM_ACTIVATE
        if (m.Msg == 0x0047) AppBar(ABM_WINDOWPOSCHANGED);   // WM_WINDOWPOSCHANGED
        if (m.Msg == 0x0201) { Capture = true; return true; } // WM_LBUTTONDOWN on the grip
        if (Capture && m.Msg == 0x0200)                      // WM_MOUSEMOVE
        {
            var scale = DeviceDpi / 96.0;
            var w = Math.Clamp(dock == "left" ? Cursor.Position.X - Left : Right - Cursor.Position.X, (int)(320 * scale), (int)(800 * scale));
            Bounds = dock == "left" ? new Rectangle(Left, Top, w, Height) : new Rectangle(Right - w, Top, w, Height);
        }
        if (Capture && m.Msg == 0x0202)                      // WM_LBUTTONUP
        {
            Capture = false;
            dockWidth = (int)(Width * 96.0 / DeviceDpi);
            SaveDock();
            Reposition();
        }
        return false;
    }

    // rc selects the monitor for ABM_SETAUTOHIDEBAREX.
    nint AppBar(int message, nint lParam = 0)
    {
        var d = Bar();
        var b = Screen.FromHandle(Handle).Bounds;
        d.rc = new RECT { L = b.Left, T = b.Top, R = b.Right, B = b.Bottom };
        d.lParam = lParam;
        return SHAppBarMessage(message, ref d);
    }

    // ABM_REMOVE doesn't release an auto-hide edge, so give that up first.
    void Unregister()
    {
        if (!registered) return;
        if (autoHide) AppBar(ABM_SETAUTOHIDEBAREX, 0);
        AppBar(ABM_REMOVE);
        registered = false;
    }

    APPBARDATA Bar() => new()
    {
        cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = Handle, uCallbackMessage = AppBarMessage, uEdge = dock == "left" ? 0 : 2, // ABE_LEFT : ABE_RIGHT
    };

    // Give the screen edge back however the window goes away.
    protected override void OnHandleDestroyed(EventArgs e)
    {
        Unregister();
        base.OnHandleDestroyed(e);
    }

    struct RECT { public int L, T, R, B; }
    struct APPBARDATA { public int cbSize; public nint hWnd; public int uCallbackMessage, uEdge; public RECT rc; public nint lParam; }
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(int message, ref APPBARDATA data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
}
