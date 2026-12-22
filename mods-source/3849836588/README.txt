FAMM and MACE Loadouts - Sea Power mod
======================================
One mod for three new US low-cost strike missiles (it replaces the separate "AGM-189A Barracuda-500M",
"AHM-XX Blackbeard Hypersonic Missile" and "AGM-188A Rusty Dagger (ERAM)" mods - keep only this one enabled):
  FAMM  (Family of Affordable Mass Missiles) - AGM-189A Barracuda-500M   (usaf_agm-189a, usaf_agm-189a_rdp)
  FAMM  (Family of Affordable Mass Missiles) - AGM-188A Rusty Dagger / ERAM (usaf_agm-188a)
  MACE  (Multi-mission Affordable Capacity Effector) - AHM-XX Blackbeard (usn_ahm-xx_blackbeard)
All aircraft changes are #!extend patches in patches/aircraft/. The three F/A-18E/F Block III Super Hornets
get both missiles from one merged patch each (*_famm_mace.ini).

Uploading to the Workshop: start Sea Power > Mods > select "FAMM and MACE Loadouts" > Upload to Steam Workshop,
then add the required mods as "Required items" on the Workshop page.

##############################################################################################################
#  PART 1 - FAMM: AGM-189A BARRACUDA-500M
##############################################################################################################
Weapon ids : usaf_agm-189a     (fighter-launched round)
             usaf_agm-189a_rdp (Rapid Dragon round, released from the palletised box usaf_rd_box12)
New units  : usaf_mc-130j_rd   MC-130J Commando II "Rapid Dragon"
             usaf_c-17a_rd     C-17A Globemaster III "Rapid Dragon"

REQUIREMENTS
  - "F-16C Fighting Falcon (by ZeroTwo)"  Workshop 3758320372  (fighter loadouts)
  - "Lockheed AC-130"                     Workshop 3559495372  (MC-130J airframe, model, animations,
                                                                C130_Bay launcher, ALQ-172 / ALR-56 sensors)
  - "Euromod - Anchorchain Expansion Pack" Workshop 3784474738 (+ AnchorChain, MultiStageMissiles 1.6.0+)
                                                               (all Rapid Dragon loadouts - palletised boxes)
  No datalink plugin is needed: the Barracuda datalink uses stock game mechanics only (see DATALINK below).

FIGHTER LOADOUTS - USAF F-16CM Block 52 (patches/aircraft/usaf_f-16cm-bl52d_agm-189a.ini, native #!extend patch)
  "Strike AGM-189A"        2x AGM-189A (outer wing stations 9/10), 2x AIM-9X, 2x AIM-120D, wing + centre tanks, Sniper pod
  "Strike AGM-189A Heavy"  4x AGM-189A (stations 7-10), 2x AIM-9X, 2x AIM-120D, centre tank, Sniper pod
  The patch repeats the F-16 mod's AvailableLoadouts line with the two Barracuda loadouts added. If the F-16 mod
  (or another mod that replaces the F-16 file, e.g. an AGM-188A mod with ERAM loadouts) changes that list,
  add its loadout names to this one line, otherwise those loadouts disappear from the menu.
  Pylon fit: BARRACUDAPositions= in the patch (x,y,z offset from the station).

SUPER HORNET LOADOUTS - US F/A-18E/F and newer (patches/aircraft/usn_fa-18*_agm-189a.ini, native #!extend patches)
  "Strike AGM-189A"        4x AGM-189A on the wing stations (19-22), AIM-9X on stations 1-4, AIM-120 on 11, centre tank
  "Strike AGM-189A Heavy"  6x AGM-189A (outer stations 3/4 + wing stations 19-22), 2x AIM-9X, AIM-120, centre tank
  Each loadout copies that jet's own Anti-Ship Heavy layout (same missiles, tanks and hidden pylons) with the
  Harpoons/LRASMs replaced. Jets (EA-18G Growlers and the RAAF F/A-18F are not included):
    US Naval Aviation (3737267013): F/A-18E, F/A-18E Block III, F/A-18F, F/A-18F Block III, F/A-18F Block III (CFT)
  Red Storm Arsenal is not required or used (its F/A-18E/F are not patched).
  A patch for a mod you don't have is ignored. Pylon fit: BARRACUDAPositions= in each patch.
  AHM-XX Blackbeard compatibility: the Blackbeard mod also patches the three Block III jets. Because the last
  loaded patch sets the whole AvailableLoadouts line, both mods' patches for those jets now carry the same list
  (stock + Blackbeard + Barracuda loadouts), so load order does not matter. If Blackbeard is disabled, its two
  loadout names may still be listed on those jets. Original Blackbeard patches backed up in
  Downloads\Barracuda500\export\blackbeard_patches_backup.

AGM-188A RUSTY DAGGER (ERAM) - USAF F-16CM Block 52 (same F-16 patch)
  "Strike AGM-188A"        2x AGM-188A (outer wing stations 9/10), 2x AIM-9X, 2x AIM-120D, wing + centre tanks, Sniper pod
  "Strike AGM-188A Heavy"  4x AGM-188A (stations 7-10), 2x AIM-9X, 2x AIM-120D, centre tank, Sniper pod
  Weapon id usaf_agm-188a. Zone 5 Technologies' low-cost cruise missile for the USAF Extended Range Attack Munition
  (ERAM) programme: ~227 kg, small turbojet, ~380 kt, pre-programmed GPS/INS route, ~45 kg blast-frag warhead
  (Power=13, same as the Barracuda), 300 nm (low-altitude profile), land installations. IOC 2025 / FOC 2026. Combat Cost Tracker:
  WeaponCosts=246000 USD (US$825M FMS for 3,350 ERAM rounds).
  Rides on the same separate hardpoint as the Barracuda (stations 7-10, FAMM_Link datalink), pylon fit
  ERAMPositions= in the F-16 patch. Model: user-supplied Rusty Dagger 3D model, body simplified to ~9k triangles,
  2.64 m (104 in) long, wings stowed under the body at launch and swung out 60 deg after 1.5 s.
  Replaces the earlier stand-alone "AGM-188A Rusty Dagger (ERAM)" mod (MyCustomWeapons), which used a borrowed
  JASSM model and replaced the whole F-16 file.

RAPID DRAGON - MC-130J Commando II (aircraft/usaf_mc-130j_rd.ini) and C-17A Globemaster III (aircraft/usaf_c-17a_rd.ini)
  Only palletised Rapid Dragon is offered (the older loose-round loadouts were removed, 2026-12-05):
    MC-130J: "Default" / "Rapid Dragon AGM-189A Palletised (9)" (1 box), "Palletised Heavy (18)" (2 boxes), "Empty"
    C-17A:   "Default" / "Rapid Dragon AGM-189A Palletised (18)" (2 boxes), "Palletised Heavy (36)" (4 boxes), "Empty"
  The ramp opens and the aircraft drops each box (usaf_rd_box12) out over the ramp. Its parachute opens, it
  hangs nose-down and releases its 9 rounds row by row; each round (usaf_agm-189a_rdp) swings out its wings,
  lights its turbojet and flies to the box's target on GPS/INS + IR seeker.
  Targeting: the RapidDragon_BMS datalink sensor (systems/sensors.ini) is associated with the launcher. Track
  updates and retargeting in flight come from any friendly radar flagged HasDataLink=True that can see the
  target (e.g. an F-16's APG-68 or an AWACS), (stock Radio Command datalink, see DATALINK below).

DATALINK (both rounds) - stock game mechanics, no plugin
  The missile uses MidCourseCorrection=1 (Radio Command) with Retargetable=True. Every Barracuda launcher is
  associated with a datalink sensor in Radio Command mode with HasDataLink=True (systems/sensors.ini):
    FAMM_Link        - added to the F-16 and the Super Hornets. Their Barracudas sit on a separate hardpoint
                       (same pylon positions) associated with the jet's radar AND FAMM_Link, so every other
                       weapon on the jet keeps its original radar-only hardpoint.
    RapidDragon_BMS  - on the MC-130J and C-17A Rapid Dragon aircraft.
  Fire at a tracked surface/land unit; a track shared by friendly units over the datalink is enough (the
  launcher's own radar may be off). The missile gets track updates in flight from the launcher's datalink, and
  can be retargeted: select it on the tactical map before its terminal phase and right-click a new target.
  The datalink range is ~500 nm (930 km). Neither the jet nor the Rapid Dragon aircraft has to point at the target.
  MC-130J: the AC-130J hull mesh is reused (own copy, cargo hold cleared); gunship guns and wing pylons are
  not shown. Box positions RDBOX12Positions / RDBOX24Positions on the cargo floor forward of the ramp hinge.
  Ramp: the MC-130J uses its own ramp mesh without the AC-130J's Griffin launcher
  (assets/models/aircraft/mc-130j_rd/mc-130j_rd_ramp.obj, the two ramp-door plates only, AC-130 texture).
  C-17A: model assets/models/aircraft/c-17a/ (see the changelog, v4+). Box positions RDBOX2/RDBOX4Positions.
  The base-game C-130 Rapid Dragon patch was removed on 2026-12-05 (it only had loose-round loadouts).

MISSILE STATS (public data + estimates)
  ~2.82 m long (111 in, reference-compiled figure), 225 kg (500 lb class), turbojet, 500 kt (~Mach 0.74), 500 nm range, 45 kg blast-frag warhead
  (Power=13, reduced by a third from 20), GPS/INS cruise at ~300 ft with datalink retargeting
  (MidCourseCorrection=1 Radio Command + Retargetable=True, stock mechanics) and an
  imaging-IR terminal seeker (7 nm), land (installations + mobile) and ship targets. IOC 2026, FOC 2027.
  Combat Cost Tracker: WeaponCosts=200000 USD, category ASM.
  Tuning knobs: ammunition/usaf_agm-189a.ini, ammunition/usaf_agm-189a_rdp.ini and ammunition/usaf_rd_box12.ini.

MODEL
  assets/models/ammunition/usaf_agm-189a/usaf_agm-189a.obj contains two meshes:
    usaf_agm-189a         wings deployed (flight)
    usaf_agm-189a_folded  wings pivoted back over the body (carriage and drop; swaps after ResourcesMeshSwitchTime)
  Made from "Barracuda 500.obj" (137k tris). Modelled bolt heads (184 tiny separate parts) and the raised ANDURIL
  wordmark were deleted, then the mesh was simplified to ~4.6k tris (quadric edge collapse keeping UV seams and hard
  edges, with triangle-quality checks) and scaled to game units (0.0142 per metre). Smooth normals recomputed with a
  40 deg crease angle. Folded mesh: each swept wing rotated about its pivot until it lies straight aft along the body.
  Textures (2048): painted rivets and the black "500" numbers removed (base colour, AO and normal map); body grey
  recoloured to a neutral F-16-style grey (~90) with AO baked in; black panels kept. The yellow nose band was
  repainted from the 3D positions as one straight ring (top and bottom halves were offset in the original UVs).
  Spec map toned down to F-16 levels (avg ~30). Normal map = DirectX map with green flipped for Unity.
  Previous versions backed up in Barracuda500\export\previous_v1 and previous_v2.

Encyclopedia picture: ui/profiles/usaf_agm-189a.png. Workshop thumbnail: preview.jpg.

##############################################################################################################
#  PART 2 - MACE: AHM-XX BLACKBEARD
##############################################################################################################
Weapon id : usn_ahm-xx_blackbeard
Carriers  : US Naval Aviation F/A-18E Block III, F/A-18F Block III, F/A-18F Block III (CFT)
Loadouts  : "Strike AHM Blackbeard (4x)" - 4x Blackbeard (wing stations), 2x AIM-9X, 2x AIM-120D-3, centre tank

F-35 loadouts (patches/aircraft/*.ini, native #!extend patches - no load-order requirement, other mods' files untouched):
  "Stealth AHM Blackbeard (4x internal)" - 4x Blackbeard in the two internal bays, no external stores or pylons
  "Strike AHM Blackbeard (int + ext)"    - Blackbeards in the bays and on the inner wing pylons, AIM-9X on the wingtips
    F-35C: 4 internal + 2 external = 6 (16,500 lb, inside the ~18,000 lb weapons load)
  Supported jets:
    F-35C, F-35C Block 4            - US Naval Aviation (3737267013). Not compatible with "F-35C Lightning II
                                      Alt. Loadouts" (3607989779) - disable that mod when using this one.
  US aircraft only: the Blackbeard loadouts are not offered on non-US F-35s (the earlier Euromod RAAF, RAN,
  JASDF and ROK F-35 patches were removed).
  The outer wing pylons (~2,500 lb) are not used. MACE requires internal carriage of 4 rounds on the F-35A/C.
  A patch for a mod you don't have is ignored.

REQUIREMENT: "US Naval Aviation" (Steam Workshop 3737267013). Every aircraft change in this mod is a small
native "#!extend" patch in patches/aircraft/ that adds the Blackbeard loadouts on top of the other mod's file,
so load order does not matter and updates to US Naval Aviation
still come through. Each patch repeats that aircraft's AvailableLoadouts list with the Blackbeard
loadouts added; if a source mod adds or renames loadouts, update that one line.

Firing on datalinked tracks (radar off): on the Super Hornets, the F-35C and F-35C Block 4 the Blackbeard sits on its own
hardpoint/bay weapon systems that are associated with the radar AND a Link-16 receiver (US Naval Aviation's
"Link-16_Receiver" sensor; the Super Hornets get it as SensorSystem8). Keep the Link-16 sensor switched on and
turn the radar off: the missile can then be launched at, and mid-course updated on, tracks shared by other units.
All other weapons on those jets keep their original radar-only systems (the F-35C included). Note: the Super Hornet patch sets NumberOfSensorSystems=8,
which also activates US Naval Aviation's existing SensorSystem7 (AN/AAQ-28 pod) on loadouts that don't remove it.

Stats (public data + estimates): 3.66 m / 0.18 m, 1,247 kg, Mach 5 (3,300 kn), 430 nm (~800 km),
GPS/INS + datalink midcourse, active radar terminal seeker, steep hypersonic terminal dive,
land attack capable. IOC 2026, FOC 2027.

Encyclopedia picture: ui/profiles/usn_ahm-xx_blackbeard.png (matched to the weapon id by file name).
Model: low-poly mesh (1,580 tris) from 'BlackB low edited.blend' (rear suspension lug removed) with
textures from BlackB\Textures_edited (top grey panel near the nose painted out; underside panel kept).

Two-stage visuals: with "Euromod - Anchorchain Expansion Pack" (Workshop 3784474738, needs AnchorChain)
enabled, the booster (everything aft of the forward fins) burns for ~10.5 s, separates at 11 s and falls
away as debris; the forward vehicle then flies on with its own motor plume. Without that pack the missile
flies as one piece with the normal effects. Timings: Stage1SeparationTime / Stage1BurnTime / Stage2BurnTime.

Combat Cost Tracker: inline WeaponCosts=468000 / CurrentYearCost=468000 USD, category ASM
(first 2026 production lot price). Change in the [General] section of the ammunition ini.

Tuning knobs: ammunition/usn_ahm-xx_blackbeard.ini (speed, range, seeker, warhead).
Pylon fit: BLACKBEARDPositions= in the Super Hornet patches (x,y,z offset from the AIM-174B station).

- Blackbeard: underside seeker window recoloured from pale blue to F-35 canopy-gold (amber, raised specular). Original textures backed up in export/previous_bb_tx.
- Barracuda: body grey darkened slightly (~89 -> ~76) and black components lifted to a very dark grey (~21 -> ~48); yellow/coloured markings unchanged. Previous texture backed up in export/previous_v4.
- Barracuda: painted a round gold IR seeker spot (with dark bezel) on the nose cap, same amber-gold as the Blackbeard window; spec raised there. Texture only, no geometry change. Previous textures backed up in export/previous_v5.
- Barracuda: IR seeker spot halved in size (radius 0.0010 -> 0.0005 model units, centred on the nose dome). Previous textures backed up in export/previous_v6.
- Barracuda: seeker spot dulled to a darker smoky amber/bronze with a weaker glint and lower specular. Previous textures backed up in export/previous_v7.
- Blackbeard: window dulled to the same smoky amber/bronze as the Barracuda seeker (lower specular). Gold version backed up in export/previous_bb_tx_gold.
- Barracuda: air intake see-through fixed (lip gap stitched, rear of duct capped, intake surfaces drawn from both sides); intake shape and depth unchanged. Previous model backed up in export/previous_mesh_v3_intake.
- Barracuda: Encyclopedia pictures (ui/profiles/usaf_agm-189a.png and _rd.png) updated with the current render on a sky/sea background matching the Blackbeard entry. Previous pictures in export/previous_profiles.
- AGM-188A Rusty Dagger (ERAM) added (model, F-16 loadouts, Encyclopedia picture). The old MyCustomWeapons mod is backed up in export/old_mods/MyCustomWeapons_AGM-188A.
- Workshop image (preview.jpg) now shows all three missiles; AGM-188A warhead set to Power=13 to match the Barracuda. Previous image in export/preview_two_missiles.jpg.
- AGM-188A: terrain-following cruise height raised to 80 ft (MaxLoftAlt 40 -> 80) to match the vanilla Tomahawk. Previous ini in export/eram_added/usaf_agm-188a_cruise40.ini.
- AGM-188A: model simplified - bolt heads, fasteners, exhaust blades and the spine antenna removed, body reduced to 4,500 tris (7,580 per object incl. wings, was 12,079); stencilled writing and rivet/bolt detail painted out of the textures; grey panels (nose, wings, tail fins) corrected from near-white to mid grey matching the source model. Encyclopedia picture and Workshop image updated. Previous model/textures/pictures in export/previous_eram_v1.
- AGM-188A: yellow body band toned from a stark lime-yellow (246,255,0) to the warm yellow used on the Barracuda and Blackbeard (255,208,0), with the Barracuda's lower shine on the band. Encyclopedia picture and Workshop image refreshed. Previous textures/pictures in export/previous_eram_v2.
- AGM-188A: rescaled from 3.8 m to the published 2.64 m (104 in) length (everything x0.695); collider, drag areas, volume and engine-glow position scaled to match. F-16 pylon offset ERAMPositions 0,-0.0039,0 -> 0,-0.0030,0 (lug tops just under the pylon; the upper tail fins now rise 0.20 m above the body instead of 0.30 m). Workshop image updated to show the smaller size. Previous files in export/previous_eram_3p8m.
- AGM-189A Barracuda: rescaled from 3.97 m to 2.82 m (111 in, the reference-compiled length; Anduril has not published one) - model x0.711, collider, drag areas, volume and engine-glow position scaled to match in both the fighter and Rapid Dragon rounds. Pylon offset BARRACUDAPositions 0,-0.0038,0 -> 0,-0.0027,0 on the F-16 and all five Super Hornets. Rapid Dragon stack positions unchanged (the smaller rounds sit with a little more clearance). Workshop image: Rusty Dagger back to 480 px so both missiles are at true relative scale. Previous files in export/previous_barracuda_3p97m.
- AGM-188A: see-through at the tail fixed. Removing the small exhaust parts had left the rear of the body open, so the sky showed through the ring between the nozzle and the body. The open rear duct ends, the duct end behind the belly scoop and the two wing-root slots are now capped (double-sided, both wings-out and folded models). Previous model in export/previous_eram_intake.
- NEW: AGM-188A Block 40 + 20 ft container launcher (land unit).
  * usaf_agm-188a_blk40 (ammunition/usaf_agm-188a_blk40.ini): the Rusty Dagger with a solid rocket booster for ground launch. Launch mesh usaf_agm-188a_b40_boost = folded missile + ~1 m, 0.21 m dia finned booster (new third object in usaf_agm-188a.obj, modelled on the Zone 5 surface-launch photo); after 3 s the booster is dropped, the wings swing out and the turbojet takes over. Booster flame: vanilla ssm_small_effect_new_3s. No air drop (DropDuration 0), Acceleration 6 (as the vanilla surface-launched Tomahawk), otherwise the same as the air-launched AGM-188A.
  * usa_agm-188a_container_launcher (land_units/, US, "SSM Site"): a 20 ft ISO container (6.06 x 2.44 x 2.59 m) with a clamshell roof and open rear doors; a 2x2 launch pack raised to a fixed 30 deg holds four rounds (one per cell, no reload). Weapon launcher ERAM_Container (systems/weapons.ini). Sensors: Optics + FAMM_Link, so it can fire at land targets shared over the datalink. Procedural model and textures in assets/models/land_units/usa_agm-188a_container/. Encyclopedia pictures: ui/profiles/usa_agm-188a_container_launcher.png, usaf_agm-188a_blk40.png. Place it in the mission editor as a US land unit.
- AGM-188A and AGM-188A Block 40: hi-lo flight profile. They now climb to 20,000 ft (cruising at 420 kt), then descend to 80 ft terrain-following flight 100 nm from the target (vanilla anti-ship 'SeaSkimmingStartDistToTarget' phase, as on the SS-N-12). MaxLaunchRange 300 -> 500 nm. Sea Power cannot tie range to launch altitude, so the 250-300 nm all-low profile is not simulated. Previous files in export/eram_hilo_before.
  * Container launcher: Zone 5 Technologies logo plates (2.0 x 0.5 m) added on both sides, from the user-supplied logo image (export/blk40/zone5_logo_source.png). Previous container files in export/blk40/container_before_logo.
  * Container launcher: logo replaced with the user's high-resolution Zone 5 Technologies logo (transparent background), now painted directly on a container-tan panel in black and red. Previous small-logo textures in export/blk40/container_small_logo.
  * Container launcher now holds EIGHT rounds: launch pack enlarged to 2 wide x 4 high (4.0 x 1.72 x 2.94 m), pivot moved forward to z -1.40 m so it stays over the container; raised at 30 deg it stands ~2.4 m above the roof. 8 Dummy containers, hitbox raised, DamagePoints 4. Previous 4-round files in export/blk40/container_4round.
- AGM-188A (both rounds): tail fins made smaller and more rounded to match the Zone 5 surface-launch photo - span x0.72, root chord x0.85, chord tapering toward the tip for a rounded outline. Block 40 booster fins likewise smaller (tip radius 0.30 -> 0.23 m) with a curved, rounded outline. Encyclopedia pictures and Workshop image refreshed. Previous model in export/eram_fins_before.
  * Container launcher now holds FIFTEEN rounds: with the smaller fins a round is 0.57 x 0.50 m, so the pack is 3 wide x 5 high (cells 0.60 x 0.53 m, 0.05 m walls; pack 4.0 x 2.0 x 2.95 m), same height as the 8-round pack. Previous 8-round files in export/blk40/container_8round.
- AGM-188A Block 40 (ground-launched): MaxLaunchRange 500 -> 300 nm at the user's request (air-launched AGM-188A stays 500 nm). Same hi-lo profile, last 100 nm low. Previous files in export/blk40/range500.
  * Container launcher v2 (ANIMATED, 12 rounds): now a 20 ft HIGH-CUBE container (2.90 m tall) that is fully closed at rest. Firing plays animations/animations_usa_agm-188a_container.ini (OpenSystemAnimation=ContainerOpen): roof clamshell opens and a black radio mast telescopes up from the rear corner (0-4 s), then the 3 x 4 launch pack rises from flat to 30 deg on two hydraulic rams (4-10 s); ContainerClose reverses it. Rear doors now stay closed. Moving parts are separate OBJ objects (Launcher, RamCylR/L, RamRodR/L, RoofR/L, Antenna) declared as [Submodels]; missile positions are local to the pack (ContainerBase=Launcher), as on the vanilla Redut launcher. Preview: export/blk40/container_launch_sequence.gif. Previous 15-round files in export/blk40/container_15round.
  * Container launcher: very low signature - VisualIdentificationRange 0.5 nm + Camouflaged=True, IRSignature VeryTiny, RCS VeryTiny (lowest vanilla classes). Firing still adds the normal VIDIncrease (15 nm). Previous ini: export/blk40/container_launcher_before_lowsig.ini.
- NEW: AGM-189A ground-launched round + olive-drab 20 ft container launcher (land unit).
  * usaf_agm-189a_gl (ammunition/usaf_agm-189a_gl.ini): the Barracuda with a finned solid rocket booster styled on Anduril's surface-launch photo (bulky dark adapter collar, slim black motor with a grey band, four large clipped-delta fins in an X, grey nozzle; ~1.1 m, 0.18 m dia). Launch mesh usaf_agm-189a_gl_boost (new third object in usaf_agm-189a.obj); booster drops after 3 s, wings swing out, turbojet takes over. Same performance, datalink and seeker as the fighter round (500 nm).
  * usa_agm-189a_container_launcher (US, 'SSM Site'): same animated high-cube container as the AGM-188A launcher (roof clamshell + radio mast 0-4 s, pack raised to 30 deg 4-10 s, shares animations_usa_agm-188a_container.ini) in US Army olive drab with the Anduril logo (user-supplied) on both sides; 8 rounds in a 2 wide x 4 high pack (the folded Barracuda's tail fins make it 0.69 m wide, so only two fit across). Launcher FAMM_Container (systems/weapons.ini), FAMM_Link datalink, very low signature. Model/textures in assets/models/land_units/usa_agm-189a_container/; Encyclopedia pictures ui/profiles/usaf_agm-189a_gl.png and usa_agm-189a_container_launcher.png.
- AGM-188A and AGM-188A Block 40: small electro-optical terminal seeker. A ~5.7 cm dulled-bronze seeker window with a dark bezel is painted on the nose tip (same colours as the Barracuda/Blackbeard windows), and both rounds now use GuidanceType 6 (TV/EO homing) for the final approach: 5 nm acquisition range, 10 deg FOV, seeker on at 4 nm, partial night capability (NightVisionLevel 0.5), circular error vs installations 10 -> 3 m. GPS/INS hi-lo route unchanged. Previous files in export/eram_seeker_before.
- Both container launchers: all loaded rounds are now shown in their cells before firing (DisplayWeaponsOnSystem=True, as on the vanilla SA-6/HY-2 launchers); the launch-cell blanking plates were removed and the black cell walls now run the full length of the pack, so the rounds are visible down the open tubes. Previous files in export/containers_before_display.
- AGM-189A ground-launched booster recoloured to match the missile: motor case in the Barracuda body grey, adapter collar, rings, nozzle and fins in its very dark grey. Fixed inside-out booster surfaces on both boosters (Barracuda and AGM-188A Block 40): the booster tube faces were wound the wrong way, so the game showed their dark inner side; they now face outwards. Encyclopedia pictures refreshed. Previous Barracuda OBJ in export/barracuda_gl/usaf_agm-189a_booster_v1.obj.
- AGM-188A and Block 40 FIX: the missiles would not fire with the TV-homing seeker (GuidanceType 6 needs a launcher TV lock). Now INS/GNSS mid-course (pre-programmed route, MCC 0) + a small, weak optical/imaging-IR terminal seeker (GuidanceType 1, the same type the AGM-189A uses and which fires from the same launchers): 3 nm acquisition, 8 deg FOV, switches on at 2.5 nm, seeker reliability 0.85, no counter-countermeasures. Previous inis in export/eram_tv_seeker.
- AGM-188A (both rounds): seeker window now fills the original small black patch on the nose tip (same dulled bronze, shaded from its centre) instead of the round disc. Previous (round) textures in export/eram_seeker_circle.
- AGM-188A (both rounds): seeker window restyled as faceted bronze glass - each flat facet of the nose window has its own bronze tone and a soft sheen, glossier spec, and it now covers the whole black patch to its edge with no dark surround. Previous textures in export/eram_seeker_square.
- AGM-188A (both rounds): body changed from black to a very dark grey (~45; tone curve on neutral texels only, so the grey nose/fins, yellow band and bronze seeker are unchanged; the Block 40 booster's dark parts follow). Encyclopedia pictures and Workshop image refreshed. Previous textures/pictures in export/eram_black_body.
- Workshop image (preview.jpg): the three air-launched missiles (AGM-189A fighter round, AGM-188A, AHM-XX Blackbeard) in front of a translucent olive-drab Anduril container launcher, roof open and pack raised with its rounds loaded, about to fire. Previous image in export/preview_before_container_bg.jpg.
- AGM-188A (both rounds): yellow body band narrowed from ~4.5 cm to ~2 cm (half-width 0.00014 game units at z 0.00709, the same width as the Barracuda's band); the rest of the old band was repainted body grey. Pictures and Workshop image refreshed. Previous texture in export/eram_band_wide.
- AGM-188A (air-launched only): no climb after release - MaxLoftAlt=Maintain keeps the release altitude, then a slow 2 deg descent starting 195 nm out brings it to 80 ft terrain-following flight about 100 nm from the target (from a ~20,000 ft release). The ground-launched Block 40 keeps its climb to 20,000 ft. Previous ini in export/eram_profile_climb.
- AGM-189A container launcher: stays open after firing (FAMM_Container MoveToRestPositionTime 30 -> 3600 s, the Barracuda's flight time to 500 nm) while its rounds fly mid-course, and its datalink is now an emitting transmitter (new sensor FAMM_GroundLink: as FAMM_Link but PeakPower 5 kW UHF), so ESM can detect the site while the link is on. Sea Power has no setting to tie the closing or the signature to the end of mid-course guidance itself, so this is time/EMCON based. The AGM-188A container is unchanged. Previous files in export/famm_container_open.
- AGM-188A and Block 40 FIX: did not avoid terrain in testing. The hi-lo / slow-descent profiles used the anti-ship 'sea skimming' phase for the low run-in, which is flown relative to sea level and ignores terrain. Both rounds now use the vanilla Tomahawk/AGM-86C land-attack pattern: TerrainFollowFlight with MaxLoftAlt 80 ft (height above ground) for the whole route, TerminalAlt 80; sea-skimming keys removed. Ranges unchanged (500 / 300 nm). Previous inis in export/eram_tf_fix.
- Workshop image: AGM-188A now points left (rendered from its other side with the current textures - very dark grey body, thin yellow band, bronze seeker) and brightened to sit with the other two renders. Previous image in export/preview_v4_eram_right.jpg.
- NEW (optional, needs Euromod - Anchorchain Expansion Pack 3784474738, MultiStageMissiles 1.6.0+): palletised Rapid Dragon for the MC-130J. Loadouts 'Rapid Dragon AGM-189A Palletised (12)' (1 box) and 'Palletised Heavy (24)' (2 boxes). The aircraft drops the whole box (usaf_rd_box12: open frame, 12 rounds 3 wide x 4 high, drogue chute that opens 3 s after extraction); the box drifts on at ~120 kt holding altitude and, using the Expansion Pack's submunition feature, releases its rounds bottom row first, 1 s apart from 6 s to ~20 s, each pushed out of the open bottom. Each round (usaf_agm-189a_rdp) takes the box's target, drops 2 s, swings out its wings and flies on its own GPS/INS + IR seeker. The empty box fails at 40 s and falls. The original Rapid Dragon loadouts are unchanged and need no extra mod. Model: assets/models/ammunition/usaf_rd_box/ (uses the AGM-189A texture). Previous files in export/rd_pallet.
- Palletised Rapid Dragon v2: the box sits right at the ramp hinge, slides back off the ramp (it slows to ~120 kt as the aircraft flies on) and drops; its drogue chute opens at 2.5 s and swings it nose-down in three steps (30/60/90 deg by 3.5 s); hanging vertically, it releases its rounds row by row (0.25 s apart, rows at 6/8/10/12 s), each dropping nose-down for 2.5 s before its wings swing out and its engine starts. The 12 rounds are visible in the box throughout (simplified stand-in rounds drawn in the box meshes; each row vanishes as it is released). Uses the Expansion Pack's stage meshes + submunitions.
- MC-130J: clear cargo bay - the MC-130J now uses its own copy of the AC-130 mod's ac-130j.obj (assets/models/aircraft/mc-130j_rd/mc-130j_rd_hull.obj, material copied alongside) with the two free-standing parts inside the hold (a mid-cabin panel and a side console) removed from hull and hull_dmg. Previous files in export/rd_pallet_v2.
- Palletised Rapid Dragon v3: box remodelled after the real Rapid Dragon module. It now has three stacked grey truss tiers with X-braced side panels, gusset plates and cradle rails, an aluminium base plate, a slatted top deck carrying a grey avionics box and small dark units, and olive parachute packs with white straps on the top rear and down the rear face. The drogue chute is now olive. The box has its own texture and material (assets/models/ammunition/usaf_rd_box/textures, usaf_rd_box_mat.ini) instead of borrowing the AGM-189A texture. The mounting on the MC-130J was raised to y 0.002 for the taller base, and the Encyclopedia picture was refreshed. Timings and behaviour are unchanged from v2. Previous files in export/rd_pallet_v3.
- Palletised Rapid Dragon v4: the drogue is now a large main cargo canopy (about 22 m across, in grey-olive gores). Its suspension lines meet at one point on the box axis, and a single riser runs down to the centre of the missile stack. The canopy opens in two steps (streaming, then half-inflated) before it is fully open.
- Palletised Rapid Dragon v4: the box no longer climbs back to the release altitude after the drop. It now descends slowly using the vanilla descent keys (SeaSkimmingMaxDescentAngle 12 deg from release, 60 kt forward drift, about 6.5 m/s sink). InitialFlightPhaseDuration was cut from 40 s to 1.5 s and MaxTurnRate is 5 deg/s, so the box can pitch into the descent.
- Palletised Rapid Dragon v4: the stage-mesh and round rotations are now 26/52/78 deg, so the box still hangs vertically while it flies 12 deg nose-down. Round positions and eject direction were recomputed to match. The Encyclopedia picture is refreshed. Previous files are in export/rd_pallet_v4.
- Palletised Rapid Dragon FIX (pallet dropped through the aircraft floor): the box was 0.3 m below the real cargo floor (y -0.0117 in the MC-130J hull mesh, not -0.015) and straddled the ramp hinge (z -0.047, not -0.075). Its 1 s free-fall then took it straight down through the floor. It now sits on the floor, fully forward of the hinge: RDBOX12Positions=0,0.0063,-0.020 (Heavy adds 0,0.0063,0.030). The box ammo now has no free fall (DropDuration 0). It flies straight and level for 2.5 s while shedding speed (Acceleration 3, DragCoefficient 4, MaxVelocity 60 kt), so it slides back over the open ramp and out before the canopy opens and the slow descent starts. Check render: export/rdbox_in_hold.png. Previous files are in export/rd_pallet_v5.
- Palletised Rapid Dragon v5: the box and parachute showed white in game, so the box no longer uses its own small texture. Its model now samples the army-green AGM-189A container atlas, with usa_agm-189a_container_mat.ini as its material. That is a material already seen working in game: olive canopy and bag, grey frame. The old usaf_rd_box/textures folder and usaf_rd_box_mat.ini are no longer used.
- Palletised Rapid Dragon v5: the top tier was removed, so the box is 3 x 3 = 9 rounds and about 2.0 m tall, small enough to pass the ramp door. The four parachute packs were replaced by one large strapped bag on the rear face (the top when the box hangs), with the riser from its centre. The avionics box and the control blocks are kept.
- Palletised Rapid Dragon v5: other changes: 3 submunition groups (6/8/10 s), 7 stages, Mass 2700, AmmoPoints 5500 and cost $1.85M. Loadouts are renamed Palletised (9) and Palletised Heavy (18). MC-130J positions are now RDBOX12 0,0.0015,-0.018 and Heavy adds 0,0.0015,0.036. Previous files are in export/rd_pallet_v6.
- Palletised Rapid Dragon v6: the rounds were released while the box was still tilted. The cause was the DragCoefficient 4 added in the floor fix: it switches on the game's angle-of-attack model, which flies the slow box nose-up, so the 78 deg hang never reached vertical. DragCoefficient is removed (the v4 run without it hung vertically). As a margin, the rows now release at 7/9/11 s, 3 s after the box is fully swung. Frame darkened: chords and verticals dark grey (~58), gussets and cradles near-black, base plate ~53, rounds dark grey. The avionics box, straps and lines stay light grey. Previous files are in export/rd_pallet_v7.
- Palletised Rapid Dragon v7: in game the box only reached vertical after all its rounds had gone. The box leaves the ramp nose-up and needs to pitch into its 12 deg descent before the 78 deg hang adds up to vertical; at MaxTurnRate 5 deg/s that took about 10 s. MaxTurnRate is now 20 deg/s, and the rows release at 9/11/13 s (stage switches at 9.6/11.6/13.6). Previous ini is in export/rd_pallet_v8.
- Palletised Rapid Dragon v8: the parachute and its bag are a darker green. The box now uses its own copy of the container texture set (usaf_rd_box/textures/usaf_rd_box_atlas_tx/spec/nm.png, same 1024/512 sizes and format as the container's) with usaf_rd_box_atlas_mat.ini. Four dark-olive swatches are painted into the copy's black area: canopy (52,60,32) and (42,49,26), bag (46,53,29) and (36,42,23). The container launcher itself is unchanged. Previous files are in export/rd_pallet_v9.
- NEW: C-17A Globemaster III Rapid Dragon (usaf_c-17a_rd), restored from the parked build and reworked.
  - Model:
    - Ailerons, elevators and rudder now move with the flight controls. They are separate pieces with their pivots on the hinge lines and base rotations that follow the sweep, as on the base-game C-141B.
    - Main gear: four legs, each turning 90 deg so its row of three wheels lies fore-and-aft, then rising into the side pods.
    - Gear doors: the main-gear doors are cut to the exact well outlines and hinge on the outer edge; the nose wheel well gets a pair of shaped doors. They open before the gear comes down and close after it goes up.
    - Cargo hold (about 19 m x 4 m x 4.6 m) behind the flight deck: grey floor with roller tracks, light side walls and ceiling with frames, and a forward bulkhead. It is visible through the lowered ramp. Before this, the fuselage was an empty shell you could see straight through.
    - The ramp lowers to roughly level and the upper door slides up, as before.
  - Loadouts:
    - Rapid Dragon (40) and Heavy (80), as before; outer columns pulled in slightly to clear the hold walls.
    - New: Palletised (18) and Palletised Heavy (36): 2 or 4 Rapid Dragon boxes in a line on the hold floor. These need the Euromod Anchorchain Expansion Pack.
  - Files: aircraft/usaf_c-17a_rd.ini (+ _squadrons), animations/animations_usaf_c-17a_rd.ini, assets/models/aircraft/c-17a/, ui/profiles/usaf_c-17a_rd.png, plus [C17_RD_Bay] in systems/weapons.ini and the language entries. No other mod is needed for the C-17 itself.
  - Previous language/system files are in export/c17/restore_before; the parked build is in export/c17/disabled_mod_files.
  - Untested in game: the hinge axes and deflection signs of the control surfaces, the gear leg swing and door timing, and the box positions in the hold.
- C-17A v3: replaced with the user's much more detailed 'c-17 globemaster III' model (2.9M polygons).
  - Mesh: reduced to about 100k triangles. The exterior is kept at full detail and made double-sided, because the source has inward-facing panels such as the side-pod walls. The interior is quadric-clustered: the cargo floor, the detailed sidewalls and the cockpit.
  - Texture: a 2048 atlas of colour swatches plus the model's own decals (USAF roundels, US AIR FORCE + flag, engine spinner spirals).
  - Moving parts: ailerons, elevators and rudder; the ramp (hinged at the floor end, lowering to the modelled ground angle) and the aft hold wall as an upper door that swings up into the tail; main and nose gear rising into the pods/nose bay behind new flush doors. There are no separate flaps in this model.
  - Rapid Dragon rounds and pallet boxes are re-fitted to the new floor (y -0.0298, hinge z -0.0805). Encyclopedia picture refreshed.
  - The build scripts are in export/c17/v3_build. The previous (v2) C-17 files are in export/c17/v2_installed.
- C-17A v3.1: redone with Blender (5.3). The heavy parts (8 sidewall sections, 6 cargo-floor panels, cockpit seats and consoles, main and nose wheels) now come from Blender's Decimate on the original .blend (exported to export/c17/bl/*.npz) instead of the numpy clustering. Walls 4,500 tris per section, floor 2,000 per panel, wheels 3,500 per side. The hull is about 121k tris. Everything else (exterior, ramp, doors, gear, positions, ini, animations) is unchanged. The Encyclopedia picture is now an Eevee render. Previous (numpy) OBJ and picture are in export/c17/v3_python_decimation.
- C-17A v3.2: rebuilt from the base OBJ 'c-17 globemaster III part us air forcet-prepent.obj'. The interior parts are decimated in Blender from that OBJ import (not the .blend1), and the exterior is the OBJ's own mesh at full detail.
  - The body was one mesh of about 363k vertex corners, well over the usual 65,535-vertex-per-mesh limit, which can make a model show garbled or rough in game. It is now split into hull, Hull_Inside, Hold_L, Hold_R, Hold_Floor and Cockpit (all under 30k shared vertices).
  - OBJ 17.5 MB (was 36 MB). The new parts are added as General_1..5 submodels at Position 0. Previous files are in export/c17/v3_1_blend1_onemesh.
- C-17A v3.3 fixes (after an in-game test):
  - White model: the C-17's normal and spec maps were perfectly uniform images. Every texture that renders correctly in game has variation, and both textures that came out white (this one and the pallet's first atlas) were uniform. They now carry a faint random variation (normal +-2.5, spec +-3).
  - Square wing: the source wing has a ~1 m thick blunt trailing edge. Its aft-facing faces are now pinched to 10 % thickness, and the aileron, elevator and rudder boxes are slimmed (35/40/45 %).
  - Gear doors: they now follow the curved well rims exactly instead of being flat plates (the flat plates left a visible slit). Door positions updated in the ini.
  - Previous files are in export/c17/v3_2_white.
- C-17A v3.4: darker (paint (56,58,64) instead of (98,101,109); every material swatch x0.6; interior colours darkened). The flag is removed from the fuselage decal; only the black US.AIR.FORCE lettering is kept, and the roundels are slightly toned down. Encyclopedia picture refreshed. Previous texture/OBJ are in export/c17/v3_3_light.
- C-17A v3.5: fixed the washed-out / sky-tinted look. Almost every face pointed at a single texel of its colour swatch (zero-area texture coordinates), which breaks the game's normal-map lighting; every face now gets a small proper patch inside its swatch. Paint (66,69,75). Wing trailing edge sharpened along one smooth line per wing (the old per-face version made the wing wavy). Ailerons, elevators and rudder are now wedges, full thickness at the hinge. Ramp outer corners pulled up onto the rounded tail underside. Gear doors now open only while the gear moves and close behind it, like the real aircraft (a fully open 2.2 m main door would reach the runway). Previous files: export/c17/v3_4_dark.
- C-17A v3.6: new ramp skin fitted to the opening in the belly (flush from the hinge under the belly to the tail cone). New flaps (two per wing, 12 deg take-off / 30 deg landing animations) and new ailerons that follow the swept trailing edge (the source's unswept aileron boxes are no longer used). Black tyres, light hubs. Main gear wells now have an outboard and an inboard half-door that stay open beside the lowered gear and close after retraction. Material _Fresnel 0 (less sky reflection at grazing angles). Previous files: export/c17/v3_5.
- 2026-12-05: the C-17A Rapid Dragon (all versions above) has been REMOVED from the mod, to be redone from a better model. Removed: aircraft/usaf_c-17a_rd.ini (+ _squadrons), animations/animations_usaf_c-17a_rd.ini, assets/models/aircraft/c-17a/, ui/profiles/usaf_c-17a_rd.png, [C17_RD_Bay] in systems/weapons.ini, its systemgroups / aircraft_names entries, the C-17-only loadout names (StrikeRapidDragon40/80, StrikeRapidDragonBox2/Box4) and the C-17 mention in _info.ini. Everything is backed up in export/c17/removed_from_mod_2026-12-05. The MC-130J, the base-game C-130 and the palletised box are unchanged.
- 2026-12-05: C-17A Rapid Dragon RE-ADDED (v4) from the user's 'boeing-c17-globemaster-iii' model (C-17.blend, ~52k polygons, AMC Charleston paint, 4096 px PBR textures). Converted in Blender (export/c17n2/c17n2_export.py): game x=-X, y=Z-4.7, z=-(Y-2.0), 0.0156 game units per metre; mirrored parts keep correct face winding; meshes: hull, hull_2, Hull_Int (cargo hold, gear), Glass, plus moving parts: Flap_L1-4 / Flap_R1-4 (12 deg take-off, 30 deg landing), Aileron_L/R, Elevator_L/R, Rudder, Ramp (+Ramp_In; lowers 12 deg to about level), Cargo_Door (+_In; aft door swings 30 deg up into the tail), Nose_Gear (+ two small side doors) and Main_Gear_L/R (retract 1.19 m up and 0.42 m inboard behind the closed pod doors - the big gear doors stay closed, as on the real aircraft). Textures: tx = base x (1 - 0.3 metal), spec from metal/roughness, OpenGL normal map; separate interior and glass materials. Rapid Dragon positions refitted to the new hold (floor y -0.036, ramp hinge z -0.080). The aircraft, animation, language and weapons entries are restored. Old v3 files: export/c17/removed_from_mod_2026-12-05.
- C-17A v4.1: gear doors now open while the gear moves and close again (main: outboard side door + belly door per pod; nose: forward door pair + strut door pair); main gear retracts 1.55 m up and 0.7 m inboard (clearance-tested by ray casting, nothing pokes through the pods), nose gear 2.4 m up; the nose strut doors no longer lift away, so the nose bay is closed in flight; the cargo ramp has side walls and an end cap so it reads as one solid ramp when lowered. Previous exporter: export/c17n2/c17n2_export_v1.py.
- C-17A v4.2: the aft fuselage panel above the ramp (Cargo_Door) no longer moves (user: it is a static panel); Bay_Open/Bay_Close only lower/raise the ramp.
- C-17A v4.3: the cargo ramp now opens 25.7 deg so its end sits at wheel/ground level when landed, then the ramp toes (stowed upright at the ramp end in the model) unfold 113 deg to the ground - two-step opening like the real aircraft. Landing gear unchanged.
- C-17A v4.4 / 2026-12-05: the AMC Charleston tail band (yellow/blue stripe) and its "AMC" and "CHARLESTON" wording are painted out of the exterior texture (fin and rudder); the serial 77189 and the flag stay. The unit is now named "C-17A Globemaster III" (short name C-17A). All non-palletised Rapid Dragon loadouts are removed: C-17A RD40/RD80, MC-130J StrikeRapidDragon (12) / Heavy (24), and the whole base-game C-130 patch; the loose round usaf_agm-189a_rd, its Encyclopedia picture, the [C130_RD_Bay] launcher and their language entries are deleted. MC-130J Default is now one palletised box (9), C-17A Default two boxes (18). Rapid Dragon therefore now needs the Euromod - Anchorchain Expansion Pack. Previous files: Downloads\Barracuda500\export\nonpallet_rd_removed_2026-12-05.
- C-17A v4.5: the aft cargo door above the ramp opens again, now correctly: hinged at its aft top edge, it swings up 16 deg into the tail until it is level (as on the real aircraft), at the same time as the ramp lowers (0-6 s); then the ramp toes unfold. Bay_Close reverses it (toes fold 0-3 s, ramp and door close together 3-9 s). The v4 door rotated 30 deg, which pushed its forward end up through the top of the fuselage. Previous animation file: export/c17n2/cargo_door_static_v44.
- C-17A v4.6: ramp end section (toe) fix - in game it came apart from the ramp while the ramp was lowering. The toe no longer follows the ramp through animated Position keys; it is now a child of the ramp (Ramp_Toe: Parent=Ramp, Position 0,0.020011,-0.101966 in the ramp's frame, listed after Ramp in [Submodels]), so it is carried by the ramp and its animation only folds it: RotationX 0 -> -113 deg at 6-9 s (closing: back to 0 at 0-3 s). Previous files: export/c17n2/toe_absolute_keys_v45.
- C-17A v4.7 (shading test): a video showed the aircraft bleached and the cargo-hold interior almost white; through the gap between the lowering ramp and the tail the white hold read as a ramp piece splitting off. The ramp, end section and aft door animate correctly. Texture-only change: exterior spec gloss (alpha) raised from ~125 to ~225 and interior gloss from ~79 to ~215 - the reference grey aircraft in other Sea Power mods (F/A-18E, E-2D) use gloss 255, and a low gloss spreads the sky reflection over the whole surface; interior colour x0.6 (mean ~135 -> ~81). Previous textures: export/c17n2/textures_before_gloss_v46.
- C-17A v4.8: (1) the higher gloss of v4.7 made the aircraft whiter, so the opposite was done: spec colour x0.42 (exterior ~12, interior ~16) and gloss halved (~63 / ~59), _Fresnel 0.5 (as the container and pallet materials, which render with normal contrast); interior colour stays x0.6. (2) After the drop the ramp closed with its end section still hanging outside: the bay was closing while the open animation was still running. The bay now waits 10 s after the last release before closing (C17_RD_Bay MoveToRestPositionTime 2 -> 10), the open sequence is shorter (ramp + door 0-5 s, end section 5-7 s; closing: end section 0-2 s, ramp + door 2-7 s), and the end section's mesh is pre-rotated -56.5 deg about its hinge (base Rotation 56.5,0,0, keys +56.5 -> -56.5) so no key goes past 90 deg. Previous files: export/c17n2/before_v48.
- C-17A v4.9: bigger Rapid Dragon box for the C-17 - new usaf_rd_box16 (4 wide x 4 high = 16 rounds; 3.2 m wide, 2.6 m tall with the avionics box, same length; model assets/models/ammunition/usaf_rd_box/usaf_rd_box16.obj from rdbox8.py with NC=4 NR=4, same textures). 4 release rows at 9/11/13/15 s, 4 rounds each 0.25 s apart; Mass 4300, AmmoPoints 9600, cost $3.26M. C-17 loadouts now Palletised (32) = 2 boxes and Palletised Heavy (64) = 4 boxes; boxes raised to y -0.0190 so the taller base still sits on the hold floor (checked against the hold: >= 0.016 clearance to the walls and ceiling, top below the open tail). The MC-130J keeps the 9-round box. The Encyclopedia picture usaf_rd_box16.png is a copy of the 9-round box picture for now. Previous files: export/rd_box16/before.
- 2026-12-05: Rapid Dragon boxes for the AGM-158B (JASSM-ER) and AGM-158C (LRASM), 3 wide x 3 high: usaf_rd_box158b / usaf_rd_box158c (model usaf_rd_box158.obj: same truss box, 5.0 m long for the 4.3 m missiles, stand-in rounds fitted to the US Naval Aviation mod's launch mesh). The released rounds are the US Naval Aviation mod's own usn_agm-158b-2 and usn_agm-158c-3, so that mod (3737267013) is needed for these loadouts. MC-130J: Rapid Dragon AGM-158B/AGM-158C Palletised (9) = 1 box and Palletised Heavy (18) = 2 boxes; C-17A: Palletised (18) = 2 boxes and Palletised Heavy (36) = 4 boxes. The LRASM box attacks ships only. Box names in the game are now 'AGM-189A Box', 'AGM-158B Box' and 'AGM-158C Box'. Encyclopedia pictures for the new boxes are copies of the 9-round AGM-189A box picture. Previous files: export/rd_box158/before.
- 2026-12-05: MC-130J AGM-158 boxes changed to 3 wide x 2 high (6 rounds): new usaf_rd_box158b6 / usaf_rd_box158c6 (model usaf_rd_box158_6.obj, 1.65 m tall incl. avionics box, 6.75 t). MC-130J loadouts are now Rapid Dragon AGM-158B/AGM-158C Palletised (6) = 1 box and Palletised Heavy (12) = 2 boxes; box mounting lowered to y -0.0012 so it sits on the floor. The C-17A keeps the 3 x 3 boxes. Previous files: export/rd_box158/before_6high.
- 2026-12-05: fix - the AGM-158 boxes were spaced 0.075 apart, but a box plus its chute bag is 0.0777 long, so each chute bag overlapped the box behind it. Spacing is now 0.0785: C-17A z -0.0345/0.0440/0.1225/0.2010, MC-130J Heavy second box z 0.0737. (A fifth AGM-158 box does not fit the C-17A hold: it would end at about z 0.315, past the forward end of the hold at about z 0.285.)
- 2026-12-05: names - the MC-130J is now 'MC-130J Commando II' (squadron 'MC-130J 9th SOS'); 'Rapid Dragon' is removed from all loadout names, which are now '<AGM number> <short name> Pallet (<missiles>)' and '... Pallet Heavy (<missiles>)', e.g. 'AGM-189A Barracuda Pallet (9)', 'AGM-158B JASSM-ER Pallet Heavy (36)', 'AGM-158C LRASM Pallet (6)'. Previous name files: export/names_before_2026-12-05.
- 2026-12-06 SLIDE TEST (C-17A 'AGM-189A Barracuda Pallet (32)' and its Default only): the two boxes are now separate weapons, usaf_rd_box16a (rear) and usaf_rd_box16b (front), on stations 1 and 2 of the bay. Each uses the Expansion Pack's stage-owned submodels: for the first 2.5 s after release the box is drawn as a moving copy that rides along the cargo floor, down the open ramp and toe, and tips over the end, then hands over to the usual parachute stages. The slide timing assumes the released box falls back at about 3 g relative to the aircraft (generator: export/slide_test/mkslide.py, env AREL). Other loadouts are unchanged. Previous files: export/slide_test/before.
- 2026-12-06 SLIDE TEST v2: in game the v1 pallet sank straight through the floor - the released box does not fall back from the aircraft at first, it keeps pace with it during its InitialFlightPhaseDuration. v2 does all the motion in the moving copy: it travels aft at 1.5 g along the floor, down the ramp and toe, tips off and falls; the box keeps pace with the aircraft for 2.5 s (InitialFlightPhaseDuration 2.5), then the canopy stages are drawn where the copy ended up (about 37 m behind and 16 m below the release point) and the missile release points are moved by the same amount. Generator: export/slide_test/mkslide2.py; v1 files kept as *_v1.ini there.
- 2026-12-06 SLIDE TEST v3: slower slide (about 1.5 g -> 0.75 g; the rear pallet now reaches the end of the ramp in about 1.7 s), free fall after leaving the ramp until the canopy starts to open at 3 s, the opening canopy brakes the fall over about 2 s, and the descent under the canopy is faster (MaxVelocity 60 -> 85 kt at the 12 deg descent, about 9 m/s instead of 6.5). Generator export/slide_test/mkslide3.py; v2 inis kept as *_v2.ini.
- 2026-12-06 SLIDE TEST v4: back to one pallet type on the C-17 (usaf_rd_box16 on one station for Default, Pallet (32) and Pallet Heavy (64)); the separate rear/front test pallets usaf_rd_box16a/b are removed. usaf_rd_box16 now carries the v3 animation (slide set for the rear position, free fall, canopy opening, ~9 m/s descent) for every box. Its pre-animation version is kept as export/slide_test/usaf_rd_box16_base.ini; the removed files are in export/slide_test/removed_ab.
- 2026-12-06 SLIDE TEST v5: the box was hard to click/follow because the game's selection point and camera pivot are the weapon's own position, while the drawn box hung about 37 m below and 27 m behind it. While the canopy opens (3.0-4.8 s) the drawn box is now brought back onto that point, so from 4.8 s the box hangs exactly where it can be clicked and followed (missile release points back to their original values). Generator export/slide_test/mkslide4.py; previous version export/slide_test/usaf_rd_box16_v3.ini.
- 2026-12-06 SLIDE TEST v6 (fix): the last two builds pointed the C-17 box at the model file without the empty mesh, so the packed box stayed drawn at the weapon's own position next to the sliding copy (the duplicate) until the canopy stages took over. Fixed (usaf_rd_box16s.obj again). In addition the packed box is now only the carry/launch mesh and is swapped for an empty mesh 0.05 s after release, so nothing is left behind even before the animation starts.
- 2026-12-06 SLIDE TEST v7 (diagnostic): the C-17 box first lifts about 1 m and settles back in place over 0.8 s before sliding, to show whether the game itself moves the pallet at release; everything after is delayed by 0.8 s. Previous file export/slide_test/usaf_rd_box16_v6.ini.
- 2026-12-06: C-17 launch point - the bay's AttachmentPosition1 (0,-0.035,-0.06) set to 0,0,0. The side-on video showed the released box appearing about 2 m below the cargo floor before any animation (the 'drop through the floor'); the old offset matches that.
- 2026-12-06 RELEASE ANIMATION v5 (C-17 AGM-189A box): the floor slide and the test lift are removed - in game the released box leaves the ramp on its own within about 0.3 s (the game sets it straight to its 85 kt parachute speed), before any slide could show. Kept: the box free-falls about 7 m in 1.2 s while tilting aft-end-down to 30 deg, the canopy streams and opens, the box is drawn back onto the weapon's own position by 3.2 s (so it can be clicked and followed), then hangs and releases its rounds from 9 s. Launch point (C17_RD_Bay AttachmentPosition1) stays 0,0,0, so boxes start on the cargo floor. Generator export/slide_test/mkslide5.py; previous file usaf_rd_box16_v7diag.ini there.
- 2026-12-06 RELEASE ANIMATION v6: the box still sank through the cargo floor because its free fall started the moment it was released, while it was still in the hold. It now stays level for the first 0.8 s (long enough to leave the aircraft), then falls and tilts; canopy and hang timings move 0.8 s later. Previous file export/slide_test/usaf_rd_box16_v5drop.ini.

- 2026-12-06: C-17 AGM-189A pallet release: level hold before the free fall lengthened from 0.8 s to 1.6 s so the forward pallets clear the ramp before they drop (they were sinking through the ramp/floor in the 4-pallet load).
- 2026-12-06: level hold before the pallet free fall raised again, 1.6 s -> 2.4 s (pallets were still dipping before clearing the ramp).
- 2026-12-06: hold reverted to 0.8 s (made no difference); DropEjectVelocity=0 added to the C-17 AGM-189A box to stop the default ejector kick pushing it down through the floor at release.
- 2026-12-06: DropEjectVelocity=0 confirmed in game (C-17); now also on the MC-130J AGM-189A box and all AGM-158B/C boxes, so every pallet slides out instead of being pushed through the floor.
- 2026-12-06: the C-17 AGM-189A release animation (level hold, free fall + tilt, canopy opening, box drawn back onto its selection point, hang) is now on every pallet: MC-130J AGM-189A and all AGM-158B/C pallets (generator mkslide6.py; OBJ copies *s.obj with an empty rd_none object).
- 2026-12-06: MC-130J now uses its own MC130_RD_Bay launcher (copy of the AC-130 C130_Bay without its ramp-end launch offset, ramp held open 10 s) so pallets start from their stations like on the C-17.
- 2026-12-06: Workshop image: translucent container launcher replaced by a translucent C-17 pallet drop; Rapid Dragon added to the listed weapons.
- 2026-12-06: Compatibility: Super Hornet patches now use high sensor slot numbers (FAMM_Link 9 on the E/F; Link-16 10 and FAMM_Link 11 on Block III) so they no longer overwrite other mods' sensors (U.S. Navy 2027 Capabilities uses slots up to 8). New optional companion mod "FAMM and MACE Loadouts - U.S. Navy 2027 Compatibility" (folder FAMM_and_MACE_USN2027_compat) keeps all 2027 Super Hornet loadouts and adds ours; load it after both mods. Custom Loadout Editor (Workshop 3606134711) support added: loadouts/*_loadouts.ini for the F-16CM Block 52, the five Super Hornets and both F-35Cs, offering every store the host mod's presets use plus the AGM-189A, AGM-188A and Blackbeard (only read when the editor is enabled).
- 2026-12-06: Added README_CLE.txt (Custom Loadout Editor support, how to use, limitations, compatibility notes).
- 2026-12-06: Removed the U.S. Navy 2027 compatibility companion mod (use the Custom Loadout Editor instead). AGM-188A Rusty Dagger added to all five Super Hornets (Strike AGM-188A / Heavy presets on the Barracuda pylons) and to the editor files for the Super Hornets and both F-35Cs (F-35C inner wing pylons, editor only).
- 2026-12-06: AGM-189A Barracuda on the F-35C and F-35C Block 4 inner and outer wing pylons, Custom Loadout Editor only (FAMM_Link datalink sensor added in slot 13; no preset loadout).
