// MacroForge - free macro recorder / automation tool
// Native Windows API, input sending, screen helpers.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MacroForge
{
    static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;
        public const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        public const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202,
            WM_RBUTTONDOWN = 0x0204, WM_RBUTTONUP = 0x0205, WM_MBUTTONDOWN = 0x0207, WM_MBUTTONUP = 0x0208,
            WM_MOUSEWHEEL = 0x020A, WM_XBUTTONDOWN = 0x020B, WM_XBUTTONUP = 0x020C, WM_MOUSEHWHEEL = 0x020E;
        public const int WM_HOTKEY = 0x0312;

        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData; public uint flags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT { public uint uMsg; public ushort wParamL; public ushort wParamH; }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public uint type; public InputUnion U; }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string name);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] inputs, int cbSize);
        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint period);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        public static void MakeDpiAware()
        {
            // Per-monitor aware so every coordinate is a real screen pixel.
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch { }
            try { SetProcessDPIAware(); } catch { }
        }

        public static IntPtr FindWindowByTitle(string part)
        {
            if (string.IsNullOrEmpty(part)) return IntPtr.Zero;
            string want = part.Trim().ToLowerInvariant();
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                var sb = new StringBuilder(512);
                GetWindowText(h, sb, 512);
                string t = sb.ToString();
                if (t.Length > 0 && t.ToLowerInvariant().Contains(want)) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }
    }

    /// <summary>Sends fake mouse / keyboard input.</summary>
    static class Input
    {
        public static bool ScanMode;                      // "game mode": send hardware scan codes
        public static readonly IntPtr Tag = new IntPtr(0x4D464721); // marks our own input so the recorder ignores it

        const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
        const uint MOVE = 0x1, LDOWN = 0x2, LUP = 0x4, RDOWN = 0x8, RUP = 0x10, MDOWN = 0x20, MUP = 0x40,
            XDOWN = 0x80, XUP = 0x100, WHEEL = 0x800, HWHEEL = 0x1000;
        const uint KEYEVENTF_EXTENDEDKEY = 1, KEYEVENTF_KEYUP = 2, KEYEVENTF_UNICODE = 4, KEYEVENTF_SCANCODE = 8;

        static readonly int Size = Marshal.SizeOf(typeof(Native.INPUT));

        static void Send(Native.INPUT i)
        {
            Native.SendInput(1, new Native.INPUT[] { i }, Size);
        }

        static void Mouse(uint flags, int dx, int dy, uint data)
        {
            var i = new Native.INPUT();
            i.type = INPUT_MOUSE;
            i.U.mi.dx = dx;
            i.U.mi.dy = dy;
            i.U.mi.mouseData = data;
            i.U.mi.dwFlags = flags;
            i.U.mi.dwExtraInfo = Tag;
            Send(i);
        }

        public static Point Cursor()
        {
            Native.POINT p;
            Native.GetCursorPos(out p);
            return new Point(p.X, p.Y);
        }

        public static void MoveTo(int x, int y)
        {
            Native.SetCursorPos(x, y);
            Nudge();
        }

        /// <summary>A 1-pixel real mouse movement there and back. Some games (Roblox in particular) ignore a
        /// cursor that jumps to a spot, and ignore clicks there, until they see the mouse actually move.</summary>
        public static void Nudge()
        {
            Mouse(MOVE, 1, 0, 0);
            Mouse(MOVE, -1, 0, 0);
        }

        public static void MoveBy(int dx, int dy)
        {
            Mouse(MOVE, dx, dy, 0);
        }

        public static void Button(int b, bool down)
        {
            uint f;
            uint data = 0;
            switch (b)
            {
                case 1: f = down ? RDOWN : RUP; break;
                case 2: f = down ? MDOWN : MUP; break;
                case 3: f = down ? XDOWN : XUP; data = 1; break;
                case 4: f = down ? XDOWN : XUP; data = 2; break;
                default: f = down ? LDOWN : LUP; break;
            }
            Mouse(f, 0, 0, data);
        }

        public static void Wheel(int delta, bool horizontal)
        {
            Mouse(horizontal ? HWHEEL : WHEEL, 0, 0, unchecked((uint)delta));
        }

        static readonly int[] ExtKeys = { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E,
                                          0x5B, 0x5C, 0x5D, 0x6F, 0x90, 0xA3, 0xA5 };

        public static bool IsExtended(int vk) { return Array.IndexOf(ExtKeys, vk) >= 0; }

        public static void Key(int vk, bool up)
        {
            Key(vk, up, 0, IsExtended(vk));
        }

        public static void Key(int vk, bool up, int scan, bool ext)
        {
            if (scan == 0) scan = (int)Native.MapVirtualKey((uint)vk, 0);
            var i = new Native.INPUT();
            i.type = INPUT_KEYBOARD;
            uint f = 0;
            if (up) f |= KEYEVENTF_KEYUP;
            if (ext) f |= KEYEVENTF_EXTENDEDKEY;
            if (ScanMode && scan != 0) { f |= KEYEVENTF_SCANCODE; i.U.ki.wVk = 0; }
            else i.U.ki.wVk = (ushort)vk;
            i.U.ki.wScan = (ushort)scan;
            i.U.ki.dwFlags = f;
            i.U.ki.dwExtraInfo = Tag;
            Send(i);
        }

        public static void Char(char c)
        {
            if (c == '\r') return;
            if (c == '\n') { Key(0x0D, false); Key(0x0D, true); return; }
            if (c == '\t') { Key(0x09, false); Key(0x09, true); return; }
            for (int k = 0; k < 2; k++)
            {
                var i = new Native.INPUT();
                i.type = INPUT_KEYBOARD;
                i.U.ki.wVk = 0;
                i.U.ki.wScan = c;
                i.U.ki.dwFlags = KEYEVENTF_UNICODE | (k == 1 ? KEYEVENTF_KEYUP : 0u);
                i.U.ki.dwExtraInfo = Tag;
                Send(i);
            }
        }
    }

    static class Ui
    {
        public static float Scale = 1f;
        public static int S(int v) { return (int)Math.Round(v * Scale); }
        public static void Init()
        {
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = Math.Max(1f, g.DpiX / 96f); } catch { }
        }
        public static Icon AppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return null; }
        }
    }

    static class ScreenUtil
    {
        public static Rectangle Virtual { get { return SystemInformation.VirtualScreen; } }

        public static Bitmap Capture(Rectangle r)
        {
            var bmp = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                try { g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(r.Width, r.Height), CopyPixelOperation.SourceCopy); }
                catch { }
            }
            return bmp;
        }

        public static Color PixelAt(int x, int y)
        {
            using (var b = Capture(new Rectangle(x, y, 1, 1))) return b.GetPixel(0, 0);
        }

        public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        public static string Hex(int argb) { return Hex(Color.FromArgb(argb)); }

        public static bool TryParseHex(string s, out int argb)
        {
            argb = 0;
            if (s == null) return false;
            s = s.Trim().TrimStart('#');
            if (s.Length != 6) return false;
            int v;
            if (!int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v)) return false;
            argb = unchecked((int)0xFF000000) | v;
            return true;
        }
    }

    static class Hotkeys
    {
        public static bool Register(IntPtr hwnd, int id, Keys k)
        {
            Native.UnregisterHotKey(hwnd, id);
            Keys code = k & Keys.KeyCode;
            if (code == Keys.None) return true;
            uint mods = 0x4000; // MOD_NOREPEAT
            if ((k & Keys.Alt) != 0) mods |= 1;
            if ((k & Keys.Control) != 0) mods |= 2;
            if ((k & Keys.Shift) != 0) mods |= 4;
            return Native.RegisterHotKey(hwnd, id, mods, (uint)code);
        }

        public static string Text(Keys k)
        {
            if ((k & Keys.KeyCode) == Keys.None) return "(none)";
            try { return new KeysConverter().ConvertToString(k); } catch { return k.ToString(); }
        }
    }

    /// <summary>A compiled macro .exe is this program with the macro appended to the end of the file.</summary>
    static class Payload
    {
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("MFPAYLD1");

        static long PayloadStart(byte[] exe)
        {
            if (exe.Length < 16) return exe.Length;
            for (int i = 0; i < 8; i++) if (exe[exe.Length - 8 + i] != Magic[i]) return exe.Length;
            long len = BitConverter.ToInt64(exe, exe.Length - 16);
            if (len <= 0 || len > exe.Length - 16) return exe.Length;
            return exe.Length - 16 - len;
        }

        public static string ReadOwn()
        {
            try
            {
                byte[] exe = File.ReadAllBytes(Application.ExecutablePath);
                long start = PayloadStart(exe);
                if (start >= exe.Length) return null;
                int len = (int)(exe.Length - 16 - start);
                return Encoding.UTF8.GetString(exe, (int)start, len);
            }
            catch { return null; }
        }

        public static void Write(string outPath, string macroText)
        {
            byte[] exe = File.ReadAllBytes(Application.ExecutablePath);
            int cut = (int)PayloadStart(exe);
            byte[] data = Encoding.UTF8.GetBytes(macroText);
            using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
            {
                fs.Write(exe, 0, cut);
                fs.Write(data, 0, data.Length);
                byte[] len = BitConverter.GetBytes((long)data.Length);
                fs.Write(len, 0, len.Length);
                fs.Write(Magic, 0, Magic.Length);
            }
        }
    }
}
