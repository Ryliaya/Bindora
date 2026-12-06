// MacroForge - macro data model, save/load, importers (TinyTask .rec, Macro Recorder .mcr)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace MacroForge
{
    public enum StepType
    {
        MouseMove, MouseButton, MouseWheel, Key, TypeText, Delay,
        FindImage, PixelColor, WaitWindow, IfIteration,
        Run, Label, Goto, LoopStart, LoopEnd, Comment, Stop,
        ParallelStart, ParallelEnd, Chase
    }

    public class MacroStep
    {
        public StepType Type;
        public bool Enabled = true;
        public int Delay;            // ms to wait before this step
        public int RandomDelay;      // extra random 0..N ms
        // position
        public int PosMode;          // 0 exact X,Y  1 offset from current  2 current position  3 last found + offset
        public int X, Y;
        public int MoveMs;           // smooth movement duration
        // mouse / key action
        public int Button;           // 0 L 1 R 2 M 3 X1 4 X2
        public int Action;           // 0 press/click 1 double 2 down 3 up 4 hold for time
        public int HoldMs;
        public int Repeat = 1;
        public bool Forever;
        public int Interval = 100;
        public bool AutoRepeat;      // send key auto-repeat while holding
        public int Vk;
        public int Scan;
        public bool Ext;
        public int Mods;             // 1 Ctrl 2 Shift 4 Alt 8 Win
        public int Wheel = -360;
        public bool Horizontal;
        // text-ish fields
        public string Text = "";
        public string Args = "";
        // conditions (find image / pixel / window / iteration)
        public string ImageData = "";
        public bool UseRegion;
        public int RX, RY, RW, RH;
        public int Tolerance = 30;
        public int Fuzz;             // % of pixels allowed to differ
        public int Color;
        public int TimeoutMode;      // 0 check once 1 wait up to Timeout 2 wait forever
        public int Timeout = 5000;
        public int CheckEvery = 100;
        public int OffX, OffY;
        public int OnFound;          // 0 continue 1 move there 2 mouse action 3 key action 4 goto label
        public string FoundAction = "";
        public string FoundLabel = "";
        public int OnNotFound;       // 0 continue 1 skip N 2 goto label 3 stop 4 restart
        public int SkipCount = 1;
        public string NotFoundLabel = "";
        public bool Activate = true;
        // chase (walk toward the nearest enemy)
        public int ChaseMode = 1;     // 0 picture 1 color
        public int MoveStyle;         // 0 hold W/A/S/D 1 turn camera with mouse + walk forward 2 click to move
        public int PlayerPos;         // 0 middle of the search area 1 exact X,Y
        public int CloseDist = 80;
        public int DeadZone = 40;
        public int IgnoreRadius = 60;
        public bool KeepChasing;
        public bool SpinSearch;
        public int TurnSpeed = 30;
        public bool TurnHoldRmb = true;   // hold the right mouse button while turning (Roblox-style cameras)
        public int KeyFwd = 0x57, KeyBack = 0x53, KeyLeft = 0x41, KeyRight = 0x44;

        internal Bitmap ImgCache;
        internal int[] PixCache;
        internal int PixW, PixH;

        public static readonly string[] ButtonNames = { "Left", "Right", "Middle", "X1 (Back)", "X2 (Forward)" };
        public static readonly string[] MouseActions = { "Click", "Double-click", "Press down", "Release", "Hold for time" };
        public static readonly string[] KeyActions = { "Press", "Press twice", "Press down (hold)", "Release", "Hold for time" };

        static readonly MacroStep Def = new MacroStep();
        static FieldInfo[] fields;
        static FieldInfo[] Fields
        {
            get
            {
                if (fields == null) fields = typeof(MacroStep).GetFields(BindingFlags.Public | BindingFlags.Instance);
                return fields;
            }
        }

        public string Serialize()
        {
            var sb = new StringBuilder(Type.ToString());
            foreach (var f in Fields)
            {
                if (f.Name == "Type") continue;
                object v = f.GetValue(this), d = f.GetValue(Def);
                if (object.Equals(v, d)) continue;
                sb.Append('|').Append(f.Name).Append('=').Append(Esc(ToStr(v)));
            }
            return sb.ToString();
        }

        static string ToStr(object v)
        {
            if (v is bool) return (bool)v ? "1" : "0";
            if (v is int) return ((int)v).ToString(CultureInfo.InvariantCulture);
            return v == null ? "" : v.ToString();
        }

        static string Esc(string s) { return s.Replace("%", "%25").Replace("|", "%7C").Replace("\r", "%0D").Replace("\n", "%0A"); }
        static string Unesc(string s) { return s.Replace("%0A", "\n").Replace("%0D", "\r").Replace("%7C", "|").Replace("%25", "%"); }

        public static MacroStep Parse(string line)
        {
            var parts = line.Split('|');
            var s = new MacroStep();
            s.Type = (StepType)Enum.Parse(typeof(StepType), parts[0].Trim(), true);
            for (int i = 1; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq < 0) continue;
                string name = parts[i].Substring(0, eq), val = Unesc(parts[i].Substring(eq + 1));
                var f = typeof(MacroStep).GetField(name, BindingFlags.Public | BindingFlags.Instance);
                if (f == null) continue;
                try
                {
                    if (f.FieldType == typeof(int)) f.SetValue(s, int.Parse(val, CultureInfo.InvariantCulture));
                    else if (f.FieldType == typeof(bool)) f.SetValue(s, val == "1" || val.ToLowerInvariant() == "true");
                    else if (f.FieldType == typeof(string)) f.SetValue(s, val);
                }
                catch { }
            }
            return s;
        }

        public MacroStep Clone() { return Parse(Serialize()); }

        public Bitmap GetImage()
        {
            if (string.IsNullOrEmpty(ImageData)) return null;
            if (ImgCache != null) return ImgCache;
            try
            {
                byte[] bytes = Convert.FromBase64String(ImageData);
                using (var ms = new MemoryStream(bytes))
                using (var tmp = new Bitmap(ms))
                {
                    var b = new Bitmap(tmp.Width, tmp.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(b)) g.DrawImage(tmp, 0, 0, tmp.Width, tmp.Height);
                    ImgCache = b;
                }
            }
            catch { ImgCache = null; }
            return ImgCache;
        }

        public void SetImage(Bitmap b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                ImageData = Convert.ToBase64String(ms.ToArray());
            }
            ImgCache = null;
            PixCache = null;
        }

        // ---------- display ----------
        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

        public static string KeyName(int vk)
        {
            string friendly = KeyCatalog.Name(vk);
            if (friendly != null)
            {
                // symbols show as just the character in step descriptions, e.g. "; (semicolon)" -> ";"
                return friendly.Length > 2 && friendly[1] == ' ' && friendly[2] == '(' ? friendly.Substring(0, 1) : friendly;
            }
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            Keys k = (Keys)vk;
            switch (k)
            {
                case Keys.Return: return "Enter";
                case Keys.Next: return "PageDown";
                case Keys.Prior: return "PageUp";
                case Keys.Capital: return "CapsLock";
                case Keys.Menu: return "Alt";
                case Keys.LMenu: return "LeftAlt";
                case Keys.RMenu: return "RightAlt";
                case Keys.ControlKey: return "Ctrl";
                case Keys.LControlKey: return "LeftCtrl";
                case Keys.RControlKey: return "RightCtrl";
                case Keys.ShiftKey: return "Shift";
                case Keys.LShiftKey: return "LeftShift";
                case Keys.RShiftKey: return "RightShift";
                case Keys.LWin: return "Win";
                case Keys.Escape: return "Esc";
                case Keys.Back: return "Backspace";
            }
            return k.ToString();
        }

        public static string ModsText(int m)
        {
            var sb = new StringBuilder();
            if ((m & 1) != 0) sb.Append("Ctrl+");
            if ((m & 2) != 0) sb.Append("Shift+");
            if ((m & 4) != 0) sb.Append("Alt+");
            if ((m & 8) != 0) sb.Append("Win+");
            return sb.ToString();
        }

        public string Title()
        {
            switch (Type)
            {
                case StepType.MouseMove: return "Mouse move";
                case StepType.MouseButton:
                    return "Mouse " + ButtonNames[Clamp(Button, 0, 4)].Split(' ')[0].ToLower() + " " + MouseActions[Clamp(Action, 0, 4)].ToLower();
                case StepType.MouseWheel: return "Mouse scroll";
                case StepType.Key: return "Key " + KeyActions[Clamp(Action, 0, 4)].ToLower();
                case StepType.TypeText: return "Type text";
                case StepType.Delay: return "Wait";
                case StepType.FindImage: return "Find image";
                case StepType.PixelColor: return "Check pixel color";
                case StepType.WaitWindow: return "Wait for window";
                case StepType.IfIteration: return "If repeat number is";
                case StepType.Run: return "Run / open";
                case StepType.Label: return "Label";
                case StepType.Goto: return "Go to";
                case StepType.LoopStart: return "Repeat block";
                case StepType.LoopEnd: return "End repeat";
                case StepType.Comment: return "Comment";
                case StepType.Stop: return "Stop macro";
                case StepType.ParallelStart: return "Run at the same time";
                case StepType.ParallelEnd: return "End same-time block";
                case StepType.Chase: return "Chase target";
            }
            return Type.ToString();
        }

        string PosText()
        {
            switch (PosMode)
            {
                case 1: return "move by (" + X + ", " + Y + ")";
                case 2: return "at current position";
                case 3: return "at found spot" + ((X != 0 || Y != 0) ? " +(" + X + ", " + Y + ")" : "");
                default: return "at (" + X + ", " + Y + ")";
            }
        }

        string HoldRep()
        {
            string t = "";
            if ((Action == 0 || Action == 1) && HoldMs > 0) t += ", hold " + HoldMs + " ms";
            if (Action == 4) t += Forever ? ", hold until stopped" : ", for " + HoldMs + " ms";
            if (Action == 4 && AutoRepeat) t += " (auto-repeat)";
            if (Action != 2 && Action != 3 && !(Action == 4 && Forever))
            {
                if (Forever) t += ", repeat forever every " + Interval + " ms";
                else if (Repeat > 1) t += ", x" + Repeat + " every " + Interval + " ms";
            }
            return t;
        }

        static string Trunc(string s, int n)
        {
            s = (s ?? "").Replace("\r", "").Replace("\n", " / ");
            return s.Length > n ? s.Substring(0, n) + "..." : s;
        }

        public string FoundActionText()
        {
            if (string.IsNullOrEmpty(FoundAction)) return "?";
            try
            {
                var f = Parse(FoundAction);
                if (f.Type == StepType.Key) return ModsText(f.Mods) + KeyName(f.Vk) + " " + KeyActions[Clamp(f.Action, 0, 4)].ToLower() + f.HoldRep();
                return ButtonNames[Clamp(f.Button, 0, 4)].Split(' ')[0].ToLower() + " " + MouseActions[Clamp(f.Action, 0, 4)].ToLower() + f.HoldRep();
            }
            catch { return "?"; }
        }

        string CondText()
        {
            string w = TimeoutMode == 0 ? "" : TimeoutMode == 1 ? ", wait up to " + Timeout + " ms" : ", wait until found";
            string f = "";
            switch (OnFound)
            {
                case 1: f = " -> move mouse there"; break;
                case 2: f = " -> " + FoundActionText() + " on it"; break;
                case 3: f = " -> " + FoundActionText(); break;
                case 4: f = " -> go to '" + FoundLabel + "'"; break;
            }
            string n = "";
            switch (OnNotFound)
            {
                case 1: n = "; if not: skip " + SkipCount + " step(s)"; break;
                case 2: n = "; if not: go to '" + NotFoundLabel + "'"; break;
                case 3: n = "; if not: STOP"; break;
                case 4: n = "; if not: start over"; break;
            }
            return w + f + n;
        }

        public string Describe()
        {
            switch (Type)
            {
                case StepType.MouseMove:
                    return (PosMode == 0 ? "to (" + X + ", " + Y + ")" : PosText()) + (MoveMs > 0 ? ", smooth " + MoveMs + " ms" : "");
                case StepType.MouseButton:
                    return PosText() + HoldRep();
                case StepType.MouseWheel:
                    {
                        string dir = Wheel > 0 ? (Horizontal ? "right" : "up") : (Horizontal ? "left" : "down");
                        string r = Forever ? ", repeat forever" : Repeat > 1 ? ", x" + Repeat + " every " + Interval + " ms" : "";
                        return dir + " " + (Math.Abs(Wheel) / 120.0).ToString("0.##", CultureInfo.InvariantCulture) + " notch(es)" + r;
                    }
                case StepType.Key:
                    return ModsText(Mods) + KeyName(Vk) + HoldRep();
                case StepType.TypeText:
                    return "\"" + Trunc(Text, 60) + "\"";
                case StepType.Delay:
                    return Delay + " ms" + (RandomDelay > 0 ? " (+ up to " + RandomDelay + " random)" : "");
                case StepType.FindImage:
                    {
                        var b = GetImage();
                        string sz = b == null ? "(no image!)" : b.Width + "x" + b.Height + " image";
                        return sz + (UseRegion ? " in area (" + RX + "," + RY + " " + RW + "x" + RH + ")" : " anywhere on screen") + CondText();
                    }
                case StepType.PixelColor:
                    return ScreenUtil.Hex(Color) + (UseRegion ? " anywhere in area (" + RX + "," + RY + " " + RW + "x" + RH + ")" : " at (" + X + ", " + Y + ")") + CondText();
                case StepType.WaitWindow:
                    return "title contains \"" + Text + "\"" + (Activate ? ", bring to front" : "") + CondText();
                case StepType.IfIteration:
                    return "repeat #" + Repeat + CondText();
                case StepType.Run: return Trunc(Text + " " + Args, 80);
                case StepType.Label: return Text;
                case StepType.Goto: return "-> " + Text;
                case StepType.LoopStart: return Forever ? "forever (until stopped)" : Repeat + " times";
                case StepType.ParallelStart: return "steps below run alongside the rest of the macro, " + (Forever ? "repeating until the rest of the macro ends" : Repeat + " time(s)");
                case StepType.Comment: return Trunc(Text, 90);
                case StepType.Chase:
                    {
                        string what = ChaseMode == 0 ? (GetImage() == null ? "(no picture!)" : "picture") : "color " + ScreenUtil.Hex(Color);
                        string how = MoveStyle == 0 ? "walk with " + KeyName(KeyFwd) + "/" + KeyName(KeyLeft) + "/" + KeyName(KeyBack) + "/" + KeyName(KeyRight)
                                   : MoveStyle == 1 ? "turn camera + hold " + KeyName(KeyFwd) : "click to move";
                        return "nearest " + what + ", " + how + ", stop within " + CloseDist + " px" + (KeepChasing ? ", keep chasing" : "") + CondText();
                    }
            }
            return "";
        }

        public Color RowColor()
        {
            switch (Type)
            {
                case StepType.MouseMove: return System.Drawing.Color.FromArgb(105, 115, 145);
                case StepType.MouseButton:
                case StepType.MouseWheel: return System.Drawing.Color.FromArgb(25, 75, 175);
                case StepType.Key:
                case StepType.TypeText: return System.Drawing.Color.FromArgb(20, 120, 45);
                case StepType.FindImage:
                case StepType.PixelColor:
                case StepType.WaitWindow:
                case StepType.IfIteration: return System.Drawing.Color.FromArgb(190, 100, 0);
                case StepType.Chase: return System.Drawing.Color.FromArgb(200, 40, 40);
                case StepType.Label:
                case StepType.Goto:
                case StepType.LoopStart:
                case StepType.LoopEnd:
                case StepType.Stop: return System.Drawing.Color.FromArgb(135, 40, 155);
                case StepType.ParallelStart:
                case StepType.ParallelEnd: return System.Drawing.Color.FromArgb(0, 128, 128);
            }
            return System.Drawing.Color.FromArgb(85, 85, 85);
        }

        public bool IsCondition
        {
            get { return Type == StepType.FindImage || Type == StepType.PixelColor || Type == StepType.WaitWindow || Type == StepType.IfIteration || Type == StepType.Chase; }
        }
    }

    public class Macro
    {
        public List<MacroStep> Steps = new List<MacroStep>();
        public double Speed = 1;
        public int Loops = 1;
        public bool Forever;
        public int LoopDelay;
        public int StopKey = (int)Keys.F10;   // used by compiled .exe files
        public int PlayKey = (int)Keys.F9;    // used by compiled .exe files
        public bool Dark, GameMode;           // used by compiled .exe files

        public const string Header = "MacroForge 1";

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header);
            sb.AppendLine("@Speed=" + Speed.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("@Loops=" + Loops);
            sb.AppendLine("@Forever=" + (Forever ? 1 : 0));
            sb.AppendLine("@LoopDelay=" + LoopDelay);
            sb.AppendLine("@StopKey=" + StopKey);
            sb.AppendLine("@PlayKey=" + PlayKey);
            if (Dark) sb.AppendLine("@Dark=1");
            if (GameMode) sb.AppendLine("@GameMode=1");
            foreach (var s in Steps) sb.AppendLine(s.Serialize());
            return sb.ToString();
        }

        public static Macro Parse(string text)
        {
            var m = new Macro();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Trim().Length == 0 || line.StartsWith("MacroForge") || line.StartsWith("#")) continue;
                if (line.StartsWith("@"))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string k = line.Substring(1, eq - 1), v = line.Substring(eq + 1).Trim();
                    try
                    {
                        if (k == "Speed") m.Speed = double.Parse(v, CultureInfo.InvariantCulture);
                        else if (k == "Loops") m.Loops = int.Parse(v);
                        else if (k == "Forever") m.Forever = v == "1";
                        else if (k == "LoopDelay") m.LoopDelay = int.Parse(v);
                        else if (k == "StopKey") m.StopKey = int.Parse(v);
                        else if (k == "PlayKey") m.PlayKey = int.Parse(v);
                        else if (k == "Dark") m.Dark = v == "1";
                        else if (k == "GameMode") m.GameMode = v == "1";
                    }
                    catch { }
                    continue;
                }
                try { m.Steps.Add(MacroStep.Parse(line)); } catch { }
            }
            return m;
        }

        public static Macro Load(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".rec") return ImportTinyTask(File.ReadAllBytes(path));
            string text = File.ReadAllText(path);
            if (ext == ".mcr" || !text.TrimStart().StartsWith("MacroForge")) return ImportMacroRecorder(text);
            return Parse(text);
        }

        public void Save(string path) { File.WriteAllText(path, Serialize(), Encoding.UTF8); }

        // ---------------- TinyTask .rec (array of 20-byte EVENTMSG records) ----------------
        public static Macro ImportTinyTask(byte[] data)
        {
            var m = new Macro();
            int n = data.Length / 20;
            uint lastTime = 0;
            bool first = true;
            int carry = 0;
            for (int i = 0; i < n; i++)
            {
                int o = i * 20;
                uint msg = BitConverter.ToUInt32(data, o);
                uint pL = BitConverter.ToUInt32(data, o + 4);
                uint pH = BitConverter.ToUInt32(data, o + 8);
                uint t = BitConverter.ToUInt32(data, o + 12);
                long d = first ? 0 : (long)t - (long)lastTime;
                if (d < 0) d = 0;
                if (d > 600000) d = 600000;
                first = false;
                lastTime = t;
                carry += (int)d;
                MacroStep s = null;
                switch (msg)
                {
                    case 0x100: case 0x104:
                    case 0x101: case 0x105:
                        s = new MacroStep();
                        s.Type = StepType.Key;
                        s.Vk = (int)(pL & 0xFF);
                        s.Scan = (int)((pL >> 8) & 0xFF);
                        s.Ext = (pH & 0x8000) != 0;
                        s.Action = (msg == 0x100 || msg == 0x104) ? 2 : 3;
                        break;
                    case 0x200:
                        s = new MacroStep(); s.Type = StepType.MouseMove; s.X = (int)pL; s.Y = (int)pH; break;
                    case 0x201: case 0x202: case 0x204: case 0x205: case 0x207: case 0x208:
                        s = new MacroStep();
                        s.Type = StepType.MouseButton;
                        s.X = (int)pL; s.Y = (int)pH;
                        s.Button = (msg == 0x201 || msg == 0x202) ? 0 : (msg == 0x204 || msg == 0x205) ? 1 : 2;
                        s.Action = (msg == 0x201 || msg == 0x204 || msg == 0x207) ? 2 : 3;
                        break;
                }
                if (s == null) continue;
                s.Delay = carry;
                carry = 0;
                m.Steps.Add(s);
            }
            return m;
        }

        // ---------------- Macro Recorder (.mcr text, "COMMAND : arg : arg") ----------------
        public static Macro ImportMacroRecorder(string text)
        {
            var m = new Macro();
            var ifLabels = new Stack<string>();
            int ifCounter = 0;
            int pendingDelay = 0;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                string[] p = line.Split(new string[] { " : " }, StringSplitOptions.None);
                for (int i = 0; i < p.Length; i++) p[i] = p[i].Trim();
                string cmd = p[0].ToUpperInvariant();
                MacroStep s = new MacroStep();
                try
                {
                    if (cmd == "DELAY" || cmd == "WAIT")
                    {
                        pendingDelay += ToInt(p, 1, 0);
                        continue;
                    }
                    else if (cmd == "LABEL") { s.Type = StepType.Label; s.Text = Arg(p, 1); }
                    else if (cmd == "GOTO") { s.Type = StepType.Goto; s.Text = Arg(p, 1); }
                    else if (cmd == "REPEAT")
                    {
                        s.Type = StepType.LoopStart;
                        s.Repeat = Math.Max(1, ToInt(p, 1, 1));
                    }
                    else if (cmd == "ENDREPEAT") { s.Type = StepType.LoopEnd; }
                    else if (cmd == "KEYBOARD")
                    {
                        s.Type = StepType.Key;
                        s.Vk = ParseKey(Arg(p, 1));
                        string act = Arg(p, 2).ToLowerInvariant();
                        s.Action = act == "keydown" ? 2 : act == "keyup" ? 3 : 0;
                        if (s.Vk == 0) { s.Type = StepType.Comment; s.Text = "Unknown key: " + line; }
                    }
                    else if (cmd == "MOUSE")
                    {
                        int x = ToInt(p, 1, 0), y = ToInt(p, 2, 0);
                        string act = Arg(p, 3).ToLowerInvariant();
                        s.Type = StepType.MouseButton;
                        s.X = x; s.Y = y;
                        s.PosMode = (x == 0 && y == 0) ? 2 : 0;
                        if (act == "move" || act == "mousemove") { s.Type = StepType.MouseMove; }
                        else if (act.Contains("wheel"))
                        {
                            s.Type = StepType.MouseWheel;
                            int delta = ToInt(p, 4, 0);
                            if (delta == 0) delta = act.Contains("down") ? -120 : 120;
                            s.Wheel = delta;
                        }
                        else
                        {
                            s.Button = act.StartsWith("right") ? 1 : act.StartsWith("middle") ? 2 : 0;
                            if (act.EndsWith("buttondown") || act.EndsWith("down")) s.Action = 2;
                            else if (act.EndsWith("buttonup") || act.EndsWith("up")) s.Action = 3;
                            else if (act.Contains("double")) s.Action = 1;
                            else s.Action = 0; // Click / LeftClick / RightClick
                        }
                    }
                    else if (cmd == "IF IMAGE" || cmd == "WAIT FOR IMAGE" || cmd == "IF NOT IMAGE")
                    {
                        s.Type = StepType.FindImage;
                        s.ImageData = Arg(p, 1);
                        s.Tolerance = Math.Min(255, Math.Max(10, ToInt(p, 3, 50)));
                        s.Fuzz = 5;
                        if (cmd == "WAIT FOR IMAGE") { s.TimeoutMode = 2; }
                        else
                        {
                            string lbl = "_endif_" + (++ifCounter);
                            ifLabels.Push(lbl);
                            if (cmd == "IF IMAGE") { s.OnNotFound = 2; s.NotFoundLabel = lbl; }
                            else { s.OnFound = 4; s.FoundLabel = lbl; }
                        }
                    }
                    else if (cmd == "IF ITERATION EQUALS")
                    {
                        s.Type = StepType.IfIteration;
                        s.Repeat = ToInt(p, 1, 1);
                        string lbl = "_endif_" + (++ifCounter);
                        ifLabels.Push(lbl);
                        s.OnNotFound = 2; s.NotFoundLabel = lbl;
                    }
                    else if (cmd == "ENDIF")
                    {
                        s.Type = StepType.Label;
                        s.Text = ifLabels.Count > 0 ? ifLabels.Pop() : "_endif_unmatched";
                    }
                    else if (cmd == "TEXT" || cmd == "TYPE TEXT" || cmd == "TYPE")
                    {
                        s.Type = StepType.TypeText; s.Text = line.Substring(line.IndexOf(':') + 1).Trim(); s.Interval = 10;
                    }
                    else if (cmd == "RUN" || cmd == "OPEN" || cmd == "LAUNCH")
                    {
                        s.Type = StepType.Run; s.Text = Arg(p, 1); s.Args = Arg(p, 2);
                    }
                    else if (cmd == "STOP" || cmd == "EXIT")
                    {
                        s.Type = StepType.Stop;
                    }
                    else if (cmd == "COMMENT" || cmd.StartsWith("//"))
                    {
                        s.Type = StepType.Comment; s.Text = line;
                    }
                    else
                    {
                        s.Type = StepType.Comment;
                        s.Text = "Not converted (please re-create this step): " + (line.Length > 120 ? line.Substring(0, 120) + "..." : line);
                    }
                }
                catch
                {
                    s = new MacroStep();
                    s.Type = StepType.Comment;
                    s.Text = "Could not read line: " + (line.Length > 120 ? line.Substring(0, 120) : line);
                }
                s.Delay = pendingDelay;
                pendingDelay = 0;
                m.Steps.Add(s);
            }
            if (pendingDelay > 0)
            {
                var d = new MacroStep(); d.Type = StepType.Delay; d.Delay = pendingDelay; m.Steps.Add(d);
            }
            // Macro Recorder users often write notes as LABELs - show unused ones as comments
            var used = new HashSet<string>();
            foreach (var s in m.Steps)
            {
                if (s.Type == StepType.Goto) used.Add(s.Text.Trim().ToLowerInvariant());
                if (s.FoundLabel.Length > 0) used.Add(s.FoundLabel.Trim().ToLowerInvariant());
                if (s.NotFoundLabel.Length > 0) used.Add(s.NotFoundLabel.Trim().ToLowerInvariant());
            }
            foreach (var s in m.Steps)
                if (s.Type == StepType.Label && !used.Contains(s.Text.Trim().ToLowerInvariant()) && !s.Text.StartsWith("_endif"))
                    s.Type = StepType.Comment;
            return m;
        }

        static string Arg(string[] p, int i) { return i < p.Length ? p[i] : ""; }
        static int ToInt(string[] p, int i, int def)
        {
            int v;
            return i < p.Length && int.TryParse(p[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        public static int ParseKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name.Length == 1)
            {
                char c = char.ToUpperInvariant(name[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return c;
            }
            try { return (int)(Keys)Enum.Parse(typeof(Keys), name, true) & 0xFFFF; } catch { }
            switch (name.ToLowerInvariant())
            {
                case "ctrl": case "control": return 0x11;
                case "alt": return 0x12;
                case "shift": return 0x10;
                case "win": return 0x5B;
                case "esc": return 0x1B;
                case "enter": return 0x0D;
            }
            return 0;
        }
    }
}
