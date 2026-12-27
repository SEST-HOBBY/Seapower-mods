using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Sest.RuntimeFixes;

// The browser window that shows the gallery, for players with two or more
// screens: a browser opens on the screen it was last on, which may be the one
// the game fills. Only a window whose title is the gallery's is touched, and
// only when it stands on the game's screen; it then goes to the next screen,
// once for each time the gallery is opened. Windows only; anything missing or
// going wrong leaves the browser where it is.
internal static class GalleryWindow
{
    private const int Wait = 250, Rounds = 80;   // looked for during 20 seconds: a browser may have to start first
    private static readonly object gate = new object();
    private static int asked;

    private delegate bool EachMonitor(IntPtr monitor, IntPtr context, IntPtr box, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Info { internal int Size; internal GalleryLinkRules.Box Screen, Work; internal uint Flags; }

    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr parent);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint which);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out GalleryLinkRules.Box box);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int how);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint otherwise);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr context, IntPtr clip, EachMonitor each, IntPtr data);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref Info info);

    private const uint Next = 2, Nearest = 2, OrderAndFocusKeptAsync = 0x4 | 0x10 | 0x4000;
    private const int Restore = 9, Maximise = 3;

    // The game's screen, asked for before the browser comes up: a game in full
    // screen of its own is put away as soon as it loses the focus.
    internal static IntPtr GameScreen()
    {
        IntPtr game = GetActiveWindow();
        return game == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(game, Nearest);
    }

    // The gallery is the page in front in some browser window: that window is
    // brought up again, so that each click does not add another tab.
    internal static bool BringUp()
    {
        IntPtr window = Find();
        if (window == IntPtr.Zero) return false;
        if (IsIconic(window)) ShowWindowAsync(window, Restore);
        return SetForegroundWindow(window);
    }

    // On a thread of its own: the game stands still while the browser has the
    // focus, unless the player has set it to run in the background.
    internal static void KeepOff(IntPtr gameScreen)
    {
        if (gameScreen == IntPtr.Zero) return;
        List<IntPtr> screens = Screens();
        int at = screens.IndexOf(gameScreen);
        if (at < 0 || screens.Count < 2) return;
        IntPtr other = screens[(at + 1) % screens.Count];
        int mine = Interlocked.Increment(ref asked);
        new Thread(() => Follow(mine, gameScreen, other)) { IsBackground = true, Name = "MNO gallery window" }.Start();
    }

    private static void Follow(int mine, IntPtr gameScreen, IntPtr other)
    {
        try
        {
            for (int i = 0; i < Rounds && mine == Volatile.Read(ref asked); i++)
            {
                IntPtr window = Find();
                if (window == IntPtr.Zero || IsIconic(window)) { Thread.Sleep(Wait); continue; }
                lock (gate) Move(window, gameScreen, other);
                return;
            }
        }
        catch (Exception ex) { Api.LogFailure("the gallery's window stays where the browser opened it", ex); }
    }

    private static void Move(IntPtr window, IntPtr gameScreen, IntPtr other)
    {
        if (MonitorFromWindow(window, Nearest) != gameScreen) return;
        bool full = IsZoomed(window);
        if (full) { ShowWindowAsync(window, Restore); Thread.Sleep(Wait); }
        if (!GetWindowRect(window, out var box)) return;
        var place = GalleryLinkRules.Moved(box, Work(gameScreen), Work(other));
        SetWindowPos(window, IntPtr.Zero, place.Left, place.Top, place.Width, place.Height, OrderAndFocusKeptAsync);
        if (full) { Thread.Sleep(Wait); ShowWindowAsync(window, Maximise); }
        Api.Log("the gallery's browser window was moved off the game's screen (GalleryScreen=0 leaves it)");
    }

    private static IntPtr Find()
    {
        var title = new StringBuilder(256);
        IntPtr window = GetTopWindow(IntPtr.Zero);
        // The order of the windows can change while it is read, so the walk has an end.
        for (int i = 0; i < 5000 && window != IntPtr.Zero; i++, window = GetWindow(window, Next))
        {
            if (!IsWindowVisible(window)) continue;
            title.Length = 0;
            if (GetWindowText(window, title, title.Capacity) > 0 && GalleryLinkRules.IsPage(title.ToString())) return window;
        }
        return IntPtr.Zero;
    }

    private static List<IntPtr> Screens()
    {
        var found = new List<IntPtr>();
        EachMonitor each = (monitor, context, box, data) => { found.Add(monitor); return true; };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, each, IntPtr.Zero);
        GC.KeepAlive(each);
        return found;
    }

    private static GalleryLinkRules.Box Work(IntPtr screen)
    {
        var info = new Info { Size = Marshal.SizeOf(typeof(Info)) };
        if (!GetMonitorInfo(screen, ref info)) throw new InvalidOperationException("a screen's size could not be read");
        return info.Work;
    }
}
