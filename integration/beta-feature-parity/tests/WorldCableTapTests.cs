using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

// GCO's enemy distractions and cable-tap order of 16 Dec 2026 against the
// Dynamic Campaign Mod image under review, with no Unity and nothing drawn:
// 1. The shipped GCO campaign.json through DCM's own CampaignDefinition.Load:
//    every "enemyDistractions" entry passes DCM's load checks (none is left
//    out with a load note) and the "cableTap" is the one sest-cable-taps.json
//    gives a Blue player.
// 2. CableTapSidecar.Parse on the shipped file and on broken copies.
// 3. WorldCableTap bound and its postfix installed on DCM's real Admiralty
//    constructor: an Admiralty built for a Red player's state gives that
//    state's definition the Red cable and DCM's own CableTapOrder names it;
//    a Blue state the Blue cable; a file without the player's side takes the
//    order away; a broken file or no file leaves campaign.json's cable.
static class WorldCableTapTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static StringWriter log;
    static TextWriter console;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static object Get(object value, string name)
    {
        Type t = value as Type ?? value.GetType();
        object target = value is Type ? null : value;
        var f = t.GetField(name, All);
        if (f != null) return f.GetValue(target);
        var p = t.GetProperty(name, All);
        if (p != null) return p.GetValue(target, null);
        throw new MissingMemberException(t.FullName, name);
    }
    static void Set(object value, string name, object data) => value.GetType().GetField(name, All).SetValue(value, data);
    static object Call(object value, string method, Type[] types, params object[] args)
    {
        Type type = value as Type ?? value.GetType();
        var m = type.GetMethod(method, All, null, types, null) ?? throw new MissingMethodException(type.FullName, method);
        try { return m.Invoke(value is Type ? null : value, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static int Lines(string text) => log.ToString().Split('\n').Count(l => l.Contains(text));
    static object Load(string path) => Call(T("Core.Data.CampaignDefinition"), "Load", new[] { typeof(string) }, path);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string gco = Path.GetFullPath(args[3]);
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string summary;
        try { summary = Shipped(gco) + "; " + Sidecar(gco) + "; " + Postfix(gco); }
        finally { Console.SetOut(console); }
        if (Environment.GetEnvironmentVariable("SEST_CABLE_TAP_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World cable tap and distractions: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (" + summary + "); no Unity, nothing drawn, no PC gameplay claim.");
    }

    static Dictionary<string, object> Json(string text) => (Dictionary<string, object>)Call(rt.GetType("Sest.RuntimeFixes.StormSidecar", true), "ParseJson", new[] { typeof(string) }, text);

    // 1. DCM's own loader on the shipped campaign.
    static string Shipped(string gco)
    {
        object definition = Load(gco);
        Check((string)Get(definition, "id") == "sest.world_sandbox_2028.regional", "the shipped GCO campaign loads with DCM's own loader");
        var notes = ((IEnumerable)Get(definition, "LoadNotes")).Cast<string>().ToList();
        Check(!notes.Any(n => n.Contains("enemyDistractions") || n.Contains("cableTap")), "DCM leaves out no distraction: " + string.Join(" | ", notes.Where(n => n.Contains("enemyDistractions"))));
        var raw = (List<object>)Json(File.ReadAllText(gco))["enemyDistractions"];
        var kept = ((IEnumerable)Get(definition, "enemyDistractions")).Cast<object>().ToList();
        Check(raw.Count >= 10 && kept.Count == raw.Count, "every distraction in campaign.json is kept by DCM (" + kept.Count + " of " + raw.Count + ")");
        foreach (var side in new[] { "blue", "red" })
            foreach (var kind in new[] { "feint", "demonstration" })
                Check(kept.Any(e => (string)Get(e, "side") == side && (string)Get(e, "kind") == kind), side + " makes at least one " + kind);
        var sidecar = Json(File.ReadAllText(Path.Combine(Path.GetDirectoryName(gco), "sest-cable-taps.json")));
        var blue = (Dictionary<string, object>)((Dictionary<string, object>)sidecar["taps"])["blue"];
        object cable = Get(definition, "cableTap");
        Check(cable != null && (string)Get(cable, "name") == (string)blue["name"] && (double)Get(cable, "lat") == (double)blue["lat"] && (double)Get(cable, "lon") == (double)blue["lon"],
            "campaign.json's cableTap is the Blue player's cable of sest-cable-taps.json");
        return kept.Count + " distractions kept by DCM's load checks";
    }

    static object Parse(string text, string id, out string error)
    {
        var args = new object[] { text, id, null };
        object result = rt.GetType("Sest.RuntimeFixes.CableTapSidecar", true).GetMethod("Parse", All).Invoke(null, args);
        error = (string)args[2];
        return result;
    }

    // 2. The sidecar reader.
    static string Sidecar(string gco)
    {
        string text = File.ReadAllText(Path.Combine(Path.GetDirectoryName(gco), "sest-cable-taps.json"));
        var taps = (IDictionary)Parse(text, "sest.world_sandbox_2028.regional", out string error);
        Check(taps != null && error == null && taps.Count == 2 && taps.Contains("blue") && taps.Contains("red"), "the shipped file reads: " + error);
        Check(Parse(text, "another.campaign", out error) == null && error.Contains("not another.campaign"), "a file for another campaign is refused");
        Check(Parse(text.Replace("\"sea\"", "\"seas\""), null, out error) == null && error.Contains("unknown key"), "an unknown key is refused");
        Check(Parse(text.Replace("\"lat\": 17.55", "\"lat\": 95"), null, out error) == null && error.Contains("lat"), "a latitude past the pole is refused");
        Check(Parse("[1]", null, out error) == null && error.Contains("not a JSON object"), "a JSON array is refused");
        Check(Parse("{", null, out error) == null && error.Contains("JSON"), "broken JSON is refused, not thrown");
        return "sidecar reader: 1 file read, 5 refused";
    }

    // 3. The postfix on DCM's real Admiralty constructor.
    static string Postfix(string gco)
    {
        var feature = rt.GetType("Sest.RuntimeFixes.WorldCableTap", true);
        Check((bool)Call(feature, "Bind", new[] { typeof(Assembly) }, dcm), "WorldCableTap binds the reviewed DCM image");
        Call(feature, "Install", Type.EmptyTypes);
        Check(Lines("cable tap installed") == 1, "the postfix is installed, with one log line");
        var admiralty = T("Core.Sim.Admiralty");
        var ctor = admiralty.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var types = ctor.GetParameters().Select(p => p.ParameterType).ToArray();

        object Build(object definition, string side)
        {
            object state = FormatterServices.GetUninitializedObject(T("Core.State.CampaignState"));
            Set(state, "Definition", definition);
            Set(state, "PlayerSideId", side);
            var values = new object[types.Length];
            values[0] = state;
            for (int i = 1; i < types.Length; i++)
                values[i] = types[i].IsClass && !types[i].IsAbstract && !typeof(Delegate).IsAssignableFrom(types[i]) && types[i].Namespace?.StartsWith("DynamicCampaignMod") == true
                    ? FormatterServices.GetUninitializedObject(types[i]) : null;
            return ctor.Invoke(values);
        }
        string Name(object definition) { object c = Get(definition, "cableTap"); return c == null ? null : (string)Get(c, "name"); }

        object def = Load(gco);
        object red = Build(def, "red");
        Check(Name(def) == "Okinawa-Guam", "a Red player's state gets the Red player's cable: " + Name(def));
        object cable = Get(def, "cableTap");
        Check((double)Get(cable, "lat") == 25.6 && (double)Get(cable, "lon") == 129.3 && ((string)Get(cable, "sea")) == "Philippine Sea" && ((string)Get(cable, "story")).Contains("Okinawa"),
            "every field of the Red cable is copied");
        object order = Call(red, "CableTapOrder", new[] { cable.GetType() }, cable);
        object area = Get(order, "Area");
        Check((string)Get(order, "Title") == "Tap the Okinawa-Guam cable" && (double)Get(area, "Lat") == 25.6 && (double)Get(area, "Lon") == 129.3 && (double)Get(order, "AreaNm") == 30.0,
            "DCM's own CableTapOrder names the Red cable at its place");
        Check(Lines("a red player is offered the Okinawa-Guam cable") == 1, "one log line for the Red cable");
        Build(def, "red");
        Check(Lines("a red player is offered the Okinawa-Guam cable") == 1, "a second Admiralty for the same file and side logs nothing more");
        object def2 = Load(gco);
        Build(def2, "blue");
        Check(Name(def2) == "Hainan-Paracels", "a Blue player's state gets the Blue player's cable");

        string dir = Path.Combine(Path.GetTempPath(), "sest-cable-tap-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // DCM reads files beside the campaign folders too (seaRegions): copy them.
            string pack = Path.GetDirectoryName(Path.GetDirectoryName(gco)), folder = Path.Combine(dir, "sest-cable-tap-copy");
            Directory.CreateDirectory(folder);
            foreach (string beside in Directory.GetFiles(pack)) File.Copy(beside, Path.Combine(dir, Path.GetFileName(beside)));
            string copy = Path.Combine(folder, "campaign.json"), file = Path.Combine(folder, "sest-cable-taps.json");
            File.Copy(gco, copy);
            string text = File.ReadAllText(Path.Combine(Path.GetDirectoryName(gco), "sest-cable-taps.json"));
            int red0 = text.IndexOf("  \"red\": {", StringComparison.Ordinal);
            int blueEnd = text.LastIndexOf("},", red0, StringComparison.Ordinal);
            File.WriteAllText(file, text.Substring(0, blueEnd + 1) + text.Substring(text.IndexOf("  }", red0, StringComparison.Ordinal) + 3));
            object only = Load(copy);
            Build(only, "red");
            Check(Get(only, "cableTap") == null && Lines("no cable for a red player") == 1, "a file without the player's side takes the order away");
            object onlyBlue = Load(copy);
            Build(onlyBlue, "blue");
            Check(Name(onlyBlue) == "Hainan-Paracels", "the same file still gives a Blue player the Blue cable");

            File.WriteAllText(file, "{ \"format\": \"1\" ");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
            object broken = Load(copy);
            Build(broken, "red");
            Check(Name(broken) == "Hainan-Paracels" && Lines("not used") == 1, "a broken file leaves campaign.json's cable, with one log line");

            File.Delete(file);
            object none = Load(copy);
            Build(none, "red");
            Check(Name(none) == "Hainan-Paracels", "a campaign without the file is never touched");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
        return "postfix on Admiralty(" + string.Join(", ", types.Select(t => t.Name)) + "): Red and Blue cables, side missing, broken and no file";
    }
}
