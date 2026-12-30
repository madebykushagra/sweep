// Made by Kushagra
// Windows: main list, rule editor, file preview, history; and the short background run.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Sweep
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(14, 14, 16);
        public static readonly Color Card = Color.FromArgb(30, 30, 34);
        public static readonly Color Text = Color.FromArgb(242, 242, 242);
        public static readonly Color Dim = Color.FromArgb(150, 150, 158);
        public static readonly string[] Names = { "White", "Amber", "Blue", "Violet", "Green" };
        static readonly Color[] Accents = { Color.FromArgb(242, 242, 242), Color.FromArgb(255, 176, 56),
            Color.FromArgb(70, 150, 255), Color.FromArgb(160, 135, 255), Color.FromArgb(120, 210, 110) };
        public static Color Accent = Accents[0];
        public static void Pick(int i) { Accent = Accents[Math.Max(0, Math.Min(4, i))]; }
    }

    static class Bars
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);

        // Takes the scrollbars off just before Windows measures the control (WM_NCCALCSIZE).
        public static void Hide(Control c, ref Message m)
        {
            if (m.Msg != 0x83) return;
            int style = GetWindowLong(c.Handle, -16);
            if ((style & 0x300000) != 0) SetWindowLong(c.Handle, -16, style & ~0x300000);
        }
    }

    class QuietList : ListView
    {
        protected override void WndProc(ref Message m) { Bars.Hide(this, ref m); base.WndProc(ref m); }
    }

    class QuietTable : TableLayoutPanel
    {
        protected override void WndProc(ref Message m) { Bars.Hide(this, ref m); base.WndProc(ref m); }
    }

    class QuietFlow : FlowLayoutPanel
    {
        protected override void WndProc(ref Message m) { Bars.Hide(this, ref m); base.WndProc(ref m); }
    }

    public class DarkForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        public DarkForm(string title, int w, int h)
        {
            Text = title + " - Made by Kushagra";
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            float s;
            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min((int)(w * s), wa.Width - 40), Math.Min((int)(h * s), wa.Height - 60));
            MinimumSize = new Size((int)(420 * s), (int)(320 * s));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (ArgumentException) { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); }
            catch (DllNotFoundException) { }
        }

        public static Button Btn(string text, bool main, EventHandler click)
        {
            Button b = new Button();
            b.Text = text; b.AutoSize = true; b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = main ? Theme.Accent : Theme.Card;
            b.ForeColor = main ? Color.Black : Theme.Text;
            b.Padding = new Padding(8, 3, 8, 3);
            b.Margin = new Padding(4);
            b.Click += click;
            return b;
        }

        public static Label Lbl(string text, bool dim)
        {
            Label l = new Label();
            l.Text = text; l.AutoSize = true; l.ForeColor = dim ? Theme.Dim : Theme.Text;
            l.Margin = new Padding(4, 8, 4, 4);
            return l;
        }

        protected static FlowLayoutPanel Bar(DockStyle dock, params Control[] items)
        {
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.Dock = dock; p.AutoSize = true; p.Padding = new Padding(8);
            p.Controls.AddRange(items);
            return p;
        }

        protected static ListView List(params string[] columns)
        {
            ListView v = new QuietList();
            v.Dock = DockStyle.Fill; v.View = View.Details; v.FullRowSelect = true; v.HideSelection = false;
            v.BackColor = Theme.Card; v.ForeColor = Theme.Text; v.BorderStyle = BorderStyle.None;
            foreach (string c in columns) v.Columns.Add(c, 100);
            v.OwnerDraw = true;
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(v, true, null);
            v.DrawColumnHeader += delegate(object o, DrawListViewColumnHeaderEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Theme.Back)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, v.Font, e.Bounds, Theme.Dim,
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            v.DrawItem += delegate(object o, DrawListViewItemEventArgs e) { if (v.CheckBoxes) e.DrawDefault = true; };
            v.DrawSubItem += delegate(object o, DrawListViewSubItemEventArgs e)
            {
                if (v.CheckBoxes) { e.DrawDefault = true; return; }
                Rectangle r = e.Bounds;
                if (e.ColumnIndex == 0) r.Width = v.Columns[0].Width;   // Windows reports the whole row here
                // Own selection colour, so the chosen row stays readable when a button has the focus.
                using (SolidBrush b = new SolidBrush(e.Item.Selected ? Color.FromArgb(58, 58, 66) : Theme.Card)) e.Graphics.FillRectangle(b, r);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, v.Font, r, Theme.Text,
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.PathEllipsis);
            };
            return v;
        }

        // Shares the list width between columns, so resizing the window resizes them.
        protected static void Stretch(ListView v, params int[] share)
        {
            bool fitting = false;
            EventHandler fit = delegate
            {
                if (fitting || !v.IsHandleCreated) return;
                fitting = true;
                // No scrollbar is shown, so the columns take the full width.
                int room = v.Width;
                int total = 0;
                foreach (int s in share) total += s;
                for (int i = 0; i < share.Length; i++) v.Columns[i].Width = Math.Max(20, room * share[i] / total);
                fitting = false;
            };
            v.SizeChanged += fit; v.HandleCreated += fit;
        }
    }

    // One page inside the window: a body and the buttons under it.
    class Page
    {
        public Control Body;
        public Control[] Actions;
        public Page(Control body, params Control[] actions) { Body = body; Actions = actions; }
    }

    // The file list a rule would move.
    class Preview
    {
        public readonly Panel Body = new Panel();
        readonly ListView list;
        readonly List<FileInfo> files;

        public Preview(Rule r, List<FileInfo> found, string heading, bool canUntick)
        {
            files = found;
            list = MainForm.MakeList("File", "Last changed", "Size");
            list.CheckBoxes = canUntick;
            list.BeginUpdate();
            foreach (FileInfo f in found)
            {
                ListViewItem it = new ListViewItem(new string[] {
                    f.FullName.Substring(r.Folder.TrimEnd('\\', '/').Length + 1), f.LastWriteTime.ToString("dd MMM yyyy"),
                    Math.Max(1, f.Length / 1024) + " KB" });
                it.Checked = canUntick;
                list.Items.Add(it);
            }
            list.EndUpdate();
            MainForm.Share(list, 6, 2, 1);
            Label head = DarkForm.Lbl(heading + (canUntick ? "\nUntick a file to keep it for good." : "") + "\n" + r.Folder, false);
            head.Dock = DockStyle.Top; head.AutoSize = false; head.Height = head.Font.Height * 3 + 16;
            Body.Controls.Add(list);
            Body.Controls.Add(head);
        }

        // Ticked files are returned; unticked ones are remembered on the rule.
        public List<FileInfo> Chosen(Rule r)
        {
            List<FileInfo> go = new List<FileInfo>();
            for (int i = 0; i < files.Count; i++)
                if (list.Items[i].Checked) go.Add(files[i]);
                else r.KeptFiles.Add(files[i].FullName);
            return go;
        }
    }

    // The rule form.
    class Editor
    {
        public readonly TableLayoutPanel Body = new QuietTable();
        readonly Rule original;
        readonly TextBox folder, types, keep;
        readonly NumericUpDown age, hour;
        readonly ComboBox unit, every, day, mode, ask, from;
        readonly CheckBox sub, notify;

        static TextBox Box(string text)
        {
            TextBox t = new TextBox();
            t.Text = text; t.BackColor = Theme.Card; t.ForeColor = Theme.Text; t.BorderStyle = BorderStyle.FixedSingle;
            t.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            return t;
        }

        static NumericUpDown Num(int value, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min; n.Maximum = max; n.Value = Math.Max(min, Math.Min(max, value));
            n.BackColor = Theme.Card; n.ForeColor = Theme.Text; n.Width = 90;
            return n;
        }

        static CheckBox Check(string text, bool on)
        {
            CheckBox c = new CheckBox();
            c.Text = text; c.Checked = on; c.AutoSize = true;
            return c;
        }

        void Row(string name, params Control[] items)
        {
            int row = Body.RowCount++;
            Body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Body.Controls.Add(DarkForm.Lbl(name, false), 0, row);
            if (items.Length == 1) { Body.Controls.Add(items[0], 1, row); return; }
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.AutoSize = true; p.Margin = new Padding(0); p.WrapContents = true;
            p.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.AddRange(items);
            Body.Controls.Add(p, 1, row);
        }

        public Editor(Rule r)
        {
            original = r;
            Body.AutoScroll = true; Body.ColumnCount = 2; Body.Padding = new Padding(14);
            Body.RowCount = 0;
            Body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            folder = Box(r.Folder);
            Button browse = DarkForm.Btn("Choose folder...", false, delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.SelectedPath = folder.Text; d.ShowNewFolderButton = false;
                    if (d.ShowDialog() == DialogResult.OK) folder.Text = d.SelectedPath;
                }
            });
            age = Num(r.Age, 1, 999);
            unit = MainForm.Combo(r.Unit, "hours", "days", "weeks");
            from = MainForm.Combo(r.AgeFrom, "The file's own date", "When it arrived here");
            from.Width = 220;
            every = MainForm.Combo(r.Every, "Every hour", "Every day", "Every week", "When I log in");
            day = MainForm.Combo(r.Day, Enum.GetNames(typeof(DayOfWeek)));
            hour = Num(r.Hour, 0, 23);
            mode = MainForm.Combo(r.TypeMode, "All files", "Only these types", "All except these");
            types = Box(r.Types);
            keep = Box(r.KeepNames);
            sub = Check("Clean inside subfolders too", r.Subfolders);
            ask = MainForm.Combo(r.Ask, "First week only", "Every time", "Never (silent)");
            notify = Check("Tell me after it cleans", r.Notify);

            Label atHour = DarkForm.Lbl("", true);
            EventHandler show = delegate
            {
                day.Visible = every.SelectedIndex == 2;
                hour.Visible = atHour.Visible = every.SelectedIndex == 1 || every.SelectedIndex == 2;
                atHour.Text = "at hour " + DateTime.Today.AddHours((int)hour.Value).ToString("h tt");
                types.Enabled = mode.SelectedIndex != 0;
            };
            every.SelectedIndexChanged += show; mode.SelectedIndexChanged += show; hour.ValueChanged += show;

            Row("Folder", folder);
            Row("", browse);
            Row("Older than", age, unit);
            Row("Age counts from", from);
            Row("", DarkForm.Lbl("Own date: when it was made or last edited. Arrived: copying or moving resets it.", true));
            Row("Run", every, day, atHour, hour);
            Row("Which files", mode);
            Row("Types (png, jpg)", types);
            Row("Never touch", keep);
            Row("", DarkForm.Lbl("Names, separated by commas. * works: keep*, *.pdf", true));
            Row("", sub);
            Row("Ask before cleaning", ask);
            Row("", notify);
            show(null, null);
        }

        // Returns the edited rule, or null with the reason.
        public Rule Read(out string why)
        {
            why = Safety.Check(folder.Text.Trim());
            if (why == null && mode.SelectedIndex != 0 && types.Text.Trim().Length == 0) why = "Type at least one file type.";
            if (why != null) return null;
            Rule n = new Rule();
            n.Id = original.Id; n.KeptFiles = original.KeptFiles;
            n.Folder = Path.GetFullPath(folder.Text.Trim());
            n.Age = (int)age.Value; n.Unit = unit.SelectedIndex; n.AgeFrom = from.SelectedIndex;
            n.Every = every.SelectedIndex; n.Day = day.SelectedIndex; n.Hour = (int)hour.Value;
            n.TypeMode = mode.SelectedIndex; n.Types = types.Text; n.KeepNames = keep.Text;
            n.Subfolders = sub.Checked; n.Ask = ask.SelectedIndex; n.Notify = notify.Checked;
            return n;
        }
    }

    // The only window: tabs on top, the current view in the middle, its buttons below.
    public class MainForm : DarkForm
    {
        Config cfg = Config.Load();
        readonly Panel body = new Panel();
        readonly FlowLayoutPanel tabs, actions;
        readonly Label status;
        ListView list;
        Page current;
        Action stopWork;

        // Set only when the scheduled run opens the window to ask about one rule.
        readonly bool asking;
        public bool Accepted;
        public List<FileInfo> AcceptedFiles = new List<FileInfo>();

        public static ComboBox Combo(int selected, params string[] items)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList; c.FlatStyle = FlatStyle.Flat;
            c.BackColor = Theme.Card; c.ForeColor = Theme.Text;
            c.Items.AddRange(items); c.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, selected));
            c.Width = 170;
            return c;
        }
        public static ListView MakeList(params string[] columns) { return List(columns); }
        public static void Share(ListView v, params int[] share) { Stretch(v, share); }

        MainForm(bool ask) : base("Sweep", 820, 600)
        {
            asking = ask;
            body.Dock = DockStyle.Fill;
            tabs = Bar(DockStyle.Top);
            actions = Bar(DockStyle.Bottom);
            status = Lbl("", true);
            status.Dock = DockStyle.Bottom; status.AutoSize = false; status.Height = status.Font.Height * 2 + 8;
            status.Padding = new Padding(8, 0, 8, 0);
            Controls.Add(body);
            Controls.Add(tabs);
            Controls.Add(status);
            Controls.Add(actions);

            if (cfg.X >= 0)
            {
                Rectangle b = new Rectangle(cfg.X, cfg.Y, cfg.W, cfg.H);
                if (Screen.FromRectangle(b).WorkingArea.IntersectsWith(b)) { StartPosition = FormStartPosition.Manual; Bounds = b; }
            }
        }

        public MainForm() : this(false) { Folders(); }

        // The first-week question, in the same window layout.
        public MainForm(Rule r, List<FileInfo> old) : this(true)
        {
            tabs.Visible = false;
            TopMost = true;
            Preview p = new Preview(r, old, old.Count + " old file(s) found. Move them to the Recycle Bin?", true);
            Present(new Page(p.Body,
                Btn("Move to Recycle Bin", true, delegate { AcceptedFiles = p.Chosen(r); Accepted = true; Close(); }),
                Btn("Not now", false, delegate { Close(); })));
        }

        void Say(string text) { status.ForeColor = Theme.Text; status.Text = text; }

        void Present(Page v)
        {
            current = v;
            SuspendLayout();
            body.Controls.Clear();
            v.Body.Dock = DockStyle.Fill;
            body.Controls.Add(v.Body);
            actions.Controls.Clear();
            actions.Controls.AddRange(v.Actions);
            ResumeLayout(true);
        }

        void Tabs(int selected)
        {
            tabs.Controls.Clear();
            string[] names = { "Folders", "History", "Settings" };
            Action[] go = { Folders, History, Options };
            for (int i = 0; i < 3; i++)
            {
                Action open = go[i];
                tabs.Controls.Add(Btn(names[i], i == selected, delegate { Say(""); open(); }));
            }
        }

        // Always reload first, so a background run's changes are not overwritten.
        void Change(Action<Config> edit)
        {
            cfg = Config.Load();
            edit(cfg);
            cfg.Save();
        }

        Rule Selected()
        {
            if (list.Items.Count == 0) { Say("No folder is added yet. Click Add folder."); return null; }
            if (list.SelectedItems.Count == 0 && list.Items.Count > 1) { Say("Click a folder in the list first."); return null; }
            string id = (string)(list.SelectedItems.Count > 0 ? list.SelectedItems[0] : list.Items[0]).Tag;
            cfg = Config.Load();
            return cfg.Rules.Find(delegate(Rule r) { return r.Id == id; });
        }

        void Store(Rule r)
        {
            Change(delegate(Config c)
            {
                int i = c.Rules.FindIndex(delegate(Rule x) { return x.Id == r.Id; });
                if (i < 0) c.Rules.Add(r); else c.Rules[i] = r;
            });
            Sync();
        }

        void Sync()
        {
            string error = Scheduler.Sync(cfg);
            if (error != null) Say("Windows could not set up the schedule: " + error.Trim());
        }

        void Folders()
        {
            Tabs(0);
            cfg = Config.Load();
            list = List("Folder", "Older than", "Runs", "Asks", "State");
            list.MultiSelect = false;
            string[] units = { "hour(s)", "day(s)", "week(s)" }, runs = { "hourly", "daily", "weekly", "at login" };
            foreach (Rule r in cfg.Rules)
            {
                string state = !r.Enabled ? "Off" : Safety.Check(r.Folder) != null ? "Folder problem" : "On";
                ListViewItem it = new ListViewItem(new string[] { r.Folder, r.Age + " " + units[r.Unit], runs[r.Every],
                    r.MustAsk(DateTime.Now) ? "yes" : "no", state });
                it.Tag = r.Id;
                list.Items.Add(it);
            }
            if (list.Items.Count > 0) list.Items[0].Selected = true;
            Stretch(list, 8, 3, 3, 2, 2);
            list.DoubleClick += delegate { Edit(); };

            Button remove = null;
            string armed = null;
            remove = Btn("Remove", false, delegate
            {
                Rule r = Selected();
                if (r == null) return;
                if (armed != r.Id)
                {
                    armed = r.Id; remove.Text = "Click again to remove";
                    Say("This removes the rule only. Your files are not touched.");
                    return;
                }
                Change(delegate(Config c) { c.Rules.RemoveAll(delegate(Rule x) { return x.Id == r.Id; }); });
                Say("Rule removed.");
                Sync();
                Folders();
            });
            list.SelectedIndexChanged += delegate { armed = null; remove.Text = "Remove"; };

            Present(new Page(list,
                Btn("Add folder", true, delegate { Add(); }),
                Btn("Edit", false, delegate { Edit(); }),
                Btn("Clean now", false, delegate { Now(); }),
                Btn("On / Off", false, delegate
                {
                    Rule r = Selected();
                    if (r == null) return;
                    r.Enabled = !r.Enabled;
                    Say(r.Enabled ? "Rule is on." : "Rule is off.");
                    Store(r);
                    Folders();
                }),
                remove));
            if (cfg.Rules.Count == 0 && status.Text.Length == 0) Say("Add a folder to start. Old files go to the Recycle Bin.");
        }

        void Add()
        {
            Rule r = new Rule();
            string shots = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
            if (Directory.Exists(shots)) r.Folder = shots;
            ShowEditor(r);
        }

        void Edit()
        {
            Rule r = Selected();
            if (r != null) ShowEditor(r);
        }

        void ShowEditor(Rule r)
        {
            Say("");
            Editor editor = new Editor(r);
            Page form = null;
            form = new Page(editor.Body,
                Btn("Preview", true, delegate
                {
                    string why;
                    Rule n = editor.Read(out why);
                    if (n == null) { Say(why); return; }
                    Say("");
                    Scan(n, delegate(List<FileInfo> old)
                    {
                        string head = old.Count == 0 ? Nothing(n) : old.Count + " file(s) are old enough to be cleaned at the next run.";
                        Present(new Page(new Preview(n, old, head, false).Body,
                            Btn("Turn on rule", true, delegate
                            {
                                n.Enabled = true;
                                Say("Rule is on. Nothing was moved yet.");
                                Store(n);
                                Folders();
                            }),
                            Btn("Back", false, delegate { Present(form); })));
                    });
                }),
                Btn("Back", false, delegate { Say(""); Folders(); }));
            Present(form);
        }

        void Now()
        {
            Rule r = Selected();
            if (r == null) return;
            string why = Safety.Check(r.Folder);
            if (why != null) { Say(why); return; }
            Say("");
            Scan(r, delegate(List<FileInfo> old)
            {
                if (old.Count == 0) { Say(Nothing(r)); Folders(); return; }
                Preview p = new Preview(r, old, old.Count + " file(s) will move to the Recycle Bin.", true);
                Present(new Page(p.Body,
                    Btn("Move to Recycle Bin", true, delegate
                    {
                        List<FileInfo> go = p.Chosen(r);
                        int n = 0;
                        Busy(delegate { n = Bin.Move(r, go); },
                             delegate { return "Moving file " + Bin.Done + " of " + go.Count + "..."; },
                             delegate { Bin.Stop = true; },
                             delegate
                             {
                                 r.Approved = true; r.LastRun = DateTime.Now;
                                 Say(n + " of " + go.Count + " file(s) moved to the Recycle Bin." + (n < go.Count ? " See History." : ""));
                                 Store(r);
                                 Folders();
                             });
                    }),
                    Btn("Back", false, delegate { Say(""); Folders(); })));
            });
        }

        // Says why the list is empty, instead of only that it is.
        static string Nothing(Rule r)
        {
            if (Scanner.Oldest == DateTime.MaxValue) return "No files in this folder match the rule.";
            TimeSpan t = DateTime.Now - Scanner.Oldest;
            string oldest = t.TotalDays >= 1 ? (int)t.TotalDays + " day(s)" : (int)t.TotalHours + " hour(s)";
            string[] units = { "hour(s)", "day(s)", "week(s)" };
            return "Nothing is older than " + r.Age + " " + units[r.Unit] + ". The oldest matching file is " + oldest + " old.";
        }

        void Scan(Rule r, Action<List<FileInfo>> then)
        {
            Page back = current;
            List<FileInfo> found = null;
            Stopwatch clock = Stopwatch.StartNew();
            Busy(delegate { found = Scanner.Old(r, DateTime.Now); },
                 delegate { return "Looking at files... " + Scanner.Seen; },
                 delegate { Scanner.Stop = true; },
                 delegate
                 {
                     if (Scanner.Stop) { Say("Cancelled."); Present(back); return; }
                     Config.Log("Checked " + Scanner.Seen + " file(s) in " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s: " + r.Folder);
                     Say("");
                     then(found);
                 });
        }

        // Slow work runs off the window's thread; progress shows in the line at the bottom.
        void Busy(ThreadStart job, Func<string> progress, Action cancel, Action done)
        {
            Exception failed = null;
            Thread worker = new Thread(delegate() { try { job(); } catch (Exception e) { failed = e; } });
            worker.SetApartmentState(ApartmentState.STA);   // the Recycle Bin needs this
            worker.IsBackground = true;

            tabs.Enabled = false;
            body.Visible = false;
            actions.Controls.Clear();
            actions.Controls.Add(Btn("Cancel", false, delegate { cancel(); }));
            stopWork = delegate { cancel(); worker.Join(10000); };
            Say("Please wait...");

            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 100;
            t.Tick += delegate
            {
                if (worker.IsAlive) { Say(progress()); return; }
                t.Dispose();
                stopWork = null;
                tabs.Enabled = true;
                body.Visible = true;
                if (failed != null) { Say("Something went wrong: " + failed.Message); Folders(); }
                else done();
            };
            worker.Start();
            t.Start();
        }

        void History()
        {
            Tabs(1);
            ListView v = List("What happened");
            string[] lines = { "Nothing has been moved yet." };
            try { lines = File.ReadAllLines(Config.HistoryPath); Array.Reverse(lines); }
            catch (IOException) { }
            v.BeginUpdate();
            for (int i = 0; i < Math.Min(2000, lines.Length); i++) v.Items.Add(lines[i]);
            v.EndUpdate();
            v.ShowItemToolTips = true;
            foreach (ListViewItem it in v.Items) it.ToolTipText = it.Text;
            Stretch(v, 1);
            Present(new Page(v));
        }

        void Options()
        {
            Tabs(2);
            cfg = Config.Load();
            FlowLayoutPanel p = new QuietFlow();
            p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoScroll = true; p.Padding = new Padding(14);
            ComboBox accent = Combo(cfg.Accent, Theme.Names);
            accent.SelectedIndexChanged += delegate
            {
                int i = accent.SelectedIndex;
                Change(delegate(Config c) { c.Accent = i; });
                Theme.Pick(i);
                BeginInvoke(new Action(Options));
            };
            p.Controls.Add(Lbl("Accent colour", false));
            p.Controls.Add(accent);
            p.Controls.Add(Lbl("Sweep does not stay running. Windows starts it when a rule is due.", true));
            p.Controls.Add(Lbl("Age, schedule and file types are set separately for each folder.", true));
            Present(new Page(p));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (stopWork != null) stopWork();
            if (!asking)
            {
                Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                Change(delegate(Config c) { c.X = b.X; c.Y = b.Y; c.W = b.Width; c.H = b.Height; });
            }
            base.OnFormClosing(e);
        }
    }

    // Windows Task Scheduler starts Sweep, so nothing stays in memory between runs.
    public static class Scheduler
    {
        public static string TaskXml(string exe, string user, bool login)
        {
            string trigger = login
                ? "<LogonTrigger><UserId>" + SecurityElement.Escape(user) + "</UserId><Delay>PT1M</Delay></LogonTrigger>"
                : "<TimeTrigger><StartBoundary>2026-01-01T00:00:00</StartBoundary><Repetition><Interval>PT1H</Interval></Repetition></TimeTrigger>";
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<Triggers>" + trigger + "</Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<StartWhenAvailable>true</StartWhenAvailable><ExecutionTimeLimit>P1D</ExecutionTimeLimit></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command>" +
                "<Arguments>" + (login ? "/login" : "/run") + "</Arguments></Exec></Actions></Task>";
        }

        public static string Sync(Config cfg)
        {
            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            string a = Set("Sweep " + Environment.UserName, false, cfg.Rules.Exists(delegate(Rule r) { return r.Enabled && r.Every != 3; }), user);
            string b = Set("Sweep at login " + Environment.UserName, true, cfg.Rules.Exists(delegate(Rule r) { return r.Enabled && r.Every == 3; }), user);
            return a ?? b;
        }

        static string Set(string name, bool login, bool wanted, string user)
        {
            if (!wanted) { Run("/Delete /TN \"" + name + "\" /F"); return null; }
            string xml = Path.Combine(Config.Dir, "task.xml");
            Directory.CreateDirectory(Config.Dir);
            File.WriteAllText(xml, TaskXml(Application.ExecutablePath, user, login), Encoding.Unicode);
            string error = Run("/Create /TN \"" + name + "\" /XML \"" + xml + "\" /F");
            File.Delete(xml);
            return error;
        }

        static string Run(string args)
        {
            try
            {
                ProcessStartInfo p = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args);
                p.CreateNoWindow = true; p.UseShellExecute = false; p.RedirectStandardError = true;
                using (Process x = Process.Start(p))
                {
                    string err = x.StandardError.ReadToEnd();
                    x.WaitForExit();
                    return x.ExitCode == 0 ? null : err;
                }
            }
            catch (System.ComponentModel.Win32Exception e) { return e.Message; }
        }
    }

    public static class Background
    {
        public static void Run(bool login)
        {
            Config start = Config.Load();
            Theme.Pick(start.Accent);
            int tell = 0;
            foreach (Rule due in start.Rules)
            {
                if (!due.Due(DateTime.Now, login)) continue;
                Rule r = due;
                string why = Safety.Check(r.Folder);
                if (why != null) { Config.Log("Skipped " + r.Folder + ": " + why); continue; }
                List<FileInfo> old = Scanner.Old(r, DateTime.Now);
                bool approved = false;
                List<string> kept = new List<string>();
                int keptBefore = r.KeptFiles.Count;
                if (old.Count > 0 && r.MustAsk(DateTime.Now))
                {
                    // If Sweep is already open, don't stack a second window on it; ask next time.
                    if (WindowOpen()) continue;
                    using (MainForm f = new MainForm(r, old))
                    {
                        Application.Run(f);
                        if (f.Accepted && Unchanged(r))
                        {
                            old = f.AcceptedFiles;
                            kept = r.KeptFiles.GetRange(keptBefore, r.KeptFiles.Count - keptBefore);
                            approved = true;
                        }
                        else old = new List<FileInfo>();
                    }
                }
                if (!Unchanged(r)) continue;   // edited or switched off while we were asking
                int moved = Bin.Move(r, old);
                if (r.Notify) tell += moved;

                Config now = Config.Load();
                Rule saved = now.Rules.Find(delegate(Rule x) { return x.Id == r.Id; });
                if (saved == null) continue;
                saved.LastRun = DateTime.Now;
                if (approved) saved.Approved = true;
                saved.KeptFiles.AddRange(kept);
                now.Save();
            }
            if (tell > 0)
                using (NotifyIcon n = new NotifyIcon())
                {
                    n.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    n.Visible = true;
                    n.ShowBalloonTip(5000, "Sweep", tell + " old file(s) moved to the Recycle Bin.", ToolTipIcon.Info);
                    DateTime until = DateTime.Now.AddSeconds(7);
                    while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(50); }
                    n.Visible = false;
                }
        }

        static bool WindowOpen()
        {
            bool free;
            using (Mutex m = new Mutex(true, "Sweep_Window", out free)) return !free;
        }

        static bool Unchanged(Rule r)
        {
            Rule x = Config.Load().Rules.Find(delegate(Rule y) { return y.Id == r.Id; });
            return x != null && x.Enabled && x.Folder == r.Folder && x.Age == r.Age && x.Unit == r.Unit && x.AgeFrom == r.AgeFrom
                && x.TypeMode == r.TypeMode && x.Types == r.Types && x.KeepNames == r.KeepNames && x.Subfolders == r.Subfolders;
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool run = args.Length > 0 && (args[0] == "/run" || args[0] == "/login");
            bool first;
            using (Mutex m = new Mutex(true, run ? "Sweep_Run" : "Sweep_Window", out first))
            {
                if (!first) return;
                if (run) { Background.Run(args[0] == "/login"); return; }
                Config c = Config.Load();
                Theme.Pick(c.Accent);
                Scheduler.Sync(c);   // keeps the schedule right if the folder was moved
                Application.Run(new MainForm());
            }
        }
    }
}
