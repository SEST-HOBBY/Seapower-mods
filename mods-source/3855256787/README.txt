ADM-160-N MALD-N - Sea Power mod
================================
Networked Navy Miniature Air-Launched Decoy. Carried by the US Naval Aviation Super Hornets and launched like a
stand-off weapon; about two seconds after release the included plugin turns it into a decoy aircraft that pretends
to be a chosen fighter, patrol aircraft or bomber - on enemy radar, to enemy ESM and in the enemy's identification.

Installation
- Needs a plugin loader (Keel or BepInEx 5). ADM160N_Decoy.dll (compiled, plugin v2.4.5) is included.
- Enable the mod in the mod manager. If another mod also patches the Super Hornets' loadout lists (e.g. FAMM and
  MACE Loadouts, X-68A LongShot), use Air Loadout Selector to merge them:
  https://steamcommunity.com/sharedfiles/filedetails/?id=3853302077
- Rebuilding the plugin (only after editing plugin_src\ADM160N_Decoy.cs): double-click plugin_src\build.bat. It
  compiles with the .NET compiler that ships with Windows and shows "BUILD OK" or the errors (also in build_log.txt).

Requirements
- Plugin loader (Keel or BepInEx 5).
- US Naval Aviation (3737267013): the jets, AIM-9X/AIM-120D/AGM-88G, and the F-35, F/A-18 and P-8 the decoy copies.
- Euromod - Anchorchain Expansion Pack (3784474738): SATCOM link for the store phase.
- Optional: Combat Cost Tracker (3807187341), Sea Power Dynamic RCS, Sea Power CEC; an F-16 mod with the USAF
  F-16CM Block 52 (AN/APG-68(V)9) and an F-15EX mod (usaf_f-15ex_SEII, AN/APG-82(V)1) for those two SAS modes to be
  identified as F-16 / F-15EX (see "How the enemy sees it").

Loadouts (F/A-18E, F/A-18F, F/A-18E Block III, F/A-18F Block III, F/A-18F Block IIIC)
- Decoy ADM-160-N MALD-N: 2x AIM-9X, 2x AIM-120D, 6x ADM-160-N (stations 3/4, 19/20, 21/22), centre tank.
- SEAD ADM-160-N MALD-N: 2x AIM-9X, 1x AIM-120D, 2x ADM-160-N (3/4), 4x AGM-88G, centre tank.

How it works in game
- Fire it like a strike weapon: at a ship, land unit, installation or a point. Store phase: GPS/INS at launch altitude,
  SATCOM mid-course link, retargetable. It drops for 1.5 s and the wings unfold.
- About 2 s after release the plugin replaces the store with the aircraft "ADM-160-N MALD-N" (usn_adm-160n_uav) at the
  same position, heading and speed, flying to the target / aimpoint. Give it waypoints like any aircraft.
- Your decoys start in EMCON (silent: no SAS, no jamming) - select one and lift EMCON (Shift+E) to start emitting.
  Decoys launched by AI aircraft start emitting at once.
- No weapons, no home base; when its range (~500 nm) is used up it falls. Ctrl+Shift+D scuttles the selected decoy.

SAS Emitter (Signature Augmentation System)
- Makes the decoy look like a chosen aircraft: radar cross-section raised to that aircraft's size (never below the
  bare decoy, RCS 0.1), plus a low-power copy (about 1/4 power, 25 kW at most) of that aircraft's radar:
    Auto               copies the launching jet (an F/A-18 from a Super Hornet) - default at launch
    F-35 (beast mode)  RCS 2     F-35 with weapons on external pylons; AN/APG-81 AESA, X-band 10 kW
    F-16               RCS 5     AN/APG-68, X-band 2.5 kW
    F/A-18             RCS 8     AN/APG-79 AESA, X-band 2.5 kW
    F-15EX             RCS 20    AN/APG-82 AESA, X-band 5 kW
    P-8                RCS 150   AN/APY-10 search radar, X-band 25 kW
    B-52               RCS 300   AN/APQ-166, Ku-band 25 kW
    Off                bare decoy, no emissions
  Fighter sizes follow Sea Power Dynamic RCS's clean airframes plus weapons on pylons; P-8 and B-52 the stock game.
- Only ONE SAS emitter can ever be on; the plugin refuses every other one, including the game's "all radars on".
- Change mode: select the decoy and press Ctrl+Shift+M (Auto -> F-35 -> F-16 -> F/A-18 -> F-15EX -> P-8 -> B-52 -> Off),
  or switch one "SAS Emitter: <aircraft>" sensor on in its sensor panel (it becomes the mode; switching it off = Off).
- EMCON (Shift+E): emitters off and RCS back to the bare decoy. Out of EMCON the current mode comes back.
- The SAS size is applied where the game builds each radar's echo of a target, after Sea Power Dynamic RCS's own
  aspect calculation - so it works with or without that mod.
- Status strip: with a decoy selected, a thin strip just above the game's bottom unit bar shows its SAS mode, RCS and
  emitter state, or "SAS silent (EMCON)". Floating panel with every decoy: Ctrl+Shift+O (off by default).
- The SAS emitters are transmitters for enemy ESM, not radars: they never produce contacts of their own (a large target
  within ~5 nm can still be picked up). The ESM and RWR are the decoy's real sensors.

How the enemy sees it
- ESM classification: each SAS emitter is heard as the copied jet's own radar (UseSignature in systems/sensors.ini:
  F-35 AN/APG-81, F-16 AN/APG-68(V)9, F/A-18 AN/APG-79(V), F-15EX AN/APG-82(V)1, P-8 AN/APY-10, B-52 AN/APQ-166), so
  the classification lists that jet. The decoy itself is kept out of the game's signature database
  ([General] HideIn=Signatures), so ESM never lists "ADM-160-N MALD-N".
- Identification: when an enemy goes on to identify a decoy (ESM identification, datalink), it is identified as the
  copied aircraft, on the decoy's real side (copied types: usn_f-35c, usaf_f-16cm-bl52d, usn_fa-18e, usaf_f-15ex_SEII,
  usn_p-8a, usaf_b-52g; Auto = the launching jet itself). Only a close visual look reveals the real ADM-160-N, and that
  side then keeps the true identity. SAS Off = identified as itself.
- If the copied aircraft or its radar is not installed, that mode is not identified as anything else (it falls back to
  the decoy itself) - see the optional mods under Requirements. Change [SAS] DisguiseAs or a UseSignature to use
  another mod's aircraft.
- On your screen, an ENEMY decoy shows as the copied aircraft (labels and names) until your side tracks it visually
  (any visual sensor or TV seeker in its "detected by" list) or its SAS is Off; then it shows as the ADM-160-N for good.
  While it is disguised its 3D model is hidden from you, so the camera cannot give it away. Your own decoys always show
  as ADM-160-N MALD-N.

Mission editor
- Place the aircraft "ADM-160-N MALD-N" (usn_adm-160n_uav, from 2022) on any side, in the air, with waypoints. Its
  LOADOUT sets the SAS mode: Default = Auto (copies an F/A-18E), "SAS: F-35 (beast mode)", "SAS: F-16", "SAS: F/A-18",
  "SAS: F-15EX", "SAS: P-8", "SAS: B-52", "SAS: Off".
- The plugin takes over placed decoys about a second into the mission (SAS, RCS, fuel, debrief). UnlimitedFuel=True in
  the mission = never runs out (handy for testing). Placed decoys keep the EMCON state the mission gives them.
- AI aircraft with a decoy loadout (e.g. an enemy Super Hornet) launch decoys that emit at once in Auto.

Offensive jammer (MALDN_Jammer)
- MALD-J style stand-in noise jammer, S-, C-, X- and Ku-band, 0.4 kW peak, gain 6 dB, 30 deg jam cone, 200 km.
- Power matched to its engine: the TJ-150 turbojet (337 lbf, ~1.5 kN) drives a ~1.5 kW generator shared with the
  avionics and the SAS Emitter, ~30 % transmitter efficiency -> ~0.4 kW RF. It works by being close.
- Role Fighter,EW: the AI uses it; you can also order jamming as with other jammers. Off in EMCON.

ESM and datalink
- MALDN_ESM: wide-band ESM/ELINT, 1.5 deg bearings, fast identification. MALDN_RWR: warns when the decoy is searched or
  locked. Both share tracks with the force over the datalink, also in EMCON.
- MALDN_Link: tier-5 datalink source (Link 16 / TTNT class) - its tracks reach the whole force.
- With the Sea Power CEC mod the decoy is registered as a Tier 1 platform with Link 16 + TTNT + SATCOM uplink.

End of mission and costs
- A decoy counts as an expended munition, not a lost aircraft: no friendly-loss or enemy-kill score, not listed among
  lost or surviving units in the mission and campaign debriefs, and the launched ADM-160-N stays in the weapons report
  as expended, not "missed".
- Combat Cost Tracker (optional): ADM-160-N $450,000 per round (IOC 2022), $500,000 current; category Decoy. The decoy
  aircraft is priced 0, so each decoy is charged once, at launch. Prices are inline in ammunition/usn_adm-160n.ini
  [General] (WeaponCosts, CurrentYearCost, WeaponCostCategory) and aircraft/usn_adm-160n_uav.ini (AircraftCosts=0).
  The tracker hides the Decoy row by default (still in the totals): add Decoy to Order= in its
  systems/combatcosts/config.ini to see it. Estimates: MALD decoys were reported at nearly $300,000 each in 2020, the
  jammer version more.

Plugin settings: BepInEx\config\local.adm160n.decoy.cfg (created on first run)
- [General] SecondsAfterDrop, EmconOnLaunchV2 (your decoys start in EMCON, default true), AiEmconOnLaunch (AI-launched
  decoys start in EMCON, default false), AdoptPlacedDecoys (default true), ScuttleKey, VerboseLog, Rules.
- [SAS] AircraftModes (name|RCS|emitter|launcher name fragments;...), ModeOnLaunch (Auto/Off/1-6/name), ModeCycleKey,
  BlockEmitterDetection, IdentifyAsCopiedAircraft (default true), DisguiseAs (copied aircraft per mode, ';'),
  PlacedAutoAircraft (default usn_fa-18e), VisualDetectionReveals (default true), HideDisguisedModel (default true).
- [StatusBar] Show, BarHeightFraction, StripHeightFraction, StripWidthFraction. [Overlay] ShowPanel, ToggleKey, X, Y.
- [Debrief] CountAsExpendedMunition (default true). [CEC] Platforms, Tier, Datalinks.
- Log lines start "ADM-160-N", "SAS" or "[id=..]".

Known limits
- Saved games: a decoy in flight when you save is picked up again on load, but in the SAS mode of its loadout
  (Default = Auto) and with a fresh fuel budget; an enemy decoy you had seen through shows disguised again until your
  side has it visually again.
- While the jammer is on, enemy ESM also hears a jammer the copied jet does not carry, which can spoil the
  identification.
- Missiles guided by ExtendedGuidance's own seeker model still see the bare decoy.
- All performance figures are estimates.

Credits
- 3D model: "Low-poly 3D model of ADM-160 MALD" from CGTrader (royalty-free licence), converted for Sea Power: scaled to
  2.84 m / 1.7 m span, carried mesh with the wings folded forward into the belly wing slot, rear of the body closed with
  a panel and engine nozzle, repainted service grey with ADM-160N markings.
  https://www.cgtrader.com/3d-models/military/rocketry/low-poly-3d-model-of-adm-160-mald
- Pricing format: Combat Cost Tracker.
