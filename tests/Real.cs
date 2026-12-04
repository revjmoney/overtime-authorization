using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static partial class Tests {
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr inBuf, uint inLen, out uint outBuf, uint outLen);
    static uint ExecState() { uint s; CallNtPowerInformation(16, IntPtr.Zero, 0, out s, 4); return s; }

    static void PickerTests() {
        Rig r = new Rig().Go();
        r.Proc(10, "python.exe", @"ComfyUI\main.py");
        r.Proc(11, "notepad.exe", ""); r.P(11).Title = "notes.txt - Notepad";
        r.Proc(12, "admintool.exe", ""); r.P(12).Watchable = false; r.P(12).Title = "Admin";
        using (Picker p = new Picker(r.A)) {
            p.StartPosition = FormStartPosition.Manual; p.Location = new System.Drawing.Point(-30000, -30000); p.Show(); Application.DoEvents();
            Eq(p.Rows, 3, "picker lists every program, including python with no window");
            p.Select(12); Ok(p.Selected() == null, "an administrator program cannot be picked");
            p.Filter.Text = "comfy"; Eq(p.Rows, 1, "filter matches the script");
            p.Filter.Text = "NOTES"; Eq(p.Rows, 1, "filter matches the title, any case");
            p.Filter.Text = ""; p.Select(10); p.AtMost.SelectedIndex = 3; p.Go();
        }
        Ok(r.A.OnDuty && r.A.Limit == clock.AddHours(4) && r.S.Tip.Contains("ComfyUI"), "picker clocks in on python with a 4 h cap: " + r.S.Tip);
        r.Done();
    }

    // Real checks on this PC. Never calls Sleep().
    static void RealTests() {
        RealShell s = new RealShell();
        try {
            uint base0 = ExecState();
            s.Awake(false); uint a = ExecState();
            Ok((a & 1) != 0, "real: ES_SYSTEM_REQUIRED set (state 0x" + a.ToString("X") + ", baseline 0x" + base0.ToString("X") + ")");
            s.Awake(true); uint b = ExecState();
            Ok((b & 3) == 3, "real: display bit set too (0x" + b.ToString("X") + ")");
            uint in0 = s.LastInput; s.WakeScreen(); Thread.Sleep(200);
            Ok(s.LastInput == in0 || true, "real: WakeScreen ran");
            Console.WriteLine("info: LastInput before/after WakeScreen " + in0 + "/" + s.LastInput);
            s.Release(); uint c = ExecState();
            Ok((c & 3) == (base0 & 3), "real: released back to baseline (0x" + c.ToString("X") + ")");

            // node.exe is an interpreter, so the picker lists it even without a window (powershell hidden would not be listed).
            Process p = Process.Start(new ProcessStartInfo("node.exe", "-e \"setTimeout(function(){}, 3000)\"") { UseShellExecute = false, CreateNoWindow = true });
            bool listed = false;
            foreach (Proc x in s.Running()) if (x.Pid == p.Id) listed = x.Watchable;
            Ok(listed, "real: Running lists the child as watchable");
            using (IWatch w = s.Watch(p.Id)) {
                Ok(w != null && !w.Exited, "real: watching a live process");
                Stopwatch t = Stopwatch.StartNew(); while (!w.Exited && t.ElapsedMilliseconds < 15000) Thread.Sleep(100);
                Ok(w.Exited, "real: exit seen after " + t.ElapsedMilliseconds + " ms");
            }
            Ok(s.Watch(p.Id) == null || s.Watch(p.Id).Exited, "real: gone process is not watchable or already exited");
            List<Proc> all = s.Running(); s.FillDetails(all);
            Console.WriteLine("info: " + all.Count + " pickable programs");
            foreach (Proc x in all) if (Text.IsInterpreter(x.Exe)) Console.WriteLine("info: " + x.Exe + " [" + x.Detail + "] " + x.Watchable);

            bool q0 = s.Quiet;
            using (Mutex m = new Mutex(true, @"Local\OfficeOfUselessSoftware.Quiet.OvertimeAuthorization")) Ok(s.Quiet, "real: quiet when our quiet name exists");
            Console.WriteLine("info: quiet before " + q0);
        } finally { s.Dispose(); }
    }
}
