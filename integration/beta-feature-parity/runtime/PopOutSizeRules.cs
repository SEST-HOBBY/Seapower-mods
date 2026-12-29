namespace Sest.RuntimeFixes;

// How large a window of R.A.T.S. Pop-Out Windows may get (PopOutSizeLimit.cs).
// No game, no Pop-Out: checked by PopOutSizeTests.
internal static class PopOutSizeRules
{
	// A window takes the size of the picture around it when it has no size of its
	// own, or while the game or Pop-Out has it maximized.
	internal static bool Fills(float width, float height, bool gameMaximized, bool popOutMaximized)
	{
		return gameMaximized || popOutMaximized || float.IsNaN(width) || float.IsNaN(height);
	}

	// The largest size on one axis, in the window's own units: its monitor's work
	// area for a window that fills, the whole desktop for one with its own size (a
	// player may stretch it over two monitors). factor = pixels to a unit. 0 = no
	// answer, leave the window alone.
	internal static float Limit(bool fills, int monitor, int desktop, float factor)
	{
		int pixels = fills ? monitor : System.Math.Max(monitor, desktop);
		if (pixels <= 0 || !(factor > 0.01f) || float.IsInfinity(factor)) return 0f;
		return pixels / factor;
	}

	// The largest size to set. own = what the game or Pop-Out allows: only ever
	// lowered, and never below the window's smallest size.
	internal static float Allowed(float own, float limit, float smallest)
	{
		if (!(limit > 0f)) return own;
		if (smallest > limit) limit = smallest;
		return own < limit ? own : limit;
	}
}
