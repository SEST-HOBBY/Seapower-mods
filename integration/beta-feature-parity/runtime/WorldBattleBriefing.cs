using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using AnchorChain;

namespace Sest.RuntimeFixes;

// GCO and its Northern Flank only (GcoCampaigns): a generated battle opens
// with the briefing screen of the
// hand-built missions (owner, 29 Nov 2026): a real, credited photograph above
// Dynamic Campaign Mod's own order on the left, and a drawn chart on the right.
//
// DCM 1.0.4 writes each battle when it is fought. MissionWriter.Write(plan,
// title, folder, ...) creates <folder>/battle_<id>.ini and, when the plan has
// a Briefing, <folder>/battle_<id>_briefing/BriefingText_en.xml: one <Grid>
// of text from BriefingPaper.Body. It names that file as
// MissionBriefingLeftPane in [Language_en] and writes no right pane. The game
// mounts the sibling "<mission>_briefing" folder as missions/_briefing, loads
// every *.png / *.jpg in it under its file name ({Binding Assets[<stem>]}),
// and shows missions/_briefing/BriefingMap_en.xml on the right when that file
// exists (MissionBriefViewModel.ResolvePanes, LoadAssets).
//
// So this is a postfix on Write that only adds files to that folder and
// rewrites the one text file, for a battle of these campaigns and no other:
//   * the banner: the photograph gco_briefing/manifest.json names for the
//     first of the player's own ships, submarines or aircraft that has one,
//     else one from the player's navy's pool, else none. Its caption is the
//     manifest's credit line: the photo's own label, creator and licence.
//   * BriefingText_en.xml becomes a StackPanel of that Image, the caption
//     and then DCM's file, byte for byte.
//   * the chart: the base chart in which the battle lies furthest from an
//     edge, enlarged up to three times about the battle, under a Canvas with
//     the title, date and position, the player's groups, DCM's own estimates
//     of the enemy (Engagement.Estimates, else TheirShownAt: never a true
//     enemy position), a scale bar, a legend and a world locator.
// Everything is prepared and checked in memory first; the files are then
// written with DCM's text file last, and on any fault whatever was written is
// removed and DCM's file put back, so the battle opens exactly as DCM wrote
// it. The markup uses only elements and attributes that vanilla briefing
// files or SEST's shipped ones already use. No ini key is needed, and none is
// written unless WorldBattleBriefingChart=symbols asks for the game's own
// symbol map instead of the drawn chart.
internal static class WorldBattleBriefing
{
    private const string HarmonyId = "io.github.sest-hobby.world-battle-briefing";
    private const string WriterType = "DynamicCampaignMod.Game.Battle.MissionWriter";
    private const string Retained = "Dynamic Campaign Mod's own battle briefing retained";
    internal const string Xmlns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    internal const string LeftFile = "BriefingText_en.xml", MapFile = "BriefingMap_en.xml";
    internal const string SymbolsKey = "MissionBriefingGenerateMapFromSymbols=True", LeftKey = "MissionBriefingLeftPane=";
    // briefing_maps.py's colours.
    private const string Friend = "#FF4FB3FF", Hostile = "#FFFF5A4F", HostileFill = "#2EFF5A4F", Text = "#FFE8EEF2", Muted = "#FF9FB2C2", Box = "#FFFFD54A", Panel = "#C0162838";
    private const double MaxZoom = 3.0, FitNm = 300.0;
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static bool waiting, stopped, installed, otherSaid;
    private static double nextBind;
    private static string packRoot, chartMode = "drawn";
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    private static PropertyInfo definition;
    private static FieldInfo definitionId, planEngagement, planTest, planUnits, planBriefing, engId, engPoint, engAt, engPlayer, engEstimates, engShown,
        unitSide, unitAllied, unitNation, unitIni, unitKind, unitPosition, unitGroup, estCentre, estRadius, geoLat, geoLon, briefSubject, briefDtg;
    private static MethodInfo write;
    private static Manifest manifest;
    private static string manifestStamp;

    // As WorldCommanderBook.Start: now if DCM is loaded, else when its
    // assembly loads, with GameMain.Update every 2 s as the fallback.
    internal static void Start(Assembly native, bool enabled, string pack, string chart)
    {
        if (!enabled)
        {
            Api.Log("battle briefing: switched off (WorldBattleBriefing=0); " + Retained);
            return;
        }
        packRoot = pack;
        chart = (chart ?? "").Trim().ToLowerInvariant();
        if (chart != "drawn" && chart != "symbols" && chart != "off")
        {
            Api.Log("battle briefing: [Runtime] WorldBattleBriefingChart=" + chart + " is not drawn, symbols or off; drawn is used");
            chart = "drawn";
        }
        chartMode = chart;
        try
        {
            if (TryBind()) return;
            waiting = true;
            Api.Log("battle briefing: Dynamic Campaign Mod is not loaded; nothing installed, and it is installed when the mod loads");
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldBattleBriefing), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType(WriterType, false) != null) { nextBind = 0; Poll(); }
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
        var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetType(WriterType, false) != null);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        string refused = Bind(a);
        if (refused != null)
        {
            stopped = true;
            Api.Log("battle briefing: not installed: " + refused + "; " + Retained);
            return true;
        }
        if (!installed)
        {
            Api.Postfix(write, typeof(WorldBattleBriefing), nameof(AfterWrite), HarmonyId);
            installed = true;
            Api.Log("battle briefing: installed on Dynamic Campaign Mod MissionWriter.Write; Global Command Operations battles get a credited photo card and a chart (" + chartMode + "), other campaigns are untouched");
        }
        return true;
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; waiting = false;
        if (first) Api.LogFailure("battle briefing unavailable; " + Retained, ex);
    }

    // Hash-locked; every member and every literal this relies on is checked
    // before anything is patched. Returns why not, or null when bound.
    internal static string Bind(Assembly a)
    {
        if (DcmImages.Refusal(Api.FileSha256Hex(BetaAssemblyPolicy.OriginalLocation(a)), "the battle briefing") is string refused)
            return refused;
        Type T(string name) => a.GetType(name, false);
        Type plan = T("DynamicCampaignMod.Core.State.BattlePlan"), eng = T("DynamicCampaignMod.Core.State.Engagement"), unit = T("DynamicCampaignMod.Core.State.BattleUnit"),
             brief = T("DynamicCampaignMod.Core.Sim.Briefing"), geo = T("DynamicCampaignMod.Core.Geo.GeoPoint"), est = T("DynamicCampaignMod.Core.State.EnemyEstimate"),
             kind = T("DynamicCampaignMod.Core.State.BattleUnitKind"), writer = T(WriterType), paper = T("DynamicCampaignMod.Core.Sim.BriefingPaper"),
             session = T("DynamicCampaignMod.Game.Session.CampaignSession");
        if (plan == null || eng == null || unit == null || brief == null || geo == null || est == null || kind == null || writer == null || paper == null || session == null)
            return "the battle plan, briefing and mission writer types are not as captured";
        var w = writer.GetMethods(Api.All).Where(m => m.Name == "Write").ToArray();
        var p = w.Length == 1 ? w[0].GetParameters() : null;
        // 1.0.5 added a trailing "string language" (the game's language; DCM
        // still writes BriefingText_en.xml and copies [Language_en] for
        // another language). The postfix reads the first three and the result.
        if (p == null || !w[0].IsStatic || w[0].ReturnType != typeof(string) || p[0].ParameterType != plan || p[0].Name != "plan" ||
            !(p.Length == 6 || p.Length == 7 && p[6].ParameterType == typeof(string) && p[6].Name == "language") ||
            p[1].ParameterType != typeof(string) || p[1].Name != "title" || p[2].ParameterType != typeof(string) || p[2].Name != "folder")
            return "MissionWriter.Write(BattlePlan plan, string title, string folder, ...) is not as captured";
        var text = writer.GetMethods(Api.All).Where(m => m.Name == "Text" && m.ReturnType == typeof(string)).ToArray();
        var body = paper.GetMethod("Body", Api.All, null, new[] { brief, typeof(string) }, null);
        if (text.Length != 1 || body?.ReturnType != typeof(string) || !body.IsStatic)
            return "MissionWriter.Text and BriefingPaper.Body(Briefing, string) are not as captured";
        // The file names, the folder and the ini key Write produces.
        var said = Literals(w[0]);
        if (!said.Contains("battle_{0}.ini") || !said.Contains("battle_{0}_briefing") || !said.Contains(LeftFile) || !said.Contains("{StaticResource Font.Size.Header}") ||
            !Literals(text[0]).Contains(LeftKey) || !Literals(text[0]).Contains("[Language_en]") || !Literals(body).Any(s => s.StartsWith("<Grid xmlns=", StringComparison.Ordinal)))
            return "MissionWriter.Write no longer writes battle_<id>.ini, battle_<id>_briefing/" + LeftFile + " and " + LeftKey + " as captured";
        FieldInfo F(Type t, string name, Type type) { var f = t.GetField(name, Api.All); return f != null && !f.IsStatic && (type == null || f.FieldType == type) ? f : null; }
        planEngagement = F(plan, "Engagement", eng); planTest = F(plan, "TestBattle", typeof(bool)); planUnits = F(plan, "Units", typeof(List<>).MakeGenericType(unit)); planBriefing = F(plan, "Briefing", brief);
        engId = F(eng, "Id", typeof(int)); engPoint = F(eng, "Point", geo); engAt = F(eng, "At", typeof(DateTime)); engPlayer = F(eng, "PlayerSideId", typeof(string));
        engEstimates = F(eng, "Estimates", typeof(Dictionary<,>).MakeGenericType(typeof(int), est)); engShown = F(eng, "TheirShownAt", typeof(Nullable<>).MakeGenericType(geo));
        unitSide = F(unit, "SideId", typeof(string)); unitAllied = F(unit, "Allied", typeof(bool)); unitNation = F(unit, "Nation", typeof(string)); unitIni = F(unit, "UnitIni", typeof(string));
        unitKind = F(unit, "Kind", kind); unitPosition = F(unit, "Position", geo); unitGroup = F(unit, "GroupName", typeof(string));
        estCentre = F(est, "Center", geo); estRadius = F(est, "RadiusNm", typeof(double));
        geoLat = F(geo, "Lat", typeof(double)); geoLon = F(geo, "Lon", typeof(double));
        briefSubject = F(brief, "Subject", typeof(string)); briefDtg = F(brief, "DateTimeGroup", typeof(string));
        if (new[] { planEngagement, planTest, planUnits, planBriefing, engId, engPoint, engAt, engPlayer, engEstimates, engShown, unitSide, unitAllied, unitNation, unitIni, unitKind,
                    unitPosition, unitGroup, estCentre, estRadius, geoLat, geoLon, briefSubject, briefDtg }.Any(f => f == null) || !geo.IsValueType ||
            !Enum.GetNames(kind).SequenceEqual(new[] { "Ship", "Submarine", "Aircraft", "Land", "Field" }))
            return "the BattlePlan, Engagement, BattleUnit, EnemyEstimate, GeoPoint and Briefing fields are not as captured";
        definition = session.GetProperty("Definition", Api.All);
        definitionId = definition?.PropertyType.GetField("id", Api.All);
        if (definition?.GetGetMethod(true)?.IsStatic != true || definitionId?.FieldType != typeof(string))
            return "CampaignSession.Definition and its id are not as captured";
        write = w[0];
        return null;
    }

    // Every string literal a method loads (ldstr, 0x72 and a 0x70 token).
    private static HashSet<string> Literals(MethodInfo method)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        byte[] il = method.GetMethodBody()?.GetILAsByteArray() ?? new byte[0];
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != 0x72 || il[i + 4] != 0x70) continue;
            try { found.Add(method.Module.ResolveString(BitConverter.ToInt32(il, i + 1))); } catch { }
        }
        return found;
    }

    // Postfix on MissionWriter.Write. Never throws: an exception here would
    // reach CampaignUI.PlayBattle's "mission not written" and cancel the battle.
    internal static void AfterWrite(object __0, string __1, string __2, string __result)
    {
        try
        {
            string line = Apply(__0, __1, __2, __result);
            if (line != null) Api.Log("battle briefing: " + line);
        }
        catch (Exception ex)
        {
            try { Api.LogFailure("battle briefing unavailable for this battle; " + Retained, ex); } catch { }
        }
        // A3: read-only check that no helicopter sits in an Aircraft section
        // (BattleAirSections.cs). Its own fault boundary; GCO campaigns only.
        try
        {
            if (write != null && GcoCampaigns.Is(CampaignId()))
                foreach (string line in BattleAirSections.Check(__result)) Api.Log(line);
        }
        catch (Exception ex)
        {
            try { Api.LogFailure("battle air section check unavailable for this battle", ex); } catch { }
        }
    }

    private static string CampaignId()
    {
        var current = definition?.GetValue(null, null);
        return current == null ? null : definitionId.GetValue(current) as string;
    }

    // The one line that says what was done; null when there is nothing to say
    // (another campaign, after the first time). Throws only after putting
    // everything back as Write left it.
    internal static string Apply(object plan, string title, string folder, string ini)
    {
        if (plan == null || write == null) return null;
        var current = definition.GetValue(null, null);
        string id = current == null ? null : definitionId.GetValue(current) as string;
        if (!GcoCampaigns.Is(id))
        {
            if (otherSaid) return null;
            otherSaid = true;
            return "the campaign is not Global Command Operations; its battles are left exactly as Dynamic Campaign Mod writes them (said once)";
        }
        object eng = planEngagement.GetValue(plan);
        if (eng == null) return "the battle has no engagement; " + Retained;
        int battle = (int)engId.GetValue(eng);
        string dir = Path.Combine(folder, "battle_" + battle.ToString(Inv) + "_briefing"), left = Path.Combine(dir, LeftFile);
        // A battle fought again under the same id: last time's additions go first,
        // so a text-only or failed pass cannot show the previous battle's chart.
        Sweep(dir);
        if ((bool)planTest.GetValue(plan)) return "battle " + battle + " is a Battle AI test battle; " + Retained;
        object brief = planBriefing.GetValue(plan);
        if (brief == null || !File.Exists(left)) return "battle " + battle + " has no briefing paper; " + Retained;
        if (string.IsNullOrEmpty(ini) || !File.Exists(ini)) throw new FileNotFoundException("the battle's mission file is missing", ini);
        byte[] original = File.ReadAllBytes(left);
        string body = Utf8.GetString(original);
        if (!body.StartsWith("<Grid ", StringComparison.Ordinal) || !body.TrimEnd().EndsWith("</Grid>", StringComparison.Ordinal) || !WellFormed(body))
            throw new InvalidDataException(LeftFile + " is not the single <Grid> Dynamic Campaign Mod writes");
        var m = LoadManifest();
        if (m.Campaign != GcoCampaigns.World)
            throw new InvalidDataException("gco_briefing/manifest.json is for another campaign");

        // Read once: the player's own units, DCM's estimates of the enemy.
        string player = engPlayer.GetValue(eng) as string;
        var own = new List<Unit>();
        foreach (object u in (IEnumerable)planUnits.GetValue(plan) ?? new object[0])
        {
            if (u == null || !string.Equals(unitSide.GetValue(u) as string, player, StringComparison.Ordinal)) continue;
            object at = unitPosition.GetValue(u);
            if (!Finite((double)geoLat.GetValue(at), (double)geoLon.GetValue(at))) continue;   // a number the chart page could not carry
            own.Add(new Unit { Ini = (unitIni.GetValue(u) as string ?? "").Trim().ToLowerInvariant(), Nation = unitNation.GetValue(u) as string ?? "", Allied = (bool)unitAllied.GetValue(u),
                               Kind = Convert.ToInt32(unitKind.GetValue(u), Inv), Group = unitGroup.GetValue(u) as string ?? "", Lat = (double)geoLat.GetValue(at), Lon = (double)geoLon.GetValue(at) });
        }
        object point = engPoint.GetValue(eng);
        double lat = (double)geoLat.GetValue(point), lon = (double)geoLon.GetValue(point);
        var enemy = new List<double[]>();
        foreach (object e in ((IDictionary)engEstimates.GetValue(eng))?.Values ?? (ICollection)new object[0])
        {
            if (e == null) continue;
            object c = estCentre.GetValue(e);
            if (!Finite((double)geoLat.GetValue(c), (double)geoLon.GetValue(c), (double)estRadius.GetValue(e))) continue;
            enemy.Add(new[] { (double)geoLat.GetValue(c), (double)geoLon.GetValue(c), (double)estRadius.GetValue(e) });
        }
        object shown = engShown.GetValue(eng);
        if (enemy.Count == 0 && shown != null && Finite((double)geoLat.GetValue(shown), (double)geoLon.GetValue(shown))) enemy.Add(new[] { (double)geoLat.GetValue(shown), (double)geoLon.GetValue(shown), 0.0 });

        var files = new List<KeyValuePair<string, byte[]>>();
        string said;
        // Left card.
        byte[] card = null;
        Banner banner = ChooseBanner(m, own, battle, out string why);
        if (banner != null)
        {
            files.Add(new KeyValuePair<string, byte[]>(Path.Combine(dir, banner.Stem + ".jpg"), ReadBlob(m.BannerFile, banner.At, banner.Size, banner.Sha, 0xFF, 0xD8)));
            string head = "<StackPanel " + Xmlns + "><Image Source=\"{Binding Assets[" + banner.Stem + "]}\" Width=\"" + m.BannerWidth.ToString(Inv) + "\" HorizontalAlignment=\"Left\"/>" +
                          "<TextBlock FontSize=\"12\" Opacity=\"0.7\" TextWrapping=\"Wrap\" Margin=\"0,6,0,12\" Text=\"" + E(banner.Credit) + "\"/>";
            card = Utf8.GetBytes(head).Concat(original).Concat(Utf8.GetBytes("</StackPanel>")).ToArray();
            if (!WellFormed(Utf8.GetString(card))) throw new InvalidDataException("the photo card is not well-formed");
            said = "photo " + banner.Id + " (" + why + ")";
        }
        else said = "no photo (" + why + ")";
        // Right pane.
        byte[] iniOriginal = null, iniNew = null;
        if (chartMode == "drawn")
        {
            Tile tile = BestTile(m, lat, lon);
            if (tile == null) said += ", no chart (no base chart holds " + Position(lat, lon) + ")";
            else
            {
                string subject = briefSubject.GetValue(brief) as string;
                string map = Chart(m, tile, string.IsNullOrWhiteSpace(subject) ? title : subject, (DateTime)engAt.GetValue(eng), lat, lon, own, enemy, out string counts);
                if (!WellFormed(map) || map.Contains("=\"NaN\"") || map.Contains("Infinity\"")) throw new InvalidDataException("the chart overlay is not well-formed");
                files.Add(new KeyValuePair<string, byte[]>(Path.Combine(dir, "sest_gco_" + tile.Id + ".png"), ReadBlob(m.ChartFile, tile.At, tile.Size, tile.Sha, 0x89, 0x50)));
                files.Add(new KeyValuePair<string, byte[]>(Path.Combine(dir, "sest_gco_locator.png"), ReadBlob(m.ChartFile, m.Locator.At, m.Locator.Size, m.Locator.Sha, 0x89, 0x50)));
                files.Add(new KeyValuePair<string, byte[]>(Path.Combine(dir, MapFile), Utf8.GetBytes(map)));
                said += ", chart " + tile.Id + " (" + counts + ")";
            }
        }
        else if (chartMode == "symbols")
        {
            iniOriginal = File.ReadAllBytes(ini);
            iniNew = WithSymbols(iniOriginal);
            said += iniNew == null ? ", no map (the mission file has no single " + LeftKey + " line)" : ", the game's own symbol map (WorldBattleBriefingChart=symbols)";
        }
        else said += ", no chart (WorldBattleBriefingChart=off)";

        // Commit: new files first, DCM's own files last; anything written is taken back on a fault.
        var written = new List<string>();
        bool cardWritten = false, iniWritten = false;
        try
        {
            foreach (var file in files)
            {
                if (File.Exists(file.Key)) throw new IOException(Path.GetFileName(file.Key) + " is already in the battle's briefing folder");
                written.Add(file.Key);
                File.WriteAllBytes(file.Key, file.Value);
            }
            if (iniNew != null) { iniWritten = true; File.WriteAllBytes(ini, iniNew); }
            if (card != null) { cardWritten = true; File.WriteAllBytes(left, card); }
        }
        catch
        {
            foreach (string path in written) try { File.Delete(path); } catch { }
            if (iniWritten) try { File.WriteAllBytes(ini, iniOriginal); } catch { }
            if (cardWritten) try { File.WriteAllBytes(left, original); } catch { }
            throw;
        }
        return "battle " + battle + " at " + Position(lat, lon) + ": " + said + "; Dynamic Campaign Mod's order follows unchanged";
    }

    // Removes only what an earlier pass of this class put in the folder.
    private static void Sweep(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, "sest_banner_*.jpg").Concat(Directory.GetFiles(dir, "sest_gco_*.png"))) File.Delete(f);
            string map = Path.Combine(dir, MapFile);
            if (File.Exists(map) && File.ReadAllText(map).Contains("{Binding Assets[sest_gco_")) File.Delete(map);
        }
        catch { }
    }

    internal static byte[] WithSymbols(byte[] ini)
    {
        string text = Utf8.GetString(ini);
        int at = text.IndexOf("\n" + LeftKey, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf("\n" + LeftKey, at + 1, StringComparison.Ordinal) >= 0 || text.Contains("MissionBriefingGenerateMapFromSymbols")) return null;
        int end = text.IndexOf('\n', at + 1);
        if (end < 0) return null;
        string eol = end > 0 && text[end - 1] == '\r' ? "\r\n" : "\n";
        return Utf8.GetBytes(text.Substring(0, end + 1) + SymbolsKey + eol + text.Substring(end + 1));
    }

    // --- the photograph -------------------------------------------------------

    private sealed class Unit { internal string Ini, Nation, Group; internal bool Allied; internal int Kind; internal double Lat, Lon; }
    internal sealed class Banner { internal string Id, Stem, Credit, Creator, Licence; internal long At; internal int Size; internal string Sha; }

    // The player's own ships and submarines first, then aircraft, then the
    // same for allied units under the player's side; then the navy's pool.
    private static Banner ChooseBanner(Manifest m, List<Unit> own, int battle, out string why)
    {
        foreach (var u in own.Where(u => u.Kind <= 2).OrderBy(u => u.Allied).ThenBy(u => u.Kind == 2))
            if (m.Units.TryGetValue(u.Ini, out string hit) && m.Banners.TryGetValue(hit, out Banner b))
            {
                why = "the player's " + u.Ini;
                return b;
            }
        string nation = own.Where(u => !u.Allied && u.Nation.Length > 0).GroupBy(u => u.Nation, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();
        if (nation != null && m.Pools.TryGetValue(nation, out List<string> pool) && pool.Count > 0 && m.Banners.TryGetValue(pool[Math.Abs(battle % pool.Count)], out Banner p))
        {
            why = "no unit in the battle has a credited photo; from the " + nation + " pool";
            return p;
        }
        why = "no unit in the battle has a credited photo" + (nation == null ? "" : " and " + nation + " has no pool");
        return null;
    }

    // --- the chart ------------------------------------------------------------

    internal sealed class Tile
    {
        internal string Id, Sha; internal bool Polar; internal long At; internal int Size;
        internal double W, E, S, N, Clon, Pole, Lon0, Ppd, Cx, Cy;
    }

    // briefing chart pixel of a position: build_battle_briefings.to_pixel.
    internal static void Project(Tile t, int pw, int ph, double lat, double lon, out double x, out double y)
    {
        if (!t.Polar)
        {
            lon = t.Clon + (Mod(lon - t.Clon + 180.0, 360.0) - 180.0);
            x = (lon - t.W) / (t.E - t.W) * pw;
            y = (t.N - lat) / (t.N - t.S) * ph;
            return;
        }
        double th = (lon - t.Lon0) * Math.PI / 180.0, r = t.Ppd * (90.0 - t.Pole * lat);
        x = t.Cx + r * Math.Sin(th);
        y = t.Cy + t.Pole * r * Math.Cos(th);
    }

    private static double Mod(double a, double n) => a - n * Math.Floor(a / n);

    // The chart in which the position is furthest from every edge.
    internal static Tile BestTile(Manifest m, double lat, double lon)
    {
        Tile best = null;
        double margin = -1;
        if (double.IsNaN(lat) || double.IsNaN(lon) || double.IsInfinity(lat) || double.IsInfinity(lon)) return null;
        foreach (var t in m.Tiles)
        {
            if (!t.Polar ? lat < t.S || lat > t.N : t.Pole * lat < 30) continue;
            Project(t, m.PixelW, m.PixelH, lat, lon, out double x, out double y);
            double d = Math.Min(Math.Min(x, m.PixelW - x), Math.Min(y, m.PixelH - y));
            if (d >= 0 && d > margin) { margin = d; best = t; }
        }
        return best;
    }

    private static string N(double v) => Math.Round(v, 1).ToString("0.#", Inv);
    // An attribute value that opens with "{" is a markup extension to a XAML
    // reader; "{}" before it makes it plain text.
    private static string E(string s) { s = SecurityElement.Escape(s ?? "") ?? ""; return s.StartsWith("{", StringComparison.Ordinal) ? "{}" + s : s; }
    private static bool Finite(params double[] values) => values.All(v => !double.IsNaN(v) && !double.IsInfinity(v));
    private static string Clip(string s, int n) { s = (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(); return s.Length > n ? s.Substring(0, n - 1).TrimEnd() + "." : s; }

    internal static string Position(double lat, double lon)
    {
        lon = Mod(lon + 180.0, 360.0) - 180.0;
        string D(double v, string pos, string neg, string width)
        {
            double a = Math.Abs(v);
            int d = (int)Math.Floor(a), mnt = (int)Math.Round((a - d) * 60.0);
            if (mnt == 60) { d++; mnt = 0; }
            return d.ToString(width, Inv) + "\u00b0" + mnt.ToString("00", Inv) + "'" + (v < 0 ? neg : pos);
        }
        return D(lat, "N", "S", "00") + " " + D(lon, "E", "W", "000");
    }

    // The right pane: the base chart enlarged about the battle, and the
    // battle's own marks over it. Canvas units throughout.
    internal static string Chart(Manifest m, Tile tile, string title, DateTime at, double lat, double lon, IEnumerable own, List<double[]> enemy, out string counts)
    {
        double cw = m.CanvasW, ch = m.CanvasH, k = cw / m.PixelW;
        double perNm = m.PixelH / m.DegreesHigh / 60.0 * k;            // canvas units per nautical mile at zoom 1
        void At(double la, double lo, out double x, out double y) { Project(tile, m.PixelW, m.PixelH, la, lo, out x, out y); x *= k; y *= k; }
        At(lat, lon, out double bx, out double by);
        // What the view must hold: the battle, and everything of either side within FitNm of it.
        double x0 = bx, x1 = bx, y0 = by, y1 = by, reach = FitNm * perNm;
        void Fit(double x, double y, double r)
        {
            if (Math.Abs(x - bx) > reach || Math.Abs(y - by) > reach) return;
            x0 = Math.Min(x0, x - r); x1 = Math.Max(x1, x + r); y0 = Math.Min(y0, y - r); y1 = Math.Max(y1, y + r);
        }
        var groups = new List<Group>();
        foreach (Unit u in own)
        {
            if (u.Kind > 2 && u.Kind != 3) continue;                    // a field is the base's, not a unit to mark
            At(u.Lat, u.Lon, out double x, out double y);
            string name = u.Group.Length > 0 ? u.Group : u.Ini;
            var g = groups.FirstOrDefault(o => o.Name == name);
            if (g == null) groups.Add(g = new Group { Name = name });
            g.X += x; g.Y += y; g.Count++;
        }
        foreach (var g in groups) { g.X /= g.Count; g.Y /= g.Count; Fit(g.X, g.Y, 0); }
        var areas = new List<double[]>();
        foreach (var e in enemy.Take(12))
        {
            At(e[0], e[1], out double x, out double y);
            areas.Add(new[] { x, y, e[2] * perNm });
            Fit(x, y, Math.Min(e[2] * perNm, reach / 2));
        }
        double zoom = Math.Max(1.0, Math.Min(MaxZoom, Math.Min(cw * 0.62 / Math.Max(x1 - x0, 1), ch * 0.56 / Math.Max(y1 - y0, 1))));
        double ox = Math.Max(0, Math.Min(cw * (zoom - 1), (x0 + x1) / 2 * zoom - cw / 2)), oy = Math.Max(0, Math.Min(ch * (zoom - 1), (y0 + y1) / 2 * zoom - ch / 2));
        bool In(double x, double y, double pad) => x >= pad && x <= cw - pad && y >= pad && y <= ch - pad;

        var s = new StringBuilder();
        s.Append("<Viewbox ").Append(Xmlns).Append(" Margin=\"12\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\">")
         .Append("<Grid Width=\"").Append(N(cw)).Append("\" Height=\"").Append(N(ch)).Append("\" ClipToBounds=\"True\">")
         .Append("<Canvas Width=\"").Append(N(cw)).Append("\" Height=\"").Append(N(ch)).Append("\">")
         .Append("<Image Source=\"{Binding Assets[sest_gco_").Append(tile.Id).Append("]}\" Canvas.Left=\"").Append(N(-ox)).Append("\" Canvas.Top=\"").Append(N(-oy))
         .Append("\" Width=\"").Append(N(cw * zoom)).Append("\" Height=\"").Append(N(ch * zoom)).Append("\"/>");
        void Label(double x, double y, string text, string colour, int size, bool bold)
        {
            s.Append("<Border Canvas.Left=\"").Append(N(x)).Append("\" Canvas.Top=\"").Append(N(y)).Append("\" Background=\"").Append(Panel).Append("\" Padding=\"3,0,3,1\"><TextBlock FontSize=\"")
             .Append(size.ToString(Inv)).Append("\" ").Append(bold ? "FontWeight=\"Bold\" " : "").Append("Foreground=\"").Append(colour).Append("\" Text=\"").Append(E(text)).Append("\"/></Border>");
        }
        // The enemy as DCM estimates him: an area, never a pin on a true position.
        int areasDrawn = 0;
        foreach (var a in areas)
        {
            double x = a[0] * zoom - ox, y = a[1] * zoom - oy, r = Math.Max(10, Math.Min(a[2] * zoom, ch * 0.45));
            if (!In(x, y, 8)) continue;
            s.Append("<Ellipse Canvas.Left=\"").Append(N(x - r)).Append("\" Canvas.Top=\"").Append(N(y - r)).Append("\" Width=\"").Append(N(2 * r)).Append("\" Height=\"").Append(N(2 * r))
             .Append("\" Fill=\"").Append(HostileFill).Append("\" Stroke=\"").Append(Hostile).Append("\" StrokeThickness=\"2\"/>");
            if (areasDrawn++ < 3) Label(Math.Max(8, Math.Min(cw - 150, x - 58)), Math.Max(8, Math.Min(ch - 26, y + Math.Min(r, 60) + 3)), "REPORTED ENEMY", Hostile, 12, true);
        }
        // The player's groups, one mark and one label each.
        int marked = 0, off = 0;
        var taken = new List<double[]>();
        foreach (var g in groups.Take(40))
        {
            double x = g.X * zoom - ox, y = g.Y * zoom - oy;
            if (!In(x, y, 8)) { off++; continue; }
            marked++;
            s.Append("<Ellipse Canvas.Left=\"").Append(N(x - 6)).Append("\" Canvas.Top=\"").Append(N(y - 6)).Append("\" Width=\"12\" Height=\"12\" Fill=\"").Append(Friend)
             .Append("\" Stroke=\"#FFFFFFFF\" StrokeThickness=\"1.5\"/>");
            string text = Clip(g.Name, 30).ToUpperInvariant() + (g.Count > 1 ? " x" + g.Count.ToString(Inv) : "");
            double lx = x + 10, ly = y - 9, wide = 8 + text.Length * 7.5;
            if (lx + wide > cw - 8) lx = x - 10 - wide;
            if (lx < 8) continue;
            for (int tries = 0; tries < 4 && taken.Any(o => Math.Abs(o[1] - ly) < 17 && lx < o[0] + o[2] && o[0] < lx + wide); tries++) ly += 17;
            if (ly > ch - 26 || taken.Any(o => Math.Abs(o[1] - ly) < 17 && lx < o[0] + o[2] && o[0] < lx + wide)) continue;
            taken.Add(new[] { lx, ly, wide });
            Label(lx, ly, text, Friend, 12, true);
        }
        off += Math.Max(0, groups.Count - 40);
        // Title block, as the mission charts: the order's subject, then series, time and position.
        s.Append("<Border Canvas.Left=\"12\" Canvas.Top=\"10\" MaxWidth=\"800\" Background=\"").Append(Panel).Append("\" Padding=\"8,4,8,6\"><StackPanel>")
         .Append("<TextBlock FontSize=\"22\" FontWeight=\"Bold\" Foreground=\"").Append(Text).Append("\" Text=\"").Append(E(Clip(title, 60).ToUpperInvariant())).Append("\"/>")
         .Append("<TextBlock FontSize=\"13\" Foreground=\"").Append(Muted).Append("\" Text=\"").Append(E("SEST GCO  |  " + at.ToString("yyyy-MM-dd HHmm", Inv) + "  |  " + Position(lat, lon))).Append("\"/>");
        if (off > 0)
            s.Append("<TextBlock FontSize=\"12\" Foreground=\"").Append(Friend).Append("\" Text=\"").Append(E("OFF CHART: " + off.ToString(Inv) + (off == 1 ? " own group" : " own groups"))).Append("\"/>");
        s.Append("</StackPanel></Border>");
        // Scale bar: the chart's own scale times the enlargement.
        int nm = new[] { 200, 100, 50, 25, 10 }.First(v => v * perNm * zoom <= 170 || v == 10);
        double bar = nm * perNm * zoom;
        s.Append("<Border Canvas.Left=\"12\" Canvas.Top=\"").Append(N(ch - 46)).Append("\" Background=\"").Append(Panel).Append("\" Padding=\"8,3,8,6\"><StackPanel>")
         .Append("<TextBlock FontSize=\"12\" Foreground=\"").Append(Text).Append("\" HorizontalAlignment=\"Center\" Text=\"").Append(nm.ToString(Inv)).Append(" NM\"/>")
         .Append("<Border Width=\"").Append(N(bar)).Append("\" Height=\"3\" Background=\"").Append(Text).Append("\"/></StackPanel></Border>");
        // Legend.
        s.Append("<Border Canvas.Left=\"").Append(N(cw - 172)).Append("\" Canvas.Top=\"").Append(N(ch - (areas.Count > 0 ? 58 : 36))).Append("\" Width=\"160\" Background=\"").Append(Panel).Append("\" Padding=\"8,4,8,4\"><StackPanel>")
         .Append("<StackPanel Orientation=\"Horizontal\"><Ellipse Width=\"10\" Height=\"10\" Fill=\"").Append(Friend).Append("\" Margin=\"0,0,8,0\" VerticalAlignment=\"Center\"/><TextBlock FontSize=\"12\" Foreground=\"").Append(Text).Append("\" Text=\"Own forces\"/></StackPanel>");
        if (areas.Count > 0)
            s.Append("<StackPanel Orientation=\"Horizontal\"><Ellipse Width=\"10\" Height=\"10\" Stroke=\"").Append(Hostile).Append("\" StrokeThickness=\"2\" Margin=\"0,0,8,0\" VerticalAlignment=\"Center\"/><TextBlock FontSize=\"12\" Foreground=\"").Append(Text).Append("\" Text=\"Reported enemy\"/></StackPanel>");
        s.Append("</StackPanel></Border>");
        // Locator: the campaign's world, with this chart's view boxed.
        double lw = 240, lh = lw * (m.Locator.N - m.Locator.S) / (m.Locator.E - m.Locator.W), lx0 = cw - 12 - lw, ly0 = 12;
        double wrapped = m.Locator.W + Mod(lon - m.Locator.W, 360.0);
        double viewDeg = m.DegreesHigh / zoom, bh = Math.Max(6, viewDeg / (m.Locator.N - m.Locator.S) * lh);
        double bw = Math.Max(6, Math.Min(60, viewDeg * cw / ch / Math.Max(0.1, Math.Cos(lat * Math.PI / 180.0)) / (m.Locator.E - m.Locator.W) * lw));
        double px = lx0 + (wrapped - m.Locator.W) / (m.Locator.E - m.Locator.W) * lw, py = ly0 + (m.Locator.N - lat) / (m.Locator.N - m.Locator.S) * lh;
        s.Append("<Border Canvas.Left=\"").Append(N(lx0 - 2)).Append("\" Canvas.Top=\"").Append(N(ly0 - 2)).Append("\" BorderBrush=\"#FFFFFFFF\" BorderThickness=\"2\"><Image Source=\"{Binding Assets[sest_gco_locator]}\" Width=\"")
         .Append(N(lw)).Append("\" Height=\"").Append(N(lh)).Append("\"/></Border>")
         .Append("<Border Canvas.Left=\"").Append(N(Math.Max(lx0, Math.Min(lx0 + lw - bw, px - bw / 2)))).Append("\" Canvas.Top=\"").Append(N(Math.Max(ly0, Math.Min(ly0 + lh - bh, py - bh / 2))))
         .Append("\" Width=\"").Append(N(bw)).Append("\" Height=\"").Append(N(bh)).Append("\" BorderBrush=\"").Append(Box).Append("\" BorderThickness=\"2\"/>");
        s.Append("</Canvas></Grid></Viewbox>");
        counts = marked.ToString(Inv) + " own group" + (marked == 1 ? "" : "s") + ", " + areasDrawn.ToString(Inv) + " reported enemy, x" + N(zoom);
        return s.ToString();
    }

    private sealed class Group { internal string Name; internal double X, Y; internal int Count; }

    internal static bool WellFormed(string xml)
    {
        try
        {
            int roots = 0;
            using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                while (reader.Read()) if (reader.NodeType == XmlNodeType.Element && reader.Depth == 0) roots++;
            return roots == 1;
        }
        catch (XmlException) { return false; }
    }

    // --- the manifest -----------------------------------------------------------

    internal sealed class Blob { internal long At; internal int Size; internal string Sha; internal double W, E, S, N; }
    internal sealed class Manifest
    {
        internal string Campaign, BannerFile, ChartFile;
        internal int BannerWidth, PixelW, PixelH;
        internal double CanvasW, CanvasH, DegreesHigh;
        internal Blob Locator;
        internal readonly Dictionary<string, Banner> Banners = new Dictionary<string, Banner>(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> Units = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly Dictionary<string, List<string>> Pools = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        internal readonly List<Tile> Tiles = new List<Tile>();
    }

    private static Manifest LoadManifest()
    {
        if (string.IsNullOrEmpty(packRoot)) throw new InvalidOperationException("the pack folder is not known");
        string path = Path.Combine(packRoot, "gco_briefing", "manifest.json");
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("gco_briefing/manifest.json is missing from the pack", path);
        string stamp = path + "|" + info.Length.ToString(Inv) + "|" + info.LastWriteTimeUtc.Ticks.ToString(Inv);
        if (manifest != null && manifestStamp == stamp) return manifest;
        var loaded = ParseManifest(File.ReadAllText(path, Encoding.UTF8), Path.GetDirectoryName(path));
        manifest = loaded; manifestStamp = stamp;
        return loaded;
    }

    // Strict: a manifest this cannot read in full is not used at all.
    internal static Manifest ParseManifest(string text, string folder)
    {
        var root = StormSidecar.ParseJson(text) as Dictionary<string, object> ?? throw new FormatException("manifest.json is not a JSON object");
        Dictionary<string, object> O(object v, string what) => v as Dictionary<string, object> ?? throw new FormatException("manifest.json: " + what + " is not an object");
        object Need(Dictionary<string, object> o, string key) => o.TryGetValue(key, out object v) && v != null ? v : throw new FormatException("manifest.json: \"" + key + "\" is missing");
        string S(Dictionary<string, object> o, string key) => Need(o, key) as string ?? throw new FormatException("manifest.json: \"" + key + "\" is not text");
        double D(Dictionary<string, object> o, string key) { object v = Need(o, key); if (!(v is double d) || double.IsNaN(d) || double.IsInfinity(d)) throw new FormatException("manifest.json: \"" + key + "\" is not a number"); return (double)v; }
        List<object> L(object v, string what) => v as List<object> ?? throw new FormatException("manifest.json: " + what + " is not a list");
        string Name(string v, string what) { if (v.Length == 0 || v.Length > 60 || v.Any(c => !(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '+' || c == '-'))) throw new FormatException("manifest.json: " + what + " \"" + v + "\" is not a plain name"); return v; }
        string Inside(string file) { if (file.Length == 0 || file.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || file.StartsWith(".", StringComparison.Ordinal)) throw new FormatException("manifest.json: \"" + file + "\" is not a file in gco_briefing"); return Path.Combine(folder, file); }
        void Slot(Dictionary<string, object> o, out long at, out int size, out string sha)
        {
            double a = D(o, "at"), z = D(o, "size");
            sha = S(o, "sha256");
            if (a < 0 || z < 16 || z > 8e6 || a != Math.Floor(a) || z != Math.Floor(z) || sha.Length != 64) throw new FormatException("manifest.json: a picture's offset, size or hash is not valid");
            at = (long)a; size = (int)z;
        }
        if (D(root, "format") != 1) throw new FormatException("manifest.json: format " + Need(root, "format") + " is not 1");
        var m = new Manifest { Campaign = S(root, "campaign"), BannerFile = Inside(S(root, "bannerFile")) };
        m.BannerWidth = (int)(double)L(Need(root, "bannerPixel"), "bannerPixel")[0];
        if (m.BannerWidth < 100 || m.BannerWidth > 2000) throw new FormatException("manifest.json: bannerPixel is not valid");
        foreach (var pair in O(Need(root, "banners"), "banners"))
        {
            var o = O(pair.Value, "a banner");
            var b = new Banner { Id = Name(pair.Key, "banner"), Stem = "sest_banner_" + pair.Key, Credit = S(o, "credit"), Creator = S(o, "creator"), Licence = S(o, "licence") };
            // The owner's rule, held here too: no creator or no licence, no photo.
            if (b.Creator.Trim().Length == 0 || b.Licence.Trim().Length == 0 || !b.Credit.Contains("Photo: " + b.Creator.Substring(0, Math.Min(20, b.Creator.Length))) || !b.Credit.Contains(b.Licence))
                throw new FormatException("manifest.json: banner \"" + pair.Key + "\" has no creator and licence in its credit line");
            Slot(o, out b.At, out b.Size, out b.Sha);
            m.Banners.Add(b.Id, b);
        }
        foreach (var pair in O(Need(root, "units"), "units")) m.Units[pair.Key.ToLowerInvariant()] = pair.Value as string ?? throw new FormatException("manifest.json: a unit's banner is not text");
        foreach (var pair in O(Need(root, "nationPools"), "nationPools")) m.Pools[pair.Key] = L(pair.Value, "a pool").Select(v => v as string ?? throw new FormatException("manifest.json: a pool entry is not text")).ToList();
        var charts = O(Need(root, "charts"), "charts");
        m.ChartFile = Inside(S(charts, "file"));
        var pixel = L(Need(charts, "pixel"), "pixel"); var canvas = L(Need(charts, "canvas"), "canvas");
        m.PixelW = (int)(double)pixel[0]; m.PixelH = (int)(double)pixel[1]; m.CanvasW = (double)canvas[0]; m.CanvasH = (double)canvas[1]; m.DegreesHigh = D(charts, "degreesHigh");
        if (m.PixelW < 256 || m.PixelH < 256 || m.PixelW > 8192 || m.PixelH > 8192 || m.CanvasW < 100 || m.CanvasH < 100 || m.DegreesHigh < 1 || m.DegreesHigh > 90) throw new FormatException("manifest.json: the chart sizes are not valid");
        var loc = O(Need(charts, "locator"), "locator");
        m.Locator = new Blob { W = D(loc, "w"), E = D(loc, "e"), S = D(loc, "s"), N = D(loc, "n") };
        Slot(loc, out m.Locator.At, out m.Locator.Size, out m.Locator.Sha);
        if (m.Locator.E - m.Locator.W < 10 || m.Locator.N - m.Locator.S < 10) throw new FormatException("manifest.json: the locator's box is not valid");
        foreach (object row in L(Need(charts, "tiles"), "tiles"))
        {
            var o = O(row, "a chart");
            string proj = S(o, "proj");
            var t = new Tile { Id = Name(S(o, "id"), "chart"), Polar = proj == "aeqd" };
            if (!t.Polar && proj != "eqc") throw new FormatException("manifest.json: chart \"" + t.Id + "\" has projection \"" + proj + "\"");
            if (t.Polar)
            {
                t.Pole = D(o, "pole"); t.Lon0 = D(o, "lon0"); t.Ppd = D(o, "ppd"); t.Cx = D(o, "cx"); t.Cy = D(o, "cy");
                if (Math.Abs(t.Pole) != 1 || t.Ppd <= 0) throw new FormatException("manifest.json: chart \"" + t.Id + "\" is not valid");
            }
            else
            {
                t.W = D(o, "w"); t.E = D(o, "e"); t.S = D(o, "s"); t.N = D(o, "n"); t.Clon = D(o, "clon");
                if (t.E <= t.W || t.N <= t.S) throw new FormatException("manifest.json: chart \"" + t.Id + "\" is not valid");
            }
            Slot(o, out t.At, out t.Size, out t.Sha);
            m.Tiles.Add(t);
        }
        foreach (var pair in m.Units) if (!m.Banners.ContainsKey(pair.Value)) throw new FormatException("manifest.json: unit \"" + pair.Key + "\" names a banner that is not listed");
        foreach (var pool in m.Pools.Values) foreach (string b in pool) if (!m.Banners.ContainsKey(b)) throw new FormatException("manifest.json: a pool names a banner that is not listed");
        return m;
    }

    // One picture out of a container, checked against the manifest's hash and
    // the format's first two bytes before it is ever written beside a mission.
    private static byte[] ReadBlob(string file, long at, int size, string sha256, byte first, byte second)
    {
        var data = new byte[size];
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (at + size > stream.Length) throw new InvalidDataException(Path.GetFileName(file) + " is shorter than the manifest says");
            stream.Seek(at, SeekOrigin.Begin);
            for (int got = 0, n; got < size; got += n)
                if ((n = stream.Read(data, got, size - got)) <= 0) throw new EndOfStreamException(Path.GetFileName(file));
        }
        using (var sha = SHA256.Create())
            if (data[0] != first || data[1] != second || Hex(sha.ComputeHash(data)) != sha256.ToLowerInvariant())
                throw new InvalidDataException("a picture in " + Path.GetFileName(file) + " is not the one the manifest lists");
        return data;
    }

    private static string Hex(byte[] hash) => BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
}
