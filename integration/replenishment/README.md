# SEST Replenishment At Sea

Sea Power ships a complete ship-to-ship replenishment mechanic and leaves it switched off.
This pack turns it on, and — the part that actually matters — makes it *reach* a modern
fleet: **309 modern hulls** carry launchers that **can never be reloaded by anything**,
whatever is tied up alongside.

Built alongside **[RE-power: naval resupply in the missile age](https://steamcommunity.com/sharedfiles/filedetails/?id=3605013271)** (3605013271), which is now subscribed and exported
under `mods-source/`. RE-power settles the one question the data alone could not: the vessel
supply system that actually WORKS in game is `SystemName=TruckSupplySystem` — all 23 of its
field-tested ship suppliers use it, and its bundled reference doc gives the `TargetTypes`
vocabulary as `"LandUnit", "Vessel" or "Submarine"`. The dormant `VesselSupplySystem` name from
vanilla's commented block appears in no working file anywhere, so this pack uses the proven
name (and inherits vanilla's "Ammunition supply" panel label for free).

SEST is tier 0, so for the nine hulls both packs touch, whatever this pack ships is what the
player gets. It therefore forks **vanilla**, not RE-power. That is a reversal: it forked
RE-power first, on the ordinary rule of forking the copy the player actually sees, and on the
belief that RE-power's only change to those hulls was the supply block. Measured, that is not
true — outside the supply block RE-power changes **142 lines** across the nine, and not
cosmetically. It deletes the whole `[OpticalView]` section, drops the Sacramento's `ArmorType`
from `Minor` to `None`, raises `MaxAccelerationFactor` from 0.21 to 2.4, retunes `LinearDrag`
and the acoustic figures, and removes `CavitationSpeed` and `Prairie`. Forking that copy meant
re-publishing every one of those edits at tier 0 under this pack's name, on hulls whose only
reason to be here is a supply block. So: vanilla hull, SEST supply block, nothing else
inherited. RE-power keeps its own hulls — its fourteen merchant-freighter suppliers are
untouched by this pack and keep working below.

**Playing with it rather than building it?** `docs/replenishment-in-play.md` says the same
thing in gameplay terms: how close, how slow, how long a Tomahawk takes to come across, and
what each auxiliary is actually for.

## With [CT] UNREP: MNO hands the stock ships over

AGM-114's **[CT] UNREP** ([Workshop 3817593145](https://steamcommunity.com/sharedfiles/filedetails/?id=3817593145),
needs Controls & Settings and Keel) is a code mod with its own inventories, queues, transfer
menus, animated hoses and helicopter VERTREP. It fits out the game's seven stock replenishment
ships itself, through the game's own `#!extend` unit files: an `[UNREP]` section, ammunition
pools, and on some hulls native `[SupplySystemN]` cargo holds that leave out the automatic
transfer keys (`AmmoLoadSpeed`, `SupplyRange`), so the game never hands rounds over by itself.
Six of those ships (Sacramento, Kilauea, T2, Boris Chilikin, Kazbek, Delvar; not the Leaf,
which this pack leaves alone) also carry this pack's `[SupplySystem1]` block. The game reads
`#!extend` files first and keeps the first value of each key, so [CT] UNREP's values win, but
this pack's extra keys still join in: automatic transfer would run beside [CT] UNREP's own.

So while [CT] UNREP is ticked in the Mod Manager, SEST Runtime Fixes takes those extra keys
back out as each ship loads (`integration/beta-feature-parity/runtime/UnrepHandoff.cs`, a
prefix on `ObjectBaseLoader.LoadSupplySystems`). For a ship [CT] UNREP's files make a
supplier, it compares the supply keys this pack's own unit file writes with the ones [CT]
UNREP's files write, and removes from the loaded ini only the keys that come from this pack
alone (a whole section when none of it is [CT] UNREP's). [CT] UNREP's sections and values are
never changed. Against [CT] UNREP 0.2.20 that leaves every one of the six with exactly [CT]
UNREP's supply sections (PC test 19 Dec 2026: Sacramento and Kazbek as planned). The eight
new modern supply ships are handed over the same way through this pack's own fittings (below).
Nothing else changes: the merchant and allied suppliers and the 2,217 reloadable launchers
stay as this pack makes them.
MNO 1.2 makes [CT] UNREP and Controls & Settings Required Items and ships `UnrepHandoff=1`
(it acts only while [CT] UNREP's code is running); `UnrepHandoff=0` keeps this pack's keys
on those ships; `UnrepHandoffShips` limits the
handoff to the unit ids listed (blank = every ship [CT] UNREP fits as a supplier). A mission
file that gives a unit its own supply system (`SupplySystem1_SystemName`) still gets it.

Ticked is not enough: [CT] UNREP 0.2.20 is built for 0.9.3-261116 and refuses to start on the
261216 beta (Keel: Seapower-Scripts module ID mismatch), while the game still merges its
`#!extend` files. Its cargo holds then move nothing, so the handoff waits until it sees
[CT] UNREP's code running (a Harmony patch whose assembly was loaded from [CT] UNREP's
Workshop folder) and leaves this pack's keys in place until then.

Detection is the Mod Manager's own list (`usersettings.ini` `[LoadOrder]`, Workshop id
3817593145) and the folders it names, so it does not depend on [CT] UNREP's assembly or class
names, and nothing of [CT] UNREP's is copied or shipped. `UnrepHandoffTests` (in
`run-review-tests.sh`) checks the rules against synthetic stand-in files, this pack's data and
vanilla, and the game's ini reader and load path.

### [CT] UNREP fittings for the eight modern ships

[CT] UNREP fits out the stock ships only, so on its own it would leave this pack's eight
modern supply ships with nothing for it to pump. The pack therefore ships its own fitting for
each, `vessels_overwrite/<unit>_UNREP_SEST.ini`: an `#!extend` file in [CT] UNREP's format
(`[UNREP]` cargo fuel, aviation fuel, water, food and spares in kilograms, starting full;
`[UNREPAmmoPools]` in the game's AmmoPoints). These are MNO's own figures (MIT), written from
scratch by `integration/common/unrep_fittings.py`; no file, value or comment of [CT] UNREP's
is used, only its section and key names, which is what [CT] UNREP reads (AGM-114, 19 Dec
2026: [CT] UNREP reads additional ini data added to a ship). AGM-114 is free to fold them
into [CT] UNREP.

- Stores come from each class's published capacities (each file names its source and says
  where a split between ship fuel and aviation fuel is assumed): Supply class (diesel and JP-5
  by the gallon, chill and freeze stowage), Lewis and Clark (fuel cargo), Henry J. Kaiser
  (180,000 bbl, split assumed 3:1), Tide (19,000 m3 split assumed 4:1, 1,400 m3 water), Type
  903 (10,500 t fuel, 250 t water), Project 23130 (fuel, jet fuel, water, dry cargo). Mashu and
  Type 901 publish no cargo figures, so theirs are marked estimates (share of displacement;
  Supply-class loads scaled by displacement).
- Ammunition pools spread this pack's own allowance for the ship (its supply block's
  `AmmoCapacity`) by the size gate it already has: no gate or a heavy gate supports the whole
  fleet, a 5,000-point gate stops at Tomahawk class, a 2,000-point oiler carries guns, point
  and area defence, Harpoon-class missiles and light torpedoes only. MNO's balance, not
  historical loads.
- Left out on purpose: cargo holds (`[SupplySystemN]`) for carrier aviation stores. A hold in
  an always-on file would replace this pack's working supply system for players without
  [CT] UNREP, so the fittings carry pools only; carrier air groups rearm from the stock
  Sacramento and Kilauea, which [CT] UNREP fits itself. No hose rigging either (model
  geometry): [CT] UNREP still transfers from an unrigged supplier, without the animation.

The game ignores `[UNREP]` and `[UNREPAmmoPools]`, so without [CT] UNREP the fittings change
nothing and the ships keep this pack's supply system. With [CT] UNREP's code running, the
handoff counts a `*_UNREP_SEST.ini` file under MNO's own folder as [CT] UNREP's side
(`UnrepHandoffRules.UnrepSide`), so the eight drop this pack's supply sections like the stock
ships. `tools/check_pack_fidelity.py` re-renders each fitting and requires the shipped bytes;
`tools/tests/test_unrep_fittings.py` pins the published figures; `UnrepHandoffTests` checks
the built files and that the handoff leaves each clone no supply section of this pack's. Not
yet run in game: that needs [CT] UNREP running, which 0.2.20 does on 261116 only.

### Which ammunition pool a mod's round comes from

[CT] UNREP hands ammunition out of pools (`[UNREPAmmoPools]`) and only for a round whose pool
it knows. The regular item (0.2.20, the default game version) knows the game's own rounds; the
beta item works a pool out from a round's `Type`, `TargetType`, `Mass` and `AmmoPoints`, and
has none where the file leaves one out. Both read `UNREPAmmoPool` from the round's `[General]`
first, the key AGM-114's notes give mod authors. `common/unrep_rounds.py` picks the pool for
every mod round a ship carries and writes one `#!extend` file per pool
(`ammunition_overwrite/<pool>_UNREPPool_SEST.ini`) naming its rounds: that key, nothing else. The
game ignores it.

Ballistic missiles get a pool no ship carries, so a surfaced submarine is never handed one,
and the four launchers of theirs that `reload-at-sea` reached are set to `False` in SEST
Collection Fixes (`<hull>_NoReload_SEST.ini`), which the rule and MNO Runtime both respect.

## Why RE-power's ships still can't pass an anti-ship missile

RE-power's own description says it: *"Most guns and AA missiles can be replenished without
any issue, but most Anti-ship missiles and torpedoes cannot."* There are **two** reasons for
that and uncommenting the Sacramento's supply block fixes neither.

**1. The category gate.** Ammunition that declares `SupplyCategory=X` can only be handed over
by a supplier that lists `AccountableAmmunitionCategory_N=X,<count>`. Guns and point-defence
SAMs declare no category, so they flow freely — which is exactly the half that works today.
Every Harpoon, every ship torpedo and every SS-N-12/19/22 declares one. Vanilla stocks those
categories on *flight decks* only, so in vanilla `SovietAdvancedASM` is a total orphan, stocked
by no supplier at all.

**2. The launcher gate.** A launcher fed by an `AssociatedMagazine=` refills when its magazine
does. A launcher holding a bare `Ammunition=` — a sealed canister, a deck rail, a fixed tube —
is one-shot forever unless it carries `ReloadableWithoutMagazine=True`. Vanilla spells this
out on the Long Beach's Mk141 Harpoon canisters, which set it `False`. Across vanilla and every
exported mod that flag is set `True` **only on land SAM TELs**. No vessel anywhere sets it.

Gate 2 is far more expensive than it looks. **Red Storm Arsenal models every Mk41 cell as its
own launcher with a bare `Ammunition=` line**, so without this pack not one VLS round on any
of the 103 hulls that carry one could ever be replenished.

#### The scale of gate 2

Across the 440 hull files in the 28 modern mods the builder reads (resolved by load order,
`_variants` files excluded), there are **6 926** launcher sections on the 24 Sep 2026 export.
Sorting them by how they are fed:

| | Launchers | |
|---|---:|---|
| No `Ammunition=` at all | 4 533 | guns fed from a magazine, decoy dispensers, empty loadout stubs — not affected |
| `Ammunition=` **and** an `AssociatedMagazine=` | 173 | reloads today, exactly as vanilla intends |
| **Bare `Ammunition=`, no magazine, no flag** | **2 220** | **one-shot forever** |

So of the launchers that actually hold a round, **2 220 of 2 393 — 93% — cannot be
replenished by anything**. They sit on 309 hulls:

| Mod | Hulls | Launchers |
|---|---:|---:|
| Red Storm Arsenal | 103 | 1 185 |
| PLAN Pack | 25 | 275 |
| Modern US Navy | 61 | 257 |
| Russian Navy 21 | 12 | 117 |
| Euromod — South Korea Navy | 11 | 64 |
| Euromod — Modern German Navy | 17 | 52 |
| Euromod — Modern Italian Navy | 7 | 40 |
| Euromod — Modern British Navy | 11 | 37 |
| Euromod — Modern Dutch Navy | 7 | 35 |
| *15 further mods* | 55 | 158 |

The distribution is long-tailed and the tail is where the damage is. 17 hulls carry a single
affected launcher; RSA's arsenal ships `usn_aem_nathan_hale` and `usn_aem_james_madison` carry
**68 and 50** — each one an eight-cell Mk41 module holding `Ammunition=usn_rgm_109b3` and no
magazine, so the Nathan Hale's 544 Tomahawk cells are, without this pack, a single magazine
that empties once and never fills. The Type 052D and Type 055 variants carry 26–30 apiece.

This pack flags **2 215 launchers on 307 of those hulls — every one it is entitled to touch**.
The remaining 5 sit on two hulls owned by sibling SEST packs (`js_ffg_mogami` in SEST JMSDF
Mogami, `rn_lph_ocean` in SEST Allied Fixes), which apply the same fix in their own builders.
2 215 + 5 = 2 220. The build's headline "2 217 launchers across 308 hulls" adds the Don
tender's two chaff launchers — the only flag any of the 18 auxiliaries needed, because a
supplier's own point defence is nearly always magazine-fed already. SEST RAN Fleet flags 18
more on five of its own hulls, so the collection-wide total is **2 240 launchers on 315
hulls**.

#### How the flag ships (since December 2026)

The figures above are the 24 Sep 2026 measurement that sized the problem. Until 1.2.3 the pack
answered it by shipping each affected hull **whole**, the author's file with the flag added:
326 copies in the end, each of which froze its author's file at MNO's build, and none of which
reached a hull from a mod outside `MODERN_SOURCES`.

The flag is now a **unit rule** (`reload-at-sea` in `integration/unit-rules/rules.json`: a ship
launcher with ammunition, no magazine and no reload setting of its own; hulls of any mod and
any era; not the game's own ships). `stage_rule_patches()` writes one small `#!extend`
patch per hull the rule reaches, `vessels_overwrite/<hull>_Reload_SEST.ini`, holding that key
on those launchers and nothing else. The hull file stays its author's, so their next update
reaches the player with the flag still on it, and MNO Runtime applies the same rule at load
time to hulls of mods this build has never seen.

A copy carried one more thing than its author's file: the hull sizes the game measured when
MNO was uploaded. `stage_measured_sizes()` keeps those for the hulls whose author gives none,
as fill-in files `vessels_overwrite/<hull>_Sizes_SEST.ini` (109 at this capture) that never
beat an author's own size; see "Known gaps" for why and for what stays open.

On the 22 Dec 2026 export: **3 035 launchers on 520 hulls** - 2 951 on 508 hulls by patch
(52 mods and two MNO packs; 505 hulls since 29 Dec 2026, when three ballistic-missile
submarines were taken out), 84 on the 12 hulls this pack still ships whole (its supply ships
and the hulls with a broken store reference, below). The 508th, `usn_cg_steelfin`, takes its
launchers from the game's Bunker Hill with a `#!copy` line and has been reached since the
model reads that line. A hull is shipped whole only when it
needs more than the flag; `tools/check_pack_fidelity.py` fails a whole copy with no repair,
and works every patch out again from the rule.

What changed for the player against 1.2.2: every launcher the copies flagged still reloads,
the five hulls that left service before 1990 included (`ae_cvl_dedalo`, `ae_cvl_dedalo_late`,
`ae_f31_pizarro`, `ae_ffg_descubierta`, `tha_ff_makut_rajakumarn`): the rule has no era line,
so 18 more older hulls of seven mods reload as well. 144 hulls of mods the copies never
covered are reached, and so are six hulls of
MNO's own packs whose builders never set the flag (`usn_avp_barnegat_mod`, `ch_ffg_jvh`,
`ins_F-33`, `ins_F-47`, `ins_d-63`, `ins_d-66`): the rule is worked out with MNO's other packs
installed, so a sibling's hull is no longer skipped on trust. `tools/check_reloadable.py`:
678 of 702 ship-carried rounds can be handed over, up from 652; the 13 still on a bare tube
are all on the game's own ships.

### The broken store references

Getting to full coverage meant dealing with 13 hulls the builder used to skip because they hang
an ammunition id nothing in the collection defines. Skipping them cost 77 launchers — including
the Kansas-class's 20 ESSM cells — over a reference that is broken with or without this pack.
Three things were wrong, and they were three different things:

**Two were not broken at all.** `DateBased_HWT` is a stock mechanic, not a store: a file
declares `DateBased_HWT=0,ger_dm2a4|2035,ger_dm2a5` and then writes `Ammunition1=DateBased_HWT`,
so the name resolves to whichever round the scenario date selects. Nineteen declarations across
the collection use it, vanilla submarines included — `integration/allied-fixes` had already
recorded this and the replenishment builder did not know. And the Han's torpedo room declares
`NumberOfAmmunitionTypes=3` while listing four, so its `Ammunition4=wp_ss-n-15` is text the
engine never reads. Both hulls were being skipped over a reference that does not exist.

**Six were a typo away from a round the same mod already ships**, and are now repaired in the
copy this pack was forking anyway — the shape `integration/allied-fixes` established for the
P-8's `usn_agm-84g`. Fix the *reference*; never invent the id, because claiming a name upstream
may yet ship would put SEST tier 0 in front of the real thing:

| Hull | Mod | Wrote | Meant |
|---|---|---|---|
| `usn_cg_kansas_late` | Red Storm Arsenal | `usn_rim_162essm` | `usn_rim_162a` |
| `wp_skr_admiral_gorshkov_m_rsa` | Red Storm Arsenal | `wp_ss-n-27` | `wp_ss_n_27` |
| `plan_ddg_type051m` | Red Storm Arsenal | `plan_hhq-7a` | `plan_hq_7` |
| `plan_ffg_type_054_rsa` | Red Storm Arsenal | `pla_hq-7` | `plan_hq_7` |
| `rn_type23`, `plan_ddg_luda_typ_051` | Modern RN, PLAN | `usn_rgm-84` | `usn_rgm-84d` |
| `rnn_ddg_zeven` | Euromod Dutch | `ita_cal_127mm_vulcano` | `leo_cal_127mm_vulcano` |

Each of those launchers previously had **no round at all** in game. The Harpoon target is
vanilla's Block 1C deliberately, so that repair cannot depend on a mod staying subscribed.

**Four are genuinely missing content and are left alone** — but the hulls are now patched
anyway, because a broken reference is no reason to withhold the launcher fix from the rest of
the ship. `wp_deploy_mine` (Dutch Van Galen) has no counterpart: the only mines in the
collection are Spanish. `plan_f3200a` (Fujian) is declared with `Ammunition1_Count=0`, a
placeholder for a weapon the mod has not shipped. And RSA's nine `_spawner_usa_*` /
`_spawner_wp_*` ids follow the `ship_spawner_usv` pattern — an ammunition file of
`Type=Fueltank` carrying `OnHitGroundSpawn=<land unit>` — which RSA references and never
ships; writing them would be authoring that mod's landing mechanic. `check_dependencies` now
reports all ten at every run without failing, on the same rule it uses for system names: a
reference an upstream unit file also carries is upstream's, one this repo introduced is ours
and still fails the build.

And a third problem no mod can fix by tuning: the collection has twelve replenishment-capable
hulls and all but two are Cold War. A 2025 task force had nothing to replenish *from*.

## What the pack does

| Stage | Result |
|---|---|
| **Suppliers** | 10 upstream auxiliaries, 5 merchant ships (C8 and Seabee barge carriers, Ro-Ro A and B, Mercur) and 2 Philippine/Thai hulls (BRP Tarlac LPD, HTMS Chula) get a tuned `[SupplySystem1]` |
| **New hulls** | 8 modern replenishment ships — 5 BLUE, 3 RED — 25 named ships, as **new unit ids** |
| **Metering** | 87 heavy rounds get a counted `SEST_` supply category (77 shipped here, 10 tagged in the sibling pack that owns the file); 4 rounds repaired |
| **Refit** | every clone's donor-era radars, EW and guns retuned to its own navy and decade |
| **Repairs** | 6 broken upstream ammunition references fixed on 7 hulls — launchers that had no round |
| **Launchers** | **2 983 launchers made reloadable** on 496 hulls (22 Dec 2026 export): 484 hulls by the unit rule's key-level patches, 12 in hulls shipped whole for a repair or a supply system |

### The suppliers

`MaxAmmoPoints` is the size gate: a round costing more than it is refused outright, and
**omitting the key means no cap at all** — which is exactly how vanilla lets
`tgt_ammo_depot_small` reload an SA-5 that a truck capped at 200 cannot touch. Reference
costs: RAM 126–150 · ESSM 500–700 · Mk46/Mk54/MU90 460–728 · VL-ASROC 1217 · Harpoon 1725 ·
SM-2MR 1400–1768 · Tomahawk 4350 · Mk48 ADCAP 4695 · SS-N-12 7740 · NSM / SM-6 IB 8000 ·
Onyx 5000 · SM-3 9000 · Zircon 10000 · SS-N-22 12300 · SS-N-19 Granit 21000.

| Hull | Nation | Pool | Ceiling | Range | Speed | Stocks |
|---|---|---|---|---|---|---|
| Sacramento AOE | US | 600 000 | **none** | 1.0 nmi | 13/16 kn | Harpoon 40 · AirTorpedo 60 · ALWT 24 · LandAttack 24 · LongRangeSAM 32 |
| **Algol T-AKR** *(sealift, not RAS)* | US (MSC) | 500 000 | **none** | 0.5 nmi | **8/12 kn** | Harpoon 40 · AirTorpedo 48 · ALWT 24 · LandAttack 32 · LongRangeSAM 32 |
| Kilauea AE | US | 500 000 | **none** | 1.0 nmi | 13/16 kn | Harpoon 60 · AirTorpedo 90 · ALWT 40 · **Nuclear_ASW 4** · LandAttack 40 · LongRangeSAM 60 |
| Boris Chilikin AOR | Soviet | 200 000 | 13 000 | 0.5 nmi | 13/16 kn | **SovietAdvancedASM 24** · AirTorpedo 40 · LandAttack 16 |
| Don tender | Soviet | 150 000 | 8 000 | 0.3 nmi | 5/8 kn | SovietAdvancedASM 12 · AirTorpedo 30 · LandAttack 12 |
| **HMAS Supply AOR** *(SEST RAN Fleet)* | Australia | 160 000 | 8 000 | 0.5 nmi | 12/16 kn | Harpoon 16 · AirTorpedo 24 · LandAttack 8 · LongRangeSAM 16 |
| Teide oiler | Spain | 120 000 | 2 000 | 0.5 nmi | 12/16 kn | Harpoon 16 · AirTorpedo 24 · ALWT 8 |
| T2 oiler | US | 60 000 | 2 000 | 0.5 nmi | 13/16 kn | Harpoon 8 · AirTorpedo 16 |
| **Tarlac LPD** *(Luzon Line, Oct 2026)* | Philippines | 60 000 | 2 000 | 0.5 nmi | **8/12 kn** | Harpoon 8 · AirTorpedo 12 |
| **Chula AOR** *(Siam Shield, Oct 2026)* | Thailand | 15 000 | 2 000 | 0.3 nmi | **8/12 kn** | Harpoon 4 · AirTorpedo 6 |
| Kazbek tanker | Soviet | 60 000 | 2 000 | 0.5 nmi | 13/16 kn | AirTorpedo 16 |
| Sealift Pacific T-AOT | US (MSC) | 40 000 | 2 000 | 0.5 nmi | 13/16 kn | AirTorpedo 8 |
| Delvar | Iran | 15 000 | 2 000 | 0.3 nmi | 8/12 kn | AirTorpedo 4 · Harpoon 2 |

The Algol is the one entry that is **not** `Role=RAS` — it is `Role=Transport`, an MSC fast
sealift Ro-Ro. It sits in the uncapped top tier on its own merits: at **288 m it is the longest
hull in this table**, longer than the Sacramento, with 31 cargo slots of military materiel, and
strategic sealift is exactly the thing that moves the heaviest items. It will pass a Granit at
21 000 like the ammunition ships. What it lacks is a replenishment rig, and that is where the
cost sits instead of in a ceiling: **45 points/sec against an AOE's 120, and 8 kn on a hull that
makes 33.** It carries anything, slowly, very nearly stopped.

Boris Chilikin's 13 000 ceiling is threaded deliberately between SS-N-22 Moskit (12 300) and
SS-N-19 Granit (21 000) — Granit's angled below-deck silos genuinely are not reloadable at
sea. Kazbek gets no `SovietAdvancedASM` line on purpose: every round in that category costs
7740 or more, so the 2000 ceiling blocks it anyway and a stocked-but-unreachable category is
just a dead line in the supply panel.

### The new modern hulls

New unit ids cloned from vanilla donors — the donors are untouched and both ships coexist,
exactly as `integration/ran-fleet` does it. Donors are picked on hull length, because the
mesh is what the player sees.

| Bloc | Class | Donor | Ships | Pool | Ceiling |
|---|---|---|---|---|---|
| BLUE | **Supply-class T-AOE** | Sacramento (242 m ← 229 m) | Supply · Rainier · Arctic · Bridge | 700 000 | **none** |
| BLUE | **Lewis and Clark T-AKE** | Kilauea (172 m ← 210 m) | Lewis and Clark · Sacagawea · Amelia Earhart · Washington Chambers | 550 000 | **none** |
| BLUE | **Henry J. Kaiser T-AO** | Teide (118 m ← 206 m) | Henry J. Kaiser · John Lenthall · Walter S. Diehl · Rappahannock | 80 000 | 2 000 |
| BLUE | **Mashuu-class AOE** | Sacramento (242 m ← 221 m) | Mashuu · Omi | 250 000 | 5 000 |
| BLUE | **Tide-class AOR** | Sacramento (242 m ← 201 m) | Tidespring · Tiderace · Tidesurge · Tideforce | 180 000 | 5 000 |
| RED | **Type 901 Fuyu AOE** | Sacramento (242 m ← 241 m) | Hulunhu · Chaganhu | 400 000 | 9 000 |
| RED | **Type 903A Fuchi AOR** | Boris Chilikin (162 m ← 178 m) | Taihu · Chaohu · Honghu · Luomahu | 220 000 | 5 000 |
| RED | **Project 23130 Akademik Pashin** | Kazbek (145 m ← 130 m) | Akademik Pashin | 90 000 | 2 000 |

The Kaiser is the weakest match by a distance — the Teide is the only proper fleet-oiler
silhouette in the collection and it is 88 m short. If a better donor ever appears, it is a
one-line change in `CLONES`.

**The bloc split is why the last two exist.** Before them the modern half of this table was
five BLUE hulls and one Chinese one, and RED's only other choices were the Boris Chilikin, the
Kazbek and the Don — all Cold War. A RED task force in 2025 had a supply ship; it did not have
a modern one. The bloc also rides in the mission editor: the `Type=` line reads
`Replenishment (BLUE)` or `Replenishment (RED)`, so the eight group into two adjacent blocks
in the unit list instead of scattering through *Fleet Auxiliary*.

The Fuchi and the Pashin are **unarmed**, and that is not an oversight. Their donors carry no
weapon mounts, the refit rule below forbids adding geometry that is not in the donor mesh, and
both real ships are unarmed too — the Pashin has provision for two AK-630 that were never
fitted. Give them an escort.

### The refit

A clone is its donor plus a supply block, and for five of the eight that donor is a 1960s
Sacramento. Left alone, a 2017 Chinese replenishment ship sails with an SPS-40, a NATO Sea
Sparrow launcher and an AN/SLQ-32 — a US Navy fit twenty years older than the ship, on the
wrong navy. So each clone's systems are retuned to its own flag and decade:

| Bloc | Ship | Search | EW | Point defence |
|---|---|---|---|---|
| BLUE | Supply T-AOE | AN/SPS-49(V)5 · AN/SPQ-9B | SLQ-32A · SLQ-32(V)6 | Phalanx 1B · **ESSM** in the Mk29 (500 pts) |
| BLUE | Lewis and Clark T-AKE | AN/SPQ-9B | SLQ-32A | Phalanx 1B · **Mk110 57 mm** replacing the 3″/50s |
| BLUE | Henry J. Kaiser T-AO | AN/SPQ-9B | — | Bofors 40 mm **L/70** replacing the L/60 |
| BLUE | Mashuu AOE | OPS-48 · OPS-20 | **NOLQ-2** | Phalanx 1B · ESSM (500 pts) |
| BLUE | Tide AOR | **Artisan Type 997** · SharpEye | **Thales UAT** · Type 1048 | Phalanx 1B · **Sea Ceptor** in the Mk29 (free — see below) |
| RED | Type 901 Fuyu | **Type 382 · Type 364 · Type 347G** | **RJZ-726** | **Type 730 ×2** (30 mm magazine) · **HQ-10** in the Mk29 (320 pts) |
| RED | Type 903A Fuchi | Type 364 | — | unarmed |
| RED | Project 23130 | MR-760 | — | unarmed |

**The rule is retune, never restructure.** Exactly three keys are ever rewritten: `SystemName`
inside a `[SensorSystemN]` or `[WeaponSystemN]` section, and `Ammunition1` inside a
`[WeaponMagazine*]` section. `Mount`, `Collider`, `Container`, `Gun`, `FiringArcs` and every
mesh section stay the donor's, because those name geometry that exists in the donor model and
nowhere else. A refit therefore changes what a system *does*, never what it looks like — the
Type 901 still shows Phalanx barrels while shooting like a Type 730. That is the same trade the
donor choice already makes.

Half-swaps are the trap, and the table is what closes it: giving the Type 901 a Type 730
without moving its magazine from `usn_cal_20mm` to `plan_cal_30mm` would have left it with a
CIWS and nothing to fire. Both live on one row.

**Missile launchers keep their `SystemName` and are refitted through the magazine instead.**
That is the one exception to "a SystemName is behaviour", and it is not obvious: `[MK29]`
declares eight `AttachmentPosition` entries and `[HQ-10_24]` declares twenty-four, and those
are mesh-relative coordinates for where each round is *drawn* on the mount. Swapping the Type
901's Mk29 to an HQ-10 launcher — the obvious move — would have rendered twenty-four missiles
at another launcher's geometry on a box with eight rails. So the Type 901 fires HQ-10 *from a
Mk29*, and the Tide fires Sea Ceptor from one. Guns and sensors carry no such geometry —
`[MK15]` and `[Type_730]` are rates, arcs and effects — and swap freely.

**A magazine swap changes what the ship costs to replenish, so the lists are ordered by price,
not by name.** `usn_rim-162` exists and would have won the ESSM list on name alone — and it
carries no `AmmoPoints` at all, so it would have turned the Supply-class and Mashuu's
462-point Mk29 magazine into a free one and quietly undone the metering on two ships. Both
`-162a` variants are priced at 500. Same trap on the Chinese side: the `pla_hq-10` copy the
collection loads is stamped *REQUIRES STATS REVISION* and is unpriced, while `plan_hq-10` is
320. Every fallback tail is the **donor's own round**, because falling back must never cost
less than changing nothing. The build log prints the price either side of each arrow —
`usn_rim-7m(462)->usn_rim-162a(500)` — which is what makes a list ordered wrong look wrong.

The Tide is the one accepted exception: no priced Sea Ceptor exists. `mbda_camm`,
`mbda_camm-er` and `rn_seaceptor` all lack `AmmoPoints`, so its magazine refills free.
Pricing another mod's round is not this pack's job — 63 ship-launched rounds in the collection
are already in that state, and the metering exists for heavy strike rounds, not point defence.

#### Can armed suppliers replenish each other in a loop?

A fair question once the clones carry weapons, since a supplier is a receiver too. The answer
is **no perpetual-motion loop, but one hole that had to be closed.**

*Pools are finite and they deplete.* `AmmoCapacity` is a stock, not a rate. RE-power's own
reference doc sizes it from tonnage — *"based on the Ural Truck (7.9t weight, 6800 AP -> ~861
AP/t) … I used 600 AP/t"* — and records that **`Unlimited` does not actually work**, which is
why every supplier here carries a real number, 15 000 to 700 000. Two ships passing rounds
back and forth move points between pools and magazines; they do not create them.

*Every supplier can refill every other supplier, and that is intended.* All 19 carry
`TargetTypes=Vessel,Submarine`; every round any of them holds is uncategorised, so gate 4
never applies; and the dearest is ESSM at 500 against a lowest ceiling of 2 000, so gate 3
never bites either. A sister ship topping up your CIWS is the mechanic working.

*The hole was the unpriced round.* A round with no `AmmoPoints` costs the giving ship's pool
**nothing** — it is the one shape in this mechanic that is genuinely unlimited rather than
merely generous. Of the 30 units in the whole collection with a live supply block, **not one
carries an unpriced round in its own magazine**. The refit nearly made this pack the first,
twice: `usn_rim-162` would have won the ESSM list on name and is unpriced, and *both* Chinese
30 mm rounds are unpriced — on a magazine holding twenty thousand shells. Neither would have
tripped any other gate; the file is valid, the round exists, the fidelity check passes. Only
the price is missing.

So `free_round_check()` now runs after every build and fails it: **a supplier's magazine may
not hold a round that replenishes for free.** The Type 730's magazine takes vanilla's AK-630
round `wp_cal_30mm` at 1.06 a shell — the lineage the Type 730 descends from, and already
what `plan_cg_type1164e` fires in this collection — rather than the free `plan_cal_30mm`.

One argued exception, registered in `FREE_ROUND_ACCEPTED`: the Tide's Sea Ceptor. No priced
CAMM exists — `mbda_camm`, `mbda_camm-er` and `rn_seaceptor` all lack `AmmoPoints` — so the
alternatives were an American ESSM on an RFA tanker, or overriding Euromod's round to set a
price this pack has no business setting. 24 rounds on one hull is a bounded exposure; a free
20 000-round CIWS magazine was not.

*What the pack cannot ration at all.* Gate 5 is this pack's doing — before it, 2 217
launchers could not be reloaded by anything. **349 of them hold a round carrying neither
`AmmoPoints` nor a `SupplyCategory`**, and for those no gate can ration the transfer: gate 3
compares against a price that is not there, gate 4 against a category that is not there. 37
rounds are behind that number, and the heavy end of it is real — `plan_yj-18a` (50
launchers), `wp_ss_n_27` (Klub, 32), `wp_ss_n_26a` (Oniks, 30), `plan_yj-20` (17),
`plan_yj12_ship` (11), and the `wp_r-39` SLBM tubes, which the flag makes reloadable at sea.

The metering cannot reach them by construction: `METER_THRESHOLD` is a *price*, so a round
with no price can never be tagged — and these rounds carry no `Mass` key either, so there is
no other signal to size them by. A rule would have to be a hand-written list, which is exactly
what this pack learned not to do. So the build prints the number and the rounds behind it
every run, and it is upstream's to fix: setting another mod's prices is not this pack's job.

*And for scale, the largest unlimited source in the collection is not ours.* RE-power's shore
facilities — `nv_pt_boats_docks`, `nv_pt_boats_docks_small`, `nv_headquarters` — carry
`AmmoCapacity=9999999999` with `MaxAmmoPoints` commented out and a 3 nmi reach. Any vessel
alongside one draws any round, at any cost, effectively forever. That is a deliberate choice
about shore bases, and it dwarfs anything a ship-to-ship pool can do.

**No `Ammunition=` line is added to a refitted launcher, and none is needed.** Red Storm
Arsenal's own HQ-10 blocks carry one beside their `AssociatedMagazine=`, which raises the
question. Counted rather than guessed: across vanilla and every mod there are **2 529
magazine-fed missile launchers with no `Ammunition=` line against 44 that have one**, and the
vanilla Sacramento's own Mk29 is one of the 2 529. What a magazine-fed launcher requires is
`PreloadAmmunition=True` — the comment on that very block says so — and the donor already has it.

**Every slot is a preference list, not a name**, and the builder picks the first entry your
collection actually defines. The good radars live in Red Storm Arsenal, Euromod, the PLAN packs
and Russian Navy 21; hard-coding one would silently break the ship for anyone not running that
mod. Every list ends in a name **vanilla itself** carries, so the floor is always reachable —
and the build log prints the arrow it took for each ship, which is the only way to see whether
a slot got what it asked for or fell through to the tail.

### The metering

Every modern VLS round in the collection — SM-2/3/6, ESSM, RAM, Tomahawk, LRASM, NSM, Kalibr,
Onyx, Zircon, YJ-18 — carries **no** `SupplyCategory`. Turn the supply system on and stop
there and a single 600 000-point pool hands out 138 Tomahawks with nothing rationing them.
So the heavy ones get one of two new categories. **Which rounds those are is derived from the
data on every build, not hand-listed** — a hand-written list looked reviewable and was wrong:
it caught the dash-named vanilla and Euromod ids and missed Red Storm Arsenal's entire
underscore-named parallel family, where `usn_rgm_109c3` alone sits in 90 launchers. A round is
metered when **all** of these hold:

- some vessel carries it;
- `Type=Missile` — torpedoes and ASROC stay commodity ordnance, and the ones worth counting
  already carry vanilla's `AirTorpedo` or `ALWT`;
- `TargetType` is `ASuW` → **`SEST_LandAttack`**, or `AAW` → **`SEST_LongRangeSAM`**.
  `TargetType=ASW` is a stand-off ASW round (SS-N-14/16) and stays free;
- `AmmoPoints > 2000` — above
  everything meant to top up anywhere — VL-ASROC 1217, SM-2MR 1400–1768, Harpoon 1725, Exocet
  and YJ-83 1675, ESSM 500–700, RAM 126–150, every gun and CIWS round — and below the cheapest
  strike and area rounds (Otomat-family 2422, SM-2ER 4080, Tomahawk 4350);
- it declares no `SupplyCategory` already — vanilla's own six categories win;
- **no aircraft hangs it on a station, directly or via an `#!alias` descendant** — an alias
  file inherits the tag from its target, so a parent is only taggable if its whole family is
  clear. (Today this excludes nothing: every real conflict turns out to be a land unit.);
- **no land unit carries it** — the three land suppliers stock no categories at all, so
  tagging a round they service takes away the one supply path the game already ships working.
  Red Storm Arsenal's `usa_tomahawk_launcher` fires `usn_rgm-109b`, which is exactly why that
  round is left free.

Lookups are **case-insensitive** (the game runs on NTFS; the Visby hangs `swe_RBS15_mk4`, the
file is `swe_rbs15_mk4.ini`) and alias chains are resolved before judging a round.

That comes to **87 rounds** on the 24 Sep 2026 export (56 land-attack, 31 area-SAM) and 8
deliberate exclusions, all of them land-battery rounds.

Ten of the 87 are files another SEST pack already ships: SEST Collection Fixes owns the NSM
(`usn_rgm_184a`), the three SM-3s and two Euromod SM-6s, and SEST Intercept Model owns Red
Storm Arsenal's three SM-6s and the Korean K-SAM II. Two packs cannot ship one path, and
forking the upstream copy instead would throw away what those packs fixed, so the owning
builder tags its own copy with the same `tag_ammunition()` from `integration/common/ras.py`.
This builder then checks both directions: every metered round a sibling owns must carry
exactly the category the rule derives, and every `SEST_` category a sibling declares must be
one the rule still selects. Anything else fails the build. Lookups are case-folded here too:
`usn_ddg_burke_f3_concept` hangs `usn_rim-161D` and everything else `usn_rim-161d`, which on
the player's disk are one file, so they are judged once, under the file's own name.

The builder prints four deterministic audit lists on every
run — metered, excluded (with the reason), heavy uncategorised rounds nothing carries, and the
**63 ship/sub-carried missiles with no usable `AmmoPoints`** anywhere in their alias chain.
Those 63 cost nothing and can never be metered; inventing prices for them would change every
magazine that holds them, so they are reported and left to their upstream mods.

Four rounds also get two stripped keys put back. The two lines are inserted into the copy the
game actually loads, **not** a wholesale revert to vanilla: `3395022688`'s `wp_ss-n-19` differs
from vanilla by 118 lines, and reverting it would quietly undo that mod's entire point
(Power 137→82, ImpactSize VeryLarge→Large, the sea-skimming profile). Only the missing
`AmmoPoints` and `SupplyCategory` lines move; `tools/check_pack_fidelity.py` proves every other
byte matches upstream.

| Round | Restores | Stripped by |
|---|---|---|
| `usn_rgm-84d` | 1725 / Harpoon | Mogami-class Frigate (3456859157) |
| `usn_agm-84d` | 1350 / Harpoon | 3430135740 |
| `wp_ss-n-12` | 7740 / SovietAdvancedASM | Tu-95 with AS-15 (3395022688) |
| `wp_ss-n-19` | 21000 / SovietAdvancedASM | Tu-95 with AS-15 (3395022688) |

`usn_rgm-84d` matters most: the whole Euromod Harpoon Block II tree aliases it, so today that
entire family costs zero points and carries no category at all.

## Speed, range and units

`SupplyRange` is **nautical miles**, not statute — the ini comment says "In miles" but
`language_en/ui.ini:2685` renders it `Supply range: ${SupplyRangeInMiles} nmi.`

`MaxOwnVelocity` is 13 kn for blue-water hulls, not the commented template's 6. Real underway
replenishment runs at a base course and speed of 12–16 kn; 6 kn is not RAS, it is an alongside
transfer. 13 sits **below** the top speed of every blue-water supplier here (Sacramento 26,
Kilauea 20, Boris Chilikin 16, Sealift Pacific 16, T2 14, Kazbek 14, Don 18), so replenishing
costs the task force its speed of advance and is a real tactical decision. Receivers get 3 kn
more headroom, preserving the supplier<receiver relationship the vanilla template already has
at 6/10, so an escort settling onto station does not abort the transfer on a momentary
overspeed. Two hulls are clamped because 13 would be above their top speed: Teide and HMAS Supply,
both 12 kn. The Delvar (8) and the Don tender (5) sit *below* their hull speed of 11 and 18
on purpose — a 64 m coastal auxiliary and a Project 310 submarine tender do alongside work,
not underway RAS.

## Submarines, and the surfacing question

Every supplier — the ten patched hulls, the eight clones and HMAS Supply — carries
`TargetTypes=Vessel,Submarine`, so a boat can rearm from whatever it reaches, with each
supplier's own ceiling, pool, categories, range and speed gates deciding what actually moves:
an oiler passes a surfaced boat its torpedo-class rounds while Kalibr-class weapons need an
ammunition ship, exactly as for surface receivers. No combatant gains a supply system.
`Submarine` as a value is field-proven — RE-power's Don tender and Sealift Pacific run it —
but always alone; the two-value `Vessel,Submarine` list rides on the only multi-value
precedent in the corpus (`Aircraft,Helicopter` on the KC-130s) and is test 1 on the checklist.

**TESTED IN GAME, 2026: a submerged submarine DOES replenish.** The engine applies no
surfaced-state check of its own. This was the pack's one open blocker and it resolved the
unwelcome way: there is no data-side fix, because no supply key anywhere mentions depth or
surface state, RE-power's own submarine suppliers carry no such key, and `language_en/ui.ini`
offers only the generic `Replenishment unavailable.` string. The one candidate that looked
like a lever — `EnabledSurfaced`, 90 occurrences — turned out to be cosmetic: it appears
*only* in `[Sail_Submerged]` / `[Sail_Surfaced]` mesh sections, 45 pairs, swapping the
conning-tower model. It gates nothing.

**Decision: underwater resupply is left enabled, as a house rule rather than a mechanic.**
Surface your boats. This is a deliberate choice to keep the capability rather than lose
surfaced rearm along with it, and it is revisitable — dropping `Submarine` from
`SUPPLIERS` in `integration/common/ras.py` closes it completely, because RE-power's only
other submarine-capable unit is `nv_pt_boats_docks_small`, a dock, where a boat *should*
rearm. All 14 of its merchant suppliers are `TargetTypes=Vessel` and cannot touch a
submarine. So the at-sea case is entirely ours to give or withhold.

What this pack will NOT do is fake the restriction by rewriting every submarine.

## Dependencies

None hard. The pack patches whatever it finds: the ten supplier hulls come from vanilla plus
Euromod Cold War Spanish, and the launcher fix is a unit rule that covers every captured mod
it finds a bare launcher in (52 at the 22 Dec 2026 export). `MODERN_SOURCES` now only scopes
the repairs of broken store references.
The eight new hulls ride vanilla Sacramento / Kilauea / Boris Chilikin / Kazbek and Spanish Teide
meshes, so those must stay enabled. RE-power (3605013271) is optional and complementary.

The refit is the one part that is **built against your collection rather than shipped fixed**.
Its preference lists resolved to Red Storm Arsenal, Euromod, Modern US Navy, the PLAN packs and
Russian Navy 21 on this build; disable one of those and *rebuild* and the affected slots fall
back to a vanilla system instead. Disable one *without* rebuilding and that slot names a system
the game cannot find — so re-run the builder after changing your subscriptions, which is what
`tools/check_dependencies.py` now checks for: it resolves every `SystemName` the packs ship and
fails on any this repo introduced that nothing defines.

RE-power now has a `mods[]` entry in `data/mod-catalog.json` (`re-power-resupply`) and is
exported under `mods-source/3605013271/`, so the conflict tooling sees it.

## Install

Nothing special: this pack is consolidated into `SEST_Integration` like every other, and the
load order does not change.

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\install-sest-packs.ps1
```

## First-flight checks

These are the things that cannot be settled from the files, in the order worth testing.

1. **The system-name question is settled** — the pack emits `SystemName=TruckSupplySystem`,
   the name all 23 of RE-power's field-tested ship suppliers use. Baseline check: put a
   Sacramento and a depleted escort in a mission, use the per-unit `Stores=` key
   (`Depleted | Few | Medium | Full`) to create a real deficit, and confirm the supply panel
   appears and transfers run.
2. **Does an Mk141 canister actually refill now?** This is the whole point of stage 4. A
   Mogami (Harpoon, 1725) or a Hobart (NSM, 8000) inside 0.5 nmi of HMAS Supply at 12 kn
   should take its anti-ship rounds back. HMAS Supply's ceiling is 8000 precisely so it
   clears the NSM its own fleet carries.
3. **`TargetTypes=Vessel,Submarine` as a two-value list — PROVEN in game.** Every supplier
   carries it and it parses: submarines and surface ships both receive. RE-power only ever
   uses one value per hull, so this was the riskiest line in the pack — if the comma had not
   parsed, all 19 suppliers would have failed at once, not just the submarine half. The
   fallback is no longer needed, but for the record it was two `[SupplySystemN]` blocks per
   hull, one per target type.
4. **Whether a category-tagged round also charges the points pool** is unknown — the
   flight-deck side runs the two ledgers independently, but there is no working supplier-side
   example. The numbers are safe under either reading; the *feel* will differ.
5. **`AmmoLoadSpeed` is per-target by inference**, from the vanilla `MaxTargets` comment
   "(same speed per target)". If it turns out to be divided among targets, every `MaxTargets=2`
   hull halves in throughput and the rates want roughly doubling.

## In-game test checklist

These cannot be run from the repo — the game is Windows-side. Until they pass, treat the
submarine half and the metering economy as provisional.

1. Surfaced submarine replenishes from an oiler (basic rounds only).
2. Heavy round rejected by an oiler's 2000-point ceiling.
3. The same round transfers from an AOR / ammunition ship whose ceiling admits it.
4. Don-class tender replenishes a surfaced boat.
5. At least one modern clone (T-AOE / T-AKE / Mashuu / Tide / Type 901) supplies.
6. ~~Periscope, shallow, deep and very-deep depth all refuse replenishment.~~ **FAILED — tested, a submerged boat replenishes. No engine-side depth check exists. Accepted as a house rule; see above.**
7. A boat diving mid-transfer stops the transfer by the next `UpdateDelay` tick. *(Expected to fail for the same reason — untested.)*
8. No ordnance-point or category deduction after a rejection or interruption.
9. Out-of-range and over-speed both refuse replenishment.
10. A bare (canister/tube) launcher and a magazine-fed launcher both refill.
11. An ordinary combatant with no supply system cannot supply anything.
12. Land-launcher resupply (Ural/M923/depot) and aircraft deck rearming are unaffected.

Tests 6–8 double as the verdict on the surfacing blocker above: if 6 fails, the engine does
not gate depth and the restriction cannot be provided from data.

## Known gaps

- **A hull copy in the published item also carries measured sizes; 118 copies are still in the
  item (MNO 1.2.16), and 18 hulls whose copies left it have no sizes until the fill-in files
  below ship (found 22 Dec 2026, checked again 29 Dec 2026).** When a mod is
  uploaded from the game's Workshop page, the game measures the 3D model of every unit file in
  the folders `vessels`, `aircraft`, `land_units`, `biologic` and `ammunition` and writes
  `FrontalArea`, `SideArea`, `BottomArea` and `Volume` into the file. The two game builds do
  it differently:
  - Build 261216 (beta) writes them to `[Measured]` (`BakeFile`, bake version 8), takes
    `[General]` sizes out of a file it measures for the first time, and reads `[General]` first
    and `[Measured]` second (`SeaPower.MeasuredData.Read`).
  - Build 261116 (default) writes them to `[General]` and reads only `[General]`. A
    `[Measured]` section means nothing to it.

  For a ship the areas set the bow-on sonar echo (side echo plus ten times the logarithm of
  frontal over side area), the hull-area sonar model where the author defines an
  `ActiveReturnCurve` (beta), the head-on radar size (default build: the broadside one times
  frontal over side area), the area a gun sees, and the height a gun aims at. `Volume` is read
  for rounds only.
  MNO 1.2.2 was uploaded on the beta build, so each of its 326 copies carried sizes in
  `[Measured]` and none in `[General]`. For 136 of them the author's own file, as on the
  owner's PC that day, gave no `[Measured]` size for at least one of the four: 91 have none at
  all, and 45 have sizes in `[General]` (27 all four, 18 without the volume). Those 45 come
  from 12 mods, eight of which carry such sizes on every hull, in the format the game writes:
  they read as the default build's upload measurement, not as typed by hand.
  On the default build, then, none of the 326 hulls has a size while MNO's copy is in the
  item, and for the 45 the copy hides sizes the author's file does give.
  - **In this tree** those 136 sets of sizes are kept in `measured-sizes.json`, and
    `stage_measured_sizes` writes a fill-in file `vessels_overwrite/<hull>_Sizes_SEST.ini` for
    each hull that still needs one (109 at this capture). A fill-in is a `#!prepend` file: the
    game reads it after the hull's own files and keeps the first value of a key, so it counts
    only where the author gives no size, it stops counting by itself the day the author uploads
    with measured sizes, and it never beats a size in the author's `[General]`.
    `vessels_overwrite` is not among the folders the upload measures, so the files reach the
    Workshop as written. The default build does not read `[Measured]`, so there a fill-in
    does nothing: the 91 hulls have no size on that build, with MNO's copy or without it.
  - **Checked 29 Dec 2026 with the game's own compiled reader of both builds, run outside the
    game** on the mods as captured and MNO 1.2.16, for all 138 hulls of the two lists. Beta:
    120 hulls have all four sizes with 1.2.16 as published and 18 have none; with the fill-ins
    all 138 have them, with the copies in the item or without them; without copies and without
    fill-ins 91 have none. Default build: 1 of 138 has sizes today and 27 once the copies are
    gone. No size is lost and no reload flag changes in either build. Seen in the running game on
    29 December 2026 (beta, MNO 1.2.17): in Mod Manager > Modding Tools > Sonar Test, target
    `F125 Baden-Wuerttemberg-class` at aspect 0 reads 18.6 dB, as with its size file; without
    it, it would be 12.5 dB (the page prints hull areas for submarines only).
  - **For the 45 hulls with sizes in `[General]`** the game reads the author's numbers again
    once the copy is gone. On the beta they take the place of the newer measurement in MNO's
    copy: the frontal area differs by 5 % at the median and the side area by 6 %, five hulls by
    more than a fifth on one of the two (`tha_cvl_chakri_naruebet` most, 42 % and 68 %), which
    moves the bow echo by 1.3 decibels at most. On the default build they take the place of nothing, which is a
    gain. They turn into `[Measured]` ones by themselves when the author next uploads on a
    build that writes that section. Keeping MNO's newer numbers over the author's would take an
    `#!extend` file that sets them in `[General]`, which would then also beat the author's next
    measurement until MNO is rebuilt; that is the owner's call and is not built.
  - **In the published item** MNO 1.2.3 removed 187 of the copies and kept 139: the 136 above,
    the Wasp (replaced on purpose in 1.2.2), and two kept by a mistake of the model then in use
    (`ran_ffg_adelaide_ffg_upgrade`, `usn_ffg_oliver_hazard_perry_vls_refit`: their author
    names a chaff launcher's section twice, and the game ignores the second, with or without the
    copy). Of the 138 without the Wasp, 118 are still in MNO 1.2.16. Eighteen Spanish and German
    hulls left it without a fill-in and read as unmeasured since. `usn_cg_ticonderoga_vls_2027`
    left with its author's sizes in place, and `rn_type23_refit` is now MNO's own stand-in for a
    ship whose mod is gone, so it must stay. The 118 differ from their authors' files of today
    in the sizes and the reload flag only, and hide any update those authors make next. They can
    leave the item together with the fill-ins; adding the fill-ins first, with the copies still
    there, changes nothing for those 118 and gives the eighteen their sizes back.
  The comparison with the installed item is not reproducible from the repository (it needs the
  installed files and the authors' current ones); its scripts and results were handed to the
  release with the 1.2.3 record.
- **4 modern hulls still name a store nothing in the collection defines** — `plan_cv_type_003`
  (`plan_f3200a`), `rnn_ffg_Van_Galen` (`wp_deploy_mine`), and `usn_lha_tripoli` /
  `wp_bdk_ivan_rogov_90` (amphibious `_spawner_` ids). They are patched anyway; the weapon
  holding the store has no round with or without this pack. `tools/check_dependencies.py`
  and `tools/check_weapon_employment.py` both report such inherited references without
  failing, and fail any this repo introduces.
- **The 12 hulls the pack still ships whole are frozen at the export they were built from.**
  A whole file is a whole-file override, so an upstream update to one of them does not reach
  the game until the pack is rebuilt. Rebuild after every export; see
  `docs/packaging-and-recovery.md`.
- **No shore-side counterpart.** All 40 vanilla `port_*.ini` objects and every dock have zero
  supply keys, and no mod adds a land supply source.
- **A carrier still cannot rearm its air wing at sea.** There is no way to top up a
  `FlightDeck_` magazine from a supplier. A task force can refill its VLS and not its
  squadrons — an asymmetry you will notice.
- **No mission-scope override.** Only the `FlightDeck_` family can be overridden per mission,
  so tuning a leaner or richer supplier means editing `integration/common/ras.py` and
  rebuilding.

## Rebuilding

```bash
python3 integration/replenishment/build_patch.py
```

Validates before writing a byte: every supplier hull and clone donor exists, no clone id
collides with an upstream unit, every tagged round resolves and hangs on no aircraft, every
restoration is still needed, and no path is one another SEST pack already owns — except a
metered round, which the owning pack must already carry under the right category.

The tuning table lives in `integration/common/ras.py` and is shared with
`integration/ran-fleet/build_fleet.py` (HMAS Supply, plus the launcher fix for all seven RAN
hulls), `integration/jmsdf-mogami/build_patch.py` (the Mogami's Mk141 canisters) and
`integration/allied-fixes/build_patch.py` (HMS Ocean), and its `tag_ammunition()` with
`integration/collection-fixes/build_patch.py` and `integration/intercept-model/build_patch.py`
(the metered rounds they own). Those packs own those files, and two packs shipping different
bytes at one path is an unconditional consolidation failure — so the transform is imported,
never duplicated.

`tools/check_pack_fidelity.py` proves every file this pack ships is its upstream plus only the
intended insertions, and `tools/check_reloadable.py` reports what still cannot be reloaded at
sea and why.
