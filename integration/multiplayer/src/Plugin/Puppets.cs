using System;
using System.Collections.Generic;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace MNO.Multiplayer.Game
{
    /// <summary>On a guest, puts each unit where the host's game has it.</summary>
    internal sealed class Puppets
    {
        private readonly PlaybackClock _clock = new PlaybackClock();
        private double _heardUpTo = double.NegativeInfinity;

        public void Reset() { _heardUpTo = double.NegativeInfinity; }

        public void Place(SnapshotBuffer buffer, double localNow)
        {
            if (!Singleton<ObjectsManager>.InstanceExists()) return;
            if (buffer.NewestTime > _heardUpTo) { _heardUpTo = buffer.NewestTime; }
            if (double.IsNegativeInfinity(buffer.NewestTime)) return;
            _clock.Heard(buffer.NewestTime, localNow);
            double t = _clock.Now(localNow, buffer.Delay);

            var units = Singleton<ObjectsManager>.Instance._listOfAllUnits;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.IsDestroyed) continue;
                UnitState s;
                if (!buffer.TryGet(u.UniqueID, t, out s)) continue;

                var geo = u._geoPosition;
                geo._latitude = s.Latitude; geo._longitude = s.Longitude;
                bool surface = u._type == ObjectBase.ObjectType.Vessel || u._type == ObjectBase.ObjectType.LandUnit;
                if (!surface) geo._height = s.Height;

                var tr = u.transform;
                Vector3 p = Utils.longLatToLocalV3(geo, Globals._currentCenterTile);
                // A surface ship keeps the height the guest's own sea gives it, so
                // it rides the guest's waves and not a number from another machine.
                if (surface) p.y = tr.position.y;
                Vector3 e = tr.eulerAngles;
                var rot = Quaternion.Euler(e.x, Utils.TrueHeadingToUnityYaw(s.Course, geo), e.z);

                var rb = u.RigidBody;
                if (rb != null) { rb.position = p; rb.rotation = rot; }
                tr.SetPositionAndRotation(p, rot);
                u._geoPosition = geo;
            }
        }
    }

    /// <summary>What a guest's own game must not do while it shows a host's battle.</summary>
    internal static class GuestPatches
    {
        public static void Apply()
        {
            var harmony = new Harmony(Plugin.Id);
            // Each patch stands alone: if a game update renames a method, that one
            // feature is switched off with a line in the log and the rest still load.
            Try(harmony, typeof(AI), "OnFixedUpdate", nameof(SkipOnGuest), "guest units decide nothing for themselves");
            Try(harmony, typeof(AI), "OnUpdate", nameof(SkipOnGuest), "guest units decide nothing for themselves (per frame)");
        }

        private static void Try(Harmony harmony, Type type, string method, string prefix, string what)
        {
            try
            {
                var target = AccessTools.Method(type, method, Type.EmptyTypes);
                if (target == null) { Plugin.Out.LogWarning("Not found in this game version: " + type.Name + "." + method + ". Off: " + what + "."); return; }
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(GuestPatches), prefix));
            }
            catch (Exception e) { Plugin.Out.LogWarning("Could not hook " + type.Name + "." + method + " (" + e.Message + "). Off: " + what + "."); }
        }

        private static bool SkipOnGuest() { return !Plugin.GuestInBattle; }
    }
}
