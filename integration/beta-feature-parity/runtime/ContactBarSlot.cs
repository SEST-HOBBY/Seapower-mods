using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;

namespace Sest.RuntimeFixes;

// Contact Log 1.0.1 puts its Contacts button beside Standing Orders on the
// unit panel: same parent and grid cell as the game's DoctrineWindow toggle,
// moved left by its own width with a TranslateTransform ("layout is
// untouched"). Up to 0.9.3-261204b Standing Orders sat in column 7 with a star
// column to its left, so the moved button landed in empty space. From
// 0.9.3-261216 Contact Log finds Standing Orders in row 0 column 0 of its
// parent, and the moved button covers what is beside it (the owner, 16 Dec:
// "contacts and standing orders seems overlaid").
//
// Where the old free space is still there this changes nothing. Otherwise the
// Contacts button gets a real place in the layout: a new Auto column just
// left of Standing Orders in a Grid, or the slot just before it in a
// StackPanel, WrapPanel or DockPanel, with no shift. The button stays a direct
// child of the same panel, so Contact Log's own lookup (Tag
// "ContactLogButton") and its click handling are unchanged. [Runtime]
// ContactsBarSlot=0 keeps Contact Log's own placement.
internal static class ContactBarSlot
{
	private sealed class Slot
	{
		internal ColumnDefinition Column;
	}

	internal static bool Enabled = true;

	private const string HarmonyId = "io.github.sest-hobby.contacts-bar-slot";

	private const int FailuresAllowed = 3;

	private static FieldInfo templateField;

	private static int failures;

	private static readonly HashSet<string> reported = new HashSet<string>();

	private static readonly ConditionalWeakTable<Grid, Slot> slots = new ConditionalWeakTable<Grid, Slot>();

	internal static void Bind(Assembly contactLog)
	{
		Type bar = Api.Type(contactLog, "ContactLog.NoesisBar");
		templateField = bar.GetField("_tpl", BindingFlags.Instance | BindingFlags.NonPublic);
		if (templateField == null || templateField.FieldType != typeof(object))
		{
			throw new MissingFieldException(bar.FullName, "_tpl");
		}
		Api.Hooks(Api.Method(bar, "ApplyShift", typeof(void), typeof(object), typeof(float)), typeof(ContactBarSlot), "BeforeApplyShift", null, HarmonyId);
		Api.Postfix(Api.Method(bar, "Add", typeof(void), typeof(object), typeof(object), typeof(object), typeof(double)), typeof(ContactBarSlot), "AfterAdd", HarmonyId);
	}

	// Contact Log calls ApplyShift when it makes the button (before the button
	// joins the panel) and on every later step. False skips its shift.
	internal static bool BeforeApplyShift(object __instance, object __0)
	{
		if (!Enabled || failures >= FailuresAllowed)
		{
			return true;
		}
		try
		{
			FrameworkElement button = __0 as FrameworkElement;
			FrameworkElement template = templateField.GetValue(__instance) as FrameworkElement;
			Panel panel = (template == null) ? null : (VisualTreeHelper.GetParent(template) as Panel);
			if (button == null || !Handles(panel, template))
			{
				return true;
			}
			if (VisualTreeHelper.GetParent(button) == panel)
			{
				Place(panel, template, button);
			}
			Unshift(button);
			return false;
		}
		catch (Exception error)
		{
			Fail(error);
			return true;
		}
	}

	// Add(template, parent, children, width): the button has just joined the
	// panel's children.
	internal static void AfterAdd(object __0, object __1)
	{
		if (!Enabled || failures >= FailuresAllowed)
		{
			return;
		}
		try
		{
			FrameworkElement template = __0 as FrameworkElement;
			Panel panel = __1 as Panel;
			if (!Handles(panel, template))
			{
				return;
			}
			FrameworkElement button = Ours(panel);
			if (button != null)
			{
				Place(panel, template, button);
				Unshift(button);
			}
		}
		catch (Exception error)
		{
			Fail(error);
		}
	}

	// True when SEST places the button: the panel lays its children out in a
	// row and Standing Orders has no free star column to its left.
	private static bool Handles(Panel panel, FrameworkElement template)
	{
		if (panel == null || template == null || panel.IsItemsHost)
		{
			return false;
		}
		if (panel is Grid grid)
		{
			ColumnDefinitionCollection columns = grid.ColumnDefinitions;
			int column = Grid.GetColumn(template);
			bool leftIsStar = column > 0 && column - 1 < columns.Count && columns[column - 1].Width.IsStar && !IsOurs(grid, columns[column - 1]);
			// Flexible width alone does not mean the Flight Orders slot is free.
			if (!KeepsShift(leftIsStar)) return true;
			int row = Grid.GetRow(template);
			var children = grid.Children;
			for (int i = 0; i < children.Count; i++)
			{
				UIElement child = children[i];
				if (child == template || child.Visibility == Visibility.Collapsed) continue;
				if (child is FrameworkElement e && (e.Name == "ContactLogButton" || e.Tag as string == "ContactLogButton")) continue;
				if (Covers(Grid.GetRow(child), Grid.GetRowSpan(child), row) &&
					Covers(Grid.GetColumn(child), Grid.GetColumnSpan(child), column - 1)) return true;
			}
			return false;
		}
		return panel is StackPanel || panel is WrapPanel || panel is DockPanel;
	}

	// True when a grid child starting at start and spanning span cells covers index.
	internal static bool Covers(int start, int span, int index) => index >= start && index - start < Math.Max(1, span);

	// Contact Log's own shift works where a star column to the left of
	// Standing Orders leaves room (the unit panel up to 0.9.3-261204b).
	internal static bool KeepsShift(bool leftIsStar)
	{
		return leftIsStar;
	}

	private static void Place(Panel panel, FrameworkElement template, FrameworkElement button)
	{
		if (panel is Grid grid)
		{
			PlaceInGrid(grid, template, button);
			return;
		}
		UIElementCollection children = panel.Children;
		int at = children.IndexOf(template);
		int now = children.IndexOf(button);
		if (at < 0 || now < 0 || now == at - 1)
		{
			return;
		}
		string over = Describe(Neighbour(children, now));
		children.Remove(button);
		children.Insert(children.IndexOf(template), button);
		if (panel is DockPanel)
		{
			DockPanel.SetDock(button, DockPanel.GetDock(template));
		}
		Report(panel.GetType().Name, "Standing Orders is child " + at + " of " + (children.Count - 1) + " in the unit panel's " + panel.GetType().Name + "; Contact Log added Contacts at the end and shifted it over " + over + ". Contacts now takes the slot just before Standing Orders");
	}

	private static void PlaceInGrid(Grid grid, FrameworkElement template, FrameworkElement button)
	{
		ColumnDefinitionCollection columns = grid.ColumnDefinitions;
		if (slots.TryGetValue(grid, out var slot))
		{
			int ours = columns.IndexOf(slot.Column);
			if (ours >= 0 && Grid.GetColumn(button) == ours && Grid.GetColumn(template) == ours + 1 && Grid.GetRow(button) == Grid.GetRow(template))
			{
				return;
			}
			if (ours >= 0)
			{
				// The game moved Standing Orders: take the old column out first.
				columns.RemoveAt(ours);
				foreach (UIElement child in Children(grid))
				{
					if (child != button)
					{
						Bump(Grid.GetColumn(child), Grid.GetColumnSpan(child), ours, -1, out var column, out var span);
						Grid.SetColumn(child, column);
						Grid.SetColumnSpan(child, span);
					}
				}
			}
			slots.Remove(grid);
		}
		string layout = Layout(grid);
		if (columns.Count == 0)
		{
			// The one implicit column, made explicit so a second one can join it.
			columns.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
		}
		int at = Math.Min(Grid.GetColumn(template), columns.Count - 1);
		string over = Describe(At(grid, Grid.GetRow(template), at - 1, button));
		ColumnDefinition added = new ColumnDefinition { Width = GridLength.Auto };
		columns.Insert(at, added);
		foreach (UIElement child in Children(grid))
		{
			if (child != button)
			{
				Bump(Grid.GetColumn(child), Grid.GetColumnSpan(child), at, 1, out var column, out var span);
				Grid.SetColumn(child, column);
				Grid.SetColumnSpan(child, span);
			}
		}
		Grid.SetColumn(button, at);
		Grid.SetColumnSpan(button, 1);
		Grid.SetRow(button, Grid.GetRow(template));
		Grid.SetRowSpan(button, Grid.GetRowSpan(template));
		slots.Add(grid, new Slot { Column = added });
		Report("Grid" + at + "/" + layout, "Standing Orders is in column " + at + " of the unit panel's Grid (" + layout + ") with no free column to its left, so Contact Log's shift put Contacts over " + over + ". Contacts now has its own column just left of Standing Orders");
	}

	// A child's column and span after a column is inserted (by +1) or removed
	// (by -1) at index 'at'. Columns at or right of it move; a span that crosses
	// it grows or shrinks.
	internal static void Bump(int column, int span, int at, int by, out int newColumn, out int newSpan)
	{
		newColumn = column;
		newSpan = Math.Max(1, span);
		if (column >= at && (by > 0 || column > at))
		{
			newColumn = Math.Max(0, column + by);
		}
		else if (column < at && column + newSpan > at)
		{
			newSpan = Math.Max(1, newSpan + by);
		}
	}

	private static bool IsOurs(Grid grid, ColumnDefinition column)
	{
		return slots.TryGetValue(grid, out var slot) && slot.Column == column;
	}

	private static void Unshift(FrameworkElement button)
	{
		if (button.RenderTransform is TranslateTransform translate && translate.X == 0f && translate.Y == 0f)
		{
			return;
		}
		button.RenderTransform = new TranslateTransform();
	}

	private static FrameworkElement Ours(Panel panel)
	{
		foreach (UIElement child in Children(panel))
		{
			if (child is FrameworkElement element && (element.Name == "ContactLogButton" || element.Tag as string == "ContactLogButton"))
			{
				return element;
			}
		}
		return null;
	}

	private static List<UIElement> Children(Panel panel)
	{
		UIElementCollection children = panel.Children;
		List<UIElement> list = new List<UIElement>(children.Count);
		for (int i = 0; i < children.Count; i++)
		{
			list.Add(children[i]);
		}
		return list;
	}

	private static UIElement Neighbour(UIElementCollection children, int index)
	{
		return (index > 0) ? children[index - 1] : null;
	}

	private static UIElement At(Grid grid, int row, int column, UIElement except)
	{
		if (column < 0)
		{
			return null;
		}
		foreach (UIElement child in Children(grid))
		{
			if (child != except && Grid.GetRow(child) == row && Grid.GetColumn(child) <= column && Grid.GetColumn(child) + Math.Max(1, Grid.GetColumnSpan(child)) > column)
			{
				return child;
			}
		}
		return null;
	}

	private static string Layout(Grid grid)
	{
		ColumnDefinitionCollection columns = grid.ColumnDefinitions;
		if (columns.Count == 0)
		{
			return "one column, " + grid.Children.Count + " children";
		}
		List<string> parts = new List<string>(columns.Count);
		for (int i = 0; i < columns.Count; i++)
		{
			GridLength width = columns[i].Width;
			parts.Add(width.IsStar ? "*" : (width.IsAuto ? "Auto" : width.Value.ToString("0")));
		}
		return string.Join(" ", parts) + ", " + grid.Children.Count + " children";
	}

	private static string Describe(UIElement element)
	{
		if (element == null)
		{
			return "the panel's edge";
		}
		string name = (element as FrameworkElement)?.Name;
		return string.IsNullOrEmpty(name) ? ("a " + element.GetType().Name) : ("'" + name + "'");
	}

	// One line per layout seen, so the log says what the game build's unit
	// panel looks like without repeating it at every unit selected.
	private static void Report(string key, string message)
	{
		if (reported.Count < 8 && reported.Add(key))
		{
			Api.Log("Contacts bar button: " + message);
		}
	}

	private static void Fail(Exception error)
	{
		failures++;
		Api.LogFailure((failures >= FailuresAllowed) ? "Contacts bar button placement switched off after repeated errors; Contact Log's own placement retained" : "Contacts bar button placement failed once; Contact Log's own placement used", error);
	}
}
