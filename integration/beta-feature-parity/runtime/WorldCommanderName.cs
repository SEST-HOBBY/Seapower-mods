using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace Sest.RuntimeFixes;

// GCO's commander picker: a new face draws a new name (owner, 19 Dec 2026:
// "when you choose your commander, the name doesn't switch when you change
// the face. I think the name should stay the same if the box has been
// edited, but if it's the start of opening the menu and you change the
// commander, the name should change randomly").
//
// Dynamic Campaign Mod's career setup (CareerSetupViewModel) already has
// that rule for the navy: ChooseNation draws a new name (DrawName) only
// while the name box still holds the name DCM drew (_name == _drawnName, or
// nothing drawn yet), so a name the player typed is kept. Choosing a
// portrait (ChoosePortrait, the click on a tile of the navy's pictures or
// the player's own) never drew one. A postfix on ChoosePortrait applies
// DCM's own navy rule, with DCM's own DrawName, on the start pages of
// Global Command Operations and the regional campaigns cut from it
// (GcoCampaigns); every other campaign's setup is left as DCM draws it.
// The name goes with the face: where the navy has women
// (WorldCommanderWomen.cs) a drawn name is drawn again until it is a woman's
// for a woman's picture and a man's for any other of the navy's. A picture of
// the player's own takes any name. This is checked after DCM draws a name,
// after a navy is chosen (DCM draws the name first and picks the navy's first
// picture after it) and when the page opens.
// Which setup belongs to which campaign is taken from the constructor's
// CampaignDefinition. Hash-locked to the reviewed DCM images
// (data/dcm-images.json); every member is checked before anything is
// patched, and any fault leaves the picker as DCM wrote it, with one line.
internal static class WorldCommanderName
{
    private const string HarmonyId = "io.github.sest-hobby.world-commander-name";
    internal const string SetupType = "DynamicCampaignMod.UI.Start.CareerSetupViewModel";
    private const string Retained = "the commander picker keeps Dynamic Campaign Mod's own rule (a new face keeps the name)";

    private static bool waiting, stopped, installed, failedOnce;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    private static FieldInfo name, drawnName, definitionId, portrait;
    private static MethodInfo choosePortrait, drawName, chooseNation, navyOf;
    private static bool drawing;
    private static ConstructorInfo constructor;
    // The setups opened for a GCO campaign (weak: a closed setup is collected).
    private static readonly ConditionalWeakTable<object, object> gco = new ConditionalWeakTable<object, object>();

    internal static void Start(Assembly native, bool enabled)
    {
        if (!enabled)
        {
            Api.Log("commander name: switched off (WorldCommanderName=0); " + Retained);
            return;
        }
        try
        {
            if (TryBind()) return;
            waiting = true;
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldCommanderName), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType(SetupType, false) != null) { nextBind = 0; Poll(); }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Poll()
    {
        if (!waiting || stopped || Now < nextBind) return;
        nextBind = Now + 2;
        try { TryBind(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool TryBind()
    {
        var a = DcmAttach.Find(SetupType);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        Bind(a, true);
        Install();
        return true;
    }

    // Every member checked before anything is patched. hashLock false: the
    // review test binds a stand-in or a DCM image by shape only.
    internal static void Bind(Assembly a, bool hashLock)
    {
        // Api.FileSha256Hex: the session's one hash of the 14 MB DCM image (the
        // other DCM features have read it by now); this read it again, 0.24 s
        // of the 9.33 s start on the 19 Dec PC run.
        if (hashLock && DcmAttach.Refusal(a, "the GCO commander name") is string refused)
            throw new InvalidOperationException(refused);
        var setup = a.GetType(SetupType, true);
        var definition = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        name = setup.GetField("_name", Api.All);
        drawnName = setup.GetField("_drawnName", Api.All);
        if (name == null || name.IsStatic || name.FieldType != typeof(string) || drawnName == null || drawnName.IsStatic || drawnName.FieldType != typeof(string))
            throw new MissingMemberException("captured CareerSetupViewModel._name and _drawnName (string)");
        choosePortrait = setup.GetMethod("ChoosePortrait", Api.All, null, new[] { typeof(string) }, null);
        if (choosePortrait == null || choosePortrait.IsStatic || choosePortrait.ReturnType != typeof(void))
            throw new MissingMemberException("captured CareerSetupViewModel.ChoosePortrait(string)");
        drawName = setup.GetMethod("DrawName", Api.All, null, Type.EmptyTypes, null);
        if (drawName == null || drawName.IsStatic || drawName.ReturnType != typeof(void))
            throw new MissingMemberException("captured CareerSetupViewModel.DrawName()");
        // For the name to go with the face; missing, a new face still draws a new name.
        portrait = setup.GetField("_portrait", Api.All);
        chooseNation = setup.GetMethod("ChooseNation", Api.All, null, new[] { typeof(string) }, null);
        navyOf = setup.GetProperty("Navy", Api.All)?.GetGetMethod(true);
        if (portrait == null || portrait.FieldType != typeof(string) || navyOf == null || chooseNation == null) chooseNation = navyOf = null;
        constructor = null;
        foreach (var c in setup.GetConstructors(Api.All))
        {
            var ps = c.GetParameters();
            if (!c.IsStatic && ps.Length >= 1 && ps[0].ParameterType == definition) { constructor = c; break; }
        }
        if (constructor == null) throw new MissingMemberException("captured CareerSetupViewModel(CampaignDefinition campaign, ...)");
        definitionId = definition.GetField("id", Api.All);
        if (definitionId == null || definitionId.IsStatic || definitionId.FieldType != typeof(string))
            throw new MissingMemberException("captured CampaignDefinition.id (string)");
    }

    private static void Install()
    {
        if (installed || stopped || choosePortrait == null) return;
        installed = true;
        Api.Postfix(constructor, typeof(WorldCommanderName), nameof(Opened), HarmonyId);
        Api.Postfix(choosePortrait, typeof(WorldCommanderName), nameof(PortraitChosen), HarmonyId);
        if (chooseNation != null)
        {
            Api.Postfix(chooseNation, typeof(WorldCommanderName), nameof(NameDrawn), HarmonyId);
            Api.Postfix(drawName, typeof(WorldCommanderName), nameof(NameDrawn), HarmonyId);
        }
        Api.Log("GCO commander name installed: on the start pages of " + GcoCampaigns.WorldTitle + ", " + GcoCampaigns.NorthernFlankTitle + " and "
            + GcoCampaigns.NorthernSeaRouteTitle + ", a new face draws a new name until the name box is edited; other campaigns' start pages unchanged");
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; waiting = false;
        if (first) Api.LogFailure("GCO commander name unavailable; " + Retained, ex);
    }

    // Postfix on the constructor: remember a setup opened for a GCO campaign.
    internal static void Opened(object __instance, object __0)
    {
        try
        {
            if (__instance != null && __0 != null && GcoCampaigns.Is(definitionId.GetValue(__0) as string))
            {
                gco.Remove(__instance);
                gco.Add(__instance, null);
                NameDrawn(__instance);
            }
        }
        catch (Exception ex) { Fault(ex); }
    }

    // Postfix on ChoosePortrait: DCM's ChooseNation rule, for the face.
    internal static void PortraitChosen(object __instance)
    {
        try
        {
            if (__instance == null || !gco.TryGetValue(__instance, out _)) return;
            if (!Untouched(name.GetValue(__instance) as string, drawnName.GetValue(__instance) as string)) return;
            drawName.Invoke(__instance, null);
        }
        catch (Exception ex) { Fault(ex); }
    }

    // Postfix on DrawName and ChooseNation: draw again while the name is not
    // the face's. One draw in five or so is a woman's, so 100 draws are enough.
    internal static void NameDrawn(object __instance)
    {
        if (drawing) return;
        try
        {
            if (__instance == null || navyOf == null || !WorldCommanderWomen.Ready || !gco.TryGetValue(__instance, out _)) return;
            string face = portrait.GetValue(__instance) as string;
            if (face == null || !face.StartsWith("mod:", StringComparison.Ordinal)) return;
            bool woman = WorldCommanderWomen.IsWomansPicture(face.Substring(4));
            object navy = navyOf.Invoke(__instance, null);
            drawing = true;
            for (int i = 0; i < 100; i++)
            {
                string now = name.GetValue(__instance) as string;
                if (!Untouched(now, drawnName.GetValue(__instance) as string)) return;
                bool? hers = WorldCommanderWomen.IsWomansName(navy, now);
                if (hers == null || hers == woman) return;
                drawName.Invoke(__instance, null);
            }
        }
        catch (Exception ex) { Fault(ex); }
        finally { drawing = false; }
    }

    // DCM's own test in ChooseNation: nothing drawn yet, or the box still
    // holds the drawn name (ordinal, as string ==).
    internal static bool Untouched(string current, string drawn) => drawn == null || string.Equals(current, drawn, StringComparison.Ordinal);

    private static void Fault(Exception ex)
    {
        if (failedOnce) return;
        failedOnce = true;
        try { Api.LogFailure("GCO commander name: one pick left as Dynamic Campaign Mod made it", ex); } catch { }
    }
}
