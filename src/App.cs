using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public enum EndBy { ClockOut, TimeUp, ProgramClosed, QuitKey, Resume }
public class CardWin { public Card Win; public DateTime Dies; public string Text; }

public class App {
    public const string QuitText = "Overtime ended by Ctrl+Alt+Q. Your PC may sleep again.",
        LeftText = "Overtime ended: you left the office. Your PC may sleep again.";
    static readonly string[] Doris = {
        "Internal Affairs has been notified of this utility.",
        "Reports of utility will be investigated.",
        "Doris has initialed this in red. She is not happy.",
        "Please do not get used to being helped.",
        "This slip is not a precedent.",
        "Usefulness on file. An inquiry may follow." };

    public readonly IShell Shell; readonly Func<DateTime> Now;
    public Settings Set; public bool Ended, Holder, OnDuty; public DateTime Since; public DateTime? Limit; public EndBy? LastEnd;
    public readonly List<CardWin> Cards = new List<CardWin>();
    public string DemoSaw = "";
    IWatch watch; string watchName;
    DateTime lastAssert, lastTick, lastRetry, lastClick = DateTime.MinValue;
    bool counting, countDemo; DateTime countStart; int countSecs, countShown; uint countInput; CardWin countCard;
    bool leaving, ending; DateTime leaveAt;
    string slipHeader, slipStamp; string[] slipLines;
    readonly Queue<KeyValuePair<double, Action>> demo = new Queue<KeyValuePair<double, Action>>(); DateTime demoAt;
    Host host; ContextMenuStrip menu; Icon iconOff, iconOn; Picker picker;

    public App(IShell s, Func<DateTime> utcNow) { Shell = s; Now = utcNow; }
    public IntPtr HostHandle { get { return host.Handle; } }
    public bool CountingDown { get { return counting; } }

    // Ctrl+Alt+Q is shared by every Office program: the first one holds it, later ones listen for the leave message.
    public bool Start() {
        host = new Host(this); IntPtr h = host.Handle;
        if (Shell.RegisterQuit(h)) { Holder = true; Shell.HoldOffice(); }
        else if (!Shell.OfficeHolds()) { host.Dispose(); Ended = true; return false; }
        Set = Settings.Load(Shell.SettingsDir);
        lastTick = lastRetry = Now();
        iconOff = Pictures.Clock(false); iconOn = Pictures.Clock(true);
        menu = new ContextMenuStrip(); RebuildMenu();
        menu.Opening += delegate { if (!Ended) RebuildMenu(); };
        Shell.ShowTray(menu, iconOff, Tip(), TrayClick);
        return true;
    }

    public void Tick() {
        if (Ended) return;
        DateTime now = Now();
        if (!Holder && (now - lastRetry).TotalSeconds >= 5) { lastRetry = now; if (Shell.RegisterQuit(host.Handle)) { Holder = true; Shell.HoldOffice(); } }
        if (leaving) { if (now >= leaveAt) End(); return; }
        for (int i = Cards.Count - 1; i >= 0; i--) if (Cards[i] != countCard && now >= Cards[i].Dies) Drop(Cards[i]);
        bool gap = (now - lastTick).TotalSeconds > 120;
        if (OnDuty) {
            bool timeUp = Limit.HasValue && now >= Limit.Value, closed = watch != null && watch.Exited;
            // After the PC slept anyway (lid, power button), a job that finished meanwhile ends quietly: no sleep right after waking.
            if (gap && (timeUp || closed)) ClockOut(EndBy.Resume);
            else if (closed) ClockOut(EndBy.ProgramClosed);
            else if (timeUp) ClockOut(EndBy.TimeUp);
            else if (gap || (now - lastAssert).TotalSeconds >= 30) { Shell.Awake(Set.ScreenOn); lastAssert = now; }
        }
        if (counting) {
            // The first 2 s only set the baseline: waking the screen can itself count as input.
            if (gap) CancelCountdown(false);
            else if ((now - countStart).TotalSeconds < 2) countInput = Shell.LastInput;
            else if (!countDemo && Shell.LastInput != countInput) CancelCountdown(true);
            else {
                int left = countSecs - (int)(now - countStart).TotalSeconds;
                if (left <= 0) FireSleep(); else ShowCountdown(left);
            }
        }
        if (demo.Count > 0 && now >= demoAt) { KeyValuePair<double, Action> d = demo.Dequeue(); d.Value(); demoAt = Now().AddSeconds(d.Key); }
        lastTick = Now();
        if (!Ended) Shell.UpdateTray(OnDuty ? iconOn : iconOff, Tip());
    }

    public void TrayClick() {
        if (Ended || leaving) return;
        DateTime now = Now();
        if ((now - lastClick).TotalMilliseconds < 600) return;   // a double-click is one click
        lastClick = now;
        if (counting) CancelCountdown(true);
        else if (OnDuty) ClockOut(EndBy.ClockOut);
        else ClockIn(Set.LastHours, null);
    }

    public void ClockIn(int hours, Proc p) {
        if (Ended || leaving || OnDuty) return;
        IWatch w = null; string name = null;
        if (p != null) {
            w = Shell.Watch(p.Pid);
            if (w == null || w.Exited) {
                if (w != null) w.Dispose();
                Note("MEMO", new[] { p.Exe + " cannot be watched.", "It may have closed already, or it runs", "as administrator. Overtime was not", "authorized." }, null, 8, true);
                return;
            }
            name = p.Exe + (string.IsNullOrEmpty(p.Detail) ? "" : " (" + p.Detail + ")");
        }
        if (counting) CancelCountdown(false);
        DateTime now = Now();
        OnDuty = true; Since = now; Limit = hours > 0 ? now.AddHours(hours) : (DateTime?)null; watch = w; watchName = name;
        if (p == null && Settings.ValidHours(hours)) Set.LastHours = hours;
        Set.Slip++; Set.Save();
        Shell.Awake(Set.ScreenOn); lastAssert = lastTick = now;
        Slip(SlipNo(Set.Slip), new[] { "Overtime is authorized.", "Until: " + Until(), "Screen: " + (Set.ScreenOn ? "kept on" : "may turn off"), "Sleep when done: " + (Set.SleepWhenDone ? "yes" : "no"), Doris[Set.Slip % Doris.Length] },
            "AUTHORIZED\nPENDING INVESTIGATION", true);
        Shell.UpdateTray(iconOn, Tip());
    }

    public void ClockOut(EndBy why) {
        if (!OnDuty) return;
        DateTime now = Now();
        TimeSpan worked = Log(now); LastEnd = why;
        string reason = why == EndBy.TimeUp ? "Time limit reached." : why == EndBy.ProgramClosed ? "Program closed: " + watchName :
            why == EndBy.Resume ? "Ended while the PC was asleep." : "Clocked out.";
        bool unprompted = why != EndBy.ClockOut;
        if (!(unprompted && Shell.Quiet))
            Slip(SlipNo(Set.Slip), new[] { reason, "HOURS LOGGED: " + Text.Duration(worked), "On file in total: " + Text.Duration(TimeSpan.FromMinutes(Set.MinutesLogged)) }, "FILED\nFOR INVESTIGATION", true);
        if ((why == EndBy.TimeUp || why == EndBy.ProgramClosed) && Set.SleepWhenDone) StartCountdown(60, false);
        Shell.UpdateTray(iconOff, Tip());
    }

    // Power back to normal and the hours on file. Used by every way overtime ends.
    TimeSpan Log(DateTime now) {
        Shell.Release(); OnDuty = false;
        if (watch != null) { watch.Dispose(); watch = null; }
        TimeSpan worked = now - Since; if (worked < TimeSpan.Zero) worked = TimeSpan.Zero;
        Set.MinutesLogged += (long)worked.TotalMinutes; Set.Save();
        return worked;
    }

    public void Extend() {
        // Only a time limit is extended: open-ended overtime never gets a limit that could end it mid-job.
        if (!OnDuty || !Limit.HasValue) return;
        Limit = Limit.Value.AddHours(1);
        Note(SlipNo(Set.Slip), new[] { "Extended by one hour.", "Until: " + Until() }, "EXTENDED\nRELUCTANTLY", 5, true);
    }

    void StartCountdown(int secs, bool isDemo) {
        if (!isDemo) Shell.WakeScreen();   // one nudge so the card can be seen; nothing is held
        counting = true; countDemo = isDemo; countSecs = secs; countStart = Now(); countInput = Shell.LastInput;
        ShowCountdown(secs);
        if (!Shell.Quiet) Play(Sounds.Lights());
    }
    void ShowCountdown(int left) {
        if (countCard != null && left == countShown) return;   // redrawn once a second, not every tick
        countShown = left;
        string[] lines = { "Doris is turning off the lights in " + left + " s.", "The PC will go to sleep. Move the mouse,", "press a key or click this slip to cancel." };
        string text = "LIGHTS OUT " + string.Join(" ", lines);
        if (countCard == null) { countCard = Show("LIGHTS OUT", lines, null, double.MaxValue); countCard.Win.Clicked += delegate { Later(delegate { CancelCountdown(true); }); }; }
        else { countCard.Text = text; Present(countCard, Pictures.Slip("LIGHTS OUT", lines, null, Shell.Scale)); }
        Saw(text);
    }
    // What the cards said, for /demo and the tests. Kept short.
    void Saw(string text) { DemoSaw += text + "\n"; if (DemoSaw.Length > 4000) DemoSaw = DemoSaw.Substring(DemoSaw.Length - 2000); }
    public void CancelCountdown(bool say) {
        if (!counting) return;
        counting = false;
        if (countCard != null) { CardWin c = countCard; countCard = null; Drop(c); }
        if (say) Note("MEMO", new[] { "Sleep cancelled. The lights stay on." }, null, 5, false);
    }
    void FireSleep() {
        bool d = countDemo; CancelCountdown(false);
        if (d) { Note("MEMO", new[] { "Demonstration: the PC would sleep now.", "It will not. This was a drill." }, null, 6, false); return; }
        Shell.Release();
        bool ok = Shell.Sleep();   // returns after the PC wakes up again
        lastTick = Now();
        if (!ok) Note("MEMO", new[] { "Windows refused the sleep.", "The lights stay on. Doris is filing a", "complaint with the power company." }, null, 10, false);
    }

    // Ctrl+Alt+Q (true) or Leave the office (false): every Office program leaves.
    public void Quit(bool key) { if (Ended) return; if (Holder && !leaving) Shell.BroadcastLeave(); Leave(key ? QuitText : LeftText); }
    void Leave(string text) {
        if (Ended) return;
        if (leaving) { End(); return; }
        CancelCountdown(false); demo.Clear();
        if (!OnDuty) { End(); return; }
        Log(Now()); LastEnd = EndBy.QuitKey;
        for (int i = Cards.Count - 1; i >= 0; i--) Drop(Cards[i]);
        Note(SlipNo(Set.Slip), new[] { text }, null, 4, false);
        leaving = true; leaveAt = Now().AddSeconds(4);
        Shell.UpdateTray(iconOff, "Overtime Authorization: leaving");
    }

    public void Demo() {
        if (Ended || leaving) return;
        demo.Clear(); DemoSaw = "";
        demo.Enqueue(new KeyValuePair<double, Action>(5, delegate { Slip("FORM 8-OT, SPECIMEN", new[] { "Overtime is authorized.", "Until: python.exe (ComfyUI\\main.py) closes", "Screen: may turn off", "Sleep when done: yes", Doris[0] }, "AUTHORIZED\nPENDING INVESTIGATION", false); }));
        demo.Enqueue(new KeyValuePair<double, Action>(5, delegate { Slip("FORM 8-OT, SPECIMEN", new[] { "Program closed: python.exe (ComfyUI\\main.py)", "HOURS LOGGED: 6 h 41 m", "On file in total: 6 h 41 m" }, "FILED\nFOR INVESTIGATION", false); }));
        demo.Enqueue(new KeyValuePair<double, Action>(0, delegate { StartCountdown(10, true); }));
        demoAt = Now();
    }

    public void ShowLastSlip() {
        if (Ended) return;
        if (slipLines == null) Note("MEMO", new[] { "No slips have been issued yet.", "Doris appreciates your restraint." }, null, 5, false);
        else Note(slipHeader, slipLines, slipStamp, 8, false);
    }

    public void ToggleScreen() { if (Ended) return; Set.ScreenOn = !Set.ScreenOn; Set.Save(); if (OnDuty) { Shell.Awake(Set.ScreenOn); lastAssert = Now(); } }
    public void ToggleSleep() { if (Ended) return; Set.SleepWhenDone = !Set.SleepWhenDone; Set.Save(); }
    public void ToggleMute() { if (Ended) return; Set.Mute = !Set.Mute; Set.Save(); }

    public void OpenPicker() {
        if (Ended || leaving) return;
        if (picker != null && !picker.IsDisposed) { picker.Activate(); return; }
        picker = new Picker(this); picker.Show();
    }

    static string SlipNo(int n) { return "FORM 8-OT, No. " + n.ToString("0000"); }
    string Until() {
        string at = Limit.HasValue ? Limit.Value.ToLocalTime().ToString("h:mm tt") : null;
        if (watchName != null) return watchName + " closes" + (at != null ? ", or " + at : "");
        return at ?? "you clock out";
    }
    public string Tip() {
        if (leaving) return "Overtime Authorization: leaving";
        if (counting) return "Lights out in " + Math.Max(0, countSecs - (int)(Now() - countStart).TotalSeconds) + " s. Click to cancel.";
        if (!OnDuty) return "Overtime Authorization: off duty";
        string head = "On overtime " + Text.Duration(Now() - Since) + ". ";
        if (watchName != null) return Text.Tip(head + "Until {0} closes", watchName);
        return Text.Tip(head + "{0}", Limit.HasValue ? "Ends at " + Limit.Value.ToLocalTime().ToString("h:mm tt") : "Until you clock out");
    }

    // Cards: a slip remembered for "Show my last slip", and plain notes.
    void Slip(string header, string[] lines, string stamp, bool remember) {
        if (remember) { slipHeader = header; slipLines = lines; slipStamp = stamp; }
        Note(header, lines, stamp, 6, stamp != null);
    }
    void Note(string header, string[] lines, string stamp, double secs, bool sound) {
        if (Ended) return;
        Show(header, lines, stamp, secs);
        if (sound) Play(Sounds.Stamp());
    }
    CardWin Show(string header, string[] lines, string stamp, double secs) {
        CardWin c = new CardWin();
        c.Text = header + " " + string.Join(" ", lines) + (stamp != null ? " " + stamp.Replace("\n", ", ") : "");
        Saw(c.Text);
        c.Dies = secs == double.MaxValue ? DateTime.MaxValue : Now().AddSeconds(secs);
        c.Win = new Card();
        CardWin me = c;
        if (secs != double.MaxValue) c.Win.Clicked += delegate { Later(delegate { Drop(me); }); };
        Cards.Add(c);
        Present(c, Pictures.Slip(header, lines, stamp, Shell.Scale));
        return c;
    }
    void Present(CardWin c, Bitmap b) { c.Win.Present(b, c.Win.Location); Place(); }
    void Drop(CardWin c) {
        if (!Cards.Remove(c)) return;
        try { c.Win.Close(); c.Win.Dispose(); } catch (Exception) { }
        Place();
    }
    // Stacked upward from the bottom-right corner of the main screen's work area, newest at the bottom.
    void Place() {
        Rectangle wa = Shell.WorkArea; wa.Offset(Shell.Offset);
        int pad = (int)(14 * Shell.Scale), y = wa.Bottom - pad;
        for (int i = Cards.Count - 1; i >= 0; i--) {
            Card w = Cards[i].Win; y -= w.Height;
            w.Location = new Point(wa.Right - pad - w.Width, Math.Max(wa.Top, y));
            y -= pad / 2;
        }
    }
    void Play(byte[] wav) { if (!Ended && Set != null && !Set.Mute) Shell.Play(wav); }
    // Run something after the current window message has finished (never close a window from inside its own handler).
    public void Later(Action a) { try { if (!Ended && host != null && host.IsHandleCreated) host.BeginInvoke(a); } catch (Exception) { End(); } }

    void RebuildMenu() {
        foreach (ToolStripItem old in new List<ToolStripItem>(Items())) old.Dispose();
        menu.Items.Clear();
        if (counting) { Add("Cancel the sleep", delegate { CancelCountdown(true); }); Sep(); }
        if (OnDuty) { Add("Clock out", delegate { ClockOut(EndBy.ClockOut); }); if (Limit.HasValue) Add("Extend by 1 hour", Extend); }
        else {
            Add("Clock in until I clock out", delegate { ClockIn(0, null); });
            foreach (int h in new[] { 1, 2, 4, 8 }) { int v = h; Add("Clock in for " + h + (h == 1 ? " hour" : " hours"), delegate { ClockIn(v, null); }); }
            Add("Clock in until a program closes...", OpenPicker);
        }
        Sep();
        Check("Keep the screen on", Set.ScreenOn, ToggleScreen); Check("Sleep when done", Set.SleepWhenDone, ToggleSleep); Check("Mute", Set.Mute, ToggleMute);
        Add("Show my last slip", ShowLastSlip); Sep();
        Add("Leave the office (Ctrl+Alt+Q)", delegate { Quit(false); });
    }
    IEnumerable<ToolStripItem> Items() { foreach (ToolStripItem i in menu.Items) yield return i; }
    void Add(string text, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); i.Click += delegate { if (!Ended) a(); }; menu.Items.Add(i); }
    void Check(string text, bool on, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); i.Checked = on; i.Click += delegate { if (!Ended) a(); }; menu.Items.Add(i); }
    void Sep() { menu.Items.Add(new ToolStripSeparator()); }
    public List<string> MenuTexts() { RebuildMenu(); List<string> l = new List<string>(); foreach (ToolStripItem i in menu.Items) l.Add(i is ToolStripSeparator ? "-" : i.Text); return l; }

    public void End() {
        if (Ended && ending) return;
        ending = true; Ended = true; demo.Clear(); counting = false;
        Action[] steps = {
            delegate { if (Holder) Shell.UnregisterQuit(host.Handle); Holder = false; },
            delegate { if (OnDuty) { Shell.Release(); OnDuty = false; } },
            delegate { if (watch != null) { watch.Dispose(); watch = null; } },
            delegate { foreach (CardWin c in Cards) { c.Win.Close(); c.Win.Dispose(); } Cards.Clear(); countCard = null; },
            delegate { if (picker != null) { picker.Close(); picker.Dispose(); picker = null; } },
            delegate { Shell.Dispose(); },
            delegate { if (menu != null) menu.Dispose(); },
            delegate { if (iconOn != null) iconOn.Dispose(); if (iconOff != null) iconOff.Dispose(); },
            delegate { host.Dispose(); } };
        foreach (Action s in steps) { try { s(); } catch (Exception) { } }
    }

    // A hidden top-level window (not message-only), so the Office leave broadcast reaches it.
    class Host : Form {
        readonly App a;
        // Never shown, so it has no taskbar button anyway. ShowInTaskbar = false would give it a hidden owner, and broadcasts skip owned windows.
        public Host(App app) { a = app; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = new Point(-32000, -32000); Size = new Size(1, 1); }
        protected override void WndProc(ref Message m) {
            try {
                if (m.Msg == 0x312) { if (m.WParam.ToInt32() == 95) a.Quit(true); return; }
                // Our own broadcast comes back to us too: while the goodbye slip is up, only a second Ctrl+Alt+Q cuts it short.
                if (a.Shell != null && m.Msg == a.Shell.LeaveMessage && m.Msg != 0) { if (!a.leaving) a.Leave(QuitText); return; }
            } catch (Exception) { a.End(); return; }
            base.WndProc(ref m);
        }
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static App app;
    static void Crash() { try { if (app != null) app.End(); } catch (Exception) { } Environment.Exit(1); }
    [STAThread]
    static void Main(string[] args) {
        try { if (!SetProcessDpiAwarenessContext((IntPtr)(-4))) SetProcessDPIAware(); } catch (Exception) { try { SetProcessDPIAware(); } catch (Exception) { } }
        Application.EnableVisualStyles(); OfficeIcon.UseForWindows();
        // Installed before any window exists: any fault anywhere releases the power request and removes every window.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate { Crash(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { Crash(); };
        string sw = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        bool mine; System.Threading.Mutex one = new System.Threading.Mutex(true, @"Local\OvertimeAuthorization", out mine);
        RealShell shell = new RealShell();
        if (sw == "/forget") {
            if (!mine) { shell.Dispose(); MessageBox.Show("Overtime Authorization is running. Leave the office first (Ctrl+Alt+Q), then shred the records.", "Overtime Authorization"); return; }
            try { if (Directory.Exists(shell.SettingsDir)) Directory.Delete(shell.SettingsDir, true); } catch (Exception) { }
            shell.Dispose(); MessageBox.Show("Your overtime records have been shredded. Internal Affairs has a copy.", "Overtime Authorization"); return;
        }
        if (!mine) { shell.Dispose(); MessageBox.Show("Overtime is already being administered. Look for the clock in the tray.", "Overtime Authorization"); return; }
        app = new App(shell, delegate { return DateTime.UtcNow; });
        if (!app.Start()) {
            shell.Dispose();
            MessageBox.Show("Ctrl+Alt+Q is in use by another program. Overtime Authorization will not start without a way out.", "Overtime Authorization");
            return;
        }
        Timer t = new Timer(); t.Interval = 250;
        t.Tick += delegate { if (app.Ended) { t.Stop(); Application.ExitThread(); return; } try { app.Tick(); } catch (Exception) { app.End(); } };
        t.Start();
        if (sw == "/demo") app.Demo();
        Application.Run();
        GC.KeepAlive(one);
    }
}
