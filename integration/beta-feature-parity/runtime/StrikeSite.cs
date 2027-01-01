namespace Sest.RuntimeFixes;

// A place ashore that is no base of the campaign but can be struck like one
// (MissileSiteStrikes.cs): a missile site (LandMissilesRules.cs) or a ground
// station of the satellites (SpaceStations.cs). A strike under way is saved
// with the number alone, and what happened there with the id: never change one.
// Missile sites have -9001 to -9099, ground stations -9101 to -9299.
internal abstract class StrikeSite
{
    internal readonly string Id, Nation, Name;
    internal readonly int Order;
    internal readonly double Lat, Lon;

    protected StrikeSite(int order, string id, string nation, string name, double lat, double lon)
    {
        Order = order; Id = id; Nation = nation; Name = name; Lat = lat; Lon = lon;
    }

    internal static StrikeSite At(int order) => order >= 0 ? null : (StrikeSite)MissileSite.Of(order) ?? GroundStation.Of(order);

    internal abstract string Label { get; }     // "missile site", in the strike menus
    internal abstract string Kind { get; }      // on the strike's paper
    internal abstract string Effect { get; }    // what a strike does, as a sentence
    internal abstract string Done { get; }
}
