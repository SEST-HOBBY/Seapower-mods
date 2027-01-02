#!/usr/bin/env python3
"""SEST SOUTHERN WATCH - The Northern Lifeline.

Twelve core missions and eight optional dispatches, built to the campaign
bible in docs/campaigns/southern-watch/. Australia and its regional partners
keep people, fuel and supplies moving through the northern approaches while a
maritime coercion campaign escalates into a limited regional war, October to
November 2028. Everything here is fiction: the Meridian Maritime Group, the
contested enclave, the named officers and the deployments.

WHAT THIS FILE IS

The campaign's script. build_pack.py is only the machinery that turns it into
files the game can load. Three rules hold everything together:

  1. Every unit names the mod it is there to exercise. That is enforced, not
     decorative: the builder resolves the load order and refuses to write the
     campaign if the game would read nothing of that mod when the unit spawns.
     "_vanilla" is a legal answer and means "this one is stock" - which is how
     a unit that should have come from a mod gets caught when something
     outranks it.

  2. No position is invented. Stations sit on water or ground a mission
     already in this repo (or in the stock game) has put a unit of that kind
     on, and the builder snaps to the nearest such point. The theatres are
     therefore the collection's own - the Arafura, Timor and Banda seas, the
     Coral Sea, Papua and the Darwin approaches.

  3. Experimental equipment stays in its declared branch. JATM, MALICE,
     AIM-424, Rafale F5 LRASM, the YF-23, J-36, J-50, RQ-180 and Type 004 are
     fiction; they appear in FUTURE FRONT and are labelled there. Cold War and
     retired types live in COLD SEA. The 2028 core flies conventional fits.

WHAT IS NOT PROVEN

Static resolution is not a play test. Nothing here establishes that a
helicopter can recover aboard its assigned ship, that a replenishment transfer
moves what it is tuned to, that a briefing's tanker can pass gas to its
receiver, or that a trigger fires when the game is running. SW09 is scored on
survival and a service window rather than on a transfer: HMAS Supply and
Stalwart carry a supply system (SEST RAN Fleet, tuned in SEST Replenishment
At Sea's table) that is set up to pass the missiles and torpedoes the
briefing names while the window runs, but no condition type the engine
offers can count them. The campaign's own notes say so.
"""

INFO_DESC = (
    "SOUTHERN WATCH - The Northern Lifeline. October 2028. A confrontation elsewhere in the"
    " Indo-Pacific has drawn most of America's ready combat power north. Above Australia, "
    "forged movement orders, missing cargo records and insurers refusing cover are closing "
    "the sea lanes. The Meridian Maritime Group offers escorts, inspections and access to "
    "its terminals; some of its vessels carry armed teams. When one escort fires on an "
    "Indonesian patrol in the Arafura Sea, HMAS Warramunga is the nearest warship. Over six"
    " weeks, the Australian-led task group must protect people, fuel and supplies as the "
    "confrontation spreads to the Biak enclave and Chinese carrier groups in the Banda "
    "approaches. Allied detachments, recovered intelligence and the condition of surviving "
    "ships shape the next passage. A ceasefire eventually opens a route home, but the "
    "withdrawing forces and those still prepared to attack must be distinguished."
)


# 816 Squadron RAN on Euromod's Australian MH-60R model and decal textures.
RAN_SEAHAWK = "Squadron1"

# Shared modern resident detachment; twenty aircraft leave room in the
# 48-place small field for each mission's airborne recovery package.
LANGGUR_AIR_GROUP = [
    ("usaf_f-16cm-bl52d", "Squadron1", 8),
    ("dts_saab_ge", "Squadron2", 1),
    ("raaf_f-35a", "Squadron3", 4),
    ("usn_ea-18g", "Squadron6", 2),
    ("usn_p8", "Squadron3", 2),
    ("usaf_kc-46a_boom", "Squadron1", 1),
    ("ran_mh-60r", RAN_SEAHAWK, 2),
]


def U(side, mod, type, station, **kw):
    """One placed unit: whose side, which mod it is there to exercise, what it
    is, and where it stands. Hull variant, squadron and loadout are resolved
    from the winning file at build time, not guessed here.

    A Seahawk's squadron follows its flag, not its side: 816 Squadron when the
    side it sails for is Australian (or its own nation= says so), the file's
    default otherwise. "Blue" was a proxy for Australian while every player
    was; a campaign played from the other side put the RAN's Seahawk on red
    and it came out as a US Navy squadron. The builder applies it once the
    mission's nations are known; an explicit squadron= always wins."""
    if type == "usn_mh-60r":
        # Compatibility for older authored scenarios; current RAN missions
        # use ran_mh-60r and the Australian model below.
        kw.setdefault("squadron_by_nation", {"Australia": "Squadron20"})
    if type == "ran_mh-60r":
        kw.setdefault("squadron_by_nation", {"Australia": RAN_SEAHAWK})
    return dict(side=side, mod=mod, type=type, station=station, **kw)


# Formation members fly the same route (the SW10 and D1 convention), so a
# leader lost does not leave its wingman circling a spawn point.
_SW05_STRIKE = [(-8.8, 130.7, 24000), (-10.2, 131.7, 24000), (-8.6, 131.9, 24000)]
_SW07_SWEEP = [(-7.2, 133.0, 52000), (-4.6, 132.45, 52000)]
# The middle of SW07's recovery circle. Without a route the returning jets
# stopped where they had taken their fuel, 105 NM short of it, and the mission
# waited for an order (third PC run, 25 Dec 2026).
_SW07_RECOVERY = [(-9.827, 131.93, 28000)]
_SW09_RAID = [(-14.5, 147.0, 30000), (-13.5, 148.4, 30000), (-11.0, 148.05, 30000)]
_D6_HUNT = [(-3.3, 130.48, 42000), (-4.4, 130.1, 42000)]
_D7_SWEEP = [(-10.9, 130.1, 30000), (-11.6, 129.9, 30000)]

def F(objective, units=None, minimum=1, kind="destroyed"):
    """A loss that ends the mission, and the objective it fails.

    One flat list with one objective id used to cover every protected unit in
    a mission, so whatever sank, the same objective was reported failed:
    SW09 said Collins was lost when a freighter with no objective of its own
    went down, and SW07 blamed the tanker for a Rhino. Each entry now names
    its own units, and `units=None` means take them from that objective's own
    resolver - which is the only way the trigger that ends the mission and the
    trigger that marks the objective failed cannot drift apart.

    `kind="destroyed"` is a loss. `kind="unseen"` ends the mission when the
    enemy classifies those player units instead, and takes its units from an
    `unseen` resolver when it names none.
    """
    return dict(objective=objective, units=units, minimum=minimum, kind=kind)


def S(lat, lon, label, heading=90, alt=None):
    st = dict(at=(lat, lon), label=label, heading=heading)
    if alt is not None:
        st["alt"] = alt
    return st


# The game's "Unit damage state" trigger condition (language_en/ui.ini lines
# 1149-1158: UnitDamageState, DamageConditionMode, DamageThresholdPercent and
# the seven DamageConditionMode... labels) is in no stock mission, so the
# keys and values a mission file carries for it are not known. Off until PC
# check P1 (docs/campaigns/red-line/test-card.md) saves one from the Mission
# Editor; then this becomes dict(type=, mode_key=, threshold_key=, modes={
# "integrity_below", "propulsion_all", "propulsion_any", "weapons_all",
# "sensors_all": the value the editor writes}). While it is None, a 'damaged'
# victory term or a turn_back's or_damaged stops the build, and RL04 offers
# no "stop her engines" outcome.
DAMAGE_STATE = None


# Mods with nothing a mission can name. The builder rejects an excuse that has
# become untrue, so this list can only shrink.
EXCUSES = {
    "identify-expanded": (
        "library", "identification and challenge orders (hail, warn, redirect, "
        "stop, surrender) run through Anchor Chain; its data is five IFF sensor "
        "sections and its own strings - nothing a mission can name. It acts on "
        "every contact in every mission and no mission may depend on it"),
    "dynamic-campaign-mod": (
        "library", "a strategic campaign layer run through Anchor Chain; its "
        "data is its own Pacific 1985 campaign, read from dynamic_campaigns/ - "
        "nothing a Task Force Mode mission can name, and no SEST mission may "
        "depend on it"),
    "automatic-sar": (
        "library", "rescue behaviour (a DLL the export skips, plus its "
        "language strings); no unit or round a mission can name. The campaign "
        "reads it through the survivor reward, CSARPointModifier: what a "
        "helicopter or ship picks up is paid at every debrief"),
    # Code mods of the 28 Oct 2026 export, in the order on the owner's decision.
    "sea-power-topographic-map": (
        "library", "player interface - land heights and sea depths on the tactical "
        "map, run through Anchor Chain; it ships `_info.ini` and a licence, nothing "
        "a mission can name"),
    "sea-power-pop-out-windows": (
        "library", "player interface - the game's windows on a second monitor, run "
        "through Anchor Chain; it ships `_info.ini` and a licence, nothing a "
        "mission can name"),
    "SEST_Combat_Costs": (
        "library", "three Combat Cost Tracker catalog extensions: spelling corrections, "
        "reviewed airframe/hull/weapon-family estimates and SEST researched estimates "
        "with their sources; no performance or mission changes"),
    "euromod-anchorchain-expansion": (
        "library", "well-deck and effects framework: the effects library, "
        "`systems/` mappings and ammunition overwrites that the EuroMod hulls "
        "in WESTERN PASSAGE and THE RELIEF SHIP resolve through"),
    "SEST_Campaign": (
        "campaign", "this pack: it ships the campaign, its missions, its "
        "requisition roster and their briefings. It is what the coverage below "
        "is measured on, so it cannot place a unit to reach itself"),
    "SEST_TacMap_Colors": (
        "library", "recolours the tactical map (`ui/`); no unit, no round"),
    "SEST_Name_Fixes": (
        "library", "display-name corrections, one language key each; no unit, no round"),
    "SEST_Modern_Aircraft": (
        "library", "one `#!extend` per aircraft it reviews: loadout lists another mod's "
        "patch hid, altitude presets, F-15E/EX flight data and added loadouts on "
        "aircraft other mods ship; no unit or round of its own"),
    "SEST_Stat_Fixes": (
        "library", "one `#!extend` per unit or round whose published figures the "
        "18 Dec 2026 stat audit sourced (mass, fuel, thrust, ceiling, span, "
        "displacement, weapon range, speed and warhead); it places nothing and "
        "adds no unit, round or loadout"),
    "SEST_Aerial_Refuelling": (
        "library", "one `#!extend` per tanker or receiver whose air-to-air refuelling "
        "data the 19 Dec 2026 audit sourced (systems, transfer rates, hose and boom "
        "points, offload fuel, receiving systems); it places nothing and adds no "
        "unit, round or loadout"),
    "SEST_Nuclear_Weapons": (
        "library", "one `#!extend` per nuclear round: blast radius, power and "
        "explosion from the yield of the real warhead, one rule for all; it "
        "places nothing and adds no unit, round or loadout"),
    "SEST_Gallery": (
        "library", "an offline photo gallery under `Gallery/` that the player "
        "opens in a web browser; the briefings' recognition photos are read "
        "from its source by the campaign builder, not from this pack"),
    "nimitz-expanded": (
        "shadowed", "ships one file, `vessels/usn_cvn_nimitz_variants.ini`, "
        "which SEST Collection Fixes replaces - that patch is why it exists"),
    "modern-us-airbase": (
        "shadowed", "ships one unit, `airbase_us`. Since 28 Dec 2026 SEST Own Units "
        "carries it under the same id, on the game's own models"),
    "modern-chinese-airbase": (
        "shadowed", "ships one unit, `pla_airbase_modern`. Since 28 Dec 2026 SEST Own Units "
        "carries it under the same id, on the game's own models"),
    "modern-russian-airbase": (
        "shadowed", "ships one unit, `wp_airbase_modern`. Since 28 Dec 2026 SEST Own Units "
        "carries it under the same id, on the game's own models"),
    "s-500": (
        "shadowed", "ships the S-500 battery's launchers, radars and 77N6 round. Since 28 Dec 2026 SEST Own Units "
        "carries each of them under the same id, on the game's own models"),
    "real-photos-aircraft": (
        "library", "encyclopedia profile pictures only (ui/profiles/), no unit, round "
        "or text file; nothing a mission can place"),
    # October 2026 subscriptions. "external": in the collection for a third-party
    # campaign or scenario, or content no SEST campaign places; still required,
    # because SETUP checks every mod in the order.
    "swedish-armed-forces": (
        "external", "the Swedish Armed Forces combined pack: Gripens, the LoyalEye drone, "
        "air defence, radars, coastal batteries and corvettes for the mission editor and "
        "the world campaign; no authored mission places a Swedish unit"),
    "mil-mi-6-hook": (
        "external", "Mi-6A is available for historical scenarios in the editor. The Task Force "
        "transport assignments use other aircraft."),
    "beriev-be-12-chayka": (
        "external", "The Be-12 and Be-12N are available in the editor. The authored Task Force "
        "patrol assignments use other aircraft."),
    "rats-rigging": (
        "library", "R.A.T.S. shared code library (Rigging): code only, no unit, round or "
        "system; Topographic Map, Pop-Out Windows and Sensor Views run on it"),
    "rats-keel": (
        "library", "R.A.T.S. Keel, a mod loader: code only. SEST holds it by design, as a "
        "takeover loader beside SEST's own; there is nothing to place"),
    # Required Items from MNO 1.2 on the owner's decision (19 Dec 2026).
    "controls-and-settings": (
        "library", "Controls & Settings: a UI and settings library for mod authors, code "
        "only; [CT] UNREP runs on it and there is nothing to place"),
    "ct-unrep": (
        "library", "[CT] UNREP: underway and vertical replenishment run in code, with "
        "`#!extend` fittings on the stock replenishment ships; it acts in every mission "
        "and no mission may depend on it"),
    # Standard on the owner's decision (27 Dec 2026).
    "ct-unrep-beta": (
        "library", "[CT] UNREP Beta: the same mod for the game's public beta, with hose "
        "fittings for MNO's supply ships; it acts in every mission and no mission may "
        "depend on it"),
    "rats-sensor-views": (
        "library", "R.A.T.S. Sensor Views: sensor board, radar scope and sonar display "
        "windows, code only; it works in every mission and no mission may depend on it"),
    "rats-radio-net": (
        "library", "R.A.T.S. Radio Net: units speak the game's reports in voices of their own, "
        "code only; it works in every mission and no mission may depend on it"),
    "rats-radio-english-male": (
        "library", "30 voices for R.A.T.S. Radio Net; sound clips only, nothing a mission can name"),
    "rats-radio-english-female": (
        "library", "13 voices for R.A.T.S. Radio Net; sound clips only, nothing a mission can name"),
    "sensor-view": (
        "library", "Sensor View: a 3D sensor and seeker view, code only; it works in "
        "every mission and no mission may depend on it"),
    "sensor-view-3838468198": (
        "library", "a second Workshop item with the same Sensor View code; SEST loads "
        "one copy only"),
    "sensor-view-extendedguidance": (
        "library", "Sensor View's ExtendedGuidance add-on, code only; held with "
        "ExtendedGuidance, which the SEST profile keeps off"),
    "sensor-view-euromod": (
        "library", "Sensor View's Euromod SATCOM add-on, code only"),
    "sensor-view-colour-blind-palette": (
        "library", "Sensor View's colour-blind palette add-on, code only"),
    "ground-upgrade-mbt": (
        "external", "MBT pack (Leopard 2A4, M1A1HC, T-72, Challenger 2) that the world "
        "campaign's land forces field; the three game tank rounds it ships "
        "stale are restored by SEST Collection Fixes"),
    "ground-upgrade-ifv": (
        "external", "IFV pack (Marder, BMP-1, BMP-2, Warrior) that the world campaign's "
        "land forces field; its stale 25 mm and TOW-1 game rounds are "
        "restored by SEST Collection Fixes"),
    "russian-ground-artillery": (
        "external", "standalone Russian artillery (2S19, 2S43) subscribed with the "
        "Second Northern War, which places neither; no SEST campaign fields "
        "Russian artillery"),
    "nato-ground-artillery": (
        "external", "standalone NATO artillery (PzH 2000, K9) subscribed with the "
        "Second Northern War, which places neither; no SEST campaign fields "
        "it"),
    "ultimate-missile-workshop": (
        "external", "a missile rebalance placed below every mod it duplicates on the "
        "player's call: its 95 contested rounds load from the mods that "
        "field them, and no unit in the collection hangs the 16 rounds only "
        "it ships"),
    "clemenceau-class-carrier": (
        "external", "Clemenceau and Foch in their 1960-1990 fits, retired by 2000, so "
        "no 2028 mission fields them; the Brazilian pack's Sao Paulo draws "
        "on its hull and deck"),
    "alize-br1050": (
        "external", "the Alize left French service in 2000 and Indian service in 1991, "
        "so no 2028 mission fields it; the Clemenceau's air groups embark "
        "it"),
    "sea-venom-aquilon": (
        "external", "a 1950s-60s Aeronavale night fighter no 2028 mission fields; the "
        "Clemenceau's 1960 hulls embark it, and RADF's Sea Venom rocket "
        "racks draw their mesh from its folder"),
    "etendard-family": (
        "external", "Etendard IV and Super Etendard, retired by France in 2016, which "
        "no 2028 mission fields; the Clemenceau's air groups embark them"),
    "f-8-crusader": (
        "external", "US, Philippine and Aeronavale Crusaders, the last retired in 1999, "
        "which no 2028 mission fields; the Clemenceau's 1970-1990 air "
        "groups embark them"),
    # 7 Nov capture: the PN frigates now embark Euromod Main's rn_sea_lynx,
    # replacing The Royal Navy's rn_sea_lynx_3. The Cold War pack is no
    # longer reached through those air groups.
    "the-royal-navy": (
        "external", "Cold War Royal Navy outside the campaigns' 2028 service window; "
        "PN frigates now embark Euromod Main's rn_sea_lynx instead"),
    "euromod-brazil": (
        "external", "Brazilian Navy and naval air arm (service 1976-2029) outside every "
        "SEST theatre; placed by no installed campaign"),
    "euromod-chile": (
        "external", "Chilean Navy and Air Force of 2005-2021 outside every SEST "
        "theatre; the world campaign's Chilean bases field it, and its "
        "Thomson-class boats stand in for four navies' Type 209s"),
    "f-15j-peace-eagle": (
        "external", "a 1981-fit JASDF F-15J with Sparrow and Sidewinder loads only; "
        "SEST's 2028 JASDF presence is the F-2A"),
    # The ten further October subscriptions (4 Oct export). In the collection
    # and the order; no SEST mission places them yet.
    # The B-21 Raider (28 Oct 2026 export), in the order on the owner's decision.
    # Four subscriptions of 18 Dec 2026, Required Items from MNO 1.1.1 on the
    # owner's decision; no authored mission places them yet.
    "mq-25a-stingray": (
        "external", "the MQ-25A tanker and EW drone (ServiceDate 2021) joins the Ford, "
        "Ford EASR and Nimitz 2025 air groups through its own `#!extend` of their "
        "[AirGroup], which the game applies in play; no authored mission names it"),
    "ka-52k-katran-1985": (
        "external", "an alt-history Soviet Ka-52K (1985, 1991) and its 2010 fit, with "
        "`#!extend` deck patches on Moskva, Kirov and Slava; no authored mission names it"),
    "hypersonic-waverider-suite": (
        "external", "fictional RGM-111E, UGM-111E and RIM-111E-A rounds on two fictional "
        "refits, Bunker Hill 111E and Los Angeles 111E (ServiceDate 2028-2048), with its "
        "own proving-ground mission; the authored missions field real fits only"),
    # Required Items from MNO 1.2 on the owner's decisions (19 Dec 2026): TRAM,
    # the kept unit mods and the two airliner packs; no authored mission places them yet.
    "icbm-silos": (
        "external", "Minuteman III and RT-23 silo fields for the mission editor; their rounds are "
        "nuclear and no SEST campaign puts nuclear rounds in its magazines"),
    "usn-sub-standoff-asw": (
        "external", "Sea Lance and SUBROC in the torpedo rooms of the Virginia and Los Angeles "
        "classes; missions name the boats, which their own mods supply"),
    "rs28-sarmat-silo": (
        "external", "a Russian ICBM silo for the mission editor, with its own proving-ground "
        "mission; its round is nuclear and no SEST campaign puts nuclear rounds in its magazines"),
    "ct-tram": (
        "library", "[CT] TRAM: `#!extend` reload patches on shipboard launchers and supply "
        "ships, read by [CT] UNREP's code; it acts in every mission and no mission may depend on it"),
    "roc-navy-modern": (
        "external", "the Republic of China Navy (Taiwan), outside every SEST theatre; "
        "no authored mission names it"),
    "jmsdf-fleet": (
        "external", "JMSDF destroyer fits for the mission editor and other campaigns "
        "(Pacific 2027 needs it); SEST's JMSDF comes from Euromod's Modern JMSDF"),
    "jmsdf-submarines": (
        "external", "JMSDF submarines for the mission editor and other campaigns "
        "(Pacific 2027 needs it); no authored mission names them"),
    "plan-shandong": (
        "external", "the PLAN carrier Shandong and its deck helicopters; the authored "
        "missions' PLAN carriers are Liaoning and Fujian fits"),
    "civil-airliners-mega-pack": (
        "external", "civilian airliners and freighters (`civ_` ids) for the mission editor; "
        "no authored mission places one"),
    "civil-airliners-vip": (
        "external", "government and royal transports on the Mega Pack's models, for the "
        "mission editor; no authored mission places one"),
    # Required Items for the update after MNO 1.2.9 on the owner's request
    # (26 Dec 2026). The world campaign fields them; no authored mission names one.
    "euromod-turkiye": (
        "external", "the Turkish Navy's Istanbul-class frigate; the world campaign bases it "
        "at Golcuk, and no authored mission names it"),
    "euromod-singapore": (
        "external", "the Republic of Singapore Navy's frigates and littoral mission vessels; "
        "the world campaign bases them at Changi, and no authored mission names them"),
    "us-army-long-range-fires": (
        "external", "Typhon, Dark Eagle (land attack) and IFPC launchers for the world campaign's ground "
        "forces and the mission editor; no authored mission places them"),
    "modern-hellenic-air-force": (
        "external", "the Hellenic Air Force, outside the authored missions' theatres; the "
        "world campaign bases it in Greece"),
    "modern-hellenic-navy": (
        "external", "the Hellenic Navy, outside the authored missions' theatres; the world "
        "campaign bases it at Salamis"),
    "sixth-gen-f47": (
        "external", "the F-47 Aurora, which the world campaign sells and Red Storm Arsenal's "
        "sixth-generation air base flies; no authored mission names it"),
    "whales-dolphins": (
        "external", "whales, dolphins and porpoises (`bio_` ids) for the mission editor and "
        "its own four missions; no authored mission places one"),
    "south-korean-land-units": (
        "external", "South Korean armour, artillery and air defence for the world campaign's "
        "land war; no authored mission names it"),
    # Added on the owner's request of 31 Dec 2026.
    "roro-coaster-dredgers": (
        "external", "Chinese car carriers, ferries, coasters and sand dredgers; the world "
        "campaign sails the car carriers and ferries as merchant traffic and in China's "
        "convoys, and no authored mission names one"),
    "aster-sea-base-spy-ships": (
        "external", "the intelligence ships Dupuy de Lome and Jerzy Rozycki and the sea base "
        "Hershel Woody Williams; no authored mission names one"),
    "aster-merchant-shipping": (
        "external", "modern container ships, tankers, gas carriers, bunker and offshore "
        "vessels; the world campaign sails them in convoys and as merchant traffic, and no "
        "authored mission names one"),
    "turkish-navy-mod": (
        "external", "the Turkish fleet from the 1960s to the 2010s, outside the authored "
        "missions' theatres; no authored mission names it"),
    # Added on the owner's request of 31 Dec 2026 ("wanting to add the following mods").
    "lng-containers": (
        "external", "five classes of gas-powered container ship, from a 170 m feeder to a 400 m giant, in "
        "thirty named ships; merchant and fishing traffic for the mission editor and "
        "generated forces, and no authored mission names one"),
    "cold-chain-and-tramps": (
        "external", "seventeen working cargo ships: refrigerated ships, a bulk carrier, a fish carrier "
        "and small coasters; merchant and fishing traffic for the mission editor and "
        "generated forces, and no authored mission names one"),
    "fishing-fleet": (
        "external", "fifty unarmed fishing boats from eight nations, from 21 m trawlers to 64 m squid "
        "jiggers; merchant and fishing traffic for the mission editor and generated forces, "
        "and no authored mission names one"),
    "modern-turkish-navy-2030": (
        "external", "the Turkish Tepe-class (TF-2000) air defence destroyer in five fits and TCG Istanbul "
        "in four, with 35 trial missions; no authored mission names it"),
    "french-navy-what-if": (
        "external", "a fictional French Navy (Blue Shark, SCX-26, CNLM cruiser, FDI XL and Jumbo, SeaQuest); "
        "no authored mission names it"),
    "future-royal-navy-pack": (
        "external", "a modern and future Royal Navy in 20 ships: Type 26, Type 31, Type 32 and Type 83, "
        "Dreadnought, carriers, minehunters and what-if designs; no authored mission names it"),
    "royal-fleet-auxiliary-pack": (
        "external", "royal Fleet Auxiliary ships: the Fleet Solid Support ships, Tide-class tankers and "
        "Bay-class landing ships; no authored mission names it"),
    "san-antonio-class-lpd": (
        "external", "the US Navy's San Antonio-class amphibious transport docks, with their helicopters; "
        "no authored mission names it"),
    "mv-ocean-trader": (
        "external", "m/V Ocean Trader, the converted cargo ship US special operations forces use as a "
        "floating base; no authored mission names it"),
    "lewis-b-puller-class-esb": (
        "external", "the US Navy's Lewis B. Puller-class expeditionary sea bases, with UH-1Y and CH-53E "
        "helicopters; no authored mission names it"),
    "whidbey-island-class-lsd": (
        "external", "the US Navy's Whidbey Island-class dock landing ship, with a modelled well deck; no "
        "authored mission names it"),
    "italian-helicopters": (
        "external", "helicopters in Italian service: HH-3F Pelican, AW139, NH-500, A129 Mangusta, AW249 "
        "Fenice and the S-64F flying crane; no authored mission names it"),
    "italian-carrier-cavour": (
        "external", "the Italian Navy's aircraft carrier Cavour, with ski-jump, moving lifts and HH-3F "
        "helicopters; no authored mission names it"),
    "hospital-and-rescue-ships": (
        "external", "the imaginary hospital ship Macaone of the Order of Malta and the submarine rescue "
        "ship Olterra, with their boats and helicopters; no authored mission names it"),
    "boat-deck": (
        "library", "the Boat Deck tab and the landing craft of the game's own landing ships; the "
        "hospital ships need it, and no authored mission names one of its craft"),
    "sa-navy-valour-class": (
        "external", "the South African Navy's Valour-class frigates as built, with a realistic refit and "
        "with two what-if fits, and the Super Lynx; no authored mission names it"),
    "sa-navy-heroine-class": (
        "external", "the South African Navy's three Heroine-class (Type 209/1400) submarines; no authored "
        "mission names it"),
    "sa-navy-strike-craft": (
        "external", "the South African Navy's nine strike craft in two eras: Minister class (1977-1997) "
        "and Warrior class; no authored mission names it"),
    "sa-navy-warrior-mmipv": (
        "external", "the South African Navy's three Warrior-class inshore patrol vessels, and a fictional "
        "Goalkeeper version; no authored mission names it"),
    "sa-navy-support-vessels": (
        "external", "three South African Navy support ships with working helicopter decks, and the "
        "Westland Wasp; no authored mission names it"),
    "saaf-gripen-c": (
        "external", "the JAS 39C Gripen of 2 Squadron, South African Air Force, all 17 airframes; no "
        "authored mission names it"),
    "saaf-oryx-and-puma": (
        "external", "the Atlas Oryx and SA 330 Puma transport helicopters of the South African Air Force; "
        "no authored mission names them"),
    "gulf-navies": (
        "external", "eighteen ships of the United Arab Emirates and Qatar in seven classes, from missile "
        "boats to the Al Zubarah air defence corvette; no authored mission names it"),
    "irgc-navy": (
        "external", "thirteen vessels of Iran's Revolutionary Guard navy: Shahid Soleimani missile "
        "catamarans and fast attack boats; no authored mission names it"),
    "angola-ekuikui-ii-corvette": (
        "external", "angola's Ekuikui II-class corvette with Exocet Block 3, VL MICA and two drone "
        "helicopters; no authored mission names it"),
    "angola-ht-100-drone": (
        "external", "the ANAVIA HT-100 naval drone helicopter, the scout of the Angolan corvette; no "
        "authored mission names it"),
    "kpn-choe-hyon-class": (
        "external", "north Korea's Choe Hyon-class destroyers, its largest surface warships; no authored "
        "mission names it"),
    "mi-28-havoc": (
        "external", "the Mi-28A and Mi-28N Night Hunter attack helicopters; no authored mission names it"),
    "republic-of-china-armed-forces": (
        "external", "Taiwan's fleet, air force and army in Global Command Operations; "
        "no authored mission names it"),
    "euromod-cold-war-dutch": (
        "external", "Dutch ships of the 1960s to the 2000s, carried because Republic of "
        "China Armed Forces requires the mod; no authored mission names it"),
    "f-16d-barak-ii": (
        "external", "the Israeli F-16D, carried because Republic of China Armed Forces "
        "requires the mod; no authored mission names it"),
    "dcm-expanded-ground-forces": (
        "library", "the divisions, templates and buying windows of the world campaign's land "
        "war; it has no unit a mission can place"),
    "dcm-construction-extension": (
        "library", "bases, power plants and defences the player builds in the world campaign; "
        "it has no unit a mission can place"),
}

EVENTS = [
    dict(file="00_opening", title="White Water\\n18 October 2028",
         sub="An armed escort stops a crippled freighter north of Darwin",
         dateline="18 OCTOBER 2028  |  MARITIME BORDER COMMAND, DARWIN",
         headline="SHOTS FIRED IN THE ARAFURA",
         body=[
             "Before dawn today, 150 miles north of Darwin, an armed Meridian "
             "escort ordered the crippled Australian-chartered freighter MV "
             "Coral Pioneer to stop for inspection. The Indonesian patrol boat "
             "sent to investigate reported gunfire, then went silent.",
             "It is the first shot in a campaign that has been closing the "
             "northern sea lanes for months without one: forged movement "
             "orders, lost cargo records, insurers refusing legal voyages.",
             "Meridian - freight lines and security contractors under one name "
             "- sells the cure: its escorts, its inspections, its terminals. "
             "Most of its ships are honest. A few carry armed teams, and at "
             "twelve miles they look exactly the same.",
             "With much of America's ready combat power drawn north by a crisis "
             "elsewhere in the Indo-Pacific, HMAS Warramunga is the nearest "
             "coalition warship. Bring the convoy together. Get the crews out. "
             "Identify before you shoot: the fastest way to start a war is to "
             "be wrong about a fishing boat."]),
    # Rendered as an INTSUM: its dateline already said COALITION JOINT
    # INTELLIGENCE, and a press sheet from an intelligence cell is a form the
    # campaign never had a reason to use.
    dict(file="06_interlude", before="The Open Door", form="intsum",
         title="The Enclave\\n12 November 2028",
         sub="A contested airfield, foreign advisers and a relief window",
         org="Coalition Joint Intelligence Centre, Darwin", ref="INTSUM 028-63",
         date="12 November 2028", subject="The enclave",
         body=[
             (
                 "1. Regional security forces have recovered most of the facilities Meridian's "
                 "hard-line faction seized. One airfield and port enclave, on Biak off "
                 "Indonesian Papua, has not come back, and recent imagery identifies a large "
                 "surface-to-air missile deployment, assessed as S-400, rather than the "
                 "man-portable launchers first reported. It threatens the relief approach."
             ),
             (
                 "2. A Chinese naval task group has arrived under a protection-and-evacuation "
                 "pretext and demanded the coalition patrols suspend. A small Russian "
                 "expeditionary detachment supports the enclave under its own arrangement, not "
                 "Beijing's. Satellite imagery, patrol reports and intercepted logistics "
                 "traffic indicate its supply routes; gaps remain between observations."
             ),
             "3. Local Indonesian authorities have asked for a protected "
             "window to move civilians and emergency supplies out. That "
             "window, not a body count, is the aim.",
             (
                 "4. Guidance. The agreed relief window is seventy minutes. A battery kept off "
                 "the air for that long is worth more than a battery destroyed at the cost of the"
                 " aircraft flying the relief. The civilian buildings on the field are not "
                 "targets."
             )],
         note=(
             "Keep the relief route open for the agreed window. Bring the transports through.  "
             "- Cdre Mercer"
         )),
    dict(file="12_closing", title="The First Ship Through\\n28 November 2028",
         sub="An imperfect ceasefire and a working sea route",
         dateline="28 NOVEMBER 2028  |  MARITIME BORDER COMMAND, DARWIN",
         headline="THE LANES ARE OPEN",
         body=[
             "Coral Pioneer reached Darwin with a cracked bearing and a "
             "volunteer engineer from the escort. Two hundred miles behind her, "
             "one Chinese naval group complied with its withdrawal order and "
             "the other spent the afternoon deciding whether to.",
             "The route is open. Jakarta, Port Moresby and Dili, which asked "
             "for help, still hold their own ports. Most of the merchant crews "
             "went home.",
             "What is left of your task group is alongside at Darwin, and the "
             "ledger says which ships are in it. The measure of these six "
             "weeks is not what was sunk on either side. It is the sea route, "
             "and the people who used it.",
             "Master Santos's last entry for the passage, which she has allowed "
             "to be quoted, reads: \"Alongside. One shaft. All hands.\" The "
             "Commodore Mercer's, which he has not, is understood to be shorter.",
             "Stand down the watch."]),
]

# =============================================================================
# NATIVE TASK FORCE MODE
#
# Bible v1.1 corrects v1.0 on this point, and the correction is right: the
# exported Pacific Strike campaign under mods-source/_vanilla/original/campaigns/
# is a working Task Force Mode reference, so persistence, repair, rearm and the
# requisition budget are native features rather than something a manual ledger
# has to imitate. Every key below was read out of that campaign before it was
# used here; none of them is invented.
#
# What that does NOT establish is that these particular numbers are balanced,
# or that a modded hull can actually be bought, crewed and deployed. Section 16
# of the bible lists the seven-step acceptance run that would settle it, and it
# needs the running game.
# =============================================================================

TASKFORCE = dict(
    Enabled="True",
    TaskForceRequireFlagship="False",
    DefaultTaskForceName="Southern Watch Task Group",
    TaskForceNameOptions="Southern Watch Task Group|TG 627.1|Northern Escort Group",
    CommanderSettingsFile="commander_settings.ini",
    RosterFile="player_task_force_roster.ini",
    TaskForceDifficultyPresets="Supported|Standard|Veteran",
    DefaultTaskForceDifficultyPreset="Standard",
    StartingPoints="1000",
    PointCap="1500",
    ShipIncludesAirwing="False",
    PurchaseLoadouts="True",
    # The stock Task Force campaign's value. Survivors picked up are paid at
    # the debrief ("{0} survivors -> {1} additional point(s) awarded", ui.ini
    # [TaskForceDebrief]), which is what makes Automatic SAR part of the
    # campaign rather than a convenience. Which way the modifier scales is
    # not stated anywhere readable - the stock comment says "100 survivors
    # reward 1 pt" beside a value of 10 - so this ships the stock number and
    # the test card reads the debrief line to settle it.
    CSARPointModifier="10",
    CrewSkillInitial="Trained",
    CrewSkillThresholds="Trained:1|Seasoned:4|Veterans:9|Ultra:16",
    UnitDecommissionPointReturnModifier="0.25",
    UnitDismissPointReturnModifier="0.5",
    DamageToAllowRepair="Light,Moderate",
    DamageToDisallowRepair="Heavy",
    RepairPointsCost="Light,0.1|Moderate,0.25",
)

# name, starting points, point cap, repair multiplier. Same objectives and the
# same prices in all three - only the budget and the repair bill move, so a
# package costed on one setting stays intelligible on another.
DIFFICULTIES = [
    ("Supported", 1250, 1500, "0.75"),
    ("Standard", 1000, 1500, "1"),
    ("Veteran", 850, 1250, "1.25"),
]

# The requisition roster. Points are fictional balance values; the variant and
# squadron lists are not - the builder rejects any that the winning file does
# not actually offer, which is the whole reason this is data and not prose.
ROSTER = [
    dict(unit="ran_ffh_anzac", picks=["Variant3", "Variant8"], points=240,
         note="Warramunga and Perth; HMAS Anzac herself decommissioned in 2024, "
              "so Variant1 stays out of the core roster"),
    dict(unit="ran_ddg_hobart", picks=["Variant1", "Variant2", "Variant3"], points=480),
    dict(unit="ran_opv_arafura", picks=["Variant1"], points=100,
         note="donor Meteoro fit is richer than the real Arafura; one hull "
              "(HMAS Arafura) is on sale until the fit is corrected - Eyre "
              "and Pilbara sail as scripted hulls"),
    dict(unit="raaf_f-35a", picks=["Squadron3"], points=45,
         note="No. 75 Squadron, RAAF Base Tindal - checked against the "
              "squadron file's own comment"),
    dict(unit="usn_fa-18f_blk3", picks=["Squadron8"], points=35,
         note="Australian squadron in the SEST Growler pack's output"),
    dict(unit="usn_ea-18g", picks=["Squadron6"], points=55,
         note="conventional EW/SEAD fits; MALICE stays in Future Front"),
    # The armed patrol aircraft costs more than the unarmed one: both fill the
    # Recon row, and at 45 against the Triton's 60 nobody would buy the Triton.
    dict(unit="usn_p8", picks=["Squadron3"], points=55,
         note="the squadron file labels every entry USN; Squadron3 is the "
              "bible's choice, and the label is worth fixing upstream"),
    dict(unit="E7A_Wedgetail", picks=["Squadron1"], points=80,
         note="No. 2 Squadron RAAF, from the SEST Wedgetail pack"),
    dict(unit="raaf_mq-4c_triton", picks=["Squadron1"], points=40,
         note="unarmed in this implementation, so priced under the P-8 and "
              "the F-35A"),
    dict(unit="ran_mh-60r", picks=[RAN_SEAHAWK], points=20,
         note="816 Squadron RAN; one family chosen explicitly - usn_mh-60r_26 "
              "is a different unit and is never substituted for it"),
]

# The allied reserve. The owner's decision Q2 of 20 Oct 2026 sold eleven
# escort classes beside the RAN's own from Weapons Free, frigates and
# destroyers together - the bible's "limited US/Japanese/French support" and
# "a small number of escorts", and the UK's Indo-Pacific patrol ships - and
# kept back carriers, amphibious and replenishment ships, Zumwalt, Japan's
# missile-defence destroyers, Sejong and Jeongjo, and every allied aircraft.
# On 21 Oct, retiring the Open Allocation version, the owner put everything
# it sold in this campaign from the same window: the whole allied fleet
# (allied_fleet.ALLIED), at its own navies' prices - the same-nation discount
# is Australia's. Windows 01 to 03 keep the story's own lists. A bought deck
# carries no air group, and an allied aircraft is sold only where a row here
# launches and recovers it (build_pack.admit_reserve_aircraft).
# mission_depth.apply_reserve() takes off any hull a mission places, here or
# in another campaign, and leaves out a class with none left (HMAS Choules
# and the Supply-class AOR). Later that day (step 2) the same window opened
# the whole roster too: from Weapons Free every force allocation offers all
# of the RAN's own units with the fleet, as the Open Allocation version did
# from the first (mission_depth.open_from). BUY_05 to BUY_12 below are the
# story's lists, which those windows sold until then.
RESERVE_FLEET = dict(opens="SW05")

# Australian commander, and Pacific Strike's own same-nation discount (0.2).
# It shipped at 0 while the fear was that US-built airframes flying Australian
# squadrons would be priced as American. They are not: no unit file here
# declares a nation, and every pick the roster sells is registered to
# Australia by its squadron or hull variant (the Super Hornet's Squadron8,
# the Growler's Squadron6, the P-8's Squadron3, the Seahawk's Australian Squadron1).
# build_pack.roster_nations() re-reads that on every build and stops on a
# pick with no declared nation; the rules page lists any unit the discount
# does not cover. Set 28 Sep at the player's request.
# No emblem or ribbon art is referenced - every path would be a .png this repo
# cannot produce.
# CommanderStartingRankLevel is an index into [OfficerRanks], and this file
# shipped for one build with the index and no ladder for it to point at. The
# RAN ladder below is the base game's own, from Pacific Strike's
# commander_settings.ini - the only shipped campaign that runs Task Force
# Mode, and therefore the only reference for this file. Level 5 is Commander,
# which is the right rank for a task group of this size.
#
# The insignia and the emblem are base-game assets referenced by path, not
# copied: nothing here ships a PNG for them.
#
# No [TaskForceRibbons] or [MissionRewards]. Pacific Strike carries both and
# awards a US rack with two Australian decorations in it; writing a RAN rack
# would mean inventing decorations and their precedence, which is content, not
# a fix. Their absence costs the campaign its ribbons and nothing else.
COMMANDER = """[CommanderSettings]
CommanderNations=Australia
CommanderDefaultNation=Australia
CommanderNameDefaultAustralia=Morgan Reid
CommanderNamePoolAustralia=Names_Australia
CommanderStartingRankLevel=5
SameNationUnitDiscount=0.2

NavyNameAustralia=Royal Australian Navy
NavyEmblemAustralia=ui/campaign/navy_emblems/ran_emblem.png

[OfficerRanks]
Australia=Midshipman,MIDN,OF-D,0,ui/campaign/officer_ranks/australia/insignia_midn.png|Acting Sub Lieutenant,ASLT,OF-1,1,ui/campaign/officer_ranks/australia/insignia_aslt.png|Sub Lieutenant,SLT,OF-1,2,ui/campaign/officer_ranks/australia/insignia_slt.png|Lieutenant,LEUT,OF-2,3,ui/campaign/officer_ranks/australia/insignia_lt.png|Lieutenant Commander,LCDR,OF-3,4,ui/campaign/officer_ranks/australia/insignia_lcdr.png|Commander,CMDR,OF-4,5,ui/campaign/officer_ranks/australia/insignia_cdr.png|Captain,CAPT,OF-5,6,ui/campaign/officer_ranks/australia/insignia_capt.png|Commodore,CDRE,OF-6,7,ui/campaign/officer_ranks/australia/insignia_cdre.png|Rear Admiral,RADM,OF-7,8,ui/campaign/officer_ranks/australia/insignia_radm.png|Vice Admiral,VADM,OF-8,9,ui/campaign/officer_ranks/australia/insignia_vadm.png|Admiral,ADM,OF-9,10,ui/campaign/officer_ranks/australia/insignia_adm.png
"""

MISSIONS = []

# =============================================================================
# CORE - SW01 to SW12. Australian-led, October-November 2028.
# =============================================================================

MISSIONS.append(dict(
    group="core", num="01", key="White Water", place="Arafura Sea",
    intro="Find MV Coral Pioneer's convoy, work out which contact is armed, "
          "and keep the "
          "rendezvous open. Nothing here is a target without identification.",
    sender="Commodore Alex Mercer, Maritime Border Command, Darwin",
    intent=("Get the crews out of danger and the merchants into the handover box. "
            "Identify before you shoot: a dead fishing boat ends this "
            "operation and starts something worse, and a Meridian escort "
            "that gets away is a problem for another day. Coral Pioneer is the "
            "ship this morning is about; bring her in."),
    date=(2028, 10, 18), time=(5, 40), sea=2, clouds="Scattered_1", wind="NW",
    difficulty=1, minutes=50, centre=(-10.0, 131.0),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "ARAFURA SEA, 0540 local. MV Coral Pioneer missed her rendezvous forty minutes ago."
            " Her last report mentioned an engine casualty and an escort claiming the authority"
            " to inspect the convoy. The Indonesian patrol sent to investigate has reported "
            "gunfire and nothing since.\\n\\nYou are the escort, with your embarked Seahawk if "
            "you sailed with one, a Poseidon on task for the first part of the morning and a "
            "Triton high to the north. Bring the merchants together and walk them north-east to"
            " the handover box.\\n\\nYour merchants are Coral Pioneer, the bulker Gove Trader, "
            "the chartered coaster Jeparit and the relief freighter Sunda Relief. Ahead of them"
            " are two trawlers, and a scheduled Denpasar flight is overhead. One contact in "
            "that picture is a Meridian escort with weapons and one is a container hull putting"
            " out the radars of a warship it is not - do not let your ESM operator pick the "
            "wrong one. Your weapons are tight.\\n\\nINTELLIGENCE: The shore cell is correlating "
            "satellite radar imagery, AIS reports and the aircraft picture. An AIS identity is "
            "a claim to check against the contact's position, appearance and emissions. Bluefin"
            " and Sentry provide the local search picture; classify contacts and apply the "
            "engagement orders before firing."
        )),
    forces="Your escort group and its MH-60R if embarked, one P-8A on task, "
           "one MQ-4C Triton overhead. Four merchant hulls to collect; two "
           "trawlers and an airliner on the track; one armed Meridian escort "
           "and one decoy.",
    objectives=[
        ("Convoy", "Walk three of the four merchants, Coral Pioneer among "
                   "them, into the north-eastern handover box",
         "30,-30,Fail,Main"),
        ("Neutrals", "Harm no neutral shipping or aircraft", "0,-40,Complete"),
        ("Warramunga", "Bring your flagship out intact", "10,-15,Complete"),
        # Identification was the point of the mission and nothing scored it.
        # `None` with a zero failure score is the native pairing for an
        # optional task (9 of the 11 uses in the shipped missions): done, it
        # pays; never done, it resolves to nothing. The difference between a
        # clean pass and a pass, not between a pass and a loss.
        ("Identify", "Classify the Meridian escort before the handover",
         "10,0,None"),
    ],
    victory=dict(kind="arrive", station="convoy", at=(-10.1, 132.3), radius=25,
                 # Coral Pioneer is the ship the briefing opens on and the
                 # defeat text mourns; she used to be optional - any three of
                 # four won. She is convoy#1, and she has to be in the box.
                 also=[dict(units=["convoy#1"], min_units=1)],
                 min_units=3, objective="Convoy"),
    fatal=[F("Convoy", ["convoy"], 2)],
    neutral_objective="Neutrals",
    win=(
        "The required merchants, including Coral Pioneer, have reached the handover box. "
        "Forward the contact reports and recordings to command. Master Leila Santos of Coral "
        "Pioneer, on channel 16: 'Understood, escort. We were not going to heave to anyway.'"
    ),
    lose="The convoy is scattered and Coral Pioneer is not answering. Whatever "
         "Meridian's inspection was for, it worked.",
    stations={
        # Encounter scale. The first build of this opening had Warramunga
        # 34 NM from the group she is told to shepherd (50 minutes at flank
        # covers 24), the "identification traffic" 130 NM away and sailing
        # off, and the armed escort stationary and facing away with a 17 NM
        # radar 20 NM from the nearest merchant. Every gate passed. Now the
        # escort is 8 NM astern, the trawlers and the Meridian hull sit ON
        # the track to the handover box 12-16 NM ahead, and the airliner
        # crosses overhead - so the picture has pieces in it.
        # The first public report (October 2026) found that too close the
        # other way: the armed boat 16 NM from the merchants, inside its own
        # radar from the first second, with Warramunga 8 NM on the wrong side
        # of them, so the opening was a race to get the ESSM between a
        # sea-skimmer and the convoy. Now Warramunga is 3 NM ahead on the
        # threat axis with the Seahawk beside her, and the Meridian pair is
        # 29 NM out (26 from the frigate), past the trawlers and outside its
        # 17 NM radar: the picture has time to be classified before it shoots.
        "warramunga": S(-10.37, 131.94, "Escort", heading=70),
        "convoy": S(-10.4, 131.9, "Coral Pioneer group", heading=80),
        "neutrals": S(-10.20, 132.00, "Arafura traffic", heading=230),
        "meridian": S(-10.24, 132.36, "Meridian escort", heading=250),
        "air": S(-10.6, 131.6, "Southern Watch air", heading=70, alt=22000),
        # The brief says a Seahawk on the deck. It spawned 21 NM away at
        # 3,000 ft in the same Vic as a P-8 doing three times its speed at six
        # times its height. Beside the ship, low, on the ship's heading.
        "flight": S(-10.38, 131.93, "Ship's flight", heading=70, alt=500),
        "high": S(-9.9, 131.9, "Triton orbit", heading=90, alt=50000),
        # Pointed down the Darwin-Denpasar track (bearing 275 from here).
        "liner": S(-10.3, 132.32, "Denpasar service", heading=275, alt=34000),
        "home": S(-12.409, 130.8665, "RAAF Base Darwin"),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "warramunga",
          variant="Variant3", weapons="Tight"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight", alt=500, weapons="Tight"),
        U("blue", "p-8-poseidon", "usn_p8", "air", squadron="Squadron3",
          name="Bluefin 21", alt=18000, weapons="Tight"),
        U("blue", "SEST_ADF_Persistent_ISR", "raaf_mq-4c_triton", "high",
          name="Sentry 04", weapons="Hold"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "convoy",
          name="MV Coral Pioneer"),
        U("blue", "auxilliary-merchant-pack", "anl_ms_bulk", "convoy",
          name="MV Gove Trader", weapons="Hold"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_jeparit", "convoy",
          name="MV Jeparit (chartered)", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_freighter_a", "convoy",
          name="MV Sunda Relief"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "neutrals",
          name="Arafura trawler north"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_c", "neutrals",
          name="Arafura trawler south"),
        # An aircraft with no Waypoints is held in an orbit over its spawn -
        # the first install saw the airliner circle one spot all mission.
        # Stock airliners fly one waypoint far off the map at cruise
        # (Charlies.ini's DC-10: 500 NM out, Telegraph=4), so this one does:
        # 500 NM toward Denpasar, further than 50 minutes at cruise.
        U("neutral", "civil-aircraft-airbus", "civ_a320", "liner",
          name="Denpasar 214", route=[(-9.57, 123.9, 34000)], telegraph=3),
        # The escort CLOSES: down the convoy's track toward where the
        # merchants will be, then on toward the handover box - so it is the
        # thing the player has to identify before it is inside gun range of a
        # merchant, not a hull parked facing the wrong way.
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "meridian",
          name="Meridian Escort 7",
          route=[(-10.34, 132.05, 0), (-10.15, 132.25, 0)]),
        U("red", "_vanilla", "wp_ms_mercur_decoy", "meridian",
          name="MV Meridian Assurance"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="core", num="02", key="Steel Highway", place="Coral Sea",
    intro="Four priority ships to Port Moresby. A submarine report on the "
          "planned track. The masters want to keep going.",
    sender="Commodore Alex Mercer; Commander Mara Kila, PNG Defence Force Maritime Element, concurring",
    intent=((
        "Kokoda Star carries the power plant and medical stores for Moresby's hospital. Lae "
        "Provider carries the fuel that keeps it running until she arrives. If the submarine "
        "report is real, it wants one of those two. At least three must reach the approach box,"
        " including both Kokoda Star and Coral Pioneer. All four is what Moresby is expecting."
    )),
    date=(2028, 10, 21), time=(9, 20), sea=3, clouds="Broken_2", wind="SE",
    difficulty=2, minutes=75, centre=(-10.3, 145.0),
    blue_nation="Australia", red_nation="China",
    brief=(
        "GULF OF PAPUA, morning. Port Moresby has asked for engineering "
        "plant, medical stores and fuel, and under the Pukpuk Treaty, "
        "Australia's defence treaty with Papua New Guinea, we deliver them. "
        "Four priority merchant ships are in company with your flagship, the "
        "patrol vessel EYRE and the replenishment ship SUPPLY, "
        "and a Wedgetail is up with a tanker behind it.\\n\\n"
        "Ninety minutes ago a Poseidon had a diesel-electric contact across "
        "the planned track, thirty miles ahead at the far edge of the "
        "approach box, and lost it when the buoys ran down. Nothing holds it "
        "now: it is a report, not a track, and it will not be on your plot "
        "until your own sensors put it there. By now the boat could be "
        "anywhere within thirty-five miles of that report. The Poseidon assigned to you "
        "starts over the convoy. The masters want to press on at twelve "
        "knots. We want time to find it. You will not get both.\\n\\n"
        "Three of four must reach the Moresby approach box, and two of the "
        "three are fixed: Kokoda Star, the medical and engineering ship, and "
        "Coral Pioneer. "
        "Background traffic in this sea is ordinary commerce - it is not "
        "joining your convoy and it is not your enemy."),
    forces="Your escort group with HMAS Eyre and HMAS Supply attached, four priority merchants, "
           "E-7A Wedgetail and a KC-46 on the tanker track. One Type 039B, a "
           "Yuan-class boat on air-independent power, reported in the area. "
           "Port Moresby is open beyond the box.",
    objectives=[
        ("Cargo", "Get three of four priority ships, Kokoda Star and Coral "
                  "Pioneer among them, into the Moresby approach box",
         "35,-35,Fail,Main"),
        ("Medical", "MV Kokoda Star must arrive", "15,-25,Complete"),
        ("Neutrals", "Harm no neutral shipping", "0,-30,Complete"),
    ],
    # Three of four arrive AND the medical ship is one of them. Without the
    # second condition the mission could be won by leaving Kokoda Star safely
    # behind and sending the other three.
    victory=dict(kind="arrive", station="convoy", min_units=3,
                 objective="Cargo",
                 # ...and Coral Pioneer, convoy#4, because the campaign is
                 # about her and she sails again by name.
                 also=[dict(units=["convoy#1"], min_units=1),
                       dict(units=["convoy#4"], min_units=1)]),
    # Kokoda Star is the first hull at the convoy station: lose her and the
    # mission is over whatever the other three do.
    fatal=[F("Medical", ["convoy#1"]), F("Cargo", ["convoy#4"])],
    neutral_objective="Neutrals",
    # The datum stand-in goes once the one-minute record has run (or at once
    # in effect, when there is no record to show).
    despawn_at=[dict(name="Reported datum ages off", units=["sub#2"], time=61)],
    win=(
        "At least three ships, including Kokoda Star and Coral Pioneer, have reached the Gulf "
        "handover. Moresby's pilots can take over the arrival. Report which additional cargoes "
        "made it through."
    ),
    lose="The convoy is short and Moresby's hospital is still on generator. The next one will "
         "have to be bigger, slower and later.",
    stations={
        # The Gulf of Papua, not the Coral Sea: the pages route this convoy
        # from the Arafura through Torres Strait to "our entrance" (Kila's
        # cable), and a coaster making eight knots since the eighteenth can
        # be here on the twenty-second and could not be 230 NM south-east of
        # Moresby. The box is the Gulf entrance where Moresby's pilots take
        # over, 150 NM short of the wharf.
        # The first public report (October 2026): the escort group started
        # 17 NM from the convoy it is "in company with", 13 NM from a 039C
        # with its weapons free, and that boat was ASTERN of everybody - not
        # across the planned track the briefing puts it on - while the P-8
        # slot sat about 60 NM from the boat at 30,000 ft with the Wedgetail. Now the escorts
        # sail 2 NM ahead of the merchants, the datum is 30 NM up the track
        # just north of it, at the far edge of the approach box, the boat
        # creeping in toward the track. The second report (6 Oct): the boat
        # was a contact from the first minute - a submerged 039C whose
        # RadarsActive=True had it radiating under a Wedgetail nine miles
        # off, with the Poseidon ten. Now her radar is off, and every
        # aircraft starts over the convoy, 25-30 NM from the datum: nothing
        # is on top of her before the Poseidon has flown there and laid
        # buoys, which is five minutes at best.
        "escort": S(-10.37, 144.55, "Escort group", heading=70),
        "convoy": S(-10.4, 144.5, "Priority convoy", heading=70),
        "traffic": S(-10.25, 144.75, "Gulf traffic", heading=250),
        "moresby": S(-9.5, 147.0, "Port Moresby", heading=0),
        "sub": S(-10.15, 145.0, "Submarine datum", heading=230),
        "air": S(-10.45, 144.45, "Air support", heading=70, alt=30000),
        # Texaco 51's own track, behind the convoy. It flew in the Wedgetail's
        # formation with no waypoints, and in the 25 Oct playtest it ignored
        # orders and flew off on its spawn heading. A looping track in its own
        # formation is how TS11's Texaco 71 and SW08's Texaco 52 hold station.
        "tanker": S(-10.75, 144.15, "Tanker track", heading=250, alt=26000),
        "mpa": S(-10.40, 144.60, "Maritime patrol", heading=70, alt=6000),
        # The ship's helicopter spawned at 30,000 ft 86 NM from the ship it
        # is homed on, in a mission the submarine can decide in twenty
        # minutes. Beside the escorts, low.
        "flight": S(-10.36, 144.54, "Ship's flight", heading=70, alt=500),
    },
    units=[
        # The anchor: at launch this is the player's first ship (the guide -
        # a Generated mission replaces the anchor with the player's force).
        U("blue", "SEST_RAN_Fleet", "ran_ddg_hobart", "escort"),
        # Eyre, not Arafura: the roster sells Variant1, so a scripted OPV
        # wears a hull the player cannot also own.
        U("blue", "SEST_RAN_Fleet", "ran_opv_arafura", "escort",
          variant="Variant2", name="HMAS Eyre"),
        U("blue", "SEST_RAN_Fleet", "ran_aor_supply", "escort",
          name="HMAS Supply"),
        U("blue", "euromod-ran", "E7A_Wedgetail", "air",
          name="Wedgetail 01", alt=32000, weapons="Hold"),
        U("blue", "kc-46a", "usaf_kc-46a_boom", "tanker", name="Texaco 51",
          alt=26000, weapons="Hold",
          route=[(-10.65, 144.35, 26000), (-10.85, 143.95, 26000)], loop=True,
          telegraph=3),
        # An unarmed 24-kn freighter. The hull it replaced was an armed
        # auxiliary with eleven weapon systems, Styx among them, sailing as
        # the "medical and engineering ship" with weapons free - which the
        # bible forbids in so many words, and which a player would have seen
        # the moment it opened fire on the submarine.
        U("blue", "re-power-resupply", "civ_ms_freighter_b", "convoy",
          name="MV Kokoda Star"),
        # The auxiliary pack's hulls all carry guns and, on this one, Styx.
        # They are cargo here: WeaponStatus=Hold on every one of them, in
        # every mission, so a "priority ship" never opens fire on its own.
        U("blue", "auxilliary-merchant-pack", "ran_ms_super_p", "convoy",
          name="MV Torres Trader", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_andizhan", "convoy",
          name="MV Lae Provider"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "convoy",
          name="MV Coral Pioneer"),
        U("neutral", "_vanilla", "civ_ms_car_carrier_a", "traffic",
          name="Gulf vehicle carrier"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "traffic",
          name="Gulf trawler"),
        U("blue", "SEST_Own_Units", "airbase_us", "moresby",
          name="Jackson Field", nation="australia", weapons="Hold"),
        U("blue", "buildings-targets-missions", "Liberty", "moresby",
          name="Moresby wharf", weapons="Hold"),
        # A Type 039B, not the 039C of After the Wake and Common Sea:
        # the play test of 18 Oct 2026 found SW02 and C1 the same mission
        # with the same boat in the same sea. This one waits on the track
        # on air-independent power, slow and quiet.
        # The owner's request of 23 Oct 2026: the boat spawns at random up
        # to 35 NM from the reported contact, not on it. The bearing band
        # leaves out the 90 degrees facing the escorts and convoy (244-243
        # degrees and 30-33 NM from the datum), so she never starts on top of
        # them: every possible start is at least 17 NM from a ship or the
        # Poseidon. No coast extract covers this sea, so the spot the game
        # picks is unchecked for reef and shallows: the test card asks.
        U("red", "modern-plan-systems", "plan_ss_type_039b", "sub",
          name="Contact BRAVO", depth="belowlayer", radars="False",
          route=[(-10.24, 144.85, "belowlayer")], telegraph=1,
          random_spawn=dict(range=(0, 35), bearing=(-70, 200))),
        # The reported contact itself: a stand-in at the datum, weapons held
        # and stopped, that the Torres Light record reveals for one minute
        # (reveal_if below) and despawn_at removes at 61 s. The record now
        # shows where she was reported, not where she is.
        U("red", "modern-plan-systems", "plan_ss_type_039b", "sub",
          name="Reported datum", depth="belowlayer", radars="False",
          weapons="Hold", telegraph=0),
        # Air-tasking placeholder: no name, no objective, no line in the
        # briefing. Its only job is to be a cockpit a purchased aircraft can
        # take, the way every slot-tagged section in the shipped campaign is.
        # Tasking cockpits, unnamed on purpose: a helicopter slot beside the
        # ship and a maritime-patrol slot for the P-8 the roster starts
        # selling here. The two F-35A cockpits and their CAP row are gone -
        # this mission declares no air threat and sells no fighter.
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron3",
          alt=6000),
    ],
))

MISSIONS.append(dict(
    group="core", num="03", key="Rig Seventeen", place="Timor Sea",
    intro="Civilians on an offshore platform, armed contractors on the deck "
          "above them, and armed patrols closing around the platform.",
    sender="Commodore Alex Mercer; Captain Ratna Prasetyo, Indonesian Navy (TNI-AL), embarked",
    intent=("The platform is not a target. The armed contractors on its upper "
            "deck are Captain Prasetyo's problem afterwards and not yours now. "
            "Two lift aircraft, and it takes both to bring thirty people and "
            "their injured off a helideck. Three armed patrol craft are closing "
            "from different directions, with a gunship expected later. Keep "
            "them off the lifters until everybody is back aboard."),
    date=(2028, 10, 24), time=(16, 10), sea=3, clouds="Overcast", wind="W",
    difficulty=3, minutes=60, centre=(-11.0, 126.5),
    blue_nation="Australia", red_nation="China",
    brief=(
        "TIMOR SEA, late afternoon. Rig Seventeen has not answered its shore "
        "office since the weekend. Thirty contract staff are still aboard, and "
        "the armed Meridian contractors holding the platform have a helicopter "
        "deck, a shore battery on the Timor coast to the north and an "
        "air-defence vehicle they were not "
        "supposed to have.\\n\\n"
        "Indonesia has asked for help and set the boundary: you may "
        "cover an evacuation, you may not level the installation. CHOULES is "
        "in company with CANBERRA, and the US Marine Rotational Force in "
        "Darwin has lent the lift for one afternoon at the end of its "
        "rotation: a Super Stallion and an Osprey, airborne south of the rig. "
        "Canberra has two Army Apaches on deck, armed with Hellfire and ready "
        "to launch, for the patrol boats, and two Romeos. Meridian has two "
        "missile boats closing from the north and north-west, a fast gunboat "
        "coming in from the east, and a Hind gunship expected to join after "
        "fifteen minutes. Those are military targets; the civilian platform "
        "and passing traffic are not.\\n\\n"
        "Bring BOTH lifters over the platform, within three miles of it, and "
        "hold them there for three minutes while the crew is loaded - half "
        "go in each aircraft. AMPHIBIOUS CONTROL will tell you when everybody "
        "is aboard. Then bring both lifters back to the amphibious group "
        "before the light goes. Lose either lifter and the people in it are "
        "lost with her. Not every platform out here is hostile, and most of "
        "this coast is working its ordinary week."),
    forces="HMAS Choules and HMAS Canberra with two Army AH-64E Apaches and two "
           "MH-60R, a USMC CH-53E and MV-22B on loan from the Darwin rotational "
           "force for the lift, and your escort. "
           "Ashore: a launcher site, a VL MICA battery, a Sosna vehicle and "
           "a technical. At sea: two missile boats and a fast gunboat closing "
           "on the rig. A Hind gunship joins after fifteen minutes.",
    objectives=[
        ("Evacuate", "Hold both lifters at the rig until the crew is aboard, then "
                     "bring both back to the amphibious group", "35,-35,Fail,Main"),
        ("Platform", "Leave the civilian platform standing", "10,-20,Complete"),
        ("Ships", "Keep both amphibious ships afloat", "10,-20,Complete"),
    ],
    victory=dict(kind="arrive", station="lift", at=(-11.55, 126.62), radius=12,
                 # Not scored until the lifters have been over the platform:
                 # the first build could be won by flying straight south from
                 # spawn. Both lifters now, and held there: the play test of
                 # 18 Oct 2026 asked for the crew to be loaded by both
                 # aircraft over time, with a pop-up saying so. The arrival at
                 # the rig enables and reactivates a held trigger, so its
                 # clock starts then (hold_minutes; reactivated since 10 Nov
                 # 2026); it shows the pop-up and arms the win.
                 after=dict(kind="area", units="lift", at_unit="rig", radius=3,
                            min_units=2, hold_minutes=3,
                            intel=(
                                "AMPHIBIOUS CONTROL: Both lifters are over Rig Seventeen. "
                                "The platform crew is coming up to the helideck. Hold both "
                                "aircraft at the platform until loading is complete."
                            ),
                            held=("Rig crew loaded.",
                                  "AMPHIBIOUS CONTROL: All thirty aboard, half in each "
                                  "lifter. Bring both back to the amphibious group; keep "
                                  "the approach clear of the patrol craft and gunship.")),
                 min_units=2, objective="Evacuate"),
    # Either lifter lost ends it: half the crew is aboard each one once they
    # are loaded, and the loading takes both before that.
    fatal=[F("Ships", ["amphib"]), F("Evacuate", ["lift"])],
    neutral_objective="Platform",
    win="Both lifters are back with the amphibious group and the platform crew aboard. Rig "
        "Seventeen is still standing and somebody else can argue about who "
        "owns it.",
    lose="A lifter is down, or the evacuation window closed with people still on the "
         "platform. There will not be another one this week.",
    stations={
        "amphib": S(-11.6, 126.6, "Amphibious group", heading=10),
        # The player's force forms here; the amphibious ships are scripted
        # and stay, whatever the player brought.
        "escort": S(-11.7, 126.72, "Escort", heading=10),
        # 24 NM south of the rig, outside the arrival box: rig and back is
        # 84 NM, 42 minutes at 120 kn, inside a 60-minute clock with margin
        # for the hover. From the old spawn the round trip was 127 NM.
        "lift": S(-11.0, 126.45, "Lift flight", heading=350, alt=2000),
        "rig": S(-10.6, 126.4, "Rig Seventeen", heading=0),
        "shore": S(-8.6, 125.6, "Contested headland", heading=180),
        # The traffic used to be 155 NM away and stationary; the patrol the
        # campaign card promises did not exist at all. Both are now within the
        # rig's horizon: a tanker steaming past the platform on the lifters'
        # track, a fishing boat drifting near it, and a Meridian hull 22 NM
        # north with a route onto the rig - the thing the lift is racing.
        "traffic": S(-10.75, 126.15, "Timor traffic", heading=100),
        "patrol": S(-10.23, 126.35, "Patrol from the north", heading=180),
        "patrol_west": S(-10.30, 126.00, "North-west missile boat", heading=125),
        "gunboat": S(-10.55, 126.68, "Eastern gunboat", heading=255),
        "gunship": S(-10.05, 126.65, "Meridian gunship approach", heading=190, alt=2500),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort",
          variant="Variant3", weapons="Tight"),
        U("blue", "SEST_RAN_Fleet", "ran_lsd_choules", "amphib",
          name="HMAS Choules"),
        # Her own flight, written out (air_group): two Army Apaches, prepared
        # with Hellfire at the start for the patrol boat, and two Romeos.
        U("blue", "SEST_RAN_Fleet", "ran_lhd_canberra", "amphib",
          name="HMAS Canberra",
          air_group=[("adf_ah-64e", "Squadron1", 2), ("ran_mh-60r", "Squadron1", 2)],
          ready=[("adf_ah-64e", "Squadron1", "AntiShip", 2, 0)]),
        # The Rescue fit: 37 seats. The default fit is two Mk48 torpedoes and
        # TransportCapacity=0, which is not a lift helicopter, it is an ASW
        # helicopter with a story attached.
        U("blue", "ch-53e-standalone", "usmc_ch53_standalone", "lift",
          name="Lifter 11", alt=1500, weapons="Tight", loadout="CH53SARescue"),
        # The Marine Osprey: the Transport fit is the one with seats (32) -
        # the mod's own README routes rescue and medevac through it.
        U("blue", "mv-22b-osprey", "mv22b_osprey", "lift",
          name="Lifter 12", alt=1500, weapons="Tight", loadout="Transport"),
        U("neutral", "armed-oil-rig", "civ_spar_rig_helo", "rig",
          name="Rig Seventeen", snap="sea"),
        U("neutral", "_vanilla", "civ_ms_ritina", "traffic",
          name="Timor tanker",
          route=[(-10.65, 126.55, 0), (-10.7, 126.9, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_c", "traffic",
          name="Timor fishing boat", route=[(-10.9, 126.45, 0)], telegraph=2),
        # A Meridian hull, not a navy: in the fiction the fleet has not arrived
        # yet (that is chapter 3), and Captain Prasetyo's cable says only "a
        # patrol is closing from the north. It is not ours."
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "patrol",
          name="Meridian Escort 4", route=[(-10.62, 126.42, 0)], telegraph=4),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "patrol_west",
          name="Meridian Escort 7", route=[(-10.58, 126.32, 0)], telegraph=4),
        U("red", "_vanilla", "ir_fab_boghammar", "gunboat",
          name="Meridian Raider 2", route=[(-10.66, 126.44, 0)], telegraph=4),
        U("red", "mi-24", "wp_mi-24p", "gunship", name="Meridian Hind 31",
          nation="Meridian", alt=2500, enter=15,
          route=[(-10.65, 126.55, 2500), (-11.05, 126.58, 2000)]),
        U("red", "shahed-136-zero-two", "shahed_tel_black", "shore",
          name="Meridian launcher site"),
        U("red", "sam-pack", "fr_vl-mica_tel", "shore",
          name="Contract air defence"),
        U("red", "ground-upgrade-spaa", "ru_spaa_mt-lb_sosna", "shore",
          name="Sosna vehicle"),
        U("red", "pickup-truck-extension", "civ_car_pickup_1983_assault_civ",
          "shore", name="Technical, headland road"),
        U("red", "buildings-targets-missions", "Oil_pump", "shore",
          name="Shore tank farm"),
    ],
))

MISSIONS.append(dict(
    group="core", num="04", key="The Quiet Passenger", place="Banda approaches",
    intro="A low-profile craft, a genuine submarine somewhere in the same "
          "water, and a whale that will waste an hour of your life.",
    sender="Commodore Alex Mercer",
    intent=("Find the craft and classify her, then stop her. She has been "
            "ordered by radio to heave to and has not answered. Be in the "
            "handover box with her when she gets there and the Indonesian "
            "boarding party takes her surrender, cargo and all: that is the "
            "result I want. If she will not stop, sink her once she is "
            "classified - we lose the evidence, not the route. The submarine "
            "and the whale will both want your attention. Only the craft "
            "matters tonight."),
    date=(2028, 10, 27), time=(2, 30), sea=2, clouds="Clear", wind="E",
    difficulty=2, minutes=45, centre=(-6.0, 130.5),
    blue_nation="Australia", red_nation="China",
    brief=(
        "BANDA APPROACHES, middle watch. Something small and low is running "
        "south out of the Seram passage with almost no freeboard and no "
        "transponder. It may be carrying weapons for the airfield-and-port "
        "enclave Meridian's hard-liners still hold, it may be "
        "carrying people, and the difference decides what you are allowed to "
        "do about it.\\n\\n"
        "Your ship is working this water, with your Seahawk and Poseidon if you "
        "have them to fly. "
        "There is also a real submarine in this water - a Type 039 that has "
        "been quiet for eleven hours - and a biologic contact that three "
        "different ships have now reported as a hostile boat.\\n\\n"
        "SEARCH the lane south of the passage for her: she shows little on "
        "radar and less on sonar, and your helicopter and Poseidon are your "
        "best eyes. CLASSIFY her before anybody fires - on a night like this "
        "the fishing boat and the whale look the same. Then STOP her. Have "
        "your ship in the handover box to the south when she reaches it and "
        "she heaves to under your guns for the boarding party: her surrender "
        "and her cargo are the full result. If she will not stop, or you "
        "cannot be there in time, you are cleared to sink her once she is "
        "classified.\\n\\nDo not lose the ship doing it."),
    forces="Your patrol group, and your MH-60R and P-8A if you have them. In "
           "the water: a low-profile craft, a Type 039, a fishing boat and one "
           "very large mammal. Overhead, for a foreign military: a KJ-500 "
           "early-warning aircraft, a Ka-28 and a spotter drone.",
    objectives=[
        ("Track", "Find and classify the low-profile craft, then stop her: be in "
                  "the handover box with her when she arrives, or sink her",
         "30,-30,Fail,Main"),
        # The full result, scored only by the surrender: sinking her wins the
        # mission without it.
        ("Seized", "Take her intact: your ship in the handover box when she "
                   "arrives", "15,0,None"),
        ("Patrol", "Keep your flagship afloat", "15,-25,Complete"),
        ("Neutrals", "Do not shoot the wildlife or the fishermen",
         "0,-20,Complete"),
    ],
    victory=dict(kind="arrive", station="passenger", at=(-7.1, 130.1),
                 radius=20, min_units=1, objective="Track",
                 # The play test of 18 Oct 2026 found it unclear what to do
                 # with the craft. Two ends now, both said in the brief: she
                 # surrenders if the player's ship is in the box with her
                 # (also), or she is sunk once classified (or_destroyed).
                 also=[dict(units=["patrol"], min_units=1)],
                 bonus=["Seized"],
                 or_destroyed=(
                     "WHISKEY would not stop and is on the bottom of the Banda Sea, cargo and "
                     "all. The route is closed for tonight; the evidence went down with her."
                 ),
                 # The contact used to score the mission by driving itself
                 # into the box. Now nothing counts until the player has
                 # classified it - the mission is called The Quiet Passenger
                 # because finding out what it is IS the task.
                 after=dict(kind="classify", units="passenger", min_units=1,
                            intel=(
                                "ESCORT CONTACT REPORT: WHISKEY classified as a low-profile "
                                "semi-submersible. She has not answered the order to heave "
                                "to. Get your ship into the handover box with her and she "
                                "surrenders to the boarding party. If she will not stop, you "
                                "are cleared to sink her."
                            ))),
    # Sinking the craft is a win once she is classified (or_destroyed); sunk
    # before that, nothing can complete Track and the clock runs out.
    fatal=[F("Patrol", ["patrol"])],
    neutral_objective="Neutrals",
    win=(
        "WHISKEY has heaved to in the handover box under your guns, and the boarding party "
        "is aboard her. Her cargo and her crew are the Indonesian authorities' now. Forward "
        "all additional submarine and traffic reports separately."
    ),
    lose="The passenger is gone - into the handover without you, into the passage, or onto "
         "the bottom before anybody knew what she was. Either way the route it was running is "
         "still a rumour, and the only thing you positively identified all "
         "night had a blowhole.",
    stations={
        # Arafura faces the box she is walking the contact into (it is north
        # of her, where the contact comes from); the Type 039 runs south past
        # the passenger's track instead of sitting 82 NM away as scenery; the
        # fishing boat crosses that track; and every dissimilar aircraft has
        # its own station, because a P-8 formed 0.1 NM on a helicopter is a
        # formation no vanilla mission flies.
        "patrol": S(-5.9, 130.3, "Patrol", heading=20),
        "passenger": S(-5.2, 130.2, "Low-profile craft", heading=195),
        "sub": S(-5.6, 130.35, "Type 039 datum", heading=180),
        "whale": S(-5.95, 130.10, "Biologic contact", heading=150),
        "fishing": S(-5.7, 130.05, "Banda fishing boat", heading=60),
        "air": S(-6.2, 130.6, "Arafura Flight", heading=0, alt=2500),
        "mpa": S(-6.3, 130.7, "Maritime patrol", heading=0, alt=15000),
        "red_air": S(-4.4, 129.9, "PLAAF orbit", heading=180, alt=28000),
        "red_helo": S(-4.9, 130.15, "Helix track", heading=180, alt=4000),
        "red_uav": S(-5.0, 130.4, "Spotter track", heading=200, alt=12000),
        "home": S(-12.409, 130.8665, "RAAF Base Darwin"),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_opv_arafura", "patrol",
          weapons="Tight"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "air",
          alt=2500, weapons="Tight"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron3", alt=15000, weapons="Tight"),
        U("red", "red-storm-arsenal", "_narco_narcosub_adv", "passenger",
          name="Contact WHISKEY"),
        # Held: this is the week before Weapons Free, and a boat that has
        # been quiet for eleven hours is watching, not hunting. She started
        # 18 NM from a lone patrol ship with missiles and torpedoes free, and
        # the first public report named the result. Hold, not Tight: a Tight
        # boat still fires her anti-ship missiles at a ship the rest of her
        # side has classified, and Dragon Eye 03 is overhead to do that.
        U("red", "plan-submarines", "plan_ss_type_039", "sub", weapons="Hold",
          name="Contact SIERRA", depth="belowlayer",
          route=[(-6.3, 130.3, "belowlayer")], telegraph=2),
        U("red", "modern-plan-systems", "plaaf_kj-500", "red_air",
          name="Dragon Eye 03", weapons="Hold"),
        U("red", "modern-plan-systems", "plan_ka-28", "red_helo",
          name="Helix 11", alt=4000),
        U("red", "small-medium-uav-series", "usn_ForpostR705", "red_uav",
          name="Spotter drone", alt=12000),
        U("neutral", "humpback-whale", "civ_humpback", "whale",
          name="Biologic MIKE"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "fishing",
          name="Banda fishing boat", route=[(-5.5, 130.4, 0)], telegraph=2),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="core", num="05", key="Weapons Free", place="Timor corridor",
    intro="One ship of your choosing, one salvo, a target beyond the horizon - "
          "and a convoy behind you that the shot is actually for.",
    sender="Commodore Alex Mercer",
    intent=("Your ship has the shot. The Sovremenny fired on a protected "
            "convoy in daylight, and that changes what you may do to her. "
            "The convoy behind you is what the shot is for; the Type 071 "
            "transport is not. If she turns north, let her. Your ship starts "
            "on Weapons Tight: she defends herself, and the anti-ship "
            "missiles go when you order them. Come out with "
            "rounds left - there is no reload before Monday's convoy."),
    date=(2028, 10, 30), time=(14, 10), sea=4, clouds="Overcast", wind="SE",
    difficulty=3, minutes=55, centre=(-9.0, 131.0),
    blue_nation="Australia", red_nation="China",
    brief=(
        "TIMOR CORRIDOR. A Chinese surface action group is working south-east down "
        "the corridor screening an amphibious transport, and it has begun "
        "turning merchant traffic back by radio and then by gun.\\n\\n"
        "You send one ship, alone, sixty miles on their disengaged bow "
        "with the weather in your favour and a full deck-launcher load. The "
        "four merchants you are covering are ten miles behind you at a tug's "
        "speed, and ESCORT SEVEN, the Meridian boat that tried to stop Coral "
        "Pioneer on the eighteenth, is on their track to hold them for the "
        "surface group.\\n\\n"
        "Establish the military threat, engage it, and be somewhere else when "
        "the counter-strike arrives - their JH-7A strike pair is "
        "within range of this box and their helicopter is already up. The "
        "merchants in the lane are not targets because somebody wrote "
        "SANCTIONED on a manifest."),
    forces="One escort of your choice, with her anti-ship missiles and her flight, and RAAF Base "
           "Darwin for the strike aircraft you task. Opposing: a Sovremenny, "
           "a Type 071 with its Z-20J, a JH-7A pair and Meridian Escort "
           "Seven. Four protected merchants behind you, two neutral ones ahead.",
    objectives=[
        ("Escort", "Neutralise the Sovremenny screening the transport", "35,-30,Fail,Main"),
        ("Convoy", "Lose no more than one merchant, and not Coral Pioneer", "20,-30,Complete"),
        ("Magazine", "Bring your ship out with anti-ship rounds left", "10,-10,Complete"),
    ],
    # sag#1 is the Sovremenny. With both hulls counted, sinking the unarmed
    # transport won "neutralise the armed escort".
    victory=dict(kind="destroy", stations=["sag#1"], min_units=1,
                 objective="Escort"),
    # Losing the frigate ends it. It used to fail one objective and play on
    # with four merchants as the surviving Taskforce1.
    fatal=[F("Convoy", ["convoy"], 2), F("Convoy", ["convoy#1"]),
           F("Magazine", ["warramunga"])],
    neutral_objective="Convoy",
    win=(
        "The hostile escort has been neutralised. Report the convoy's position and remaining "
        "threats, then prepare to disengage with the ammunition you have left."
    ),
    lose="Your ship is gone or the convoy is broken. Either way nothing moves "
         "through this corridor tomorrow. Captain Prasetyo's report to Jakarta "
         "will be short, and it will be accurate.",
    stations={
        # "Sixty miles on their disengaged bow" - now sixty, not thirty-four
        # inside the Moskit envelope. The SAG steams for the convoy, which is
        # ten miles behind the frigate instead of 147 NM from anything; the
        # Seahawk starts on the frigate's disengaged quarter, not 16.7 NM
        # from a weapons-free Sovremenny whose SA-N-7 reaches 16.2; and there
        # is traffic in the lane for the identification premise to be about.
        "warramunga": S(-10.2, 131.7, "Escort", heading=310),
        "sag": S(-9.4, 131.1, "Opposing surface group", heading=140),
        "convoy": S(-10.3, 131.85, "Protected convoy", heading=70),
        "lane": S(-9.9, 131.4, "Corridor traffic", heading=70),
        "red_air": S(-8.6, 131.9, "Maritime strike flight", heading=200,
                     alt=24000),
        # Escort Seven holds the convoy at its inspection point, as the
        # 1 November intercept says she will; the surface group is the
        # "northern element" the same intercept names.
        # Ahead on the merchants' track, 28 NM out and closing at speed. It
        # started 10 NM from them, inside its own radar and Nasir reach of
        # four ships from the first second (first public report, Oct 2026).
        "inspection": S(-10.05, 132.25, "Inspection point", heading=240),
        "air": S(-10.35, 131.85, "Warramunga Flight", heading=320, alt=3000),
        # Darwin, not Tindal (play test, 18 Oct 2026): the strike cockpits
        # recover 140 NM away instead of 250, and the field the convoy sails
        # from is the one the player can plan before the start.
        "home": S(-12.409, 130.8665, "RAAF Base Darwin"),
    },
    units=[
        # Tight: on Free she fires all eight NSM by herself in the first
        # twenty seconds, and "with anti-ship rounds left" failed before the
        # player could act (play test, 25 Dec 2026).
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "warramunga",
          variant="Variant3", weapons="Tight"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "air", alt=3000),
        U("red", "chinese-navy-plan", "plan_em_sovremenny", "sag",
          name="Opposing escort", route=[(-10.3, 131.85, 0)], telegraph=3),
        U("red", "type-071-lpd", "plan_lpd_type_071", "sag",
          name="Amphibious transport", route=[(-10.3, 131.85, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "inspection",
          name="Meridian Escort 7", route=[(-10.3, 131.85, 0)], telegraph=4),
        # A maritime strike regiment that can strike: the default fit is four
        # short-range air-to-air missiles and three tanks.
        # It used to orbit 97 NM out with a 59-NM YJ-91, so "the counter-strike
        # arrives" never did. It marshals west on the SAG's back-bearing first
        # (so no shot before ~14 minutes: the player gets the surface action),
        # runs down the corridor onto the frigate's box, and goes home.
        U("red", "jh-7a", "plaaf_jh7a", "red_air", name="Strike flight lead",
          loadout="AntiShip", route=_SW05_STRIKE, telegraph=3),
        U("red", "jh-7a", "plaaf_jh7a", "red_air", name="Strike flight two",
          loadout="AntiShip", route=_SW05_STRIKE, telegraph=3),
        U("neutral", "re-power-resupply", "civ_ms_freighter_b", "lane",
          name="MV Kupang Trader", route=[(-9.7, 132.2, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_ms_ritina", "lane",
          name="MT Banda Spirit", route=[(-9.75, 132.1, 0)], telegraph=3),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "convoy",
          name="MV Coral Pioneer"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_roro_a", "convoy",
          name="MV Darwin Ranger", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_freighter_b", "convoy",
          name="MV Darwin Provider"),
        U("blue", "_vanilla", "civ_ms_ritina", "convoy",
          name="MT Timor Spirit"),
        # Air-tasking placeholder: no name, no objective, no line in the
        # briefing. Its only job is to be a cockpit a purchased aircraft can
        # take, the way every slot-tagged section in the shipped campaign is.
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "air"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "air"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="core", num="06", key="Blind Horizon", place="Arafura Sea",
    intro="The destroyer can defend what it can see. Everything past that is "
          "one unarmed Triton, and the enclave's J-16s are coming for it.",
    sender="Commodore Alex Mercer; Wing Commander Daniel Ward for the air plan",
    intent=((
        "The convoy needs protection while we establish the northern surface picture. Satellite"
        " and shore reports narrow the search, but they do not provide a continuous local "
        "track. Sentry 06 can classify the group; pushing it north exposes it to the "
        "approaching fighters. Use the available air cover deliberately. Bring back useful "
        "intelligence without losing the convoy to the search."
    )),
    date=(2028, 11, 2), time=(7, 0), sea=3, clouds="Scattered_1", wind="NW",
    difficulty=3, minutes=60, centre=(-11.0, 132.5),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "ARAFURA SEA, first light. Your flagship is covering a three-ship convoy south-west"
            " toward Darwin and can hold an air picture out to about her own horizon. The "
            "surface group that matters is somewhere north of that line.\\n\\nSENTRY 06 is your "
            "Triton, launched from Tindal, and it is the assigned aircraft for updating the "
            "northern surface search. Earlier satellite detections and merchant reports give a "
            "search area; they do not fix the group's current position. It is unarmed, it is "
            "slow, and a pair of J-16s has come south off the enclave field. Nobody holds "
            "them yet: expect them within about five minutes, on a vector that "
            "only makes sense if they know where the orbit is.\\n\\nClassify that surface group "
            "and it stays on your plot for the rest of the morning. To do it the Triton has to "
            "go north, into the part of the sky the J-16s own. Holding "
            "the Triton south reduces its exposure but leaves gaps in the northern search; the "
            "flagship must work with its remaining sensors and earlier reports. If the Korean "
            "detachment reached the join point on the fourth, ROKS SEJONG THE GREAT is in your "
            "screen for this one operation under Captain Han's rules: she fires when fired "
            "upon, or when you are.\\n\\nTwo Tindal F-35As are your entire air cover. You can "
            "spend them protecting the orbit or holding close escort on the convoy. You cannot "
            "do both, and whatever you lose today you do not have tomorrow.\\n\\nIf the group is "
            "classified, expect it to be screening something you have not seen yet, and expect "
            "to find out while the Triton is still north."
        )),
    forces="Your escort group, a three-ship convoy, two RAAF F-35A off Tindal, one MQ-4C Triton, a "
           "Wedgetail on a long orbit. Opposing: two J-16, a Y-20 shuttling "
           "into the enclave, a heavy-lift Mi-26 working the enclave's "
           "coast, and a surface group not yet located.",
    objectives=[
        ("Convoy", "Get Coral Pioneer and one other merchant to the passage window", "30,-30,Fail,Main"),
        # Fail at the end if never done: holding the Triton south is a
        # playable choice, and it costs fifteen. It used to resolve Complete
        # for +25 whether the group was ever seen or not.
        ("Picture", "Classify the northern surface group", "25,-15,Fail"),
        ("Sentry", "Keep the Triton flying", "25,-25,Complete"),
        ("Hobart", "Your flagship survives", "10,-20,Complete"),
        # Not on the player's list at briefing. Classifying the surface group
        # is what puts it there, which is the second reconnaissance decision:
        # the Triton is already north and the clock is already running.
        # `None` with a zero failure score: the native pairing for a hidden
        # optional task (9 of the 11 uses of None in the shipped missions look
        # exactly like this). Win without ever revealing it and it resolves to
        # nothing, which is the truth - there was no task.
        ("Airlift", "Identify the transport running into the enclave",
         "20,0,None,Hidden"),
    ],
    # The reconnaissance decision, and the reason this mission exists. Push the
    # Triton north far enough to classify the surface group and it is revealed
    # for the rest of the mission - Hobart fights with a picture. Keep the
    # Triton south where the J-16s cannot reach it and the convoy runs on the
    # destroyer's own horizon. Both are playable; neither is free.
    reveals={"Picture": dict(units=["red_sag", "red_air"], level="Identify",
                             seconds=-1,
                             intel=(
                                 "FUSION CELL / SENTRY 06: The northern group is a Luda "
                                 "destroyer and a Type 054A frigate, with the J-16s that came "
                                 "for the Triton. All of them are identified on the plot and "
                                 "held there for the rest of the operation."
                             ))},
    victory=dict(kind="arrive", station="convoy", at=(-11.9, 130.6), radius=30,
                 min_units=2, objective="Convoy",
                 also=[dict(units=["convoy#3"], min_units=1)]),
    # Losing the Triton is a COST - the objective fails, the intel says what
    # it means for tomorrow, and SW11 starts with a worse picture. It was an
    # instant red victory that cancelled the main objective, which nothing
    # in the text, the bible or the design ever intended.
    fatal=[F("Convoy", ["convoy#3"])],
    neutral_objective="Convoy",
    win="The convoy is through the window. Whatever Sentry 06 brought back or "
        "did not, the convoy is where it is supposed to be, and tomorrow "
        "starts from there.",
    lose=(
        "The escort operation has failed. Command requires the surviving force's positions and "
        "the last confirmed enemy contacts before it can plan another passage."
    ),
    stations={
        "hobart": S(-10.5, 132.0, "Escort", heading=250),
        "convoy": S(-10.6, 132.1, "Convoy", heading=250),
        # South of the fighters' reach at the start (PL-15 108 NM; the J-16s
        # are 113 NM from here), so "hold her south" is a real state and
        # "push her north" is a decision the player makes, not one the AI
        # makes for them in the first seven minutes.
        "isr": S(-9.8, 132.4, "Sentry orbit", heading=90, alt=50000),
        "cap": S(-10.2, 132.6, "Tindal CAP", heading=10, alt=30000),
        "aew": S(-11.6, 132.2, "Wedgetail orbit", heading=90, alt=32000),
        "tindal": S(-14.5, 132.5, "RAAF Base Tindal", heading=0),
        "red_air": S(-8.0, 133.0, "Enclave fighters", heading=180, alt=34000),
        # Inbound to the enclave, which is NORTH of the fighters' field - it
        # used to fly south-west, away from it, through the CAP and into
        # Hobart's SAM envelope. Now it comes up from the south-east, well
        # east of anything Hobart can reach, and the Triton has to be north
        # to see it.
        "red_lift": S(-8.6, 134.2, "Enclave shuttle track", heading=330,
                      alt=28000),
        # A PLA heavy-lift helicopter moving stores along the enclave's
        # coast, low and slow, east of the J-16s' field and outside the
        # Airlift objective (which stays the Y-20's).
        "red_helo": S(-8.2, 134.6, "Heavy-lift helicopter", heading=300, alt=4000),
        # 99 NM from Hobart and steaming for the convoy: YJ-83 reach plus an
        # hour at 24 kn is 109. It was 204 NM away and stationary, so the
        # "launch basket" the defeat text talks about did not exist. And 51 NM
        # from the Triton's orbit: at 46 the 054A had her inside its HQ-16C
        # from the first second.
        "red_sag": S(-9.02, 132.74, "Opposing surface group", heading=235),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ddg_hobart", "hobart"),
        U("blue", "SEST_ADF_Persistent_ISR", "raaf_mq-4c_triton", "isr",
          name="Sentry 06", weapons="Hold"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap",
          squadron="Squadron3"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron3"),
        U("blue", "euromod-ran", "E7A_Wedgetail", "aew",
          weapons="Hold"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_tindal", "tindal",
          name="RAAF Base Tindal", nation="australia", weapons="Hold"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_bulk", "convoy",
          name="MV Weipa Trader", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_freighter_d", "convoy",
          name="MV Gove Provider"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "convoy",
          name="MV Coral Pioneer"),
        # A patrol box south of their field: they hold it, and the orbit that
        # crosses into it is the orbit that gets shot at. Off the field at
        # minute 5 (13 Oct, option b): at spawn they are 114 NM from the
        # Triton's orbit with a 108 NM PL-15, half a minute from a shot the
        # player had no time to decide about.
        U("red", "j-16-multirole", "plaaf_j16", "red_air", name="Enclave 11",
          route=[(-8.4, 133.3, 34000), (-8.2, 132.7, 34000)], enter=5),
        U("red", "j-16-multirole", "plaaf_j16", "red_air", name="Enclave 12",
          route=[(-8.2, 132.7, 34000), (-8.4, 133.3, 34000)], enter=5),
        # Mil Mi-26 Halo (3841089493), flagged Chinese: the PLA flies the Mi-26TC.
        U("red", "mil-mi-26-halo", "sov_mi26", "red_helo", name="Halo 47", nation="China",
          alt=4000, loadout="Transport", weapons="Hold", route=[(-7.9, 134.0, 4000)]),
        U("red", "y-20-kj-3000", "plaaf_y-20a", "red_lift", name="Shuttle 40",
          alt=28000, weapons="Hold", route=[(-6.2, 133.9, 28000)]),
        # Named by class - which is what an Identify-level reveal shows - not
        # "north" and "south", which the formation put the wrong way round.
        U("red", "chinese-navy-plan", "plan_ddg_luda_typ_051dt", "red_sag",
          name="Luda destroyer", route=[(-10.3, 132.3, 0)], telegraph=3),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "red_sag",
          name="Type 054A frigate", route=[(-10.3, 132.3, 0)], telegraph=3),
    ],
))

MISSIONS.append(dict(
    group="core", num="07", key="Long Way Home", place="Northern air corridor",
    intro="A tanker with everybody's fuel on board, a flight that cannot get "
          "home without it, and interceptors that can out-reach all of it.",
    sender="Wing Commander Daniel Ward, Air Component, RAAF Tindal",
    intent=("This is a recovery, not a sweep. The tanker is the mission. The "
            "package needs it, the interceptors know where it is, and "
            "Wedgetail can see them coming but cannot stop them. Nothing you "
            "shoot down today is worth the tanker."),
    date=(2028, 11, 5), time=(11, 0), sea=2, clouds="Clear", wind="SE",
    difficulty=3, minutes=50, centre=(-7.0, 133.0),
    blue_nation="Australia", red_nation="Russia",
    brief=(
        (
            "HIGH OVER THE BANDA ARC. Weather over the enclave pushed the morning package forty"
            " minutes long and everybody is coming home on somebody else's fuel. TEXACO 41 is "
            "the only tanker in the corridor and three different flights are booked on "
            "it.\\n\\nFUEL: The returning Super Hornets and their Growler cannot reach Darwin "
            "with a reserve on what they carry. Nor can RAIDER 21, the USAF B-21 coming back "
            "from the enclave strike out of Tindal and the third flight on TEXACO's book; it "
            "is stealthy, it checks in about three minutes from now, and it will make its own "
            "way once it has fuel. TEXACO works her boom or her two hoses, never both at once, "
            "and takes receivers in the order they call. The Navy jets call first and go first, "
            "two on the hoses and one waiting; RAIDER 21 waits off her wing and takes the boom "
            "when the hoses are clear. TEXACO holds 18,000 feet so "
            "that a heavy receiver can stay on the boom, "
            "and has about twenty tonnes left to give. RAIDER 21 alone could take all of it. "
            "A receiver with enough to get home is a receiver you can send home, and the sooner "
            "you do, the sooner the next one plugs in.\\n\\nTHREAT: "
            "The Russian expeditionary detachment supporting the enclave has put two "
            "MiG-31s up out of the enclave field, where it has also set up an S-500 battery; "
            "the battery covers the field, four hundred miles north, not the corridor. "
            "Wedgetail does not hold the MiGs yet: expect "
            "them within about five minutes, above fifty thousand feet and close, on a "
            "vector toward the tanker track. Their AEW aircraft is behind them and their own "
            "tanker is behind that, which tells you this was planned. A tanker with aircraft "
            "on its hoses flies straight and slow.\\n\\nRECOVERY LINE: The circle labelled "
            "RECOVERY LINE on your map, forty miles across, 170 miles south-south-west of "
            "TEXACO's station on the direct track to Darwin and beyond the interceptors' "
            "reach. The operation is complete when TEXACO 41 is inside that circle with at "
            "least two of the three returning jets, before the window closes. TEXACO runs north "
            "for two minutes to meet her receivers, turns in front of them and flies the Darwin "
            "track straight to the line, giving fuel on the way: under forty minutes if nobody "
            "stops her. The Navy jets carry on down the same track once they have fuel and wait "
            "for her there. If she still has receivers when she gets there, she orbits at the line until "
            "they are done. The north end of that run is inside the interceptors' reach; turn "
            "her back early and the package has to chase her.\\n\\nYou have "
            "a USAF Raptor pair on station. The MiG-31s have an altitude"
            " and speed advantage on this approach. A stern chase would draw you away from the "
            "tanker and consume the recovery margin. Break the shot, not the aircraft. Bring "
            "the tanker home."
        )),
    forces="Two F-22 on station, one EA-18G, two returning F/A-18F, a returning "
           "B-21, a Wedgetail "
           "orbiting to the south, one RAAF KC-30A, HMAS Arunta "
           "on picket near the track. Opposing: two MiG-31BM, one A-50U, one Il-78, "
           "and an S-500 battery at the enclave field.",
    objectives=[
        ("Tanker", "Bring TEXACO 41 into the RECOVERY LINE circle, 170 miles "
                   "south-south-west on the Darwin track", "35,-35,Fail,Main"),
        ("Package", "Bring the returning three home: none lost, and two inside the "
                    "circle with TEXACO", "20,-25,Complete"),
        ("Raptors", "Do not trade the Raptors for the interceptors",
         "10,-10,Complete"),
    ],
    victory=dict(kind="arrive", station="tanker", at=(-9.4, 132.6), radius=35,
                 min_units=1, objective="Tanker",
                 # The name written beside the circle on the map (owner play
                 # test, 23 Dec: "the tankers recovery line is not so clear").
                 label="RECOVERY LINE - TEXACO 41",
                 # "Bring the returning flight home" is a win condition now,
                 # not a tripwire: two of the three have to be at the
                 # recovery line with the tanker.
                 also=[dict(units=["package"], min_units=2)]),
    # The tanker ends it. The package ends it at TWO lost - one Rhino down
    # used to end the mission with a message saying the tanker was gone.
    fatal=[F("Tanker", ["tanker"]), F("Package", ["package"], 2)],
    neutral_objective="Package",
    # TEXACO's own word on where the line is, what she has and who goes first,
    # as she turns, ahead of the standing report at minute eight.
    reports=[dict(minute=2, intel=(
        "TEXACO 41: Turning south in front of the package. My recovery line is the circle "
        "marked on your map, bearing 202 from my station for 170 miles on the Darwin track, "
        "and I fly straight to it at eighteen thousand with about twenty tonnes to give. "
        "Navy on the hoses first. RAIDER 21 checks in behind them in a minute and takes the "
        "boom last."))],
    win=(
        "The tanker and required returning aircraft have reached the recovery line. Account for"
        " the remaining package and pass the current interceptor picture to air control."
    ),
    lose="The tanker is down, or the package is. Either way every sortie in "
         "the north tomorrow gets shorter, and the ones over the enclave do "
         "not happen at all.",
    stations={
        # 18,000 ft, not 26,000 (23 Dec 2026, owner play test: an F-15EX with a
        # MALICE fit "kept disconnecting" and flew nose-high). The game's own
        # refuelling envelope, run on the installed files: at 26,000 ft the
        # KC-30A flies about 297 KIAS and a heavy receiver's top speed on dry
        # thrust falls below that as it fills; this mission's own receivers
        # only just hold it there (Super Hornet and Growler to 26,000 ft, not
        # 28,000). At 18,000 ft every one of them and the heaviest F-15EX fit
        # hold her speed in a turn with thrust in hand; at 20,000 ft that fit
        # no longer does. Heading 22 is the first leg of her route, towards
        # the receivers (see her unit below).
        "tanker": S(-7.2, 133.0, "Texaco 41", heading=22, alt=18000),
        "package": S(-6.6, 133.2, "Returning package", heading=200, alt=28000),
        # The third flight on TEXACO's book: a B-21 recovering on Tindal,
        # behind the package and above it. Not in "package", so the
        # package's two-lost fatal is unchanged. 30,000 ft, not 38,000
        # (25 Dec 2026): it settles beside the tanker in about 8 minutes from
        # here. In the mission from minute 3 (enter= below).
        "bomber": S(-6.6, 132.9, "Raider 21", heading=200, alt=30000),
        "cap": S(-6.9, 133.4, "Raptor pair", heading=20, alt=40000),
        "red_air": S(-5.6, 132.6, "Interceptor pair", heading=170, alt=52000),
        # On the Foxhounds' back-bearing, as the brief says - "their AEW
        # aircraft is behind them and their own tanker is behind that" - not
        # 150 NM west where nothing on the map could confirm the sentence.
        "red_support": S(-4.6, 132.45, "Support orbit", heading=170, alt=30000),
        "picket": S(-7.6, 133.4, "Surface picket", heading=270),
        # "WEDGETAIL IS ON A LONG ORBIT AND CAN SEE THE SECTION COME SOUTH"
        # - Ward's memo, the page before this mission. South of the tanker
        # track, out of the Foxhounds' reach, recovering on Darwin.
        "aew": S(-8.3, 133.5, "Wedgetail orbit", heading=90, alt=32000),
        "home": S(-12.409, 130.8665, "RAAF Base Darwin"),
        # The detachment's S-500 beside the Biak enclave field, 380 NM north
        # of the tanker track: the 40N6 reaches 215 NM, so the battery is in
        # the picture without reaching the recovery the mission is about.
        "red_sam": S(-1.17, 136.08, "Enclave air defence"),
    },
    units=[
        # FUEL (game 0.9.3; build 261116 ignores both keys and starts everything
        # full, as every SEST mission did until 23 Dec 2026). "Everybody is
        # coming home on somebody else's fuel" was only a sentence: the owner's
        # play test found the B-21 with too much fuel to need the tanker, and
        # the same was true of the package. The figures are the game's own
        # (FuelPlanning, on the installed files), for the trip to Darwin from
        # where each starts:
        #   TEXACO 41   40 % = 44.0 t: less her 10 t recovery reserve and the
        #               12.6 t the game books for her own trip home, 21 t to give
        #   Rhino       40 % = 2,760 kg: home takes 2,250 + 820 reserve (300 short)
        #   Grizzly     25 % = 2,410 kg: home takes 1,830 + 910 reserve (330 short)
        #   RAIDER 21   14 % = 6,300 kg: home takes 3,000 + 3,670 reserve (380 short;
        #               it burns about 1,900 waiting for its turn, so 12 % would
        #               have put it on the boom below its reserve)
        # Each is short of home WITH its reserve and still has the fuel to land
        # there on it, so a lost tanker is a bad day and not three ditchings.
        # relies_on_tanker: the game then sends a short aircraft to the tanker
        # ("joker") instead of flying it home out of the player's hands.
        #
        # THE TRACK (25 Dec 2026, after two PC runs). Without a route a tanker
        # with receivers booked flies the game's own anchor
        # (Aircraft.TankerNeedsAnchor: 40 km legs, so she turns for nearly half
        # of the time), and the bomber never got from her wing to the boom in
        # it. With one she flies it: 12 NM up the track to meet the package, a
        # turn in front of it, then 180 NM straight and level to the middle of
        # the recovery circle. On the PC (third run, same day) two Navy jets
        # took fuel from minute 10, the third by 13, the bomber at 18, and she
        # was at the circle at about minute 37 of 50. Still booked there,
        # with no waypoint left, she anchors on it. She turns at about the
        # latitude she started from, so the Foxhounds still find her in the
        # north ("a tanker that leaves at once is never in reach").
        U("blue", "french-air-force", "aus_a330_mrtt", "tanker", name="Texaco 41",
          weapons="Hold", fuel=40,
          route=[(-7.015, 133.075, 18000), (-9.827, 131.93, 18000)]),
        U("blue", "f-22", "usaf_f-22_s6", "cap", name="Raptor 11"),
        U("blue", "f-22", "usaf_f-22_s6", "cap", name="Raptor 12"),
        # The conventional fit (rule 3): every other usn_ea-18g fit hangs
        # the AIM-260.
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_ea-18g", "package",
          squadron="Squadron6", name="Grizzly 31", loadout="SEST_SEAD120D",
          fuel=25, relies_on_tanker=True, route=_SW07_RECOVERY),
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_fa-18f_blk3", "package",
          squadron="Squadron8", name="Rhino 21", fuel=40, relies_on_tanker=True,
          route=_SW07_RECOVERY),
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_fa-18f_blk3", "package",
          squadron="Squadron8", name="Rhino 22", fuel=40, relies_on_tanker=True,
          route=_SW07_RECOVERY),
        # B-21 Raider (3821992229), RSG: placed as the game reads it, no patch.
        # Short of fuel, not sent back north to strike (the owner's other idea,
        # 23 Dec): her JASSM-ER reaches 500 NM in the game's data and the only
        # ground force in the mission, the S-500 at Biak, is 360 NM from where
        # she starts, so a strike would cost her neither fuel nor time and
        # would put no load on the tanker. Fuel does, and it is what the
        # mission says it is about.
        U("blue", "b-21-raider", "usaf_b-21_raider", "bomber", name="Raider 21",
          alt=30000, loadout="B21LandAttack", weapons="Hold",
          # Minute 3, behind the package's fuel calls: the tanker takes
          # receivers in the order they ask, boom or hoses but never both, so
          # a bomber that asked first (25 Dec 2026, both PC runs) kept three
          # jets off the hoses for as long as it needed. Last in the queue it
          # can hold up nobody, and the win does not need it.
          enter=3, fuel=14, relies_on_tanker=True,
          # One leg, to Tindal: a receiver goes back to its next waypoint
          # after the boom, and one on TEXACO's old station turned it
          # north-east for eight minutes (third PC run).
          route=[(-14.52, 132.38, 30000)]),
        # Not Perth: she is Variant8, on sale from the first window, and can be
        # lost in Weapons Free or Blind Horizon three days earlier - a blank
        # mission would sail her again, undamaged. Arunta is never sold and
        # sails nowhere else in the campaign.
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "picket", variant="Variant2",
          name="HMAS Arunta"),
        # "On a vector toward the tanker track", then "turned back": a sweep
        # to TEXACO's station (the R-33 reaches 86 NM; the orbit was 99 NM
        # out and never threatened her) and home to their own AEW and tanker.
        # A tanker that leaves at once is never in reach; one that lingers is.
        # Up at minute 5 (13 Oct, option b): at spawn the package is 68-70 NM
        # away, inside the R-33's 86 NM from the first second.
        U("red", "mig-31-foxhound", "wp_mig-31bm", "red_air", name="Foxhound 51",
          route=_SW07_SWEEP, telegraph=3, enter=5),
        U("red", "mig-31-foxhound", "wp_mig-31bm", "red_air", name="Foxhound 52",
          route=_SW07_SWEEP, telegraph=3, enter=5),
        U("red", "a-50-il-76", "wp_a-50u", "red_support", name="Mainstay 20",
          weapons="Hold"),
        U("red", "il-78", "wp_il-78", "red_support", name="Midas 30",
          weapons="Hold"),
        # MNO's own S-500: the 40N6 launcher, flagged Russian.
        U("red", "SEST_Own_Units", "wp_S-500_40n6_tel", "red_sam", name="S-500 battery (Biak)",
          nation="Russia"),
        U("blue", "euromod-ran", "E7A_Wedgetail", "aew", name="Wedgetail 02",
          weapons="Hold"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="core", num="08", key="The Open Door", place="Contested enclave",
    intro="Open a seventy-minute relief window over the enclave on Biak, "
          "where Russian advisers are running the air defence.",
    sender="Commodore Alex Mercer",
    intent=((
        "Protect both relief transports and bring at least one into the safe area before the "
        "seventy-minute window closes. Losing either transport ends the operation. Suppress the"
        " battery covering their approach while avoiding the civilian buildings. The relief "
        "movement takes priority over damage to the airfield."
    )),
    detached=True,
    date=(2028, 11, 8), time=(4, 50), sea=2, clouds="Scattered_1", wind="NE",
    difficulty=4, minutes=70, centre=(-2.0, 136.0), geography="coast",
    blue_nation="Australia", red_nation="Russia",
    brief=(
        (
            "THE ENCLAVE, BIAK, before dawn. Local Indonesian authorities have negotiated a "
            "seventy-minute window to move civilians and emergency supplies out of the port. "
            "The battery covering the approach is an S-400 the first reports called "
            "man-portable. Its crews are from the Russian detachment, not Meridian's hard-line "
            "faction, which seized the airfield. The battery went dark when the window was "
            "agreed; nobody expects it to stay dark, and its radars should be back up "
            "within about five minutes.\\n\\nGRIZZLY, the Growler, has the jamming and "
            "the anti-radiation shots, off the US carrier THEODORE ROOSEVELT. The F-35 pair "
            "carries the follow-up strike, out of Langgur on the Kai group - Captain Prasetyo "
            "has lent the strip for this one operation and not an hour longer, and the pair "
            "recovers there, not on the carrier. The two relief KC-130Js are holding to the "
            "west and will not come in while that radar is up. If the coasters got fuel into "
            "Langgur on the tenth, a second KC-46, TEXACO 53, backs up TEXACO 52 on the "
            "refuelling tracks south-west of the box. TEXACO 52 is available either way. "
            "Langgur also has a modern resident detachment: F-16CMs, a Saab GlobalEye, "
            "F-35As, Growlers, P-8s, a KC-46 and Seahawks. THEODORE ROOSEVELT is in the "
            "Arafura Sea, south of Papua.\\n\\nSuppress the battery, put its launcher out of the argument, and "
            "let the transports through. You are not levelling a regional industrial complex to"
            " do it. Everything on that field that is not shooting at you is somebody's town."
        )),
    forces="One EA-18G off Theodore Roosevelt, two F-35A out of Langgur, "
           "two relief transports, Texaco 52 and Langgur's modern resident wing. "
           "Texaco 53 joins if Weather Alternate was completed. Opposing: an S-400 "
           "battery with its Flap Lid, a ballistic launcher, a modern airbase, "
           "and a small Russian detachment with Hinds, Hips and Frogfoots.",
    objectives=[
        ("Window", "Get the relief aircraft through to the safe box",
         "40,-40,Fail,Main"),
        ("Battery", "Neutralise the surface-to-air battery", "20,-15,Complete"),
        ("Town", "Leave the civilian buildings on the field standing",
         "0,-30,Complete"),
    ],
    victory=dict(kind="arrive", station="relief", at=(-2.9, 135.2), radius=25,
                 min_units=1, objective="Window"),
    fatal=[F("Window", ["relief"])],
    neutral_objective="Town",
    win=(
        "A relief transport has reached the safe area and both transports remain available. "
        "Report the remaining aircraft and the battery's status so the relief authorities can "
        "plan the next movement."
    ),
    lose="A relief transport is down, and the window with it. The next "
         "negotiation starts from a worse place.",
    stations={
        # The door is BETWEEN the relief and safety now. The transports used
        # to spawn 113 NM south of the battery flying away from it toward a
        # box 230 NM further south - a win by transit that the SEAD had no
        # bearing on. They come from the north-west, outside the site's
        # longest missile, hold a leg for seventeen minutes, then turn in
        # for a box south-west of the field: 55 minutes of flying in a
        # 70-minute window, with the battery between them and it. The
        # package starts 123 NM out - inside the Growler's 140 NM HARM - and
        # the battery comes up at minute 5 (the 48N6E3 reaches 156 NM and the
        # 40N6 250, so a battery there from the start had the package in its
        # envelope with its radars on).
        "strike": S(-3.15, 136.1, "Strike package", heading=10, alt=30000),
        "relief": S(-0.4, 132.5, "Relief flight", heading=170, alt=14000),
        "box": S(-2.9, 135.2, "Safe box", heading=0),
        "battery": S(-1.0, 136.0, "S-400 battery", heading=180),
        "field": S(-1.1, 136.2, "Enclave airfield", heading=90),
        "detach": S(-1.2, 136.4, "Foreign detachment", heading=180, alt=4000),
        "port": S(-4.5, 137.0, "Civilian port", heading=0),
        "coaster": S(-3.0, 135.3, "Relief coaster", heading=90),
        "sea": S(0.5, 135.5, "Offshore picket", heading=180),
        # The Growler's deck. The RAAF F-35A file says CarrierCapable=False,
        # so the pair cannot use it: the nearest Australian field is
        # Scherger, 707 NM south, outside a 547 NM radius, and the answer is
        # the Indonesian strip on the Kai group that SW10's F-2As also use -
        # 230 NM from the package, inside the radius, on proven ground, and
        # in the fiction Prasetyo's to lend. It is placed whether or not
        # any optional operation was flown: SW08 must launch on its own.
        # Cenderawasih Bay was on the wrong side of Papua. Use the Arafura
        # Sea SOUTH of Papua, over 36 NM off the source coast, clear of Aru.
        "cvn": S(-6.4, 135.5, "Carrier group south of Papua"),
        "strip": S(-5.6614, 132.7314, "Langgur forward strip"),
    },
    units=[
        # No home field: the nearest Australian base is Scherger, 707 NM
        # south, which is not a sortie. These aircraft keep unlimited fuel -
        # the game's own tooltip prescribes exactly that when no airbase is
        # available, and a base on the map that nothing can reach is worse
        # than none.
        # The anti-radiation shots on the conventional fit (rule 3): two
        # AGM-88G, as MurderHornetSEADHeavy carried, with AIM-120D in place
        # of its AIM-260.
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_ea-18g", "strike",
          squadron="Squadron6", loadout="SEST_SEAD120D"),
        # "The F-35 pair carries the follow-up": JSM, 120 NM, internal. They
        # carried four AIM-120s.
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "strike",
          squadron="Squadron3", loadout="StrikeLongRangeStealth"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "strike",
          squadron="Squadron3", loadout="StrikeLongRangeStealth"),
        U("blue", "us-naval-aviation", "usmc_kc-130j", "relief",
          name="Relief 61", alt=12000, weapons="Hold",
          route=[(-1.6, 132.8, 14000), (-2.9, 135.2, 14000)]),
        U("blue", "us-naval-aviation", "usmc_kc-130j", "relief",
          name="Relief 62", alt=12000, weapons="Hold",
          route=[(-1.6, 132.85, 14000), (-2.9, 135.25, 14000)]),
        # The battery comes up at minute 5 (13 Oct): its 40N6 reaches 250 NM,
        # so the package, 123 NM out at 30,000 ft, was inside the envelope
        # and the radar's line of sight from the first second. One formation,
        # so the radar comes up with the launchers.
        U("red", "sa-21-s400", "wp_sam_site_sa-21", "battery",
          name="Enclave battery", enter=5),
        U("red", "sa-21-s400", "wp_sa-21_flaplid", "battery",
          name="Battery radar", enter=5),
        U("red", "sa-21-s400", "wp_sa-21_40n6_tel", "battery",
          name="Battery launcher", enter=5),
        U("red", "pla-land-unit-pack", "pla_df-21c_tel", "field",
          name="Transporter-erector"),
        U("red", "pla-land-unit-pack", "pla_apc_zbl-08", "field",
          name="Field security"),
        U("red", "SEST_Own_Units", "pla_airbase_modern", "field",
          name="Enclave airfield"),
        U("red", "SEST_Own_Units", "wp_airbase_modern", "field",
          name="Detachment dispersal"),
        U("red", "mi-24", "wp_mi-24p", "detach", name="Hind 21", alt=3000),
        U("red", "mi-8-t-tv", "wp_mi-8tv", "detach", name="Hip 41", alt=2500),
        U("red", "mi-8ew", "wp_mi-8ew", "detach", name="Hip EW 43", alt=5000),
        U("red", "su-25", "wp_su-25sm3", "detach", name="Frogfoot 61", alt=14000),
        # On the field, beside the airbase and the launcher - "everything on
        # that field that is not shooting at you is somebody's town". They
        # used to sit 211 NM away where no strike could have touched them.
        U("neutral", "buildings-targets-missions", "Coal_PowerPlant", "field",
          name="Field power station"),
        U("neutral", "buildings-targets-missions", "4tentgroup", "field",
          name="Civilian shelter camp"),
        U("neutral", "_vanilla", "civ_ms_encounter", "coaster",
          name="Relief coaster"),
        U("blue", "modern-us-navy", "usn_cvn_nimitz_2025", "cvn",
          name="USS Theodore Roosevelt"),
        U("blue", "_vanilla", "airfield_small_1", "strip",
          name="Langgur forward strip", weapons="Hold", air_group=LANGGUR_AIR_GROUP),
        # Shared modern detachment; no inherited F-4/EA-6 resident aircraft.
    ],
))

MISSIONS.append(dict(
    group="core", num="09", key="Southern Lifeline", place="Rear support area",
    intro="HMAS Collins on the surface alongside the replenishment ship HMAS "
          "Stalwart: the most vulnerable thing either of them will ever do.",
    special=(
        "STALWART and COLLINS must both be inside the five-nautical-mile service area at the "
        "35-minute check, then reach the withdrawal line together. Completion releases the next"
        " ammunition allocation for Common Sea."
    ),
    sender="Commodore Alex Mercer; Commander Mara Kila for the eastern route",
    intent=((
        "Protect Stalwart and Collins at the service rendezvous. Both must be inside the area "
        "for the 35-minute check and then withdraw south together. Collins is exposed while "
        "surfaced, and enemy reconnaissance has been reported nearby. Keep the approaches "
        "covered and bring both vessels out."
    )),
    date=(2028, 11, 11), time=(6, 30), sea=2, clouds="Broken_2", wind="SE",
    difficulty=3, minutes=85, centre=(-12.5, 146.0),
    blue_nation="Australia", red_nation="Russia",
    brief=(
        # The engine has no dwell, alongside, surfaced or depth predicate -
        # eleven condition types across the whole shipped corpus and not one
        # of them measures time spent in an area, a unit's speed or its
        # depth. What it does have is `03 Lifeline` Trigger8: an area test
        # AND a clock, on units that start inside the area. So the window is
        # scored as "both ships still in the box when the window closes",
        # and the briefing states exactly that rule. Surfaced stays a house
        # rule, in the fiction's own voice. The transfer the brief describes
        # is the one the data sets up: SEST RAN Fleet gives STALWART the
        # supply system in integration/common/ras.py (half a mile, 12 kn for
        # her and 16 for the receiver, nothing dearer than the NSM's 8000
        # points), and what it says crosses is what that system passes. It
        # is just not what is scored.
        (
            "REAR SUPPORT AREA, Coral Sea, east of Cape York. COLLINS has been out for "
            "thirty-five days and comes home next week whatever happens today. She is surfaced "
            "alongside STALWART taking fuel, stores and torpedoes, and putting two crew across "
            "for medical, and while she is up there she is a very large grey target making four"
            " knots.\\n\\nThe service window is thirty-five minutes and it runs on the clock, "
            "not on how much crossed the hose. What crosses is real: STALWART passes COLLINS her"
            " torpedoes, and any escort that comes inside half a mile at twelve knots or less "
            "can take missiles back across - she will pass anything up to an NSM, a Tomahawk or"
            " an SM-6 - for as long as her magazines last. STALWART and COLLINS have to be "
            "inside the service box - five miles around the rendezvous - when the window "
            "closes; what you do with them in between is your judgement, and the clock does not"
            " stop for you. Hold it and your ships are rearmed before the Banda convoy on the "
            "twentieth; miss it and they sail that convoy on what they have left. When the "
            "thirty-five minutes are up, both of them go together to the withdrawal line "
            "eighteen miles south, and COLLINS dives the moment she is clear of the "
            "hose.\\n\\nSTALWART has the duty. MV Coral Provider was pencilled in with the dry "
            "stores; she sails only if SUPPLY survived the Gulf of Papua passage in "
            "October.\\n\\nA Russian Tu-214R came down the outside of the box last night and "
            "did not go home, which usually means somebody now knows where to look. She is off "
            "the scope for now: expect her back over the box about five minutes in, with the "
            "Akula that is unaccounted for to the south-east closing behind her. There is also a"
            " Flanker pair within range of here "
            "with a Helix spotting for them off a tender that has been loitering north of the "
            "box since Tuesday. Assume one of those Flankers is carrying something for a ship. "
            "Keep the window open and get everybody out of it."
        )),
    forces="HMAS Stalwart, HMAS Collins surfaced for service, your escort and "
           "her flight; one P-8 from Scherger if tasked. Opposing, all Russian: one Akula, "
           "one Tu-214R, a Flanker pair with a Ka-27RLD spotting for them, and an "
           "armed intelligence trawler keeping station on the group.",
    objectives=[
        ("Service", (
            "Have STALWART and COLLINS inside the service area at 35 minutes, then bring both "
            "to the southern withdrawal line"
        ), "35,-35,Fail,Main"),
        ("Collins", "HMAS Collins must survive", "25,-35,Complete"),
        ("Supply", "HMAS Stalwart must survive", "20,-30,Complete"),
    ],
    # Stalwart AND Collins, not "any two of the group" - the freighter could
    # otherwise stand in for the submarine the mission is about. The window
    # is the stage: both ships still inside five miles of the rendezvous
    # WHEN the clock reaches thirty-five minutes (03 Lifeline Trigger8's
    # shape). Dive and run at t=0 and the stage never fires, so the
    # withdrawal line never opens. The line itself is authored, not solved:
    # the group sits in open water where nothing snaps, and the solver does
    # not know that the first thirty-five minutes are spent standing still.
    victory=dict(kind="arrive", units=["support#1", "support#2"], min_units=2,
                 station="support", objective="Service",
                 # A mile nearer than it was: the reach check now takes the
                 # 35-minute rendezvous off Collins's window, and at ten
                 # knots the old line was a cable past what that bought.
                 at=(-13.78, 148.35), radius=12,
                 after=dict(kind="area", units=["support#1", "support#2"],
                            at_unit="support#1", radius=5, min_units=2,
                            after_minutes=35, sets="SW09ServiceHeld",
                            intel=(
                                "SERVICE CONTROL: Stalwart and Collins are inside the area at "
                                "the scheduled check. The protected rendezvous is complete and "
                                "the next ammunition allocation is released. Withdraw both "
                                "vessels south together. The last reconnaissance report remains"
                                " a warning, not a confirmed incoming raid."
                            ))),
    # Each named participant ends the mission by being lost, and fails its
    # own objective. MV Coral Provider is deliberately not here: she carries
    # no objective, she only exists when SUPPLY survived Steel Highway, and
    # as a third member of the "support" station she was a silent defeat
    # condition that reported Collins sunk while Collins was alongside.
    fatal=[F("Collins", ["support#2"]), F("Supply", ["support#1"])],
    neutral_objective="Service",
    win=(
        "Stalwart and Collins have completed the service check and reached the southern "
        "withdrawal line. Command can release the next ammunition allocation. Kila, from "
        "Moresby: 'Send the next one.'"
    ),
    lose="The support group is broken. Every boat in the north now has to come "
         "all the way home to do what should take four hours out here.",
    stations={
        "support": S(-13.5, 148.4, "Support group", heading=200),
        # Her own station: a conditional hull inside an unconditional
        # formation is a shape no vanilla file uses (10 Vengeance at Luzon's
        # one SpawnByVariable formation is conditional throughout).
        "stores": S(-13.45, 148.33, "Dry stores", heading=200),
        "escort": S(-13.62, 148.55, "Escort", heading=160),
        # On the threat axis, not thirty miles north of it.
        "air": S(-13.7, 148.65, "Perth Flight", heading=135, alt=3000),
        "mpa": S(-13.2, 148.9, "Maritime patrol", heading=135, alt=8000),
        "cape": S(-12.5, 142.0, "Cape York strip", heading=0),
        # Fifty miles east-south-east and closing at twenty knots: across the
        # withdrawal track about when the window closes, and inside the
        # Seahawk's reach from minute 5, when she joins. She used to be 204
        # NM away, pointed elsewhere, with no route - set dressing with
        # torpedoes.
        "red_sub": S(-14.0, 149.1, "Akula datum", heading=290),
        # Twelve miles north-east of the support group and keeping station on
        # it: the trawler that has been "fishing" beside the RAS box all week.
        "picket": S(-13.35, 148.6, "Trawler picket", heading=200),
        # Now only the Ka-27RLD, on the seat it held beside the scout and
        # the Flankers before they were split off.
        "red_air": S(-11.05, 148.0, "Opposing aviation", heading=180, alt=30000),
        # Split off red_air so neither routed flight follows an orbiting
        # leader; both keep the spawns they had there.
        "red_scout": S(-11.0, 148.0, "Scout", heading=180, alt=34000),
        "red_raid": S(-11.0, 148.05, "Flanker pair", heading=180, alt=30000),
        "home": S(-12.6188, 142.094, "RAAF Base Scherger"),
    },
    units=[
        # The sister ship, not SUPPLY: Steel Highway can sink SUPPLY and
        # the campaign says so in as many words. A hull the campaign has
        # never sunk is the only one that can be the centrepiece here
        # without lying to the player who lost the other one.
        U("blue", "SEST_RAN_Fleet", "ran_aor_supply", "support",
          variant="Variant2", name="HMAS Stalwart"),
        U("blue", "SEST_RAN_Fleet", "ran_ssg_collins", "support",
          name="HMAS Collins (surfaced)"),
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant8"),
        U("blue", "re-power-resupply", "civ_ms_amra", "stores",
          name="MV Coral Provider"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "air",
          alt=2500),
        U("blue", "buildings-targets-missions", "FOB", "cape",
          name="Cape York forward strip", weapons="Hold"),
        # Joins at minute 5 too (13 Oct): the trawler 15 NM off Stalwart
        # holds the group on radar from the first second, and that picture
        # puts the SS-N-27s on it from 40 NM.
        U("red", "russian-submarines", "wp_ssn_akula", "red_sub",
          name="Contact VICTOR", depth="belowlayer",
          route=[(-13.75, 148.5, "belowlayer")], telegraph=5, enter=5),
        # An Okean-class intelligence trawler with a ZU-23 and a Bofors
        # (Moloti's Armed Merchantmen), holding its distance and its fire:
        # the eyes the scout and the Flankers are working from. It is armed,
        # so the Situation roster carries it; it is not the mission's fight.
        U("red", "armed-merchantmen", "civ_fv_okean_armed", "picket",
          name="Trawler ZVEZDA", weapons="Hold"),
        # "A scout is coming to look at it and a raid may follow it." The
        # scout looks from 33 NM west of the box, then leaves (the stage
        # intel speaks of where it WAS looking). Its own station, so it no
        # longer leads the Flankers' formation while orbiting. It comes back
        # at minute 5 (13 Oct, option b): its radar on Perth from 161 NM was
        # the Akula's track from the first second. It looks at about 25.
        U("red", "tu-214r-family", "msdvd_tu-214r", "red_scout",
          name="Coot-A 90", alt=34000, weapons="Hold",
          route=[(-13.5, 147.85, 34000), (-11.0, 148.0, 34000)], telegraph=3,
          enter=5),
        # One of the pair carries Kh-31A, so the "Flanker pair within range
        # of here" is a threat to the ships and not only to the helicopter.
        # The raid comes down the outside of the box and its Kh-31A window
        # opens at about 30 minutes - inside the service window, before the
        # ESSM envelope - then it goes home. A straight run would have shot
        # at 12 minutes, before the scout had looked at anything.
        U("red", "flanker-family", "wp_su-30m", "red_raid", name="Flanker 21",
          loadout="AntiShip", route=_SW09_RAID, telegraph=3),
        U("red", "flanker-family", "wp_su-30m", "red_raid", name="Flanker 22",
          route=_SW09_RAID, telegraph=3),
        U("red", "ka-27rld", "wp_ka-27rdl", "red_air", name="Helix RLD 55",
          alt=9000, weapons="Hold"),
        # Air-tasking placeholder: no name, no objective, no line in the
        # briefing. Its only job is to be a cockpit a purchased aircraft can
        # take, the way every slot-tagged section in the shipped campaign is.
        U("blue", "p-8-poseidon", "usn_p8", "mpa"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_scherger", "home",
          name="RAAF Base Scherger", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="core", num="10", key="Common Sea", place="Eastern Banda corridor",
    intro="A Japanese ASW detachment brings the one thing the Australian "
          "force has run out of: escorts that can hunt.",
    sender="Commodore Alex Mercer",
    intent=("Let the Japanese escorts hunt; that is what they are here for. "
            "The convoy is the cargo, the submarine is theirs, the frigate "
            "from the east is the F-2A pair's one sortie, and the fighters "
            "overhead are yours. Bring both Japanese ships home - the "
            "corridor still needs them after today."),
    date=(2028, 11, 15), time=(13, 40), sea=3, clouds="Scattered_1", wind="E",
    difficulty=3, minutes=75, centre=(-6.5, 133.0),
    blue_nation="Australia", red_nation="China",
    brief=(
        "EASTERN BANDA CORRIDOR. If STALWART's service window held on the "
        "sixteenth, your magazines were refilled; if not, you sail on what "
        "Southern Lifeline left you. The convoy has to cross a patrol box "
        "where a submarine and a surface threat overlap, and five weeks in, the "
        "Australian escort force cannot cover both.\\n\\n"
        "MOGAMI and MAYA sail under Tokyo's orders, not ours, with an SH-60K "
        "and an SH-60J that are the best ASW "
        "pair in this sea. A Japanese F-2A pair forward at Langgur, in the Kai "
        "Islands, has one sortie today and it is loaded for ships: use it on "
        "the frigate coming in from the east, not on the fighters.\\n\\n"
        "Two of the three priority merchants have to reach the handover, and "
        "CORAL PIONEER has to be one of them; lose her, or lose two, and the "
        "corridor is closed. The Type 039C is the real danger - she carries "
        "YJ-18 as well as torpedoes, and the four fighters coming down from "
        "the Biak enclave are her eyes as much as they are the reason you "
        "spend the day looking up instead of down. They are still on the "
        "enclave field: expect them off at about five minutes and over the "
        "convoy at about twenty. One of them is carrying something for a "
        "ship."),
    forces="JS Mogami and JS Maya with an SH-60K and an SH-60J, one F-2A pair "
           "from Langgur, your escort group and the convoy. Opposing: a Type "
           "039C, a Type 054A frigate from the east, a J-11BG, a J-11BS, a "
           "Su-27UBK and a J-10C off the Biak enclave field.",
    objectives=[
        ("Cargo", "Two of the three priority merchants, Coral Pioneer among "
                  "them, reach the handover point", "35,-35,Fail,Main"),
        ("Allies", "Keep the Japanese escorts in the fight", "20,-25,Complete"),
        # Scored on the text: classified, not sunk. It used to pay out at
        # mission end whether or not a helicopter ever left the deck.
        ("Submarine", "Locate and classify the submarine", "15,-10,Fail"),
    ],
    victory=dict(kind="arrive", station="convoy", at=(-8.5, 134.5), radius=30,
                 min_units=2, objective="Cargo",
                 also=[dict(units=["convoy#2"], min_units=1)]),
    fatal=[F("Cargo", ["convoy"], 2), F("Cargo", ["convoy#2"])],
    neutral_objective="Cargo",
    win="The cargo is at the handover. Whatever it cost the detachment to get "
        "it there, the corridor has two escort forces that can hunt, for the "
        "first time since October.",
    lose="The convoy is short and the allied detachment is going home for "
         "repairs. The corridor is back to one navy again.",
    stations={
        "jmsdf": S(-7.0, 133.0, "Japanese detachment", heading=160),
        "convoy": S(-6.6, 132.8, "Priority convoy", heading=160),
        "escort": S(-6.8, 133.2, "Escort", heading=160),
        # Ahead of the convoy on the handover bearing, first dip over the
        # datum.
        "helo": S(-6.9, 133.0, "ASW pair", heading=150, alt=3000),
        "mpa": S(-6.4, 132.6, "Maritime patrol", heading=160, alt=15000),
        # East of the convoy and a hundred miles from the fighters, pointed
        # at the surface group. They used to spawn 17 NM in front of four
        # Flankers, inside PL-15 range at second zero.
        "f2": S(-6.45, 133.25, "Kai detachment", heading=120, alt=24000),
        # Across the solved handover track, 38 NM from the convoy and inside
        # Yu-6 range of it before the cargo is halfway. She used to sit 144
        # NM away, pointed elsewhere, with no route, six miles from a
        # handover point the solver had long since moved.
        # Across the convoy's track, 32-35 NM ahead of the screen. It started
        # 15 NM from the Anzac with YJ-18 and torpedoes free.
        "red_sub": S(-7.35, 133.4, "Submarine datum", heading=320),
        # A hundred miles out, so the fighters arrive over a quarter of an
        # hour instead of at spawn - and off the field at minute 5 (13 Oct,
        # option b): from here the J-11BG's PL-15 (108 NM) had the F-2As at
        # 105 NM from the first second. Over the convoy at about twenty.
        "red_air": S(-4.7, 133.4, "Enclave fighters", heading=180, alt=32000),
        # The surface half of "where the submarine and surface threats
        # overlap": a hundred miles east of the handover and closing, inside
        # YJ-83 range of it about when the convoy arrives. The F-2As' ASM-3
        # reaches her from their station; so does Perth's NSM. One hull, not
        # a group: an escort mission fields six red combat units at most, and
        # the fighters and the boat are the other five. The Tor that used to
        # sit on the Kai group 66 NM from the handover went the same way.
        "red_sag": S(-7.7, 134.6, "Opposing frigate", heading=290),
        "home": S(-12.409, 130.8665, "RAAF Base Darwin"),
        # The detachment's own strip. The station was already labelled a
        # detachment, but nothing it flew from was ever placed, so the
        # F-2As were homed on Darwin 428 NM away - against 900 NM of
        # total range, which is 856 NM of transit with nothing left for
        # the orbit they are there to fly.
        "strip": S(-5.6614, 132.7314, "Forward strip, Kai group"),
    },
    units=[
        U("blue", "SEST_JMSDF_Mogami", "js_ffg_mogami", "jmsdf",
          name="JS Mogami"),
        U("blue", "euromod-jmsdf", "jmsdf_ddg_maya", "jmsdf", name="JS Maya"),
        U("blue", "euromod-jmsdf", "jmsdf_sh-60k", "helo"),
        # Euromod JMSDF renamed its Seahawks from jp_ to jmsdf_ (19 Sep
        # 2026). Mogami (SEST_JMSDF_Mogami) and Maya now list both ids.
        U("blue", "euromod-jmsdf", "jmsdf_sh-60j", "helo"),
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant8"),
        U("blue", "f-2a-viper-zero", "jp_f-2a_late", "f2", name="Viper 61",
          loadout="AntiShip"),
        U("blue", "f-2a-viper-zero", "jp_f-2a_late", "f2", name="Viper 62",
          loadout="AntiShip"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_antares", "convoy",
          name="MV Antares", weapons="Hold"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "convoy",
          name="MV Coral Pioneer"),
        U("blue", "re-power-resupply", "civ_ms_freighter_a", "convoy",
          name="MV Kai Trader"),
        U("red", "plan-submarines", "plan_ss_type_039c", "red_sub",
          name="Contact SIERRA", depth="belowlayer",
          route=[(-6.75, 132.95, "belowlayer")], telegraph=3),
        # The PLAAF Aircraft Pack's J-11BG since the standalone J-11 mod
        # left the Workshop (12 Nov 2026).
        U("red", "plaaf-aircraft-pack", "plaaf_j-11bg", "red_air", name="Flanker 31",
          route=[(-6.7, 132.9, 30000)], telegraph=3, enter=5),
        U("red", "j-11bs", "plaaf_j-11bs", "red_air", name="Flanker 32",
          route=[(-6.7, 132.9, 30000)], telegraph=3, enter=5),
        U("red", "su-27ubk", "plaaf_su-27ubk", "red_air", name="Flanker 33",
          route=[(-6.7, 132.9, 30000)], telegraph=3, enter=5),
        # YJ-91 under the J-10C: the one red aircraft that can reach a
        # merchant, so Maya's SM-2 has something to do.
        U("red", "j-10c", "plaaf_j10c", "red_air", name="Dragon 41",
          loadout="AntiShip", route=[(-6.7, 132.9, 30000)], telegraph=3,
          enter=5),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "red_sag",
          name="Type 054A frigate", route=[(-7.0, 133.2, 0)], telegraph=4),
        # Air-tasking placeholder: no name, no objective, no line in the
        # briefing. Its only job is to be a cockpit a purchased aircraft can
        # take, the way every slot-tagged section in the shipped campaign is.
        U("blue", "p-8-poseidon", "usn_p8", "mpa"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
        U("blue", "_vanilla", "airfield_small_1", "strip",
          name="Langgur forward strip", weapons="Hold", air_group=LANGGUR_AIR_GROUP),
    ],
))

MISSIONS.append(dict(
    group="core", num="11", key="Fujian's Shadow", place="Wider Banda approaches",
    intro="The Chinese carrier Fujian and her group have come to close the "
          "corridor before the ceasefire talks open. You do not have to sink "
          "them. You have to get the transports through alive.",
    sender="Commodore Alex Mercer",
    intent=("Keep the transports moving and Ford afloat, and let their "
            "commander spend fuel he cannot replace coming to you. He knows "
            "it: his own signal to fleet headquarters on the twenty-second "
            "says so."),
    date=(2028, 11, 19), time=(10, 15), sea=4, clouds="Broken_2", wind="NE",
    difficulty=4, minutes=90, centre=(-4.5, 130.0),
    blue_nation="USA", red_nation="China",
    brief=(
        (
            "WIDER BANDA APPROACHES. The ceasefire talks open on Friday and the opposing fleet "
            "has been told to make the corridor unusable before they do. FUJIAN is a hundred "
            "and thirty miles north-north-west with LIAONING astern of her, screened by a Luda,"
            " a Sovremenny and a Type 054A, and the strike she is building is aimed at the "
            "transports, at FORD and at you. Her deck is still spotting it: expect her "
            "fighters up within about five minutes and the strike within about ten."
            "\\n\\nFORD arrived on Tuesday on Washington's terms: "
            "one strike group, a fixed window in theatre, and a departure date that does not "
            "move. You have her air wing, two Burkes and the last of the Australian "
            "escorts.\\n\\nThe protected transports and FORD herself have to come out of this "
            "usable. If their carrier turns north having achieved nothing, that is the whole "
            "victory - you are not chasing it across the Celebes Sea to prove a "
            "point.\\n\\nINTELLIGENCE: Satellite imagery and intercepted naval traffic provided "
            "the carrier group's last reported area. Ford's aircraft and the task group's "
            "sensors must establish its current formation and movement. Gaps between "
            "collections allow ships to change course; correlate the overhead report with local"
            " detections before an attack."
        )),
    forces="USS Gerald R. Ford with F-35Cs, a Growler and a Hawkeye, two "
           "Arleigh Burkes, your own escort group, three protected transports. "
           "Opposing: Fujian with J-35 and J-15D, Liaoning, a J-20 and a "
           "KJ-600, an H-6K out of the enclave, three escorts and a submarine.",
    objectives=[
        ("Transports", "Two of the three transports, Coral Pioneer among "
                       "them, pass to the south-east",
         "40,-40,Fail,Main"),
        ("Ford", "USS Gerald R. Ford must survive", "30,-40,Complete"),
        ("Strike", "Shoot down the YJ-83-armed J-15D before it launches",
         "15,-10,Complete"),
    ],
    victory=dict(kind="arrive", station="transports", at=(-7.0, 130.0),
                 radius=35, min_units=2, objective="Transports",
                 also=[dict(units=["transports#2"], min_units=1)]),
    # Two transports lost ends it (the reviewed build waited out the clock);
    # Coral Pioneer lost ends it on her own.
    fatal=[F("Ford", ["carrier"]), F("Transports", ["transports"], 2),
           F("Transports", ["transports#2"])],
    neutral_objective="Transports",
    win=(
        "The required transports have cleared to the south-east and Ford remains afloat. The "
        "ceasefire talks can proceed with the corridor open. Report the condition of the "
        "surviving ships and any enemy units still in contact."
    ),
    lose="The corridor is closed and the talks open with that as the first "
         "fact on the table.",
    stations={
        "carrier": S(-4.5, 130.0, "Ford strike group", heading=140),
        "escort": S(-4.6, 130.2, "Escort screen", heading=140),
        "transports": S(-5.0, 128.2, "Protected transports", heading=120),
        "cvw": S(-4.2, 130.4, "Carrier air wing", heading=320, alt=28000),
        "red_cv": S(-2.5, 129.0, "Opposing carrier group", heading=140),
        "red_air": S(-2.7, 129.2, "Opposing air wing", heading=205, alt=30000),
        # The strike forms up beyond its carrier, 180 NM from Ford on the
        # carrier's bearing: the J-15D joins outside its own YJ-83 reach
        # (156 NM) of every player hull and has to fly in, so "shoot it down
        # before it launches" is a thing the player can do (13 Oct: at
        # 127 NM it could fire the moment it appeared).
        "red_strike": S(-1.815, 128.657, "Anti-ship shooter", heading=160, alt=30000),
        "red_aew": S(-2.7, 129.3, "KJ-600", heading=205, alt=30000),
        "red_j20": S(-2.75, 129.2, "J-20A", heading=205, alt=30000),
        "red_sub": S(-4.9, 129.2, "Submarine screen", heading=140),
        # The Kai strip Prasetyo lent for The Open Door, still ours ten days
        # later: the only field inside a purchased F-35A's radius of the
        # carrier's air wing, and where a land-based aircraft in a CAP or
        # Attack slot recovers.
        "strip": S(-5.6614, 132.7314, "Langgur forward strip"),
    },
    units=[
        U("blue", "ford-cvn", "usn_cvn_ford", "carrier",
          name="USS Gerald R. Ford"),
        # The anchor - the player's flagship - is the Australian ship; the
        # two Burkes are scripted and stay whatever the player brought.
        U("blue", "SEST_RAN_Fleet", "ran_ddg_hobart", "escort"),
        # Both Flight III, each on the variant that carries her own hull
        # number: Variant1 is DDG-125, Variant2 DDG-126. Lucas used to sail
        # as usn_ddg_burke_f2a_g4_2022, a Flight IIA group file painted
        # DDG-97. Modern US Navy no longer ships it - the Flight IIA went to
        # per-ship files on 16-17 Sep 2026 and the mirrored 20 Sep export has
        # no group files - and it resolved here only because the export
        # never deleted. The game has no such unit.
        U("blue", "modern-us-navy", "usn_ddg_burke_f3_125", "escort",
          variant="Variant1", name="USS Jack H. Lucas"),
        U("blue", "us-navy-2027", "usn_ddg_arleigh_flt3_2027", "escort",
          variant="Variant2", name="USS Louis H. Wilson Jr."),
        U("blue", "SEST_F-35C_JATM", "usn_f-35c", "cvw",
          loadout="AirToAirAMRAAM"),
        U("blue", "SEST_F-35C_JATM", "usn_f-35c", "cvw",
          loadout="AirToAirAMRAAM"),
        # Ford's own Growler, on its own conventional SEAD fit (AGM-88G and
        # AIM-120D) - named rather than left to whichever fit is first.
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_ea-18g_2020", "cvw",
          loadout="SEAD"),
        U("blue", "us-naval-aviation", "usn_e-2d", "cvw", name="Hawkeye 601",
          alt=27000, weapons="Hold"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_super_p", "transports",
          name="MV Milne Trader", weapons="Hold"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "transports",
          name="MV Coral Pioneer"),
        # NOT Lae Provider: the contingency after STEEL HIGHWAY opens with her
        # going down at 2140 with twenty-six aboard, and that beat is offered
        # unconditionally. A sunk ship cannot be carrying cargo nine missions
        # later, whether or not the player flew the search for her.
        U("blue", "re-power-resupply", "civ_ms_andizhan", "transports",
          name="MV Moresby Star"),
        U("blue", "_vanilla", "airfield_small_1", "strip",
          name="Langgur forward strip", weapons="Hold", air_group=LANGGUR_AIR_GROUP),
        # The PLAN Pack ships its own Fujian since 3 Oct, above the Fujian mod's
        # in the order, so the hull the game reads is the PLAN Pack's.
        U("red", "modern-plan-systems", "plan_cv_type_003", "red_cv", name="PLANS Fujian"),
        U("red", "liaoning-type-001", "plan_cv16_liaoning", "red_cv",
          name="PLANS Liaoning", variant="Variant3"),
        # No Type 055 or 052D: their files load YJ-17/YJ-20 hypersonics of
        # ~1000 NM that decided whether Ford lived from beyond any reach the
        # player has, and the bible keeps them out. These are the classes
        # Sentry 06 put a name to on 6 November, plus a Sovremenny.
        U("red", "chinese-navy-plan", "plan_ddg_luda_typ_051dt", "red_cv",
          name="Luda destroyer"),
        U("red", "chinese-navy-plan", "plan_em_sovremenny", "red_cv",
          name="Sovremenny destroyer"),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "red_cv",
          name="Type 054A escort"),
        # A carrier group without a submarine screen is a missile exchange.
        # This is the campaign's one fleet action; it should be the mission
        # where the player cannot watch every axis at once.
        U("red", "plan-submarines", "plan_ssn_type_093b", "red_sub",
          name="Contact ROMEO"),
        # Fujian's air wing is still on deck at the start (13 Oct, option b:
        # the in-game check found the fight under way in the first minute).
        # Stock's own pattern - Pacific Strike 02's H-6Ds and 01A's bombers
        # - holds a raid back and switches it on by the clock: the CAP joins
        # at minute 5, the KJ-600 at 8 and the strike at 10. Until the KJ-600
        # is up, nothing red has a track on the player's hulls from beyond
        # its own radar - the 093B's YJ-18s included.
        U("red", "modern-plan-systems", "plan_j-35", "red_air", name="Falcon 11",
          enter=5),
        # The one anti-ship shooter in the air wing: two YJ-83, pointed at
        # the transports. Strike is scored on this aircraft, not on the AEW.
        # Its own station: as the second member of red_air's formation its
        # route sat under an unrouted J-35 leader, a shape no stock file uses.
        # Strike is scored on red_strike, not red_air#2 - after the move that
        # index would have been the KJ-600.
        U("red", "type-003-004-maneuverwarfare", "plan_j-15d", "red_strike",
          name="Flying Shark 21", loadout="AntiShip",
          route=[(-5.0, 128.2, 20000)], telegraph=3, enter=10),
        # The enclave's land-based shooter (PLAAF Aircraft Pack, 3 Oct): an
        # H-6K Late with four YJ-12 on the same run at the transports, a
        # minute behind the J-15D. The Strike objective still names the
        # J-15D; the Badger is the second salvo the screen has to be ready for.
        U("red", "plaaf-aircraft-pack", "plaaf_h-6k_late", "red_strike",
          name="Badger 31", loadout="AntiShip",
          route=[(-5.0, 128.2, 20000)], telegraph=3, enter=10),
        # Their own stations, on the seats they held before the J-15D left
        # red_air: re-seated, the KJ-600 moved 3 NM and the J-20A 6.7 NM,
        # which tipped its nearest deck from Liaoning to Fujian.
        U("red", "type-003-004-maneuverwarfare", "pla_kj-600", "red_aew",
          name="KJ-600 Eye", alt=26000, weapons="Hold", enter=8),
        U("red", "j-20", "plaaf_j-20a", "red_j20", name="Dragon 51", enter=5),
    ],
))

MISSIONS.append(dict(
    group="core", num="12", key="The First Ship Through", place="Arafura Sea",
    intro="An imperfect ceasefire, Coral Pioneer with a cracked bearing, and "
          "two Chinese naval groups out there - one complying and one deciding.",
    sender="Commodore Alex Mercer",
    intent=("Coral Pioneer, nine knots, one shaft. Tell the two groups apart "
            "before you fire: the ceasefire is what six weeks were for, and "
            "one mistake today reopens all of it."),
    date=(2028, 11, 26), time=(6, 20), sea=2, clouds="Scattered_1", wind="NW",
    difficulty=3, minutes=65, centre=(-10.0, 131.0),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "ARAFURA SEA. The ceasefire came into effect at 0000 on 27 November, and the first "
            "convoy sails at first light today because insurers move faster than diplomats. "
            "CORAL PIONEER is at the head of it, with a bearing running hot and nine knots she "
            "can hold.\\n\\nThere are two Chinese naval groups in the box. One "
            "has acknowledged its withdrawal order and is heading north at steady speed. The "
            "other has not acknowledged anything since 0400 and, if FUJIAN is still afloat, has"
            " a maritime strike flight within range.\\n\\nTell them apart. Get the convoy home. "
            "Do not be the incident that restarts this - a withdrawing ship you sink today is "
            "the reason the ceasefire fails before this convoy reaches port."
        )),
    forces="Your escort group with HMAS Eyre attached, a Poseidon, and "
           "four merchant hulls. Two Chinese groups: one withdrawing, one "
           "not. A Wedgetail is up.",
    objectives=[
        ("Convoy", "Bring three of the four merchants, Coral Pioneer among "
                   "them, into Darwin's approaches",
         "40,-40,Fail,Main"),
        ("Ceasefire", "Do not sink a withdrawing ship", "20,-35,Complete"),
        ("Escorts", "Bring the escorts home", "10,-15,Complete"),
    ],
    victory=dict(kind="arrive", station="convoy", at=(-12.0, 130.5), radius=30,
                 min_units=3, objective="Convoy",
                 # Nine knots, one shaft: the box is solved at her speed.
                 transit=9,
                 also=[dict(units=["convoy#1"], min_units=1)]),
    fatal=[F("Convoy", ["convoy"], 2), F("Convoy", ["convoy#1"])],
    neutral_objective="Ceasefire",
    win=(
        "The required merchants, including Coral Pioneer, have reached the Darwin handover. The"
        " withdrawing formation remains protected. Account for the remaining convoy before "
        "reporting the passage complete. Santos, on channel 16: 'Nine knots was enough. Thank "
        "you, escort.'"
    ),
    lose="The first ship through did not get through, and the ceasefire is "
         "now a thing that was tried once.",
    stations={
        "escort": S(-10.48, 131.77, "Escort group", heading=200),
        "convoy": S(-10.4, 131.8, "First convoy", heading=200),
        "air": S(-10.8, 131.0, "Air support", heading=200, alt=20000),
        # Two fighter cockpits for whatever the finale's window sold, off
        # Darwin's own field.
        "cap": S(-11.2, 130.9, "Fighter cover", heading=20, alt=30000),
        "aew": S(-11.5, 130.8, "Wedgetail orbit", heading=90, alt=32000),
        # 30 NM off the convoy's bow and opening at 340: close enough that
        # the player has to tell it from the spoiler and hold fire on it,
        # which is the mission. It used to be 73 NM away.
        "withdraw": S(-10.02, 131.47, "Withdrawing group", heading=340),
        "spoiler": S(-9.1, 131.9, "Unacknowledged group", heading=180),
        # The boat ahead of the convoy's track, twenty miles down it, so the
        # Seahawk and the P-8 have a reason to exist; it used to sit 78 NM
        # away with no route.
        # 27 NM down the convoy's track; it started 15 NM from Eyre, inside its
        # own torpedo reach (first public report, Oct 2026).
        "spoiler_sub": S(-10.80, 131.45, "Unacknowledged submarine", heading=20),
        # 85 NM out: 20 NM of flying before its 59 NM round reaches the convoy.
        "spoiler_air": S(-9.0, 132.03, "Strike flight", heading=180, alt=24000),
        "darwin": S(-12.4, 130.9, "Darwin", heading=0),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant3",
          weapons="Tight"),
        U("blue", "SEST_RAN_Fleet", "ran_opv_arafura", "escort",
          variant="Variant2", name="HMAS Eyre", weapons="Tight"),
        # No flight of her own. She used to carry an S-70B-2 as "Eyre
        # Flight", and the RAN retired the S-70B-2 in 2017 - and an Arafura
        # has a flight deck and no hangar. The type flies in COLD SEA now
        # (Before the Lifeline, 1988), and the helicopter over this convoy is
        # the player's own MH-60R on the Ship's Flight row.
        U("blue", "p-8-poseidon", "usn_p8", "air", squadron="Squadron3", alt=18000, weapons="Tight"),
        U("blue", "euromod-ran", "E7A_Wedgetail", "aew", name="Wedgetail 03",
          weapons="Hold"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "darwin",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "convoy",
          name="MV Coral Pioneer"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_jeparit", "convoy",
          name="MV Wewak", weapons="Hold"),
        U("blue", "auxilliary-merchant-pack", "anl_ms_bulk", "convoy",
          name="MV Nhulunbuy", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_freighter_b", "convoy",
          name="MV Arnhem Trader"),
        # "Heading north at steady speed": a route, not a heading.
        U("neutral", "chinese-navy-plan", "plan_ddg_luda_typ_051d", "withdraw",
          name="Withdrawing escort", route=[(-9.55, 131.3, 0)], telegraph=3),
        U("neutral", "type-071-lpd", "plan_lpd_type_071", "withdraw",
          name="Withdrawing transport", route=[(-9.55, 131.3, 0)], telegraph=3),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "spoiler",
          name="Unacknowledged escort", route=[(-10.1, 131.6, 0)], telegraph=4),
        U("red", "chinese-navy-plan", "plan_ss_kilo", "spoiler_sub",
          name="Unacknowledged submarine", depth="belowlayer",
          route=[(-10.62, 131.55, "belowlayer")], telegraph=2),
        # Loaded for ships, as the brief says it is.
        # It orbited 73 NM out with a 59-NM YJ-91. Now it opens east first
        # (no shot for ~20 minutes), comes in over the convoy and goes home.
        U("red", "jh-7a", "plaaf_jh7a", "spoiler_air", name="Strike flight 71",
          loadout="AntiShip", telegraph=3,
          route=[(-9.0, 133.5, 24000), (-10.9, 131.5, 24000), (-9.2, 132.0, 24000)]),
        # Air-tasking placeholder: no name, no objective, no line in the
        # briefing. Its only job is to be a cockpit a purchased aircraft can
        # take, the way every slot-tagged section in the shipped campaign is.
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "air"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron3"),
    ],
))

# =============================================================================
# DISPATCHES - optional episodes. They sit outside the twelve-mission spine
# and give the rest of the collection a purposeful role instead of forcing a
# Spanish frigate or a 1988 bomber into an Australian 2028 convoy escort.
# =============================================================================

# =============================================================================
# THE OPTIONAL OPERATIONS AND THE SECOND CONTINGENCY
#
# Each one is a real trade-off with a consequence a later mission reads
# through a campaign variable (the guide's IsTrue form): skip it and the core
# campaign plays unchanged; fly it and something specific is better later.
# None of them grants a unit to the player's roster - allied aircraft and
# ships are theatre contributions that appear where the story puts them.
# =============================================================================

MISSIONS.append(dict(
    group="optional", num="O2", key="Southern Cross",
    place="Arafura Sea, north of Melville", expires_after="Rig Seventeen",
    intro="Optional. New Zealand has lent one Poseidon for one sortie. What "
          "she finds today is on your plot next week.",
    special=(
        "New Zealand has allocated Kiwi 01 for one sortie, with HMAS Pilbara supporting this "
        "detached operation. Your standing task group remains on its other duties. Identify the"
        " coaster and return the aircraft to the Darwin handover; the report can support the "
        "patrol of 30 October."
    ),
    sender="Commodore Alex Mercer; Squadron Leader Tane Rewi, No. 5 Squadron "
           "RNZAF, for the aircraft",
    intent=("Wellington has given us one Poseidon and one sortie, and Rewi "
            "flies it his way. Put a name on the coaster that has been "
            "shadowing the lane with her transponder off, keep the aircraft "
            "out of the Meridian escort boat's reach, and bring her home. "
            "The picture is "
            "the prize; the aircraft is not ours to spend."),
    date=(2028, 10, 24), time=(10, 30), sea=3, clouds="Scattered_1", wind="E",
    difficulty=2, minutes=70, centre=(-10.5, 131.2),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "ARAFURA SEA, mid-morning. A coaster with no transponder has been pacing the lane "
            "for three days, always outside the twelve-mile limit, always where the next convoy"
            " will be. Her name is what we want.\\n\\nKIWI 01 is a New Zealand Poseidon out of "
            "Darwin on a national allocation: one sortie, Squadron Leader Rewi's crew, and she "
            "goes home to Darwin when it is done - she is not yours to keep and not yours to "
            "lose. The patrol vessel PILBARA is on the lane with the ordinary traffic, and a "
            "Meridian escort boat has been working the same water since Sunday with a Forpost "
            "drone spotting for it, low over the lane.\\n\\nTAIPAN 21 and 22, RAAF F-35As out of "
            "Darwin, are airborne over the lane to cover Kiwi 01. The drone is unmanned and may "
            "be engaged: it is too small for most radars to hold at range, so take it with the "
            "fighters, or with Pilbara's guns when it comes within a few miles of her.\\n\\n"
            "Get Kiwi 01 close enough to put a name on the coaster, keep her out of the escort "
            "boat's reach, and bring her to the assigned recovery handover for Darwin. "
            "Everything else on the lane is somebody's living."
        )),
    forces="HMAS Pilbara. One RNZAF P-8A on a single national sortie; two RAAF F-35A "
           "covering her. Lane traffic: two merchants and a trawler. Opposing: one "
           "coaster with her transponder off, one Meridian escort boat, one spotter drone.",
    objectives=[
        ("Picture", "Identify the coaster, then recover Kiwi 01 to Darwin",
         "30,-25,Fail,Main"),
        ("Kiwi", "Do not lose Kiwi 01", "20,-30,Complete"),
        ("Drone", "Shoot down the spotter drone", "5,0,None"),
        ("Traffic", "Harm no lane traffic", "0,-25,Complete"),
    ],
    # Stage: the New Zealand aircraft classifies the coaster - which writes
    # O2KiwiPicture, read by The Quiet Passenger as a revealed contact. Win:
    # that same aircraft within ten miles of Darwin's field.
    victory=dict(kind="arrive", station="kiwi", at=(-12.409, 130.8665), radius=10,
                 after=dict(kind="classify", units="coaster", min_units=1,
                            sets="O2KiwiPicture",
                            intel=(
                                "CONTACT CORRELATION / KIWI 01: Coaster identified as MV "
                                "HARBOUR LIGHT. Rewi's crew has logged the collection fit and a"
                                " report of submarine activity in company. Pass the separate "
                                "surface and acoustic records to Darwin and Wellington, then "
                                "bring Kiwi 01 to the Darwin recovery handover."
                            )),
                 min_units=1, objective="Picture"),
    declares=["O2KiwiPicture"],
    fatal=[F("Kiwi", ["kiwi"])],
    neutral_objective="Traffic",
    win=(
        "Kiwi 01 has reached the recovery handover with the coaster classified. Rewi's crew can"
        " now file the report for Wellington and the coalition intelligence cell."
    ),
    lose="The Poseidon is down and the allocation with her. Wellington will "
         "want to know why its one aircraft was inside a gunboat's reach.",
    stations={
        "patrol": S(-10.6, 131.2, "HMAS Pilbara", heading=90),
        "kiwi": S(-10.95, 131.0, "Kiwi 01", heading=20, alt=12000),
        "coaster": S(-10.2, 131.5, "Coaster, transponder off", heading=110),
        "lane": S(-10.45, 131.35, "Lane traffic", heading=90),
        # The first public report (Oct 2026): unwinnable. The boat started
        # 43 NM from Pilbara with Nasir (49 NM) free and the drone 8 NM over
        # her, so the opening was a salvo at a patrol ship whose only air
        # defence is a 4 NM Mistral - and Pilbara is the player's only hull,
        # so losing her ended the mission. Now the boat and its drone keep
        # company with the coaster, 34-38 NM from Pilbara, and the boat is
        # weapons tight: this is the week before Weapons Free, and it
        # shadows the lane, it does not open the war on it.
        "raider": S(-10.12, 131.6, "Meridian escort boat", heading=110),
        # Play test of 18 Oct 2026: no gun could take the drone. Its RCS and
        # IR signature are 0.01 (the smallest stock aircraft, the QH-50, is
        # 5), and it sat at 10,000 ft beside the boat 35 NM from Pilbara, so
        # nothing ever held a firing track. It flies low now, on a loop that
        # brings it back across the lane, and two F-35As are up to take it.
        "spotter": S(-10.15, 131.55, "Spotter drone", heading=200, alt=3000),
        "cover": S(-10.75, 131.10, "F-35A cover", heading=20, alt=20000),
        "home": S(-12.409, 130.8665, "RAAF Base Darwin"),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_opv_arafura", "patrol",
          variant="Variant3", name="HMAS Pilbara", weapons="Tight"),
        # No. 5 Squadron's own aircraft: Euromod RAN's RNZAF P-8A (its one
        # squadron is New Zealand's), on a P-8 model. Red Storm Arsenal's
        # usn_p_8a, flown here until 25 Oct 2026, draws the P-3C's model,
        # and the owner's playtest found it very poor. No JoinTaskForce -
        # the guide says that is a grant, and this is a loan.
        U("blue", "euromod-ran", "rnzaf_p8", "kiwi", squadron="Squadron1",
          name="Kiwi 01", alt=12000, weapons="Tight", loadout="ASW"),
        U("red", "_vanilla", "civ_ms_encounter", "coaster", name="MV Harbour Light",
          weapons="Hold", route=[(-10.35, 131.95, 0)], telegraph=2),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raider",
          name="Meridian Escort 3", weapons="Tight",
          route=[(-10.3, 131.98, 0)], telegraph=2),
        U("red", "small-medium-uav-series", "usn_ForpostR705", "spotter",
          name="Spotter drone", alt=3000,
          route=[(-10.15, 131.55, 3000), (-10.45, 131.30, 3000)], loop=True),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cover", squadron="Squadron3",
          name="Taipan 21", loadout="AirToAir", alt=20000),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cover", squadron="Squadron3",
          name="Taipan 22", loadout="AirToAir", alt=20000),
        U("neutral", "_vanilla", "civ_ms_roro_b", "lane", name="MV Wessel Trader",
          route=[(-10.4, 131.9, 0)], telegraph=3),
        U("neutral", "re-power-resupply", "civ_ms_freighter_d", "lane",
          name="MV Croker Provider", route=[(-10.5, 131.95, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "lane",
          name="Arafura trawler", route=[(-10.55, 131.6, 0)], telegraph=2),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="optional", num="O3", key="Borrowed Shield",
    place="Timor Sea, western approach", expires_after="Blind Horizon",
    intro="Optional. The Korean destroyer Sejong the Great and the frigate "
          "Daegu are coming in for one fortnight under their own rules. Get "
          "both to the join point and Sejong the Great is in your screen at "
          "Blind Horizon.",
    special="Optional operation. A Korean detachment for one fortnight: bring "
            "both warships to the join point and SEJONG THE GREAT screens "
            "Blind Horizon; lose either, or leave them short, and she does "
            "not. Your detachment sails to meet them.",
    sender="Commodore Alex Mercer; Captain Han Ji-woo, ROKS Sejong the Great, "
           "for the detachment",
    intent=("Seoul has sent the best air-defence ship in this ocean and a "
            "frigate to keep her company, for fourteen days, under rules I "
            "did not write: they screen what we are already screening and "
            "they do not fire first. Meet "
            "them at the join point with whatever you can spare, and do not "
            "let a Kilo or a strike pair end the fortnight on its first "
            "day."),
    date=(2028, 11, 4), time=(9, 20), sea=3, clouds="Broken_2", wind="W",
    difficulty=3, minutes=70, centre=(-11.3, 126.2),
    blue_nation="Australia", red_nation="China",
    brief=(
        "TIMOR SEA, western approach. SEJONG THE GREAT and DAEGU are coming "
        "in from the Lombok side with the stores ship BUSAN PIONEER, on the "
        "Korean government's own arrangement: one fortnight, one destroyer, "
        "one frigate, and Captain Han fires when fired upon or when you "
        "are.\\n\\n"
        "A Kilo has been reported on the approach they are using, and the "
        "enclave has a strike pair on alert that came south twice this week "
        "to look at the same water. Your detachment meets them at the join "
        "point; until then the shield has to bring itself in.\\n\\n"
        "Both warships reach the join point or there is no fortnight. The "
        "stores ship is worth fifteen minutes of anybody's time, but she is "
        "not the reason Seoul sent a destroyer."),
    forces="Your detachment. Joining: ROKS Sejong the Great with her Lynx, "
           "ROKS Daegu, and the stores ship Busan Pioneer. Two neutral "
           "merchants on the approach. Opposing: one Kilo on the approach, "
           "one JH-7A pair on alert.",
    objectives=[
        ("Shield", "Bring SEJONG THE GREAT and DAEGU to the join point",
         "35,-35,Fail,Main"),
        ("Stores", "Do not lose Busan Pioneer", "15,-15,Complete"),
        ("Traffic", "Harm no neutral shipping", "0,-25,Complete"),
    ],
    # Both warships arrive, alive: the win writes O3ShieldJoined and Blind
    # Horizon spawns Sejong the Great in the screen on it. A destroyed
    # escort cannot be awarded later - losing either ends this mission.
    victory=dict(kind="arrive", station="rok", units=["rok#1", "rok#2"],
                 min_units=2, objective="Shield", transit=16,
                 sets="O3ShieldJoined"),
    declares=["O3ShieldJoined"],
    fatal=[F("Shield", ["rok#1"]), F("Shield", ["rok#2"])],
    neutral_objective="Traffic",
    win="The shield is in. Sejong the Great and Daegu are in company with "
        "your detachment, Busan Pioneer or not, and Captain Han has a signal "
        "to send that says the fortnight has started.",
    lose="The Korean detachment is broken before it joined. Seoul's "
         "fortnight ends "
         "before it began, and the corridor is back to one navy's magazines.",
    stations={
        "rok": S(-11.2, 125.8, "Korean detachment", heading=90),
        "lynx": S(-11.15, 125.92, "Sejong Flight", heading=90, alt=2000),
        # The player's detachment forms here, 45 NM east, and sails west to
        # meet them.
        "escort": S(-11.6, 126.6, "Detachment", heading=270),
        "lane": S(-11.35, 126.2, "Approach traffic", heading=90),
        # South of the Korean approach, 27-28 NM from both groups and
        # working north onto the Korean track. It started 16 NM from the
        # Anzac, inside its own torpedo reach (first public report, Oct 2026).
        "red_sub": S(-11.55, 126.13, "Kilo datum", heading=330),
        "red_air": S(-9.6, 126.8, "Strike pair", heading=200, alt=30000),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant3",
          weapons="Tight"),
        U("blue", "euromod-south-korea", "ko_ddg-991", "rok", variant="Variant1",
          name="ROKS Sejong the Great"),
        U("blue", "euromod-south-korea", "ko_ffg-818", "rok", variant="Variant1",
          name="ROKS Daegu"),
        U("blue", "SEST_Replenishment", "civ_ms_sealift_pacific", "rok",
          name="MV Busan Pioneer"),
        U("blue", "euromod-south-korea", "rok_mk99_a", "lynx", name="Sejong Flight",
          alt=2000),
        U("neutral", "_vanilla", "civ_ms_ritina", "lane", name="MT Lombok Spirit",
          route=[(-11.3, 127.0, 0)], telegraph=3),
        U("neutral", "re-power-resupply", "civ_ms_andizhan", "lane",
          name="MV Sumba Trader", route=[(-11.4, 127.0, 0)], telegraph=3),
        U("red", "chinese-navy-plan", "plan_ss_kilo", "red_sub", name="Contact KILO",
          depth="belowlayer", route=[(-11.25, 126.0, "belowlayer")], telegraph=2),
        U("red", "jh-7a", "plaaf_jh7a", "red_air", name="Strike 21",
          loadout="AntiShip", route=[(-11.2, 125.8, 20000)], telegraph=3),
        U("red", "jh-7a", "plaaf_jh7a", "red_air", name="Strike 22",
          loadout="AntiShip", route=[(-11.2, 125.8, 20000)], telegraph=3),
    ],
))

MISSIONS.append(dict(
    group="optional", num="O4", key="Weather Alternate",
    place="Kai Islands", expires_after="The Open Door",
    intro="Optional. A strip is only an alternate if there is fuel on it. "
          "Take the bladders the last fifteen miles to Langgur.",
    special="Optional operation. Put the fuel on Langgur and The Open Door "
            "gets a second tanker on station south of the enclave. Texaco 52 "
            "is available either way. The strip is Prasetyo's "
            "either way.",
    sender="Commodore Alex Mercer; Captain Ratna Prasetyo, Indonesian Navy "
           "(TNI-AL), for the strip",
    intent=("Langgur is where The Open Door's F-35 pair will recover, and a "
            "strip is only an alternate if there is fuel on it. Get both "
            "coasters into the offshore transfer anchorage west of Kai Kecil. "
            "The fuel goes ashore by local craft; do not enter the island passages. "
            "Langgur town is beyond the anchorage: nothing in it is "
            "yours to break."),
    date=(2028, 11, 10), time=(14, 0), sea=2, clouds="Scattered_1", wind="E",
    difficulty=3, minutes=70, centre=(-5.8, 132.7), geography="coast",
    route_clearance_nm=4.0,
    blue_nation="Australia", red_nation="China",
    brief=(
        "KAI ISLANDS, afternoon. Captain Prasetyo has lent us the strip at "
        "Langgur for the enclave relief window and not an hour longer. "
        "LANGGUR PROVIDER and KEI STAR carry the fuel bladders and the "
        "ground party; you take them the last "
        "fifteen miles up the open-water western approach to the offshore transfer "
        "anchorage. Local craft take the bladders ashore to Langgur; neither coaster "
        "is to enter the passages between the Kai islands.\\n\\n"
        "The enclave knows what Langgur is for. A Meridian escort pair has "
        "been working the Kai passages since Tuesday, and the last transit "
        "reported a drone launcher site on Kai Besar, across the strait "
        "east of "
        "the anchorage. "
        "Langgur town is beyond the anchorage and every building in it is "
        "somebody's.\\n\\n"
        "Get both coasters in. Put the launcher out of the argument if you "
        "can do it without touching the town."),
    forces="Your detachment, two fuel coasters. Langgur town at the head of "
           "the anchorage, the strip beyond it. Opposing: a Meridian escort "
           "pair, a drone launcher site on Kai Besar.",
    objectives=[
        ("Fuel", "Get both coasters into the western transfer anchorage", "35,-35,Fail,Main"),
        ("Site", "Neutralise the Kai Besar launcher site", "15,-10,Complete"),
        ("Town", "Leave Langgur alone", "0,-30,Complete"),
    ],
    victory=dict(kind="arrive", station="fuel", min_units=2, objective="Fuel",
                 at=(-5.72, 132.50), radius=2, transit=12, sets="O4LanggurStocked"),
    declares=["O4LanggurStocked"],
    fatal=[F("Fuel", ["fuel"], 1)],
    neutral_objective="Town",
    win="Both coasters are in the anchorage and the ground party is pumping "
        "before the light goes. The Open Door has a second tanker on the track.",
    lose="The bladders are on the bottom short of Langgur. The Open Door "
         "has Texaco 52 but no second tanker to extend the support window.",
    stations={
        # The eastern passage still beached coasters in game. This broad
        # western approach stays at least 8.9 NM off the source coastline
        # throughout the coasters' 14.5 NM route.
        "escort": S(-5.99, 132.48, "Detachment", heading=0),
        "fuel": dict(S(-5.96, 132.48, "Fuel coasters", heading=0), coastal=True,
                     formation_spacing=0.3),
        "raiders": dict(S(-5.40, 132.52, "Meridian pair", heading=185),
                        formation_spacing=0.3),
        "site": S(-5.3643, 133.116, "Kai Besar launcher site", heading=240),
        # Langgur town on Kai Kecil; the strip the fuel is for is the same
        # place in the story - it needs no unit here, nothing in this mission
        # flies from it. Until 10 Oct 2026 this and the strip stood on a
        # "proven" point 22 NM north of Langgur, in the sea, and the launcher
        # site 22 NM east of Kai Besar (133.516 for 133.116).
        "town": S(-5.640, 132.770, "Langgur", heading=0),
        "fishing": S(-5.88, 132.30, "Kai fishing", heading=15),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant3",
          weapons="Tight"),
        U("blue", "re-power-resupply", "civ_ms_freighter_d", "fuel",
          name="MV Langgur Provider", telegraph=3,
          route=[(-5.82, 132.48, 0),
                 (-5.72, 132.50, 0, [("SetTelegraph", 0)])]),
        U("blue", "_vanilla", "civ_ms_encounter", "fuel", name="MV Kei Star",
          telegraph=3,
          route=[(-5.82, 132.48, 0),
                 (-5.72, 132.50, 0, [("SetTelegraph", 0)])]),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raiders",
          name="Meridian Escort 5", telegraph=4,
          route=[(-5.65, 132.48, 0), (-5.85, 132.48, 0)]),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raiders",
          name="Meridian Escort 6", telegraph=4,
          route=[(-5.65, 132.48, 0), (-5.85, 132.48, 0)]),
        U("red", "shahed-136-zero-two", "shahed_tel_black", "site",
          name="Kai Besar launcher site"),
        U("neutral", "buildings-targets-missions", "4tentgroup", "town",
          name="Langgur town"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "fishing",
          name="Kai fishing boat", route=[(-5.70, 132.35, 0)], telegraph=2),
    ],
))

MISSIONS.append(dict(
    group="contingency", num="C2", key="Broken Wake",
    place="Banda Sea, southern approaches", expires_after="The First Ship Through",
    intro="Contingency. The frigate HMAS Stuart has one shaft, thirty-one "
          "wounded and a ceasefire two days off. Bring her to the line where "
          "Darwin's tug meets her.",
    special=(
        "Detached recovery task. Stuart is proceeding at the Chief Engineer's requested six "
        "knots after a reported shaft casualty. Escort her to the handover without pressing the"
        " damaged machinery."
    ),
    sender="Commodore Alex Mercer",
    intent=("One shaft, six knots, thirty-one wounded. Bring STUART to the "
            "line before somebody with a "
            "torpedo finds her, and do not drive her faster than the Chief "
            "says she will go."),
    date=(2028, 11, 25), time=(5, 40), sea=3, clouds="Broken_2", wind="NW",
    difficulty=3, minutes=75, centre=(-6.0, 130.2),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "BANDA SEA, before dawn. HMAS STUART, an Anzac-class frigate, took a hit forward on"
            " the twenty-third screening Ford's oiler group north of here, outside your part of"
            " the fleet action. She has one shaft, six knots, and thirty-one wounded who need a"
            " hospital that is a day and a half away at the speed she can make.\\n\\nFord's group"
            " went north-west without her. A Kilo has been working the southern approaches "
            "since the fleet action, and the enclave still has a strike pair that comes south "
            "to look; it is not up yet, so expect it from the north about five minutes in. "
            "The ceasefire is two days off and nobody has told either of "
            "them.\\n\\nBring her south-south-east to the line where the tug from Darwin meets "
            "her. The Chief Engineer requests six knots to protect the damaged shaft. Match the"
            " escort plan to that speed and keep the route ahead clear."
        )),
    forces="Your detachment. HMAS Stuart, one shaft. Two neutral merchants on "
           "the same approach. Opposing: one Kilo, one J-15D pair.",
    objectives=[
        ("Stuart", "Bring STUART to the line", "30,-30,Fail,Main"),
        ("Traffic", "Harm no neutral shipping", "0,-25,Complete"),
    ],
    victory=dict(kind="arrive", station="straggler", min_units=1,
                 objective="Stuart", transit=6),
    fatal=[F("Stuart", ["straggler"])],
    neutral_objective="Traffic",
    win="Stuart is at the line with her people aboard and a tug coming up "
        "from Darwin. Thirty-one wounded get their hospital, and the ship "
        "gets a dockyard instead of a reef.",
    lose="Stuart is gone with her wounded aboard, two days short of a "
         "ceasefire. The recovery that should have been routine is a court "
         "of inquiry.",
    stations={
        "straggler": S(-5.9, 130.1, "HMAS Stuart", heading=160),
        "escort": S(-5.95, 130.2, "Detachment", heading=160),
        "lane": S(-5.7, 130.0, "Approach traffic", heading=160),
        # Ahead of Stuart's track, 33-34 NM out; it started 19 NM from the
        # escort, inside its own torpedo reach (first public report).
        "red_sub": S(-6.45, 129.95, "Kilo datum", heading=40),
        # 124 NM out, held back to minute 5 (13 Oct, option b). Its YJ-83
        # reaches 156 NM, so a pair here from the first second was already
        # inside its own launch range. Joining at minute 5 it is a raid the
        # player has had five quiet minutes to prepare for (the raid rule:
        # 20 NM of flying before 100), though it still joins inside its reach.
        "red_air": S(-3.85, 129.78, "Strike pair", heading=160, alt=30000),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant3",
          weapons="Tight"),
        # Variant4 is Stuart - a hull the roster does not sell and no other
        # mission places, so she exists whatever happened at Fujian's
        # Shadow. Telegraph 1 on her route is the six knots; the rest is the
        # Chief's word.
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "straggler", variant="Variant4",
          name="HMAS Stuart", weapons="Tight",
          route=[(-6.4, 130.3, 0)], telegraph=1),
        U("neutral", "_vanilla", "civ_ms_ritina", "lane", name="MT Banda Spirit",
          route=[(-6.6, 130.2, 0)], telegraph=3),
        U("neutral", "merchants-expanded", "civ_ms_mairangi_bay", "lane",
          name="MV Tanimbar Trader", route=[(-6.65, 130.25, 0)], telegraph=3),
        U("red", "chinese-navy-plan", "plan_ss_kilo", "red_sub", name="Contact TANGO",
          depth="belowlayer", route=[(-6.2, 130.15, "belowlayer")], telegraph=2),
        U("red", "type-003-004-maneuverwarfare", "plan_j-15d", "red_air",
          name="Flying Shark 31", loadout="AntiShip",
          route=[(-5.9, 130.1, 20000)], telegraph=3, enter=5),
        U("red", "type-003-004-maneuverwarfare", "plan_j-15d", "red_air",
          name="Flying Shark 32", loadout="AntiShip",
          route=[(-5.9, 130.1, 20000)], telegraph=3, enter=5),
    ],
))


MISSIONS.append(dict(
    group="dispatch", num="D1", key="Western Passage",
    place="Timor Sea, western approach",
    intro="Allied Dispatch. A European escort rotation brings the replenishment "
          "group in from the west.",
    sender="Captain (N) Elin Vasse, European escort rotation",
    intent=("The two tankers are the group. Everything east of here plans "
            "around what is in their tanks. The Russian shadowers to the north "
            "are hunting for the tankers; do not let them get close enough to "
            "find them."),
    date=(2028, 11, 6), time=(8, 30), sea=4, clouds="Broken_2", wind="SW",
    difficulty=3, minutes=85, centre=(-12.5, 125.5),
    blue_nation="Europe", red_nation="Russia",
    brief=(
        (
            "WESTERN APPROACH. The coalition's escort corridor runs on fuel that arrives from "
            "outside it, and the replenishment group coming up from the Indian Ocean is the "
            "reason anything in the Banda still has range.\\n\\nThe escort is a European "
            "rotation: a Type 45 with its Merlin, a German F124, a Dutch Karel Doorman, a "
            "Danish Iver Huitfeldt, an Italian FREMM and an older Type 23 that was already in "
            "the region when the crisis began. Two RAF Typhoons out of Curtin hold the air, "
            "with a Swedish AEW aircraft lent for the transit.\\n\\nThe Russian expeditionary "
            "detachment supporting the Biak enclave has put a MiG-35 pair and a Su-24MP up "
            "along the northern edge. They are here to find the tankers, and one of the MiGs "
            "carries an anti-ship missile. Take them down before they do.\\n\\nAIR PICTURE / "
            "ARGUS 70: The Swedish GlobalEye reports a MiG-35 pair and a Su-24MP along the "
            "northern edge of the corridor. The force assesses one MiG as an anti-ship threat. "
            "Use the AEW picture to cue the Typhoons and ship sensors; keep both tankers "
            "covered while confirming the approaching tracks."
        )),
    forces="Two tankers, RFA Tidesurge and a merchant. Type 45, F124, Karel "
           "Doorman, Iver Huitfeldt, FREMM, Type 23, "
           "Merlin, Wildcat, a Sea Lynx and an NH90 across the group. "
           "Two Typhoons and a Saab AEW&C overhead. Opposing: MiG-35 pair and "
           "a Su-24MP.",
    objectives=[
        ("Oiler", "The replenishment group reaches the eastern box",
         "35,-35,Fail,Main"),
        ("Escorts", "Keep the escort rotation intact", "20,-25,Complete"),
        ("Shadow", "Splash the shadowers before they find the tankers", "15,-10,Complete"),
    ],
    victory=dict(kind="arrive", station="group", at=(-11.6, 129.4), radius=35,
                 transit=14,
                 min_units=2, objective="Oiler"),
    fatal=[F("Oiler", ["group"])],
    neutral_objective="Oiler",
    win="Both tankers are in the eastern box. The corridor has fuel for "
        "another fortnight, whatever the rotation paid to bring it.",
    lose="A tanker is gone. Everything east of here now plans around a tank "
         "that does not refill.",
    stations={
        "group": S(-12.0, 124.6, "Replenishment group", heading=80),
        "escort": S(-12.2, 124.9, "Escort rotation", heading=80),
        "helo": S(-12.1, 125.1, "Escort flights", heading=80, alt=3000),
        "cap": S(-12.6, 125.4, "Typhoon pair", heading=20, alt=33000),
        "aew": S(-13.0, 125.2, "AEW orbit", heading=90, alt=30000),
        # Still the northern edge, now 111 NM north of the escort flights:
        # from 95 NM the MiG-35s were nine miles of flying short of their
        # 86 NM air-to-air reach of the Merlin and the Wildcat at the first
        # second (13 Oct opening check). Same bearing, still in the
        # GlobalEye's picture from the start; about two minutes more to fly.
        "red_air": S(-10.25, 125.12, "Shadowers", heading=200, alt=28000),
        "home": S(-17.5813, 123.8283, "RAAF Base Curtin"),
    },
    units=[
        U("blue", "euromod-british", "rn_ddg_type45", "escort",
          name="HMS Duncan"),
        U("blue", "euromod-german", "ger_ffg_f124", "escort",
          name="FGS Sachsen"),
        U("blue", "euromod-dutch", "rnn_ffg_karel_mlu", "escort",
          name="HNLMS Van Speijk"),
        U("blue", "euromod-nordic", "hdms_iver_huitfeldt", "escort",
          name="HDMS Iver Huitfeldt"),
        U("blue", "euromod-italian-modern", "ita_ffg_fremm_asw", "escort",
          name="ITS Carabiniere"),
        # Her deck's own group is a Wildcat and a Sea King; the Sea King left
        # service in 2018 and Richmond Flight below is her one helicopter, so
        # the deck carries nothing else (20 Oct 2026).
        U("blue", "euromod-british", "rn_ff_type23", "escort",
          name="HMS Richmond", air_group=[]),
        U("blue", "euromod-british", "rn_merlin_hm2", "helo", name="Duncan Flight"),
        U("blue", "SEST_World_Campaign", "rn_wildcat", "helo",
          name="Richmond Flight"),
        # Each flight on a deck whose AircraftSupported names it: Merlin on
        # the Type 45, Wildcat on the Type 23, the Mk88 on Sachsen, the NH90
        # on Van Speijk. The FREMM lists none of them and homed all four.
        # ASW named since 31 Dec 2026: after Euromod-Sea Lynx's rework the Mk88
        # stands on the British HMA.8, whose first fit is Empty.
        U("blue", "euromod-german", "ger_sea_lynx_mk88", "helo",
          name="Sachsen Flight", loadout="ASW"),
        U("blue", "french-helicopter-package", "nl_nh90", "helo",
          name="Van Speijk Flight"),
        U("blue", "eurofighter-typhoon", "raf_ef2000_fgr4_late", "cap",
          name="Typhoon 11"),
        U("blue", "eurofighter-typhoon", "raf_ef2000_fgr4_late", "cap",
          name="Typhoon 12"),
        # Squadron2, the Swedish GlobalEye: the default Squadron1 is the UAE's,
        # and the game has no UAE nation key, so it flew with no flag.
        U("blue", "saab-aewc-pack", "dts_saab_ge", "aew", name="Argus 70",
          squadron="Squadron2", weapons="Hold"),
        U("blue", "SEST_Replenishment", "civ_ms_sealift_pacific", "group",
          name="MT Western Provider"),
        # The rotation's own fleet tanker: a Tide-class (SEST Replenishment,
        # Variant3: A138 Tidesurge), where a vanilla merchant tanker used to
        # sail as the second hull. Same slot in the group, same objective.
        U("blue", "SEST_Replenishment", "rn_aor_tide", "group", variant="Variant3",
          name="RFA Tidesurge"),
        # Routed onto the group: the shadowers used to sit 90 NM off with
        # no waypoints. One of the pair carries Kh-31A, so finding the oiler
        # has a consequence the Typhoons can prevent.
        U("red", "mig-35", "wp_mig-35", "red_air", name="Fulcrum-F 21",
          route=[(-11.6, 125.0, 28000), (-12.0, 124.6, 28000)], telegraph=3),
        U("red", "mig-35", "wp_mig-35", "red_air", name="Fulcrum-F 22",
          loadout="AntiShip",
          route=[(-11.6, 125.0, 28000), (-12.0, 124.6, 28000)], telegraph=3),
        U("red", "the-redfor-mod", "wp_su-24mp", "red_air",
          name="Fencer recon", weapons="Hold",
          route=[(-11.5, 125.1, 28000), (-12.0, 124.7, 28000)], telegraph=3),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_curtin", "home",
          name="RAAF Base Curtin", nation="australia", weapons="Hold"),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D2", key="Flight Deck Day", place="Coral Sea",
    intro="Allied Dispatch. Three US carriers keep their decks cycling in "
          "the Coral Sea while the coalition maritime commander flies out to "
          "visit.",
    sender="Rear Admiral C. Halvorsen, Carrier Strike Group, Coral Sea",
    intent=("Keep the deck cycling and get the visitor aboard. Nobody shoots "
            "at anybody today if the day goes well - and the day goes well if "
            "the drifting merchant the Reaper is watching stays a drifting "
            "merchant."),
    date=(2028, 11, 13), time=(15, 0), sea=3, clouds="Scattered_1", wind="SE",
    difficulty=1, minutes=55, centre=(-15.5, 149.5),
    blue_nation="USA", red_nation="Russia",
    brief=(
        (
            "CORAL SEA. Three carriers are working the same box: one recovering a long-range "
            "package, one running deck drills with a new air department and one cycling alert "
            "aircraft. A Seawolf is riding shotgun below and an E-3G is holding the wider "
            "picture while the RAAF Wedgetail is tasked elsewhere.\\n\\nThe tanker is the "
            "schedule. Everything airborne today is planned around one KC-46, and the Reaper "
            "north of the box is watching a merchant that has been drifting off its filed route"
            " for two days.\\n\\nThere is a distinguished-visitor lift inbound - a VH-3D bringing"
            " the coalition maritime commander across for the afternoon. That airframe gets "
            "deck priority over everything else that is not on fire.\\n\\nSURVEILLANCE / REAPER "
            "12: MV SOLOMON TRADER is the merchant reported off its filed route north of the "
            "carrier box. The shore cell is comparing its last AIS report with imagery; the "
            "Reaper provides the local observation. Record changes in course or behaviour "
            "before drawing conclusions about intent."
        )),
    forces="USS Nimitz, Carl Vinson and Theodore Roosevelt, one Seawolf, "
           "an E-3G, a KC-46A, an MQ-9A north of the box and a VH-3D on "
           "the visit.",
    objectives=[
        ("Visit", "Get the VH-3D into the carrier box", "25,-20,Fail,Main"),
        ("Cycle", "Keep the carriers operating", "20,-25,Complete"),
        ("Tanker", "Do not lose the tanker", "10,-10,Complete"),
        ("Neutrals", "Harm no neutral shipping", "0,-25,Complete"),
    ],
    # The carrier box is the carriers: five miles around the deck the
    # visitor lands on, not a solved circle 104 NM from it.
    victory=dict(kind="arrive", station="visit", at=(-16.4, 150.0), radius=5,
                 min_units=1, objective="Visit"),
    fatal=[F("Cycle", ["carriers"])],
    neutral_objective="Neutrals",
    win="The visitor is aboard and the deck cycle never broke. A quiet day, "
        "which is the point of the exercise.",
    lose="The cycle broke. Somebody will write a report about the afternoon "
         "the carriers stopped flying.",
    stations={
        "carriers": S(-16.4, 150.0, "Carrier box", heading=140),
        "screen": S(-16.5, 149.8, "Screen", heading=140),
        "visit": S(-15.2, 149.4, "VIP lift", heading=180, alt=2000),
        "air": S(-15.0, 149.4, "Support aircraft", heading=90, alt=28000),
        # Texaco 60's own track. It shared the Sentry's formation with no
        # waypoints, the arrangement that sent Steel Highway's tanker off on
        # its spawn heading in the 25 Oct playtest.
        "tanker": S(-15.3, 149.1, "Tanker track", heading=270, alt=26000),
        "sub": S(-16.6, 150.2, "Seawolf station", heading=140),
        "track": S(-13.5, 148.6, "Southern track", heading=200, alt=22000),
        # The Sentry and the Pegasus are land-based; a carrier with no
        # AircraftSupported list took them only because nothing else could.
        "home": S(-12.6188, 142.094, "RAAF Base Scherger"),
    },
    units=[
        U("blue", "flight-deck-ops", "usn_cvn_nimitz", "carriers",
          name="USS Nimitz"),
        U("blue", "ado-nimitz-2000s", "usn_cvn_nimitz_2000s_adou", "carriers",
          name="USS Carl Vinson"),
        U("blue", "murder-hornet", "usn_cvn_nimitz_2000s", "carriers",
          name="USS Theodore Roosevelt"),
        # Modern US Navy added its own Seawolf in December 2026 and outranks
        # ManeuverWarfare's in the load order, so the game reads that one.
        U("blue", "modern-us-navy", "usn_ssn_seawolf", "sub", name="USS Seawolf"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_scherger", "home",
          name="RAAF Base Scherger", nation="australia", weapons="Hold"),
        U("blue", "e-3g", "usaf_e-3g", "air", name="Sentry 40", weapons="Hold"),
        # A KC-46, not the KC-10A this used to be: the USAF retired the
        # Extender in 2024. It flies in COLD SEA's exercise now, where 1988
        # is its own year. The Tanker objective reads its own station.
        U("blue", "kc-46a", "usaf_kc-46a_boom", "tanker", name="Texaco 60",
          alt=26000, weapons="Hold",
          route=[(-15.2, 149.3, 26000), (-15.4, 148.9, 26000)], loop=True,
          telegraph=3),
        U("blue", "mq-9-reaper", "usaf_mq-9a", "track", name="Reaper 12",
          weapons="Tight"),
        U("blue", "vh-3d-marine-one", "usmc_vh-3d", "visit", name="Nighthawk 1",
          weapons="Hold"),
        U("neutral", "_vanilla", "civ_ms_roro_c", "track",
          name="MV Torres Venture", snap="sea"),
        U("neutral", "merchants-expanded", "civ_ms_mairangi_bay", "track",
          name="MV Solomon Trader", snap="sea"),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D3", key="The Relief Ship", place="Halmahera Sea",
    intro="Allied Dispatch. French and Spanish ships land relief on "
          "Halmahera, into a port the fighting went round rather than through.",
    sender="Capitaine de vaisseau A. Mercier, Groupe amphibie",
    intent=("Land the relief and open the distribution point. The people on "
            "the roads to it are why we are here, and they are not a target "
            "from any angle."),
    date=(2028, 11, 17), time=(7, 45), sea=2, clouds="Broken_2", wind="NE",
    difficulty=2, minutes=60, centre=(0.0, 127.2),
    blue_nation="France", red_nation="China",
    brief=(
        "HALMAHERA. The port never changed hands but the roads to it did, and "
        "twelve thousand people have been on emergency rations since the "
        "second week of the crisis. Indonesia's coastal authority has asked France "
        "and Spain to land relief, and the arrangement is narrow: this beach, "
        "this window, these vehicles.\\n\\n"
        "CHARLES DE GAULLE is offshore with a Horizon destroyer and Rafales "
        "overhead. The lift is a Panther, a Cougar and the group's Lynx, with "
        "a Spanish Harrier from JUAN CARLOS I covering the approach road; a "
        "two-vehicle armoured column is on the road to hold the distribution "
        "point rather than to take anything.\\n\\n"
        "An armed detachment holds a roadblock between the column and the "
        "point. Nothing here is a target unless it shoots first. The people you are "
        "feeding will be living with whoever runs this town next month."),
    forces="Charles de Gaulle, a Horizon destroyer, Juan Carlos I; Rafale "
           "M, AV-8B, Panther, Cougar, Lynx, AB-212; a VAB and a Griffon "
           "ashore. Opposing: a roadblock.",
    objectives=[
        ("Relief", "Get both vehicles of the relief column to the distribution "
                   "point",
         "35,-35,Fail,Main"),
        ("Town", "Leave the port and its people alone", "0,-35,Complete"),
        ("Lift", "Put the lift over the distribution point", "10,-10,Complete"),
        ("Group", "Keep the amphibious group intact", "15,-20,Complete"),
    ],
    # The column itself, both vehicles, at the point: land units carry
    # Waypoints in eight native sections (Caron at Grenada, CombatRecon),
    # so the column drives the road. The lift is scored separately.
    victory=dict(kind="arrive", station="column", at=(-0.5, 128.0), radius=5,
                 min_units=2, objective="Relief"),
    fatal=[F("Group", ["group"])],
    neutral_objective="Town",
    win="The distribution point is open and the column is ashore without a "
        "shot fired in the town. The coastal authority says so publicly, which "
        "matters more than the tonnage.",
    lose="The relief did not land. The next request for help goes to somebody "
         "else.",
    stations={
        "group": S(1.0, 126.5, "French group", heading=100),
        "lift": S(0.4, 127.0, "Relief lift", heading=110, alt=2000),
        "cap": S(0.6, 126.8, "Rafale pair", heading=90, alt=28000),
        "shore": S(-0.5, 128.0, "Distribution point", heading=0),
        # The column starts twenty miles up the road; the roadblock sits
        # between it and the point, not beside the tents.
        "column": S(-0.3, 127.7, "Relief column", heading=120),
        "road": S(-0.42, 127.88, "Roadblock", heading=300),
        "beach": S(0.15, 127.35, "Lift-track traffic", heading=90),
        "harrier": S(0.2, 127.4, "Spanish detachment", heading=120, alt=15000),
    },
    units=[
        U("blue", "cdg-modern-french-navy", "fr_cvn_charles-de-gaulle", "group",
          name="FS Charles de Gaulle"),
        U("blue", "cdg-modern-french-navy", "fr_ddg_horizon", "group",
          name="FS Forbin"),
        # The Spanish detachment's own deck: the Harrier and the AB212 are
        # hers, and the Horizon lists only its NH90.
        U("blue", "euromod-spanish-modern", "ae_lhd_juan_carlos", "group",
          name="SPS Juan Carlos I"),
        # Since Euromod-Sea Lynx's rework of 31 Dec 2026 this id is MNO's
        # old-name alias of the mod's fr_lynx_mk2 (legacy_units.py).
        U("blue", "sea-lynx", "fr_sea_lynx", "lift", name="Group Flight",
          alt=2000),
        # The CAP pair is back on the French Air Force mod (3 Oct, evening),
        # which ships the Rafale family under the ids the retired Dassault
        # Rafale mod used; it was gone for one build that morning.
        U("blue", "french-air-force", "fr_rafale_m", "cap", name="Rafale 11"),
        U("blue", "french-air-force", "fr_rafale_m", "cap", name="Rafale 12"),
        U("blue", "french-helicopter-package", "fr_as-565_sa", "lift",
          name="Panther 21"),
        U("blue", "french-helicopter-package", "fr_as_332M", "lift",
          name="Cougar 22"),
        U("blue", "euromod-spanish-modern", "spa_av-8b_plus", "harrier",
          name="Harrier 31"),
        U("blue", "euromod-spanish-cold-war", "spa_ab212", "harrier",
          name="Spanish Flight", alt=2500),
        U("blue", "french-army-vehicles", "fr_apc_vab_top", "column",
          name="Relief column lead", weapons="Tight",
          route=[(-0.5, 128.0, 0)], telegraph=3),
        U("blue", "french-army-vehicles", "fr_apc_griffon", "column",
          name="Relief column two", weapons="Tight",
          route=[(-0.5, 128.0, 0)], telegraph=3),
        U("neutral", "buildings-targets-missions", "4tentgroup", "shore",
          name="Distribution point"),
        U("blue", "_vanilla", "civ_ms_encounter", "group",
          name="MV Halmahera coaster", loadout="Containers"),
        U("red", "pla-land-unit-pack", "pla_apc_zbl-08", "road",
          name="Roadblock detachment", route=[(-0.3, 127.7, 0)], telegraph=2),
        # Something to tell the roadblock from: an unarmed pickup on the same
        # road and a fishing boat off the beach the lift comes in over.
        U("neutral", "pickup-truck-extension", "civ_car_pickup_1983", "road",
          name="Village pickup"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_b", "beach",
          name="Halmahera fishing boat", route=[(-0.1, 127.7, 0)], telegraph=2),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D4", key="Return Passage", place="Banda Sea",
    intro="Red Line. As the Russian detachment, bring a damaged auxiliary "
          "home through the coalition's corridor.",
    sender="Russian detachment commander, to his own force",
    intent=("Get the auxiliary home. The Australian patrol is professional "
            "and it does not chase; it will not start a fight today unless you "
            "give it a reason."),
    date=(2028, 11, 21), time=(3, 10), sea=4, clouds="Overcast", wind="NW",
    difficulty=4, minutes=75, centre=(-5.0, 130.0),
    blue_nation="Russia", red_nation="Australia",
    brief=(
        (
            "BANDA SEA, middle watch. The auxiliary took a torpedo forward eleven days ago and "
            "has been making six knots ever since. She carries the Russian detachment's "
            "remaining missile stocks and the only workshop between here and home.\\n\\nYou have "
            "the heavy cruiser, a Project 11356 frigate, a Felon and a Flanker off the "
            "enclave's dispersal field on Biak, and a Chinese J-16D lent for the passage. Your "
            "bombers can reach but they cannot loiter, and every sortie you fly tells the other"
            " side where you are going.\\n\\nGet her south-east past the corridor. This is not a "
            "raid. If you start a fleet action to protect a workshop ship you will lose "
            "both.\\n\\nDETACHMENT INTELLIGENCE: Earlier surface-search reporting places an "
            "Australian Hobart-class destroyer and Anzac-class frigate about a hundred and "
            "twenty miles west-south-west of the auxiliary, closing north-east. A P-8A and an "
            "assessed F-35A patrol are expected over them within about ten minutes. The "
            "escorts' and fighters' sensors must update that "
            "report as contact permits. Avoid widening the fight while the auxiliary clears "
            "south-east."
        )),
    forces="Pyotr Velikiy, a Project 11356 frigate and Kuznetsov's covering "
           "group; a Felon, a Su-30SM2, a MiG-29K, a Su-33 and a lent J-16D; a "
           "Tu-160 and two Tu-95MS already airborne. One damaged auxiliary, and "
           "three neutral merchants on the same track. Opposing: an Australian "
           "patrol - a Hobart and an Anzac, with an F-35A and a P-8A due over "
           "them in about ten minutes.",
    objectives=[
        ("Auxiliary", "Bring the auxiliary through to the south-east",
         "40,-40,Fail,Main"),
        ("Cruiser", "Do not lose the heavy cruiser", "20,-30,Complete"),
        ("Traffic", "Harm no neutral shipping", "0,-25,Complete"),
        ("Restraint", "Avoid a fleet action you cannot finish: harm nothing "
                      "of the coalition's",
         "10,-15,Complete"),
    ],
    victory=dict(kind="arrive", station="auxiliary", at=(-7.0, 132.5),
                 transit=6,
                 radius=35, min_units=1, objective="Auxiliary"),
    fatal=[F("Auxiliary", ["auxiliary"])],
    neutral_objective="Traffic",
    win=(
        "The auxiliary has crossed the withdrawal line with her cargo. Maintain the recovery "
        "plan for the damaged machinery and report any contacts still following the detachment."
    ),
    lose="The auxiliary is on the bottom with the detachment's magazines in "
         "her. The Biak enclave now fights with what it is holding.",
    stations={
        "auxiliary": S(-4.6, 130.1, "Damaged auxiliary", heading=130),
        "escort": S(-4.5, 130.3, "Escort", heading=130),
        "cap": S(-4.3, 130.5, "Felon pair", heading=140, alt=36000),
        "bomber": S(-2.6, 129.0, "Bomber track", heading=160, alt=34000),
        "red_sag": S(-5.2, 128.2, "Coalition patrol", heading=60),
        "red_air": S(-5.49, 128.2, "Coalition CAP", heading=60, alt=30000),
        # The passage is "among neutral shipping": three merchants on the
        # same track through the box.
        "lane": S(-4.85, 130.45, "Corridor traffic", heading=130),
        # The bombers and the land-based fighters recover on the enclave's
        # dispersal field, 390 NM north-east, not on Kuznetsov.
        "field": S(-1.1, 136.2, "Enclave dispersal field", heading=90),
    },
    units=[
        U("blue", "_vanilla", "civ_ms_kommunist", "auxiliary",
          name="Damaged auxiliary"),
        U("blue", "kirov-pyotr-velikiy", "wp_rkr_pyotr_veliky", "escort",
          name="Pyotr Velikiy"),
        U("blue", "russian-navy-21", "rfn_ffg_11356", "escort",
          name="Admiral Grigorovich"),
        U("blue", "su-57", "wp_su-57", "cap", name="Felon 11"),
        U("blue", "the-redfor-mod", "wp_su-30sm2", "cap", name="Flanker-H 12"),
        U("blue", "mig-29-family", "wp_mig-29k", "cap", name="Fulcrum-D 13"),
        U("blue", "j-16a", "plaf_j16d", "cap", name="Lent escort"),
        U("blue", "tu-160", "wp_tu-160", "bomber", name="Blackjack 01",
          weapons="Tight"),
        # The mod renamed its airframe wp_tu-95ms_x101 -> wp_tu95ms (27 Sep
        # export) and gave it real fits; LandAttack is the Kh-101 one, the
        # round the old name was about.
        U("blue", "tu-95ms-x-101", "wp_tu95ms", "bomber", name="Bear 02",
          weapons="Tight", loadout="LandAttack"),
        U("blue", "tu-95-as-15", "wp_tu-95ms", "bomber", name="Bear 03",
          weapons="Tight"),
        U("blue", "kuznetsov-1143-5", "ru_cv_kuznetsov", "escort",
          name="Carrier, covering group"),
        U("blue", "SEST_Own_Units", "wp_airbase_modern", "field",
          name="Enclave dispersal field", weapons="Hold"),
        U("blue", "kuznetsov-1143-5", "wp_su-33", "cap", name="Flanker-D 14"),
        # Tight: the patrol "will not start a fight today unless you give it
        # a reason" (intent), and the destroyer is the ship that would start
        # it - her SAMs held the detachment's CAP (the lent J-16D) from 147 NM
        # at the first second (13 Oct opening check). At Tight she defends
        # herself only (the game's tooltip; whether a Tight ship also engages
        # hostile aircraft is the player's Standing Orders toggle, off by
        # default since 0.8.3 - test card H.3). Perth stays free.
        U("red", "SEST_RAN_Fleet", "ran_ddg_hobart", "red_sag",
          name="HMAS Hobart", weapons="Tight"),
        U("red", "SEST_RAN_Fleet", "ran_ffh_anzac", "red_sag", variant="Variant8",
          name="HMAS Perth"),
        # Red can reply: JSM under the F-35A, Harpoon under the P-8. The
        # reviewed build's only way to lose was the clock.
        # Both come on station at minute 10 (13 Oct, option b): the P-8's
        # radar was the track that let Hobart and Perth fire at the
        # auxiliary from the first second, the P-8 started 123 NM from her
        # with 150 NM of anti-ship reach, and the F-35A 6 NM outside its
        # 120. Joining at minute 10 they are the raid the brief warns
        # of; the surface pair has no track on her until then.
        U("red", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "red_air",
          squadron="Squadron3", name="Vigilant 41",
          loadout="StrikeLongRangeStealth", enter=10),
        U("red", "p-8-poseidon", "usn_p8", "red_air", squadron="Squadron3",
          name="Bluefin 29", loadout="AntiShip", enter=10),
        U("neutral", "_vanilla", "civ_ms_ritina", "lane", name="MT Seram Spirit",
          route=[(-7.0, 132.5, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_ms_roro_b", "lane", name="MV Ambon Ferry",
          route=[(-7.0, 132.45, 0)], telegraph=3),
        U("neutral", "re-power-resupply", "civ_ms_andizhan", "lane",
          name="MV Tual Trader", route=[(-6.95, 132.55, 0)], telegraph=3),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D5", key="Range Week", place="Northern Territory ranges",
    intro="Range Week. A live counter-launcher serial against the range's own "
          "threat pads, plus an anti-ship shot at the seaward target.",
    sender="Trials Director, Northern Territory Ranges",
    intent=("Three of four pads down, the anti-ship serial into the seaward "
            "target, and nothing outside the danger area. The THAAD and "
            "David's Sling launchers and radars are the serial: lose one and "
            "it ends."),
    date=(2028, 11, 9), time=(9, 0), sea=1, clouds="Clear", wind="SE",
    difficulty=2, minutes=60, centre=(-13.5, 131.5),
    blue_nation="Australia", red_nation="Iran",
    brief=(
        "NORTHERN TERRITORY RANGES. This is a trial, not a battle. The "
        "coalition has brought its layered-defence systems to the Darwin range for a "
        "fortnight of live shots, and the threat side of the range is run by "
        "the trials unit with captured and purchased launchers.\\n\\n"
        "Today's serial is the hard one. The range's own southern pads launch "
        "a mixed ballistic and cruise raid; a THAAD battery and a David's "
        "Sling pair defend against it while a Warthog flies the "
        "counter-launcher shot at the pads. The Sejjil pad is a target, not a "
        "shooter: everything on this range is inside its minimum range. A "
        "Japanese Type 12 battery is firing a separate anti-ship serial at "
        "the seaward target."),
    forces="THAAD with AN/TPY-2, a David's Sling battery, a Type 12 SSM "
           "battery, the range field, an A-10C with the counter-launcher shot "
           "and an F-16A chase. "
           "Range threat pads: Scud-B, Sejjil, Iskander and a Shahed line.",
    objectives=[
        # The trigger destroys launchers, so the objective says destroy
        # launchers. It used to promise intercepted rounds and score destroyed
        # pads, which is two different exercises.
        ("Pads", "Destroy three of the four range threat pads",
         "35,-25,Fail,Main"),
        ("Serial", "Put the anti-ship serial into the seaward target",
         "15,-10,Fail"),
        ("Safety", "Hit nothing outside the danger area", "0,-30,Complete"),
        # The loss rule below ends the exercise the moment ONE of the four
        # defence units is destroyed. That was true before this objective
        # existed too - it just went unannounced, and the defeat was reported
        # as a failure to destroy the enemy's pads, which is a different
        # exercise entirely. An unstated loss condition is not difficulty.
        ("Battery", "Keep all four launchers and radars in action",
         "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["pads"], min_units=3,
                 objective="Pads"),
    fatal=[F("Battery", ["battery"])],
    # The player's force is the batteries; losing the two aircraft is not
    # losing the trial.
    force_loss=False,
    neutral_objective="Safety",
    win="Three of four pads down, the anti-ship serial into the target and the "
        "trials staff already arguing about the fourth. Good week.",
    lose="The serial is a write-off and the trials report will say so at "
         "length.",
    stations={
        "battery": S(-12.5, 131.0, "Defence batteries", heading=0),
        "pads": S(-14.5, 132.5, "Range threat pads", heading=180),
        "coastal": S(-12.4, 131.2, "Type 12 battery", heading=300),
        "field": S(-12.6, 131.1, "Range field", heading=90),
        "tow": S(-13.0, 131.4, "Counter-launcher serial", heading=180, alt=18000),
        "target": S(-12.0, 130.5, "Seaward target", heading=270),
        "safety": S(-11.5, 129.6, "Range safety area", heading=90, alt=31000),
        "airway": S(-11.7, 129.9, "Darwin-Singapore airway", heading=300, alt=31000),
    },
    units=[
        U("blue", "thaad", "thaad_tel", "battery", name="THAAD launcher"),
        U("blue", "thaad", "wp_an_tpy_2", "battery", name="AN/TPY-2"),
        # Load-bearing for coverage: this launcher's idf_stunner is the one
        # round SEST Intercept Model ships that anything in the pack loads
        # (credited as a store, Range Week only). Remove or re-type it and
        # the coverage gate stops the build on that pack. It is also the
        # mission the restored 5% out-of-band ceiling bites hardest: the
        # Shahed line flies at 300 ft, under the Stunner's 500-ft floor.
        U("blue", "davids-sling", "idf_dsws", "battery",
          name="David's Sling launcher"),
        U("blue", "davids-sling", "idf_dsws_radar", "battery",
          name="David's Sling radar"),
        U("blue", "type-12-ssm", "jp_12ssmht", "coastal",
          name="Type 12 battery"),
        U("blue", "arrw", "nato_large_pvo_airbase1", "field",
          name="Range field", weapons="Hold"),
        U("blue", "apex-predators-mig-29-f-16", "airfield_us", "field",
          name="Range support strip", weapons="Hold"),
        # An A-10C+, not the A-10A this used to be: the A-10A fleet became
        # A-10Cs long before 2028. The plus pack's Litening pod and laser are
        # what a counter-launcher shot wants, and AntiArmor is one of its own
        # fits. D8's Hog 22 is the same airframe; the A-10A mod is still
        # placed by COLD SEA's exercise field.
        U("blue", "SEST_A10C_Plus", "usaf_a-10c_plus", "tow",
          name="Counter-launcher 01", loadout="AntiArmor"),
        U("blue", "apex-predators-mig-29-f-16", "usaf_f-16a", "tow",
          name="Chase 02", weapons="Hold"),
        U("red", "scud-b", "wp_scud_9k72", "pads", name="Range pad SCUD"),
        U("red", "sejjil-iran-bm", "wp_sejjil_tel", "pads",
          name="Range pad SEJJIL"),
        U("red", "iskander-tbm", "wp_ss-26_tel", "pads",
          name="Range pad ISKANDER"),
        U("red", "shahed-136-zero-two", "shahed_tel_white", "pads",
          name="Range pad DRONE"),
        # The range's own target hulk. Excluded from the neutral-loss rule:
        # shooting it is the serial, not a civilian casualty.
        U("neutral", "_vanilla", "civ_ms_roro_b", "target",
          name="Range seaward target (AUTHORISED)", snap="sea",
          no_neutral_penalty=True),
        # Range safety craft outside the danger area. Without a contact the
        # safety objective can fail on, "hit nothing outside the danger area"
        # is a line of text and nothing else.
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "safety",
          name="Range safety boat"),
        # Flying the airway, not orbiting over it: 650 NM toward Singapore
        # on the station's own heading, beyond an hour at cruise.
        U("neutral", "civil-aircraft-airbus", "civ_a330", "airway",
          name="Darwin-Singapore service", route=[(-6.28, 120.3, 31000)],
          telegraph=3),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D6", key="Long Reach", place="Banda Sea, 2034",
    intro=(
        "Banda Sea, March 2034. Escort a long-range bomber package against a mobile launcher "
        "complex while reconnaissance aircraft locate the threat."
    ),
    sender="Air Component, 2034",
    intent=((
        "The bomber package must neutralise the assigned launcher complex. Use the "
        "reconnaissance picture to support the strike, protect the escorts and keep a recovery "
        "route open. New equipment does not remove the need to identify targets or conserve "
        "fuel."
    )),
    date=(2034, 3, 14), time=(1, 20), sea=3, clouds="Broken_2", wind="NE",
    difficulty=5, minutes=80, centre=(-4.0, 130.5),
    blue_nation="USA", red_nation="China",
    brief=(
        (
            "BANDA SEA, MARCH 2034. A mobile launcher complex threatens the north-eastern "
            "passage. An RQ-180 is ahead of the bomber package; the escort includes YF-23s, two "
            "Fury wingmen off Enterprise and aircraft carrying long-range missile fits.\\n\\nOpposing J-36 and J-50 fighters "
            "cover the complex, with a Tu-95MA contributing a further missile threat: expect "
            "the fighters up within about five minutes and the Tu-95MA within about ten. Earlier "
            "imagery narrows the launcher search area, but mobile equipment must be located and"
            " identified before attack.\\n\\nStrike the launcher complex and preserve a recovery "
            "route for the package. Darwin is beyond the escorts' reach on this task: they "
            "recover to Langgur in the Kai Islands or to USS Enterprise, south-east of the "
            "track."
        )),
    forces="Two YF-23, one F-15EX, an F-16CM with JATM, a Rafale F5, two "
           "FQ-44 Fury wingmen (escort and EW), the RQ-180, a B-52O, a B-1B and "
           "a B-52H in the stream. Opposing: J-36, "
           "J-50, a Tu-95MA with Meteorit, a Type 004 picket and a relocatable "
           "launcher complex.",
    objectives=[
        ("Stream", "Put the stream's release on the launcher complex",
         "40,-35,Fail,Main"),
        ("Escort", "Keep the escort fighters alive", "20,-20,Complete"),
        ("Sensor", "Keep the RQ-180 alive", "15,-15,Complete"),
    ],
    # The complex is the target: the stream's Standoff rounds on it, not an
    # arrival circle 57 NM short of it.
    victory=dict(kind="destroy", stations=["complex"], min_units=1,
 objective="Stream"),
    fatal=[F("Stream", ["stream"], 2)],
    neutral_objective="Escort",
    win=(
        "A launcher target in the complex has been destroyed. Account for the bomber package, "
        "escorts and reconnaissance aircraft before committing to another attack."
    ),
    lose=(
        "The strike has failed. Account for the surviving package and report the launcher "
        "threats that remain."
    ),
    stations={
        "stream": S(-4.4, 130.1, "Bomber stream", heading=28, alt=38000),
        "escort": S(-4.2, 130.4, "Escort", heading=28, alt=40000),
        # The Fury wingmen fly their own station, not the escort's: they are
        # expendable carrier drones, and "Keep the escort fighters alive"
        # is about the crewed jets.
        "wing": S(-4.3, 130.3, "Fury wingmen", heading=28, alt=38000),
        "sensor": S(-3.2, 130.8, "RQ-180 track", heading=28, alt=60000),
        "red_air": S(-2.4, 129.1, "Opposing fighters", heading=150, alt=42000),
        "red_bomber": S(-2.6, 129.3, "Opposing bomber", heading=150, alt=36000),
        "complex": S(-1.0, 131.5, "Launcher complex", heading=180),
        "sea": S(-4.6, 131.95, "Offshore picket", heading=270),
        "cvn": S(-5.4, 132.2, "Ford", heading=330),
        "home": S(-12.5212, 131.0, "RAAF Base Darwin"),
        # Darwin is 500 NM from the escort station - outside an F-16CM's 360
        # NM radius and an F-15EX's 480. The Kai strip is 164 NM.
        "strip": S(-5.6614, 132.7314, "Langgur forward strip"),
        "red_field": S(-1.1, 136.2, "Enclave field", heading=90),
    },
    units=[
        # The counters the brief promises: AIM-424 under the Widows, the
        # very-long-range fit under the Viper. They flew Empty and AirToAir.
        U("blue", "yf-23-black-widow-ii", "usaf_yf-23_black_widow_ii", "escort",
          name="Black Widow 11", loadout="AirToAirIntercept"),
        U("blue", "yf-23-black-widow-ii", "usaf_yf-23_black_widow_ii", "escort",
          name="Black Widow 12", loadout="AirToAirIntercept"),
        # Long Reach is a strike mission and the Eagle II flies a strike fit.
        # It also has to: the f-15ex mod is reached through the targeting pod
        # its strike loadouts hang, and the default air-to-air fit hangs
        # nothing of that mod's at all.
        U("blue", "f-15ex", "usaf_f-15ex_SEII", "escort", name="Eagle II 21",
          loadout="StrikePrecision"),
        U("blue", "SEST_F16CM_JATM", "usaf_f-16cm-bl52d", "escort",
          name="Viper 31", loadout="AirToAirVLongRange"),
        # The escort's one carrier aeroplane; the AIM-260 fit is SEST Rafale
        # F5's, rebuilt on the French Air Force mod's Rafale M Late (3 Oct).
        U("blue", "SEST_Rafale_F5", "fr_rafale_m_l", "escort", name="Rafale 41",
          loadout="SEST_Intercept260F5"),
        U("blue", "rq-180-white-bat", "usaf_rq-180", "sensor",
          name="White Bat 01", weapons="Hold"),
        # FQ-44 Fury carrier wingmen (Workshop 3804868806, fictional naval
        # variants): the escort with AMRAAM, the EW Fury with the directional
        # jammer, out of Enterprise like the Rafale MARINE.
        U("blue", "fq-44-fury-carrier-wingmen", "usn_fury_escort", "wing",
          name="Fury 61", loadout="AirToAir"),
        U("blue", "fq-44-fury-carrier-wingmen", "usn_fury_ew", "wing",
          name="Fury 62", loadout="Empty", weapons="Hold"),
        U("blue", "SEST_B52_ARRW", "usaf_b-52o", "stream", name="Stream 01",
          loadout="Standoff"),
        U("blue", "b-1b", "usaf_b-1b_dts", "stream", name="Stream 02"),
        U("blue", "b-52h", "dts_b-52h", "stream", name="Stream 03"),
        # Onto the stream's line and back down it to where it launched: the
        # orbit was 134 NM north-north-west of the stream and 96 NM off its
        # track, and the J-50's PL-15s never reached it.
        # Held back (13 Oct, option b): the pair joins at minute 5, the
        # Tu-95MA at 10. At the first second the J-36's 228 NM round held
        # the RQ-180 from 113 NM, the J-50's PL-15s (108 NM) were 2 NM short
        # of her, and Meteorit's 2,700 NM held Enterprise from 242 NM.
        U("red", "j-36-tailless", "plaaf_j36", "red_air", name="Tailless 51",
          route=_D6_HUNT, telegraph=3, enter=5),
        U("red", "j-50", "plan_j-50", "red_air", name="Silent 52",
          route=_D6_HUNT, telegraph=3, enter=5),
        U("red", "the-redfor-mod", "wp_tu-95ma", "red_bomber", name="Meteorit 90",
          loadout="AntiShip", enter=10),
        U("red", "pla-land-unit-pack", "pla_df-26b_tel", "complex",
          name="Relocatable launcher"),
        U("red", "pla-land-unit-pack", "pla_h-200a_radar", "complex",
          name="Complex radar"),
        U("red", "type-003-004-maneuverwarfare", "plan_cvn_004", "sea",
          name="Type 004 picket"),
        U("blue", "_vanilla", "airfield_small_1", "strip",
          name="Langgur forward strip", weapons="Hold", air_group=LANGGUR_AIR_GROUP),
        U("red", "SEST_Own_Units", "pla_airbase_modern", "red_field",
          name="Enclave field", weapons="Hold"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "home",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
        # The escorts had 495 NM to Darwin against radii of 360 to 480,
        # and one of them is a Rafale MARINE - a carrier aeroplane with
        # no carrier. The offshore picket station was already here and
        # empty; 70 NM from the escort track, it covers all five.
        U("blue", "ford-cvn", "usn_cvn_ford_jsf", "cvn",
          name="USS Enterprise"),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D7", key="Before the Lifeline",
    place="Darwin approaches, 1988",
    intro=(
        "Darwin approaches, July 1988. A PITCH BLACK strike serial has gone live: shoot down "
        "the Bear before its release line and protect the high-altitude reconnaissance "
        "aircraft."
    ),
    sender="Exercise Director, PITCH BLACK 88, maritime phase",
    intent=((
        "The exercise went live at 0412. Kill the Bear before its release line, keep the U-2 "
        "safe and leave the Badger tanker out of the engagement; the umpires still score a "
        "shot at it."
    )),
    date=(1988, 7, 12), time=(5, 55), sea=3, clouds="Scattered_1", wind="SE",
    difficulty=3, minutes=60, centre=(-11.0, 130.2),
    blue_nation="USA", red_nation="Russia",
    brief=(
        (
            "DARWIN APPROACHES, JULY 1988. Exercise PITCH BLACK's maritime phase places an "
            "American carrier group, with HMAS ADELAIDE in its screen, south of the Arafura "
            "against a mixed aggressor force flying Soviet and Chinese profiles.\\n\\nA Bear G is running the maritime strike serial "
            "with a Badger tanker behind it. Dragon 41, the U-2, is high over the exercise box;"
            " the Nighthawk detachment faces the aggressor squadron's J-8s and MiG-23. Airborne"
            " and ship radar reports form the working picture.\\n\\nIt was an exercise until "
            "0412, when the Bear released a live round at the range ship and the aggressors "
            "started answering with real missiles. Kill the Bear before its release line and "
            "protect Dragon 41 throughout the engagement. The umpires are still on the net: the"
            " Badger tanker is out of play and a shot at it is scored against you."
        )),
    forces="USS Kitty Hawk and HMAS Adelaide, an RAN Seahawk, F-14A and F-117 "
           "detachments, a B-52G, a U-2, a KC-10A, an Italian Tornado on "
           "exchange. Aggressors: two J-8, a MiG-23, a Bear G, a Tu-16N tanker.",
    objectives=[
        ("Serial", "Kill the Bear before its release line", "35,-25,Fail,Main"),
        ("Recovery", "Keep Dragon 41 safe throughout the interception", "15,-15,Complete"),
        ("Umpire", "Do not engage the Badger tanker; it is excluded from this exercise serial", "0,-20,Complete"),
    ],
    victory=dict(kind="destroy", stations=["aggressor#1"], min_units=1,
                 objective="Serial"),
    # "Before its release line" used to be prose: nothing failed the serial
    # until the clock ran out. The Bear inside five miles of its release
    # point now ends it.
    denied=[dict(units=["aggressor#1"], at=(-10.9, 130.1), radius=5,
                 objective="Serial",
                 message=(
                     "EXERCISE CONTROL: BEAR G 90 has reached its release area with the serial "
                     "intact. The umpires score the launch against the surface group and close "
                     "the serial. Pass the radar record to the debrief staff."
                 ))],
    fatal=[],
    neutral_objective="Umpire",
    win=(
        "The Bear is down short of its release line. Report the reconnaissance aircraft's "
        "status and account for the remaining exercise participants."
    ),
    lose="The serial got through. Somebody's squadron is buying the drinks and "
         "writing the report.",
    stations={
        "cap": S(-11.4, 129.6, "Exercise CAP", heading=20, alt=28000),
        "strike": S(-11.6, 129.9, "Strike detachment", heading=20, alt=24000),
        "high": S(-12.0, 130.5, "High assets", heading=90, alt=60000),
        "aggressor": S(-8.8, 129.2, "Aggressor force", heading=180, alt=30000),
        # The Badger's own station, on the spot it held as the Bear's #2.
        "tanker": S(-8.8, 129.25, "Badger tanker", heading=180, alt=30000),
        # The fighters sweep ahead of the Bear instead of flying its speed.
        "sweep": S(-9.6, 129.6, "Aggressor sweep", heading=180, alt=30000),
        "sea": S(-12.1, 130.7, "Exercise surface group", heading=270),
        "range": S(-12.5, 131.0, "Exercise field", heading=0),
        # The blue tanker's own track, off the Recovery objective's "high"
        # station - which protects every unit on it - and off the red
        # Badger's "tanker", which the Umpire objective spares. West of
        # Darwin, so its map label clears the field's and the town's.
        "texaco": S(-12.6, 129.6, "Exercise tanker track", heading=270,
                    alt=26000),
    },
    units=[
        U("blue", "_vanilla", "usn_f-14a", "cap", name="Tomcat 101"),
        U("blue", "_vanilla", "usn_f-14a", "cap", name="Tomcat 102"),
        U("blue", "f-117", "usaf_f-117", "strike", name="Nighthawk 11"),
        U("blue", "italian-navy-cold-war", "am_tornado_ids", "strike",
          name="Tornado 21"),
        U("blue", "b-52g-agm-86", "usaf_b-52g", "strike", name="Buff 31",
          weapons="Tight"),
        U("blue", "u-2", "usaf_u-2_1960", "high", name="Dragon 41",
          weapons="Hold"),
        U("blue", "flight-deck-ops", "usn_cv_kitty_hawk", "sea",
          name="USS Kitty Hawk"),
        # The RAN in the surface group, in the year it was still the
        # Adelaide class's navy (Variant1, FFG-01, in service 1980-2008).
        U("blue", "_vanilla", "ran_ffg_adelaide_shorthull", "sea",
          variant="Variant1", name="HMAS Adelaide"),
        # The S-70B-2 in its own era: 816 Squadron's type from 1988 to 2017.
        # The vanilla Adelaide's deck list is the Squirrel-era one and leaves
        # the Seahawk out, so the builder homes it on Kitty Hawk, whose file
        # lists nothing and takes any helicopter - an RAN aircraft cross-
        # decked for the exercise. Unnamed as Adelaide's for that reason.
        # On its ASW fit (sonobuoys and two Mk 46), which is what the RAN's
        # Seahawks carried in 1988. The file's Default hangs four Hellfires,
        # which an RAN Seahawk did not carry that year.
        U("blue", "SEST_Allied_Fixes", "S-70B-2_Seahawk", "sea",
          name="Tiger 01", alt=1500, weapons="Tight", loadout="ASW"),
        # The KC-10A, in service from 1981: it left D2's 2028 carrier box
        # for this. Out of the fight, Hold.
        U("blue", "kc-10a", "usaf_kc-10a_extender", "texaco",
          name="Exercise tanker", weapons="Hold"),
        U("blue", "a-10a", "airfield_a-10", "range", name="Exercise field",
          weapons="Hold"),
        # To the release line on the 157 line, 82 NM short of Kitty Hawk,
        # where the serial ends (the `denied` terminal below). The leg out on
        # the reciprocal only flies if that terminal ever fails to fire - it
        # keeps her from circling the release point in that case.
        U("red", "tu-95k-22", "wp_tu-95_bearg", "aggressor", name="Bear G 90",
          route=[(-10.9, 130.1, 30000), (-6.5, 128.2, 30000)], telegraph=3),
        # Its own station: flying in the Bear's Vic took the out-of-play
        # tanker down to within 42 NM of weapons-free Tomcats.
        U("red", "the-redfor-mod", "wp_tu-16n", "tanker", name="Badger tanker",
          weapons="Hold"),
        # Ahead of the Bear, then onto the strike detachment's station -
        # inside AA-7 reach of the CAP, which is where the sweep's job is.
        # The PLAAF Aircraft Pack's J-8F since the standalone J-8 mod left
        # the Workshop (12 Nov 2026).
        U("red", "plaaf-aircraft-pack", "plaaf_j-8f", "sweep", name="Aggressor 51",
          route=_D7_SWEEP, telegraph=3),
        U("red", "plaaf-aircraft-pack", "plaaf_j-8f", "sweep", name="Aggressor 52",
          route=_D7_SWEEP, telegraph=3),
        # The Custom Loadout Editor's own files are its ammunition and its
        # authoring UI; its patches/ folder is not a path the game loads. The
        # aggressor Flogger's air-to-air fit hangs its rounds, which is the
        # only way a mission can make the game read it.
        U("red", "custom-loadout-editor", "wp_mig-23a", "sweep",
          name="Aggressor 53", route=_D7_SWEEP, telegraph=3),
    ],
))

MISSIONS.append(dict(
    group="dispatch", num="D8", key="The Long Perimeter", place="Southern Papua",
    intro="Allied Dispatch. A US ground-support package holds a relief road "
          "open in southern Papua after the Biak relief window closed.",
    sender="Lieutenant Colonel R. Okafor, US ground-support package",
    intent=("The column reaches the airhead. The road is the corridor; the "
            "corridor is the relief. Hold the perimeter open, and bring the "
            "gunship home with fuel to spare."),
    date=(2028, 11, 14), time=(17, 30), sea=2, clouds="Broken_2", wind="E",
    difficulty=3, minutes=80, centre=(-7.5, 138.5),
    blue_nation="USA", red_nation="China",
    brief=(
        "SOUTHERN PAPUA, last light. With the Biak airlift over, relief moves "
        "by road, and the column has stopped twice today because the "
        "road is covered from a ridge nobody has cleared.\\n\\n"
        "A US package has been allocated for one evening: Apaches on the road, "
        "a Warthog pair on the ridge, a gunship on the loiter and a Strike "
        "Eagle holding the long shots. A Polish F-16 detachment "
        "transiting to the theatre has been pulled in for escort.\\n\\n"
        "Two Marine Ospreys are bringing the airhead's first lift in behind "
        "the column, and the ridge covers their approach as surely as it "
        "covers the road.\\n\\n"
        "Get the column - the relief truck is the column - to the airstrip. "
        "The gunship is usable only while no fighter radar is watching this "
        "sector: the enclave can have the J-16 up within about ten minutes, and "
        "when it comes up, pull the gunship the moment its radar does. Losing "
        "the gunship ends the operation."),
    forces="An AH-64E and an AH-64D, two A-10Cs, an AC-130J, an F-15E, a "
           "Polish F-16C, a "
           "B-2 on a single allocated pass, two MV-22B and an Army MV-75 with the airhead's "
           "first lift. Opposing: a J-16, a PLA road "
           "detachment and a mobile SAM on the ridge.",
    objectives=[
        ("Column", "Get the relief truck to the airstrip", "35,-35,Fail,Main"),
        ("Gunship", "Do not lose the gunship", "20,-25,Complete"),
        ("Village", "Leave the settlements alone", "0,-30,Complete"),
        ("Lift", "Land the Osprey lift at the airstrip", "15,-10,Fail"),
    ],
    # The airhead IS the airstrip, and the cargo IS the truck: the box is
    # drawn on the strip and only the HEMTT counts. The reviewed build let
    # the Jaguar escort, or a civilian pickup, win it 19 NM from the strip.
    victory=dict(kind="arrive", units=["column#2"], station="column",
                 at=(-8.38, 140.35), radius=3,
 objective="Column"),
    fatal=[F("Gunship", ["support"])],
    neutral_objective="Village",
    win=(
        "The relief truck has reached the airhead and the gunship remains available. Report the"
        " Osprey lift separately and arrange recovery for the supporting aircraft."
    ),
    lose="The road is closed and the relief corridor with it. Everything now "
         "has to fly, and there are not enough aircraft.",
    stations={
        "column": S(-8.5, 140.5, "Relief column", heading=300),
        "gun": S(-8.0, 139.6, "Attack flight", heading=300, alt=2000),
        "support": S(-7.8, 139.2, "Gunship loiter", heading=270, alt=16000),
        "escort": S(-7.4, 138.8, "Escort section", heading=300, alt=28000),
        "pass": S(-6.8, 138.2, "Single allocated pass", heading=320, alt=40000),
        # The perimeter threat sits ON the column's route - the only proven
        # ground in this theatre is around the column - instead of 156 NM
        # up-country where a 6 NM SAM covers nothing.
        "ridge": S(-8.45, 140.42, "Covered ridge", heading=120),
        "red_air": S(-8.6, 141.4, "Opposing fighter", heading=270, alt=30000),
        "home": S(-12.6188, 142.094, "RAAF Base Scherger"),
        # A perimeter operation flies from the perimeter. Everything here
        # was homed on Scherger 370 NM back - inside a Warthog's legs
        # and outside a Viper's, and a long way to send an Apache.
        "strip": S(-8.38, 140.35, "Forward airstrip"),
        "traffic": S(-8.52, 140.48, "Road traffic", heading=300),
        # 58 NM south-west of the strip, inbound: the last five miles are
        # inside the ridge Tor's envelope, so the lift arrives when the
        # ridge is cleared or it arrives under fire.
        "lift": S(-9.0, 139.6, "Osprey lift", heading=35, alt=3000),
    },
    units=[
        U("blue", "ah-64", "usa_ah-64e", "gun", name="Gunfighter 11"),
        U("blue", "ah-64", "usa_ah-64d", "gun", name="Gunfighter 12"),
        U("blue", "a-10c", "usa_a-10c", "gun", name="Hog 21", alt=8000),
        U("blue", "SEST_A10C_Plus", "usaf_a-10c_plus", "gun", name="Hog 22",
          alt=8000),
        U("blue", "ac-130-pack", "usaf_ac-130j", "support", name="Spectre 31"),
        U("blue", "f-15e-strike-eagle", "usaf_f-15e_SE", "escort",
          name="Strike Eagle 41"),
        U("blue", "f-16c-modern", "pol_f-16c-bl52plus", "escort",
          name="Viper 51", loadout="AirToAir"),
        U("blue", "b-2-spirit", "usaf_b-2_spirit", "pass", name="Spirit 01"),
        U("blue", "french-army-vehicles", "fr_afv_jaguar", "column",
          name="Column escort", route=[(-8.38, 140.35, 0)], telegraph=3),
        U("blue", "re-power-resupply", "usa_car_hemtt", "column",
          name="Relief column", route=[(-8.38, 140.35, 0)], telegraph=3),
        U("red", "pla-land-unit-pack", "pla_9k331", "ridge",
          name="Mobile SAM, ridge"),
        U("red", "pla-land-unit-pack", "pla_apc_zbl-08", "ridge",
          name="Road detachment"),
        # "If the J-16 comes up": it does, at minute 10 (13 Oct, option b).
        # From the first second the lift (Valor 73) was 105 NM from it,
        # inside its PL-15s' 108, and the gunship had no window to work in.
        U("red", "j-16a", "plaf_j16a", "red_air", name="Enclave 61", enter=10),
        # The Ridge flight (AVIC HARBIN Z-21, 3774746803) left with its mod:
        # the author removed it from the Workshop on 17 Dec 2026 and no other
        # mod in the collection ships a PLA attack helicopter, so the ridge
        # is held by the SAM and the road detachment alone.
        U("neutral", "buildings-targets-missions", "4tentgroup", "ridge",
          name="Settlement"),
        U("neutral", "pickup-truck-extension", "civ_car_pickup_1983", "traffic",
          name="Civilian traffic"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_scherger", "home",
          name="RAAF Base Scherger", nation="australia", weapons="Hold"),
        U("blue", "_vanilla", "airfield_small_1", "strip",
          name="Forward airstrip", weapons="Hold"),
        U("blue", "mv-22b-osprey", "mv22b_osprey", "lift", name="Dragon 71",
          weapons="Hold", loadout="Transport"),
        U("blue", "mv-22b-osprey", "mv22b_osprey", "lift", name="Dragon 72",
          weapons="Hold", loadout="Transport"),
        # The Army's tiltrotor (MV-75 Cheyenne II, 3 Oct), the third lifter
        # in the same stream: Transport is its seated fit.
        U("blue", "mv-75-cheyenne-ii", "usa_mv75_army", "lift", name="Valor 73",
          weapons="Hold", loadout="Transport"),
    ],
))

# Every series label here is followed by the missions it covers, by the names
# the browser actually lists them under. It used to name five series -
# "Allied Dispatches", "Red Line", "Future Front", "Cold Sea" - that appear on
# no mission a player can see: they live in each mission's `intro`, which is a
# campaign-map field, and the dispatches are browser entries with no campaign
# map. A folder description that names things the folder does not contain
# reads as a list of missing content.
DISPATCH_DESC = (
    "Operations around the northern approaches. Western Passage, Flight Deck Day, The "
    "Relief Ship and The Long Perimeter follow European and American detachments through "
    "the crisis. Return Passage follows a Russian auxiliary's withdrawal. Range Week "
    "records a live counter-launcher and missile-defence trial. Long Reach follows a bomber"
    " escort in March 2034, while Before the Lifeline returns to the morning in 1988 when a"
    " PITCH BLACK exercise serial in the same waters went live."
)


# =============================================================================
# OPTIONAL AND CONTINGENCY - the two the bible's first release scope names.
#
# O01 and C01 are here because the vertical slice is meant to prove the
# optional window and the setback gate, not because the other sixteen designs
# are unwanted. The rest of O02-O12 and C02-C06 stay unbuilt until the harness
# they depend on has been exercised in the running game; their point rewards
# and branch conditions are unverifiable from here.
# =============================================================================

MISSIONS.append(dict(
    group="optional", num="O1", key="The Missing Beacon",
    place="Arafura Sea", expires_after="Steel Highway",
    intro="Optional. MV Torres Light stopped reporting on a route nobody "
          "was watching, and the Meridian ship that sailed with her yesterday "
          "is going back for her. Get there first.",
    # The first build flew this with a placed HMAS Arafura and a placed
    # Seahawk and deployed nothing of the player's (blank generation), so the
    # morning after White Water the ship the player had lost was back and the
    # damage they had taken was gone. It is the player's force now, sailing
    # as White Water left it - a detachment of it, their choice which.
    special=(
        "Select a detachment from the ships available after the Arafura passage, with an "
        "embarked helicopter if assigned. Recover Torres Light's bridge recorder before "
        "Meridian reaches her. Its evidence can support the next Gulf of Papua convoy's "
        "submarine assessment. The recovery request closes once that convoy passage is "
        "complete."
    ),
    sender="Commodore Alex Mercer",
    intent=("One coaster, one recorder, and one ship out there that wants "
            "it more than we do. Get your lead ship alongside first. This is "
            "not a war yet: "
            "Meridian's ship has not fired on anyone, and I would rather "
            "explain a lost recorder than a sunk supply ship."),
    date=(2028, 10, 19), time=(16, 10), sea=3, clouds="Broken_2", wind="NW",
    difficulty=2, minutes=90, centre=(-10.3, 131.8),
    blue_nation="Australia", red_nation="China",
    brief=(
        "ARAFURA SEA, late afternoon. MV Torres Light stopped transmitting "
        "nineteen hours ago on a coastal route that carries no traffic worth "
        "interfering with. A Poseidon found her an hour ago: adrift, holed "
        "above the waterline, crew in the boats and her bridge recorder "
        "still aboard.\\n\\n"
        "She was not alone yesterday. A Meridian supply ship, a Delvar-class "
        "hull with a crane and no business on this route, was in company "
        "with her and has turned back towards her from the south-east. Her "
        "master says it is a salvage claim. What is on that recorder says "
        "otherwise.\\n\\n"
        "Your detachment is eighteen miles out; Meridian's ship is fourteen, "
        "and slow. Identify Torres Light and get your lead ship alongside "
        "her first. Meridian's ship has not fired and is not a target - sinking "
        "her settles the race and starts the shooting war "
        "everyone is working to avoid. The "
        "lane between you and her carries ordinary traffic. Your weapons "
        "are tight."),
    forces="Your detachment, and its Seahawk if one is embarked. Torres "
           "Light "
           "adrift; one Meridian support ship closing on her; four merchant "
           "and fishing contacts on the lane.",
    objectives=[
        ("Search", "Identify Torres Light and get your lead ship alongside "
                   "her before Meridian's ship", "30,-25,Fail,Main"),
        # `spare` - restraint, scored on the ship the text names. Done, it
        # pays by its own end-status; sink her, and it fails.
        ("Restraint", "Do not sink the Meridian ship", "10,-20,Complete"),
        ("Traffic", "Harm no lane traffic", "0,-25,Complete"),
    ],
    # Stage: Torres Light classified. Win: the lead ship - Taskforce1Vessel1,
    # which the generated mission replaces with the player's first ship - in
    # a mile and a half of her. The win writes O1BeaconFound, so a recorder
    # Meridian got to first puts nothing on Steel Highway's plot.
    victory=dict(kind="arrive", station="patrol", at=(-10.4, 131.9),
                 radius=1.5, min_units=1, objective="Search",
                 sets="O1BeaconFound",
                 after=dict(kind="classify", units="wreck", min_units=1,
                            intel=(
                                "ESCORT WATCH: TORRES LIGHT identified, adrift with damage "
                                "above the waterline and boats reported alongside. The bridge "
                                "recorder is believed to remain aboard. Get the lead ship "
                                "alongside her, inside a mile and a half, before MERIDIAN "
                                "SALVOR reaches her. Maintain contact with both vessels."
                            ))),
    declares=["O1BeaconFound"],
    # The win names the lead ship alone, so losing her ends it - stock's
    # "Flagship must survive", paired with every anchor-named win in Pacific
    # Strike. Without it a detachment that lost her sailed on toward a win
    # nothing could give.
    fatal=[F("Search", ["patrol"])],
    # The race, lost: Meridian's ship within a mile of the coaster. Stock
    # ends a mission on an ENEMY unit reaching an area the same way - 01
    # Raid on Okinawa's "Assault unit reaches Kume - player defeat" is a
    # UnitsInTheArea on a Taskforce2 unit, AreaDisplaySide=Both.
    denied=[dict(units=["meridian"], at=(-10.4, 131.9), radius=1.0,
                 objective="Search",
                 message=(
                     "ESCORT WATCH: MERIDIAN SALVOR is alongside TORRES LIGHT and her crane is "
                     "working. The recorder is going aboard a ship we cannot stop without sinking"
                     " her. The recovery has failed; the order not to sink the Meridian vessel "
                     "remains in force."
                 ))],
    neutral_objective="Traffic",
    win=(
        "The lead ship has reached Torres Light before Meridian Salvor. The recovery party can "
        "secure the bridge recorder and bring the survivors aboard. Preserve the recordings for"
        " the intelligence cell; maintain the order not to attack Meridian's vessel."
    ),
    lose="Torres Light's recorder is not in our hands, and without it nobody "
         "on this side can say what happened to her.",
    stations={
        # The player's detachment forms here, 18 NM north-west of the wreck
        # on the game's datum: 16.5 NM to the 1.5 NM ring, 55 minutes at a
        # conservative 18 kn, 34 at an Anzac's 29, 45 at an Arafura's 22.
        "patrol": S(-10.22, 131.66, "Detachment", heading=125),
        # Ship's flight: beside the lead ship, low, on her heading.
        "flight": S(-10.24, 131.64, "Ship's flight", heading=125, alt=500),
        # The coaster herself, adrift at her last reported position.
        "wreck": S(-10.4, 131.9, "Torres Light, adrift", heading=0),
        # Lane traffic between the detachment and the datum, routes across
        # the lead ship's track.
        "traffic": S(-10.25, 131.75, "Lane traffic", heading=70),
        # Meridian's ship, 14 NM south-east of the wreck: 13 NM to her 1 NM
        # ring, 71 minutes at her 11 kn maximum. A frigate lead can spend half
        # an hour on the lane and still win; an Arafura lead has 26 minutes to
        # spare, and a lead slowed by White Water's damage less.
        "meridian": S(-10.55, 132.08, "Meridian support ship", heading=310),
    },
    units=[
        # The anchor: replaced by the player's first ship. Unnamed - the
        # builder refuses a name on a generated anchor.
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "patrol", variant="Variant3",
          weapons="Tight"),
        # The Ship's Flight slot a bought Seahawk fills. No trigger names it.
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight", alt=500,
          weapons="Tight"),
        U("neutral", "_vanilla", "civ_ms_encounter", "wreck",
          name="MV Torres Light"),
        U("neutral", "merchants-expanded", "civ_ms_mairangi_bay", "traffic",
          name="MV Arafura Trader", route=[(-10.15, 132.3, 0)], telegraph=3),
        U("neutral", "auxilliary-merchant-pack", "ran_ms_antares", "traffic",
          name="MV Melville Trader", weapons="Hold",
          route=[(-10.2, 132.25, 0)], telegraph=3),
        U("neutral", "re-power-resupply", "civ_ms_freighter_a", "traffic",
          name="MV Banda Trader", route=[(-10.1, 132.2, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "traffic",
          name="Arafura trawler", route=[(-10.35, 131.95, 0)], telegraph=2),
        # Flank, straight for the coaster. Weapons Hold: she is racing, not
        # fighting, and she does not shoot first.
        U("red", "SEST_Replenishment", "ir_aor_delvar", "meridian",
          name="MV Meridian Salvor", weapons="Hold",
          route=[(-10.4, 131.9, 0)], telegraph=5),
    ],
))

MISSIONS.append(dict(
    group="contingency", num="C1", key="After the Wake", place="Gulf of Papua",
    expires_after="Rig Seventeen",
    intro="Contingency. MV Kerema Trader sailed without the Steel Highway "
          "convoy and went down last night. This is about her crew.",
    # MissionSpecialNote is a player-facing panel on the campaign map - stock
    # uses it for "Note: This is a detached submarine operation." The second
    # half of this note used to explain which engine feature the author could
    # not implement, which is a build note wearing a briefing's clothes. Why
    # the unlock is unconditional belongs in the build notes, and is there.
    # It used to be flown by a placed HMAS Hobart - a hull the player can buy
    # before Steel Highway and lose in it, which this mission then sailed
    # again the next morning. It is the player's own detachment now.
    special=(
        "Recover the crew of Kerema Trader, a separate casualty from the Gulf of Papua convoy. "
        "Select a detachment from the ships and embarked aircraft available after that passage."
        " The search remains outstanding regardless of the convoy's losses."
    ),
    sender="Commodore Alex Mercer",
    intent=((
        "Work the drift area to its northern boundary with your lead ship. Three of Kerema "
        "Trader's life rafts are unaccounted for: find them, with the embarked helicopter if "
        "you have one, and report each as it is found. Do not abandon the search to pursue "
        "an unconfirmed submarine contact."
    )),
    date=(2028, 10, 23), time=(6, 10), sea=4, clouds="Overcast", wind="SE",
    difficulty=2, minutes=75, centre=(-10.5, 144.5),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "GULF OF PAPUA, first light. MV Kerema Trader sailed independent - Santos's people "
            "call it going without - and went down at 2140 last night with twenty-six aboard, "
            "forty miles off the convoy track. Eleven are accounted for. The rest are somewhere"
            " inside a drift box that has been growing all night: three life rafts, none of "
            "them with a working beacon.\\n\\nYour detachment is just south of the box. This is "
            "not the boat from the convoy track. The one that sank Kerema Trader is a Type 039C,"
            " and after a night at speed she has to charge her batteries: she is somewhere north"
            " of the box at periscope depth with her snorkel up, and a radar can see a snorkel "
            "where a sonar would struggle. She is still inside torpedo range of the box.\\n\\n"
            "Find the rafts, and take your lead ship through the box to its northern edge "
            "whatever you find. A Seahawk, if you have one embarked, covers more water than any"
            " hull and carries the radar for both jobs. If the boat presents itself, classify "
            "it: pass that identification to command without delaying the search for "
            "survivors. Your weapons are tight."
        )),
    forces="Your detachment, and its Seahawk if one is embarked. Three life rafts in the "
           "drift box. One Type 039C still in the area, snorkelling. Two merchant hulls "
           "diverted to assist.",
    objectives=[
        ("Survivors", "Take your lead ship through the drift box to its "
                      "northern edge",
         "30,-25,Fail,Main"),
        # The search itself. Optional, as the boat is: a raft three metres
        # across is the hardest contact in the mission, and the win must not
        # hang on whether a sensor sees one.
        ("Rafts", "Find two of Kerema Trader's three life rafts", "15,0,None"),
        # `None` with a zero failure score - the native pairing for an
        # optional task. The boat is a bonus, as the brief says.
        ("Contact", "Classify the submarine", "10,0,None"),
        ("Assist", "Do not lose an assisting merchant or harm other traffic",
         "0,-25,Complete"),
    ],
    # The lead ship (Taskforce1Vessel1, which the generated mission replaces
    # with the player's first ship) at the box's northern edge. No timer: a
    # Time condition inside the Disabled win trigger reads either the mission
    # clock or the time since it was enabled, and stock does not settle which
    # - one reading made "past the half hour" a no-op, the other put the win
    # after the deadline at 18 kn. The helicopter the first build scored is a
    # Ship's Flight slot now, and no trigger may name a slot.
    # The datum sits 13.5 NM from the frigate's start, down from 18: at the
    # sea state 4 planning speed the old one was three miles past what 75
    # minutes buys, and the point of the mission is the search, not the run.
    victory=dict(kind="arrive", station="hobart", at=(-10.48, 144.62), radius=3,
                 min_units=1, objective="Survivors"),
    # The win names the lead ship alone, so losing her ends it (stock's
    # "Flagship must survive"). The Type 039C is weapons free on her track.
    fatal=[F("Survivors", ["hobart"])],
    neutral_objective="Assist",
    win=(
        "The lead ship has completed the assigned search leg to the northern edge of the drift "
        "area. Pass the actual recovery count and survivor reports to rescue coordination; the "
        "search track alone does not account for every missing person."
    ),
    lose="The box is open at the northern end and the weather is building. "
         "The rest of that crew stays missing.",
    stations={
        # The detachment just south of the box: 15 NM to the northern-edge
        # ring on the game's datum, 51 minutes at a conservative 18 kn in a
        # 75-minute window.
        "hobart": S(-10.7, 144.66, "Detachment", heading=350),
        "flight": S(-10.71, 144.64, "Ship's flight", heading=350, alt=500),
        "assist": S(-10.55, 144.55, "Assisting merchants", heading=20),
        # North of the box, 26 NM from the detachment and still inside torpedo
        # range of the search; it started 14 NM from the Anzac with YJ-18 and
        # torpedoes free (first public report, Oct 2026).
        "sub": S(-10.27, 144.74, "Submarine datum", heading=200),
        # Kerema Trader's three rafts, spread across the drift box between
        # the detachment and the northern edge: one on the lead ship's line,
        # one either side of it for the helicopter.
        "raft_a": S(-10.60, 144.65, "Life raft", heading=0),
        "raft_b": S(-10.56, 144.52, "Life raft", heading=0),
        "raft_c": S(-10.52, 144.76, "Life raft", heading=0),
    },
    units=[
        # The anchor: replaced by the player's first ship. Unnamed - the
        # builder refuses a name on a generated anchor.
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "hobart", variant="Variant3",
          weapons="Tight"),
        # The Ship's Flight slot a bought Seahawk fills. No trigger names it.
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight", alt=500,
          weapons="Tight"),
        # Not a Steel Highway hull: any of that convoy's four can be lost
        # the day before, and a page or a mission never names a losable hull
        # as alive. Coral Provider is the same ship, and the same hull, that
        # brings the dry stores to the Lifeline three weeks later.
        U("neutral", "auxilliary-merchant-pack", "ran_ms_super_p", "assist",
          name="MV Gulf Trader", weapons="Hold"),
        U("neutral", "re-power-resupply", "civ_ms_amra", "assist",
          name="MV Coral Provider"),
        # Across the box, towards the detachment's line of search - but
        # snorkelling, not deep: the play test of 18 Oct 2026 found this
        # mission and Steel Highway the same hunt with the same boat. Here
        # the boat is a different one (Contact CHARLIE), shallow and slow,
        # a radar problem where Steel Highway's 039B is a sonar one.
        U("red", "plan-submarines", "plan_ss_type_039c", "sub",
          name="Contact CHARLIE", depth="periscope",
          route=[(-10.6, 144.6, "periscope")], telegraph=1),
        U("neutral", "_vanilla", "all_life_raft", "raft_a", name="Kerema Trader raft 1"),
        U("neutral", "_vanilla", "all_life_raft", "raft_b", name="Kerema Trader raft 2"),
        U("neutral", "_vanilla", "all_life_raft", "raft_c", name="Kerema Trader raft 3"),
    ],
))

# =============================================================================
# THE SIDE OPERATIONS (18 Oct 2026; docs/campaigns/side-operations.md)
#
# Six more optionals on four themes: arms runners and privately escorted
# armed merchants (O5 Paper Trail -> SW04 and O6), air defence (O8 Bomber
# Stream, O10 Ballistic Shield) and major assault (O7 Second Ring -> O10,
# O9 Viper Zero -> SW10). O6 sails the player's detachment; the rest are
# somebody else's operation and bring their own fixed force, as O2 does.
# The pool is thin round Tanimbar, Kai and Biak, so each is proved against
# the coastline (geo/banda_theatre_coast.json) instead: geography="coast".
# Their table rows (SCHEDULE, WINDOWS, TIMEOUTS, RESOLVERS, SLOTS, ROLES,
# VARIABLES) sit with the others below.
# =============================================================================

MISSIONS.append(dict(
    group="optional", num="O5", key="Paper Trail",
    place="Banda approaches, north of Tanimbar", expires_after="Rig Seventeen",
    geography="coast",
    intro="Optional. A Meridian-escorted merchant is going to hand something over "
          "north of Tanimbar. Two uncrewed boats can get close enough to see to "
          "whom; the patrol ship must not be seen.",
    special=(
        "Optional operation. HMAS Eyre with an RAN uncrewed surface vessel and one lent by "
        "the US Navy: your task group remains on the Coral Sea passage. Identify the ship "
        "that receives the Meridian merchant's cargo. What she is tells The Quiet Passenger "
        "and the next convoy which lane to watch. Closes when Rig Seventeen is complete."
    ),
    sender="Commodore Alex Mercer; Lieutenant Commander Dana Whitlock, RAN uncrewed "
           "systems, for the boats",
    intent=("This is a week before anyone is allowed to shoot, and I want it to "
            "stay that way. The merchant has an escort and the escort has a "
            "radar. Keep Eyre over its horizon and let the boats do the "
            "looking: they are small, fast and nobody's sailors. Put a name on "
            "whoever takes the cargo and a boat inside three miles of the "
            "handover so we have it on camera. Nobody fires at anything."),
    date=(2028, 10, 21), time=(10, 40), sea=3, clouds="Scattered_1", wind="SE",
    difficulty=2, minutes=100, centre=(-6.85, 132.20),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "BANDA APPROACHES, NORTH OF TANIMBAR, 1040. MV Kota Meridian, a logistics "
            "merchant under a Meridian escort boat, has been working north from the Arafura "
            "since dawn. Signals intelligence expects a handover to a second ship somewhere "
            "north of the Tanimbar group this afternoon, and three ships are waiting there: "
            "two Indonesian traders and a trawler, any of which could be the receiver.\\n\\n"
            "HMAS Eyre has two uncrewed boats in company. KRAKEN 1 is the RAN's own K5, three "
            "months in service; CORSAIR 41 is a Saronic Corsair the US Navy lent the RAN for "
            "the fortnight. Both are unarmed, both are quick, and neither has anyone aboard "
            "to lose.\\n\\nIdentify the receiver and put a boat within three miles of the "
            "handover. The escort boat is weapons tight; so are you. Keep Eyre out of its "
            "sight if you can: a Meridian report naming an Australian warship off Tanimbar "
            "is a story Canberra does not want this week."
        )),
    forces=(
        "HMAS Eyre with KRAKEN 1 (RAN) and CORSAIR 41 (US Navy, on loan). Opposing, neither "
        "of them firing: MV Kota Meridian, one Meridian escort boat and the receiver, which "
        "is one of three ships at the handover. Neutral: lane traffic."
    ),
    objectives=[
        ("Trail", "Identify the receiver, then put a boat within three miles of the "
                  "handover", "30,-25,Fail,Main"),
        ("Unseen", "Keep HMAS Eyre unidentified by Meridian", "10,-10,Complete"),
        ("Restraint", "Do not fire on the merchant", "10,-20,Complete"),
        ("Traffic", "Harm no lane traffic", "0,-25,Complete"),
    ],
    victory=dict(kind="arrive", station="scouts", at=(-6.70, 132.05), radius=3,
                 min_units=1, objective="Trail",
                 after=dict(kind="classify", units="receiver", min_units=1,
                            sets="O5ReceiverNamed",
                            intel=(
                                "KRAKEN 1 / CORSAIR 41: Receiver identified, KM Sinar Harapan, "
                                "Indonesian flag, Meridian charter. Her owners run two more "
                                "coasters on the Seram passage. Hold a boat within three miles"
                                " of the handover until the camera has it."
                            ))),
    declares=["O5ReceiverNamed"],
    neutral_objective="Traffic",
    win=(
        "The receiver has a name and the handover is on camera. The intelligence cell has the "
        "Seram passage route, and nothing was fired by anyone."
    ),
    lose=(
        "The handover happened and nobody can say to whom. Whatever Kota Meridian carried is "
        "somewhere in the Banda Sea."
    ),
    stations={
        # Eyre south-east of the handover and 18 NM from the merchant's
        # escort, over its radar horizon; the boats 8 NM ahead of her; the
        # merchant coming up from the Arafura; the three waiting ships at
        # the handover.
        "patrol": S(-7.05, 132.20, "HMAS Eyre", heading=330),
        "scouts": S(-6.98, 132.15, "Uncrewed boats", heading=330),
        "merchant": S(-6.95, 132.45, "Logistics merchant", heading=300),
        "escort": S(-6.92, 132.42, "Meridian escort boat", heading=300),
        "receiver": S(-6.68, 132.10, "Waiting ship", heading=120),
        "waiting": S(-6.71, 132.03, "Waiting ships", heading=120),
        "lane": S(-6.85, 131.80, "Lane traffic", heading=80),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_opv_arafura", "patrol", variant="Variant2",
          weapons="Tight"),
        U("blue", "anduril-maritime-drones", "usn_usv_k5_kraken", "scouts",
          name="KRAKEN 1 (RAN)", nation="Australia", weapons="Hold"),
        U("blue", "saronic-corsair-asv", "usn_asv_saronic_corsair_scout", "scouts",
          name="CORSAIR 41 (USN, on loan)", weapons="Hold"),
        U("red", "re-power-resupply", "civ_ms_freighter_d", "merchant",
          name="MV Kota Meridian", nation="Panama", weapons="Hold",
          route=[(-6.70, 132.12, 0)], telegraph=2),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "escort",
          name="Meridian Escort 11", nation="Panama", weapons="Tight",
          route=[(-6.74, 132.16, 0)], telegraph=2),
        U("red", "_vanilla", "civ_ms_encounter", "receiver", name="KM Sinar Harapan",
          nation="Indonesia", weapons="Hold"),
        U("neutral", "_vanilla", "civ_ms_encounter", "waiting", name="KM Tual Jaya",
          nation="Indonesia"),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "waiting",
          name="Banda trawler Bintang Timur", nation="Indonesia"),
        U("neutral", "re-power-resupply", "civ_ms_freighter_a", "lane",
          name="MV Saumlaki Trader", route=[(-6.60, 132.60, 0)], telegraph=3),
    ],
))
MISSIONS.append(dict(
    group="optional", num="O6", key="The Second Convoy",
    place="Banda Sea, between Tanimbar and Kai", expires_after="Blind Horizon",
    geography="coast",
    intro="Optional. The day after Weapons Free, a second Meridian convoy is "
          "running dark for Biak with an armed merchant, a decoy and two boats "
          "round it. Stop the cargo before it reaches the Banda Sea.",
    special=(
        "Optional operation. Select a detachment from the ships Weapons Free left you, with an "
        "embarked helicopter if assigned. Stop two cargo ships bound for the Biak enclave "
        "before they enter the Banda Sea. The request closes when Blind Horizon is complete."
    ),
    sender="Commodore Alex Mercer",
    intent=("They have read yesterday the way we have: the rules changed and they "
            "are moving everything they can before we use them. Two cargo ships "
            "with the enclave's next month in them, an armed merchant riding "
            "shotgun, two boats out front, and something with a lot of radars "
            "on it that wants to be mistaken for a frigate. The cargo is the "
            "target. Find out which hull is which before you spend a missile, "
            "and leave the fishermen out of it."),
    date=(2028, 11, 3), time=(5, 40), sea=3, clouds="Scattered_2", wind="SE",
    difficulty=3, minutes=110, centre=(-6.55, 132.30),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "BANDA SEA APPROACHES, 0540, between the Tanimbar and Kai groups. A Meridian "
            "convoy left the Arafura last night with its transponders off and is going north "
            "for the Banda Sea and Biak: two cargo ships, the armed merchant MV Meridian "
            "Vigilant with a 57 mm gun, two fast attack craft ahead and a trawler astern. A "
            "sixth hull is radiating like a frigate and is almost certainly not one: the "
            "same trick Meridian Assurance played on the eighteenth of October.\\n\\n"
            "Weapons Free has held for a day. The cargo ships are lawful targets under the "
            "new rules; the Indonesian fishing boats and the tanker going south are not. Your"
            " detachment is south-west of the convoy, forty miles off, with the Seahawk if "
            "you embarked one.\\n\\nStop both cargo ships before they reach the Banda Sea "
            "entrance. The boats will come for you when they see you, the armed merchant will"
            " fight, and the trawler astern is the one that sank a fishing boat off Dobo last"
            " week with something that was not a gun."
        )),
    forces=(
        "Your detachment, and its Seahawk if one is embarked. Opposing: two cargo ships, the "
        "armed merchant Meridian Vigilant, a radar decoy, two Peykaap fast attack craft and an "
        "armed trawler. Neutral: two Indonesian fishing boats and a southbound tanker."
    ),
    objectives=[
        ("Convoy", "Stop both cargo ships before they reach the Banda Sea",
         "35,-35,Fail,Main"),
        ("Vigilant", "Sink the armed merchant Meridian Vigilant", "10,0,None"),
        ("Decoy", "Classify the radar decoy", "10,0,None"),
        ("Flagship", "Bring your lead ship out", "10,-15,Complete"),
        ("Traffic", "Harm no fishing boat or tanker", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["cargo"], min_units=2, objective="Convoy"),
    fatal=[F("Convoy", ["escort"])],
    denied=[dict(units=["cargo"], at=(-6.05, 132.20), radius=8, objective="Convoy",
                 message=(
                     "ESCORT WATCH: A cargo ship is into the Banda Sea and under Indonesian "
                     "archipelagic rules, where we do not follow without Jakarta. The enclave "
                     "gets its month."
                 ))],
    neutral_objective="Traffic",
    # Paper Trail's receiver was the Seram passage's charterer, and her
    # owners' paperwork named both cargo ships: they start classified.
    reveal_if=[dict(variable="O5ReceiverNamed", units=["cargo"], level="Classify",
                    intel=(
                        "INTELLIGENCE CELL: The charter papers taken off KM Sinar Harapan's "
                        "owners name both cargo ships, MV Ocean Pearl and MV Golden Wren. Both "
                        "are on your plot, classified. The rest of the convoy is yours to sort."
                    ))],
    win=(
        "Both cargo ships are stopped short of the Banda Sea. What the enclave was waiting for "
        "is on the bottom between Tanimbar and Kai."
    ),
    lose=(
        "A cargo ship is through, or the detachment's lead ship is lost. The enclave will be "
        "fighting with this month's stores after all."
    ),
    stations={
        # The detachment 40 NM south-west of the convoy, north of the
        # Tanimbar group; the convoy on its way north-west for the Banda
        # entrance, its escorts round it; the traffic across its track.
        "escort": S(-6.95, 132.00, "Detachment", heading=40),
        "flight": S(-6.93, 132.02, "Ship's flight", heading=40, alt=500),
        "cargo": S(-6.40, 132.55, "Convoy", heading=315),
        "guard": S(-6.36, 132.48, "Armed merchant", heading=315),
        "boats": S(-6.28, 132.42, "Fast attack craft", heading=315),
        "decoy": S(-6.48, 132.68, "Radiating hull", heading=315),
        "trawler": S(-6.56, 132.62, "Trawler astern", heading=315),
        "fishing": S(-6.22, 132.12, "Fishing boats", heading=90),
        "tanker": S(-6.30, 132.75, "Tanker", heading=200),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant8"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight", alt=500),
        U("red", "re-power-resupply", "civ_ms_andizhan", "cargo", name="MV Ocean Pearl",
          nation="Panama", weapons="Hold", route=[(-6.05, 132.20, 0)], telegraph=3),
        U("red", "re-power-resupply", "civ_ms_freighter_a", "cargo", name="MV Golden Wren",
          nation="Panama", weapons="Hold", route=[(-6.05, 132.20, 0)], telegraph=3),
        U("red", "re-power-resupply", "wp_ms_andizhan_armed", "guard",
          name="MV Meridian Vigilant", nation="Panama",
          route=[(-6.10, 132.15, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "boats", name="Meridian Escort 21",
          nation="Panama", route=[(-6.10, 132.10, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "boats", name="Meridian Escort 22",
          nation="Panama", route=[(-6.10, 132.10, 0)], telegraph=3),
        U("red", "_vanilla", "wp_ms_mercur_decoy", "decoy", name="MV Meridian Assurance II",
          nation="Panama", weapons="Hold", route=[(-6.15, 132.30, 0)], telegraph=3),
        # Her tube is off until the convoy is half-way to the Banda entrance,
        # about minute 45, and live from then on.
        U("red", "project-2498-zyetseth", "civ_fv_okean_surprise", "trawler",
          name="FV Sea Lantern", nation="Panama", weapons="Hold", arm=45,
          route=[(-6.35, 132.40, 0), (-6.10, 132.25, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_fishingboat_a", "fishing",
          name="KM Bintang Laut", route=[(-6.25, 132.45, 0)], telegraph=1),
        U("neutral", "_vanilla", "civ_fv_fishingboat_b", "fishing",
          name="KM Sinar Kei", route=[(-6.30, 132.35, 0)], telegraph=1),
        U("neutral", "_vanilla", "civ_ms_ritina", "tanker", name="MT Arafura Dawn",
          route=[(-6.85, 132.45, 0)], telegraph=3),
    ],
))
MISSIONS.append(dict(
    group="optional", num="O7", key="Second Ring",
    place="The Biak enclave", expires_after="Common Sea",
    geography="coast",
    intro="Optional. The Open Door went through the enclave's first belt. In "
          "three nights Russia has put a newer one round the field. Take its "
          "radars down before the enclave fires anything else south.",
    special=(
        "Optional operation. A US and RAAF strike package: two B-52H with ARRW, an RAAF "
        "Growler pair, two F-15EX and a Wedgetail. Your task group is not committed. Destroy "
        "the new belt's two engagement radars; with them gone, the enclave's launchers have "
        "no cover when Ballistic Shield is flown. Closes when Common Sea is complete."
    ),
    sender="Wing Commander Daniel Ward, Air Component, RAAF Tindal; Colonel Dale "
           "Rourke, USAF, for the bombers",
    intent=("The Open Door got the relief through and cost them a battery. They "
            "have replaced it with better: an S-350 and an S-300PMU2 under a "
            "Nebo-U, and a Buk-M3 for the low end. Everything the enclave "
            "launches south from here on flies under that umbrella. Take the "
            "two engagement radars and the launchers are blind; take the "
            "Iskander while you are there and nobody will complain. The "
            "bombers are borrowed from Guam and I want them back."),
    date=(2028, 11, 14), time=(4, 10), sea=2, clouds="Scattered_1", wind="NW",
    difficulty=4, minutes=90, centre=(-2.60, 136.30),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "THE BIAK ENCLAVE, 0410. Since The Open Door the enclave has had three nights "
            "of Russian transports. Imagery shows an S-350 Vityaz battery with its 50N6 "
            "radar west of the field, an S-300PMU2 launcher with its 30N6E2 to the east, a "
            "Buk-M3 on the northern ridge and a Nebo-U early-warning radar on the coast "
            "above them all. An Iskander-M launcher arrived last night.\\n\\nThe package is"
            " two hundred miles south over New Guinea: DOOM 41 and 42, B-52H out of Tindal "
            "with ARRW; GRIZZLY 31 and 32, RAAF Growlers with AGM-88G; EAGLE II 21 and 22 "
            "as escort; and WEDGETAIL 04 for the picture. The S-300 reaches a hundred miles "
            "and the S-350 sixty-five; stay outside both until the Growlers have a fix.\\n\\n"
            "The win is the two engagement radars. Two J-16s are on the enclave field and "
            "will be up within ten minutes of the first emission. A relief ship is in the "
            "anchorage south of the field: she is not a target, and neither is the town."
        )),
    forces=(
        "Two B-52H with ARRW, two RAAF EA-18G, two F-15EX, an E-7A Wedgetail. Opposing: an "
        "S-350 battery (50N6 radar and a launcher), an S-300PMU2 (30N6E2 and a launcher), a "
        "Buk-M3, a Nebo-U radar, an Iskander-M launcher and two J-16. "
        "Neutral: a relief ship in the anchorage."
    ),
    objectives=[
        ("Ring", "Destroy the S-350's 50N6 radar and the S-300's 30N6E2",
         "35,-35,Fail,Main"),
        ("Buk", "Destroy the Buk-M3", "10,0,None"),
        ("Nebo", "Destroy the Nebo-U radar", "5,0,None"),
        ("Iskander", "Destroy the Iskander-M launcher", "10,0,None"),
        ("Bombers", "Lose neither B-52", "10,-20,Complete"),
        ("Relief", "Harm no relief shipping", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["s350#1", "s300#1"], min_units=2,
                 objective="Ring", sets="O7RingDown"),
    declares=["O7RingDown"],
    neutral_objective="Relief",
    win=(
        "Both engagement radars are burning. The belt round the enclave is launchers and "
        "nothing to aim them with, and the bombers are on their way home."
    ),
    lose=(
        "The belt still stands, or a bomber did not come back. Whatever the enclave sends "
        "south next week will fly under it."
    ),
    stations={
        # The package two hundred miles south of the field, over New Guinea;
        # the belt on Biak round the enclave field (SW08's), each system on
        # its own site and its launchers within reach of their radar.
        "bombers": S(-4.20, 137.00, "Bomber stream", heading=330, alt=30000),
        "growlers": S(-3.90, 136.60, "Growlers", heading=350, alt=25000),
        "eagles": S(-3.80, 136.40, "Escort", heading=350, alt=30000),
        "wedgetail": S(-5.20, 136.00, "AEW orbit", heading=90, alt=32000),
        "s350": dict(S(-1.10, 135.90, "S-350 battery"), coastal=True),
        "s300": dict(S(-1.15, 136.15, "S-300PMU2"), coastal=True),
        "buk": dict(S(-1.05, 135.95, "Buk-M3"), coastal=True),
        "nebo": dict(S(-0.95, 136.00, "Nebo-U"), coastal=True),
        "tel": dict(S(-1.12, 136.10, "Iskander-M"), coastal=True),
        "enclave": S(-1.25, 136.30, "Enclave fighters", heading=180, alt=25000),
        "relief": S(-1.22, 136.00, "Relief ship", heading=90),
        "tindal": S(-14.521, 132.378, "RAAF Base Tindal"),
        # Where the fighters recover: Prasetyo's strip in the Kai group, as
        # in The Open Door.
        "strip": dict(S(-5.6614, 132.7314, "Forward strip, Kai group"), coastal=True),
    },
    units=[
        U("blue", "b-52h", "dts_b-52h", "bombers", name="Doom 41", loadout="Strike183",
          alt=30000),
        U("blue", "b-52h", "dts_b-52h", "bombers", name="Doom 42", loadout="Strike183",
          alt=30000),
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_ea-18g", "growlers", squadron="Squadron6",
          name="Grizzly 31", loadout="SEST_SEAD120D", alt=25000),
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_ea-18g", "growlers", squadron="Squadron6",
          name="Grizzly 32", loadout="SEST_SEAD120D", alt=25000),
        U("blue", "SEST_F-15EX_Revamp", "usaf_f-15ex_SEII", "eagles", name="Eagle II 21",
          loadout="AirToAir", alt=30000),
        U("blue", "SEST_F-15EX_Revamp", "usaf_f-15ex_SEII", "eagles", name="Eagle II 22",
          loadout="AirToAir", alt=30000),
        U("blue", "euromod-ran", "E7A_Wedgetail", "wedgetail", name="Wedgetail 04",
          alt=32000, weapons="Hold",
          route=[(-5.20, 136.00, 32000), (-5.00, 137.20, 32000)], loop=True),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_tindal", "tindal",
          name="RAAF Base Tindal", nation="australia", weapons="Hold"),
        U("blue", "_vanilla", "airfield_small_1", "strip", name="Langgur forward strip",
          weapons="Hold", air_group=LANGGUR_AIR_GROUP),
        # Each launcher stands with its radar: the S-350's needs the 50N6
        # within 7 NM, the S-300's its 30N6E2 within a mile. The radar is
        # each station's first unit (#1). Radars count as combat units, so
        # the strike role's eight is two radars, three launchers, the Buk
        # and the two fighters.
        U("red", "s-350-vityaz", "ru_50n6", "s350", name="50N6 radar"),
        U("red", "s-350-vityaz", "ru_vityaz-lr_tel", "s350", name="Vityaz launcher 1"),
        U("red", "the-redfor-mod", "wp_tombstone", "s300", name="30N6E2 radar"),
        U("red", "the-redfor-mod", "wp_kraz_tel", "s300", name="S-300 launcher"),
        U("red", "the-redfor-mod", "wp_buk-m3", "buk", name="Buk-M3 TELAR"),
        # The radar set's 17 Nov 2026 update replaced wp_nebou with wp_55zh6,
        # the 55Zh6-1 Nebo-UE.
        U("red", "the-redfor-mod", "wp_55zh6", "nebo", name="Nebo-UE radar"),
        U("red", "the-redfor-mod", "wp_iskander_m", "tel", name="Iskander-M launcher"),
        U("red", "j-16-multirole", "plaaf_j16", "enclave", name="Enclave 21",
          loadout="AirToAir", alt=25000, route=[(-2.00, 136.40, 30000)], enter=10),
        U("red", "j-16-multirole", "plaaf_j16", "enclave", name="Enclave 22",
          loadout="AirToAir", alt=25000, route=[(-2.00, 136.40, 30000)], enter=10),
        U("neutral", "_vanilla", "civ_ms_encounter", "relief", name="MV Kasih Papua (relief)"),
    ],
))
MISSIONS.append(dict(
    group="optional", num="O8", key="Bomber Stream",
    place="Timor Sea, north-west of Darwin", expires_after="Common Sea",
    geography="coast",
    intro="Optional. Four H-6K are coming down the Timor Sea for the ships "
          "forming at Darwin. Get them before they are close enough to fire.",
    special=(
        "Optional operation. RAAF fighters out of Tindal and Darwin, a USAF F-22 pair, a "
        "Wedgetail and a KC-30A. Your task group is not committed. Shoot down the raid before"
        " it reaches YJ-12 range of the Darwin anchorage. Closes when Common Sea is complete."
    ),
    sender="Wing Commander Daniel Ward, Air Component, RAAF Tindal",
    intent=("Four bombers and two escorts, and the bombers are carrying YJ-12 for "
            "the ships at Darwin, which is everything we have assembled for the "
            "Common Sea convoy. A YJ-12 has two hundred and seventy miles in it; "
            "they will want to be a lot closer than that before they trust a "
            "track. Kill the bombers before they get there and the escorts if "
            "they let you. There is an airliner on the Denpasar track in the "
            "middle of it, and she is the one thing out there you may not shoot."),
    date=(2028, 11, 15), time=(21, 30), sea=3, clouds="Broken_2", wind="NW",
    difficulty=4, minutes=60, centre=(-10.20, 129.20),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "TIMOR SEA, 2130. Wedgetail 02 has a raid out of the north-west: four H-6K and "
            "two J-16, three hundred and forty miles from Darwin and closing at four hundred "
            "and forty knots. Signals say YJ-12. The target is the anchorage, where the ships"
            " for the Common Sea convoy are forming.\\n\\nTaipan 11 to 14, No. 75 Squadron "
            "F-35As with AIM-260, are on CAP a hundred and forty miles out; Raptor 31 and 32,"
            " USAF F-22s out of Tindal, are behind them. Dragon 41, a KC-30A, is south of the "
            "CAP. The bombers' own radar will not give them a track on the anchorage until "
            "they are inside two hundred miles, and that is the line.\\n\\nShoot down at "
            "least three of the four before any of them reaches it. Darwin-Denpasar 112 is "
            "on her normal track and has been told nothing; she will cross the raid's path. "
            "Identify before you fire."
        )),
    forces=(
        "Four RAAF F-35A, two USAF F-22, an E-7A Wedgetail and a KC-30A, out of Tindal and "
        "Darwin; two merchants at the Darwin anchorage. Opposing: four H-6K with YJ-12 and two "
        "J-16. Neutral: an airliner on the Darwin-Denpasar track."
    ),
    objectives=[
        ("Raid", "Shoot down three of the four bombers before they reach launch range",
         "35,-35,Fail,Main"),
        ("Escorts", "Shoot down both J-16s", "10,0,None"),
        ("Fighters", "Lose no fighter", "10,-15,Complete"),
        ("Anchorage", "Lose no ship at Darwin", "10,-20,Complete"),
        ("Airliner", "Harm no civil aircraft", "0,-40,Complete"),
    ],
    victory=dict(kind="destroy", stations=["raid"], min_units=3, objective="Raid"),
    denied=[dict(units=["raid"], at=(-12.33, 130.74), radius=200, objective="Raid",
                 message=(
                     "WEDGETAIL 02: A bomber is inside two hundred miles of the anchorage and "
                     "her radar has the ships. Missiles away. The raid is through the line."
                 ))],
    neutral_objective="Airliner",
    win=(
        "The raid is broken short of the line. What is left of it is turning north, and the "
        "anchorage did not see a missile."
    ),
    lose=(
        "The bombers reached launch range, or the fighters paid too much to stop them. The "
        "Common Sea convoy is counting what it has left."
    ),
    stations={
        # The raid 340 NM north-west of the anchorage on the line to it; the
        # F-35As 140 NM down that line, inside AIM-260 reach of it but over
        # 128 NM from the J-16s' PL-15s; the F-22s behind them; Wedgetail
        # and the tanker south of the CAP; the airliner crossing.
        "raid": S(-7.60, 127.60, "Raid", heading=145, alt=28000),
        "escort": S(-7.70, 127.75, "Escort", heading=145, alt=32000),
        "cap": S(-9.56, 128.89, "F-35A CAP", heading=325, alt=35000),
        "raptors": S(-10.04, 129.22, "F-22 pair", heading=325, alt=40000),
        "wedgetail": S(-11.00, 129.80, "AEW orbit", heading=60, alt=32000),
        "tanker": S(-11.30, 130.20, "Tanker track", heading=60, alt=26000),
        "airway": S(-11.05, 130.40, "Darwin-Denpasar", heading=290, alt=37000),
        "anchorage": S(-12.33, 130.74, "Darwin anchorage", heading=0),
        "darwin": S(-12.409, 130.8665, "RAAF Base Darwin"),
        "tindal": S(-14.521, 132.378, "RAAF Base Tindal"),
    },
    units=[
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron3",
          name="Taipan 11", loadout="Intercept260Stealth", alt=35000),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron3",
          name="Taipan 12", loadout="Intercept260Stealth", alt=35000),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron3",
          name="Taipan 13", loadout="Intercept260Stealth", alt=35000),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron3",
          name="Taipan 14", loadout="Intercept260Stealth", alt=35000),
        U("blue", "f-22", "usaf_f-22_s6", "raptors", name="Raptor 31",
          loadout="AirToAirIntercept", alt=40000),
        U("blue", "f-22", "usaf_f-22_s6", "raptors", name="Raptor 32",
          loadout="AirToAirIntercept", alt=40000),
        U("blue", "euromod-ran", "E7A_Wedgetail", "wedgetail", name="Wedgetail 02",
          alt=32000, weapons="Hold",
          route=[(-11.00, 129.80, 32000), (-10.60, 130.60, 32000)], loop=True),
        U("blue", "french-air-force", "aus_a330_mrtt", "tanker", name="Dragon 41",
          alt=26000, weapons="Hold",
          route=[(-11.30, 130.20, 26000), (-10.90, 130.90, 26000)], loop=True),
        U("blue", "auxilliary-merchant-pack", "ran_ms_antares", "anchorage",
          name="MV Timor Provider", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_freighter_a", "anchorage",
          name="MV Arnhem Trader"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "darwin",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_tindal", "tindal",
          name="RAAF Base Tindal", nation="australia", weapons="Hold"),
        U("red", "plaaf-aircraft-pack", "plaaf_h-6k_late", "raid", name="Badger 51",
          loadout="AntiShip", alt=28000, route=[(-12.33, 130.74, 28000)], telegraph=3),
        U("red", "plaaf-aircraft-pack", "plaaf_h-6k_late", "raid", name="Badger 52",
          loadout="AntiShip", alt=28000, route=[(-12.33, 130.74, 28000)], telegraph=3),
        U("red", "plaaf-aircraft-pack", "plaaf_h-6k_late", "raid", name="Badger 53",
          loadout="AntiShip", alt=28000, route=[(-12.33, 130.74, 28000)], telegraph=3),
        U("red", "plaaf-aircraft-pack", "plaaf_h-6k_late", "raid", name="Badger 54",
          loadout="AntiShip", alt=28000, route=[(-12.33, 130.74, 28000)], telegraph=3),
        U("red", "j-16-multirole", "plaaf_j16", "escort", name="Escort 31",
          loadout="AirToAir", alt=32000, route=[(-11.00, 130.00, 32000)], telegraph=3),
        U("red", "j-16-multirole", "plaaf_j16", "escort", name="Escort 32",
          loadout="AirToAir", alt=32000, route=[(-11.00, 130.00, 32000)], telegraph=3),
        U("neutral", "civil-aircraft-airbus", "civ_a330", "airway",
          name="Darwin-Denpasar 112", airway=(-8.75, 115.17)),  # Denpasar
    ],
))
MISSIONS.append(dict(
    group="optional", num="O9", key="Viper Zero",
    place="Banda Sea, south of Seram", expires_after="Common Sea",
    geography="coast",
    intro="Optional. A PLAN amphibious group is closing on the Japanese "
          "helicopter destroyer coming south for Common Sea. Four F-2As and an "
          "EC-2 have one sortie to stop it.",
    special=(
        "Optional operation. A Japanese air sortie: four JASDF F-2A out of Langgur with ASM-3 "
        "and an EC-2 stand-off jammer. Your task group is not committed. Sink the group's two "
        "warships before they reach JS Hyuga. What the EC-2 learns about the rest of the "
        "group goes into Common Sea's picture. Closes when Common Sea is complete."
    ),
    sender="Commodore Alex Mercer; Colonel Kenji Arai, JASDF, Langgur detachment",
    intent=("Tokyo's rules: the F-2As go because Hyuga is threatened, and only "
            "at the ships that threaten her. That is the Type 054A and the 056A "
            "with the landing ship. Arai has four aircraft and four missiles "
            "each, and the EC-2 to blind the frigate's radar while they run in. "
            "Sink the two warships; the landing ship is a bonus, and I would "
            "rather nobody chases it into Seram's waters."),
    date=(2028, 11, 17), time=(6, 50), sea=3, clouds="Scattered_2", wind="E",
    difficulty=3, minutes=75, centre=(-4.70, 129.60),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "BANDA SEA, SOUTH OF SERAM, 0650. JS Hyuga and JS Asahi are coming south out of "
            "the Manipa Strait for the Kai Islands and Common Sea. A hundred and fifteen miles "
            "east of them, a PLAN group is closing at eighteen knots: a Type 054A, a Type 056A "
            "and the Type 071 Changbai Shan, which has been carrying stores for the Biak "
            "enclave. The 054A's YJ-83A reaches eighty-five miles, and she is closing on Hyuga"
            " to use it.\\n\\nVIPER 51 to 54, JASDF F-2As from the Langgur detachment, are "
            "airborne with four ASM-3 each. JAMMER 71, an EC-2 of the Electronic Warfare "
            "Operations Group, is on station south of the group to jam the frigate's search "
            "and fire-control radars while they run in.\\n\\nSink the 054A and the 056A. The "
            "Japanese ships are weapons tight under their own rules and will defend "
            "themselves. A Pelni ferry and Banda fishing boats are in the same water."
        )),
    forces=(
        "Four JASDF F-2A with ASM-3 and an EC-2 jammer; JS Hyuga with her SH-60K and JS Asahi."
        " Opposing: a Type 054A, a Type 056A and the Type 071 Changbai Shan. Neutral: a Pelni"
        " ferry and fishing boats."
    ),
    objectives=[
        ("Group", "Sink the Type 054A and the Type 056A", "35,-35,Fail,Main"),
        ("Hyuga", "JS Hyuga is not hit", "15,-30,Complete"),
        ("Lander", "Sink the Type 071", "10,0,None"),
        ("Vipers", "Lose no F-2A", "10,-15,Complete"),
        ("Traffic", "Harm no ferry or fishing boat", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["sag#1", "sag#2"], min_units=2,
                 objective="Group", sets="O9GroupStruck"),
    declares=["O9GroupStruck"],
    neutral_objective="Traffic",
    win=(
        "Both warships are sinking and Changbai Shan has turned north. Hyuga comes south "
        "untouched, and the EC-2 has every emitter the group had on tape."
    ),
    lose=(
        "The group is still between Hyuga and the Kai Islands, or Hyuga has been hit. Tokyo "
        "will reconsider how far south its ships come."
    ),
    stations={
        # The Japanese pair out of the Manipa Strait 115 NM west of the
        # group; the group closing them from the east; the F-2As 105 NM
        # from it, inside ASM-3 reach (161) and outside HQ-16C (46); the
        # EC-2 south of the group, inside its 450 km jammer; the Kai strip.
        "jmsdf": S(-4.60, 127.90, "Japanese group", heading=110),
        "helo": S(-4.58, 127.95, "Hyuga's flight", heading=110, alt=1500),
        "sag": S(-4.30, 129.80, "PLAN group", heading=255),
        "lander": S(-4.25, 129.95, "Type 071", heading=255),
        "vipers": S(-5.00, 131.40, "Viper flight", heading=290, alt=20000),
        "jammer": S(-5.40, 130.60, "EC-2 orbit", heading=270, alt=32000),
        "ferry": S(-4.90, 128.60, "Pelni ferry", heading=80),
        "fishing": S(-4.45, 129.20, "Fishing boats", heading=200),
        "strip": dict(S(-5.6614, 132.7314, "Forward strip, Kai group"), coastal=True),
        "darwin": S(-12.409, 130.8665, "RAAF Base Darwin"),
    },
    units=[
        U("blue", "jmsdf-hyuga-class", "jmsdf_ddh_hyuga", "jmsdf", variant="Variant1",
          name="JS Hyuga (DDH-181)", weapons="Tight", route=[(-5.00, 129.20, 0)],
          telegraph=3),
        U("blue", "euromod-jmsdf", "jmsdf_dd_asahi", "jmsdf", name="JS Asahi (DD-119)",
          weapons="Tight", route=[(-5.00, 129.20, 0)], telegraph=3),
        U("blue", "euromod-jmsdf", "jmsdf_sh-60k", "helo", name="Hyuga Flight",
          alt=1500, weapons="Tight"),
        U("blue", "f-2a-viper-zero", "jp_f-2a_late", "vipers", name="Viper 51",
          loadout="AntiShip", alt=20000),
        U("blue", "f-2a-viper-zero", "jp_f-2a_late", "vipers", name="Viper 52",
          loadout="AntiShip", alt=20000),
        U("blue", "f-2a-viper-zero", "jp_f-2a_late", "vipers", name="Viper 53",
          loadout="AntiShip", alt=20000),
        U("blue", "f-2a-viper-zero", "jp_f-2a_late", "vipers", name="Viper 54",
          loadout="AntiShip", alt=20000),
        U("blue", "ec-2-stand-off-jammer", "jasdf_ec-2", "jammer", squadron="Squadron2",
          name="Jammer 71", alt=32000, weapons="Hold",
          route=[(-5.40, 130.60, 32000), (-5.10, 129.60, 32000)], loop=True),
        U("blue", "_vanilla", "airfield_small_1", "strip", name="Langgur forward strip",
          weapons="Hold", air_group=LANGGUR_AIR_GROUP),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "darwin",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "sag", variant="Variant7",
          name="Huaibei (516)", route=[(-4.55, 128.40, 0)], telegraph=3),
        U("red", "modern-plan-systems", "plan_type_056a", "sag", variant="Variant1",
          name="Huangshi (502)", route=[(-4.55, 128.40, 0)], telegraph=3),
        U("red", "type-071-lpd", "plan_lpd_type_071", "lander", variant="Variant3",
          name="Changbai Shan (989)", route=[(-4.50, 128.50, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_ms_roro_b", "ferry", name="KM Sirimau (Pelni)",
          route=[(-4.60, 129.90, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_fishingboat_a", "fishing",
          name="KM Mina Banda", route=[(-4.60, 129.10, 0)], telegraph=1),
        U("neutral", "_vanilla", "civ_fv_fishingboat_b", "fishing",
          name="KM Pala Jaya", route=[(-4.35, 129.30, 0)], telegraph=1),
    ],
))
MISSIONS.append(dict(
    group="optional", num="O10", key="Ballistic Shield",
    place="Kai Islands and the Biak enclave", expires_after="Fujian's Shadow",
    geography="coast",
    intro="Optional. The enclave has moved ballistic missiles onto Biak and "
          "Langgur is the strip in range. Hold it under THAAD, Patriot and "
          "Steelfin while two F-15EX hunt the launchers.",
    special=(
        "Optional operation. The coalition air-defence group at Langgur (THAAD, Patriot and a "
        "US Steelfin battery), two F-15EX with ARRW and a Triton. Your task group is not "
        "committed. Destroy three of the five launchers on Biak and keep the strip working. "
        "If Second Ring took the belt down, the launchers have no cover. Closes when Fujian's "
        "Shadow is complete."
    ),
    sender="Wing Commander Daniel Ward, Air Component, RAAF Tindal; Captain Ratna "
           "Prasetyo, Indonesian Navy (TNI-AL), for the strip",
    intent=("Five launchers on the Biak pads: two Fattah-1, a Fattah-2, an Emad "
            "and a Shahed 238 battery, and Langgur is three hundred and forty "
            "miles away, which is in range of all of them. The batteries hold "
            "the strip; the F-15EXs go for the launchers as soon as the Triton "
            "finds them. Each ballistic launcher has one round. The longer they "
            "stand, the more of them get to use it. Prasetyo's people are on "
            "that strip; so are the fuel bladders The Open Door flew on."),
    date=(2028, 11, 21), time=(3, 50), sea=2, clouds="Clear", wind="SE",
    difficulty=4, minutes=70, centre=(-3.40, 134.40),
    blue_nation="Australia", red_nation="China",
    brief=(
        (
            "KAI ISLANDS, 0350. Last night's imagery shows the enclave's new pads on Biak: "
            "two Fattah-1 launchers, a Fattah-2, an Emad and a Shahed 238 battery with eight "
            "jet drones. Everything on them reaches Langgur. A Tu-214R has flown the same "
            "track south towards the Kai group three nights running; tonight it will be "
            "looking for the batteries.\\n\\nOn Kai Kecil: a THAAD launcher with its AN/TPY-2,"
            " a Patriot PAC-3 launcher with its radar, and a US Army Steelfin battery, the "
            "first of its kind deployed outside a range. EAGLE II 31 and 32 are up out of "
            "Langgur with ARRW and SENTRY 05, an RAAF Triton, is off Biak to find the pads "
            "for them.\\n\\nDestroy three of the five launchers and keep the strip in action."
            " If Second Ring took down the S-350 and S-300 radars on the fourteenth, the "
            "pads have no cover; if it did not, the S-350 is still over them. Tual's ferry "
            "and its fishing boats are out tonight."
        )),
    forces=(
        "THAAD with AN/TPY-2, Patriot PAC-3 with AN/MPQ-65, a Steelfin battery, the Langgur "
        "strip; two F-15EX with ARRW and an RAAF Triton. Opposing: two Fattah-1, a Fattah-2 "
        "and an Emad launcher, a Shahed 238 battery, a Tu-214R, and the S-350 if Second Ring "
        "did not take it down. Neutral: the Tual ferry and fishing boats."
    ),
    objectives=[
        ("Pads", "Destroy three of the five launchers on Biak", "35,-35,Fail,Main"),
        ("Strip", "Keep the Langgur strip in action", "20,-40,Complete"),
        ("Radar", "Lose nothing of the THAAD battery", "10,-15,Complete"),
        ("Coot", "Shoot down the Tu-214R", "5,0,None"),
        ("Traffic", "Harm no ferry or fishing boat", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["pads"], min_units=3, objective="Pads"),
    fatal=[F("Strip", ["strip"])],
    neutral_objective="Traffic",
    win=(
        "Three of the launchers are burning on Biak and the strip is still turning aircraft "
        "round. Whatever is left on the pads has to come out of hiding to fire."
    ),
    lose=(
        "The strip is out of action, or the launchers are still standing. Langgur will not "
        "be anybody's alternate this week."
    ),
    stations={
        # The air-defence group inland on Kai Kecil, south of the strip
        # (SW08's Langgur, as in Weather Alternate); the pads inland on
        # Biak, 340 NM north-east; the S-350 where Second Ring found it.
        "strip": dict(S(-5.6614, 132.7314, "Forward strip, Kai group"), coastal=True),
        "battery": dict(S(-5.77, 132.73, "THAAD"), coastal=True),
        "patriot": dict(S(-5.83, 132.72, "Patriot"), coastal=True),
        "steelfin": dict(S(-5.79, 132.76, "Steelfin battery"), coastal=True),
        "eagles": S(-5.20, 133.20, "Eagle II flight", heading=30, alt=30000),
        "sentry": S(-2.40, 135.00, "Triton orbit", heading=60, alt=50000),
        "pads": dict(S(-1.05, 136.02, "Launch pads"), coastal=True),
        "s350": dict(S(-1.10, 135.90, "S-350 battery"), coastal=True),
        "coot": S(-2.20, 134.80, "Tu-214R track", heading=200, alt=34000),
        "ferry": S(-5.55, 132.90, "Tual ferry", heading=160),
        "fishing": S(-5.50, 132.60, "Fishing boats", heading=270),
        "darwin": S(-12.409, 130.8665, "RAAF Base Darwin"),
    },
    units=[
        U("blue", "_vanilla", "airfield_small_1", "strip", name="Langgur forward strip",
          weapons="Hold", air_group=LANGGUR_AIR_GROUP),
        U("blue", "thaad", "thaad_tel", "battery", name="THAAD launcher"),
        U("blue", "thaad", "wp_an_tpy_2", "battery", name="AN/TPY-2"),
        U("blue", "sam-pack", "usa_pac-3_launcher", "patriot", variant="Variant1",
          name="Patriot PAC-3 launcher"),
        U("blue", "sam-pack", "usa_an_mpq-65_radar", "patriot", variant="Variant1",
          name="AN/MPQ-65"),
        U("blue", "steelfin", "usa_steelfin_launcher", "steelfin", name="Steelfin battery"),
        U("blue", "SEST_F-15EX_Revamp", "usaf_f-15ex_SEII", "eagles", name="Eagle II 31",
          loadout="Strike183", alt=30000),
        U("blue", "SEST_F-15EX_Revamp", "usaf_f-15ex_SEII", "eagles", name="Eagle II 32",
          loadout="Strike183", alt=30000),
        U("blue", "SEST_ADF_Persistent_ISR", "raaf_mq-4c_triton", "sentry",
          name="Sentry 05", alt=50000, weapons="Hold",
          route=[(-2.40, 135.00, 50000), (-2.00, 135.60, 50000)], loop=True),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_darwin", "darwin",
          name="RAAF Base Darwin", nation="australia", weapons="Hold"),
        U("red", "fattah-1", "wp_fattah1_tel", "pads", name="Fattah-1 launcher A"),
        U("red", "fattah-1", "wp_fattah1_tel", "pads", name="Fattah-1 launcher B"),
        U("red", "fattah-2", "wp_fattah2_tel", "pads", name="Fattah-2 launcher"),
        U("red", "emad-iran-bm", "wp_emad_tel", "pads", name="Emad launcher"),
        U("red", "iran-shahed-238", "wp_shahed238_launcher", "pads", name="Shahed 238 battery"),
        # Second Ring's promise: with the belt's radars gone on the
        # fourteenth (O7RingDown) the pads stand without cover.
        U("red", "s-350-vityaz", "ru_50n6", "s350", name="50N6 radar",
          spawn_if=("O7RingDown", "IsFalse")),
        U("red", "s-350-vityaz", "ru_vityaz-lr_tel", "s350", name="Vityaz launcher",
          spawn_if=("O7RingDown", "IsFalse")),
        U("red", "tu-214r-family", "msdvd_tu-214r", "coot", name="Coot-A 91",
          alt=34000, weapons="Hold", enter=5,
          route=[(-4.60, 133.40, 34000), (-3.60, 134.20, 34000)], loop=True),
        U("neutral", "_vanilla", "civ_ms_roro_b", "ferry", name="KM Tual Express",
          # The straight south-east leg crossed Kai Besar. Keep the ferry
          # in the passage, then take her into open water south of Kai.
          route=[(-5.70, 132.88, 0), (-5.80, 132.84, 0),
                 (-5.90, 132.82, 0), (-6.08, 132.82, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_fishingboat_a", "fishing", name="KM Kei Besar",
          route=[(-5.40, 132.50, 0)], telegraph=1),
    ],
))

# =============================================================================
# THE SIX-WEEK CALENDAR AND THE REQUISITION ALLOCATIONS
#
# Dates and completion points come from the bible's chapter table and its
# mainline allocation table; they are applied here rather than repeated inside
# twenty mission dicts, so the schedule can be read as a schedule.
#
# service=True marks a mission the player reaches through a service window:
# repair and a free scheduled rearm are offered before it. Six of twelve is a
# first pass, not a measured pacing decision.
#
# generation="Generated" hands placement of the purchased force to the campaign.
# Every mission that deploys the task force now carries it: leaving it blank
# means the owned force never deploys, so a mission with an anchor and no
# Generated was asking the player to buy ships it would then ignore. The two
# air operations (SW07, SW08) and O2 stay authored, and O2 disables the
# builder the way the stock campaign's detached operations do. None of them
# names a hull the player can buy: SW07's picket is the unsold Arunta, not
# Perth, who can be lost three days earlier. O1 and C1 sail the player's
# ships - stock's 03B shape - because each follows a mission the player can
# lose hulls in by a day, and a detached cast there brought back a ship they
# had lost.
# =============================================================================

SCHEDULE = {
    # num: (date, completion points, service window, generation, anchor station)
    "01": ((2028, 10, 18), 100, False, "Generated", "warramunga"),
    "O1": ((2028, 10, 19), 50, False, "Generated", "patrol"),
    "O5": ((2028, 10, 21), 60, False, None, "patrol"),
    "02": ((2028, 10, 22), 140, False, "Generated", "escort"),
    "C1": ((2028, 10, 23), 0, False, "Generated", "hobart"),
    "O2": ((2028, 10, 24), 50, False, None, "patrol"),
    "03": ((2028, 10, 26), 120, True, "Generated", "escort"),
    "04": ((2028, 10, 30), 100, False, "Generated", "patrol"),
    "05": ((2028, 11, 2), 140, True, "Replaced", "warramunga"),
    "O6": ((2028, 11, 3), 60, False, "Generated", "escort"),
    "O3": ((2028, 11, 4), 60, False, "Generated", "escort"),
    "06": ((2028, 11, 6), 140, False, "Generated", "hobart"),
    "07": ((2028, 11, 9), 120, True, None, "picket"),
    "O4": ((2028, 11, 10), 50, False, "Generated", "escort"),
    "08": ((2028, 11, 13), 180, False, None, None),
    "O7": ((2028, 11, 14), 70, False, None, None),
    "O8": ((2028, 11, 15), 60, False, None, None),
    "O9": ((2028, 11, 17), 70, False, None, None),
    "09": ((2028, 11, 16), 160, True, "Generated", "escort"),
    "10": ((2028, 11, 20), 180, False, "Generated", "escort"),
    "O10": ((2028, 11, 21), 70, False, None, None),
    "11": ((2028, 11, 23), 200, True, "Generated", "escort"),
    "C2": ((2028, 11, 25), 30, False, "Generated", "escort"),
    "12": ((2028, 11, 28), 0, True, "Generated", "escort"),
}

for _m in MISSIONS:
    _s = SCHEDULE.get(_m["num"])
    if _s:
        _m["date"], _m["points"], _m["service"], _m["generation"], _m["anchor"] = _s

# Prologue, six situation reports and an epilogue: the eight story screens the
# bible's timeline calls for, one report closing each of the first five
# chapters and one before the last passage.
SITREPS = [
    ("24 October 2028", "Situation report 1", "The Arafura convoy is through",
     "THE ESCORT TASK IS FORMALISED",
     ["Warramunga's report of the Arafura rendezvous went to Canberra inside "
      "an hour and came back the next morning as a standing task. There is "
      "now an Australian maritime task group, it has a name, and it has an "
      "escort group forming around whichever hulls came back from the Gulf "
      "of Papua.",
      "Port Moresby's engineering plant is ashore. Commander Kila's message "
      "on arrival was three words long and is not printable in a family "
      "newspaper. The Pukpuk Treaty's access arrangements are being read "
      "carefully, "
      "by people who had not read them before, in three capitals.",
      "The Indonesian patrol vessel that challenged Meridian Safety Escort "
      "Seven on the eighteenth has been credited, publicly, by Jakarta. The "
      "escort has not been named in public. Meridian's statement calls the "
      "exchange of fire \"a misunderstanding at "
      "sea\" and announces expanded safety-escort coverage \"in response to "
      "client demand\".",
      "The task group's next request comes from Jakarta, for an offshore "
      "platform in the Timor Sea that armed Meridian contractors are "
      "holding."],
     "Rig Seventeen"),
    ("31 October 2028", "Situation report 2",
     "The supply network behind Meridian's hard-liners",
     "THE HARD-LINERS HAVE HELP",
     ["The Rig Seventeen crews are ashore in Darwin and Kupang. The "
      "low-profile "
      "craft tracked into the Banda approaches is in a shed with "
      "photographers around it, and what it was carrying matters less than "
      "where it was going: a Meridian terminal that had been declared closed "
      "for a month.",
      "Two of the hard-liners' supply routes now have names on a chart. The "
      "people running "
      "them do not. The Meridian duty controller net went off the air on "
      "Saturday and has not come back, which the intelligence staff regard as "
      "the most informative thing it has ever done.",
      "Meridian's board has issued a statement disowning \"unauthorised "
      "actions by a security subsidiary\". Its hard-line faction has issued "
      "nothing, holds a service platform and several logistics sites, and "
      "has not disarmed when told to. One airfield-and-port enclave, on Biak "
      "off Indonesian Papua, has not been recovered.",
      "The task group's next convoy sails Wednesday. Meridian Safety Escort "
      "Seven, which fired on the Indonesian patrol on the eighteenth, has "
      "been seen again, and it has not changed its ways."],
     "Weapons Free"),
    ("7 November 2028", "Situation report 3", "Overt attacks begin",
     "THIS IS NO LONGER DENIABLE",
     ["A Chinese Sovremenny-class destroyer fired on a protected convoy in "
      "daylight on the second, and a Royal Australian Navy warship answered. "
      "The recordings from "
      "three platforms are unambiguous and the diplomatic language changed "
      "the same afternoon. Nobody is calling it a misunderstanding.",
      "A Chinese naval task group has arrived in the northern approaches "
      "under what Beijing describes as a protection-and-evacuation mission, "
      "and has "
      "demanded that coalition patrols suspend. The demand has been declined. "
      "The force has not gone home. Commodore Mercer's assessment to "
      "Canberra, which has leaked in the way these things do, was one line: "
      "\"They can close the lane for a month. They cannot hold it for two.\"",
      "Growler and wider surveillance allocations were released to the task "
      "group this week. What this week has established, and what the "
      "ledger will record, is that damage and magazine expenditure are no "
      "longer things the force can simply absorb between operations.",
      "The next problem is not a ship. It is a tanker, and how many aircraft "
      "are depending on it at once."],
     "Long Way Home"),
    ("14 November 2028", "Situation report 4", "The corridor is open",
     "THE WINDOW HELD",
     ["The relief movement is out of the enclave. The first hundred people "
      "were on the ground at Tindal before the battery that covered the field "
      "had finished being surprised. The negotiation that follows starts from "
      "a better place than the one that would have followed a closed window, "
      "and the negotiators know it.",
      (
          "Port Moresby's engineers are bringing the delivered plant into service. Commander "
          "Kila reports that reliable power and medical stores remain the immediate priorities."
          " The task group's separate relief operations are being assessed on their own "
          "reports; a clear sea route does not mean every road is open."
      ),
      "Tanker hours, not hulls, were the limiting factor this week. Wing "
      "Commander Ward has said so in writing, twice, and will be saying it "
      "again.",
      "The task group's replenishment ship has been at sea for three weeks. "
      "HMAS Collins has been at sea for five. They are going to meet, and "
      "something is going to try to stop them."],
     "Southern Lifeline"),
    ("21 November 2028", "Situation report 5", "The route is sustained",
     "THE LIFELINE HOLDS",
     ["The service window in the rear area held. HMAS Collins, which needed "
      "it, is dived and heading for Stirling, and HMAS Stalwart, which gave "
      "it to her, still has enough in her tanks to do it again, which was "
      "the point.",
      (
          "The Japanese ASW detachment has supported the eastern Banda passage. The priority "
          "cargo reached the handover under a combined escort. Command is still accounting for "
          "the condition of the ships that made it through; completing the passage did not "
          "require every merchant or escort to return undamaged."
      ),
      "The Chinese carrier group, Fujian and Liaoning with their escorts, has "
      "moved south into the waters the corridor runs through, and the "
      "ceasefire talks that "
      "were supposed to open on Thursday have been moved to Friday to see what "
      "happens first. The Commodore's note to the force this morning did not "
      "mention the talks. It said: \"Keep the transports moving. Keep the "
      "high-value ship alive. Everything else is the enemy's problem.\"",
      "What the ledger says about the task group after five weeks, the ledger "
      "says. What it does not say is that the corridor closed. It did not."],
     "Fujian's Shadow"),
    ("27 November 2028", "Before the last passage", "An imperfect ceasefire",
     "ONE PASSAGE THAT MUST WORK",
     [(
         "The talks opened with the corridor open, which is the only reason they opened at all."
         " A ceasefire took effect at midnight. Not every Chinese group in the corridor has "
         "acknowledged it, and the one the intelligence staff are watching has not."
     ),
      "Coral Pioneer is at the head of the first convoy through. Her master "
      "has declined a replacement ship, a replacement crew and, in writing, a "
      "replacement master. She has a bearing running hot and a chief engineer "
      "who says it will hold if nobody asks him how.",
      "The escorts that will take her through are the escorts that are left. "
      "The ledger has the list. What the list does not record is that every "
      "name on it has done this before, in this water, against these people, "
      "and that the people on the other side know it.",
      "Everything the last six weeks were about is in tomorrow's passage."],
     "The First Ship Through"),
]

for _i, (_date, _title, _sub, _head, _body, _before) in enumerate(SITREPS, 1):
    EVENTS.insert(_i, dict(file=f"{_i:02d}_sitrep", before=_before,
                           title=f"{_title}\\n{_date}", sub=_sub,
                           dateline=f"{_date.upper()}  |  MARITIME BORDER COMMAND, DARWIN",
                           headline=_head, body=_body))


# The cast, in the forms they write in. A liaison officer sends a cable, a
# master keeps a log, an intelligence cell writes an INTSUM, an intercept is
# transcribed. Pacific Strike tells its story in at least ten such forms; this
# campaign told its own in one. Every person, company, hull and incident here
# is invented. No page names a ship the player could have lost as alive: where
# a loss is possible the page speaks of the class or the role.
DOCUMENTS = [
    dict(file="00b_meridian_intsum", before="Steel Highway", form="intsum",
         title="What we know about Meridian\\n19 October 2028",
         sub="Coalition Joint Intelligence summary",
         org="Coalition Joint Intelligence Centre, Darwin", ref="INTSUM 028-41",
         date="19 October 2028", subject="Meridian Maritime Group",
         body=[
             "1. Meridian Maritime Group is a freight, port-services and "
             "maritime-security network operating across the Arafura, Banda "
             "and northern Coral Sea approaches. It has grown in two years from "
             "a terminal operator into the largest single router of commercial "
             "traffic in the region. Most of what it does is legal.",
             "2. Three components are relevant to the force:",
             "a. MERIDIAN LINES. Bulk carriers, coasters and one chartered "
             "ro-ro on published schedules. Assessed as ordinary commerce. NOT "
             "to be treated as hostile on the basis of flag or ownership.",
             "b. MERIDIAN SAFETY ESCORT SERVICES. Converted offshore supply "
             "vessels and at least two former naval hulls carrying armed "
             "boarding teams and military-grade communications. Assessed at "
             "five to eight vessels. Identification at range is NOT possible "
             "by silhouette: most are the same classes as the commercial "
             "fleet. Behaviour - loitering on a merchant track, challenging on "
             "VHF 16, closing to inspect - is the indicator.",
             "c. THE DUTY CONTROLLER NET. A commercial HF/VHF net that assigns "
             "rendezvous, \"inspection\" points and terminal slots. Traffic "
             "analysis indicates it has also been assigning movements to "
             "vessels that are not Meridian's. How it obtained their schedules "
             "is under investigation.",
             "3. Assessment. The incidents of the past three weeks - missed "
             "reporting windows, contradictory movement instructions, two "
             "ports' cargo records lost - are consistent with a single actor "
             "shaping traffic toward escorted groups and preferred terminals. "
             "Whether that actor is Meridian's board, a faction within it, or "
             "a client using it, is NOT established.",
             (
                 "4. Guidance to the force. Meridian Safety Escort Seven, which fired on the "
                 "Indonesian patrol on 18 October, passed for six hours as a commercial hull on"
                 " AIS and merchant reports. Judge a contact by its behaviour and emissions, not"
                 " its flag or owner."
             )],
         note=(
             "Ownership is not hostile intent. Confirm the contact and its actions.  - Cdre "
             "Mercer"
         )),
    dict(file="00c_santos_log", before="Steel Highway", form="log",
         title="Master's log, MV Coral Pioneer\\n18 October 2028",
         sub="Deck log extract, the morning of the rendezvous",
         ship="MV Coral Pioneer", master="L. Santos", date="18 October 2028",
         entries=[
             ("0412", (
                 "Main engine casualty: No. 2 turbocharger. Reduced to 6 kn. Informed convoy "
                 "commodore aboard MV Gove Trader and the Darwin reporting centre."
             )),
             ("0430", "Contact hailed us on Ch16 as \"Meridian Safety Escort "
                      "Seven\". Stated we were \"under safety inspection\" and "
                      "to heave to. Asked for authority. Was told it was "
                      "\"regional\". Declined."),
             ("0447", "Escort Seven closed to 2 cables. Armed party visible on "
                      "the bridge wing. Will miss 0500 rendezvous with relief "
                      "vessel."),
             ("0455", "Indonesian patrol vessel on the horizon to the north, "
                      "challenging Escort Seven on Ch16."),
             ("0503", "Gunfire, bearing north. Not at us. Crew mustered below."),
             ("0510", "Escort Seven broke off and stood north-east. Lost "
                      "visual in haze."),
             ("0540", "Warship on radar to the west, closing fast. Have "
                      "not raised her. Chief Engineer says we can make 8 kn if "
                      "nobody asks him how.")],
         note=(
             "Note for owners: I did not heave to. I will not heave to for anyone whose "
             "authority is \"regional\". If that is now company policy, the company can find "
             "another master. - L.S."
         )),
    dict(file="00d_kila_cable", before="Steel Highway", form="signal",
         title="Port Moresby request\\n21 October 2028",
         sub="Signal from the PNG Defence Force maritime liaison",
         header=[("FROM:", "CDR M. KILA, PNGDF MARITIME ELEMENT, PORT MORESBY"),
                 ("TO:", "COMAUSMARTG (CDRE MERCER)"),
                 ("DTG:", "210600Z OCT 28"), ("PREC:", "PRIORITY"),
                 ("SUBJ:", "PROTECTED DELIVERY, MORESBY")],
         body=[
             "1. PORT MORESBY GENERAL HOSPITAL IS ON GENERATOR. THE POWER "
             "PLANT THAT REPLACES IT IS IN MV KOKODA STAR. THE FUEL TO RUN THE "
             "GENERATOR UNTIL THEN IS IN MV LAE PROVIDER. THAT IS THE ORDER OF "
             "PRIORITY IF YOU HAVE TO CHOOSE, AND I AM TOLD YOU MAY HAVE TO.", "",
             "2. A SUBMARINE REPORT WAS PASSED TO US THIS MORNING FROM A "
             "FISHING VESSEL OFF THE TRACK. UNCONFIRMED. THE MASTERS HAVE BEEN "
             "TOLD. THEY WANT TO SAIL ANYWAY. I HAVE NOT ARGUED.", "",
             "3. WE CAN OFFER A PATROL BOAT AT THE ENTRANCE TO THE GULF OF "
             "PAPUA AND NOTHING FURTHER OUT. EVERYTHING BETWEEN THE ARAFURA "
             "AND THE GULF, TORRES STRAIT INCLUDED, IS YOURS.", "",
             "4. THIS REQUEST IS FOR ESCORT OF NAMED SHIPS ON A NAMED ROUTE. "
             "IT IS NOT AN INVITATION TO ANYTHING ELSE. PLEASE CONVEY THAT "
             "WHERE IT NEEDS CONVEYING.", "",
             "KILA"]),
    dict(file="01b_prasetyo_cable", before="Rig Seventeen", form="signal",
         title="Terms of assistance\\n25 October 2028",
         sub="Signal from the Indonesian naval liaison",
         header=[("FROM:", "CAPT R. PRASETYO, TNI-AL, LIAISON TO COMAUSMARTG"),
                 ("TO:", "COMAUSMARTG"), ("DTG:", "250400Z OCT 28"),
                 ("PREC:", "IMMEDIATE"),
                 ("SUBJ:", "RIG SEVENTEEN - TERMS OF ASSISTANCE")],
         body=[
             "1. THE PLATFORM IS IN INDONESIAN WATERS. THE REQUEST FOR "
             "ASSISTANCE IS FOR THE EVACUATION OF CIVILIAN CREW ONLY.", "",
             "2. AGREED: YOUR AIRCRAFT MAY OVERFLY THE PLATFORM AND LAND ON "
             "IT. YOUR SHIPS MAY OPERATE WITHIN THE BOX ON YOUR CHART. YOU MAY "
             "DEFEND YOUR AIRCRAFT AND THE PEOPLE THEY CARRY.", "",
             "3. NOT AGREED: ACTION AGAINST THE PLATFORM ITSELF. THERE ARE "
             "CONTRACTORS ON THE UPPER DECK WITH WEAPONS. THEY ARE, AS FAR AS "
             "WE KNOW, INDONESIAN NATIONALS EMPLOYED BY A MERIDIAN SUBSIDIARY. "
             "THEY ARE OUR PROBLEM, AFTERWARDS.", "",
             "4. A PATROL CRAFT IS CLOSING FROM THE NORTH. IT IS NOT OURS; WE "
             "BELIEVE IT IS A MERIDIAN ESCORT. WE HAVE ASKED IT TO STAND OFF. "
             "IT HAS NOT ANSWERED.", "",
             "5. I WILL BE ON THE FLAGSHIP'S BRIDGE FOR THE DURATION. IF THE "
             "TERMS ABOVE BECOME IMPOSSIBLE TO KEEP, I WOULD RATHER HEAR IT "
             "FROM YOU THAN READ IT.", "",
             "PRASETYO"]),
    dict(file="02b_meridian_intercept", before="Weapons Free",
         form="signal", strap="INTERCEPT",
         title="Intercept: Meridian net\\n1 November 2028",
         sub="Commercial HF, transcribed",
         header=[("NET:", "COMMERCIAL HF, 8291 KHZ"), ("DTG:", "010340Z NOV 28"),
                 ("NOTE:", "TRANSLATED / TRANSCRIBED. A: \"MERIDIAN CONTROL\". "
                           "B: \"ESCORT SEVEN\". PARTIAL.")],
         body=[
             "A:  Seven, Control. Your inspection point is confirmed for "
             "tomorrow. The group is four hulls plus one grey.",
             "B:  One grey. Say again the grey.",
             (
                 "A:  One warship. Same one as the eighteenth. You are to establish the "
                 "inspection and hold the group until the northern element is in position. Do "
                 "not engage the grey unless engaged."
             ),
             "B:  Control, Seven. The grey engaged the last time. It will do it again.",
             "A:  Then you will have been engaged. Control out.",
             "B:  [unreadable] ... eight minutes ... [unreadable]"],
         note=(
             "The 'northern element' is assessed as the Chinese surface group reported on 30 "
             "October: a Sovremenny-class destroyer and a Type 071 transport. Patrol reporting "
             "and satellite imagery support the group identification; its present course "
             "requires local confirmation. Speaker A's traffic pattern matches the Meridian "
             "duty controller, off the previous channel since 28 October. The net moved."
         )),
    dict(file="03b_ward_memo", before="Long Way Home", form="signal",
         title="Air component note\\n8 November 2028",
         sub="What tomorrow's flying programme actually costs",
         header=[("FROM:", "WGCDR D. WARD, AIR COMPONENT, RAAF TINDAL"),
                 ("TO:", "COMAUSMARTG"), ("DTG:", "080500Z NOV 28"),
                 ("SUBJ:", "TOMORROW'S FLYING PROGRAMME - WHAT IT COSTS")],
         body=[
             "1. YOU HAVE ONE TANKER IN THE NORTH. NOT ONE TANKER TYPE. ONE "
             "TANKER: TEXACO 41, THE RAAF KC-30A. EVERY SORTIE PAST DARWIN'S "
             "UNREFUELLED RADIUS TOMORROW IS PLANNED "
             "AROUND IT BEING WHERE IT SAYS IT WILL BE, WHEN IT SAYS.", "",
             "2. TOMORROW'S PACKAGE OVER THE ENCLAVE - TWO SUPER HORNETS AND "
             "A GROWLER - HAS NO WEATHER MARGIN. IF IT IS HELD UP, IT WILL "
             "NEED THE TANKER BEFORE IT CAN THINK ABOUT ANYTHING ELSE.", "",
             (
                 "3. THE RUSSIAN DETACHMENT'S MIG-31 SECTION AT BIAK IS ASSESSED TO KNOW THE "
                 "TANKER'S GENERAL OPERATING AREA FROM REPEATED FLIGHTS AND EMISSIONS. ITS "
                 "EXACT INFORMATION IS UNKNOWN. PROTECT THE TANKER TRACK AND EXPECT AN APPROACH"
                 " FROM THE ENCLAVE."
             ), "",
             (
                 "4. IF THE TANKER IS LOST, EVERY PACKAGE STILL AIRBORNE LOSES ITS FUEL AND THE "
                 "NEXT DAY'S SORTIES MUST BE REPLANNED. PROTECT IT. DO NOT ASSUME ANOTHER "
                 "AIRFRAME IS AVAILABLE TO REPLACE IT."
             ), "",
             (
                 "5. WEDGETAIL WILL PASS THE INTERCEPTOR PICTURE AS RADAR CONTACTS ARE ACQUIRED"
                 " AND CORRELATED. A LINK REPORT CARRIES THE OBSERVATION TIME AND SOURCE; CHECK"
                 " ITS AGE BEFORE ACTING. COVERAGE IS NOT A GUARANTEE OF DETECTION AT TAKEOFF. "
                 "WEDGETAIL PROVIDES WARNING; THE ESCORT AIRCRAFT MUST BREAK THE APPROACH."
             ), "",
             "WARD"]),
    dict(file="05b_opposing_intercept", before="Fujian's Shadow",
         form="signal", strap="INTERCEPT",
         title="Intercept: the Fujian group\\n22 November 2028",
         sub="Naval HF, partial decrypt, released to the force",
         header=[("NET:", "NAVAL HF, ENCRYPTED, PARTIAL DECRYPT"),
                 ("DTG:", "220110Z NOV 28"),
                 ("NOTE:", "TRANSLATED. SPEAKER: FUJIAN CARRIER GROUP COMMANDER, "
                           "TO FLEET HQ. ASSESSED AUTHENTIC.")],
         body=[
             "... the escorts are worn and the air wing has flown for nineteen "
             "days. I am not asking to withdraw. I am stating what the group "
             "can do. It can close the corridor for the period of the "
             "ceasefire talks. It cannot hold it against a determined passage "
             "and preserve "
             "itself, and I will not be the officer who lost the carrier to "
             "prove a point that a signature would have proved.", "",
             "The coalition force is smaller than it was. It is also better at "
             "this than it was. Their escorts do not chase. Their aircraft do "
             "not come out to fight us where we are strong. They protect the "
             "transports and they let us come to them, and every time we do "
             "we spend fuel we cannot replace here.", "",
             "Request guidance on whether the closure is to be enforced "
             "against the passage expected on the twenty-third. If so I will "
             "enforce it. If the settlement is to be signed regardless, I "
             "request the order to withdraw before I am given the order to "
             "withdraw damaged ..."],
         note=(
             "The commander's estimate is consistent with recent imagery and intercepted naval "
             "traffic placing FUJIAN and LIAONING in the Banda approaches. Those reports "
             "establish a last observed area, not a current launch position. Ford's aircraft "
             "must update it. The passage on 23 November is assessed as likely to be contested "
             "by a commander who would rather withdraw intact."
         )),
    dict(file="06b_santos_log", before="The First Ship Through", form="log",
         title="Master's log, MV Coral Pioneer\\n27 November 2028",
         sub="Deck log extract, the night before the passage",
         ship="MV Coral Pioneer", master="L. Santos", date="27 November 2028",
         entries=[
             ("1800", (
                 "Convoy conference aboard the escort flagship by boat. Told the ceasefire took"
                 " effect at 0000 and \"not everyone has acknowledged\". Asked what that meant "
                 "for us. Was told: \"Sail as planned.\""
             )),
             ("1830", (
                 "Chief Engineer reports No. 2 bearing at 71 degrees C and rising slowly. "
                 "Requests maximum 9 kn; 12 kn not advised. Commodore informed. Convoy speed "
                 "set to 9 kn."
             )),
             ("1900", "Crew briefed. Nobody asked to be relieved. Two asked "
                      "whether Escort Seven, the Meridian ship that ordered us "
                      "to heave to on 18 Oct, is out there. I said I did not "
                      "know. That is true."),
             ("2200", "Convoy formed, waiting for first light. Escorts on both "
                      "beams and one ahead. Sea state 2. Six weeks ago, in this "
                      "same water, a man with a \"regional\" authority told me "
                      "to heave to.")],
         note=(
             (
                 "Before the passage. On 18 October we refused Meridian's inspection. The "
                 "escorts made it possible to keep sailing afterwards. Other crews are using "
                 "the route behind us. That is what tomorrow's convoy must preserve.  - L.S."
             )
         )),
]

# Hang each document before its mission, AFTER the sitrep that closes the
# chapter (a chapter's closing report reads first; the cable that opens the
# next operation reads after it). _spine() keeps EVENTS order for pages that
# share a mission, so the order here is the order the player reads them.
for _doc in DOCUMENTS:
    _pos = max((i for i, e in enumerate(EVENTS[:-1])
                if e.get("before") == _doc["before"]), default=None)
    if _pos is None:
        # no sitrep before that mission: insert before the first event that
        # is hung on a LATER mission, keeping calendar order
        _later = [i for i, e in enumerate(EVENTS[1:-1], 1)
                  if e.get("before") and e["before"] != _doc["before"]]
        _pos = len(EVENTS) - 2
    EVENTS.insert(_pos + 1, _doc)


# =============================================================================
# OBJECTIVES, WINDOWS AND GEOMETRY
#
# Three tables the review of f3e2a783 forced into existence. Each fixes a class
# of defect that no gate in the build could see:
#
# RESOLVERS  every objective now names the predicate that completes or fails
#            it. Twenty objective ids used to resolve to nothing at all: the
#            player was told to keep the Triton flying, and losing it changed
#            no score, no message and no outcome. "victory" means the main
#            trigger completes it; "neutral" means the neutral-loss trigger
#            fails it; everything else gets a trigger of its own.
#
# WINDOWS    purchases, repair and rearm are three separate permissions, and
#            the campaign opens them at the points the design says rather than
#            everywhere at once. Air tasking rows are what connect a purchased
#            aircraft to a mission slot; without them the roster sells
#            fighters that no mission can deploy.
#
# ARRIVALS   an arrival box that a 13-knot merchant cannot reach in 75 minutes
#            is not an objective, and one the search helicopter starts inside
#            is not either. Both shipped. The builder now refuses both.
# =============================================================================

# A flight row's last field is a list of ACCEPTABLE LOADOUT NAMES, and the
# names have to be the ones the winning files actually declare. The stock
# 1985 vocabulary does not survive the mod collection: the Super Hornet's
# fits are MurderHornetCAP and friends, and the Growler's is SEST_SEAD120D
# (the US Navy Growler off Ford flies its own SEAD). Rows written against
# AirToAir/SEAD would have quietly excluded the two aircraft the roster
# sells for exactly those jobs. Checked against the winning files, not
# assumed from the stock campaign.
#
# The speculative fits are deliberately absent: the F-35A's Malice424 and
# Intercept260*, and the Growler's SEST_MaliceNGJ, belong to Future Front.
# So do the older Growler fits on usn_ea-18g - MurderHornetSEADHeavy,
# MurderHornetSEADHeavyTanks, MurderHornetLightsOut and SEST_NGJLongRange all
# hang the AIM-260 on the fuselage seats, and the rows used to offer three of
# them. The conventional Growler choices use AIM-120D with HARM, AARGM or
# AARGM-ER. Keep all three explicitly in both rows: automatic CAP widening
# correctly excludes anti-radiation stores, so it cannot add these EW escorts.
# Air-tasking rows. The role field is matched against the aircraft file's own
# top-level `Role=` line and the fit field against its `AvailableLoadouts`;
# build_pack.check_flights() proves every row against the roster before a
# campaign entry is written, which is how the three bugs below were found.
#
# All three fast jets declare `Fighter,Bomber,SEAD`, so no role token separates
# the Growler from the two fighters: a CAP flight can always draw one. Offering
# it nothing would be the worse answer, so the row carries its escort fit -
# AARGM-ER x2 and AIM-120D x2 - which is how a Growler flies with a CAP anyway.
GROWLER_CONVENTIONAL = "SEST_SEAD120D/SEST_SEAD88C/SEST_SEAD88E"
CAP = ("CAP|Combat Air Patrol|Fighter|2|"
       "AirToAir/AirToAirStealth/MurderHornetCAP/MurderHornetInterceptor/"
       + GROWLER_CONVENTIONAL)
# `Recon` and `AEW` are stock fit names carried by the P-3C and E-2C. The P-8
# offers only ASW and AntiShip, and the Triton declares no AvailableLoadouts
# line at all: it still matches the role filter, and whatever the engine gives
# a fitless airframe is its default - not a preset invented here to make a
# checker pass. The Wedgetail flies AEW: since MNO 1.2, E7A_Wedgetail is
# Euromod - Modern RAN's raaf_e-7a, whose one fit it is (the retired Pog Frog
# item declared none).
RECON = "Recon|Maritime Patrol|MPA/ASW/ESM/AEW|1|ASW/AntiShip/AEW"
# No helicopter declares a `Helicopter` role, which is very likely why the one
# stock helicopter tasking row is commented out in the shipped campaign. `SAR`
# is the only token the MH-60R declares that no other roster aircraft shares,
# so it is the filter; `ASW` would drag the P-8 in. This path is unverified.
# The fit list is a union across every airframe that can fill this flight,
# each of which flies the intersection. SW03's CH-53s used to need their own
# names here; they are granted outright now, so nothing that can take this
# slot flies a CH53SA* fit and advertising one would be an orphan name.
HELO = ("HeloRecon|Ship's Flight|SAR|1|"
        "ASW/ASWLongRange/ASWHunter/AntiShip/SEST_REDBACK")
STRIKE = ("Attack|Maritime Strike|Bomber/SEAD|2|"
          "Strike/StrikeLongRange/StrikePrecision/AntiShip/AntiShipHeavy/"
          "MurderHornetSEAD/MurderHornetAntiShip/" + GROWLER_CONVENTIONAL)
# Fujian's Shadow's Attack cockpit is the one Growler that is not the RAAF's:
# Ford's usn_ea-18g_2020, whose own SEAD fit hangs the AIM-120D. It matched
# the shared row only through SEST_NGJLongRange (AIM-260), so that window's
# row adds `SEAD`. Only that one: Southern Reach imports STRIKE and places no
# such Growler, and a fit nothing in the flight defines fails check_flights.
STRIKE_FORD = STRIKE + "/SEAD"
# There is no tanker row. `ui.ini` localises exactly six air-tasking roles -
# AirTaskingRole_SuCAP, _CAP, _Recon, _HeloRecon, _Attack and _AEW, lines
# 3032-3037 - and Tanker is not among them. A seventh label would be a role
# token invented here. The KC-46 and the KC-30A stay authored mission assets,
# which is what they already were; they are not sold as a taskable flight.

# The native build brief's service table, adopted as written. Purchases open
# at six scheduled points and close at SW04, SW06 and SW08 - the chapters
# where the player fights with what chapter's start gave them. SW10's rearm
# is the labelled scheduled fallback the brief permits until the conditional
# stores gate is demonstrated.
# The builder does not open on the whole roster. The force assembles in
# stages, so each purchase window names what is actually available then -
# rendered into TaskForceModeAllowedRosterUnits, which Pacific Strike uses
# eleven times for exactly this. The variants come from ROSTER, never restated.
# Until Weapons Free (owner's decision, 21 Oct 2026): from that window every
# force allocation offers the whole roster with the allied fleet
# (RESERVE_FLEET above). BUY_05 to BUY_12 stay as the story wrote them - what
# those windows sold until then, and what a build without RESERVE_FLEET
# would sell - and the notes on them below are the story's reasons.
ESCORTS = ["ran_ffh_anzac", "ran_opv_arafura", "ran_mh-60r"]
AIR_EARLY = ["usn_p8", "raaf_f-35a"]
AIR_LATE = ["usn_fa-18f_blk3", "E7A_Wedgetail", "usn_ea-18g",
            "raaf_mq-4c_triton"]
BUY_01 = ESCORTS
# The RAN's own roster sells no amphibious ship, submarine or tanker: each
# is a scripted theatre asset in the mission that needs it, and the reviewed
# build sold 1,100 points of hulls no mission could deploy and a KC-46 no
# field could receive. From window 05 the allied fleet sells them
# (RESERVE_FLEET above, 21 Oct 2026): carriers, amphibious and replenishment
# ships as hulls without aircraft, and allied aircraft only where a row here
# launches and recovers them. Until 20 Oct this said nothing allied was on
# sale, and until 21 Oct only allied escorts were. No submarine is, ever.
# The Growler goes on sale before the strike it exists for.
BUY_02 = ESCORTS + ["ran_ddg_hobart", "usn_p8"]
# The F-35A goes on sale where it first flies. Window 03 used to sell it,
# and neither Rig Seventeen (no tasking rows) nor The Quiet Passenger (Ship's
# Flight and patrol only) has a row a fighter can take: a jet bought there
# sat at Tindal for two operations until Weapons Free's strike row, and
# window 05 sells it anyway.
BUY_03 = BUY_02
BUY_05 = BUY_03 + ["raaf_f-35a", "usn_fa-18f_blk3", "E7A_Wedgetail", "usn_ea-18g"]
BUY_07 = BUY_05 + ["raaf_mq-4c_triton"]
BUY_09 = BUY_07
# The carrier action tasks fighters and strike aircraft only, so window 11
# sells no Seahawk, Wedgetail or Triton: none of them has a row in Fujian's
# Shadow, and window 12 sells all three for the finale that does. The P-8
# stays - its Bomber role and AntiShip fit take the Attack row.
BUY_11 = [u for u in BUY_09
          if u not in ("ran_mh-60r", "E7A_Wedgetail", "raaf_mq-4c_triton")]
# SW12 replaces aircraft and repairs hulls; it does not sell new ones. That
# was a comment above the window until the allowlist made it a rule, and the
# rule until 21 Oct 2026, when the window was opened with the rest from
# Weapons Free.
# The finale sells what its rows can fly - a CAP row for the fighters, the
# helicopter and patrol rows - and, after a fleet action that sails the whole
# force, a replacement hull or two. No Growler: there is no Attack row.
BUY_12 = ["usn_p8", "raaf_f-35a", "usn_fa-18f_blk3", "E7A_Wedgetail",
          "raaf_mq-4c_triton", "ran_mh-60r", "ran_opv_arafura", "ran_ffh_anzac"]

WINDOWS = {
    "01": dict(buy=True, situation=(
        "Assemble the escort force for the eighteenth. The Seahawk is not automatic: allocate "
        "an MH-60R here and assign it to Ship's Flight under Air Tasking, or the deck sails "
        "empty. Further force allocation is available before Steel Highway."
    ), allow=BUY_01, repair=True, rearm=True, flights=[HELO]),
    # A detachment of what White Water left, and a Ship's Flight row for the
    # Seahawk if one was bought. No builder, no repair: it is the next day.
    "O1": dict(flights=[HELO], detachment=True),
    "O2": dict(),
    "O5": dict(),
    "O7": dict(),
    "O8": dict(),
    "O9": dict(),
    "O10": dict(),
    "O3": dict(detachment=True),
    "O4": dict(detachment=True),
    "O6": dict(flights=[HELO], detachment=True),
    "C2": dict(detachment=True),
    "02": dict(buy=True, situation="Force allocation before Steel Highway. The next window is before Rig Seventeen.", allow=BUY_02, repair=True, rearm=True,
               flights=[HELO, RECON]),
    # A detachment of what Steel Highway left, with a Ship's Flight row.
    "C1": dict(flights=[HELO], detachment=True),
    # Both lifters are granted assets an objective names; nothing is free.
    "03": dict(buy=True, situation=(
        (
            "Force allocation before Rig Seventeen. The Quiet Passenger uses the aircraft "
            "already allocated; the next window is before Weapons Free, and that operation "
            "sails one ship."
        )
    ), allow=BUY_03, repair=True, rearm=True),
    # A detachment: nobody sails the whole force to walk one contact.
    "04": dict(flights=[HELO, RECON], detachment=True),
    # "alone": the player picks a detachment rather than sailing everything
    # they own into a mission written for one frigate.
    # The guide's one-ship pattern: Replaced generation plus a unit limit.
    "05": dict(buy=True, situation=(
        (
            "Force allocation before Weapons Free - one ship of your choosing sails it. This is"
            " the last window before Southern Lifeline: Blind Horizon uses the aircraft already"
            " allocated, and Long Way Home and The Open Door are flown with allocated aircraft."
        )
    ), allow=BUY_05, repair=True, rearm=True, flights=[HELO, STRIKE],
               max_units=1, unit_type="Vessel",
               detachment=True),
    "06": dict(flights=[CAP, RECON], airbase_prep=True),
    # Long Way Home has no air-tasking row. Every aircraft in it - the tanker,
    # both Raptors, both Rhinos - is named by an objective, and an objective
    # may not depend on a cockpit the player fills. The window still buys,
    # repairs and rearms; it just has nowhere to put a bought aeroplane.
    # No builder here: the mission places its aircraft and generates no
    # force, so a ship bought in this window could not appear in it. BUY_09
    # carries BUY_07's list, so nothing is lost - it is on sale one mission
    # later, where the purchase can sail.
    # A service window before a blank-generation operation: repair and rearm,
    # no airbase prep (nothing of the player's flies it).
    "07": dict(repair=True, rearm=True),
    # A supplied detached package (blank generation, the guide's "launch
    # as-is"): no rows, no slots, no airbase prep - the aircraft are the
    # mission's own and the player flies what is placed.
    "08": dict(),
    "09": dict(buy=True, situation=(
        "Force allocation before Southern Lifeline. There is no further force allocation before"
        " Common Sea, and its rearm depends on the service window; the next window is before "
        "Fujian's Shadow."
    ), allow=BUY_09, repair=True, rearm=True, flights=[HELO, RECON]),
    # No ordinary hull purchases and no paid repair; the rearm is the
    # scheduled fallback, not a proved conditional gate.
    # The F-2As are the detachment's own anti-ship sortie, not a CAP slot
    # for the player to fill.
    # The Japanese ASW pair are the detachment's own; the player's Seahawks
    # arrive with the ships they are assigned to. One patrol slot.
    "10": dict(rearm_if=("SW09ServiceHeld", "IsTrue"), flights=[RECON]),
    # Until 21 Oct 2026 this said only ships, fighters and strike aircraft
    # were offered here, which was BUY_11; the window offers the whole
    # roster now (RESERVE_FLEET), so it says what the carrier action tasks.
    "11": dict(buy=True, situation=(
        "Assemble and service the whole force before the carrier action. It tasks only "
        "ships, fighters and strike aircraft, the P-8 among them for its Harpoons: there is "
        "no patrol or ship's-flight tasking. Repairs and replacement allocations follow "
        "before The First Ship Through."
    ), allow=BUY_11, repair=True,
           rearm=True, flights=[CAP, STRIKE_FORD]),
    # Aircraft replacement and repair only: no new hulls, no general rearm.
    # The finale flies what it sells: a CAP row for the fighters (Darwin is
    # the placed field), the helicopter and patrol rows. Since 21 Oct 2026
    # the window offers the whole roster (RESERVE_FLEET), new hulls among
    # it, and no longer says "replacement aircraft and escorts".
    "12": dict(buy=True, situation=(
        "Final force allocation, with repairs where required. No ammunition resupply is "
        "available; plan the passage around the magazines remaining after the fleet action."
    ), allow=BUY_12, repair=True,
           flights=[HELO, RECON, CAP], airbase_prep=True),
}

TIMEOUTS = {
    "01": "{deadline_clock}, well after sunrise, and the merchants are still short "
          "of the Arafura. Whatever this was, it worked.",
    # Reached only once Meridian is out of the race: she is at the coaster
    # by 71 minutes otherwise.
    "O1": "Dark, and nobody alongside Torres Light. She drifts through the "
          "night with her recorder still aboard, and whoever reaches her "
          "first in the morning will read it.",
    "O2": "Kiwi 01 is at the end of her allocation with the coaster unnamed. "
          "Wellington's hours were spent and nothing came of them.",
    "O5": "{deadline_clock}, and the handover has happened somewhere among three "
          "ships nobody has named. Kota Meridian is going home empty.",
    "O7": "{deadline_clock}, and both engagement radars are still radiating. The "
          "package turns for home on its fuel, and the belt stays up.",
    "O8": "{deadline_clock}, and the raid is still in the air between the fighters and "
          "Darwin. The anchorage is putting to sea in the dark.",
    "O9": "{deadline_clock}, and the frigate is still afloat and closing. The F-2As are "
          "back at Langgur with nothing left, and Hyuga turns north for the strait.",
    "O10": "{deadline_clock}, and the pads on Biak are still standing. Whatever they have "
           "left will come south when they choose, not when we do.",
    "O3": "The join point is empty at the end of the window. The Korean "
          "detachment turns back for Surabaya, and the fortnight was spent on "
          "the approach.",
    "O4": "The light went with the bladders still short of Langgur. The Open "
          "Door has Texaco 52 but no second tanker to extend the support window.",
    "O6": "{deadline_clock}, and the cargo ships are still moving north in the dark "
          "with the armed merchant between you and them. They will be in the Banda "
          "Sea before the detachment can get a clean shot.",
    "C2": "Stuart is still short of the line at first light with a Kilo "
          "somewhere astern, and the tug from Darwin has nothing to meet.",
    "02": "The window at Moresby closed. The plant and the medical stores are "
          "still at sea and the wharf party has gone home.",
    "C1": "The drift box is open at the northern end and the weather is "
          "building. The rest of that crew stays missing.",
    "03": "The evacuation window expired with people still on the deck. There "
          "will not be another one this week.",
    "04": "The passenger is into the passage and gone. Whatever the route was, "
          "it still is.",
    "05": "The escort is still between the convoy and the corridor, and the "
          "convoy has turned back.",
    "06": "The passage window closed. The convoy is holding in open water "
          "inside somebody's launch basket.",
    "07": "The tanker never made the recovery line. Every sortie in the north "
          "tomorrow gets shorter.",
    "08": "The relief window expired. The next negotiation starts from a worse "
          "place than this one did.",
    "09": "{Deadline} minutes and the group is still in the area. Whatever "
          "crossed the hose, COLLINS goes home the long way on what she has, "
          "and STALWART is still up here when the next Flanker pair comes.",
    "10": "The handover time passed. The cargo is still in the corridor and the "
          "Japanese detachment is out of allocation.",
    "11": "The transports never cleared the approaches. The talks open on "
          "Friday with the corridor closed.",
    "12": "Darwin's approaches are empty at the deadline. The first ship "
          "through did not get through.",
    "D1": "The group is still west of the line. The corridor plans around a "
          "tank that does not refill.",
    "D2": "The visit was waved off. The deck kept cycling, but the commander is still on the beach and somebody will write a "
          "report about the afternoon the carriers stopped flying.",
    "D3": "The beach window closed. The distribution point never opened and the "
          "request for help goes elsewhere.",
    "D4": "Nautical twilight, and the auxiliary is still in the corridor at six knots "
          "with every coalition sensor in the Banda looking for her.",
    "D5": "The serial ran out of range time with pads still standing. The "
          "trials report will say so at length.",
    "D6": (
        "The strike has failed. Account for the surviving package and report the launcher "
        "threats that remain."
    ),
    "D7": "The exercise serial expired. The umpires have scored it against you.",
    "D8": "Dark, and the column is still short of the airhead with the ridge "
          "uncleared. The corridor goes back to flying.",
}

# Arrival boxes are authored as a BEARING (the direction the operation runs)
# and a radius. The builder solves the distance against where the units
# actually ended up after position snapping, so a box can be neither already
# occupied at spawn nor out of reach in the mission's own running time. Both
# shipped once as hand-written coordinates.
ARRIVALS = {
    "01": (52, 12),
    "02": (70, 12),
    "04": (-177, 12),
    "06": (-131, 12),
    # On the track from TEXACO's station to Darwin (202), where "going home"
    # and "reaching the recovery line" are the same thing. On 190 until
    # 23 Dec 2026 the circle lay 38 NM east of that track with no name on it.
    "07": (-158, 20),
    "O3": (90, 12),
    # O4 has an authored anchorage on the Langgur approach, not a box solved
    # along a bearing which can end on Kai Kecil. Its route is coast-checked.
    "C2": (160, 10),
    "10": (139, 12),
    "11": (138, 12),
    "12": (-142, 12),
    "D1": (85, 12),
    "D4": (135, 12),
}

RESOLVERS = {
    "01": {"Convoy": "victory", "Neutrals": "neutral",
           "Warramunga": ("protect", "warramunga"),
           "Identify": ("classify", "meridian#1", 1)},
    "O1": {"Search": "victory", "Traffic": "neutral",
           "Restraint": ("spare", "meridian")},
    "O2": {"Picture": "victory", "Traffic": "neutral",
           "Kiwi": ("protect", "kiwi"),
           "Drone": ("destroy", "spotter", 1)},
    "O5": {"Trail": "victory", "Traffic": "neutral",
           "Unseen": ("unseen", "patrol"),
           "Restraint": ("spare", "merchant")},
    "O7": {"Ring": "victory", "Relief": "neutral",
           "Buk": ("destroy", "buk", 1),
           "Nebo": ("destroy", "nebo", 1),
           "Iskander": ("destroy", "tel", 1),
           "Bombers": ("protect", "bombers")},
    "O8": {"Raid": "victory", "Airliner": "neutral",
           "Escorts": ("destroy", "escort", 2),
           "Fighters": ("protect", "cap"),
           "Anchorage": ("protect", "anchorage")},
    "O9": {"Group": "victory", "Traffic": "neutral",
           "Hyuga": ("protect", "jmsdf#1"),
           "Lander": ("destroy", "lander", 1),
           "Vipers": ("protect", "vipers")},
    "O10": {"Pads": "victory", "Traffic": "neutral",
            "Strip": ("protect", "strip"),
            "Radar": ("protect", "battery"),
            "Coot": ("destroy", "coot", 1)},
    "O3": {"Shield": "victory", "Traffic": "neutral",
           "Stores": ("protect", "rok#3")},
    "O4": {"Fuel": "victory", "Town": "neutral",
           "Site": ("destroy", "site", 1)},
    "O6": {"Convoy": "victory", "Traffic": "neutral",
           "Vigilant": ("destroy", "guard", 1),
           "Decoy": ("classify", "decoy", 1),
           "Flagship": ("protect", "escort")},
    "C2": {"Stuart": "victory", "Traffic": "neutral"},
    "02": {"Cargo": "victory", "Neutrals": "neutral",
           "Medical": ("protect", "convoy#1")},
    "C1": {"Survivors": "victory", "Assist": "neutral",
           "Contact": ("classify", "sub", 1),
           "Rafts": ("classify", ["raft_a", "raft_b", "raft_c"], 2)},
    "03": {"Evacuate": "victory", "Platform": "neutral",
           "Ships": ("protect", "amphib")},
    "04": {"Track": "victory", "Neutrals": "neutral",
           "Patrol": ("protect", "patrol"), "Seized": "victory"},
    "05": {"Escort": "victory", "Convoy": ("protect", "convoy", 2),
           # The NSM round the Anzac's deck launchers carry. Empty them and
           # the objective fails; come out with any left and it stands.
           "Magazine": ("ammo", "warramunga", "knm_nsm_1a")},
    "06": {"Convoy": "victory", "Picture": ("classify", "red_sag", 1),
           "Sentry": ("protect", "isr"), "Hobart": ("protect", "hobart"),
           "Airlift": ("classify", "red_lift", 1)},
    # protect, not survive: the first loss fails the objective. "Do not
    # trade the Raptors" used to pay in full after losing one.
    "07": {"Tanker": "victory", "Package": ("protect", "package"),
           "Raptors": ("protect", "cap")},
    "08": {"Window": "victory", "Town": "neutral",
           "Battery": ("destroy", "battery", 2)},
    "09": {"Service": "victory", "Collins": ("protect", "support#2"),
           "Supply": ("protect", "support#1")},
    "10": {"Cargo": "victory", "Allies": ("protect", "jmsdf"),
           "Submarine": ("classify", "red_sub", 1)},
    "11": {"Transports": "victory", "Ford": ("protect", "carrier#1"),
           "Strike": ("destroy", "red_strike", 1)},
    "12": {"Convoy": "victory", "Ceasefire": "neutral",
           "Escorts": ("protect", "escort")},
    "D1": {"Oiler": "victory", "Escorts": ("protect", "escort"),
           "Shadow": ("destroy", "red_air", 2)},
    "D2": {"Visit": "victory", "Cycle": ("protect", "carriers"),
           "Tanker": ("protect", "tanker"), "Neutrals": "neutral"},
    "D3": {"Relief": "victory", "Town": "neutral",
           "Group": ("protect", "group"),
           "Lift": ("arrive", "lift", (-0.5, 128.0), 5, 1)},
    "D4": {"Auxiliary": "victory", "Cruiser": ("protect", "escort#1"),
           "Traffic": "neutral",
           # Scored on the text: destroy anything of the coalition's and the
           # objective fails. It used to be "not all five fighters lost".
           "Restraint": ("spare", "red_sag", "red_air")},
    "D5": {"Pads": "victory", "Safety": "neutral",
           "Serial": ("destroy", "target", 1),
           "Battery": ("protect", "battery")},
    "D6": {"Stream": "victory", "Escort": ("protect", "escort"),
           "Sensor": ("protect", "sensor")},
    "D7": {"Serial": "victory", "Recovery": ("protect", "high"),
           "Umpire": ("spare", "tanker")},
    "D8": {"Column": "victory", "Village": "neutral",
           "Gunship": ("protect", "support"),
           "Lift": ("arrive", "lift", (-8.38, 140.35), 3, 1)},
}

for _m in MISSIONS:
    _n = _m["num"]
    _m["resolve"] = RESOLVERS[_n]
    _m["timeout"] = TIMEOUTS[_n]
    _m["window"] = WINDOWS.get(_n, {})
    if _n in ARRIVALS:
        _m["victory"]["bearing"], _m["victory"]["radius"] = ARRIVALS[_n]
        _m["victory"].pop("at", None)


# =============================================================================
# AIR TASKING, DEPTH AND ROUTES
#
# SLOTS  connects a purchased aircraft to a place in a mission. The roster
#        sells F-35s, Super Hornets, Growlers, P-8s, a Wedgetail and a Triton;
#        without a flight row and a matching mission slot, buying one
#        changed nothing, because every airborne unit was a fixed authored one.
#        The row is declared in WINDOWS, the slot is tagged here, and the role
#        must be one the row's filter accepts.
#
# DEPTHS  every submarine was emitted at 0 - on the surface. That is correct
#         for Collins alongside her tender in SW09 and wrong for a Type 039
#         that is supposed to be the reason the mission is hard.
#
# ROUTES  SW04's whole objective is a contact reaching a handover box, and
#         nothing in the file ever told it to go there. Waypoints are
#         (lat, lon, depth-or-altitude).
# =============================================================================

SLOTS = {
    # (mission, unit type): the air-tasking ROLE this aircraft's section fills.
    #
    # The slot INTEGER is not authored here. `TaskForceModeAirTaskingSlot` is
    # the ordinal of the row among the rows sharing its LABEL, not the row's
    # position in the list: Pacific Strike Mission26's third row is its FIRST
    # CAP row and both its sections carry Slot=1, while Mission29's third row
    # is its SECOND Recon row and carries Slot=2. No label repeats inside a
    # Southern Watch mission, so every ordinal here is 1 - which is exactly
    # why authoring the number by hand put 2s and 3s in eleven of them. The
    # builder derives it now.
    #
    # Nothing in here may be named by a trigger. A slot is a cockpit the
    # player's own aircraft fills, and no native mission binds an objective to
    # one: 20 slot-tagged sections in the shipped campaign, 0 trigger
    # references. Aircraft an objective depends on carry JOINS instead.
    ("01", "ran_mh-60r"): "HeloRecon", ("O1", "ran_mh-60r"): "HeloRecon",
    ("C1", "ran_mh-60r"): "HeloRecon",
    ("O6", "ran_mh-60r"): "HeloRecon",
    ("02", "ran_mh-60r"): "HeloRecon", ("02", "usn_p8"): "Recon",
    ("05", "raaf_f-35a"): "Attack",
    ("09", "usn_p8"): "Recon",
    ("10", "usn_p8"): "Recon",
    ("12", "ran_mh-60r"): "HeloRecon",
    ("04", "ran_mh-60r"): "HeloRecon", ("04", "usn_p8"): "Recon",
    ("05", "ran_mh-60r"): "HeloRecon",
    ("06", "raaf_f-35a"): "CAP", ("06", "E7A_Wedgetail"): "Recon",
    ("09", "ran_mh-60r"): "HeloRecon",
    ("11", "usn_f-35c"): "CAP", ("11", "usn_ea-18g_2020"): "Attack",
    ("12", "usn_p8"): "Recon", ("12", "raaf_f-35a"): "CAP",
}

# Aircraft the player is GIVEN for a mission, because an objective names them.
# `JoinTaskForce=True` with a `CampaignTag`: 04 Sunda Strait line 504, 08A
# Pathfinders line 531, four more in the shipped campaign. This is the native
# answer to "the mission depends on this exact aeroplane", and it is why SW06
# can make the Triton's survival the decision it is without the campaign
# having to sell the player a Triton first.
# JoinTaskForce is a GRANT: the guide says a surviving unit so tagged joins
# the player's roster at zero cost, as an unassigned air unit. Nothing in this
# campaign is meant to be given away - the P-8, the Triton, the Wedgetail,
# the CH-53s and the search helicopters are theatre contributions that fly
# the mission they are placed in - so no unit carries the tag. The reviewed
# build handed out six priced aircraft and two unpriced heavy-lift
# helicopters this way.
JOINS = set()



DEPTHS = {
    # Depth is a NAMED TOKEN, not feet. The native export uses low, shallow,
    # periscope, belowlayer and AboveLayer and never a number - an earlier pass
    # here wrote -400 and friends, which the game has no reason to understand.
    # Hunting boats sit below the layer, where a surface ship's sonar has to
    # work for its contact; the semi-submersible runs at periscope depth
    # because that is what it is.
    "plan_ss_type_039c": "belowlayer", "plan_ss_type_039": "belowlayer",
    "plan_ss_type_039b": "belowlayer",
    "plan_ss_kilo": "belowlayer", "wp_ssn_akula": "belowlayer",
    "plan_ssn_type_093b": "belowlayer", "usn_ssn_seawolf": "belowlayer",
    "_narco_narcosub_adv": "periscope",
    "civ_humpback": "shallow",
    "ran_ssg_collins": 0,                # surfaced alongside, deliberately
}

ROUTES = {
    # SW04's contact runs south out of the Seram passage for the handover box.
    # Its objective is that it gets there; an unrouted contact never would.
    ("04", "_narco_narcosub_adv"): [(-5.45, 130.19, "Periscope"),
                                    (-5.70, 130.18, "Periscope"),
                                    (-5.95, 130.17, "Periscope")],
}

for _m in MISSIONS:
    for _u in _m["units"]:
        _slot = SLOTS.get((_m["num"], _u["type"]))
        if _slot:
            _u["slot"] = _slot
        if (_m["num"], _u["type"]) in JOINS:
            _u["join"] = True
        if _u["type"] in DEPTHS:
            _u["depth"] = DEPTHS[_u["type"]]
        _route = ROUTES.get((_m["num"], _u["type"]))
        if _route:
            _u["route"] = _route


# =============================================================================
# THE ESCALATION CURVE
#
# Every mission declares its place in the shape of the campaign, and the
# builder enforces a red-combat budget per role. "Red combat" is counted from
# the game's own [AI] Role= classification, so an AEW aircraft, a transport,
# an airfield or a merchant decoy does not inflate the opposition: SW04 reads
# as five red units and is really three, and SW07 as four and is really two.
#
# Provisional assignment pending the pacing redesign.
# =============================================================================

ROLES = {
    "01": "opening", "O1": "patrol", "02": "logistics", "C1": "patrol",
    "03": "strike", "04": "recon", "05": "escort", "06": "recon",
    "07": "escort", "08": "strike", "09": "logistics", "10": "escort",
    # SW11 is the campaign's one fleet action. It qualifies now: a carrier
    # group with a proper screen and a submarine the player cannot watch while
    # watching the air picture.
    "11": "fleet", "12": "escort",
    "O2": "patrol", "O3": "escort", "O4": "logistics", "C2": "escort",
    "O6": "strike",
    "O5": "recon",
    "O7": "strike",
    "O8": "escort",
    "O9": "strike",
    "O10": "strike",
    "D1": "escort", "D2": "exercise", "D3": "logistics", "D4": "escort",
    "D5": "exercise", "D6": "strike", "D7": "exercise", "D8": "strike",
}

for _m in MISSIONS:
    _m["role"] = ROLES[_m["num"]]


# =============================================================================
# CONSEQUENCES FOR LOSING SUPPORT SHIPS
#
# Three tiers, kept apart on purpose.
#
# ENFORCED BY THE GAME. The campaign runs native Task Force Mode, so a
# purchased support asset that dies is gone from the owned force and has to be
# re-bought at its roster price less the 20% same-nation discount: the
# Wedgetail 64 points, the P-8 44, the Triton 32 (80, 55 and 40 listed),
# against mainline allocations of 100-200 per mission. That is a
# large share of a mission's income to replace one, and it is automatic.
# (Supply and the tankers are not on the roster: they are theatre assets.)
# TaskForceModeRequireEntireTaskForce=True on the convoy operations means the
# player cannot leave the AOR at home to keep her safe, either.
#
# ENFORCED BY MISSION DESIGN. Where a support asset is the mission's point -
# the tanker in SW07, Supply and Collins in SW09 - losing it fails an objective
# through a trigger, and in SW07 it cancels the main objective outright.
#
# STATED, NOT ENFORCED. What this build cannot do is gate mission nine on
# something that happened in mission two: that needs a saved campaign outcome
# nothing in the shipped data demonstrates. So the loss raises an intel message
# naming what it will cost, and the cost is then real because the roster price
# is real. The message is honest about which it is.
# =============================================================================

SUPPORT_LOSS = {
    "01": [dict(asset="Bluefin 21", units=["air#1"],
                intel=(
                    "AIR COMPONENT: Bluefin 21 confirmed lost. The Poseidon's local sensor "
                    "coverage is gone. Correlate available Triton, ship and shore reports; "
                    "expect gaps until another patrol can be assigned. - Ward"
                ))],
    "02": [dict(asset="HMAS Supply", units=["escort#3"],
                intel=(
                    "COMMAND: SUPPLY confirmed lost. Her support allocation is no longer "
                    "available. The next logistics plan must use the surviving ships and any "
                    "replacement command can release. - Mercer"
                )),
           dict(asset="Texaco 51", units=["tanker"],
                # Says what is true. It used to promise that sortie lengths
                # would shorten "from today", and nothing in the campaign
                # recorded the loss to make that happen.
                intel=(
                    "AIR COMPONENT: The tanker is lost. Its support for this operation has "
                    "ended. Reassess aircraft recovery and report remaining fuel; later "
                    "allocations will require a new plan. - Ward"
                ))],
    "06": [dict(asset="Sentry 06", units=["isr"], objective="Sentry",
                intel=(
                    "AIR COMPONENT: Sentry 06 confirmed lost. Its local surveillance "
                    "contribution has ended. Retain earlier reports with their observation "
                    "times and use surviving sensors to check them; command cannot promise an "
                    "immediate replacement. - Ward"
                ))],
    "12": [dict(asset="Wedgetail 03", units=["aew"],
                intel=(
                    "AIR COMPONENT: Wedgetail 03 confirmed lost. The allocated "
                    "air-surveillance detachment has lost one of its aircraft. Use the "
                    "surviving sensors to maintain the final convoy's warning picture. - Ward"
                ))],
}

for _m in MISSIONS:
    _loss = SUPPORT_LOSS.get(_m["num"])
    if _loss:
        _m["support_loss"] = _loss

# A mission with no builder says so on its card: the reviewed build let four
# operations pass between windows without a word to the player.
for _m in MISSIONS:
    _w = _m.get("window", {})
    if _m["group"] == "core" and "special" not in _m:
        if _m["num"] in ("04", "06", "10"):
            _m["special"] = ((
                "No additional force allocation before this operation: use the ships and "
                "aircraft already allocated."
            ))
        elif _m["num"] in ("07", "08"):
            _m["special"] = ((
                "No additional force allocation, and your standing task group remains on other "
                "duties: this operation is flown with the aircraft allocated to it."
            ))

# The convoy and replenishment operations sail with everything: the player may
# not leave the auxiliary at home to keep it safe. The strike and side missions
# let the player pick a detachment.
for _m in MISSIONS:
    if _m["num"] in ("03",) or _m["group"] == "dispatch":
        _m.setdefault("window", {})["detachment"] = True


# =============================================================================
# CAMPAIGN VARIABLES: consequences that are ENFORCED, not narrated
#
# The native source pack settles a question this build had previously answered
# wrongly. Campaign variables are real and demonstrated in the shipped export:
#
#   [CampaignVariables] 07ASlavaDestroyed=False   declares it with a default
#   Action_VariableSet=07ASlavaDestroyed,True     a trigger writes it
#   SpawnByVariableAND=07ASlavaDestroyed,IsFalse  a later unit spawns on it
#   Condition_Condition1_Type=VariableCheck       a later trigger reads it
#
# 07A Hunt for the Cruiser writes two; 08A Pathfinders and 10 Vengeance at
# Luzon read them and omit launchers and a Slava screen accordingly. 08A also
# writes a recon flag that 09 Shadows off Palawan reads to reveal missile sites.
#
# ONE CONSTRAINT, OBSERVED. Only the IsFalse form appears in the export. So a
# flag always names something that HAPPENED, and later missions spawn the
# content that exists when it did NOT. IsTrue is not invented here.
# =============================================================================

VARIABLES = {
    # Losing the replenishment ship in chapter 1 thins the rear area in
    # chapter 5. Not a message about a consequence - the hull is absent.
    "02": dict(declares=["SW02SupplyLost"]),
    # Holding the service window is what Common Sea's rearm is paid with -
    # the guide's TaskForceModeRearmByVariableAND, IsTrue.
    "09": dict(declares=["SW09ServiceHeld"]),
    # The optional operations' results, read by the core missions below.
    "O2": dict(declares=["O2KiwiPicture"]),
    "O3": dict(declares=["O3ShieldJoined"]),
    "O4": dict(declares=["O4LanggurStocked"]),
    "O5": dict(declares=["O5ReceiverNamed"]),
    "O7": dict(declares=["O7RingDown"]),
    "O9": dict(declares=["O9GroupStruck"]),
    # Classifying the northern surface group is worth something three weeks
    # later, which is what makes exposing the Triton a decision rather than a
    # chore.
    "06": dict(declares=["SW06NorthernGroupClassified"]),
    # The fleet action's result carries into the last passage.
    "11": dict(declares=["SW11FujianSunk"]),
}

for _m in MISSIONS:
    _v = VARIABLES.get(_m["num"])
    if _v:
        _m["declares"] = _v["declares"]

# SW02: the support-loss trigger writes the flag.
for _m in MISSIONS:
    if _m["num"] == "02":
        _m["support_loss"][0]["sets"] = "SW02SupplyLost"
        # The Missing Beacon's promise, kept: get alongside Torres Light
        # before Meridian does and her bridge recorder puts the boat on this
        # plot as a classified contact from the first minute.
        # A datum, not a classified track: the mission's whole premise is the
        # time it takes to classify this contact, and the first play (3 Oct)
        # found the beacon reward handing it over classified from the first
        # minute. The stock Sub Duel's "Initial contact" is the model - a bare
        # reveal that holds briefly - so the record now puts a detection on the
        # plot for fifteen minutes and classification stays the player's.
        # Play test of 18 Oct 2026: with fifteen minutes of reveal the boat
        # sat on the plot as an unknown submerged contact from the first
        # second and nothing on the player's side seemed to hold it. One
        # minute now, the stock Sub Duel's "Initial contact", and the intel
        # line says what it is: a position from a record, not a sensor.
        # sub#2 is the stand-in at the datum, not the boat: she spawns at
        # random up to 35 NM away (23 Oct 2026).
        _m["reveal_if"] = [dict(
            variable="O1BeaconFound", units=["sub#2"], level="", time=60,
            intel=(
                "ASW CELL: Torres Light's recovered bridge record puts the reported submarine "
                "here an hour ago. That position is on your display for one minute only. It "
                "is a record, not a contact: none of your sensors holds this boat. Find her "
                "with your own."
            ))]
    if _m["num"] == "04":
        # Paper Trail's promise (the bible's O02: "identifies a likely
        # patrol lane for SW04"): the receiver's owners run the Seram
        # passage, so the passenger's last position is a datum for fifteen
        # minutes, the way Kiwi 01's picture puts the submarine on the plot.
        _m["reveal_if"] = _m.get("reveal_if", []) + [dict(
            variable="O5ReceiverNamed", units=["passenger"], level="", time=900,
            intel=(
                "INTELLIGENCE CELL: KM Sinar Harapan's owners run the Seram passage, and their"
                " schedule puts a low-profile craft on this lane this morning. Her estimated "
                "position is on your display as a datum and will age off in fifteen minutes."
            ))]
    if _m["num"] == "10":
        # Viper Zero's EC-2 took every emitter of the PLAN group on tape:
        # the frigate coming in from the east is the group's other 054A, and
        # she starts on the plot classified (the bible's O09 reward is the
        # Japanese air option, which Common Sea already flies).
        _m["reveal_if"] = _m.get("reveal_if", []) + [dict(
            variable="O9GroupStruck", units=["red_sag"], level="Classify",
            intel=(
                "JAMMER 71 / VIPER ZERO: The EC-2's recording from the seventeenth matches the "
                "frigate coming in from the east: the group's second Type 054A. Her position "
                "is on your plot, classified."
            ))]
    if _m["num"] == "06":
        # ("classify", ref, minimum, variable-to-set)
        _m["resolve"]["Picture"] = ("classify", "red_sag", 1,
                                    "SW06NorthernGroupClassified")
        # Recon that produces tasking rather than just a reveal: the escorts
        # are screening something, and the something is a shuttle track the
        # player was never briefed on. Taking it means holding the Triton
        # north for another leg with the convoy clock already running - the
        # same decision as the first one, asked again at a worse moment.
        _m["discoveries"] = [dict(
            after="Picture", objective="Airlift", seconds=120,
            intel=(
                "FUSION CELL / SENTRY 06: The escorts appear to be screening an air route. An "
                "unidentified heavy transport is running north towards the Biak enclave. Extend"
                " the search only if the Triton can do so safely; the convoy remains the "
                "priority."
            ))]
    if _m["num"] == "04":
        # Southern Cross, kept: Kiwi 01's picture puts the boat on this plot.
        # The same datum treatment as Steel Highway's beacon reward: telling
        # the boat from the passenger is this mission's puzzle. Added to the
        # list, not assigned: Paper Trail's datum on the passenger (above) is
        # already in it, and this line replaced it from 18 to 20 Oct 2026, so
        # O5ReceiverNamed was written and SW04 never read it.
        _m["reveal_if"] = _m.get("reveal_if", []) + [dict(
            variable="O2KiwiPicture", units=["sub"], level="", time=900,
            intel=(
                "ASW CELL: Kiwi 01's earlier report links MV Harbour Light to a submarine "
                "working this route. Its last reported position is on your display as a datum "
                "and will age off in fifteen minutes. That contact is not the passenger; "
                "classify before you act."
            ))]
    if _m["num"] == "06":
        # Borrowed Shield, kept: the Korean destroyer stands in the screen.
        _m["stations"]["shield"] = S(-10.55, 132.05, "Korean destroyer",
                                     heading=250)
        _m["units"].append(U("blue", "euromod-south-korea", "ko_ddg-991",
                             "shield", variant="Variant1",
                             name="ROKS Sejong the Great",
                             spawn_if=("O3ShieldJoined", "IsTrue")))
    if _m["num"] == "08":
        # Baseline support must also exist in standalone, with no O4 flag.
        # Weather Alternate earns a SECOND tanker, not the only one.
        _m["stations"]["tanker"] = S(-3.9, 134.3, "Tanker track", heading=90,
                                     alt=26000)
        _m["units"].append(U("blue", "kc-46a", "usaf_kc-46a_boom", "tanker",
                             name="Texaco 52", alt=26000, weapons="Hold",
                             route=[(-3.9, 134.0, 26000), (-3.9, 134.6, 26000)],
                             loop=True))
        _m["stations"]["tanker_reserve"] = S(-4.2, 134.3, "Reserve tanker track",
                                             heading=270, alt=28000)
        _m["units"].append(U("blue", "kc-46a", "usaf_kc-46a_boom", "tanker_reserve",
                             name="Texaco 53", alt=28000, weapons="Hold",
                             route=[(-4.2, 134.6, 28000), (-4.2, 134.0, 28000)],
                             loop=True,
                             spawn_if=("O4LanggurStocked", "IsTrue")))
    if _m["num"] == "09":
        # The second replenishment hull only exists if SUPPLY came through
        # chapter 1. Lose her at Steel Highway and the rear-area group is one
        # ship thinner for the service window that matters.
        for _u in _m["units"]:
            if _u["type"] == "civ_ms_amra":
                _u["spawn_if"] = ("SW02SupplyLost", "IsFalse")
    if _m["num"] == "11":
        _m["flags"] = [dict(name="SW11FujianSunk", units=["red_cv#1"],
                            intel=(
                                "DAMAGE REPORT: FUJIAN confirmed lost. Its contribution to the"
                                " next interception has been removed from the threat "
                                "assessment. Liaoning's status and any remaining aircraft must "
                                "be established separately."
                            ))]
        _m["reveal_if"] = [dict(
            variable="SW06NorthernGroupClassified",
            units=["red_cv#3", "red_cv#4", "red_cv#5"], level="Identify",
            intel=(
                "FUSION CELL: Earlier Sentry 06 reporting has been correlated with the present"
                " escort screen. The identified escorts are on the plot and held there for the "
                "operation. The carriers are not; use current sensors to establish their "
                "positions."
            ))]
    if _m["num"] == "12":
        # Sink the carrier at Fujian's Shadow and the spoiler group has no air
        # cover on the last morning.
        for _u in _m["units"]:
            if _u["station"] == "spoiler_air":
                _u["spawn_if"] = ("SW11FujianSunk", "IsFalse")

from playtest_revision import apply_watch
apply_watch(MISSIONS, U, S)
# In-mission events and the Situation screen's intelligence picture (16 Dec 2026).
from watch_events import apply_events, INTEL
apply_events(MISSIONS, U, S)
from additional_dispatches import missions as additional_dispatches
MISSIONS.extend(additional_dispatches(U, S))
for _used in ("russian-ground-artillery", "nato-ground-artillery"):
    EXCUSES.pop(_used, None)
