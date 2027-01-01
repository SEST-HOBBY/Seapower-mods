using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Missiles dropped from a transport in a pallet box, in a battle (owner's play
// test, 1 January 2027: boxes of LRASM left the MC-130J, sank, and "nothing at
// all" came out of them). The boxes' files describe the release for the
// MultiStageMissiles plugin of the Euromod Anchorchain Expansion Pack, which
// has been missing from Steam since 29 December 2026. Without it the game knows
// the box only: an unguided missile that is gone after 40 s.
//
// 1. While that plugin does not drive a box, its missiles are launched here, at
//    the times its file gives. Each is made and launched with the calls the
//    game uses for a missile on a wing station (WeaponSystemHardpoint), from
//    the same aircraft, so its guidance, flight, hits and score are the game's.
// 2. Owner, same day: "I would like them to go to different targets if
//    possible". The player's boxes share their missiles out: a strike plan's
//    over the plan's targets, any other over the hostile ships (or, for a
//    target on land, land targets) near the one aimed at. Also when the plugin
//    does the launching. The right-click menu of the aircraft switches it
//    (StrikeMenu.cs).
//
// Original code. A box is told by its own file (PalletStrikesRules.cs). On any
// fault the boxes fall as they do in the game alone, with one line in the log.
internal static class PalletRelease
{
    private const string HarmonyId = "io.github.sest-hobby.pallet-release";
    private const float Metre = 1 / 67.2f;              // the game's length unit is 67.2 m
    private const float NoseDown = 60;                  // degrees as a missile leaves the hanging box
    internal const double Near = 10;                    // nm round the target aimed at
    private const double Beside = 60;                   // m; a missile launched this near a box is from it

    private sealed class Falling
    {
        internal Missile Box;
        internal ObjectBase From, Aimed;
        internal PalletBox Kind;
        internal string AmmoId;
        internal AmmunitionParameters Round;            // what its missiles may attack
        internal int Out = -1, Shown = -1;              // -1: not looked at yet
        internal bool Theirs;                           // the plugin drives it
        internal GameObject Part;
        internal readonly HashSet<ObjectBase> Hit = new HashSet<ObjectBase>();
    }

    private static readonly List<Falling> falling = new List<Falling>();
    private static readonly Dictionary<ObjectBase, int> sent = new Dictionary<ObjectBase, int>();       // while boxes are in the air
    private static readonly Dictionary<string, PalletBox> kinds = new Dictionary<string, PalletBox>();
    private static bool stopped, launching, installed;

    // Whether the player's boxes share their missiles out over several targets.
    internal static bool Share = true;
    internal static bool On => installed && !stopped;

    internal static HookPlan[] Plan(Assembly game) => new[]
    {
        new HookPlan(Api.Method(typeof(Missile), "Container_Launch", typeof(void), typeof(ObjectBase), typeof(Vector3), typeof(Vector3), typeof(WeaponSystem)), typeof(PalletRelease), nameof(BeforeLaunch), nameof(AfterLaunch), null, null),
        new HookPlan(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(PalletRelease), null, nameof(AfterUpdate), null, null)
    };

    internal static void Start(Assembly game, bool share)
    {
        try
        {
            Share = share;
            foreach (var h in Plan(game)) h.Apply(HarmonyId);
            installed = true;
            Api.Log("pallet release installed: missiles leave their pallet without the Euromod Expansion Pack, and " + (share ? "share out their targets" : "all take the pallet's target"));
        }
        catch (Exception ex) { stopped = true; Api.LogFailure("pallet release not installed; a dropped pallet needs the Euromod Anchorchain Expansion Pack", ex); }
    }

    private static void Stop(Exception ex)
    {
        stopped = true;
        falling.Clear(); sent.Clear();
        Api.LogFailure("pallet release stopped; a dropped pallet needs the Euromod Anchorchain Expansion Pack", ex);
    }

    // The box of this name, or null.
    internal static PalletBox Kind(string ammoId)
    {
        if (string.IsNullOrEmpty(ammoId)) return null;
        if (kinds.TryGetValue(ammoId, out var known)) return known;
        PalletBox box = null;
        try
        {
            var file = PalletStrikes.Open(ammoId);
            box = file == null ? null : PalletBox.Read(file);
            if (box != null && !box.Carries(PalletBox.Speed(PalletStrikes.Open(box.Round)))) box = null;
        }
        catch (Exception ex) { box = null; Api.LogFailure(ammoId + " could not be read as a pallet box", ex); }
        return kinds[ammoId] = box;
    }

    // ---- The launches the game (or the plugin) makes.

    internal static void AfterLaunch(Missile __instance)
    {
        if (stopped || launching || __instance?._ap == null) return;
        try
        {
            var kind = Kind(__instance._ap._ammunitionFileName);
            if (kind == null || __instance._launchMalfunction.Value || falling.Any(f => ReferenceEquals(f.Box, __instance))) return;
            if (falling.Count == 0) sent.Clear();
            falling.Add(new Falling { Box = __instance, From = __instance._launchPlatform, Aimed = __instance.CurrentIntendedTargetObject, Kind = kind, AmmoId = __instance._ap._ammunitionFileName });
        }
        catch (Exception ex) { Stop(ex); }
    }

    // A missile the plugin lets out of a box gets its own target too.
    internal static void BeforeLaunch(Missile __instance, ref ObjectBase __0, ref Vector3 __1)
    {
        if (stopped || launching || falling.Count == 0 || __0 == null || __instance?._ap == null) return;
        try
        {
            foreach (var f in falling)
            {
                if (!f.Theirs || f.Box == null || f.Kind.Round != __instance._ap._ammunitionFileName || (f.Box.transform.position - __instance.transform.position).magnitude > Beside * Metre) continue;
                var target = Choose(f);
                if (target == null) return;
                __0 = target;
                __1 = target.transform.position;
                return;
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Each frame.

    internal static void AfterUpdate()
    {
        if (stopped || falling.Count == 0) return;
        try
        {
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i];
                if (f.Box == null || f.Box.IsDestroyed) { End(f); falling.RemoveAt(i); continue; }
                double seconds = GameTime.missionElapsedTime - f.Box._launchTime;
                if (f.Out < 0)
                {
                    // A box out of a saved game: those that were due have left it before.
                    f.Out = f.Kind.Due(seconds);
                    f.Theirs = f.Box.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "MissileStageDriver");
                }
                // A dud box (the game's weapon failures) falls with its missiles.
                if (f.Theirs || f.Box._launchMalfunction.Value) continue;
                Show(f, seconds);
                try { for (int due = f.Kind.Due(seconds); f.Out < due; f.Out++) Launch(f, f.Kind.Drops[f.Out]); }
                catch (Exception ex) { falling.RemoveAt(i); Api.LogFailure("pallet release: " + f.AmmoId + " stopped after " + f.Out + " of " + f.Kind.Count + " missiles", ex); }
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void End(Falling f)
    {
        if (f.Theirs || f.Out < 0) return;
        Api.Log("pallet release: " + f.AmmoId + ": " + f.Out + " of " + f.Kind.Count + " x " + f.Kind.Round + " launched at " + f.Hit.Count + " target(s)");
    }

    // As WeaponSystemHardpoint makes a missile for a wing station and launches it.
    private static void Launch(Falling f, PalletBox.Drop d)
    {
        var box = f.Box;
        var from = box._launchPlatform;
        if (from == null) from = null;                  // Unity's null: the aircraft is gone, the missile flies all the same
        var system = from == null ? null : box._weaponSystem;
        var ap = new AmmunitionParameters(f.Kind.Round, 0, system);
        if (d.Fall > 0) ap._dropDuration = (float)d.Fall;
        var made = Singleton<PoolManager>.Instance.getWeapon(f.Kind.Round, ap._type, box.transform, true);
        var round = made == null ? null : made.GetComponent<Missile>();
        if (round == null) { if (made != null) UnityEngine.Object.Destroy(made); throw new InvalidOperationException(f.Kind.Round + " is no missile the game can make"); }
        round.init(from, Vector3.zero, ap);
        round.setSensorData(round.getWeaponInstance()._sensorData);
        round.setName(ap._displayedName);
        round.setObjectIniName(f.Kind.Round);
        round.setNation(box.getNation());
        round.inheritTaskforce(box);
        float yaw = box.transform.eulerAngles.y;
        round.transform.SetPositionAndRotation(box.transform.TransformPoint(new Vector3(d.X, d.Y, d.Z) * Metre), Quaternion.Euler(NoseDown, yaw, 0));
        round._teleportProtection = true;
        // The report has the box as the weapon spent; its missiles score for the same unit.
        round._skipWeaponReportLaunch = true;
        float mass = from?._obp == null ? 0 : from._obp._loadoutMass;
        var target = Choose(f);
        launching = true;
        try { round.Container_Launch(target, target != null ? target.transform.position : box.AimPointGeoPosition.ToUnity(), Vector3.zero, system); }
        finally { launching = false; }
        if (from?._obp != null) from._obp._loadoutMass = mass;          // the box's weight has gone already
        round._weaponReportSource = box._weaponReportSource;
        round._alignmentUID = -1;                       // the aircraft need not hold its nose on the target
        round._velocityInKnots = box._velocityInKnots;  // it falls from the box, not from the aircraft
        if (target != null) f.Hit.Add(target);
    }

    // ---- The targets.

    // The next missile's target; null = the place the box was aimed at.
    private static ObjectBase Choose(Falling f)
    {
        var aimed = f.Box.CurrentIntendedTargetObject ?? f.Aimed;
        var among = new List<ObjectBase>();
        if (TacticalPicture.Alive(aimed)) among.Add(aimed);
        if (Share && TacticalPicture.Playing && f.From != null && f.From._taskforce == TacticalPicture.Side && aimed != null)
            foreach (var o in StrikePlanner.Targets(f.From, f.AmmoId, aimed) ?? Around(aimed))
                if (!among.Contains(o) && Fits(f, o)) among.Add(o);
        if (among.Count == 0) return null;
        var t = among[PalletBox.Next(among.Select(o => sent.TryGetValue(o, out int n) ? n : 0).ToList())];
        sent[t] = (sent.TryGetValue(t, out int had) ? had : 0) + 1;
        return t;
    }

    // Within reach of the box and a target for its missiles: a box of land-attack
    // missiles takes a ship where the missiles in it do not.
    private static bool Fits(Falling f, ObjectBase o)
    {
        var box = f.Box;
        f.Round = f.Round ?? new AmmunitionParameters(f.Kind.Round, 0, null);
        if (TacticalPicture.Contact(o) == null || !box.DoesAmmoMatchTarget(f.Round, o, out _, false)) return false;
        double units = (o.transform.position - box.transform.position).magnitude;
        return units >= box._ap._launchRangesInUnity.x && units <= box._ap._launchRangesInUnity.y;
    }

    // Hostile ships the player's side holds near the ship aimed at, or hostile
    // land targets near the land target aimed at (owner, 1 January 2027: "both
    // land and anti-ship"), nearest first. Unknown and neutral contacts never.
    private static IEnumerable<ObjectBase> Around(ObjectBase aimed)
    {
        var v = TacticalPicture.Contact(aimed);
        bool land = aimed is LandUnit;                  // a base or battery: others on land, never a ship
        if (v == null || (!land && (!TacticalPicture.Kind(v, out var what) || what != ContactKind.Surface))) return new ObjectBase[0];
        var o = new List<KeyValuePair<double, ObjectBase>>();
        foreach (var p in TacticalPicture.Side.PlottingTable.LocalVehicles)
        {
            if (p.Key == null || ReferenceEquals(p.Key, aimed) || TacticalPicture.Contact(p.Key) == null || (ContactSide)(int)p.Value.CurrentRelationship() != ContactSide.Hostile) continue;
            if (land ? !(p.Key is LandUnit) : !TacticalPicture.Kind(p.Value, out var kind) || kind != ContactKind.Surface) continue;
            double nm = (p.Key.transform.position - aimed.transform.position).magnitude * TacticalRules.NmPerUnit;
            if (nm <= Near) o.Add(new KeyValuePair<double, ObjectBase>(nm, p.Key));
        }
        return o.OrderBy(x => x.Key).Select(x => x.Value);
    }

    // ---- The box on its way down: packed, then under its parachute with fewer
    // and fewer missiles. The game alone hides it as soon as it is dropped.

    private static void Show(Falling f, double seconds)
    {
        var w = f.Box._weaponInstance;
        if (w == null || w._object == null) return;
        int now = 0;
        while (now < f.Kind.Looks.Count && f.Kind.Looks[now].From <= seconds) now++;
        if (now == f.Shown) return;
        f.Shown = now;
        try
        {
            f.Box._launchObjectSwitched = true;
            if (now == 0) { if (w._mainMeshForLaunch != null) w._mainMeshForLaunch.SetActive(true); return; }
            var look = f.Kind.Looks[now - 1];
            var file = PalletStrikes.Open(f.AmmoId);
            string Text(string key) => (file("Models", key) ?? "").Split(new[] { "//" }, StringSplitOptions.None)[0].Trim();
            var model = Singleton<ResourceLoader>.Instance.getGameObjectResource(Text("ResourcesFolder") + Text("ResourcesRoot"), true);
            var part = model == null ? null : model.transform.Find(look.Mesh);
            if (part == null) return;
            var shown = UnityEngine.Object.Instantiate(part.gameObject);
            shown.transform.SetParent(w._object.transform, false);
            shown.transform.localPosition = Vector3.zero;
            shown.transform.localEulerAngles = new Vector3(look.X, look.Y, look.Z);
            var paint = w._material;
            if (paint != null) foreach (var r in shown.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = paint;
            shown.SetActive(true);
            if (w._mainMeshForLaunch != null) w._mainMeshForLaunch.SetActive(false);
            if (f.Part != null) UnityEngine.Object.Destroy(f.Part);
            f.Part = shown;
        }
        catch (Exception ex) { f.Kind.Looks.Clear(); Api.LogFailure("the look of a dropped pallet could not be drawn; its missiles leave it all the same", ex); }
    }
}
