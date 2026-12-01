using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SnapNote
{
    // In-app preview of a past snip: the image (fit, or 100% to pan around), its note,
    // and what you can do with it. Left/Right step through the snips, like the Recent snips grid.
    class Preview : Form
    {
        static Preview current;
        public static Action<Bitmap, Rectangle> MarkUpRequested;   // set by the tray app: opens the editor
        public static event Action Changed;                       // a snip was deleted

        readonly List<string> paths;
        int index;
        string note;
        DateTime when;
        readonly Viewer viewer;
        readonly TextBox noteBox;
        readonly LwButton prev, next, copy, markUp, showIn, delete;

        const int HeaderH = 64, FooterH = 104;

        public static void Open(List<string> paths, string path)
        {
            if (paths == null || paths.Count == 0) return;
            int i = Math.Max(0, paths.IndexOf(path));
            if (current == null || current.IsDisposed) current = new Preview(paths, i);
            else current.Reset(paths, i);
            if (!current.Visible) current.Show();
            if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
            current.Activate();
            try { Native.SetForegroundWindow(current.Handle); } catch { }
        }

        Preview(List<string> list, int i)
        {
            paths = new List<string>(list);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Ui.Scale = Native.DpiScaleAt(wa.X + wa.Width / 2, wa.Y + wa.Height / 2);
            Text = "SnapNote";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            KeyPreview = true;
            MinimumSize = new Size(Ui.S(560), Ui.S(420));
            try { Icon = Icons.App(); } catch { }
            int w = Math.Min(Ui.S(1040), wa.Width - Ui.S(80)), h = Math.Min(Ui.S(760), wa.Height - Ui.S(60));
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);

            prev = IconBtn(IconLeft, delegate { Step(-1); });
            next = IconBtn(IconRight, delegate { Step(1); });

            viewer = new Viewer();
            Controls.Add(viewer);

            noteBox = new TextBox();
            noteBox.Multiline = true;
            noteBox.ReadOnly = true;
            noteBox.BorderStyle = BorderStyle.None;
            noteBox.BackColor = Theme.Surface;
            noteBox.ForeColor = Theme.Ink;
            noteBox.Font = Ui.Sans(13);
            noteBox.TabStop = false;
            Controls.Add(noteBox);

            copy = Btn("Copy", LwButton.Kinds.Primary, null, delegate { DoCopy(); });
            copy.Hint = "Ctrl+C";
            copy.Size = new Size(copy.PreferredWidth(), Ui.S(36));
            markUp = Btn("Mark up", LwButton.Kinds.Secondary, Ui.IconArrow, delegate { DoMarkUp(); });
            showIn = Btn("Show in folder", LwButton.Kinds.Ghost, IconFolder, delegate { ShowInFolder(); });
            delete = Btn("Delete", LwButton.Kinds.Ghost, IconTrash, delegate { DoDelete(); });

            KeyDown += OnKey;
            Layout += delegate { DoLayout(); };
            index = i;
            ShowCurrent();
        }

        void Reset(List<string> list, int i)
        {
            paths.Clear();
            paths.AddRange(list);
            index = i;
            ShowCurrent();
        }

        LwButton IconBtn(Ui.IconFn icon, Action click)
        {
            LwButton b = new LwButton();
            b.Kind = LwButton.Kinds.Ghost;
            b.Icon = icon;
            b.Size = new Size(Ui.S(32), Ui.S(32));
            b.Click += delegate { click(); };
            Controls.Add(b);
            return b;
        }

        LwButton Btn(string text, LwButton.Kinds kind, Ui.IconFn icon, Action click)
        {
            LwButton b = new LwButton();
            b.Kind = kind;
            b.Text = text;
            b.Icon = icon;
            b.Size = new Size(b.PreferredWidth(), Ui.S(36));
            b.Click += delegate { click(); };
            Controls.Add(b);
            return b;
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.PageUp) Step(-1);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.PageDown) Step(1);
            else if (e.Control && e.KeyCode == Keys.C && !(ActiveControl == noteBox && noteBox.SelectionLength > 0)) DoCopy();
            else if (e.Control && e.KeyCode == Keys.E) DoMarkUp();
            else if (e.KeyCode == Keys.Delete) DoDelete();
            else if (e.KeyCode == Keys.Space) viewer.Toggle(PointF.Empty);
            else return;
            e.Handled = true; e.SuppressKeyPress = true;
        }

        string Current { get { return index >= 0 && index < paths.Count ? paths[index] : null; } }

        void Step(int d)
        {
            int n = index + d;
            if (n < 0 || n >= paths.Count) return;
            index = n;
            ShowCurrent();
        }

        void ShowCurrent()
        {
            string p = Current;
            note = null;
            Bitmap bmp = p != null ? ReadImage(p) : null;
            try { when = File.GetLastWriteTime(p); } catch { when = DateTime.Now; }
            try
            {
                string txt = Path.ChangeExtension(p, ".txt");
                if (File.Exists(txt)) note = File.ReadAllText(txt).Trim();
            }
            catch { }
            if (note != null && note.Length == 0) note = null;
            viewer.SetImage(bmp);
            noteBox.Text = note != null ? note.Replace("\r\n", "\n").Replace("\n", "\r\n") : "";
            noteBox.Visible = note != null;
            prev.Enabled = index > 0; prev.Invalidate();
            next.Enabled = index < paths.Count - 1; next.Invalidate();
            Text = "SnapNote: " + (p != null ? Path.GetFileNameWithoutExtension(p) : "");
            DoLayout();
        }

        // Read the PNG into memory, so the file isn't locked (it can still be deleted or renamed).
        static Bitmap ReadImage(string path)
        {
            try
            {
                byte[] data = File.ReadAllBytes(path);
                using (MemoryStream ms = new MemoryStream(data))
                using (Image src = Image.FromStream(ms))
                    return new Bitmap(src);
            }
            catch { return null; }
        }

        void DoLayout()
        {
            if (viewer == null) return;
            int W = ClientSize.Width, H = ClientSize.Height, pad = Ui.S(24), hh = Ui.S(HeaderH), fh = Ui.S(FooterH);
            next.Location = new Point(W - pad - next.Width + Ui.S(6), (hh - next.Height) / 2);
            prev.Location = new Point(next.Left - Ui.S(4) - prev.Width, next.Top);
            viewer.Bounds = new Rectangle(pad, hh, W - 2 * pad, Math.Max(Ui.S(60), H - hh - fh));

            int by = H - fh + Ui.S(18) + (fh - Ui.S(18) - copy.Height) / 2;
            copy.Location = new Point(W - pad - copy.Width, by);
            markUp.Location = new Point(copy.Left - Ui.S(8) - markUp.Width, by);
            showIn.Location = new Point(markUp.Left - Ui.S(8) - showIn.Width, by);
            delete.Location = new Point(showIn.Left - Ui.S(4) - delete.Width, by);
            int nl = pad, nr = delete.Left - Ui.S(20);
            noteBox.Bounds = new Rectangle(nl, H - fh + Ui.S(40), Math.Max(Ui.S(40), nr - nl), fh - Ui.S(52));
            noteBox.ScrollBars = noteBox.Lines.Length > 2 ? ScrollBars.Vertical : ScrollBars.None;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            int W = ClientSize.Width, H = ClientSize.Height, pad = Ui.S(24), hh = Ui.S(HeaderH), fh = Ui.S(FooterH);

            // Header: when it was taken, the file name, and where you are in the list
            string title = When(when);
            Font tf = Ui.Medium(15);
            Size ts = TextRenderer.MeasureText(title, tf, Size.Empty, Ui.TextFlags);
            int ty = (hh - ts.Height) / 2;
            TextRenderer.DrawText(g, title, tf, new Point(pad, ty), Theme.Ink, Theme.Surface, Ui.TextFlags);
            string file = Current != null ? Path.GetFileName(Current) : "";
            int fx = pad + ts.Width + Ui.S(12);
            TextRenderer.DrawText(g, file, Ui.Mono(11), new Rectangle(fx, ty + Ui.S(3), Math.Max(0, prev.Left - Ui.S(90) - fx), Ui.S(18)),
                Theme.InkFaint, Theme.Surface, Ui.TextFlags | TextFormatFlags.EndEllipsis);
            if (paths.Count > 1)
            {
                string pos = (index + 1) + " of " + paths.Count;
                Size ps = TextRenderer.MeasureText(pos, Ui.Mono(11), Size.Empty, Ui.TextFlags);
                TextRenderer.DrawText(g, pos, Ui.Mono(11), new Point(prev.Left - Ui.S(10) - ps.Width, ty + Ui.S(3)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            }

            // Footer: the note (or a quiet line when there is none)
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, 0, H - fh, W, H - fh);
            TextRenderer.DrawText(g, "NOTE", Ui.Mono(11), new Point(pad, H - fh + Ui.S(18)), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
            if (note == null)
                TextRenderer.DrawText(g, "No note with this snip.", Ui.Sans(13), new Point(pad, H - fh + Ui.S(40)), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
        }

        public static string When(DateTime t)
        {
            return t.Date == DateTime.Today ? "Today " + t.ToString("HH:mm")
                : t.Date == DateTime.Today.AddDays(-1) ? "Yesterday " + t.ToString("HH:mm")
                : t.ToString("d MMM yyyy, HH:mm");
        }

        // Copy works like the editor's: image and note together, with one-paste when it's on.
        void DoCopy()
        {
            Bitmap bmp = viewer.Image;
            if (bmp == null) return;
            string title, body;
            bool ok;
            if (note == null)
            {
                ok = Clip.Put(bmp, null);
                title = "Screenshot copied"; body = "Paste it with Ctrl+V.";
            }
            else if (Program.Cfg.SmartPaste && (ok = Clip.Put(bmp, null)) && SmartPaste.Arm(note))
            {
                title = "Ready to paste";
                body = "Click your chat box and press Ctrl+V once. The screenshot goes in first, then the note.";
            }
            else
            {
                ok = Clip.Put(bmp, note);
                title = "Copied";
                body = "The image and its note are both on the clipboard. Some chat apps paste only one of them.";
            }
            if (!ok) Toast.Show("Could not copy", "Another app is holding the clipboard. Try again.", 4000, true);
            else Toast.Show(title, body, 5000, false);
        }

        // Opens the snip in the editor; what you copy or save from there becomes a new snip.
        void DoMarkUp()
        {
            Bitmap bmp = viewer.Image;
            if (bmp == null || MarkUpRequested == null) return;
            MarkUpRequested(new Bitmap(bmp), RectangleToScreen(viewer.Bounds));
        }

        void ShowInFolder()
        {
            string p = Current;
            if (p == null) return;
            try { Process.Start("explorer.exe", "/select,\"" + p + "\""); } catch { }
        }

        // Sends the PNG and its note to the Recycle Bin (so it can be restored), then shows the next snip.
        void DoDelete()
        {
            string p = Current;
            if (p == null) return;
            viewer.SetImage(null);
            string txt = Path.ChangeExtension(p, ".txt");
            if (!Recycle(File.Exists(txt) ? new string[] { p, txt } : new string[] { p }, Handle))
            {
                Toast.Show("Could not delete", "The file may be open in another app.", 4000, true);
                ShowCurrent();
                return;
            }
            paths.RemoveAt(index);
            if (Changed != null) Changed();
            Toast.Show("Moved to the Recycle Bin", Path.GetFileName(p), 3500, false);
            if (paths.Count == 0) { Close(); return; }
            if (index >= paths.Count) index = paths.Count - 1;
            ShowCurrent();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ShFileOp64
        {
            public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags;
            public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        struct ShFileOp32
        {
            public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags;
            public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int ShOp64(ref ShFileOp64 op);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int ShOp32(ref ShFileOp32 op);

        static bool Recycle(string[] files, IntPtr owner)
        {
            const uint FO_DELETE = 3;
            const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400;
            string from = string.Join("\0", files) + "\0\0";
            ushort flags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI;
            try
            {
                int r;
                if (IntPtr.Size == 8)
                {
                    ShFileOp64 op = new ShFileOp64(); op.hwnd = owner; op.wFunc = FO_DELETE; op.pFrom = from; op.fFlags = flags;
                    r = ShOp64(ref op);
                }
                else
                {
                    ShFileOp32 op = new ShFileOp32(); op.hwnd = owner; op.wFunc = FO_DELETE; op.pFrom = from; op.fFlags = flags;
                    r = ShOp32(ref op);
                }
                return r == 0 && !File.Exists(files[0]);
            }
            catch { return false; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { Native.StyleWindow(Handle, Theme.Line); } catch { }
            if (Theme.Dark) { try { int v = 1; Native.DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            viewer.SetImage(null);
            base.OnFormClosed(e);
        }

        // 16px icons
        static PointF P(RectangleF r, float x, float y) { float k = r.Width / 16f; return new PointF(r.X + x * k, r.Y + y * k); }
        static Pen Ico(Color c)
        {
            Pen p = new Pen(c, 1.25f * Ui.Scale);
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            return p;
        }
        static void IconLeft(Graphics g, RectangleF r, Color c)
        {
            using (Pen p = Ico(c)) g.DrawLines(p, new PointF[] { P(r, 10, 3.5f), P(r, 5.5f, 8), P(r, 10, 12.5f) });
        }
        static void IconRight(Graphics g, RectangleF r, Color c)
        {
            using (Pen p = Ico(c)) g.DrawLines(p, new PointF[] { P(r, 6, 3.5f), P(r, 10.5f, 8), P(r, 6, 12.5f) });
        }
        public static void IconFolder(Graphics g, RectangleF r, Color c)
        {
            using (Pen p = Ico(c))
                g.DrawLines(p, new PointF[] { P(r, 2.5f, 12.5f), P(r, 2.5f, 3.5f), P(r, 6.5f, 3.5f), P(r, 8, 5.5f), P(r, 13.5f, 5.5f), P(r, 13.5f, 12.5f), P(r, 2.5f, 12.5f) });
        }
        static void IconTrash(Graphics g, RectangleF r, Color c)
        {
            using (Pen p = Ico(c))
            {
                g.DrawLine(p, P(r, 2.5f, 4.5f), P(r, 13.5f, 4.5f));
                g.DrawLines(p, new PointF[] { P(r, 6, 4.5f), P(r, 6, 2.5f), P(r, 10, 2.5f), P(r, 10, 4.5f) });
                g.DrawLines(p, new PointF[] { P(r, 4, 4.5f), P(r, 4.8f, 13.5f), P(r, 11.2f, 13.5f), P(r, 12, 4.5f) });
                g.DrawLine(p, P(r, 6.8f, 7), P(r, 6.8f, 11));
                g.DrawLine(p, P(r, 9.2f, 7), P(r, 9.2f, 11));
            }
        }
    }

    // Shows one image: fitted to the space, or at 100% (click or Space) where you can drag to look around.
    class Viewer : Control
    {
        Bitmap img;
        bool actual;
        PointF off;               // top-left of the image at 100%, in control pixels
        Point downAt, lastAt;
        bool dragging, pressed;

        public Viewer()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Sunken;
        }

        public Bitmap Image { get { return img; } }

        public void SetImage(Bitmap b)
        {
            if (img != null) img.Dispose();
            img = b;
            actual = false;
            UpdateCursor();
            Invalidate();
        }

        RectangleF Area { get { int m = Ui.S(20); return new RectangleF(m, m, Math.Max(1, Width - 2 * m), Math.Max(1, Height - 2 * m)); } }

        float FitScale { get { RectangleF a = Area; return img == null ? 1f : Math.Min(1f, Math.Min(a.Width / img.Width, a.Height / img.Height)); } }
        bool CanZoom { get { return img != null && FitScale < 0.999f; } }

        public void Toggle(PointF at)
        {
            if (!CanZoom) return;
            RectangleF fit = FitRect();
            actual = !actual;
            if (actual)
            {
                // Keep the clicked spot under the pointer (or centre on it when there's no pointer)
                if (at.IsEmpty) at = new PointF(fit.X + fit.Width / 2, fit.Y + fit.Height / 2);
                float u = (at.X - fit.X) / fit.Width, v = (at.Y - fit.Y) / fit.Height;
                off = new PointF(at.X - u * img.Width, at.Y - v * img.Height);
                Clamp();
            }
            UpdateCursor();
            Invalidate();
        }

        RectangleF FitRect()
        {
            RectangleF a = Area;
            float k = FitScale;
            float w = img.Width * k, h = img.Height * k;
            return new RectangleF(a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
        }

        void Clamp()
        {
            float w = img.Width, h = img.Height;
            off.X = w <= Width ? (Width - w) / 2 : Math.Min(0, Math.Max(Width - w, off.X));
            off.Y = h <= Height ? (Height - h) / 2 : Math.Min(0, Math.Max(Height - h, off.Y));
        }

        void UpdateCursor() { Cursor = !CanZoom ? Cursors.Default : actual ? Cursors.SizeAll : Cursors.Hand; }

        protected override void OnResize(EventArgs e) { if (img != null && actual) { if (!CanZoom) actual = false; else Clamp(); } UpdateCursor(); base.OnResize(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { pressed = true; dragging = false; downAt = lastAt = e.Location; }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (pressed && actual && img != null)
            {
                if (!dragging && (Math.Abs(e.X - downAt.X) > 3 || Math.Abs(e.Y - downAt.Y) > 3)) dragging = true;
                if (dragging) { off.X += e.X - lastAt.X; off.Y += e.Y - lastAt.Y; Clamp(); Invalidate(); }
                lastAt = e.Location;
            }
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (pressed && !dragging && e.Button == MouseButtons.Left) Toggle(e.Location);
            pressed = dragging = false;
            base.OnMouseUp(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (actual && img != null)
            {
                if ((ModifierKeys & Keys.Shift) != 0) off.X += e.Delta / 2; else off.Y += e.Delta / 2;
                Clamp(); Invalidate();
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Sunken);
            if (img == null)
            {
                TextRenderer.DrawText(g, "This snip can't be shown.", Ui.Sans(13), ClientRectangle, Theme.InkFaint, Theme.Sunken,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            RectangleF r;
            if (actual) r = new RectangleF(off.X, off.Y, img.Width, img.Height);
            else r = FitRect();
            g.InterpolationMode = actual ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(img, r);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            using (Pen p = new Pen(Theme.Line)) g.DrawRectangle(p, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);

            // Zoom readout, bottom right
            string z = actual ? "100%" : Math.Round(FitScale * 100) + "%";
            if (CanZoom) z += actual ? "  click to fit" : "  click to zoom";
            Size zs = TextRenderer.MeasureText(z, Ui.Mono(11), Size.Empty, Ui.TextFlags);
            Rectangle zr = new Rectangle(Width - zs.Width - Ui.S(20), Height - zs.Height - Ui.S(14), zs.Width + Ui.S(12), zs.Height + Ui.S(6));
            using (GraphicsPath gp = Ui.Round(new RectangleF(zr.X - 0.5f, zr.Y - 0.5f, zr.Width, zr.Height), Ui.S(6)))
            using (SolidBrush b = new SolidBrush(Theme.Surface))
            using (Pen p = new Pen(Theme.Line))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(b, gp); g.DrawPath(p, gp);
                g.SmoothingMode = SmoothingMode.None;
            }
            TextRenderer.DrawText(g, z, Ui.Mono(11), new Point(zr.X + Ui.S(6), zr.Y + Ui.S(3)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && img != null) { img.Dispose(); img = null; }
            base.Dispose(disposing);
        }
    }
}
