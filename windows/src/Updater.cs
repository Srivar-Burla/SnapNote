using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SnapNote
{
    // In-app updates. SnapNote asks GitHub for the newest release of the SnapNote repository, and
    // "Update now" downloads that release's source, swaps the files in this folder and runs setup.bat
    // again, then starts the new SnapNote. settings.ini and your saved notes are never touched.
    static class Updater
    {
        public const string Repo = "Srivar-Burla/SnapNote";
        const string Agent = "SnapNote-Updater";

        public class Release
        {
            public string Version, Tag, Notes, PageUrl, ZipUrl;
        }

        public static Release Available;     // newer than this copy, or null
        public static event Action Changed;   // Available changed (UI thread)
        public static Action QuitApp;
        public static DateTime LastChecked = DateTime.MinValue;         // set by the tray app: quits SnapNote cleanly

        static Control ui;                    // marshals results back to the UI thread
        static System.Windows.Forms.Timer daily;
        static bool checking;

        // Start the automatic checks: shortly after launch, then once a day.
        public static void Init()
        {
            ui = new Control();
            IntPtr h = ui.Handle;   // creates the window, so BeginInvoke works
            ReportLastUpdate();
            if (!Program.Cfg.CheckForUpdates) return;
            System.Windows.Forms.Timer first = new System.Windows.Forms.Timer();
            first.Interval = 4000;
            first.Tick += delegate { first.Stop(); first.Dispose(); Check(false); };
            first.Start();
            daily = new System.Windows.Forms.Timer();
            daily.Interval = 6 * 60 * 60 * 1000;   // every 6 hours; GitHub is asked at most 4 times a day
            daily.Tick += delegate { Check(false); };
            daily.Start();
        }

        // manual = the person chose "Check for updates", so always say what happened.
        public static void Check(bool manual)
        {
            if (checking) return;
            checking = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Release r = null; string err = null;
                bool none = false;
                try { r = Latest(); }
                catch (Exception ex)
                {
                    // 404: the repository has no published release yet, so there is nothing newer.
                    WebException wex = ex as WebException;
                    HttpWebResponse hr = wex != null ? wex.Response as HttpWebResponse : null;
                    if (hr != null && hr.StatusCode == HttpStatusCode.NotFound) none = true;
                    else { err = ex.Message; Log("check failed: " + ex.Message); }
                }
                ui.BeginInvoke((MethodInvoker)delegate
                {
                    checking = false;
                    if (err != null)
                    {
                        if (Changed != null) Changed();
                        if (manual) Toast.Show("Could not check for updates", "GitHub didn't answer. Check your internet connection and try again.", 6000, true);
                        return;
                    }
                    LastChecked = DateTime.Now;
                    if (none) r = null;
                    bool newer = r != null && Compare(r.Version, Program.Version) > 0;
                    bool wasNew = Available == null || (newer && Available.Version != r.Version);
                    Available = newer ? r : null;
                    if (Changed != null) Changed();
                    if (newer && manual) UpdateDialog.Open(r);
                    else if (newer && (wasNew || r.Version != notifiedVersion || DateTime.Now - notifiedAt > TimeSpan.FromHours(20)))
                        Announce(r);
                    else if (manual)
                        Toast.Show("SnapNote is up to date", "You have the newest version, " + Program.Version + ".", 4500, false);
                });
            });
        }

        // Tell the person about a new version without being asked: a card in the corner they can click,
        // and the update card itself the next time the home window opens. Repeated at most once a day.
        static string notifiedVersion, cardVersion;
        static DateTime notifiedAt = DateTime.MinValue;
        public static Func<bool> Busy;        // set by the tray app: true while capturing or editing

        static void Announce(Release r)
        {
            notifiedVersion = r.Version;
            notifiedAt = DateTime.Now;
            if (Home.IsOpen && (Busy == null || !Busy())) { ShowCardOnce(); return; }
            Toast.Show("SnapNote " + r.Version + " is ready", "Click here to see what's new and update. It takes about a minute.", 20000, false,
                delegate { if (Available != null) { cardVersion = Available.Version; UpdateDialog.Open(Available); } });
        }

        // Called when the home window opens: shows the update card once per version.
        public static void ShowCardOnce()
        {
            if (Available == null || cardVersion == Available.Version) return;
            if (Busy != null && Busy()) return;
            cardVersion = Available.Version;
            UpdateDialog.Open(Available);
        }

        // Called when the home window opens: check again if the last check is over an hour old.
        public static void CheckIfStale()
        {
            if (!Program.Cfg.CheckForUpdates || ui == null) return;
            if (DateTime.Now - LastChecked > TimeSpan.FromHours(1)) Check(false);
        }

        static WebClient Client()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
            WebClient wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = Agent;
            wc.Encoding = Encoding.UTF8;
            return wc;
        }

        static Release Latest()
        {
            string json;
            using (WebClient wc = Client())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                json = wc.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest");
            }
            Dictionary<string, object> d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            Release r = new Release();
            r.Tag = Str(d, "tag_name");
            r.Version = Clean(r.Tag);
            r.Notes = Str(d, "body");
            r.PageUrl = Str(d, "html_url");
            r.ZipUrl = Str(d, "zipball_url");
            if (string.IsNullOrEmpty(r.Version) || string.IsNullOrEmpty(r.ZipUrl)) throw new Exception("release has no version or source");
            return r;
        }

        static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }

        // "v0.4" -> "0.4"; "0.4-beta" -> "0.4"
        public static string Clean(string tag)
        {
            string t = (tag ?? "").Trim();
            if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t.Substring(1);
            int dash = t.IndexOfAny(new char[] { '-', '+', ' ' });
            return dash >= 0 ? t.Substring(0, dash) : t;
        }

        public static int Compare(string a, string b)
        {
            string[] x = Clean(a).Split('.'), y = Clean(b).Split('.');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = 0, q = 0;
                if (i < x.Length) int.TryParse(x[i], out p);
                if (i < y.Length) int.TryParse(y[i], out q);
                if (p != q) return p.CompareTo(q);
            }
            return 0;
        }

        static string PendingFile { get { return Path.Combine(Program.Dir, "update-pending.txt"); } }
        static string LogFile { get { return Path.Combine(Program.Dir, "update.log"); } }

        public static void Log(string line)
        {
            try { File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  SnapNote " + Program.Version + ": " + line + Environment.NewLine); } catch { }
        }

        // After a restart, say whether the update went in.
        static void ReportLastUpdate()
        {
            try
            {
                if (!File.Exists(PendingFile)) return;
                string want = File.ReadAllText(PendingFile).Trim();
                File.Delete(PendingFile);
                if (Compare(Program.Version, want) >= 0)
                    Toast.Show("Updated to SnapNote " + Program.Version, "Your settings and saved notes are unchanged.", 6000, false);
                else
                    Toast.Show("The update didn't finish", "SnapNote " + Program.Version + " is still installed. update.log in the SnapNote folder says why.", 10000, true);
            }
            catch { }
        }

        // Download the release, then hand over to a small script that waits for SnapNote to quit,
        // swaps the files, rebuilds and starts the new version (or puts the old one back if the build fails).
        // progress and done are called on the UI thread; done(null) means SnapNote is about to quit.
        public static void Install(Release r, Action<string> progress, Action<string> done)
        {
            string dir = Program.Dir.TrimEnd('\\') + "\\";
            try
            {
                string probe = Path.Combine(dir, ".write-test");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
            }
            catch
            {
                done("SnapNote can't write to its folder (" + dir + "). Move the folder somewhere you can edit, or update by hand.");
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                string fail = null;
                string script = null;
                try
                {
                    string work = Path.Combine(Path.GetTempPath(), "SnapNote-update-" + r.Version + "-" + DateTime.Now.ToString("HHmmss"));
                    Directory.CreateDirectory(work);
                    string zip = Path.Combine(work, "source.zip");
                    ui.BeginInvoke((MethodInvoker)delegate { progress("Downloading SnapNote " + r.Version + " ..."); });
                    using (WebClient wc = Client()) wc.DownloadFile(r.ZipUrl, zip);

                    ui.BeginInvoke((MethodInvoker)delegate { progress("Unpacking ..."); });
                    string src = Path.Combine(work, "src");
                    ZipFile.ExtractToDirectory(zip, src);
                    string win = null;
                    foreach (string top in Directory.GetDirectories(src))
                        if (File.Exists(Path.Combine(top, "windows", "setup.bat"))) win = Path.Combine(top, "windows");
                    if (win == null || !Directory.Exists(Path.Combine(win, "src")))
                        throw new Exception("the download has no windows\\setup.bat");

                    script = Path.Combine(work, "update.cmd");
                    File.WriteAllText(script, Script(dir, win, Path.Combine(work, "backup"), Process.GetCurrentProcess().Id), Encoding.Default);
                    File.WriteAllText(PendingFile, r.Version);
                    Log("downloaded " + r.Tag + " to " + work);
                }
                catch (Exception ex)
                {
                    fail = "The download didn't work (" + ex.Message + "). Nothing was changed. Try again later.";
                    Log("install failed: " + ex.Message);
                }
                ui.BeginInvoke((MethodInvoker)delegate
                {
                    if (fail != null) { done(fail); return; }
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"\"" + script + "\"\"");
                        psi.UseShellExecute = false;
                        psi.CreateNoWindow = true;
                        psi.WindowStyle = ProcessWindowStyle.Hidden;
                        psi.WorkingDirectory = Path.GetDirectoryName(script);
                        Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        try { File.Delete(PendingFile); } catch { }
                        done("SnapNote couldn't start the installer (" + ex.Message + "). Nothing was changed.");
                        return;
                    }
                    progress("Installing. SnapNote will restart in a few seconds ...");
                    done(null);
                });
            });
        }

        static string Script(string app, string win, string bak, int pid)
        {
            // Runs hidden. Everything it prints goes to update.log in the SnapNote folder.
            return
"@echo off\r\n" +
"setlocal\r\n" +
"set \"APP=" + app + "\"\r\n" +
"set \"NEW=" + win + "\"\r\n" +
"set \"BAK=" + bak + "\"\r\n" +
"call :main >> \"%APP%update.log\" 2>&1\r\n" +
"exit /b\r\n" +
"\r\n" +
":main\r\n" +
"echo %date% %time%  installer: waiting for SnapNote to quit\r\n" +
"set /a n=0\r\n" +
":wait\r\n" +
"tasklist /FI \"PID eq " + pid + "\" /NH 2>nul | find \" " + pid + " \" >nul\r\n" +
"if errorlevel 1 goto gone\r\n" +
"set /a n+=1\r\n" +
"if %n% GEQ 30 taskkill /PID " + pid + " /F >nul 2>&1\r\n" +
"ping -n 2 127.0.0.1 >nul\r\n" +
"goto wait\r\n" +
":gone\r\n" +
"echo backing up the current version to %BAK%\r\n" +
"robocopy \"%APP%src\" \"%BAK%\\src\" /E /NFL /NDL /NJH /NJS /NP >nul\r\n" +
"robocopy \"%APP%.\" \"%BAK%\" *.bat *.md SnapNote.exe /NFL /NDL /NJH /NJS /NP >nul\r\n" +
"echo copying the new files\r\n" +
"robocopy \"%NEW%\\src\" \"%APP%src\" /MIR /NFL /NDL /NJH /NJS /NP\r\n" +
"if errorlevel 8 goto restore\r\n" +
"robocopy \"%NEW%\" \"%APP%.\" /NFL /NDL /NJH /NJS /NP\r\n" +
"if errorlevel 8 goto restore\r\n" +
"echo building\r\n" +
"set SNAPNOTE_UNATTENDED=1\r\n" +
"call \"%APP%setup.bat\"\r\n" +
"if errorlevel 1 goto restore\r\n" +
"if not exist \"%APP%SnapNote.exe\" goto restore\r\n" +
"echo %date% %time%  installer: done, starting SnapNote\r\n" +
"start \"\" \"%APP%SnapNote.exe\" --quiet\r\n" +
"exit /b 0\r\n" +
"\r\n" +
":restore\r\n" +
"echo %date% %time%  installer: the update failed, putting the previous version back\r\n" +
"robocopy \"%BAK%\\src\" \"%APP%src\" /MIR /NFL /NDL /NJH /NJS /NP >nul\r\n" +
"robocopy \"%BAK%\" \"%APP%.\" *.bat *.md SnapNote.exe /NFL /NDL /NJH /NJS /NP >nul\r\n" +
"start \"\" \"%APP%SnapNote.exe\" --quiet\r\n" +
"exit /b 1\r\n";
        }
    }

    // "SnapNote 0.4 is ready" card: what's new, then Update now / Later.
    class UpdateDialog : Form
    {
        static UpdateDialog current;
        readonly Updater.Release rel;
        readonly TextBox notes;
        readonly LwButton update, later, page;
        string status = "";
        bool busy, isError;

        public static void Open(Updater.Release r)
        {
            if (current != null && !current.IsDisposed) { current.Activate(); return; }
            current = new UpdateDialog(r);
            current.Show();
        }

        UpdateDialog(Updater.Release r)
        {
            rel = r;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Ui.Scale = Native.DpiScaleAt(wa.X + wa.Width / 2, wa.Y + wa.Height / 2);
            Text = "Update SnapNote";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = true;
            TopMost = true;
            KeyPreview = true;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            try { Icon = Icons.App(); } catch { }

            int w = Ui.S(460), h = Ui.S(400);
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);

            notes = new TextBox();
            notes.Multiline = true;
            notes.ReadOnly = true;
            notes.ScrollBars = ScrollBars.None;
            notes.BorderStyle = BorderStyle.None;
            notes.BackColor = Theme.Sunken;
            notes.ForeColor = Theme.Ink;
            notes.Font = Ui.Sans(13);
            notes.TabStop = false;
            string body = string.IsNullOrEmpty(r.Notes) ? "No notes for this release." : r.Notes.Trim();
            notes.Text = body.Replace("\r\n", "\n").Replace("\n", "\r\n");
            notes.Bounds = new Rectangle(Ui.S(36), Ui.S(108), w - Ui.S(72), Ui.S(150));
            if (notes.Lines.Length > 7 || notes.Text.Length > 420) notes.ScrollBars = ScrollBars.Vertical;
            Controls.Add(notes);

            update = Button("Update now", LwButton.Kinds.Primary);
            later = Button("Later", LwButton.Kinds.Secondary);
            page = Button("Release page", LwButton.Kinds.Ghost);
            int by = h - Ui.S(24) - Ui.S(32);
            update.Location = new Point(w - Ui.S(24) - update.Width, by);
            later.Location = new Point(update.Left - Ui.S(8) - later.Width, by);
            page.Location = new Point(Ui.S(16), by);
            update.Click += delegate { Start(); };
            later.Click += delegate { Close(); };
            page.Click += delegate { try { Process.Start(new ProcessStartInfo(rel.PageUrl) { UseShellExecute = true }); } catch { } };
            Controls.AddRange(new Control[] { update, later, page });
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && !busy) Close(); };
            MouseDown += delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);   // drag the card by its background
            };
        }

        LwButton Button(string text, LwButton.Kinds kind)
        {
            LwButton b = new LwButton();
            b.Kind = kind;
            b.Text = text;
            b.Size = new Size(b.PreferredWidth(), Ui.S(32));
            return b;
        }

        void Start()
        {
            if (busy) return;
            busy = true; isError = false;
            update.Enabled = later.Enabled = false;
            Updater.Install(rel,
                delegate (string p) { status = p; Invalidate(); },
                delegate (string err)
                {
                    if (err == null)
                    {
                        // The installer waits for this process to end.
                        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                        t.Interval = 700;
                        t.Tick += delegate { t.Stop(); if (Updater.QuitApp != null) Updater.QuitApp(); else Application.Exit(); };
                        t.Start();
                        return;
                    }
                    busy = false; isError = true;
                    status = err;
                    update.Enabled = later.Enabled = true;
                    update.Text = "Try again";
                    update.Size = new Size(update.PreferredWidth(), update.Height);
                    update.Left = Width - Ui.S(24) - update.Width;
                    later.Left = update.Left - Ui.S(8) - later.Width;
                    Invalidate();
                });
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

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            try { Native.SetForegroundWindow(Handle); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Line)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

            Logo.Draw(g, new RectangleF(Ui.S(24), Ui.S(24), Ui.S(32), Ui.S(32)), 1f, false, Theme.Dark);
            TextRenderer.DrawText(g, "SnapNote " + rel.Version + " is ready", Ui.Medium(17), new Point(Ui.S(68), Ui.S(22)), Theme.Ink, Theme.Surface, Ui.TextFlags);
            TextRenderer.DrawText(g, "You have " + Program.Version + ". Updating takes about 10 seconds.", Ui.Sans(13), new Point(Ui.S(68), Ui.S(46)), Theme.InkMuted, Theme.Surface, Ui.TextFlags);

            TextRenderer.DrawText(g, "WHAT'S NEW", Ui.Mono(11), new Point(Ui.S(24), Ui.S(84)), Theme.InkFaint, Theme.Surface, Ui.TextFlags);
            RectangleF box = new RectangleF(notes.Left - Ui.S(12), notes.Top - Ui.S(10), notes.Width + Ui.S(24), notes.Height + Ui.S(20));
            using (SolidBrush b = new SolidBrush(Theme.Sunken))
            using (GraphicsPath gp = Ui.Round(box, Ui.S(8)))
                g.FillPath(b, gp);

            string line = string.IsNullOrEmpty(status) ? "Your settings and saved notes stay as they are." : status;
            Rectangle sr = new Rectangle(Ui.S(24), Ui.S(282), Width - Ui.S(48), Ui.S(40));
            TextRenderer.DrawText(g, line, Ui.Sans(13), sr, isError ? Theme.Danger : Theme.InkMuted, Theme.Surface, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }
}
