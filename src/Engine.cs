// MacroForge - recorder (global hooks), player engine, image / color finder
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace MacroForge
{
    class Recorder
    {
        IntPtr kHook = IntPtr.Zero, mHook = IntPtr.Zero;
        Native.HookProc kProc, mProc;
        readonly Stopwatch sw = new Stopwatch();
        long lastMs, lastMoveMs;
        bool first;

        public List<MacroStep> Steps = new List<MacroStep>();
        public bool RecMoves = true, RecClicks = true, RecKeys = true, RecWheel = true, RecTiming = true;
        public int MoveSample = 10;
        public HashSet<int> IgnoreVks = new HashSet<int>();

        public bool IsRecording { get { return kHook != IntPtr.Zero || mHook != IntPtr.Zero; } }
        public int Count { get { return Steps.Count; } }

        public bool Start()
        {
            Steps = new List<MacroStep>();
            sw.Reset();
            sw.Start();
            lastMs = 0;
            lastMoveMs = -100000;
            first = true;
            kProc = KProc;
            mProc = MProc;
            IntPtr mod = Native.GetModuleHandle(null);
            if (RecKeys) kHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, kProc, mod, 0);
            if (RecMoves || RecClicks || RecWheel) mHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mProc, mod, 0);
            return IsRecording;
        }

        public List<MacroStep> Stop(Rectangle ownWindow)
        {
            if (kHook != IntPtr.Zero) Native.UnhookWindowsHookEx(kHook);
            if (mHook != IntPtr.Zero) Native.UnhookWindowsHookEx(mHook);
            kHook = mHook = IntPtr.Zero;
            sw.Stop();

            // drop "release" events whose "press" happened before recording started
            var downs = new HashSet<string>();
            var result = new List<MacroStep>();
            int carry = 0;
            foreach (var s in Steps)
            {
                string id = null;
                if (s.Type == StepType.MouseButton) id = "m" + s.Button;
                else if (s.Type == StepType.Key) id = "k" + s.Vk;
                if (id != null)
                {
                    if (s.Action == 2) downs.Add(id);
                    else if (s.Action == 3 && !downs.Remove(id)) { carry += s.Delay; continue; }
                }
                s.Delay += carry;
                carry = 0;
                result.Add(s);
            }
            // drop modifier keys (Ctrl / Alt / Shift / Win) left over from pressing a hotkey to stop
            while (result.Count > 0)
            {
                var last = result[result.Count - 1];
                bool mod = last.Type == StepType.Key && (last.Vk == 0x10 || last.Vk == 0x11 || last.Vk == 0x12 ||
                           (last.Vk >= 0xA0 && last.Vk <= 0xA5) || last.Vk == 0x5B || last.Vk == 0x5C);
                if (!mod) break;
                result.RemoveAt(result.Count - 1);
            }
            // drop the click on our own window that stopped the recording
            int j = result.Count - 1;
            while (j >= 0 && (result[j].Type == StepType.MouseMove ||
                   (result[j].Type == StepType.MouseButton && ownWindow.Contains(result[j].X, result[j].Y)))) j--;
            bool ownClick = false;
            for (int k = j + 1; k < result.Count; k++) if (result[k].Type == StepType.MouseButton) ownClick = true;
            if (ownClick) result.RemoveRange(j + 1, result.Count - j - 1);
            return result;
        }

        void Add(MacroStep s)
        {
            long now = sw.ElapsedMilliseconds;
            int d = (int)(now - lastMs);
            lastMs = now;
            if (first) { first = false; d = 0; }
            s.Delay = RecTiming ? d : (s.Type == StepType.MouseMove ? 0 : 20);
            Steps.Add(s);
        }

        IntPtr MProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    var d = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                    if (d.dwExtraInfo != Input.Tag) HandleMouse((int)wParam, d);
                }
                catch { }
            }
            return Native.CallNextHookEx(mHook, nCode, wParam, lParam);
        }

        void HandleMouse(int msg, Native.MSLLHOOKSTRUCT d)
        {
            int x = d.pt.X, y = d.pt.Y;
            if (msg == Native.WM_MOUSEMOVE)
            {
                if (!RecMoves) return;
                long now = sw.ElapsedMilliseconds;
                if (now - lastMoveMs < MoveSample) return;
                lastMoveMs = now;
                var mv = new MacroStep();
                mv.Type = StepType.MouseMove; mv.X = x; mv.Y = y;
                Add(mv);
                return;
            }
            if (msg == Native.WM_MOUSEWHEEL || msg == Native.WM_MOUSEHWHEEL)
            {
                if (!RecWheel) return;
                var w = new MacroStep();
                w.Type = StepType.MouseWheel;
                w.Wheel = (short)((d.mouseData >> 16) & 0xFFFF);
                w.Horizontal = msg == Native.WM_MOUSEHWHEEL;
                w.PosMode = 2;
                w.Repeat = 1;
                Add(w);
                return;
            }
            int btn = -1;
            bool down = false;
            switch (msg)
            {
                case Native.WM_LBUTTONDOWN: btn = 0; down = true; break;
                case Native.WM_LBUTTONUP: btn = 0; break;
                case Native.WM_RBUTTONDOWN: btn = 1; down = true; break;
                case Native.WM_RBUTTONUP: btn = 1; break;
                case Native.WM_MBUTTONDOWN: btn = 2; down = true; break;
                case Native.WM_MBUTTONUP: btn = 2; break;
                case Native.WM_XBUTTONDOWN: btn = ((d.mouseData >> 16) & 0xFFFF) == 2 ? 4 : 3; down = true; break;
                case Native.WM_XBUTTONUP: btn = ((d.mouseData >> 16) & 0xFFFF) == 2 ? 4 : 3; break;
            }
            if (btn < 0 || !RecClicks) return;
            var s = new MacroStep();
            s.Type = StepType.MouseButton; s.Button = btn; s.Action = down ? 2 : 3; s.X = x; s.Y = y; s.PosMode = 0;
            Add(s);
        }

        IntPtr KProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    var d = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int msg = (int)wParam;
                    if (d.dwExtraInfo != Input.Tag && !IgnoreVks.Contains((int)d.vkCode))
                    {
                        var s = new MacroStep();
                        s.Type = StepType.Key;
                        s.Vk = (int)d.vkCode;
                        s.Scan = (int)d.scanCode;
                        s.Ext = (d.flags & 1) != 0;
                        s.Action = (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN) ? 2 : 3;
                        Add(s);
                    }
                }
                catch { }
            }
            return Native.CallNextHookEx(kHook, nCode, wParam, lParam);
        }
    }

    static class Finder
    {
        public static int[] Pixels(Bitmap b)
        {
            var r = new Rectangle(0, 0, b.Width, b.Height);
            var data = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var px = new int[b.Width * b.Height];
            try
            {
                if (data.Stride == b.Width * 4) Marshal.Copy(data.Scan0, px, 0, px.Length);
                else for (int y = 0; y < b.Height; y++) Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), px, y * b.Width, b.Width);
            }
            finally { b.UnlockBits(data); }
            return px;
        }

        public static bool Near(int a, int b, int tol)
        {
            int d = ((a >> 16) & 255) - ((b >> 16) & 255);
            if (d > tol || d < -tol) return false;
            d = ((a >> 8) & 255) - ((b >> 8) & 255);
            if (d > tol || d < -tol) return false;
            d = (a & 255) - (b & 255);
            return d <= tol && d >= -tol;
        }

        /// <summary>Searches the screen region for the template. Returns the center of the match.</summary>
        public static bool FindImage(int[] tp, int tw, int th, Rectangle region, int tol, int fuzzPct, out Point found)
        {
            found = Point.Empty;
            using (var scr = ScreenUtil.Capture(region))
            {
                int sw = scr.Width, sh = scr.Height;
                if (tw > sw || th > sh || tw <= 0 || th <= 0) return false;
                int[] sp = Pixels(scr);

                var offs = new List<int>();
                var vals = new List<int>();
                for (int i = 0; i < tp.Length; i++)
                {
                    if (((tp[i] >> 24) & 255) < 128) continue; // transparent pixels are ignored
                    offs.Add((i / tw) * sw + (i % tw));
                    vals.Add(tp[i]);
                }
                if (offs.Count == 0) return false;
                int[] fo = offs.ToArray(), fv = vals.ToArray();

                int ns = Math.Min(24, fo.Length);
                int[] so = new int[ns], sv = new int[ns];
                for (int k = 0; k < ns; k++)
                {
                    int idx = (int)((long)k * (fo.Length - 1) / Math.Max(1, ns - 1));
                    so[k] = fo[idx]; sv[k] = fv[idx];
                }
                int maxMiss = fo.Length * Math.Max(0, fuzzPct) / 100;
                int sampleMiss = fuzzPct > 0 ? Math.Max(1, ns * fuzzPct / 100 + 1) : 0;

                for (int y = 0; y <= sh - th; y++)
                {
                    int rowBase = y * sw;
                    for (int x = 0; x <= sw - tw; x++)
                    {
                        int b = rowBase + x;
                        int miss = 0;
                        bool ok = true;
                        for (int k = 0; k < ns; k++)
                        {
                            if (!Near(sp[b + so[k]], sv[k], tol) && ++miss > sampleMiss) { ok = false; break; }
                        }
                        if (!ok) continue;
                        miss = 0;
                        for (int k = 0; k < fo.Length; k++)
                        {
                            if (!Near(sp[b + fo[k]], fv[k], tol) && ++miss > maxMiss) { ok = false; break; }
                        }
                        if (ok)
                        {
                            found = new Point(region.X + x + tw / 2, region.Y + y + th / 2);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>Finds every match of the template and returns the center of the one nearest to `player`
        /// (ignoring matches closer than `ignore` pixels, e.g. your own character).</summary>
        public static bool FindImageNearest(int[] tp, int tw, int th, Rectangle region, int tol, int fuzzPct, Point player, int ignore, out Point found)
        {
            found = Point.Empty;
            bool any = false;
            using (var scr = ScreenUtil.Capture(region))
            {
                int sw = scr.Width, sh = scr.Height;
                if (tw > sw || th > sh || tw <= 0 || th <= 0) return false;
                int[] sp = Pixels(scr);
                var offs = new List<int>();
                var vals = new List<int>();
                for (int i = 0; i < tp.Length; i++)
                {
                    if (((tp[i] >> 24) & 255) < 128) continue;
                    offs.Add((i / tw) * sw + (i % tw));
                    vals.Add(tp[i]);
                }
                if (offs.Count == 0) return false;
                int[] fo = offs.ToArray(), fv = vals.ToArray();
                int ns = Math.Min(24, fo.Length);
                int[] so = new int[ns], sv = new int[ns];
                for (int k = 0; k < ns; k++)
                {
                    int idx = (int)((long)k * (fo.Length - 1) / Math.Max(1, ns - 1));
                    so[k] = fo[idx]; sv[k] = fv[idx];
                }
                int maxMiss = fo.Length * Math.Max(0, fuzzPct) / 100;
                int sampleMiss = fuzzPct > 0 ? Math.Max(1, ns * fuzzPct / 100 + 1) : 0;
                long best = long.MaxValue, ig2 = (long)ignore * ignore;
                int matches = 0;
                for (int y = 0; y <= sh - th && matches < 300; y++)
                {
                    int rowBase = y * sw;
                    for (int x = 0; x <= sw - tw; x++)
                    {
                        int b = rowBase + x;
                        int miss = 0;
                        bool ok = true;
                        for (int k = 0; k < ns; k++)
                            if (!Near(sp[b + so[k]], sv[k], tol) && ++miss > sampleMiss) { ok = false; break; }
                        if (!ok) continue;
                        miss = 0;
                        for (int k = 0; k < fo.Length; k++)
                            if (!Near(sp[b + fo[k]], fv[k], tol) && ++miss > maxMiss) { ok = false; break; }
                        if (!ok) continue;
                        matches++;
                        int cx = region.X + x + tw / 2, cy = region.Y + y + th / 2;
                        long dx = cx - player.X, dy = cy - player.Y, d2 = dx * dx + dy * dy;
                        if (d2 >= ig2 && d2 < best) { best = d2; found = new Point(cx, cy); any = true; }
                        x += tw - 1; // skip past this match
                    }
                }
            }
            return any;
        }

        /// <summary>Finds the blob of `color` nearest to `player` and returns its middle.</summary>
        public static bool FindColorNearest(Rectangle region, int color, int tol, Point player, int ignore, out Point found)
        {
            found = Point.Empty;
            using (var scr = ScreenUtil.Capture(region))
            {
                int w = scr.Width, h = scr.Height;
                int[] sp = Pixels(scr);
                long best = long.MaxValue, ig2 = (long)ignore * ignore;
                int bx = -1, by = -1;
                for (int y = 0; y < h; y += 2)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x += 2)
                    {
                        if (!Near(sp[row + x], color, tol)) continue;
                        long dx = region.X + x - player.X, dy = region.Y + y - player.Y, d2 = dx * dx + dy * dy;
                        if (d2 < ig2) continue;
                        if (d2 < best) { best = d2; bx = x; by = y; }
                    }
                }
                if (bx < 0) return false;
                long sx = 0, sy = 0, n = 0;
                const int r = 40;
                for (int y = Math.Max(0, by - r); y < Math.Min(h, by + r); y += 2)
                    for (int x = Math.Max(0, bx - r); x < Math.Min(w, bx + r); x += 2)
                        if (Near(sp[y * w + x], color, tol)) { sx += x; sy += y; n++; }
                if (n == 0) { n = 1; sx = bx; sy = by; }
                found = new Point(region.X + (int)(sx / n), region.Y + (int)(sy / n));
            }
            return true;
        }

        public static bool FindColor(Rectangle region, int color, int tol, out Point found)
        {
            found = Point.Empty;
            using (var scr = ScreenUtil.Capture(region))
            {
                int[] sp = Pixels(scr);
                for (int i = 0; i < sp.Length; i++)
                {
                    if (Near(sp[i], color, tol))
                    {
                        found = new Point(region.X + i % scr.Width, region.Y + i / scr.Width);
                        return true;
                    }
                }
            }
            return false;
        }
    }

    class Player
    {
        public volatile bool StopFlag;
        public bool StoppedByUser;
        public event Action<string> Status;
        public event Action Finished;
        public int CurrentStep, CurrentLoop;
        public string Waiting = "";

        Thread thread;
        Macro m;
        int startIndex, endIndex;
        DateTime? startAt;
        double speed = 1;
        Point lastFound;
        bool haveFound;
        readonly Random rnd = new Random();
        readonly HashSet<int> heldKeys = new HashSet<int>();
        readonly HashSet<int> heldButtons = new HashSet<int>();
        readonly Stopwatch clock = new Stopwatch();
        double due;
        Dictionary<string, int> labels;
        Dictionary<int, int> loopEnd, loopStart, enclosingLoop;
        Dictionary<int, int> loopCount = new Dictionary<int, int>();
        Dictionary<int, int> parEnd;

        // "run at the same time" blocks run on child players with their own thread
        Player parent;
        readonly List<Player> children = new List<Player>();
        bool runForever;
        int runLoops = 1, runLoopDelay, blockIndex = -1;

        delegate bool FindFunc(MacroStep s, out Point p);

        public bool IsRunning { get { return thread != null && thread.IsAlive; } }

        public void Start(Macro macro, int from, int to, DateTime? at)
        {
            m = macro;
            startIndex = Math.Max(0, from);
            endIndex = Math.Min(to, macro.Steps.Count - 1);
            startAt = at;
            speed = macro.Speed <= 0 ? 1 : macro.Speed;
            runForever = macro.Forever;
            runLoops = Math.Max(1, macro.Loops);
            runLoopDelay = macro.LoopDelay;
            StopFlag = false;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Start();
        }

        public void Stop() { StoppedByUser = true; StopNow(); }

        void StopNow()
        {
            StopFlag = true;
            lock (children) foreach (var c in children) c.StopNow();
        }

        Player Root { get { return parent == null ? this : parent.Root; } }

        public int ParallelCount
        {
            get
            {
                int n = 0;
                lock (children) foreach (var c in children) if (c.IsRunning) n += 1 + c.ParallelCount;
                return n;
            }
        }

        void StartChild(int blockAt, int from, int to, MacroStep block)
        {
            lock (children)
            {
                children.RemoveAll(x => !x.IsRunning);
                // already running from an earlier pass (e.g. inside a repeat)? leave it going
                foreach (var x in children) if (x.blockIndex == blockAt) return;
            }
            var c = new Player();
            c.blockIndex = blockAt;
            c.parent = this;
            c.m = m;
            c.startIndex = from;
            c.endIndex = to;
            c.speed = speed;
            c.runForever = block.Forever;
            c.runLoops = Math.Max(1, block.Repeat);
            c.runLoopDelay = 0;
            c.Status += Say;
            lock (children) children.Add(c);
            c.thread = new Thread(c.Run);
            c.thread.IsBackground = true;
            c.thread.Start();
        }

        void FinishChildren()
        {
            List<Player> list;
            lock (children) list = new List<Player>(children);
            // blocks with a set number of repeats get to finish; "forever" ones end with the macro
            foreach (var c in list)
                if (!c.runForever) while (!StopFlag && c.IsRunning) Thread.Sleep(15);
            foreach (var c in list) c.StopNow();
            foreach (var c in list) { try { if (c.thread != null) c.thread.Join(3000); } catch { } }
        }

        void Say(string s) { var h = Status; if (h != null) h(s); }

        void Run()
        {
            Native.timeBeginPeriod(1);
            try
            {
                if (startAt.HasValue)
                {
                    Waiting = "Waiting until " + startAt.Value.ToString("T") + "...";
                    while (!StopFlag && DateTime.Now < startAt.Value) Thread.Sleep(50);
                    Waiting = "";
                }
                Prepare();
                int loop = 0;
                while (!StopFlag && (runForever || loop < runLoops))
                {
                    CurrentLoop = loop + 1;
                    RunOnce();
                    loop++;
                    if (!StopFlag && (runForever || loop < runLoops) && runLoopDelay > 0) Sleep(runLoopDelay);
                }
            }
            catch (Exception ex) { Say("Error: " + ex.Message); }
            finally
            {
                try { FinishChildren(); } catch { }
                ReleaseAll();
                Native.timeEndPeriod(1);
                var f = Finished;
                if (f != null) f();
            }
        }

        static string Norm(string label) { return (label ?? "").Trim().ToLowerInvariant(); }

        void Prepare()
        {
            labels = new Dictionary<string, int>();
            parEnd = new Dictionary<int, int>();
            var pstack = new Stack<int>();
            for (int i = 0; i < m.Steps.Count; i++)
            {
                if (m.Steps[i].Type == StepType.ParallelStart) pstack.Push(i);
                else if (m.Steps[i].Type == StepType.ParallelEnd && pstack.Count > 0) parEnd[pstack.Pop()] = i;
            }
            loopEnd = new Dictionary<int, int>();
            loopStart = new Dictionary<int, int>();
            enclosingLoop = new Dictionary<int, int>();
            var stack = new Stack<int>();
            for (int i = 0; i < m.Steps.Count; i++)
            {
                var s = m.Steps[i];
                if (stack.Count > 0) enclosingLoop[i] = stack.Peek();
                if (s.Type == StepType.Label && !labels.ContainsKey(Norm(s.Text))) labels[Norm(s.Text)] = i;
                else if (s.Type == StepType.LoopStart) stack.Push(i);
                else if (s.Type == StepType.LoopEnd && stack.Count > 0)
                {
                    int st = stack.Pop();
                    loopEnd[st] = i;
                    loopStart[i] = st;
                }
            }
        }

        void Sleep(int ms)
        {
            if (ms <= 0) return;
            var t = Stopwatch.StartNew();
            while (!StopFlag)
            {
                long left = ms - t.ElapsedMilliseconds;
                if (left <= 0) break;
                Thread.Sleep((int)Math.Min(left, 15L));
            }
        }

        void WaitForStop() { while (!StopFlag) Thread.Sleep(15); }

        void WaitDue()
        {
            while (!StopFlag)
            {
                double left = due - clock.Elapsed.TotalMilliseconds;
                if (left <= 0.3) break;
                if (left > 2) Thread.Sleep((int)Math.Min(left - 1, 15));
                else Thread.Sleep(0);
            }
        }

        void RunOnce()
        {
            loopCount = new Dictionary<int, int>();
            clock.Reset();
            clock.Start();
            due = 0;
            int i = startIndex;
            while (!StopFlag && i <= endIndex && i < m.Steps.Count)
            {
                var s = m.Steps[i];
                CurrentStep = i;
                if (!s.Enabled) { i++; continue; }
                double d = s.Delay / speed;
                if (s.RandomDelay > 0) d += rnd.Next(s.RandomDelay + 1) / speed;
                due += d;
                WaitDue();
                if (StopFlag) break;
                int next = Exec(s, i);
                double now = clock.Elapsed.TotalMilliseconds;
                if (now - due > 25) due = now;
                i = next;
            }
        }

        int Exec(MacroStep s, int i)
        {
            switch (s.Type)
            {
                case StepType.MouseMove: DoMove(s); break;
                case StepType.MouseButton: DoMouse(s); break;
                case StepType.MouseWheel: DoWheel(s); break;
                case StepType.Key: DoKey(s); break;
                case StepType.TypeText:
                    foreach (char c in s.Text ?? "")
                    {
                        if (StopFlag) break;
                        Input.Char(c);
                        if (s.Interval > 0) Sleep(s.Interval);
                    }
                    break;
                case StepType.FindImage: return Condition(s, i, FindImageNow);
                case StepType.PixelColor: return Condition(s, i, FindPixelNow);
                case StepType.WaitWindow: return Condition(s, i, FindWindowNow);
                case StepType.IfIteration: return Condition(s, i, IterationNow);
                case StepType.Chase: return Chase(s, i);
                case StepType.Run:
                    try
                    {
                        var psi = new ProcessStartInfo(s.Text, s.Args ?? "");
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch (Exception ex) { Say("Could not run \"" + s.Text + "\": " + ex.Message); }
                    break;
                case StepType.Goto: return Jump(s.Text, i);
                case StepType.LoopStart:
                    {
                        int e;
                        if (!loopEnd.TryGetValue(i, out e)) break;
                        if (!s.Forever && s.Repeat <= 0) return e + 1;
                        loopCount[i] = 0;
                        break;
                    }
                case StepType.LoopEnd:
                    {
                        int st;
                        if (!loopStart.TryGetValue(i, out st)) break;
                        var ls = m.Steps[st];
                        int c;
                        loopCount.TryGetValue(st, out c);
                        c++;
                        if (ls.Enabled && (ls.Forever || c < ls.Repeat)) { loopCount[st] = c; return st + 1; }
                        loopCount.Remove(st);
                        break;
                    }
                case StepType.Stop:
                    Say("Stopped by a 'Stop macro' step.");
                    Root.StopNow();
                    break;
                case StepType.ParallelStart:
                    {
                        int e;
                        if (!parEnd.TryGetValue(i, out e)) break;   // no matching end: run inline
                        if (e > i + 1) StartChild(i, i + 1, e - 1, s);
                        return e + 1;
                    }
            }
            return i + 1;
        }

        int Jump(string label, int i)
        {
            int t;
            if (labels.TryGetValue(Norm(label), out t)) return t;
            Say("Label not found: " + label);
            return i + 1;
        }

        // ---------------- conditions ----------------
        int Condition(MacroStep s, int i, FindFunc find)
        {
            Point p = Point.Empty;
            bool found = false;
            var t = Stopwatch.StartNew();
            while (true)
            {
                if (find(s, out p)) { found = true; break; }
                if (StopFlag) break;
                if (s.TimeoutMode == 0) break;
                if (s.TimeoutMode == 1 && t.ElapsedMilliseconds >= s.Timeout) break;
                Waiting = "Step " + (i + 1) + ": looking... " + (t.ElapsedMilliseconds / 1000) + "s";
                Sleep(Math.Max(20, s.CheckEvery));
            }
            Waiting = "";
            if (StopFlag) return int.MaxValue;
            if (found)
            {
                Point target = new Point(p.X + s.OffX, p.Y + s.OffY);
                if (s.Type != StepType.IfIteration) { lastFound = target; haveFound = true; }
                switch (s.OnFound)
                {
                    case 1: Input.MoveTo(target.X, target.Y); break;
                    case 2:
                        {
                            MacroStep a = ParseFound(s, StepType.MouseButton);
                            a.PosMode = 0; a.X = target.X; a.Y = target.Y; a.MoveMs = 0;
                            DoMouse(a);
                            break;
                        }
                    case 3: DoKey(ParseFound(s, StepType.Key)); break;
                    case 4: return Jump(s.FoundLabel, i);
                }
                return i + 1;
            }
            switch (s.OnNotFound)
            {
                case 1: return i + 1 + Math.Max(0, s.SkipCount);
                case 2: return Jump(s.NotFoundLabel, i);
                case 3: Say("Stopped: step " + (i + 1) + " didn't find what it was looking for."); Root.StopNow(); return int.MaxValue;
                case 4: return startIndex;
            }
            return i + 1;
        }

        // ---------------- chase: walk toward the nearest enemy ----------------
        public static Rectangle ChaseArea(MacroStep s)
        {
            return s.UseRegion && s.RW > 0 && s.RH > 0 ? new Rectangle(s.RX, s.RY, s.RW, s.RH) : System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        }

        public static Point ChasePlayer(MacroStep s)
        {
            if (s.PlayerPos == 1) return new Point(s.X, s.Y);
            var a = ChaseArea(s);
            return new Point(a.X + a.Width / 2, a.Y + a.Height / 2);
        }

        /// <summary>Looks for the nearest target once. Used by the player and by the editor's Test button.</summary>
        public static bool ChaseFind(MacroStep s, out Point target)
        {
            target = Point.Empty;
            Rectangle area = ChaseArea(s);
            Point player = ChasePlayer(s);
            if (s.ChaseMode == 0)
            {
                if (s.PixCache == null)
                {
                    var b = s.GetImage();
                    if (b == null) return false;
                    s.PixCache = Finder.Pixels(b); s.PixW = b.Width; s.PixH = b.Height;
                }
                if (!Finder.FindImageNearest(s.PixCache, s.PixW, s.PixH, area, s.Tolerance, s.Fuzz, player, s.IgnoreRadius, out target)) return false;
            }
            else if (!Finder.FindColorNearest(area, s.Color, s.Tolerance, player, s.IgnoreRadius, out target)) return false;
            target.Offset(s.OffX, s.OffY);
            return true;
        }

        void SetHeld(HashSet<int> held, HashSet<int> want)
        {
            foreach (int k in new List<int>(held))
                if (!want.Contains(k)) { KeyEv(k, true, 0, Input.IsExtended(k)); held.Remove(k); }
            foreach (int k in want)
                if (k > 0 && !held.Contains(k)) { KeyEv(k, false, 0, Input.IsExtended(k)); held.Add(k); }
        }

        int Chase(MacroStep s, int i)
        {
            if (s.ChaseMode == 0 && s.GetImage() == null) { Say("Chase: no picture has been set for this step."); return i + 1; }
            Point player = ChasePlayer(s);
            var held = new HashSet<int>();
            var none = new HashSet<int>();
            var t = Stopwatch.StartNew();
            long lastSeen = 0, lastClick = -100000;
            MacroStep act = s.OnFound == 2 ? ParseFound(s, StepType.MouseButton) : s.OnFound == 3 ? ParseFound(s, StepType.Key) : null;
            if (act != null) act.Forever = false;   // an attack must finish so chasing can go on
            // Roblox and many 3D games only turn the camera while the right mouse button is held
            bool rmb = false;
            Action turnOn = delegate { if (s.MoveStyle == 1 && s.TurnHoldRmb && !rmb) { Btn(1, true); rmb = true; } };
            Action turnOff = delegate { if (rmb) { Btn(1, false); rmb = false; } };
            try
            {
                while (!StopFlag)
                {
                    Point tgt;
                    if (ChaseFind(s, out tgt))
                    {
                        lastSeen = t.ElapsedMilliseconds;
                        lastFound = tgt; haveFound = true;
                        int dx = tgt.X - player.X, dy = tgt.Y - player.Y;
                        double dist = Math.Sqrt((double)dx * dx + (double)dy * dy);
                        Waiting = "Step " + (i + 1) + ": chasing - target " + (int)dist + " px away";
                        if (dist <= s.CloseDist)
                        {
                            SetHeld(held, none);
                            turnOff();
                            if (s.OnFound == 4) return Jump(s.FoundLabel, i);
                            if (s.OnFound == 1) Input.MoveTo(tgt.X, tgt.Y);
                            else if (act != null && s.OnFound == 2)
                            {
                                var a = act.Clone();
                                if (s.MoveStyle == 1) a.PosMode = 2; else { a.PosMode = 0; a.X = tgt.X; a.Y = tgt.Y; }
                                a.MoveMs = 0;
                                DoMouse(a);
                            }
                            else if (act != null && s.OnFound == 3) DoKey(act.Clone());
                            if (!s.KeepChasing) return i + 1;
                        }
                        else
                        {
                            int dz = Math.Max(0, s.DeadZone);
                            switch (s.MoveStyle)
                            {
                                case 0:
                                    {
                                        var want = new HashSet<int>();
                                        if (dx > dz) want.Add(s.KeyRight); else if (dx < -dz) want.Add(s.KeyLeft);
                                        if (dy < -dz) want.Add(s.KeyFwd); else if (dy > dz) want.Add(s.KeyBack);
                                        SetHeld(held, want);
                                        break;
                                    }
                                case 1:
                                    if (Math.Abs(dx) > dz) { turnOn(); Input.MoveBy((int)Math.Round(dx * s.TurnSpeed / 100.0), 0); }
                                    SetHeld(held, new HashSet<int> { s.KeyFwd });
                                    break;
                                case 2:
                                    SetHeld(held, none);
                                    if (t.ElapsedMilliseconds - lastClick >= Math.Max(300, s.CheckEvery))
                                    {
                                        lastClick = t.ElapsedMilliseconds;
                                        Input.MoveTo(tgt.X, tgt.Y);
                                        Click(s.Button, 0);
                                    }
                                    break;
                            }
                        }
                    }
                    else
                    {
                        SetHeld(held, none);
                        long lost = t.ElapsedMilliseconds - lastSeen;
                        if (s.TimeoutMode == 0 || (s.TimeoutMode == 1 && lost >= s.Timeout)) turnOff();
                        bool giveUp = s.TimeoutMode == 0 || (s.TimeoutMode == 1 && lost >= s.Timeout);
                        if (giveUp)
                        {
                            Waiting = "";
                            switch (s.OnNotFound)
                            {
                                case 1: return i + 1 + Math.Max(0, s.SkipCount);
                                case 2: return Jump(s.NotFoundLabel, i);
                                case 3: Say("Stopped: step " + (i + 1) + " found nothing to chase."); Root.StopNow(); return int.MaxValue;
                                case 4: return startIndex;
                            }
                            return i + 1;
                        }
                        Waiting = "Step " + (i + 1) + ": looking for a target... " + (lost / 1000) + "s";
                        if (s.SpinSearch && s.MoveStyle == 1) { turnOn(); Input.MoveBy(Math.Max(10, s.TurnSpeed * 2), 0); }
                        else turnOff();
                    }
                    Sleep(Math.Max(10, s.CheckEvery));
                }
            }
            finally
            {
                SetHeld(held, none);
                turnOff();
                Waiting = "";
            }
            return int.MaxValue;
        }

        static MacroStep ParseFound(MacroStep s, StepType want)
        {
            MacroStep a = null;
            try { if (!string.IsNullOrEmpty(s.FoundAction)) a = MacroStep.Parse(s.FoundAction); } catch { }
            if (a == null) { a = new MacroStep(); a.Vk = 0x20; }
            a.Type = want;
            return a;
        }

        bool FindImageNow(MacroStep s, out Point p)
        {
            p = Point.Empty;
            if (s.PixCache == null)
            {
                var b = s.GetImage();
                if (b == null) { Say("Find image: no image has been set for this step."); return false; }
                s.PixCache = Finder.Pixels(b);
                s.PixW = b.Width;
                s.PixH = b.Height;
            }
            Rectangle r = s.UseRegion && s.RW > 0 && s.RH > 0 ? new Rectangle(s.RX, s.RY, s.RW, s.RH) : ScreenUtil.Virtual;
            return Finder.FindImage(s.PixCache, s.PixW, s.PixH, r, s.Tolerance, s.Fuzz, out p);
        }

        bool FindPixelNow(MacroStep s, out Point p)
        {
            if (s.UseRegion && s.RW > 0 && s.RH > 0)
                return Finder.FindColor(new Rectangle(s.RX, s.RY, s.RW, s.RH), s.Color, s.Tolerance, out p);
            p = new Point(s.X, s.Y);
            return Finder.Near(ScreenUtil.PixelAt(s.X, s.Y).ToArgb(), s.Color, s.Tolerance);
        }

        bool FindWindowNow(MacroStep s, out Point p)
        {
            p = Input.Cursor();
            IntPtr h = Native.FindWindowByTitle(s.Text);
            if (h == IntPtr.Zero) return false;
            if (s.Activate)
            {
                if (Native.IsIconic(h)) Native.ShowWindow(h, 9);
                // a harmless key event (F24) lets Windows allow us to switch windows
                Input.Key(0x87, false);
                Input.Key(0x87, true);
                Native.SetForegroundWindow(h);
            }
            Native.RECT rc;
            if (Native.GetWindowRect(h, out rc)) p = new Point((rc.Left + rc.Right) / 2, (rc.Top + rc.Bottom) / 2);
            return true;
        }

        bool IterationNow(MacroStep s, out Point p)
        {
            p = Input.Cursor();
            int st;
            if (!enclosingLoop.TryGetValue(CurrentStep, out st)) return false;
            int c;
            loopCount.TryGetValue(st, out c);
            return c + 1 == s.Repeat;
        }

        // ---------------- actions ----------------
        Point Target(MacroStep s)
        {
            switch (s.PosMode)
            {
                case 1: { var c = Input.Cursor(); return new Point(c.X + s.X, c.Y + s.Y); }
                case 2: return Input.Cursor();
                case 3: return haveFound ? new Point(lastFound.X + s.X, lastFound.Y + s.Y) : Input.Cursor();
                default: return new Point(s.X, s.Y);
            }
        }

        void MoveSmooth(Point to, int ms)
        {
            if (ms <= 0) { Input.MoveTo(to.X, to.Y); return; }
            Point from = Input.Cursor();
            var t = Stopwatch.StartNew();
            while (!StopFlag)
            {
                double f = t.ElapsedMilliseconds / (double)ms;
                if (f >= 1) break;
                double e = f < 0.5 ? 2 * f * f : 1 - Math.Pow(-2 * f + 2, 2) / 2;
                Input.MoveTo((int)Math.Round(from.X + (to.X - from.X) * e), (int)Math.Round(from.Y + (to.Y - from.Y) * e));
                Thread.Sleep(8);
            }
            Input.MoveTo(to.X, to.Y);
        }

        void MoveRelative(int dx, int dy, int ms)
        {
            if (ms <= 0) { Input.MoveBy(dx, dy); return; }
            int steps = Math.Max(1, ms / 10), sx = 0, sy = 0;
            for (int k = 1; k <= steps && !StopFlag; k++)
            {
                int nx = dx * k / steps, ny = dy * k / steps;
                Input.MoveBy(nx - sx, ny - sy);
                sx = nx; sy = ny;
                Thread.Sleep(10);
            }
        }

        void Position(MacroStep s)
        {
            if (s.PosMode == 2) return;
            if (s.PosMode == 1) MoveRelative(s.X, s.Y, s.MoveMs);
            else MoveSmooth(Target(s), s.MoveMs);
        }

        void DoMove(MacroStep s)
        {
            if (s.PosMode == 2) return;
            Position(s);
        }

        void Btn(int b, bool down)
        {
            if (down) Input.Nudge();   // so games like Roblox register the press where the cursor is
            Input.Button(b, down);
            if (down) heldButtons.Add(b); else heldButtons.Remove(b);
        }

        void KeyEv(int vk, bool up, int scan, bool ext)
        {
            Input.Key(vk, up, scan, ext);
            if (up) heldKeys.Remove(vk); else heldKeys.Add(vk);
        }

        void Click(int b, int hold)
        {
            Btn(b, true);
            if (hold > 0) Sleep(hold);
            Btn(b, false);
        }

        int Count(MacroStep s)
        {
            if (s.Action == 4 && s.Forever) return 1;
            if (s.Forever) return int.MaxValue;
            return Math.Max(1, s.Repeat);
        }

        void DoMouse(MacroStep s)
        {
            Position(s);
            int count = Count(s);
            for (int r = 0; r < count && !StopFlag; r++)
            {
                if (r > 0) Sleep(s.Interval);
                if (StopFlag) break;
                switch (s.Action)
                {
                    case 0: Click(s.Button, s.HoldMs); break;
                    case 1: Click(s.Button, s.HoldMs); Thread.Sleep(30); Click(s.Button, s.HoldMs); break;
                    case 2: Btn(s.Button, true); break;
                    case 3: Btn(s.Button, false); break;
                    case 4:
                        Btn(s.Button, true);
                        if (s.Forever) WaitForStop(); else Sleep(s.HoldMs);
                        Btn(s.Button, false);
                        break;
                }
            }
        }

        void DoWheel(MacroStep s)
        {
            Position(s);
            int count = s.Forever ? int.MaxValue : Math.Max(1, s.Repeat);
            for (int r = 0; r < count && !StopFlag; r++)
            {
                if (r > 0) Sleep(s.Interval);
                Input.Wheel(s.Wheel, s.Horizontal);
            }
        }

        static readonly int[] ModVks = { 0x11, 0x10, 0x12, 0x5B };

        void Mods(int mods, bool down)
        {
            if (down)
            {
                for (int k = 0; k < 4; k++) if ((mods & (1 << k)) != 0) KeyEv(ModVks[k], false, 0, ModVks[k] == 0x5B);
            }
            else
            {
                for (int k = 3; k >= 0; k--) if ((mods & (1 << k)) != 0) KeyEv(ModVks[k], true, 0, ModVks[k] == 0x5B);
            }
        }

        void HoldKey(MacroStep s, bool ext)
        {
            var t = Stopwatch.StartNew();
            long nextRep = 500;
            while (!StopFlag && (s.Forever || t.ElapsedMilliseconds < s.HoldMs))
            {
                Thread.Sleep(5);
                if (s.AutoRepeat && t.ElapsedMilliseconds >= nextRep)
                {
                    Input.Key(s.Vk, false, s.Scan, ext);
                    nextRep += 33;
                }
            }
        }

        void PressKey(MacroStep s, bool ext)
        {
            Mods(s.Mods, true);
            KeyEv(s.Vk, false, s.Scan, ext);
            Sleep(s.HoldMs > 0 ? s.HoldMs : 20);
            KeyEv(s.Vk, true, s.Scan, ext);
            Mods(s.Mods, false);
        }

        void DoKey(MacroStep s)
        {
            if (s.Vk <= 0) return;
            bool ext = s.Ext || Input.IsExtended(s.Vk);
            int count = Count(s);
            for (int r = 0; r < count && !StopFlag; r++)
            {
                if (r > 0) Sleep(s.Interval);
                if (StopFlag) break;
                switch (s.Action)
                {
                    case 0: PressKey(s, ext); break;
                    case 1: PressKey(s, ext); Thread.Sleep(30); PressKey(s, ext); break;
                    case 2: Mods(s.Mods, true); KeyEv(s.Vk, false, s.Scan, ext); break;
                    case 3: KeyEv(s.Vk, true, s.Scan, ext); Mods(s.Mods, false); break;
                    case 4:
                        Mods(s.Mods, true);
                        KeyEv(s.Vk, false, s.Scan, ext);
                        HoldKey(s, ext);
                        KeyEv(s.Vk, true, s.Scan, ext);
                        Mods(s.Mods, false);
                        break;
                }
            }
        }

        void ReleaseAll()
        {
            try
            {
                foreach (int vk in new List<int>(heldKeys)) Input.Key(vk, true);
                foreach (int b in new List<int>(heldButtons)) Input.Button(b, false);
            }
            catch { }
            heldKeys.Clear();
            heldButtons.Clear();
        }
    }
}
