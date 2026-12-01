using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SnapNote
{
    // SnapNote's home window: opening SnapNote shows this, never a capture.
    // Capture button (the hotkey does the same thing), past snips, the main settings, and updates.
    class Home : Form
    {
        static Home current;
        public static Action CaptureRequested;     // set by the tray app
        public static string HotkeyText;

        readonly LwButton capture, openFolder, editSettings, updateBtn;
        readonly Snips snips;
        readonly Panel scroller;
        readonly Panel side;
        readonly List<LwSwitch> switches = new List<LwSwitch>();
        string updateLine = "";

        const int HeaderH = 64, SideW = 300;

        public static void Open()
        {
            if (current == null || current.IsDisposed) current = new Home();
            current.Reload(true);
            if (!current.Visible) current.Show();
            if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
            current.Activate();
            try { Native.SetForegroundWindow(current.Handle); } catch { }
        }

        public static bool IsOpen { get { return current != null && !current.IsDisposed && current.Visible; } }
        public static void HideForCapture() { if (IsOpen) current.Hide(); }
        public static void RefreshIfOpen() { if (IsOpen) current.Reload(true); }

        Home()
        {
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Ui.Scale = Native.DpiScaleAt(wa.X + wa.Width / 2, wa.Y + wa.Height / 2);
            Text = "SnapNote";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            KeyPreview = true;
            MinimumSize = new Size(Ui.S(720), Ui.S(480));
            try { Icon = Icons.App(); } catch { }
            int w = Math.Min(Ui.S(940), wa.Width - Ui.S(40)), h = Math.Min(Ui.S(620), wa.Height - Ui.S(40));
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);

            capture = new LwButton();
            capture.Kind = LwButton.Kinds.Primary;
            capture.Text = "Capture";
            capture.Icon = IconCrop;
            capture.Hint = HotkeyText;
            capture.Size = new Size(capture.PreferredWidth() + Ui.S(8), Ui.S(40));
            capture.Click += delegate { StartCapture(); };
            Controls.Add(capture);

            openFolder = Small("Open folder", LwButton.Kinds.Ghost);
            openFolder.Click += delegate { try { Directory.CreateDirectory(Program.SaveDir()); } catch { } OpenPath(Program.SaveDir()); };
            Controls.Add(openFolder);

            scroller = new Panel();
            scroller.AutoScroll = true;
            scroller.BackColor = Theme.Surface;
            snips = new Snips();
            snips.Open += delegate (string p) { OpenPath(p); };
            scroller.Controls.Add(snips);
            Controls.Add(scroller);

            side = new Panel();
            side.BackColor = Theme.Sunken;
            side.Paint += PaintSide;
            Controls.Add(side);

            AddSwitch("One paste for image and text", "SmartPaste", Program.Cfg.SmartPaste, delegate (bool v) { Program.Cfg.SmartPaste = v; });
            AddSwitch("Keep every snip here", "KeepHistory", Program.Cfg.KeepHistory, delegate (bool v) { Program.Cfg.KeepHistory = v; });
            AddSwitch("Put the note inside the image", "NoteInImage", Program.Cfg.NoteInImage, delegate (bool v) { Program.Cfg.NoteInImage = v; });
            AddSwitch("Little animations", "Animations", Program.Cfg.Animations, delegate (bool v) { Program.Cfg.Animations = v; });
            AddSwitch("Look for updates automatically", "CheckForUpdates", Program.Cfg.CheckForUpdates, delegate (bool v) { Program.Cfg.CheckForUpdates = v; if (v) Updater.Check(false); });

            editSettings = Small("Edit all settings", LwButton.Kinds.Secondary);
            editSettings.Click += delegate { OpenPath(Program.Cfg.Path); };
            side.Controls.Add(editSettings);

            updateBtn = Small("Check for updates", LwButton.Kinds.Secondary);
            updateBtn.Click += delegate
            {
                if (Updater.Available != null) UpdateDialog.Open(Updater.Available);
                else { updateLine = "Checking ..."; side.Invalidate(); Updater.Check(true); }
            };
            side.Controls.Add(updateBtn);
            Updater.Changed += OnUpdateChanged;
            OnUpdateChanged();

            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.Enter || (e.Control && e.KeyCode == Keys.N)) StartCapture();
            };
            Activated += delegate { Reload(false); };
            Layout += delegate { DoLayout(); };
        }

        LwButton Small(string text, LwButton.Kinds kind)
        {
            LwButton b = new LwButton();
            b.Kind = kind;
            b.Text = text;
            b.Size = new Size(b.PreferredWidth(), Ui.S(30));
            return b;
        }

        LwSwitch AddSwitch(string label, string key, bool value, Action<bool> apply)
        {
            LwSwitch s = new LwSwitch();
            s.Text = label;
            s.Checked = value;
            s.Size = new Size(SideW - Ui.S(40), Ui.S(26));
            s.CheckedChanged += delegate { apply(s.Checked); Program.Cfg.Set(key, s.Checked ? "true" : "false"); };
            side.Controls.Add(s);
            switches.Add(s);
            return s;
        }

        void OnUpdateChanged()
        {
            if (IsDisposed) return;
            if (Updater.Available != null)
            {
                updateLine = "SnapNote " + Updater.Available.Version + " is available.";
                updateBtn.Text = "Update to " + Updater.Available.Version;
                updateBtn.Kind = LwButton.Kinds.Primary;
            }
            else
            {
                updateLine = Updater.LastChecked == DateTime.MinValue ? "Not checked yet." : "Up to date. Checked " + Updater.LastChecked.ToString("HH:mm") + ".";
                updateBtn.Text = "Check for updates";
                updateBtn.Kind = LwButton.Kinds.Secondary;
            }
            updateBtn.Size = new Size(updateBtn.PreferredWidth(), Ui.S(30));
            updateBtn.Invalidate();
            side.Invalidate();
        }

        void DoLayout()
        {
            if (scroller == null) return;
            int W = ClientSize.Width, H = ClientSize.Height, pad = Ui.S(28);
            int sw = Ui.S(SideW);
            side.Bounds = new Rectangle(W - sw, Ui.S(HeaderH), sw, H - Ui.S(HeaderH));
            int left = pad, right = W - sw - pad;
            capture.Location = new Point(left, Ui.S(HeaderH) + Ui.S(104));
            int listTop = capture.Bottom + Ui.S(64);
            openFolder.Location = new Point(right - openFolder.Width + Ui.S(8), listTop - Ui.S(38));
            scroller.Bounds = new Rectangle(left - Ui.S(4), listTop, right - left + Ui.S(8), H - listTop);
            snips.Width = scroller.Width - SystemInformation.VerticalScrollBarWidth - 2;
            snips.Relayout();

            int y = Ui.S(52);
            foreach (LwSwitch s in switches) { s.Location = new Point(Ui.S(20), y); y += Ui.S(34); }
            editSettings.Location = new Point(Ui.S(16), y + Ui.S(6));
            updateBtn.Location = new Point(Ui.S(16), side.Height - Ui.S(24) - updateBtn.Height);
            Invalidate();
            side.Invalidate();
        }

        void Reload(bool force)
        {
            snips.Load(Program.SaveDir(), force);
            snips.Width = scroller.Width - SystemInformation.VerticalScrollBarWidth - 2;
            snips.Relayout();
            Invalidate();
        }

        void StartCapture()
        {
            Hide();
            if (CaptureRequested != null) CaptureRequested();
        }

        static void OpenPath(string p)
        {
            try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.StyleWindow(Handle, Theme.Line);
            if (Theme.Dark) { try { int v = 1; Native.DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } }   // dark title bar
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Updater.Changed -= OnUpdateChanged;
            snips.Clear();
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int W = ClientSize.Width, hh = Ui.S(HeaderH), pad = Ui.S(28);

            // Header: logo, name, version, tagline
            Logo.Draw(g, new RectangleF(pad, (hh - Ui.S(26)) / 2f, Ui.S(26), Ui.S(26)), 1f, false, Theme.Dark);
            Font bf = Ui.Medium(15);
            Size bs = TextRenderer.MeasureText("SnapNote", bf, Size.Empty, Ui.TextFlags);
            int bx = pad + Ui.S(26 + 10);
            TextRenderer.DrawText(g, "SnapNote", bf, new Point(bx, (hh - bs.Height) / 2), Theme.Ink, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, "v" + Program.Version, Ui.Mono(11), new Point(bx + bs.Width + Ui.S(8), (hh - bs.Height) / 2 + Ui.S(3)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            string tag = "Snap it, mark it, share it with AI or save it.";
            Size ts = TextRenderer.MeasureText(tag, Ui.Sans(12), Size.Empty, Ui.TextFlags);
            TextRenderer.DrawText(g, tag, Ui.Sans(12), new Point(W - pad - ts.Width, (hh - ts.Height) / 2), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, 0, hh - 1, W, hh - 1);

            // Hero
            int x = pad, y = hh + Ui.S(32);
            TextRenderer.DrawText(g, "Snap part of your screen", Ui.Medium(22), new Point(x, y), Theme.Ink, Theme.Surface, Ui.TextFlags);
            string sub = HotkeyText != null
                ? "Click Capture or press " + HotkeyText + " anywhere. Then mark it up and copy it into any AI chat."
                : "Click Capture, then mark it up and copy it into any AI chat.";
            TextRenderer.DrawText(g, sub, Ui.Sans(13), new Point(x, y + Ui.S(36)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);

            // Recent snips header
            int ly = scroller.Top - Ui.S(32);
            TextRenderer.DrawText(g, "RECENT SNIPS", Ui.Mono(11), new Point(x, ly), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
            Size rs = TextRenderer.MeasureText("RECENT SNIPS", Ui.Mono(11), Size.Empty, Ui.TextFlags);
            if (snips.Count > 0)
                TextRenderer.DrawText(g, snips.Count.ToString(), Ui.Mono(11), new Point(x + rs.Width + Ui.S(8), ly), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, x, scroller.Top - Ui.S(8), side.Left - pad, scroller.Top - Ui.S(8));
        }

        void PaintSide(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Sunken);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, 0, 0, 0, side.Height);
            TextRenderer.DrawText(g, "SETTINGS", Ui.Mono(11), new Point(Ui.S(20), Ui.S(24)), Theme.InkFaint, Theme.Sunken, Ui.TextFlags);

            int uy = updateBtn.Top - Ui.S(70);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, Ui.S(20), uy - Ui.S(16), side.Width - Ui.S(20), uy - Ui.S(16));
            TextRenderer.DrawText(g, "UPDATES", Ui.Mono(11), new Point(Ui.S(20), uy), Theme.InkFaint, Theme.Sunken, Ui.TextFlags);
            TextRenderer.DrawText(g, "Version " + Program.Version, Ui.Medium(13), new Point(Ui.S(20), uy + Ui.S(22)), Theme.Ink, Theme.Sunken, Ui.TextFlags);
            TextRenderer.DrawText(g, updateLine, Ui.Sans(12), new Point(Ui.S(20), uy + Ui.S(42)),
                Updater.Available != null ? Theme.Ink : Theme.InkMuted, Theme.Sunken, Ui.TextFlags);
        }

        // 16px crop-marks icon for the Capture button
        static void IconCrop(Graphics g, RectangleF r, Color c)
        {
            float k = r.Width / 16f;
            using (Pen p = new Pen(c, 1.4f * Ui.Scale))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                float a = 2.5f, z = 13.5f, L = 4f;
                Func<float, float, PointF> P = delegate (float px, float py) { return new PointF(r.X + px * k, r.Y + py * k); };
                g.DrawLines(p, new PointF[] { P(a, a + L), P(a, a), P(a + L, a) });
                g.DrawLines(p, new PointF[] { P(z - L, a), P(z, a), P(z, a + L) });
                g.DrawLines(p, new PointF[] { P(a, z - L), P(a, z), P(a + L, z) });
                g.DrawLines(p, new PointF[] { P(z - L, z), P(z, z), P(z, z - L) });
            }
        }
    }

    // Grid of past snips (the PNGs in the save folder), newest first. Click one to open it.
    class Snips : Control
    {
        class Item { public string Png, Note; public DateTime When; public Bitmap Thumb; public bool Tried; }

        readonly List<Item> items = new List<Item>();
        string loadedDir;
        DateTime loadedStamp;
        int hover = -1, cols = 1, tileW, tileH;
        public event Action<string> Open;
        public int Count { get { return items.Count; } }
        const int Max = 200;

        public Snips()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        public void Clear()
        {
            foreach (Item it in items) if (it.Thumb != null) it.Thumb.Dispose();
            items.Clear();
        }

        public void Load(string dir, bool force)
        {
            DateTime stamp = DateTime.MinValue;
            try { if (Directory.Exists(dir)) stamp = Directory.GetLastWriteTime(dir); } catch { }
            if (!force && dir == loadedDir && stamp == loadedStamp) return;
            loadedDir = dir; loadedStamp = stamp;
            Dictionary<string, Bitmap> keep = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
            foreach (Item it in items) if (it.Thumb != null) keep[it.Png] = it.Thumb;
            items.Clear();
            try
            {
                if (Directory.Exists(dir))
                {
                    List<FileInfo> files = new List<FileInfo>(new DirectoryInfo(dir).GetFiles("*.png"));
                    files.Sort(delegate (FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
                    for (int i = 0; i < files.Count && i < Max; i++)
                    {
                        Item it = new Item();
                        it.Png = files[i].FullName;
                        it.When = files[i].LastWriteTime;
                        Bitmap t;
                        if (keep.TryGetValue(it.Png, out t)) { it.Thumb = t; it.Tried = true; keep.Remove(it.Png); }
                        string txt = Path.ChangeExtension(it.Png, ".txt");
                        try { if (File.Exists(txt)) it.Note = FirstLine(File.ReadAllText(txt)); } catch { }
                        items.Add(it);
                    }
                }
            }
            catch { }
            foreach (Bitmap b in keep.Values) b.Dispose();
            hover = -1;
        }

        static string FirstLine(string s)
        {
            foreach (string l in s.Split('\n'))
            {
                string t = l.Trim();
                if (t.Length > 0) return t;
            }
            return null;
        }

        public void Relayout()
        {
            int gap = Ui.S(16);
            int avail = Math.Max(Ui.S(160), Width - Ui.S(8));
            cols = Math.Max(1, (avail + gap) / (Ui.S(180) + gap));
            tileW = (avail - gap * (cols - 1)) / cols;
            tileH = (int)(tileW * 0.62f) + Ui.S(50);
            int rows = (items.Count + cols - 1) / cols;
            int h = items.Count == 0 ? Ui.S(140) : rows * (tileH + gap) + Ui.S(8);
            if (Parent != null) h = Math.Max(h, Parent.ClientSize.Height - 1);
            Height = h;
            Invalidate();
        }

        Rectangle TileRect(int i)
        {
            int gap = Ui.S(16);
            int c = i % cols, r = i / cols;
            return new Rectangle(Ui.S(4) + c * (tileW + gap), Ui.S(4) + r * (tileH + gap), tileW, tileH);
        }

        int HitTest(Point p)
        {
            for (int i = 0; i < items.Count; i++) if (TileRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h >= 0 && Open != null) Open(items[h].Png);
            base.OnMouseClick(e);
        }

        static Bitmap MakeThumb(string path, int w, int h)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image src = Image.FromStream(fs, false, false))
                {
                    float k = Math.Min((float)w / src.Width, (float)h / src.Height);
                    k = Math.Min(k, 1f);
                    int tw = Math.Max(1, (int)(src.Width * k)), th = Math.Max(1, (int)(src.Height * k));
                    Bitmap b = new Bitmap(tw, th);
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, 0, 0, tw, th);
                    }
                    return b;
                }
            }
            catch { return null; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (items.Count == 0)
            {
                TextRenderer.DrawText(g, "No snips yet", Ui.Medium(14), new Point(Ui.S(4), Ui.S(20)), Theme.Ink, Theme.Surface, Ui.TextFlags);
                TextRenderer.DrawText(g, "Snips you copy or save show up here.", Ui.Sans(13), new Point(Ui.S(4), Ui.S(44)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                Rectangle t = TileRect(i);
                if (!t.IntersectsWith(e.ClipRectangle)) continue;
                Item it = items[i];
                Rectangle img = new Rectangle(t.X, t.Y, t.Width, t.Height - Ui.S(50));
                using (GraphicsPath gp = Ui.Round(new RectangleF(img.X + 0.5f, img.Y + 0.5f, img.Width - 1, img.Height - 1), Ui.S(8)))
                {
                    using (SolidBrush b = new SolidBrush(Theme.Sunken)) g.FillPath(b, gp);
                    if (!it.Tried) { it.Tried = true; it.Thumb = MakeThumb(it.Png, img.Width * 2, img.Height * 2); }
                    if (it.Thumb != null)
                    {
                        Region old = g.Clip;
                        g.SetClip(gp, CombineMode.Intersect);
                        float k = Math.Min((float)(img.Width - Ui.S(12)) / it.Thumb.Width, (float)(img.Height - Ui.S(12)) / it.Thumb.Height);
                        int dw = (int)(it.Thumb.Width * k), dh = (int)(it.Thumb.Height * k);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(it.Thumb, img.X + (img.Width - dw) / 2, img.Y + (img.Height - dh) / 2, dw, dh);
                        g.Clip = old;
                    }
                    using (Pen p = new Pen(i == hover ? Theme.LineControl : Theme.Line)) g.DrawPath(p, gp);
                }
                string when = it.When.Date == DateTime.Today ? "Today " + it.When.ToString("HH:mm")
                    : it.When.Date == DateTime.Today.AddDays(-1) ? "Yesterday " + it.When.ToString("HH:mm")
                    : it.When.ToString("d MMM yyyy, HH:mm");
                TextRenderer.DrawText(g, when, Ui.Mono(11), new Point(t.X + Ui.S(2), img.Bottom + Ui.S(8)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
                string cap = it.Note ?? Path.GetFileNameWithoutExtension(it.Png);
                TextRenderer.DrawText(g, cap, Ui.Sans(13), new Rectangle(t.X + Ui.S(2), img.Bottom + Ui.S(26), t.Width - Ui.S(4), Ui.S(20)),
                    it.Note != null ? Theme.Ink : Theme.InkFaint, Theme.Surface, Ui.TextFlags | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
