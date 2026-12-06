// MacroForge - every keyboard shortcut in one place: customizable, shown in the Hotkeys panel and in the menus.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MacroForge
{
    class ShortcutDef
    {
        public string Id, Name, Group;
        public Keys Default;
        public bool Global;      // works in every program (record / play / stop)
        public bool TextSafe;    // also works while typing in a box (file commands)
        public Action Run;
    }

    partial class MainForm
    {
        List<ShortcutDef> shortcuts;
        readonly Dictionary<string, List<ToolStripMenuItem>> shortcutMenus = new Dictionary<string, List<ToolStripMenuItem>>();
        ToolStripMenuItem miHotkeyPanel;
        ToolStripButton hotkeysBtn, undoBtn, redoBtn, darkBtn, compactBtn;
        ToolStripMenuItem miDark;
        Panel hotkeyPanel;
        Splitter hotkeySplitter;
        ListView hkList;

        ShortcutDef Def(string id, string name, string group, Keys def, bool global, bool textSafe, Action run)
        {
            return new ShortcutDef { Id = id, Name = name, Group = group, Default = def, Global = global, TextSafe = textSafe, Run = run };
        }

        void InitShortcuts()
        {
            shortcuts = new List<ShortcutDef>
            {
                Def("record", "Start / Stop Recording", "Recording & Playback", Keys.F8, true, true, delegate { ToggleRecord(); }),
                Def("play", "Play / Stop Playback", "Recording & Playback", Keys.F9, true, true, delegate { PlayHotkey(); }),
                Def("stop", "Stop Everything", "Recording & Playback", Keys.F10, true, true, delegate { StopAll(); }),

                Def("new", "New Macro", "File", Keys.Control | Keys.N, false, true, delegate { NewMacro(); }),
                Def("open", "Open...", "File", Keys.Control | Keys.O, false, true, delegate { OpenMacro(); }),
                Def("save", "Save", "File", Keys.Control | Keys.S, false, true, delegate { Save(false); }),
                Def("saveas", "Save As...", "File", Keys.Control | Keys.Shift | Keys.S, false, true, delegate { Save(true); }),
                Def("export", "Export as Program (.exe)", "File", Keys.Control | Keys.E, false, true, delegate { CompileExe(); }),

                Def("undo", "Undo", "Editing Steps", Keys.Control | Keys.Z, false, false, delegate { Undo(); }),
                Def("redo", "Redo", "Editing Steps", Keys.Control | Keys.Y, false, false, delegate { Redo(); }),
                Def("cut", "Cut", "Editing Steps", Keys.Control | Keys.X, false, false, delegate { Copy(); DeleteSelected(); }),
                Def("copy", "Copy", "Editing Steps", Keys.Control | Keys.C, false, false, delegate { Copy(); }),
                Def("paste", "Paste", "Editing Steps", Keys.Control | Keys.V, false, false, delegate { Paste(); }),
                Def("duplicate", "Duplicate", "Editing Steps", Keys.Control | Keys.D, false, false, delegate { Copy(); Paste(); }),
                Def("delete", "Delete", "Editing Steps", Keys.Delete, false, false, delegate { DeleteSelected(); }),
                Def("selectall", "Select All", "Editing Steps", Keys.Control | Keys.A, false, false, delegate { SelectAll(); }),
                Def("edit", "Edit Step", "Editing Steps", Keys.Enter, false, false, delegate { EditSelected(); }),
                Def("enable", "Enable / Disable Step", "Editing Steps", Keys.Space, false, false, delegate { ToggleEnabled(); }),
                Def("moveup", "Move Step Up", "Editing Steps", Keys.Control | Keys.Up, false, false, delegate { MoveSel(-1); }),
                Def("movedown", "Move Step Down", "Editing Steps", Keys.Control | Keys.Down, false, false, delegate { MoveSel(1); }),

                Def("tracker", "Mouse Tracker", "Tools & Help", Keys.Control | Keys.T, false, true, delegate { ShowTracker(); }),
                Def("compact", "Compact Mode (Play Only)", "Tools & Help", Keys.Control | Keys.Shift | Keys.M, false, true, delegate { EnterCompact(); }),
                Def("darkmode", "Dark Mode On / Off", "Tools & Help", Keys.Control | Keys.Shift | Keys.D, false, true, delegate { ToggleDark(); }),
                Def("guide", "User Guide", "Tools & Help", Keys.F1, false, true, delegate { HelpForm.ShowHelp(this); }),
            };
        }

        ShortcutDef FindShortcut(string id)
        {
            foreach (var d in shortcuts) if (d.Id == id) return d;
            return null;
        }

        Keys KeyFor(ShortcutDef d)
        {
            switch (d.Id)
            {
                case "record": return cfg.RecordKey;
                case "play": return cfg.PlayKey;
                case "stop": return cfg.StopKey;
            }
            return cfg.GetShortcut(d.Id, d.Default);
        }

        void SetKeyFor(ShortcutDef d, Keys k)
        {
            switch (d.Id)
            {
                case "record": cfg.RecordKey = k; break;
                case "play": cfg.PlayKey = k; break;
                case "stop": cfg.StopKey = k; break;
                default: cfg.SetShortcut(d.Id, k); break;
            }
        }

        /// <summary>Menu item that runs a shortcut action and always shows its current keys.</summary>
        ToolStripMenuItem MS(string text, string id, Image img)
        {
            var m = new ToolStripMenuItem(text);
            if (img != null) m.Image = img;
            m.Click += delegate { var d = FindShortcut(id); if (d != null) d.Run(); };
            List<ToolStripMenuItem> list;
            if (!shortcutMenus.TryGetValue(id, out list)) { list = new List<ToolStripMenuItem>(); shortcutMenus[id] = list; }
            list.Add(m);
            return m;
        }

        void PlayHotkey()
        {
            if (rec.IsRecording) StopRecord();
            else if (player != null && player.IsRunning) player.Stop();
            else PlayAll();
        }

        void ToggleDark()
        {
            cfg.DarkMode = !cfg.DarkMode;
            cfg.Save();
            Theme.Dark = cfg.DarkMode;
            if (miDark != null) miDark.Checked = cfg.DarkMode;
            if (darkBtn != null) darkBtn.Checked = cfg.DarkMode;
            Theme.ApplyAll();
            RefreshShortcutUi();
            lv.Invalidate();
            Status(cfg.DarkMode ? "Dark mode on." : "Dark mode off.");
        }

        bool TypingInField()
        {
            Control c = ActiveControl;
            while (c is ContainerControl && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
            return c is TextBoxBase || c is NumericUpDown || c is DateTimePicker || c is ComboBox || (c != null && c.Parent is NumericUpDown);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((msg.Msg == 0x100 || msg.Msg == 0x104) && shortcuts != null)
            {
                if (hkList != null && hkList.Focused && keyData == Keys.Enter) { ChangeSelectedShortcut(); return true; }
                foreach (var d in shortcuts)
                {
                    if (d.Global) continue;   // global ones come through RegisterHotKey
                    Keys k = KeyFor(d);
                    if (k == Keys.None || k != keyData) continue;
                    if (!d.TextSafe && TypingInField()) break;
                    if (!d.TextSafe && (player != null && player.IsRunning || rec.IsRecording)) break;
                    d.Run();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------------- hotkeys panel ----------------
        void BuildHotkeyPanel()
        {
            hotkeyPanel = new Panel { Dock = DockStyle.Right, Width = Ui.S(290), BackColor = Color.FromArgb(248, 249, 251), Padding = new Padding(Ui.S(8)) };
            var title = new Label
            {
                Text = "HOTKEYS",
                Dock = DockStyle.Top,
                Height = Ui.S(22),
                Font = new Font(Font.FontFamily, Font.Size - 0.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(90, 96, 108),
            };
            var note = new Label
            {
                Text = "Double-click a shortcut to change it. You can use any key, with Ctrl, Alt and / or Shift.",
                Dock = DockStyle.Top,
                Height = Ui.S(36),
                ForeColor = Color.FromArgb(95, 100, 110),
            };
            hkList = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.None,
                BorderStyle = BorderStyle.FixedSingle,
                ShowItemToolTips = true,
            };
            hkList.Columns.Add("Action", Ui.S(150));
            hkList.Columns.Add("Keys", Ui.S(105));
            hkList.DoubleClick += delegate { ChangeSelectedShortcut(); };
            hkList.Resize += delegate
            {
                int w = hkList.ClientSize.Width;
                if (w > Ui.S(120)) { hkList.Columns[1].Width = Ui.S(110); hkList.Columns[0].Width = w - Ui.S(112); }
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, Ui.S(6), 0, 0), WrapContents = false };
            var change = new Button { Text = "Change...", AutoSize = true };
            change.Click += delegate { ChangeSelectedShortcut(); };
            var reset = new Button { Text = "Reset All", AutoSize = true };
            reset.Click += delegate
            {
                if (!Confirm("Put every shortcut back to its default?")) return;
                cfg.ResetShortcuts();
                cfg.RecordKey = Keys.F8; cfg.PlayKey = Keys.F9; cfg.StopKey = Keys.F10;
                cfg.Save();
                RegisterHotkeys();
                SetMode();
                RefreshShortcutUi();
            };
            var hide = new Button { Text = "Hide", AutoSize = true };
            hide.Click += delegate { cfg.ShowHotkeys = false; cfg.Save(); UpdateHotkeyPanelVisibility(); };
            buttons.Controls.AddRange(new Control[] { change, reset, hide });

            hotkeyPanel.Controls.Add(hkList);
            hotkeyPanel.Controls.Add(buttons);
            hotkeyPanel.Controls.Add(note);
            hotkeyPanel.Controls.Add(title);
            hkList.BringToFront();

            hotkeySplitter = new Splitter { Dock = DockStyle.Right, Width = Ui.S(4), BackColor = Color.FromArgb(226, 228, 232), MinExtra = Ui.S(300), MinSize = Ui.S(200) };
            Controls.Add(hotkeySplitter);
            Controls.Add(hotkeyPanel);
            UpdateHotkeyPanelVisibility();
        }

        void UpdateHotkeyPanelVisibility()
        {
            if (hotkeyPanel == null) return;
            hotkeyPanel.Visible = cfg.ShowHotkeys;
            hotkeySplitter.Visible = cfg.ShowHotkeys;
            if (miHotkeyPanel != null) miHotkeyPanel.Checked = cfg.ShowHotkeys;
            if (hotkeysBtn != null) hotkeysBtn.Checked = cfg.ShowHotkeys;
        }

        static string KeysText(Keys k)
        {
            return (k & Keys.KeyCode) == Keys.None ? "(none)" : Hotkeys.Text(k);
        }

        /// <summary>Updates the hotkeys panel, the menus and the hints to the current keys.</summary>
        void RefreshShortcutUi()
        {
            if (shortcuts == null) return;
            foreach (var d in shortcuts)
            {
                List<ToolStripMenuItem> items;
                if (shortcutMenus.TryGetValue(d.Id, out items))
                    foreach (var m in items) m.ShortcutKeyDisplayString = (KeyFor(d) & Keys.KeyCode) == Keys.None ? "" : Hotkeys.Text(KeyFor(d));
            }
            if (undoBtn != null)
            {
                Keys u = KeyFor(FindShortcut("undo")), r = KeyFor(FindShortcut("redo"));
                undoBtn.ToolTipText = "Undo" + ((u & Keys.KeyCode) != Keys.None ? " (" + Hotkeys.Text(u) + ")" : "");
                redoBtn.ToolTipText = "Redo" + ((r & Keys.KeyCode) != Keys.None ? " (" + Hotkeys.Text(r) + ")" : "");
                Keys c = KeyFor(FindShortcut("compact"));
                if (compactBtn != null) compactBtn.ToolTipText = "Compact mode: shrink to a small window that plays the macro with hotkeys" + ((c & Keys.KeyCode) != Keys.None ? " (" + Hotkeys.Text(c) + ")" : "");
            }
            if (hkList != null)
            {
                string selected = hkList.SelectedItems.Count > 0 && hkList.SelectedItems[0].Tag != null ? ((ShortcutDef)hkList.SelectedItems[0].Tag).Id : null;
                hkList.BeginUpdate();
                hkList.Items.Clear();
                hkList.Groups.Clear();
                // Windows draws list group headings dark blue, which can't be read in dark mode,
                // so in dark mode the headings are plain rows instead.
                bool headingRows = Theme.Dark;
                hkList.ShowGroups = !headingRows;
                var groups = new Dictionary<string, ListViewGroup>();
                foreach (var d in shortcuts)
                {
                    ListViewGroup g;
                    if (!groups.TryGetValue(d.Group, out g))
                    {
                        g = new ListViewGroup(d.Group, d.Group); groups[d.Group] = g; hkList.Groups.Add(g);
                        if (headingRows)
                        {
                            var h = new ListViewItem(d.Group) { ForeColor = Color.FromArgb(125, 170, 240), Font = new Font(hkList.Font, FontStyle.Bold) };
                            hkList.Items.Add(h);
                        }
                    }
                    Keys k = KeyFor(d);
                    var it = new ListViewItem(d.Name, headingRows ? null : g) { Tag = d };
                    if (headingRows) it.Text = "   " + d.Name;
                    it.SubItems.Add(KeysText(k));
                    it.ToolTipText = d.Global ? "Works in every program" : (d.TextSafe ? "Works anywhere in Bindora" : "Works in the step list");
                    if (k != d.Default && !(d.Global && k == d.Default)) it.SubItems[1].ForeColor = Theme.Fore(25, 90, 190);
                    it.UseItemStyleForSubItems = false;
                    if ((k & Keys.KeyCode) == Keys.None) it.SubItems[1].ForeColor = Color.Gray;
                    hkList.Items.Add(it);
                    if (d.Id == selected) it.Selected = true;
                }
                hkList.EndUpdate();
            }
            if (emptyHint != null)
                emptyHint.Text = "No steps yet\n\nPress Record (" + KeysText(cfg.RecordKey) + ") to record your mouse and keyboard,\n" +
                                 "or use Insert to add steps one at a time.\n\nYou can also drop a .mfm, .mcr or .rec file here.";
        }

        void ChangeSelectedShortcut()
        {
            if (hkList == null || hkList.SelectedItems.Count == 0 || hkList.SelectedItems[0].Tag == null) return;
            var d = (ShortcutDef)hkList.SelectedItems[0].Tag;
            Keys current = KeyFor(d);
            Keys? chosen = HotkeyDialog.Ask(this, d.Name, current, d.Default, d.Global);
            if (!chosen.HasValue || chosen.Value == current) return;
            Keys k = chosen.Value;
            if ((k & Keys.KeyCode) != Keys.None)
            {
                foreach (var other in shortcuts)
                {
                    if (other == d || KeyFor(other) != k) continue;
                    var r = MessageBox.Show(this, KeysText(k) + " is already used for \"" + other.Name + "\".\n\nUse it for \"" + d.Name + "\" instead? (\"" + other.Name + "\" will have no shortcut.)",
                        "Shortcut in use", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (r != DialogResult.Yes) return;
                    SetKeyFor(other, Keys.None);
                }
            }
            SetKeyFor(d, k);
            cfg.Save();
            RegisterHotkeys();
            SetMode();
            RefreshShortcutUi();
            Status("\"" + d.Name + "\" is now " + KeysText(k) + ".");
        }
    }

    /// <summary>Small dialog: press the new key combination.</summary>
    static class HotkeyDialog
    {
        public static Keys? Ask(IWin32Window owner, string action, Keys current, Keys def, bool global)
        {
            using (var f = new Form())
            {
                f.Text = "Change Shortcut";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MinimizeBox = f.MaximizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.Font = new Font("Segoe UI", 9f);
                f.AutoSize = true;
                f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(Ui.S(14)), WrapContents = false };
                p.Controls.Add(new Label { Text = action, AutoSize = true, Font = new Font("Segoe UI", 11f, FontStyle.Bold) });
                p.Controls.Add(new Label
                {
                    Text = "Click the box, then press the new keys.\nHold any of Ctrl, Alt and Shift (up to all three) and press another key." +
                           (global ? "\nThis shortcut works in every program." : ""),
                    AutoSize = true,
                    ForeColor = Color.FromArgb(80, 86, 96),
                    Margin = new Padding(0, Ui.S(4), 0, Ui.S(8)),
                });
                var box = new HotkeyBox { Value = current, Width = Ui.S(300), Font = new Font("Segoe UI", 12f) };
                p.Controls.Add(box);
                var bp = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Ui.S(12), 0, 0) };
                var clear = new Button { Text = "No Shortcut", AutoSize = true };
                clear.Click += delegate { box.Value = Keys.None; box.Focus(); };
                var defb = new Button { Text = "Default (" + ((def & Keys.KeyCode) == Keys.None ? "none" : Hotkeys.Text(def)) + ")", AutoSize = true };
                defb.Click += delegate { box.Value = def; box.Focus(); };
                var ok = new Button { Text = "OK", AutoSize = true, DialogResult = DialogResult.OK, MinimumSize = new Size(Ui.S(80), 0) };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel, MinimumSize = new Size(Ui.S(80), 0) };
                bp.Controls.AddRange(new Control[] { clear, defb, ok, cancel });
                p.Controls.Add(bp);
                f.Controls.Add(p);
                f.Shown += delegate
                {
                    var wa = Screen.FromControl(f).WorkingArea;
                    f.Location = new Point(Math.Max(wa.Left, Math.Min(f.Left, wa.Right - f.Width)), Math.Max(wa.Top, Math.Min(f.Top, wa.Bottom - f.Height)));
                    box.Focus();
                };
                Theme.Apply(f);
                return f.ShowDialog(owner) == DialogResult.OK ? (Keys?)box.Value : null;
            }
        }
    }
}
