using System;
using System.IO;

// Everything Overtime Authorization remembers. Nothing about which programs were watched.
public class Settings {
    public int LastHours;   // 0 = until I clock out, else 1, 2, 4 or 8
    public bool ScreenOn, SleepWhenDone, Mute;
    public int Slip; public long MinutesLogged;
    string path;

    public static bool ValidHours(int h) { return h == 0 || h == 1 || h == 2 || h == 4 || h == 8; }

    public static Settings Load(string dir) {
        Settings s = new Settings(); s.path = Path.Combine(dir, "settings.txt");
        try {
            if (File.Exists(s.path)) foreach (string line in File.ReadAllLines(s.path)) {
                int i = line.IndexOf('='); if (i <= 0) continue;
                string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim(); int n; long l;
                if (k == "hours") { if (int.TryParse(v, out n) && ValidHours(n)) s.LastHours = n; }
                else if (k == "screen") s.ScreenOn = v == "1";
                else if (k == "sleep") s.SleepWhenDone = v == "1";
                else if (k == "mute") s.Mute = v == "1";
                else if (k == "slip") { if (int.TryParse(v, out n) && n >= 0) s.Slip = n; }
                else if (k == "minutes") { if (long.TryParse(v, out l) && l >= 0) s.MinutesLogged = l; }
            }
        } catch (Exception) { }
        return s;
    }

    // Written to a temp file first, then swapped in, so a crash never leaves half a file.
    public void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, "hours=" + LastHours + "\r\nscreen=" + (ScreenOn ? 1 : 0) + "\r\nsleep=" + (SleepWhenDone ? 1 : 0) +
                "\r\nmute=" + (Mute ? 1 : 0) + "\r\nslip=" + Slip + "\r\nminutes=" + MinutesLogged + "\r\n");
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        } catch (Exception) { }
    }
}
