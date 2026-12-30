using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UnityEngine;
using GameWindow = SeapowerUI.Window;
using Environment = System.Environment;

namespace Sest.UiFixes
{
    // MNO's own layout of the Formation Manager: the game's window and colours,
    // one framed card per formation with a tile per unit, and drag and drop to
    // bring formations together. Written from the game's own classes only; it
    // needs no other mod. With Group Manager present it is the third choice of
    // FormationUiMode's title-bar button; without it, this file has its own
    // button for MNO or stock.
    //
    // The game keeps the window: its frame, place, size, open key and pop-out.
    // Only the contents of its FormationManagerView are swapped: the game's tree
    // stays in it, collapsed, and comes back when the layout is switched off or
    // when anything here fails. Every order goes through the game's own methods.
    internal static class FormationBoard
    {
        const BindingFlags All = ContactsFix.All;
        const float RefreshEvery = 0.25f;

        internal static readonly BoardSettings Settings = new BoardSettings();
        static readonly Queue<Action> orders = new Queue<Action>();
        static readonly LookupCache<GameWindow> lookup = new LookupCache<GameWindow>();
        static FormationModeState own; // Set only without Group Manager.
        static PropertyInfo ready, popRoot;
        static MethodInfo popContains;
        static FormationBoardView view;
        static Button ownButton;
        static float nextRefresh;
        static bool settingsLoaded;
        static GameWindow widened; // The window with a wider limit, the game's limit and the one set here.
        static float gameWidest, ownWidest;
        // In a desktop window of its own there is nothing of the game behind it.
        internal static bool Popped { get; private set; }

        static string Folder
        {
            get
            {
                return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST");
            }
        }
        static string SettingsPath { get { return System.IO.Path.Combine(Folder, "formation-board-v1.txt"); } }
        static string LayoutPath { get { return System.IO.Path.Combine(Folder, "formation-ui-mode-v1.txt"); } }

        internal static bool Available { get; private set; }
        static bool Wanted { get { return Available && (own == null ? FormationUiMode.BoardChosen : own.Mno); } }

        // After FormationUiMode.Install, whose result decides who has the button.
        internal static void Install()
        {
            var harmony = new Harmony("io.github.sest-hobby.formation-board");
            try
            {
                BoardUnit.Bind();
                ready = ContactsFix.Find("Sest.RuntimeFixes.NativeCombatSurface").GetProperty("Ready", All);
                var bridge = ContactsFix.Find("Sest.RuntimeFixes.PopOutBridge");
                popRoot = bridge.GetProperty("Root", All);
                popContains = bridge.GetMethod("Contains", All);
                var update = typeof(MainGameViewModel).GetMethod("OnUpdate", All, null, Type.EmptyTypes, null);
                if (ready == null || popRoot == null || popContains == null || update == null)
                    throw new MissingMemberException("the game's Formation Manager update");
                harmony.Patch(update, postfix: new HarmonyMethod(typeof(FormationBoard), nameof(AfterUpdate)));
                if (!FormationUiMode.Installed) own = new FormationModeState(author: false);
                Available = true;
                ContactsFix.Log("MNO Formation Manager layout installed" + (own == null ? "; choose it with the button in the window's title bar." : " without Group Manager: MNO or stock layout."));
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                ContactsFix.Log("MNO Formation Manager layout inactive; the other layouts are unchanged: " + error.Message);
            }
        }

        // Clicks and drops only ask. The orders are given here, once the routed
        // event has left the controls that an order may remove.
        internal static void Ask(Action order) { orders.Enqueue(order); nextRefresh = 0; }

        public static void AfterUpdate(MainGameViewModel __instance)
        {
            try
            {
                if (!Available || !(bool)ready.GetValue(null, null)) return;
                bool wanted = Wanted;
                if (view != null && !wanted) Detach();
                if (orders.Count == 0 && Time.unscaledTime < nextRefresh) return;
                for (int n = orders.Count; n > 0; n--) Run(orders.Dequeue());
                nextRefresh = Time.unscaledTime + RefreshEvery;
                LoadSettings();
                var window = FindWindow(__instance);
                if (window == null || !window.IsVisible) return;
                Widen(window);
                if (own != null)
                {
                    if (own.Commit()) { Save(LayoutPath, own.Encode()); wanted = Wanted; if (!wanted) Detach(); }
                    KeepOwnButton(window);
                }
                if (!wanted) return;
                if (view == null || !view.Holds(window, __instance)) { Detach(); view = FormationBoardView.Attach(window, __instance); }
                // More tiles to make than one update should: go on next frame.
                if (view != null && !view.Refresh()) nextRefresh = 0;
            }
            catch (Exception error) { Fail(error); }
        }

        static void Run(Action order)
        {
            try { order(); }
            catch (Exception error) { ContactsFix.Log("Formation order not carried out: " + error.GetType().Name + ": " + error.Message); }
        }

        // One fault ends the layout for this start: the game's own comes back.
        static void Fail(Exception error)
        {
            Available = false;
            while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
            ContactsFix.Log("MNO Formation Manager layout stopped; the stock layout is back: " + error.GetType().Name + ": " + error.Message);
            Detach();
        }

        internal static void Detach()
        {
            var old = view; view = null;
            if (old == null) return;
            try { old.Detach(); }
            catch (Exception error) { ContactsFix.Log("MNO Formation Manager layout could not be taken out cleanly: " + error.Message); }
        }

        // MNO's layout and the stock one may be stretched sideways as far as the
        // game's picture. Group Manager sizes its own layout, and Pop-Out lifts
        // the limit of a window it has on the desktop: both are left alone.
        internal static void Widen(GameWindow window)
        {
            if (Popped || FormationUiMode.EnhancedChosen || window.Maximized) return;
            if (!ReferenceEquals(widened, window)) { widened = window; gameWidest = ownWidest = window.MaxWidth; }
            float now = window.MaxWidth;
            if (now != ownWidest) gameWidest = now; // Set by someone else since.
            ownWidest = FormationBoardRules.Widest(window.Width, now, gameWidest, MainGameView.Instance.ActualWidth);
            if (now != ownWidest) window.MaxWidth = ownWidest;
        }

        // Before Group Manager takes the window: the game's own limit again.
        internal static void GameWidth()
        {
            var window = widened; widened = null;
            if (window != null && window.MaxWidth == ownWidest) window.MaxWidth = gameWidest;
        }

        // Mission change: the old view's controls may be gone, so only let go.
        internal static void Clear()
        {
            view = null; ownButton = null; widened = null; nextRefresh = 0; orders.Clear();
            FormationBoardView.ClearSession();
        }

        static GameWindow FindWindow(MainGameViewModel main)
        {
            var model = main.FormationManager; var game = MainGameView.Instance;
            if (model == null || game == null) return null;
            bool popped = (bool)popContains.Invoke(null, new object[] { model });
            Popped = popped;
            // The window's own switch is off: nothing to look for.
            if (!popped && game.FindName("FormationManagerWindow") is ToggleButton open && open.IsChecked != true) return null;
            var root = popped ? popRoot.GetValue(null, null) as FrameworkElement : game;
            return lookup.Resolve(model, root, Time.unscaledTime, null,
                w => ReferenceEquals(w.DataContext, model) && w.IsDescendantOf(root),
                () => FormationUiMode.Walk(root).OfType<GameWindow>().FirstOrDefault(w => ReferenceEquals(w.DataContext, model)));
        }

        static void KeepOwnButton(GameWindow window)
        {
            var bar = window.HeaderThumb == null ? null : VisualTreeHelper.GetParent(window.HeaderThumb) as Grid;
            if (bar == null) return;
            if (ownButton == null || !ownButton.IsDescendantOf(bar))
            {
                ownButton = bar.Children.Cast<UIElement>().OfType<Button>().FirstOrDefault(b => b.Name == "SestFormationUiMode");
                if (ownButton == null)
                {
                    ownButton = (Button)Noesis.GUI.ParseXaml("<Button xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Name='SestFormationUiMode' Width='70' Height='18' Margin='0,0,4,0' Padding='3,0' FontSize='11' HorizontalAlignment='Right' VerticalAlignment='Center' Focusable='False'/>");
                    ownButton.Click += (s, e) => { own.Toggle(); nextRefresh = 0; e.Handled = true; };
                    bar.Children.Add(ownButton);
                }
            }
            string label = FormationModeState.Label(own.Next);
            if (!Equals(ownButton.Content, label)) ownButton.Content = label;
        }

        static void LoadSettings()
        {
            if (settingsLoaded) return;
            settingsLoaded = true;
            try
            {
                if (File.Exists(SettingsPath)) Settings.Restore(File.ReadAllText(SettingsPath));
                if (own != null) own.Restore(File.Exists(LayoutPath) ? File.ReadAllText(LayoutPath) : null);
            }
            catch (Exception error) { ContactsFix.Log("Formation layout settings not read; defaults used: " + error.Message); }
        }

        // The window is drawn by MNO's layout, which has a see-through button of its own.
        internal static bool Draws(GameWindow window) { return view != null && ReferenceEquals(view.Window, window); }

        // One setting for this window, whichever layout it shows (WindowFade.cs).
        internal static int Background { get { LoadSettings(); return Settings.Background; } }
        internal static void Fade(bool back) { LoadSettings(); Settings.Fade(back); SaveSettings(); }

        internal static void SaveSettings() { Save(SettingsPath, Settings.Encode()); }

        static void Save(string path, string text)
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllText(path, text + Environment.NewLine); }
            catch (Exception error) { ContactsFix.Log("Formation layout settings not saved: " + error.Message); }
        }
    }

    // Reads and orders for one unit. The game's reactive values are of UniRx,
    // which this plugin does not reference: each is bound once to a delegate, so
    // that a renamed one keeps the layout off instead of failing in a battle.
    internal static class BoardUnit
    {
        static Func<ObjectBase, string> name, order;
        static Func<ObjectBase, float> heading;
        static Func<ObjectBase, bool> emcon, inFormation;
        static Func<MainGameViewModel, ISelectableObject> onMap;
        static Func<ObjectBase, Order> current;
        static Func<Station, bool> apart;
        // Newer than the game's default version 0.9.3-261116, whose own rule for
        // a row goes without them: null there.
        static Func<ObjectBase, bool> parked;
        static Func<Order.Type, bool> transient;
        static Func<FlightDeck, bool> helipadOnly;

        internal static void Bind()
        {
            name = Reactive<ObjectBase, string>("Name");
            order = Reactive<ObjectBase, string>("CurrentOrderText");
            heading = Reactive<ObjectBase, float>("Heading");
            emcon = Reactive<ObjectBase, bool>("Emcon");
            inFormation = Reactive<ObjectBase, bool>("InFormation");
            current = Reactive<ObjectBase, Order>("CurrentOrder");
            onMap = Reactive<MainGameViewModel, ISelectableObject>("SelectedObject");
            apart = Reactive<Station, bool>("UnitActsIndependently");
            parked = Optional<Func<ObjectBase, bool>>(typeof(ObjectBase).GetProperty("IsParkedOnFlightDeck")?.GetGetMethod());
            transient = Optional<Func<Order.Type, bool>>(typeof(Order).GetMethod("IsTransientFlightDeckOrder", new[] { typeof(Order.Type) }));
            helipadOnly = Optional<Func<FlightDeck, bool>>(typeof(FlightDeck).GetProperty("TransientHelipadOnly")?.GetGetMethod());
        }

        static T Optional<T>(MethodInfo method) where T : Delegate { return method == null ? null : (T)Delegate.CreateDelegate(typeof(T), method, false); }

        static Func<TOwner, T> Reactive<TOwner, T>(string property)
        {
            var holder = typeof(TOwner).GetProperty(property, BindingFlags.Public | BindingFlags.Instance);
            var value = holder?.PropertyType.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance);
            if (value == null || value.PropertyType != typeof(T) || value.GetGetMethod() == null || holder.GetGetMethod() == null)
                throw new MissingMemberException(typeof(TOwner).Name, property);
            return (Func<TOwner, T>)typeof(BoardUnit).GetMethod(nameof(Compose), BindingFlags.NonPublic | BindingFlags.Static)
                .MakeGenericMethod(typeof(TOwner), holder.PropertyType, typeof(T)).Invoke(null, new object[] { holder.GetGetMethod(), value.GetGetMethod() });
        }

        static Func<TOwner, T> Compose<TOwner, THolder, T>(MethodInfo holder, MethodInfo value) where THolder : class
        {
            var first = (Func<TOwner, THolder>)Delegate.CreateDelegate(typeof(Func<TOwner, THolder>), holder);
            var second = (Func<THolder, T>)Delegate.CreateDelegate(typeof(Func<THolder, T>), value);
            return owner => { var held = first(owner); return held == null ? default(T) : second(held); };
        }

        internal static string Name(ObjectBase unit) { return name(unit) ?? ""; }
        internal static string OrderText(ObjectBase unit) { return order(unit) ?? ""; }
        internal static float Heading(ObjectBase unit) { return heading(unit); }
        internal static bool Emcon(ObjectBase unit) { return emcon(unit); }
        // The unit selected in the game: on the map, by a key or by the camera.
        internal static ObjectBase OnMap(MainGameViewModel main)
        {
            if (main.SelectedObject == null) return null;
            var now = onMap(main);
            return now as ObjectBase ?? (now as Vehicle)?.Object;
        }
        // Weapons left, counted by kind. Each kind the unit carries is in the
        // answer, with 0 when it is spent.
        internal static Dictionary<string, int> Stores(ObjectBase unit)
        {
            var left = new Dictionary<string, int>();
            var systems = unit._obp?._weaponSystems;
            if (systems == null) return left;
            var seen = new HashSet<string>();
            foreach (var system in systems)
            {
                if (system?._associatedAmmunitionNames == null) continue;
                foreach (string name in system._associatedAmmunitionNames)
                {
                    if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                    var kind = unit.getAmmunitionByName(name)?._ap;
                    string word = kind == null ? null : FormationBoardRules.Store(kind._type.ToString(), kind._targetType.ToString());
                    if (word == null) continue;
                    left.TryGetValue(word, out int count);
                    left[word] = count + Math.Max(0, unit.getAmmunitionAmountByName(name));
                }
            }
            return left;
        }

        // Bearing and distance from one unit to another, as text.
        internal static string Away(ObjectBase from, ObjectBase to)
        {
            if (!Alive(from) || !Alive(to) || ReferenceEquals(from, to)) return "";
            var a = from.getGeoPosition(); var b = to.getGeoPosition();
            return FormationBoardRules.Away(FormationBoardRules.Bearing(a._latitude, a._longitude, b._latitude, b._longitude),
                FormationBoardRules.Miles(a._latitude, a._longitude, b._latitude, b._longitude));
        }
        internal static bool Apart(Station station) { return apart(station); }

        internal static BoardKind Kind(ObjectBase unit)
        {
            if (unit is Helicopter) return BoardKind.Helicopters;
            if (unit is Aircraft) return BoardKind.Aircraft;
            if (unit is Submarine) return BoardKind.Submarines;
            if (unit is LandUnit land)
                return FormationLandFilterState.Kind(land.LandUnitParams?._landUnitSubType.ToString(), land._isMobile) == FormationLandFilterState.Bases
                    ? BoardKind.Bases : BoardKind.Ground;
            return BoardKind.Ships;
        }

        internal static bool Alive(ObjectBase unit) { return unit != null && !unit.Disabled && !unit.IsDestroyed; }

        // The game's own rule for a single unit's row (its FormationManagerObject-
        // VisibilityConverter): not in a formation, not on a deck, and under
        // control, or for a moment without it while it uses a flight deck.
        internal static bool StandsAlone(ObjectBase unit)
        {
            if (!Alive(unit) || inFormation(unit) || parked != null && parked(unit)) return false;
            if (unit.IsControllable) return true;
            var now = transient == null ? null : current(unit);
            if (now == null) return false;
            var deck = now.OrderType == Order.Type.ReturnToBase && now.TargetUnit != null ? now.TargetUnit._obp?._flightDeck : null;
            return transient(now.OrderType) || deck != null && helipadOnly != null && helipadOnly(deck);
        }

        internal static float Fuel(ObjectBase unit)
        {
            return unit.IsAirUnit && unit._obp != null ? FormationBoardRules.Share(unit._obp._currentFuelMass, unit._obp._maxFuel) : -1;
        }

        internal static float Integrity(ObjectBase unit)
        {
            if (unit.Compartments != null) return FormationBoardRules.Share(unit.Compartments.IntegrityPercentage, 100);
            float lost = FormationBoardRules.Share(unit._overallDamage, unit._totalDamagePoints);
            return lost < 0 ? -1 : 1 - lost;
        }

        internal static bool Threatened(ObjectBase unit) { return unit.ThreateningMissile != null || unit.ThreatingTorpedo != null; }
    }
}
