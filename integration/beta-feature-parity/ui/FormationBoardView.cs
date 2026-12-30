using System;
using System.Collections.Generic;
using System.Linq;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UnityEngine;
using Color = Noesis.Color;
using GameWindow = SeapowerUI.Window;
using GUI = Noesis.GUI;
using Path = Noesis.Path;

namespace Sest.UiFixes
{
    // The controls of MNO's Formation Manager layout in one window: the tools,
    // the list of formation cards and single units, and the line below that
    // says what a drop will do. Controls are made once per unit and formation
    // and touched only where a shown value changed.
    internal sealed class FormationBoardView
    {
        const string Ns = " xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'";
        const string DragData = "sest-formation-board";
        const int NewPerRefresh = 24;
        const float CardWidth = 330, TileWidth = 150, SmallTileWidth = 116, FullTileWidth = 190, DragDistance = 5;

        const string HostXaml = "<Grid" + Ns + " Name='SestFormationBoardHost'><Grid Name='Board'>" +
            "<Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
            "<Border Name='Top' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,0,0,1' Padding='2'><WrapPanel Name='Tools'/></Border>" +
            "<ScrollViewer Name='Scroll' Grid.Row='1' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'>" +
            "<WrapPanel Name='List' Background='Transparent' AllowDrop='True' VerticalAlignment='Stretch'/></ScrollViewer>" +
            "<Border Name='Foot' Grid.Row='2' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,1,0,0' Padding='5,2' MinHeight='22'>" +
            "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
            "<TextBlock Name='Status' FontSize='11' TextWrapping='Wrap' VerticalAlignment='Center' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
            "<StackPanel Name='Question' Grid.Column='1' Orientation='Horizontal' Visibility='Collapsed'>" +
            "<Button Name='Yes' Content='Merge' FontSize='11' Height='20' Padding='8,0' Margin='6,0,0,0' Focusable='False'/>" +
            "<Button Name='No' Content='Cancel' FontSize='11' Height='20' Padding='8,0' Margin='4,0,0,0' Focusable='False'/></StackPanel></Grid></Border></Grid></Grid>";

        const string FilterXaml = "<ToggleButton" + Ns + " Width='26' Height='20' Margin='1' Padding='0' Focusable='False'>" +
            "<Path Name='Glyph' Width='14' Height='14' Stretch='Uniform' StrokeThickness='1.2' HorizontalAlignment='Center' VerticalAlignment='Center' Stroke='{DynamicResource Brush.Foreground.Highlight}'/></ToggleButton>";

        // The name search: a small box at the end of the tools, with a faint word in it while empty.
        const string FindXaml = "<Grid" + Ns + " Width='84' Height='20' Margin='8,1,1,1'><TextBox Name='Box' Padding='4,0' FontSize='11' VerticalContentAlignment='Center' MaxLength='30'/>" +
            "<TextBlock Name='Hint' Text='Find' FontSize='11' Margin='7,0,0,0' Opacity='0.5' VerticalAlignment='Center' IsHitTestVisible='False' Foreground='{DynamicResource Brush.Foreground.Normal}'/></Grid>";

        const string ToolXaml = "<Button" + Ns + " Height='20' Margin='1' Padding='6,0' FontSize='11' Focusable='False'/>";

        const string CardXaml = "<Border" + Ns + " Margin='2' BorderThickness='1' BorderBrush='{DynamicResource Brush.Border.Normal}' Background='{DynamicResource Brush.Window.BackgroundDark}' AllowDrop='True' VerticalAlignment='Top'>" +
            "<Grid><StackPanel><Grid Name='Head' Background='{DynamicResource Brush.Window.Header}'><Grid.ColumnDefinitions><ColumnDefinition Width='18'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
            "<Border Name='Open' Background='Transparent'><Path Name='Arrow' Data='M 0 0 L 8 0 L 4 5 Z' HorizontalAlignment='Center' VerticalAlignment='Center' Fill='{DynamicResource Brush.Foreground.Normal}' RenderTransformOrigin='0.5,0.5'/></Border>" +
            "<Path Name='Glyph' Grid.Column='1' Width='14' Height='14' Stretch='Uniform' StrokeThickness='1.2' Margin='1,0,5,0' VerticalAlignment='Center' Stroke='{DynamicResource Brush.Foreground.Highlight}'/>" +
            "<StackPanel Grid.Column='2' Margin='0,1'><TextBlock Name='Title' FontSize='12' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Highlight}'/>" +
            "<TextBlock Name='Summary' FontSize='10' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/></StackPanel>" +
            "<StackPanel Grid.Column='3' Margin='6,1,4,1' VerticalAlignment='Center'><TextBlock Name='Motion' FontSize='11' HorizontalAlignment='Right' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
            "<StackPanel Orientation='Horizontal' HorizontalAlignment='Right'><TextBlock Name='State' FontSize='10' VerticalAlignment='Center' Foreground='{DynamicResource Brush.Foreground.Emphasis}'/>" +
            "<Button Name='Control' Height='15' Padding='4,0' Margin='5,0,0,0' FontSize='10' Focusable='False' Visibility='Collapsed'/></StackPanel></StackPanel>" +
            "<Border Name='Wide' Grid.ColumnSpan='4' Width='5' HorizontalAlignment='Right' Background='Transparent' Cursor='SizeWE'><Rectangle Name='WideLine' Width='2' HorizontalAlignment='Right' IsHitTestVisible='False' Visibility='Collapsed' Fill='{DynamicResource Brush.Foreground.Normal}'/></Border></Grid>" +
            "<WrapPanel Name='Tiles' Margin='1'/></StackPanel>" +
            "<Rectangle Name='Line' Height='3' VerticalAlignment='Top' IsHitTestVisible='False' Visibility='Collapsed' Fill='{DynamicResource Brush.Background.DropOver}'/></Grid></Border>";

        const string TileXaml = "<Border" + Ns + " Margin='1' BorderThickness='1' BorderBrush='{DynamicResource Brush.Border.Normal}' Background='{DynamicResource Brush.Window.Background}' AllowDrop='True' VerticalAlignment='Top'>" +
            "<Grid><StackPanel Margin='3,1'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
            "<Path Name='Glyph' Width='12' Height='12' Stretch='Uniform' StrokeThickness='1.2' Margin='0,0,4,0' VerticalAlignment='Center' Stroke='{DynamicResource Brush.Foreground.Normal}'/>" +
            "<TextBlock Name='Title' Grid.Column='1' FontSize='11' TextTrimming='CharacterEllipsis' VerticalAlignment='Center' Foreground='{DynamicResource Brush.Foreground.Highlight}'/>" +
            "<StackPanel Grid.Column='2' Orientation='Horizontal' VerticalAlignment='Center'><TextBlock Name='Flag' FontSize='10' Margin='3,0,0,0' Foreground='{DynamicResource Brush.Foreground.Emphasis}'/>" +
            "<Path Name='Leader' Margin='4,0,0,0' Data='M 0 0 L 0 7 L 10 7 L 10 0 L 7.5 3 L 5 0 L 2.5 3 Z' VerticalAlignment='Center' Visibility='Collapsed' Fill='{DynamicResource Brush.Foreground.Highlight}'/></StackPanel></Grid>" +
            "<Grid Name='More'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
            "<TextBlock Name='Class' FontSize='10' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
            "<TextBlock Name='Motion' Grid.Column='1' FontSize='10' Margin='4,0,0,0' Foreground='{DynamicResource Brush.Foreground.Normal}'/></Grid>" +
            "<Grid Height='2' Margin='0,1,0,1'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='2'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>" +
            "<StackPanel Name='Extra' Visibility='Collapsed'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
            "<TextBlock Name='Order' FontSize='10' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
            "<TextBlock Name='Now' Grid.Column='1' FontSize='10' Margin='4,0,0,0' Foreground='{DynamicResource Brush.Foreground.Emphasis}'/></Grid>" +
            "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
            "<TextBlock Name='Stores' FontSize='10' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
            "<TextBlock Name='Away' Grid.Column='1' FontSize='10' Margin='4,0,0,0' Foreground='{DynamicResource Brush.Foreground.Normal}'/></Grid></StackPanel>" +
            "<Rectangle Name='Fuel' HorizontalAlignment='Left' Width='0'/><Rectangle Name='Hull' Grid.Column='2' HorizontalAlignment='Left' Width='0'/></Grid></StackPanel>" +
            // Edges to drag, seen only under the mouse: the right one for the width, the lower one for the lines.
            "<Border Name='Wide' Width='5' HorizontalAlignment='Right' Background='Transparent' Cursor='SizeWE'><Rectangle Name='WideLine' Width='2' HorizontalAlignment='Right' IsHitTestVisible='False' Visibility='Collapsed' Fill='{DynamicResource Brush.Foreground.Normal}'/></Border>" +
            "<Border Name='Tall' Height='4' Margin='0,0,5,0' VerticalAlignment='Bottom' Background='Transparent' Cursor='SizeNS'><Rectangle Name='TallLine' Height='2' VerticalAlignment='Bottom' IsHitTestVisible='False' Visibility='Collapsed' Fill='{DynamicResource Brush.Foreground.Normal}'/></Border>" +
            "<Rectangle Name='Line' Width='3' HorizontalAlignment='Left' IsHitTestVisible='False' Visibility='Collapsed' Fill='{DynamicResource Brush.Background.DropOver}'/></Grid></Border>";

        // Kept while a mission runs, whichever window shows them.
        static readonly HashSet<ObjectBase> selected = new HashSet<ObjectBase>();
        static readonly HashSet<UnitFormation> closed = new HashSet<UnitFormation>();
        static readonly BoardFollow<ObjectBase> follow = new BoardFollow<ObjectBase>();
        internal static void ClearSession() { selected.Clear(); closed.Clear(); follow.Clear(); }

        // One entry a drag can start on or drop on.
        abstract class Entry
        {
            internal Border Root;
            internal Shape Line;
            internal object Row;              // the game's list entry: UnitFormation or ObjectBase
            int edge = -1;
            internal bool Sideways;
            internal abstract IEnumerable<ObjectBase> Units { get; }

            // 0 none, 1 join, 2 before, 3 after.
            internal void Mark(FormationBoardView view, int mark)
            {
                if (edge == mark) return;
                edge = mark;
                Line.Visibility = mark >= 2 ? Visibility.Visible : Visibility.Collapsed;
                if (mark >= 2 && Sideways) Line.HorizontalAlignment = mark == 2 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                else if (mark >= 2) Line.VerticalAlignment = mark == 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom;
                Border(view, mark == 1);
            }
            protected abstract void Border(FormationBoardView view, bool join);
        }

        sealed class Tile : Entry
        {
            internal ObjectBase Unit;
            internal Path Glyph, Leader;
            internal TextBlock Title, Flag, Class, Motion, Order, Now, Stores, Away;
            internal Grid More;
            internal StackPanel Extra;
            internal Shape Fuel, Hull;
            internal float Width = -1, FuelShare = -2, HullShare = -2;
            internal int Knots = int.MinValue, Height = int.MinValue, FuelLevel = -1, HullLevel = -1;
            internal string Name, ClassName, Flags, OrderText, NowText, Left, StoresText, AwayText;
            internal float NextStores;
            internal bool Dry;
            internal int Lines = 2;
            internal bool Leads, Chosen, Threat, Join;
            internal BoardKind Kind;
            internal override IEnumerable<ObjectBase> Units { get { yield return Unit; } }
            protected override void Border(FormationBoardView view, bool join) { Join = join; Paint(view); }
            internal void Paint(FormationBoardView view)
            {
                Root.BorderBrush = Join ? view.drop : Threat ? view.bad : Chosen ? view.chosen : view.line;
                Root.Background = Chosen ? view.picked : view.unit;
            }
        }

        sealed class Card : Entry
        {
            internal UnitFormation Formation;
            internal List<ObjectBase> Members = new List<ObjectBase>();
            internal Path Glyph, Arrow;
            internal TextBlock Title, Summary, Motion, State;
            internal Button Control;
            internal Grid Head;
            internal WrapPanel Tiles;
            internal readonly List<UIElement> Shown = new List<UIElement>();
            internal string Name, Types, Moves, States, Mode;
            internal float Width = -1;
            internal bool? Open;
            internal bool Join, Chosen, OnMap, SummaryShown = true;
            internal BoardKind Kind;
            internal override IEnumerable<ObjectBase> Units { get { return Members; } }
            protected override void Border(FormationBoardView view, bool join) { Join = join; Paint(view); }
            internal void Paint(FormationBoardView view)
            {
                Root.BorderBrush = Join ? view.drop : Chosen || OnMap ? view.chosen : view.line;
                Root.Background = view.card; Head.Background = Chosen || OnMap ? view.picked : view.heading;
            }
        }

        sealed class Held
        {
            internal List<ObjectBase> Units;
            internal List<UnitFormation> Whole;
            internal object Row;
            internal string Name;
        }

        readonly GameWindow window;
        readonly MainGameViewModel main;
        readonly FormationManagerView frame;
        readonly Grid host;
        readonly UIElement stock;
        readonly ScrollViewer outer, scroll;
        readonly ScrollBarVisibility outerVertical, outerHorizontal;
        readonly WrapPanel tools, list;
        readonly TextBlock status;
        readonly StackPanel question;
        readonly Button yes;
        readonly Border body, top, foot;
        readonly Brush clear = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        Brush words, unit, picked, heading, card, bar; // the backgrounds at the chosen step
        int solid = 100;
        readonly Brush drop, chosen, line, back, dark, header, button, good, watch, bad, plain, emphasis;
        readonly Dictionary<ObjectBase, Tile> tiles = new Dictionary<ObjectBase, Tile>();
        readonly Dictionary<UnitFormation, Card> cards = new Dictionary<UnitFormation, Card>();
        readonly List<UIElement> shown = new List<UIElement>();
        readonly Dictionary<BoardKind, ToggleButton> filters = new Dictionary<BoardKind, ToggleButton>();
        readonly List<KeyValuePair<Button, Func<bool>>> actions = new List<KeyValuePair<Button, Func<bool>>>();
        readonly Dictionary<string, Geometry> glyphs = new Dictionary<string, Geometry>();
        Button size, fold, fade, sort;
        TextBox find;
        Entry pressed, marked;
        Point pressedAt;
        Held held;
        Action confirmed;
        string statusText;
        float noticeUntil, nextScroll;
        int budget;
        bool sorted; // Not the game's own order, or not all of it: rows are not moved by a drag.
        ObjectBase reveal; // Selected on the map, to be scrolled to.

        internal GameWindow Window { get { return window; } }
        internal bool Holds(GameWindow other, MainGameViewModel model) { return ReferenceEquals(window, other) && ReferenceEquals(main, model) && ReferenceEquals(window.Content, frame) && ReferenceEquals(frame.Content, host); }

        internal static FormationBoardView Attach(GameWindow window, MainGameViewModel main)
        {
            return window.Content is FormationManagerView frame ? new FormationBoardView(window, main, frame) : null;
        }

        FormationBoardView(GameWindow window, MainGameViewModel main, FormationManagerView frame)
        {
            this.window = window; this.main = main; this.frame = frame;
            // A layout left in this window by an ended mission still holds the
            // game's own contents as its first child.
            var inside = frame.Content as FrameworkElement;
            if (inside is Grid old && old.Name == "SestFormationBoardHost" && old.Children.Count > 0)
            {
                inside = old.Children[0] as FrameworkElement;
                old.Children.Clear();
            }
            stock = inside ?? throw new InvalidOperationException("the game's Formation Manager has no contents");
            host = Parse<Grid>(HostXaml);
            tools = Part<WrapPanel>(host, "Tools"); list = Part<WrapPanel>(host, "List"); scroll = Part<ScrollViewer>(host, "Scroll");
            status = Part<TextBlock>(host, "Status"); question = Part<StackPanel>(host, "Question"); yes = Part<Button>(host, "Yes");
            top = Part<Border>(host, "Top"); foot = Part<Border>(host, "Foot");
            drop = Theme("Brush.Background.DropOver", 0x27, 0x7d, 0xcd); chosen = Theme("Brush.Border.FocusAccent", 0xc0, 0x4a, 0x3c);
            line = Theme("Brush.Border.Normal", 0x3f, 0x41, 0x47); back = Theme("Brush.Window.Background", 0x2b, 0x2d, 0x31);
            button = Theme("Brush.Button.Background", 0x39, 0x3d, 0x40); plain = Theme("Brush.Foreground.Normal", 0x94, 0x9a, 0xa1);
            emphasis = Theme("Brush.Foreground.Emphasis", 0xd5, 0xa8, 0x76);
            dark = Theme("Brush.Window.BackgroundDark", 0x24, 0x26, 0x29); header = Theme("Brush.Window.Header", 0x1e, 0x1f, 0x22);
            words = plain; unit = back; picked = button; heading = header; card = bar = dark;
            good = Solid(0x63, 0xb9, 0x70); watch = Solid(0xd8, 0xa0, 0x3a); bad = Solid(0xd3, 0x5b, 0x55);
            for (DependencyObject up = VisualTreeHelper.GetParent(frame); up != null && !ReferenceEquals(up, window); up = VisualTreeHelper.GetParent(up))
                if (up is ScrollViewer found) { outer = found; break; }
            // The one background the game draws behind the contents of a window.
            body = outer == null ? null : VisualTreeHelper.GetParent(outer) as Border;

            frame.Content = null;
            stock.Visibility = Visibility.Collapsed;
            host.Children.Insert(0, stock);
            frame.Content = host;
            if (outer != null)
            {
                // The tools stay in place and only the list scrolls.
                outerVertical = outer.VerticalScrollBarVisibility; outerHorizontal = outer.HorizontalScrollBarVisibility;
                outer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                outer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            }
            MakeTools();
            yes.Click += (s, e) => { var order = confirmed; Ask(null, null); if (order != null) FormationBoard.Ask(order); e.Handled = true; };
            Part<Button>(host, "No").Click += (s, e) => { Ask(null, null); e.Handled = true; };
            scroll.PreviewMouseWheel += (s, e) =>
            {
                scroll.ScrollToVerticalOffset(Math.Max(0, Math.Min(scroll.VerticalOffset - e.Delta / 3f, scroll.ScrollableHeight)));
                e.Handled = true; // At either end too, so that the camera does not zoom.
            };
            list.MouseLeftButtonDown += (s, e) => { if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return; FormationBoard.Ask(() => { selected.Clear(); if (follow.Current != null) selected.Add(follow.Current); }); };
            list.DragOver += (s, e) => Over(Near(e), e);
            list.Drop += (s, e) => Dropped(Near(e), e);
            list.DragLeave += (s, e) => Unmark();
        }

        internal void Detach()
        {
            held = null; pressed = null;
            Typing(false);
            if (solid != 100) body.SetResourceReference(Noesis.Border.BackgroundProperty, "Brush.Window.Background");
            if (outer != null) { outer.VerticalScrollBarVisibility = outerVertical; outer.HorizontalScrollBarVisibility = outerHorizontal; }
            if (!ReferenceEquals(frame.Content, host)) return;
            frame.Content = null;
            host.Children.Remove(stock);
            stock.Visibility = Visibility.Visible;
            frame.Content = stock;
        }

        static T Parse<T>(string xaml) where T : class
        {
            return GUI.ParseXaml(xaml) as T ?? throw new InvalidOperationException("Formation layout controls could not be made");
        }
        static T Part<T>(FrameworkElement root, string name) where T : class
        {
            return root.FindName(name) as T ?? throw new MissingMemberException("Formation layout control " + name);
        }
        // How much shows through is on the backgrounds only, never on the text.
        // Two of them lie behind every text: the window's own and one more.
        void Background(int percent)
        {
            if (body == null || solid == percent) return;
            solid = percent;
            if (percent == 100) body.SetResourceReference(Noesis.Border.BackgroundProperty, "Brush.Window.Background");
            else body.Background = Faded(back, percent, 0x2b, 0x2d, 0x31);
            unit = Faded(back, percent, 0x2b, 0x2d, 0x31); picked = Faded(button, Math.Max(percent, 70), 0x39, 0x3d, 0x40);
            heading = Faded(header, percent, 0x1e, 0x1f, 0x22); bar = Faded(dark, percent, 0x24, 0x26, 0x29);
            card = percent == 100 ? dark : clear;
            top.Background = foot.Background = bar;
            // Grey text is lost over land when the map shows through: the lighter
            // colour of the names is used for all of it.
            const string text = "Brush.Foreground.Normal";
            if (host.Resources == null) host.Resources = new ResourceDictionary();
            if (host.Resources.Contains(text)) host.Resources.Remove(text);
            words = percent <= 50 ? Theme("Brush.Foreground.Highlight", 0xd7, 0xd7, 0xd7) : plain;
            if (percent <= 50) host.Resources.Add(text, words);
            statusText = null; // written again in the new colour
            foreach (var shown in cards.Values) shown.Paint(this);
            foreach (var shown in tiles.Values) shown.Paint(this);
        }

        static Brush Faded(Brush full, int percent, byte r, byte g, byte b)
        {
            if (percent == 100) return full;
            var color = full is SolidColorBrush one ? one.Color : Color.FromRgb(r, g, b);
            return new SolidColorBrush(Color.FromArgb((byte)(color.A * percent / 100), color.R, color.G, color.B));
        }

        static Brush Solid(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }
        Brush Theme(string key, byte r, byte g, byte b) { return window.TryFindResource(key) as Brush ?? Solid(r, g, b); }

        Geometry Glyph(string name)
        {
            if (!glyphs.TryGetValue(name, out var shape)) glyphs[name] = shape = window.TryFindResource("NTDS.Allied." + name) as Geometry;
            return shape;
        }

        Geometry Glyph(BoardKind kind, ObjectBase unit)
        {
            if (unit is LandUnit land && land.LandUnitParams != null)
            {
                var shape = Glyph(land.LandUnitParams._landUnitSubType.ToString());
                if (shape != null) return shape;
            }
            return Glyph(kind == BoardKind.Aircraft ? "Air" : kind == BoardKind.Helicopters ? "Helicopter" : kind == BoardKind.Submarines ? "Submarine" :
                kind == BoardKind.Ground ? "MobileUnit" : kind == BoardKind.Bases ? "Airbase" : "Surface");
        }

        // ---- Tools -------------------------------------------------------

        void MakeTools()
        {
            Filter(BoardKind.Ships, "Ships", "Surface"); Filter(BoardKind.Submarines, "Submarines", "Submarine");
            Filter(BoardKind.Aircraft, "Aircraft", "Air"); Filter(BoardKind.Helicopters, "Helicopters", "Helicopter");
            Filter(BoardKind.Ground, "Ground units", "MobileUnit"); Filter(BoardKind.Bases, "Bases", "Airbase");
            size = Tool("Compact", "Tiles with the name only, with class, speed and height, or with order, fuel and weapons too. The lower edge of a tile can be dragged for the same", null, () =>
            {
                FormationBoard.Settings.ToggleSize(); FormationBoard.SaveSettings();
            });
            fold = Tool("Fold all", "Show only the headings of the formations, or their units too", null, () =>
            {
                bool any = cards.Keys.Any(f => !closed.Contains(f));
                closed.Clear();
                if (any) closed.UnionWith(cards.Keys);
            });
            size.Margin = new Thickness(8, 1, 1, 1);
            sort = Tool("Sort: list", "The order of the list: your own (drag to change it), by name, by type, the lowest fuel first, or those under attack first", null, () =>
            {
                FormationBoard.Settings.NextSort(); FormationBoard.SaveSettings();
            });
            if (body != null)
            {
                fade = Tool("Solid", "How much of the map shows through this window. Click: more, right click: less", null, () =>
                {
                    FormationBoard.Settings.Fade(); FormationBoard.SaveSettings();
                });
                fade.MouseRightButtonDown += (s, e) => { FormationBoard.Ask(() => { FormationBoard.Settings.Fade(back: true); FormationBoard.SaveSettings(); }); e.Handled = true; };
            }
            Tool("Form up", "Bring the selected units together in one new formation", () => selected.Count > 1 && Blocked(Chosen()) == null, () => FormUp(Hold(Chosen(), null)))
                .Margin = new Thickness(8, 1, 1, 1);
            Tool("Detach", "Take the selected units out of their formations", () => selected.Any(u => u.Formation != null), () => Leave(Chosen()));
            Tool("Rejoin", "Send the selected units back to their places in the formation", () => selected.Any(u => u.Formation != null && !u.IsFormationLeader), () =>
            {
                foreach (var unit in Chosen()) if (unit.Formation != null && !unit.IsFormationLeader) unit.Formation.ReturnToFormation(unit);
            });
            Tool("Lead", "Make the selected unit the leader of its formation", () => selected.Count == 1 && selected.First().Formation != null && !selected.First().IsFormationLeader, () =>
            {
                var unit = Chosen().FirstOrDefault();
                if (unit?.Formation != null && !unit.IsFormationLeader) unit.Formation.SwapLeader(unit);
            });
            Weapons("Free", "Weapons free for the selected units", ObjectBase.WeaponStatus.Free).Margin = new Thickness(8, 1, 1, 1);
            Weapons("Tight", "Weapons tight for the selected units", ObjectBase.WeaponStatus.Tight);
            Weapons("Hold", "The selected units cease fire and hold their weapons", ObjectBase.WeaponStatus.Hold);
            Tool("EMCON", "Silence the selected units' sensors, or lift the silence when all of them are silent", () => selected.Count > 0, () =>
            {
                var units = Chosen(); bool quiet = !units.All(BoardUnit.Emcon);
                foreach (var unit in units) unit.setEMCON(quiet);
            });
            MakeFind();
        }

        // While the box has the keyboard the game's own keys are off, as with
        // the game's text boxes. Esc empties it, Enter gives the keyboard back.
        void MakeFind()
        {
            var frame = Parse<Grid>(FindXaml);
            find = Part<TextBox>(frame, "Box"); var hint = Part<TextBlock>(frame, "Hint");
            frame.ToolTip = "Show only units and formations with this in their name or class. Esc: all again";
            find.TextChanged += (s, e) => { hint.Visibility = string.IsNullOrEmpty(find.Text) ? Visibility.Visible : Visibility.Collapsed; FormationBoard.Ask(() => { }); };
            find.GotKeyboardFocus += (s, e) => Typing(true);
            find.LostKeyboardFocus += (s, e) => Typing(false);
            find.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Escape && e.Key != Key.Return) return;
                e.Handled = true;
                if (e.Key == Key.Escape) find.Text = "";
                find.Keyboard?.ClearFocus();
            };
            tools.Children.Add(frame);
        }

        void Typing(bool on)
        {
            if (!Singleton<InputHandler>.InstanceExists()) return;
            var input = Singleton<InputHandler>.Instance;
            if (on) { input.typingActive = true; input.typingElement = find; }
            else if (ReferenceEquals(input.typingElement, find)) { input.typingActive = false; input.typingElement = null; }
        }

        Button Weapons(string label, string tip, ObjectBase.WeaponStatus wanted)
        {
            return Tool(label, tip, () => selected.Count > 0, () =>
            {
                foreach (var unit in Chosen())
                {
                    if (wanted == ObjectBase.WeaponStatus.Hold) unit.CeaseFire(report: false);
                    unit.SetWeaponStatus(wanted);
                }
            });
        }

        void Filter(BoardKind kind, string name, string glyph)
        {
            var filter = Parse<ToggleButton>(FilterXaml);
            var shape = Glyph(glyph);
            if (shape != null) Part<Path>(filter, "Glyph").Data = shape; else filter.Content = name.Substring(0, 2);
            filter.ToolTip = name + ": show or hide. Right click: only these, again: all";
            filter.IsChecked = FormationBoard.Settings.Shows(kind);
            filter.Click += (s, e) => { FormationBoard.Ask(() => { FormationBoard.Settings.Toggle(kind); FormationBoard.SaveSettings(); }); e.Handled = true; };
            filter.MouseRightButtonDown += (s, e) => { FormationBoard.Ask(() => { FormationBoard.Settings.Only(kind); FormationBoard.SaveSettings(); }); e.Handled = true; };
            filters[kind] = filter; tools.Children.Add(filter);
        }

        Button Tool(string label, string tip, Func<bool> can, Action act)
        {
            var tool = Parse<Button>(ToolXaml);
            tool.Content = label; tool.ToolTip = tip;
            tool.Click += (s, e) => { FormationBoard.Ask(act); e.Handled = true; };
            if (can != null) { tool.IsEnabled = false; actions.Add(new KeyValuePair<Button, Func<bool>>(tool, can)); }
            tools.Children.Add(tool);
            return tool;
        }

        // The selection in the order of the list, without units that are gone.
        List<ObjectBase> Chosen() { return Ordered(selected); }

        List<ObjectBase> Ordered(ICollection<ObjectBase> units)
        {
            var found = new List<ObjectBase>();
            foreach (object row in main.FormationManager.AllUnits)
            {
                if (row is UnitFormation formation) { foreach (var unit in Members(formation)) if (units.Contains(unit)) found.Add(unit); }
                else if (row is ObjectBase single && units.Contains(single) && BoardUnit.StandsAlone(single)) found.Add(single);
            }
            return found;
        }

        // ---- Refresh -----------------------------------------------------

        static List<ObjectBase> Members(UnitFormation formation)
        {
            var members = new List<ObjectBase>();
            if (formation._isDisbanded) return members;
            foreach (var station in formation.Stations) if (station != null && BoardUnit.Alive(station.UnitObject)) members.Add(station.UnitObject);
            return members;
        }

        // False when more controls remain to be made.
        internal bool Refresh()
        {
            budget = NewPerRefresh;
            Follow();
            var settings = FormationBoard.Settings;
            float available = scroll.ViewportWidth > 0 ? scroll.ViewportWidth : scroll.ActualWidth;
            if (!(available > 0)) return false; // Laid out on the next frame.
            float cardWidth = FormationBoardRules.Sized(available, CardWidth, settings.CardWidth) - 4;
            float wanted = settings.Lines == 1 ? SmallTileWidth : settings.Lines == 3 ? FullTileWidth : TileWidth;
            float inCard = FormationBoardRules.Sized(cardWidth - 4, wanted, settings.TileWidth) - 2, alone = FormationBoardRules.Sized(available, wanted, settings.TileWidth) - 2;

            string typed = (find.Text ?? "").Trim(); bool finding = typed.Length > 0;
            var keys = new List<BoardRow>();
            var rows = new List<UIElement>(); var inside = new List<KeyValuePair<Card, List<UIElement>>>();
            var units = new HashSet<ObjectBase>(); var formations = new HashSet<UnitFormation>();
            foreach (object row in main.FormationManager.AllUnits)
            {
                if (row is UnitFormation formation)
                {
                    var members = Members(formation);
                    if (members.Count == 0) continue;
                    var leader = formation.LeaderStation?.UnitObject;
                    if (!BoardUnit.Alive(leader)) leader = members[0];
                    formations.Add(formation); units.UnionWith(members);
                    var kind = BoardUnit.Kind(leader);
                    if (!settings.Shows(kind)) continue;
                    // A formation found by its own name shows all its units, otherwise those found.
                    bool whole = !finding || FormationBoardRules.Matches(typed, Name(formation, leader));
                    if (!whole && !members.Any(u => FormationBoardRules.Matches(typed, BoardUnit.Name(u), u.ClassName))) continue;
                    var card = CardFor(formation);
                    if (card == null) continue;
                    card.Members = members;
                    bool open = finding || !closed.Contains(formation);
                    Show(card, leader, kind, cardWidth, open);
                    var content = new List<UIElement>();
                    if (open)
                        foreach (var station in formation.Stations)
                        {
                            if (station == null || !BoardUnit.Alive(station.UnitObject)) continue;
                            if (!whole && !FormationBoardRules.Matches(typed, BoardUnit.Name(station.UnitObject), station.UnitObject.ClassName)) continue;
                            var tile = TileFor(station.UnitObject);
                            if (tile == null) continue;
                            tile.Row = null;
                            Show(tile, inCard, ReferenceEquals(station.UnitObject, leader), BoardUnit.Apart(station) && !ReferenceEquals(station.UnitObject, leader));
                            content.Add(tile.Root);
                        }
                    inside.Add(new KeyValuePair<Card, List<UIElement>>(card, content));
                    rows.Add(card.Root);
                    keys.Add(new BoardRow { Name = Name(formation, leader), Kind = (int)kind, Type = leader.ClassName, Fuel = members.Select(BoardUnit.Fuel).Where(f => f >= 0).DefaultIfEmpty(-1).Min(), Threat = members.Any(BoardUnit.Threatened) });
                }
                else if (row is ObjectBase single && BoardUnit.StandsAlone(single))
                {
                    units.Add(single);
                    if (!settings.Shows(BoardUnit.Kind(single))) continue;
                    if (finding && !FormationBoardRules.Matches(typed, BoardUnit.Name(single), single.ClassName)) continue;
                    var tile = TileFor(single);
                    if (tile == null) continue;
                    tile.Row = single;
                    Show(tile, alone, false, false);
                    rows.Add(tile.Root);
                    keys.Add(new BoardRow { Name = BoardUnit.Name(single), Kind = (int)tile.Kind, Type = single.ClassName, Fuel = BoardUnit.Fuel(single), Threat = BoardUnit.Threatened(single) });
                }
            }
            if (settings.Sort != BoardSort.List)
            {
                // A stable sort: equal rows keep the game's order.
                var order = Enumerable.Range(0, rows.Count).ToList();
                order.Sort((a, b) => { int by = FormationBoardRules.Compare(keys[a], keys[b], settings.Sort); return by != 0 ? by : a.CompareTo(b); });
                rows = order.Select(i => rows[i]).ToList();
            }
            sorted = settings.Sort != BoardSort.List || finding;
            selected.IntersectWith(units); closed.IntersectWith(formations);
            foreach (var gone in cards.Keys.Where(f => !formations.Contains(f)).ToList()) { Take(cards[gone].Tiles, cards[gone].Shown, new List<UIElement>()); cards.Remove(gone); }
            // Out of the old places first: a unit that changed formation cannot
            // stand in two panels.
            Take(list, shown, rows);
            foreach (var pair in inside) Take(pair.Key.Tiles, pair.Key.Shown, pair.Value);
            foreach (var card in cards.Values) if (!inside.Any(p => ReferenceEquals(p.Key, card))) Take(card.Tiles, card.Shown, new List<UIElement>());
            Put(list, shown, rows);
            foreach (var pair in inside) Put(pair.Key.Tiles, pair.Key.Shown, pair.Value);
            foreach (var gone in tiles.Keys.Where(u => !units.Contains(u)).ToList()) tiles.Remove(gone);

            Reveal();
            ShowTools(settings);
            if (held == null && confirmed == null && Time.unscaledTime >= noticeUntil) Say(Idle(units.Count));
            return budget > 0;
        }

        // The unit selected on the map becomes the one picked here.
        void Follow()
        {
            if (held != null) return;
            var unit = BoardUnit.OnMap(main);
            if (!follow.Seen(unit, Listed(unit))) return;
            selected.Clear(); selected.Add(unit);
            reveal = unit;
        }

        bool Listed(ObjectBase unit)
        {
            if (!BoardUnit.Alive(unit)) return false;
            return unit.Formation != null ? main.FormationManager.AllUnits.Contains(unit.Formation)
                : main.FormationManager.AllUnits.Contains(unit) && BoardUnit.StandsAlone(unit);
        }

        // Its tile, or the heading of a folded formation. A new control has no
        // place before the next layout pass: tried again on the next refresh.
        void Reveal()
        {
            if (reveal == null) return;
            FrameworkElement at = null;
            if (reveal.Formation != null && cards.TryGetValue(reveal.Formation, out var card) && (closed.Contains(reveal.Formation) || !tiles.ContainsKey(reveal)))
            { if (shown.Contains(card.Root)) at = card.Head; }
            else if (tiles.TryGetValue(reveal, out var tile)) at = tile.Root;
            if (at == null) { if (budget > 0) reveal = null; return; } // Hidden by a filter, or gone.
            if (!(at.ActualHeight > 0) || !at.IsDescendantOf(list)) return;
            at.BringIntoView();
            reveal = null;
        }

        // Selects a unit in the game, as a click on its map symbol does.
        void Select(ObjectBase unit)
        {
            if (!BoardUnit.Alive(unit)) return;
            follow.Asked(unit);
            main.SelectUnitCommand.Execute(unit);
        }

        static void Take(WrapPanel panel, List<UIElement> now, List<UIElement> wanted)
        {
            if (now.Count == 0) return;
            var keep = new HashSet<UIElement>(wanted);
            for (int i = now.Count - 1; i >= 0; i--)
                if (!keep.Contains(now[i])) { panel.Children.RemoveAt(i); now.RemoveAt(i); }
        }

        static void Put(WrapPanel panel, List<UIElement> now, List<UIElement> wanted)
        {
            for (int i = 0; i < wanted.Count; i++)
            {
                if (i < now.Count && ReferenceEquals(now[i], wanted[i])) continue;
                int at = now.IndexOf(wanted[i]);
                if (at >= 0) { panel.Children.RemoveAt(at); now.RemoveAt(at); }
                panel.Children.Insert(i, wanted[i]); now.Insert(i, wanted[i]);
            }
        }

        string Idle(int units)
        {
            if (units == 0) return "No units to show";
            if (selected.Count > 0) return selected.Count + (selected.Count == 1 ? " unit" : " units") + " selected. Drag onto a formation to join it, or onto empty space to leave";
            return "Drag a formation or unit onto another to bring them together. Ctrl: select more";
        }

        void Say(string text, bool strong = false)
        {
            if (statusText == text) return;
            statusText = text; status.Text = text; status.Foreground = strong ? emphasis : words;
        }

        void Notice(string text) { Say(text, true); noticeUntil = Time.unscaledTime + 4; }

        void Ask(string text, Action order)
        {
            confirmed = order; noticeUntil = 0;
            question.Visibility = order != null ? Visibility.Visible : Visibility.Collapsed;
            if (order != null) Say(text, true);
        }

        void ShowTools(BoardSettings settings)
        {
            foreach (var pair in filters)
                if (pair.Value.IsChecked != settings.Shows(pair.Key)) pair.Value.IsChecked = settings.Shows(pair.Key);
            Label(size, settings.Lines == 2 ? "Compact" : settings.Lines == 1 ? "Full" : "Detail");
            if (fade != null)
            {
                Label(fade, settings.Background == 100 ? "Solid" : "Solid " + settings.Background + " %");
                fade.IsEnabled = !FormationBoard.Popped;
                Background(FormationBoard.Popped ? 100 : settings.Background);
            }
            Label(sort, "Sort: " + (settings.Sort == BoardSort.Threat ? "attacked" : settings.Sort.ToString().ToLowerInvariant()));
            Label(fold, cards.Count > 0 && cards.Keys.All(closed.Contains) ? "Unfold all" : "Fold all");
            foreach (var pair in actions) { bool can = pair.Value(); if (pair.Key.IsEnabled != can) pair.Key.IsEnabled = can; }
        }

        static void Label(Button target, string text) { if (!Equals(target.Content, text)) target.Content = text; }

        // ---- Tiles -------------------------------------------------------

        Tile TileFor(ObjectBase unit)
        {
            if (tiles.TryGetValue(unit, out var tile)) return tile;
            if (budget <= 0) return null;
            budget--;
            var root = Parse<Border>(TileXaml);
            tile = new Tile
            {
                Unit = unit, Root = root, Sideways = true, Line = Part<Rectangle>(root, "Line"), Glyph = Part<Path>(root, "Glyph"), Leader = Part<Path>(root, "Leader"),
                Title = Part<TextBlock>(root, "Title"), Flag = Part<TextBlock>(root, "Flag"), Class = Part<TextBlock>(root, "Class"), Motion = Part<TextBlock>(root, "Motion"),
                More = Part<Grid>(root, "More"), Extra = Part<StackPanel>(root, "Extra"), Order = Part<TextBlock>(root, "Order"), Now = Part<TextBlock>(root, "Now"), Stores = Part<TextBlock>(root, "Stores"), Away = Part<TextBlock>(root, "Away"), Fuel = Part<Rectangle>(root, "Fuel"), Hull = Part<Rectangle>(root, "Hull"), Kind = BoardUnit.Kind(unit)
            };
            var shape = Glyph(tile.Kind, unit);
            if (shape != null) tile.Glyph.Data = shape;
            Wire(tile, root, () => Select(tile.Unit), () => main.OpenContextMenuCommand.Execute(tile.Unit));
            Edge(root, "Wide", false, () => tile.Width + 2, (from, by) =>
            {
                FormationBoard.Settings.SetTileWidth(from + by);
                Notice("Unit tiles " + FormationBoard.Settings.TileWidth + " wide. Double-click the edge: as many as fit");
            }, () => FormationBoard.Settings.SetTileWidth(0));
            Edge(root, "Tall", true, () => FormationBoard.Settings.Lines, (from, by) =>
            {
                FormationBoard.Settings.SetLines(FormationBoardRules.Lines((int)from, by));
                int lines = FormationBoard.Settings.Lines;
                Notice(lines == 1 ? "Tiles with the name only" : lines == 2 ? "Tiles with class, speed and height" : "Tiles with order, fuel and weapons too");
            }, () => FormationBoard.Settings.SetLines(2));
            // The full reading is written when the mouse comes over the tile.
            root.MouseEnter += (s, e) => { if (held == null) root.ToolTip = Reading(tile.Unit); };
            tiles[unit] = tile; tile.Paint(this);
            return tile;
        }

        void Show(Tile tile, float width, bool leads, bool apart)
        {
            var unit = tile.Unit; int lines = FormationBoard.Settings.Lines; bool small = lines == 1;
            if (tile.Width != width) { tile.Width = width; tile.Root.Width = width; tile.FuelShare = tile.HullShare = -2; }
            if (tile.Lines != lines)
            {
                tile.Lines = lines; tile.More.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
                tile.Extra.Visibility = lines == 3 ? Visibility.Visible : Visibility.Collapsed;
            }
            string name = BoardUnit.Name(unit);
            if (tile.Name != name) { tile.Name = name; tile.Title.Text = name; }
            if (tile.Leads != leads) { tile.Leads = leads; tile.Leader.Visibility = leads ? Visibility.Visible : Visibility.Collapsed; }
            bool threat = BoardUnit.Threatened(unit), picked = selected.Contains(unit);
            if (Time.unscaledTime >= tile.NextStores)
            {
                // Counted now and then: a count changes with a shot, not with a frame.
                tile.NextStores = Time.unscaledTime + 2;
                var left = BoardUnit.Stores(unit);
                tile.Left = FormationBoardRules.Stores(left); tile.Dry = left.Count > 0 && tile.Left == "";
            }
            string flags = threat ? "!" : tile.Dry ? "empty" : apart ? "apart" : "";
            if (tile.Flags != flags) { tile.Flags = flags; tile.Flag.Text = flags; }
            if (tile.Threat != threat || tile.Chosen != picked) { tile.Threat = threat; tile.Chosen = picked; tile.Paint(this); }
            if (!small)
            {
                string type = unit.ClassName ?? "";
                if (tile.ClassName != type) { tile.ClassName = type; tile.Class.Text = type; }
                int knots = tile.Kind == BoardKind.Bases ? 0 : Whole(unit._velocityInKnots, 1), height = Whole(unit.getHeightInFeet(), tile.Kind == BoardKind.Submarines ? 10 : 100);
                if (tile.Knots != knots || tile.Height != height)
                {
                    tile.Knots = knots; tile.Height = height;
                    tile.Motion.Text = tile.Kind == BoardKind.Bases ? "" :
                        FormationBoardRules.Joined(FormationBoardRules.Height(height, tile.Kind), FormationBoardRules.Speed(knots));
                }
            }
            float fuel = Step(BoardUnit.Fuel(unit)), hull = Step(BoardUnit.Integrity(unit));
            if (lines == 3)
            {
                string order = BoardUnit.OrderText(unit);
                if (tile.OrderText != order) { tile.OrderText = order; tile.Order.Text = order; }
                string now = FormationBoardRules.Joined(fuel < 0 ? "" : "Fuel " + FormationBoardRules.Percent(fuel), hull < 0 || hull >= 1 ? "" : "Hull " + FormationBoardRules.Percent(hull),
                    tile.Kind == BoardKind.Bases ? "" : Weapons(unit), BoardUnit.Emcon(unit) ? "EMCON" : "");
                if (tile.NowText != now) { tile.NowText = now; tile.Now.Text = now; }
                string stores = tile.Dry ? "No weapons left" : tile.Left ?? "";
                if (tile.StoresText != stores) { tile.StoresText = stores; tile.Stores.Text = stores; }
                string away = BoardUnit.Away(follow.Current, unit);
                if (tile.AwayText != away) { tile.AwayText = away; tile.Away.Text = away; }
            }
            float bar = Math.Max(0, (width - 10) / 2);
            if (tile.FuelShare != fuel) { tile.FuelShare = fuel; Bar(tile.Fuel, fuel, bar, ref tile.FuelLevel, plain); }
            // An undamaged unit shows no second bar.
            if (tile.HullShare != hull) { tile.HullShare = hull; Bar(tile.Hull, hull >= 1 ? -1 : hull, bar, ref tile.HullLevel, good); }
        }

        void Bar(Shape bar, float share, float full, ref int level, Brush normal)
        {
            bar.Width = share < 0 ? 0 : Math.Max(1, share * full);
            int now = FormationBoardRules.Level(share);
            if (level == now) return;
            level = now; bar.Fill = now == 0 ? normal : now == 1 ? watch : bad;
        }

        static string Weapons(ObjectBase unit)
        {
            return unit._weaponStatus == ObjectBase.WeaponStatus.Free ? "Free" : unit._weaponStatus == ObjectBase.WeaponStatus.Hold ? "Hold" : "Tight";
        }

        static float Step(float share) { return share < 0 ? -1 : (float)Math.Round(share * 50) / 50; }
        static int Whole(float value, int step) { return float.IsNaN(value) || float.IsInfinity(value) ? 0 : (int)Math.Round(value / step) * step; }

        static string Reading(ObjectBase unit)
        {
            if (unit == null) return "";
            var kind = BoardUnit.Kind(unit);
            var lines = new List<string> { FormationBoardRules.Joined(BoardUnit.Name(unit), unit.ClassName), BoardUnit.OrderText(unit) };
            if (kind != BoardKind.Bases)
                lines.Add(FormationBoardRules.Joined(FormationBoardRules.Speed(unit._velocityInKnots) + " of " + FormationBoardRules.Speed(unit.MaxForwardSpeedInKnots),
                    FormationBoardRules.Course(BoardUnit.Heading(unit)), FormationBoardRules.Height(unit.getHeightInFeet(), kind)));
            float fuel = BoardUnit.Fuel(unit), hull = BoardUnit.Integrity(unit);
            lines.Add(FormationBoardRules.Joined(fuel < 0 ? "" : "Fuel " + FormationBoardRules.Percent(fuel), hull < 0 ? "" : "Integrity " + FormationBoardRules.Percent(hull)));
            lines.Add(FormationBoardRules.Joined("Weapons " + Weapons(unit).ToLowerInvariant(), BoardUnit.Emcon(unit) ? "EMCON" : "",
                BoardUnit.Threatened(unit) ? "Under attack" : ""));
            var left = BoardUnit.Stores(unit); string stores = FormationBoardRules.Stores(left);
            lines.Add(left.Count == 0 ? "" : stores == "" ? "No weapons left" : "Weapons left: " + stores);
            string away = BoardUnit.Away(follow.Current, unit);
            if (away != "") lines.Add("From " + BoardUnit.Name(follow.Current) + ": " + away);
            return string.Join("\n", lines.Where(l => !string.IsNullOrEmpty(l)));
        }

        // ---- Cards -------------------------------------------------------

        Card CardFor(UnitFormation formation)
        {
            if (cards.TryGetValue(formation, out var card)) return card;
            if (budget <= 0) return null;
            budget--;
            var root = Parse<Border>(CardXaml);
            card = new Card
            {
                Formation = formation, Row = formation, Root = root, Line = Part<Rectangle>(root, "Line"), Glyph = Part<Path>(root, "Glyph"), Arrow = Part<Path>(root, "Arrow"),
                Title = Part<TextBlock>(root, "Title"), Summary = Part<TextBlock>(root, "Summary"), Motion = Part<TextBlock>(root, "Motion"),
                State = Part<TextBlock>(root, "State"), Control = Part<Button>(root, "Control"), Tiles = Part<WrapPanel>(root, "Tiles"), Head = Part<Grid>(root, "Head")
            };
            Edge(root, "Wide", false, () => card.Width + 4, (from, by) =>
            {
                FormationBoard.Settings.SetCardWidth(from + by);
                Notice("Formations " + FormationBoard.Settings.CardWidth + " wide. Double-click the edge: as many as fit");
            }, () => FormationBoard.Settings.SetCardWidth(0));
            Wire(card, Part<Grid>(root, "Head"), () => Select(formation.LeaderStation?.UnitObject),
                () => { if (!formation._isDisbanded) main.OpenContextMenuCommand.Execute(formation); });
            Part<Border>(root, "Open").MouseLeftButtonDown += (s, e) => { FormationBoard.Ask(() => { if (!closed.Remove(formation)) closed.Add(formation); }); e.Handled = true; };
            card.Control.ToolTip = "How the aircraft of this formation act: on their own, following the leader's orders, or all together. Click for the next";
            card.Control.Click += (s, e) =>
            {
                FormationBoard.Ask(() => formation.SelectedControlMode = (UnitFormation.ControlMode)(((int)formation.SelectedControlMode + 1) % 3));
                e.Handled = true;
            };
            cards[formation] = card; card.Paint(this);
            return card;
        }

        void Show(Card card, ObjectBase leader, BoardKind kind, float width, bool open)
        {
            var formation = card.Formation; var members = card.Members;
            if (card.Width != width) { card.Width = width; card.Root.Width = width; }
            if (card.Kind != kind) { card.Kind = kind; var shape = Glyph(kind, leader); if (shape != null) card.Glyph.Data = shape; }
            if (card.Open != open) { card.Open = open; card.Arrow.RenderTransform = new RotateTransform(open ? 0 : -90); }
            string name = Name(formation, leader) + "  (" + members.Count + ")";
            if (card.Name != name) { card.Name = name; card.Title.Text = name; }
            string types = FormationBoardRules.Summary(members.Select(u => u._obp?._typeAbbr));
            if (card.Types != types) { card.Types = types; card.Summary.Text = types; }
            float fuel = -1;
            foreach (var unit in members) { float one = BoardUnit.Fuel(unit); if (one >= 0 && (fuel < 0 || one < fuel)) fuel = one; }
            string moves = kind == BoardKind.Bases ? "" : FormationBoardRules.Joined(FormationBoardRules.Course(BoardUnit.Heading(leader)), FormationBoardRules.Speed(leader._velocityInKnots),
                FormationBoardRules.Height(leader.getHeightInFeet(), kind));
            if (card.Moves != moves) { card.Moves = moves; card.Motion.Text = moves; }
            string weapons = FormationBoardRules.Shared(members.Select(Weapons));
            int quiet = members.Count(BoardUnit.Emcon);
            string states = FormationBoardRules.Joined(fuel < 0 ? "" : "Fuel " + FormationBoardRules.Percent(Step(fuel)), weapons,
                quiet == 0 ? "" : quiet == members.Count ? "EMCON" : "Part EMCON");
            if (card.States != states) { card.States = states; card.State.Text = states; }
            string mode = leader.IsAirUnit ? formation.SelectedControlMode == UnitFormation.ControlMode.Local ? "Local" :
                formation.SelectedControlMode == UnitFormation.ControlMode.FollowLeader ? "Follow leader" : "Synchronized" : "";
            if (card.Mode != mode)
            {
                card.Mode = mode; card.Control.Visibility = mode == "" ? Visibility.Collapsed : Visibility.Visible;
                card.Control.Content = mode;
            }
            bool picked = members.All(selected.Contains);
            bool onMap = follow.Current != null && members.Contains(follow.Current);
            if (card.Chosen != picked || card.OnMap != onMap) { card.Chosen = picked; card.OnMap = onMap; card.Paint(this); }
        }

        // An unnamed formation is known by its leader.
        static string Name(UnitFormation formation, ObjectBase leader)
        {
            string name = formation.Name;
            if (string.IsNullOrEmpty(name) || name == Singleton<LanguageResourceHandler>.Instance.getText("ContextMenu", "UnnamedFormation"))
                return leader == null ? "Formation" : BoardUnit.Name(leader) + " group";
            return name;
        }

        // ---- Mouse -------------------------------------------------------

        // An edge to drag. It takes the mouse before the tile or heading under
        // it does, so a drag here never moves a unit. tall: up and down.
        void Edge(FrameworkElement root, string name, bool tall, Func<float> now, Action<float, float> moved, Action usual)
        {
            var edge = Part<Border>(root, name); var line = Part<Rectangle>(root, name + "Line");
            float from = 0; Point start = new Point(0, 0);
            edge.MouseEnter += (s, e) => { if (held == null) line.Visibility = Visibility.Visible; };
            edge.MouseLeave += (s, e) => { if (!edge.IsMouseCaptured) line.Visibility = Visibility.Collapsed; };
            edge.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true; pressed = null;
                if (e.ClickCount == 2) { FormationBoard.Ask(() => { usual(); FormationBoard.SaveSettings(); noticeUntil = 0; }); return; }
                from = now(); start = e.GetPosition(host);
                edge.CaptureMouse();
            };
            edge.MouseMove += (s, e) =>
            {
                if (!edge.IsMouseCaptured) return;
                e.Handled = true;
                if (e.LeftButton != MouseButtonState.Pressed) { edge.ReleaseMouseCapture(); return; }
                var at = e.GetPosition(host); float by = tall ? at.Y - start.Y : at.X - start.X, began = from;
                FormationBoard.Ask(() => moved(began, by));
            };
            edge.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (!edge.IsMouseCaptured) return;
                edge.ReleaseMouseCapture();
                if (!edge.IsMouseOver) line.Visibility = Visibility.Collapsed;
                FormationBoard.Ask(FormationBoard.SaveSettings);
            };
        }

        void Wire(Entry entry, FrameworkElement grip, Action go, Action menu)
        {
            grip.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (e.ClickCount == 2) { pressed = null; FormationBoard.Ask(go); return; }
                pressed = entry; pressedAt = e.GetPosition(host);
                grip.CaptureMouse();
            };
            grip.MouseMove += (s, e) =>
            {
                if (!ReferenceEquals(pressed, entry) || held != null) return;
                if (e.LeftButton != MouseButtonState.Pressed) { pressed = null; return; }
                var at = e.GetPosition(host); float x = at.X - pressedAt.X, y = at.Y - pressedAt.Y;
                if (x * x + y * y < DragDistance * DragDistance) return;
                pressed = null; e.Handled = true;
                if (grip.IsMouseCaptured) grip.ReleaseMouseCapture();
                Begin(entry, grip);
            };
            grip.MouseLeftButtonUp += (s, e) =>
            {
                if (grip.IsMouseCaptured) grip.ReleaseMouseCapture();
                if (!ReferenceEquals(pressed, entry)) return;
                pressed = null; e.Handled = true;
                bool more = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                FormationBoard.Ask(() => { Pick(entry, more); if (!more) go(); });
            };
            grip.MouseRightButtonDown += (s, e) => e.Handled = true;
            grip.MouseRightButtonUp += (s, e) => { FormationBoard.Ask(menu); e.Handled = true; };
            entry.Root.DragOver += (s, e) => Over(entry, e);
            entry.Root.Drop += (s, e) => Dropped(entry, e);
        }

        static void Pick(Entry entry, bool more)
        {
            var units = entry.Units.ToList();
            bool off = more && units.All(selected.Contains);
            if (!more) selected.Clear();
            if (off) selected.ExceptWith(units); else selected.UnionWith(units);
        }

        void Begin(Entry entry, FrameworkElement grip)
        {
            // Dragging something selected takes the whole selection along.
            var units = entry.Units.ToList();
            if (!units.All(selected.Contains)) { selected.Clear(); selected.UnionWith(units); }
            held = Hold(Chosen(), null);
            if (held.Units.Count == 0) { held = null; return; }
            Ask(null, null);
            DragDrop.DoDragDrop(grip, DragData, DragDropEffects.Move, (source, data, target, point, effects) => { held = null; Unmark(); noticeUntil = 0; });
        }

        void Unmark() { marked?.Mark(this, 0); marked = null; }

        void Over(Entry entry, DragEventArgs e)
        {
            if (held == null) return;
            e.Handled = true;
            var plan = Plan(entry, e, out var zone);
            if (!ReferenceEquals(marked, entry)) Unmark();
            marked = entry;
            bool can = plan.Action != BoardAction.None;
            entry?.Mark(this, !can ? 0 : plan.Action != BoardAction.Reorder ? 1 : zone == BoardZone.Before ? 2 : 3);
            e.Effects = can ? DragDropEffects.Move : DragDropEffects.None;
            Say(plan.Text, can);
            // Near the top or bottom edge the list moves on.
            if (Time.unscaledTime < nextScroll) return;
            nextScroll = Time.unscaledTime + 0.03f;
            float y = e.GetPosition(scroll).Y;
            if (y < 20) scroll.ScrollToVerticalOffset(Math.Max(0, scroll.VerticalOffset - 10));
            else if (y > scroll.ActualHeight - 20) scroll.ScrollToVerticalOffset(Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset + 10));
        }

        // The narrow gaps between two entries are not empty space: a drop there
        // must not take a unit out of its formation by accident.
        Entry Near(DragEventArgs e)
        {
            foreach (var entry in cards.Values.Cast<Entry>().Concat(tiles.Values.Where(t => t.Row != null)))
            {
                if (!shown.Contains(entry.Root)) continue;
                var at = e.GetPosition(entry.Root);
                if (at.X >= -5 && at.Y >= -5 && at.X <= entry.Root.ActualWidth + 5 && at.Y <= entry.Root.ActualHeight + 5) return entry;
            }
            return null;
        }

        // A tile inside a formation stands for that formation.
        static object Target(Entry entry) { return entry == null ? null : entry is Tile tile ? tile.Unit.Formation ?? (object)tile.Unit : entry.Row; }

        BoardPlan Plan(Entry entry, DragEventArgs e, out BoardZone zone)
        {
            zone = BoardZone.Middle;
            object target = Target(entry);
            if (target == null) return FormationBoardRules.OnEmpty(Facts(held, null));
            // Only an entry of the list itself has edges, not a unit inside a card.
            if (!sorted && held.Row != null && ReferenceEquals(entry.Row, target))
            {
                var at = e.GetPosition(entry.Root);
                zone = entry.Sideways ? FormationBoardRules.Zone(at.X, entry.Root.ActualWidth, true) : FormationBoardRules.Zone(at.Y, entry.Root.ActualHeight, true);
            }
            return FormationBoardRules.OnTarget(Facts(held, target), zone);
        }

        void Dropped(Entry entry, DragEventArgs e)
        {
            if (held == null) return;
            e.Handled = true;
            var load = held; var plan = Plan(entry, e, out var zone); object target = Target(entry);
            Unmark();
            if (plan.Action == BoardAction.None) { e.Effects = DragDropEffects.None; return; }
            e.Effects = DragDropEffects.Move;
            Action order = () => Carry(plan, load, target, zone);
            if (plan.Confirm) FormationBoard.Ask(() => Ask(plan.Text + "?", order)); else FormationBoard.Ask(order);
        }

        // ---- Orders ------------------------------------------------------

        Held Hold(List<ObjectBase> units, UnitFormation except)
        {
            var load = new Held { Units = units, Whole = new List<UnitFormation>() };
            var set = new HashSet<ObjectBase>(units);
            foreach (var formation in units.Select(u => u.Formation).Where(f => f != null && !ReferenceEquals(f, except)).Distinct())
                if (Members(formation).All(set.Contains)) load.Whole.Add(formation);
            if (load.Whole.Count == 1 && units.All(u => ReferenceEquals(u.Formation, load.Whole[0]))) load.Row = load.Whole[0];
            else if (units.Count == 1 && units[0].Formation == null) load.Row = units[0];
            load.Name = load.Row is UnitFormation one ? Name(one, one.LeaderStation?.UnitObject) : units.Count == 1 ? BoardUnit.Name(units[0]) : units.Count + " units";
            return load;
        }

        static BoardDrag Facts(Held load, object target)
        {
            var joined = target as UnitFormation; var single = target as ObjectBase;
            var anchor = joined?.LeaderStation?.UnitObject ?? single;
            return new BoardDrag
            {
                Units = load.Units.Count, InFormations = load.Units.Count(u => u.Formation != null),
                WholeFormations = load.Whole.Count(f => !ReferenceEquals(f, joined) && f.Stations.Count > 1),
                OneFormation = load.Row is UnitFormation, OneRow = load.Row != null,
                OntoSelf = target != null && (ReferenceEquals(target, load.Row) || single != null && load.Units.Contains(single)),
                TargetFormation = joined != null, AlreadyThere = joined == null ? 0 : load.Units.Count(u => ReferenceEquals(u.Formation, joined)),
                Blocked = Blocked(anchor == null ? load.Units : new[] { anchor }.Concat(load.Units.Where(u => !ReferenceEquals(u, anchor))).ToList()),
                Name = load.Name, Target = joined != null ? Name(joined, joined.LeaderStation?.UnitObject) : single != null ? BoardUnit.Name(single) : null
            };
        }

        // Why these units cannot be one formation, by the game's own rule.
        static string Blocked(List<ObjectBase> units)
        {
            if (units.Count == 0) return "Nothing to bring together";
            foreach (var unit in units)
            {
                if (!unit.AcceptsOrdersFromPlayer) return BoardUnit.Name(unit) + " does not take your orders";
                if (!ReferenceEquals(unit, units[0]) && !UnitFormation.CheckFormationJoin(units[0], unit))
                    return BoardUnit.Name(unit) + " cannot join " + BoardUnit.Name(units[0]) + " in a formation";
            }
            return null;
        }

        // The state is read again here: a question may have stood for a while.
        void Carry(BoardPlan plan, Held load, object target, BoardZone zone)
        {
            var joined = target as UnitFormation; var single = target as ObjectBase;
            if (plan.Action == BoardAction.Reorder)
            {
                main.FormationManager.ReorderFormationManagerRowCommand.Execute(new FormationManagerRowReorderRequest(load.Row, target, zone == BoardZone.After));
                return;
            }
            var units = Ordered(load.Units);
            if (units.Count == 0 || joined != null && joined._isDisbanded || single != null && !BoardUnit.StandsAlone(single)) { Notice("Not done: the units changed in the meantime"); return; }
            switch (plan.Action)
            {
                case BoardAction.Detach: Leave(units); return;
                case BoardAction.TargetJoins:
                    if (load.Row is UnitFormation formation && !formation._isDisbanded && Blocked(new List<ObjectBase> { units[0], single }) == null) formation.AddUnit(single);
                    return;
                case BoardAction.Join:
                    units.RemoveAll(u => ReferenceEquals(u.Formation, joined));
                    if (units.Count > 0) Bring(joined, Hold(units, joined));
                    return;
                case BoardAction.FormUp:
                    if (single != null) units.Insert(0, single);
                    FormUp(Hold(units, null));
                    return;
            }
        }

        static void Leave(IEnumerable<ObjectBase> units) { foreach (var unit in units) unit.Formation?.DetachUnit(unit); }

        // The game disbands a formation when its leader joins another. That is
        // right for one that moves whole, and its leader must then go first;
        // from any other the held units are detached, so that the rest stays.
        static List<ObjectBase> Loosen(Held load, ObjectBase first)
        {
            foreach (var unit in load.Units) if (unit.Formation != null && !load.Whole.Contains(unit.Formation)) unit.Formation.DetachUnit(unit);
            return load.Units.OrderBy(u => ReferenceEquals(u, first) ? 0 : u.IsFormationLeader ? 1 : 2).ToList();
        }

        static void Bring(UnitFormation formation, Held load)
        {
            if (formation?.LeaderStation?.UnitObject == null) return;
            if (Blocked(new[] { formation.LeaderStation.UnitObject }.Concat(load.Units).ToList()) != null) return;
            foreach (var unit in Loosen(load, null)) formation.AddUnit(unit);
        }

        // One new formation of these units, made as the game makes one when a
        // unit is dropped on another. The first is its leader.
        static void FormUp(Held load)
        {
            if (load.Units.Count < 2 || Blocked(load.Units) != null) return;
            var leader = load.Units[0];
            var units = Loosen(load, leader);
            var formation = new UnitFormation(new UnitFormationParameters(leader is Aircraft) { _name = string.Empty, _leaderObject = leader });
            foreach (var unit in units) if (!ReferenceEquals(unit, leader)) formation.AddUnit(unit);
        }
    }
}
