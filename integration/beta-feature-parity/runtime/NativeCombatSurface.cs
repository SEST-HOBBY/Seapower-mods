using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Noesis;
using Noesis.Interactivity;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

internal static class NativeCombatSurface
{
	private static readonly CumulativeCombatCostsViewModel model = new CumulativeCombatCostsViewModel();

	private static FrameworkElement root;

	private static WindowHost home;

	private static Window window;

	private static ScrollViewer scroll;

	private static StackPanel summaryPanel;

	private static StackPanel detailPanel;
    private static WrapPanel worldTabs;

	private static int renderedRevision = -1;

	private static ResourceDictionary templates;

	private static bool shown;

	private static bool closing;

	private static bool wasLive;

	private static bool boundsLogged;

	private static string scope;

	private static string path;

	private static CostWindowState state;

	// A mission bound to an inspected tracker opens as the compact panel
	// (CostCompactRules) unless the player chose the full window. Each has its
	// own place and size: state and path point at the one in use.
	private static CostWindowState fullState;

	private static CostWindowState compactState;

	private static string fullPath;

	private static string compactPath;

	private static string modePath;

	private static bool compactChosen = true;

	private static bool compactApplied;

	private static bool modePending;

	private static Button modeButton;

	private static TextBlock notesBlock;

	// The board to click on (CostBoard); the text rows stay for the world map's
	// other pages and take over if the board fails.
	private static Grid boardPlace;

	private static CostBoard board;

	private static bool boardFailed;

	private static PageBoard page;

	private static bool pageFailed;

	private static readonly HashSet<string> pageTurned = new HashSet<string>(StringComparer.Ordinal);

	private static Exception boardError;

	private static CostBoardSettings boardSettings;

	private static double nextLayout;

	private static double nextSave;

	private static string lastSaved;

	private static PropertyInfo cameraPressed;

	private static FieldInfo uiInitialized;

	private static readonly UiStartupGate startup = new UiStartupGate();

	private const string Xaml = "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:local='clr-namespace:SeapowerUI' xmlns:sest='clr-namespace:Sest.RuntimeFixes;assembly=SEST.RuntimeFixes'>\n<DataTemplate DataType='{x:Type sest:CumulativeCombatCostsViewModel}'>\n<local:Window x:Name='SestCostWindow' Header='{Binding Title}' Width='570' Height='560' MinWidth='100' MinHeight='100' X='12' Y='170' AnchorRight='False' AnchorBottom='False' Draggable='True' CanResize='True' HorizontalAlignment='Left' VerticalAlignment='Top' HorizontalContentAlignment='Stretch' VerticalContentAlignment='Stretch' Background='#ED151D24'>\n<Border Margin='4' Padding='6' Background='#ED151D24'><Grid><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>\n<Grid Margin='0,0,0,8'><Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions><Button x:Name='SestCostMode' Content='{Binding ModeLabel}' ToolTip='{Binding ModeTip}' FontSize='11' Padding='8,2' Margin='0,0,8,0' Focusable='False' VerticalAlignment='Center' Visibility='Collapsed'/><TextBlock Grid.Column='1' Text='{Binding Subtitle}' Foreground='#9BAEBB' FontSize='11' TextWrapping='Wrap' VerticalAlignment='Center'/></Grid>\n<Grid x:Name='SestCostBoard' Grid.Row='2' Grid.RowSpan='2' Visibility='Collapsed'/>\n<WrapPanel x:Name='SestWorldTabs' Grid.Row='1' Margin='0,0,0,6' Visibility='Collapsed'/>\n<StackPanel x:Name='SestCostSummary' Grid.Row='2' Margin='0,0,0,10'/>\n<ScrollViewer x:Name='SestCostScroll' Grid.Row='3' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Background='Transparent' CanContentScroll='False'>\n<StackPanel x:Name='SestCostDetails' Margin='0,0,10,0'/></ScrollViewer>\n<TextBlock x:Name='SestCostNotes' Grid.Row='4' Text='{Binding Notes}' Foreground='#A8B6C2' FontSize='11' TextWrapping='Wrap' Margin='0,10,0,0'/>\n</Grid></Border></local:Window></DataTemplate></ResourceDictionary>";

	internal static bool Ready => startup.Ready && !NoesisTeardown.InProgress;

	// Not "not yet": it could not be started and will not be tried again.
	internal static bool Failed => startup.Failed;

	internal static bool IsMouseOver => shown && window != null && window.IsVisible && window.IsMouseOver || MnoWindow.AnyMouseOver;

	// The public beta (0.9.3-261216) and the default version (0.9.3-261116). Their
	// code differs in one method only, NoesisMediaPlayer's constructor, which opens
	// a video file by its local path on the beta (IL compared 26 Dec 2026).
	internal static readonly string[] InspectedNoesis =
	{
		"9945900638b4502ea7aea3686614edfbc8d6f6b686dfa105250342522ed5527d",
		"c5f13e31230b3bda9abc5df656b8956a6e5bc8d58cdcacfeadb2e004d2774082"
	};

	internal static void Bind()
	{
        if (uiInitialized != null) return;
		if (Array.IndexOf(InspectedNoesis, Api.FileSha256Hex(typeof(GUI).Assembly.Location)) < 0)
		{
			throw new InvalidOperationException("uninspected Noesis UI assembly");
		}
		uiInitialized = typeof(GUI).GetField("_initialized", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
		if (uiInitialized == null || !uiInitialized.IsStatic || uiInitialized.FieldType != typeof(bool))
		{
			throw new MissingFieldException("captured Noesis initialization flag");
		}
		Api.Log("native cost UI deferred until Noesis is initialized and a game view is attached");
	}

	internal static bool EnsureReady(bool live)
	{
		if (NoesisTeardown.InProgress || uiInitialized == null || !(bool)uiInitialized.GetValue(null))
		{
			return false;
		}
		if (startup.Ready)
		{
			return true;
		}
		FrameworkElement frameworkElement = Root(live);
		bool attachedView = frameworkElement != null && frameworkElement.IsLoaded && View.Find(frameworkElement) != null && Host(frameworkElement) != null;
		return startup.TryStart(initialized: true, attachedView, teardown: false, InitializeReady);
	}

	private static void InitializeReady()
	{
		GUI.RegisterType(typeof(CumulativeCombatCostsViewModel));
		templates = GUI.ParseXaml(Xaml) as ResourceDictionary;
		if (templates == null)
		{
			throw new InvalidOperationException("native cost-window template could not be parsed; original tracker retained");
		}
		Api.Hooks(Api.Method(Api.FindType("SeapowerUI.SceneEdit.Behaviours.MapDragger"), "MapZoom", typeof(void), typeof(object), typeof(MouseWheelEventArgs)), typeof(NativeCombatSurface), "BeforeMapWheel", null, "io.github.sest-hobby.cost-input");
		Type type = Api.FindType("SeaPower.CameraManager");
		cameraPressed = type.GetProperty("LeftMousePressed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
		if (cameraPressed == null || cameraPressed.PropertyType != typeof(bool))
		{
			throw new MissingMemberException("native camera mouse guard");
		}
		Api.Hooks(Api.Method(type, "OnLateUpdate", typeof(void)), typeof(NativeCombatSurface), "BeforeCamera", null, "io.github.sest-hobby.cost-input", "AfterCamera");
		Api.Log("native cost UI initialized after the game attached its Noesis view; map input guards installed");
	}

	private static void Register(FrameworkElement target)
	{
		if (target != null && !target.Resources.MergedDictionaries.Contains(templates))
		{
			target.Resources.MergedDictionaries.Add(templates);
		}
	}

	internal static IEnumerable<DependencyObject> Walk(DependencyObject start)
	{
		if (start == null)
		{
			yield break;
		}
		Queue<DependencyObject> queue = new Queue<DependencyObject>();
		queue.Enqueue(start);
		int count = 0;
		while (queue.Count > 0 && count++ < 20000)
		{
			DependencyObject current = queue.Dequeue();
			yield return current;
			int i = VisualTreeHelper.GetChildrenCount(current);
			for (int j = 0; j < i; j++)
			{
				queue.Enqueue(VisualTreeHelper.GetChild(current, j));
			}
		}
	}

	internal static WindowHost Host(DependencyObject target)
	{
		// DCM attaches to CampaignView and resolves its named WindowHost. It is
		// a different view from the linear Task Force menu and tactical mission.
        if (target is FrameworkElement named && named.FindName("WindowHost") is WindowHost direct)
            return direct;
		DependencyObject dependencyObject = target;
		while (dependencyObject != null)
		{
			BehaviorCollection behaviors = Interaction.GetBehaviors(dependencyObject);
			foreach (Behavior item in behaviors)
			{
				if (item is WindowHost)
				{
					return (WindowHost)item;
				}
			}
			dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
		}
		return null;
	}

	private static FrameworkElement Root(bool live)
	{
		if (WorldOperations.StrategicActive) return CampaignView.Instance;
		return (!live) ? LinearCampaignView.Instance : ((!(Globals._mainGameViewModel == null)) ? Globals._mainGameViewModel.RootControl : null);
	}

	internal static void Tick(bool live, bool open, CampaignCosts.CostView report, string identity, Action onClosed, double now, bool compactScope = false)
	{
		if (NoesisTeardown.InProgress)
		{
			Forget();
		}
		else
		{
			if (!Ready)
			{
				return;
			}
			PopOutBridge.EnsureBound();
			FrameworkElement objB = Root(live);
			if (!object.ReferenceEquals(root, objB) || wasLive != live)
			{
				Close();
				root = objB;
				wasLive = live;
				home = ((!(root == null)) ? Host(root) : null);
				string folder = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST");
				path = System.IO.Path.Combine(folder, WorldOperations.StrategicActive ? "combat-window-world.txt" : ((!live) ? "combat-window-campaign.txt" : "combat-window-mission.txt"));
				try
				{
					state = CostWindowState.Parse((!File.Exists(path)) ? null : File.ReadAllText(path));
				}
				catch (Exception error)
				{
					state = new CostWindowState();
					Api.LogFailure("cost-window placement could not be read; defaults used", error);
				}
				fullState = state;
				fullPath = path;
				bool world = WorldOperations.StrategicActive;
				compactPath = System.IO.Path.Combine(folder, world ? "combat-window-world-glance.txt" : "combat-window-mission-glance.txt");
				modePath = System.IO.Path.Combine(folder, world ? "combat-window-world-mode.txt" : "combat-window-mission-mode.txt");
				compactState = CostWindowState.Compact();
				// The GCO map opens the full window: its tabs are there.
				compactChosen = !world;
				compactApplied = false;
				modePending = false;
				if (live || world)
				{
					try
					{
						string olderPath = System.IO.Path.Combine(folder, "combat-window-mission-compact.txt");
						compactState = CostWindowState.CompactFrom((!File.Exists(compactPath)) ? null : File.ReadAllText(compactPath), (world || !File.Exists(olderPath)) ? null : File.ReadAllText(olderPath));
						if (!world || File.Exists(modePath))
						{
							compactChosen = CostCompactRules.ParseMode((!File.Exists(modePath)) ? null : File.ReadAllText(modePath));
						}
					}
					catch (Exception error2)
					{
						compactState = CostWindowState.Compact();
						Api.LogFailure("compact cost-panel placement could not be read; defaults used", error2);
					}
				}
				lastSaved = state.Encode();
				nextLayout = (nextSave = 0.0);
				boundsLogged = false;
				Register(root);
			}
			if (!open || root == null || home == null)
			{
				Close();
				return;
			}
			// Late binding and close handling must run even when F11 is hidden.
			// Only an open panel needs the pop-out resource dictionary.
			Register(PopOutBridge.Root);
			if (scope != identity)
			{
				scope = identity;
				if (scroll != null)
				{
					scroll.ScrollToVerticalOffset(0f);
					board?.Scroll.ScrollToVerticalOffset(0f);
					page?.Scroll.ScrollToVerticalOffset(0f);
				}
			}
			bool modeScope = WorldOperations.StrategicActive ? (report.World && report.Sheets != null && !boardFailed) : (compactScope && live);
			if (modePending)
			{
				modePending = false;
				if (modeScope)
				{
					compactChosen = !compactChosen;
					SaveMode();
				}
			}
			bool compactNow = modeScope && compactChosen;
			bool modeSwitched = compactNow != compactApplied;
			if (modeSwitched)
			{
				// Keep the place and size of the one being left, then use the other's.
				if (shown && NativeCombatSurface.window != null && !PopOutBridge.Contains(model) && state.Encode() != lastSaved)
				{
					state.Positioned = true;
					state.Save(path);
				}
				compactApplied = compactNow;
				state = (compactNow ? compactState : fullState);
				path = (compactNow ? compactPath : fullPath);
				lastSaved = state.Encode();
				nextLayout = 0.0;
			}
			model.SetMode(modeScope, compactNow);
			model.Set(report, live);
			if (boardError != null)
			{
				DropBoard(boardError);
			}
			if (!shown)
			{
				if (PopOutBridge.HostOpening(home, model))
				{
					home.Windows.Add(model);
				}
				shown = true;
				nextLayout = 0.0;
				Api.Log("native cumulative-cost window opened in " + ((!live) ? "campaign" : "mission") + (compactNow ? " as the compact panel; Details opens the full window" : "; draggable, resizable, native scrolling"));
			}
			else if (!home.Windows.Contains(model) && !PopOutBridge.Contains(model))
			{
				shown = false;
				NativeCombatSurface.window = null;
				scroll = null;
				summaryPanel = (detailPanel = null);
                worldTabs = null;
				modeButton = null;
				notesBlock = null;
				board = null;
				page = null;
				boardPlace = null;
				renderedRevision = -1;
				onClosed?.Invoke();
				return;
			}
			if (now < nextLayout)
			{
				return;
			}
			nextLayout = now + 0.2;
			FrameworkElement frameworkElement = ((!PopOutBridge.Contains(model)) ? root : PopOutBridge.Root);
			Window window = ((!(NativeCombatSurface.window != null) || !NativeCombatSurface.window.IsDescendantOf(frameworkElement)) ? Walk(frameworkElement).OfType<Window>().FirstOrDefault((Window w) => object.ReferenceEquals(w.DataContext, model)) : NativeCombatSurface.window);
			if (window == null)
			{
				return;
			}
			if (!object.ReferenceEquals(NativeCombatSurface.window, window))
			{
				NativeCombatSurface.window = window;
				scroll = Walk(NativeCombatSurface.window).OfType<ScrollViewer>().FirstOrDefault((ScrollViewer s) => s.Name == "SestCostScroll");
				summaryPanel = Walk(NativeCombatSurface.window).OfType<StackPanel>().FirstOrDefault((StackPanel p) => p.Name == "SestCostSummary");
				detailPanel = Walk(NativeCombatSurface.window).OfType<StackPanel>().FirstOrDefault((StackPanel p) => p.Name == "SestCostDetails");
				if (summaryPanel == null || detailPanel == null)
				{
					throw new MissingMemberException("native cost report text panels");
				}
                worldTabs = Walk(NativeCombatSurface.window).OfType<WrapPanel>().FirstOrDefault(p => p.Name == "SestWorldTabs");
                if (worldTabs != null)
                {
                    worldTabs.Children.Clear();
                    string[] labels = WorldOperations.Tabs;
                    for (int i = 0; i < labels.Length; i++)
                    {
                        int index = i;
                        // A toggle, as the cost board's: the one that is on is the open page.
                        var button = ToolUi.Toggle(labels[i], null, index == WorldOperations.Tab, on => { WorldOperations.SelectTab(index); MarkTab(); });
                        button.Height = 24f;
                        button.FontSize = 12f;
                        worldTabs.Children.Add(button);
                    }
                }
				modeButton = Walk(NativeCombatSurface.window).OfType<Button>().FirstOrDefault((Button b) => b.Name == "SestCostMode");
				notesBlock = Walk(NativeCombatSurface.window).OfType<TextBlock>().FirstOrDefault((TextBlock t) => t.Name == "SestCostNotes");
				if (modeButton != null)
				{
					modeButton.Click += OnMode;
				}
				boardPlace = Walk(NativeCombatSurface.window).OfType<Grid>().FirstOrDefault((Grid g) => g.Name == "SestCostBoard");
				board = null;
				page = null;
				Bounded(NativeCombatSurface.window);
				renderedRevision = -1;
				NativeCombatSurface.window.PreviewMouseWheel += OnWheel;
				if (!PopOutBridge.Contains(model))
				{
					ApplyBounds(live, initial: true);
				}
				PopOutBridge.Decorate(NativeCombatSurface.window);
			}
			else if (modeSwitched && !PopOutBridge.Contains(model))
			{
				ApplyBounds(live, initial: true);
			}
			// The game's window lets its content grow sideways, so text wraps only
			// inside a width of its own: the window's, less margins and scroll bar.
			float inside = NativeCombatSurface.window.ActualWidth - 44f;
			if (inside > 60f)
			{
				foreach (FrameworkElement text in new FrameworkElement[] { summaryPanel, detailPanel, notesBlock })
				{
					if (text != null && !(Math.Abs(text.Width - inside) < 0.5f))
					{
						text.HorizontalAlignment = HorizontalAlignment.Left;
						text.Width = inside;
					}
				}
			}
			bool boarded = Board(report, inside);
			if (renderedRevision != model.Revision)
			{
				if (worldTabs != null)
                {
                    worldTabs.Visibility = model.World && !model.Compact ? Visibility.Visible : Visibility.Collapsed;
                    MarkTab();
                }
				if (modeButton != null)
				{
					modeButton.Visibility = model.ModeAvailable ? Visibility.Visible : Visibility.Collapsed;
				}
				if (notesBlock != null)
				{
					notesBlock.Visibility = model.Compact ? Visibility.Collapsed : Visibility.Visible;
				}
                NativeCostTypography.Render(summaryPanel, model.SummaryRows, model.Compact);
				NativeCostTypography.Render(detailPanel, model.DetailRows, model.Compact);
				renderedRevision = model.Revision;
			}
			ToolUi.Show(scroll, !boarded);
			ToolUi.Show(summaryPanel, !boarded);
			if (!PopOutBridge.Contains(model))
			{
				ApplyBounds(live, initial: false);
			}
			if (now >= nextSave && !PopOutBridge.Contains(model))
			{
				nextSave = now + 1.0;
				string text = state.Encode();
				if (text != lastSaved)
				{
					state.Positioned = true;
					state.Save(path);
					lastSaved = text;
				}
			}
		}
	}

	private static void MarkTab()
	{
		if (worldTabs == null)
		{
			return;
		}
		for (int i = 0; i < worldTabs.Children.Count; i++)
		{
			((ToggleButton)worldTabs.Children[i]).IsChecked = i == WorldOperations.Tab;
		}
	}

	// Draws the report as the board, or a page of the GCO map as its own
	// (PageBoard); false where it stays text.
	private static bool Board(CampaignCosts.CostView report, float inside)
	{
		if (boardPlace == null)
		{
			return false;
		}
		bool wanted = !boardFailed && report.Sheets != null;
		if (!wanted && report.World && !pageFailed)
		{
			return Page(report, inside);
		}
		if (wanted)
		{
			try
			{
				if (board == null)
				{
					if (boardSettings == null)
					{
						string file = BoardFile;
						boardSettings = CostBoardSettings.Parse((!File.Exists(file)) ? null : File.ReadAllText(file));
					}
					board = new CostBoard(window, boardSettings, SaveBoard, delegate(Exception error) { boardError = error; });
				}
				Place(board.Root);
				if (inside > 60f)
				{
					board.Root.HorizontalAlignment = HorizontalAlignment.Left;
					board.Root.Width = inside;
					board.Size(inside);
				}
				board.Show(report.Sheets, report.Lead, "Click a heading to open or close it, a column to sort. ? = a price or number is missing.", model.Compact);
			}
			catch (Exception error)
			{
				DropBoard(error);
				wanted = false;
			}
		}
		ToolUi.Show(boardPlace, wanted);
		return wanted;
	}

	private static bool Page(CampaignCosts.CostView report, float inside)
	{
		bool drawn = false;
		try
		{
			if (page == null)
			{
				page = new PageBoard(window, pageTurned, delegate { nextLayout = 0.0; });
			}
			Place(page.Root);
			if (inside > 60f)
			{
				page.Root.HorizontalAlignment = HorizontalAlignment.Left;
				page.Root.Width = inside;
			}
			page.Show(report, inside);
			drawn = true;
		}
		catch (Exception error)
		{
			page = null;
			pageFailed = true;
			renderedRevision = -1;
			Api.LogFailure("the campaign pages stopped being drawn as cards; the window shows their text", error);
		}
		ToolUi.Show(boardPlace, drawn);
		return drawn;
	}

	private static void Place(FrameworkElement content)
	{
		if (boardPlace.Children.Count == 1 && object.ReferenceEquals(boardPlace.Children[0], content))
		{
			return;
		}
		boardPlace.Children.Clear();
		boardPlace.Children.Add(content);
	}

	private static void DropBoard(Exception error)
	{
		boardError = null;
		boardFailed = true;
		board = null;
		renderedRevision = -1;
		Api.LogFailure("the cost board stopped; the window shows its text report", error);
	}

	private static string BoardFile => System.IO.Path.Combine(MnoWindow.Folder, "combat-window-board.txt");

	private static void SaveBoard()
	{
		try
		{
			Directory.CreateDirectory(MnoWindow.Folder);
			File.WriteAllText(BoardFile, boardSettings.Encode());
		}
		catch (Exception error)
		{
			Api.LogFailure("cost-board choices stay in memory", error);
		}
	}

	// The game's window has a scrolling area of its own around the contents. It
	// gives them endless height, and then the list inside never scrolls: only
	// the outer area would, while the wheel turned the inner one. Held to the
	// window's size, the headings stay in place and the list scrolls, on the
	// main screen and in a window moved to another monitor alike.
	private static void Bounded(Window target)
	{
		for (DependencyObject at = (scroll == null) ? null : VisualTreeHelper.GetParent(scroll); at != null && !object.ReferenceEquals(at, target); at = VisualTreeHelper.GetParent(at))
		{
			ScrollViewer outer = at as ScrollViewer;
			if (outer != null)
			{
				outer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
				outer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
			}
		}
	}

	// The click only records the request; the next Tick changes the window,
	// after the routed click has finished with the old layout.
	private static void OnMode(object sender, RoutedEventArgs e)
	{
		modePending = true;
		nextLayout = 0.0;
		e.Handled = true;
	}

	private static void SaveMode()
	{
		try
		{
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(modePath));
			File.WriteAllText(modePath, CostCompactRules.EncodeMode(compactChosen));
		}
		catch (Exception error)
		{
			Api.LogFailure("cost-panel choice stays in memory", error);
		}
	}

	private static void OnWheel(object sender, MouseWheelEventArgs e)
	{
		ScrollViewer area = (boardPlace == null || boardPlace.Visibility != Visibility.Visible || boardPlace.Children.Count == 0) ? scroll : (page != null && object.ReferenceEquals(boardPlace.Children[0], page.Root)) ? page.Scroll : (board != null) ? board.Scroll : scroll;
		if (page?.Inner != null && area == page.Scroll && page.Inner.IsMouseOver && page.Inner.ScrollableHeight > 0f)
		{
			area = page.Inner;
		}
		if (area != null)
		{
			ToolUi.Wheel(area, e);
		}
		e.Handled = true;
	}

	private static Rect Bounds(FrameworkElement element, FrameworkElement ancestor)
	{
		Rect result = new Rect(0f, 0f, element.ActualWidth, element.ActualHeight);
		result.Transform(element.TransformToAncestor(ancestor));
		return result;
	}

	private static bool BoundTo(ItemsControl items, object source, string name)
	{
		if (source != null && object.ReferenceEquals(items.ItemsSource, source))
		{
			return true;
		}
		Binding binding = BindingOperations.GetBinding(items, ItemsControl.ItemsSourceProperty);
		string text = ((!(binding == null) && !(binding.Path == null)) ? binding.Path.Path : null);
		return text == name || (text?.EndsWith("." + name, StringComparison.Ordinal) ?? false);
	}

	internal static CostBounds MenuBounds(FrameworkElement host)
	{
        if (WorldOperations.StrategicActive)
            return new CostBounds(52f, 38f, Math.Max(53f, host.ActualWidth - 8f), Math.Max(39f, host.ActualHeight - 38f));
		float num = 8f;
		float num2 = host.ActualHeight - 8f;
		FrameworkElement frameworkElement = host.FindName("CampaignTimelineRibbonScrollViewer") as FrameworkElement;
		if (frameworkElement == null)
		{
			frameworkElement = Walk(host).OfType<ScrollViewer>().FirstOrDefault((ScrollViewer s) => s.Name != null && s.Name.IndexOf("TimelineRibbon", StringComparison.OrdinalIgnoreCase) >= 0);
		}
		if (frameworkElement != null && frameworkElement.IsVisible && frameworkElement.ActualHeight > 0f)
		{
			num2 = Math.Min(num2, Bounds(frameworkElement, host).Top - 8f);
		}
		LinearCampaignMapViewModel linearCampaignMapViewModel = host.DataContext as LinearCampaignMapViewModel;
		if (linearCampaignMapViewModel != null)
		{
			foreach (ItemsControl item in Walk(host).OfType<ItemsControl>())
			{
				if (!BoundTo(item, linearCampaignMapViewModel.TaskForceManagerVisibleUnits, "TaskForceManagerVisibleUnits") && !BoundTo(item, linearCampaignMapViewModel.TaskForceManagerUnits, "TaskForceManagerUnits"))
				{
					continue;
				}
				FrameworkElement frameworkElement2 = item;
				DependencyObject parent = VisualTreeHelper.GetParent(item);
				while (parent != null && !object.ReferenceEquals(parent, host))
				{
					FrameworkElement frameworkElement3 = parent as FrameworkElement;
					if (frameworkElement3 != null && frameworkElement3.ActualHeight > 0f && frameworkElement3.ActualHeight < host.ActualHeight * 0.48f && frameworkElement3.ActualWidth > host.ActualWidth * 0.65f)
					{
						frameworkElement2 = frameworkElement3;
					}
					parent = VisualTreeHelper.GetParent(parent);
				}
				if (frameworkElement2.IsVisible && frameworkElement2.ActualHeight > 0f)
				{
					num = Math.Max(num, Bounds(frameworkElement2, host).Bottom + 8f);
				}
			}
		}
		if (!boundsLogged && num > 8f && frameworkElement != null && num2 - num > 100f)
		{
			boundsLogged = true;
			Api.Log("campaign cost window bounds measured between native bars: " + num + " to " + num2 + " of " + host.ActualHeight);
		}
		return new CostBounds(8f, num, Math.Max(9f, host.ActualWidth - 8f), Math.Max(num + 1f, num2));
	}

	private static void ApplyBounds(bool live, bool initial)
	{
		if (!(root.ActualWidth <= 0f) && !(root.ActualHeight <= 0f))
		{
			if (!initial)
			{
				state.X = window.X;
				state.Y = window.Y;
				state.Width = window.Width;
				state.Height = window.Height;
			}
			CostBounds area = ((!live) ? MenuBounds(root) : new CostBounds(8f, 8f, root.ActualWidth - 8f, root.ActualHeight - 8f));
			state.Fit(area, !live);
			window.MaxWidth = area.Width;
			window.MaxHeight = area.Height;
			window.Width = state.Width;
			window.Height = state.Height;
			window.X = state.X;
			window.Y = state.Y;
		}
	}

	internal static bool BeforeMapWheel(object __1)
	{
		if (!IsMouseOver)
		{
			return true;
		}
		((MouseWheelEventArgs)__1).Handled = true;
		return false;
	}

	internal static void BeforeCamera(object __instance, ref bool __state)
	{
		__state = IsMouseOver && (bool)cameraPressed.GetValue(__instance, null);
		if (__state)
		{
			cameraPressed.SetValue(__instance, false, null);
		}
	}

	internal static Exception AfterCamera(object __instance, bool __state, Exception __exception)
	{
		if (__state)
		{
			cameraPressed.SetValue(__instance, true, null);
		}
		return __exception;
	}

	internal static void Close()
	{
		if (NoesisTeardown.InProgress)
		{
			Forget();
		}
		else
		{
			if (closing || !shown)
			{
				return;
			}
			closing = true;
			try
			{
				if (window != null)
				{
					window.PreviewMouseWheel -= OnWheel;
				}
				if (modeButton != null)
				{
					modeButton.Click -= OnMode;
				}
				if (home != null)
				{
					home.Windows.Remove(model);
				}
				PopOutBridge.Remove(model);
				shown = false;
				window = null;
				scroll = null;
				summaryPanel = (detailPanel = null);
                worldTabs = null;
				modeButton = null;
				notesBlock = null;
				board = null;
				page = null;
				boardPlace = null;
				renderedRevision = -1;
			}
			finally
			{
				closing = false;
			}
		}
	}

	private static void Forget()
	{
		shown = false;
		window = null;
		scroll = null;
		home = null;
		root = null;
		summaryPanel = (detailPanel = null);
                worldTabs = null;
		modeButton = null;
		notesBlock = null;
		board = null;
		page = null;
		boardPlace = null;
		renderedRevision = -1;
	}
}
