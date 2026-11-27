// Console Snip - a small scissors button docked to the right edge of your terminal window.
// Click -> drag a region -> PNG is saved to Downloads -> the file path is on the clipboard.
// Build: build.ps1   License: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Native
{
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("shell32.dll")] public static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

    public static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(256);
        GetClassName(h, sb, 256);
        return sb.ToString();
    }

    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);

    // Visible frame (without the invisible resize borders), falls back to GetWindowRect.
    public static Rectangle FrameOf(IntPtr h)
    {
        RECT r;
        if (DwmGetWindowAttribute(h, 9 /*EXTENDED_FRAME_BOUNDS*/, out r, Marshal.SizeOf(typeof(RECT))) != 0 || r.R <= r.L)
            GetWindowRect(h, out r);
        return Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
    }

    public static string Downloads()
    {
        try
        {
            IntPtr p;
            if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0)
            {
                string s = Marshal.PtrToStringUni(p);
                Marshal.FreeCoTaskMem(p);
                return s;
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }
}

class SnipButton : Form
{
    static readonly string[] TerminalClasses = { "CASCADIA_HOSTING_WINDOW_CLASS", "ConsoleWindowClass", "mintty" };

    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly ToolTip tip = new ToolTip();
    IntPtr terminal = IntPtr.Zero;
    bool hover, busy;
    Color flash = Color.Empty;

    public SnipButton()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(32, 32, 36);
        Cursor = Cursors.Hand;
        Size = new Size(34, 46);
        Location = new Point(-32000, -32000);
        tip.SetToolTip(this, "Snip a region (saved to Downloads, path copied to clipboard)");

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Downloads", null, (s, e) => System.Diagnostics.Process.Start("explorer.exe", "\"" + Native.Downloads() + "\""));
        menu.Items.Add("Quit Snip", null, (s, e) => Application.Exit());
        ContextMenuStrip = menu;

        timer.Interval = 150;
        timer.Tick += (s, e) => Follow();
        timer.Start();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x00000080 /*TOOLWINDOW*/ | 0x00000008 /*TOPMOST*/;
            return cp;
        }
    }

    bool IsTerminal(IntPtr h)
    {
        if (h == IntPtr.Zero) return false;
        string c = Native.ClassOf(h);
        foreach (var t in TerminalClasses) if (c == t) return true;
        return false;
    }

    void Follow()
    {
        if (busy) return;
        IntPtr fg = Native.GetForegroundWindow();
        if (IsTerminal(fg)) terminal = fg;
        else if (fg != Handle && !(ContextMenuStrip != null && ContextMenuStrip.Visible))
        {
            if (Visible) Hide();
            return;
        }

        if (terminal == IntPtr.Zero || !Native.IsWindow(terminal) || Native.IsIconic(terminal) || !Native.IsWindowVisible(terminal))
        {
            if (Visible) Hide();
            return;
        }

        Rectangle f = Native.FrameOf(terminal);
        float scale = Native.GetDpiForWindow(terminal) / 96f;
        if (scale <= 0) scale = 1;
        int w = (int)(30 * scale), h = (int)(42 * scale);

        // Outside the right edge if it fits on the screen, otherwise just inside it.
        Rectangle screen = Screen.FromRectangle(f).WorkingArea;
        int x = f.Right + w <= screen.Right ? f.Right : f.Right - w;
        int y = f.Top + (int)(44 * scale);

        if (!Visible) Show();
        if (Left != x || Top != y || Width != w || Height != h)
        {
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, x, y, w, h, 0x0010 /*NOACTIVATE*/);
            var old = Region;
            using (var gp = Rounded(new Rectangle(0, 0, w, h), (int)(7 * scale), x != f.Right))
                Region = new Region(gp);
            if (old != null) old.Dispose();
            Invalidate();
        }
        else Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }

    // Rounded corners on the side facing away from the terminal.
    static GraphicsPath Rounded(Rectangle r, int rad, bool roundLeft)
    {
        var gp = new GraphicsPath();
        int d = rad * 2;
        if (roundLeft)
        {
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddLine(r.Right, r.Y, r.Right, r.Bottom);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        }
        else
        {
            gp.AddLine(r.X, r.Y, r.Right - rad, r.Y);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddLine(r.Right - rad, r.Bottom, r.X, r.Bottom);
        }
        gp.CloseFigure();
        return gp;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Color bg = flash != Color.Empty ? flash : hover ? Color.FromArgb(70, 70, 80) : Color.FromArgb(32, 32, 36);
        g.Clear(bg);
        using (var font = new Font("Segoe UI Symbol", Height * 0.36f, FontStyle.Regular, GraphicsUnit.Pixel))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString("✂", font, Brushes.White, new RectangleF(0, 0, Width, Height), sf);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && !busy) TakeSnip();
    }

    void TakeSnip()
    {
        busy = true;
        hover = false;
        IntPtr back = terminal;
        string saved = null;
        Bitmap shot = null;
        try
        {
            Hide();
            Application.DoEvents();
            Thread.Sleep(120);

            // Freeze the whole virtual desktop first, then let the user pick a region of it.
            Rectangle vs = SystemInformation.VirtualScreen;
            shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(shot))
                g.CopyFromScreen(vs.Location, Point.Empty, vs.Size, CopyPixelOperation.SourceCopy);

            using (var ov = new Overlay(shot, vs))
            {
                if (ov.ShowDialog() == DialogResult.OK && ov.Selection.Width > 2 && ov.Selection.Height > 2)
                {
                    using (var crop = shot.Clone(ov.Selection, PixelFormat.Format32bppArgb))
                    {
                        string dir = Native.Downloads();
                        Directory.CreateDirectory(dir);
                        string name = "snip_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                        string path = Path.Combine(dir, name + ".png");
                        for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, name + "_" + i + ".png");
                        crop.Save(path, ImageFormat.Png);
                        saved = path;
                    }
                }
            }
            if (saved != null) CopyText(saved);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Snip failed: " + ex.Message, "Snip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (shot != null) shot.Dispose();
            GC.Collect();
            if (back != IntPtr.Zero && Native.IsWindow(back)) Native.SetForegroundWindow(back);
            busy = false;
        }
        Follow();
        if (saved != null) Flash(Color.FromArgb(30, 140, 70));
    }

    static void CopyText(string s)
    {
        for (int i = 0; i < 10; i++)
        {
            try { Clipboard.SetText(s); return; }
            catch (ExternalException) { Thread.Sleep(50); }
        }
    }

    void Flash(Color c)
    {
        flash = c;
        Invalidate();
        var t = new System.Windows.Forms.Timer { Interval = 700 };
        t.Tick += (s, e) => { flash = Color.Empty; Invalidate(); t.Stop(); t.Dispose(); };
        t.Start();
    }
}

class Overlay : Form
{
    readonly Bitmap shot, dim;
    readonly Rectangle vs;
    Point start;
    bool dragging;
    Rectangle sel = Rectangle.Empty;
    public Rectangle Selection { get { return sel; } }

    public Overlay(Bitmap shot, Rectangle vs)
    {
        this.shot = shot;
        this.vs = vs;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        Bounds = vs;

        dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(dim))
        using (var b = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
        {
            g.DrawImageUnscaled(shot, 0, 0);
            g.FillRectangle(b, 0, 0, dim.Width, dim.Height);
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, vs.X, vs.Y, vs.Width, vs.Height, 0);
        Native.SetForegroundWindow(Handle); // so Esc reaches the overlay
        Activate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x02E0 /*WM_DPICHANGED*/) return; // keep the overlay at exact physical pixels
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; Close(); return; }
        if (e.Button == MouseButtons.Left) { dragging = true; start = e.Location; sel = new Rectangle(start, Size.Empty); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging) return;
        Rectangle old = sel;
        sel = Rectangle.FromLTRB(Math.Min(start.X, e.X), Math.Min(start.Y, e.Y), Math.Max(start.X, e.X), Math.Max(start.Y, e.Y));
        sel.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
        Rectangle inv = Rectangle.Union(old, sel);
        inv.Inflate(4, 30);
        Invalidate(inv);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !dragging) return;
        dragging = false;
        DialogResult = sel.Width > 2 && sel.Height > 2 ? DialogResult.OK : DialogResult.Cancel;
        Close();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(dim, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        if (sel.Width > 0 && sel.Height > 0)
        {
            g.DrawImage(shot, sel, sel, GraphicsUnit.Pixel);
            g.CompositingMode = CompositingMode.SourceOver;
            using (var pen = new Pen(Color.FromArgb(0, 170, 255), 2))
                g.DrawRectangle(pen, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);
            string txt = sel.Width + " × " + sel.Height;
            using (var font = new Font("Segoe UI", 12f, GraphicsUnit.Pixel))
            {
                var sz = g.MeasureString(txt, font);
                float ty = sel.Y - sz.Height - 4 >= 0 ? sel.Y - sz.Height - 4 : sel.Bottom + 4;
                using (var b = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                    g.FillRectangle(b, sel.X, ty, sz.Width + 6, sz.Height);
                g.DrawString(txt, font, Brushes.White, sel.X + 3, ty);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) dim.Dispose();
        base.Dispose(disposing);
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        bool created;
        using (var mutex = new Mutex(true, "Local\\SnipKonsoll", out created))
        {
            if (!created) return; // already running
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => { }; // never crash the button on a stray UI error
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SnipButton());
        }
    }
}
