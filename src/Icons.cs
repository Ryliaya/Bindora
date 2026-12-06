// MacroForge - simple vector icons drawn at runtime (crisp at any DPI) and a clean flat menu theme.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MacroForge
{
    static class Icons
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly Dictionary<string, Action<Graphics, float>> drawers = new Dictionary<string, Action<Graphics, float>>();
        static readonly Dictionary<Image, string> names = new Dictionary<Image, string>();

        /// <summary>The same icon drawn for the current light / dark mode (null if it isn't one of ours).</summary>
        public static Image ForCurrentTheme(Image img)
        {
            string name;
            if (img == null || !names.TryGetValue(img, out name)) return null;
            return Make(name, drawers[name]);
        }

        static Bitmap Make(string name, Action<Graphics, float> draw)
        {
            Bitmap b;
            drawers[name] = draw;
            string key = name + (Theme.Dark ? "|d" : "|l");
            if (cache.TryGetValue(key, out b)) return b;
            int n = Ui.S(16);
            b = new Bitmap(n, n);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(n / 16f, n / 16f);
                draw(g, n / 16f);
            }
            cache[key] = b;
            names[b] = name;
            return b;
        }

        static Color Ink { get { return Theme.Dark ? Color.FromArgb(205, 209, 217) : Color.FromArgb(70, 76, 88); } }

        /// <summary>A window with two arrows pointing in.</summary>
        public static Bitmap Compact
        {
            get
            {
                return Make("compact", (g, s) =>
                {
                    using (var p = new Pen(Ink, 1.3f))
                    {
                        g.DrawRectangle(p, 1.5f, 1.5f, 13, 13);
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.DrawLine(p, 4, 4, 7, 7); g.DrawLine(p, 7, 4.6f, 7, 7); g.DrawLine(p, 4.6f, 7, 7, 7);
                        g.DrawLine(p, 12, 12, 9, 9); g.DrawLine(p, 9, 11.4f, 9, 9); g.DrawLine(p, 11.4f, 9, 9, 9);
                    }
                });
            }
        }

        public static Bitmap Moon
        {
            get
            {
                return Make("moon", (g, s) =>
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(2.5f, 2.5f, 11, 11);
                        using (var cut = new GraphicsPath())
                        {
                            cut.AddEllipse(6.5f, 0.5f, 10, 10);
                            using (var rg = new Region(path))
                            {
                                rg.Exclude(cut);
                                using (var br = new SolidBrush(Theme.Dark ? Color.FromArgb(240, 200, 90) : Color.FromArgb(95, 85, 150))) g.FillRegion(br, rg);
                            }
                        }
                    }
                });
            }
        }

        public static Bitmap Record { get { return Make("rec", (g, s) => { using (var br = new SolidBrush(Color.FromArgb(220, 50, 50))) g.FillEllipse(br, 2.5f, 2.5f, 11, 11); }); } }
        public static Bitmap Play { get { return Make("play", (g, s) => { using (var br = new SolidBrush(Color.FromArgb(30, 150, 70))) g.FillPolygon(br, new[] { new PointF(4, 2.5f), new PointF(13.5f, 8), new PointF(4, 13.5f) }); }); } }
        public static Bitmap Stop { get { return Make("stop", (g, s) => { using (var br = new SolidBrush(Ink)) g.FillRectangle(br, 3.5f, 3.5f, 9, 9); }); } }
        public static Bitmap Pause
        {
            get
            {
                return Make("pause", (g, s) =>
                {
                    using (var br = new SolidBrush(Color.FromArgb(200, 120, 20))) { g.FillRectangle(br, 4, 3, 3, 10); g.FillRectangle(br, 9, 3, 3, 10); }
                });
            }
        }
        public static Bitmap Insert
        {
            get
            {
                return Make("ins", (g, s) =>
                {
                    using (var br = new SolidBrush(Color.FromArgb(40, 110, 200))) g.FillEllipse(br, 1.5f, 1.5f, 13, 13);
                    using (var p = new Pen(Color.White, 2f)) { g.DrawLine(p, 8, 4.5f, 8, 11.5f); g.DrawLine(p, 4.5f, 8, 11.5f, 8); }
                });
            }
        }
        public static Bitmap Edit
        {
            get
            {
                return Make("edit", (g, s) =>
                {
                    using (var p = new Pen(Ink, 1.6f))
                    {
                        g.DrawPolygon(p, new[] { new PointF(3, 13), new PointF(3.5f, 10), new PointF(11, 2.5f), new PointF(13.5f, 5), new PointF(6, 12.5f) });
                        g.DrawLine(p, 9.5f, 4, 12, 6.5f);
                    }
                });
            }
        }
        public static Bitmap Delete
        {
            get
            {
                return Make("del", (g, s) =>
                {
                    using (var p = new Pen(Color.FromArgb(190, 60, 60), 1.5f))
                    {
                        g.DrawLine(p, 2.5f, 4, 13.5f, 4);
                        g.DrawLine(p, 6, 4, 6.5f, 2); g.DrawLine(p, 6.5f, 2, 9.5f, 2); g.DrawLine(p, 9.5f, 2, 10, 4);
                        g.DrawPolygon(p, new[] { new PointF(4, 5.5f), new PointF(12, 5.5f), new PointF(11, 14), new PointF(5, 14) });
                        g.DrawLine(p, 8, 7.5f, 8, 12);
                    }
                });
            }
        }
        static Bitmap Arrow(string key, bool up)
        {
            return Make(key, (g, s) =>
            {
                using (var br = new SolidBrush(Ink))
                using (var p = new Pen(Ink, 2f))
                {
                    if (up) { g.FillPolygon(br, new[] { new PointF(8, 2), new PointF(13, 8), new PointF(3, 8) }); g.DrawLine(p, 8, 7, 8, 14); }
                    else { g.FillPolygon(br, new[] { new PointF(8, 14), new PointF(13, 8), new PointF(3, 8) }); g.DrawLine(p, 8, 2, 8, 9); }
                }
            });
        }
        public static Bitmap Up { get { return Arrow("up", true); } }
        public static Bitmap Down { get { return Arrow("down", false); } }
        public static Bitmap Undo
        {
            get
            {
                return Make("undo", (g, s) =>
                {
                    using (var p = new Pen(Ink, 1.7f)) g.DrawArc(p, 3.5f, 4, 10, 9, 180, 220);
                    using (var br = new SolidBrush(Ink)) g.FillPolygon(br, new[] { new PointF(1, 7), new PointF(6.5f, 7.5f), new PointF(3.5f, 11.5f) });
                });
            }
        }
        public static Bitmap Redo
        {
            get
            {
                return Make("redo", (g, s) =>
                {
                    g.TranslateTransform(16, 0);
                    g.ScaleTransform(-1, 1);
                    using (var p = new Pen(Ink, 1.7f)) g.DrawArc(p, 3.5f, 4, 10, 9, 180, 220);
                    using (var br = new SolidBrush(Ink)) g.FillPolygon(br, new[] { new PointF(1, 7), new PointF(6.5f, 7.5f), new PointF(3.5f, 11.5f) });
                });
            }
        }
        public static Bitmap Open
        {
            get
            {
                return Make("open", (g, s) =>
                {
                    using (var br = new SolidBrush(Color.FromArgb(232, 180, 60)))
                    using (var p = new Pen(Color.FromArgb(180, 130, 30), 1f))
                    {
                        var pts = new[] { new PointF(1.5f, 3.5f), new PointF(6, 3.5f), new PointF(7.5f, 5), new PointF(14.5f, 5), new PointF(14.5f, 13), new PointF(1.5f, 13) };
                        g.FillPolygon(br, pts); g.DrawPolygon(p, pts);
                    }
                });
            }
        }
        public static Bitmap Save
        {
            get
            {
                return Make("save", (g, s) =>
                {
                    using (var br = new SolidBrush(Color.FromArgb(50, 100, 180))) g.FillRectangle(br, 2, 2, 12, 12);
                    using (var w = new SolidBrush(Color.White)) { g.FillRectangle(w, 4.5f, 2.5f, 7, 4); g.FillRectangle(w, 4, 9, 8, 4.5f); }
                });
            }
        }
        public static Bitmap Export
        {
            get
            {
                return Make("exe", (g, s) =>
                {
                    using (var br = new SolidBrush(Color.FromArgb(90, 90, 105))) g.FillRectangle(br, 1.5f, 2.5f, 13, 11);
                    using (var w = new SolidBrush(Color.White)) g.FillRectangle(w, 2.5f, 5, 11, 7.5f);
                    using (var gr = new SolidBrush(Color.FromArgb(30, 150, 70))) g.FillPolygon(gr, new[] { new PointF(6, 6.2f), new PointF(10.5f, 8.7f), new PointF(6, 11.2f) });
                });
            }
        }
        public static Bitmap Tracker
        {
            get
            {
                return Make("trk", (g, s) =>
                {
                    using (var p = new Pen(Color.FromArgb(200, 50, 50), 1.5f))
                    {
                        g.DrawEllipse(p, 3, 3, 10, 10);
                        g.DrawLine(p, 8, 0.5f, 8, 5); g.DrawLine(p, 8, 11, 8, 15.5f);
                        g.DrawLine(p, 0.5f, 8, 5, 8); g.DrawLine(p, 11, 8, 15.5f, 8);
                    }
                });
            }
        }
        public static Bitmap Settings
        {
            get
            {
                return Make("set", (g, s) =>
                {
                    using (var p = new Pen(Ink, 2.2f))
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(p, 8 + (float)Math.Cos(a) * 4.5f, 8 + (float)Math.Sin(a) * 4.5f, 8 + (float)Math.Cos(a) * 7, 8 + (float)Math.Sin(a) * 7);
                        }
                    using (var br = new SolidBrush(Ink)) g.FillEllipse(br, 3.5f, 3.5f, 9, 9);
                    using (var w = new SolidBrush(Color.White)) g.FillEllipse(w, 6, 6, 4, 4);
                });
            }
        }
        public static Bitmap Help
        {
            get
            {
                return Make("help", (g, s) =>
                {
                    using (var br = new SolidBrush(Color.FromArgb(40, 110, 200))) g.FillEllipse(br, 1.5f, 1.5f, 13, 13);
                    using (var f = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var w = new SolidBrush(Color.White))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString("?", f, w, new RectangleF(1.5f, 1.5f, 13, 13), sf);
                });
            }
        }
    }

    /// <summary>Flat, light menu / toolbar colors.</summary>
    class CleanColors : ProfessionalColorTable
    {
        static Color Bar { get { return Theme.Back(250, 250, 251); } }
        static Color Hover { get { return Theme.Dark ? Color.FromArgb(52, 66, 88) : Color.FromArgb(222, 233, 248); } }
        static Color HoverBorder { get { return Theme.Dark ? Color.FromArgb(78, 102, 140) : Color.FromArgb(160, 190, 230); } }
        static Color Press { get { return Theme.Dark ? Color.FromArgb(62, 82, 112) : Color.FromArgb(200, 218, 242); } }
        public CleanColors() { UseSystemColors = false; }
        public override Color ToolStripGradientBegin { get { return Bar; } }
        public override Color ToolStripGradientMiddle { get { return Bar; } }
        public override Color ToolStripGradientEnd { get { return Bar; } }
        public override Color ToolStripBorder { get { return Theme.Back(Color.FromArgb(228, 230, 234)); } }
        public override Color MenuStripGradientBegin { get { return Theme.Back(Color.White); } }
        public override Color MenuStripGradientEnd { get { return Theme.Back(Color.White); } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemBorder { get { return HoverBorder; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.Back(Color.FromArgb(242, 244, 247)); } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.Back(Color.FromArgb(242, 244, 247)); } }
        public override Color ButtonSelectedGradientBegin { get { return Hover; } }
        public override Color ButtonSelectedGradientMiddle { get { return Hover; } }
        public override Color ButtonSelectedGradientEnd { get { return Hover; } }
        public override Color ButtonSelectedBorder { get { return HoverBorder; } }
        public override Color ButtonPressedGradientBegin { get { return Press; } }
        public override Color ButtonPressedGradientMiddle { get { return Press; } }
        public override Color ButtonPressedGradientEnd { get { return Press; } }
        public override Color ButtonCheckedGradientBegin { get { return Press; } }
        public override Color ButtonCheckedGradientEnd { get { return Press; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Back(Color.FromArgb(247, 248, 250)); } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Back(Color.FromArgb(247, 248, 250)); } }
        public override Color ImageMarginGradientEnd { get { return Theme.Back(Color.FromArgb(247, 248, 250)); } }
        public override Color ToolStripDropDownBackground { get { return Theme.Back(Color.White); } }
        public override Color SeparatorDark { get { return Theme.Back(Color.FromArgb(222, 224, 228)); } }
        public override Color SeparatorLight { get { return Theme.Back(Color.White); } }
        public override Color StatusStripGradientBegin { get { return Theme.Back(Color.FromArgb(244, 245, 247)); } }
        public override Color StatusStripGradientEnd { get { return Theme.Back(Color.FromArgb(244, 245, 247)); } }
    }
}
