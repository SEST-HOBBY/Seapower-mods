# Mod tiers — every active mod by tier

Generated from `data/mod-catalog.json` by `tools/generate_load_order.py` — 228 active subscriptions plus the SEST Integration Pack (28 packs consolidated). Top of the Mod Manager = highest priority: the higher-listed mod wins file conflicts.

This is a tier grouping, NOT the load order. The canonical Mod Manager order is `data/load-order.tokens.txt` (229 entries: SEST_Integration plus the 228 Workshop mods); the pack ships it as LOAD-ORDER.txt and SETUP writes it. Where the numbering below differs, the canonical order wins (for example, its last four are **Civil Airliners Mega Pack**, **[CT] TRAM**, **Controls & Settings** and **[CT] UNREP**).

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
13. **Operation STEADFAST LANTERN** — third-party campaign; its nation-flag table (ui/Default/Settings_UI_General.ini) must outrank every other copy, and it is a strict superset of the previous winner's

## Tier 2 — weapon/system databases (this exact order)

14. **SAM Pack** — author: "top of TOE"
15. **PLA Land Unit Pack** — author: "above any other PLA-related mods"
16. **Dingtools Weapon Pack** — author: "above any of my mods"
17. **U.S. Navy 2027 Capabilities mod** — above Euromod - it ships better RIM-116/RIM-66/RIM-174 than Euromod's
18. **Euromod - Main Pack** — above all Euromod addons
19. **Modern PLAN Systems** — above PLAN ships

## Tier 3 — patches, each above what it modifies (this exact order)

20. **F-35C Lightning II Alt. Loadouts** — KEEP — SEST F-35C JATM is built from it and loadouts hang a round it ships; must stay below the SEST pack
21. **F/A-18 Murder Hornet with AIM-174B** — above other F/A-18E/F sources
22. **B-52G with AGM-86 (realistic nuke)** — patches the vanilla B-52G
23. **Tu-95 With AS-15 (Kh-55) ALCM (more realistic nuke)** — global munition edits — treat as a patch, not an aircraft
24. **Flight Deck Ops** — above carriers
25. **Air Deck Operations Upgrade - Nimitz (2000s)** — KEEP — the campaigns place its carrier (Flight Deck Day)
26. **Ground Upgrade: SPAA** — edits ground-unit values

## Tier 4 — fleets, ships, submarines

27. 1143.5 Kuznetsov
28. Anduril Maritime Drones
29. Auxilliary Merchant Pack
30. Charles De Gaulle & Modern French Navy Pack (WIP)
31. Chinese Navy (PLAN)
32. Clemenceau-class Aircraft Carrier
33. Euromod - Cold War Spanish Navy
34. Euromod - Modern British Navy
35. Euromod - Modern Dutch navy
36. Euromod - Modern German Navy
37. Euromod - Modern Indian Navy
38. Euromod - Modern Italian Navy
39. Euromod - Modern Japanese Maritime Self Defence Force
40. Euromod - Modern Nordic Navy
41. Euromod - Modern Royal Australian Navy Mod
42. Euromod - Modern Spanish Navy
43. EUROMOD-Armada de Chile — *canonical order puts it below RADF and Euromod RAN, whose Type 277Q and Adelaide fire-control sections win*
44. Euromod-Brazilian Armed Forces(2000)
45. Euromod-HD Hyundai Export Ships Mod
46. Euromod-South Korea Navy
47. Gerald R. Ford-class CVN Aircraft Carrier (Updated Dependencies)
48. Italian Navy Mod
49. JMSDF Destroyer Custom Model Pack (JMSDF Fleet)
50. JMSDF Hyūga Class — Hyūga & Ise
51. Kirov-class (Pyotr Velikiy Upgrade)
52. Merchants Expanded
53. Modern JMSDF Submarines
54. Modern Republic of China (Taiwan) Navy
55. Modern US Navy
56. Mogami-class Frigate
57. Moloti's Armed Merchantmen — *beside Merchants Expanded; no collision with anything, position free*
58. Nimitz Expanded
59. Philippines: The Luzon Line — *canonical order puts it below RADF and below KC-135 ([MK22])*
60. PLAN Submarines
61. PLAN Type 001 Aircraft Carrier Liaoning
62. PLAN Type 001A Aircraft Carrier Shandong
63. PLAN Type 071 Amphibious Transport Dock
64. Project 2498 Zyetseth Class Assault Vessel
65. RAN / Echidna SRT-01
66. RAN Ghost Shark XL-AUV
67. RE-power: the resupply mod — *canonical order puts it last, below the Luzon Line and the Siam Shield, with which it shares no files*
68. Royal Australian Defence Forces — *canonical order puts it in the bottom block above The Royal Navy: it loses every duplicate*
69. Royal Navy Type 23 'Duke Class' Frigate [OLD] — *verified additive — position free*
70. Russian Navy 21
71. Russian Submarines (Yasen, Akula, Sierra I/II, Oscar II, Belgorod, Typhoon, Delta IV classes)
72. Saronic Corsair ASV
73. Thailand: The Siam Shield — *canonical order puts it below the Luzon Line (same author), which keeps the 11 rounds and textures both ship*
74. The Royal Navy — *canonical order puts it in the bottom block below RADF; SEST Collection Fixes restores the game files it ships stale*
75. Type 003 Fujian / Type 004 CVN Aircraft Carriers
76. United States Naval Aviation
77. Virginia-, Seawolf-, and Ohio-class Submarines

## Tier 5 — aircraft, helicopters, UAVs, land units, weapons, civilian

78. <<E-3G>>
79. [CT] TRAM
80. [CT] UNREP
81. A-10A Thunderbolt II
82. A-10C
83. ADM-160-N MALD-N
84. AH-64 Apache
85. Anduril FQ-44 Fury US Navy Carrier Wingmen
86. Apex Predators MIG-29A & F-16A
87. Armed Oil Rig with Helo MOD
88. ARRW (AGM-183)
89. B-1B Lancer
90. B-2 Spirit
91. B-21 Raider
92. B-52H Stratofortress
93. Boeing MQ-25A Stingray Carrier UAV (Tanker / EW / SEAD)
94. Boeing MQ-28A & MQ-28N Ghost Bat
95. Boeing P-8 Poseidon
96. Bréguet Br.1050 Alizé — *canonical order puts it below The Royal Navy and RADF, above Aquilon*
97. Buildings and Targets for Missions
98. BUK-M3
99. CH-53E Standalone v0.1.0
100. ChengDu J-10C Vigorous Dragon
101. Chinese UAV Collection — Fictional
102. Civil Aircraft Mod (Airbus Family)
103. Civil Airliners - VIP & State Transports
104. Civil Airliners Mega Pack
105. Civilian AS350 Ecureuil/AStar MOD
106. Controls & Settings
107. Cruise Ships & Liners
108. David's Sling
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
130. Ground Upgrade: IFV — *below KC-135 so the game's [TOW_M2] holds*
131. Ground Upgrade: MBT
132. Humpback Whale
133. Hypersonic Waverider Suite: RGM-111E / UGM-111E Mjolnir & RIM-111E-A Thor
134. ICBM silos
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
147. Mare Nostrum '28
148. Marine Fauna Expansion
149. McDonnell Douglas KC-10A Extender - Strategic Tanker
150. MH-60R Seahawk — *keep subscribed: ADO Nimitz 2000s draws its deck Seahawks from this mod's usn_sh-60b model folder. The MH-60R squadron table is SEST Collection Fixes' now (United States Naval Aviation's, written for the model that loads, plus 816 Squadron RAN), so its position above US Naval Aviation no longer decides it; unit file stays with U.S. Navy 2027*
151. Mi-8 T/TV
152. Mi-8EW
153. MIG-29 Family — *watchlist: MiG-29/R-series overlap*
154. MiG-31 Foxhound
155. MiG-35 Fulcrum-F (米格-35 支点-F)
156. Mil Mi-24 Hind
157. Mil Mi-26 Halo
158. Mil Mi-6 Hook
159. MORE SU-24M VARIANTS
160. MQ-9B LoyalEye - Swedish Air Force (swe_loyaleye)
161. MV-75 Cheyenne II — *beside the MV-22B; no collision with anything, position free*
162. NATO E-3A Sentry
163. NATO Ground Enhancement Series 2: Artillery
164. Pakistani Pack — *canonical order puts it below Red Storm Arsenal, whose [KLC-7] the SEST-fielded KJ-600 uses*
165. Pickup truck extension
166. PLA & PLAN & PLAAF AEP — *Anchorchain expansion — below the loader, with the Euromod one*
167. PLA Shenyang J-11BS
168. PLA Sukhoi Su-27UBK
169. PLAAF Aircraft Pack — *canonical order puts it in the bottom block, below the Gripen and above Ultimate Missile Workshop and Red Storm Arsenal: 56 shared files all lost to the specialist PLAAF mods above it, so only its H-6 family, J-7s, J-10A and 39 rounds load; SEST Collection Fixes restores the English loading tips its language_en folder overwrites*
170. Prithvi TBM (大地弹道导弹)
171. R.A.T.S. Keel
172. R.A.T.S. Rigging
173. R.A.T.S. Sensor Views
174. RBS 15 KA - Swedish Coastal Missile Battery
175. RC-135V/W Rivet Joint — *above Red Storm Arsenal, whose RC-135W is a different file (usaf_rc_135) — no collision; its sensors.ini merges*
176. Real photos of airplanes and helicopters
177. Rebuilt J-16 / J-16D — *duplicate platform with Shenyang J-16A — different unit ids, both load*
178. Road Mobile ICBMs (Topol-M, DF-41)
179. Royal Navy Westland Lynx HAS.3 Kitbash [OLD] — *verified additive — position free*
180. RQ-180 White Bat Airframe
181. Russian Ground Enhancement Series 1: Artillery
182. S-300PMU2 — *above S-400, S-500 and THE REDFOR MOD*
183. S-350 Vityaz — *below S-500; loses its 2 shared files to Euromod*
184. S-500 — *below S-400 SAM (the Flap Lid SEST places)*
185. SA-21/S-400 SAM — *watchlist: land air-defense overlap*
186. SAAB AEW&C PACK
187. Saab JAS 39 Gripen - JAS 39A and JAS 39C
188. SCUD-B
189. Sea Lynx
190. Sea Venom - Aquilon — *canonical order puts it below The Royal Navy and RADF (shared rack ids)*
191. SEJJIL (Iran Ballistic Missiles)
192. Sensor View
193. Sensor View (second item)
194. Sensor View - Colour-blind palette
195. Sensor View - Euromod support
196. Sensor View - ExtendedGuidance support
197. Shahed-136 Kamikaze Drone (Geran-2)
198. Shenyang J-16A (歼-16A 潜龙)
199. Shenyang J-50 (沈阳航空工业 歼-50)
200. Small and Medium-Sized UAV Series [WIP] (中小型无人机系列)
201. Soviet AEW&C + Transport Aircraft (A-50 / Il-76)
202. Soviet Naval Aviation - Beriev Be-12 Chayka (Mail)
203. SOVIET/RUSSIAN MODERN RADARS
204. Steelfin
205. Su-25 Frogfoot
206. SU-57 Felon (重刑犯)
207. Sukhoi Flanker Family (苏霍伊侧卫家族)
208. Swedish Army Air Defence (Tridon Mk2)
209. Swedish Army Air Defence - Giraffe 4A
210. Swedish Army Radar UndE 23 (Giraffe AMB)
211. Terminal High Altitude Area Defense (T.H.A.A.D) System (AN/TPY-2 Radar System included)
212. The Second Northern War
213. TU-160 Blackjack
214. Tu-214R Family (图-214R家族)
215. Tu-95K-22 Bear G MOD — *watchlist: see Tu-95 row*
216. Tu-95MS (X-101) — *watchlist: order vs the other Tu-95 mods decides shared files*
217. Type 12 SSM-ER Anti-Ship Missile System
218. U-2 "Dragon Lady"
219. V-22 Osprey / SV-22 2024 ASW prototype
220. VH-3D Marine One MOD
221. XIAN JH-7A (歼轰-7A 飞豹)
222. Y-20 / KJ-3000
223. YF-23 Black Widow II

## Tier 6 — airbases last

224. Modern Chinese Airbase (Large)
225. Modern Russian Airbase (Large)
226. Modern US Airbase

## Tier 7 — bulk arsenals, below everything they duplicate

227. **THE REDFOR MOD** — consolidation pack below the specialists it copied (S-300PMU2, ISKANDER-M, Su-27, TU-16N, P-750, Russian Navy 21, Euromod): loses every shared file
228. **Ultimate Missile Workshop** — below everything it duplicates, on the player's call: its author's 'above all' would take 91 rounds and break the Gripen's AIM-120C-7
229. **Red Storm Arsenal** — near the bottom - 638 unique files kept, 13 duplicated ones all lose; only the Pakistani Pack, the two Commonwealth packs, the Cold War rocket carriers, Chile, the Luzon Line, the Siam Shield and RE-power sit below it

