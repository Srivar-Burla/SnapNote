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
    // A Capture button (the hotkey does the same thing), a line figure that answers the pointer,
    // past snips, and a Settings button (settings and updates live in their own card).
    class Home : Form
    {
        static Home current;
        public static Action CaptureRequested;     // set by the tray app
        public static string HotkeyText;

        readonly LwButton capture, openFolder, settingsBtn, updateChip;
        readonly SnipFigure figure;
        readonly Snips snips;
        readonly Panel scroller;

        const int HeaderH = 64, MaxW = 1200;

        public static void Open()
        {
            if (current == null || current.IsDisposed) current = new Home();
            current.Reload(true);
            if (!current.Visible) current.Show();
            if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
            current.Activate();
            try { Native.SetForegroundWindow(current.Handle); } catch { }
            current.figure.DropIn();
            Updater.ShowCardOnce();
            Updater.CheckIfStale();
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
            MinimumSize = new Size(Ui.S(640), Ui.S(480));
            try { Icon = Icons.App(); } catch { }
            int w = Math.Min(Ui.S(1000), wa.Width - Ui.S(40)), h = Math.Min(Ui.S(720), wa.Height - Ui.S(40));
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);

            capture = new LwButton();
            capture.Kind = LwButton.Kinds.Primary;
            capture.Text = "Capture";
            capture.Icon = IconCrop;
            capture.Hint = HotkeyText;
            capture.Size = new Size(capture.PreferredWidth() + Ui.S(8), Ui.S(40));
            capture.Click += delegate { StartCapture(); };
            Controls.Add(capture);

            settingsBtn = Small("Settings", LwButton.Kinds.Secondary);
            settingsBtn.Icon = IconSliders;
            settingsBtn.Size = new Size(settingsBtn.PreferredWidth(), Ui.S(30));
            settingsBtn.Click += delegate { SettingsDialog.Open(this); };
            Controls.Add(settingsBtn);

            updateChip = Small("Update", LwButton.Kinds.Primary);
            updateChip.Visible = false;
            updateChip.Click += delegate { if (Updater.Available != null) UpdateDialog.Open(Updater.Available); };
            Controls.Add(updateChip);

            openFolder = Small("Open folder", LwButton.Kinds.Ghost);
            openFolder.Icon = Preview.IconFolder;
            openFolder.Size = new Size(openFolder.PreferredWidth(), Ui.S(28));
            openFolder.Click += delegate { try { Directory.CreateDirectory(Program.SaveDir()); } catch { } OpenPath(Program.SaveDir()); };
            Controls.Add(openFolder);

            figure = new SnipFigure();
            figure.Zone = delegate { return RectangleToScreen(new Rectangle(0, Ui.S(HeaderH) + yOff, ClientSize.Width, heroH)); };
            Controls.Add(figure);

            scroller = new Panel();
            scroller.AutoScroll = true;
            scroller.BackColor = Theme.Surface;
            snips = new Snips();
            snips.Open += delegate (string p) { Preview.Open(snips.Paths(), p); };
            scroller.Controls.Add(snips);
            Controls.Add(scroller);

            Updater.Changed += OnUpdateChanged;
            OnUpdateChanged();

            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.Enter || (e.Control && e.KeyCode == Keys.N)) StartCapture();
                else if (e.Control && e.KeyCode == Keys.Oemcomma) SettingsDialog.Open(this);
            };
            Activated += delegate { Reload(false); };
            Layout += delegate { DoLayout(); };
        }

        static LwButton Small(string text, LwButton.Kinds kind)
        {
            LwButton b = new LwButton();
            b.Kind = kind;
            b.Text = text;
            b.Size = new Size(b.PreferredWidth(), Ui.S(30));
            return b;
        }

        void OnUpdateChanged()
        {
            if (IsDisposed) return;
            if (Updater.Available != null)
            {
                updateChip.Text = "Update to " + Updater.Available.Version;
                updateChip.Size = new Size(updateChip.PreferredWidth(), Ui.S(30));
                updateChip.Visible = true;
            }
            else updateChip.Visible = false;
            DoLayout();
        }

        // Everything sits in one centred column (at most MaxW wide), so a big or maximised window
        // doesn't strand the content in a corner. The snips grid fills the column's width.
        int ColX { get { return Math.Max(Ui.S(32), (ClientSize.Width - Ui.S(MaxW)) / 2); } }
        int ColW { get { return ClientSize.Width - 2 * ColX; } }
        // When everything fits with room to spare, the hero and snips sit in the middle of the window
        // instead of leaving a big empty band at the bottom.
        int yOff;
        // The hero (words, Capture and the hairline figure) grows with the window, so the figure
        // fills it instead of floating in empty space. textY is where the headline starts.
        int heroH = 280, textY = 34;

        void DoLayout()
        {
            if (scroller == null) return;
            int H = ClientSize.Height, cx = ColX, cw = ColW, hh0 = Ui.S(HeaderH);
            settingsBtn.Location = new Point(cx + cw - settingsBtn.Width, (hh0 - settingsBtn.Height) / 2);
            heroH = Math.Min(Ui.S(520), Math.Max(Ui.S(280), (int)((H - hh0) * 0.45f)));
            int below = heroH + Ui.S(44), pad = Ui.S(24);
            snips.FitH = Math.Max(0, H - hh0 - below - pad);
            int c, w, th;
            int grid = snips.Metrics(cw + Ui.S(8) - SystemInformation.VerticalScrollBarWidth - 2, out c, out w, out th);
            yOff = Math.Max(0, (H - hh0 - below - grid - pad) / 2);
            int hh = hh0 + yOff;
            updateChip.Location = new Point(settingsBtn.Left - Ui.S(8) - updateChip.Width, settingsBtn.Top);

            // Hero: words and Capture on the left, the figure on the right, both inside the column
            textY = Math.Max(Ui.S(24), (heroH - Ui.S(124)) / 2);
            // The figure's frame reaches a little past the hero (its art has room above for the lifted card)
            int fh = heroH + Ui.S(24);
            int fw = Math.Max(0, Math.Min(Math.Min((int)(cw * 0.6f), (int)(fh * 1.75f)), cw - Ui.S(420)));
            figure.Bounds = new Rectangle(cx + cw - fw, Math.Max(hh - Ui.S(12), hh0 + 1), fw, fh);   // never over the header line
            figure.Visible = fw > Ui.S(180);
            capture.Location = new Point(cx, hh + textY + Ui.S(84));

            // Recent snips: the folder button sits in the section's own header row, next to its title
            int listTop = hh + heroH + Ui.S(44);
            int rs = TextRenderer.MeasureText("RECENT SNIPS", Ui.Mono(11), Size.Empty, Ui.TextFlags).Width
                + (snips.Count > 0 ? TextRenderer.MeasureText(snips.Count.ToString(), Ui.Mono(11), Size.Empty, Ui.TextFlags).Width + Ui.S(8) : 0);
            openFolder.Location = new Point(cx + rs + Ui.S(14), listTop - Ui.S(40));
            scroller.Bounds = new Rectangle(cx - Ui.S(4), listTop, cw + Ui.S(8), Math.Max(Ui.S(40), H - listTop));
            snips.Width = scroller.Width - SystemInformation.VerticalScrollBarWidth - 2;
            snips.Relayout();
            Invalidate();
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

        public static void OpenPath(string p)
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
            figure.Stop();
            base.OnFormClosed(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) figure.Start(); else figure.Stop();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int W = ClientSize.Width, hh = Ui.S(HeaderH), pad = ColX;

            // Header: logo, name, version; Settings sits on the right
            Logo.Draw(g, new RectangleF(pad, (hh - Ui.S(26)) / 2f, Ui.S(26), Ui.S(26)), 1f, false, Theme.Dark);
            Font bf = Ui.Medium(15);
            Size bs = TextRenderer.MeasureText("SnapNote", bf, Size.Empty, Ui.TextFlags);
            int bx = pad + Ui.S(26 + 10);
            TextRenderer.DrawText(g, "SnapNote", bf, new Point(bx, (hh - bs.Height) / 2), Theme.Ink, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, "v" + Program.Version, Ui.Mono(11), new Point(bx + bs.Width + Ui.S(8), (hh - bs.Height) / 2 + Ui.S(3)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, 0, hh - 1, W, hh - 1);

            // Hero
            int x = pad, y = hh + yOff + textY;
            TextRenderer.DrawText(g, "Snap it, mark it,", Ui.Medium(24), new Point(x, y), Theme.Ink, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, "share it with AI.", Ui.Medium(24), new Point(x, y + Ui.S(32)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            if (HotkeyText != null)
                TextRenderer.DrawText(g, "or press it anywhere", Ui.Sans(12), new Point(capture.Right + Ui.S(14), capture.Top + (capture.Height - Ui.S(16)) / 2), Theme.InkFaint, Theme.Surface, Ui.TextFlags);

            // Recent snips header
            int ly = openFolder.Top + (openFolder.Height - TextRenderer.MeasureText("RECENT SNIPS", Ui.Mono(11), Size.Empty, Ui.TextFlags).Height) / 2;
            TextRenderer.DrawText(g, "RECENT SNIPS", Ui.Mono(11), new Point(x, ly), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
            Size rs = TextRenderer.MeasureText("RECENT SNIPS", Ui.Mono(11), Size.Empty, Ui.TextFlags);
            if (snips.Count > 0)
                TextRenderer.DrawText(g, snips.Count.ToString(), Ui.Mono(11), new Point(x + rs.Width + Ui.S(8), ly), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, x, scroller.Top - Ui.S(8), x + ColW, scroller.Top - Ui.S(8));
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

        // 16px sliders icon for the Settings button
        public static void IconSliders(Graphics g, RectangleF r, Color c)
        {
            float k = r.Width / 16f;
            using (Pen p = new Pen(c, 1.25f * Ui.Scale))
            using (SolidBrush b = new SolidBrush(Theme.Surface))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                float[] ys = { 4.5f, 8f, 11.5f }, xs = { 10.5f, 5.5f, 9f };
                for (int i = 0; i < 3; i++)
                {
                    g.DrawLine(p, r.X + 2.5f * k, r.Y + ys[i] * k, r.X + 13.5f * k, r.Y + ys[i] * k);
                    RectangleF knob = new RectangleF(r.X + (xs[i] - 1.75f) * k, r.Y + (ys[i] - 1.75f) * k, 3.5f * k, 3.5f * k);
                    g.FillEllipse(b, knob);
                    g.DrawEllipse(p, knob);
                }
            }
        }
    }

    // Settings card: the main switches (they apply at once), the settings file, and updates.
    class SettingsDialog : Form
    {
        static SettingsDialog current;
        readonly List<LwSwitch> switches = new List<LwSwitch>();
        readonly LwButton close, editFile, openFolder, updateBtn;
        string updateLine = "";

        public static void Open(Form owner)
        {
            if (current != null && !current.IsDisposed) { current.Activate(); return; }
            current = new SettingsDialog(owner);
            current.Show(owner);
        }

        SettingsDialog(Form owner)
        {
            Text = "SnapNote settings";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            int w = Ui.S(400), h = Ui.S(420);
            Rectangle ob = owner != null ? owner.Bounds : Screen.PrimaryScreen.WorkingArea;
            Bounds = new Rectangle(ob.X + (ob.Width - w) / 2, ob.Y + Ui.S(70), w, h);

            close = new LwButton();
            close.Kind = LwButton.Kinds.Ghost;
            close.Icon = Ui.IconClose;
            close.Size = new Size(Ui.S(30), Ui.S(30));
            close.Location = new Point(w - Ui.S(16) - close.Width, Ui.S(14));
            close.Click += delegate { Close(); };
            Controls.Add(close);

            int y = Ui.S(64);
            Add("One paste for image and text", "SmartPaste", Program.Cfg.SmartPaste, delegate (bool v) { Program.Cfg.SmartPaste = v; }, ref y);
            Add("Keep every snip in Recent snips", "KeepHistory", Program.Cfg.KeepHistory, delegate (bool v) { Program.Cfg.KeepHistory = v; }, ref y);
            Add("Put the note inside the image", "NoteInImage", Program.Cfg.NoteInImage, delegate (bool v) { Program.Cfg.NoteInImage = v; }, ref y);
            Add("Little animations", "Animations", Program.Cfg.Animations, delegate (bool v) { Program.Cfg.Animations = v; }, ref y);
            Add("Look for updates automatically", "CheckForUpdates", Program.Cfg.CheckForUpdates, delegate (bool v) { Program.Cfg.CheckForUpdates = v; if (v) Updater.Check(false); }, ref y);

            editFile = Btn("Edit all settings", LwButton.Kinds.Secondary);
            editFile.Location = new Point(Ui.S(20), y + Ui.S(8));
            editFile.Click += delegate { Home.OpenPath(Program.Cfg.Path); };
            openFolder = Btn("Open snips folder", LwButton.Kinds.Ghost);
            openFolder.Location = new Point(editFile.Right + Ui.S(8), editFile.Top);
            openFolder.Click += delegate { try { Directory.CreateDirectory(Program.SaveDir()); } catch { } Home.OpenPath(Program.SaveDir()); };
            Controls.Add(editFile); Controls.Add(openFolder);

            updateBtn = Btn("Check for updates", LwButton.Kinds.Secondary);
            updateBtn.Click += delegate
            {
                if (Updater.Available != null) UpdateDialog.Open(Updater.Available);
                else { updateLine = "Checking ..."; Invalidate(); Updater.Check(true); }
            };
            Controls.Add(updateBtn);
            Updater.Changed += OnUpdateChanged;
            OnUpdateChanged();

            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            MouseDown += delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);   // drag the card by its background
            };
        }

        static LwButton Btn(string text, LwButton.Kinds kind)
        {
            LwButton b = new LwButton();
            b.Kind = kind;
            b.Text = text;
            b.Size = new Size(b.PreferredWidth(), Ui.S(30));
            return b;
        }

        void Add(string label, string key, bool value, Action<bool> apply, ref int y)
        {
            LwSwitch s = new LwSwitch();
            s.Text = label;
            s.Checked = value;
            s.Size = new Size(Width - Ui.S(48), Ui.S(26));
            s.Location = new Point(Ui.S(24), y);
            s.CheckedChanged += delegate { apply(s.Checked); Program.Cfg.Set(key, s.Checked ? "true" : "false"); };
            Controls.Add(s);
            switches.Add(s);
            y += Ui.S(36);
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
            updateBtn.Location = new Point(Width - Ui.S(24) - updateBtn.Width, Height - Ui.S(24) - updateBtn.Height - Ui.S(4));
            updateBtn.Invalidate();
            Invalidate();
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; }   // drop shadow
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.StyleWindow(Handle, Theme.Line);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Updater.Changed -= OnUpdateChanged;
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Line)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(g, "Settings", Ui.Medium(17), new Point(Ui.S(24), Ui.S(20)), Theme.Ink, Theme.Surface, Ui.TextFlags);

            int uy = updateBtn.Top - Ui.S(34);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, Ui.S(24), uy - Ui.S(18), Width - Ui.S(24), uy - Ui.S(18));
            TextRenderer.DrawText(g, "UPDATES", Ui.Mono(11), new Point(Ui.S(24), uy), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, "Version " + Program.Version, Ui.Medium(13), new Point(Ui.S(24), updateBtn.Top + Ui.S(-2)), Theme.Ink, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, updateLine, Ui.Sans(12), new Point(Ui.S(24), updateBtn.Top + Ui.S(18)),
                Updater.Available != null ? Theme.Ink : Theme.InkMuted, Theme.Surface, Ui.TextFlags);
        }
    }

    // The home window's line figure (Linework Figure rules): a screen board with four windows on it and a
    // dashed snip outline above. When the pointer comes over the top of the window, the outline glides to
    // the window nearest the pointer and settles onto it; that window lifts a little and its edges darken.
    // When the pointer leaves, everything springs back. On opening, the outline drops in once.
    // No idle loops: the timer only runs while something is moving or the pointer is over the zone.
    class SnipFigure : Control
    {
        public Func<Rectangle> Zone;                 // screen rectangle that counts as "over the figure"

        static readonly float[][] Blocks = {          // x, y, w, d on the board
            new float[] { 10, 10, 46, 30 }, new float[] { 64, 10, 50, 22 },
            new float[] { 64, 40, 50, 38 }, new float[] { 10, 48, 46, 30 } };
        const float BoardW = 124, BoardD = 88, BoardT = 5, BlockT = 3;
        static readonly float C30 = (float)Math.Cos(Math.PI / 6);

        // pose: ghost x, y, w, d, z, then the lift of each block
        readonly float[] x = new float[9], v = new float[9], t = new float[9];
        static readonly float[] Rest = { 30, 22, 64, 44, 40, 0, 0, 0, 0 };
        readonly Timer timer = new Timer();
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        long last;
        int picked = -1;
        bool over;

        public SnipFigure()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Array.Copy(Rest, x, 9); Array.Copy(Rest, t, 9);
            timer.Interval = 16;
            timer.Tick += delegate { Step(); };
        }

        public void Start() { last = clock.ElapsedMilliseconds; timer.Start(); }
        public void Stop() { timer.Stop(); }

        // The outline drops in from above once, when the window opens.
        public void DropIn()
        {
            Array.Copy(Rest, t, 9);
            Array.Copy(Rest, x, 9);
            if (Fx.On) { x[4] = 110; for (int i = 0; i < 9; i++) v[i] = 0; }
            Invalidate();
            Start();
        }

        // floor point (z = 0) to drawing units
        static PointF P(float px, float py, float pz) { return new PointF((px - py) * C30, (px + py) * 0.5f - pz); }

        // drawing bounds over every pose the figure can take, so the drawing never jumps
        static readonly RectangleF Frame = MakeFrame();
        static RectangleF MakeFrame()
        {
            List<PointF> all = new List<PointF>();
            foreach (float[] c in new float[][] { new float[] { 0, 0, 0 }, new float[] { BoardW, 0, 0 }, new float[] { 0, BoardD, 0 }, new float[] { BoardW, BoardD, 0 } })
            {
                all.Add(P(c[0], c[1], c[2]));
                all.Add(P(c[0], c[1], 64));
            }
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (PointF q in all) { x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y); }
            return RectangleF.FromLTRB(x0 - 4, y0 - 4, x1 + 4, y1 + 4);
        }

        void Aim()
        {
            Rectangle z = Zone != null ? Zone() : RectangleToScreen(ClientRectangle);
            Point m = Cursor.Position;
            Form f = FindForm();
            bool inside = z.Contains(m) && f != null && f.Visible && Form.ActiveForm == f;
            over = inside;
            if (!inside) { Array.Copy(Rest, t, 9); picked = -1; return; }
            // pointer to the board's floor plane
            Point lp = PointToClient(m);
            float k, ox, oy; Map(out k, out ox, out oy);
            float sx = (lp.X - ox) / k, sy = (lp.Y - oy) / k + BoardT;
            float a = sx / C30, b = 2 * sy;
            float fx = (a + b) / 2, fy = (b - a) / 2;
            int best = 0; double bd = double.MaxValue;
            for (int i = 0; i < Blocks.Length; i++)
            {
                double d = Math.Pow(fx - (Blocks[i][0] + Blocks[i][2] / 2), 2) + Math.Pow(fy - (Blocks[i][1] + Blocks[i][3] / 2), 2);
                if (d < bd) { bd = d; best = i; }
            }
            picked = best;
            float[] bl = Blocks[best];
            const float lift = 7f;
            t[0] = bl[0] - 4; t[1] = bl[1] - 4; t[2] = bl[2] + 8; t[3] = bl[3] + 8;
            t[4] = BoardT + BlockT + lift + 3;
            for (int i = 0; i < 4; i++) t[5 + i] = i == best ? lift : 0;
        }

        void Step()
        {
            long now = clock.ElapsedMilliseconds;
            float dt = Math.Min(0.032f, Math.Max(0.001f, (now - last) / 1000f));
            last = now;
            Aim();
            bool moving = false;
            if (!Fx.On)
            {
                for (int i = 0; i < 9; i++) { if (x[i] != t[i]) moving = true; x[i] = t[i]; v[i] = 0; }
                if (moving) Invalidate();
                return;
            }
            const float kk = 190f; float c = 2f * (float)Math.Sqrt(kk) * 0.72f;
            for (int i = 0; i < 9; i++)
            {
                float a = kk * (t[i] - x[i]) - c * v[i];
                v[i] += a * dt; x[i] += v[i] * dt;
                if (Math.Abs(t[i] - x[i]) > 0.01f || Math.Abs(v[i]) > 0.01f) moving = true;
                else { x[i] = t[i]; v[i] = 0; }
            }
            if (moving) Invalidate();
            // Keep polling only while the pointer is over the zone or something still moves.
            if (!moving && !over) { timer.Interval = 120; } else timer.Interval = 16;
        }

        void Map(out float k, out float ox, out float oy)
        {
            k = Math.Min(Width / Frame.Width, Height / Frame.Height);
            ox = (Width - Frame.Width * k) / 2 - Frame.X * k;
            oy = (Height - Frame.Height * k) / 2 - Frame.Y * k;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color pb = Parent != null ? Parent.BackColor : Theme.Surface;
            g.Clear(pb);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k, ox, oy; Map(out k, out ox, out oy);
            Color strong = Theme.Dark ? Theme.H("#7a7a84") : Theme.H("#9f9fa8");
            Color fine = Theme.Dark ? Theme.H("#4a4a52") : Theme.H("#c4c4cb");
            Color soft = Theme.Dark ? Theme.H("#2c2c32") : Theme.H("#e2e2e6");
            float sw = Math.Max(1f, 0.9f * Ui.Scale);
            Func<float, float, float, PointF> S = delegate (float px, float py, float pz) { PointF q = P(px, py, pz); return new PointF(ox + q.X * k, oy + q.Y * k); };

            Action<float, float, float, float, float, float, bool> Box = delegate (float bx, float by, float bz, float w, float d, float th, bool hot)
            {
                PointF[] left = { S(bx, by + d, bz), S(bx + w, by + d, bz), S(bx + w, by + d, bz + th), S(bx, by + d, bz + th) };
                PointF[] right = { S(bx + w, by, bz), S(bx + w, by + d, bz), S(bx + w, by + d, bz + th), S(bx + w, by, bz + th) };
                PointF[] top = { S(bx, by, bz + th), S(bx + w, by, bz + th), S(bx + w, by + d, bz + th), S(bx, by + d, bz + th) };
                using (Pen p = new Pen(hot ? Theme.InkMuted : strong, sw))
                using (SolidBrush face = new SolidBrush(Theme.Surface))
                using (SolidBrush shade = new SolidBrush(soft))
                {
                    p.LineJoin = LineJoin.Round;
                    g.FillPolygon(face, left); g.DrawPolygon(p, left);
                    g.FillPolygon(shade, right); g.DrawPolygon(p, right);
                    g.FillPolygon(face, top); g.DrawPolygon(p, top);
                }
            };

            Box(0, 0, 0, BoardW, BoardD, BoardT, false);
            // windows on the screen, back to front
            int[] order = { 0, 1, 3, 2 };
            foreach (int i in order)
            {
                float[] b = Blocks[i];
                float z = BoardT + x[5 + i];
                Box(b[0], b[1], z, b[2], b[3], BlockT, i == picked && x[5 + i] > 4f);
                using (Pen d = new Pen(fine, sw))
                {
                    d.StartCap = LineCap.Round; d.EndCap = LineCap.Round;
                    float tz = z + BlockT;
                    // a title bar and a few ruled lines on each window
                    g.DrawLine(d, S(b[0], b[1] + 6, tz), S(b[0] + b[2], b[1] + 6, tz));
                    int rows = (int)((b[3] - 12) / 7);
                    for (int r = 0; r < rows; r++)
                    {
                        float len = (b[2] - 12) * (r % 2 == 0 ? 0.8f : 0.55f);
                        g.DrawLine(d, S(b[0] + 6, b[1] + 12 + r * 7, tz), S(b[0] + 6 + len, b[1] + 12 + r * 7, tz));
                    }
                }
            }

            // the dashed snip outline, with crop marks on its top corners
            float gx = x[0], gy = x[1], gw = x[2], gd = x[3], gz = x[4], gt = 6;
            PointF[] lo = { S(gx, gy, gz), S(gx + gw, gy, gz), S(gx + gw, gy + gd, gz), S(gx, gy + gd, gz) };
            PointF[] hi = { S(gx, gy, gz + gt), S(gx + gw, gy, gz + gt), S(gx + gw, gy + gd, gz + gt), S(gx, gy + gd, gz + gt) };
            using (Pen d = new Pen(fine, sw))
            {
                d.DashPattern = new float[] { 3f / sw * Ui.Scale, 3f / sw * Ui.Scale };
                for (int i = 0; i < 4; i++) { g.DrawLine(d, lo[i], lo[(i + 1) % 4]); g.DrawLine(d, hi[i], hi[(i + 1) % 4]); g.DrawLine(d, lo[i], hi[i]); }
            }
            using (Pen m = new Pen(picked >= 0 ? Theme.InkMuted : strong, sw * 1.4f))
            {
                m.StartCap = LineCap.Round; m.EndCap = LineCap.Round; m.LineJoin = LineJoin.Round;
                float L = Math.Min(10, Math.Min(gw, gd) / 3);
                float tz = gz + gt;
                g.DrawLines(m, new PointF[] { S(gx, gy + L, tz), S(gx, gy, tz), S(gx + L, gy, tz) });
                g.DrawLines(m, new PointF[] { S(gx + gw - L, gy, tz), S(gx + gw, gy, tz), S(gx + gw, gy + L, tz) });
                g.DrawLines(m, new PointF[] { S(gx, gy + gd - L, tz), S(gx, gy + gd, tz), S(gx + L, gy + gd, tz) });
                g.DrawLines(m, new PointF[] { S(gx + gw - L, gy + gd, tz), S(gx + gw, gy + gd, tz), S(gx + gw, gy + gd - L, tz) });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // Grid of past snips (the PNGs in the save folder), newest first. Click one to preview it in SnapNote.
    class Snips : Control
    {
        class Item { public string Png, Note; public DateTime When; public Bitmap Thumb; public bool Tried; public int ForW; }

        readonly List<Item> items = new List<Item>();
        string loadedDir;
        DateTime loadedStamp;
        int hover = -1, cols = 1, tileW, tileH;
        public int FitH;   // height the grid can use without scrolling; Home sets it
        public event Action<string> Open;
        public int Count { get { return items.Count; } }
        public List<string> Paths() { List<string> l = new List<string>(); foreach (Item it in items) l.Add(it.Png); return l; }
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

        // Tiles grow to use the space: pick the fewest columns (largest tiles, up to 560 wide) that still
        // show every snip without scrolling. With more snips than fit, use ~240-wide tiles and scroll.
        public int Metrics(int width, out int c, out int w, out int th)
        {
            int gap = Ui.S(16);
            int avail = Math.Max(Ui.S(160), width - Ui.S(8));
            int n = items.Count;
            int maxCols = Math.Max(1, (avail + gap) / (Ui.S(220) + gap));
            int total;
            if (n > 0 && FitH > 0)
            {
                for (c = 1; c <= maxCols; c++)
                {
                    total = Grid(avail, c, n, out w, out th);
                    if (w > Ui.S(560)) continue;
                    if (total <= FitH) return total;
                }
            }
            c = Math.Min(maxCols, Math.Max(1, (avail + gap) / (Ui.S(240) + gap)));
            return Grid(avail, c, n, out w, out th);
        }

        static int Grid(int avail, int c, int n, out int w, out int th)
        {
            int gap = Ui.S(16);
            w = (avail - gap * (c - 1)) / c;
            th = (int)(w * 0.62f) + Ui.S(50);
            int rows = (n + c - 1) / c;
            return n == 0 ? Ui.S(140) : rows * (th + gap) + Ui.S(8);
        }

        public void Relayout()
        {
            int h = Metrics(Width, out cols, out tileW, out tileH);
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
                    if (!it.Tried || (it.Thumb != null && it.ForW < img.Width * 2 * 9 / 10))
                    {
                        // First paint, or the tile has grown since the thumbnail was made
                        if (it.Thumb != null) it.Thumb.Dispose();
                        it.Tried = true; it.ForW = img.Width * 2;
                        it.Thumb = MakeThumb(it.Png, img.Width * 2, img.Height * 2);
                    }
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
