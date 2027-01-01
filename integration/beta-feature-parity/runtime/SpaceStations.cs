using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// What satellites do for a side. The numbers are kept in saves: never change one.
internal enum SpaceService { Radar = 0, Camera = 1, Signals = 2, Comms = 3, Navigation = 4, Warning = 5 }

// What a place on the ground does for them. A service needs its stations to get
// its pictures and orders through; Launch sends new satellites up, Jam disturbs
// the enemy's, Shoot has missiles that reach low orbits.
[Flags]
internal enum StationRole { Radar = 1, Camera = 2, Signals = 4, Comms = 8, Navigation = 16, Warning = 32, Launch = 64, Jam = 128, Shoot = 256 }

// The ground stations of the satellites in Global Command Operations. Real
// places; positions as in Wikipedia's articles on them (read 1 January 2027;
// Korla, Kashgar, Sanya, Miyun and Katsuura are the town's, the station is near
// it). What each does is simplified from published accounts, and which of them
// jam and how many missiles they have is MNO's own judgement. Pure C#, no game
// types and no data from another mod.
internal sealed class GroundStation : StrikeSite
{
    internal readonly StationRole Roles;
    internal readonly int Missiles; // against satellites

    private GroundStation(int number, string id, string nation, string name, double lat, double lon, StationRole roles, int missiles = 0) : base(-9100 - number, id, nation, name, lat, lon)
    {
        Roles = roles; Missiles = missiles;
    }

    private const StationRole Pictures = StationRole.Radar | StationRole.Camera, Control = StationRole.Comms | StationRole.Navigation;

    internal static readonly GroundStation[] All =
    {
        new GroundStation(1, "gs_schriever", "US", "Schriever control centre", 38.803, -104.526, Control | StationRole.Jam),
        new GroundStation(2, "gs_vandenberg", "US", "Vandenberg launch site", 34.751, -120.520, Pictures | StationRole.Launch),
        new GroundStation(3, "gs_canaveral", "US", "Cape Canaveral launch site", 28.489, -80.578, StationRole.Launch),
        new GroundStation(4, "gs_kaena", "US", "Kaena Point tracking station", 21.561, -158.239, Pictures | StationRole.Comms),
        new GroundStation(5, "gs_guam", "US", "Guam tracking station", 13.576, 144.924, Pictures | Control | StationRole.Jam),
        new GroundStation(6, "gs_diego", "US", "Diego Garcia tracking station", -7.313, 72.411, Pictures | Control),
        new GroundStation(7, "gs_newboston", "US", "New Boston tracking station", 42.942, -71.636, Pictures | StationRole.Comms),
        new GroundStation(8, "gs_clear", "US", "Clear warning radar", 64.291, -149.187, StationRole.Warning),
        new GroundStation(9, "gs_pituffik", "US", "Pituffik warning radar", 76.531, -68.703, StationRole.Warning | StationRole.Comms),
        new GroundStation(10, "gs_fylingdales", "UK", "Fylingdales warning radar", 54.359, -0.670, StationRole.Warning),
        new GroundStation(11, "gs_menwith", "UK", "Menwith Hill station", 54.008, -1.690, StationRole.Signals),
        new GroundStation(12, "gs_oakhanger", "UK", "Oakhanger station", 51.115, -0.893, StationRole.Comms),
        new GroundStation(13, "gs_pinegap", "Australia", "Pine Gap station", -23.800, 133.738, StationRole.Signals | StationRole.Warning),
        new GroundStation(14, "gs_exmouth", "Australia", "Exmouth station", -21.816, 114.166, StationRole.Comms),
        new GroundStation(15, "gs_tanegashima", "Japan", "Tanegashima launch site", 30.400, 130.970, StationRole.Launch),
        new GroundStation(16, "gs_katsuura", "Japan", "Katsuura tracking station", 35.150, 140.317, Pictures | Control),
        new GroundStation(17, "gs_kourou", "France", "Kourou launch site", 5.169, -52.690, StationRole.Launch),
        new GroundStation(18, "gs_fucino", "Italy", "Fucino station", 41.979, 13.601, Pictures | Control),
        new GroundStation(19, "gs_svalbard", "Norway", "Svalbard satellite station", 78.230, 15.408, Pictures),
        new GroundStation(20, "gs_vardo", "Norway", "Vardo radar", 70.367, 31.128, StationRole.Warning),
        new GroundStation(21, "gs_sriharikota", "India", "Sriharikota launch site", 13.720, 80.230, StationRole.Launch),
        new GroundStation(22, "gs_hassan", "India", "Hassan control centre", 13.072, 76.099, Pictures | StationRole.Signals | Control),
        new GroundStation(23, "gs_kalam", "India", "Abdul Kalam Island test range", 20.758, 87.084, StationRole.Shoot, 3),   // the test of 27 March 2019
        new GroundStation(24, "gs_naro", "South_Korea", "Naro launch site", 34.432, 127.535, StationRole.Launch | Pictures),
        new GroundStation(25, "gs_palmachim", "Israel", "Palmachim launch site", 31.898, 34.691, StationRole.Launch | Pictures),
        new GroundStation(26, "gs_xian", "China", "Xi'an satellite control centre", 34.251, 109.018, Control | StationRole.Signals | StationRole.Jam),
        new GroundStation(27, "gs_kashgar", "China", "Kashgar tracking station", 39.468, 75.994, Pictures | StationRole.Comms),
        new GroundStation(28, "gs_sanya", "China", "Sanya receiving station", 18.253, 109.504, Pictures | StationRole.Signals | StationRole.Jam),
        new GroundStation(29, "gs_miyun", "China", "Miyun receiving station", 40.374, 116.839, Pictures | StationRole.Navigation),
        new GroundStation(30, "gs_jiuquan", "China", "Jiuquan launch site", 40.958, 100.291, StationRole.Launch),
        new GroundStation(31, "gs_taiyuan", "China", "Taiyuan launch site", 38.849, 111.608, StationRole.Launch),
        new GroundStation(32, "gs_xichang", "China", "Xichang launch site", 28.246, 102.027, StationRole.Launch | StationRole.Shoot, 4), // the test of 11 January 2007
        new GroundStation(33, "gs_wenchang", "China", "Wenchang launch site", 19.614, 110.951, StationRole.Launch),
        new GroundStation(34, "gs_korla", "China", "Korla test site", 41.726, 86.175, StationRole.Shoot | StationRole.Jam | StationRole.Warning, 8),
        new GroundStation(35, "gs_titov", "Russia", "Titov space control centre", 55.594, 37.047, Pictures | StationRole.Signals | Control | StationRole.Jam),
        new GroundStation(36, "gs_ussuriysk", "Russia", "Galenki station", 44.016, 131.757, Pictures | StationRole.Signals | Control | StationRole.Jam),
        new GroundStation(37, "gs_serpukhov", "Russia", "Serpukhov-15 warning centre", 55.068, 37.041, StationRole.Warning),
        new GroundStation(38, "gs_plesetsk", "Russia", "Plesetsk launch site", 62.926, 40.578, StationRole.Launch | StationRole.Shoot, 6), // where Nudol was tested
        new GroundStation(39, "gs_vostochny", "Russia", "Vostochny launch site", 51.885, 128.335, StationRole.Launch),
        new GroundStation(40, "gs_semnan", "Iran", "Semnan launch site", 35.235, 53.922, StationRole.Launch | StationRole.Jam),
        new GroundStation(41, "gs_sohae", "North_Korea", "Sohae launch site", 39.660, 124.705, StationRole.Launch | StationRole.Jam)
    };

    internal static GroundStation Of(int order) => order < 0 ? All.FirstOrDefault(s => s.Order == order) : null;
    internal static GroundStation Of(string id) => All.FirstOrDefault(s => s.Id == id);

    internal static StationRole RoleOf(SpaceService s) => (StationRole)(1 << (int)s);
    internal bool Does(StationRole role) => (Roles & role) != 0;

    // ---- Under attack: MNO's own judgement -------------------------------------
    // Dishes and halls are soft, and so large that nothing is destroyed for good:
    // a station is out of action for a time, ten days at most. Half of that time
    // for half the weight; less than Least does nothing that counts.
    internal const double OutMost = 240, OutWeight = 2000, Least = 100;
    internal static double OutHours(double weight) => weight < Least ? 0 : OutMost * Math.Min(1, weight / OutWeight);

    internal static string Did(double hours) => hours < 1 ? "little damage was done" : "out of action for " + hours.ToString("0", CultureInfo.InvariantCulture) + " h";
    private static readonly Regex done = new Regex(@"^(?:little damage was done|out of action for (?<hours>\d+) h)$", RegexOptions.CultureInvariant);
    internal static bool Read(string text, out int hours)
    {
        var m = done.Match(text ?? "");
        hours = m.Groups["hours"].Success ? int.Parse(m.Groups["hours"].Value, CultureInfo.InvariantCulture) : 0;
        return m.Success;
    }
    internal static string Stamp(int hours) => hours > 0 ? "STATION OUT " + hours + " H" : "LITTLE DAMAGE";

    // ---- In words ----------------------------------------------------------------

    internal static string Words(SpaceService s) => s switch
    {
        SpaceService.Radar => "radar pictures", SpaceService.Camera => "camera pictures", SpaceService.Signals => "signals", SpaceService.Comms => "communications", SpaceService.Navigation => "navigation", _ => "missile warning"
    };

    // As in "radar satellites".
    internal static string Kinds(SpaceService s) => s == SpaceService.Radar ? "radar" : s == SpaceService.Camera ? "camera" : Words(s);

    internal string Tasks()
    {
        var tasks = new List<string>();
        foreach (SpaceService s in Enum.GetValues(typeof(SpaceService))) if (Does(RoleOf(s))) tasks.Add(Words(s));
        if (Does(StationRole.Launch)) tasks.Add("launches");
        if (Does(StationRole.Jam)) tasks.Add("jamming");
        if (Does(StationRole.Shoot)) tasks.Add("missiles against satellites");
        return string.Join(", ", tasks);
    }

    internal override string Label => "ground station";
    internal override string Kind => "ground station, " + WorldSidesRules.Name(Nation);
    internal override string Done => "station out of action";
    internal override string Effect => "It serves the enemy's satellites: " + Tasks() + ". While it is out of action they do less for him.";
}
