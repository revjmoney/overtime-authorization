using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Every picture is drawn here in code: tray clocks and Doris's paperwork.
public static class Pictures {
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    static readonly Color Paper = Color.FromArgb(246, 240, 222), Rule = Color.FromArgb(190, 205, 228), Ink = Color.FromArgb(38, 38, 52), Red = Color.FromArgb(196, 36, 36);

    // A punch clock. Off duty: gray. On overtime: amber with OT.
    // Off duty: the icon in gray. On overtime: full color with a red light.
    public static Icon Clock(bool onDuty) {
        return OfficeIcon.Tray(!onDuty, onDuty ? (Action<Graphics, int>)delegate(Graphics g, int n) { OfficeIcon.Dot(g, n, Red, false, false); } : null);
    }

    // Form 8-OT: header, typed lines, and optionally a rubber stamp at an angle.
    public static Bitmap Slip(string header, string[] given, string stamp, float scale) {
        int w = (int)(330 * scale), lh = (int)(18 * scale), top = (int)(46 * scale);
        string[] lines = Wrap(given, w - 36 * scale, scale);
        int h = top + lh * Math.Max(lines.Length, 1) + (int)((stamp != null ? 54 : 16) * scale);
        Bitmap b = new Bitmap(w, h);
        using (Graphics g = Graphics.FromImage(b)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Paper);
            using (Pen rule = new Pen(Rule, 1)) for (int y = top + lh - 2; y < h - 4; y += lh) g.DrawLine(rule, 8 * scale, y, w - 8 * scale, y);
            using (Pen m = new Pen(Color.FromArgb(220, 150, 150), 1)) g.DrawLine(m, 22 * scale, 0, 22 * scale, h);
            using (Pen e = new Pen(Color.FromArgb(120, 110, 90), Math.Max(1, scale))) g.DrawRectangle(e, 0, 0, w - 1, h - 1);
            using (Font small = new Font("Arial", 7.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("THE OFFICE OF USELESS SOFTWARE  ·  OVERTIME AUTHORIZATION", small, Brushes.DimGray, 28 * scale, 7 * scale);
            using (Font hf = new Font("Courier New", 14f * scale, FontStyle.Bold, GraphicsUnit.Pixel)) using (SolidBrush ink = new SolidBrush(Ink))
                g.DrawString(header, hf, ink, 28 * scale, 20 * scale);
            using (Font tf = new Font("Courier New", 11.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel)) using (SolidBrush ink = new SolidBrush(Ink))
                for (int i = 0; i < lines.Length; i++) g.DrawString(lines[i], tf, ink, new RectangleF(28 * scale, top + i * lh, w - 36 * scale, lh + 2), StringFormat.GenericTypographic);
            if (stamp != null) Stamp(g, stamp, new PointF(w - 150 * scale, h - 30 * scale), scale);
        }
        return b;
    }

    // Long lines continue on the next ruled line, broken at spaces (or anywhere, for a long path).
    public static string[] Wrap(string[] lines, float width, float scale) {
        List<string> o = new List<string>();
        using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b)) using (Font tf = new Font("Courier New", 11.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel)) {
            foreach (string line in lines) {
                string rest = line ?? "";
                while (rest.Length > 0 && g.MeasureString(rest, tf, int.MaxValue, StringFormat.GenericTypographic).Width > width) {
                    int cut = rest.Length - 1;
                    while (cut > 1 && g.MeasureString(rest.Substring(0, cut), tf, int.MaxValue, StringFormat.GenericTypographic).Width > width) cut--;
                    int sp = rest.LastIndexOf(' ', cut);
                    if (sp > cut / 2) cut = sp;
                    o.Add(rest.Substring(0, cut).TrimEnd()); rest = "  " + rest.Substring(cut).TrimStart();
                }
                o.Add(rest);
            }
        }
        return o.ToArray();
    }

    static void Stamp(Graphics g, string text, PointF center, float scale) {
        GraphicsState st = g.Save();
        g.TranslateTransform(center.X, center.Y); g.RotateTransform(-7);
        using (Font f = new Font("Arial Black", 10.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel))
        using (Pen p = new Pen(Color.FromArgb(215, Red), 2.2f * scale)) using (SolidBrush r = new SolidBrush(Color.FromArgb(215, Red))) {
            string[] parts = text.Split('\n'); float lh = 13 * scale, wmax = 0;
            foreach (string s in parts) wmax = Math.Max(wmax, g.MeasureString(s, f).Width);
            float bw = wmax + 14 * scale, bh = lh * parts.Length + 10 * scale;
            g.DrawRectangle(p, -bw / 2, -bh / 2, bw, bh);
            using (Pen thin = new Pen(Color.FromArgb(180, Red), 1)) g.DrawRectangle(thin, -bw / 2 + 3 * scale, -bh / 2 + 3 * scale, bw - 6 * scale, bh - 6 * scale);
            for (int i = 0; i < parts.Length; i++) {
                float tw = g.MeasureString(parts[i], f).Width;
                g.DrawString(parts[i], f, r, -tw / 2, -bh / 2 + 5 * scale + i * lh);
            }
        }
        g.Restore(st);
    }
}
