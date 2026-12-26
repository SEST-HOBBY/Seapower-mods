using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Women among GCO's commanders (owner, 26 Dec 2026: painted portraits with
// five men and two women for each nation). Dynamic Campaign Mod draws an
// officer's name from the navy's list and the face by the officer's number,
// each without looking at the other, and its lists hold men's names only. So
// for a navy that has a woman's portrait on disk (gco_commanders/manifest.json,
// "sex": "f") WorldCommanders adds the manifest's women's names to the navy's
// own list, and this keeps name and face together:
//   * an officer with one of those names is shown one of the navy's women, any
//     other officer one of its men: DCM's own CommanderBook.Portrait is asked
//     again on a book that holds only those pictures (postfix on
//     CommanderView.PortraitOf, and on EventSenders.Made for the signature of
//     a message). A picture of the player's own is left as it is;
//   * a surname that has a woman's form in the manifest (Volodin, Volodina)
//     takes it (postfixes on the four places DCM draws a name).
// An officer already in a save keeps the name, and so a man's face. Only books
// WorldCommanders made are known here, so other campaigns are not touched. If
// a member is not as captured, or on a fault, no woman's name or face is added
// and the men's go on as before.
internal static class WorldCommanderWomen
{
    private const string HarmonyId = "io.github.sest-hobby.world-commander-women";

    internal sealed class Names
    {
        internal readonly HashSet<string> First = new HashSet<string>(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> Last = new Dictionary<string, string>(StringComparer.Ordinal);
    }
    private sealed class Known
    {
        internal object Women, Men; // CommanderBooks with only those pictures
        internal Dictionary<string, Names> Navies;
    }

    private static readonly ConditionalWeakTable<object, Known> books = new ConditionalWeakTable<object, Known>();
    private static readonly ConditionalWeakTable<object, Names> navies = new ConditionalWeakTable<object, Names>();
    private static HashSet<string> pictures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static bool failedOnce;
    internal static bool Ready { get; private set; }

    private static MethodInfo portrait, portraitFile, bookOf, yearOf, navyOf, modFile;
    private static FieldInfo player, personId, personFirst, personRank, navyId, senderFirst, senderLast, senderNavy, senderRank, senderPortrait;

    // Null when installed, else why not.
    internal static string Start(Assembly a)
    {
        if (Ready) return null;
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        const string core = "DynamicCampaignMod.Core.";
        Type T(string name) => a.GetType(core + name, false);
        Type book = T("Data.CommanderBook"), entry = T("Data.PortraitEntry"), navy = T("Data.NavyDefinition"), state = T("State.CampaignState"),
            people = T("Sim.Commanders"), person = T("State.CommanderPerson"), view = T("Sim.CommanderView"), players = T("Sim.PlayerCommander"),
            character = T("State.PlayerCharacter"), senders = T("Sim.Events.EventSenders"), sender = T("State.EventSender"), levers = T("Sim.Events.EventLevers");
        if (new[] { book, entry, navy, state, people, person, view, players, character, senders, sender, levers }.Any(t => t == null))
            return "a Dynamic Campaign Mod type of the commanders' names and portraits is missing";
        MethodInfo M(Type type, string name, Type returns, bool isStatic, params Type[] takes)
        {
            var m = type.GetMethod(name, all, null, takes, null);
            return m != null && m.ReturnType == returns && m.IsStatic == isStatic ? m : null;
        }
        FieldInfo F(Type type, string name, Type of) { var f = type.GetField(name, all); return f != null && !f.IsStatic && f.FieldType == of ? f : null; }
        Type text = typeof(string), pair = typeof((string, string));
        portrait = M(book, "Portrait", entry, false, text, text, typeof(int), typeof(int), text);
        portraitFile = M(book, "PortraitFile", text, false, entry);
        bookOf = M(people, "Book", book, true, state);
        yearOf = M(people, "Year", typeof(int), true, state);
        navyOf = M(people, "NavyOf", navy, true, state, person);
        modFile = M(players, "ModFile", text, true, character);
        player = F(state, "Player", character);
        personId = F(person, "Id", typeof(int)); personFirst = F(person, "First", text); personRank = F(person, "RankKey", text);
        navyId = F(navy, "id", text);
        senderFirst = F(sender, "First", text); senderLast = F(sender, "Last", text); senderNavy = F(sender, "Navy", text);
        senderRank = F(sender, "RankKey", text); senderPortrait = F(sender, "Portrait", text);
        var nameFor = M(people, "NameFor", pair, true, navy, text, typeof(HashSet<string>));
        var senderName = M(senders, "DrawName", pair, true, state, navy, text, text);
        var officerName = M(levers, "OfficerName", pair, true, state, navy, text);
        var playerName = M(players, "DrawName", text, true, navy, text);
        var portraitOf = M(view, "PortraitOf", text, true, state, person, text);
        var made = senders.GetMethods(all).Where(m => m.Name == "Made" && m.IsStatic && m.ReturnType == sender && m.GetParameters().FirstOrDefault()?.ParameterType == state).ToList();
        if (new object[] { portrait, portraitFile, bookOf, yearOf, navyOf, modFile, player, personId, personFirst, personRank, navyId, senderFirst, senderLast,
                senderNavy, senderRank, senderPortrait, nameFor, senderName, officerName, playerName, portraitOf }.Any(m => m == null) || made.Count != 1)
            return "a member of Dynamic Campaign Mod that names or pictures an officer is not as captured";
        foreach (var m in new[] { nameFor, senderName, officerName })
            Api.Postfix(m, typeof(WorldCommanderWomen), m == nameFor ? nameof(AfterStaffName) : nameof(AfterEventName), HarmonyId);
        Api.Postfix(playerName, typeof(WorldCommanderWomen), nameof(AfterPlayerName), HarmonyId);
        Api.Postfix(portraitOf, typeof(WorldCommanderWomen), nameof(AfterPortraitOf), HarmonyId);
        Api.Postfix(made[0], typeof(WorldCommanderWomen), nameof(AfterSender), HarmonyId);
        Ready = true;
        return null;
    }

    // Every woman's picture the manifest lists, by file name.
    internal static void Pictures(IEnumerable<string> files) => pictures = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);

    // A book WorldCommanders made: its navies with women, and the two books
    // that hold only the women's and only the men's pictures.
    internal static void Register(object book, object women, object men, IEnumerable<KeyValuePair<object, Names>> named)
    {
        var known = new Known { Women = women, Men = men, Navies = new Dictionary<string, Names>(StringComparer.Ordinal) };
        foreach (var kv in named)
        {
            known.Navies[(string)navyId.GetValue(kv.Key)] = kv.Value;
            navies.Remove(kv.Key); navies.Add(kv.Key, kv.Value);
        }
        books.Remove(book); books.Add(book, known);
    }

    internal static bool IsWomansPicture(string file) => file != null && pictures.Contains(file);

    // Is this drawn name ("First Last" or "Last First") a woman's? Null when
    // the navy has no women.
    internal static bool? IsWomansName(object navy, string name)
    {
        if (navy == null || name == null || !navies.TryGetValue(navy, out var n)) return null;
        return n.First.Any(f => name.StartsWith(f + " ", StringComparison.Ordinal) || name.EndsWith(" " + f, StringComparison.Ordinal));
    }

    private static string Surname(Names n, string last) => last != null && n.Last.TryGetValue(last, out var hers) ? hers : last;

    private static void Pair(object navy, ref (string, string) name)
    {
        try
        {
            if (navy != null && name.Item1 != null && navies.TryGetValue(navy, out var n) && n.First.Contains(name.Item1)) name.Item2 = Surname(n, name.Item2);
        }
        catch (Exception ex) { Fault(ex); }
    }

    // Commanders.NameFor(navy, key, taken).
    internal static void AfterStaffName(object __0, ref (string, string) __result) => Pair(__0, ref __result);
    // EventSenders.DrawName(state, navy, ...), EventLevers.OfficerName(state, navy, key).
    internal static void AfterEventName(object __1, ref (string, string) __result) => Pair(__1, ref __result);

    // PlayerCommander.DrawName(navy, key): "First Last", or "Last First".
    internal static void AfterPlayerName(object __0, ref string __result)
    {
        try
        {
            if (__0 == null || __result == null || !navies.TryGetValue(__0, out var n) || n.Last.Count == 0) return;
            foreach (string f in n.First)
            {
                if (__result.StartsWith(f + " ", StringComparison.Ordinal)) { __result = f + " " + Surname(n, __result.Substring(f.Length + 1)); return; }
                if (__result.EndsWith(" " + f, StringComparison.Ordinal)) { __result = Surname(n, __result.Substring(0, __result.Length - f.Length - 1)) + " " + f; return; }
            }
        }
        catch (Exception ex) { Fault(ex); }
    }

    // CommanderView.PortraitOf(state, person, rank).
    internal static void AfterPortraitOf(object __0, object __1, string __2, ref string __result)
    {
        try
        {
            if (__0 == null || __1 == null || __result == null) return;
            object book = bookOf.Invoke(null, new[] { __0 });
            if (book == null || !books.TryGetValue(book, out var known)) return;
            string navy = navyId.GetValue(navyOf.Invoke(null, new[] { __0, __1 })) as string;
            if (navy == null || !known.Navies.TryGetValue(navy, out var names)) return;
            var ask = new object[] { navy, __2 ?? personRank.GetValue(__1), yearOf.Invoke(null, new[] { __0 }), personId.GetValue(__1), modFile.Invoke(null, new[] { player.GetValue(__0) }) };
            // Not the book's picture for this officer: one of the player's own.
            if (__result != File(book, portrait.Invoke(book, ask))) return;
            bool woman = names.First.Contains(personFirst.GetValue(__1) as string ?? "");
            __result = File(book, portrait.Invoke(woman ? known.Women : known.Men, ask)) ?? __result;
        }
        catch (Exception ex) { Fault(ex); }
    }

    private static string File(object book, object entry) => entry == null ? null : portraitFile.Invoke(book, new[] { entry }) as string;

    // EventSenders.Made(state, ...): the officer who signs a message.
    internal static void AfterSender(object __0, object __result)
    {
        try
        {
            string file = __result == null ? null : senderPortrait.GetValue(__result) as string;
            if (file == null || __0 == null) return;
            object book = bookOf.Invoke(null, new[] { __0 });
            string navy = senderNavy.GetValue(__result) as string, first = senderFirst.GetValue(__result) as string ?? "";
            if (book == null || navy == null || !books.TryGetValue(book, out var known) || !known.Navies.TryGetValue(navy, out var names)) return;
            bool woman = names.First.Contains(first);
            if (IsWomansPicture(file) == woman) return;
            object pick = portrait.Invoke(woman ? known.Women : known.Men, new object[] { navy, senderRank.GetValue(__result), yearOf.Invoke(null, new[] { __0 }),
                Number(first + " " + senderLast.GetValue(__result)), modFile.Invoke(null, new[] { player.GetValue(__0) }) });
            if (pick != null) senderPortrait.SetValue(__result, WorldCommanders.EntryFile(pick));
        }
        catch (Exception ex) { Fault(ex); }
    }

    // The same number for the same name on every run (string.GetHashCode is not).
    private static int Number(string text)
    {
        uint n = 2166136261u;
        foreach (char c in text) n = (n ^ c) * 16777619u;
        return (int)(n & 0x7FFFFFFF);
    }

    private static void Fault(Exception ex)
    {
        if (failedOnce) return;
        failedOnce = true;
        try { Api.LogFailure("commanders: one name or face left as Dynamic Campaign Mod drew it", ex); } catch { }
    }
}
