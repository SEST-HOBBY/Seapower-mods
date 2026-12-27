# Mod tiers — every active mod by tier

Generated from `data/mod-catalog.json` by `tools/generate_load_order.py` — 218 active subscriptions plus the SEST Integration Pack (29 packs consolidated). Top of the Mod Manager = highest priority: the higher-listed mod wins file conflicts.

This is a tier grouping, NOT the load order. The canonical Mod Manager order is `data/load-order.tokens.txt` (219 entries: SEST_Integration plus the 218 Workshop mods); the pack ships it as LOAD-ORDER.txt and SETUP writes it. Where the numbering below differs, the canonical order wins (for example, its last four are **Controls & Settings**, **[CT] UNREP**, **DCM: Expanded Ground Forces** and **DCM Construction Extension**).

Tier 0 is the SEST block and must stay unbroken at the top. Tiers 1–3 are ordered deliberately (position changes behavior). Tiers 4–6 are listed alphabetically here — within them, order only matters between mods flagged in the conflict watchlist (`docs/conflicts-and-load-order.md`).

## Tier 0 — the consolidated SEST pack (must stay above everything)

1. **SEST Integration Pack** — ALL SEST content consolidated into one entry by tools/consolidate_packs.py - one Mod Manager slot at the very top carries every patch, so nothing can jump over an individual pack again

## Tier 1 — loader


## Tier 1b — code mods (Anchor Chain family; position among themselves is free)

2. **Custom Loadout Editor** — code mod — position not order-sensitive
3. **Sea Power Topographic Map** — code mod — tactical-map heights and depths; no game data
4. **Sea Power Pop-Out Windows** — code mod — game windows on a second monitor; no game data
5. **Automatic SAR** — code mod — right-click SAR; the campaign pays for survivors
6. **Identify Expanded** — code mod — identification and challenge orders; reads its own ini

## Tier 2 — weapon/system databases (this exact order)

7. **SAM Pack** — author: "top of TOE"
8. **PLA Land Unit Pack** — author: "above any other PLA-related mods"
9. **Dingtools Weapon Pack** — author: "above any of my mods"
10. **U.S. Navy 2027 Capabilities mod** — above Euromod - it ships better RIM-116/RIM-66/RIM-174 than Euromod's
11. **Euromod - Main Pack** — above all Euromod addons
12. **Modern PLAN Systems** — above PLAN ships

## Tier 3 — patches, each above what it modifies (this exact order)

13. **F-35C Lightning II Alt. Loadouts** — KEEP — SEST F-35C JATM is built from it and loadouts hang a round it ships; must stay below the SEST pack
14. **F/A-18 Murder Hornet with AIM-174B** — above other F/A-18E/F sources
15. **B-52G with AGM-86 (realistic nuke)** — patches the vanilla B-52G
16. **Tu-95 With AS-15 (Kh-55) ALCM (more realistic nuke)** — global munition edits — treat as a patch, not an aircraft
17. **Flight Deck Ops** — above carriers
18. **Air Deck Operations Upgrade - Nimitz (2000s)** — KEEP — the campaigns place its carrier (Flight Deck Day)
19. **Ground Upgrade: SPAA** — edits ground-unit values

## Tier 4 — fleets, ships, submarines

20. 1143.5 Kuznetsov
21. Anduril Maritime Drones
22. Auxilliary Merchant Pack
23. Charles De Gaulle & Modern French Navy Pack (WIP)
24. Chinese Navy (PLAN)
25. Clemenceau-class Aircraft Carrier
26. Euromod - Cold War Spanish Navy
27. Euromod - Modern British Navy
28. Euromod - Modern Dutch navy
29. Euromod - Modern German Navy
30. Euromod - Modern Indian Navy
31. Euromod - Modern Italian Navy
32. Euromod - Modern Japanese Maritime Self Defence Force
33. Euromod - Modern Nordic Navy
34. Euromod - Modern Royal Australian Navy Mod
35. Euromod - Modern Spanish Navy
36. Euromod - Singapore Navy
37. Euromod - Turkiye Navy
38. EUROMOD-Armada de Chile — *canonical order puts it below RADF and Euromod RAN, whose Type 277Q and Adelaide fire-control sections win*
39. Euromod-Brazilian Armed Forces(2000)
40. Euromod-HD Hyundai Export Ships Mod
41. Euromod-South Korea Navy
42. Gerald R. Ford-class CVN Aircraft Carrier (Updated Dependencies)
43. Italian Navy Mod
44. JMSDF Destroyer Custom Model Pack (JMSDF Fleet)
45. JMSDF Hyūga Class — Hyūga & Ise
46. Kirov-class (Pyotr Velikiy Upgrade)
47. Merchants Expanded
48. Modern Hellenic Navy
49. Modern JMSDF Submarines
50. Modern Republic of China (Taiwan) Navy
51. Modern US Navy
52. Mogami-class Frigate
53. Moloti's Armed Merchantmen — *beside Merchants Expanded; no collision with anything, position free*
54. Nimitz Expanded
55. Philippines: The Luzon Line — *canonical order puts it below RADF and below KC-135 ([MK22])*
56. PLAN Submarines
57. PLAN Type 001 Aircraft Carrier Liaoning
58. PLAN Type 001A Aircraft Carrier Shandong
59. PLAN Type 071 Amphibious Transport Dock
60. Project 2498 Zyetseth Class Assault Vessel
61. RAN / Echidna SRT-01
62. RAN Ghost Shark XL-AUV
63. RE-power: the resupply mod — *canonical order puts it last, below the Luzon Line and the Siam Shield, with which it shares no files*
64. Royal Australian Defence Forces — *canonical order puts it in the bottom block above The Royal Navy: it loses every duplicate*
65. Russian Navy 21
66. Russian Submarines (Yasen, Akula, Sierra I/II, Oscar II, Belgorod, Typhoon, Delta IV classes)
67. Saronic Corsair ASV
68. Thailand: The Siam Shield — *canonical order puts it below the Luzon Line (same author), which keeps the 11 rounds and textures both ship*
69. The Royal Navy — *canonical order puts it in the bottom block below RADF; SEST Collection Fixes restores the game files it ships stale*
70. Type 003 Fujian / Type 004 CVN Aircraft Carriers
71. United States Naval Aviation
72. Virginia-, Seawolf-, and Ohio-class Submarines

## Tier 5 — aircraft, helicopters, UAVs, land units, weapons, civilian

73. <<E-3G>>
74. [CT] TRAM
75. [CT] UNREP
76. [CT] UNREP Beta
77. A-10A Thunderbolt II
78. A-10C
79. ADM-160-N MALD-N
80. AH-64 Apache
81. Anduril FQ-44 Fury US Navy Carrier Wingmen
82. Apex Predators MIG-29A & F-16A
83. Armed Oil Rig with Helo MOD
84. ARRW (AGM-183)
85. B-1B Lancer
86. B-2 Spirit
87. B-21 Raider
88. B-52H Stratofortress
89. Boeing MQ-25A Stingray Carrier UAV (Tanker / EW / SEAD)
90. Boeing MQ-28A & MQ-28N Ghost Bat
91. Boeing P-8 Poseidon
92. Bréguet Br.1050 Alizé — *canonical order puts it below The Royal Navy and RADF, above Aquilon*
93. Buildings and Targets for Missions
94. CH-53E Standalone v0.1.0
95. ChengDu J-10C Vigorous Dragon
96. Chinese UAV Collection — Fictional
97. Civil Aircraft Mod (Airbus Family)
98. Civil Airliners - VIP & State Transports
99. Civil Airliners Mega Pack
100. Civilian AS350 Ecureuil/AStar MOD
101. Controls & Settings
102. Cruise Ships & Liners
103. David's Sling
104. DCM Construction Extension
105. DCM: Expanded Ground Forces
106. Dynamic Campaign Mod
107. EC-2 Stand Off Jammer
108. EMAD
109. Etendard Family Jets — *canonical order puts it below French Air Force, whose Magic 2 the Mirage 2000s keep*
110. Eurofighter Typhoon
111. Euromod - Anchorchain Expansion Pack
112. F-117 Nighthawk
113. F-15 EX Eagle II
114. F-15E StrikeEagle
115. F-15J Peace Eagle
116. F-16C Fighting Falcon (modern)
117. F-22 Raptor
118. F-2A 'Viper Zero'
119. F-8 Crusader — *canonical order puts it below French Air Force and the Etendards: its Magic 2 is an outlier*
120. FAMM and MACE Loadouts
121. Fattah-1
122. Fattah-2
123. French Air Force — *canonical order puts it in the bottom block, below THE REDFOR MOD and above the Etendard, F-8 and Gripen packs: its 12 shared rounds are identical or older copies of the MQ-9 Reaper's, the French Navy pack's and the Soviet AEW&C pack's, and it loses every one; the Rafale and Mirage 2000 families load from it alone*
124. French Army Vehicles
125. French Helicopter Package
126. General Atomics MQ-9 Reaper
127. Ground Upgrade: IFV — *below KC-135 so the game's [TOW_M2] holds*
128. Ground Upgrade: MBT
129. Humpback Whale
130. Hypersonic Waverider Suite: RGM-111E / UGM-111E Mjolnir & RIM-111E-A Thor
131. IL-78 TANKER
132. Iran Bell-212
133. Iran UAV Shahed 238
134. Iskander TBM
135. J-20 (歼-20 威龙)
136. J-36 Tailless Fighter
137. JAS-39 Gripen — *canonical order puts it below French Air Force ([Damoncles]) and above Ultimate Missile Workshop (its AIM-120C-7)*
138. Ka-27RLD
139. Ka-52K Katran (alt-history 1985)
140. KC-135 STRATOTANKER
141. KC-46A Pegasus - Strategic Tanker
142. Lockheed AC-130 Pack
143. Marine Fauna Expansion
144. McDonnell Douglas KC-10A Extender - Strategic Tanker
145. MH-60R Seahawk — *keep subscribed: ADO Nimitz 2000s draws its deck Seahawks from this mod's usn_sh-60b model folder. The MH-60R squadron table is SEST Collection Fixes' now (United States Naval Aviation's, written for the model that loads, plus 816 Squadron RAN), so its position above US Naval Aviation no longer decides it; unit file stays with U.S. Navy 2027*
146. Mi-8 T/TV
147. Mi-8EW
148. MIG-29 Family — *watchlist: MiG-29/R-series overlap*
149. MiG-31 Foxhound
150. MiG-35 Fulcrum-F (米格-35 支点-F)
151. Mil Mi-24 Hind
152. Mil Mi-26 Halo
153. Mil Mi-6 Hook
154. Modern Hellenic Air Force
155. MV-75 Cheyenne II — *beside the MV-22B; no collision with anything, position free*
156. NATO E-3A Sentry
157. NATO Ground Enhancement Series 2: Artillery
158. Pakistani Pack — *canonical order puts it below Red Storm Arsenal, whose [KLC-7] the SEST-fielded KJ-600 uses*
159. Pickup truck extension
160. PLA & PLAN & PLAAF AEP — *Anchorchain expansion — below the loader, with the Euromod one*
161. PLA Shenyang J-11BS
162. PLA Sukhoi Su-27UBK
163. PLAAF Aircraft Pack — *canonical order puts it in the bottom block, below the Gripen and above Ultimate Missile Workshop and Red Storm Arsenal: 56 shared files all lost to the specialist PLAAF mods above it, so only its H-6 family, J-7s, J-10A and 39 rounds load; SEST Collection Fixes restores the English loading tips its language_en folder overwrites*
164. R.A.T.S. Keel
165. R.A.T.S. Rigging
166. R.A.T.S. Sensor Views
167. RC-135V/W Rivet Joint — *above Red Storm Arsenal, whose RC-135W is a different file (usaf_rc_135) — no collision; its sensors.ini merges*
168. Real photos of airplanes and helicopters
169. Rebuilt J-16 / J-16D — *duplicate platform with Shenyang J-16A — different unit ids, both load*
170. Road Mobile ICBMs (Topol-M, DF-41)
171. RQ-180 White Bat Airframe
172. RS-28 Sarmat (SS-X-30) - Hardened Cold-Launch Silo & Multi-Stage Sub-Orbital ICBM
173. Russian Ground Enhancement Series 1: Artillery
174. S-350 Vityaz — *below S-500; loses its 2 shared files to Euromod*
175. S-500 — *below S-400 SAM (the Flap Lid SEST places)*
176. SA-21/S-400 SAM — *watchlist: land air-defense overlap*
177. SAAB AEW&C PACK
178. SCUD-B
179. Sea Lynx
180. Sea Venom - Aquilon — *canonical order puts it below The Royal Navy and RADF (shared rack ids)*
181. SEJJIL (Iran Ballistic Missiles)
182. Sensor View
183. Sensor View (second item)
184. Sensor View - Colour-blind palette
185. Sensor View - Euromod support
186. Sensor View - ExtendedGuidance support
187. Shahed-136 Kamikaze Drone (Geran-2)
188. Shenyang J-16A (歼-16A 潜龙)
189. Shenyang J-50 (沈阳航空工业 歼-50)
190. Small and Medium-Sized UAV Series [WIP] (中小型无人机系列)
191. South Korean Land Unit Pack
192. Soviet AEW&C + Transport Aircraft (A-50 / Il-76)
193. Soviet Naval Aviation - Beriev Be-12 Chayka (Mail)
194. Steelfin
195. Su-25 Frogfoot
196. SU-57 Felon (重刑犯)
197. Sukhoi Flanker Family (苏霍伊侧卫家族)
198. Swedish Armed Forces - Combined pack
199. Terminal High Altitude Area Defense (T.H.A.A.D) System (AN/TPY-2 Radar System included)
200. TU-160 Blackjack
201. Tu-214R Family (图-214R家族)
202. Tu-95K-22 Bear G MOD — *watchlist: see Tu-95 row*
203. Tu-95MS (X-101) — *watchlist: order vs the other Tu-95 mods decides shared files*
204. Type 12 SSM-ER Anti-Ship Missile System
205. U-2 "Dragon Lady"
206. US Army Long Range Fires
207. V-22 Osprey / SV-22 2024 ASW prototype
208. VH-3D Marine One MOD
209. Whales & Dolphins of the World
210. XIAN JH-7A (歼轰-7A 飞豹)
211. Y-20 / KJ-3000
212. YF-23 Black Widow II
213. 六代机补全计划 (F-47)

## Tier 6 — airbases last

214. Modern Chinese Airbase (Large)
215. Modern Russian Airbase (Large)
216. Modern US Airbase

## Tier 7 — bulk arsenals, below everything they duplicate

217. **THE REDFOR MOD** — consolidation pack below the specialists it copied (Su-27, TU-16N, P-750, Russian Navy 21, Euromod): loses every shared file
218. **Ultimate Missile Workshop** — below everything it duplicates, on the player's call: its author's 'above all' would take 91 rounds and break the Gripen's AIM-120C-7
219. **Red Storm Arsenal** — near the bottom - 638 unique files kept, 13 duplicated ones all lose; only the Pakistani Pack, the two Commonwealth packs, the Cold War rocket carriers, Chile, the Luzon Line, the Siam Shield and RE-power sit below it

