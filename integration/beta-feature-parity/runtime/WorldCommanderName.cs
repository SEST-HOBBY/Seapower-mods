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
    private static FieldInfo name, drawnName, definitionId;
    private static MethodInfo choosePortrait, drawName;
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
        if (hashLock && DcmImages.Refusal(Api.FileSha256Hex(AnchorChain.BetaAssemblyPolicy.OriginalLocation(a)), "the GCO commander name") is string refused)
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
