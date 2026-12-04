using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static partial class Tests {
    static int passes, fails, dirs; static string root;
    static void Ok(bool b, string what) { if (b) passes++; else { fails++; Console.WriteLine("FAIL " + what); } }
    static void Eq(object a, object b, string what) { Ok(object.Equals(a, b), what + " (got " + a + ", want " + b + ")"); }
    static string NewDir() { return Path.Combine(root, "s" + (++dirs)); }

    [STAThread]
    static int Main(string[] args) {
        root = Path.Combine(Path.GetTempPath(), "overtime_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try {
            bool real = Array.IndexOf(args, "/real") >= 0;
            if (real) RealTests();
            else {
                SettingsTests(); TextTests();
                foreach (Action a in Later) a();
            }
        } catch (Exception e) { fails++; Console.WriteLine("CRASH " + e); }
        try { Directory.Delete(root, true); } catch (Exception) { }
        Console.WriteLine(passes + " passed, " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
    // Later tasks add their test groups here.
    static readonly List<Action> Later = new List<Action>();

    static void SettingsTests() {
        string d = NewDir();
        Settings s = Settings.Load(d);
        Eq(s.LastHours, 0, "default: until I clock out"); Ok(!s.ScreenOn && !s.SleepWhenDone && !s.Mute, "default ticks off");
        s.LastHours = 4; s.ScreenOn = true; s.SleepWhenDone = true; s.Mute = true; s.Slip = 42; s.MinutesLogged = 12345; s.Save();
        Settings t = Settings.Load(d);
        Ok(t.LastHours == 4 && t.ScreenOn && t.SleepWhenDone && t.Mute && t.Slip == 42 && t.MinutesLogged == 12345, "SettingsRoundTrip");
        Ok(!File.Exists(Path.Combine(d, "settings.txt.tmp")), "no temp file left");
        // SettingsCorrupt
        File.WriteAllText(Path.Combine(d, "settings.txt"), "hours=7\r\nslip=-3\r\nminutes=abc\r\n\0\0garbage\r\nscreen=1\r\n=\r\n");
        Settings c = Settings.Load(d);
        Ok(c.LastHours == 0 && c.Slip == 0 && c.MinutesLogged == 0 && c.ScreenOn, "SettingsCorrupt: bad values ignored, good kept");
        Settings m = Settings.Load(Path.Combine(d, "missing", "deeper"));
        Ok(m.LastHours == 0, "missing folder gives defaults"); m.Save(); Ok(File.Exists(Path.Combine(d, "missing", "deeper", "settings.txt")), "save creates folder");
    }

    static void TextTests() {
        Eq(Text.Detail("python.exe", "\"C:\\x\\python.exe\" -s D:\\ComfyUI\\main.py --listen"), "ComfyUI\\main.py", "Detail comfy");
        Eq(Text.Detail("python.exe", "python -m uvicorn app:main"), "uvicorn", "Detail -m");
        Eq(Text.Detail("pythonw.exe", "pythonw.exe -X utf8 \"C:\\My Apps\\tts\\run.pyw\""), "tts\\run.pyw", "Detail quoted with space, -X value skipped");
        Eq(Text.Detail("node.exe", "node --max-old-space-size=4096 server.js"), "server.js", "Detail node");
        Eq(Text.Detail("java.exe", "java -Xmx4g -jar D:\\mc\\server.jar nogui"), "mc\\server.jar", "Detail java jar");
        Eq(Text.Detail("python3.11.exe", "python3.11.exe tool"), "tool", "Detail first plain argument");
        Eq(Text.Detail("notepad.exe", "notepad.exe C:\\a.txt"), "", "Detail: not an interpreter");
        Eq(Text.Detail("python.exe", null), "", "Detail: no command line");
        Eq(Text.Detail("python.exe", "python.exe"), "", "Detail: no arguments");
        Ok(Text.IsInterpreter("Python.EXE") && Text.IsInterpreter("pythonw3.exe") && Text.IsInterpreter("ffmpeg.exe") && !Text.IsInterpreter("explorer.exe"), "IsInterpreter");
        Eq(Text.Duration(new TimeSpan(3, 12, 40)), "3 h 12 m", "Duration h m");
        Eq(Text.Duration(TimeSpan.FromMinutes(45)), "45 m", "Duration m");
        Eq(Text.Duration(TimeSpan.FromSeconds(20)), "0 m", "Duration under a minute");
        Eq(Text.Duration(TimeSpan.FromHours(30)), "30 h 0 m", "Duration over a day");
        string tail = new string('x', 200);
        string tip = Text.Tip("On overtime 1 h 23 m. Ends when python.exe ({0}) closes", tail);
        Ok(tip.Length <= 63 && tip.StartsWith("On overtime 1 h 23 m.") && tip.Contains("..."), "Tip shortens the part first: " + tip);
        Eq(Text.Tip("Short {0}", "ok"), "Short ok", "Tip unchanged when it fits");
        Ok(Text.Tip(new string('y', 100) + "{0}", "z").Length <= 63, "Tip cuts a long head too");
        Eq(Text.Short("D:\\a\\b\\c.py"), "b\\c.py", "Short");
        Eq(Text.Short("c.py"), "c.py", "Short single");
        string longLine = "Internal Affairs has been notified of this utility and a very long path D:\\averyveryveryverylongfoldername\\withoutspaces.py";
        string[] wr = Pictures.Wrap(new[] { longLine, "short" }, 300, 1f);
        Ok(wr.Length >= 3 && wr[wr.Length - 1] == "short", "Wrap splits a long line onto more ruled lines");
        Ok(string.Join("", wr).Replace(" ", "") == (longLine + "short").Replace(" ", ""), "Wrap loses no text");
        Bitmap slip = Pictures.Slip("FORM 8-OT, No. 0001", new[] { longLine }, null, 1f), one = Pictures.Slip("FORM 8-OT, No. 0001", new[] { "x" }, null, 1f);
        Ok(slip.Height > one.Height, "a wrapped slip is taller"); slip.Dispose(); one.Dispose();
    }
}
