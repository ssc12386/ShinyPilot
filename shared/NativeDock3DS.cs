using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Unified native Azahar Qt window docking & bounds memory for Gen 6 and Gen 7.
// Per spec:
// - Default position is LEFT of Shiny Pilot on first launch.
// - Remembers and restores last user window size & position across restarts (clamped to visible monitors).
// - Never forces/binds position after initial placement; user may freely move, resize, minimize, maximize, fullscreen.
internal sealed class NativeDock3DS {
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);

    const uint SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010, SwpShowWindow = 0x0040;
    const int SwRestore = 9, SwShow = 5;

    IntPtr dockedHandle = IntPtr.Zero;
    string boundsKey = "Gen7";
    Rectangle lastKnown;

    internal void Reset() {
        SaveLastKnown();
        dockedHandle = IntPtr.Zero;
        lastKnown = Rectangle.Empty;
    }

    internal void SaveLastKnown() {
        if (lastKnown.Width >= 200 && lastKnown.Height >= 180)
            UnifiedSettings.SaveWindowRect(boundsKey, lastKnown);
    }

    internal void Follow(Form tool, NativeLink3DS link, int generation = 7) {
        if (tool == null || tool.IsDisposed || link == null) return;
        boundsKey = generation == 6 ? "Gen6" : "Gen7";
        IntPtr w = link.Window;
        if (w == IntPtr.Zero || !IsWindow(w) || !IsWindowVisible(w)) return;

        // Track current bounds while not minimized/maximized so we remember user placement on close.
        if (!IsIconic(w) && !IsZoomed(w)) {
            RECT cur;
            if (GetWindowRect(w, out cur)) {
                int cw = cur.Right - cur.Left, ch = cur.Bottom - cur.Top;
                if (cw >= 200 && ch >= 180) lastKnown = new Rectangle(cur.Left, cur.Top, cw, ch);
            }
        }

        if (w == dockedHandle) return;
        dockedHandle = w;
        PlaceInitial(tool, w);
    }

    void PlaceInitial(Form tool, IntPtr w) {
        if (IsIconic(w) || IsZoomed(w)) return;
        RECT g;
        if (!GetWindowRect(w, out g)) return;
        int gw = Math.Max(420, g.Right - g.Left);
        int gh = Math.Max(480, g.Bottom - g.Top);

        // Priority 1: Restore last saved position & size (clamped to visible monitors)
        var saved = UnifiedSettings.LoadWindowRect(boundsKey);
        if (saved.HasValue) {
            var r = saved.Value;
            SetWindowPos(w, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, SwpNoZOrder | SwpNoActivate | SwpShowWindow);
            lastKnown = r;
            return;
        }

        // Priority 2: Default to LEFT of Shiny Pilot tool window (never overlapping; fallback right if no space left)
        var area = Screen.FromControl(tool).WorkingArea;
        var t = tool.Bounds;
        int gx = t.Left - gw - 6;
        int gy = Math.Max(area.Top, Math.Min(t.Top, area.Bottom - gh));
        if (gx < area.Left) {
            // Nudge tool right if both fit side-by-side on the screen with emulator on the LEFT
            int totalW = gw + 6 + t.Width;
            if (totalW <= area.Width) {
                gx = area.Left;
                int newToolX = Math.Min(area.Right - t.Width, gx + gw + 6);
                if (newToolX != t.Left && tool.WindowState == FormWindowState.Normal)
                    tool.Location = new Point(newToolX, t.Top);
            } else {
                gx = area.Left;
            }
        }
        gx = Math.Max(area.Left, Math.Min(gx, area.Right - gw));
        SetWindowPos(w, IntPtr.Zero, gx, gy, gw, gh, SwpNoZOrder | SwpNoActivate | SwpShowWindow);
        lastKnown = new Rectangle(gx, gy, gw, gh);
    }

    internal void Show(Form tool, NativeLink3DS link, int generation = 7) {
        if (link == null) return;
        boundsKey = generation == 6 ? "Gen6" : "Gen7";
        IntPtr w = link.Window;
        if (w == IntPtr.Zero || !IsWindow(w)) return;
        if (IsIconic(w)) ShowWindow(w, SwRestore);
        else ShowWindow(w, SwShow);
        if (w != dockedHandle && tool != null && !tool.IsDisposed) {
            dockedHandle = w;
            PlaceInitial(tool, w);
        }
        SetForegroundWindow(w);
    }
}
