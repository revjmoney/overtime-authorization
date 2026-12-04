using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class FakeWatch : IWatch {
    public bool Gone, Disposed;
    public bool Exited { get { return Gone; } }
    public void Dispose() { Disposed = true; }
}

// A pretend PC: power calls are recorded, processes are a list, windows stay far off-screen.
class FakeShell : IShell {
    public bool QuitFree = true, OfficeHeld, Disposed, Quiet_, SleepOk = true;
    public int QuitHeld, Broadcasts, Plays, Held, Releases, Wakes, Sleeps, TrayShows; public string Dir;
    public List<string> Power = new List<string>();   // "awake", "awake+display", "release", "wake", "sleep"
    public bool? AwakeNow;                             // null = released, else display flag
    public ContextMenuStrip Menu; public Icon TrayIcon; public string Tip; public Action Click;
    public uint Input = 1000, Tick = 5000;
    public List<Proc> Procs = new List<Proc>(); public Dictionary<int, FakeWatch> Watches = new Dictionary<int, FakeWatch>();
    public bool Quiet { get { return Quiet_; } }
    public bool RegisterQuit(IntPtr h) { if (QuitFree) QuitHeld++; return QuitFree; }
    public void UnregisterQuit(IntPtr h) { QuitHeld--; }
    public bool OfficeHolds() { return OfficeHeld; }
    public void HoldOffice() { Held++; }
    public void BroadcastLeave() { Broadcasts++; }
    public int LeaveMessage { get { return 0xC0DE; } }
    public void Play(byte[] w) { Plays++; }
    public void ShowTray(ContextMenuStrip m, Icon i, string t, Action click) { Menu = m; TrayIcon = i; Tip = t; Click = click; TrayShows++; }
    public void UpdateTray(Icon i, string t) { TrayIcon = i; Tip = t; }
    public string SettingsDir { get { return Dir; } }
    public Rectangle WorkArea { get { return new Rectangle(0, 0, 1536, 824); } }
    public float Scale { get { return 1.25f; } }
    public Point Offset { get { return new Point(-30000, -30000); } }
    public void Awake(bool display) { Power.Add(display ? "awake+display" : "awake"); AwakeNow = display; }
    public void Release() { Power.Add("release"); AwakeNow = null; Releases++; }
    public void WakeScreen() { Power.Add("wake"); Wakes++; }
    public bool Sleep() { Power.Add("sleep"); Sleeps++; return SleepOk; }
    public uint LastInput { get { return Input; } }
    public List<Proc> Running() { return new List<Proc>(Procs); }
    public void FillDetails(List<Proc> l) { }
    public IWatch Watch(int pid) { FakeWatch w; return Watches.TryGetValue(pid, out w) ? w : null; }
    public void Dispose() { Disposed = true; }
}

static partial class Tests {
    static DateTime clock = new DateTime(2026, 12, 4, 20, 0, 0, DateTimeKind.Utc);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);

    class Rig {
        public FakeShell S = new FakeShell(); public App A;
        public Rig() { S.Dir = NewDir(); }
        public Rig Go() { A = new App(S, delegate { return clock; }); Ok(A.Start(), "starts"); return this; }
        public void Run(double sec) { for (double i = 0; i < sec - 1e-9; i += 1) { clock = clock.AddSeconds(1); A.Tick(); Application.DoEvents(); } }
        public void Jump(double sec) { clock = clock.AddSeconds(sec); A.Tick(); Application.DoEvents(); }
        public void Key(int id) { SendMessage(A.HostHandle, 0x312, (IntPtr)id, IntPtr.Zero); }
        public void Click() { clock = clock.AddSeconds(1); A.TrayClick(); Application.DoEvents(); }
        public FakeWatch Proc(int pid, string exe, string detail) {
            Proc p = new Proc(); p.Pid = pid; p.Exe = exe; p.Detail = detail; p.Title = ""; p.Watchable = true; S.Procs.Add(p);
            FakeWatch w = new FakeWatch(); S.Watches[pid] = w; return w;
        }
        public Proc P(int pid) { return S.Procs.Find(delegate(Proc x) { return x.Pid == pid; }); }
        public bool CardSays(string s) { return A.Cards.Exists(delegate(CardWin c) { return c.Text.Contains(s); }); }
        public void Gone(string what) {
            Ok(A.Ended && S.QuitHeld == 0 && S.Disposed && S.AwakeNow == null, what + ": ended, key and power released");
            Application.DoEvents(); Ok(Application.OpenForms.Count == 0, what + ": no window left (" + Application.OpenForms.Count + ")");
        }
        public void Done() { if (!A.Ended) A.End(); Application.DoEvents(); }
    }

    static Tests() { Later.Add(DutyTests); Later.Add(SleepTests); Later.Add(QuietTests); Later.Add(TrayTests); Later.Add(QuitTests); Later.Add(PickerTests); }

    static void DutyTests() {
        Rig r = new Rig().Go();
        Ok(!r.A.OnDuty && r.S.Tip.Contains("off duty"), "starts off duty");
        r.Click();
        Ok(r.A.OnDuty && r.S.AwakeNow == false && r.A.Limit == null, "left-click clocks in until I clock out, system only");
        Ok(r.CardSays("FORM 8-OT, No. 0001") && r.CardSays("AUTHORIZED, PENDING INVESTIGATION") && r.S.Plays == 1, "clock-in slip stamped");
        Ok(r.S.Tip.StartsWith("On overtime") && r.S.Tip.Length <= 63, "tooltip on duty: " + r.S.Tip);
        int n = r.S.Power.Count; r.Run(31);
        Ok(r.S.Power.Count > n && r.S.Power[r.S.Power.Count - 1] == "awake", "re-asserted within 30 s");
        r.A.ToggleScreen(); Ok(r.S.AwakeNow == true && r.A.Set.ScreenOn, "Keep the screen on takes effect at once");
        r.A.ToggleScreen(); Ok(r.S.AwakeNow == false, "and back off");
        r.Run(3600);
        Ok(r.A.OnDuty, "no limit: still on duty after an hour");
        r.Click();
        Ok(!r.A.OnDuty && r.S.AwakeNow == null && r.A.LastEnd == EndBy.ClockOut, "click clocks out, power released");
        Ok(r.CardSays("HOURS LOGGED: 1 h 0 m"), "clock-out slip logs hours");
        Ok(r.A.Set.MinutesLogged == 60 && Settings.Load(r.S.Dir).MinutesLogged == 60, "minutes logged and saved");
        r.Done();

        // Time limits
        r = new Rig().Go();
        r.A.ClockIn(2, null);
        Ok(r.A.Limit == clock.AddHours(2) && r.A.Set.LastHours == 2, "2 h limit, remembered for left-click");
        r.Run(2 * 3600 - 5); Ok(r.A.OnDuty, "still on before the limit");
        r.Run(10); Ok(!r.A.OnDuty && r.A.LastEnd == EndBy.TimeUp && r.S.AwakeNow == null, "TimeUp at the limit");
        r.Run(2); r.Click(); Ok(r.A.OnDuty && r.A.Limit == clock.AddHours(2), "left-click repeats the last time choice");
        r.A.Extend(); Ok(r.A.Limit == clock.AddHours(3), "Extend adds an hour to the limit");
        r.A.ClockOut(EndBy.ClockOut);
        r.A.ClockIn(0, null); r.A.Extend(); Ok(r.A.Limit == null, "Extend never adds a limit to open-ended overtime");
        Ok(!r.A.MenuTexts().Contains("Extend by 1 hour"), "no Extend in the menu without a limit");
        r.Done();

        // Program watch
        r = new Rig().Go();
        FakeWatch w = r.Proc(4242, "python.exe", "ComfyUI\\main.py");
        r.A.ClockIn(0, r.P(4242));
        Ok(r.A.OnDuty && r.S.Tip.Contains("python.exe"), "watching python: " + r.S.Tip);
        Eq(r.A.Set.LastHours, 0, "a program choice is not remembered as the time choice");
        r.Run(600); Ok(r.A.OnDuty, "on duty while the program runs");
        w.Gone = true; r.Run(1);
        Ok(!r.A.OnDuty && r.A.LastEnd == EndBy.ProgramClosed && w.Disposed && r.CardSays("Program closed"), "ProgramClosed ends overtime, handle closed");
        r.A.Cards.ForEach(delegate(CardWin c) { c.Dies = clock; }); r.Run(1);
        // whichever comes first
        FakeWatch w2 = r.Proc(77, "ffmpeg.exe", "");
        r.A.ClockIn(1, r.P(77)); r.Run(3601);
        Ok(!r.A.OnDuty && r.A.LastEnd == EndBy.TimeUp && w2.Disposed, "program + limit: limit first");
        // WatchRefused
        Proc ghost = new Proc(); ghost.Pid = 999; ghost.Exe = "setup.exe"; ghost.Detail = ""; ghost.Title = "";
        r.A.ClockIn(0, ghost);
        Ok(!r.A.OnDuty && r.CardSays("cannot be watched") && r.S.AwakeNow == null, "WatchRefused: stays off duty");
        FakeWatch dead = r.Proc(55, "python.exe", ""); dead.Gone = true;
        r.A.ClockIn(0, r.P(55)); Ok(!r.A.OnDuty && dead.Disposed, "already exited: refused, handle closed");
        r.Done();

        // ResumeGapEndsQuietly
        r = new Rig().Go(); r.A.Set.SleepWhenDone = true;
        r.A.ClockIn(1, null); r.Run(5); r.Jump(3 * 3600);
        Ok(!r.A.OnDuty && r.A.LastEnd == EndBy.Resume && !r.A.CountingDown && r.S.Sleeps == 0, "ResumeGapEndsQuietly: no countdown after the PC slept anyway");
        FakeWatch w3 = r.Proc(5, "python.exe", "");
        r.A.ClockIn(0, r.P(5)); r.Run(3); r.Jump(600);
        Ok(r.A.OnDuty, "a long gap with nothing finished keeps overtime on");
        Ok(r.S.Power[r.S.Power.Count - 1] == "awake", "and re-asserts after the gap");
        w3.Gone = true; r.Jump(600);
        Ok(!r.A.OnDuty && r.A.LastEnd == EndBy.Resume && !r.A.CountingDown, "program ended during a gap: quiet end");
        r.Done();
    }

    static void SleepTests() {
        Rig r = new Rig().Go();
        r.A.ClockIn(1, null); r.Run(3601);
        Ok(!r.A.CountingDown && r.S.Sleeps == 0, "no countdown when Sleep when done is off");
        r.A.Set.SleepWhenDone = true;
        r.A.ClockIn(0, null); r.A.ClockOut(EndBy.ClockOut);
        Ok(!r.A.CountingDown, "manual clock-out never sleeps");
        r.A.ClockIn(1, null); r.Run(3601);
        Ok(r.A.CountingDown && r.S.Wakes == 1 && r.CardSays("turning off the lights"), "TimeUp starts the countdown and wakes the screen");
        r.Run(3); for (int q = 0; q < 120; q++) { r.A.Tick(); }
        Ok(r.A.DemoSaw.Length < 8000, "card log stays small during a countdown (" + r.A.DemoSaw.Length + ")");
        foreach (CardWin c in r.A.Cards) { int ex = GetWindowLong(c.Win.Handle, -20); Ok((ex & 0x08000000) != 0 && (ex & 0x8) != 0, "card is no-activate and topmost"); }
        r.Run(27); Ok(r.A.CountingDown && r.S.Sleeps == 0, "still counting at 30 s");
        r.Run(31);
        Ok(r.S.Sleeps == 1 && !r.A.CountingDown, "sleeps after 60 s");
        int rel = r.S.Power.LastIndexOf("release"), sl = r.S.Power.LastIndexOf("sleep");
        Ok(rel >= 0 && rel < sl && r.S.AwakeNow == null, "power released before the sleep call");
        // input cancels
        FakeWatch w = r.Proc(8, "python.exe", ""); r.A.ClockIn(0, r.P(8)); r.Run(5); w.Gone = true; r.Run(1);
        Ok(r.A.CountingDown, "ProgramClosed starts the countdown");
        r.S.Input += 100; r.Run(1);
        Ok(r.A.CountingDown, "input in the first 2 s (the screen waking) does not cancel");
        r.Run(5); r.S.Input += 500; r.Run(1);
        Ok(!r.A.CountingDown && r.S.Sleeps == 1 && r.CardSays("cancel"), "any input cancels the sleep");
        // tray click cancels, does not clock in
        r.A.ClockIn(1, null); r.Run(3601); Ok(r.A.CountingDown, "counting again");
        r.Click(); Ok(!r.A.CountingDown && !r.A.OnDuty && r.S.Sleeps == 1, "tray click cancels the countdown only");
        // countdown card click cancels
        r.A.ClockIn(1, null); r.Run(3601);
        r.A.CancelCountdown(true); Ok(!r.A.CountingDown, "Cancel");
        // refused
        r.S.SleepOk = false; r.A.ClockIn(1, null); r.Run(3601 + 61);
        Ok(r.S.Sleeps == 2 && r.CardSays("Windows refused the sleep"), "refused sleep is reported");
        // clock-in during a countdown cancels it
        r.S.SleepOk = true; r.A.ClockIn(1, null); r.Run(3601); r.A.ClockIn(0, null);
        Ok(!r.A.CountingDown && r.A.OnDuty, "clocking in cancels the countdown");
        r.Done();
        // demo never touches power
        r = new Rig().Go(); r.A.Demo();
        r.Run(40);
        Ok(r.S.Power.Count == 0 && r.S.Sleeps == 0, "demo makes no power calls");
        Ok(r.CardSays("would sleep now") || r.A.DemoSaw.Contains("would sleep now"), "demo ends with a pretend sleep");
        Ok(r.A.DemoSaw.Contains("FORM 8-OT") && r.A.DemoSaw.Contains("HOURS LOGGED") && r.A.DemoSaw.Contains("turning off the lights"), "demo shows every card");
        r.Done();
    }

    static void QuietTests() {
        Rig r = new Rig().Go(); r.S.Quiet_ = true;
        r.Click(); Ok(r.A.OnDuty && r.CardSays("FORM 8-OT") && r.S.Plays == 1, "quiet: tray clock-in still shows its slip");
        r.A.Cards.ForEach(delegate(CardWin c) { c.Dies = clock; }); r.Run(1);
        r.A.ClockOut(EndBy.ClockOut); Ok(r.CardSays("HOURS LOGGED"), "quiet: manual clock-out slip still shows");
        r.A.Cards.ForEach(delegate(CardWin c) { c.Dies = clock; }); r.Run(1);
        int plays = r.S.Plays;
        r.A.ClockIn(1, null); plays = r.S.Plays; r.A.Cards.ForEach(delegate(CardWin c) { c.Dies = clock; });
        r.Run(3601);
        Ok(!r.A.OnDuty && r.S.AwakeNow == null && r.A.Cards.Count == 0 && r.S.Plays == plays, "quiet: TimeUp ends and releases, no card, no sound");
        r.A.Set.SleepWhenDone = true; r.A.ClockIn(1, null); plays = r.S.Plays; r.Run(3601);
        Ok(r.A.CountingDown && r.CardSays("turning off the lights") && r.S.Plays == plays, "quiet: countdown card still shows, silently");
        r.Done();
    }

    static void TrayTests() {
        Rig r = new Rig().Go();
        List<string> m = r.A.MenuTexts();
        string[] off = { "Clock in until I clock out", "Clock in for 1 hour", "Clock in for 2 hours", "Clock in for 4 hours", "Clock in for 8 hours", "Clock in until a program closes...", "-", "Keep the screen on", "Sleep when done", "Mute", "Show my last slip", "-", "Leave the office (Ctrl+Alt+Q)" };
        Eq(string.Join("|", m), string.Join("|", off), "off-duty menu");
        r.A.ClockIn(2, null); m = r.A.MenuTexts();
        Ok(m[0] == "Clock out" && m[1] == "Extend by 1 hour" && m[2] == "-", "on-duty menu with a limit starts with Clock out, Extend");
        r.A.ClockOut(EndBy.ClockOut); r.A.Set.LastHours = 0; r.Run(1);
        r.Click(); m = r.A.MenuTexts();
        Ok(m[0] == "Clock out" && m[1] == "-", "on-duty menu without a limit: Clock out only");
        // DoubleClickDebounced
        r.Click(); Ok(!r.A.OnDuty, "click out"); r.A.TrayClick();
        Ok(!r.A.OnDuty, "DoubleClickDebounced: a second click within 600 ms is ignored");
        Icon off1 = r.S.TrayIcon; r.Click(); Icon on1 = r.S.TrayIcon; r.Click(); r.Click();
        Ok(r.S.TrayIcon == on1 && off1 != on1, "the two tray icons are made once and reused (no handle leak)");
        r.A.ToggleMute(); int p = r.S.Plays; r.Click(); Ok(r.S.Plays == p, "Mute: no sound");
        Ok(Form.ActiveForm == null, "cards never take focus");
        foreach (CardWin c in r.A.Cards) Ok(new Rectangle(-30000, -30000, 1536, 824).Contains(c.Win.Bounds), "card inside the work area");
        r.A.ShowLastSlip(); Ok(r.A.Cards.Count >= 1, "Show my last slip");
        r.Done();
        r = new Rig().Go(); r.A.ShowLastSlip(); Ok(r.CardSays("No slips"), "Show my last slip with none yet");
        r.Done();
    }

    static void QuitTests() {
        // holder: Ctrl+Alt+Q off duty leaves at once and tells the others
        Rig r = new Rig().Go();
        Ok(r.S.QuitHeld == 1 && r.S.Held == 1, "holds the shared quit key");
        r.Key(95); r.Gone("Ctrl+Alt+Q off duty"); Ok(r.S.Broadcasts == 1, "broadcast leave");
        // on duty: power released at once, slip for about 4 s, then gone
        r = new Rig().Go(); r.Click(); r.Key(95);
        Ok(r.S.AwakeNow == null && r.CardSays("Overtime ended by Ctrl+Alt+Q. Your PC may sleep again."), "Ctrl+Alt+Q on duty: released, slip shown");
        Ok(!r.A.Ended, "slip lingers");
        SendMessage(r.A.HostHandle, 0xC0DE, IntPtr.Zero, IntPtr.Zero);   // our own broadcast comes back to us
        Ok(!r.A.Ended && r.CardSays("Ctrl+Alt+Q"), "own leave broadcast does not cut the slip short");
        r.Run(5); r.Gone("after the Ctrl+Alt+Q slip");
        r = new Rig().Go(); r.Click(); r.Key(95); r.Key(95); r.Gone("a second Ctrl+Alt+Q skips the slip");
        // listener: leave message from another program
        r = new Rig(); r.S.QuitFree = false; r.S.OfficeHeld = true; r.Go();
        Ok(r.S.QuitHeld == 0, "listener"); r.S.QuitFree = true; r.Run(6); Ok(r.S.QuitHeld == 1, "listener takes over the key");
        r.S.QuitFree = false; r.Click();
        SendMessage(r.A.HostHandle, 0xC0DE, IntPtr.Zero, IntPtr.Zero);
        Ok(r.S.AwakeNow == null && r.CardSays("Ctrl+Alt+Q"), "leave broadcast on duty: slip"); r.Run(5); r.Gone("leave broadcast");
        // refuses without a way out
        r = new Rig(); r.S.QuitFree = false; r.A = new App(r.S, delegate { return clock; });
        Ok(!r.A.Start() && r.A.Ended, "refuses to start without Ctrl+Alt+Q");
        // QuitDuringCountdownNeverSleeps
        r = new Rig().Go(); r.A.Set.SleepWhenDone = true; r.A.ClockIn(1, null); r.Run(3601);
        Ok(r.A.CountingDown, "counting down"); r.Key(95); r.Run(70);
        Ok(r.S.Sleeps == 0, "QuitDuringCountdownNeverSleeps"); r.Gone("quit during countdown");
        // Leave the office from the menu
        r = new Rig().Go(); r.Click(); r.A.Quit(false); r.Run(5); r.Gone("Leave the office");
        // end with a watch: handle closed
        r = new Rig().Go(); FakeWatch w = r.Proc(3, "node.exe", ""); r.A.ClockIn(0, r.P(3)); r.A.End(); Application.DoEvents();
        Ok(w.Disposed && r.S.AwakeNow == null, "End closes the watch and releases power");
    }
}
