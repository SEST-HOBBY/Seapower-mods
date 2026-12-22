using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Noesis;
using SeaPower;
using Environment = System.Environment;

namespace Sest.UiFixes
{
    // Ground-unit and base filters in Group Manager 0.2.23's filter row.
    //
    // The author's row has four toggles (ships, submarines, aircraft,
    // helicopters) over a four-bit mask. SquadRow.ApplyWindowState runs for
    // every top row on each tick and always shows a row whose unit is a
    // SeaPower.LandUnit, so land units and bases could not be filtered. MNO adds
    // two toggles to the same row, in the author's own button template, and
    // hides a land row through the author's own override (SquadRow._filtered):
    // every restore the author runs (a row replaced, Detach, the Stock UI) puts
    // the row back without MNO keeping a second record of it.
    internal static class FormationLandFilter
    {
        const BindingFlags All = ContactsFix.All;
        internal const string GroundName = "SestFormationGround", BasesName = "SestFormationBases";
        const string Help = "\nLMB: toggle. RMB: only this; repeat: all others.";
        // A 26 x 26 outline in the weight of the author's glyphs: a hangar and its door.
        const string BaseGlyph = "M 2 23 L 24 23 M 4 23 L 4 13 L 22 13 L 22 23 M 2 13 L 13 5 L 24 13 M 10 23 L 10 17 L 16 17 L 16 23";

        sealed class Kind { internal int Value; }
        static readonly FormationLandFilterState state = new FormationLandFilterState();
        static readonly object[] collapsed = { Visibility.Collapsed };
        static ConditionalWeakTable<object, Kind> kinds = new ConditionalWeakTable<object, Kind>();
        static FieldInfo rowFiltered, rowItem, barTools, toolsPanel, toolsButtons, toolsUpdating, toolsState;
        static MethodInfo rowUnit, rowMember, overrideSet, getMask, setMask, setFilters, glyph;
        // MNO 1.2.2's one switch for every land row (SEST Runtime Fixes,
        // MapPreferences): the Layers entry "Group Manager - Ground units" and
        // Ctrl+Shift+G. It stays, and the two buttons and it follow each other.
        static MethodInfo layerGet, layerSet;
        static bool? lastLayer;
        static bool fresh;
        static ConstructorInfo overrideCtor;
        static object groundGlyph;
        static WeakReference owner;
        static bool active, loaded, reported, updating;
        static string preferencePath;

        internal static bool Active { get { return active; } }

        // Called last by FormationUiMode.Install, once Group Manager's image has
        // been checked against the reviewed list. A failure here leaves the
        // Stock UI / Enhanced UI control and the author's four filters as they are.
        internal static void Install(Type controller, Type bar, Type tools)
        {
            var harmony = new Harmony("io.github.sest-hobby.formation-land-filter");
            try
            {
                var targets = Bind(controller, bar, tools);
                var switches = ContactsFix.Find("Sest.RuntimeFixes.MapPreferences");
                layerGet = switches.GetProperty("GroundRows", All)?.GetGetMethod(true);
                layerSet = switches.GetMethod("SetGroundRows", All, null, new[] { typeof(bool) }, null);
                if (layerGet == null || layerGet.ReturnType != typeof(bool?) || layerSet == null)
                    throw new MissingMemberException("SEST Runtime Fixes ground rows switch");
                preferencePath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "formation-land-filter-v1.txt");
                harmony.Patch(targets[0], prefix: new HarmonyMethod(typeof(FormationLandFilter), nameof(BeforeRowFilter)));
                harmony.Patch(targets[1], postfix: new HarmonyMethod(typeof(FormationLandFilter), nameof(AfterAuthorOnly)));
                active = true;
                ContactsFix.Log("Formation Manager ground-unit and base filters installed beside Group Manager's four.");
            }
            catch (Exception error)
            {
                active = false;
                harmony.UnpatchSelf();
                ContactsFix.Log("Formation Manager ground-unit and base filters inactive; Group Manager's own filters retained: " + error.Message);
            }
        }

        // Every member read or called in Group Manager, checked by name and type.
        // Returns SquadRow.ApplyWindowState(bool, int) and SquadBarTools.OnRightFilter.
        internal static MethodInfo[] Bind(Type controller, Type bar, Type tools)
        {
            var assembly = controller.Assembly;
            var row = assembly.GetType("SeaPowerSquadPanel.SquadRow", true);
            var over = assembly.GetType("SeaPowerSquadPanel.PropertyOverride", true);
            var layout = assembly.GetType("SeaPowerSquadPanel.SquadCardLayout", true);
            var glyphs = assembly.GetType("SeaPowerSquadPanel.SquadGlyph", true);
            rowFiltered = row.GetField("_filtered", All);
            rowItem = row.GetField("_item", All);
            rowUnit = row.GetProperty("Unit", All)?.GetGetMethod(true);
            rowMember = row.GetProperty("IsMember", All)?.GetGetMethod(true);
            overrideCtor = over.GetConstructor(All, null, new[] { typeof(DependencyObject), typeof(DependencyProperty) }, null);
            overrideSet = over.GetMethod("Set", All, null, new[] { typeof(object) }, null);
            barTools = bar.GetField("_tools", All);
            toolsPanel = tools.GetField("_tools", All);
            toolsButtons = tools.GetField("_buttons", All);
            toolsUpdating = tools.GetField("_updatingFilters", All);
            toolsState = tools.GetField("_state", All);
            var mask = tools.GetProperty("FilterMask", All);
            getMask = mask?.GetGetMethod(true);
            setMask = mask?.GetSetMethod(true);
            setFilters = toolsState?.FieldType.GetMethod("SetFilters", All, null, new[] { typeof(int) }, null);
            glyph = layout.GetMethod("Glyph", All, null, new[] { glyphs }, null);
            var apply = row.GetMethod("ApplyWindowState", All, null, new[] { typeof(bool), typeof(int) }, null);
            var right = tools.GetMethod("OnRightFilter", All);
            if (rowFiltered == null || rowFiltered.FieldType != over || rowItem == null || !typeof(DependencyObject).IsAssignableFrom(rowItem.FieldType) ||
                rowUnit == null || !typeof(ObjectBase).IsAssignableFrom(rowUnit.ReturnType) || rowMember == null || rowMember.ReturnType != typeof(bool) ||
                overrideCtor == null || overrideSet == null || barTools == null || barTools.FieldType != tools ||
                toolsPanel == null || !typeof(Panel).IsAssignableFrom(toolsPanel.FieldType) ||
                toolsButtons == null || toolsButtons.FieldType != typeof(ToggleButton[]) ||
                toolsUpdating == null || toolsUpdating.FieldType != typeof(bool) || toolsState == null ||
                getMask == null || setMask == null || getMask.ReturnType != typeof(int) || setFilters == null ||
                glyph == null || !glyph.IsStatic || glyph.ReturnType != typeof(string) || apply == null || right == null ||
                !Enum.IsDefined(glyphs, "Ground"))
                throw new MissingMemberException("Inspected Group Manager filter row");
            groundGlyph = Enum.Parse(glyphs, "Ground");
            return new[] { apply, right };
        }

        // Every 0.2 s from FormationUiMode while the enhanced window is shown.
        internal static void Attach(Panel row, object bar)
        {
            if (!active || row == null || bar == null) return;
            try
            {
                var tools = barTools.GetValue(bar);
                if (tools == null) return;
                if (owner == null || !ReferenceEquals(owner.Target, tools)) owner = new WeakReference(tools);
                Load();
                FollowLayer();
                Ensure(row, GroundName, FormationLandFilterState.Ground);
                Ensure(row, BasesName, FormationLandFilterState.Bases);
                Sync(row);
            }
            catch (Exception error) { Warn("Formation Manager ground-unit and base filters could not be shown", error); }
        }

        // The Layers entry is on while either button is on. When it changes by
        // itself (the Layers menu or Ctrl+Shift+G), both buttons follow it. A
        // player who never used the buttons keeps what the entry says.
        static void FollowLayer()
        {
            var layer = (bool?)layerGet.Invoke(null, null);
            if (!layer.HasValue) return;
            if (lastLayer.HasValue ? layer.Value != lastLayer.Value : (fresh && !layer.Value))
            {
                if (state.SetAll(layer.Value)) Save();
            }
            else if (layer.Value != (state.Mask != FormationLandFilterState.None)) PushLayer();
            fresh = false;
            lastLayer = (bool?)layerGet.Invoke(null, null);
        }

        static void PushLayer()
        {
            layerSet.Invoke(null, new object[] { state.Mask != FormationLandFilterState.None });
            lastLayer = (bool?)layerGet.Invoke(null, null);
        }

        static void Ensure(Panel row, string name, int kind)
        {
            int after = -1;
            ToggleButton author = null;
            for (int i = 0; i < row.Children.Count; i++)
            {
                var child = row.Children[i] as FrameworkElement;
                if (child == null) continue;
                if (child.Name == name) return;
                if (child.Name != null && child.Name.StartsWith("AirSquadFilter", StringComparison.Ordinal))
                {
                    after = i;
                    if (author == null) author = child as ToggleButton;
                }
                else if (child.Name == GroundName) after = i; // Bases follow ground units.
            }
            if (author == null) return; // The author's row is not built yet.
            string data = kind == FormationLandFilterState.Ground ? (string)glyph.Invoke(null, new[] { groundGlyph }) : BaseGlyph;
            var button = new ToggleButton
            {
                Name = name, Width = 20, Height = 20, Margin = new Thickness(1, 0, 0, 0), Focusable = false,
                Template = author.Template, IsChecked = state.Shows(kind),
                ToolTip = (kind == FormationLandFilterState.Ground ? "Ground units" : "Bases and installations") + Help,
                Content = new Noesis.Path
                {
                    Data = Geometry.Parse(data), Stroke = new SolidColorBrush(Color.FromRgb(0xd2, 0xd8, 0xde)),
                    StrokeThickness = 1, Stretch = Stretch.Uniform, IsHitTestVisible = false
                }
            };
            button.Checked += OnToggle;
            button.Unchecked += OnToggle;
            button.PreviewMouseRightButtonDown += OnOnly;
            button.PreviewMouseRightButtonUp += OnOnlyRelease;
            row.Children.Insert(after + 1, button);
        }

        static void Sync(Panel row)
        {
            if (row == null) return;
            updating = true;
            try
            {
                foreach (var button in row.Children.Cast<UIElement>().OfType<ToggleButton>())
                {
                    int kind = KindOf(button);
                    if (kind == FormationLandFilterState.None) continue;
                    bool shown = state.Shows(kind);
                    if (button.IsChecked != shown) button.IsChecked = shown;
                }
            }
            finally { updating = false; }
        }

        static int KindOf(FrameworkElement button)
        {
            return button.Name == GroundName ? FormationLandFilterState.Ground :
                (button.Name == BasesName ? FormationLandFilterState.Bases : FormationLandFilterState.None);
        }

        static void OnToggle(object sender, RoutedEventArgs args)
        {
            args.Handled = true;
            if (updating) return;
            try
            {
                var button = sender as ToggleButton;
                int kind = button == null ? FormationLandFilterState.None : KindOf(button);
                if (kind != FormationLandFilterState.None && state.Set(kind, button.IsChecked == true)) { PushLayer(); Save(); }
            }
            catch (Exception error) { Warn("Formation Manager ground-unit and base filter could not be changed", error); }
        }

        // As the author's OnRightFilter: only this one; the same again: every other one.
        static void OnOnly(object sender, MouseButtonEventArgs args)
        {
            args.Handled = true;
            try
            {
                var button = sender as ToggleButton;
                var tools = owner == null ? null : owner.Target;
                int kind = button == null ? FormationLandFilterState.None : KindOf(button);
                if (tools == null || kind == FormationLandFilterState.None) return;
                int mask = state.Only(kind, (int)getMask.Invoke(tools, null));
                setMask.Invoke(tools, new object[] { mask });
                toolsUpdating.SetValue(tools, true);
                try
                {
                    var buttons = (ToggleButton[])toolsButtons.GetValue(tools);
                    for (int i = 0; buttons != null && i < buttons.Length && i < 4; i++)
                        if (buttons[i] != null) buttons[i].IsChecked = (mask & (1 << i)) != 0;
                }
                finally { toolsUpdating.SetValue(tools, false); }
                var saved = toolsState.GetValue(tools);
                if (saved != null) setFilters.Invoke(saved, new object[] { mask });
                Sync(ContactsFix.UiParent(button) as Panel);
                PushLayer();
                Save();
            }
            catch (Exception error) { Warn("Formation Manager ground-unit and base filter could not be changed", error); }
        }

        static void OnOnlyRelease(object sender, MouseButtonEventArgs args) { args.Handled = true; }

        // After a right click on one of the author's four: MNO's two follow.
        public static void AfterAuthorOnly(object __instance)
        {
            try
            {
                if (!state.FollowAuthor((int)getMask.Invoke(__instance, null))) return;
                Sync(toolsPanel.GetValue(__instance) as Panel);
                PushLayer();
                Save();
            }
            catch (Exception error) { Warn("Formation Manager ground-unit and base filters could not follow the other filters", error); }
        }

        // SquadRow.ApplyWindowState(bool pointerInside, int mask) ends its filter
        // step with _filtered.Restore() for every LandUnit row. A land row that
        // MNO's two filters hide is collapsed through the same override and the
        // author's method is skipped for it; every other row runs as written.
        public static bool BeforeRowFilter(object __instance)
        {
            if (!state.HidesAny) return true;
            try
            {
                if (state.Shows(RowKind(__instance))) return true;
                var over = rowFiltered.GetValue(__instance);
                if (over == null)
                {
                    over = overrideCtor.Invoke(new[] { rowItem.GetValue(__instance), UIElement.VisibilityProperty });
                    rowFiltered.SetValue(__instance, over);
                }
                overrideSet.Invoke(over, collapsed);
                return false;
            }
            catch (Exception error) { Warn("Formation Manager ground-unit and base filters could not hide a row", error); return true; }
        }

        // SquadRow.Backing is read-only, so a row keeps its kind. A formation
        // without a leader yet is asked again on the next tick.
        static int RowKind(object row)
        {
            Kind known;
            if (kinds.TryGetValue(row, out known)) return known.Value;
            int value = FormationLandFilterState.None;
            if (!(bool)rowMember.Invoke(row, null))
            {
                var unit = rowUnit.Invoke(row, null) as ObjectBase;
                if (unit == null) return FormationLandFilterState.None;
                var land = unit as LandUnit;
                if (land != null) value = Classify(land);
            }
            kinds.Add(row, new Kind { Value = value });
            return value;
        }

        static int Classify(LandUnit land)
        {
            var parameters = land.LandUnitParams;
            return FormationLandFilterState.Kind(parameters == null ? null : parameters._landUnitSubType.ToString(), land._isMobile);
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                fresh = !File.Exists(preferencePath);
                state.Restore(fresh ? null : File.ReadAllText(preferencePath));
            }
            catch (Exception error) { Warn("Could not read the ground-unit and base filter choice; both shown", error); }
        }

        static void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(preferencePath));
                File.WriteAllText(preferencePath, state.Encode() + Environment.NewLine);
            }
            catch (Exception error) { Warn("Ground-unit and base filter choice changed for this session but could not be saved", error); }
        }

        internal static void Clear() { kinds = new ConditionalWeakTable<object, Kind>(); }

        static void Warn(string message, Exception error)
        {
            if (reported) return;
            reported = true;
            while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
            ContactsFix.Log(message + ": " + error.GetType().Name + ": " + error.Message);
        }
    }
}
