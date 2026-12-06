// MacroForge - the step editor dialog (one dialog that adapts to every step type)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MacroForge
{
    class StepEditor : Form
    {
        protected override void OnLoad(EventArgs e) { Theme.Apply(this); base.OnLoad(e); }

        public MacroStep Step;
        readonly Macro macro;
        readonly TableLayoutPanel tbl;
        readonly Panel scroll;
        readonly List<Row> rows = new List<Row>();
        MacroStep faMouse, faKey;   // "when found" actions

        class Row { public Control Label; public Control Ctrl; public Func<bool> Visible; }

        public StepEditor(MacroStep step, Macro m)
        {
            Step = step.Clone();
            macro = m;
            Text = "Step Settings - " + Step.Title();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var outer = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Padding = new Padding(Ui.S(10)) };
            tbl = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            scroll = new Panel { AutoScroll = true, Margin = new Padding(0) };
            scroll.Controls.Add(tbl);
            outer.Controls.Add(scroll);

            faMouse = ParseFA(StepType.MouseButton);
            faKey = ParseFA(StepType.Key);

            Build();

            var bp = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, Ui.S(8), 0, 0) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(Ui.S(80), 0) };
            var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(Ui.S(80), 0) };
            ok.Click += delegate { Commit(); DialogResult = DialogResult.OK; };
            bp.Controls.Add(cancel);
            bp.Controls.Add(ok);
            outer.Controls.Add(bp);
            Controls.Add(outer);
            CancelButton = cancel;
            UpdateVis();
        }

        MacroStep ParseFA(StepType t)
        {
            MacroStep a = null;
            try
            {
                if (!string.IsNullOrEmpty(Step.FoundAction))
                {
                    var p = MacroStep.Parse(Step.FoundAction);
                    if (p.Type == t) a = p;
                }
            }
            catch { }
            if (a == null)
            {
                a = new MacroStep();
                a.Type = t;
                if (t == StepType.Key) { a.Vk = 0x20; a.HoldMs = 0; }
                a.HoldMs = t == StepType.Key ? 0 : 0;
            }
            return a;
        }

        void Commit()
        {
            if (Step.IsCondition)
            {
                if (Step.OnFound == 2) Step.FoundAction = faMouse.Serialize();
                else if (Step.OnFound == 3) Step.FoundAction = faKey.Serialize();
            }
        }

        // ---------------- row helpers ----------------
        void AddRow(string label, Control c, Func<bool> vis)
        {
            var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, Ui.S(6), Ui.S(8), 3) };
            int r = tbl.RowCount;
            tbl.RowCount = r + 1;
            tbl.Controls.Add(l, 0, r);
            tbl.Controls.Add(c, 1, r);
            c.Anchor = AnchorStyles.Left;
            rows.Add(new Row { Label = l, Ctrl = c, Visible = vis });
        }

        void AddHeader(string text, Func<bool> vis)
        {
            var l = new Label { Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, Ui.S(12), 0, Ui.S(2)), ForeColor = Color.FromArgb(40, 70, 140) };
            int r = tbl.RowCount;
            tbl.RowCount = r + 1;
            tbl.Controls.Add(l, 0, r);
            tbl.SetColumnSpan(l, 2);
            rows.Add(new Row { Label = l, Ctrl = null, Visible = vis });
        }

        void AddNote(string text, Func<bool> vis)
        {
            var l = new Label { Text = text, AutoSize = true, MaximumSize = new Size(Ui.S(520), 0), ForeColor = Color.FromArgb(95, 100, 110), Margin = new Padding(3, 0, 3, Ui.S(4)) };
            int r = tbl.RowCount;
            tbl.RowCount = r + 1;
            tbl.Controls.Add(l, 0, r);
            tbl.SetColumnSpan(l, 2);
            rows.Add(new Row { Label = l, Ctrl = null, Visible = vis });
        }

        void Changed() { UpdateVis(); }

        void UpdateVis()
        {
            tbl.SuspendLayout();
            foreach (var r in rows)
            {
                bool v = r.Visible == null || r.Visible();
                r.Label.Visible = v;
                if (r.Ctrl != null) r.Ctrl.Visible = v;
            }
            tbl.ResumeLayout();
            var pref = tbl.GetPreferredSize(Size.Empty);
            int maxH = Math.Max(Ui.S(300), Screen.FromPoint(Cursor.Position).WorkingArea.Height - Ui.S(170));
            bool needScroll = pref.Height > maxH;
            scroll.Size = new Size(pref.Width + (needScroll ? SystemInformation.VerticalScrollBarWidth + Ui.S(6) : 0), Math.Min(pref.Height, maxH));
        }

        NumericUpDown Num(int value, int min, int max, Action<int> set)
        {
            var n = new NumericUpDown { Minimum = min, Maximum = max, Width = Ui.S(110), ThousandsSeparator = false };
            n.Value = Math.Max(min, Math.Min(max, value));
            n.ValueChanged += delegate { set((int)n.Value); Changed(); };
            return n;
        }

        ComboBox Combo(string[] items, int sel, Action<int> set)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(380) };
            c.Items.AddRange(items);
            c.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, sel));
            c.SelectedIndexChanged += delegate { set(c.SelectedIndex); Changed(); };
            return c;
        }

        CheckBox Check(string text, bool v, Action<bool> set)
        {
            var c = new CheckBox { Text = text, Checked = v, AutoSize = true };
            c.CheckedChanged += delegate { set(c.Checked); Changed(); };
            return c;
        }

        TextBox Txt(string v, Action<string> set, bool multi)
        {
            var t = new TextBox { Text = v ?? "", Width = Ui.S(360) };
            if (multi) { t.Multiline = true; t.Height = Ui.S(90); t.ScrollBars = ScrollBars.Vertical; t.AcceptsReturn = true; }
            t.TextChanged += delegate { set(t.Text); };
            return t;
        }

        static FlowLayoutPanel Flow(params Control[] cs)
        {
            var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            foreach (var c in cs) f.Controls.Add(c);
            return f;
        }

        static Button Btn(string text, EventHandler click)
        {
            var b = new Button { Text = text, AutoSize = true };
            b.Click += click;
            return b;
        }

        ComboBox LabelCombo(string value, Action<string> set)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = Ui.S(300) };
            foreach (var s in macro.Steps)
                if (s.Type == StepType.Label && !string.IsNullOrEmpty(s.Text) && !c.Items.Contains(s.Text)) c.Items.Add(s.Text);
            c.Text = value ?? "";
            c.TextChanged += delegate { set(c.Text); };
            return c;
        }

        // ---------------- shared groups ----------------
        void PosRows(MacroStep t, bool allowCurrent, Func<bool> vis)
        {
            string[] modes = allowCurrent
                ? new[] { "Exact screen spot (X, Y)", "Move by an offset from where the mouse is", "Wherever the mouse currently is", "Last found image / color (+ X, Y offset)" }
                : new[] { "Exact screen spot (X, Y)", "Move by an offset from where the mouse is (good for games)", "(no move)", "Last found image / color (+ X, Y offset)" };
            AddRow("Position:", Combo(modes, t.PosMode, v => t.PosMode = v), vis);
            var nx = Num(t.X, -100000, 100000, v => t.X = v);
            var ny = Num(t.Y, -100000, 100000, v => t.Y = v);
            var pick = Btn("Pick on screen...", delegate
            {
                Point p; Color c;
                if (ScreenPicker.PickPoint("Click the spot to use", out p, out c)) { nx.Value = p.X; ny.Value = p.Y; t.PosMode = 0; }
            });
            AddRow("X / Y:", Flow(nx, ny, pick), () => vis() && t.PosMode != 2);
            AddRow("Glide there over (ms):", Num(t.MoveMs, 0, 600000, v => t.MoveMs = v), () => vis() && t.PosMode != 2);
        }

        void RepeatRows(MacroStep t, Func<bool> vis)
        {
            AddRow("Repeat (times):", Num(t.Repeat, 1, 100000000, v => t.Repeat = v), () => vis() && !t.Forever);
            AddRow("Time between repeats (ms):", Num(t.Interval, 0, 86400000, v => t.Interval = v), () => vis() && (t.Forever || t.Repeat > 1) && t.Action != 4);
            AddRow("", Check("Repeat forever (until you press Stop)", t.Forever, v => t.Forever = v), () => vis() && t.Action != 4);
        }

        void MouseActionRows(MacroStep t, Func<bool> vis)
        {
            AddRow("Button:", Combo(MacroStep.ButtonNames, t.Button, v => t.Button = v), vis);
            AddRow("Action:", Combo(MacroStep.MouseActions, t.Action, v => t.Action = v), vis);
            AddRow("Hold time (ms):", Num(t.HoldMs, 0, 86400000, v => t.HoldMs = v), () => vis() && (t.Action == 0 || t.Action == 1 || (t.Action == 4 && !t.Forever)));
            AddRow("", Check("Hold until you press Stop", t.Forever, v => t.Forever = v), () => vis() && t.Action == 4);
            RepeatRows(t, () => vis() && t.Action != 2 && t.Action != 3);
        }

        void KeyActionRows(MacroStep t, Func<bool> vis)
        {
            var kp = new KeyPicker(t.Vk);
            kp.KeyChanged += delegate(int v) { t.Vk = v; t.Scan = 0; t.Ext = false; };
            AddRow("Key:", kp, vis);
            AddRow("Together with:", Flow(
                Check("Ctrl", (t.Mods & 1) != 0, v => t.Mods = v ? t.Mods | 1 : t.Mods & ~1),
                Check("Shift", (t.Mods & 2) != 0, v => t.Mods = v ? t.Mods | 2 : t.Mods & ~2),
                Check("Alt", (t.Mods & 4) != 0, v => t.Mods = v ? t.Mods | 4 : t.Mods & ~4),
                Check("Win", (t.Mods & 8) != 0, v => t.Mods = v ? t.Mods | 8 : t.Mods & ~8)), vis);
            AddRow("Action:", Combo(MacroStep.KeyActions, t.Action, v => t.Action = v), vis);
            AddRow("Hold time (ms):", Num(t.HoldMs, 0, 86400000, v => t.HoldMs = v), () => vis() && (t.Action == 0 || t.Action == 1 || (t.Action == 4 && !t.Forever)));
            AddRow("", Check("Hold until you press Stop", t.Forever, v => t.Forever = v), () => vis() && t.Action == 4);
            AddRow("", Check("Auto-repeat while held (like holding a key in a text box)", t.AutoRepeat, v => t.AutoRepeat = v), () => vis() && t.Action == 4);
            RepeatRows(t, () => vis() && t.Action != 2 && t.Action != 3);
        }

        Label RegionLabel()
        {
            var l = new Label { AutoSize = true, Margin = new Padding(3, Ui.S(6), 3, 3) };
            l.Text = Step.RW > 0 ? Step.RX + ", " + Step.RY + "  (" + Step.RW + " x " + Step.RH + ")" : "(not set)";
            return l;
        }

        void RegionRows(string what)
        {
            var s = Step;
            AddRow("Search:", Combo(new[] { "Whole screen (all monitors)", "Only inside an area I choose (faster)" }, s.UseRegion ? 1 : 0, v => s.UseRegion = v == 1), null);
            var lbl = RegionLabel();
            var pick = Btn("Choose area...", delegate
            {
                Rectangle r; Bitmap b;
                if (ScreenPicker.PickRect("Drag a box around the area to search for " + what, out r, out b))
                {
                    b.Dispose();
                    s.RX = r.X; s.RY = r.Y; s.RW = r.Width; s.RH = r.Height;
                    lbl.Text = s.RX + ", " + s.RY + "  (" + s.RW + " x " + s.RH + ")";
                }
            });
            AddRow("Area:", Flow(lbl, pick), () => s.UseRegion);
        }

        void ConditionRows(string thing)
        {
            var s = Step;
            AddHeader("If it is not there right away", s.Type == StepType.IfIteration ? (Func<bool>)(() => false) : null);
            AddRow("Waiting:", Combo(new[] { "Check once, don't wait", "Keep checking for up to...", "Keep checking until it shows up (forever)" }, s.TimeoutMode, v => s.TimeoutMode = v),
                () => s.Type != StepType.IfIteration);
            AddRow("Up to (ms):", Num(s.Timeout, 0, 86400000, v => s.Timeout = v), () => s.TimeoutMode == 1 && s.Type != StepType.IfIteration);
            AddRow("Check every (ms):", Num(s.CheckEvery, 10, 600000, v => s.CheckEvery = v), () => s.TimeoutMode != 0 && s.Type != StepType.IfIteration);

            AddHeader("When " + thing + " IS found", null);
            bool spot = s.Type != StepType.IfIteration;
            AddRow("Do this:", Combo(new[] {
                "Nothing - just go on to the next step",
                spot ? "Move the mouse onto it" : "Move the mouse (stays put)",
                spot ? "Mouse action on it (click, double, hold, repeat...)" : "Mouse action at the mouse position",
                "Keyboard action (press, hold, repeat N times / forever)",
                "Go to a label" }, s.OnFound, v => s.OnFound = v), null);
            if (spot && s.Type != StepType.WaitWindow)
                AddRow("Aim offset from center X / Y:", Flow(Num(s.OffX, -10000, 10000, v => s.OffX = v), Num(s.OffY, -10000, 10000, v => s.OffY = v)), () => s.OnFound == 1 || s.OnFound == 2);
            MouseActionRows(faMouse, () => s.OnFound == 2);
            KeyActionRows(faKey, () => s.OnFound == 3);
            AddRow("Label:", LabelCombo(s.FoundLabel, v => s.FoundLabel = v), () => s.OnFound == 4);
            AddNote("Tip: later Mouse steps can use \"Last found image / color\" as their position.", () => spot);

            AddHeader("When " + thing + " is NOT found", null);
            AddRow("Do this:", Combo(new[] {
                "Go on to the next step",
                "Skip the next few steps",
                "Go to a label",
                "Stop the macro",
                "Start the macro over from the top" }, s.OnNotFound, v => s.OnNotFound = v), null);
            AddRow("Steps to skip:", Num(s.SkipCount, 1, 100000, v => s.SkipCount = v), () => s.OnNotFound == 1);
            AddRow("Label:", LabelCombo(s.NotFoundLabel, v => s.NotFoundLabel = v), () => s.OnNotFound == 2);
        }

        // ---------------- per type ----------------
        void Build()
        {
            var s = Step;
            switch (s.Type)
            {
                case StepType.MouseMove:
                    PosRows(s, false, () => true);
                    break;

                case StepType.MouseButton:
                    MouseActionRows(s, () => true);
                    PosRows(s, true, () => true);
                    break;

                case StepType.MouseWheel:
                    {
                        int notches = Math.Max(1, Math.Abs(s.Wheel) / 120);
                        int dir = s.Horizontal ? (s.Wheel > 0 ? 3 : 2) : (s.Wheel > 0 ? 0 : 1);
                        Action apply = null;
                        var cDir = Combo(new[] { "Up", "Down", "Left", "Right" }, dir, v => { dir = v; apply(); });
                        var nN = Num(notches, 1, 1000, v => { notches = v; apply(); });
                        apply = delegate
                        {
                            s.Horizontal = dir >= 2;
                            s.Wheel = (dir == 0 || dir == 3 ? 120 : -120) * notches;
                        };
                        AddRow("Direction:", cDir, null);
                        AddRow("Notches:", nN, null);
                        AddRow("Repeat (times):", Num(s.Repeat, 1, 100000000, v => s.Repeat = v), () => !s.Forever);
                        AddRow("Time between (ms):", Num(s.Interval, 0, 86400000, v => s.Interval = v), () => s.Forever || s.Repeat > 1);
                        AddRow("", Check("Repeat forever (until you press Stop)", s.Forever, v => s.Forever = v), null);
                        PosRows(s, true, () => true);
                        break;
                    }

                case StepType.Key:
                    KeyActionRows(s, () => true);
                    break;

                case StepType.TypeText:
                    AddRow("Text to type:", Txt(s.Text, v => s.Text = v, true), null);
                    AddRow("Delay per letter (ms):", Num(s.Interval, 0, 10000, v => s.Interval = v), null);
                    break;

                case StepType.Delay:
                    AddNote("Waits for the time below, then goes on.", null);
                    break;

                case StepType.FindImage:
                    {
                        var pb = new PictureBox { Width = Ui.S(260), Height = Ui.S(120), SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
                        var img = s.GetImage();
                        if (img != null) pb.Image = new Bitmap(img);
                        AddRow("Picture to find:", pb, null);
                        AddRow("", Flow(
                            Btn("Capture from screen...", delegate
                            {
                                Rectangle r; Bitmap b;
                                if (ScreenPicker.PickRect("Drag a box around the thing to find (keep it small and unique)", out r, out b))
                                {
                                    s.SetImage(b);
                                    if (pb.Image != null) pb.Image.Dispose();
                                    pb.Image = b;
                                }
                            }),
                            Btn("Load picture file...", delegate
                            {
                                using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.bmp;*.jpg;*.jpeg;*.gif|All files|*.*" })
                                {
                                    if (d.ShowDialog(this) != DialogResult.OK) return;
                                    try
                                    {
                                        using (var tmp = new Bitmap(d.FileName))
                                        {
                                            var b = new Bitmap(tmp);
                                            s.SetImage(b);
                                            if (pb.Image != null) pb.Image.Dispose();
                                            pb.Image = b;
                                        }
                                    }
                                    catch (Exception ex) { MessageBox.Show(this, "Could not load picture: " + ex.Message); }
                                }
                            }),
                            Btn("Test now", delegate { TestFind(); })), null);
                        RegionRows("the picture");
                        AddRow("Color tolerance (0-255):", Num(s.Tolerance, 0, 255, v => s.Tolerance = v), null);
                        AddRow("Allowed different pixels (%):", Num(s.Fuzz, 0, 60, v => s.Fuzz = v), null);
                        AddNote("Raise tolerance / different pixels if it fails to find a picture that is clearly on screen.", null);
                        ConditionRows("the picture");
                        break;
                    }

                case StepType.PixelColor:
                    {
                        AddRow("Where:", Combo(new[] { "At one exact spot (X, Y)", "Anywhere inside an area" }, s.UseRegion ? 1 : 0, v => s.UseRegion = v == 1), null);
                        var nx = Num(s.X, -100000, 100000, v => s.X = v);
                        var ny = Num(s.Y, -100000, 100000, v => s.Y = v);
                        var sw = new Panel { Width = Ui.S(26), Height = Ui.S(22), BackColor = Color.FromArgb(s.Color | unchecked((int)0xFF000000)), BorderStyle = BorderStyle.FixedSingle };
                        Theme.Keep(sw);
                        var hex = new TextBox { Text = ScreenUtil.Hex(s.Color), Width = Ui.S(80) };
                        hex.TextChanged += delegate { int c; if (ScreenUtil.TryParseHex(hex.Text, out c)) { s.Color = c; sw.BackColor = Color.FromArgb(c); } };
                        AddRow("X / Y:", Flow(nx, ny, Btn("Pick spot + color...", delegate
                        {
                            Point p; Color c;
                            if (ScreenPicker.PickPoint("Click the pixel to check", out p, out c)) { nx.Value = p.X; ny.Value = p.Y; hex.Text = ScreenUtil.Hex(c); }
                        })), () => !s.UseRegion);
                        var lbl = RegionLabel();
                        AddRow("Area:", Flow(lbl, Btn("Choose area...", delegate
                        {
                            Rectangle r; Bitmap b;
                            if (ScreenPicker.PickRect("Drag a box around the area to search for the color", out r, out b))
                            {
                                b.Dispose();
                                s.RX = r.X; s.RY = r.Y; s.RW = r.Width; s.RH = r.Height;
                                lbl.Text = s.RX + ", " + s.RY + "  (" + s.RW + " x " + s.RH + ")";
                            }
                        })), () => s.UseRegion);
                        AddRow("Color:", Flow(sw, hex, Btn("Pick color...", delegate
                        {
                            Point p; Color c;
                            if (ScreenPicker.PickPoint("Click a pixel with the color you want", out p, out c)) hex.Text = ScreenUtil.Hex(c);
                        })), null);
                        AddRow("Color tolerance (0-255):", Num(s.Tolerance, 0, 255, v => s.Tolerance = v), null);
                        ConditionRows("the color");
                        break;
                    }

                case StepType.Chase:
                    {
                        AddNote("Finds the enemy nearest to your character and walks toward it. When it is close enough it can attack, then go after the next one.", null);
                        AddHeader("What to chase", null);
                        AddRow("Look for:", Combo(new[] { "A picture (capture the enemy or its name tag)", "A color (e.g. a red health bar or name)" }, s.ChaseMode, v => s.ChaseMode = v), null);
                        var pb = new PictureBox { Width = Ui.S(260), Height = Ui.S(100), SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
                        var img0 = s.GetImage();
                        if (img0 != null) pb.Image = new Bitmap(img0);
                        AddRow("Picture:", pb, () => s.ChaseMode == 0);
                        AddRow("", Flow(
                            Btn("Capture from screen...", delegate
                            {
                                Rectangle r; Bitmap b;
                                if (ScreenPicker.PickRect("Drag a box around ONE enemy (or its name tag)", out r, out b))
                                {
                                    s.SetImage(b);
                                    if (pb.Image != null) pb.Image.Dispose();
                                    pb.Image = b;
                                }
                            }),
                            Btn("Load picture file...", delegate
                            {
                                using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.bmp;*.jpg;*.jpeg;*.gif|All files|*.*" })
                                {
                                    if (d.ShowDialog(this) != DialogResult.OK) return;
                                    try
                                    {
                                        using (var tmp = new Bitmap(d.FileName))
                                        {
                                            var b = new Bitmap(tmp);
                                            s.SetImage(b);
                                            if (pb.Image != null) pb.Image.Dispose();
                                            pb.Image = b;
                                        }
                                    }
                                    catch (Exception ex) { MessageBox.Show(this, "Could not load picture: " + ex.Message); }
                                }
                            })), () => s.ChaseMode == 0);
                        AddRow("Allowed different pixels (%):", Num(s.Fuzz, 0, 60, v => s.Fuzz = v), () => s.ChaseMode == 0);
                        var csw = new Panel { Width = Ui.S(26), Height = Ui.S(22), BackColor = Color.FromArgb(s.Color | unchecked((int)0xFF000000)), BorderStyle = BorderStyle.FixedSingle };
                        Theme.Keep(csw);
                        var chex = new TextBox { Text = ScreenUtil.Hex(s.Color), Width = Ui.S(80) };
                        chex.TextChanged += delegate { int cv; if (ScreenUtil.TryParseHex(chex.Text, out cv)) { s.Color = cv; csw.BackColor = Color.FromArgb(cv); } };
                        AddRow("Color:", Flow(csw, chex, Btn("Pick color...", delegate
                        {
                            Point p; Color c;
                            if (ScreenPicker.PickPoint("Click a pixel of the enemy's color (name, health bar...)", out p, out c)) chex.Text = ScreenUtil.Hex(c);
                        })), () => s.ChaseMode == 1);
                        AddRow("Color tolerance (0-255):", Num(s.Tolerance, 0, 255, v => s.Tolerance = v), null);
                        RegionRows("enemies");

                        AddHeader("Where your character is", null);
                        AddRow("Character:", Combo(new[] { "In the middle of the search area / screen", "At an exact spot (X, Y)" }, s.PlayerPos, v => s.PlayerPos = v), null);
                        var px = Num(s.X, -100000, 100000, v => s.X = v);
                        var py = Num(s.Y, -100000, 100000, v => s.Y = v);
                        AddRow("X / Y:", Flow(px, py, Btn("Pick on screen...", delegate
                        {
                            Point p; Color c;
                            if (ScreenPicker.PickPoint("Click your character", out p, out c)) { px.Value = p.X; py.Value = p.Y; }
                        })), () => s.PlayerPos == 1);
                        AddRow("Ignore things closer than (px):", Num(s.IgnoreRadius, 0, 3000, v => s.IgnoreRadius = v), null);
                        AddNote("So it doesn't chase your own character, name tag or health bar.", null);

                        AddHeader("How to move", null);
                        AddRow("Move by:", Combo(new[] {
                            "Holding W / A / S / D (top-down or third-person games)",
                            "Turning the camera with the mouse + holding forward (3D games)",
                            "Clicking on the enemy (click-to-move games)" }, s.MoveStyle, v => s.MoveStyle = v), null);
                        var kf = new KeyPicker(s.KeyFwd); kf.KeyChanged += delegate(int v) { s.KeyFwd = v; };
                        var kl = new KeyPicker(s.KeyLeft); kl.KeyChanged += delegate(int v) { s.KeyLeft = v; };
                        var kb = new KeyPicker(s.KeyBack); kb.KeyChanged += delegate(int v) { s.KeyBack = v; };
                        var kr = new KeyPicker(s.KeyRight); kr.KeyChanged += delegate(int v) { s.KeyRight = v; };
                        AddRow("Forward key:", kf, () => s.MoveStyle != 2);
                        AddRow("Left key:", kl, () => s.MoveStyle == 0);
                        AddRow("Back key:", kb, () => s.MoveStyle == 0);
                        AddRow("Right key:", kr, () => s.MoveStyle == 0);
                        AddRow("Turn speed (%):", Num(s.TurnSpeed, 1, 500, v => s.TurnSpeed = v), () => s.MoveStyle == 1);
                        AddRow("", Check("Hold the right mouse button while turning (Roblox and most 3D games; untick if you use Shift Lock)", s.TurnHoldRmb, v => s.TurnHoldRmb = v), () => s.MoveStyle == 1);
                        AddRow("", Check("Turn around to look for enemies when none are visible", s.SpinSearch, v => s.SpinSearch = v), () => s.MoveStyle == 1);
                        AddRow("Click with:", Combo(MacroStep.ButtonNames, s.Button, v => s.Button = v), () => s.MoveStyle == 2);
                        AddRow("Dead zone (px):", Num(s.DeadZone, 0, 3000, v => s.DeadZone = v), () => s.MoveStyle != 2);
                        AddNote("Dead zone = how far off-center the enemy can be before it side-steps / turns.", () => s.MoveStyle != 2);
                        AddRow("Look again every (ms):", Num(s.CheckEvery, 10, 5000, v => s.CheckEvery = v), null);

                        AddHeader("When you reach it", null);
                        AddRow("Close enough at (px):", Num(s.CloseDist, 0, 5000, v => s.CloseDist = v), null);
                        AddRow("Do this:", Combo(new[] {
                            "Nothing - go on to the next step",
                            "Move the mouse onto it",
                            "Mouse action (attack click, hold, repeat...)",
                            "Keyboard action (attack key, hold, repeat...)",
                            "Go to a label" }, s.OnFound, v => s.OnFound = v), null);
                        MouseActionRows(faMouse, () => s.OnFound == 2);
                        KeyActionRows(faKey, () => s.OnFound == 3);
                        AddRow("Label:", LabelCombo(s.FoundLabel, v => s.FoundLabel = v), () => s.OnFound == 4);
                        AddRow("", Check("Keep chasing: after attacking, go after the next enemy (never finishes)", s.KeepChasing, v => s.KeepChasing = v), () => s.OnFound != 4);

                        AddHeader("When no enemy is visible", null);
                        AddRow("Waiting:", Combo(new[] { "Give up right away", "Keep looking for up to...", "Keep looking forever" }, s.TimeoutMode, v => s.TimeoutMode = v), null);
                        AddRow("Up to (ms):", Num(s.Timeout, 0, 86400000, v => s.Timeout = v), () => s.TimeoutMode == 1);
                        AddRow("Then:", Combo(new[] {
                            "Go on to the next step",
                            "Skip the next few steps",
                            "Go to a label",
                            "Stop the macro",
                            "Start the macro over from the top" }, s.OnNotFound, v => s.OnNotFound = v), () => s.TimeoutMode != 2);
                        AddRow("Steps to skip:", Num(s.SkipCount, 1, 100000, v => s.SkipCount = v), () => s.TimeoutMode != 2 && s.OnNotFound == 1);
                        AddRow("Label:", LabelCombo(s.NotFoundLabel, v => s.NotFoundLabel = v), () => s.TimeoutMode != 2 && s.OnNotFound == 2);
                        AddRow("", Btn("Test: show me the nearest target right now", delegate { TestChase(); }), null);
                        break;
                    }

                case StepType.WaitWindow:
                    AddRow("Window title contains:", Txt(s.Text, v => s.Text = v, false), null);
                    AddRow("", Check("Bring the window to the front when found", s.Activate, v => s.Activate = v), null);
                    ConditionRows("the window");
                    break;

                case StepType.IfIteration:
                    AddNote("Only works inside a Repeat block. True on the chosen pass (1 = first time through).", null);
                    AddRow("Repeat number:", Num(s.Repeat, 1, 100000000, v => s.Repeat = v), null);
                    ConditionRows("the number");
                    break;

                case StepType.Run:
                    {
                        var tb = Txt(s.Text, v => s.Text = v, false);
                        AddRow("Program, file or website:", Flow(tb, Btn("Browse...", delegate
                        {
                            using (var d = new OpenFileDialog { Filter = "All files|*.*" })
                                if (d.ShowDialog(this) == DialogResult.OK) tb.Text = d.FileName;
                        })), null);
                        AddRow("Arguments (optional):", Txt(s.Args, v => s.Args = v, false), null);
                        AddNote("Examples: notepad.exe   |   https://example.com   |   C:\\Games\\game.exe", null);
                        break;
                    }

                case StepType.Label:
                    AddRow("Label name:", Txt(s.Text, v => s.Text = v, false), null);
                    AddNote("'Go to' steps and find/check steps can jump here.", null);
                    break;

                case StepType.Goto:
                    AddRow("Go to label:", LabelCombo(s.Text, v => s.Text = v), null);
                    break;

                case StepType.LoopStart:
                    AddRow("Repeat the block (times):", Num(s.Repeat, 0, 100000000, v => s.Repeat = v), () => !s.Forever);
                    AddRow("", Check("Repeat forever (until you press Stop)", s.Forever, v => s.Forever = v), null);
                    AddNote("Everything between this step and its 'End repeat' runs again and again.", null);
                    break;

                case StepType.LoopEnd:
                    AddNote("Marks the end of a Repeat block.", null);
                    break;

                case StepType.ParallelStart:
                    AddNote("The steps between this and 'End same-time block' run on their own, AT THE SAME TIME as the steps after the block.\n" +
                            "Example: put key spam in here, and put your movement after the block.", null);
                    AddRow("", Check("Keep repeating until the rest of the macro ends", s.Forever, v => s.Forever = v), null);
                    AddRow("Or repeat it (times):", Num(s.Repeat, 1, 100000000, v => s.Repeat = v), () => !s.Forever);
                    AddNote("With a set number of repeats, the macro waits for this block to finish before it ends.", () => !s.Forever);
                    break;

                case StepType.ParallelEnd:
                    AddNote("Marks the end of a 'Run at the same time' block.", null);
                    break;

                case StepType.Comment:
                    AddRow("Comment:", Txt(s.Text, v => s.Text = v, true), null);
                    break;

                case StepType.Stop:
                    AddNote("Stops the macro completely (including all repeats).", null);
                    break;
            }

            AddHeader("Timing", null);
            AddRow(s.Type == StepType.Delay ? "Wait (ms):" : "Wait before this step (ms):", Num(s.Delay, 0, 86400000, v => s.Delay = v), null);
            AddRow("Add random extra (ms):", Num(s.RandomDelay, 0, 3600000, v => s.RandomDelay = v), null);
            AddRow("", Check("Step is enabled", s.Enabled, v => s.Enabled = v), null);
        }

        void TestChase()
        {
            var s = Step;
            if (s.ChaseMode == 0 && s.GetImage() == null) { MessageBox.Show(this, "Capture or load a picture of the enemy first."); return; }
            s.PixCache = null;
            var hidden = ScreenPicker.HideAll();
            bool ok;
            Point p;
            try { ok = Player.ChaseFind(s, out p); }
            finally { ScreenPicker.RestoreAll(hidden); }
            Point pl = Player.ChasePlayer(s);
            if (!ok)
            {
                MessageBox.Show(this, "No target found right now.\nMake sure an enemy is on screen, check the color / picture, raise the tolerance, or lower 'Ignore things closer than'.", "Test");
                return;
            }
            int dx = p.X - pl.X, dy = p.Y - pl.Y;
            int dist = (int)Math.Sqrt((double)dx * dx + (double)dy * dy);
            string dir = (dy < -Step.DeadZone ? "ahead/up " : dy > Step.DeadZone ? "behind/down " : "") + (dx > Step.DeadZone ? "to the right" : dx < -Step.DeadZone ? "to the left" : "straight on");
            System.Windows.Forms.Cursor.Position = p;
            MessageBox.Show(this, "Nearest target at " + p.X + ", " + p.Y + " - " + dist + " px from your character (" + dir + ").\n" +
                (dist <= Step.CloseDist ? "That's close enough - it would attack now." : "It would walk toward it.") + "\nThe mouse was moved onto it.", "Test");
        }

        void TestFind()
        {
            var s = Step;
            var img = s.GetImage();
            if (img == null) { MessageBox.Show(this, "Capture or load a picture first."); return; }
            var hidden = ScreenPicker.HideAll();
            bool ok;
            Point p;
            var t = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var px = Finder.Pixels(img);
                Rectangle r = s.UseRegion && s.RW > 0 ? new Rectangle(s.RX, s.RY, s.RW, s.RH) : ScreenUtil.Virtual;
                ok = Finder.FindImage(px, img.Width, img.Height, r, s.Tolerance, s.Fuzz, out p);
            }
            finally { ScreenPicker.RestoreAll(hidden); }
            if (ok)
            {
                System.Windows.Forms.Cursor.Position = new Point(p.X + s.OffX, p.Y + s.OffY);
                MessageBox.Show(this, "Found it at " + p.X + ", " + p.Y + " (" + t.ElapsedMilliseconds + " ms).\nThe mouse was moved onto it.", "Test");
            }
            else MessageBox.Show(this, "Not found on screen right now (" + t.ElapsedMilliseconds + " ms).\nMake sure it is visible, or raise the tolerance.", "Test");
        }
    }
}
