// Bindora - light / dark mode. Every window is built with light colors; in dark mode those colors are
// flipped to dark versions (keeping their hue), so both modes stay in step without two sets of colors.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MacroForge
{
    static class Theme
    {
        public static bool Dark;

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr rgn, uint flags);

        class Original
        {
            public Color Back, Fore;
            public FlatStyle Flat = (FlatStyle)(-1);
            public bool UseVisualBack;
            public Color FlatBorder;
            public bool Darkened;
            public bool BackSet, ForeSet;   // false = color comes from the parent window
        }

        static readonly System.Reflection.MethodInfo backSetM = typeof(Control).GetMethod("ShouldSerializeBackColor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.MethodInfo foreSetM = typeof(Control).GetMethod("ShouldSerializeForeColor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        static bool IsSet(System.Reflection.MethodInfo m, Control c)
        {
            try { return m == null || (bool)m.Invoke(c, null); } catch { return true; }
        }

        static readonly ConditionalWeakTable<object, Original> originals = new ConditionalWeakTable<object, Original>();
        static readonly ConditionalWeakTable<Control, object> hooked = new ConditionalWeakTable<Control, object>();
        static readonly ConditionalWeakTable<Control, object> titled = new ConditionalWeakTable<Control, object>();
        static readonly ConditionalWeakTable<Control, object> keep = new ConditionalWeakTable<Control, object>();

        /// <summary>Leave this control's colors alone (color swatches, picture previews).</summary>
        public static void Keep(Control c) { keep.Remove(c); keep.Add(c, null); }

        // ---------- color math ----------
        static void ToHsl(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            l = (max + min) / 2;
            h = s = 0;
            if (max == min) return;
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h /= 6;
        }

        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1 / 6.0) return p + (q - p) * 6 * t;
            if (t < 1 / 2.0) return q;
            if (t < 2 / 3.0) return p + (q - p) * (2 / 3.0 - t) * 6;
            return p;
        }

        static Color FromHsl(int a, double h, double s, double l)
        {
            l = Math.Max(0, Math.Min(1, l));
            double r, g, b;
            if (s == 0) r = g = b = l;
            else
            {
                double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
                r = Hue(p, q, h + 1 / 3.0); g = Hue(p, q, h); b = Hue(p, q, h - 1 / 3.0);
            }
            return Color.FromArgb(a, (int)Math.Round(r * 255), (int)Math.Round(g * 255), (int)Math.Round(b * 255));
        }

        /// <summary>A light background color as it should look in the current mode.</summary>
        public static Color Back(Color c)
        {
            if (!Dark || c.IsEmpty || c.A == 0) return c;
            double h, s, l;
            ToHsl(c, out h, out s, out l);
            if (l <= 0.5) return c;                       // already dark
            return FromHsl(c.A, h, s * 0.45, 0.115 + (1 - l) * 1.1);
        }

        /// <summary>A dark text color as it should look in the current mode.</summary>
        public static Color Fore(Color c)
        {
            if (!Dark || c.IsEmpty || c.A == 0) return c;
            double h, s, l;
            ToHsl(c, out h, out s, out l);
            if (l >= 0.5) return c;                       // already light
            return FromHsl(c.A, h, Math.Min(s, 0.75), 0.93 - l * 0.75);
        }

        public static Color Back(int r, int g, int b) { return Back(Color.FromArgb(r, g, b)); }
        public static Color Fore(int r, int g, int b) { return Fore(Color.FromArgb(r, g, b)); }

        static readonly Color Field = Color.FromArgb(44, 45, 49), ButtonBack = Color.FromArgb(52, 54, 59), ButtonBorder = Color.FromArgb(84, 87, 94);

        // ---------- applying to windows ----------

        /// <summary>Colors every open window for the current mode.</summary>
        public static void ApplyAll()
        {
            foreach (Form f in Application.OpenForms) Apply(f);
        }

        /// <summary>Colors a window (and anything added to it later) for the current mode.</summary>
        public static void Apply(Control root)
        {
            Capture(root, false);   // remember every light color first, before anything changes
            Paint(root);
            var f = root as Form;
            if (f != null)
            {
                if (f.IsHandleCreated) TitleBar(f);
                object o;
                if (!titled.TryGetValue(f, out o)) { titled.Add(f, null); f.HandleCreated += delegate { TitleBar(f); }; }
            }
            root.Invalidate(true);
        }

        static void TitleBar(Form f)
        {
            try
            {
                int v = Dark ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4);
                if (f.Visible) RedrawWindow(f.Handle, IntPtr.Zero, IntPtr.Zero, 0x0400 | 0x0001 | 0x0080); // frame + invalidate + all children
            }
            catch { }
        }

        static Original Orig(object c, Color back, Color fore)
        {
            Original o;
            if (originals.TryGetValue(c, out o)) return o;
            o = new Original { Back = back, Fore = fore, BackSet = true, ForeSet = true };
            originals.Add(c, o);
            return o;
        }

        /// <summary>Remembers the light colors of a control and everything inside it.
        /// addedWhileDark: the control was created while dark mode was on, so colors it gets from
        /// its parent are already dark - those are put back to "same as parent" instead.</summary>
        static void Capture(Control c, bool addedWhileDark)
        {
            object k;
            if (keep.TryGetValue(c, out k) || c is ScreenPicker) return;
            Original o;
            if (!originals.TryGetValue(c, out o))
            {
                o = Orig(c, c.BackColor, c.ForeColor);
                if (addedWhileDark) { o.BackSet = IsSet(backSetM, c); o.ForeSet = IsSet(foreSetM, c); }
                var b = c as ButtonBase;
                if (b != null) { o.Flat = b.FlatStyle; o.UseVisualBack = b.UseVisualStyleBackColor; o.FlatBorder = b.FlatAppearance.BorderColor; }
                var combo = c as ComboBox;
                if (combo != null) o.Flat = combo.FlatStyle;
            }
            if (!hooked.TryGetValue(c, out k))
            {
                hooked.Add(c, null);
                c.ControlAdded += delegate(object s, ControlEventArgs e)
                {
                    if (Dark) { Capture(e.Control, true); Paint(e.Control); }
                    else if (HasOriginal(e.Control)) Paint(e.Control);
                };
            }
            var ts = c as ToolStrip;
            if (ts != null) foreach (ToolStripItem it in ts.Items) CaptureItem(it);
            if (c.ContextMenuStrip != null) Capture(c.ContextMenuStrip, addedWhileDark);
            foreach (Control child in c.Controls) Capture(child, addedWhileDark);
        }

        static void Paint(Control c)
        {
            object k;
            if (keep.TryGetValue(c, out k) || c is ScreenPicker) return;
            if (!(c is PictureBox)) ColorControl(c);
            var ts = c as ToolStrip;
            if (ts != null) foreach (ToolStripItem it in ts.Items) ColorItem(it);
            if (c.ContextMenuStrip != null) Paint(c.ContextMenuStrip);
            foreach (Control child in c.Controls) Paint(child);
        }

        static bool HasOriginal(Control c) { Original o; return originals.TryGetValue(c, out o); }

        static void CaptureItem(ToolStripItem it)
        {
            Orig(it, it.BackColor, it.ForeColor);
            var dd = it as ToolStripDropDownItem;
            if (dd != null) foreach (ToolStripItem sub in dd.DropDownItems) CaptureItem(sub);
        }

        static void ColorControl(Control c)
        {
            Original o;
            if (!originals.TryGetValue(c, out o)) return;
            bool root = c is Form || c.Parent == null;
            var b = c as ButtonBase;
            var combo = c as ComboBox;

            if (!Dark)
            {
                if (!o.Darkened) return;   // never changed: leave the light look exactly as built
                o.Darkened = false;
                if (o.BackSet) c.BackColor = o.Back; else c.ResetBackColor();
                if (o.ForeSet) c.ForeColor = o.Fore; else c.ResetForeColor();
                if (b != null)
                {
                    b.FlatStyle = o.Flat;
                    b.FlatAppearance.BorderColor = o.FlatBorder;
                    if (o.UseVisualBack) b.UseVisualStyleBackColor = true;
                }
                if (combo != null) combo.FlatStyle = o.Flat;
                NativeTheme(c, false);
                return;
            }

            o.Darkened = true;
            bool field = c is TextBoxBase || c is NumericUpDown || c is ComboBox || c is ListBox || c is DateTimePicker;
            var button = c as Button;
            if (button != null)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = ButtonBorder;
                bool tinted = o.BackSet && o.Back.ToArgb() != SystemColors.Control.ToArgb() && !o.UseVisualBack;
                button.BackColor = tinted ? Back(o.Back) : ButtonBack;
                button.ForeColor = Fore(o.Fore);
            }
            else if (field)
            {
                c.BackColor = Field;
                c.ForeColor = Fore(o.Fore);
                if (combo != null) combo.FlatStyle = FlatStyle.Flat;
            }
            else if (c is ListView || c is TreeView || c is DataGridView)
            {
                c.BackColor = Back(o.Back);
                c.ForeColor = Fore(o.Fore);
            }
            else
            {
                if (o.BackSet || root) c.BackColor = Back(o.Back);
                if (o.ForeSet || root) c.ForeColor = Fore(o.Fore);
            }
            NativeTheme(c, true);
        }

        /// <summary>Dark scroll bars and list headers on Windows 10 / 11.</summary>
        static void NativeTheme(Control c, bool dark)
        {
            if (!(c is ListView || c is TextBoxBase || c is ListBox || c is TreeView || c is ScrollableControl && !(c is Form))) return;
            Action set = delegate
            {
                try
                {
                    SetWindowTheme(c.Handle, dark ? "DarkMode_Explorer" : null, null);
                    var lv = c as ListView;
                    if (lv != null)
                    {
                        IntPtr header = SendMessage(lv.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
                        if (header != IntPtr.Zero) SetWindowTheme(header, dark ? "DarkMode_ItemsView" : null, null);
                    }
                }
                catch { }
            };
            if (c.IsHandleCreated) set();
            else
            {
                EventHandler h = null;
                h = delegate { c.HandleCreated -= h; set(); };
                c.HandleCreated += h;
            }
        }

        static void ColorItem(ToolStripItem it)
        {
            var o = Orig(it, it.BackColor, it.ForeColor);
            if (Dark) { it.ForeColor = Fore(o.Fore); o.Darkened = true; }
            else if (o.Darkened) { it.ForeColor = o.Fore; o.Darkened = false; }
            if (it.Image != null)
            {
                var swapped = Icons.ForCurrentTheme(it.Image);
                if (swapped != null) it.Image = swapped;
            }
            var dd = it as ToolStripDropDownItem;
            if (dd != null)
            {
                foreach (ToolStripItem sub in dd.DropDownItems) ColorItem(sub);
                if (dd.DropDown != null) dd.DropDown.BackColor = Dark ? Back(Color.White) : Color.White;
            }
        }
    }

    /// <summary>Menu / toolbar renderer that keeps arrows and check marks readable in dark mode.</summary>
    class ThemedRenderer : ToolStripProfessionalRenderer
    {
        public ThemedRenderer() : base(new CleanColors()) { RoundedEdges = false; }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (Theme.Dark) e.ArrowColor = e.Item != null && !e.Item.Enabled ? Color.FromArgb(110, 112, 118) : Color.FromArgb(210, 212, 218);
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (Theme.Dark && e.Item != null && !e.Item.Enabled) e.TextColor = Color.FromArgb(115, 118, 125);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            if (!Theme.Dark || e.Item.Image != null) { base.OnRenderItemCheck(e); return; }
            var r = e.ImageRectangle;
            r.Inflate(2, 2);
            using (var br = new SolidBrush(Color.FromArgb(55, 80, 120))) e.Graphics.FillRectangle(br, r);
            using (var pen = new Pen(Color.FromArgb(225, 228, 235), 1.6f))
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float x = r.X + r.Width * 0.25f, y = r.Y + r.Height * 0.52f;
                e.Graphics.DrawLines(pen, new[] { new PointF(x, y), new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.7f), new PointF(r.X + r.Width * 0.76f, r.Y + r.Height * 0.3f) });
            }
        }
    }
}
