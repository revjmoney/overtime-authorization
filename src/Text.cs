using System;
using System.Collections.Generic;
using System.Text;

public static class Text {
    // Programs that run someone else's script: the script tells them apart.
    public static bool IsInterpreter(string exe) {
        if (exe == null) return false;
        string e = exe.ToLowerInvariant();
        return e.StartsWith("python") || e == "node.exe" || e == "java.exe" || e == "javaw.exe" || e == "ffmpeg.exe";
    }

    // The script or module an interpreter is running, shortened to its last two path parts. "" if none.
    public static string Detail(string exe, string cmdline) {
        if (!IsInterpreter(exe) || string.IsNullOrEmpty(cmdline)) return "";
        List<string> t = Split(cmdline); if (t.Count < 2) return "";
        string plain = null;
        for (int i = 1; i < t.Count; i++) {
            string a = t[i], low = a.ToLowerInvariant();
            if (a == "-m" && i + 1 < t.Count) return t[i + 1];
            if (a == "-c") return "";
            if (a == "-X" || a == "-W" || a == "-cp" || a == "-classpath" || a == "-i") { i++; continue; }
            if (a == "-jar" && i + 1 < t.Count) return Short(t[i + 1]);
            if (a.StartsWith("-")) continue;
            if (low.EndsWith(".py") || low.EndsWith(".pyw") || low.EndsWith(".js") || low.EndsWith(".mjs") || low.EndsWith(".jar")) return Short(a);
            if (plain == null) plain = a;
        }
        return plain == null ? "" : Short(plain);
    }

    static List<string> Split(string s) {
        List<string> l = new List<string>(); StringBuilder b = new StringBuilder(); bool q = false, any = false;
        foreach (char c in s) {
            if (c == '"') { q = !q; any = true; continue; }
            if (!q && char.IsWhiteSpace(c)) { if (any || b.Length > 0) l.Add(b.ToString()); b.Clear(); any = false; continue; }
            b.Append(c);
        }
        if (any || b.Length > 0) l.Add(b.ToString());
        return l;
    }

    public static string Short(string path) {
        string[] p = path.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length == 0) return "";
        return p.Length == 1 ? p[0] : p[p.Length - 2] + "\\" + p[p.Length - 1];
    }

    public static string Duration(TimeSpan t) {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        int h = (int)t.TotalHours, m = t.Minutes;
        return h > 0 ? h + " h " + m + " m" : m + " m";
    }

    // Tray tooltips are limited to 63 characters: the part shrinks first ("..." in front), then the whole line.
    public const int TipMax = 63;
    public static string Tip(string format, string part) {
        string s = string.Format(format, part);
        if (s.Length <= TipMax) return s;
        int room = TipMax - (s.Length - part.Length) - 3;
        if (room > 0) return string.Format(format, "..." + part.Substring(part.Length - room));
        s = string.Format(format, "");
        return s.Length <= TipMax ? s : s.Substring(0, TipMax);
    }
}
