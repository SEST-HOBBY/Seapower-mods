# Mod tiers — every active mod by tier

Generated from `data/mod-catalog.json` by `tools/generate_load_order.py` — 223 active subscriptions plus the SEST Integration Pack (30 packs consolidated). Top of the Mod Manager = highest priority: the higher-listed mod wins file conflicts.

This is a tier grouping, NOT the load order. The canonical Mod Manager order is `data/load-order.tokens.txt` (224 entries: SEST_Integration plus the 223 Workshop mods); the pack ships it as LOAD-ORDER.txt and SETUP writes it. Where the numbering below differs, the canonical order wins (for example, its last four are **DCM: Expanded Ground Forces**, **DCM Construction Extension**, **Euromod - Cold War Dutch Navy Mod** and **General Dynamics F-16D Block 40 Barak II**).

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
26. Euromod - Cold War Dutch Navy Mod
27. Euromod - Cold War Spanish Navy
28. Euromod - Modern British Navy
29. Euromod - Modern Dutch navy
30. Euromod - Modern German Navy
31. Euromod - Modern Indian Navy
32. Euromod - Modern Italian Navy
33. Euromod - Modern Japanese Maritime Self Defence Force
34. Euromod - Modern Nordic Navy
35. Euromod - Modern Royal Australian Navy Mod
36. Euromod - Modern Spanish Navy
37. Euromod - Singapore Navy
38. Euromod - Turkiye Navy
39. EUROMOD-Armada de Chile — *canonical order puts it below RADF and Euromod RAN, whose Type 277Q and Adelaide fire-control sections win*
40. Euromod-Brazilian Armed Forces(2000)
41. Euromod-HD Hyundai Export Ships Mod
42. Euromod-South Korea Navy
43. Gerald R. Ford-class CVN Aircraft Carrier (Updated Dependencies)
44. Italian Navy Mod
45. JMSDF Destroyer Custom Model Pack (JMSDF Fleet)
46. JMSDF Hyūga Class — Hyūga & Ise
47. Kirov-class (Pyotr Velikiy Upgrade)
48. Merchants Expanded
49. Modern Hellenic Navy
50. Modern JMSDF Submarines
51. Modern Republic of China (Taiwan) Navy
52. Modern US Navy
53. Mogami-class Frigate
54. Moloti's Armed Merchantmen — *beside Merchants Expanded; no collision with anything, position free*
55. Nimitz Expanded
56. Philippines: The Luzon Line — *canonical order puts it below RADF and below KC-135 ([MK22])*
57. PLAN Submarines
58. PLAN Type 001 Aircraft Carrier Liaoning
59. PLAN Type 001A Aircraft Carrier Shandong
60. PLAN Type 071 Amphibious Transport Dock
61. Project 2498 Zyetseth Class Assault Vessel
62. RAN / Echidna SRT-01
63. RAN Ghost Shark XL-AUV
64. RE-power: the resupply mod — *canonical order puts it last, below the Luzon Line and the Siam Shield, with which it shares no files*
65. Republic of China Armed Forces
66. Royal Australian Defence Forces — *canonical order puts it in the bottom block above The Royal Navy: it loses every duplicate*
67. Russian Navy 21
68. Russian Submarines (Yasen, Akula, Sierra I/II, Oscar II, Belgorod, Typhoon, Delta IV classes)
69. Saronic Corsair ASV
70. Thailand: The Siam Shield — *canonical order puts it below the Luzon Line (same author), which keeps the 11 rounds and textures both ship*
71. The Royal Navy — *canonical order puts it in the bottom block below RADF; SEST Collection Fixes restores the game files it ships stale*
72. Turkish Navy Mod
73. Type 003 Fujian / Type 004 CVN Aircraft Carriers
74. United States Naval Aviation
75. Virginia-, Seawolf-, and Ohio-class Submarines

## Tier 5 — aircraft, helicopters, UAVs, land units, weapons, civilian

76. <<E-3G>>
77. [CT] TRAM
78. [CT] UNREP
79. [CT] UNREP Beta
80. A-10A Thunderbolt II
81. A-10C
82. ADM-160-N MALD-N
83. AH-64 Apache
84. Anduril FQ-44 Fury US Navy Carrier Wingmen
85. Apex Predators MIG-29A & F-16A
86. Armed Oil Rig with Helo MOD
87. ARRW (AGM-183)
88. B-1B Lancer
89. B-2 Spirit
90. B-21 Raider
91. B-52H Stratofortress
92. Boeing MQ-25A Stingray Carrier UAV (Tanker / EW / SEAD)
93. Boeing MQ-28A & MQ-28N Ghost Bat
94. Boeing P-8 Poseidon
95. Bréguet Br.1050 Alizé — *canonical order puts it below The Royal Navy and RADF, above Aquilon*
96. Buildings and Targets for Missions
97. CH-53E Standalone v0.1.0
98. ChengDu J-10C Vigorous Dragon
99. Chinese UAV Collection — Fictional
100. Civil Aircraft Mod (Airbus Family)
101. Civil Airliners - VIP & State Transports
102. Civil Airliners Mega Pack
103. Civilian AS350 Ecureuil/AStar MOD
104. Controls & Settings
105. Cruise Ships & Liners
106. David's Sling
107. DCM Construction Extension
108. DCM: Expanded Ground Forces
109. Dynamic Campaign Mod
110. EC-2 Stand Off Jammer
111. EMAD
112. Etendard Family Jets — *canonical order puts it below French Air Force, whose Magic 2 the Mirage 2000s keep*
113. Eurofighter Typhoon
114. Euromod - Anchorchain Expansion Pack
115. F-117 Nighthawk
116. F-15 EX Eagle II
117. F-15E StrikeEagle
118. F-15J Peace Eagle
119. F-16C Fighting Falcon (modern)
120. F-22 Raptor
121. F-2A 'Viper Zero'
122. F-8 Crusader — *canonical order puts it below French Air Force and the Etendards: its Magic 2 is an outlier*
123. FAMM and MACE Loadouts
124. Fattah-1
125. Fattah-2
126. French Air Force — *canonical order puts it in the bottom block, below THE REDFOR MOD and above the Etendard, F-8 and Gripen packs: its 12 shared rounds are identical or older copies of the MQ-9 Reaper's, the French Navy pack's and the Soviet AEW&C pack's, and it loses every one; the Rafale and Mirage 2000 families load from it alone*
127. French Army Vehicles
128. French Helicopter Package
129. General Atomics MQ-9 Reaper
130. General Dynamics F-16D Block 40 Barak II
131. Ground Upgrade: IFV — *below KC-135 so the game's [TOW_M2] holds*
132. Ground Upgrade: MBT
133. Humpback Whale
134. Hypersonic Waverider Suite: RGM-111E / UGM-111E Mjolnir & RIM-111E-A Thor
135. IL-78 TANKER
136. Iran Bell-212
137. Iran UAV Shahed 238
138. Iskander TBM
139. J-20 (歼-20 威龙)
140. J-36 Tailless Fighter
141. JAS-39 Gripen — *canonical order puts it below French Air Force ([Damoncles]) and above Ultimate Missile Workshop (its AIM-120C-7)*
142. Ka-27RLD
143. Ka-52K Katran (alt-history 1985)
144. KC-135 STRATOTANKER
145. KC-46A Pegasus - Strategic Tanker
146. Lockheed AC-130 Pack
147. Marine Fauna Expansion
148. McDonnell Douglas KC-10A Extender - Strategic Tanker
149. MH-60R Seahawk — *keep subscribed: ADO Nimitz 2000s draws its deck Seahawks from this mod's usn_sh-60b model folder. The MH-60R squadron table is SEST Collection Fixes' now (United States Naval Aviation's, written for the model that loads, plus 816 Squadron RAN), so its position above US Naval Aviation no longer decides it; unit file stays with U.S. Navy 2027*
150. Mi-8 T/TV
151. Mi-8EW
152. MIG-29 Family — *watchlist: MiG-29/R-series overlap*
153. MiG-31 Foxhound
154. MiG-35 Fulcrum-F (米格-35 支点-F)
155. Mil Mi-24 Hind
156. Mil Mi-26 Halo
157. Mil Mi-6 Hook
158. Modern Hellenic Air Force
159. MV-75 Cheyenne II — *beside the MV-22B; no collision with anything, position free*
160. NATO E-3A Sentry
161. NATO Ground Enhancement Series 2: Artillery
162. Pakistani Pack — *canonical order puts it below Red Storm Arsenal, whose [KLC-7] the SEST-fielded KJ-600 uses*
163. Pickup truck extension
164. PLA & PLAN & PLAAF AEP — *Anchorchain expansion — below the loader, with the Euromod one*
165. PLA Shenyang J-11BS
166. PLA Sukhoi Su-27UBK
167. PLAAF Aircraft Pack — *canonical order puts it in the bottom block, below the Gripen and above Ultimate Missile Workshop and Red Storm Arsenal: 56 shared files all lost to the specialist PLAAF mods above it, so only its H-6 family, J-7s, J-10A and 39 rounds load; SEST Collection Fixes restores the English loading tips its language_en folder overwrites*
168. R.A.T.S. Keel
169. R.A.T.S. Rigging
170. R.A.T.S. Sensor Views
171. RC-135V/W Rivet Joint — *above Red Storm Arsenal, whose RC-135W is a different file (usaf_rc_135) — no collision; its sensors.ini merges*
172. Real photos of airplanes and helicopters
173. Rebuilt J-16 / J-16D — *duplicate platform with Shenyang J-16A — different unit ids, both load*
174. Road Mobile ICBMs (Topol-M, DF-41)
175. RORO, Coaster and Dredgers
176. RQ-180 White Bat Airframe
177. RS-28 Sarmat (SS-X-30) - Hardened Cold-Launch Silo & Multi-Stage Sub-Orbital ICBM
178. Russian Ground Enhancement Series 1: Artillery
179. S-350 Vityaz — *below S-500; loses its 2 shared files to Euromod*
180. S-500 — *below S-400 SAM (the Flap Lid SEST places)*
181. SA-21/S-400 SAM — *watchlist: land air-defense overlap*
182. SAAB AEW&C PACK
183. SCUD-B
184. Sea Lynx
185. Sea Venom - Aquilon — *canonical order puts it below The Royal Navy and RADF (shared rack ids)*
186. SEJJIL (Iran Ballistic Missiles)
187. Sensor View
188. Sensor View (second item)
189. Sensor View - Colour-blind palette
190. Sensor View - Euromod support
191. Sensor View - ExtendedGuidance support
192. Shahed-136 Kamikaze Drone (Geran-2)
193. Shenyang J-16A (歼-16A 潜龙)
194. Shenyang J-50 (沈阳航空工业 歼-50)
195. Small and Medium-Sized UAV Series [WIP] (中小型无人机系列)
196. South Korean Land Unit Pack
197. Soviet AEW&C + Transport Aircraft (A-50 / Il-76)
198. Soviet Naval Aviation - Beriev Be-12 Chayka (Mail)
199. Steelfin
200. Su-25 Frogfoot
201. SU-57 Felon (重刑犯)
202. Sukhoi Flanker Family (苏霍伊侧卫家族)
203. Swedish Armed Forces - Combined pack
204. Terminal High Altitude Area Defense (T.H.A.A.D) System (AN/TPY-2 Radar System included)
205. TU-160 Blackjack
206. Tu-214R Family (图-214R家族)
207. Tu-95K-22 Bear G MOD — *watchlist: see Tu-95 row*
208. Tu-95MS (X-101) — *watchlist: order vs the other Tu-95 mods decides shared files*
209. Type 12 SSM-ER Anti-Ship Missile System
210. U-2 "Dragon Lady"
211. US Army Long Range Fires
212. V-22 Osprey / SV-22 2024 ASW prototype
213. VH-3D Marine One MOD
214. Whales & Dolphins of the World
215. XIAN JH-7A (歼轰-7A 飞豹)
216. Y-20 / KJ-3000
217. YF-23 Black Widow II
218. 六代机补全计划 (F-47)

## Tier 6 — airbases last

219. Modern Chinese Airbase (Large)
220. Modern Russian Airbase (Large)
221. Modern US Airbase

## Tier 7 — bulk arsenals, below everything they duplicate

222. **THE REDFOR MOD** — consolidation pack below the specialists it copied (Su-27, TU-16N, P-750, Russian Navy 21, Euromod): loses every shared file
223. **Ultimate Missile Workshop** — below everything it duplicates, on the player's call: its author's 'above all' would take 91 rounds and break the Gripen's AIM-120C-7
224. **Red Storm Arsenal** — near the bottom - 638 unique files kept, 13 duplicated ones all lose; only the Pakistani Pack, the two Commonwealth packs, the Cold War rocket carriers, Chile, the Luzon Line, the Siam Shield and RE-power sit below it

