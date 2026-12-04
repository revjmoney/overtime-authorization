using System;
using System.Drawing;
using System.Windows.Forms;

// A slip of paper in the corner. Topmost, never takes focus or the keyboard; a click dismisses it.
public class Card : Form {
    public event Action Clicked;
    public Card() {
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false;
        DoubleBuffered = true; BackgroundImageLayout = ImageLayout.None; Cursor = Cursors.Hand;
        Location = new Point(-32000, -32000);
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        // Topmost through the style bit only: setting TopMost would reposition the window without NOACTIVATE.
        get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80 | 0x8; return cp; }   // NOACTIVATE | TOOLWINDOW | TOPMOST
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }   // WM_MOUSEACTIVATE: MA_NOACTIVATE, a click never steals focus
        base.WndProc(ref m);
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Action c = Clicked; if (c != null) c(); }
    public void Present(Bitmap b, Point at) {
        Image old = BackgroundImage; BackgroundImage = b;
        Bounds = new Rectangle(at, b.Size);
        if (old != null) old.Dispose();
        Invalidate();
        if (!Visible) Show();
    }
    protected override void Dispose(bool disposing) {
        if (disposing && BackgroundImage != null) { Image i = BackgroundImage; BackgroundImage = null; i.Dispose(); }
        base.Dispose(disposing);
    }
}
