using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// A place ashore that is no base of the campaign but can be struck like one
// (MissileSiteStrikes.cs): a missile site (LandMissilesRules.cs) or a ground
// station of the satellites (SpaceStations.cs). A strike under way is saved
// with the number alone, and what happened there with the id: never change one.
// Missile sites have -9001 to -9099, ground stations -9101 to -9299; the places
// of other parts of MNO (AddedSite) have -20000 and below.
internal abstract class StrikeSite
{
    internal readonly string Id, Nation, Name;
    internal readonly int Order;
    internal readonly double Lat, Lon;

    protected StrikeSite(int order, string id, string nation, string name, double lat, double lon)
    {
        Order = order; Id = id; Nation = nation; Name = name; Lat = lat; Lon = lon;
    }

    internal static StrikeSite At(int order) => order >= 0 ? null : order <= AddedSite.First ? AddedSite.At(order) : (StrikeSite)MissileSite.Of(order) ?? GroundStation.Of(order);

    internal abstract string Label { get; }     // "missile site", in the strike menus
    internal abstract string Kind { get; }      // on the strike's paper
    internal abstract string Effect { get; }    // what a strike does, as a sentence
    internal abstract string Done { get; }
}

// A place that a part of MNO outside this plugin lets be struck, such as the
// ground war's bridges: it says itself what a strike does to it.
internal abstract class AddedSite : StrikeSite
{
    internal const int First = -20000;

    protected AddedSite(int order, string id, string nation, string name, double lat, double lon) : base(order, id, nation, name, lat, lon) { }

    internal abstract string Holder(object state);           // the side a strike is against; null: it cannot be struck now
    internal abstract string Hopes(double weight);           // what this much warhead weight does if all gets through, as a sentence
    internal abstract string Landed(object state, string by, double weight, bool nuclear, out bool finished); // does it, and says so in a few words

    // How the report of a strike shows it.
    internal sealed class Paper { internal string Stamp, Label, Value, Sub, Note; internal double Needs; }

    internal sealed class Book
    {
        internal Func<int, AddedSite> Of;
        internal Func<object, string, IEnumerable<AddedSite>> Targets;  // what a side may strike now, for its strike menus
        internal Func<string, string, Paper> Report;                    // by the place's name and what Landed said; null: not one of these
    }
    internal static readonly List<Book> Books = new List<Book>();

    internal new static AddedSite At(int order) => Books.Select(b => b.Of(order)).FirstOrDefault(s => s != null);
}
