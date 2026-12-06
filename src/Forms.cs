// MacroForge - settings, mouse tracker, path viewer, compiled-exe player, help, entry point
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace MacroForge
{
    class Settings
    {
        public Keys RecordKey = Keys.F8, PlayKey = Keys.F9, StopKey = Keys.F10;
        public bool RecMoves = true, RecClicks = true, RecKeys = true, RecWheel = true, RecTiming = true;
        public int MoveSample = 10;
        public bool MinimizeRecord, MinimizePlay, GameMode, AppendRecording, TopMost;
        public string LastFile = "";
        public bool ShowHotkeys = true;
        public bool DarkMode, CompactOnTop = true;
        public string Shortcuts = "";      // custom app shortcuts: "id:keys;id:keys"

        Dictionary<string, Keys> shortcutMap;
        Dictionary<string, Keys> ShortcutMap
        {
            get
            {
                if (shortcutMap != null) return shortcutMap;
                shortcutMap = new Dictionary<string, Keys>();
                foreach (var part in (Shortcuts ?? "").Split(';'))
                {
                    int c = part.IndexOf(':');
                    int v;
                    if (c > 0 && int.TryParse(part.Substring(c + 1), out v)) shortcutMap[part.Substring(0, c)] = (Keys)v;
                }
                return shortcutMap;
            }
        }

        public Keys GetShortcut(string id, Keys def)
        {
            Keys k;
            return ShortcutMap.TryGetValue(id, out k) ? k : def;
        }

        public void SetShortcut(string id, Keys k)
        {
            ShortcutMap[id] = k;
            var sb = new StringBuilder();
            foreach (var kv in ShortcutMap) sb.Append(kv.Key).Append(':').Append((int)kv.Value).Append(';');
            Shortcuts = sb.ToString();
        }

        public void ResetShortcuts() { Shortcuts = ""; shortcutMap = null; }

        static string FilePath
        {
            get
            {
                string app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string now = Path.Combine(Path.Combine(app, "Bindora"), "settings.ini");
                // bring over settings from when the app was called MacroForge
                string old = Path.Combine(Path.Combine(app, "MacroForge"), "settings.ini");
                try
                {
                    if (!File.Exists(now) && File.Exists(old))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(now));
                        File.Copy(old, now);
                    }
                }
                catch { }
                return now;
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var sb = new StringBuilder();
                foreach (var f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object v = f.GetValue(this);
                    string s;
                    if (v is bool) s = (bool)v ? "1" : "0";
                    else if (v is Keys) s = ((int)(Keys)v).ToString(CultureInfo.InvariantCulture);
                    else s = Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
                    sb.AppendLine(f.Name + "=" + s.Replace("\r", " ").Replace("\n", " "));
                }
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch { }
        }

        public static Settings Load()
        {
            var st = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return st;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    var f = typeof(Settings).GetField(line.Substring(0, eq), BindingFlags.Public | BindingFlags.Instance);
                    if (f == null) continue;
                    string v = line.Substring(eq + 1);
                    try
                    {
                        if (f.FieldType == typeof(bool)) f.SetValue(st, v == "1");
                        else if (f.FieldType == typeof(int)) f.SetValue(st, int.Parse(v, CultureInfo.InvariantCulture));
                        else if (f.FieldType == typeof(Keys)) f.SetValue(st, (Keys)int.Parse(v, CultureInfo.InvariantCulture));
                        else if (f.FieldType == typeof(string)) f.SetValue(st, v);
                    }
                    catch { }
                }
            }
            catch { }
            return st;
        }
    }

    class SettingsForm : Form
    {
        protected override void OnLoad(EventArgs e) { Theme.Apply(this); base.OnLoad(e); }

        public SettingsForm(Settings cfg)
        {
            Text = "Settings & hotkeys";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = SystemFonts.MessageBoxFont;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Padding(Ui.S(12)) };
            Func<string, Label> L = s => new Label { Text = s, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, Ui.S(6), Ui.S(10), 3) };
            var hRec = new HotkeyBox { Value = cfg.RecordKey };
            var hPlay = new HotkeyBox { Value = cfg.PlayKey };
            var hStop = new HotkeyBox { Value = cfg.StopKey };
            var nSample = new NumericUpDown { Minimum = 0, Maximum = 1000, Value = Math.Max(0, Math.Min(1000, cfg.MoveSample)), Width = Ui.S(80) };
            var cGame = new CheckBox { Text = "Game mode: send hardware scan codes (use if a game ignores keys)", Checked = cfg.GameMode, AutoSize = true };
            var cMinR = new CheckBox { Text = "Minimize this window while recording", Checked = cfg.MinimizeRecord, AutoSize = true };
            var cMinP = new CheckBox { Text = "Minimize this window while playing", Checked = cfg.MinimizePlay, AutoSize = true };

            int r = 0;
            var intro = new Label { Text = "Click a box and press the keys you want - any key, with Ctrl, Alt and / or Shift. These work in every program. (All other shortcuts can be changed in the Hotkeys panel.)", AutoSize = true, MaximumSize = new Size(Ui.S(420), 0) };
            t.Controls.Add(intro, 0, r);
            t.SetColumnSpan(intro, 2); r++;
            t.Controls.Add(L("Record / stop recording:"), 0, r); t.Controls.Add(hRec, 1, r); r++;
            t.Controls.Add(L("Play / stop playing:"), 0, r); t.Controls.Add(hPlay, 1, r); r++;
            t.Controls.Add(L("Stop everything:"), 0, r); t.Controls.Add(hStop, 1, r); r++;
            t.Controls.Add(L("Mouse move detail (ms):"), 0, r); t.Controls.Add(nSample, 1, r); r++;
            foreach (var c in new Control[] { cGame, cMinR, cMinP })
            {
                t.Controls.Add(c, 0, r); t.SetColumnSpan(c, 2); r++;
            }
            var bp = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = "OK", AutoSize = true };
            ok.Click += delegate
            {
                cfg.RecordKey = hRec.Value; cfg.PlayKey = hPlay.Value; cfg.StopKey = hStop.Value;
                cfg.MoveSample = (int)nSample.Value;
                cfg.GameMode = cGame.Checked; cfg.MinimizeRecord = cMinR.Checked; cfg.MinimizePlay = cMinP.Checked;
                DialogResult = DialogResult.OK;
            };
            bp.Controls.Add(cancel); bp.Controls.Add(ok);
            t.Controls.Add(bp, 0, r); t.SetColumnSpan(bp, 2);
            Controls.Add(t);
            CancelButton = cancel;
        }
    }

    /// <summary>Live mouse tracker: position, color, speed, distance, trail, logging.</summary>
    class TrackerForm : Form
    {
        protected override void OnLoad(EventArgs e) { Theme.Apply(this); base.OnLoad(e); }

        readonly Label lPos, lColor, lSpeed, lDist;
        readonly Panel swatch;
        readonly PictureBox canvas;
        readonly ListBox log;
        readonly CheckBox cTrail;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly List<Point> trail = new List<Point>();
        readonly List<Point> logged = new List<Point>();
        readonly Queue<KeyValuePair<long, Point>> recent = new Queue<KeyValuePair<long, Point>>();
        readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        Point last = new Point(int.MinValue, 0);
        double dist;
        const int HK_LOG = 50;
        public event Action<List<Point>, bool> InsertPoints;

        public TrackerForm()
        {
            Text = "Mouse tracker";
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Font = SystemFonts.MessageBoxFont;
            Size = new Size(Ui.S(340), Ui.S(560));
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - Ui.S(10), wa.Top + Ui.S(10));

            var p = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(Ui.S(8)) };
            var big = new Font(Font.FontFamily, Font.Size + 4, FontStyle.Bold);
            lPos = new Label { AutoSize = true, Font = big };
            swatch = new Panel { Width = Ui.S(28), Height = Ui.S(20), BorderStyle = BorderStyle.FixedSingle };
            lColor = new Label { AutoSize = true, Margin = new Padding(4, 3, 0, 0) };
            var colorRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            colorRow.Controls.Add(swatch); colorRow.Controls.Add(lColor);
            lSpeed = new Label { AutoSize = true };
            lDist = new Label { AutoSize = true };
            cTrail = new CheckBox { Text = "Draw movement trail", Checked = true, AutoSize = true };
            p.Controls.AddRange(new Control[] { lPos, colorRow, lSpeed, lDist, cTrail });

            canvas = new PictureBox { Dock = DockStyle.Top, Height = Ui.S(150), BackColor = Color.FromArgb(25, 28, 34) };
            canvas.Paint += Canvas_Paint;

            var bp = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(Ui.S(4)) };
            var bLog = new Button { Text = "Log position (F6)", AutoSize = true };
            bLog.Click += delegate { LogNow(); };
            var bMoves = new Button { Text = "Insert as moves", AutoSize = true };
            bMoves.Click += delegate { Raise(false); };
            var bClicks = new Button { Text = "Insert as clicks", AutoSize = true };
            bClicks.Click += delegate { Raise(true); };
            var bCopy = new Button { Text = "Copy", AutoSize = true };
            bCopy.Click += delegate
            {
                var sb = new StringBuilder();
                foreach (var o in log.Items) sb.AppendLine(o.ToString());
                if (sb.Length > 0) Clipboard.SetText(sb.ToString());
            };
            var bClear = new Button { Text = "Clear", AutoSize = true };
            bClear.Click += delegate { log.Items.Clear(); logged.Clear(); trail.Clear(); dist = 0; canvas.Invalidate(); };
            bp.Controls.AddRange(new Control[] { bLog, bMoves, bClicks, bCopy, bClear });

            log = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };

            Controls.Add(log);
            Controls.Add(bp);
            Controls.Add(canvas);
            Controls.Add(p);

            timer.Interval = 30;
            timer.Tick += delegate { Tick(); };
        }

        void Raise(bool clicks)
        {
            var h = InsertPoints;
            if (h != null) h(new List<Point>(logged), clicks);
        }

        void LogNow()
        {
            var pt = Input.Cursor();
            var c = ScreenUtil.PixelAt(pt.X, pt.Y);
            logged.Add(pt);
            log.Items.Add(pt.X + ", " + pt.Y + "   " + ScreenUtil.Hex(c));
            log.TopIndex = Math.Max(0, log.Items.Count - 1);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Hotkeys.Register(Handle, HK_LOG, Keys.F6);
            timer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            Native.UnregisterHotKey(Handle, HK_LOG);
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HK_LOG) { LogNow(); return; }
            base.WndProc(ref m);
        }

        void Tick()
        {
            var pt = Input.Cursor();
            long now = sw.ElapsedMilliseconds;
            if (last.X != int.MinValue && pt != last)
            {
                dist += Math.Sqrt(Math.Pow(pt.X - last.X, 2) + Math.Pow(pt.Y - last.Y, 2));
            }
            last = pt;
            recent.Enqueue(new KeyValuePair<long, Point>(now, pt));
            while (recent.Count > 0 && now - recent.Peek().Key > 250) recent.Dequeue();
            double speed = 0;
            if (recent.Count > 1)
            {
                var a = recent.Peek();
                double dt = (now - a.Key) / 1000.0;
                if (dt > 0) speed = Math.Sqrt(Math.Pow(pt.X - a.Value.X, 2) + Math.Pow(pt.Y - a.Value.Y, 2)) / dt;
            }
            Color c = ScreenUtil.PixelAt(pt.X, pt.Y);
            lPos.Text = "X " + pt.X + "   Y " + pt.Y;
            swatch.BackColor = c;
            lColor.Text = ScreenUtil.Hex(c) + "   (R " + c.R + ", G " + c.G + ", B " + c.B + ")";
            lSpeed.Text = "Speed: " + Math.Round(speed) + " px/s";
            lDist.Text = "Distance moved: " + Math.Round(dist) + " px";
            if (cTrail.Checked && (trail.Count == 0 || trail[trail.Count - 1] != pt))
            {
                trail.Add(pt);
                if (trail.Count > 600) trail.RemoveAt(0);
            }
            canvas.Invalidate();
        }

        void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var vs = ScreenUtil.Virtual;
            var area = canvas.ClientRectangle;
            area.Inflate(-6, -6);
            if (area.Width <= 0 || area.Height <= 0) return;
            float sc = Math.Min(area.Width / (float)vs.Width, area.Height / (float)vs.Height);
            float ox = area.X + (area.Width - vs.Width * sc) / 2, oy = area.Y + (area.Height - vs.Height * sc) / 2;
            foreach (var scr in Screen.AllScreens)
            {
                var b = scr.Bounds;
                var r = new RectangleF(ox + (b.X - vs.X) * sc, oy + (b.Y - vs.Y) * sc, b.Width * sc, b.Height * sc);
                using (var br = new SolidBrush(Color.FromArgb(45, 50, 60))) g.FillRectangle(br, r);
                g.DrawRectangle(Pens.Gray, r.X, r.Y, r.Width, r.Height);
            }
            if (trail.Count > 1)
            {
                var pts = new PointF[trail.Count];
                for (int i = 0; i < trail.Count; i++) pts[i] = new PointF(ox + (trail[i].X - vs.X) * sc, oy + (trail[i].Y - vs.Y) * sc);
                using (var pen = new Pen(Color.FromArgb(200, 90, 200, 255), 1.5f)) g.DrawLines(pen, pts);
            }
            foreach (var lp in logged)
            {
                float x = ox + (lp.X - vs.X) * sc, y = oy + (lp.Y - vs.Y) * sc;
                g.FillEllipse(Brushes.Orange, x - 3, y - 3, 6, 6);
            }
            if (last.X != int.MinValue)
            {
                float x = ox + (last.X - vs.X) * sc, y = oy + (last.Y - vs.Y) * sc;
                g.FillEllipse(Brushes.Red, x - 4, y - 4, 8, 8);
            }
        }
    }

    /// <summary>Draws the macro's mouse path over a screenshot, with a slider to scrub through steps.</summary>
    class PathViewer : Form
    {
        protected override void OnLoad(EventArgs e) { Theme.Apply(this); base.OnLoad(e); }

        readonly Macro macro;
        readonly Bitmap bg;
        readonly TrackBar bar;
        readonly Label info;
        readonly Panel view;

        public PathViewer(Macro m)
        {
            macro = m;
            Text = "Mouse path - " + m.Steps.Count + " steps";
            Font = SystemFonts.MessageBoxFont;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(Ui.S(1000), Ui.S(680));
            var hidden = ScreenPicker.HideAll();
            try { bg = ScreenUtil.Capture(ScreenUtil.Virtual); } finally { ScreenPicker.RestoreAll(hidden); }

            view = new DoubleBufferedPanel { Dock = DockStyle.Fill, BackColor = Color.Black };
            view.Paint += View_Paint;
            view.Resize += delegate { view.Invalidate(); };
            bar = new TrackBar { Dock = DockStyle.Bottom, Minimum = 0, Maximum = Math.Max(0, m.Steps.Count - 1), TickStyle = TickStyle.None };
            bar.Value = bar.Maximum;
            bar.ValueChanged += delegate { view.Invalidate(); };
            info = new Label { Dock = DockStyle.Bottom, Height = Ui.S(24), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Ui.S(6), 0, 0, 0) };
            info.Text = "Blue line = movement   Red dot = left button   Orange = right button   Green = start   Drag the slider to replay step by step.";
            Controls.Add(view);
            Controls.Add(bar);
            Controls.Add(info);
        }

        class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; } }

        protected override void OnFormClosed(FormClosedEventArgs e) { bg.Dispose(); base.OnFormClosed(e); }

        void View_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var vs = ScreenUtil.Virtual;
            var area = view.ClientRectangle;
            float sc = Math.Min(area.Width / (float)vs.Width, area.Height / (float)vs.Height);
            float ox = (area.Width - vs.Width * sc) / 2, oy = (area.Height - vs.Height * sc) / 2;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(bg, ox, oy, vs.Width * sc, vs.Height * sc);
            using (var dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(dim, ox, oy, vs.Width * sc, vs.Height * sc);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Point cur = Point.Empty;
            bool have = false;
            PointF prev = PointF.Empty;
            bool first = true;
            int upto = Math.Min(bar.Value, macro.Steps.Count - 1);
            using (var pen = new Pen(Color.FromArgb(220, 70, 160, 255), 2f))
            {
                for (int i = 0; i <= upto; i++)
                {
                    var s = macro.Steps[i];
                    if (!s.Enabled) continue;
                    bool moves = s.Type == StepType.MouseMove || s.Type == StepType.MouseButton || s.Type == StepType.MouseWheel;
                    if (!moves) continue;
                    if (s.PosMode == 0) { cur = new Point(s.X, s.Y); have = true; }
                    else if (s.PosMode == 1 && have) cur = new Point(cur.X + s.X, cur.Y + s.Y);
                    else continue;
                    var pt = new PointF(ox + (cur.X - vs.X) * sc, oy + (cur.Y - vs.Y) * sc);
                    if (first) { g.FillEllipse(Brushes.LimeGreen, pt.X - 5, pt.Y - 5, 10, 10); first = false; }
                    else if (pt != prev) g.DrawLine(pen, prev, pt);
                    prev = pt;
                    if (s.Type == StepType.MouseButton && s.Action != 3)
                    {
                        Brush b = s.Button == 1 ? Brushes.Orange : s.Button == 2 ? Brushes.Yellow : Brushes.Red;
                        g.FillEllipse(b, pt.X - 4, pt.Y - 4, 8, 8);
                    }
                }
            }
            if (!first)
            {
                g.DrawEllipse(Pens.White, prev.X - 6, prev.Y - 6, 12, 12);
            }
            using (var br = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
            {
                string t = "Up to step " + (upto + 1) + (upto >= 0 && upto < macro.Steps.Count ? ": " + macro.Steps[upto].Title() + "  " + macro.Steps[upto].Describe() : "");
                var sz = g.MeasureString(t, Font);
                g.FillRectangle(br, 6, 6, sz.Width + 10, sz.Height + 6);
                g.DrawString(t, Font, Brushes.White, 11, 9);
            }
        }
    }

    /// <summary>Window of an exported macro program (or "/play" from the command line):
    /// hotkeys (changeable, working in every program) to play and stop the macro, and light / dark mode.</summary>
    class PlayerForm : Form
    {
        const int HK_PLAY = 1, HK_STOP = 2;

        readonly Macro macro;
        readonly string name;
        Player player;
        Keys playKey, stopKey;
        bool dark, onTop = true;
        readonly Label lblStatus, lblInfo, lblWarn;
        readonly ListView hkList;
        readonly CheckBox cDark, cTop;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        string lastMsg = "", result = "", hotkeyProblem = "";
        Keys defPlay, defStop;

        // Compact mode of the full app: settings come from / go to Bindora's own settings,
        // and a button brings the full window back.
        readonly Settings appCfg;
        readonly Action restore;
        public bool Restoring;

        // per-program settings live next to Bindora's own settings
        string SettingsPath
        {
            get
            {
                string safe = name;
                foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
                return Path.Combine(Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bindora"), "Programs"), safe + ".ini");
            }
        }

        public PlayerForm(Macro m, string programName) : this(m, programName, null, null) { }

        public PlayerForm(Macro m, string programName, Settings cfg, Action restoreFull)
        {
            macro = m;
            appCfg = cfg;
            restore = restoreFull;
            name = string.IsNullOrEmpty(programName) ? "Macro" : programName;
            if (appCfg != null)
            {
                playKey = appCfg.PlayKey; stopKey = appCfg.StopKey;
                defPlay = Keys.F9; defStop = Keys.F10;
                dark = appCfg.DarkMode; onTop = appCfg.CompactOnTop;
            }
            else
            {
                playKey = defPlay = (Keys)m.PlayKey;
                stopKey = defStop = (Keys)m.StopKey;
                dark = m.Dark;
                LoadSettings();
            }
            Theme.Dark = dark;
            Input.ScanMode = m.GameMode;

            Text = name + " - Bindora";
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.White;
            TopMost = onTop;
            StartPosition = FormStartPosition.Manual;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var ic = Ui.AppIcon(); if (ic != null) Icon = ic;

            int w = Ui.S(330);
            var root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(Ui.S(14), Ui.S(12), Ui.S(14), Ui.S(12)) };

            var title = new Label { Text = name, AutoSize = true, MaximumSize = new Size(w, 0), Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = Color.FromArgb(33, 37, 41), Margin = new Padding(0) };
            lblInfo = new Label
            {
                Text = macro.Steps.Count + (macro.Steps.Count == 1 ? " step" : " steps") + (macro.Forever ? "  ·  repeats forever" : macro.Loops > 1 ? "  ·  repeats " + macro.Loops + " times" : "") +
                       (Math.Abs(macro.Speed - 1) > 0.001 ? "  ·  speed " + macro.Speed.ToString("0.##") + "×" : ""),
                AutoSize = true, ForeColor = Color.FromArgb(105, 112, 124), Margin = new Padding(0, Ui.S(2), 0, Ui.S(10)),
            };

            lblStatus = new Label { AutoSize = false, Width = w, Height = Ui.S(36), ForeColor = Color.FromArgb(33, 37, 41), Margin = new Padding(0, Ui.S(2), 0, Ui.S(4)) };
            lblWarn = new Label { AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Color.FromArgb(185, 60, 40), Margin = new Padding(0, 0, 0, Ui.S(8)), Visible = false };

            // hotkeys panel, same idea as the one in Bindora
            var hk = new Panel { Width = w, BackColor = Color.FromArgb(248, 249, 251), Padding = new Padding(Ui.S(8)), Margin = new Padding(0) };
            var hkTitle = new Label { Text = "HOTKEYS", Dock = DockStyle.Top, Height = Ui.S(20), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(90, 96, 108) };
            var hkNote = new Label { Text = "These work in every program. Double-click one to change it: any key, with Ctrl, Alt and / or Shift.", Dock = DockStyle.Top, Height = Ui.S(34), ForeColor = Color.FromArgb(95, 100, 110) };
            hkList = new ListView
            {
                Dock = DockStyle.Top, Height = Ui.S(46), View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.None, BorderStyle = BorderStyle.FixedSingle, Scrollable = false,
            };
            hkList.Columns.Add("Action", w - Ui.S(16) - Ui.S(130));
            hkList.Columns.Add("Keys", Ui.S(126));
            hkList.DoubleClick += delegate { ChangeHotkey(); };
            hkList.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { ChangeHotkey(); e.Handled = true; } };
            var hkButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(0, Ui.S(6), 0, 0) };
            var change = new Button { Text = "Change...", AutoSize = true };
            change.Click += delegate { if (hkList.SelectedIndices.Count == 0 && hkList.Items.Count > 0) hkList.Items[0].Selected = true; ChangeHotkey(); };
            var reset = new Button { Text = "Reset", AutoSize = true };
            reset.Click += delegate
            {
                playKey = defPlay; stopKey = defStop;
                SaveSettings(); RegisterKeys(); RefreshHotkeys();
            };
            hkButtons.Controls.Add(change);
            hkButtons.Controls.Add(reset);
            hk.Controls.Add(hkButtons);
            hk.Controls.Add(hkList);
            hk.Height = Ui.S(16) + hkList.Height + Ui.S(40);   // just the list and its buttons, no heading text

            var opts = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Ui.S(10), 0, 0) };
            cDark = new CheckBox { Text = "Dark mode", AutoSize = true, Checked = dark, Margin = new Padding(0, 0, Ui.S(18), 0) };
            cTop = new CheckBox { Text = "Always on top", AutoSize = true, Checked = onTop, Margin = new Padding(0) };
            cDark.CheckedChanged += delegate
            {
                dark = cDark.Checked; Theme.Dark = dark; SaveSettings();
                if (appCfg != null) Theme.ApplyAll(); else Theme.Apply(this);
                RefreshHotkeys();
            };
            cTop.CheckedChanged += delegate { onTop = cTop.Checked; TopMost = onTop; SaveSettings(); };
            opts.Controls.Add(cDark);
            opts.Controls.Add(cTop);

            // no name / step count / status text: just the hotkeys, to keep the window small.
            // The title bar shows the macro's name and whether it is playing.
            root.Controls.AddRange(new Control[] { lblWarn, hk, opts });
            if (restore != null)
            {
                var full = new Button
                {
                    Text = "  Restore Full Window", Image = Icons.Edit, TextImageRelation = TextImageRelation.ImageBeforeText,
                    Width = w, Height = Ui.S(32), Margin = new Padding(0, Ui.S(12), 0, 0),
                };
                full.Click += delegate { Restoring = true; Close(); };
                root.Controls.Add(full);
            }
            Controls.Add(root);

            RefreshHotkeys();
            timer.Interval = 150;
            timer.Tick += delegate { UpdateUi(); };
        }

        void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    int eq = line.IndexOf('='), v;
                    if (eq < 0) continue;
                    string k = line.Substring(0, eq), val = line.Substring(eq + 1);
                    if (k == "PlayKey" && int.TryParse(val, out v)) playKey = (Keys)v;
                    else if (k == "StopKey" && int.TryParse(val, out v)) stopKey = (Keys)v;
                    else if (k == "Dark") dark = val == "1";
                    else if (k == "OnTop") onTop = val == "1";
                }
            }
            catch { }
        }

        void SaveSettings()
        {
            if (appCfg != null)
            {
                appCfg.PlayKey = playKey; appCfg.StopKey = stopKey;
                appCfg.DarkMode = dark; appCfg.CompactOnTop = onTop;
                appCfg.Save();
                return;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath, "PlayKey=" + (int)playKey + "\r\nStopKey=" + (int)stopKey + "\r\nDark=" + (dark ? 1 : 0) + "\r\nOnTop=" + (onTop ? 1 : 0) + "\r\n");
            }
            catch { }
        }

        static string KeyText(Keys k) { return (k & Keys.KeyCode) == Keys.None ? "(none)" : Hotkeys.Text(k); }

        void RefreshHotkeys()
        {
            int sel = hkList.SelectedIndices.Count > 0 ? hkList.SelectedIndices[0] : -1;
            hkList.BeginUpdate();
            hkList.Items.Clear();
            foreach (var row in new[] { new KeyValuePair<string, Keys>("Play / Stop", playKey), new KeyValuePair<string, Keys>("Stop", stopKey) })
            {
                var it = new ListViewItem(row.Key);
                it.SubItems.Add(KeyText(row.Value));
                it.UseItemStyleForSubItems = false;
                it.SubItems[1].Font = new Font(hkList.Font, FontStyle.Bold);
                if ((row.Value & Keys.KeyCode) == Keys.None) it.SubItems[1].ForeColor = Color.Gray;
                hkList.Items.Add(it);
            }
            if (sel >= 0 && sel < hkList.Items.Count) hkList.Items[sel].Selected = true;
            hkList.EndUpdate();
        }

        void ChangeHotkey()
        {
            if (hkList.SelectedIndices.Count == 0) return;
            bool isPlay = hkList.SelectedIndices[0] == 0;
            Keys current = isPlay ? playKey : stopKey;
            Keys def = isPlay ? defPlay : defStop;
            Keys? chosen = HotkeyDialog.Ask(this, isPlay ? "Play / Stop" : "Stop", current, def, true);
            if (!chosen.HasValue || chosen.Value == current) return;
            Keys k = chosen.Value;
            Keys other = isPlay ? stopKey : playKey;
            if ((k & Keys.KeyCode) != Keys.None && k == other)
            {
                var r = MessageBox.Show(this, KeyText(k) + " is already used for \"" + (isPlay ? "Stop" : "Play / Stop") + "\".\n\nUse it here instead? (The other one will have no hotkey.)",
                    "Hotkey in use", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
                if (isPlay) stopKey = Keys.None; else playKey = Keys.None;
            }
            if (isPlay) playKey = k; else stopKey = k;
            SaveSettings();
            RegisterKeys();
            RefreshHotkeys();
        }

        void RegisterKeys()
        {
            var bad = new List<string>();
            if (!Hotkeys.Register(Handle, HK_PLAY, playKey)) bad.Add(KeyText(playKey));
            if (!Hotkeys.Register(Handle, HK_STOP, stopKey)) bad.Add(KeyText(stopKey));
            hotkeyProblem = bad.Count == 0 ? "" : string.Join(" and ", bad.ToArray()) + (bad.Count == 1 ? " is" : " are") +
                " already used by another program" + (appCfg != null ? "" : " (maybe Bindora)") + ". Pick another hotkey.";
            UpdateUi();
        }

        void StartPlaying()
        {
            if (player != null && player.IsRunning) return;
            if (macro.Steps.Count == 0) { result = "This macro has no steps."; UpdateUi(); return; }
            lastMsg = ""; result = "";
            var p = new Player();
            p.Status += delegate(string s) { lastMsg = s; };
            p.Finished += delegate
            {
                result = p.StoppedByUser ? "Stopped." : "Finished.";
                try { BeginInvoke(new Action(UpdateUi)); } catch { }
            };
            player = p;
            p.Start(macro, 0, int.MaxValue, null);
            UpdateUi();
        }

        void StopPlaying()
        {
            if (player != null && player.IsRunning) player.Stop();
        }

        void UpdateUi()
        {
            bool running = player != null && player.IsRunning;
            string text;
            if (running)
            {
                string w = player.Waiting;
                text = !string.IsNullOrEmpty(w) ? w : "Playing step " + (player.CurrentStep + 1) + " of " + macro.Steps.Count +
                    (macro.Forever ? "  (repeat " + player.CurrentLoop + ")" : macro.Loops > 1 ? "  (repeat " + player.CurrentLoop + " of " + macro.Loops + ")" : "");
                if (lastMsg.Length > 0) text += "\n" + lastMsg;
            }
            else
            {
                text = (result.Length > 0 ? result + " " : "") + ((playKey & Keys.KeyCode) != Keys.None
                    ? "Press " + KeyText(playKey) + " to play" + ((stopKey & Keys.KeyCode) != Keys.None ? ", " + KeyText(stopKey) + " to stop." : " or stop.")
                    : "Set a Play / Stop hotkey below to play the macro.");
            }
            if (lblStatus.Text != text) lblStatus.Text = text;
            string caption = name + (running ? " - Playing" : "") + " - Bindora";
            if (Text != caption) Text = caption;
            if (lblWarn.Text != hotkeyProblem) lblWarn.Text = hotkeyProblem;
            lblWarn.Visible = hotkeyProblem.Length > 0;
        }

        protected override void OnLoad(EventArgs e)
        {
            Theme.Apply(this);
            base.OnLoad(e);
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - Ui.S(12), wa.Bottom - Height - Ui.S(12));
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            // the window grows when a hotkey warning shows: keep all of it on screen
            if (!IsHandleCreated) return;
            var wa = Screen.FromControl(this).WorkingArea;
            if (Bottom > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - Height - Ui.S(12));
            if (Right > wa.Right) Left = Math.Max(wa.Left, wa.Right - Width - Ui.S(12));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RegisterKeys();
            timer.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HK_STOP) StopPlaying();
                else if (id == HK_PLAY) { if (player != null && player.IsRunning) StopPlaying(); else StartPlaying(); }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopPlaying();
            timer.Stop();
            Native.UnregisterHotKey(Handle, HK_PLAY);
            Native.UnregisterHotKey(Handle, HK_STOP);
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (restore != null) restore();
        }
    }

    static class HelpForm
    {
        const string HelpText =
@"BINDORA - USER GUIDE

RECORD AND PLAY
  F8   Start / stop recording (mouse moves, clicks, scrolling, keys and timing)
  F9   Play / stop playing
  F10  Stop everything
  These are the default keys. Change them in the Hotkeys panel on the right.

  Playback bar (under the toolbar):
    Speed     2 = twice as fast, 0.5 = half speed
    Repeat    how many times to play the whole macro, or tick Forever
    Delay between repeats    a pause between each repeat
    Start at  starts playing at a set time of day

  File > Export as Program (.exe) turns a macro into a stand-alone program.
  It opens a small player that plays and stops with its own hotkeys (they
  work in every program). Double-click a hotkey there to change it.

COMPACT MODE
  The Compact button on the toolbar (or Ctrl+Shift+M) shrinks Bindora to
  the small hotkey player window that exported programs use. Click ""Restore
  Full Window"" to get the editor back. Closing the small window closes
  Bindora.

DARK MODE
  Tools > Dark Mode, the moon button on the toolbar, or Ctrl+Shift+D.
  Exported programs start in the mode Bindora was in, and have their own
  Dark mode switch.

EDITING STEPS
  Double-click a step to change it. Right-click a step for more options.
  Undo Ctrl+Z, Redo Ctrl+Y, Cut Ctrl+X, Copy Ctrl+C, Paste Ctrl+V,
  Duplicate Ctrl+D, Delete Del, Select All Ctrl+A.
  Ctrl+Up / Ctrl+Down move the selected steps. Space turns a step on or off.
  The ""Delay"" column is how long to wait before that step runs.

HOTKEYS PANEL
  Lists every shortcut. Double-click one to change it: hold any of Ctrl,
  Alt and Shift (up to all three) and press another key. ""Reset All"" puts
  every shortcut back. Show or hide the panel with the Hotkeys button.

INSERTING STEPS (Insert menu, toolbar, or right-click > Insert Here)
  Mouse
    Click / Press / Hold   any button: click, double-click, press down,
                           release, hold for a time or until stopped,
                           repeat a set number of times or forever
    Move                   exact spot, offset (good for games), smooth glide
    Scroll                 up, down, left or right
  Keyboard
    Key Press / Hold / Repeat   any key, with Ctrl / Shift / Alt / Win:
                                press, press down, release, hold for a time
                                or until stopped, repeat or repeat forever
    Type Text              types out text for you
  Wait (Delay)             pauses for a set time
  Screen Detection
    Find Image on Screen   drag a box around what to look for. Choose what
                           happens when it is found (move to it, click it,
                           press a key, go to a label) and when it isn't
                           (go on, skip steps, go to a label, stop, start
                           over). ""Test now"" checks it right away.
    Check Pixel Color      one spot or a whole area
    Chase Nearest Enemy    see below
    Wait for Window        waits for a window with that title
  Flow Control
    Repeat Block           repeats the selected steps
    Run at the Same Time   the selected steps run on their own track while
                           the rest of the macro keeps going
    If Repeat Number Is    does something on a chosen pass of a repeat
    Label / Go to Label    jump around in the macro
    Stop Macro             ends the macro
  Open Program / Website   opens a program, file or web page

RUNNING TWO THINGS AT THE SAME TIME
  Select some steps and use Insert > Flow Control > Run at the Same Time.
  Those steps (between the teal lines) run alongside everything after the
  block. Example: key or click spam inside the block, and a Repeat block of
  W / A / S / D movement after it, so your character runs around spamming
  buttons. Stop ends every track and lets go of all held keys.

CHASE NEAREST ENEMY
  Insert > Screen Detection > Chase Nearest Enemy. Tell it what an enemy
  looks like: a picture (drag a box around one enemy or its name tag) or a
  color (for example a red health bar). It finds the enemy nearest your
  character and moves toward it by:
    - holding W / A / S / D (top-down or third-person games), or
    - turning the camera with the mouse and holding forward (3D games), or
    - clicking on the enemy (click-to-move games).
  When it is close enough it can attack (click, hold, or repeat a key).
  With ""Keep chasing"" on, it then goes after the next enemy.
  Tips: use ""Only inside an area"" to skip the game's menus and minimap, and
  raise ""Ignore things closer than"" if it chases your own name tag.

TRACKING MOVEMENT
  Tools > Mouse Tracker shows the live X / Y position, the color under the
  mouse, speed, distance and a trail. Log spots and insert them as steps.
  Tools > Mouse Path Viewer draws the macro's path, with a slider to replay it.
  Tools > Movement and Tools > Timing clean up recordings.

OPENING OLD MACROS
  File > Open reads Bindora (.mfm), Macro Recorder (.mcr) and TinyTask
  (.rec) files. Save turns them into .mfm. Anything that couldn't be
  converted shows up as a comment.

GAMES
  If a game ignores the keys, turn on Playback > Game Mode. Some games need
  Bindora to be run as administrator (right-click > Run as administrator).
  Some games don't allow macros or bots, so check the game's rules first.";

        public static void ShowHelp(IWin32Window owner)
        {
            var f = new Form
            {
                Text = "Bindora User Guide",
                Size = new Size(Ui.S(760), Ui.S(640)),
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                Font = SystemFonts.MessageBoxFont,
            };
            var tb = new TextBox
            {
                Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                Font = new Font(FontFamily.GenericMonospace, 9.5f), Text = HelpText.Replace("\r\n", "\n").Replace("\n", "\r\n"),
                BackColor = Color.White,
            };
            f.Controls.Add(tb);
            var ic = Ui.AppIcon(); if (ic != null) f.Icon = ic;
            Theme.Apply(f);
            f.Shown += delegate { tb.SelectionLength = 0; };
            f.Show(owner);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Native.MakeDpiAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Ui.Init();
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Something went wrong:\n" + e.Exception.Message, "Bindora", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            // Compiled macro .exe?
            string payload = Payload.ReadOwn();
            if (payload != null)
            {
                Application.Run(new PlayerForm(Macro.Parse(payload), Path.GetFileNameWithoutExtension(Application.ExecutablePath)));
                return;
            }

            string file = null;
            bool play = false;
            foreach (var a in args)
            {
                if (a.Equals("/play", StringComparison.OrdinalIgnoreCase) || a.Equals("-play", StringComparison.OrdinalIgnoreCase)) play = true;
                else file = a;
            }
            if (play && file != null && File.Exists(file))
            {
                Application.Run(new PlayerForm(Macro.Load(file), Path.GetFileNameWithoutExtension(file)));
                return;
            }
            var f = new MainForm();
            f.StartupFile = file;
            Application.Run(f);
        }
    }
}
