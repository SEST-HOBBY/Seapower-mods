using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using DynamicCampaignMod.Core.Data;
using DynamicCampaignMod.Core.Geo;
using DynamicCampaignMod.Core.Sim;
using DynamicCampaignMod.Core.State;
using HarmonyLib;

// Mod code reads the internal types of the mods it builds on this way.
[assembly: IgnoresAccessChecksTo("DynamicCampaignMod")]

// Stands in for the Construction Extension for Dynamic Campaign Mod
// (DCMBuildings.dll, Workshop 3849094699), which is not in the references and may
// not be passed on. MNO's own code: the names, parameters and fields that
// runtime/BuilderNuclear.cs looks for, and the least behind them that shows what
// reaches the rules. BuilderNuclearTests.cs uses it, and the real one if it has it.
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    internal sealed class IgnoresAccessChecksToAttribute : Attribute { public IgnoresAccessChecksToAttribute(string name) { } }
}

namespace DCMBuildings
{
    public sealed class SiloShot { public int SalvoId, SiloId, Warheads; public double Lat, Lon, BlastNm; public string Defender, Target, Attacker; public bool Nuclear, Decoy, Child, Lead, Bus; }
    public sealed class MissileBuy { public string Side, Missile; public bool Nuclear; public DateTime Ready; }
    public sealed class Installation { public int Id; public string Type, Name, Side, Missile; public double Lat, Lon; public bool Built; public DateTime ReadyAt; public List<object> Launchers; }
    public sealed class InstallationDef { public bool IsSilo => true; public bool IsLauncher => false; }
    public sealed class ModState
    {
        public List<Installation> Installations = new List<Installation>(); public List<SiloShot> SiloShots = new List<SiloShot>(); public List<MissileBuy> MissileBuys = new List<MissileBuy>();
        public bool NukesUsed; internal double Uranium;
    }
    internal static class Settings { public static bool StrategicWarfare { get; set; } public static bool NuclearWarfare { get; set; } }
    internal static class Store
    {
        private static readonly ConditionalWeakTable<CampaignState, ModState> table = new ConditionalWeakTable<CampaignState, ModState>();
        public static ModState Of(CampaignState s) => table.GetValue(s, _ => new ModState());
        public static bool TryGet(CampaignState s, out ModState m) => table.TryGetValue(s, out m);
    }
    internal static class Installations { public static InstallationDef Def(Installation i) => new InstallationDef(); }
    internal static class Missiles { public static void AddParts(ModState m, string side, double amount) { } }

    internal static class Nuclear
    {
        internal static void AddUranium(ModState m, string side, double amount) => m.Uranium += amount;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Refusal(CampaignState s, Installation silo, bool mirv, int launcher = -1) =>
            !Settings.StrategicWarfare || !Settings.NuclearWarfare ? "off" : s.Now < silo.ReadyAt ? "reloading" : null;

        public static string RangeRefusal(Installation silo, GeoPoint at, int launcher = -1) => null;

        private static SiloShot Send(CampaignState s, Installation silo, GeoPoint at, bool decoy = false)
        {
            var near = s.Definition.bases.OrderBy(b => GeoPoint.DistanceNm(s.Position(b), at)).First();
            var salvo = new Salvo { Id = s.NextId(), Name = silo.Name, SideId = silo.Side, Position = new GeoPoint(silo.Lat, silo.Lon), SpeedKnots = 14000, Weapon = "wp_ss-1c", Count = 1, LaunchedAt = s.Now, LaunchedFrom = new GeoPoint(silo.Lat, silo.Lon) };
            if (!decoy) salvo.BaseId = near.id;
            salvo.Route.Add(new RoutePoint { Point = at });
            s.Salvos.Add(salvo);
            var shot = new SiloShot { SalvoId = salvo.Id, SiloId = silo.Id, Lat = at.Lat, Lon = at.Lon, Defender = s.OwnerOf(near.id), Target = near.name, Attacker = silo.Side, Nuclear = !decoy, Decoy = decoy, Warheads = 1, BlastNm = 2 };
            Store.Of(s).SiloShots.Add(shot);
            return shot;
        }

        public static string Fire(CampaignState s, Installation silo, GeoPoint at, bool mirv, bool ai, out bool ok, int launcher = -1, List<GeoPoint> targets = null)
        {
            ok = false;
            if (Refusal(s, silo, mirv, launcher) is string no) return no;
            silo.ReadyAt = s.Now.AddHours(48);
            // The real one splits a missile on its way; its warheads and decoys arrive one by one.
            if (!mirv) Send(s, silo, at);
            else
            {
                for (int i = 0; i < 3; i++) { var part = Send(s, silo, at); part.Child = true; part.Lead = i == 0; }
                Send(s, silo, at, true).Child = true;
                Will(s, silo.Side, 15, "We used nuclear weapons");
            }
            if (!ai) Store.Of(s).NukesUsed = true;
            ok = true;
            return "fired";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Detonate(CampaignState s, Salvo salvo, SiloShot shot)
        {
            if (shot.Defender != null) Will(s, shot.Defender, 10, "Nuclear strike on " + shot.Target);
            if (!shot.Child) Will(s, shot.Attacker, 5, "We used nuclear weapons");
            return salvo.BaseId != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Will(CampaignState s, string side, double amount, string why) => WarWill.EventCard(s, side, -amount, why, true);

        // As the real one's AI once the player has used one.
        internal static void RunAi(CampaignState s)
        {
            if (Store.TryGet(s, out var m) && m.NukesUsed)
                foreach (var silo in m.Installations.Where(i => !s.IsPlayerSide(i.Side)).ToList())
                    if (Refusal(s, silo, false) == null) Fire(s, silo, s.Position(s.Definition.bases.First(b => s.IsPlayerSide(s.OwnerOf(b.id)))), false, true, out _);
        }
    }

    internal static class Strategic
    {
        internal static bool ShootDown;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Arrive(CampaignState s, Salvo salvo, ref string result)
        {
            if (!Store.TryGet(s, out var m) || !(m.SiloShots.FirstOrDefault(x => x.SalvoId == salvo.Id) is SiloShot shot)) return true;
            m.SiloShots.Remove(shot);
            if (ShootDown) salvo.Count = 0;
            if (salvo.Count > 0 && !shot.Decoy && Nuclear.Detonate(s, salvo, shot)) return true;
            s.Salvos.Remove(salvo);
            result = null;
            return false;
        }
    }

    internal static class Patches
    {
        public static void Apply()
        {
            var harmony = new Harmony("stand.in");
            harmony.Patch(AccessTools.Method(typeof(BaseStrikes), "Arrive", new[] { typeof(Salvo) }), new HarmonyMethod(typeof(Patches), nameof(ArrivePrefix)));
            harmony.Patch(AccessTools.Method(typeof(CampaignSim), "Advance", new[] { typeof(DateTime) }), null, new HarmonyMethod(typeof(Patches), nameof(AfterAdvance)));
        }
        private static bool ArrivePrefix(CampaignState ____state, Salvo __0, ref string __result) => Strategic.Arrive(____state, __0, ref __result);
        private static void AfterAdvance(CampaignSim __instance) => Nuclear.RunAi(__instance.State);
    }
}
