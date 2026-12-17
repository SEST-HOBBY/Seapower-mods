using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Sest.RuntimeFixes;

// MNO's additions to the game's own Tacview recording (Options > Tacview: the
// .acmi file in Sea Power_Data\Logs and the real-time stream on
// 127.0.0.1:42674). The game writes positions, names, coalitions, launches
// and kills; it writes no title, briefing or comments, and drops Message and
// Bookmark events (TacView.OnEvent returns for them, 0.9.3-261216). This adds,
// through the recorder's own queues (TacView.Write and Serve, the file and
// the stream), so nothing else in the recording changes:
//   - at TacView.Init (a postfix; the game calls Init after the mission has
//     loaded): Title (the mission's name), Category, Briefing (its
//     description), DataRecorder (MNO and version) and Comments (the weather
//     at the start);
//   - weather changes as Bookmarks (time line and event log), and each METOC
//     forecast as a Message (event log), both through TacView.UpdateEvent so
//     they carry the mission time, as the game's own events do.
// Text values are escaped as ACMI 2.2 asks (comma and end of line after a
// backslash; '|' would end an event's text, so it becomes '/').
// [Runtime] TacviewMetadata=0 leaves the recording exactly as the game writes
// it. Never throws into the game: a fault stops it with one log line.
internal static class TacviewBridge
{
    private const string HarmonyId = "io.github.sest-hobby.tacview";
    private static bool installed, stopped;
    private static MethodInfo exists, instance, write, serve, updateEvent, missionIni, readValue, sceneExists, sceneInstance;
    private static FieldInfo state, lines;
    private static object written;   // the recording (its lines queue) the globals went into
    internal static string Version = "";

    internal static void Start(Assembly game, string version)
    {
        if (installed || stopped) return;
        try
        {
            Version = version ?? "";
            Api.Postfix(Bind(game), typeof(TacviewBridge), nameof(AfterInit), HarmonyId);
            installed = true;
            Api.Log("Tacview additions installed: mission title, briefing and weather in the game's own Tacview recording (when Options > Tacview is on)");
        }
        catch (Exception e) { Fail("Tacview additions not installed; the game's recording is unchanged", e); }
    }

    // Every game member used, 0.9.3-261216; returns TacView.Init (tested).
    internal static MethodInfo Bind(Assembly game)
    {
        var tv = Api.Type(game, "SeaPower.TacView");
        var s = Api.Type(game, "SeaPower.Singleton`1").MakeGenericType(tv);
        exists = Api.Method(s, "InstanceExists", typeof(bool), typeof(bool));
        instance = Api.Method(s, "get_Instance", tv);
        write = Api.Method(tv, "Write", typeof(void), typeof(StringBuilder));
        serve = Api.Method(tv, "Serve", typeof(void), typeof(StringBuilder));
        updateEvent = Api.Method(tv, "UpdateEvent", typeof(void), typeof(StringBuilder), typeof(StringBuilder));
        state = tv.GetField("_lifecycleState", Api.All) ?? throw new MissingFieldException("TacView._lifecycleState");
        if (!state.FieldType.IsEnum || !Enum.GetNames(state.FieldType).Contains("Running")) throw new MissingFieldException("TacView.LifecycleState.Running");
        lines = tv.GetField("linesQueue", Api.All) ?? throw new MissingFieldException("TacView.linesQueue");
        var scene = Api.Type(game, "SeaPower.SceneCreator");
        var ss = Api.Type(game, "SeaPower.Singleton`1").MakeGenericType(scene);
        sceneExists = Api.Method(ss, "InstanceExists", typeof(bool), typeof(bool));
        sceneInstance = Api.Method(ss, "get_Instance", scene);
        var ini = Api.Type(game, "SeaPower.IniHandler");
        missionIni = Api.Method(scene, "get_MissionIni", ini);
        readValue = Api.Method(ini, "readValue", typeof(string), typeof(string), typeof(string), typeof(string), typeof(bool));
        return Api.Method(tv, "Init", typeof(void));
    }

    private static void Fail(string label, Exception e)
    {
        bool first = !stopped;
        stopped = true;
        if (first) Api.LogFailure(label, e);
    }

    // The recorder, when it is running; null otherwise.
    private static object Running()
    {
        if (!installed || stopped || !(bool)exists.Invoke(null, new object[] { false })) return null;
        object tv = instance.Invoke(null, null);
        if (tv == null || state.GetValue(tv).ToString() != "Running" || lines.GetValue(tv) == null) return null;
        return tv;
    }

    // ACMI 2.2 text: backslash before a comma and before an end of line; no '|'.
    internal static string Escape(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length + 8);
        foreach (char c in text.Replace("\r\n", "\n"))
        {
            if (c == ',') sb.Append("\\,");
            else if (c == '\n') sb.Append("\\\n");
            else if (c == '|') sb.Append('/');
            else if (c == '\r') continue;
            else sb.Append(c);
        }
        return sb.ToString();
    }

    // Unity rich text and the game's [tags] out of a mission's text.
    internal static string Plain(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder();
        bool tag = false;
        foreach (char c in text)
        {
            if (c == '<') { tag = true; continue; }
            if (c == '>' && tag) { tag = false; continue; }
            if (!tag) sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    // The global lines for a mission (pure; tested).
    internal static List<string> Globals(string title, string briefing, string comments, string version)
    {
        var l = new List<string>();
        if (!string.IsNullOrWhiteSpace(title)) l.Add("0,Title=" + Escape(Plain(title)));
        l.Add("0,Category=" + Escape("Sea Power naval operations"));
        if (!string.IsNullOrWhiteSpace(briefing))
        {
            string b = Plain(briefing);
            if (b.Length > 4000) b = b.Substring(0, 4000) + "...";
            l.Add("0,Briefing=" + Escape(b));
        }
        l.Add("0,DataRecorder=" + Escape("Modern Naval Operations (SEST Runtime " + version + ")"));
        if (!string.IsNullOrWhiteSpace(comments)) l.Add("0,Comments=" + Escape(comments));
        return l;
    }

    internal static string EventLine(string kind, string text) => "0,Event=" + kind + "|" + Escape(text);

    private static object MissionIni() => (bool)sceneExists.Invoke(null, new object[] { false }) ? missionIni.Invoke(sceneInstance.Invoke(null, null), null) : null;

    private static string Text(object ini, string section, string key) =>
        ini == null ? "" : readValue.Invoke(ini, new object[] { section, key, "", false }) as string ?? "";

    // Comments: the weather at the start and, once METOC has issued one for
    // this mission, its forecast (pure; tested).
    internal static string Comments(MetocState? present, MetocForecast forecast)
    {
        if (forecast != null) return Metoc.IntelText(forecast);
        return present.HasValue ? "Weather at the start: " + Metoc.Describe(present.Value) + "." : null;
    }

    // Postfix on TacView.Init.
    internal static void AfterInit()
    {
        try
        {
            object tv = Running();
            if (tv == null) return;
            // Init returns early when the recorder already runs; a new
            // recording has a new lines queue.
            object queue = lines.GetValue(tv);
            if (ReferenceEquals(queue, written)) return;
            written = queue;
            object ini = MissionIni();
            string title = Text(ini, "Language_en", "Name");
            string briefing = Text(ini, "Language_en", "Description");
            string comments = Comments(MetocService.Present(out var present) ? present : (MetocState?)null, MetocService.LastFor(ini));
            foreach (string line in Globals(title, briefing, comments, Version))
            {
                // Both add the end of line (TacviewWriter.WriteLine, and
                // TacviewServer's broadcast appends "\n" to every message).
                write.Invoke(tv, new object[] { new StringBuilder(line) });
                serve.Invoke(tv, new object[] { new StringBuilder(line) });
            }
        }
        catch (Exception e) { Fail("Tacview additions stopped; the game's recording continues unchanged", e); }
    }

    internal static void Bookmark(string text) => Event("Bookmark", text);
    internal static void Message(string text) => Event("Message", text);

    private static void Event(string kind, string text)
    {
        try
        {
            object tv = Running();
            if (tv == null) return;
            updateEvent.Invoke(tv, new object[] { new StringBuilder(EventLine(kind, text)), new StringBuilder() });
        }
        catch (Exception e) { Fail("Tacview additions stopped; the game's recording continues unchanged", e); }
    }
}
