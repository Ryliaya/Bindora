// MacroForge - main window
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MacroForge
{
    partial class MainForm : Form
    {
        readonly Settings cfg = Settings.Load();
        Macro macro = new Macro();
        string filePath;
        bool dirty;
        readonly Recorder rec = new Recorder();
        Player player;

        ListView lv;
        NumericUpDown nSpeed, nLoops, nLoopDelay;
        CheckBox cForever, cStartAt;
        DateTimePicker dtStart;
        ToolStripStatusLabel stStatus, stPos, stCount;
        ToolStripButton bRec, bPlay, bStop;
        ToolStripMenuItem miRec, miPlay, miStop;
        readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer();
        readonly List<string> undo = new List<string>();
        readonly List<string> redo = new List<string>();
        List<string> clip = new List<string>();
        int[] depth = new int[0];
        TrackerForm tracker;
        bool loadingOptions;
        string statusText = "";
        public string StartupFile;

        const int HK_REC = 1, HK_PLAY = 2, HK_STOP = 3;
        public const string Version = "1.6";
        const string FileFilter = "All macros (*.mfm;*.mcr;*.rec)|*.mfm;*.mcr;*.rec|Bindora macros (*.mfm)|*.mfm|Macro Recorder macros (*.mcr)|*.mcr|TinyTask recordings (*.rec)|*.rec|All files|*.*";

        public MainForm()
        {
            Theme.Dark = cfg.DarkMode;
            Text = "Bindora";
            Font = new Font("Segoe UI", 9f);
            Size = new Size(Ui.S(1120), Ui.S(720));
            MinimumSize = new Size(Ui.S(780), Ui.S(480));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            var ic = Ui.AppIcon();
            if (ic != null) Icon = ic;
            TopMost = cfg.TopMost;

            InitShortcuts();
            BuildList();
            BuildHotkeyPanel();
            BuildPlaybackBar();
            BuildToolbar();
            BuildMenu();
            BuildStatus();
            lv.BringToFront();

            uiTimer.Interval = 120;
            uiTimer.Tick += delegate { UiTick(); };
            uiTimer.Start();
            LoadOptionsToUi();
            RefreshList();
            SetMode();
            RefreshShortcutUi();
            Theme.Apply(this);
        }

        // ================= UI construction =================
        static ToolStripMenuItem MI(string text, EventHandler click)
        {
            var m = new ToolStripMenuItem(text);
            if (click != null) m.Click += click;
            return m;
        }
        static ToolStripMenuItem MI(string text, EventHandler click, Keys shortcut)
        {
            var m = MI(text, click);
            m.ShortcutKeys = shortcut;
            return m;
        }
        static ToolStripMenuItem MI(string text, EventHandler click, string shortcutText)
        {
            var m = MI(text, click);
            m.ShortcutKeyDisplayString = shortcutText;
            return m;
        }
        static ToolStripMenuItem MI(string text, Image img, EventHandler click)
        {
            var m = MI(text, click);
            m.Image = img;
            return m;
        }
        static ToolStripMenuItem Sub(string text, params ToolStripItem[] items)
        {
            var m = new ToolStripMenuItem(text);
            m.DropDownItems.AddRange(items);
            return m;
        }
        ToolStripMenuItem Toggle(string text, Func<bool> get, Action<bool> set)
        {
            var m = new ToolStripMenuItem(text);
            m.Checked = get();
            m.Click += delegate { set(!get()); m.Checked = get(); cfg.Save(); };
            return m;
        }

        /// <summary>The Insert menu, grouped by what the step does. Used in the menu bar, toolbar and right-click menu.</summary>
        ToolStripItem[] InsertItems()
        {
            return new ToolStripItem[] {
                Sub("&Mouse",
                    MI("&Click / Press / Hold...", delegate { AddStep(StepType.MouseButton); }),
                    MI("&Move...", delegate { AddStep(StepType.MouseMove); }),
                    MI("&Scroll...", delegate { AddStep(StepType.MouseWheel); })),
                Sub("&Keyboard",
                    MI("&Key Press / Hold / Repeat...", delegate { AddStep(StepType.Key); }),
                    MI("&Type Text...", delegate { AddStep(StepType.TypeText); })),
                MI("&Wait (Delay)...", delegate { AddStep(StepType.Delay); }),
                new ToolStripSeparator(),
                Sub("&Screen Detection",
                    MI("Find &Image on Screen...", delegate { AddStep(StepType.FindImage); }),
                    MI("Check Pixel &Color...", delegate { AddStep(StepType.PixelColor); }),
                    MI("Chase &Nearest Enemy...", Icons.Tracker, delegate { AddStep(StepType.Chase); }),
                    MI("Wait for &Window...", delegate { AddStep(StepType.WaitWindow); })),
                Sub("&Flow Control",
                    MI("&Repeat Block (wraps selection)...", delegate { AddLoop(); }),
                    MI("Run at the &Same Time (wraps selection)...", delegate { AddParallel(); }),
                    MI("&If Repeat Number Is...", delegate { AddStep(StepType.IfIteration); }),
                    new ToolStripSeparator(),
                    MI("&Label...", delegate { AddStep(StepType.Label); }),
                    MI("&Go to Label...", delegate { AddStep(StepType.Goto); }),
                    new ToolStripSeparator(),
                    MI("S&top Macro", delegate { AddStep(StepType.Stop); })),
                MI("&Open Program / Website...", delegate { AddStep(StepType.Run); }),
            };
        }

        void BuildMenu()
        {
            var ms = new MenuStrip { Renderer = new ThemedRenderer(), Padding = new Padding(Ui.S(4), Ui.S(2), 0, Ui.S(2)) };

            var file = Sub("&File",
                MS("&New", "new", null),
                MS("&Open...", "open", Icons.Open),
                new ToolStripSeparator(),
                MS("&Save", "save", Icons.Save),
                MS("Save &As...", "saveas", null),
                new ToolStripSeparator(),
                MS("&Export as Program (.exe)...", "export", Icons.Export),
                new ToolStripSeparator(),
                MI("E&xit", delegate { Close(); }));

            var edit = Sub("&Edit",
                MS("&Undo", "undo", Icons.Undo),
                MS("&Redo", "redo", Icons.Redo),
                new ToolStripSeparator(),
                MS("Cu&t", "cut", null),
                MS("&Copy", "copy", null),
                MS("&Paste", "paste", null),
                MS("D&uplicate", "duplicate", null),
                MS("&Delete", "delete", Icons.Delete),
                MS("Select &All", "selectall", null),
                new ToolStripSeparator(),
                MS("&Edit Step...", "edit", Icons.Edit),
                MS("E&nable / Disable Step", "enable", null),
                new ToolStripSeparator(),
                MI("C&lear All Steps...", delegate { if (Confirm("Delete ALL steps?")) { PushUndo(); macro.Steps.Clear(); Changed(); } }));

            var insert = Sub("&Insert", InsertItems());

            miRec = MS("&Start Recording", "record", Icons.Record);
            var record = Sub("&Record",
                miRec,
                new ToolStripSeparator(),
                Toggle("Record Mouse &Movement", () => cfg.RecMoves, v => cfg.RecMoves = v),
                Toggle("Record Mouse &Clicks", () => cfg.RecClicks, v => cfg.RecClicks = v),
                Toggle("Record Scroll &Wheel", () => cfg.RecWheel, v => cfg.RecWheel = v),
                Toggle("Record &Keyboard", () => cfg.RecKeys, v => cfg.RecKeys = v),
                Toggle("Record Real &Timing", () => cfg.RecTiming, v => cfg.RecTiming = v),
                MI("Movement &Detail...", delegate
                {
                    int v;
                    if (InputBox.AskInt(this, "Movement Detail", "Record a mouse position at most every N milliseconds.\n(1 = smoothest, 10 = normal, 50 = smaller files)", cfg.MoveSample, out v)) { cfg.MoveSample = Math.Max(0, v); cfg.Save(); }
                }),
                new ToolStripSeparator(),
                Toggle("&Insert Recording After Selected Step", () => cfg.AppendRecording, v => cfg.AppendRecording = v),
                Toggle("Minimi&ze Window While Recording", () => cfg.MinimizeRecord, v => cfg.MinimizeRecord = v));

            miPlay = MS("&Play", "play", Icons.Play);
            miStop = MS("&Stop", "stop", Icons.Stop);
            var play = Sub("&Playback",
                miPlay,
                MI("Play &From Selected Step", delegate { var s = Sel(); Play(s.Count > 0 ? s[0] : 0, int.MaxValue); }),
                MI("Play Selected Steps &Only", delegate { var s = Sel(); if (s.Count > 0) Play(s[0], s[s.Count - 1]); }),
                miStop,
                new ToolStripSeparator(),
                Toggle("Minimi&ze Window While Playing", () => cfg.MinimizePlay, v => cfg.MinimizePlay = v),
                Toggle("&Game Mode (hardware scan codes)", () => cfg.GameMode, v => cfg.GameMode = v));

            miDark = MS("&Dark Mode", "darkmode", null);
            miDark.Checked = cfg.DarkMode;
            miHotkeyPanel = Toggle("Show &Hotkeys Panel", () => cfg.ShowHotkeys, v => { cfg.ShowHotkeys = v; UpdateHotkeyPanelVisibility(); });
            var tools = Sub("&Tools",
                MS("Mouse &Tracker", "tracker", Icons.Tracker),
                MI("Mouse &Path Viewer", delegate { new PathViewer(macro).Show(this); }),
                new ToolStripSeparator(),
                Sub("&Movement",
                    MI("&Simplify Mouse Movement...", delegate { SimplifyMoves(); }),
                    MI("&Remove All Mouse Movement", delegate { RemoveMoves(); }),
                    MI("S&hift Positions by Offset...", delegate { OffsetPositions(); })),
                Sub("T&iming",
                    MI("&Set Delays To...", delegate { SetDelays(); }),
                    MI("S&cale Delays (Faster / Slower)...", delegate { ScaleDelays(); }),
                    MI("Add &Random Delay...", delegate { Humanize(); })),
                new ToolStripSeparator(),
                miHotkeyPanel,
                miDark,
                Toggle("&Always on Top", () => cfg.TopMost, v => { cfg.TopMost = v; TopMost = v; }),
                MI("&Settings...", Icons.Settings, delegate { ShowSettings(); }));

            var help = Sub("&Help",
                MS("&User Guide", "guide", Icons.Help),
                new ToolStripSeparator(),
                MI("&About Bindora", delegate
                {
                    MessageBox.Show(this, "Bindora " + Version + "\n\nAn advanced macro maker made by Ryliaya.",
                        "About Bindora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));

            ms.Items.AddRange(new ToolStripItem[] { file, edit, insert, record, play, tools, help });
            MainMenuStrip = ms;
            Controls.Add(ms);
        }

        static ToolStripButton TB(string text, Image img, string tip, EventHandler click)
        {
            var b = new ToolStripButton(text, img);
            b.ToolTipText = tip;
            b.DisplayStyle = string.IsNullOrEmpty(text) ? ToolStripItemDisplayStyle.Image : ToolStripItemDisplayStyle.ImageAndText;
            b.Padding = new Padding(Ui.S(4), Ui.S(2), Ui.S(4), Ui.S(2));
            b.Click += click;
            return b;
        }

        void BuildToolbar()
        {
            var ts = new ToolStrip
            {
                GripStyle = ToolStripGripStyle.Hidden,
                ImageScalingSize = new Size(Ui.S(16), Ui.S(16)),
                Padding = new Padding(Ui.S(6), Ui.S(4), Ui.S(6), Ui.S(4)),
                Renderer = new ThemedRenderer(),
            };
            bRec = TB("Record", Icons.Record, "Start recording", delegate { ToggleRecord(); });
            bPlay = TB("Play", Icons.Play, "Play the macro", delegate { PlayAll(); });
            bStop = TB("Stop", Icons.Stop, "Stop recording / playback", delegate { StopAll(); });
            foreach (var b in new[] { bRec, bPlay, bStop }) b.Font = new Font(Font, FontStyle.Bold);

            var insert = new ToolStripDropDownButton("Insert", Icons.Insert) { ToolTipText = "Insert a step after the selected one", Padding = new Padding(Ui.S(4), Ui.S(2), Ui.S(4), Ui.S(2)) };
            insert.DropDownItems.AddRange(InsertItems());

            undoBtn = TB("", Icons.Undo, "Undo", delegate { Undo(); });
            redoBtn = TB("", Icons.Redo, "Redo", delegate { Redo(); });
            var open = TB("Open", Icons.Open, "Open a macro (Ctrl+O)", delegate { OpenMacro(); });
            var save = TB("Save", Icons.Save, "Save (Ctrl+S)", delegate { Save(false); });
            var exe = TB("Export EXE", Icons.Export, "Export this macro as a stand-alone program", delegate { CompileExe(); });
            var settings = TB("", Icons.Settings, "Settings && hotkeys", delegate { ShowSettings(); });
            var track = TB("Tracker", Icons.Tracker, "Mouse tracker", delegate { ShowTracker(); });
            settings.Alignment = ToolStripItemAlignment.Right;
            hotkeysBtn = TB("Hotkeys", null, "Show or hide the hotkeys panel", delegate { cfg.ShowHotkeys = !cfg.ShowHotkeys; cfg.Save(); UpdateHotkeyPanelVisibility(); });
            hotkeysBtn.DisplayStyle = ToolStripItemDisplayStyle.Text;
            hotkeysBtn.Alignment = ToolStripItemAlignment.Right;
            track.Alignment = ToolStripItemAlignment.Right;
            compactBtn = TB("Compact", Icons.Compact, "Compact mode: shrink to a small window that plays the macro with hotkeys", delegate { EnterCompact(); });
            compactBtn.Alignment = ToolStripItemAlignment.Right;
            darkBtn = TB("", Icons.Moon, "Dark mode", delegate { ToggleDark(); });
            darkBtn.Alignment = ToolStripItemAlignment.Right;
            darkBtn.Checked = cfg.DarkMode;

            ts.Items.AddRange(new ToolStripItem[] {
                bRec, bPlay, bStop,
                new ToolStripSeparator(),
                insert,
                TB("Edit", Icons.Edit, "Edit the selected step (Enter)", delegate { EditSelected(); }),
                TB("", Icons.Delete, "Delete (Del)", delegate { DeleteSelected(); }),
                undoBtn, redoBtn,
                new ToolStripSeparator(),
                open, save, exe,
                settings, darkBtn, hotkeysBtn, track, compactBtn });
            Controls.Add(ts);
        }

        static Control VSep()
        {
            return new Panel { Width = 1, Height = Ui.S(20), BackColor = Color.FromArgb(218, 221, 226), Margin = new Padding(Ui.S(10), Ui.S(5), Ui.S(10), 0) };
        }

        void BuildPlaybackBar()
        {
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(Ui.S(10), Ui.S(5), Ui.S(10), Ui.S(5)),
                BackColor = Color.FromArgb(246, 247, 249),
            };
            p.Paint += delegate(object o, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Back(226, 228, 232)))
                {
                    e.Graphics.DrawLine(pen, 0, 0, p.Width, 0);
                    e.Graphics.DrawLine(pen, 0, p.Height - 1, p.Width, p.Height - 1);
                }
            };
            Func<string, Label> L = t => new Label { Text = t, AutoSize = true, Margin = new Padding(Ui.S(2), Ui.S(7), Ui.S(4), 0), ForeColor = Color.FromArgb(33, 37, 41) };
            var title = new Label { Text = "PLAYBACK", AutoSize = true, Margin = new Padding(0, Ui.S(7), Ui.S(10), 0), ForeColor = Color.FromArgb(90, 96, 108), Font = new Font(Font.FontFamily, Font.Size - 0.5f, FontStyle.Bold) };
            nSpeed = new NumericUpDown { DecimalPlaces = 2, Minimum = 0.05M, Maximum = 100, Increment = 0.25M, Value = 1, Width = Ui.S(64), Margin = new Padding(0, Ui.S(3), 0, 0) };
            nLoops = new NumericUpDown { Minimum = 1, Maximum = 100000000, Value = 1, Width = Ui.S(80), Margin = new Padding(0, Ui.S(3), 0, 0) };
            cForever = new CheckBox { Text = "Forever", AutoSize = true, Margin = new Padding(Ui.S(4), Ui.S(5), 0, 0) };
            nLoopDelay = new NumericUpDown { Minimum = 0, Maximum = 86400000, Value = 0, Width = Ui.S(80), Margin = new Padding(0, Ui.S(3), 0, 0) };
            cStartAt = new CheckBox { Text = "Start at", AutoSize = true, Margin = new Padding(0, Ui.S(5), Ui.S(4), 0) };
            dtStart = new DateTimePicker { Format = DateTimePickerFormat.Time, ShowUpDown = true, Width = Ui.S(100), Margin = new Padding(0, Ui.S(3), 0, 0), Enabled = false };
            cStartAt.CheckedChanged += delegate { dtStart.Enabled = cStartAt.Checked; };
            EventHandler ch = delegate { if (!loadingOptions) { SyncOptions(); dirty = true; UpdateTitle(); } nLoops.Enabled = !cForever.Checked; };
            nSpeed.ValueChanged += ch; nLoops.ValueChanged += ch; cForever.CheckedChanged += ch; nLoopDelay.ValueChanged += ch;
            p.Controls.AddRange(new Control[] {
                title,
                L("Speed"), nSpeed, L("×"),
                VSep(),
                L("Repeat"), nLoops, L("times"), cForever,
                VSep(),
                L("Delay between repeats"), nLoopDelay, L("ms"),
                VSep(),
                cStartAt, dtStart });
            Controls.Add(p);
        }

        Label emptyHint;

        void BuildList()
        {
            lv = new LockableListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                VirtualMode = true,
                GridLines = false,
                AllowDrop = true,
                BorderStyle = BorderStyle.None,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
            };
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(lv, true, null);
            }
            catch { }
            lv.Columns.Add("#", Ui.S(52), HorizontalAlignment.Right);
            lv.Columns.Add("Step", Ui.S(230));
            lv.Columns.Add("Details", Ui.S(600));
            lv.Columns.Add("Delay (ms)", Ui.S(100), HorizontalAlignment.Right);
            lv.RetrieveVirtualItem += Lv_Retrieve;
            lv.DoubleClick += delegate { EditSelected(); };
            lv.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            lv.DragDrop += delegate(object s, DragEventArgs e)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0 && ConfirmDiscard()) OpenFile(files[0]);
            };
            lv.Resize += delegate { FitColumns(); PlaceHint(); };

            var ctx = new ContextMenuStrip { Renderer = new ThemedRenderer() };
            ctx.Items.AddRange(new ToolStripItem[] {
                MI("&Edit Step...", Icons.Edit, delegate { EditSelected(); }),
                MI("&Play From Here", Icons.Play, delegate { var s = Sel(); Play(s.Count > 0 ? s[0] : 0, int.MaxValue); }),
                new ToolStripSeparator(),
                MI("Cu&t", delegate { Copy(); DeleteSelected(); }),
                MI("&Copy", delegate { Copy(); }),
                MI("&Paste", delegate { Paste(); }),
                MI("D&uplicate", delegate { Copy(); Paste(); }),
                MI("&Delete", Icons.Delete, delegate { DeleteSelected(); }),
                new ToolStripSeparator(),
                MI("E&nable / Disable", delegate { ToggleEnabled(); }),
                new ToolStripSeparator(),
                Sub("&Insert Here", InsertItems()),
            });
            ((ToolStripMenuItem)ctx.Items[ctx.Items.Count - 1]).Image = Icons.Insert;
            lv.ContextMenuStrip = ctx;

            emptyHint = new Label
            {
                Text = "No steps yet\n\nPress Record (" + Hotkeys.Text(cfg.RecordKey) + ") to record your mouse and keyboard,\n" +
                       "or use Insert to add steps one at a time.\n\nYou can also drop a .mfm, .mcr or .rec file here.",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(105, 112, 124),
                BackColor = Color.White,
                Font = new Font("Segoe UI", 11f),
                AllowDrop = true,
            };
            emptyHint.ContextMenuStrip = ctx;
            emptyHint.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            emptyHint.DragDrop += delegate(object s, DragEventArgs e)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) OpenFile(files[0]);
            };
            lv.Controls.Add(emptyHint);
            Controls.Add(lv);
        }

        void FitColumns()
        {
            if (lv.Columns.Count < 4) return;
            int rest = lv.ClientSize.Width - lv.Columns[0].Width - lv.Columns[1].Width - lv.Columns[3].Width - SystemInformation.VerticalScrollBarWidth;
            lv.Columns[2].Width = Math.Max(Ui.S(200), rest);
        }

        void PlaceHint()
        {
            if (emptyHint == null) return;
            int top = Ui.S(26);
            emptyHint.Bounds = new Rectangle(0, top, lv.ClientSize.Width, Math.Max(0, lv.ClientSize.Height - top));
        }


        void BuildStatus()
        {
            var ss = new StatusStrip { Renderer = new ThemedRenderer(), SizingGrip = true };
            stStatus = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stCount = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Left, Padding = new Padding(Ui.S(6), 0, Ui.S(6), 0) };
            stPos = new ToolStripStatusLabel { AutoSize = false, Width = Ui.S(140), TextAlign = ContentAlignment.MiddleLeft, BorderSides = ToolStripStatusLabelBorderSides.Left, Padding = new Padding(Ui.S(6), 0, 0, 0) };
            ss.Items.AddRange(new ToolStripItem[] { stStatus, stCount, stPos });
            Controls.Add(ss);
        }

        // ================= list =================
        void Lv_Retrieve(object sender, RetrieveVirtualItemEventArgs e)
        {
            if (e.ItemIndex < 0 || e.ItemIndex >= macro.Steps.Count) { e.Item = new ListViewItem(""); return; }
            var s = macro.Steps[e.ItemIndex];
            int d = e.ItemIndex < depth.Length ? depth[e.ItemIndex] : 0;
            var it = new ListViewItem((e.ItemIndex + 1).ToString());
            it.UseItemStyleForSubItems = true;
            it.SubItems.Add(new string(' ', d * 4) + s.Title());
            it.SubItems.Add(s.Describe());
            it.SubItems.Add(s.Delay + (s.RandomDelay > 0 ? " +" + s.RandomDelay + "?" : ""));
            it.ForeColor = Theme.Fore(s.Enabled ? s.RowColor() : Color.Silver);
            if (e.ItemIndex % 2 == 1) it.BackColor = Theme.Back(249, 250, 252);
            if (s.Type == StepType.Label || s.Type == StepType.LoopStart || s.Type == StepType.LoopEnd) it.BackColor = Theme.Back(246, 240, 250);
            if (s.Type == StepType.ParallelStart || s.Type == StepType.ParallelEnd) it.BackColor = Theme.Back(228, 246, 244);
            if (s.Type == StepType.Comment) it.BackColor = Theme.Back(250, 250, 238);
            if (player != null && player.IsRunning && player.CurrentStep == e.ItemIndex) it.BackColor = Theme.Dark ? Color.FromArgb(92, 78, 20) : Color.FromArgb(255, 236, 150);
            e.Item = it;
        }

        void Lv_KeyDown(object sender, KeyEventArgs e)
        {
            bool handled = true;
            if (e.KeyCode == Keys.Delete) DeleteSelected();
            else if (e.KeyCode == Keys.Enter) EditSelected();
            else if (e.KeyCode == Keys.Space) ToggleEnabled();
            else if (e.Control && e.KeyCode == Keys.C) Copy();
            else if (e.Control && e.KeyCode == Keys.X) { Copy(); DeleteSelected(); }
            else if (e.Control && e.KeyCode == Keys.V) Paste();
            else if (e.Control && e.KeyCode == Keys.D) { Copy(); Paste(); }
            else if (e.Control && e.KeyCode == Keys.A) SelectAll();
            else if (e.Control && e.KeyCode == Keys.Z) Undo();
            else if (e.Control && e.KeyCode == Keys.Up) MoveSel(-1);
            else if (e.Control && e.KeyCode == Keys.Down) MoveSel(1);
            else handled = false;
            if (handled) { e.Handled = true; e.SuppressKeyPress = true; }
        }

        List<int> Sel()
        {
            var l = new List<int>();
            foreach (int i in lv.SelectedIndices) l.Add(i);
            l.Sort();
            return l;
        }

        void SetSel(int first, int count)
        {
            lv.SelectedIndices.Clear();
            for (int i = first; i < first + count && i < macro.Steps.Count; i++) if (i >= 0) lv.SelectedIndices.Add(i);
            if (first >= 0 && first < macro.Steps.Count)
            {
                lv.FocusedItem = lv.Items[first];
                lv.EnsureVisible(first);
            }
        }

        void SelectAll()
        {
            lv.BeginUpdate();
            lv.SelectedIndices.Clear();
            for (int i = 0; i < macro.Steps.Count; i++) lv.SelectedIndices.Add(i);
            lv.EndUpdate();
        }

        int InsertIndex()
        {
            var s = Sel();
            return s.Count > 0 ? s[s.Count - 1] + 1 : macro.Steps.Count;
        }

        void ComputeDepth()
        {
            depth = new int[macro.Steps.Count];
            int d = 0;
            for (int i = 0; i < macro.Steps.Count; i++)
            {
                var t = macro.Steps[i].Type;
                if ((t == StepType.LoopEnd || t == StepType.ParallelEnd) && d > 0) d--;
                depth[i] = d;
                if (t == StepType.LoopStart || t == StepType.ParallelStart) d++;
            }
        }

        void RefreshList()
        {
            ComputeDepth();
            if (lv.VirtualListSize > macro.Steps.Count) lv.SelectedIndices.Clear();
            lv.VirtualListSize = macro.Steps.Count;
            lv.Invalidate();
            stCount.Text = macro.Steps.Count == 1 ? "1 step" : macro.Steps.Count + " steps";
            if (emptyHint != null) { emptyHint.Visible = macro.Steps.Count == 0; PlaceHint(); }
            UpdateTitle();
        }

        void Changed()
        {
            dirty = true;
            RefreshList();
        }

        void UpdateTitle()
        {
            string name = filePath == null ? "Untitled" : Path.GetFileName(filePath);
            string mode = rec.IsRecording ? "\u25CF RECORDING - " : (player != null && player.IsRunning ? "\u25B6 PLAYING - " : "");
            Text = mode + name + (dirty ? " *" : "") + " - Bindora " + Version;
        }

        void Status(string s) { statusText = s; stStatus.Text = s; }

        // ================= editing =================
        void PushUndo()
        {
            undo.Add(macro.Serialize());
            if (undo.Count > 60) undo.RemoveAt(0);
            redo.Clear();
        }

        void Undo()
        {
            if (undo.Count == 0) { Status("Nothing to undo."); return; }
            redo.Add(macro.Serialize());
            string s = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            macro = Macro.Parse(s);
            LoadOptionsToUi();
            Changed();
            Status("Undone.");
        }

        void Redo()
        {
            if (redo.Count == 0) { Status("Nothing to redo."); return; }
            undo.Add(macro.Serialize());
            string s = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            macro = Macro.Parse(s);
            LoadOptionsToUi();
            Changed();
            Status("Redone.");
        }

        MacroStep NewStep(StepType t)
        {
            var s = new MacroStep();
            s.Type = t;
            Point c = Cursor.Position;
            switch (t)
            {
                case StepType.MouseMove: s.X = c.X; s.Y = c.Y; break;
                case StepType.MouseButton: s.PosMode = 2; break;
                case StepType.MouseWheel: s.PosMode = 2; s.Wheel = -360; break;
                case StepType.Key: s.Vk = (int)Keys.A; break;
                case StepType.TypeText: s.Text = "Hello!"; s.Interval = 15; break;
                case StepType.Delay: s.Delay = 1000; break;
                case StepType.FindImage:
                    {
                        s.TimeoutMode = 1; s.Timeout = 5000; s.CheckEvery = 200; s.OnFound = 2;
                        var a = new MacroStep(); a.Type = StepType.MouseButton; a.Action = 0;
                        s.FoundAction = a.Serialize();
                        break;
                    }
                case StepType.PixelColor:
                    s.X = c.X; s.Y = c.Y; s.Color = ScreenUtil.PixelAt(c.X, c.Y).ToArgb(); s.Tolerance = 10;
                    break;
                case StepType.WaitWindow: s.TimeoutMode = 1; s.Timeout = 10000; s.CheckEvery = 250; break;
                case StepType.IfIteration: s.Repeat = 1; break;
                case StepType.Run: s.Text = "notepad.exe"; break;
                case StepType.Label: s.Text = "start"; break;
                case StepType.Goto:
                    foreach (var x in macro.Steps) if (x.Type == StepType.Label) { s.Text = x.Text; break; }
                    break;
                case StepType.LoopStart: s.Repeat = 5; break;
                case StepType.ParallelStart: s.Forever = true; break;
                case StepType.Chase:
                    {
                        s.ChaseMode = 1; s.Color = unchecked((int)0xFFFF0000); s.Tolerance = 40;
                        s.TimeoutMode = 2; s.CheckEvery = 50; s.KeepChasing = true;
                        s.OnFound = 2;
                        var a = new MacroStep(); a.Type = StepType.MouseButton; a.Action = 0; a.Repeat = 3; a.Interval = 120;
                        s.FoundAction = a.Serialize();
                        break;
                    }
                case StepType.Comment: s.Text = "Note"; break;
            }
            return s;
        }

        void AddStep(StepType t)
        {
            var s = NewStep(t);
            if (t != StepType.Stop)
            {
                using (var ed = new StepEditor(s, macro))
                {
                    if (ed.ShowDialog(this) != DialogResult.OK) return;
                    s = ed.Step;
                }
            }
            PushUndo();
            int at = InsertIndex();
            macro.Steps.Insert(at, s);
            Changed();
            SetSel(at, 1);
        }

        void AddLoop()
        {
            var sel = Sel();
            var start = NewStep(StepType.LoopStart);
            using (var ed = new StepEditor(start, macro))
            {
                if (ed.ShowDialog(this) != DialogResult.OK) return;
                start = ed.Step;
            }
            var end = new MacroStep(); end.Type = StepType.LoopEnd;
            PushUndo();
            if (sel.Count > 0)
            {
                int a = sel[0], b = sel[sel.Count - 1];
                macro.Steps.Insert(b + 1, end);
                macro.Steps.Insert(a, start);
                Changed();
                SetSel(a, b - a + 3);
            }
            else
            {
                int at = macro.Steps.Count;
                macro.Steps.Add(start);
                macro.Steps.Add(end);
                Changed();
                SetSel(at, 2);
            }
        }

        void AddParallel()
        {
            var sel = Sel();
            var start = NewStep(StepType.ParallelStart);
            using (var ed = new StepEditor(start, macro))
            {
                if (ed.ShowDialog(this) != DialogResult.OK) return;
                start = ed.Step;
            }
            var end = new MacroStep(); end.Type = StepType.ParallelEnd;
            PushUndo();
            if (sel.Count > 0)
            {
                int a = sel[0], b = sel[sel.Count - 1];
                macro.Steps.Insert(b + 1, end);
                macro.Steps.Insert(a, start);
                Changed();
                SetSel(a, b - a + 3);
                Status("The selected steps will now run at the same time as everything after the block.");
            }
            else
            {
                int at = InsertIndex();
                macro.Steps.Insert(at, end);
                macro.Steps.Insert(at, start);
                Changed();
                SetSel(at, 2);
                Status("Now add the steps you want running at the same time between the two teal lines.");
            }
        }

        static MacroStep KeyStep(Keys k, int action, int hold, int delay)
        {
            var s = new MacroStep();
            s.Type = StepType.Key; s.Vk = (int)k; s.Action = action; s.HoldMs = hold; s.Delay = delay;
            return s;
        }

        void AddRunAndSpamExample()
        {
            var list = new List<MacroStep>();
            var c1 = new MacroStep(); c1.Type = StepType.Comment;
            c1.Text = "Example: the teal block spams keys 1, 2, 3 + left click while the purple block walks W/D/S/A. Edit the keys and times to fit your game.";
            list.Add(c1);
            var ps = new MacroStep(); ps.Type = StepType.ParallelStart; ps.Forever = true; list.Add(ps);
            list.Add(KeyStep(Keys.D1, 0, 30, 100));
            list.Add(KeyStep(Keys.D2, 0, 30, 100));
            list.Add(KeyStep(Keys.D3, 0, 30, 100));
            var click = new MacroStep(); click.Type = StepType.MouseButton; click.PosMode = 2; click.Delay = 100; list.Add(click);
            var pe = new MacroStep(); pe.Type = StepType.ParallelEnd; list.Add(pe);
            var ls = new MacroStep(); ls.Type = StepType.LoopStart; ls.Forever = true; list.Add(ls);
            list.Add(KeyStep(Keys.W, 4, 2000, 0));
            list.Add(KeyStep(Keys.D, 4, 800, 0));
            list.Add(KeyStep(Keys.S, 4, 2000, 0));
            list.Add(KeyStep(Keys.A, 4, 800, 0));
            var le = new MacroStep(); le.Type = StepType.LoopEnd; list.Add(le);
            PushUndo();
            int at = InsertIndex();
            macro.Steps.InsertRange(at, list);
            Changed();
            SetSel(at, list.Count);
            Status("Example added. Press Play (" + Hotkeys.Text(cfg.PlayKey) + ") to try it, " + Hotkeys.Text(cfg.StopKey) + " stops everything.");
        }

        void EditSelected()
        {
            var sel = Sel();
            if (sel.Count == 0) return;
            if (sel.Count > 1)
            {
                int v;
                if (InputBox.AskInt(this, "Edit " + sel.Count + " steps", "Several steps are selected. Set their 'wait before' delay (ms) to:", macro.Steps[sel[0]].Delay, out v))
                {
                    PushUndo();
                    foreach (int i in sel) macro.Steps[i].Delay = Math.Max(0, v);
                    Changed();
                }
                return;
            }
            int idx = sel[0];
            using (var ed = new StepEditor(macro.Steps[idx], macro))
            {
                if (ed.ShowDialog(this) != DialogResult.OK) return;
                PushUndo();
                macro.Steps[idx] = ed.Step;
            }
            Changed();
            SetSel(idx, 1);
        }

        void DeleteSelected()
        {
            var sel = Sel();
            if (sel.Count == 0) return;
            PushUndo();
            for (int k = sel.Count - 1; k >= 0; k--) macro.Steps.RemoveAt(sel[k]);
            Changed();
            int n = Math.Min(sel[0], macro.Steps.Count - 1);
            if (n >= 0) SetSel(n, 1);
        }

        void Copy()
        {
            var sel = Sel();
            if (sel.Count == 0) return;
            clip = new List<string>();
            foreach (int i in sel) clip.Add(macro.Steps[i].Serialize());
            Status(sel.Count + " step(s) copied.");
        }

        void Paste()
        {
            if (clip.Count == 0) return;
            PushUndo();
            int at = InsertIndex();
            var items = new List<MacroStep>();
            foreach (var c in clip) { try { items.Add(MacroStep.Parse(c)); } catch { } }
            macro.Steps.InsertRange(at, items);
            Changed();
            SetSel(at, items.Count);
        }

        void MoveSel(int dir)
        {
            var sel = Sel();
            if (sel.Count == 0) return;
            int a = sel[0], b = sel[sel.Count - 1];
            if (dir < 0 && a == 0) return;
            if (dir > 0 && b >= macro.Steps.Count - 1) return;
            PushUndo();
            var block = macro.Steps.GetRange(a, b - a + 1);
            macro.Steps.RemoveRange(a, b - a + 1);
            macro.Steps.InsertRange(a + dir, block);
            Changed();
            SetSel(a + dir, block.Count);
        }

        void ToggleEnabled()
        {
            var sel = Sel();
            if (sel.Count == 0) return;
            PushUndo();
            bool v = !macro.Steps[sel[0]].Enabled;
            foreach (int i in sel) macro.Steps[i].Enabled = v;
            Changed();
        }

        bool Confirm(string q) { return MessageBox.Show(this, q, "Bindora", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; }

        List<int> Targets()
        {
            var s = Sel();
            if (s.Count > 1) return s;
            var all = new List<int>();
            for (int i = 0; i < macro.Steps.Count; i++) all.Add(i);
            return all;
        }

        string TargetText() { return Sel().Count > 1 ? "the " + Sel().Count + " selected steps" : "ALL steps"; }

        // ================= tools =================
        void SetDelays()
        {
            int v;
            if (!InputBox.AskInt(this, "Set delays", "Set the 'wait before' time of " + TargetText() + " to (ms):", 50, out v)) return;
            PushUndo();
            foreach (int i in Targets()) macro.Steps[i].Delay = Math.Max(0, v);
            Changed();
        }

        void ScaleDelays()
        {
            double f;
            if (!InputBox.AskDouble(this, "Scale delays", "Multiply the delays of " + TargetText() + " by:\n(0.5 = twice as fast, 2 = twice as slow, 0 = no delays)", 0.5, out f)) return;
            if (f < 0) return;
            PushUndo();
            foreach (int i in Targets()) macro.Steps[i].Delay = (int)Math.Round(macro.Steps[i].Delay * f);
            Changed();
        }

        void Humanize()
        {
            int v;
            if (!InputBox.AskInt(this, "Random delay", "Add a random extra wait of 0 up to N ms to " + TargetText() + ".\n(0 = remove random delay)", 30, out v)) return;
            PushUndo();
            foreach (int i in Targets()) macro.Steps[i].RandomDelay = Math.Max(0, v);
            Changed();
        }

        void OffsetPositions()
        {
            string s = InputBox.Show(this, "Shift positions", "Move all exact (X, Y) positions of " + TargetText() + " by:\nType  dx, dy   e.g.  100, -20", "0, 0");
            if (s == null) return;
            var parts = s.Split(',');
            int dx, dy;
            if (parts.Length != 2 || !int.TryParse(parts[0].Trim(), out dx) || !int.TryParse(parts[1].Trim(), out dy)) return;
            PushUndo();
            foreach (int i in Targets())
            {
                var st = macro.Steps[i];
                if ((st.Type == StepType.MouseMove || st.Type == StepType.MouseButton || st.Type == StepType.MouseWheel || st.Type == StepType.PixelColor) && st.PosMode == 0)
                { st.X += dx; st.Y += dy; }
                if (st.UseRegion) { st.RX += dx; st.RY += dy; }
            }
            Changed();
        }

        void RemoveMoves()
        {
            if (!Confirm("Remove every 'Mouse move' step? Clicks keep their positions.")) return;
            PushUndo();
            var res = new List<MacroStep>();
            int carry = 0;
            foreach (var s in macro.Steps)
            {
                if (s.Type == StepType.MouseMove && s.PosMode == 0) { carry += s.Delay; continue; }
                s.Delay += carry; carry = 0;
                res.Add(s);
            }
            macro.Steps = res;
            Changed();
        }

        void SimplifyMoves()
        {
            int dist;
            if (!InputBox.AskInt(this, "Simplify movement", "Remove mouse moves that are closer than N pixels to the previous kept point.\n(The last move before any other step is always kept.)", 15, out dist)) return;
            PushUndo();
            var res = new List<MacroStep>();
            int carry = 0, before = macro.Steps.Count;
            Point last = new Point(int.MinValue, int.MinValue);
            for (int i = 0; i < macro.Steps.Count; i++)
            {
                var s = macro.Steps[i];
                bool isMove = s.Type == StepType.MouseMove && s.PosMode == 0;
                if (isMove)
                {
                    bool nextIsMove = i + 1 < macro.Steps.Count && macro.Steps[i + 1].Type == StepType.MouseMove && macro.Steps[i + 1].PosMode == 0;
                    double d = last.X == int.MinValue ? double.MaxValue : Math.Sqrt(Math.Pow(s.X - last.X, 2) + Math.Pow(s.Y - last.Y, 2));
                    if (nextIsMove && d < dist) { carry += s.Delay; continue; }
                    last = new Point(s.X, s.Y);
                }
                s.Delay += carry; carry = 0;
                res.Add(s);
            }
            macro.Steps = res;
            Changed();
            Status("Removed " + (before - res.Count) + " mouse moves.");
        }

        void ShowTracker()
        {
            if (tracker == null || tracker.IsDisposed)
            {
                tracker = new TrackerForm();
                tracker.InsertPoints += InsertTrackerPoints;
            }
            tracker.Show();
            tracker.Activate();
        }

        void InsertTrackerPoints(List<Point> pts, bool asClicks)
        {
            if (pts.Count == 0) return;
            PushUndo();
            int at = InsertIndex();
            var items = new List<MacroStep>();
            foreach (var p in pts)
            {
                var s = new MacroStep();
                s.Type = asClicks ? StepType.MouseButton : StepType.MouseMove;
                s.X = p.X; s.Y = p.Y; s.PosMode = 0; s.Delay = 300;
                items.Add(s);
            }
            macro.Steps.InsertRange(at, items);
            Changed();
            SetSel(at, items.Count);
        }

        void ShowSettings()
        {
            using (var f = new SettingsForm(cfg))
            {
                if (f.ShowDialog(this) == DialogResult.OK) { cfg.Save(); RegisterHotkeys(); SetMode(); RefreshShortcutUi(); }
            }
        }

        // ================= file =================
        bool ConfirmDiscard()
        {
            if (!dirty || macro.Steps.Count == 0) return true;
            var r = MessageBox.Show(this, "Save changes to the current macro first?", "Bindora", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return Save(false);
            return true;
        }

        void NewMacro()
        {
            if (!ConfirmDiscard()) return;
            macro = new Macro();
            filePath = null;
            undo.Clear();
            LoadOptionsToUi();
            dirty = false;
            RefreshList();
        }

        void OpenMacro()
        {
            if (!ConfirmDiscard()) return;
            using (var d = new OpenFileDialog { Filter = FileFilter })
            {
                if (d.ShowDialog(this) == DialogResult.OK) OpenFile(d.FileName);
            }
        }

        public void OpenFile(string path)
        {
            try
            {
                var m = Macro.Load(path);
                macro = m;
                string ext = Path.GetExtension(path).ToLowerInvariant();
                // imported files get saved as a new .mfm so the original is untouched
                filePath = ext == ".mfm" ? path : null;
                undo.Clear();
                LoadOptionsToUi();
                dirty = ext != ".mfm";
                RefreshList();
                int notes = 0;
                foreach (var s in macro.Steps) if (s.Type == StepType.Comment && s.Text.StartsWith("Not converted")) notes++;
                if (ext == ".mcr") Status("Imported Macro Recorder file: " + macro.Steps.Count + " steps." + (notes > 0 ? " " + notes + " line(s) could not be converted (shown as comments)." : " Everything converted.") + " Save it to keep it as a Bindora macro.");
                else if (ext == ".rec") Status("Imported TinyTask recording: " + macro.Steps.Count + " steps.");
                else Status("Opened " + Path.GetFileName(path));
                if (ext == ".mfm") { cfg.LastFile = path; cfg.Save(); }
                UpdateTitle();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not open the file:\n" + ex.Message, "Bindora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        bool Save(bool asNew)
        {
            SyncOptions();
            string path = filePath;
            if (asNew || path == null)
            {
                using (var d = new SaveFileDialog { Filter = "Bindora macro (*.mfm)|*.mfm", DefaultExt = "mfm", AddExtension = true })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    path = d.FileName;
                }
            }
            try
            {
                macro.Save(path);
                filePath = path;
                dirty = false;
                cfg.LastFile = path; cfg.Save();
                UpdateTitle();
                Status("Saved " + Path.GetFileName(path));
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save:\n" + ex.Message, "Bindora", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        void CompileExe()
        {
            if (macro.Steps.Count == 0) { Status("Nothing to compile yet."); return; }
            SyncOptions();
            string name = filePath != null ? Path.GetFileNameWithoutExtension(filePath) : "MyMacro";
            using (var d = new SaveFileDialog { Filter = "Program (*.exe)|*.exe", FileName = name + ".exe", DefaultExt = "exe" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var copy = Macro.Parse(macro.Serialize());
                    copy.StopKey = (int)cfg.StopKey;
                    copy.PlayKey = (int)cfg.PlayKey;
                    copy.Dark = cfg.DarkMode;
                    copy.GameMode = cfg.GameMode;
                    Payload.Write(d.FileName, copy.Serialize());
                    MessageBox.Show(this, "Created " + Path.GetFileName(d.FileName) + "\n\nDouble-click it to open the macro player (no install needed). " +
                        "It plays and stops with hotkeys that work in every program:\n\n" +
                        "    Play / Stop:  " + KeysText(cfg.PlayKey) + "\n    Stop:  " + KeysText(cfg.StopKey) + "\n\n" +
                        "The hotkeys can be changed in the program.", "Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not create the .exe:\n" + ex.Message, "Bindora", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ================= options =================
        void LoadOptionsToUi()
        {
            loadingOptions = true;
            nSpeed.Value = (decimal)Math.Max(0.05, Math.Min(100, macro.Speed));
            nLoops.Value = Math.Max(1, Math.Min(100000000, macro.Loops));
            cForever.Checked = macro.Forever;
            nLoopDelay.Value = Math.Max(0, Math.Min(86400000, macro.LoopDelay));
            nLoops.Enabled = !macro.Forever;
            loadingOptions = false;
        }

        void SyncOptions()
        {
            macro.Speed = (double)nSpeed.Value;
            macro.Loops = (int)nLoops.Value;
            macro.Forever = cForever.Checked;
            macro.LoopDelay = (int)nLoopDelay.Value;
        }

        // ================= record / play =================
        void ToggleRecord()
        {
            if (rec.IsRecording) StopRecord(); else StartRecord();
        }

        void StartRecord()
        {
            if (player != null && player.IsRunning) { Status("Stop playback first."); return; }
            rec.RecMoves = cfg.RecMoves;
            rec.RecClicks = cfg.RecClicks;
            rec.RecKeys = cfg.RecKeys;
            rec.RecWheel = cfg.RecWheel;
            rec.RecTiming = cfg.RecTiming;
            rec.MoveSample = cfg.MoveSample;
            rec.IgnoreVks = new HashSet<int>();
            foreach (Keys k in new[] { cfg.RecordKey, cfg.PlayKey, cfg.StopKey })
                if ((k & Keys.KeyCode) != Keys.None) rec.IgnoreVks.Add((int)(k & Keys.KeyCode));
            if (!rec.Start()) { Status("Could not start recording (Windows refused the input hook)."); return; }
            if (cfg.MinimizeRecord) WindowState = FormWindowState.Minimized;
            Status("Recording... press " + Hotkeys.Text(cfg.RecordKey) + " (or " + Hotkeys.Text(cfg.StopKey) + ") to stop.");
            SetMode();
        }

        void StopRecord()
        {
            if (!rec.IsRecording) return;
            var steps = rec.Stop(WindowState == FormWindowState.Minimized ? Rectangle.Empty : Bounds);
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            SetMode();
            if (steps.Count == 0) { Status("Nothing was recorded."); return; }
            PushUndo();
            if (cfg.AppendRecording && macro.Steps.Count > 0)
            {
                int at = InsertIndex();
                macro.Steps.InsertRange(at, steps);
                Changed();
                SetSel(at, steps.Count);
            }
            else
            {
                macro.Steps = steps;
                Changed();
            }
            Status("Recorded " + steps.Count + " steps. Press Play (" + Hotkeys.Text(cfg.PlayKey) + ") to replay. (Edit > Undo brings back the old steps.)");
        }

        void PlayAll() { Play(0, int.MaxValue); }

        void Play(int from, int to)
        {
            if (rec.IsRecording) StopRecord();
            if (player != null && player.IsRunning) { player.Stop(); return; }
            if (macro.Steps.Count == 0) { Status("Nothing to play - record or add some steps first."); return; }
            SyncOptions();
            var copy = Macro.Parse(macro.Serialize());
            Input.ScanMode = cfg.GameMode;
            player = new Player();
            player.Status += delegate(string msg) { SafeInvoke(delegate { Status(msg); }); };
            player.Finished += delegate { SafeInvoke(PlayFinished); };
            DateTime? at = null;
            if (cStartAt.Checked)
            {
                DateTime t = DateTime.Today + dtStart.Value.TimeOfDay;
                if (t < DateTime.Now) t = t.AddDays(1);
                at = t;
            }
            statusText = "";
            player.Start(copy, from, to, at);
            if (cfg.MinimizePlay) WindowState = FormWindowState.Minimized;
            SetMode();
        }

        void SafeInvoke(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { }
        }

        void PlayFinished()
        {
            if (cfg.MinimizePlay && WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            if (string.IsNullOrEmpty(statusText))
                Status(player != null && player.StoppedByUser ? "Stopped." : "Finished.");
            SetMode();
            lv.Invalidate();
        }

        void StopAll()
        {
            if (rec.IsRecording) StopRecord();
            if (player != null && player.IsRunning) player.Stop();
        }

        void SetMode()
        {
            bool recording = rec.IsRecording, playing = player != null && player.IsRunning;
            bRec.Text = recording ? "Stop Recording" : "Record";
            bRec.Image = recording ? Icons.Stop : Icons.Record;
            bRec.ToolTipText = (recording ? "Stop recording" : "Start recording") + " (" + Hotkeys.Text(cfg.RecordKey) + ")";
            bRec.Enabled = !playing;
            bPlay.Text = playing ? "Stop Playback" : "Play";
            bPlay.Image = playing ? Icons.Pause : Icons.Play;
            bPlay.ToolTipText = (playing ? "Stop playback" : "Play the macro") + " (" + Hotkeys.Text(cfg.PlayKey) + ")";
            bPlay.Enabled = !recording;
            bStop.ToolTipText = "Stop everything (" + Hotkeys.Text(cfg.StopKey) + ")";
            miRec.Text = recording ? "&Stop Recording" : "&Start Recording";
            miRec.ShortcutKeyDisplayString = Hotkeys.Text(cfg.RecordKey);
            miPlay.ShortcutKeyDisplayString = Hotkeys.Text(cfg.PlayKey);
            miStop.ShortcutKeyDisplayString = Hotkeys.Text(cfg.StopKey);
            ((LockableListView)lv).Locked = playing || recording;   // locked, not disabled: disabled lists turn white in dark mode
            UpdateTitle();
            if (!recording && !playing && string.IsNullOrEmpty(stStatus.Text)) Status("Ready");
        }

        int lastShownStep = -1;
        void UiTick()
        {
            var p = Cursor.Position;
            stPos.Text = "X " + p.X + "   Y " + p.Y;
            if (rec.IsRecording) stStatus.Text = "\u25CF Recording: " + rec.Count + " events   (" + Hotkeys.Text(cfg.RecordKey) + " to stop)";
            else if (player != null && player.IsRunning)
            {
                string w = player.Waiting;
                stStatus.Text = !string.IsNullOrEmpty(w) ? w :
                    "Playing step " + (player.CurrentStep + 1) + " / " + macro.Steps.Count +
                    (macro.Forever ? "   (repeat " + player.CurrentLoop + ", forever)" : macro.Loops > 1 ? "   (repeat " + player.CurrentLoop + " of " + macro.Loops + ")" : "") +
                    (player.ParallelCount > 0 ? "   + " + player.ParallelCount + " running at the same time" : "") +
                    "   - " + Hotkeys.Text(cfg.StopKey) + " to stop";
                if (player.CurrentStep != lastShownStep && WindowState != FormWindowState.Minimized)
                {
                    lastShownStep = player.CurrentStep;
                    lv.Invalidate();
                }
            }
        }

        // ================= hotkeys & lifetime =================
        // ================= compact mode =================
        PlayerForm compact;

        /// <summary>Hides the editor and shows the small Play / Stop window used by exported programs.</summary>
        void EnterCompact()
        {
            if (compact != null) return;
            if (macro.Steps.Count == 0) { Status("Add or record some steps first - compact mode only plays the macro."); return; }
            if (rec.IsRecording) StopRecord();
            StopAll();
            SyncOptions();
            var copy = Macro.Parse(macro.Serialize());
            copy.GameMode = cfg.GameMode;
            // the small window takes over the play / stop hotkeys
            Native.UnregisterHotKey(Handle, HK_REC);
            Native.UnregisterHotKey(Handle, HK_PLAY);
            Native.UnregisterHotKey(Handle, HK_STOP);
            string title = filePath != null ? Path.GetFileNameWithoutExtension(filePath) : "Untitled macro";
            compact = new PlayerForm(copy, title, cfg, LeaveCompact);
            compact.FormClosing += delegate(object o, FormClosingEventArgs e)
            {
                if (compact.Restoring) return;
                // closing the small window closes Bindora
                compact.Restoring = true;
                BeginInvoke(new Action(delegate { Show(); Close(); }));
            };
            Hide();
            compact.Show();
        }

        void LeaveCompact()
        {
            compact = null;
            Theme.Dark = cfg.DarkMode;
            if (miDark != null) miDark.Checked = cfg.DarkMode;
            if (darkBtn != null) darkBtn.Checked = cfg.DarkMode;
            Theme.Apply(this);
            RegisterHotkeys();
            SetMode();
            RefreshShortcutUi();
            if (!Visible) { Show(); Activate(); }
            lv.Invalidate();
        }

        void RegisterHotkeys()
        {
            var bad = new List<string>();
            if (!Hotkeys.Register(Handle, HK_REC, cfg.RecordKey)) bad.Add(Hotkeys.Text(cfg.RecordKey));
            if (!Hotkeys.Register(Handle, HK_PLAY, cfg.PlayKey)) bad.Add(Hotkeys.Text(cfg.PlayKey));
            if (!Hotkeys.Register(Handle, HK_STOP, cfg.StopKey)) bad.Add(Hotkeys.Text(cfg.StopKey));
            if (bad.Count > 0) Status("Warning: hotkey " + string.Join(", ", bad.ToArray()) + " is used by another program. Change it in Tools > Settings.");
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RegisterHotkeys();
            if (!string.IsNullOrEmpty(StartupFile) && File.Exists(StartupFile)) OpenFile(StartupFile);
        }

        protected override void WndProc(ref Message msg)
        {
            if (msg.Msg == Native.WM_HOTKEY)
            {
                int id = msg.WParam.ToInt32();
                if (id == HK_REC) ToggleRecord();
                else if (id == HK_PLAY)
                {
                    if (rec.IsRecording) StopRecord();
                    else if (player != null && player.IsRunning) player.Stop();
                    else PlayAll();
                }
                else if (id == HK_STOP) StopAll();
                return;
            }
            base.WndProc(ref msg);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!ConfirmDiscard()) { e.Cancel = true; return; }
            StopAll();
            Native.UnregisterHotKey(Handle, HK_REC);
            Native.UnregisterHotKey(Handle, HK_PLAY);
            Native.UnregisterHotKey(Handle, HK_STOP);
            cfg.Save();
            base.OnFormClosing(e);
        }
    }
}
