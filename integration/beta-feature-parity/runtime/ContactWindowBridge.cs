using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

internal static class ContactWindowBridge
{
	private sealed class Entry
	{
		internal object Owner;

		internal Window Window;

		internal Panel Home;

		internal bool HomeIsGamePanel;

		internal bool Detached;

		internal bool Moving;

		internal bool InitialChoiceApplied;

		internal Button Button;

		internal CostWindowState Main;

		internal ContactPopOutState State;

		internal string Path;

		internal string LastSaved;

		// A switch asked for by the button: 0 none, 1 pop out, 2 return. The
		// click only records it; the next tick runs it (see Leave).
		internal int Request;

		// First step of a switch done: the window is in no Noesis view and
		// joins its destination SettleFrames frames after LeftFrame.
		internal bool Leaving;

		internal bool LeavingDetached;

		internal int LeftFrame;

		// Contact Log moves asked for in a row to put Contacts back at the
		// end of the game's window panel, and when the last was asked for.
		internal int StackMoves;

		internal float StackMoveAt;

		internal bool StackHeld;
	}

	// Contact Log 1.0.1 keeps Contacts the last child of the game's window
	// panel: when a window follows it, UpdateStacking takes Contacts out and
	// adds it at the end again. On 0.9.3-261204b a game window opened after
	// Contacts (Formation Manager, Standing Orders) then follows it again, so
	// the two swap places every 0.25 s: templates re-applied, about 15 fps
	// lost, two log lines each time. After two moves in a row the child order
	// is left as it is until a tick no longer asks for a move. The rest of
	// UpdateStacking still runs, so Contact Log's Z-order stacking (the window
	// last opened or clicked on top) is unchanged.
	private const int StackMovesAllowed = 2;

	private const float StackMoveGap = 1f;

	private static int stackHoldsReported;

	// A window that leaves one Noesis view joins the other view only after the
	// view it left has updated and drawn without it.
	private const int SettleFrames = 2;

	// [Runtime] ContactsPopOut=0 keeps Contacts on the main game screen: no
	// 'Pop out' button and no saved pop-out choice applied. The main-view host
	// lookup stays, so Contact Log never builds its window on the Pop-Out host.
	internal static bool PopOutEnabled = true;


	private static bool bound;

	private static bool rejected;

	private static bool reported;

	private static FieldInfo windowField;

	private static FieldInfo tabField;

	private static FieldInfo panelField;

	private static FieldInfo inPanelField;

	private static FieldInfo mainRootField;

	private static MethodInfo saveGeometry;

	private static MethodInfo findGamePanel;

	private static readonly ConditionalWeakTable<object, Entry> entries = new ConditionalWeakTable<object, Entry>();

	private static readonly ConditionalWeakTable<Window, Entry> ownedWindows = new ConditionalWeakTable<Window, Entry>();

	private static FrameworkElement MainRoot
	{
		get
		{
			MainGameViewModel mainGameViewModel = Globals._mainGameViewModel;
			return (!(mainGameViewModel == null)) ? (mainRootField.GetValue(mainGameViewModel) as FrameworkElement) : null;
		}
	}

	internal static void Disable(Exception error)
	{
		rejected = true;
		Warn("Contacts bridge unavailable; original mod retained", error);
	}

	internal static void EnsureBound()
	{
		if (bound || rejected || !NativeCombatSurface.Ready)
		{
			return;
		}
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			if (assembly.GetType("ContactLog.NativeWindow", throwOnError: false) == null)
			{
				continue;
			}
			// The Workshop file as published (data/author-images.json).
			{
				if (Array.IndexOf(AuthorImages.ContactLog, Api.FileSha256Hex(AnchorChain.BetaAssemblyPolicy.OriginalLocation(assembly))) < 0)
				{
					rejected = true;
					Api.Log("Contacts bridge inactive for an uninspected Contact Log DLL");
					break;
				}
			}
			Type type = Api.Type(assembly, "ContactLog.NativeWindow");
			windowField = RequireField(type, "_window", typeof(object));
			tabField = RequireField(type, "_tabContactsBtn", typeof(object));
			panelField = RequireField(type, "_panel", typeof(object));
			inPanelField = RequireField(type, "_isInPanel", typeof(bool));
			mainRootField = RequireField(typeof(MainGameViewModel), "<RootControl>k__BackingField", typeof(FrameworkElement));
			saveGeometry = Api.Method(type, "SaveGeometry", typeof(void));
			findGamePanel = Api.Method(type, "FindGamePanel", typeof(object));
			Api.Hooks(Api.Method(type, "EnsureWindow", typeof(bool), typeof(float)), typeof(ContactWindowBridge), "BeforeEnsureWindow", null, "io.github.sest-hobby.contacts-popout", "FinishMainLookup");
			Api.Hooks(Api.Method(Api.Type(assembly, "ContactLog.NoesisBar"), "Step", typeof(void), typeof(float)), typeof(ContactWindowBridge), "BeforeMainLookup", null, "io.github.sest-hobby.contacts-popout", "FinishMainLookup");
			Api.Hooks(Api.Method(Api.Type(assembly, "ContactLog.NoesisApi"), "Roots", typeof(List<object>)), typeof(ContactWindowBridge), "RootsForHost", null, "io.github.sest-hobby.contacts-popout");
			Api.Hooks(Api.Method(type, "Tick", typeof(void), typeof(bool)), typeof(ContactWindowBridge), "BeforeTick", "AfterTick", "io.github.sest-hobby.contacts-popout");
			Api.Hooks(saveGeometry, typeof(ContactWindowBridge), "BeforeSaveGeometry", null, "io.github.sest-hobby.contacts-popout");
			MethodInfo[] array = new MethodInfo[3]
			{
				Api.Method(type, "UpdateStacking", typeof(void)),
				Api.Method(type, "ApplyStacking", typeof(void), typeof(string)),
				Api.Method(type, "FocusPanelChild", typeof(void), typeof(object), typeof(string))
			};
			foreach (MethodInfo target in array)
			{
				Api.Hooks(target, typeof(ContactWindowBridge), "BeforeStacking", null, "io.github.sest-hobby.contacts-popout");
			}
			try
			{
				Api.Hooks(array[0], typeof(ContactWindowBridge), null, null, "io.github.sest-hobby.contacts-stacking", null, "HoldStackOrder");
				Api.Log("Contacts window-order guard installed: Contact Log's move to the end pauses while another window keeps returning after it");
			}
			catch (Exception error)
			{
				Api.LogFailure("Contacts window-order guard inactive; Contact Log's stacking retained", error);
			}
			if (ContactBarSlot.Enabled)
			{
				try
				{
					ContactBarSlot.Bind(assembly);
					Api.Log("Contacts bar button placement installed: where no free space is left of Standing Orders, Contacts gets its own slot beside it");
				}
				catch (Exception error)
				{
					Api.LogFailure("Contacts bar button placement inactive; Contact Log's own placement retained", error);
				}
			}
			resetWindow = Api.Method(type, "Reset", typeof(void));
			Api.Hooks(resetWindow, typeof(ContactWindowBridge), "BeforeReset", null, "io.github.sest-hobby.contacts-popout");
			bound = true;
			Api.Log("Contact Log 1.0.1 bridge installed: main-view host lookup, shared Contacts/Rules pop-out and return, separate placement");
			break;
		}
	}

	private static FieldInfo RequireField(Type owner, string name, Type expected)
	{
		FieldInfo field = owner.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
		if (field == null || field.FieldType != expected)
		{
			throw new MissingFieldException(owner.FullName, name);
		}
		return field;
	}

	internal static void BeforeMainLookup(ref int __state)
	{
		__state = ContactHostScope.Begin();
	}

	// EnsureWindow builds a new window when its window has no parent. Between
	// the two steps of a screen switch the window has none on purpose, so the
	// tick skips its window work for those frames instead.
	internal static bool BeforeEnsureWindow(object __instance, ref bool __result, ref int __state)
	{
		__state = ContactHostScope.Begin();
		if (entries.TryGetValue(__instance, out var value) && value.Leaving)
		{
			__result = false;
			return false;
		}
		return true;
	}

	internal static Exception FinishMainLookup(Exception __exception, int __state)
	{
		ContactHostScope.End(__state);
		return __exception;
	}

	internal static bool RootsForHost(ref List<object> __result)
	{
		if (!ContactHostScope.Active)
		{
			return true;
		}
		__result = new List<object>();
		if (NoesisTeardown.InProgress)
		{
			return false;
		}
		FrameworkElement mainRoot = MainRoot;
		if (mainRoot != null)
		{
			__result.Add(mainRoot);
		}
		return false;
	}

	private static Panel MainPanel(object owner, out bool gamePanel)
	{
		int previous = ContactHostScope.Begin();
		object obj;
		try
		{
			obj = findGamePanel.Invoke(owner, null);
		}
		finally
		{
			ContactHostScope.End(previous);
		}
		Panel panel = obj as Panel;
		FrameworkElement mainRoot = MainRoot;
		gamePanel = panel != null && mainRoot != null && panel.IsDescendantOf(mainRoot);
		if (gamePanel)
		{
			return panel;
		}
		if (mainRoot == null)
		{
			return null;
		}
		return (mainRoot.FindName("OverlayCanvasNew") as Panel) ?? NativeCombatSurface.Walk(mainRoot).OfType<Panel>().FirstOrDefault((Panel p) => p.Name == "OverlayCanvasNew");
	}

	private static MethodInfo resetWindow;
	private static WeakReference lastOwner;
	private static bool inTaskForce, hostFailed;

	private static double nextHostCheck, nextBindCheck;

	// Both Southern Reach exits enter "background", even when the linear
	// campaign view is not yet attached. Never infer a menu from a missing view.
	internal static bool IsReturnScene(string scene) =>
		scene == "background" || scene == "linear-campaign";

	// Its own GameMain.Update postfix, installed before the F11 features so a
	// failure there never takes Contacts' independent startup with it.
	internal static void InstallHostPoll(Assembly native)
	{
		Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(ContactWindowBridge), nameof(PollHost), "io.github.sest-hobby.contacts-host");
	}

	internal static void PollHost()
	{
		if (hostFailed || rejected || NoesisTeardown.InProgress) return;
		try
		{
			double now = (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
			if (now < nextHostCheck) return;
			nextHostCheck = now + 0.2;
			string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
			inTaskForce = IsReturnScene(scene);
			if (!bound)
			{
				if (scene != "mission" || !NativeCombatSurface.EnsureReady(true)) return;
				if (now < nextBindCheck) return;
				nextBindCheck = now + 1.0;
				// Bind the reviewed Contacts image before probing optional pop-outs.
				try { EnsureBound(); }
				catch (Exception error) { Disable(error); return; }
				if (!bound) return;
				try { PopOutBridge.EnsureBound(); }
				catch (Exception error) { Api.LogFailure("Contacts pop-out startup unavailable", error); }
			}
			if (!inTaskForce || lastOwner == null) return;
			object owner = lastOwner.Target;
			lastOwner = null;
			if (owner != null && entries.TryGetValue(owner, out _))
			{
				resetWindow.Invoke(owner, null);
				Api.Log("Contacts closed on leaving the mission");
			}
		}
		catch (Exception error)
		{
			hostFailed = true;
			inTaskForce = false;
			Api.LogFailure("Contacts return-to-menu check disabled", error);
		}
	}

	internal static bool BeforeTick()
	{
		// Contact Log can still tick after GameMain stops updating. Share
		// PollHost's rate limit and reset guard with the GameMain postfix.
		if (bound) PollHost();
		return !bound || !inTaskForce;
	}

	internal static void AfterTick(object __instance, bool __0)
	{
		if ((bound && inTaskForce) || !NativeCombatSurface.Ready || NoesisTeardown.InProgress)
		{
			return;
		}
		try
		{
			Window window = windowField.GetValue(__instance) as Window;
			if (window == null)
			{
				return;
			}
			if (lastOwner == null || !object.ReferenceEquals(lastOwner.Target, __instance))
				lastOwner = new WeakReference(__instance);
			if (!entries.TryGetValue(__instance, out var value) || !object.ReferenceEquals(value.Window, window))
			{
				if (value != null)
				{
					PopOutBridge.TrackStandalone(value.Window, track: false);
					ownedWindows.Remove(value.Window);
				}
				entries.Remove(__instance);
				Entry entry = new Entry();
				entry.Owner = __instance;
				entry.Window = window;
				value = entry;
				FrameworkElement mainRoot = MainRoot;
				Panel panel = VisualTreeHelper.GetParent(window) as Panel;
				if (panel != null && mainRoot != null && panel.IsDescendantOf(mainRoot))
				{
					value.Home = panel;
					value.HomeIsGamePanel = (bool)inPanelField.GetValue(__instance);
				}
				else
				{
					value.Home = MainPanel(__instance, out value.HomeIsGamePanel);
				}
				if (value.Home == null)
				{
					return;
				}
				value.Main = Snapshot(window);
				value.Path = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "contacts-popout-v1.txt");
				try
				{
					value.State = ContactPopOutState.Parse((!File.Exists(value.Path)) ? null : File.ReadAllText(value.Path));
				}
				catch (Exception error)
				{
					value.State = new ContactPopOutState
					{
						Writable = false
					};
					Warn("Contacts saved screen choice could not be read", error);
				}
				value.LastSaved = value.State.Encode();
				entries.Add(__instance, value);
				ownedWindows.Add(window, value);
			}
			DependencyObject dependencyObject = tabField.GetValue(__instance) as DependencyObject;
			StackPanel stackPanel = ((!(dependencyObject == null)) ? (VisualTreeHelper.GetParent(dependencyObject) as StackPanel) : null);
			if (PopOutEnabled && stackPanel != null && (value.Button == null || !value.Button.IsDescendantOf(window)))
			{
				value.Button = new Button
				{
					Name = "SestContactsPopOut",
					Width = 114f,
					Height = 24f,
					Margin = new Thickness(8f, 0f, 0f, 0f),
					FontSize = 12f,
					Focusable = false
				};
				Entry captured = value;
				// The click runs inside Noesis input handling of the view the
				// window is in; it only records the switch for the next tick.
				value.Button.Click += delegate(object sender, RoutedEventArgs args)
				{
					if (!captured.Leaving)
					{
						captured.Request = (!captured.Detached) ? 1 : 2;
					}
					args.Handled = true;
				};
				stackPanel.Children.Add(value.Button);
			}
			if (__0 && !value.InitialChoiceApplied)
			{
				bool popOut = PopOutEnabled && value.State.Detached && PopOutBridge.CanOpenStandalone;
				if (popOut || VisualTreeHelper.GetParent(window) != value.Home)
				{
					Leave(value, popOut);
				}
				value.InitialChoiceApplied = true;
			}
			Step(value);
			if (value.Button != null)
			{
				bool flag = value.Detached || PopOutBridge.CanOpenStandalone;
				value.Button.Content = ((!value.Detached) ? "Pop out" : "Return to game");
				value.Button.IsEnabled = flag && !window.Maximized && !value.Leaving && value.Request == 0;
				value.Button.ToolTip = (window.Maximized ? "Restore the window from maximized size before changing screens" : ((!flag) ? "Pop-Out Windows is not ready yet" : ((!value.Detached) ? "Move Contacts and Classification Rules to their own desktop window" : "Return Contacts and Classification Rules to the main game screen")));
			}
		}
		catch (Exception error2)
		{
			Warn("Contacts pop-out control unavailable; original content retained", error2);
		}
	}

	private static CostWindowState Snapshot(Window window)
	{
		float num = ((!float.IsNaN(window.Width)) ? window.Width : window.ActualWidth);
		float num2 = ((!float.IsNaN(window.Height)) ? window.Height : window.ActualHeight);
		CostWindowState costWindowState = new CostWindowState();
		costWindowState.X = ((!float.IsNaN(window.X)) ? Math.Max(0f, window.X) : 0f);
		costWindowState.Y = ((!float.IsNaN(window.Y)) ? Math.Max(0f, window.Y) : 0f);
		costWindowState.Width = ((!(num >= 100f)) ? 1250f : num);
		costWindowState.Height = ((!(num2 >= 100f)) ? 426f : num2);
		costWindowState.Positioned = true;
		return costWindowState;
	}

	private static void Apply(Window window, CostWindowState placement, FrameworkElement root)
	{
		if (root.ActualWidth > 0f && root.ActualHeight > 0f)
		{
			placement.Fit(new CostBounds(8f, 8f, root.ActualWidth - 8f, root.ActualHeight - 8f), menu: false);
		}
		window.Width = placement.Width;
		window.Height = placement.Height;
		window.X = placement.X;
		window.Y = placement.Y;
	}

	private static void Save(Entry entry)
	{
		string text = entry.State.Encode();
		if (!(text == entry.LastSaved))
		{
			entry.State.Save(entry.Path);
			entry.LastSaved = text;
		}
	}

	// Runs the switch the button recorded, and the second step of a switch
	// already under way. Called from every Contact Log tick (Unity Update),
	// never from inside Noesis input handling.
	private static void Step(Entry entry)
	{
		if (entry.Leaving)
		{
			if (UnityEngine.Time.frameCount - entry.LeftFrame >= SettleFrames)
			{
				// One attempt: a window that could not join a view is left to
				// Contact Log, which builds a new one in the game panel.
				try
				{
					Move(entry, entry.LeavingDetached);
				}
				finally
				{
					entry.Leaving = false;
				}
			}
		}
		else if (entry.Request != 0)
		{
			bool detached = entry.Request == 1;
			entry.Request = 0;
			if (detached != entry.Detached)
			{
				Leave(entry, detached);
			}
		}
	}

	// A switch between the main game screen and the Pop-Out board moves the
	// same window between two Noesis views. Noesis must not meet the window in
	// its new view before the view it left has updated without it: on game
	// 0.9.3-261204b with Pop-Out Windows 2.1.0, 'Return to game' doing both in
	// one click crashed the game in View.Update (access violation in
	// Noesis.dll). So every switch has two steps. Leave, the first, gives back
	// the keyboard focus, mouse capture and mouse-over the window holds in its
	// view, records its geometry and takes it out of that view; Move, the
	// second, SettleFrames frames later, adds it to its destination.
	private static void Leave(Entry entry, bool detached)
	{
		if (entry.Moving || entry.Leaving || entry.Window.Maximized || NoesisTeardown.InProgress || (detached && !PopOutBridge.CanOpenStandalone))
		{
			return;
		}
		Window window = entry.Window;
		Panel from = (window.Parent as Panel) ?? (VisualTreeHelper.GetParent(window) as Panel);
		if (from == null)
		{
			return;
		}
		CostWindowState placement = Snapshot(window);
		if (!entry.Detached && object.ReferenceEquals(from, entry.Home))
		{
			saveGeometry.Invoke(entry.Owner, null);
			entry.Main = placement;
		}
		else
		{
			entry.State.Placement = placement;
		}
		ReleaseInput(window, entry.Detached);
		from.Children.Remove(window);
		PopOutBridge.TrackStandalone(window, track: false);
		entry.Leaving = true;
		entry.LeavingDetached = detached;
		entry.LeftFrame = UnityEngine.Time.frameCount;
	}

	// Keyboard focus and mouse capture inside the window go back to the view it
	// is leaving. On the Pop-Out board, which hears the mouse only while it is
	// over a floating window, the pointer is also moved off the window first,
	// so the board keeps no mouse-over state for it.
	private static void ReleaseInput(Window window, bool board)
	{
		if (window.IsMouseCaptureWithin)
		{
			Noesis.Mouse mouse = window.Mouse;
			UIElement captured = (mouse != null) ? mouse.Captured : null;
			if (captured != null)
			{
				captured.ReleaseMouseCapture();
			}
		}
		if (window.IsKeyboardFocusWithin)
		{
			Noesis.Keyboard keyboard = window.Keyboard;
			if (keyboard != null)
			{
				keyboard.ClearFocus();
			}
		}
		if (board && window.IsMouseOver)
		{
			View view = window.View;
			if (view != null)
			{
				view.MouseMove(-10000, -10000);
			}
		}
	}

	// The second step: the window, out of every view since Leave, joins its
	// destination. When it cannot (no Pop-Out host any more, or no game
	// screen), it goes home, or stays out and Contact Log builds a new window
	// in the game panel itself, as it does whenever its window loses its host.
	private static void Move(Entry entry, bool detached)
	{
		if (!entry.Leaving || entry.Moving || NoesisTeardown.InProgress)
		{
			return;
		}
		Panel panel = entry.Home;
		FrameworkElement frameworkElement = MainRoot;
		if (detached)
		{
			if (!PopOutBridge.OpenStandalone())
			{
				detached = false;
			}
			else
			{
				frameworkElement = PopOutBridge.Root;
				panel = frameworkElement as Panel;
			}
		}
		Panel panel2 = VisualTreeHelper.GetParent(entry.Window) as Panel;
		if (panel == null || frameworkElement == null || panel2 != null)
		{
			entry.Leaving = false;
			return;
		}
		object value = panelField.GetValue(entry.Owner);
		bool flag = (bool)inPanelField.GetValue(entry.Owner);
		bool detached2 = entry.Detached;
		bool detached3 = entry.State.Detached;
		entry.Moving = true;
		try
		{
			panel.Children.Add(entry.Window);
			entry.Leaving = false;
			entry.Detached = detached;
			panelField.SetValue(entry.Owner, entry.Home);
			inPanelField.SetValue(entry.Owner, entry.HomeIsGamePanel);
			Apply(entry.Window, (!detached) ? entry.Main : entry.State.Placement, frameworkElement);
			PopOutBridge.TrackStandalone(entry.Window, detached);
			entry.State.Detached = detached;
			Save(entry);
			Api.Log("Contacts and Classification Rules moved to " + ((!detached) ? "the main game screen" : "its own Pop-Out desktop window"));
		}
		catch
		{
			// Added this frame, so taken out again before its new view updates;
			// Contact Log rebuilds the window in the game panel at its next tick.
			Panel panel3 = VisualTreeHelper.GetParent(entry.Window) as Panel;
			if (panel3 != null)
			{
				panel3.Children.Remove(entry.Window);
			}
			PopOutBridge.TrackStandalone(entry.Window, track: false);
			entry.Leaving = false;
			entry.Detached = detached2;
			panelField.SetValue(entry.Owner, value);
			inPanelField.SetValue(entry.Owner, flag);
			entry.State.Detached = detached3;
			throw;
		}
		finally
		{
			entry.Moving = false;
		}
	}

	internal static bool BeforeStacking(object __instance)
	{
		if (NoesisTeardown.InProgress)
		{
			return false;
		}
		Entry value;
		return !entries.TryGetValue(__instance, out value) || (!value.Detached && !value.Moving && !value.Leaving);
	}

	// Called from Contact Log's UpdateStacking (see HoldStackOrder) where it
	// is about to put Contacts back at the end of its panel. True skips only
	// that move.
	internal static bool HoldStackMove(object instance)
	{
		try
		{
			if (NoesisTeardown.InProgress || !entries.TryGetValue(instance, out var value))
			{
				return false;
			}
			float unscaledTime = UnityEngine.Time.unscaledTime;
			value.StackMoves = ((value.StackMoves > 0 && unscaledTime - value.StackMoveAt <= StackMoveGap) ? (value.StackMoves + 1) : 1);
			value.StackMoveAt = unscaledTime;
			bool flag = value.StackMoves > StackMovesAllowed;
			if (flag && !value.StackHeld && stackHoldsReported < 3)
			{
				stackHoldsReported++;
				Api.Log("Contacts window order: another window keeps returning after Contacts; Contact Log's move to the end paused while it does (Z-order stacking unchanged)");
			}
			value.StackHeld = flag;
			return flag;
		}
		catch (Exception error)
		{
			Warn("Contacts window-order guard unavailable; Contact Log's stacking retained", error);
			return false;
		}
	}

	// Contact Log 1.0.1 UpdateStacking: 'if (index >= 0 && index < count - 1)
	// { ...; RemoveChild(_panel, _window); Ui.Add(_panel, _window); ... }'.
	// Adds '&& !HoldStackMove(this)' to that test; nothing else changes.
	internal static IEnumerable<CodeInstruction> HoldStackOrder(IEnumerable<CodeInstruction> input)
	{
		List<CodeInstruction> list = input.ToList();
		int num = -1;
		for (int i = 3; i + 4 < list.Count; i++)
		{
			if (list[i].opcode == OpCodes.Ldloc_1 && list[i + 1].opcode == OpCodes.Ldloc_0 && list[i + 2].opcode == OpCodes.Ldc_I4_1 && list[i + 3].opcode == OpCodes.Sub && (list[i + 4].opcode == OpCodes.Bge || list[i + 4].opcode == OpCodes.Bge_S) && list[i - 3].opcode == OpCodes.Ldloc_1 && list[i - 2].opcode == OpCodes.Ldc_I4_0 && (list[i - 1].opcode == OpCodes.Blt || list[i - 1].opcode == OpCodes.Blt_S) && BranchTarget(list, list[i - 1].operand) >= 0 && BranchTarget(list, list[i - 1].operand) == BranchTarget(list, list[i + 4].operand))
			{
				if (num != -1)
				{
					throw new InvalidOperationException("Contact Log stacking test is ambiguous");
				}
				num = i + 4;
			}
		}
		if (num < 0)
		{
			throw new InvalidOperationException("inspected Contact Log stacking test missing");
		}
		int num2 = list.FindIndex(num, (CodeInstruction c) => (c.operand as MethodInfo)?.Name == "RemoveChild");
		if (num2 < 0 || list.Skip(num2 + 1).Any((CodeInstruction c) => (c.operand as MethodInfo)?.Name == "RemoveChild") || list[num + 1].labels.Count != 0)
		{
			throw new InvalidOperationException("inspected Contact Log move to the end missing");
		}
		list.InsertRange(num + 1, new CodeInstruction[3]
		{
			new CodeInstruction(OpCodes.Ldarg_0),
			new CodeInstruction(OpCodes.Call, typeof(ContactWindowBridge).GetMethod("HoldStackMove", BindingFlags.Static | BindingFlags.NonPublic)),
			new CodeInstruction(OpCodes.Brtrue, list[num].operand)
		});
		return list;
	}

	// Harmony gives each branch its own label; the target carries them all.
	private static int BranchTarget(List<CodeInstruction> list, object label)
	{
		return (label is System.Reflection.Emit.Label target) ? list.FindIndex((CodeInstruction c) => c.labels.Contains(target)) : (-1);
	}

	internal static bool BeforeSaveGeometry(object __instance)
	{
		if (NoesisTeardown.InProgress)
		{
			return false;
		}
		if (!entries.TryGetValue(__instance, out var value) || (!value.Detached && !value.Moving && !value.Leaving))
		{
			return true;
		}
		if (value.Detached && !value.Moving && !value.Leaving)
		{
			value.State.Placement = Snapshot(value.Window);
			Save(value);
		}
		return false;
	}

	internal static bool BeforePopOutRemember(Window window)
	{
		Entry value;
		return window == null || !ownedWindows.TryGetValue(window, out value);
	}

	internal static void BeforeReset(object __instance)
	{
		if (!entries.TryGetValue(__instance, out var value))
		{
			return;
		}
		try
		{
			if (!NoesisTeardown.InProgress)
			{
				if (value.Detached && !value.Leaving)
				{
					value.State.Placement = Snapshot(value.Window);
					Save(value);
				}
				PopOutBridge.TrackStandalone(value.Window, track: false);
				Panel panel = VisualTreeHelper.GetParent(value.Window) as Panel;
				if (panel != null)
				{
					panel.Children.Remove(value.Window);
				}
			}
		}
		catch (Exception error)
		{
			Warn("Contacts detached-host cleanup unavailable", error);
		}
		finally
		{
			entries.Remove(__instance);
			ownedWindows.Remove(value.Window);
		}
	}

	private static void Warn(string label, Exception error)
	{
		if (!reported)
		{
			reported = true;
			Api.LogFailure(label, error);
		}
	}
}
