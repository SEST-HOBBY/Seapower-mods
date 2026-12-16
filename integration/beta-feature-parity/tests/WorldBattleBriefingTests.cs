using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

// The photo card and chart of a Global Command Operations battle
// (runtime/WorldBattleBriefing.cs) against a reviewed Dynamic Campaign Mod
// image (1.0.4 b816459d, 1.0.5 c6b7b7b1), under Mono without Unity. Every case calls DCM's own
// MissionWriter.Write for a battle plan built from DCM's own types, into a
// temporary folder, with the pack's real gco_briefing folder; DCM's output
// before the hook is installed is the baseline every other case is compared
// with, byte for byte. Nothing here renders XAML: that the game draws the
// pages is a PC check.
//   mono WorldBattleBriefingTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <GCO campaign.json> <pack folder with gco_briefing> <another campaign.json>
static class WorldBattleBriefingTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static int checks;
    static TextWriter console;
    static StringWriter log;
    static Assembly dcm;
    static Type hook;
    static string version = "?";
    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok)
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw new Exception("FAILED: " + why);
        }
    }
    static FieldInfo Field(object value, string field)
    {
        Type t = value as Type ?? value.GetType();
        return t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field);
    }
    static object Get(object value, string field) => Field(value, field).GetValue(value is Type ? null : value);
    static void Set(object value, string field, object data) => Field(value, field).SetValue(value is Type ? null : value, data);
    static object Call(object target, string name, Type[] types, params object[] args)
    {
        Type t = target as Type ?? target.GetType();
        var m = t.GetMethod(name, All, null, types, null) ?? throw new MissingMethodException(t.FullName, name);
        try { return m.Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static int Lines(string text) => log.ToString().Split('\n').Count(l => l.Contains(text));
    static Type T(string name) => dcm.GetType(name, true);
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static object Geo(double lat, double lon) => Activator.CreateInstance(T("DynamicCampaignMod.Core.Geo.GeoPoint"), lat, lon);
    static string Sha(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
    static int Find(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i++)
        {
            int j = 0;
            while (j < needle.Length && hay[i + j] == needle[j]) j++;
            if (j == needle.Length) return i;
        }
        return -1;
    }

    // A battle as Battles.Plan leaves it, as far as MissionWriter reads it.
    sealed class Battle
    {
        internal int Id = 4107;
        internal double Lat = -12.4, Lon = 127.9;
        internal string Nation = "Australia", Ship = "ran_ddg_hobart", Aircraft = "raaf_f-35a";
        internal bool Test, NoPaper, Shown;
        internal int Estimates = 1;
    }
    static object unitKind(string name) => Enum.Parse(T("DynamicCampaignMod.Core.State.BattleUnitKind"), name);
    static object Unit(string tag, string side, string nation, string ini, string kind, double lat, double lon, string group, int groupId)
    {
        object u = New("DynamicCampaignMod.Core.State.BattleUnit");
        Set(u, "Tag", tag); Set(u, "SideId", side); Set(u, "Nation", nation); Set(u, "UnitIni", ini); Set(u, "Kind", unitKind(kind));
        Set(u, "Position", Geo(lat, lon)); Set(u, "GroupName", group); Set(u, "GroupId", groupId); Set(u, "HeadingDeg", 45.0);
        if (kind == "Aircraft") { Set(u, "AltitudeFt", 20000.0); Set(u, "MissionType", "Patrol"); }
        return u;
    }
    static object Plan(Battle b)
    {
        object eng = New("DynamicCampaignMod.Core.State.Engagement");
        Set(eng, "Id", b.Id); Set(eng, "Point", Geo(b.Lat, b.Lon)); Set(eng, "At", new DateTime(2028, 10, 14, 6, 30, 0, DateTimeKind.Utc));
        Set(eng, "PlayerSideId", "blue"); Set(eng, "EnemySideId", "red");
        var estimates = (IDictionary)Get(eng, "Estimates");
        for (int i = 0; i < b.Estimates; i++)
        {
            object e = New("DynamicCampaignMod.Core.State.EnemyEstimate");
            Set(e, "MoverId", 900 + i); Set(e, "Center", Geo(b.Lat + 0.5 + 0.3 * i, b.Lon + 0.8)); Set(e, "RadiusNm", 20.0);
            estimates.Add(900 + i, e);
        }
        if (b.Shown) Set(eng, "TheirShownAt", Geo(b.Lat + 0.4, b.Lon - 0.6));
        object plan = New("DynamicCampaignMod.Core.State.BattlePlan");
        Set(plan, "Engagement", eng); Set(plan, "TestBattle", b.Test);
        Set(plan, "Weather", weather);
        var units = (IList)Get(plan, "Units");
        units.Add(Unit("B1", "blue", b.Nation, b.Ship, "Ship", b.Lat + 0.20, b.Lon + 0.30, "TG Hobart", 1));
        units.Add(Unit("B2", "blue", b.Nation, b.Ship, "Ship", b.Lat + 0.22, b.Lon + 0.32, "TG Hobart", 1));
        units.Add(Unit("B3", "blue", b.Nation, b.Aircraft, "Aircraft", b.Lat - 0.40, b.Lon - 0.50, "Viper flight", 2));
        // The enemy's true position, well away from DCM's estimate of him.
        units.Add(Unit("R1", "red", "China", "plan_ddg_type052d", "Ship", b.Lat - 0.9, b.Lon + 1.4, "Red group", 3));
        if (!b.NoPaper)
        {
            object paper = New("DynamicCampaignMod.Core.Sim.Briefing");
            Set(paper, "From", "COMSEVENTHFLT"); Set(paper, "To", "CTG 70.1 <HOBART> & escorts"); Set(paper, "Info", "CINCPACFLT");
            Set(paper, "Subject", "Contact report \"Timor\" - enemy surface group"); Set(paper, "DateTimeGroup", "140630Z OCT 28"); Set(paper, "Closing", "Good hunting.");
            var sections = (IList)Get(paper, "Sections");
            var row = sections.GetType().GetGenericArguments()[0];
            sections.Add(Activator.CreateInstance(row, "Situation", new List<string> { "Enemy surface group reported 40 nm north-east; strength & course uncertain.", "Weather: sea state 3 < 4." }));
            sections.Add(Activator.CreateInstance(row, "Mission", new List<string> { "Find, fix and destroy. Rules of engagement: 'weapons free' on confirmed hostiles." }));
            Set(plan, "Briefing", paper);
        }
        return plan;
    }
    static object weather;

    static SortedDictionary<string, byte[]> Snapshot(string folder)
    {
        var all = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        if (Directory.Exists(folder))
            foreach (string f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                all[f.Substring(folder.Length).TrimStart('/', '\\').Replace('\\', '/')] = File.ReadAllBytes(f);
        return all;
    }
    static bool Same(SortedDictionary<string, byte[]> a, SortedDictionary<string, byte[]> b) =>
        a.Count == b.Count && a.Keys.SequenceEqual(b.Keys) && a.Keys.All(k => a[k].SequenceEqual(b[k]));
    static string folder;
    // DCM's own Write into the same, emptied folder each time, so absolute paths in the ini agree.
    static SortedDictionary<string, byte[]> Write(object plan, bool keep = false)
    {
        if (!keep && Directory.Exists(folder)) Directory.Delete(folder, true);
        var write = T("DynamicCampaignMod.Game.Battle.MissionWriter").GetMethods(All).Single(m => m.Name == "Write");
        string ini;
        // 1.0.5 added the game's language as a seventh argument; "en" is an English game.
        object[] args = write.GetParameters().Length == 7 ? new object[] { plan, "Engagement off Timor", folder, null, null, null, "en" } : new object[] { plan, "Engagement off Timor", folder, null, null, null };
        try { ini = (string)write.Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Check(ini == Path.Combine(folder, "battle_" + Get(Get(plan, "Engagement"), "Id") + ".ini"), "Write returns the battle's mission file");
        return Snapshot(folder);
    }
    static XmlDocument Xml(byte[] data)
    {
        var doc = new XmlDocument { XmlResolver = null };
        doc.LoadXml(new UTF8Encoding(false, true).GetString(data));
        return doc;
    }
    static double Num(XmlElement e, string attribute) => double.Parse(e.GetAttribute(attribute), Inv);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = typeof(SeaPower.GameMain).Assembly;
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string dir = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "SEST-WorldBattleBriefing-" + Guid.NewGuid().ToString("N"));
        try { Run(rt, game, Path.GetFullPath(args[2]), Path.GetFullPath(args[3]), Path.GetFullPath(args[4]), Path.GetFullPath(args[5]), dir); }
        finally { try { Directory.Delete(dir, true); } catch { } Console.SetOut(console); }
        // SEST_BATTLE_BRIEFING_LOG=1 prints the runtime's log lines; SEST_BATTLE_BRIEFING_KEEP=<folder> keeps one styled battle there.
        if (Environment.GetEnvironmentVariable("SEST_BATTLE_BRIEFING_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World battle briefing: " + checks + " checks passed against Dynamic Campaign Mod " + version + " MissionWriter.Write; no Unity, nothing rendered, no PC gameplay claim.");
    }

    static void Run(Assembly rt, Assembly game, string image, string gco, string pack, string other, string dir)
    {
        hook = rt.GetType("Sest.RuntimeFixes.WorldBattleBriefing", true);
        var start = new[] { typeof(Assembly), typeof(bool), typeof(string), typeof(string) };
        folder = Path.Combine(dir, "campaigns", "gco", "battles");
        Check(File.Exists(Path.Combine(pack, "gco_briefing", "manifest.json")), "The pack ships gco_briefing/manifest.json");

        // 1. Switched off: one line, nothing installed; DCM's output is the baseline.
        Call(hook, "Start", start, game, false, pack, "drawn");
        Check(Lines("battle briefing: switched off (WorldBattleBriefing=0)") == 1 && !(bool)Get(hook, "waiting") && !(bool)Get(hook, "installed"), "WorldBattleBriefing=0 logs one line, installs nothing and does not wait for Dynamic Campaign Mod");
        dcm = Assembly.LoadFrom(image);
        version = dcm.GetName().Version.ToString(3);
        var definition = T("DynamicCampaignMod.Core.Data.CampaignDefinition");
        var session = T("DynamicCampaignMod.Game.Session.CampaignSession");
        object world = Call(definition, "Load", new[] { typeof(string) }, gco), elsewhere = Call(definition, "Load", new[] { typeof(string) }, other);
        Check(((string)Get(world, "id")).StartsWith("sest.world_sandbox_2028.regional", StringComparison.Ordinal) && !((string)Get(elsewhere, "id")).StartsWith("sest.world_sandbox", StringComparison.Ordinal),
              "The shipped GCO campaign has the id the hook is limited to, and the other campaign has not");
        weather = Activator.CreateInstance(T("DynamicCampaignMod.Core.Sim.BattleWeather"), true);
        Set(session, "_definition", world);
        var battle = new Battle();
        var baseline = Write(Plan(battle));
        string iniName = "battle_4107.ini", leftName = "battle_4107_briefing/BriefingText_en.xml";
        Check(baseline.Count == 2 && baseline.ContainsKey(iniName) && baseline.ContainsKey(leftName), "Switched off, a GCO battle is DCM's two files: the mission and the text card (" + string.Join(", ", baseline.Keys) + ")");
        Check(Same(baseline, Write(Plan(battle))), "DCM writes the same battle to the same bytes twice (the baseline is stable)");
        string baseLeft = Encoding.UTF8.GetString(baseline[leftName]), baseIni = Encoding.UTF8.GetString(baseline[iniName]);
        Check(baseLeft.StartsWith("<Grid xmlns=\"" + Wpf + "\"", StringComparison.Ordinal) && baseLeft.TrimEnd().EndsWith("</Grid>", StringComparison.Ordinal) && !baseLeft.Contains("<Image"),
              "DCM's card is one text-only <Grid>");
        Check(baseIni.Contains("MissionBriefingLeftPane=" + Path.Combine(folder, "battle_4107_briefing", "BriefingText_en.xml")) && !baseIni.Contains("MissionBriefingRightPane") && !baseIni.Contains("MissionBriefingAssetsDirectory") && !baseIni.Contains("GenerateMapFromSymbols"),
              "DCM names its card as the left pane and writes no right pane, assets directory or symbol-map key");

        // 2. Switched on: bound to the inspected image only, one line.
        Check(((string)Call(hook, "Bind", new[] { typeof(Assembly) }, rt)).StartsWith("the battle briefing requires a reviewed Dynamic Campaign Mod image", StringComparison.Ordinal), "An image that is not on the reviewed list is refused");
        Call(hook, "Start", start, game, true, pack, "drawn");
        Check((bool)Get(hook, "installed") && Lines("battle briefing: installed on Dynamic Campaign Mod MissionWriter.Write") == 1 && Lines("battle briefing unavailable") == 0, "Switched on with DCM loaded, the postfix is installed with one line");

        // 3. Another campaign: untouched, said once.
        Set(session, "_definition", elsewhere);
        Check(Same(baseline, Write(Plan(battle))) && Same(baseline, Write(Plan(battle))), "A battle of another dynamic campaign is byte-identical to DCM's own output");
        Check(Lines("the campaign is not Global Command Operations") == 1, "Leaving another campaign alone is logged once, not per battle");
        Set(session, "_definition", null);
        Check(Same(baseline, Write(Plan(battle))), "With no campaign loaded the battle is DCM's own output");

        // 4. GCO: the card and the chart.
        Set(session, "_definition", world);
        var styled = Write(Plan(battle));
        string keep = Environment.GetEnvironmentVariable("SEST_BATTLE_BRIEFING_KEEP");
        if (!string.IsNullOrEmpty(keep)) foreach (var f in styled) { string to = Path.Combine(keep, f.Key); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllBytes(to, f.Value); }
        Check(Lines("battle briefing: battle 4107 at 12°24'S 127°54'E: photo hobart (the player's ran_ddg_hobart), chart ") == 1, "A styled battle logs one line naming the photo and the chart");
        Check(styled[iniName].SequenceEqual(baseline[iniName]), "The mission file is byte-identical: no ini key is added for the drawn chart");
        object manifest = Call(hook, "ParseManifest", new[] { typeof(string), typeof(string) }, File.ReadAllText(Path.Combine(pack, "gco_briefing", "manifest.json")), Path.Combine(pack, "gco_briefing"));
        object banner = ((IDictionary)Get(manifest, "Banners"))["hobart"];
        string creator = (string)Get(banner, "Creator"), licence = (string)Get(banner, "Licence"), credit = (string)Get(banner, "Credit");
        Check(creator.Length > 3 && licence.Length > 1, "The manifest's Hobart photo has a creator (" + creator + ") and a licence (" + licence + ")");
        byte[] left = styled[leftName];
        int at = Find(left, baseline[leftName]);
        Check(at > 0, "The card still holds DCM's complete card, byte for byte");
        string head = Encoding.UTF8.GetString(left, 0, at), tail = Encoding.UTF8.GetString(left, at + baseline[leftName].Length, left.Length - at - baseline[leftName].Length);
        Check(tail == "</StackPanel>" && head.StartsWith("<StackPanel xmlns=\"" + Wpf + "\"", StringComparison.Ordinal), "DCM's card is wrapped in one StackPanel and nothing follows it");
        var card = Xml(left);
        var kids = card.DocumentElement.ChildNodes.OfType<XmlElement>().ToList();
        Check(kids.Count == 3 && kids[0].LocalName == "Image" && kids[1].LocalName == "TextBlock" && kids[2].LocalName == "Grid" && kids[2].OuterXml == Xml(baseline[leftName]).DocumentElement.OuterXml,
              "The card is the photo, its credit line, then DCM's Grid unchanged");
        Check(kids[0].GetAttribute("Source") == "{Binding Assets[sest_banner_hobart]}" && kids[0].GetAttribute("Width") == "900", "The photo is bound by its file name, 900 wide as on the mission cards");
        Check(kids[1].GetAttribute("Text") == credit && credit.Contains("Photo: " + creator) && credit.Contains(" · " + licence + " · cropped") && credit.StartsWith("Hobart class. ", StringComparison.Ordinal),
              "The credit line is the photo's own label with its creator and licence: " + credit);
        string jpg = "battle_4107_briefing/sest_banner_hobart.jpg";
        Check(styled.ContainsKey(jpg) && styled[jpg][0] == 0xFF && styled[jpg][1] == 0xD8 && Sha(styled[jpg]) == (string)Get(banner, "Sha"), "The photo beside the card is the manifest's JPEG, by hash");
        var sof = Enumerable.Range(0, styled[jpg].Length - 9).First(i => styled[jpg][i] == 0xFF && styled[jpg][i + 1] == 0xC0);
        Check(styled[jpg][sof + 7] * 256 + styled[jpg][sof + 8] == 900 && styled[jpg][sof + 5] * 256 + styled[jpg][sof + 6] == 320, "The photo is a 900x320 baseline JPEG");
        // The game's own wrappers around each pane must still parse (MissionBriefViewModel.LoadBriefingPane).
        Xml(Encoding.UTF8.GetBytes("<Border xmlns=\"" + Wpf + "\"><ScrollViewer>" + Encoding.UTF8.GetString(left) + "</ScrollViewer></Border>"));

        string mapName = "battle_4107_briefing/BriefingMap_en.xml";
        Check(styled.ContainsKey(mapName), "The right pane BriefingMap_en.xml is written into the battle's briefing folder");
        Xml(Encoding.UTF8.GetBytes("<Grid xmlns=\"" + Wpf + "\" ClipToBounds=\"True\">" + Encoding.UTF8.GetString(styled[mapName]) + "</Grid>"));
        var map = Xml(styled[mapName]);
        var chart = CheckChart(map, styled, "battle_4107_briefing/", 2, 1, "CONTACT REPORT \"TIMOR\" - ENEMY SURFACE GROUP", "SEST GCO  |  2028-10-14 0630  |  12°24'S 127°54'E");
        Check(styled.Count == 6, "A styled battle is six files: mission, card, photo, chart, locator, chart page (" + string.Join(", ", styled.Keys) + ")");
        // Geometry: the ship group is north-east of the aircraft; the estimate is north-east of both; the true enemy position is not marked.
        var own = chart.Own; var red = chart.Enemy;
        Check(own[0][0] > own[1][0] && own[0][1] < own[1][1] && red[0][0] > own[0][0] && red[0][1] < own[0][1], "Markers lie as the positions do: the ships north-east of the aircraft, the reported enemy north-east of the ships");
        double perNm = chart.Bar / chart.BarNm;
        Check(Math.Abs(red[0][2] - 20 * perNm) < 0.03 * 20 * perNm + 0.2, "The reported area's radius is DCM's 20 nm on the chart's own scale bar (" + red[0][2].ToString("0.0", Inv) + " against " + (20 * perNm).ToString("0.0", Inv) + ")");
        double dx = (own[0][0] - own[1][0]) / perNm, dy = (own[1][1] - own[0][1]) / perNm;
        Check(Math.Abs(dy - 0.61 * 60) < 2.5 && Math.Abs(dx - 0.81 * 60 * Math.Cos(12.4 * Math.PI / 180)) < 4, "The two groups are 36.6 nm apart north-south and 47 nm east-west on the chart (" + dy.ToString("0.0", Inv) + ", " + dx.ToString("0.0", Inv) + ")");
        Check(Enumerable.Range(0, own.Count).All(i => Math.Abs(own[i][0] - (own[0][0] + (1.4 - 0.31) * 60 * Math.Cos(12.4 * Math.PI / 180) * perNm)) > 5 || Math.Abs(own[i][1] - (own[0][1] + (0.21 + 0.9) * 60 * perNm)) > 5) &&
              red.All(r => Math.Abs(r[1] - (own[0][1] + (0.21 + 0.9) * 60 * perNm)) > 20), "Nothing is drawn at the enemy unit's true position");
        Check(Encoding.UTF8.GetString(styled[mapName]).IndexOf("Red group", StringComparison.OrdinalIgnoreCase) < 0 && Encoding.UTF8.GetString(styled[mapName]).IndexOf("type052d", StringComparison.OrdinalIgnoreCase) < 0, "The chart names no enemy unit or group");

        // 5. The same battle again: the same bytes (nothing left over, nothing random).
        Check(Same(styled, Write(Plan(battle))), "Writing the battle again gives the same six files");
        Check(Same(styled, Write(Plan(battle), true)), "Writing it over the previous pass (a battle replayed under the same id) gives the same six files");
        // GCO: Northern Flank 2028 is cut from GCO and shares its pack and photographs; the
        // original World Sandbox draft (legacy_campaigns, same id stem) is not one of them.
        string gcoId = (string)Get(world, "id");
        Set(world, "id", "sest.world_sandbox_2028.northern_flank");
        Check(Same(styled, Write(Plan(battle))), "A battle of GCO: Northern Flank 2028 gets the same six files as the same battle in GCO");
        Set(world, "id", "sest.world_sandbox_2028");
        Check(Same(baseline, Write(Plan(battle))), "A battle of the original World Sandbox draft is byte-identical to DCM's own output");
        Set(world, "id", gcoId);

        // 6. No credited photo for the units: the navy's pool; no pool: text only, chart still.
        var pooled = Write(Plan(new Battle { Ship = "sest_no_such_ship", Aircraft = "sest_no_such_aircraft" }));
        string poolPhoto = pooled.Keys.Single(k => k.EndsWith(".jpg", StringComparison.Ordinal));
        var pool = (IList)((IDictionary)Get(manifest, "Pools"))["Australia"];
        Check(pool.Contains(Path.GetFileNameWithoutExtension(poolPhoto).Substring("sest_banner_".Length)) && Lines("no unit in the battle has a credited photo; from the Australia pool") == 1, "With no photo for any unit the card takes one from the player's navy's pool: " + poolPhoto);
        var plain = Write(Plan(new Battle { Ship = "sest_no_such_ship", Aircraft = "sest_no_such_aircraft", Nation = "Vietnam" }), true);
        Check(plain[leftName].SequenceEqual(baseline[leftName]) && !plain.Keys.Any(k => k.EndsWith(".jpg", StringComparison.Ordinal)),
              "With no credited photo and no pool the card is DCM's own, byte for byte, and the pooled photo of the pass before is gone");
        Check(plain.ContainsKey(mapName) && plain.Count == 5 && Lines("no photo (no unit in the battle has a credited photo and Vietnam has no pool), chart ") == 1, "The chart is still drawn for a battle with no photo");

        // 7. Faults: DCM's output, byte for byte, one line each.
        string good = (string)Get(hook, "packRoot");
        int faults = 0;
        Action<string, Action<string>> fault = (what, spoil) =>
        {
            string copy = Path.Combine(dir, "pack-" + faults);
            Directory.CreateDirectory(Path.Combine(copy, "gco_briefing"));
            foreach (string f in Directory.GetFiles(Path.Combine(pack, "gco_briefing"))) File.Copy(f, Path.Combine(copy, "gco_briefing", Path.GetFileName(f)));
            spoil(Path.Combine(copy, "gco_briefing"));
            Set(hook, "packRoot", copy);
            Check(Same(baseline, Write(Plan(battle))), what + ": the battle is DCM's own output, byte for byte");
            Check(Lines("battle briefing unavailable for this battle; Dynamic Campaign Mod's own battle briefing retained") == ++faults, what + ": one log line");
            Check(Same(baseline, Write(Plan(battle), true)) && Lines("battle briefing unavailable for this battle") == ++faults, what + ": the same over a folder already written");
            Directory.Delete(copy, true);
        };
        fault("The manifest missing", g => File.Delete(Path.Combine(g, "manifest.json")));
        fault("The manifest cut short", g => File.WriteAllText(Path.Combine(g, "manifest.json"), File.ReadAllText(Path.Combine(g, "manifest.json")).Substring(0, 5000)));
        fault("The photo container missing", g => File.Delete(Path.Combine(g, "banners.bin")));
        fault("The photo container damaged", g => { byte[] b = File.ReadAllBytes(Path.Combine(g, "banners.bin")); for (int i = 0; i < b.Length; i += 997) b[i] ^= 0x55; File.WriteAllBytes(Path.Combine(g, "banners.bin"), b); });
        fault("The chart container cut short", g => File.WriteAllBytes(Path.Combine(g, "charts.bin"), new byte[4096]));
        fault("A photo with no licence in the manifest", g => File.WriteAllText(Path.Combine(g, "manifest.json"), File.ReadAllText(Path.Combine(g, "manifest.json")).Replace("\"licence\": \"" + licence + "\"", "\"licence\": \"\"")));
        fault("A picture path outside the folder", g => File.WriteAllText(Path.Combine(g, "manifest.json"), File.ReadAllText(Path.Combine(g, "manifest.json")).Replace("\"bannerFile\": \"banners.bin\"", "\"bannerFile\": \"../banners.bin\"")));
        Set(hook, "packRoot", good);
        // A stale styled folder, then a fault: last time's chart is not shown for this battle.
        Write(Plan(battle));
        Set(hook, "packRoot", Path.Combine(dir, "nowhere"));
        Check(Same(baseline, Write(Plan(battle), true)) && Lines("battle briefing unavailable for this battle") == ++faults, "A fault over a folder styled by an earlier pass leaves DCM's output only");
        Set(hook, "packRoot", good);
        // A card that is not DCM's Grid is not wrapped. (The postfix is called directly on a folder DCM wrote.)
        var plan7 = Plan(battle);
        Write(plan7);
        File.WriteAllText(Path.Combine(folder, "battle_4107_briefing", "BriefingText_en.xml"), "<Grid xmlns=\"" + Wpf + "\"><TextBlock Text=\"a\"></Grid>");
        var before = Snapshot(folder);
        Call(hook, "AfterWrite", new[] { typeof(object), typeof(string), typeof(string), typeof(string) }, plan7, "t", folder, Path.Combine(folder, iniName));
        var after = Snapshot(folder);
        Check(after.Count == 2 && after[iniName].SequenceEqual(before[iniName]) && after[leftName].SequenceEqual(before[leftName]) && Lines("battle briefing unavailable for this battle") == ++faults,
              "A card that is not well-formed is left as found, and the earlier pass's photo and chart are not left beside it");
        Call(hook, "AfterWrite", new[] { typeof(object), typeof(string), typeof(string), typeof(string) }, "not a plan", null, null, null);
        Check(Lines("battle briefing unavailable for this battle") == ++faults, "The postfix swallows even a wrong argument: an exception there would cancel the battle");

        // 8. Battle AI test battles and battles without a paper are DCM's.
        Check(Same(baseline, Write(Plan(new Battle { Test = true }))) && Lines("battle 4107 is a Battle AI test battle") == 1, "A Battle AI test battle is left as DCM writes it");
        var bare = Write(Plan(new Battle { NoPaper = true }));
        Check(bare.Count == 1 && Lines("battle 4107 has no briefing paper") == 1, "A battle without a briefing paper gets no folder and no files");

        // 9. The ends of the campaign box: 88.6N, 78.5S, both sides of the 100W / 258E seam, the date line.
        var ends = new[] { new[] { 88.6, 40.0 }, new[] { -78.5, 170.0 }, new[] { 10.0, -99.8 }, new[] { 10.0, 257.8 }, new[] { 55.0, 257.9 }, new[] { -30.0, 179.9 }, new[] { 0.0, 0.0 }, new[] { 51.9, -30.0 }, new[] { 52.1, -30.0 }, new[] { 72.0, 20.0 } };
        var used = new HashSet<string>();
        foreach (var p in ends)
        {
            var far = Write(Plan(new Battle { Id = 77, Lat = p[0], Lon = p[1], Estimates = 3 }));
            string where = p[0].ToString(Inv) + ", " + p[1].ToString(Inv);
            Check(far.ContainsKey("battle_77_briefing/BriefingMap_en.xml"), "A battle at " + where + " has a chart");
            var c = CheckChart(Xml(far["battle_77_briefing/BriefingMap_en.xml"]), far, "battle_77_briefing/", 2, 3, null, null);
            used.Add(c.Tile);
            Check(c.Own[0][1] < c.Own[1][1], "At " + where + " the group to the north is drawn above the group to the south (north is up at the battle)");
        }
        Check(used.Count >= 8 && used.Any(t => t.StartsWith("pN_", StringComparison.Ordinal)) && used.Any(t => t.StartsWith("pS_", StringComparison.Ordinal)) && used.Any(t => t.StartsWith("e", StringComparison.Ordinal)),
              "Those battles use equatorial, north-polar and south-polar charts: " + string.Join(" ", used.OrderBy(t => t, StringComparer.Ordinal)));
        // No estimate: DCM's shown position of the enemy; neither: own forces only.
        var shownOnly = CheckChart(Xml(Write(Plan(new Battle { Estimates = 0, Shown = true }))[mapName]), null, null, 2, 1, null, null);
        Check(shownOnly.Enemy[0][0] < shownOnly.Own[0][0], "With no estimate the enemy is marked where DCM shows him (TheirShownAt), here to the west");
        CheckChart(Xml(Write(Plan(new Battle { Estimates = 0 }))[mapName]), null, null, 2, 0, null, null);

        // Numbers and names the chart page could not carry: a position that is not a number is left
        // off, and a name opening with "{" is plain text, not a markup extension.
        var odd = Plan(battle);
        ((IList)Get(odd, "Units")).Add(Unit("B4", "blue", "Australia", "ran_ddg_hobart", "Ship", double.NaN, 127.9, "Lost group", 4));
        ((IList)Get(odd, "Units")).Add(Unit("B5", "blue", "Australia", "ran_ddg_hobart", "Ship", -12.3, 128.4, "{Binding Title}", 5));
        string oddMap = Encoding.UTF8.GetString(Write(odd)[mapName]);
        Check(!oddMap.Contains("NaN") && !oddMap.Contains("Infinity") && !oddMap.Contains("LOST GROUP") && oddMap.Contains("Text=\"{}{BINDING TITLE}\"") && !oddMap.Contains("Text=\"{B"),
              "A unit with no usable position is not drawn, and a group name in braces is escaped as text");

        // 10. WorldBattleBriefingChart=symbols and =off.
        Set(hook, "chartMode", "symbols");
        var symbols = Write(Plan(battle));
        string ini = Encoding.UTF8.GetString(symbols[iniName]), key = "MissionBriefingGenerateMapFromSymbols=True" + Environment.NewLine;
        int keyAt = ini.IndexOf(key, StringComparison.Ordinal);
        Check(keyAt > 0 && ini.Remove(keyAt, key.Length) == baseIni && ini.Substring(0, keyAt).EndsWith("BriefingText_en.xml" + Environment.NewLine, StringComparison.Ordinal) && !symbols.ContainsKey(mapName) && symbols.Count == 3,
              "symbols: the one key follows DCM's left-pane line, the rest of the mission file is DCM's, and no chart page is written");
        Set(hook, "chartMode", "off");
        var none = Write(Plan(battle));
        Check(none.Count == 3 && none[iniName].SequenceEqual(baseline[iniName]) && none[leftName].SequenceEqual(styled[leftName]), "off: the photo card only");
        Set(hook, "chartMode", "drawn");
        Check(Lines("battle briefing unavailable;") == 0, "No branch reported the hook itself as unavailable");
    }

    sealed class ChartFacts { internal List<double[]> Own = new List<double[]>(), Enemy = new List<double[]>(); internal double Bar, BarNm; internal string Tile; }

    // The chart page: well-formed, only elements the game's own pages use, every mark inside the picture.
    static ChartFacts CheckChart(XmlDocument map, SortedDictionary<string, byte[]> files, string prefix, int ownGroups, int enemyAreas, string title, string stamp)
    {
        var facts = new ChartFacts();
        var root = map.DocumentElement;
        var allowed = new HashSet<string> { "Viewbox", "Grid", "Canvas", "Image", "Border", "TextBlock", "Ellipse", "StackPanel" };
        var attributes = new HashSet<string> { "xmlns", "xmlns:x", "Margin", "HorizontalAlignment", "VerticalAlignment", "Width", "Height", "ClipToBounds", "Source", "Canvas.Left", "Canvas.Top", "Background", "Padding",
            "FontSize", "FontWeight", "Foreground", "Text", "Fill", "Stroke", "StrokeThickness", "MaxWidth", "Orientation", "BorderBrush", "BorderThickness" };
        foreach (XmlElement e in map.SelectNodes("//*"))
        {
            Check(allowed.Contains(e.LocalName) && e.NamespaceURI == Wpf, "The chart page uses only elements vanilla briefing pages use: " + e.Name);
            foreach (XmlAttribute a in e.Attributes) Check(attributes.Contains(a.Name), "The chart page uses only plain attributes: " + e.Name + " " + a.Name);
        }
        Check(root.LocalName == "Viewbox" && root.ChildNodes.Count == 1 && root.FirstChild.LocalName == "Grid" && ((XmlElement)root.FirstChild).GetAttribute("ClipToBounds") == "True", "The page is a Viewbox over one clipped Grid");
        var canvas = (XmlElement)root.FirstChild.FirstChild;
        Check(canvas.LocalName == "Canvas" && Num(canvas, "Width") == 1095 && Num(canvas, "Height") == 662, "The canvas is the mission charts' 1095x662");
        var kids = canvas.ChildNodes.OfType<XmlElement>().ToList();
        var images = map.SelectNodes("//*[local-name()='Image']").OfType<XmlElement>().ToList();
        Check(images.Count == 2 && kids[0] == images[0] && images[0].GetAttribute("Source").StartsWith("{Binding Assets[sest_gco_", StringComparison.Ordinal) && images[1].GetAttribute("Source") == "{Binding Assets[sest_gco_locator]}",
              "The page shows the base chart first and the locator, both bound by file name");
        facts.Tile = images[0].GetAttribute("Source").Substring("{Binding Assets[sest_gco_".Length).TrimEnd('}', ']');
        double w = Num(images[0], "Width"), h = Num(images[0], "Height"), l = Num(images[0], "Canvas.Left"), t = Num(images[0], "Canvas.Top");
        Check(w >= 1095 && w <= 3 * 1095 + 0.5 && Math.Abs(w / h - 1095.0 / 662.0) < 0.002 && l <= 0 && t <= 0 && l + w >= 1095 - 0.2 && t + h >= 662 - 0.2, "The base chart is enlarged one to three times, in proportion, and covers the whole canvas");
        if (files != null)
        {
            byte[] png = files[prefix + "sest_gco_" + facts.Tile + ".png"], loc = files[prefix + "sest_gco_locator.png"];
            Func<byte[], int, int> be = (d, i) => (d[i] << 24) | (d[i + 1] << 16) | (d[i + 2] << 8) | d[i + 3];
            Check(png[0] == 0x89 && png[1] == 0x50 && be(png, 16) == 2192 && be(png, 20) == 1328 && loc[1] == 0x50 && be(loc, 16) == 720 && be(loc, 20) == 360, "The chart is a 2192x1328 PNG and the locator a 720x360 PNG, beside the page");
            Check(files.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).Select(k => Path.GetFileNameWithoutExtension(k)).Where(s => s.StartsWith("sest_", StringComparison.Ordinal)).Distinct().Count() ==
                  files.Keys.Count(k => k.StartsWith(prefix + "sest_", StringComparison.Ordinal)), "No two pictures in the folder share a file name without its extension (the game keys them by it)");
        }
        foreach (var e in kids.Where(k => k.LocalName == "Ellipse"))
        {
            double d = Num(e, "Width"), x = Num(e, "Canvas.Left") + d / 2, y = Num(e, "Canvas.Top") + Num(e, "Height") / 2;
            Check(d == Num(e, "Height") && x >= 8 && x <= 1095 - 8 && y >= 8 && y <= 662 - 8, "Every mark's centre is inside the picture: " + x.ToString(Inv) + ", " + y.ToString(Inv));
            if (e.GetAttribute("Fill") == "#FF4FB3FF") facts.Own.Add(new[] { x, y, d / 2 });
            else { Check(e.GetAttribute("Stroke") == "#FFFF5A4F", "A mark is the player's blue or the reported enemy's red"); facts.Enemy.Add(new[] { x, y, d / 2 }); }
        }
        Check(facts.Own.Count == ownGroups && facts.Enemy.Count == enemyAreas, "The chart marks " + ownGroups + " own groups and " + enemyAreas + " reported enemy areas (" + facts.Own.Count + ", " + facts.Enemy.Count + ")");
        foreach (var e in kids.Where(k => k.HasAttribute("Canvas.Left")))
            Check(Num(e, "Canvas.Left") > -3 * 1095 && Num(e, "Canvas.Left") <= 1095 && Num(e, "Canvas.Top") <= 662, "Everything placed on the canvas has finite coordinates");
        var texts = map.SelectNodes("//*[local-name()='TextBlock']").OfType<XmlElement>().Select(e => e.GetAttribute("Text")).ToList();
        Check(texts.Contains("Own forces") && texts.Contains("Reported enemy") == (enemyAreas > 0) && texts.Count(x => x == "REPORTED ENEMY") == Math.Min(3, enemyAreas), "The legend lists own forces, and the reported enemy when there is one");
        Check(texts.Any(x => x.StartsWith("TG HOBART", StringComparison.Ordinal)) && texts.Any(x => x.StartsWith("VIPER FLIGHT", StringComparison.Ordinal)), "Each own group is labelled with its name");
        string scale = texts.Single(x => x.EndsWith(" NM", StringComparison.Ordinal));
        facts.BarNm = double.Parse(scale.Substring(0, scale.Length - 3), Inv);
        var bar = map.SelectNodes("//*[local-name()='Border'][@Height='3']").OfType<XmlElement>().Single();
        facts.Bar = Num(bar, "Width");
        Check(facts.Bar > 20 && facts.Bar <= 171 && new[] { 10.0, 25, 50, 100, 200 }.Contains(facts.BarNm), "The scale bar is a round distance of a readable length: " + scale + ", " + facts.Bar.ToString(Inv));
        if (title != null) Check(texts[texts.IndexOf(title) + 1] == stamp, "The title block is the order's subject, then series, time and position: " + string.Join(" / ", texts.Take(8)));
        return facts;
    }
}

namespace SeaPower
{
    // Stand-in for the game's GameMain: Start hooks its Update as the fallback.
    public class GameMain
    {
        public static int Updates;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Update() { Updates++; }
    }
}
