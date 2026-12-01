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
//    window; GUI.CallWindowDelegate for this panel's window then draws the real
//    frame and the author's DrawWindow into a RenderTexture shown by an Image;
//  * input: mouse, wheel and keys that reach that Image are queued and handed
//    to the author's window function one per frame, in place of the Repaint
//    pass, as the IMGUI events they stand for.
// Plan, timing, selection, salvo and launch logic stay authored. The author's
// main-screen position stays in PlayerPrefs; Pop-Out remembers where the
// floating window sits.
internal static class StrikePopOut
{
	internal const string HarmonyId = "io.github.sest-hobby.strike-popout";

	// The author's exact title text (OnGUI IL_013d/IL_0144) plus KeyName(_toggleKey).
	internal const string Title = "COORDINATED STRIKE   ·   ";

	internal const string LockedTitle = "COORDINATED STRIKE   ·   LOCKED   ·   ";

	internal const int WindowId = 0x5EA90;

	private const int QueueLimit = 64;

	internal const string Xaml = "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:local='clr-namespace:SeapowerUI' xmlns:sest='clr-namespace:Sest.RuntimeFixes;assembly=SEST.RuntimeFixes'>\n<DataTemplate DataType='{x:Type sest:StrikePanelViewModel}'>\n<local:Window x:Name='SestStrikeWindow' Header='{Binding Title}' X='80' Y='80' AnchorRight='False' AnchorBottom='False' Draggable='True' CanResize='False' HorizontalAlignment='Left' VerticalAlignment='Top' HorizontalContentAlignment='Left' VerticalContentAlignment='Top' Background='#ED151D24'>\n<Border x:Name='SestStrikeSurface' Background='Transparent' Focusable='True' Width='420' Height='300' HorizontalAlignment='Left' VerticalAlignment='Top'>\n<Image x:Name='SestStrikeImage' Stretch='Fill' IsHitTestVisible='False' RenderTransformOrigin='0.5,0.5'/>\n</Border></local:Window></DataTemplate></ResourceDictionary>";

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

	// What the CallWindowDelegate prefix changed, for the finalizer to undo.
	private sealed class Frame
	{
		internal bool Rendered;

		internal bool Injected;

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

	private static bool hooked, stopped, popped, autoTried, requested, shown, releaseWanted, ownRelease, buttonEnabled;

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

	private static RenderTexture texture;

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
			Api.Hooks(Api.Method(panelType, "DrawWindow", typeof(void), typeof(int)), typeof(StrikePopOut), "BeforeWindow", null, HarmonyId);
			Api.Hooks(capture, typeof(StrikePopOut), "BeforeCapture", null, HarmonyId);
			Api.Hooks(releaseFocus, typeof(StrikePopOut), "BeforeRelease", null, HarmonyId);
			Api.Hooks(Api.Method(panelType, "SavePrefs", typeof(void)), typeof(StrikePopOut), "BeforeSave", "AfterSave", HarmonyId);
			Api.Hooks(WindowDelegate(), typeof(StrikePopOut), "BeforeWindowCall", null, HarmonyId, "AfterWindowCall");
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

	// UnityEngine.GUI.CallWindowDelegate(WindowFunction, int id, int instanceID,
	// GUISkin, int forceRect, float width, float height, GUIStyle): the managed
	// entry native IMGUI calls for every window function, every event.
	internal static MethodInfo WindowDelegate()
	{
		return Api.Method(typeof(GUI), "CallWindowDelegate", typeof(void), typeof(GUI.WindowFunction), typeof(int), typeof(int), typeof(GUISkin), typeof(int), typeof(float), typeof(float), typeof(GUIStyle));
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
		WindowDelegate();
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
	// keys in the game window never reach the popped panel.
	internal static bool Route(bool popped, bool shown, EventType type)
	{
		return !popped || !shown || type == EventType.Layout || type == EventType.Repaint;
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

	// Drawn first in the author's window function, in window-local coordinates
	// at the right end of the title strip (the Px(34) top padding of
	// PanelStyles.Window, where only the left-aligned title is painted). The
	// author's GUI.DragWindow() runs last, so this button keeps its click and
	// the rest of the strip still drags. GUI, not GUILayout: the author's
	// measured content size (_contentSizes) is unchanged.
	internal static void BeforeWindow(object __instance)
	{
		if (stopped || !hooked)
		{
			return;
		}
		bool enabled = GUI.enabled;
		try
		{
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

	// Prefix on GUI.CallWindowDelegate. Only the author's F8 window while
	// popped and shown, and only in the game window's Repaint pass: either one
	// queued pop-out event is handed to the window function in place of that
	// pass, or the frame and window function are drawn into the texture.
	internal static void BeforeWindowCall(GUI.WindowFunction func, int id, ref object __state)
	{
		__state = null;
		if (stopped || !popped || !shown || id != WindowId || func == null || panel == null || !ReferenceEquals(func.Target, panel) || texture == null)
		{
			return;
		}
		Event current = Event.current;
		if (current == null || current.type != EventType.Repaint)
		{
			return;
		}
		try
		{
			Frame frame = new Frame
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
			__state = frame;
			if (queue.Count > 0)
			{
				Pending item = queue.Dequeue();
				current.type = item.Type;
				current.mousePosition = item.Mouse;
				current.button = item.Button;
				current.clickCount = item.Clicks;
				current.delta = item.Delta;
				current.keyCode = item.Key;
				current.character = item.Character;
				current.modifiers = item.Modifiers;
				frame.Injected = true;
				return;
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
				realStyle.Draw(new Rect(0f, 0f, texture.width, texture.height), new GUIContent(frameTitle), isHover: false, isActive: false, on: true, hasKeyboardFocus: false);
			}
		}
		catch (Exception error)
		{
			Fail("strike pop-out window pass", error);
		}
	}

	// Finalizer, so the render target and the event are put back even when the
	// author's window function throws.
	internal static Exception AfterWindowCall(Exception __exception, object __state)
	{
		if (__state is Frame frame)
		{
			try
			{
				if (frame.Rendered)
				{
					GL.PopMatrix();
					RenderTexture.active = frame.Previous;
				}
				Event current = Event.current;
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

	internal static void AfterUpdate(object __instance)
	{
		if (stopped)
		{
			return;
		}
		try
		{
			panel = __instance;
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
			if (!popped && shown && state.Detached && !autoTried && PopOutBridge.CanOpenStandalone)
			{
				autoTried = true;
				Pop(__instance);
			}
			if (popped)
			{
				Follow(__instance);
				if (releaseWanted)
				{
					releaseWanted = false;
					if ((bool)focusedField.GetValue(__instance))
					{
						ownRelease = true;
						try
						{
							releaseFocus.Invoke(__instance, null);
						}
						finally
						{
							ownRelease = false;
						}
					}
				}
			}
			buttonEnabled = popped || PopOutBridge.CanOpenStandalone;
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
	// the texture the size of the author's window.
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
				image.Source = new Noesis.TextureSource(texture);
			}
			PopOutBridge.Decorate(window);
		}
		Rect at = (Rect)windowField.GetValue(panel);
		int width = Mathf.Clamp(Mathf.CeilToInt(at.width), 16, 4096), height = Mathf.Clamp(Mathf.CeilToInt(at.height), 16, 4096);
		if (texture == null || texture.width != width || texture.height != height)
		{
			ReleaseTexture();
			texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
			{
				name = "SEST Coordinated Strike pop-out",
				useMipMap = false,
				filterMode = FilterMode.Bilinear
			};
			texture.Create();
			if (image != null)
			{
				image.Source = new Noesis.TextureSource(texture);
			}
		}
		if (surface != null && (surface.Width != width || surface.Height != height))
		{
			surface.Width = width;
			surface.Height = height;
		}
	}

	private static void Wire(NBorder border)
	{
		border.MouseMove += delegate(object s, Noesis.MouseEventArgs e)
		{
			pointer = Map(e.GetPosition(border));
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
			if (key == KeyCode.Escape || key == KeyCode.Return)
			{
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
		border.LostKeyboardFocus += delegate
		{
			releaseWanted = true;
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

	// Noesis surface position to the author's window pixels (texture size).
	private static Vector2 Map(Noesis.Point at)
	{
		if (surface == null || texture == null)
		{
			return new Vector2(at.X, at.Y);
		}
		return Scale(at.X, at.Y, surface.ActualWidth, surface.ActualHeight, texture.width, texture.height);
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
		if (texture != null)
		{
			texture.Release();
			UnityEngine.Object.Destroy(texture);
			texture = null;
		}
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
	// focused a field.
	internal static bool BeforeRelease()
	{
		return Releases(stopped || !popped || !shown, ownRelease, Time.frameCount - surfaceDownFrame);
	}

	internal static bool Releases(bool docked, bool own, int framesSincePopOutPress)
	{
		return docked || own || framesSincePopOutPress > 2;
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
