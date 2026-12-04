using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// A running program the user can pick. Titles and command lines are shown in the picker only, never saved.
public class Proc { public int Pid; public string Exe, Title, Detail; public bool Watchable; }

public interface IWatch : IDisposable { bool Exited { get; } }

// Everything that touches the real PC. Tests use a fake.
public interface IShell : IDisposable {
    bool RegisterQuit(IntPtr h);
    void UnregisterQuit(IntPtr h);
    bool OfficeHolds();
    void HoldOffice();
    void BroadcastLeave();
    int LeaveMessage { get; }
    void Play(byte[] wav);
    void ShowTray(ContextMenuStrip menu, Icon icon, string tip, Action click);
    void UpdateTray(Icon icon, string tip);
    string SettingsDir { get; }
    Rectangle WorkArea { get; }
    float Scale { get; }
    Point Offset { get; }
    void Awake(bool display);
    void Release();
    void WakeScreen();
    bool Sleep();
    uint LastInput { get; }
    List<Proc> Running();
    void FillDetails(List<Proc> l);
    IWatch Watch(int pid);
    bool Quiet { get; }
}

public class RealShell : IShell {
    public const string OfficeMutex = "Local\\OfficeOfUselessSoftware.QuitKey", OfficeLeave = "OfficeOfUselessSoftware.Leave", Id = "OvertimeAuthorization";
    const uint ES_SYSTEM = 0x1, ES_DISPLAY = 0x2, ES_CONTINUOUS = 0x80000000;
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Time; }
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT i);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);

    NotifyIcon tray; SoundPlayer player; MemoryStream wav; Mutex office; readonly int leave; readonly int me;

    public RealShell() { leave = RegisterWindowMessage(OfficeLeave); me = Process.GetCurrentProcess().Id; }

    public bool RegisterQuit(IntPtr h) { return RegisterHotKey(h, 95, 0x4003, 0x51); }
    public void UnregisterQuit(IntPtr h) { UnregisterHotKey(h, 95); }
    public bool OfficeHolds() { Mutex m; if (Mutex.TryOpenExisting(OfficeMutex, out m)) { m.Dispose(); return true; } return false; }
    public void HoldOffice() { if (office == null) office = new Mutex(false, OfficeMutex); }
    public void BroadcastLeave() { PostMessage((IntPtr)0xFFFF, leave, IntPtr.Zero, IntPtr.Zero); }
    public int LeaveMessage { get { return leave; } }
    public void Play(byte[] d) {
        try { if (player != null) { player.Stop(); player.Dispose(); } wav = new MemoryStream(d); player = new SoundPlayer(wav); player.Play(); } catch (Exception) { }
    }
    public void ShowTray(ContextMenuStrip menu, Icon icon, string tip, Action click) {
        if (tray == null) {
            tray = new NotifyIcon();
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) click(); };
        }
        tray.Icon = icon; tray.Text = tip; tray.ContextMenuStrip = menu; tray.Visible = true;
    }
    public void UpdateTray(Icon icon, string tip) { if (tray == null) return; if (tray.Icon != icon) tray.Icon = icon; if (tray.Text != tip) tray.Text = tip; }
    public string SettingsDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Id); } }
    public Rectangle WorkArea { get { return Screen.PrimaryScreen.WorkingArea; } }
    public float Scale {
        get {
            try { Rectangle b = Screen.PrimaryScreen.Bounds; uint dx, dy; if (GetDpiForMonitor(MonitorFromPoint(new Point(b.X + b.Width / 2, b.Y + b.Height / 2), 2), 0, out dx, out dy) == 0) return dx / 96f; } catch (Exception) { }
            return 1f;
        }
    }
    public Point Offset { get { return Point.Empty; } }

    // The only power calls. Must run on the UI thread: Windows ties the request to the calling thread.
    public void Awake(bool display) { SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM | (display ? ES_DISPLAY : 0)); }
    public void Release() { SetThreadExecutionState(ES_CONTINUOUS); }
    public void WakeScreen() { SetThreadExecutionState(ES_DISPLAY); }
    public bool Sleep() { try { return Application.SetSuspendState(PowerState.Suspend, false, false); } catch (Exception) { return false; } }
    public uint LastInput { get { LASTINPUT i = new LASTINPUT(); i.Size = 8; return GetLastInputInfo(ref i) ? i.Time : 0; } }

    // Programs with a visible window, plus interpreters (Python, Node, Java, ffmpeg) that have none.
    public List<Proc> Running() {
        Dictionary<int, string> titles = new Dictionary<int, string>();
        EnumWindows(delegate(IntPtr h, IntPtr x) {
            if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero) return true;   // owned windows skipped
            int cloaked; if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
            StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64); string cls = c.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "ApplicationFrameWindow") return true;
            StringBuilder t = new StringBuilder(256); if (GetWindowText(h, t, 256) == 0) return true;
            uint pid; GetWindowThreadProcessId(h, out pid);
            if ((int)pid != me && !titles.ContainsKey((int)pid)) titles[(int)pid] = t.ToString();
            return true;
        }, IntPtr.Zero);
        List<Proc> l = new List<Proc>();
        foreach (Process p in Process.GetProcesses()) {
            try {
                if (p.Id == me || p.Id == 0 || p.Id == 4) continue;
                string exe = p.ProcessName + ".exe", title;
                bool win = titles.TryGetValue(p.Id, out title);
                if (!win && !Text.IsInterpreter(exe)) continue;
                Proc x = new Proc(); x.Pid = p.Id; x.Exe = exe; x.Title = win ? title : ""; x.Detail = "";
                using (IWatch w = Watch(p.Id)) x.Watchable = w != null;
                l.Add(x);
            } catch (Exception) { } finally { p.Dispose(); }
        }
        l.Sort(delegate(Proc a, Proc b) { int c = string.Compare(a.Exe, b.Exe, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : a.Pid.CompareTo(b.Pid); });
        return l;
    }
    // Command lines, read locally through WMI, for interpreters only. Slow the first time: call it off the UI thread.
    public void FillDetails(List<Proc> l) {
        Dictionary<int, Proc> want = new Dictionary<int, Proc>();
        foreach (Proc p in l) if (Text.IsInterpreter(p.Exe)) want[p.Pid] = p;
        if (want.Count == 0) return;
        try {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT ProcessId, Name, CommandLine FROM Win32_Process WHERE Name LIKE 'python%' OR Name='node.exe' OR Name='java.exe' OR Name='javaw.exe' OR Name='ffmpeg.exe'"))
            foreach (ManagementObject o in s.Get()) using (o) {
                int pid = Convert.ToInt32(o["ProcessId"]); Proc p;
                if (want.TryGetValue(pid, out p)) p.Detail = Text.Detail(p.Exe, o["CommandLine"] as string);
            }
        } catch (Exception) { }
    }
    // Holds a handle to the process, so a new program that reuses its number is never mistaken for it.
    public IWatch Watch(int pid) {
        IntPtr h = OpenProcess(0x00100000 | 0x1000, false, pid);   // SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION
        return h == IntPtr.Zero ? null : new Handle(h);
    }
    class Handle : IWatch {
        IntPtr h; public Handle(IntPtr x) { h = x; }
        public bool Exited { get { return h == IntPtr.Zero || WaitForSingleObject(h, 0) == 0; } }
        public void Dispose() { if (h != IntPtr.Zero) { CloseHandle(h); h = IntPtr.Zero; } }
    }

    // Quiet Hours protocol v1: never creates the names, never keeps a handle, any trouble means "not quiet".
    public bool Quiet { get { return Exists(@"Local\OfficeOfUselessSoftware.Quiet") || Exists(@"Local\OfficeOfUselessSoftware.Quiet." + Id); } }
    static bool Exists(string name) {
        Mutex m = null;
        try { return Mutex.TryOpenExisting(name, System.Security.AccessControl.MutexRights.Synchronize, out m); }
        catch (Exception) { return false; }
        finally { if (m != null) m.Dispose(); }
    }

    public void Dispose() {
        try { if (player != null) { player.Stop(); player.Dispose(); player = null; } } catch (Exception) { }
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        if (office != null) { office.Dispose(); office = null; }
    }
}
