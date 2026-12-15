using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SnapNote
{
    // "About & how to use SnapNote": what it is, what it does, the steps, shortcuts and version, as one
    // scrolling Linework card. Opened from the Home window's How to use button, F1 there, and the tray menu.
    class GuideDialog : Form
    {
        static GuideDialog current;
        readonly LwButton close, source;
        readonly Panel scroller;
        readonly GuideView view;

        public static void Open(Form owner)
        {
            if (current != null && !current.IsDisposed) { current.Activate(); return; }
            current = new GuideDialog(owner);
            if (owner != null && owner.Visible) current.Show(owner); else current.Show();
            current.Activate();
        }

        GuideDialog(Form owner)
        {
            Text = "About SnapNote";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = owner == null || !owner.Visible;
            KeyPreview = true;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            int w = Ui.S(540), h = Ui.S(600);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Rectangle ob = owner != null && owner.Visible ? owner.Bounds : wa;
            h = Math.Min(h, wa.Height - Ui.S(40));
            Bounds = new Rectangle(ob.X + (ob.Width - w) / 2, Math.Max(wa.Y + Ui.S(20), ob.Y + Ui.S(50)), w, h);

            close = new LwButton();
            close.Kind = LwButton.Kinds.Ghost;
            close.Icon = Ui.IconClose;
            close.Size = new Size(Ui.S(30), Ui.S(30));
            close.Location = new Point(w - Ui.S(16) - close.Width, Ui.S(14));
            close.Click += delegate { Close(); };
            Controls.Add(close);

            source = new LwButton();
            source.Kind = LwButton.Kinds.Ghost;
            source.Text = "Source on GitHub";
            source.Size = new Size(source.PreferredWidth(), Ui.S(30));
            source.Location = new Point(w - Ui.S(20) - source.Width, h - Ui.S(14) - source.Height);
            source.Click += delegate { try { Process.Start("https://github.com/Srivar-Burla/SnapNote"); } catch { } };
            Controls.Add(source);

            scroller = new Panel();
            scroller.AutoScroll = true;
            scroller.BackColor = Theme.Surface;
            scroller.Bounds = new Rectangle(1, Ui.S(92), w - 2, h - Ui.S(92) - Ui.S(58));
            view = new GuideView();
            view.Width = scroller.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
            view.Location = new Point(0, 0);
            view.Measure();
            scroller.Controls.Add(view);
            Controls.Add(scroller);

            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.F1) Close(); };
            MouseDown += delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);   // drag the card by its background
            };
            Shown += delegate { scroller.Focus(); };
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Line)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            Font tf = Ui.Medium(20);
            TextRenderer.DrawText(g, "SnapNote", tf, new Point(Ui.S(24), Ui.S(18)), Theme.Ink, Theme.Surface, Ui.TextFlags);
            int tw = TextRenderer.MeasureText(g, "SnapNote", tf, Size.Empty, Ui.TextFlags).Width;
            TextRenderer.DrawText(g, "v" + Program.Version, Ui.Mono(11), new Point(Ui.S(24) + tw + Ui.S(8), Ui.S(26)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, "A friendlier snipping tool for talking to AI chats.", Ui.Sans(14), new Point(Ui.S(24), Ui.S(52)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);
            using (Pen p = new Pen(Theme.Line))
            {
                g.DrawLine(p, 0, scroller.Top - 1, Width, scroller.Top - 1);
                g.DrawLine(p, 0, scroller.Bottom, Width, scroller.Bottom);
            }
            TextRenderer.DrawText(g, "MIT licence. Free and open source.", Ui.Sans(12), new Point(Ui.S(24), source.Top + Ui.S(7)), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (current == this) current = null;
            base.OnFormClosed(e);
        }
    }

    // The guide's body: headings, short lines with a bold lead, numbered steps and a key table,
    // drawn with Linework's type and colours. Measure() sets the height so the panel can scroll.
    class GuideView : Control
    {
        enum Kind { Heading, Line, Step, Key }
        class Row { public Kind K; public string A, B; public int Y, H; }
        readonly List<Row> rows = new List<Row>();
        const TextFormatFlags Wrap = TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        public GuideView()
        {
            DoubleBuffered = true;
            BackColor = Theme.Surface;
            string hot = Home.HotkeyText ?? "the hotkey";

            Heading("What it does");
            Line("Captures part of the screen", "from anywhere with " + hot + ", from the tray icon, or with Capture in the SnapNote window.");
            Line("Lets you mark it up:", "highlights and arrows, each with a numbered comment bubble, plus an optional question for the whole picture.");
            Line("Pastes it all into any AI chat with one Ctrl+V:", "the marked-up picture first, then your question and a numbered list of your comments.");
            Line("Or saves it", "as a PNG plus a .txt note in Pictures\\SnapNote. Everything stays on this PC.");

            Heading("How to use it");
            Step("1", "Capture.", "Press " + hot + " anywhere, or click Capture. The screen freezes: drag to select an area, Enter for the whole screen, Esc to cancel.");
            Step("2", "Highlight.", "Drag on the picture to draw a highlight, then type a comment in its bubble. Enter finishes it; Shift+Enter adds a line.");
            Step("3", "Point.", "Arrow (Alt+A) draws an arrow with its own bubble. Pull its middle node to curve it, or an end node for a double bend.");
            Step("4", "Ask.", "Type your overall question in the box at the bottom (optional). The dots pick the colour.");
            Step("5", "Share.", "Copy for chat, then click into your AI chat and press Ctrl+V once. Or Copy image only, or Save.");

            Heading("Shortcuts");
            Key(hot, "Capture (anywhere)");
            Key("Enter", "Whole screen (while selecting); finish a comment");
            Key("Esc", "Cancel");
            Key("Alt+A", "Arrow");
            Key("Ctrl+Enter", "Copy for chat");
            Key("Ctrl+Shift+C", "Copy image only");
            Key("Ctrl+S", "Save as PNG + note");
            Key("Ctrl+Z", "Undo the last mark");
            Key("Ctrl+,", "Settings (in the SnapNote window)");
            Key("F1", "This guide (in the SnapNote window)");

            Heading("Good to know");
            Line("Click a bubble", "to edit it, drag it to move it, or click its × to remove the mark.");
            Line("Put note inside the image", "(in Settings) writes your question as a caption under the picture, so a plain paste carries everything.");
            Line("Recent snips", "in the SnapNote window are your last copies and saves; click one to preview it.");
            Line("Updates", "come from GitHub Releases. Settings › Check for updates looks right now.");
        }

        void Heading(string s) { rows.Add(new Row { K = Kind.Heading, A = s.ToUpperInvariant() }); }
        void Line(string lead, string rest) { rows.Add(new Row { K = Kind.Line, A = lead, B = rest }); }
        void Step(string n, string lead, string rest) { rows.Add(new Row { K = Kind.Step, A = n, B = lead + " " + rest }); }
        void Key(string k, string what) { rows.Add(new Row { K = Kind.Key, A = k, B = what }); }

        int Pad { get { return Ui.S(24); } }
        int KeyCol { get { return Ui.S(120); } }
        int StepCol { get { return Ui.S(32); } }

        public void Measure()
        {
            int y = Ui.S(4), tw = Width - 2 * Pad;
            using (Graphics g = CreateGraphics())
            {
                foreach (Row r in rows)
                {
                    if (r.K == Kind.Heading) { y += Ui.S(14); r.Y = y; r.H = Ui.S(18); y += r.H + Ui.S(8); continue; }
                    string text = r.K == Kind.Line ? r.A + " " + r.B : r.B;
                    int indent = r.K == Kind.Key ? KeyCol : r.K == Kind.Step ? StepCol : 0;
                    Size sz = TextRenderer.MeasureText(g, text, Ui.Sans(13), new Size(tw - indent, int.MaxValue), Wrap);
                    r.Y = y; r.H = Math.Max(sz.Height, Ui.S(20));
                    y += r.H + (r.K == Kind.Key ? Ui.S(6) : Ui.S(10));
                }
            }
            Height = y + Ui.S(12);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int tw = Width - 2 * Pad;
            foreach (Row r in rows)
            {
                switch (r.K)
                {
                    case Kind.Heading:
                        TextRenderer.DrawText(g, r.A, Ui.Mono(11), new Point(Pad, r.Y), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
                        break;
                    case Kind.Line:
                        // Bold lead, then the rest, wrapped as one paragraph: draw the whole line muted, then the lead over it in ink.
                        TextRenderer.DrawText(g, r.A + " " + r.B, Ui.Sans(13), new Rectangle(Pad, r.Y, tw, r.H), Theme.InkMuted, Theme.Surface, Wrap);
                        TextRenderer.DrawText(g, r.A, Ui.Sans(13), new Point(Pad, r.Y), Theme.Ink, Theme.Surface, Ui.TextFlags);
                        break;
                    case Kind.Step:
                        int d = Ui.S(22);
                        using (Pen p = new Pen(Theme.LineControl, 1f)) g.DrawEllipse(p, Pad, r.Y - Ui.S(1), d, d);
                        TextRenderer.DrawText(g, r.A, Ui.Mono(11), new Rectangle(Pad, r.Y - Ui.S(1), d + 1, d + 1), Theme.InkMuted, Theme.Surface,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                        TextRenderer.DrawText(g, r.B, Ui.Sans(13), new Rectangle(Pad + StepCol, r.Y, tw - StepCol, r.H), Theme.Ink, Theme.Surface, Wrap);
                        break;
                    case Kind.Key:
                        Font kf = Ui.Mono(12);
                        Size ks = TextRenderer.MeasureText(g, r.A, kf, Size.Empty, Ui.TextFlags);
                        Rectangle chip = new Rectangle(Pad, r.Y, ks.Width + Ui.S(12), Ui.S(20));
                        using (GraphicsPath gp = Ui.Round(chip, Ui.S(4)))
                        {
                            using (SolidBrush b = new SolidBrush(Theme.Sunken)) g.FillPath(b, gp);
                            using (Pen p = new Pen(Theme.Line)) g.DrawPath(p, gp);
                        }
                        TextRenderer.DrawText(g, r.A, kf, new Point(chip.X + Ui.S(6), chip.Y + (chip.Height - ks.Height) / 2), Theme.Ink, Theme.Sunken, Ui.TextFlags);
                        TextRenderer.DrawText(g, r.B, Ui.Sans(13), new Rectangle(Pad + KeyCol, r.Y + Ui.S(1), tw - KeyCol, r.H), Theme.InkMuted, Theme.Surface, Wrap);
                        break;
                }
            }
        }
    }
}
