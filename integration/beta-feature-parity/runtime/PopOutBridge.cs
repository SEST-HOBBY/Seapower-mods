using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Noesis;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

internal static class PopOutBridge
{
	private sealed class FormEntry
	{
		internal Button Button;

		internal object Bar;

		internal bool Initialized;
	}

	// Pop-Out Windows 2.0.1 and 2.1.0, the reviewed images in
	// data/author-images.json. 2.0 renders the pop-out host off screen and
	// floats each tracked window in a desktop window of its own (FloatingBoard).
	// PopOutScreen keeps Instance, root, host, HostOpening, Decorate, Move,
	// Place, Remember, Open and ScreenCutOut.Windows with the same contracts;
	// the monitor members (DisplayAvailable, screenDisplay, hint,
	// ScreenCutOut.Collect) are gone, and Open always succeeds once built.
	// A floating window's clicks reach the board's Noesis view from the
	// desktop window's message handler, so a button there only records a
	// screen switch, and the next Update runs it (Group Manager here, Contacts
	// in ContactWindowBridge, the strike panel in StrikePopOut).


	private static Type screenType;

	private static PropertyInfo instance;

	private static FieldInfo root;

	private static FieldInfo host;

	private static MethodInfo opening;

	private static MethodInfo decorate;

	private static MethodInfo move;

	private static MethodInfo place;

	private static MethodInfo openStandalone;

	private static FieldInfo cutOut;

	private static PropertyInfo cutOutWindows;

	private static PropertyInfo mainHost;

	private static bool formationBound;

	private static bool popRejected;

	private static bool formationRejected;

	private static bool formationErrorReported;

	private static double retry;

	// The Group Manager view model whose screen switch the button asked for.
	private static object formationRequest;

	[ThreadStatic]
	private static MainGameViewModel scopedMain;

	[ThreadStatic]
	private static FrameworkElement scopedRoot;

	private static readonly ConditionalWeakTable<Window, FormEntry> forms = new ConditionalWeakTable<Window, FormEntry>();

	private static object Screen => (!(instance == null)) ? instance.GetValue(null, null) : null;

	internal static bool CanOpenStandalone => Screen != null;

	internal static FrameworkElement Root
	{
		get
		{
			object screen = Screen;
			return (screen != null) ? (root.GetValue(screen) as FrameworkElement) : null;
		}
	}

	// Pop-Out's own view of the game's main window host (private MainHost).
	internal static WindowHost MainHost
	{
		get
		{
			object screen = Screen;
			return (screen != null && mainHost != null) ? (mainHost.GetValue(screen, null) as WindowHost) : null;
		}
	}

	private static WindowHost Host
	{
		get
		{
			object screen = Screen;
			return (screen != null) ? (host.GetValue(screen) as WindowHost) : null;
		}
	}

	// Hash the Workshop file the loader recorded for the image (an unadapted
	// image is its own location), exactly as ContactsFix.Require and
	// WorldOperations do.
	// The reviewed images are data/author-images.json (AuthorImages.cs).
	private static bool HashMatches(Assembly assembly, string[] reviewed)
	{
		return Array.IndexOf(reviewed, Api.FileSha256Hex(AnchorChain.BetaAssemblyPolicy.OriginalLocation(assembly))) >= 0;
	}

	// A listed image, or one whose code this bridge touches is unchanged
	// (AuthorFit.cs, data/author-contracts.json). mod: the list's assembly name.
	private static bool Accepts(Assembly assembly, string mod, string[] reviewed)
	{
		return HashMatches(assembly, reviewed) || AuthorFit.Fits(assembly, mod, "pop-out bridge");
	}

	internal static void EnsureBound()
	{
		if (!NativeCombatSurface.Ready)
		{
			return;
		}
		double num = (double)Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
		if (num < retry)
		{
			return;
		}
		retry = num + 1.0;
		// Once both decisions are final, keep the independent Contacts retry
		// below without allocating the entire assembly list every second.
		if ((screenType == null && !popRejected) || (!formationBound && !formationRejected))
		{
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (Assembly assembly in assemblies)
			{
				if (!BindScreen(assembly))
				{
					continue;
				}
				if (!formationBound && !formationRejected && assembly.GetType("SeaPowerSquadPanel.SquadManagerController", throwOnError: false) != null)
				{
					if (!Accepts(assembly, "SeaPowerSquadPanel", AuthorImages.SeaPowerSquadPanel))
					{
						formationRejected = true;
						Api.Log("formation pop-out bridge inactive for an uninspected Group Manager DLL");
						continue;
					}
					Type type = Api.Type(assembly, "SeaPowerSquadPanel.SquadManagerController");
					Api.Hooks(Api.Method(type, "Tick", typeof(void), typeof(MainGameViewModel)), typeof(PopOutBridge), "BeforeFormation", "AfterFormation", "io.github.sest-hobby.formation-popout", "FinishFormation");
					Api.Postfix(Api.Method(typeof(MainGameViewModel), "get_RootControl", typeof(FrameworkElement)), typeof(PopOutBridge), "RootForFormation", "io.github.sest-hobby.formation-popout");
					Type type2 = Api.Type(assembly, "SeaPowerSquadPanel.SquadBarController");
					Api.Hooks(Api.Method(type2, "UseState", typeof(void), Api.Type(assembly, "SeaPowerSquadPanel.SquadWindowState")), typeof(PopOutBridge), "StateForFormation", null, "io.github.sest-hobby.formation-popout");
					formationBound = true;
					Api.Log("Group Manager pop-out bridge installed for its reviewed image: original controls, scoped host lookup, separate placement");
				}
			}
		}
		try
		{
			ContactWindowBridge.EnsureBound();
		}
		catch (Exception error)
		{
			ContactWindowBridge.Disable(error);
		}
	}

	// Binds PopOutScreen from one assembly. False only for an uninspected
	// Pop-Out image (EnsureBound's former `continue`). A missing member leaves
	// the bridge unbound (Screen null) instead of half bound, then rethrows.
	private static bool BindScreen(Assembly assembly)
	{
		if (screenType != null || popRejected || assembly.GetType("SeaPowerPopOut.PopOutScreen", throwOnError: false) == null)
		{
			return true;
		}
		if (!Accepts(assembly, "SeaPowerPopOut", AuthorImages.SeaPowerPopOut))
		{
			popRejected = true;
			Api.Log("pop-out bridge inactive for an uninspected Pop-Out DLL");
			return false;
		}
		try
		{
			screenType = assembly.GetType("SeaPowerPopOut.PopOutScreen");
			instance = screenType.GetProperty("Instance", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
			root = screenType.GetField("root", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
			host = screenType.GetField("host", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
			opening = Api.Method(screenType, "HostOpening", typeof(bool), typeof(WindowHost), typeof(object));
			decorate = Api.Method(screenType, "Decorate", typeof(void), typeof(Window));
			move = Api.Method(screenType, "Move", typeof(void), typeof(object), typeof(bool), typeof(bool));
			place = Api.Method(screenType, "Place", typeof(void), typeof(Window), typeof(string));
			openStandalone = Api.Method(screenType, "Open", typeof(bool));
			mainHost = screenType.GetProperty("MainHost", BindingFlags.Instance | BindingFlags.NonPublic);
			if (mainHost == null || mainHost.PropertyType != typeof(WindowHost) || mainHost.GetGetMethod(nonPublic: true) == null)
			{
				throw new MissingMemberException("captured pop-out main window host");
			}
			// 1.3.0 keeps the tracked window list in ScreenCutOut.Windows.
			cutOut = screenType.GetField("cutOut", BindingFlags.Instance | BindingFlags.NonPublic);
			cutOutWindows = cutOut?.FieldType.GetProperty("Windows", BindingFlags.Instance | BindingFlags.Public);
			if (openStandalone == null || cutOutWindows == null || cutOutWindows.PropertyType != typeof(List<Window>))
			{
				throw new MissingMemberException("captured standalone pop-out host");
			}
			Api.Hooks(Api.Method(screenType, "Remember", typeof(void), typeof(Window)), typeof(ContactWindowBridge), "BeforePopOutRemember", null, "io.github.sest-hobby.contacts-popout");
			// 1.3.0's TitleMenu.Set skips windows whose view model comes from
			// another mod's assembly (TitleMenu.Ours), which would drop the
			// 'popout' entry from SEST's F11 window. A prefix (not a postfix)
			// answers for that view model before Ours logs its "another mod's
			// window" line.
			Type titleMenu = assembly.GetType("SeaPowerPopOut.SmartWindows.TitleMenu", throwOnError: true);
			Api.Hooks(Api.Method(titleMenu, "Ours", typeof(bool), typeof(Window)), typeof(PopOutBridge), "OursForCosts", null, "io.github.sest-hobby.contacts-popout");
			if (instance == null || root == null || host == null)
			{
				throw new MissingMemberException("captured pop-out window host");
			}
			Api.Log("native window bridge attached to the inspected Pop-Out Windows image");
		}
		catch
		{
			screenType = null;
			instance = null;
			popRejected = true;
			throw;
		}
		return true;
	}

	// The bridge is bound once the inspected Pop-Out image has been seen.
	internal static bool Bound => screenType != null;

	// Prefix on TitleMenu.Ours(Window): SEST's F11 cost window and the window
	// that carries the Coordinated Strike panel count as Pop-Out's own, so they
	// keep the 'popout' title-menu entry. Every other window runs the original.
	internal static bool OursForCosts(Window __0, ref bool __result)
	{
		if (__0 != null && (__0.DataContext is CumulativeCombatCostsViewModel || __0.DataContext is StrikePanelViewModel || __0.DataContext is MnoWindowModel))
		{
			__result = true;
			return false;
		}
		return true;
	}

	internal static bool OpenStandalone()
	{
		object screen = Screen;
		return screen != null && openStandalone != null && (bool)openStandalone.Invoke(screen, null);
	}

	internal static void TrackStandalone(Window window, bool track)
	{
		object screen = Screen;
		if (screen == null || cutOut == null || cutOutWindows == null || window == null)
		{
			return;
		}
		if (!(cutOutWindows.GetValue(cutOut.GetValue(screen), null) is IList list))
		{
			throw new MissingMemberException("captured pop-out tracking list");
		}
		if (track)
		{
			if (!list.Contains(window))
			{
				list.Add(window);
			}
		}
		else
		{
			list.Remove(window);
		}
	}

	internal static bool Contains(object model)
	{
		WindowHost windowHost = Host;
		return windowHost != null && windowHost.Windows.Contains(model);
	}

	internal static bool HostOpening(WindowHost home, object model)
	{
		EnsureBound();
		object screen = Screen;
		return screen == null || (bool)opening.Invoke(screen, new object[2] { home, model });
	}

	internal static void Remove(object model)
	{
		WindowHost windowHost = Host;
		if (windowHost != null)
		{
			windowHost.Windows.Remove(model);
		}
	}

	internal static bool InMainHost(object model)
	{
		WindowHost windowHost = MainHost;
		return windowHost != null && windowHost.Windows.Contains(model);
	}

	internal static void RemoveFromMain(object model)
	{
		WindowHost windowHost = MainHost;
		if (windowHost != null)
		{
			windowHost.Windows.Remove(model);
		}
	}

	// Pop-Out's Move only takes a view model that is already in its MainHost.
	// The model is added there and moved out in the same frame, so no copy is
	// drawn in the game window. Pop-Out records the choice by type name.
	internal static bool PopOut(object model)
	{
		object screen = Screen;
		WindowHost main = MainHost;
		if (screen == null || main == null || model == null || !OpenStandalone())
		{
			return false;
		}
		if (!main.Windows.Contains(model))
		{
			main.Windows.Add(model);
		}
		move.Invoke(screen, new object[3] { model, true, true });
		if (Contains(model))
		{
			return true;
		}
		main.Windows.Remove(model);
		return false;
	}

	internal static void Decorate(Window window)
	{
		object screen = Screen;
		if (screen != null)
		{
			decorate.Invoke(screen, new object[1] { window });
		}
	}

	private static void Move(object model)
	{
		object screen = Screen;
		if (screen != null)
		{
			move.Invoke(screen, new object[3]
			{
				model,
				!Contains(model),
				true
			});
		}
	}

	internal static void BeforeFormation(MainGameViewModel __0, ref object __state)
	{
		__state = Tuple.Create(scopedMain, scopedRoot);
		object request = formationRequest;
		if (request != null)
		{
			formationRequest = null;
			try
			{
				if (!NoesisTeardown.InProgress)
				{
					Move(request);
				}
			}
			catch (Exception error)
			{
				if (!formationErrorReported)
				{
					formationErrorReported = true;
					Api.LogFailure("Group Manager screen switch failed; prior host retained", error);
				}
			}
		}
		if (!NoesisTeardown.InProgress && __0 != null && Contains(__0.FormationManager) && Root != null)
		{
			scopedMain = __0;
			scopedRoot = Root;
		}
	}

	internal static void RootForFormation(MainGameViewModel __instance, ref FrameworkElement __result)
	{
		if (object.ReferenceEquals(scopedMain, __instance) && scopedRoot != null)
		{
			__result = scopedRoot;
		}
	}

	internal static Exception FinishFormation(Exception __exception, object __state)
	{
		Tuple<MainGameViewModel, FrameworkElement> tuple = __state as Tuple<MainGameViewModel, FrameworkElement>;
		scopedMain = tuple?.Item1;
		scopedRoot = tuple?.Item2;
		return __exception;
	}

	internal static void StateForFormation(object __instance, ref object __0)
	{
		Window window = (Window)__instance.GetType().GetField("_window", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).GetValue(__instance);
		if (Contains(window.DataContext) && __0 != null)
		{
			Type type = __0.GetType();
			string text = (string)type.GetMethod("Serialize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).Invoke(__0, null);
			__0 = type.GetMethod("Parse", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[1] { text });
		}
	}

	internal static void AfterFormation(object __instance)
	{
		try
		{
			if (Screen == null || NoesisTeardown.InProgress)
			{
				return;
			}
			object value = __instance.GetType().GetField("_bar", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).GetValue(__instance);
			if (value == null)
			{
				return;
			}
			Window window = value.GetType().GetField("_window", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).GetValue(value) as Window;
			if (window == null)
			{
				return;
			}
			StackPanel stackPanel = NativeCombatSurface.Walk(window).OfType<StackPanel>().FirstOrDefault((StackPanel p) => p.Name == "AirSquadTools");
			if (stackPanel == null)
			{
				return;
			}
			if (!forms.TryGetValue(window, out var value2))
			{
				value2 = new FormEntry();
				forms.Add(window, value2);
			}
			if (value2.Button == null || !value2.Button.IsDescendantOf(window))
			{
				value2.Button = (Button)GUI.ParseXaml("<Button xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Name='SestFormationPopOut' Width='24' Height='20' Margin='0,0,3,0' FontSize='14' Focusable='False'/>");
				value2.Button.Click += delegate(object s, RoutedEventArgs e)
				{
					formationRequest = window.DataContext;
					e.Handled = true;
				};
				stackPanel.Children.Insert(0, value2.Button);
			}
			bool flag = Contains(window.DataContext);
			value2.Button.Content = ((!flag) ? "↗" : "↙");
			value2.Button.ToolTip = ((!flag) ? "Pop out Group Manager" : "Return Group Manager to the game");
			if (flag && (!value2.Initialized || !object.ReferenceEquals(value2.Bar, value)))
			{
				object screen = Screen;
				if (screen != null)
				{
					place.Invoke(screen, new object[2]
					{
						window,
						window.DataContext.GetType().Name
					});
				}
				object value3 = value.GetType().GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).GetValue(value);
				if (value3 != null)
				{
					value3.GetType().GetMethod("SetPosition", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).Invoke(value3, new object[2] { window.X, window.Y });
					float num = ((!float.IsNaN(window.Width)) ? window.Width : window.ActualWidth);
					float num2 = ((!float.IsNaN(window.Height)) ? window.Height : 0f);
					value3.GetType().GetMethod("SetSize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).Invoke(value3, new object[3] { num, num2, 1f });
				}
				value2.Initialized = true;
			}
			value2.Bar = value;
		}
		catch (Exception error)
		{
			if (!formationErrorReported)
			{
				formationErrorReported = true;
				Api.LogFailure("formation pop-out control unavailable; original group controls retained", error);
			}
		}
	}
}
