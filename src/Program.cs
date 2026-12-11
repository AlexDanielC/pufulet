using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

static class Program
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pufulet"), cfg = Path.Combine(home, "settings.txt");
    static float size = .78f; static Cat cat; static NotifyIcon tray; static Timer timer;

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length > 3 && args[0] == "--film") { Film(args); return; }
        if (args.Length > 2 && args[0] == "--soak") { Soak(args); return; }
        if (args.Length > 0 && args[0] == "--startup") Thread.Sleep(60000);      // let Windows settle down first
        bool first; using (var one = new Mutex(true, "Pufulet.DesktopPet", out first)) { if (first) Live(); GC.KeepAlive(one); }
    }
    static float BaseScale { get { float d = 144; try { d = Native.GetDpiForSystem(); } catch { } return d / 144f; } }

    static void Live()
    {
        cat = new Cat(false); LoadCfg(); cat.SetScale(BaseScale * size);
        var w = cat.Win = new PetWindow(cat.CW, cat.CH, false); w.Cursor = Cursors.Hand;
        Point down = Point.Empty, last = Point.Empty; bool pressed = false;
        w.MouseDown += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; down = Cursor.Position; } };
        w.MouseMove += delegate(object o, MouseEventArgs e)
        {
            var p = Cursor.Position; float d = Math.Abs(p.X - last.X) + Math.Abs(p.Y - last.Y); last = p;
            if (pressed && e.Button == MouseButtons.Left) { if (Math.Abs(p.X - down.X) + Math.Abs(p.Y - down.Y) > 8) { pressed = false; cat.PickUp(); } }
            else if (e.Button == MouseButtons.None && d < 200) cat.Stroke(d);
        };
        w.MouseUp += delegate(object o, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Native.SetForegroundWindow(w.Handle); tray.ContextMenuStrip.Show(Cursor.Position); }
            else if (e.Button == MouseButtons.Left) { if (pressed) cat.Clicked(); pressed = false; }
        };

        tray = new NotifyIcon(); tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); tray.Text = "Pufuleț"; tray.Visible = true;
        var menu = tray.ContextMenuStrip = new ContextMenuStrip(); Fill(menu);
        menu.Opening += delegate(object o, CancelEventArgs e) { Fill(menu); e.Cancel = false; };
        tray.MouseDoubleClick += delegate { cat.Hidden = false; cat.Trick("Come"); };

        cat.Start();
        var watch = Stopwatch.StartNew(); double prev = 0, top = 0;
        timer = new Timer(); timer.Interval = 15;
        timer.Tick += delegate
        {
            double now = watch.Elapsed.TotalSeconds; float dt = (float)Math.Min(.05, Math.Max(.001, now - prev)); prev = now;
            try { cat.Tick(dt); } catch (Exception ex) { Log(ex); cat.Do(cat.Nothing(), "Nothing"); }
            if (now > top) { top = now + 2; w.OnTop(); cat.Ball.View.OnTop(); cat.Fly.View.OnTop(); Birthday(); }
            int want = cat.Asleep || cat.Tucked ? 45 : 15; if (timer.Interval != want) timer.Interval = want;
        };
        timer.Start();
        Application.Run();
        tray.Visible = false;
    }

    // ---------------------------------------------------------------- she was born on 1 August 2026
    static DateTime sung;
    static void Birthday()
    {
        var d = DateTime.Today; if (d.Month != 8 || d.Day != 1 || d.Year < 2027 || sung == d || cat.Mode != Mode.Ground) return;
        sung = d; cat.Trick("Love"); cat.Say("Azi e ziua mea!", 6);
    }
    static string Age()
    {
        var d = DateTime.Today; int m = (d.Year - 2026) * 12 + d.Month - 8, y = m / 12;
        if (m < 1) return ""; if (y < 1) return m == 1 ? " • are o lună" : " • are " + m + " luni";
        return y == 1 ? " • are un an" : " • are " + y + (y < 20 ? " ani" : " de ani");
    }

    // ---------------------------------------------------------------- menu
    static void Fill(ContextMenuStrip m)
    {
        m.Items.Clear();
        var head = new ToolStripMenuItem("Pufuleț" + Age()); head.Enabled = false; m.Items.Add(head); m.Items.Add(new ToolStripSeparator());
        Item(m, "Mângâie-o", "Purr"); Item(m, "Dă-i de mâncare", "Eat"); Item(m, "Dă-i apă", "Drink");
        Item(m, "Aruncă-i ghemul", "Yarn"); Item(m, "Cheamă un fluture", "Hunt"); Item(m, "Dă-i o cutie", "Box");
        Item(m, "Vino la mine!", "Come"); Item(m, "Prinde cursorul!", "Chase"); Item(m, "De-a v-ați ascunselea", "Peek"); Item(m, "Nani", "Sleep");
        m.Items.Add(new ToolStripSeparator());
        Check(m.Items, "Mod liniștit (lucrez)", cat.Quiet, delegate { cat.Quiet = !cat.Quiet; SaveCfg(); if (cat.Quiet) cat.Trick("Sleep"); });
        Check(m.Items, "Ascunde-o", cat.Hidden, delegate { cat.Hidden = !cat.Hidden; });
        var sz = new ToolStripMenuItem("Mărime"); m.Items.Add(sz);
        Size_(sz, "Mică", .62f); Size_(sz, "Normală", .78f); Size_(sz, "Mare", 1f);
        Check(m.Items, "Pornește odată cu Windows", AutoStart, delegate { AutoStart = !AutoStart; });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("La revedere, Pufuleț", null, delegate { Application.Exit(); });
    }
    static void Item(ContextMenuStrip m, string t, string trick) { m.Items.Add(t, null, delegate { cat.Hidden = false; cat.Trick(trick); }); }
    static void Check(ToolStripItemCollection c, string t, bool on, Action a) { var i = new ToolStripMenuItem(t); i.Checked = on; i.Click += delegate { a(); }; c.Add(i); }
    static void Size_(ToolStripMenuItem m, string t, float v) { Check(m.DropDownItems, t, Math.Abs(size - v) < .01f, delegate { size = v; cat.SetScale(BaseScale * size); SaveCfg(); }); }
    static bool AutoStart
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Pufulet") != null; }
        set { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue("Pufulet", "\"" + Application.ExecutablePath + "\" --startup"); else k.DeleteValue("Pufulet", false); }
    }
    static void LoadCfg()
    {
        try { foreach (var l in File.ReadAllLines(cfg)) { var p = l.Split('='); if (p[0] == "size") size = float.Parse(p[1], CultureInfo.InvariantCulture); if (p[0] == "quiet") cat.Quiet = p[1] == "1"; } } catch { }
        if (!(size >= .5f && size <= 2)) size = .78f;
    }
    static void SaveCfg()
    {
        try { Directory.CreateDirectory(home); File.WriteAllLines(cfg, new[] { "size=" + size.ToString(CultureInfo.InvariantCulture), "quiet=" + (cat.Quiet ? "1" : "0") }); } catch { }
    }
    static int logged;
    static void Log(Exception ex) { if (logged++ > 20) return; try { Directory.CreateDirectory(home); File.AppendAllText(Path.Combine(home, "errors.txt"), DateTime.Now + " " + cat.Describe + "\r\n" + ex + "\r\n"); } catch { } }

    // ---------------------------------------------------------------- tests (nothing is shown on screen)
    // --film <folder> <trick> <seconds> : saves what she would look like, frame by frame
    static void Film(string[] a)
    {
        cat = new Cat(true); cat.SetScale(1); cat.UserIdle = delegate { return 0; }; cat.Start();
        Point ptr = new Point(cat.Area.Left + 500, cat.Area.Bottom - 300); cat.Pointer = delegate { return ptr; };
        for (int i = 0; i < 150; i++) cat.Tick(1 / 60f);
        Directory.CreateDirectory(a[1]); if (a[2] == "hold") cat.PickUp(); else cat.Trick(a[2]);
        int n = (int)(float.Parse(a[3], CultureInfo.InvariantCulture) * 60); var log = new List<string>();
        for (int i = 0; i < n; i++)
        {
            if (a[2] == "hold") { ptr.X += (int)(12 * Math.Sin(i / 9.0)); if (i == n / 2) cat.Release(); }
            cat.Tick(1 / 60f); if (i % 8 != 0) continue;
            cat.Film.Save(Path.Combine(a[1], (i / 8).ToString("000") + ".png"), ImageFormat.Png); log.Add(i / 8 + " " + cat.Describe + " x=" + (int)cat.X + " y=" + (int)cat.Y);
        }
        File.WriteAllLines(Path.Combine(a[1], "log.txt"), log);
    }
    // --soak <report file> <simulated minutes> : lives fast-forward with random pokes, reports anything odd
    static void Soak(string[] a)
    {
        cat = new Cat(true); cat.SetScale(.5f); cat.Start(); var rnd = new Random(7); Point ptr = new Point(800, 500); double idle = 0; cat.Pointer = delegate { return ptr; }; cat.UserIdle = delegate { return idle; };
        var seen = new SortedDictionary<string, float>(); var odd = new List<string>(); int n = int.Parse(a[2]) * 3600; string cur = ""; float since = 0, dt = 1 / 60f;
        for (int i = 0; i < n; i++)
        {
            if (rnd.Next(20) == 0) { ptr.X = Math.Max(0, Math.Min(cat.Area.Right - 1, ptr.X + rnd.Next(-200, 201))); ptr.Y = Math.Max(0, Math.Min(cat.Area.Bottom, ptr.Y + rnd.Next(-150, 151))); }
            if (rnd.Next(2500) == 0) cat.Clicked(); if (rnd.Next(5000) == 0) cat.Stroke(700); if (rnd.Next(9000) == 0) for (int c = 0; c < 7; c++) cat.Clicked();
            if (rnd.Next(6000) == 0) cat.PickUp(); else if (cat.Mode == Mode.Held && rnd.Next(60) == 0) { cat.Release(); cat.VX = rnd.Next(-900, 900); cat.VY = -rnd.Next(0, 900); }
            if (rnd.Next(30000) == 0) idle = 400; else if (idle > 0 && rnd.Next(4000) == 0) idle = 0;
            if (rnd.Next(12000) == 0) cat.Trick(new[] { "Yarn", "Hunt", "Box", "Come", "Chase", "Peek", "Eat", "ToWindow" }[rnd.Next(8)]);
            try { cat.Tick(dt); } catch (Exception ex) { odd.Add(i + " " + cat.Describe + " " + ex); cat.Do(cat.Nothing(), "Nothing"); }
            if (cat.routine != cur) { cur = cat.routine; since = cat.Clock; }
            float s; seen.TryGetValue(cur, out s); seen[cur] = s + dt;
            if (cat.Clock - since > 400 && idle < 300 && !cat.Asleep) { odd.Add(i + " stuck in " + cat.Describe); since = cat.Clock; cat.Do(cat.Nothing(), "Nothing"); }
            if (float.IsNaN(cat.X) || float.IsNaN(cat.Y) || cat.Mode == Mode.Ground && (cat.X < cat.Area.Left || cat.X > cat.Area.Right || cat.Y > cat.Area.Bottom + 1 || cat.Y < cat.Area.Top)) odd.Add(i + " lost " + cat.Describe + " " + cat.X + "," + cat.Y);
        }
        var r = new List<string>(); foreach (var k in seen) r.Add(k.Key + ": " + (int)k.Value + "s"); r.Add("ODD: " + odd.Count); r.AddRange(odd.GetRange(0, Math.Min(20, odd.Count))); File.WriteAllLines(a[1], r);
    }
}
