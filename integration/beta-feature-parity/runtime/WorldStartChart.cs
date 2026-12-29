using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// GCO only: base names on the Career start chart no longer print over each
// other (owner's screenshot, 16 Dec 2026: Karlskrona over Ronneby, Taranto
// over its neighbours). Dynamic Campaign Mod 1.0.5 draws the chosen start's
// eight nearest bases of the side (CareerSetupViewModel.ShowBrief, nearest
// first) on a 1000 x 690 chart framed round ALL of the navy's starts, with
// no overlap check: a world-wide navy's chart is small-scale, so near bases
// share a spot. After DCM fills its list, a nearer base keeps its name; a
// later one whose name would cross a kept name or square, or the chosen
// start's own label, keeps its square without the name; a square that would
// lie on a kept square or name, or on that label, is left out. The start
// pins are drawn above all of it and are not obstacles. Only DCM's own list
// is changed, by replacing its items, so DCM's chart, pins and bindings are
// untouched; another campaign's chart is never changed.
// [Runtime] WorldStartChart=0 leaves DCM's chart as it is.
internal static class WorldStartChart
{
    private const string HarmonyId = "io.github.sest-hobby.world-start-chart";
    private const string Retained = "Dynamic Campaign Mod's own start chart retained";
    // CareerSetup.xaml: a base is a 12 px square at (Left, Top) and its name a
    // TextBlock at (Left + 17, Top - 3), FontSize 15; the chosen start's name
    // is centred under its 24 px pin, 240 wide at (pin - 108, pin + 62),
    // FontSize 18 bold. Widths are estimated a little wide on purpose.
    internal const double Square = 12, NameDx = 17, NameDy = -3, NameHeight = 20, NamePerChar = 8.4;
    internal const double Pin = 24, PinNameDy = 62, PinNameHeight = 24, PinNamePerChar = 11, PinNameMost = 240;
    internal const int Keep = 0, Unnamed = 1, Dropped = 2;

    private static MethodInfo showBrief;
    private static FieldInfo campaign, definitionId;
    private static PropertyInfo bases, pins, baseLeft, baseTop, baseName, pinLeft, pinTop, pinName, pinSelected;
    private static Type chartBase;
    private static bool stopped, reported;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, "GCO start chart", Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        if (first) Api.LogFailure("GCO start chart labels unavailable; " + Retained, ex);
    }

    // Reviewed or fitting image only (DcmAttach.Refusal); every member is checked before anything is patched.
    internal static void Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO start chart labels") is string refused) throw new InvalidOperationException(refused);
        var view = a.GetType("DynamicCampaignMod.UI.Start.CareerSetupViewModel", true);
        var definition = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        chartBase = a.GetType("DynamicCampaignMod.UI.Start.ChartBase", true);
        var pin = a.GetType("DynamicCampaignMod.UI.Start.StartPin", true);
        showBrief = view.GetMethod("ShowBrief", Api.All, null, Type.EmptyTypes, null);
        if (showBrief == null || showBrief.IsStatic || showBrief.ReturnType != typeof(void)) throw new MissingMemberException("captured CareerSetupViewModel.ShowBrief()");
        campaign = view.GetField("_campaign", Api.All);
        definitionId = definition.GetField("id", Api.All);
        bases = view.GetProperty("ChartBases", Api.All);
        pins = view.GetProperty("Pins", Api.All);
        if (campaign?.FieldType != definition || definitionId?.FieldType != typeof(string) ||
            bases?.PropertyType != typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(chartBase) ||
            pins?.PropertyType != typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(pin))
            throw new MissingMemberException("captured CareerSetupViewModel._campaign, ChartBases and Pins");
        baseLeft = Settable(chartBase, "Left", typeof(double));
        baseTop = Settable(chartBase, "Top", typeof(double));
        baseName = Settable(chartBase, "Name", typeof(string));
        pinLeft = Settable(pin, "Left", typeof(double));
        pinTop = Settable(pin, "Top", typeof(double));
        pinName = Settable(pin, "Name", typeof(string));
        pinSelected = Settable(pin, "Selected", typeof(bool));
        if (chartBase.GetConstructor(Type.EmptyTypes) == null) throw new MissingMemberException("captured ChartBase()");
    }

    private static PropertyInfo Settable(Type t, string name, Type type)
    {
        var p = t.GetProperty(name, Api.All);
        if (p?.PropertyType != type || p.GetGetMethod(true) == null || p.GetSetMethod(true) == null) throw new MissingMemberException(t.FullName + "." + name);
        return p;
    }

    private static void Install(Assembly a)
    {
        if (stopped) return;
        // From 1.0.7 Dynamic Campaign Mod's own start map leaves out a base
        // whose mark or name would touch another (StartTheatre.Bases): nothing
        // is lost there, so nothing is reported as unavailable.
        if (DcmImages.WithheldReason(DcmAttach.Sha(a), "the GCO start chart labels") is string reason)
        {
            stopped = true;
            Api.Log("GCO start chart labels: " + reason + " (Dynamic Campaign Mod " + DcmAttach.Version(a) + ")");
            return;
        }
        Bind(a);
        Api.Postfix(showBrief, typeof(WorldStartChart), nameof(AfterShowBrief), HarmonyId);
        Api.Log("GCO start chart installed on Dynamic Campaign Mod " + DcmAttach.Version(a) + ": base names that would print over each other are left off; other campaigns' charts unchanged");
    }

    internal static void AfterShowBrief(object __instance)
    {
        if (stopped || __instance == null) return;
        try
        {
            if (!DcmAttach.IsGco(definitionId.GetValue(campaign.GetValue(__instance)) as string)) return;
            var list = (IList)bases.GetValue(__instance, null);
            if (list == null || list.Count == 0) return;
            var items = list.Cast<object>().ToList();
            double[] chosen = null;
            foreach (var p in ((IEnumerable)pins.GetValue(__instance, null)).Cast<object>())
                if ((bool)pinSelected.GetValue(p, null))
                    chosen = new[] { (double)pinLeft.GetValue(p, null), (double)pinTop.GetValue(p, null), ((pinName.GetValue(p, null) as string) ?? "").Length };
            var fate = Declutter(items.Select(b => (double)baseLeft.GetValue(b, null)).ToArray(), items.Select(b => (double)baseTop.GetValue(b, null)).ToArray(),
                items.Select(b => (baseName.GetValue(b, null) as string) ?? "").ToArray(), chosen);
            if (fate.All(f => f == Keep)) return;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (fate[i] == Dropped) list.RemoveAt(i);
                else if (fate[i] == Unnamed)
                {
                    object plain = Activator.CreateInstance(chartBase);
                    baseLeft.SetValue(plain, baseLeft.GetValue(items[i], null), null);
                    baseTop.SetValue(plain, baseTop.GetValue(items[i], null), null);
                    baseName.SetValue(plain, "", null);
                    list[i] = plain;
                }
            }
            if (!reported)
            {
                reported = true;
                Api.Log("GCO start chart: " + fate.Count(f => f == Unnamed) + " base name(s) left off and " + fate.Count(f => f == Dropped) + " square(s) under another for the first chart that needed it");
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Per base, nearest first: Keep, Unnamed (square kept, name left off) or
    // Dropped (its square would lie on a kept one). chosen is the selected
    // start pin's Left, Top and name length, or null.
    internal static int[] Declutter(double[] left, double[] top, string[] name, double[] chosen)
    {
        var squares = new List<double[]>();
        var names = new List<double[]>();
        if (chosen != null)
        {
            double cx = chosen[0] + Pin / 2, w = Math.Min(PinNameMost, Math.Max(1, chosen[2]) * PinNamePerChar);
            squares.Add(new[] { chosen[0], chosen[1], chosen[0] + Pin, chosen[1] + Pin });
            names.Add(new[] { cx - w / 2, chosen[1] + PinNameDy, cx + w / 2, chosen[1] + PinNameDy + PinNameHeight });
        }
        var fate = new int[left.Length];
        for (int i = 0; i < left.Length; i++)
        {
            var sq = new[] { left[i], top[i], left[i] + Square, top[i] + Square };
            // The pin is drawn above the bases, so a square under it may stay.
            if (squares.Skip(chosen == null ? 0 : 1).Any(s => Overlap(s, sq, 1)) || names.Any(n => Overlap(n, sq, 0))) { fate[i] = Dropped; continue; }
            squares.Add(sq);
            if (string.IsNullOrEmpty(name[i])) continue;
            var box = new[] { left[i] + NameDx, top[i] + NameDy, left[i] + NameDx + name[i].Length * NamePerChar, top[i] + NameDy + NameHeight };
            if (names.Any(n => Overlap(n, box, 0)) || squares.Take(squares.Count - 1).Skip(chosen == null ? 0 : 1).Any(s => Overlap(s, box, 0))) { fate[i] = Unnamed; continue; }
            names.Add(box);
        }
        return fate;
    }

    // Boxes as x0, y0, x1, y1; they overlap when they share more than margin px.
    internal static bool Overlap(double[] a, double[] b, double margin) =>
        Math.Min(a[2], b[2]) - Math.Max(a[0], b[0]) > margin && Math.Min(a[3], b[3]) - Math.Max(a[1], b[1]) > margin;
}
