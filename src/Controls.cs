// MacroForge - small reusable UI pieces: key picker, hotkey box, screen picker, input box
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MacroForge
{
    class KeyItem
    {
        public int Vk; public string Name; public bool Header;
        public KeyItem(int vk, string name) { Vk = vk; Name = name; }
        public override string ToString() { return Name; }
    }

    /// <summary>All keys you can pick, in groups.</summary>
    static class KeyCatalog
    {
        public class Group
        {
            public string Name;
            public List<KeyItem> Keys = new List<KeyItem>();
            public Group(string name) { Name = name; }
            public Group Add(int vk, string name) { Keys.Add(new KeyItem(vk, name)); return this; }
        }

        static List<Group> groups;
        static Dictionary<int, string> names;

        public static List<Group> Groups
        {
            get
            {
                if (groups != null) return groups;
                groups = new List<Group>();
                var letters = new Group("Letters");
                for (int v = 0x41; v <= 0x5A; v++) letters.Add(v, ((char)v).ToString());
                var numbers = new Group("Numbers");
                for (int v = 0x30; v <= 0x39; v++) numbers.Add(v, ((char)v).ToString());
                var fkeys = new Group("Function Keys");
                for (int i = 1; i <= 24; i++) fkeys.Add(0x6F + i, "F" + i);
                var nav = new Group("Arrows & Navigation")
                    .Add(0x26, "Up Arrow").Add(0x28, "Down Arrow").Add(0x25, "Left Arrow").Add(0x27, "Right Arrow")
                    .Add(0x24, "Home").Add(0x23, "End").Add(0x21, "Page Up").Add(0x22, "Page Down")
                    .Add(0x2D, "Insert").Add(0x2E, "Delete");
                var common = new Group("Common Keys")
                    .Add(0x20, "Space").Add(0x0D, "Enter").Add(0x09, "Tab").Add(0x08, "Backspace").Add(0x1B, "Esc");
                var mods = new Group("Modifiers")
                    .Add(0x10, "Shift").Add(0x11, "Ctrl").Add(0x12, "Alt").Add(0x5B, "Windows")
                    .Add(0xA0, "Left Shift").Add(0xA1, "Right Shift").Add(0xA2, "Left Ctrl").Add(0xA3, "Right Ctrl")
                    .Add(0xA4, "Left Alt").Add(0xA5, "Right Alt").Add(0x5C, "Right Windows").Add(0x14, "Caps Lock");
                var pad = new Group("Number Pad");
                for (int i = 0; i <= 9; i++) pad.Add(0x60 + i, "NumPad " + i);
                pad.Add(0x6A, "NumPad *").Add(0x6B, "NumPad +").Add(0x6D, "NumPad -").Add(0x6E, "NumPad .").Add(0x6F, "NumPad /").Add(0x90, "Num Lock");
                var sym = new Group("Symbols")
                    .Add(0xC0, "` (backtick)").Add(0xBD, "- (minus)").Add(0xBB, "= (equals)")
                    .Add(0xDB, "[ (left bracket)").Add(0xDD, "] (right bracket)").Add(0xDC, "\\ (backslash)")
                    .Add(0xBA, "; (semicolon)").Add(0xDE, "' (quote)").Add(0xBC, ", (comma)").Add(0xBE, ". (period)").Add(0xBF, "/ (slash)");
                var media = new Group("Media & System")
                    .Add(0xB3, "Play / Pause").Add(0xB2, "Media Stop").Add(0xB0, "Next Track").Add(0xB1, "Previous Track")
                    .Add(0xAF, "Volume Up").Add(0xAE, "Volume Down").Add(0xAD, "Mute")
                    .Add(0x2C, "Print Screen").Add(0x91, "Scroll Lock").Add(0x13, "Pause / Break").Add(0x5D, "Menu (Apps)")
                    .Add(0xA6, "Browser Back").Add(0xA7, "Browser Forward").Add(0xA8, "Browser Refresh").Add(0xAC, "Browser Home");
                groups.AddRange(new[] { letters, numbers, fkeys, nav, common, mods, pad, sym, media });
                return groups;
            }
        }

        /// <summary>Friendly name for a key, or null if it isn't in the catalog.</summary>
        public static string Name(int vk)
        {
            if (names == null)
            {
                names = new Dictionary<int, string>();
                foreach (var g in Groups) foreach (var k in g.Keys) if (!names.ContainsKey(k.Vk)) names[k.Vk] = k.Name;
            }
            string n;
            return names.TryGetValue(vk, out n) ? n : null;
        }
    }

    /// <summary>Text box that captures the next key pressed (any key, even Tab / Alt / F10).</summary>
    class KeyCaptureBox : TextBox
    {
        public event Action<int> Captured;
        public KeyCaptureBox()
        {
            ReadOnly = true;
            BackColor = SystemColors.Window;
            Text = "click here, press a key";
        }
        protected override bool IsInputKey(Keys keyData) { return true; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (msg.Msg == 0x100 || msg.Msg == 0x104)
            {
                int vk = (int)(keyData & Keys.KeyCode);
                Text = MacroStep.KeyName(vk);
                var h = Captured;
                if (h != null) h(vk);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            // Print Screen only arrives as key-up
            if (e.KeyCode == Keys.PrintScreen)
            {
                Text = MacroStep.KeyName((int)Keys.PrintScreen);
                var h = Captured;
                if (h != null) h((int)Keys.PrintScreen);
            }
            base.OnKeyUp(e);
        }
    }

    /// <summary>Grouped key dropdown (headings can't be selected) plus a "press a key" box.</summary>
    class KeyPicker : FlowLayoutPanel
    {
        readonly ComboBox combo;
        readonly Font headerFont;
        int lastIndex = -1;
        bool adjusting;
        public event Action<int> KeyChanged;

        public KeyPicker(int vk)
        {
            AutoSize = true;
            WrapContents = false;
            Margin = new Padding(0);
            combo = new ComboBox();
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.ItemHeight = Math.Max(Ui.S(18), Font.Height + Ui.S(3));
            combo.Width = Ui.S(170);
            combo.MaxDropDownItems = 22;
            headerFont = new Font(Font, FontStyle.Bold);
            foreach (var g in KeyCatalog.Groups)
            {
                combo.Items.Add(new KeyItem(-1, g.Name) { Header = true });
                foreach (var k in g.Keys) combo.Items.Add(k);
            }
            combo.DrawItem += DrawKeyItem;
            Select(vk);
            combo.SelectedIndexChanged += delegate
            {
                if (adjusting) return;
                int i = combo.SelectedIndex;
                if (i < 0) return;
                var it = (KeyItem)combo.Items[i];
                if (it.Header)
                {
                    // skip over headings in the direction the user was moving
                    int dir = i < lastIndex ? -1 : 1;
                    int j = i;
                    while (j >= 0 && j < combo.Items.Count && ((KeyItem)combo.Items[j]).Header) j += dir;
                    if (j < 0 || j >= combo.Items.Count) { j = i; while (j < combo.Items.Count && ((KeyItem)combo.Items[j]).Header) j++; }
                    adjusting = true;
                    combo.SelectedIndex = Math.Min(j, combo.Items.Count - 1);
                    adjusting = false;
                    it = (KeyItem)combo.SelectedItem;
                }
                lastIndex = combo.SelectedIndex;
                var h = KeyChanged;
                if (h != null && !it.Header) h(it.Vk);
            };
            var cap = new KeyCaptureBox();
            cap.Width = Ui.S(160);
            cap.Captured += delegate(int v) { Select(v); };
            Controls.Add(combo);
            Controls.Add(new Label { Text = "or", AutoSize = true, Margin = new Padding(4, 7, 4, 0) });
            Controls.Add(cap);
        }

        void DrawKeyItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var it = (KeyItem)combo.Items[e.Index];
            bool inBox = (e.State & DrawItemState.ComboBoxEdit) != 0;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (it.Header && !inBox)
            {
                using (var b = new SolidBrush(Theme.Back(238, 241, 246))) e.Graphics.FillRectangle(b, e.Bounds);
                var r = new Rectangle(e.Bounds.X + Ui.S(4), e.Bounds.Y, e.Bounds.Width - Ui.S(4), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, it.Name.ToUpperInvariant(), headerFont, r, Theme.Fore(70, 90, 130), flags);
                return;
            }
            e.DrawBackground();
            var tr = new Rectangle(e.Bounds.X + (inBox ? Ui.S(2) : Ui.S(16)), e.Bounds.Y, e.Bounds.Width - Ui.S(16), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, it.Name, combo.Font, tr, e.ForeColor, flags);
            e.DrawFocusRectangle();
        }

        public void Select(int vk)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                var it = (KeyItem)combo.Items[i];
                if (!it.Header && it.Vk == vk) { combo.SelectedIndex = i; return; }
            }
            if (vk <= 0) return;
            // a key that isn't in the list (e.g. captured from an unusual keyboard): add it under "Other"
            bool hasOther = false;
            foreach (KeyItem it in combo.Items) if (it.Header && it.Name == "Other") hasOther = true;
            if (!hasOther) combo.Items.Add(new KeyItem(-1, "Other") { Header = true });
            combo.Items.Add(new KeyItem(vk, MacroStep.KeyName(vk)));
            combo.SelectedIndex = combo.Items.Count - 1;
        }
    }

    /// <summary>Captures a hotkey combination like Ctrl+Shift+F8.</summary>
    class HotkeyBox : TextBox
    {
        Keys value;
        public Keys Value { get { return value; } set { this.value = value; Text = Hotkeys.Text(value); } }
        public HotkeyBox() { ReadOnly = true; BackColor = SystemColors.Window; Width = Ui.S(160); }
        protected override bool IsInputKey(Keys keyData) { return true; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (msg.Msg == 0x100 || msg.Msg == 0x104)
            {
                Keys code = keyData & Keys.KeyCode;
                if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu || code == Keys.LWin || code == Keys.RWin) return true;
                Value = keyData;
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>Full-screen overlay to pick a point/color or drag out a rectangle.</summary>
    class ScreenPicker : Form
    {
        readonly Bitmap shot;
        readonly Rectangle vs;
        readonly bool rectMode;
        readonly string hint;
        Point dragStart, mouse;
        bool dragging;
        Rectangle sel;
        public Rectangle ResultRect;
        public Point ResultPoint;
        public Color ResultColor;

        ScreenPicker(Bitmap shot, Rectangle vs, bool rectMode, string hint)
        {
            this.shot = shot; this.vs = vs; this.rectMode = rectMode; this.hint = hint;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = vs;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            mouse = PointToClientSafe(System.Windows.Forms.Cursor.Position);
        }

        Point PointToClientSafe(Point screen) { return new Point(screen.X - vs.X, screen.Y - vs.Y); }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = vs;
            Activate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
            if (!rectMode)
            {
                int x = Math.Max(0, Math.Min(shot.Width - 1, e.X)), y = Math.Max(0, Math.Min(shot.Height - 1, e.Y));
                ResultPoint = new Point(vs.X + x, vs.Y + y);
                ResultColor = shot.GetPixel(x, y);
                DialogResult = DialogResult.OK;
                return;
            }
            dragging = true;
            dragStart = e.Location;
            sel = new Rectangle(e.Location, Size.Empty);
        }

        static Rectangle Norm(Point a, Point b)
        {
            return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = e.Location;
            if (dragging) sel = Norm(dragStart, e.Location);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            sel = Norm(dragStart, e.Location);
            if (sel.Width < 3 || sel.Height < 3) { sel = Rectangle.Empty; Invalidate(); return; }
            ResultRect = new Rectangle(vs.X + sel.X, vs.Y + sel.Y, sel.Width, sel.Height);
            DialogResult = DialogResult.OK;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImage(shot, new Rectangle(0, 0, shot.Width, shot.Height), new Rectangle(0, 0, shot.Width, shot.Height), GraphicsUnit.Pixel);
            if (rectMode)
            {
                using (var dim = new SolidBrush(Color.FromArgb(100, 0, 0, 0)))
                using (var r = new Region(ClientRectangle))
                {
                    if (sel.Width > 0 && sel.Height > 0) r.Exclude(sel);
                    g.FillRegion(dim, r);
                }
                if (sel.Width > 0)
                {
                    using (var pen = new Pen(Color.Red, 2)) g.DrawRectangle(pen, sel);
                    DrawTag(g, sel.Width + " x " + sel.Height, new Point(sel.Left, Math.Max(0, sel.Top - Ui.S(22))));
                }
            }
            // hint banner on the primary monitor
            var prim = Screen.PrimaryScreen.Bounds;
            DrawTag(g, hint + "     (Esc or right-click = cancel)", new Point(prim.X - vs.X + Ui.S(20), prim.Y - vs.Y + Ui.S(20)));

            // magnifier
            int n = 15, z = Ui.S(8);
            int mx = mouse.X + Ui.S(24), my = mouse.Y + Ui.S(24);
            if (mx + n * z > Width) mx = mouse.X - Ui.S(24) - n * z;
            if (my + n * z + Ui.S(26) > Height) my = mouse.Y - Ui.S(24) - n * z - Ui.S(26);
            var dst = new Rectangle(mx, my, n * z, n * z);
            var src = new Rectangle(mouse.X - n / 2, mouse.Y - n / 2, n, n);
            g.FillRectangle(Brushes.Black, dst);
            var oldI = g.InterpolationMode; var oldP = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(shot, dst, src, GraphicsUnit.Pixel);
            g.InterpolationMode = oldI; g.PixelOffsetMode = oldP;
            g.DrawRectangle(Pens.White, dst);
            g.DrawRectangle(Pens.Red, dst.X + (n / 2) * z, dst.Y + (n / 2) * z, z, z);
            string col = "";
            if (mouse.X >= 0 && mouse.Y >= 0 && mouse.X < shot.Width && mouse.Y < shot.Height)
                col = "  " + ScreenUtil.Hex(shot.GetPixel(mouse.X, mouse.Y));
            DrawTag(g, (vs.X + mouse.X) + ", " + (vs.Y + mouse.Y) + col, new Point(dst.X, dst.Bottom + 2));
        }

        void DrawTag(Graphics g, string text, Point at)
        {
            using (var f = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point))
            {
                var sz = g.MeasureString(text, f);
                var r = new RectangleF(at.X, at.Y, sz.Width + 8, sz.Height + 4);
                using (var b = new SolidBrush(Color.FromArgb(220, 20, 20, 20))) g.FillRectangle(b, r);
                g.DrawString(text, f, Brushes.White, at.X + 4, at.Y + 2);
            }
        }

        // ---- static helpers ----
        public static List<KeyValuePair<Form, double>> HideAll()
        {
            var list = new List<KeyValuePair<Form, double>>();
            foreach (Form f in Application.OpenForms)
            {
                if (f.Visible && f.WindowState != FormWindowState.Minimized)
                {
                    list.Add(new KeyValuePair<Form, double>(f, f.Opacity));
                    f.Opacity = 0;
                }
            }
            Application.DoEvents();
            System.Threading.Thread.Sleep(250);
            Application.DoEvents();
            return list;
        }

        public static void RestoreAll(List<KeyValuePair<Form, double>> list)
        {
            foreach (var kv in list) { try { kv.Key.Opacity = kv.Value; } catch { } }
        }

        static ScreenPicker Run(bool rect, string hint)
        {
            var hidden = HideAll();
            ScreenPicker sp = null;
            try
            {
                var vs = ScreenUtil.Virtual;
                var shot = ScreenUtil.Capture(vs);
                sp = new ScreenPicker(shot, vs, rect, hint);
                if (sp.ShowDialog() != DialogResult.OK) { shot.Dispose(); sp.Dispose(); sp = null; }
            }
            finally { RestoreAll(hidden); }
            return sp;
        }

        public static bool PickPoint(string hint, out Point p, out Color c)
        {
            p = Point.Empty; c = Color.Empty;
            var sp = Run(false, hint);
            if (sp == null) return false;
            p = sp.ResultPoint; c = sp.ResultColor;
            sp.shot.Dispose(); sp.Dispose();
            return true;
        }

        public static bool PickRect(string hint, out Rectangle r, out Bitmap crop)
        {
            r = Rectangle.Empty; crop = null;
            var sp = Run(true, hint);
            if (sp == null) return false;
            r = sp.ResultRect;
            Rectangle area = sp.vs;
            var local = new Rectangle(r.X - area.X, r.Y - area.Y, r.Width, r.Height);
            crop = sp.shot.Clone(local, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            sp.shot.Dispose(); sp.Dispose();
            return true;
        }
    }

    static class InputBox
    {
        public static string Show(IWin32Window owner, string title, string prompt, string value)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MinimizeBox = f.MaximizeBox = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.Font = SystemFonts.MessageBoxFont;
                f.AutoSize = true;
                f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                f.ShowInTaskbar = false;
                var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(Ui.S(10)), WrapContents = false };
                p.Controls.Add(new Label { Text = prompt, AutoSize = true, MaximumSize = new Size(Ui.S(380), 0) });
                var tb = new TextBox { Text = value ?? "", Width = Ui.S(360) };
                p.Controls.Add(tb);
                var bp = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Width = Ui.S(360), WrapContents = false };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
                bp.Controls.Add(cancel); bp.Controls.Add(ok);
                p.Controls.Add(bp);
                f.Controls.Add(p);
                f.AcceptButton = ok; f.CancelButton = cancel;
                Theme.Apply(f);
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }

        public static bool AskInt(IWin32Window owner, string title, string prompt, int def, out int value)
        {
            value = def;
            string s = Show(owner, title, prompt, def.ToString());
            if (s == null) return false;
            return int.TryParse(s.Trim(), out value);
        }

        public static bool AskDouble(IWin32Window owner, string title, string prompt, double def, out double value)
        {
            value = def;
            string s = Show(owner, title, prompt, def.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (s == null) return false;
            return double.TryParse(s.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>A list that can be locked against clicks and typing without being disabled
    /// (a disabled list ignores its colors and turns white in dark mode).</summary>
    class LockableListView : ListView
    {
        bool locked;
        public bool Locked
        {
            get { return locked; }
            set { if (locked == value) return; locked = value; Cursor = value ? Cursors.No : Cursors.Default; }
        }

        protected override void WndProc(ref Message m)
        {
            if (locked)
            {
                int msg = m.Msg;
                bool mouse = msg >= 0x0201 && msg <= 0x020D && msg != 0x020A && msg != 0x020E;   // buttons, not the wheel
                bool key = msg == 0x0100 || msg == 0x0101 || msg == 0x0102 || msg == 0x0104 || msg == 0x0105;
                if (mouse || key || msg == 0x007B) return;   // 0x7B = right-click menu
            }
            base.WndProc(ref m);
        }
    }
}
