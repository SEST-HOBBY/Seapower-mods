using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// MNO's own contacts window, strike planner and tactical map layers (owner, 27
// Dec 2026: fewer mods to depend on). Original code, written from a list of
// what such tools do and the game's own API; nothing in it comes from Contact
// Log, Coordinated Strike Tool or Better TacMap. While one of those is running,
// MNO's counterpart stays off, so a player never has two of a kind.
internal static class MnoTools
{
    private const string HarmonyId = "io.github.sest-hobby.mno-tools";
    private static string contactsOption, strikeOption, mapOption, groupOption, resupplyOption, salvoOption;
    private static MnoToolsRules.Chord contactsKey, strikeKey;
    private static KeyCode contactsCode, strikeCode;
    private static bool looked, playing, hinted, stopped, contactsOn;
    private static object session;

    internal static bool StrikeOn { get; private set; }

    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static HookPlan[] Plan(Assembly game)
    {
        var main = Api.Type(game, "SeaPower.GameMain");
        return new[]
        {
            new HookPlan(Api.Method(main, "Update", typeof(void)), typeof(MnoTools), null, nameof(AfterUpdate), null, null),
            new HookPlan(Api.Method(main, "OnDestroy", typeof(void)), typeof(MnoTools), nameof(BeforeDestroy), null, null, null)
        };
    }

    internal static void Start(Assembly game, Func<string, string, string> option)
    {
        contactsOption = option("ContactsWindow", "1"); strikeOption = option("StrikePlanner", "1"); mapOption = option("MapTools", "1"); groupOption = option("AircraftGrouping", "1"); resupplyOption = option("ResupplyMenu", "1"); salvoOption = option("SalvoSelect", "1");
        if (contactsOption == "0" && strikeOption == "0" && mapOption == "0" && groupOption == "0" && resupplyOption == "0" && salvoOption == "0") return;
        try
        {
            contactsKey = Key(option("ContactsWindowKey", "Ctrl+F6"), "ContactsWindowKey", out contactsCode);
            strikeKey = Key(option("StrikePlannerKey", "Ctrl+F8"), "StrikePlannerKey", out strikeCode);
            NativeCombatSurface.Bind();
            TacticalPicture.Bind();
            foreach (var h in Plan(game)) h.Apply(HarmonyId);
            if (mapOption != "0")
            {
                try { MapTools.Install(game); }
                catch (Exception ex) { mapOption = "0"; Api.LogFailure("map tools not installed", ex); }
            }
            if (groupOption != "0")
            {
                try { AircraftGrouping.Bind(game, AircraftGroupingRules.Reach(option("AircraftGroupingPixels", ""))); }
                catch (Exception ex) { groupOption = "0"; Api.LogFailure("aircraft groups on the map not installed", ex); }
            }
            if (strikeOption != "0")
            {
                try { StrikeMenu.Install(game); }
                catch (Exception ex) { Api.LogFailure("right-click entries of the strike planner not installed", ex); }
            }
            if (resupplyOption != "0")
            {
                try { ResupplyMenu.Install(game); }
                catch (Exception ex) { resupplyOption = "0"; Api.LogFailure("right-click resupply not installed", ex); }
            }
            if (salvoOption != "0")
            {
                try { SalvoSelect.Install(game); }
                catch (Exception ex) { salvoOption = "0"; Api.LogFailure("selecting several weapons on the map not installed", ex); }
            }
            Api.Log("contacts window, strike planner and map tools installed; each stands aside while the mod of the same kind runs");
        }
        catch (Exception ex)
        {
            stopped = true;
            Api.LogFailure("contacts window, strike planner and map tools not installed", ex);
        }
    }

    internal static MnoToolsRules.Chord Key(string text, string name, out KeyCode code)
    {
        code = KeyCode.None;
        var c = MnoToolsRules.Parse(text, k => Enum.TryParse(k, true, out KeyCode found) && found != KeyCode.None);
        if (c != null) Enum.TryParse(c.Key, true, out code);
        else if (!string.Equals(text, "none", StringComparison.OrdinalIgnoreCase)) Api.Log("[Runtime] " + name + "=" + text + " is not a key; none is used");
        return c;
    }

    // Decided at the first mission, when every mod has been loaded.
    private static void Look()
    {
        if (looked) return;
        looked = true;
        bool log = false, strike = false, map = false, group = false;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            log |= a.GetType("ContactLog.NativeWindow", false) != null;
            strike |= a.GetType("CoordinatedStrikeTool.StrikePanel", false) != null;
            map |= a.GetName().Name == "BetterTacMap";
            group |= a.GetName().Name == "SeaPowerSquadPanel";
        }
        contactsOn = MnoToolsRules.On(contactsOption, log);
        StrikeOn = MnoToolsRules.On(strikeOption, strike);
        if (!MnoToolsRules.On(mapOption, map)) mapOption = "0";
        if (!MnoToolsRules.On(groupOption, group)) groupOption = "0";
        Api.Log("contacts window " + Say(contactsOn, contactsOption, "Contact Log") + "; strike planner " + Say(StrikeOn, strikeOption, "Coordinated Strike Tool") + "; map tools " + Say(mapOption != "0", mapOption, "Better TacMap") + "; aircraft groups on the map " + Say(groupOption != "0", groupOption, "Group Manager"));
    }
    private static string Say(bool on, string option, string other) => on ? "on" : option == "0" ? "off" : "off, " + other + " is running";

    internal static bool Pressed(MnoToolsRules.Chord c, KeyCode code) =>
        c != null && Input.GetKeyDown(code) &&
        c.Ctrl == (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
        c.Shift == (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) &&
        c.Alt == (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));

    private static bool Typing => Singleton<InputHandler>.InstanceExists() && Singleton<InputHandler>.Instance.typingElement != null;

    internal static void AfterUpdate()
    {
        if (stopped) return;
        try
        {
            bool now = TacticalPicture.Playing;
            if (now && playing && !ReferenceEquals(session, TacticalPicture.Side)) End();
            if (!now) { if (playing) End(); return; }
            if (!playing) { playing = true; session = TacticalPicture.Side; Look(); }
            TacticalPicture.Watch();
            double t = Now;
            if (contactsOn || StrikeOn)
            {
                if (!Typing)
                {
                    if (contactsOn && Pressed(contactsKey, contactsCode)) ContactsWindow.Toggle();
                    if (StrikeOn && Pressed(strikeKey, strikeCode)) StrikePlanner.Toggle();
                }
                if (contactsOn) ContactsWindow.Tick(t);
                if (StrikeOn) StrikePlanner.Tick(t);
                Hint();
            }
            if (mapOption != "0") MapTools.Tick(t);
            if (groupOption != "0") AircraftGrouping.Tick(t);
            if (resupplyOption != "0") ResupplyMenu.Tick(t);
            if (salvoOption != "0") SalvoSelect.Tick(t);
        }
        catch (Exception ex)
        {
            stopped = true;
            try { ContactsWindow.Reset(); StrikePlanner.Reset(); MapTools.Reset(); AircraftGrouping.Reset(); ResupplyMenu.Reset(); SalvoSelect.Reset(); } catch { }
            Api.LogFailure("contacts window, strike planner and map tools stopped; the game goes on without them", ex);
        }
    }

    // Once a start of the game, ten seconds into its first mission.
    private static void Hint()
    {
        if (hinted || GameTime.missionElapsedTime < 10) return;
        hinted = true;
        string text = MnoToolsRules.Hint(contactsOn && contactsKey != null ? MnoToolsRules.Text(contactsKey) : null, StrikeOn && strikeKey != null ? MnoToolsRules.Text(strikeKey) : null);
        var from = TacticalPicture.Reference();
        if (text != null && from != null) Globals._mainGameViewModel.RaiseAlert(from, text);
    }

    private static void End()
    {
        playing = false;
        session = null;
        ContactsWindow.Reset();
        StrikePlanner.Reset();
        MapTools.Reset();
        AircraftGrouping.Reset();
        ResupplyMenu.Reset();
        SalvoSelect.Reset();
        TacticalPicture.Forget();
    }

    internal static void BeforeDestroy()
    {
        if (stopped || !playing) return;
        try { End(); }
        catch (Exception ex) { stopped = true; Api.LogFailure("contacts window, strike planner and map tools stopped", ex); }
    }
}
