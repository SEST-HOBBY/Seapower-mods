using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// The Task Force Mode Situation screen as the campaign's intelligence picture
// (owner's request, 16 Dec 2026: "unrealistic to know the full enemy picture
// at the start of the campaign"). The game builds the screen's rows from
// DynamicUnitGeneration.ReadTheaterSituation(campaign, state), which re-reads
// the campaign's enemy roster file each time and takes each row's hidden flag
// from the entry's Hide tag and its class-only flag from the nation's
// ShowOnlyClassName. Both are fixed in the file. This postfix sets them from
// sest_intel.ini beside campaign.ini (CampaignIntelPicture.cs) and the
// campaign variables in the state, so an entry starts unknown or class-only
// and clears as recon, satellite passes and the player's own classifications
// set variables, and as units are fielded and destroyed.
//
// Only the two flags change; every other field is copied. A campaign with no
// sest_intel.ini, or a row its file does not list, is left as the game built
// it. Reviewed game builds only (RuntimeFixesMod): on any other build the
// roster's Hide tags hold and the unknowns stay unknown. One failure stops it
// for the session and the screen falls back to the roster as written.
internal static class CampaignIntel
{
    static ConstructorInfo record;
    static FieldInfo roster, nation, pool, type, variant, kind, isReusable, showOnlyClassName, isHidden, status,
        recordedKills, lastMissionIndex, lastKnownPosition, displayName, campaignTag, remainingAircraft, hostType, hostVariant;
    static MethodInfo filePath;
    static PropertyInfo data;
    static bool stopped;
    static readonly Dictionary<string, KeyValuePair<DateTime, IntelPicture>> cache =
        new Dictionary<string, KeyValuePair<DateTime, IntelPicture>>(StringComparer.OrdinalIgnoreCase);

    internal const string FileName = "sest_intel.ini";

    static FieldInfo Field(Type owner, string name, Type expected)
    {
        FieldInfo f = owner.GetField(name, Api.All);
        if (f == null || f.IsStatic || f.FieldType != expected)
            throw new MissingFieldException(owner.FullName, name);
        return f;
    }

    internal static MethodInfo Bind(Assembly game)
    {
        Type generation = Api.Type(game, "SeapowerUI.ViewModels.DynamicUnitGeneration");
        Type rec = Api.Type(game, "SeapowerUI.ViewModels.DynamicUnitGeneration+TheaterSituationRecord");
        Type kindType = Api.Type(game, "SeapowerUI.ViewModels.DynamicUnitGeneration+Kind");
        Type ini = Api.Type(game, "SeaPower.IniHandler");
        Type s = typeof(string), b = typeof(bool), i = typeof(int);
        roster = Field(rec, "Roster", s); nation = Field(rec, "Nation", s); pool = Field(rec, "Pool", s);
        type = Field(rec, "Type", s); variant = Field(rec, "Variant", s); kind = Field(rec, "Kind", kindType);
        isReusable = Field(rec, "IsReusable", b); showOnlyClassName = Field(rec, "ShowOnlyClassName", b);
        isHidden = Field(rec, "IsHidden", b); status = Field(rec, "Status", s);
        recordedKills = Field(rec, "RecordedKills", i); lastMissionIndex = Field(rec, "LastMissionIndex", i);
        lastKnownPosition = Field(rec, "LastKnownPosition", s); displayName = Field(rec, "DisplayName", s);
        campaignTag = Field(rec, "CampaignTag", s); remainingAircraft = Field(rec, "RemainingAircraft", i);
        hostType = Field(rec, "HostType", s); hostVariant = Field(rec, "HostVariant", s);
        // The constructor ReadTheaterSituation itself calls, parameter for parameter.
        record = rec.GetConstructor(Api.All, null, new[] { s, s, s, s, s, kindType, b, b, b, s, i, i, s, s, s, i, s, s }, null);
        if (record == null) throw new MissingMethodException(rec.FullName, ".ctor(18)");
        filePath = Api.Method(ini, "getFilePath", s);
        data = ini.GetProperty("Data", Api.All);
        if (data == null || data.PropertyType != typeof(Dictionary<string, Dictionary<string, string>>))
            throw new MissingMemberException(ini.FullName, "Data");
        return Api.Method(generation, "ReadTheaterSituation",
            typeof(IReadOnlyList<>).MakeGenericType(rec), ini, ini);
    }

    internal static void Install(Assembly game)
    {
        MethodInfo target = Bind(game);
        Api.Postfix(target, typeof(CampaignIntel), "Postfix", "io.github.sest-hobby.campaign-intel");
        Api.Log("campaign intel: the Situation screen follows each campaign's " + FileName);
    }

    internal static void Postfix(object __0, object __1, object __result)
    {
        if (stopped || __0 == null || !(__result is IList rows) || rows.Count == 0) return;
        try
        {
            Apply(filePath.Invoke(__0, null) as string,
                __1 == null ? null : data.GetValue(__1, null) as Dictionary<string, Dictionary<string, string>>, rows);
        }
        catch (Exception error)
        {
            stopped = true;
            Api.LogFailure("campaign intel stopped; the Situation screen shows the roster as written", error);
        }
    }

    // The campaign's picture, re-read when the file changes. Null: no file.
    static IntelPicture Picture(string ini)
    {
        if (string.IsNullOrEmpty(ini)) return null;
        string path = Path.Combine(Path.GetDirectoryName(ini) ?? "", FileName);
        if (!File.Exists(path)) return null;
        DateTime stamp = File.GetLastWriteTimeUtc(path);
        if (cache.TryGetValue(path, out var hit) && hit.Key == stamp) return hit.Value;
        var problems = new List<string>();
        IntelPicture picture = IntelPicture.Parse(File.ReadAllLines(path), problems);
        foreach (string p in problems) Api.Log("campaign intel: " + path + ": " + p);
        if (picture == null) Api.Log("campaign intel: " + path + " is not Format=" + IntelPicture.Format + "; ignored");
        cache[path] = new KeyValuePair<DateTime, IntelPicture>(stamp, picture);
        return picture;
    }

    static readonly Regex MissionVariables = new Regex("^Mission_(\\d+)_CampaignVariables$", RegexOptions.IgnoreCase);

    // The variables true in the campaign state: [CampaignVariables], or the
    // latest Mission_N_CampaignVariables when that section is missing - the
    // order SceneCreator.ReadCampaignVariables reads them in.
    internal static HashSet<string> TrueVariables(Dictionary<string, Dictionary<string, string>> sections)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (sections == null) return set;
        Dictionary<string, string> chosen = null;
        int latest = -1;
        foreach (var section in sections)
        {
            if (section.Key.Equals("CampaignVariables", StringComparison.OrdinalIgnoreCase)) { chosen = section.Value; latest = int.MaxValue; }
            else if (latest != int.MaxValue)
            {
                Match m = MissionVariables.Match(section.Key);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int n) && n > latest) { latest = n; chosen = section.Value; }
            }
        }
        if (chosen != null)
            foreach (var kv in chosen)
                if (IntelPicture.VariableIsTrue(kv.Value)) set.Add(kv.Key.Trim());
        return set;
    }

    // Rows changed. `campaignIni` is campaign.ini's path (IniHandler.getFilePath),
    // `state` the campaign state's sections (IniHandler.Data).
    internal static int Apply(string campaignIni, Dictionary<string, Dictionary<string, string>> state, IList rows)
    {
        IntelPicture picture = Picture(campaignIni);
        if (picture == null || picture.Count == 0) return 0;
        HashSet<string> vars = TrueVariables(state);
        int changed = 0;
        for (int n = 0; n < rows.Count; n++)
        {
            object r = rows[n];
            if (r == null) continue;
            string na = (string)nation.GetValue(r), ty = (string)type.GetValue(r);
            if (!picture.Lists(na, ty)) continue;
            IntelLevel level = picture.Decide(na, ty, (string)status.GetValue(r), (int)recordedKills.GetValue(r), vars.Contains);
            bool hidden = level == IntelLevel.Hidden;
            bool classOnly = level == IntelLevel.Class || (bool)showOnlyClassName.GetValue(r);
            if (hidden == (bool)isHidden.GetValue(r) && classOnly == (bool)showOnlyClassName.GetValue(r)) continue;
            rows[n] = record.Invoke(new[]
            {
                roster.GetValue(r), na, pool.GetValue(r), ty, variant.GetValue(r), kind.GetValue(r),
                isReusable.GetValue(r), classOnly, hidden, status.GetValue(r), recordedKills.GetValue(r),
                lastMissionIndex.GetValue(r), lastKnownPosition.GetValue(r), displayName.GetValue(r),
                campaignTag.GetValue(r), remainingAircraft.GetValue(r), hostType.GetValue(r), hostVariant.GetValue(r)
            });
            changed++;
        }
        return changed;
    }
}
