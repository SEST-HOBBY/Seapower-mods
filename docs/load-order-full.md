# Mod tiers — every active mod by tier

Generated from `data/mod-catalog.json` by `tools/generate_load_order.py` — 226 active subscriptions plus the SEST Integration Pack (29 packs consolidated). Top of the Mod Manager = highest priority: the higher-listed mod wins file conflicts.

This is a tier grouping, NOT the load order. The canonical Mod Manager order is `data/load-order.tokens.txt` (227 entries: SEST_Integration plus the 226 Workshop mods); the pack ships it as LOAD-ORDER.txt and SETUP writes it. Where the numbering below differs, the canonical order wins (for example, its last four are **Controls & Settings**, **[CT] UNREP**, **DCM: Expanded Ground Forces** and **DCM Construction Extension**).

Tier 0 is the SEST block and must stay unbroken at the top. Tiers 1–3 are ordered deliberately (position changes behavior). Tiers 4–6 are listed alphabetically here — within them, order only matters between mods flagged in the conflict watchlist (`docs/conflicts-and-load-order.md`).

## Tier 0 — the consolidated SEST pack (must stay above everything)

1. **SEST Integration Pack** — ALL SEST content consolidated into one entry by tools/consolidate_packs.py - one Mod Manager slot at the very top carries every patch, so nothing can jump over an individual pack again

## Tier 1 — loader

2. **Anchor Chain** — loader, with its preloader (SeaLifter is not needed)

## Tier 1b — code mods (Anchor Chain family; position among themselves is free)

3. **Custom Loadout Editor** — code mod — position not order-sensitive
4. **Better TacMap** — code mod — UI
5. **Group Manager** — compact formation UI and aircraft map grouping; Anchor Chain
6. **Contact Log** — code mod — sortable contact-log window; no game data, one _info.ini
7. **Sea Power Topographic Map** — code mod — tactical-map heights and depths; no game data
8. **Sea Power Pop-Out Windows** — code mod — game windows on a second monitor; no game data
9. **Combat Cost Tracker** — USD expenditure and loss overlay; SEST cost catalog extensions load above it
10. **Coordinated Strike Tool** — code mod — time-on-target planner (F8); no game data, one _info.ini
11. **Automatic SAR** — code mod — right-click SAR; the campaign pays for survivors
12. **Identify Expanded** — code mod — identification and challenge orders; reads its own ini

## Tier 2 — weapon/system databases (this exact order)

13. **SAM Pack** — author: "top of TOE"
14. **PLA Land Unit Pack** — author: "above any other PLA-related mods"
15. **Dingtools Weapon Pack** — author: "above any of my mods"
16. **U.S. Navy 2027 Capabilities mod** — above Euromod - it ships better RIM-116/RIM-66/RIM-174 than Euromod's
17. **Euromod - Main Pack** — above all Euromod addons
18. **Modern PLAN Systems** — above PLAN ships

## Tier 3 — patches, each above what it modifies (this exact order)

19. **F-35C Lightning II Alt. Loadouts** — KEEP — SEST F-35C JATM is built from it and loadouts hang a round it ships; must stay below the SEST pack
20. **F/A-18 Murder Hornet with AIM-174B** — above other F/A-18E/F sources
21. **B-52G with AGM-86 (realistic nuke)** — patches the vanilla B-52G
22. **Tu-95 With AS-15 (Kh-55) ALCM (more realistic nuke)** — global munition edits — treat as a patch, not an aircraft
23. **Flight Deck Ops** — above carriers
24. **Air Deck Operations Upgrade - Nimitz (2000s)** — KEEP — the campaigns place its carrier (Flight Deck Day)
25. **Ground Upgrade: SPAA** — edits ground-unit values

## Tier 4 — fleets, ships, submarines

26. 1143.5 Kuznetsov
27. Anduril Maritime Drones
28. Auxilliary Merchant Pack
29. Charles De Gaulle & Modern French Navy Pack (WIP)
30. Chinese Navy (PLAN)
31. Clemenceau-class Aircraft Carrier
32. Euromod - Cold War Spanish Navy
33. Euromod - Modern British Navy
34. Euromod - Modern Dutch navy
35. Euromod - Modern German Navy
36. Euromod - Modern Indian Navy
37. Euromod - Modern Italian Navy
38. Euromod - Modern Japanese Maritime Self Defence Force
39. Euromod - Modern Nordic Navy
40. Euromod - Modern Royal Australian Navy Mod
41. Euromod - Modern Spanish Navy
42. Euromod - Singapore Navy
43. Euromod - Turkiye Navy
44. EUROMOD-Armada de Chile — *canonical order puts it below RADF and Euromod RAN, whose Type 277Q and Adelaide fire-control sections win*
45. Euromod-Brazilian Armed Forces(2000)
46. Euromod-HD Hyundai Export Ships Mod
47. Euromod-South Korea Navy
48. Gerald R. Ford-class CVN Aircraft Carrier (Updated Dependencies)
49. Italian Navy Mod
50. JMSDF Destroyer Custom Model Pack (JMSDF Fleet)
51. JMSDF Hyūga Class — Hyūga & Ise
52. Kirov-class (Pyotr Velikiy Upgrade)
53. Merchants Expanded
54. Modern Hellenic Navy
55. Modern JMSDF Submarines
56. Modern Republic of China (Taiwan) Navy
57. Modern US Navy
58. Mogami-class Frigate
59. Moloti's Armed Merchantmen — *beside Merchants Expanded; no collision with anything, position free*
60. Nimitz Expanded
61. Philippines: The Luzon Line — *canonical order puts it below RADF and below KC-135 ([MK22])*
62. PLAN Submarines
63. PLAN Type 001 Aircraft Carrier Liaoning
64. PLAN Type 001A Aircraft Carrier Shandong
65. PLAN Type 071 Amphibious Transport Dock
66. Project 2498 Zyetseth Class Assault Vessel
67. RAN / Echidna SRT-01
68. RAN Ghost Shark XL-AUV
69. RE-power: the resupply mod — *canonical order puts it last, below the Luzon Line and the Siam Shield, with which it shares no files*
70. Royal Australian Defence Forces — *canonical order puts it in the bottom block above The Royal Navy: it loses every duplicate*
71. Royal Navy Type 23 'Duke Class' Frigate [OLD] — *verified additive — position free*
72. Russian Navy 21
73. Russian Submarines (Yasen, Akula, Sierra I/II, Oscar II, Belgorod, Typhoon, Delta IV classes)
74. Saronic Corsair ASV
75. Thailand: The Siam Shield — *canonical order puts it below the Luzon Line (same author), which keeps the 11 rounds and textures both ship*
76. The Royal Navy — *canonical order puts it in the bottom block below RADF; SEST Collection Fixes restores the game files it ships stale*
77. Type 003 Fujian / Type 004 CVN Aircraft Carriers
78. United States Naval Aviation
79. Virginia-, Seawolf-, and Ohio-class Submarines

## Tier 5 — aircraft, helicopters, UAVs, land units, weapons, civilian

80. <<E-3G>>
81. [CT] TRAM
82. [CT] UNREP
83. A-10A Thunderbolt II
84. A-10C
85. ADM-160-N MALD-N
86. AH-64 Apache
87. Anduril FQ-44 Fury US Navy Carrier Wingmen
88. Apex Predators MIG-29A & F-16A
89. Armed Oil Rig with Helo MOD
90. ARRW (AGM-183)
91. B-1B Lancer
92. B-2 Spirit
93. B-21 Raider
94. B-52H Stratofortress
95. Boeing MQ-25A Stingray Carrier UAV (Tanker / EW / SEAD)
96. Boeing MQ-28A & MQ-28N Ghost Bat
97. Boeing P-8 Poseidon
98. Bréguet Br.1050 Alizé — *canonical order puts it below The Royal Navy and RADF, above Aquilon*
99. Buildings and Targets for Missions
100. CH-53E Standalone v0.1.0
101. ChengDu J-10C Vigorous Dragon
102. Chinese UAV Collection — Fictional
103. Civil Aircraft Mod (Airbus Family)
104. Civil Airliners - VIP & State Transports
105. Civil Airliners Mega Pack
106. Civilian AS350 Ecureuil/AStar MOD
107. Controls & Settings
108. Cruise Ships & Liners
109. David's Sling
110. DCM Construction Extension
111. DCM: Expanded Ground Forces
112. Dynamic Campaign Mod
113. EC-2 Stand Off Jammer
114. EMAD
115. Etendard Family Jets — *canonical order puts it below French Air Force, whose Magic 2 the Mirage 2000s keep*
116. Eurofighter Typhoon
117. Euromod - Anchorchain Expansion Pack
118. F-117 Nighthawk
119. F-15 EX Eagle II
120. F-15E StrikeEagle
121. F-15J Peace Eagle
122. F-16C Fighting Falcon (modern)
123. F-22 Raptor
124. F-2A 'Viper Zero'
125. F-8 Crusader — *canonical order puts it below French Air Force and the Etendards: its Magic 2 is an outlier*
126. FAMM and MACE Loadouts
127. Fattah-1
128. Fattah-2
129. French Air Force — *canonical order puts it in the bottom block, below THE REDFOR MOD and above the Etendard, F-8 and Gripen packs: its 12 shared rounds are identical or older copies of the MQ-9 Reaper's, the French Navy pack's and the Soviet AEW&C pack's, and it loses every one; the Rafale and Mirage 2000 families load from it alone*
130. French Army Vehicles
131. French Helicopter Package
132. General Atomics MQ-9 Reaper
133. Ground Upgrade: IFV — *below KC-135 so the game's [TOW_M2] holds*
134. Ground Upgrade: MBT
135. Humpback Whale
136. Hypersonic Waverider Suite: RGM-111E / UGM-111E Mjolnir & RIM-111E-A Thor
137. IL-78 TANKER
138. Iran Bell-212
139. Iran UAV Shahed 238
140. Iskander TBM
141. J-20 (歼-20 威龙)
142. J-36 Tailless Fighter
143. JAS-39 Gripen — *canonical order puts it below French Air Force ([Damoncles]) and above Ultimate Missile Workshop (its AIM-120C-7)*
144. Ka-27RLD
145. Ka-52K Katran (alt-history 1985)
146. KC-135 STRATOTANKER
147. KC-46A Pegasus - Strategic Tanker
148. Lockheed AC-130 Pack
149. Marine Fauna Expansion
150. McDonnell Douglas KC-10A Extender - Strategic Tanker
151. MH-60R Seahawk — *keep subscribed: ADO Nimitz 2000s draws its deck Seahawks from this mod's usn_sh-60b model folder. The MH-60R squadron table is SEST Collection Fixes' now (United States Naval Aviation's, written for the model that loads, plus 816 Squadron RAN), so its position above US Naval Aviation no longer decides it; unit file stays with U.S. Navy 2027*
152. Mi-8 T/TV
153. Mi-8EW
154. MIG-29 Family — *watchlist: MiG-29/R-series overlap*
155. MiG-31 Foxhound
156. MiG-35 Fulcrum-F (米格-35 支点-F)
157. Mil Mi-24 Hind
158. Mil Mi-26 Halo
159. Mil Mi-6 Hook
160. Modern Hellenic Air Force
161. MORE SU-24M VARIANTS
162. MV-75 Cheyenne II — *beside the MV-22B; no collision with anything, position free*
163. NATO E-3A Sentry
164. NATO Ground Enhancement Series 2: Artillery
165. Pakistani Pack — *canonical order puts it below Red Storm Arsenal, whose [KLC-7] the SEST-fielded KJ-600 uses*
166. Pickup truck extension
167. PLA & PLAN & PLAAF AEP — *Anchorchain expansion — below the loader, with the Euromod one*
168. PLA Shenyang J-11BS
169. PLA Sukhoi Su-27UBK
170. PLAAF Aircraft Pack — *canonical order puts it in the bottom block, below the Gripen and above Ultimate Missile Workshop and Red Storm Arsenal: 56 shared files all lost to the specialist PLAAF mods above it, so only its H-6 family, J-7s, J-10A and 39 rounds load; SEST Collection Fixes restores the English loading tips its language_en folder overwrites*
171. R.A.T.S. Keel
172. R.A.T.S. Rigging
173. R.A.T.S. Sensor Views
174. RC-135V/W Rivet Joint — *above Red Storm Arsenal, whose RC-135W is a different file (usaf_rc_135) — no collision; its sensors.ini merges*
175. Real photos of airplanes and helicopters
176. Rebuilt J-16 / J-16D — *duplicate platform with Shenyang J-16A — different unit ids, both load*
177. Road Mobile ICBMs (Topol-M, DF-41)
178. Royal Navy Westland Lynx HAS.3 Kitbash [OLD] — *verified additive — position free*
179. RQ-180 White Bat Airframe
180. RS-28 Sarmat (SS-X-30) - Hardened Cold-Launch Silo & Multi-Stage Sub-Orbital ICBM
181. Russian Ground Enhancement Series 1: Artillery
182. S-350 Vityaz — *below S-500; loses its 2 shared files to Euromod*
183. S-500 — *below S-400 SAM (the Flap Lid SEST places)*
184. SA-21/S-400 SAM — *watchlist: land air-defense overlap*
185. SAAB AEW&C PACK
186. SCUD-B
187. Sea Lynx
188. Sea Venom - Aquilon — *canonical order puts it below The Royal Navy and RADF (shared rack ids)*
189. SEJJIL (Iran Ballistic Missiles)
190. Sensor View
191. Sensor View (second item)
192. Sensor View - Colour-blind palette
193. Sensor View - Euromod support
194. Sensor View - ExtendedGuidance support
195. Shahed-136 Kamikaze Drone (Geran-2)
196. Shenyang J-16A (歼-16A 潜龙)
197. Shenyang J-50 (沈阳航空工业 歼-50)
198. Small and Medium-Sized UAV Series [WIP] (中小型无人机系列)
199. South Korean Land Unit Pack
200. Soviet AEW&C + Transport Aircraft (A-50 / Il-76)
201. Soviet Naval Aviation - Beriev Be-12 Chayka (Mail)
202. Steelfin
203. Su-25 Frogfoot
204. SU-57 Felon (重刑犯)
205. Sukhoi Flanker Family (苏霍伊侧卫家族)
206. Swedish Armed Forces - Combined pack
207. Terminal High Altitude Area Defense (T.H.A.A.D) System (AN/TPY-2 Radar System included)
208. TU-160 Blackjack
209. Tu-214R Family (图-214R家族)
210. Tu-95K-22 Bear G MOD — *watchlist: see Tu-95 row*
211. Tu-95MS (X-101) — *watchlist: order vs the other Tu-95 mods decides shared files*
212. Type 12 SSM-ER Anti-Ship Missile System
213. U-2 "Dragon Lady"
214. US Army Long Range Fires
215. V-22 Osprey / SV-22 2024 ASW prototype
216. VH-3D Marine One MOD
217. Whales & Dolphins of the World
218. XIAN JH-7A (歼轰-7A 飞豹)
219. Y-20 / KJ-3000
220. YF-23 Black Widow II
221. 六代机补全计划 (F-47)

## Tier 6 — airbases last

222. Modern Chinese Airbase (Large)
223. Modern Russian Airbase (Large)
224. Modern US Airbase

## Tier 7 — bulk arsenals, below everything they duplicate

225. **THE REDFOR MOD** — consolidation pack below the specialists it copied (Su-27, TU-16N, P-750, Russian Navy 21, Euromod): loses every shared file
226. **Ultimate Missile Workshop** — below everything it duplicates, on the player's call: its author's 'above all' would take 91 rounds and break the Gripen's AIM-120C-7
227. **Red Storm Arsenal** — near the bottom - 638 unique files kept, 13 duplicated ones all lose; only the Pakistani Pack, the two Commonwealth packs, the Cold War rocket carriers, Chile, the Luzon Line, the Siam Shield and RE-power sit below it

