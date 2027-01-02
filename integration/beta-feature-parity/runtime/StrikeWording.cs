using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Sest.RuntimeFixes;

// A stand-off raid is fired on where it lets its missiles go, and Dynamic
// Campaign Mod's report said "shot down before they launched", which reads as
// on the runway (owner, 2 Jan 2027). The texts now name the missiles. Reports
// already written into a save keep their text. A fault leaves DCM's texts.
internal static class StrikeWording
{
    private const string HarmonyId = "io.github.sest-hobby.strike-wording";
    private const string Retained = "reports say \"before they launched\" for aircraft lost before they fired their missiles";
    private static readonly string[][] words =
    {
        new[] { " before they launched", " before they could fire their missiles" },
        new[] { "; nothing launched", "; no missile was fired" },
        new[] { " before launching.", " before firing any missiles." },
    };
    private static MethodInfo report, paper;
    private static bool installed;
    internal static int Changed;

    internal static void Start(Assembly native) => DcmAttach.When(native, "wording of strike reports", a => { if (Bind(a)) Install(); },
        ex => Api.LogFailure("strike wording unavailable; " + Retained, ex));

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "wording of strike reports") is string refused)
        {
            Api.Log("strike wording not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string name) => Api.Type(a, "DynamicCampaignMod." + name);
        report = Api.Method(D("Core.Sim.BaseStrikes"), "ShootersEngaged", typeof(string), D("Core.State.Flight"), D("Core.Sim.BaseStrikes+StrikeAim"), D("Core.Geo.GeoPoint"));
        // The sentence beside the chart of the same report.
        paper = D("Core.Sim.StrikePaper").GetMethod("Key", Api.All) ?? throw new MissingMethodException("captured StrikePaper.Key");
        return true;
    }

    internal static void Install()
    {
        if (report == null || installed) return;
        installed = true;
        Api.Hooks(report, typeof(StrikeWording), null, null, HarmonyId, null, nameof(Reword));
        Api.Hooks(paper, typeof(StrikeWording), null, null, HarmonyId, null, nameof(Reword));
        Api.Log("strike wording installed: aircraft lost at their firing point are told as shot down before they could fire (" + Changed + " texts)");
    }

    internal static IEnumerable<CodeInstruction> Reword(IEnumerable<CodeInstruction> input)
    {
        foreach (var line in input)
        {
            if (line.operand is string text)
            {
                string now = text;
                foreach (var w in words) now = now.Replace(w[0], w[1]);
                if (now != text) { line.operand = now; Changed++; }
            }
            yield return line;
        }
    }
}
