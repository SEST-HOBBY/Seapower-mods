using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Decoys do no damage in the battles Dynamic Campaign Mod settles itself.
//
// The ADM-160B MALD and ADM-160N MALD-N say Power=0 in their files: no warhead.
// DCM takes a power of 0 for one it could not read and gives the round its usual
// 25 for a missile, so a pair of decoys on a Growler could wreck a SAM launcher
// or hole a frigate in an auto-resolved battle.
//
// UnitCatalog.Weapon: a missile whose own file says Power=0 or less gets next to
// none (not 0, which DCM would take for the usual again). It is still fired and
// still draws the defences' fire. DCM's strikes on bases count at least 1 for
// any round; no aircraft carries decoys in a strike loadout today. A file that
// says nothing of its power (rockets that carry a torpedo) stays as DCM reads
// it, and so does a decoy the day DCM gives it another power than the usual.
//
// No list of units. For every DCM campaign; on a fault DCM's figure stays, with
// one log line. Battles the player fights are the game's own.
internal static class DecoyRounds
{
    private const string HarmonyId = "io.github.sest-hobby.decoy-rounds";
    private const string Retained = "Dynamic Campaign Mod gives a decoy the warhead of an ordinary missile, as it does on its own";
    internal const double Nothing = 0.001;

    private static readonly ConcurrentDictionary<string, bool> decoys = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
    private static MethodInfo unitWeapon;
    private static FieldInfo power;
    private static double usual;
    private static bool bound, installed, stopped;

    internal static void Start(Assembly native) => DcmAttach.When(native, "decoys without a warhead", a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("decoy rounds unavailable; " + Retained, ex);
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "decoys without a warhead") is string refused)
        {
            Api.Log("decoy rounds not installed: " + refused + "; " + Retained);
            return false;
        }
        Type spec = Api.Type(a, "DynamicCampaignMod.Core.Data.WeaponSpec"), kind = Api.Type(a, "DynamicCampaignMod.Core.Data.AmmoCategory");
        unitWeapon = Api.Method(Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog"), "Weapon", spec, typeof(string));
        power = spec.GetField("Power", Api.All);
        if (power == null || power.IsStatic || power.FieldType != typeof(double)) throw new MissingMemberException("captured WeaponSpec.Power : Double");
        usual = (double)Api.Method(spec, "UsualPower", typeof(double), kind).Invoke(null, new[] { Enum.Parse(kind, "Missile") });
        return bound = true;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        Api.Postfix(unitWeapon, typeof(DecoyRounds), nameof(AfterWeapon), HarmonyId);
        installed = true;
        Api.Log("decoy rounds installed: a decoy without a warhead does no damage in battles the campaign settles");
    }

    // value(section, key): the ammunition file's text for a key.
    internal static bool IsDecoy(Func<string, string, string> value)
    {
        string Text(string section, string key) => (value(section, key) ?? "").Split(new[] { "//" }, StringSplitOptions.None)[0].Trim();
        return Text("General", "Type").Equals("Missile", StringComparison.OrdinalIgnoreCase)
            && double.TryParse(Text("WarheadData", "Power"), NumberStyles.Float, CultureInfo.InvariantCulture, out double stated) && stated <= 0;
    }

    // Postfix on UnitCatalog.Weapon(string); DCM keeps the spec for the session.
    internal static void AfterWeapon(string __0, object __result)
    {
        if (stopped || __result == null || string.IsNullOrEmpty(__0)) return;
        try
        {
            if (!decoys.TryGetValue(__0, out bool decoy))
            {
                var file = PalletStrikes.Open(__0);
                decoys[__0] = decoy = file != null && IsDecoy(file);
            }
            if (!decoy || (double)power.GetValue(__result) != usual) return;
            power.SetValue(__result, Nothing);
            Api.Log("decoy rounds: " + __0 + " has no warhead and does no damage");
        }
        catch (Exception ex) { Stop(ex); }
    }
}
