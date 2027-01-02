using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UnityEngine;

namespace Sest.RuntimeFixes;

// The MNO Gallery from every screen that comes before a battle, where the game
// has no windows on a second screen yet (owner, 27 Dec 2026: "in the GCO task
// force or planning menu ... can we make this encyclopedia link open potentially
// the HTML for the gallery so that I can go onto the second screen while we're
// planning?", and "the same for scenarios or other editor or campaign menus that
// don't bring up the 2 screens").
//
// - Dynamic Campaign Mod's Encyclopedia entry in the campaign's left bar opens
//   the gallery page in the player's browser. Shift+click opens the game's own
//   encyclopedia as before, and so does a plain click if the page cannot open.
// - The main menu, Scenarios, Campaigns, Instant Action, a mission's briefing,
//   the mission editor and the game's Task Force campaigns get a button of
//   their own (GalleryButtons.cs); the game's encyclopedia keeps its places.
// - GalleryKey (Ctrl+F1) opens it on all of them, and on screens without a
//   button, such as Dynamic Campaign Mod's start pages; not in a battle.
// - The browser is started by Windows' shell, not by the game, so that Steam
//   does not count it as the game (GalleryOutside=0: by the game, as before).
//   Every opening leaves one log line.
// - With two or more screens the browser's window is moved off the game's
//   (GalleryWindow.cs). GalleryScreen=0 leaves it where the browser opens it.
// - The player's own loadouts go with it (GallerySheet.cs).
//
// The page is a file in MNO's own folder, so it needs no connection. Each screen
// is on its own: one the game has changed stays as the game makes it, with one
// log line, and the others keep their button. GalleryLink=0 leaves all as it is.
public sealed class GalleryLinkDriver : MonoBehaviour
{
    private void Update() { GalleryLink.Tick(); }
}

internal static class GalleryLink
{
    private const string HarmonyId = "io.github.sest-hobby.gallery-link";
    private static string page, tip, key;
    private static bool toOtherScreen, outside, dcmStopped, keyStopped;
    private static MnoToolsRules.Chord chord;
    private static KeyCode code;
    private static float opened = -10f;

    internal sealed class Place
    {
        internal string View, Name;
        internal Action<UserControl, Action, string> Add;
        internal bool Told;
        internal Place(string view, string name, Action<UserControl, Action, string> add) { View = view; Name = name; Add = add; }
    }

    internal static readonly Place[] Places =
    {
        new Place("SeapowerUI.MainMenuView", "main menu", GalleryButtons.MainMenu),
        new Place("SeapowerUI.ScenarioMenuView", "scenarios", GalleryButtons.Page),
        new Place("SeapowerUI.CampaignMenuView", "campaigns", GalleryButtons.Page),
        new Place("SeapowerUI.InstantActionView", "instant action", GalleryButtons.InstantAction),
        new Place("SeapowerUI.MissionBriefView", "briefing", GalleryButtons.Briefing),
        new Place("SeapowerUI.MissionEditorView", "mission editor", GalleryButtons.Editor),
        new Place("SeapowerUI.LinearCampaignView", "task force campaigns", GalleryButtons.TaskForce)
    };

    internal static void Start(Assembly game, Func<string, string, string> option, string pack)
    {
        if (option("GalleryLink", "1") != "1") { Api.Log("gallery link off (GalleryLink=0): the campaign's Encyclopedia entry opens the game's own"); return; }
        try
        {
            string file = GalleryLinkRules.Page(pack);
            if (!File.Exists(file)) { Api.Log("gallery link not installed: MNO's Gallery folder is not there; the game's encyclopedia is as it was"); return; }
            page = file;
            toOtherScreen = option("GalleryScreen", "1") == "1";
            // GalleryOutside=0 in sest_runtime.ini: the game starts the browser itself, as before 1 Jan 2027.
            outside = GalleryLinkRules.OutsideGame(option("GalleryOutside", "1"), Application.platform == RuntimePlatform.WindowsPlayer, System.Environment.GetEnvironmentVariable);
            string wanted = option("GalleryKey", "Ctrl+F1");
            chord = MnoTools.Key(wanted, "GalleryKey", out code);
            if (chord != null && !GalleryLinkRules.Usable(chord))
            {
                Api.Log("[Runtime] GalleryKey=" + wanted + " would also be typed into the menus' fields; it needs Ctrl or Alt, so none is used");
                chord = null;
            }
            key = chord == null ? null : MnoToolsRules.Text(chord);
            tip = GalleryLinkRules.Tip(key);
            int hooked = 0;
            foreach (Place place in Places)
            {
                try { Api.Postfix(Maker(game, place.View), typeof(GalleryLink), nameof(AfterMade), HarmonyId); hooked++; }
                catch (Exception ex) { Api.LogFailure("no gallery button on the game's " + place.Name + " screen", ex); }
            }
            try { AddToOpenScreens(); }
            catch (Exception ex) { Api.LogFailure("the screen that is open now gets its gallery button the next time it is made", ex); }
            if (chord != null)
            {
                var host = new GameObject("SEST GalleryLink") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<GalleryLinkDriver>();
            }
            Api.Log("gallery link installed on " + hooked + " of " + Places.Length + " screens before a battle" + (key == null ? "" : "; " + key + " opens it too"));
            DcmAttach.When(game, "the gallery link", BindCampaign, StopCampaign);
        }
        catch (Exception ex) { Api.LogFailure("gallery link not installed; the game's encyclopedia is as it was", ex); }
    }

    internal static ConstructorInfo Maker(Assembly game, string view)
    {
        Type type = Api.Type(game, view);
        if (!typeof(UserControl).IsAssignableFrom(type)) throw new MissingMemberException(view + " (a screen)");
        return type.GetConstructor(Type.EmptyTypes) ?? throw new MissingMethodException(view, ".ctor");
    }

    // The game makes its first main menu once, while it starts, and Keel starts
    // the plugins about twelve seconds after that: its constructor has run before
    // there is a hook on it, and the game goes back to that same menu from some
    // screens. So the main menu and the page shown now get their button here.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddToOpenScreens()
    {
        object menu = MainMenuView.Instance;
        object shown = Singleton<MenuSystemViewModel>.InstanceExists() ? Singleton<MenuSystemViewModel>.Instance.CurrentWindow : null;
        foreach (object screen in ReferenceEquals(menu, shown) ? new[] { menu } : new[] { menu, shown })
        {
            Place place = Add(screen);
            if (place != null) Api.Log("gallery link: the game's " + place.Name + " screen was there before the plugin and has its button now");
        }
    }

    // The end of a screen's constructor: its contents are read, nothing is drawn yet.
    internal static void AfterMade(object __instance) { Add(__instance); }

    // The place that got its button, or null.
    private static Place Add(object screen)
    {
        if (page == null || NoesisTeardown.InProgress || !(screen is UserControl view) || view.Content == null) return null;
        Place place = Array.Find(Places, p => p.View == screen.GetType().FullName);
        if (place == null) return null;
        try { place.Add(view, Open, tip); return place; }
        catch (Exception ex)
        {
            // Asked again the next time: a Task Force campaign can have the older of the game's two layouts.
            if (place.Told) return null;
            place.Told = true;
            Api.LogFailure("no gallery button on the game's " + place.Name + " screen as it is built now", ex);
            return null;
        }
    }

    // ---- Dynamic Campaign Mod's left bar ----

    internal static void BindCampaign(Assembly dcm)
    {
        MethodInfo encyclopedia = Api.Method(Api.Type(dcm, "DynamicCampaignMod.UI.Kit.UnitReference"), "OpenEncyclopedia", typeof(bool));
        MethodInfo read = Api.Method(Api.Type(dcm, "DynamicCampaignMod.UI.Kit.XamlLoader"), "Read", typeof(string), typeof(string));
        if (!encyclopedia.IsStatic || !read.IsStatic) throw new MissingMethodException("captured UnitReference.OpenEncyclopedia and XamlLoader.Read");
        Api.Hooks(encyclopedia, typeof(GalleryLink), nameof(BeforeEncyclopedia), null, HarmonyId);
        Api.Postfix(read, typeof(GalleryLink), nameof(AfterRead), HarmonyId);
        Api.Log("gallery link: the campaign's Encyclopedia entry opens the MNO Gallery; Shift+click opens the game's own");
    }

    private static void StopCampaign(Exception ex)
    {
        dcmStopped = true;
        Api.LogFailure("the campaign's Encyclopedia entry stays the game's own", ex);
    }

    // False = the gallery is open and the game's own encyclopedia is left out.
    internal static bool BeforeEncyclopedia(ref bool __result)
    {
        if (dcmStopped || page == null) return true;
        try
        {
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || !TryOpen()) return true;
            __result = true;
            return false;
        }
        catch (Exception ex) { StopCampaign(ex); return true; }
    }

    // The entry's tooltip says what a click now does. Without the line the entry still works.
    internal static void AfterRead(string __0, ref string __result)
    {
        if (dcmStopped || page == null || __0 != GalleryLinkRules.Bar) return;
        __result = GalleryLinkRules.BarText(__result, key) ?? __result;
    }

    // ---- the key ----

    internal static void Tick()
    {
        if (keyStopped || !Input.GetKeyDown(code)) return;
        try { if (MnoTools.Pressed(chord, code) && !InBattle()) Open(); }
        catch (Exception ex) { keyStopped = true; Api.LogFailure("the gallery's key stopped; its buttons still work", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool InBattle() => TacticalPicture.Playing;

    // ---- the page ----

    private static void Open() { TryOpen(); }

    private static bool TryOpen()
    {
        // One browser tab for a double click.
        if (Time.unscaledTime - opened < 1f) return true;
        if (!File.Exists(page)) { Api.Log("the gallery's page is gone from MNO's folder"); return false; }
        GallerySheet.Write(page);
        try
        {
            IntPtr screen = IntPtr.Zero;
            bool up = false;
            if (toOtherScreen)
            {
                try { screen = GalleryWindow.GameScreen(); up = GalleryWindow.BringUp(); }
                catch (Exception ex) { toOtherScreen = false; Api.LogFailure("the gallery opens where the browser puts it", ex); }
            }
            bool byShell = !up && outside && StartOutside();
            if (!up && !byShell) Application.OpenURL(GalleryLinkRules.Address(page));
            opened = Time.unscaledTime;
            Api.Log(GalleryLinkRules.Opened(up, byShell));
            if (toOtherScreen)
            {
                try { GalleryWindow.KeepOff(screen); }
                catch (Exception ex) { toOtherScreen = false; Api.LogFailure("the gallery opens where the browser puts it", ex); }
            }
            return true;
        }
        catch (Exception ex) { Api.LogFailure("the gallery could not be opened", ex); return false; }
    }

    // False = the shell could not be started, and the game opens the page itself
    // from then on. The shell's own program ends as soon as it has passed the page on.
    private static bool StartOutside()
    {
        try
        {
            var shell = new System.Diagnostics.ProcessStartInfo(GalleryLinkRules.Shell(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Windows)), GalleryLinkRules.ShellArguments(page))
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (System.Diagnostics.Process started = System.Diagnostics.Process.Start(shell)) return started != null;
        }
        catch (Exception ex)
        {
            outside = false;
            Api.LogFailure("the gallery is opened by the game itself", ex);
            return false;
        }
    }
}
