using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// Which aircraft fly Global Command Operations' airlift, nation by nation.
//
// Dynamic Campaign Mod names one transport per nation ("convoys"."airlifts" in
// campaign.json) and gives it one load, 15 t, unless it is a C-141B, an Il-62 or
// an Il-18. Here a nation has a list: a depot's transports come in pairs, each of
// the next type, so the C-17As stand beside the civil freighters the US Air Force
// hires from its Civil Reserve Air Fleet. The first is the campaign file's too,
// so a game without this has it alone.
//
// integration/world-sandbox/landings_airlift.py holds the same lists and loads
// with their sources; tools/tests/test_landings_airlift.py compares the two.
// Pure C#, no types of the game or of DCM.
internal static class AirliftTypes
{
    private const string C17 = "usaf_c-17a", C130 = "usmc_kc-130t", Cargolux = "civ_b747_8f_cargolux", Kalitta = "civ_b777_300ersf_kalitta", Il76 = "wp_il-76md", C130E = "usaf_c-130";

    private static readonly Dictionary<string, string[]> Fleets = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["US"] = new[] { C17, "civ_b747_8f_atlas_air", Kalitta },
        ["UK"] = new[] { C17, "uk_a400m_airdroop-para" },
        ["Australia"] = new[] { C17, C130 },
        ["Canada"] = new[] { C17, C130 },
        ["India"] = new[] { C17, C130 },
        ["Qatar"] = new[] { C17, C130 },
        ["UAE"] = new[] { C17, C130 },
        ["Kuwait"] = new[] { C130, C17 },
        ["Netherlands"] = new[] { C130, C17 },
        ["Norway"] = new[] { C130, C17 },
        ["Poland"] = new[] { C130, C17 },
        ["Sweden"] = new[] { C130, C17 },
        ["Belgium"] = new[] { "bel_a400m_airdroop-para", Cargolux },
        ["Denmark"] = new[] { C130, Cargolux },
        ["Italy"] = new[] { C130, Cargolux },
        ["Germany"] = new[] { "ger_a400m_airdroop-para", "civ_b747_8i_lufthansa" },
        ["Turkey"] = new[] { "tur_a400m_airdroop-para", "civ_a330_200_turkish" },
        ["France"] = new[] { "fr_a400m_airdroop-para" },
        ["Spain"] = new[] { "spa_a400m_airdroop-para" },
        ["Greece"] = new[] { "haf_c-130h" },
        ["Japan"] = new[] { C130, "civ_b777_300er_ana" },
        ["South_Korea"] = new[] { C130, "civ_b747_8i_korean_air" },
        ["RoC"] = new[] { C130, "civ_b747_400_china_airlines" },
        ["Singapore"] = new[] { C130, "civ_b777_300er_singapore" },
        ["Brazil"] = new[] { C130 },
        ["Chile"] = new[] { C130 },
        ["Egypt"] = new[] { C130 },
        ["Israel"] = new[] { C130 },
        ["NewZealand"] = new[] { C130 },
        ["Philippines"] = new[] { C130 },
        ["Saudi"] = new[] { C130 },
        ["Thailand"] = new[] { C130 },
        ["Morocco"] = new[] { C130E },
        ["Nigeria"] = new[] { C130E },
        ["Kenya"] = new[] { C130E },
        ["South_Africa"] = new[] { C130E },
        ["China"] = new[] { "plaaf_y-20a", "civ_b747_400_air_china" },
        ["Russia"] = new[] { Il76, "civ_il-76td" },
        ["North_Korea"] = new[] { Il76, "civ_il-76td" },
        ["Iran"] = new[] { "ir_il-76md", "civ_a340_600_mahan_air" },
        ["Indonesia"] = new[] { "ind_a400m_airdroop-para", C130 },
        ["Pakistan"] = new[] { Il76 },
        ["Vietnam"] = new[] { Il76 },
        ["Algeria"] = new[] { Il76 },
    };

    // Tonnes an aircraft carries on a mission; any other type keeps DCM's 15.
    private static readonly Dictionary<string, double> Loads = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        [C17] = 58,
        ["bel_a400m_airdroop-para"] = 28, ["fr_a400m_airdroop-para"] = 28, ["ger_a400m_airdroop-para"] = 28, ["ind_a400m_airdroop-para"] = 28,
        ["spa_a400m_airdroop-para"] = 28, ["tur_a400m_airdroop-para"] = 28, ["uk_a400m_airdroop-para"] = 28,
        ["plaaf_y-20a"] = 50,
        [Il76] = 36, ["ir_il-76md"] = 36, ["civ_il-76td"] = 36,
        ["civ_b747_8f_atlas_air"] = 100, [Cargolux] = 100, [Kalitta] = 76,
        ["civ_b747_8i_lufthansa"] = 38, ["civ_b747_8i_korean_air"] = 38,
        ["civ_b747_400_air_china"] = 35, ["civ_b747_400_china_airlines"] = 35,
        ["civ_b777_300er_ana"] = 35, ["civ_b777_300er_singapore"] = 35,
        ["civ_a340_600_mahan_air"] = 33,
        ["civ_a330_200_turkish"] = 25,
    };

    // The airliners' own names give the airline and a registration, not the type.
    internal static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["civ_b747_8f_atlas_air"] = "747-8F (Atlas Air)", [Cargolux] = "747-8F (Cargolux)", [Kalitta] = "777-300ERSF (Kalitta Air)",
        ["civ_b747_8i_lufthansa"] = "747-8 (Lufthansa)", ["civ_b747_8i_korean_air"] = "747-8 (Korean Air)",
        ["civ_b747_400_air_china"] = "747-400 (Air China)", ["civ_b747_400_china_airlines"] = "747-400 (China Airlines)",
        ["civ_b777_300er_ana"] = "777-300ER (ANA)", ["civ_b777_300er_singapore"] = "777-300ER (Singapore Airlines)",
        ["civ_a340_600_mahan_air"] = "A340-600 (Mahan Air)", ["civ_a330_200_turkish"] = "A330-200 (Turkish Airlines)",
    };

    private static readonly HashSet<string> Every = new HashSet<string>(Fleets.Values.SelectMany(f => f), StringComparer.Ordinal);

    internal static bool Flies(string unit) => unit != null && Every.Contains(unit);

    internal static double? Load(string unit) => unit != null && Loads.TryGetValue(unit, out double t) ? t : (double?)null;

    // The type of a depot's next pair: the one on its nation's list it has
    // fewest of, the first of them when they are level. Null: the campaign's own.
    internal static string Next(string nation, IEnumerable<string> standing, Func<string, bool> there)
    {
        if (nation == null || !Fleets.TryGetValue(nation, out var list)) return null;
        var have = standing.GroupBy(u => u ?? "", StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        return list.Where(there).OrderBy(u => have.TryGetValue(u, out int n) ? n : 0).FirstOrDefault();
    }

    internal static IReadOnlyDictionary<string, string[]> All => Fleets;
}
