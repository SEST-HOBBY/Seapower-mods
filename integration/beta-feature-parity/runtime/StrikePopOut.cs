using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using NBorder = Noesis.Border;
using NImage = Noesis.Image;
using NResources = Noesis.ResourceDictionary;
using NWindow = SeapowerUI.Window;

namespace Sest.RuntimeFixes;

// Coordinated Strike Tool 1.3.1 (093b8ad6) draws its F8 panel with IMGUI:
// StrikePanel.OnGUI calls GUILayout.Window(0x5EA90, _window, DrawWindow, ...).
// Pop-Out Windows 2.0.1 (650f4c11) floats Noesis SeapowerUI.Window view models
// in desktop windows of their own and has no IMGUI path. SEST therefore gives
// the panel a Noesis window (StrikePanelViewModel) that Pop-Out floats like any
// other, and shows the author's own IMGUI panel inside it:
//  * drawing: while popped, the author's window is kept at (0,0) and its frame
//    style is swapped for a see-through copy, so nothing shows in the game
//    window; in the game window's Repaint pass the author's own DrawWindow then
//    draws the real frame and its content into a RenderTexture shown by an
//    Image (prefix and finalizer on DrawWindow; no Unity method is patched);
//  * input: mouse, wheel and keys that reach that Image are queued and handed
//    to the author's window function one per frame, in place of the Repaint
//    pass, as the IMGUI events they stand for.
// GUILayout.Window wraps the author's function in Unity's own
// GUILayout.LayoutedWindow, so GUI.CallWindowDelegate never sees the panel as
// its delegate target: the panel's DrawWindow is the only place to match it.
// If no picture reaches the floating window within a few seconds of a pop-out,
// the panel goes back to the main screen and the button is withdrawn for the
// session, so a player is never left with an empty window.
// Plan, timing, selection, salvo and launch logic stay authored. The author's
// main-screen position stays in PlayerPrefs; Pop-Out remembers where the
// floating window sits.
internal static class StrikePopOut
{
	internal const string HarmonyId = "io.github.sest-hobby.strike-popout";

	// The author's exact title text (OnGUI IL_013d/IL_0144) plus KeyName(_toggleKey).
	internal const string Title = "COORDINATED STRIKE   ·   ";

	internal const string LockedTitle = "COORDINATED STRIKE   ·   LOCKED   ·   ";

	// The author's F8 window id (OnGUI's GUILayout.Window call); recorded for
	// the IL check, not used to match: see the GUILayout.LayoutedWindow note.
	internal const int WindowId = 0x5EA90;

	private const int QueueLimit = 64;

	internal const string Xaml = "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:local='clr-namespace:SeapowerUI' xmlns:sest='clr-namespace:Sest.RuntimeFixes;assembly=SEST.RuntimeFixes'>\n<DataTemplate DataType='{x:Type sest:StrikePanelViewModel}'>\n<local:Window x:Name='SestStrikeWindow' Header='{Binding Title}' X='80' Y='80' AnchorRight='False' AnchorBottom='False' Draggable='True' CanResize='False' HorizontalAlignment='Left' VerticalAlignment='Top' HorizontalContentAlignment='Left' VerticalContentAlignment='Top' Background='#ED151D24'>\n<Border x:Name='SestStrikeSurface' Background='Transparent' Focusable='True' ClipToBounds='True' Width='420' Height='300' HorizontalAlignment='Left' VerticalAlignment='Top'>\n<Image x:Name='SestStrikeImage' Stretch='Fill' IsHitTestVisible='False' HorizontalAlignment='Left' VerticalAlignment='Top' RenderTransformOrigin='0.5,0.5'/>\n</Border></local:Window></DataTemplate></ResourceDictionary>";

	// One IMGUI event waiting for the author's window function.
	internal struct Pending
	{
		internal EventType Type;

		internal Vector2 Mouse;

		internal int Button;

		internal int Clicks;

		internal Vector2 Delta;

		internal KeyCode Key;

		internal char Character;

		internal EventModifiers Modifiers;
	}

	// What BeforeWindow changed for one pass, for AfterWindow to undo.
	private sealed class Frame
	{
		internal bool Rendered;

		internal bool Injected;

		internal bool Logged;

		internal bool Moved;

		internal Matrix4x4 Matrix;

		internal RenderTexture Previous;

		internal EventType Type;

		internal Vector2 Mouse;

		internal int Button;

		internal int Clicks;

		internal Vector2 Delta;

		internal KeyCode Key;

		internal char Character;

		internal EventModifiers Modifiers;
	}

	private static FieldInfo windowField, visibleField, stylesField, planField, keyField, smallField, titleStyleField, focusedField;

	private static MethodInfo px, inMission, suppressed, capture, locked, keyName, releaseFocus;

	private static bool hooked, stopped, popped, autoTried, requested, shown, releaseWanted, ownRelease, injecting, buttonEnabled, withdrawn, pictureLogged, refreshLogged;

	// A few log lines for the first presses that reach the floating window and
	// the first inputs handed to the panel, for PC logs.
	private const int InputLogLimit = 3;

	private static int pressLogged, releaseLogged, inputLogged, moveLogged, keysLogged, typingLogged;

	// When the panel last had input, and when the floating window was last told
	// that its picture changed (Refreshes).
	private static double lastInput, lastRefresh;

	private static string releaseWhy;

	// Pictures drawn into the floating window since the last pop-out, and when
	// that pop-out happened (the fail-safe gives it PictureGrace seconds).
	private static int pictures;

	private static double poppedAt;

	internal const double PictureGrace = 4.0;

	private static int surfaceDownFrame = -10, held;

	private static double next, nextFind;

	private static Vector2 home, pointer = new Vector2(-10000f, -10000f);

	private static object panel;

	private static string path, lastSaved, frameTitle = Title;

	private static StrikePopOutState state = new StrikePopOutState();

	private static readonly StrikePanelViewModel model = new StrikePanelViewModel();

	private static readonly Queue<Pending> queue = new Queue<Pending>();

	private static NResources templates;

	private static NWindow window;

	private static NBorder surface;


	private static NImage image;

	// The picture's source, told after a new picture that its texture changed.
	private static Noesis.TextureSource source;

	private static RenderTexture texture;

	// The author's window size, the part of the buffer the panel uses.
	private static int shownWidth, shownHeight;

	private static GUIStyle realStyle, hiddenStyle;

	// sest_runtime.ini [Runtime] StrikePopOutFlip=1 turns the picture upside
	// down, for a graphics setup that hands Noesis the texture the other way up.
	internal static bool Flip;

	private static double Now => (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;

	internal static bool Popped => !stopped && popped;

	// Driven from CoordinatedStrikeRefinements.Poll (GameMain.Update postfix).
	// Nothing is hooked until the inspected Pop-Out Windows 2.0.1 image has
	// been bound and the game's Noesis view is up.
	internal static void Poll(Type panelType)
	{
		if (hooked || stopped || Now < next)
		{
			return;
		}
		next = Now + 2.0;
		try
		{
			if (!NativeCombatSurface.Ready)
			{
				return;
			}
			PopOutBridge.EnsureBound();
			if (!PopOutBridge.Bound || !PopOutBridge.CanOpenStandalone)
			{
				return;
			}
			Bind(panelType.Assembly);
			Noesis.GUI.RegisterType(typeof(StrikePanelViewModel));
			templates = Noesis.GUI.ParseXaml(Xaml) as NResources;
			if (templates == null)
			{
				throw new InvalidOperationException("strike pop-out window template could not be parsed");
			}
			Api.Postfix(Api.Method(panelType, "Update", typeof(void)), typeof(StrikePopOut), "AfterUpdate", HarmonyId);
			Api.Hooks(Api.Method(panelType, "OnGUI", typeof(void)), typeof(StrikePopOut), "BeforeGUI", "AfterGUI", HarmonyId);
			Api.Hooks(Api.Method(panelType, "DrawWindow", typeof(void), typeof(int)), typeof(StrikePopOut), "BeforeWindow", null, HarmonyId, "AfterWindow");
			Api.Hooks(capture, typeof(StrikePopOut), "BeforeCapture", null, HarmonyId);
			Api.Hooks(releaseFocus, typeof(StrikePopOut), "BeforeRelease", null, HarmonyId);
			Api.Hooks(Api.Method(panelType, "SavePrefs", typeof(void)), typeof(StrikePopOut), "BeforeSave", "AfterSave", HarmonyId);
			path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "strike-popout-v1.txt");
			try
			{
				state = StrikePopOutState.Parse(File.Exists(path) ? File.ReadAllText(path) : null);
			}
			catch (Exception error)
			{
				state = new StrikePopOutState { Writable = false };
				Api.LogFailure("strike pop-out choice could not be read; docked by default", error);
			}
			lastSaved = state.Encode();
			hooked = true;
			Api.Log("Coordinated Strike pop-out ready: 'Pop out' in the F8 title bar floats the author's panel in its own Pop-Out Windows desktop window; plan and launch logic unchanged" + (Flip ? "; picture flipped (StrikePopOutFlip=1)" : string.Empty));
		}
		catch (Exception error2)
		{
			stopped = true;
			Api.LogFailure("strike pop-out unavailable; author window retained", error2);
		}
	}

	internal static void Bind(Assembly assembly)
	{
		Type panelType = Api.Type(assembly, "CoordinatedStrikeTool.StrikePanel");
		Type styles = Api.Type(assembly, "CoordinatedStrikeTool.PanelStyles");
		Type data = Api.Type(assembly, "CoordinatedStrikeTool.GameData");
		Type plan = Api.Type(assembly, "CoordinatedStrikeTool.StrikePlan");
		windowField = Field(panelType, "_window", typeof(Rect));
		Field(panelType, "_shown", typeof(Rect));
		visibleField = Field(panelType, "_visible", typeof(bool));
		stylesField = Field(panelType, "_s", styles);
		planField = Field(panelType, "_plan", plan);
		keyField = Field(panelType, "_toggleKey", typeof(KeyCode));
		focusedField = Field(panelType, "_fieldFocused", typeof(bool));
		smallField = Field(styles, "Small", typeof(GUIStyle));
		titleStyleField = Field(styles, "Window", typeof(GUIStyle));
		px = Api.Method(styles, "Px", typeof(int), typeof(float));
		inMission = Api.Method(data, "get_InMission", typeof(bool));
		suppressed = Api.Method(data, "get_UiSuppressed", typeof(bool));
		locked = Api.Method(plan, "get_IsLocked", typeof(bool));
		keyName = Api.Method(panelType, "KeyName", typeof(string), typeof(KeyCode));
		capture = Api.Method(panelType, "SetMouseCapture", typeof(void), typeof(bool));
		releaseFocus = Api.Method(panelType, "ReleaseFieldFocus", typeof(void));
		foreach (string name in new[] { "Update", "OnGUI", "SavePrefs" })
		{
			Api.Method(panelType, name, typeof(void));
		}
		Api.Method(panelType, "DrawWindow", typeof(void), typeof(int));
		if (!inMission.IsStatic || !suppressed.IsStatic || !keyName.IsStatic || px.IsStatic || capture.IsStatic || releaseFocus.IsStatic)
		{
			throw new MissingMethodException("inspected strike-panel pop-out members");
		}
	}

	private static FieldInfo Field(Type owner, string name, Type type)
	{
		FieldInfo field = owner.GetField(name, Api.All);
		if (field == null || field.IsStatic || field.FieldType != type)
		{
			throw new MissingFieldException(owner.FullName, name);
		}
		return field;
	}

	// Which IMGUI passes of the game window run the author's OnGUI. Docked, or
	// popped but hidden (F8): all of them, as authored. Popped and shown: only
	// Layout and Repaint, which keep the author's window registered so that its
	// window function runs (and is drawn into the pop-out texture); clicks and
	// keys in the game window never reach the popped panel directly.
	internal static bool Route(bool popped, bool shown, EventType type)
	{
		return !popped || !shown || type == EventType.Layout || type == EventType.Repaint;
	}

	// Pop-Out Windows gives a floating window the keyboard only while one of
	// its own Noesis text boxes has focus; after any other click it hands the
	// keyboard back to the game window (FloatingBoard.FocusAfterClick, 2.1.0).
	// So while one of the author's time fields is focused (the author has then
	// told the game that typing is active, which holds the game's own keys), a
	// game-window key press is queued for the panel like a pop-out event.
	internal static bool PassKey(bool popped, bool shown, bool typing, EventType type, KeyCode key, char character)
	{
		return popped && shown && typing && type == EventType.KeyDown && (key != KeyCode.None || character != '\0');
	}

	// The keys with which the author ends typing (its OnGUI reads them through
	// legacy Input.GetKeyDown, which a popped panel cannot rely on): SEST ends
	// typing for them through the author's own ReleaseFieldFocus.
	internal static bool EndsTyping(KeyCode key)
	{
		return key == KeyCode.Escape || key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.Tab;
	}

	private static void WantRelease(string why)
	{
		releaseWanted = true;
		releaseWhy = why;
	}

	// Ends typing through the author's own ReleaseFieldFocus, called inside the
	// author's window function, where the author's own click-on-empty-space
	// release runs too. (15 Dec 2026 PC test: the same call made from the
	// author's Update left the field focused.)
	private static void ReleaseNow(object instance)
	{
		try
		{
			if (!(bool)focusedField.GetValue(instance))
			{
				return;
			}
			int before = GUIUtility.keyboardControl;
			ownRelease = true;
			try
			{
				releaseFocus.Invoke(instance, null);
			}
			finally
			{
				ownRelease = false;
			}
			if (typingLogged < TypingLogLimit)
			{
				typingLogged++;
				Api.Log("Coordinated Strike pop-out typing: ended for " + (releaseWhy ?? "the pop-out window") + " (keyboard control " + before + " -> " + GUIUtility.keyboardControl + ", field focused " + (bool)focusedField.GetValue(instance) + ")");
			}
		}
		catch (Exception error)
		{
			Fail("strike pop-out typing", error);
		}
	}

	private const int TypingLogLimit = 10;

	// Pop-Out Windows copies a floating window to the desktop only when its
	// Noesis view needs rendering, and a texture drawn from outside Noesis does
	// not make it so (15 Dec 2026 PC test: typing ended, but the window kept
	// showing the field's cursor until a tab switch changed the layout). So the
	// source is invalidated, as NoesisMediaPlayer does for each video frame:
	// with every new picture while the panel has had input within LiveSeconds,
	// otherwise once per HeartbeatSeconds for the clock and plan state. Pop-Out's
	// own refresh rate still caps the copies.
	internal const double LiveSeconds = 1.0;

	internal const double HeartbeatSeconds = 0.5;

	internal static bool Refreshes(double now, double lastInput, double lastRefresh)
	{
		return now - lastInput <= LiveSeconds || now - lastRefresh >= HeartbeatSeconds;
	}

	internal static bool BeforeGUI(object __instance, ref object __state)
	{
		__state = null;
		if (stopped || !popped || !ReferenceEquals(__instance, panel))
		{
			return true;
		}
		Event current = Event.current;
		if (current == null)
		{
			return true;
		}
		if (!Route(popped, shown, current.type))
		{
			if (current.type == EventType.KeyDown && PassKey(popped, shown, (bool)focusedField.GetValue(__instance), current.type, current.keyCode, current.character))
			{
				Enqueue(new Pending { Type = EventType.KeyDown, Mouse = pointer, Key = current.keyCode, Character = current.character, Modifiers = current.modifiers }, coalesce: false);
				if (EndsTyping(current.keyCode))
				{
					WantRelease(current.keyCode + " typed in the game window");
				}
				if (keysLogged < 1)
				{
					keysLogged++;
					Api.Log("Coordinated Strike pop-out input: the focused strike field takes keys typed in the game window (Pop-Out Windows keeps the keyboard there)");
				}
				current.Use();
			}
			return false;
		}
		if (!shown)
		{
			return true;
		}
		try
		{
			object s = stylesField.GetValue(__instance);
			if (s == null)
			{
				return true;
			}
			GUIStyle real = (GUIStyle)titleStyleField.GetValue(s);
			if (real == null)
			{
				return true;
			}
			if (!ReferenceEquals(real, realStyle) && !ReferenceEquals(real, hiddenStyle))
			{
				realStyle = real;
				hiddenStyle = Hidden(real);
			}
			titleStyleField.SetValue(s, hiddenStyle);
			__state = s;
			Rect at = (Rect)windowField.GetValue(__instance);
			if (at.x != 0f || at.y != 0f)
			{
				at.position = Vector2.zero;
				windowField.SetValue(__instance, at);
			}
			frameTitle = TitleText(__instance);
		}
		catch (Exception error)
		{
			Fail("strike pop-out drawing", error);
		}
		return true;
	}

	internal static void AfterGUI(object __instance, object __state)
	{
		if (__state != null && realStyle != null)
		{
			try
			{
				titleStyleField.SetValue(__state, realStyle);
			}
			catch (Exception error)
			{
				Fail("strike pop-out frame style", error);
			}
		}
	}

	private static string TitleText(object panel)
	{
		return ((bool)locked.Invoke(planField.GetValue(panel), null) ? LockedTitle : Title) + (string)keyName.Invoke(null, new object[1] { keyField.GetValue(panel) });
	}

	// The author's frame style with nothing drawn: same padding, border,
	// margins and font, so GUILayout measures the window exactly as before.
	internal static GUIStyle Hidden(GUIStyle real)
	{
		GUIStyle style = new GUIStyle(real);
		foreach (GUIStyleState item in new[] { style.normal, style.hover, style.active, style.focused, style.onNormal, style.onHover, style.onActive, style.onFocused })
		{
			item.background = null;
			item.textColor = Color.clear;
		}
		return style;
	}

	// Prefix on the author's DrawWindow (its window function), so the panel is
	// matched by its own instance, whatever wrapper Unity's GUILayout.Window
	// puts around it. Two jobs, in this order:
	//  1. popped and shown, in the game window's Repaint pass only: either one
	//     queued pop-out event is handed to the window function in place of
	//     that pass, or the frame and the window function are drawn into the
	//     floating window's texture;
	//  2. the 'Pop out' / 'Return' button, drawn first in window-local
	//     coordinates at the right end of the title strip (the Px(34) top
	//     padding of PanelStyles.Window, where only the left-aligned title is
	//     painted). The author's GUI.DragWindow() runs last, so this button
	//     keeps its click and the rest of the strip still drags. GUI, not
	//     GUILayout: the author's measured content size is unchanged.
	internal static void BeforeWindow(object __instance, ref object __state)
	{
		__state = null;
		if (stopped || !hooked)
		{
			return;
		}
		__state = BeginPass(__instance);
		if (releaseWanted && popped && ReferenceEquals(__instance, panel))
		{
			releaseWanted = false;
			ReleaseNow(__instance);
		}
		bool enabled = GUI.enabled;
		try
		{
			if (withdrawn && !popped)
			{
				return;
			}
			object s = stylesField.GetValue(__instance);
			if (s == null)
			{
				return;
			}
			GUIContent label = new GUIContent(popped ? "Return" : "Pop out");
			GUIStyle style = (GUIStyle)smallField.GetValue(s);
			float width = style.CalcSize(label).x;
			float pad = Px(s, 14f);
			Rect at = (Rect)windowField.GetValue(__instance);
			GUIStyle titleStyle = realStyle ?? (GUIStyle)titleStyleField.GetValue(s);
			if (at.width - titleStyle.CalcSize(new GUIContent(TitleText(__instance))).x < width + Px(s, 8f))
			{
				return;
			}
			GUI.enabled = enabled && buttonEnabled;
			if (GUI.Button(new Rect(at.width - pad - width, Px(s, 5f), width, Px(s, 24f)), label, style))
			{
				requested = true;
			}
		}
		catch (Exception error)
		{
			Fail("strike pop-out button", error);
		}
		finally
		{
			GUI.enabled = enabled;
		}
	}

	private static float Px(object s, float size)
	{
		return (int)px.Invoke(s, new object[1] { size });
	}

	// Job 1 of BeforeWindow. Returns what AfterWindow must undo, or null.
	private static Frame BeginPass(object instance)
	{
		if (!popped || !shown || texture == null || !ReferenceEquals(instance, panel))
		{
			return null;
		}
		Event current = Event.current;
		if (current == null || current.type != EventType.Repaint)
		{
			return null;
		}
		Frame frame = null;
		try
		{
			frame = new Frame
			{
				Type = current.type,
				Mouse = current.mousePosition,
				Button = current.button,
				Clicks = current.clickCount,
				Delta = current.delta,
				Key = current.keyCode,
				Character = current.character,
				Modifiers = current.modifiers
			};
			if (queue.Count > 0)
			{
				Pending item = queue.Dequeue();
				lastInput = Now;
				Vector2 at = Inside(item.Mouse, item.Type);
				current.type = item.Type;
				current.button = item.Button;
				current.clickCount = item.Clicks;
				current.delta = item.Delta;
				current.keyCode = item.Key;
				current.character = item.Character;
				current.modifiers = item.Modifiers;
				frame.Injected = true;
				injecting = true;
				EventType before = current.type;
				// IMGUI hands a mouse event to a control only while the game's
				// own pointer lies inside the clip being drawn (otherwise
				// Event.type reads Ignore). The game's pointer is wherever it
				// last was over the game window, not over the floating one, so
				// for this pass GUI.matrix is shifted until IMGUI maps that
				// pointer exactly onto the press: the clip state, nested scroll
				// views and the author's own hit tests then all agree. Nothing
				// is drawn in an input pass; AfterWindow puts the matrix back.
				frame.Matrix = GUI.matrix;
				frame.Moved = true;
				Vector2 off = frame.Mouse - at;
				GUI.matrix = frame.Matrix * Matrix4x4.Translate(new Vector3(off.x, off.y, 0f));
				Vector2 mapped = current.mousePosition, rest = mapped - at;
				if (rest.sqrMagnitude > 0.0001f && (mapped - frame.Mouse).sqrMagnitude > 0.0001f)
				{
					// The matrix moved the pointer but not all the way: once more.
					GUI.matrix = GUI.matrix * Matrix4x4.Translate(new Vector3(rest.x, rest.y, 0f));
				}
				mapped = current.mousePosition;
				current.mousePosition = at;
				if (inputLogged < InputLogLimit)
				{
					frame.Logged = true;
					Api.Log("Coordinated Strike pop-out input: " + item.Type + " handed to the author's panel at " + item.Mouse + " (button " + item.Button + ", hot control " + GUIUtility.hotControl + ", " + queue.Count + " waiting; game pointer " + frame.Mouse + " mapped to " + mapped + "; event reads " + before + " before, " + current.type + " after" + ClipState() + ")");
				}
				return frame;
			}
			current.mousePosition = pointer;
			frame.Previous = RenderTexture.active;
			RenderTexture.active = texture;
			GL.PushMatrix();
			frame.Rendered = true;
			GL.LoadPixelMatrix(0f, texture.width, texture.height, 0f);
			GL.Clear(clearDepth: false, clearColor: true, new Color(0f, 0f, 0f, 0f));
			if (realStyle != null)
			{
				realStyle.Draw(new Rect(0f, 0f, shownWidth, shownHeight), new GUIContent(frameTitle), isHover: false, isActive: false, on: true, hasKeyboardFocus: false);
			}
			pictures++;
			if (!pictureLogged)
			{
				pictureLogged = true;
				Api.Log("Coordinated Strike pop-out drawing: the author's panel is drawn into its floating window (" + shownWidth + "x" + shownHeight + " in a " + texture.width + "x" + texture.height + " buffer" + (Flip ? ", flipped" : string.Empty) + ")");
			}
			return frame;
		}
		catch (Exception error)
		{
			if (frame != null)
			{
				AfterWindow(null, frame);
			}
			Fail("strike pop-out window pass", error);
			return null;
		}
	}

	// Where an injected event is handed over: a key has no position of its
	// own, so it is placed just inside the panel, where IMGUI lets it through.
	internal static Vector2 Inside(Vector2 at, EventType type)
	{
		if (type == EventType.KeyDown || type == EventType.KeyUp)
		{
			return new Vector2(1f, 1f);
		}
		return at;
	}

	private static PropertyInfo clipEnabled;

	private static bool clipLooked;

	// GUIClip.enabled (internal) for the PC log only.
	private static string ClipState()
	{
		try
		{
			if (!clipLooked)
			{
				clipLooked = true;
				clipEnabled = typeof(GUI).Assembly.GetType("UnityEngine.GUIClip")?.GetProperty("enabled", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
			}
			return clipEnabled == null ? string.Empty : ", clip " + ((bool)clipEnabled.GetValue(null) ? "accepts" : "ignores") + " the pointer";
		}
		catch
		{
			return string.Empty;
		}
	}

	// Finalizer on the author's DrawWindow, so the render target and the event
	// are put back even when the author's window function throws.
	internal static Exception AfterWindow(Exception __exception, object __state)
	{
		if (__state is Frame frame)
		{
			try
			{
				if (frame.Rendered)
				{
					GL.PopMatrix();
					RenderTexture.active = frame.Previous;
					double now = Now;
					if (source != null && Refreshes(now, lastInput, lastRefresh))
					{
						source.Invalidate();
						lastRefresh = now;
						if (!refreshLogged)
						{
							refreshLogged = true;
							Api.Log("Coordinated Strike pop-out drawing: the floating window is told of each new picture while the panel is in use, and twice a second otherwise (Pop-Out Windows copies a window to the desktop only when told it changed)");
						}
					}
				}
				Event current = Event.current;
				if (frame.Logged && current != null)
				{
					inputLogged++;
					Api.Log("Coordinated Strike pop-out input: after the panel's pass the event is " + current.type + " at " + current.mousePosition + " (hot control " + GUIUtility.hotControl + ")");
				}
				if (frame.Moved)
				{
					GUI.matrix = frame.Matrix;
				}
				if (frame.Injected)
				{
					injecting = false;
				}
				if (current != null)
				{
					current.type = frame.Type;
					current.mousePosition = frame.Mouse;
					current.button = frame.Button;
					current.clickCount = frame.Clicks;
					current.delta = frame.Delta;
					current.keyCode = frame.Key;
					current.character = frame.Character;
					current.modifiers = frame.Modifiers;
				}
			}
			catch (Exception error)
			{
				Fail("strike pop-out window pass", error);
			}
		}
		return __exception;
	}

	// The fail-safe: true once a pop-out has shown no picture for PictureGrace
	// seconds while the panel is shown.
	internal static bool NoPicture(bool popped, bool shown, int pictures, double since, double now)
	{
		return popped && shown && pictures == 0 && now - since > PictureGrace;
	}

	internal static void AfterUpdate(object __instance)
	{
		if (stopped)
		{
			return;
		}
		try
		{
			panel = __instance;
			if (retired.Count > 0)
			{
				ReleaseRetired(all: false);
			}
			bool mission = (bool)inMission.Invoke(null, null);
			shown = mission && (bool)visibleField.GetValue(__instance) && !(bool)suppressed.Invoke(null, null);
			if (!mission)
			{
				autoTried = false;
			}
			if (popped)
			{
				if (!shown)
				{
					// F8 hide or the end of the mission: the floating window goes,
					// the choice is kept and the panel pops out again when shown.
					PopOutBridge.Remove(model);
					PopOutBridge.RemoveFromMain(model);
					autoTried = false;
					Dock(__instance, forget: false, "back on the main screen while hidden");
				}
				else if (PopOutBridge.InMainHost(model))
				{
					// Pop-Out's own 'Return' entry moved the carrier window home.
					PopOutBridge.RemoveFromMain(model);
					Dock(__instance, forget: true, "returned to the main screen");
				}
				else if (!PopOutBridge.Contains(model))
				{
					Dock(__instance, forget: true, "returned to the main screen: its pop-out window was closed");
				}
			}
			if (requested)
			{
				requested = false;
				if (popped)
				{
					PopOutBridge.Remove(model);
					Dock(__instance, forget: true, "returned to the main screen");
				}
				else if (shown)
				{
					Pop(__instance);
				}
			}
			if (!popped && shown && state.Detached && !autoTried && !withdrawn && PopOutBridge.CanOpenStandalone)
			{
				autoTried = true;
				Pop(__instance);
			}
			if (popped)
			{
				Follow(__instance);
				if (NoPicture(popped, shown, pictures, poppedAt, Now))
				{
					string seen = (window != null ? "window found" : "window not found") + ", " + (texture != null ? "buffer " + texture.width + "x" + texture.height : "no buffer");
					PopOutBridge.Remove(model);
					PopOutBridge.RemoveFromMain(model);
					withdrawn = true;
					Dock(__instance, forget: true, "returned to the main screen: its floating window received no picture (" + seen + "); 'Pop out' withdrawn for this session");
					return;
				}
				if (GameClick(shown, Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1), Time.frameCount - surfaceDownFrame) && (bool)focusedField.GetValue(__instance))
				{
					// While popped, _window sits at (0,0) for the pop-out texture,
					// so the author's own outside-click test misses game clicks in
					// that corner of the screen.
					WantRelease("a click in the game window");
				}
			}
			buttonEnabled = popped || (!withdrawn && PopOutBridge.CanOpenStandalone);
		}
		catch (Exception error)
		{
			Fail("strike pop-out", error);
		}
	}

	private static void Pop(object panel)
	{
		Register(SeapowerUI.MainGameView.Instance);
		if (!PopOutBridge.PopOut(model))
		{
			return;
		}
		Register(PopOutBridge.Root);
		Rect at = (Rect)windowField.GetValue(panel);
		home = at.position;
		popped = true;
		pictures = 0;
		poppedAt = Now;
		lastInput = Now;
		queue.Clear();
		held = 0;
		releaseWanted = false;
		pointer = new Vector2(-10000f, -10000f);
		window = null;
		nextFind = 0.0;
		if (!state.Detached)
		{
			state.Detached = true;
			Save();
		}
		Api.Log("Coordinated Strike panel popped out into its own Pop-Out Windows desktop window; plan, timing and launch controls unchanged");
	}

	private static void Register(Noesis.FrameworkElement target)
	{
		if (target != null && templates != null && !target.Resources.MergedDictionaries.Contains(templates))
		{
			target.Resources.MergedDictionaries.Add(templates);
		}
	}

	// Finds the floating carrier window once Pop-Out has built it, wires the
	// input surface, decorates it (title menu, placement, tracking) and keeps
	// the surface the size of the author's window. The picture buffer is made
	// once, with room to spare, and only ever grows: the panel changes size
	// with every tab, and a texture re-made under a live Noesis image source
	// can leave the floating window blank. The image shows the buffer at its
	// full size, clipped by the surface to the panel's top-left corner.
	private static void Follow(object panel)
	{
		Noesis.FrameworkElement root = PopOutBridge.Root;
		if (root == null)
		{
			return;
		}
		Register(root);
		if (window == null || !window.IsDescendantOf(root))
		{
			if (Now < nextFind)
			{
				return;
			}
			nextFind = Now + 0.25;
			NWindow found = NativeCombatSurface.Walk(root).OfType<NWindow>().FirstOrDefault((NWindow w) => ReferenceEquals(w.DataContext, model));
			if (found == null)
			{
				return;
			}
			NBorder border = NativeCombatSurface.Walk(found).OfType<NBorder>().FirstOrDefault((NBorder b) => b.Name == "SestStrikeSurface");
			NImage picture = NativeCombatSurface.Walk(found).OfType<NImage>().FirstOrDefault((NImage i) => i.Name == "SestStrikeImage");
			if (border == null || picture == null)
			{
				throw new MissingMemberException("strike pop-out window surface");
			}
			window = found;
			if (!ReferenceEquals(surface, border))
			{
				surface = border;
				Wire(border);
			}
			image = picture;
			image.RenderTransform = Flip ? new Noesis.ScaleTransform(1f, -1f) : null;
			if (texture != null)
			{
				Show(texture);
			}
			PopOutBridge.Decorate(window);
		}
		Rect at = (Rect)windowField.GetValue(panel);
		int width = Mathf.Clamp(Mathf.CeilToInt(at.width), 16, 4096), height = Mathf.Clamp(Mathf.CeilToInt(at.height), 16, 4096);
		if (texture == null || texture.width < width || texture.height < height)
		{
			RenderTexture old = texture;
			texture = new RenderTexture(Capacity(width, old != null ? old.width : 0), Capacity(height, old != null ? old.height : 0), 0, RenderTextureFormat.ARGB32)
			{
				name = "SEST Coordinated Strike pop-out",
				useMipMap = false,
				filterMode = FilterMode.Bilinear
			};
			texture.Create();
			if (image != null)
			{
				Show(texture);
			}
			Retire(old);
		}
		shownWidth = width;
		shownHeight = height;
		if (surface != null && (surface.Width != width || surface.Height != height))
		{
			surface.Width = width;
			surface.Height = height;
		}
	}

	// The picture buffer for a panel side: at least 1024, in steps of 256, never
	// smaller than the buffer it replaces, at most 4096.
	internal static int Capacity(int needed, int current)
	{
		return Math.Min(4096, Math.Max(current, (Math.Max(needed, 1024) + 255) / 256 * 256));
	}

	private static void Show(RenderTexture buffer)
	{
		source = new Noesis.TextureSource(buffer);
		image.Source = source;
		image.Width = buffer.width;
		image.Height = buffer.height;
	}

	// A replaced or released buffer is destroyed a few frames later, once no
	// Noesis frame in flight can still sample it.
	private static readonly List<KeyValuePair<RenderTexture, int>> retired = new List<KeyValuePair<RenderTexture, int>>();

	private static void Retire(RenderTexture old)
	{
		if (old != null)
		{
			retired.Add(new KeyValuePair<RenderTexture, int>(old, Time.frameCount + RetireFrames));
		}
	}

	internal const int RetireFrames = 5;

	private static void ReleaseRetired(bool all)
	{
		for (int i = retired.Count - 1; i >= 0; i--)
		{
			if (all || Time.frameCount >= retired[i].Value)
			{
				RenderTexture old = retired[i].Key;
				retired.RemoveAt(i);
				if (old != null)
				{
					old.Release();
					UnityEngine.Object.Destroy(old);
				}
			}
		}
	}

	private static void Wire(NBorder border)
	{
		border.MouseMove += delegate(object s, Noesis.MouseEventArgs e)
		{
			pointer = Map(e.GetPosition(border));
			if (moveLogged < 1)
			{
				moveLogged++;
				Api.Log("Coordinated Strike pop-out input: first pointer move over the floating window at " + pointer);
			}
			if (held != 0)
			{
				Enqueue(new Pending { Type = EventType.MouseDrag, Mouse = pointer, Button = Lowest(held), Modifiers = Modifiers(border) }, coalesce: true);
			}
		};
		border.MouseLeave += delegate
		{
			if (held == 0)
			{
				pointer = new Vector2(-10000f, -10000f);
			}
		};
		border.MouseDown += delegate(object s, Noesis.MouseButtonEventArgs e)
		{
			int button = Button(e.ChangedButton);
			if (button < 0)
			{
				return;
			}
			surfaceDownFrame = Time.frameCount;
			pointer = Map(e.GetPosition(border));
			if (pressLogged < InputLogLimit)
			{
				pressLogged++;
				Api.Log("Coordinated Strike pop-out input: press in the floating window at " + pointer + " (" + e.ChangedButton + ", clicks " + e.ClickCount + ")");
			}
			border.Focus();
			border.CaptureMouse();
			held |= 1 << button;
			Enqueue(new Pending { Type = EventType.MouseDown, Mouse = pointer, Button = button, Clicks = Math.Max(1, e.ClickCount), Modifiers = Modifiers(border) }, coalesce: false);
			e.Handled = true;
		};
		border.MouseUp += delegate(object s, Noesis.MouseButtonEventArgs e)
		{
			int button = Button(e.ChangedButton);
			if (button < 0)
			{
				return;
			}
			pointer = Map(e.GetPosition(border));
			if (releaseLogged < InputLogLimit)
			{
				releaseLogged++;
				Api.Log("Coordinated Strike pop-out input: release in the floating window at " + pointer + " (" + e.ChangedButton + ")");
			}
			held &= ~(1 << button);
			if (held == 0)
			{
				border.ReleaseMouseCapture();
			}
			Enqueue(new Pending { Type = EventType.MouseUp, Mouse = pointer, Button = button, Clicks = 1, Modifiers = Modifiers(border) }, coalesce: false);
			e.Handled = true;
		};
		border.MouseWheel += delegate(object s, Noesis.MouseWheelEventArgs e)
		{
			pointer = Map(e.GetPosition(border));
			Enqueue(new Pending { Type = EventType.ScrollWheel, Mouse = pointer, Delta = new Vector2(0f, -e.Delta / 40f), Modifiers = Modifiers(border) }, coalesce: false);
			e.Handled = true;
		};
		border.KeyDown += delegate(object s, Noesis.KeyEventArgs e)
		{
			KeyCode key = Key(e.Key.ToString());
			if (key == KeyCode.None)
			{
				return;
			}
			Enqueue(new Pending { Type = EventType.KeyDown, Mouse = pointer, Key = key, Modifiers = Modifiers(border) }, coalesce: false);
			if (EndsTyping(key))
			{
				releaseWhy = key + " typed in the pop-out window";
				// The author ends typing on Escape/Return through legacy
				// Input.GetKeyDown, which the game window does not see while
				// the pop-out window has the keyboard.
				releaseWanted = true;
			}
			e.Handled = true;
		};
		border.TextInput += delegate(object s, Noesis.TextCompositionEventArgs e)
		{
			foreach (char c in e.Text ?? string.Empty)
			{
				if (c >= ' ' && c != '\u007f')
				{
					Enqueue(new Pending { Type = EventType.KeyDown, Mouse = pointer, Character = c, Modifiers = Modifiers(border) }, coalesce: false);
				}
			}
			e.Handled = true;
		};
		border.LostKeyboardFocus += delegate(object s, Noesis.KeyboardFocusChangedEventArgs e)
		{
			// Only when another pop-out element takes the keyboard: Pop-Out
			// hands the keyboard back to the game window after every click that
			// focuses no Noesis text box, which is not the end of typing.
			if (e.NewFocus != null && !ReferenceEquals(e.NewFocus, border))
			{
				WantRelease("another pop-out element");
			}
		};
	}

	// Queues one pop-out event. A drag replaces a drag still waiting at the
	// end of the queue, so a fast drag never falls behind; at most 64 wait.
	internal static void Enqueue(Pending item, bool coalesce)
	{
		if (coalesce && queue.Count > 0)
		{
			Pending[] items = queue.ToArray();
			if (items[items.Length - 1].Type == item.Type)
			{
				items[items.Length - 1] = item;
				queue.Clear();
				foreach (Pending kept in items)
				{
					queue.Enqueue(kept);
				}
				return;
			}
		}
		if (queue.Count < QueueLimit)
		{
			queue.Enqueue(item);
		}
	}

	internal static int QueueCount => queue.Count;

	internal static Pending[] Queued => queue.ToArray();

	internal static void ClearQueue()
	{
		queue.Clear();
	}

	// Noesis surface position to the author's window pixels.
	private static Vector2 Map(Noesis.Point at)
	{
		if (surface == null || shownWidth <= 0 || shownHeight <= 0)
		{
			return new Vector2(at.X, at.Y);
		}
		return Scale(at.X, at.Y, surface.ActualWidth, surface.ActualHeight, shownWidth, shownHeight);
	}

	internal static Vector2 Scale(float x, float y, float shownWidth, float shownHeight, int width, int height)
	{
		if (shownWidth <= 0f || shownHeight <= 0f)
		{
			return new Vector2(x, y);
		}
		return new Vector2(x * width / shownWidth, y * height / shownHeight);
	}

	private static int Button(Noesis.MouseButton button)
	{
		switch (button)
		{
		case Noesis.MouseButton.Left:
			return 0;
		case Noesis.MouseButton.Right:
			return 1;
		case Noesis.MouseButton.Middle:
			return 2;
		default:
			return -1;
		}
	}

	private static int Lowest(int mask)
	{
		for (int i = 0; i < 3; i++)
		{
			if ((mask & (1 << i)) != 0)
			{
				return i;
			}
		}
		return 0;
	}

	private static EventModifiers Modifiers(Noesis.UIElement element)
	{
		Noesis.Keyboard keyboard = element.Keyboard;
		if (keyboard == null)
		{
			return EventModifiers.None;
		}
		Noesis.ModifierKeys keys = keyboard.Modifiers;
		EventModifiers result = EventModifiers.None;
		if ((keys & Noesis.ModifierKeys.Shift) != 0)
		{
			result |= EventModifiers.Shift;
		}
		if ((keys & Noesis.ModifierKeys.Control) != 0)
		{
			result |= EventModifiers.Control;
		}
		if ((keys & Noesis.ModifierKeys.Alt) != 0)
		{
			result |= EventModifiers.Alt;
		}
		return result;
	}

	// Noesis key names to the IMGUI keys the author's fields and buttons use.
	// Printable text arrives separately through TextInput.
	internal static KeyCode Key(string name)
	{
		switch (name)
		{
		case "Back":
			return KeyCode.Backspace;
		case "Tab":
			return KeyCode.Tab;
		case "Return":
		case "Enter":
			return KeyCode.Return;
		case "Escape":
			return KeyCode.Escape;
		case "Delete":
			return KeyCode.Delete;
		case "Home":
			return KeyCode.Home;
		case "End":
			return KeyCode.End;
		case "Left":
			return KeyCode.LeftArrow;
		case "Right":
			return KeyCode.RightArrow;
		case "Up":
			return KeyCode.UpArrow;
		case "Down":
			return KeyCode.DownArrow;
		case "PageUp":
		case "Prior":
			return KeyCode.PageUp;
		case "PageDown":
		case "Next":
			return KeyCode.PageDown;
		}
		if (name != null && name.Length == 1 && name[0] >= 'A' && name[0] <= 'Z')
		{
			return KeyCode.A + (name[0] - 'A');
		}
		if (name != null && name.Length == 2 && name[0] == 'D' && name[1] >= '0' && name[1] <= '9')
		{
			return KeyCode.Alpha0 + (name[1] - '0');
		}
		return KeyCode.None;
	}

	private static void Dock(object panel, bool forget, string why)
	{
		bool was = popped;
		if (popped)
		{
			Rect at = (Rect)windowField.GetValue(panel);
			at.position = home;
			windowField.SetValue(panel, at);
			popped = false;
			capture.Invoke(panel, new object[1] { false });
		}
		queue.Clear();
		held = 0;
		if (surface != null)
		{
			try
			{
				surface.ReleaseMouseCapture();
			}
			catch
			{
			}
		}
		if (image != null)
		{
			image.Source = null;
		}
		source = null;
		window = null;
		image = null;
		ReleaseTexture();
		if (forget)
		{
			state.Detached = false;
		}
		Save();
		if (was)
		{
			Api.Log("Coordinated Strike panel " + why);
		}
	}

	private static void ReleaseTexture()
	{
		Retire(texture);
		texture = null;
	}

	// While popped the game window must not be held as "mouse over UI" by the
	// author's rectangle: the panel is no longer drawn there.
	internal static void BeforeCapture(object __instance, ref bool __0)
	{
		if (!stopped && popped)
		{
			__0 = false;
		}
	}

	// The author ends typing when a mouse button goes down outside _window,
	// judged in the game window. While popped that rule still stands for clicks
	// in the game, but not for the press in the pop-out window that has just
	// focused a field. A release inside a pass SEST hands to the panel (the
	// author's own "click on empty panel space" rule at the end of DrawWindow)
	// is the author's, and runs.
	internal static bool BeforeRelease()
	{
		bool docked = stopped || !popped || !shown, own = ownRelease || injecting;
		int frames = Time.frameCount - surfaceDownFrame;
		bool runs = Releases(docked, own, frames);
		if (!docked && !ownRelease && typingLogged < TypingLogLimit)
		{
			typingLogged++;
			Event current = Event.current;
			Api.Log("Coordinated Strike pop-out typing: the author's release " + (runs ? "runs" : "waits") + " (" + (injecting ? "in a pop-out pass" : "from the game window") + ", " + frames + " frames after the last pop-out press, keyboard control " + GUIUtility.keyboardControl + (current != null ? ", event " + current.type : string.Empty) + ")");
		}
		return runs;
	}

	internal static bool Releases(bool docked, bool own, int framesSincePopOutPress)
	{
		return docked || own || framesSincePopOutPress > 2;
	}

	// A mouse press in the game window while popped (not the pop-out press of
	// the last two frames) ends typing, as a press outside the docked panel does.
	internal static bool GameClick(bool shown, bool pressed, int framesSincePopOutPress)
	{
		return shown && pressed && framesSincePopOutPress > 2;
	}

	// The author's SavePrefs writes _window.x/.y as its main-screen position.
	// While popped, _window sits at (0,0) for the pop-out texture, so the
	// main-screen position is put back for the save and restored after.
	internal static void BeforeSave(object __instance, ref object __state)
	{
		__state = null;
		if (stopped || !popped)
		{
			return;
		}
		Rect at = (Rect)windowField.GetValue(__instance);
		__state = at;
		at.position = home;
		windowField.SetValue(__instance, at);
	}

	internal static void AfterSave(object __instance, object __state)
	{
		if (__state is Rect at)
		{
			windowField.SetValue(__instance, at);
		}
	}

	private static void Save()
	{
		string text = state.Encode();
		if (text != lastSaved)
		{
			state.Save(path);
			lastSaved = text;
		}
	}

	internal static void Fail(string label, Exception error)
	{
		if (stopped)
		{
			return;
		}
		try
		{
			if (popped && panel != null)
			{
				PopOutBridge.Remove(model);
				PopOutBridge.RemoveFromMain(model);
				Dock(panel, forget: true, "returned to the main screen after an error");
			}
		}
		catch
		{
		}
		stopped = true;
		Api.LogFailure(label + " stopped; author window kept on the main screen", error);
	}
}
