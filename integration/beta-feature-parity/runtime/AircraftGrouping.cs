using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SeaPower;
using SeapowerUI;

namespace Sest.RuntimeFixes;

// "MNO - Group aircraft when zoomed out", one entry in the tactical map's
// Layers menu (owner, 27 Dec 2026: the part of Group Manager that MNO's
// Formation Manager layout still lacked). The game can already draw a crowded
// formation as its leader's symbol with a count, once the symbols nearly
// touch. This gives flights of aircraft a longer distance for that, by handing
// their symbols a second copy of the game's symbol description
// (MapLabelDescriptors.UnitIcon) with a larger KernelReach. No method is
// hooked and the game does the joining, the count and the text itself.
//
// The Public Beta has that map feature on; the default version has it built in
// but switched off (MapFeatureManager.SolvedLabels). There the entry starts
// off, and switching it on turns the game's feature on for as long as it is.
//
// Written from the game's own code and the wish for the feature. Nothing comes
// from Group Manager, and this stands aside while that mod runs.
internal static class AircraftGrouping
{
    internal const string LayerName = "MNO_AIRCRAFT_GROUPS", Text = "MNO - Group aircraft when zoomed out";
    private const double Every = 0.25;

    private static FieldInfo iconLabel;
    private static MethodInfo setDescriptor;
    private static MapLabelDescriptor wide;
    private static object layer;
    private static bool on, stopped, turnedOn;
    private static double next;
    private static int tries;
    private static readonly HashSet<MapLabelCandidate> widened = new HashSet<MapLabelCandidate>(), seen = new HashSet<MapLabelCandidate>();

    internal static void Bind(Assembly game, float reach)
    {
        TacticalMapHost.Bind(game);
        iconLabel = typeof(MapUnitViewModel).GetField("IconLabel", Api.All);
        if (iconLabel == null || iconLabel.FieldType != typeof(MapLabelCandidate)) throw new MissingFieldException("MapUnitViewModel.IconLabel : MapLabelCandidate");
        setDescriptor = typeof(MapLabelCandidate).GetProperty("Descriptor", Api.All)?.GetSetMethod(true);
        if (setDescriptor == null) throw new MissingMethodException("MapLabelCandidate.set_Descriptor");
        wide = Copy(MapLabelDescriptors.UnitIcon, reach);
    }

    internal static MapLabelDescriptor Copy(MapLabelDescriptor from, float reach)
    {
        var d = new MapLabelDescriptor
        {
            AnchorRadius = from.AnchorRadius, PreferredSide = from.PreferredSide, Policy = from.Policy, Compose = from.Compose, MinPixels = from.MinPixels,
            KernelReach = Math.Max(from.KernelReach, reach), ConnectorTemplate = from.ConnectorTemplate, ConnectorTemplateKey = from.ConnectorTemplateKey,
            ConnectorCeilingLayer = from.ConnectorCeilingLayer, IsIcon = from.IsIcon
        };
        d.Lines.AddRange(from.Lines);
        return d;
    }

    private static string ChoiceFile => Path.Combine(MnoWindow.Folder, "map-aircraft-groups.txt");

    internal static void Tick(double now)
    {
        if (stopped || now < next) return;
        next = now + Every;
        try
        {
            if (layer == null && !Entry(now)) return;
            bool wanted = TacticalMapHost.Visible(layer);
            if (wanted != on)
            {
                on = wanted;
                try { Directory.CreateDirectory(MnoWindow.Folder); File.WriteAllText(ChoiceFile, on ? "1" : "0"); }
                catch (Exception ex) { Api.LogFailure("aircraft groups: the choice stays in memory", ex); }
            }
            Feature(on);
            seen.Clear();
            var formations = Globals._mainGameViewModel?.Map?.MapKnownUnits?.Formations;
            if (on && formations != null)
                foreach (var f in formations) Look(f);
            // Those that left a flight, or whose flight is open now.
            widened.RemoveWhere(l => { if (seen.Contains(l)) return false; Give(l, MapLabelDescriptors.UnitIcon); return true; });
        }
        catch (Exception ex)
        {
            stopped = true;
            try { Restore(); } catch { }
            Api.LogFailure("aircraft groups on the map stopped; the game's own symbols stay", ex);
        }
    }

    private static bool Entry(double now)
    {
        try
        {
            string saved = null;
            try { if (File.Exists(ChoiceFile)) saved = File.ReadAllText(ChoiceFile); }
            catch (Exception ex) { Api.LogFailure("aircraft groups: the saved choice could not be read", ex); }
            on = AircraftGroupingRules.Choice(saved, MapDisplayState.Tactical.Features.SolvedLabels.Enabled);
            layer = TacticalMapHost.EnsureLayer(LayerName, Text, MapTools.FirstNumber + 3, out _, on);
            return true;
        }
        catch (Exception) { if (++tries >= 5) throw; next = now + 2; return false; }
    }

    private static void Feature(bool needed)
    {
        var feature = MapDisplayState.Tactical.Features.SolvedLabels;
        if (needed && !turnedOn && !feature.Enabled) { feature.Enabled = true; turnedOn = true; }
        else if (!needed && turnedOn) { feature.Enabled = false; turnedOn = false; }
    }

    private static void Look(MapFormationViewModel f)
    {
        var units = f?.AllUnits;
        if (units == null) return;
        var leader = f.Formation?.LeaderStation?.UnitObject;
        bool air = true, wingman = false;
        foreach (var u in units)
        {
            var o = u?.Unit?.BaseObject;
            if (o == null || !o.IsAirUnit) { air = false; break; }
            wingman |= u.Selected && !ReferenceEquals(o, leader);
        }
        if (!AircraftGroupingRules.Wide(on, units.Count, air, wingman)) return;
        foreach (var u in units)
            if (iconLabel.GetValue(u) is MapLabelCandidate l)
            {
                seen.Add(l);
                if (widened.Add(l)) Give(l, wide);
            }
    }

    private static void Give(MapLabelCandidate l, MapLabelDescriptor d) => setDescriptor.Invoke(l, new object[] { d });

    private static void Restore()
    {
        foreach (var l in widened) Give(l, MapLabelDescriptors.UnitIcon);
        widened.Clear();
        seen.Clear();
        Feature(false);
    }

    internal static void Reset()
    {
        if (setDescriptor == null) return;
        Restore();
        next = 0;
    }
}
