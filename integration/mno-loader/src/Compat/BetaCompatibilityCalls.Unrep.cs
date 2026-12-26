// Bridges for [CT] UNREP 0.2.20 and [CT] Controls & Settings 0.4.0
// (src/Preparer/KeelReview.Unrep.cs says why each is needed).
//
// 0.9.3's public beta keeps a list of decoy rounds in a launcher where the
// default version has one ammunition and one attacher. With Realistic
// Countermeasures on it also splits one authored round "x" into "x~chaff" and
// "x~flare". UNREP counts and refills one authored round, so these bridges
// treat the halves of one authored round as that round: it is as full as its
// emptier half, and one unit from the supply ship refills both.
using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using SeaPower;

namespace AnchorChain;

public static partial class BetaCompatibilityCalls
{
    private static readonly FieldInfo ChaffRoundAmmoField = ChaffRoundType?.GetField("Ammo");

    // Controls & Settings' two hooks on the game's options screen, looked up
    // by name instead of by metadata token.
    public static ConstructorInfo OptionsScreenConstructor()
        => AccessTools.Constructor(typeof(SeapowerUI.OptionsMenuView), Type.EmptyTypes)
           ?? throw new MissingMethodException("SeapowerUI.OptionsMenuView", ".ctor");

    public static MethodInfo OptionsScreenAccept()
        => AccessTools.Method(typeof(SeapowerUI.OptionsMenuView), "ButtonAccept_Click")
           ?? throw new MissingMethodException("SeapowerUI.OptionsMenuView", "ButtonAccept_Click");

    public static Ammunition UnrepDecoyAmmo(WeaponSystemChaff launcher) => EnhancedDecoyChaffAmmo(launcher);

    public static ChaffAttacher UnrepDecoyAttacher(WeaponSystemChaff launcher)
        => (ChaffAttacher)EnhancedDecoyChaffAttacher(null, launcher);

    // Stands in for launcher.getLoadedAmmoCount(reference).
    public static int UnrepDecoysLoaded(WeaponSystemChaff launcher, string reference)
    {
        int loaded = launcher.getLoadedAmmoCount(reference);
        foreach (object round in (IList)ChaffRoundsField.GetValue(launcher)) {
            string name = DecoyName(round);
            if (IsHalfOf(name, reference)) loaded = Math.Min(loaded, launcher.getLoadedAmmoCount(name));
        }
        return loaded;
    }

    // Stands in for launcher.increaseLoadedAmmoCount(reference), and for the
    // attacher's own AddChaffAmmo that UNREP calls after it: one unit for each
    // half of the round that has room.
    public static void UnrepLoadDecoy(WeaponSystemChaff launcher, string reference)
    {
        foreach (object round in (IList)ChaffRoundsField.GetValue(launcher)) {
            string name = DecoyName(round);
            if (!IsHalfOf(name, reference) || launcher.getLoadedAmmoCount(name) >= launcher._vwp._internalAmmoCount) continue;
            launcher.increaseLoadedAmmoCount(name);
            ((ChaffAttacher)ChaffRoundAttacherField.GetValue(round)).AddChaffAmmo(1);
        }
    }

    private static string DecoyName(object round) => ((Ammunition)ChaffRoundAmmoField.GetValue(round))._ap._ammunitionFileName;

    private static bool IsHalfOf(string name, string reference) => DecoyBands.StripSuffix(name) == DecoyBands.StripSuffix(reference);
}
