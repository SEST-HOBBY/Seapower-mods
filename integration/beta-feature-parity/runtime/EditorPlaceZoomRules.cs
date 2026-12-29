using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// The pure part of EditorPlaceZoom.cs: how much room a place's marker and
// name take on the mission editor's map, which places give way to which, the
// zoom each place is shown from, and how the editor's list of places is
// brought to that without disturbing its order. No game or Unity types, so
// the review tests run it without the game.
internal static class EditorPlaceZoomRules
{
    internal enum Mode { Off, Added, All }

    // EditorPlacesByZoom: 1 (or nothing) = every place by zoom, "added" =
    // only the places MNO adds give way (the lists a mission records are
    // shown whole at every zoom, as the game does), 0 = every place at
    // every zoom. Anything else is 1, with the reason in note.
    internal static Mode Read(string option, out string note)
    {
        note = null;
        string text = (option ?? string.Empty).Trim();
        if (text == "0") return Mode.Off;
        if (text.Length == 0 || text == "1") return Mode.All;
        if (string.Equals(text, "added", StringComparison.OrdinalIgnoreCase)) return Mode.Added;
        note = "EditorPlacesByZoom=" + text + " is not 1, added or 0; read as 1";
        return Mode.All;
    }

    // A place on the editor's map, in the map's own units (the game's
    // MissionEditorMapView.xaml, the template of a MapCities item): a marker
    // in a column 22.5 wide centred on the place, a gap of 3.5, then the name
    // in FontSize 14 on one row 22.5 high. A letter is about 7.5 wide
    // (the owner's screenshot of 23 Dec 2026: 9.1 to 9.6 pixels a letter where
    // a 21-unit marker is 27 pixels).
    internal const double MarkerHalf = 11.25, NameStart = 15.0, LetterWidth = 7.5, RowHalf = 11.25;
    // Air kept between two places: sideways and between rows.
    internal const double PadX = 6.0, PadY = 2.0;

    // The map's zoom levels (MapBase.ZoomLevel, which the editor's
    // MapViewModel.Zoom follows): a degree of latitude is 256 * 2^zoom / 360
    // units long (MapControl.ViewTransform.ZoomLevelToScale: 256 * 2^zoom
    // units for the equator's 360 degrees). The editor opens at zoom 4 with
    // the whole globe in view, 11.4 units a degree.
    internal static double UnitsPerDegree(double zoom)
    {
        return 256.0 * Math.Pow(2.0, zoom) / 360.0;
    }

    // Zoom is worked in quarter levels. From EveryZoom on, every place is
    // shown whatever lies beside it (364 units a degree: a name is 35 km
    // long there, and what still overlaps is as the game draws it).
    internal const float ZoomStep = 0.25f, FirstZoom = 1f, EveryZoom = 9f;
    internal static readonly int FirstBucket = (int)Math.Round(FirstZoom / ZoomStep), EveryBucket = (int)Math.Round(EveryZoom / ZoomStep);

    internal static int Bucket(float zoom)
    {
        if (float.IsNaN(zoom)) return EveryBucket;
        int bucket = (int)Math.Floor(zoom / ZoomStep + 0.0005f);
        return bucket < 0 ? 0 : bucket > EveryBucket ? EveryBucket : bucket;
    }

    internal static float ZoomOf(int bucket)
    {
        return bucket * ZoomStep;
    }

    internal struct Place
    {
        internal string Name;
        internal double Latitude, Longitude;
        // Lower shows first; 0 = a list the mission itself records.
        internal int Rank;
    }

    // Which list a place is from, as the order of who shows first where two
    // would lie over each other. The mission's own lists first (the game's
    // map), then a list the player put in MNO's folder, then MNO's bases and
    // strategic points (the owner's ask: bases, locations, strategic points
    // across the globe), the game's other lists, and last the lists that
    // fill the map in (key cities, ports, capitals and big cities, airports).
    internal const int OwnRank = 0, PlayerRank = 1, GameRank = 5;
    internal static int ListRank(string reference, bool own)
    {
        if (own) return OwnRank;
        string key = EditorDefaultsRules.Key(reference);
        if (key.StartsWith("campaigns/", StringComparison.Ordinal)) return GameRank;
        string name = key.Substring(key.LastIndexOf('/') + 1);
        if (name.EndsWith(".ini", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 4);
        switch (name)
        {
            case "naval-bases": return 2;
            case "air-bases": return 3;
            case "points": return 4;
            case "cities": return 6;
            case "world-ports": return 7;
            case "world-cities": return 8;
            case "world-airports": return 9;
            default: return PlayerRank;
        }
    }

    // The names of a list's places, as the game's ini reader names its
    // sections: the text between [ and ] on a line of its own.
    internal static List<string> Sections(IEnumerable<string> lines)
    {
        var names = new List<string>();
        foreach (string raw in lines)
        {
            string line = EditorDefaultsRules.Content(raw);
            if (line.Length > 2 && line[0] == '[' && line[line.Length - 1] == ']') names.Add(line.Substring(1, line.Length - 2).Trim());
        }
        return names;
    }

    // True when the two places' markers and names would touch at this zoom.
    // Sideways distance is taken at the middle latitude of the two (the
    // globe at its centre; towards its rim places draw closer together than
    // this allows for).
    internal static bool Touch(Place a, Place b, double unitsPerDegree)
    {
        double rows = Math.Abs(a.Latitude - b.Latitude) * unitsPerDegree;
        if (rows >= 2.0 * RowHalf + PadY) return false;
        double east = b.Longitude - a.Longitude;
        east -= 360.0 * Math.Round(east / 360.0);
        double across = east * unitsPerDegree * Math.Cos((a.Latitude + b.Latitude) * (Math.PI / 360.0));
        double aRight = NameStart + LetterWidth * Length(a.Name), bRight = NameStart + LetterWidth * Length(b.Name);
        return across - MarkerHalf < aRight + PadX && across + bRight > -MarkerHalf - PadX;
    }

    private static int Length(string name)
    {
        return name == null ? 0 : name.Length;
    }

    // The zoom bucket each place is shown from. Places are taken in the
    // order of their rank, then of the list; at each quarter level from
    // FirstZoom up, a place not yet shown joins when it touches none that is.
    // A place once shown stays shown at every closer zoom (names only get
    // further apart), so zooming in only ever adds places and zooming out
    // only takes them away. What is left at EveryZoom is shown from there.
    // keepOwn: the mission's own places (rank 0) are shown from the start
    // whatever they touch, and the others give way to them.
    internal static int[] ShownFrom(IList<Place> places, bool keepOwn)
    {
        int count = places.Count;
        int[] from = new int[count];
        int[] order = new int[count];
        for (int i = 0; i < count; i++) { order[i] = i; from[i] = -1; }
        // Stable by rank: Array.Sort is not, so the index breaks ties.
        Array.Sort(order, (x, y) => places[x].Rank != places[y].Rank ? places[x].Rank.CompareTo(places[y].Rank) : x.CompareTo(y));
        var shown = new List<int>(count);
        if (keepOwn)
            foreach (int i in order)
                if (places[i].Rank == OwnRank) { from[i] = 0; shown.Add(i); }
        for (int bucket = FirstBucket; bucket < EveryBucket; bucket++)
        {
            double units = UnitsPerDegree(ZoomOf(bucket));
            double rowsApart = (2.0 * RowHalf + PadY) / units;
            foreach (int i in order)
            {
                if (from[i] >= 0) continue;
                Place place = places[i];
                bool free = true;
                for (int k = 0; k < shown.Count; k++)
                {
                    Place other = places[shown[k]];
                    if (Math.Abs(other.Latitude - place.Latitude) >= rowsApart) continue;
                    if (Touch(other, place, units)) { free = false; break; }
                }
                if (!free) continue;
                from[i] = bucket;
                shown.Add(i);
            }
        }
        for (int i = 0; i < count; i++)
            if (from[i] < 0) from[i] = EveryBucket;
        return from;
    }

    private sealed class SameObject : IEqualityComparer<object>
    {
        internal static readonly SameObject Instance = new SameObject();
        bool IEqualityComparer<object>.Equals(object x, object y) { return ReferenceEquals(x, y); }
        int IEqualityComparer<object>.GetHashCode(object item) { return RuntimeHelpers.GetHashCode(item); }
    }

    // Brings the editor's list to "want": takes out the places of "all"
    // that are not wanted and puts back the wanted ones that are missing,
    // each where it was among the others of "all" (the game draws the list
    // in its order). Anything in the list that is not in "all" is left
    // exactly where it is. Returns how many places moved in or out.
    internal static int Sync(IList list, object[] all, bool[] want)
    {
        var slot = new Dictionary<object, int>(all.Length, SameObject.Instance);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null) slot[all[i]] = i;
        int changes = 0;
        for (int k = list.Count - 1; k >= 0; k--)
        {
            object item = list[k];
            int i;
            if (item == null || !slot.TryGetValue(item, out i) || want[i]) continue;
            list.RemoveAt(k);
            changes++;
        }
        var present = new HashSet<object>(SameObject.Instance);
        foreach (object item in list)
            if (item != null) present.Add(item);
        int at = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (!want[i] || all[i] == null) continue;
            if (present.Contains(all[i]))
            {
                for (int k = at; k < list.Count; k++)
                    if (ReferenceEquals(list[k], all[i])) { at = k + 1; break; }
                continue;
            }
            list.Insert(at, all[i]);
            at++;
            changes++;
        }
        return changes;
    }
}

// The places of the editor's last load and which of them are in its list
// now. The list is the game's (MissionEditorModel.Cities); only this class
// takes places of that load out of it and puts them back.
internal sealed class EditorPlaceSet
{
    private readonly IList list;
    private object[] all = new object[0];
    private int[] from = new int[0];
    private bool[] gone = new bool[0];
    private int bucket = -1;

    internal EditorPlaceSet(IList list)
    {
        this.list = list;
    }

    internal IList List => list;
    // True while this class itself changes the list.
    internal bool Changing { get; private set; }
    internal int Count => all.Length;
    internal int Shown { get; private set; }

    // The game is about to load places into the list: everything held back
    // goes back first, so the game finds its list as it left it.
    internal void RestoreAll()
    {
        if (all.Length == 0) return;
        Bring(EditorPlaceZoomRules.EveryBucket);
    }

    // The game has loaded: the list as it stands is the whole set, and
    // shownFrom says from which zoom bucket each of its places is shown.
    internal void Loaded(object[] places, int[] shownFrom, float zoom)
    {
        all = places;
        from = shownFrom;
        gone = new bool[places.Length];
        Bring(EditorPlaceZoomRules.Bucket(zoom));
    }

    // The map's zoom now. True when the list changed.
    internal bool Zoomed(float zoom)
    {
        int now = EditorPlaceZoomRules.Bucket(zoom);
        if (all.Length == 0 || now == bucket) return false;
        return Bring(now) > 0;
    }

    private int Bring(int toBucket)
    {
        bucket = toBucket;
        bool[] want = new bool[all.Length];
        int shown = 0;
        for (int i = 0; i < all.Length; i++)
        {
            want[i] = !gone[i] && from[i] <= toBucket;
            if (want[i]) shown++;
        }
        Shown = shown;
        Changing = true;
        try { return EditorPlaceZoomRules.Sync(list, all, want); }
        finally { Changing = false; }
    }

    // Someone else emptied the list (the game, before it loads a mission's
    // lists afresh): the places held back belonged to what was there.
    internal void Cleared()
    {
        all = new object[0];
        from = new int[0];
        gone = new bool[0];
        bucket = -1;
        Shown = 0;
    }

    // Someone else took a place out: it is not put back.
    internal void Removed(object place)
    {
        for (int i = 0; i < all.Length; i++)
            if (ReferenceEquals(all[i], place)) gone[i] = true;
    }
}
