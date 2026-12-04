using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

// "Clock in until a program closes...": pick one running program. Titles and command lines are only shown here, never saved.
public class Picker : Form {
    static readonly int[] Hours = { 0, 1, 2, 4, 8, 12, 24 };
    readonly App app; readonly List<Proc> all;
    public readonly TextBox Filter = new TextBox(); public readonly ListView List = new ListView(); public readonly ComboBox AtMost = new ComboBox();
    readonly Button ok = new Button(), cancel = new Button();

    public Picker(App a) {
        app = a; all = a.Shell.Running();
        Text = "Overtime Authorization: until a program closes"; StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(720, 420); MinimumSize = new Size(520, 300);
        ShowIcon = false; MaximizeBox = false; MinimizeBox = false;
        Label top = new Label(); top.Text = "Overtime ends when this program closes. It watches this one program only: if it hands its work to another program, pick that one.";
        top.Dock = DockStyle.Top; top.Height = 40; top.Padding = new Padding(8, 8, 8, 0);
        Panel fp = new Panel(); fp.Dock = DockStyle.Top; fp.Height = 30; fp.Padding = new Padding(8, 3, 8, 3);
        Label fl = new Label(); fl.Text = "Filter:"; fl.AutoSize = true; fl.Dock = DockStyle.Left; fl.Padding = new Padding(0, 4, 4, 0);
        Filter.Dock = DockStyle.Fill; Filter.TextChanged += delegate { Fill(); };
        fp.Controls.Add(Filter); fp.Controls.Add(fl);
        List.View = View.Details; List.FullRowSelect = true; List.MultiSelect = false; List.HideSelection = false; List.Dock = DockStyle.Fill;
        List.Columns.Add("Program", 130); List.Columns.Add("Window", 260); List.Columns.Add("Script", 200); List.Columns.Add("PID", 60);
        List.SelectedIndexChanged += delegate { ok.Enabled = Selected() != null; };
        List.DoubleClick += delegate { Go(); };
        Panel bp = new Panel(); bp.Dock = DockStyle.Bottom; bp.Height = 44; bp.Padding = new Padding(8);
        Label al = new Label(); al.Text = "and at most:"; al.AutoSize = true; al.Location = new Point(8, 13);
        AtMost.DropDownStyle = ComboBoxStyle.DropDownList; AtMost.Location = new Point(90, 10); AtMost.Width = 110;
        foreach (int h in Hours) AtMost.Items.Add(h == 0 ? "no time limit" : h + (h == 1 ? " hour" : " hours"));
        AtMost.SelectedIndex = 0;
        ok.Text = "Clock in"; ok.Enabled = false; ok.Anchor = AnchorStyles.Right | AnchorStyles.Top; ok.Size = new Size(90, 28); ok.Location = new Point(ClientSize.Width - 196, 8); ok.Click += delegate { Go(); };
        cancel.Text = "Cancel"; cancel.Anchor = AnchorStyles.Right | AnchorStyles.Top; cancel.Size = new Size(90, 28); cancel.Location = new Point(ClientSize.Width - 98, 8); cancel.Click += delegate { Close(); };
        bp.Controls.Add(al); bp.Controls.Add(AtMost); bp.Controls.Add(ok); bp.Controls.Add(cancel);
        Controls.Add(List); Controls.Add(fp); Controls.Add(top); Controls.Add(bp);
        AcceptButton = ok; CancelButton = cancel;
        Fill();
        // Command lines come from WMI, which can take a second or two: the list shows first and fills in.
        Thread t = new Thread(delegate() {
            try { a.Shell.FillDetails(all); if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)Fill); } catch (Exception) { }
        });
        t.IsBackground = true;
        bool started = false;
        HandleCreated += delegate { if (!started) { started = true; t.Start(); } };
    }

    public void Fill() {
        string f = Filter.Text.Trim().ToLowerInvariant(); Proc keep = Selected();
        List.BeginUpdate(); List.Items.Clear();
        foreach (Proc p in all) {
            string title = p.Title ?? "", detail = p.Detail ?? "";
            if (f.Length > 0 && (p.Exe + " " + title + " " + detail + " " + p.Pid).ToLowerInvariant().IndexOf(f) < 0) continue;
            ListViewItem i = new ListViewItem(new[] { p.Exe, p.Watchable ? title : title + " (runs as administrator, cannot be watched)", detail, p.Pid.ToString() });
            i.Tag = p; if (!p.Watchable) i.ForeColor = SystemColors.GrayText;
            List.Items.Add(i);
            if (keep != null && keep.Pid == p.Pid) i.Selected = true;
        }
        List.EndUpdate();
        ok.Enabled = Selected() != null;
    }

    public Proc Selected() {
        if (List.SelectedItems.Count == 0) return null;
        Proc p = List.SelectedItems[0].Tag as Proc;
        return p != null && p.Watchable ? p : null;
    }
    public void Select(int pid) { foreach (ListViewItem i in List.Items) i.Selected = ((Proc)i.Tag).Pid == pid; }
    public int Rows { get { return List.Items.Count; } }

    public void Go() {
        Proc p = Selected(); if (p == null) return;
        int h = Hours[Math.Max(0, AtMost.SelectedIndex)];
        Close();
        app.ClockIn(h, p);
    }
}
