"""Presentation and compatibility contract for the combined fictional 2028 world.

The regional builder adds to the original; this layer never drops bases,
forces, patrols, catalogue entries, identities or the engine's unwrapped
longitude interval. DCM fields stay in campaign.json; SEST metadata lives in
a sibling file so native deserialisation remains independent of our UI.
"""
import copy
import json
from pathlib import Path

CAMPAIGN_ID = "sest.world_sandbox_2028.regional"
NAME = "Global Command Operations (GCO)"
SPEC = Path(__file__).with_name("world-operations-2028.json")
# Coalition command appointments, not a claim about any nation's promotion system.
STAGES = [("Task Unit Commander", 0), ("Escort Group Commander", 300),
          ("Task Group Commander", 800), ("Flotilla Commander", 1600),
          ("Force Commander", 2800), ("Joint Force Commander", 4500),
          ("Fleet Commander", 7000), ("Theatre Commander", 10500)]
PRICE_CAPS = (60, 120, 200, 300, 450, 650, 900, float("inf"))

THEATRES = [
    {"id": "europe", "name": "European Waters", "bounds": [30, 74, -25, 45]},
    {"id": "middle-east", "name": "Middle East and Indian Ocean", "bounds": [-5, 32, 30, 100]},
    {"id": "africa", "name": "African and Cape Routes", "bounds": [-40, 30, -25, 55]},
    {"id": "americas", "name": "Americas and Southern Ocean", "bounds": [-62, 74, -130, -25]},
    {"id": "southern", "name": "Allied Southern Flank", "bounds": [-62, -5, 100, 180]},
    {"id": "pacific", "name": "Pacific and East Asia", "bounds": [-5, 74, 100, 258]},
]


def modernise(expanded):
    world = copy.deepcopy(expanded)
    if world["id"] != CAMPAIGN_ID:
        raise ValueError("The combined world must retain the current expanded-save identity")
    world["name"] = NAME
    # North to 89N, so the Arctic Ocean is open across the top of the map: the
    # pack is the limit, not a line of latitude (owner, 29 Nov 2026). 89N and
    # not 90N because Dynamic Campaign Mod's battle and fog boxes divide by
    # the cosine of latitude (guarded at 0.05, which is 87.1N) and the game's
    # battle projection has no axis at the pole itself. South to 79S, past
    # the Ross and Weddell ice-shelf fronts (about 78S), so the Antarctic
    # coast, the shelves and the heavy pack are the limit there too (owner,
    # 28 Nov 2026).
    world["bounds"].update(latMin=-79.0, latMax=89.0)
    # Dynamic Campaign Mod 1.0.4's start page shows the description beside
    # the side, flags and facts: it is kept to what fits there.
    world["description"] = (
        "October 2028. A war at sea between the United States and its partners and China, Russia and "
        "theirs, from the Arctic ice to the Antarctic coast.\n\n"
        "Command either coalition's fleets as Theatre Commander, or start a Career as one officer of a navy "
        "you choose. Fuel, ammunition and losses carry from battle to battle: keep the convoys, airlifts and "
        "replenishment ships moving. F11 shows combat costs.\n\n"
        "A hypothetical scenario: alignments, access and forces are design assumptions. Requires the MNO "
        "collection."
    )
    spec = json.loads(SPEC.read_text(encoding="utf-8"))
    bases = {b["id"]: b for b in world["bases"]}
    def continuous(lon):
        lo, hi = world["bounds"]["lonMin"], world["bounds"]["lonMax"]
        while lon < lo: lon += 360
        while lon > hi: lon -= 360
        if not lo <= lon <= hi: raise ValueError("position outside world longitude interval")
        return lon
    for fix in spec["corrections"]:
        b = bases[fix["id"]]
        lat, lon = fix.get("placement", fix["point"])
        b["lat"], b["lon"] = lat, continuous(lon)
        b["field"].update(lat=b["lat"], lon=b["lon"], heading=fix["heading"])
    for bid, name in spec["display_names"].items():
        bases[bid]["name"] = name
    for site in spec["sites"]:
        b = copy.deepcopy(site["base"])
        if b["id"] in bases: raise ValueError("duplicate operations base: " + b["id"])
        depot = bases.get(b["supplyFrom"], {})
        if not depot.get("depot") or depot["side"] != b["side"]:
            raise ValueError("operations base needs a friendly production depot")
        b["lon"] = b["field"]["lon"] = continuous(b["lon"])
        world["bases"].append(b)
        bases[b["id"]] = b
    south = json.loads(SPEC.with_name("southern-access.json").read_text(encoding="utf-8"))
    depot = bases["aus_stirling_hmas_stirling"]
    if not depot.get("depot") or depot["side"] != "blue":
        raise ValueError("Southern access requires the allied Stirling depot")
    for site in south["sites"]:
        if site["id"] in bases:
            raise ValueError("duplicate southern base " + site["id"])
        depot = bases[site.get("supplyFrom", "aus_stirling_hmas_stirling")]
        if not depot.get("depot") or depot["side"] != "blue":
            raise ValueError("Unknown or hostile supply source for " + site["id"])
        air = "airport" in site
        lat, lon = site["reference"] if air else site["anchor"]
        b = dict(id=site["id"], name=site["name"], side="blue", nation=site["nation"],
                 kind="AirBase" if air else site.get("kind", "NavalBase"), lat=lat, lon=continuous(lon),
                 income=0, startShare=0.25, supplyFrom=depot["id"])
        if air:
            b["field"] = dict(unit="nato_small_airbase", heading=site["heading"], lat=lat, lon=b["lon"])
        world["bases"].append(b)
        bases[b["id"]] = b
    world["traffic"]["lanes"].append(south["lane"])
    regional = json.loads(SPEC.with_name("regional-traffic.json").read_text(encoding="utf-8"))
    world["traffic"]["lanes"].extend(route["lane"] for route in regional["routes"])
    world["labels"].extend(regional["labels"])
    for station in regional["research"]:
        world["labels"].append({key: station[key] for key in ("text", "lat", "lon")})
    for side in world["sides"]:
        side["hq"] = "Coalition Maritime Headquarters"
        side["command"] = "Maritime Component Command"
        world["ranks"][side["id"]] = [{"name": n, "renown": r} for n, r in STAGES]
    # Keep every platform, price and delivery time. Split the recruitment bands
    # into eight reachable stages, equally for both coalitions.
    for row in world["catalogue"]:
        value = world["values"][row["unit"]]
        row["tier"] = next(i for i, cap in enumerate(PRICE_CAPS) if value <= cap)
    # Original tier five already gave the AI its complete catalogue at opening.
    world["ai"]["startTier"] = len(STAGES) - 1
    for side in ("blue", "red"):
        world["story"]["opening"][side] = {
            "situation": [
                "1 October 2028. Maritime confrontation has escalated across several theatres. "
                "Your coalition's dispersed forces must operate with incomplete contact information and finite stocks.",
                "Protect coalition bases and sea communications. Maintain freedom of movement for "
                "supply traffic and prevent hostile forces from isolating forward positions."],
            "enemy": ["Expect surface groups, submarines and land-based aviation. Intelligence reports "
                      "are estimates; establish identification before committing weapons. Civil traffic remains present."],
            "intent": [
                "Concentrate locally, retain a reserve and coordinate air cover with surface and "
                "submarine operations. Accept Admiralty assignments whose deadlines your force can meet.",
                "Check fuel, magazines and base stocks before sailing. Set supply priorities, "
                "escort exposed convoys and use airlift for urgent ammunition. Replenishment ships draw from port stocks.",
                "Renown records operational achievement and opens eight command stages. Escort, "
                "surveillance and area-control assignments can earn renown and credits without a fleet battle. "
                "Read the offered task's conditions and rewards; routine movement alone earns no task reward.",
                "With DCM Land enabled, use Buildings to queue base upgrades. Funding a division also "
                "funds the opposition. Check the front before spending your naval budget.",
                "Begin each engagement paused, prepare aircraft and issue initial orders, "
                "then unpause. To disengage, press Esc and choose End battle. Victory is not required; "
                "the campaign assesses survivors, losses and unresolved fighting on return."]}
    world["texts"] = dict(world.get("texts") or {},
        guideWar="October 2028. Coalition maritime operations span several theatres. Forces, access and alignments are hypothetical.",
        guideWarTask="Protect sea communications, sustain forward bases and accept achievable Admiralty assignments. F11 shows your next command milestone and current task rewards.",
        guideDepots="Production depots make fuel and ammunition. Choose supply sources and priorities in the supply panel; convoys carry stocks to forward facilities. Escort threatened routes.",
        guideReplen="Replenishment ships load from friendly port stocks and transfer stores to nearby groups at sea. Their capacities and remaining cargo are finite.",
        guideYards="Eight command stages open the recruitment catalogue using renown {ranks}. Each card shows its price and availability. These are coalition command appointments, not national promotion rules.",
        guideExampleSupply="Choose a forward base, review its shortage, set its supply priority and protect the delivery route. Airlift can move urgent ammunition; fuel still needs the native supply system.")
    import command_structure
    command_structure.apply(world)
    return world


def operations_manifest(world):
    return {
        "schema": "sest.world-operations.v1",
        "campaign_id": world["id"],
        "display_name": world["name"],
        "combined_sources": ["original-world", "regional-expansion-2028", "world-operations-2028"],
        "legacy_original_id": "sest.world_sandbox_2028",
        "legacy_original_definition": "legacy_campaigns/sest-world-sandbox/campaign.json",
        "save_policy": "Keep native saves unchanged. Expanded identity retained; new content requires a new game.",
        "economy": {"campaign_values": "game credits", "combat_catalogue": "USD estimates; catalogue basis shown in UI"},
        "counts": {key: len(world.get(key, [])) for key in ("bases", "forces", "patrols", "catalogue")},
        "bounds": world["bounds"],
        "longitude_policy": "Continuous engine interval; wrap only for geographic display.",
        "theatres": THEATRES,
        "features": ["replenishment", "tankers", "convoys", "ground", "spyShips", "traffic", "ranks", "catalogue"],
        "service_policy": "Fictional service awards from completed manual battle reports; never inferred from USD spending.",
        "progression": {"stages": [{"name": n, "renown": r} for n, r in STAGES],
                        "rewards": "Native battle results and accepted Admiralty assignments; no custom currency or automatic transit reward.",
                        "supply": "Native depot production, convoys, ammunition airlifts and replenishment cargo. Credits are not physical supplies."},
        "geography": {"spec": "integration/world-sandbox/world-operations-2028.json",
                      "corrected_airfields": 37, "added_airfields": 44, "added_southern_ports": 6, "southern_spec": "southern-access.json",
                      "terrain_validation": "Geographic mask checked; native terrain and gameplay acceptance pending."},
    }
