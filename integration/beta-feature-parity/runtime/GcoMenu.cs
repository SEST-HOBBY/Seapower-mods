using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Global Command Operations from the game's main menu (owner, 2 Jan 2027: "The
// idea of GCO having its own menu button at the home screen").
//
// Under CAMPAIGNS, a button opens GCO's own first page: Continue for the newest
// save, New game, Load and the tutorial, as its entry in the campaign list
// does. Nothing starts by itself, so a click never loads or replaces a career.
//
// The button does what Dynamic Campaign Mod's entry does when it is played:
// CampaignDefinition.Load on GCO's campaign.json, found through the game's own
// folders as DCM finds it, then StartScreen.Show. Show keeps the page it was
// opened from for its Back, so Back and Esc return to the main menu.
//
// It is there only when it works: not before DCM has put its campaigns in the
// game's menu (Keel starts the mods while the first main menu is on show), and
// not when DCM has switched itself off or GCO's file is missing. If the page
// cannot open after all, the click opens the campaign list. GcoMenuButton=0
// leaves the menu as it is.
public sealed class GcoMenuDriver : MonoBehaviour
{
    private float next;

    private void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        if (GcoMenu.Settle()) Destroy(gameObject);
    }
}

internal static class GcoMenu
{
    private const string HarmonyId = "io.github.sest-hobby.gco-menu";
    private const string Folder = "dynamic_campaigns", OwnFolder = "sest-world-regions-2028", FileName = "campaign.json";
    internal const string Text = "GCO CAMPAIGN", ButtonName = "SestGcoMenuButton";
    internal const string Tip = "Global Command Operations, MNO's world campaign: continue your newest save, start a new game or load one";
    private static Assembly mod;
    private static MethodInfo campaigns, load, show, fallback;
    private static PropertyInfo definitionId;
    private static FieldInfo disabled;
    private static bool ready, stopped;

    internal static void Start(Assembly game, bool wanted)
    {
        if (!wanted) { Api.Log("GCO menu button off (GcoMenuButton=0)"); return; }
        try { DcmAttach.When(game, "the GCO menu button", a => Install(game, a), Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("no GCO button on the main menu; GCO is in the campaign list as before", ex);
    }

    private static void Install(Assembly game, Assembly dcm)
    {
        Bind(game, dcm);
        Api.Postfix(GalleryLink.Maker(game, "SeapowerUI.MainMenuView"), typeof(GcoMenu), nameof(AfterMade), HarmonyId);
        var host = new GameObject("SEST GcoMenu") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<GcoMenuDriver>();
    }

    internal static void Bind(Assembly game, Assembly dcm)
    {
        Type definition = Api.Type(dcm, "DynamicCampaignMod.Core.Data.CampaignDefinition");
        campaigns = Api.Type(game, "SeapowerUI.ViewModels.CampaignMenuViewModel").GetMethod("GetCampaigns", Api.All, null, Type.EmptyTypes, null)
            ?? throw new MissingMethodException("CampaignMenuViewModel", "GetCampaigns");
        load = Api.Method(definition, "Load", definition, typeof(string));
        show = Api.Method(Api.Type(dcm, "DynamicCampaignMod.UI.Start.StartScreen"), "Show", typeof(void), definition);
        fallback = Api.Method(Api.Type(dcm, "DynamicCampaignMod.Game.Session.GameFiles"), "UseModFolderFallback", typeof(void));
        definitionId = definition.GetProperty("Id", Api.All);
        disabled = Api.Type(dcm, "DynamicCampaignMod.Plugin").GetField("Disabled", Api.All);
        if (!load.IsStatic || !show.IsStatic || !fallback.IsStatic || definitionId?.PropertyType != typeof(string) || disabled?.IsStatic != true || disabled.FieldType != typeof(string))
            throw new MissingMemberException("captured CampaignDefinition.Load and Id, StartScreen.Show, GameFiles.UseModFolderFallback and Plugin.Disabled");
        mod = dcm;
    }

    // DCM's own entries are in the game's campaign list: its patches are on, and Disabled says if it gave up.
    internal static bool Listed() => Harmony.GetPatchInfo(campaigns)?.Postfixes.Any(p => p.PatchMethod.DeclaringType?.Assembly == mod) == true;

    // True: nothing is left to wait for.
    internal static bool Settle()
    {
        if (stopped) return true;
        try
        {
            if (!Listed()) return false;
            if (disabled.GetValue(null) is string why) throw new InvalidOperationException("Dynamic Campaign Mod is switched off: " + why);
            if (CampaignFile() == null) throw new FileNotFoundException(Folder + "/" + OwnFolder + "/" + FileName);
            ready = true;
            AddToOpenMenu();
            Api.Log("GCO menu button installed: the main menu opens " + GcoCampaigns.WorldTitle);
        }
        catch (Exception ex) { Stop(ex); }
        return true;
    }

    // As CampaignMenuPatch looks for it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CampaignFile()
    {
        FileManager files = Singleton<FileManager>.Instance;
        string folder = Own(files.GetDirectories(Folder));
        return folder == null ? null : files.GetFiles(folder).FirstOrDefault(f => f.EndsWith(FileName, StringComparison.Ordinal));
    }

    internal static string Own(IEnumerable<string> folders) =>
        folders.FirstOrDefault(f => string.Equals(f.TrimEnd('/', '\\').Split('/', '\\').Last(), OwnFolder, StringComparison.OrdinalIgnoreCase));

    // ---- the button ----

    // The first main menu is made before Keel starts the plugins (GalleryLink.cs).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddToOpenMenu() { Add(MainMenuView.Instance); }

    internal static void AfterMade(object __instance)
    {
        if (ready && !stopped) Add(__instance as UserControl);
    }

    private static void Add(UserControl view)
    {
        if (NoesisTeardown.InProgress || view?.Content == null) return;
        try { Put(view, Open); }
        catch (Exception ex) { Stop(ex); }
    }

    // Under the menu's own CAMPAIGNS entry and looking like it.
    internal static void Put(UserControl view, Action open)
    {
        var list = (view.FindName("scrollViewer") as ScrollViewer)?.Content as Panel ?? throw new MissingMemberException("the main menu's list");
        if (list.Children.OfType<Button>().Any(b => b.Name == ButtonName)) return;
        Button entry = list.Children.OfType<Button>().FirstOrDefault(b =>
            BindingOperations.GetBinding(b, ContentControl.ContentProperty)?.Path?.Path?.Contains("[mainmenucampaign]") == true)
            ?? throw new MissingMemberException("the main menu's campaigns entry");
        var ours = new Button { Name = ButtonName, Content = Text, ToolTip = Tip, Focusable = false, Style = entry.Style, FontSize = entry.FontSize };
        ours.Click += (sender, args) => { open(); args.Handled = true; };
        list.Children.Insert(list.Children.IndexOf(entry) + 1, ours);
    }

    // ---- the click ----

    private static void Open()
    {
        var menu = Singleton<MenuSystemViewModel>.Instance;
        // The second click of a double click: the page is open already.
        if (!(menu.CurrentWindow is MainMenuView)) return;
        try
        {
            string file = CampaignFile() ?? throw new FileNotFoundException(Folder + "/" + OwnFolder + "/" + FileName);
            // Before any campaign is read, as DCM's list does: GCO's commanders come from DCM's folder.
            fallback.Invoke(null, null);
            object definition = load.Invoke(null, new object[] { file });
            if (definitionId.GetValue(definition) as string != GcoCampaigns.World) throw new InvalidDataException(file + " is not " + GcoCampaigns.WorldTitle);
            show.Invoke(null, new[] { definition });
            Api.Log("GCO opened from the main menu");
        }
        catch (Exception ex)
        {
            Api.LogFailure("GCO could not be opened from the main menu; the campaign list opens instead", ex);
            if (menu.CurrentWindow is MainMenuView) menu.CurrentWindow = new CampaignMenuView();
        }
    }
}
