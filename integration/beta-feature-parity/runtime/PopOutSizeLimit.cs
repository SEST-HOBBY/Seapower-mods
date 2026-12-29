using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SeapowerUI;
using UnityEngine;

namespace Sest.RuntimeFixes;

// A window popped out with R.A.T.S. Pop-Out Windows never gets larger than the
// monitor it is on (owner, 28 Dec 2026: "games seemed to freeze loading into the
// encyclodedia"). Not yet seen to cure that freeze in the game.
//
// Pop-Out draws its windows into one picture and makes the picture 960 larger
// than the windows (FloatingBoard.LayOut and Grow, up to 16384 x 16384). The
// tactical map opens full screen, and a full-screen window takes the size of the
// picture it is in. So each made the other larger until the picture was 16384 x
// 16384 and the map 14445 x 14420, about 8.5 GB on the graphics card; every frame
// then took seconds and loading stood still. Pop-Out opens a window left popped
// out again in every battle and in the Encyclopedia.
//
// Before Pop-Out lays its windows out, each one gets a largest size: its
// monitor's work area while it fills the picture, the whole desktop while it has
// a size of its own (PopOutSizeRules.cs). The interface keeps to a largest size
// whatever else sets a window's width. Nothing of Pop-Out's is changed, and no
// size is set.
//
// Pop-Out is known by the members used here, in any version. Without it nothing
// happens; a version without them is left alone with one log line; on a fault
// the limit stops and Pop-Out acts as it does on its own.
internal static class PopOutSizeLimit
{
	internal const string HarmonyId = "io.github.sest-hobby.popout-size";

	private const string BoardType = "SeaPowerPopOut.FloatingBoard";

	private const string Retained = "popped-out windows keep the size Pop-Out gives them";

	private sealed class Held
	{
		internal float OwnWidth, OwnHeight, Width = float.NaN, Height = float.NaN;
	}

	private static readonly ConditionalWeakTable<Window, Held> held = new ConditionalWeakTable<Window, Held>();

	private static readonly HashSet<string> told = new HashSet<string>();

	private static FieldInfo windows, scale, window, zoom, place, kind, texture;

	private static int pictureWidth, pictureHeight;

	private static PropertyInfo maximized;

	private static bool waiting, stopped;

	private static double nextBind;

	private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

	// Now if Pop-Out is loaded, else when its assembly loads, with
	// GameMain.Update every 2 s as the fallback.
	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("pop-out size limit: switched off (PopOutSizeLimit=0); " + Retained);
			return;
		}
		waiting = true;
		try
		{
			if (TryBind()) return;
			AppDomain.CurrentDomain.AssemblyLoad += Loaded;
		}
		catch (Exception error)
		{
			Fail(error);
			return;
		}
		try
		{
			Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(PopOutSizeLimit), nameof(Poll), HarmonyId + ".bootstrap");
		}
		catch (Exception error) { Api.LogFailure("pop-out size limit: no second look for Pop-Out in the menu", error); }
	}

	private static void Loaded(object sender, AssemblyLoadEventArgs args)
	{
		if (!waiting || args.LoadedAssembly.GetName().Name != "SeaPowerPopOut") return;
		// A fault here is not the last word: Poll tries again in the menu.
		try { Bind(args.LoadedAssembly); }
		catch (Exception) { nextBind = 0; }
	}

	internal static void Poll()
	{
		if (!waiting || Now < nextBind) return;
		nextBind = Now + 2;
		try { TryBind(); }
		catch (Exception error) { Fail(error); }
	}

	private static bool TryBind()
	{
		Assembly popOut = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SeaPowerPopOut");
		if (popOut == null) return false;
		Bind(popOut);
		return true;
	}

	internal static void Bind(Assembly popOut)
	{
		Type board = Api.Type(popOut, BoardType);
		Type floating = Api.Type(popOut, "SeaPowerPopOut.FloatingWindow");
		windows = Field(board, "windows", typeof(IEnumerable));
		scale = Field(board, "scale", typeof(float));
		window = Field(floating, "Window", typeof(Window));
		zoom = Field(floating, "Zoom", typeof(float));
		place = Field(floating, "Place", typeof(Vector2Int));
		kind = Field(floating, "Kind", typeof(string));
		texture = board.GetField("texture", Api.All); // Only told in the log: may be missing.
		maximized = floating.GetProperty("Maximized", Api.All);
		if (maximized == null || maximized.PropertyType != typeof(bool)) throw new MissingMemberException(floating.FullName, "Maximized");
		Api.Hooks(Api.Method(board, "LayOut", typeof(void)), typeof(PopOutSizeLimit), nameof(Before), null, HarmonyId);
		waiting = false;
		AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
		Api.Log("pop-out size limit installed: a popped-out window gets no larger than its monitor, or the desktop if it has a size of its own");
	}

	private static FieldInfo Field(Type owner, string name, Type type)
	{
		FieldInfo field = owner.GetField(name, Api.All);
		if (field == null || !type.IsAssignableFrom(field.FieldType)) throw new MissingFieldException(owner.FullName, name);
		return field;
	}

	private static void Fail(Exception error)
	{
		waiting = false;
		stopped = true;
		AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
		Api.LogFailure("pop-out size limit off; " + Retained, error);
	}

	// Prefix on FloatingBoard.LayOut, which Pop-Out runs once a frame before it
	// makes the picture larger. Pop-Out's own step always follows.
	internal static void Before(object __instance)
	{
		if (stopped) return;
		try
		{
			float boardScale = (float)scale.GetValue(__instance);
			foreach (object floating in (IEnumerable)windows.GetValue(__instance)) Hold(floating, boardScale);
			TellPicture(texture?.GetValue(__instance) as RenderTexture);
		}
		catch (Exception error) { Fail(error); }
	}

	// One line each time the picture gets another size: its size is what filled
	// the graphics card on 28 December 2026.
	private static void TellPicture(RenderTexture picture)
	{
		if (ReferenceEquals(picture, null) || picture == null) return;
		int width = picture.width, height = picture.height;
		if (width == pictureWidth && height == pictureHeight) return;
		pictureWidth = width;
		pictureHeight = height;
		Api.Log("pop-out size limit: Pop-Out's picture is " + width + " x " + height);
	}

	private static void Hold(object floating, float boardScale)
	{
		var target = (Window)window.GetValue(floating);
		if (target == null) return;
		var at = (Vector2Int)place.GetValue(floating);
		if (!Screens(at.x, at.y, out int monitorWidth, out int monitorHeight, out int desktopWidth, out int desktopHeight)) return;
		bool fills = PopOutSizeRules.Fills(target.Width, target.Height, target.Maximized, (bool)maximized.GetValue(floating, null));
		float factor = boardScale * (float)zoom.GetValue(floating);
		Held own = held.GetOrCreateValue(target);
		// A largest size that is not the one set here is the game's or Pop-Out's.
		float now = target.MaxWidth;
		if (now != own.Width) own.OwnWidth = now;
		float width = PopOutSizeRules.Allowed(own.OwnWidth, PopOutSizeRules.Limit(fills, monitorWidth, desktopWidth, factor), target.MinWidth);
		if (now != width) target.MaxWidth = width;
		own.Width = width;
		now = target.MaxHeight;
		if (now != own.Height) own.OwnHeight = now;
		float height = PopOutSizeRules.Allowed(own.OwnHeight, PopOutSizeRules.Limit(fills, monitorHeight, desktopHeight, factor), target.MinHeight);
		if (now != height) target.MaxHeight = height;
		own.Height = height;
		if (!fills) return;
		string name = (string)kind.GetValue(floating) ?? "";
		if (told.Add(name)) Api.Log("pop-out size limit: " + name + " fills its picture; held to its monitor, " + monitorWidth + " x " + monitorHeight);
	}

	// Pixel sizes of the work area of the monitor nearest to a point, and of the
	// whole desktop. The tests put their own here.
	internal delegate bool ScreenSizes(int x, int y, out int monitorWidth, out int monitorHeight, out int desktopWidth, out int desktopHeight);

	internal static ScreenSizes Screens = Windows;

	private static bool Windows(int x, int y, out int monitorWidth, out int monitorHeight, out int desktopWidth, out int desktopHeight)
	{
		monitorWidth = monitorHeight = 0;
		desktopWidth = GetSystemMetrics(78);
		desktopHeight = GetSystemMetrics(79);
		var info = new Info { Size = Marshal.SizeOf(typeof(Info)) };
		if (!GetMonitorInfo(MonitorFromPoint(new Point { X = x, Y = y }, 2), ref info)) return false;
		monitorWidth = info.Work.Right - info.Work.Left;
		monitorHeight = info.Work.Bottom - info.Work.Top;
		return monitorWidth > 0 && monitorHeight > 0;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct Point { public int X, Y; }

	[StructLayout(LayoutKind.Sequential)]
	private struct Box { public int Left, Top, Right, Bottom; }

	[StructLayout(LayoutKind.Sequential)]
	private struct Info { public int Size; public Box Monitor; public Box Work; public int Flags; }

	[DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
	[DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point point, int flags);
	[DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref Info info);
}
