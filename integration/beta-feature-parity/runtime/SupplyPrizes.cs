using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SeaPower;

namespace Sest.RuntimeFixes;

// Supply ships taken over or abandoned instead of sunk (owner, 26 Dec 2026:
// "make it more impactful if enemy supply or enemy civilian ships are not
// destroyed but taken over or abandoned").
//
// Neither Sea Power nor Dynamic Campaign Mod knows either: a ship is afloat or
// sunk. So the sea is judged once, as the player leaves a battle, by the same
// rules for both sides:
//   taken over  - a warship of the other side afloat within 2 nm of her;
//   abandoned   - she lies dead in the water, crippled;
// and in both cases no warship of her own side fit to help within 20 nm.
internal static class SupplyPrizes
{
    internal const double BoardingNm = 2, HelpNm = 20, StoppedKnots = 3, CrippledPercent = 40;

    internal sealed class Afloat
    {
        internal string Tag, Side, Name = "";
        internal bool Supply, Armed, Dead;
        internal double Lat, Lon;
    }

    internal sealed class Prize { internal Afloat Ship; internal string By; internal bool Taken; }

    internal static List<Prize> Judge(List<Afloat> sea)
    {
        var prizes = new List<Prize>();
        var warships = sea.Where(s => s.Armed && !s.Supply && !s.Dead).ToList();
        foreach (var s in sea.Where(s => s.Supply && s.Side != null))
        {
            bool Within(Afloat w, double nm) => WorldScore.Miles(s.Lat, s.Lon, w.Lat, w.Lon) <= nm;
            if (warships.Any(w => w.Side == s.Side && Within(w, HelpNm))) continue;
            bool taken = warships.Any(w => w.Side != s.Side && Within(w, BoardingNm));
            if (taken || s.Dead) prizes.Add(new Prize { Ship = s, By = CampaignScore.Other(s.Side), Taken = taken });
        }
        return prizes;
    }

    // Every surface ship of the campaign still afloat in the battle.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static List<Afloat> Read()
    {
        var sea = new List<Afloat>();
        foreach (ObjectBase o in Singleton<ObjectsManager>.Instance._listOfAllUnits)
        {
            if (!(o is Vessel v) || v == null || v.IsDestroyed || string.IsNullOrEmpty(v._campaignTag)) continue;
            var hull = v._compartments;
            if (hull == null || hull._isSinking) continue;
            var at = v._geoPosition;
            var screws = hull._propulsionSystems.Where(p => p != null).ToList();
            bool engines = (screws.Count == 0 || !screws.All(Out)) && (v._powerSystemInUse == null || !Out(v._powerSystemInUse));
            double whole = hull._maxTotalIntegrity > 0 ? 100.0 * hull.TotalIntegrity / hull._maxTotalIntegrity : 100;
            sea.Add(new Afloat
            {
                Tag = v._campaignTag, Lat = at._latitude, Lon = at._longitude,
                Armed = v._obp._weaponSystems.Any(x => x != null && !Out(x)),
                Dead = Math.Abs(v._velocityInKnots) < StoppedKnots && (!engines || whole < CrippledPercent)
            });
        }
        return sea;
    }

    // BaseSystem.Inoperable is a ReactiveProperty<bool> of UniRx, which this
    // assembly does not reference.
    private static readonly PropertyInfo inoperable = typeof(BaseSystem).GetProperty("Inoperable");
    private static readonly PropertyInfo inoperableValue = inoperable?.PropertyType.GetProperty("Value");
    private static bool Out(BaseSystem system) => (bool)inoperableValue.GetValue(inoperable.GetValue(system, null), null);
}
