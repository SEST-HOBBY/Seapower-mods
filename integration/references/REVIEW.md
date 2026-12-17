# Unit figures against published sources

81 units that MNO places, 502 figures: 304 agree within tolerance, 98 differ by more than it. Built by build_unit_references.py from extracts.json (Wikipedia revisions linked per row, which cite the navies' and makers' figures). Tolerances: dimensions 5%, speed 8%, ceiling and weights 10%, displacement 15%, range 25%; empty mass plus full fuel must not pass the maximum take-off weight.

A difference is a question for the unit's owner, not an error by itself: the game's keys do not always mean what the published figure means (see the note column), and a mod author may have chosen a value on purpose. Units in units.tsv were matched to their article by hand (curated); the others by search (auto, see units-auto.tsv): read the article column before the figure. Nothing here changes a game file.

## Curated matches: 53 figures on 30 units

| Unit | Placed | Figure | Game | Published | Diff | Set by | Article |
|---|---|---|---|---|---|---|---|
| usn_p8 | 155 | empty_kg | 46606 | 62730 kg | -26% | SEST allied-fixes | [Boeing P-8 Poseidon](https://en.wikipedia.org/w/index.php?title=Boeing_P-8_Poseidon&oldid=1390762897) |
| usn_p8 | 155 | empty_plus_fuel_kg | 111606 | 85820 kg | +30% | SEST allied-fixes | [Boeing P-8 Poseidon](https://en.wikipedia.org/w/index.php?title=Boeing_P-8_Poseidon&oldid=1390762897) |
| ran_ffh_anzac | 142 | length_m | 134 | 118 m | +14% | SEST ran-fleet | [Anzac-class frigate](https://en.wikipedia.org/w/index.php?title=Anzac-class_frigate&oldid=1391587689) |
| plan_type_054a_p5 | 125 | max_speed_kn | 30 | 27 kn | +11% | SEST replenishment | [Type 054A frigate](https://en.wikipedia.org/w/index.php?title=Type_054A_frigate&oldid=1371367801) |
| raaf_f-35a | 109 | ceiling_ft | 66000 | 50000 ft | +32% | SEST raaf-f-35a-jatm | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| raaf_f-35a | 109 | max_speed_kn | 1035 | 700 kn | +48% | SEST raaf-f-35a-jatm | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| ran_mh-60r | 109 | ceiling_ft | 19000 | 12000 ft | +58% | SEST allied-fixes | [Sikorsky SH-60 Seahawk](https://en.wikipedia.org/w/index.php?title=Sikorsky_SH-60_Seahawk&oldid=1389438732) |
| plan_type_056a | 64 | beam_m | 12.4 | 11.14 m | +11% | SEST replenishment | [Type 056 corvette](https://en.wikipedia.org/w/index.php?title=Type_056_corvette&oldid=1390678603) |
| plan_type_056a | 64 | displacement_t | 2400 | 1500 t | +60% | SEST replenishment | [Type 056 corvette](https://en.wikipedia.org/w/index.php?title=Type_056_corvette&oldid=1390678603) |
| plan_type_056a | 64 | length_m | 112 | 90 m | +24% | SEST replenishment | [Type 056 corvette](https://en.wikipedia.org/w/index.php?title=Type_056_corvette&oldid=1390678603) |
| plan_type_056a | 64 | max_speed_kn | 28 | 25 kn | +12% | SEST replenishment | [Type 056 corvette](https://en.wikipedia.org/w/index.php?title=Type_056_corvette&oldid=1390678603) |
| e7a_wedgetail | 55 | empty_plus_fuel_kg | 111606 | 77600 kg | +44% | mod 3499239964 | [Boeing E-7 Wedgetail](https://en.wikipedia.org/w/index.php?title=Boeing_E-7_Wedgetail&oldid=1385874968) |
| usn_ea-18g | 50 | ceiling_ft | 60000 | 50000 ft | +20% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| usn_ea-18g | 50 | empty_kg | 12701 | 15011 kg | -15% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| usn_ea-18g | 50 | thrust_ab_kn | 79.38 | 97.9 kN | -19% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| usn_ea-18g | 50 | thrust_kn | 52.8 | 62.3 kN | -15% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| raaf_mq-4c_triton | 45 | thrust_kn | 39.7 | 28.9 kN | +37% | SEST adf-persistent-isr | [Northrop Grumman MQ-4C Triton](https://en.wikipedia.org/w/index.php?title=Northrop_Grumman_MQ-4C_Triton&oldid=1390472895) |
| usn_rq7705 | 44 | ceiling_ft | 13100 | 15000 ft | -13% | mod 3601891050 | [AAI RQ-7 Shadow](https://en.wikipedia.org/w/index.php?title=AAI_RQ-7_Shadow&oldid=1390468720) |
| usn_rq7705 | 44 | empty_kg | 50 | 77 kg | -35% | mod 3601891050 | [AAI RQ-7 Shadow](https://en.wikipedia.org/w/index.php?title=AAI_RQ-7_Shadow&oldid=1390468720) |
| usn_rq7705 | 44 | power_kw | 19 | 28 kW | -32% | mod 3601891050 | [AAI RQ-7 Shadow](https://en.wikipedia.org/w/index.php?title=AAI_RQ-7_Shadow&oldid=1390468720) |
| usn_rq7705 | 44 | range_km | 185 | 110 km | +68% | mod 3601891050 | [AAI RQ-7 Shadow](https://en.wikipedia.org/w/index.php?title=AAI_RQ-7_Shadow&oldid=1390468720) |
| usn_rq7705 | 44 | span_m | 4.151 | 3.87 m | +7% | mod 3601891050 | [AAI RQ-7 Shadow](https://en.wikipedia.org/w/index.php?title=AAI_RQ-7_Shadow&oldid=1390468720) |
| plan_z-9c | 40 | ceiling_ft | 20000 | 14764 ft | +35% | mod 3775128499 | [Harbin Z-9](https://en.wikipedia.org/w/index.php?title=Harbin_Z-9&oldid=1378142839) |
| ran_opv_arafura | 39 | beam_m | 14.2 | 13 m | +9% | SEST ran-fleet | [Arafura-class patrol vessel](https://en.wikipedia.org/w/index.php?title=Arafura-class_patrol_vessel&oldid=1389676012) |
| ran_opv_arafura | 39 | displacement_t | 2700 | 1807 t | +49% | SEST ran-fleet | [Arafura-class patrol vessel](https://en.wikipedia.org/w/index.php?title=Arafura-class_patrol_vessel&oldid=1389676012) |
| ran_opv_arafura | 39 | length_m | 93.9 | 80 m | +17% | SEST ran-fleet | [Arafura-class patrol vessel](https://en.wikipedia.org/w/index.php?title=Arafura-class_patrol_vessel&oldid=1389676012) |
| rok_f-50_ph | 39 | range_km | 926 | 1851 km | -50% | mod 3752415457 | [KAI T-50 Golden Eagle](https://en.wikipedia.org/w/index.php?title=KAI_T-50_Golden_Eagle&oldid=1391432197) |
| plan_ss_type_039c | 37 | max_speed_kn | 22 | 20 kn | +10% | mod 3594891803 | [Type 039A/B/C submarine](https://en.wikipedia.org/w/index.php?title=Type_039A%2FB%2FC_submarine&oldid=1390832832) |
| usn_fa-18f_blk3 | 36 | thrust_kn | 52 | 62.3 kN | -17% | SEST growler-ngj-malice | [Boeing F/A-18E/F Super Hornet](https://en.wikipedia.org/w/index.php?title=Boeing_F%2FA-18E%2FF_Super_Hornet&oldid=1391775188) |
| plan_ss_kilo | 35 | displacement_t | 3040 | 3950 t | -23% | mod 3417801942 | [Kilo-class submarine](https://en.wikipedia.org/w/index.php?title=Kilo-class_submarine&oldid=1387892924) |
| plan_ss_kilo | 35 | max_speed_kn | 17 | 20 kn | -15% | mod 3417801942 | [Kilo-class submarine](https://en.wikipedia.org/w/index.php?title=Kilo-class_submarine&oldid=1387892924) |
| usaf_kc-46a_boom | 35 | empty_kg | 93000 | 82377 kg | +13% | mod 3744475027 | [Boeing KC-46 Pegasus](https://en.wikipedia.org/w/index.php?title=Boeing_KC-46_Pegasus&oldid=1390387035) |
| usaf_kc-46a_boom | 35 | empty_plus_fuel_kg | 189300 | 188240 kg | +1% | mod 3744475027 | [Boeing KC-46 Pegasus](https://en.wikipedia.org/w/index.php?title=Boeing_KC-46_Pegasus&oldid=1390387035) |
| plaaf_j16 | 34 | ceiling_ft | 65000 | 56759 ft | +15% | mod 3769142422 | [Shenyang J-16](https://en.wikipedia.org/w/index.php?title=Shenyang_J-16&oldid=1389302649) |
| pn_ffg-150 | 32 | max_speed_kn | 30 | 25 kn | +20% | SEST replenishment | [Jose Rizal-class frigate](https://en.wikipedia.org/w/index.php?title=Jose_Rizal-class_frigate&oldid=1374882103) |
| wp_ssn_akula | 31 | beam_m | 13.6 | 15.4 m | -12% | mod 3468260539 | [Akula-class submarine](https://en.wikipedia.org/w/index.php?title=Akula-class_submarine&oldid=1387658683) |
| wp_mi-24p | 30 | ceiling_ft | 21000 | 18865 ft | +11% | mod 3513571010 | [Mil Mi-24](https://en.wikipedia.org/w/index.php?title=Mil_Mi-24&oldid=1391432404) |
| jp_f-2a_late | 28 | ceiling_ft | 66000 | 59055 ft | +12% | mod 3755769170 | [Mitsubishi F-2](https://en.wikipedia.org/w/index.php?title=Mitsubishi_F-2&oldid=1386540889) |
| plan_ka-31 | 25 | max_speed_kn | 157 | 135 kn | +16% | mod 3775128499 | [Kamov Ka-31](https://en.wikipedia.org/w/index.php?title=Kamov_Ka-31&oldid=1347968195) |
| wp_il-78 | 25 | empty_plus_fuel_kg | 213500 | 210000 kg | +2% | mod 3717610332 | [Ilyushin Il-78](https://en.wikipedia.org/w/index.php?title=Ilyushin_Il-78&oldid=1390672779) |
| usaf_f-15ex_seii | 21 | empty_kg | 18140 | 16103 kg | +13% | SEST modern-aircraft | [Boeing F-15EX Eagle II](https://en.wikipedia.org/w/index.php?title=Boeing_F-15EX_Eagle_II&oldid=1391238903) |
| usaf_f-15ex_seii | 21 | fuel_kg | 10600 | 6146 kg | +72% | SEST modern-aircraft | [Boeing F-15EX Eagle II](https://en.wikipedia.org/w/index.php?title=Boeing_F-15EX_Eagle_II&oldid=1391238903) |
| plan_y-9fq | 20 | ceiling_ft | 30000 | 34121 ft | -12% | mod 3775128499 | [Shaanxi Y-9](https://en.wikipedia.org/w/index.php?title=Shaanxi_Y-9&oldid=1386441331) |
| plan_y-9fq | 20 | fuel_kg | 17000 | 23000 kg | -26% | mod 3775128499 | [Shaanxi Y-9](https://en.wikipedia.org/w/index.php?title=Shaanxi_Y-9&oldid=1386441331) |
| plan_y-9fq | 20 | power_kw |  | 3803 kW |  | mod 3775128499 | [Shaanxi Y-9](https://en.wikipedia.org/w/index.php?title=Shaanxi_Y-9&oldid=1386441331) |
| plan_y-9fq | 20 | range_km | 4167 | 2200 km | +89% | mod 3775128499 | [Shaanxi Y-9](https://en.wikipedia.org/w/index.php?title=Shaanxi_Y-9&oldid=1386441331) |
| pns_type_054a_p | 20 | max_speed_kn | 30 | 27 kn | +11% | mod 3812140001 | [Tughril-class frigate](https://en.wikipedia.org/w/index.php?title=Tughril-class_frigate&oldid=1375857340) |
| plan_type_052d_p3 | 18 | max_speed_kn | 33 | 30 kn | +10% | SEST replenishment | [Type 052D destroyer](https://en.wikipedia.org/w/index.php?title=Type_052D_destroyer&oldid=1373995821) |
| ran_aor_supply | 17 | beam_m | 14.8 | 23 m | -36% | SEST ran-fleet | [Supply-class replenishment oiler](https://en.wikipedia.org/w/index.php?title=Supply-class_replenishment_oiler&oldid=1380148760) |
| ran_aor_supply | 17 | displacement_t | 8190 | 19500 t | -58% | SEST ran-fleet | [Supply-class replenishment oiler](https://en.wikipedia.org/w/index.php?title=Supply-class_replenishment_oiler&oldid=1380148760) |
| ran_aor_supply | 17 | length_m | 117.5 | 173.9 m | -32% | SEST ran-fleet | [Supply-class replenishment oiler](https://en.wikipedia.org/w/index.php?title=Supply-class_replenishment_oiler&oldid=1380148760) |
| ran_aor_supply | 17 | max_speed_kn | 12 | 20 kn | -40% | SEST ran-fleet | [Supply-class replenishment oiler](https://en.wikipedia.org/w/index.php?title=Supply-class_replenishment_oiler&oldid=1380148760) |
| plan_type_055_2026 | 12 | max_speed_kn | 35 | 30 kn | +17% | SEST replenishment | [Type 055 destroyer](https://en.wikipedia.org/w/index.php?title=Type_055_destroyer&oldid=1389984142) |

## Matched by search: 45 figures on 21 units

| Unit | Placed | Figure | Game | Published | Diff | Set by | Article |
|---|---|---|---|---|---|---|---|
| plan_j-15d | 40 | ceiling_ft | 65000 | 59055 ft | +10% | mod 3486502935 | [Shenyang J-15](https://en.wikipedia.org/w/index.php?title=Shenyang_J-15&oldid=1390150889) |
| plan_j-15d | 40 | thrust_ab_kn | 145 | 122.6 kN | +18% | mod 3486502935 | [Shenyang J-15](https://en.wikipedia.org/w/index.php?title=Shenyang_J-15&oldid=1390150889) |
| usn_f-35c | 30 | ceiling_ft | 65000 | 50000 ft | +30% | SEST f-35c-jatm | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| usn_f-35c | 30 | empty_kg | 15686 | 13290 kg | +18% | SEST f-35c-jatm | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| usn_f-35c | 30 | max_speed_kn | 640 | 700 kn | -9% | SEST f-35c-jatm | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| usn_f-35c | 30 | span_m | 13.1 | 10.67 m | +23% | SEST f-35c-jatm | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| rnzaf_p8 | 20 | empty_kg | 46606 | 62730 kg | -26% | mod 3820759806 | [Boeing P-8 Poseidon](https://en.wikipedia.org/w/index.php?title=Boeing_P-8_Poseidon&oldid=1390762897) |
| rnzaf_p8 | 20 | empty_plus_fuel_kg | 111606 | 85820 kg | +30% | mod 3820759806 | [Boeing P-8 Poseidon](https://en.wikipedia.org/w/index.php?title=Boeing_P-8_Poseidon&oldid=1390762897) |
| wp_ss_improved_kilo | 18 | displacement_t | 3040 | 3950 t | -23% | mod 3413868677 | [Kilo-class submarine](https://en.wikipedia.org/w/index.php?title=Kilo-class_submarine&oldid=1387892924) |
| wp_ss_improved_kilo | 18 | max_speed_kn | 17 | 20 kn | -15% | mod 3413868677 | [Kilo-class submarine](https://en.wikipedia.org/w/index.php?title=Kilo-class_submarine&oldid=1387892924) |
| plan_type_052d_p4 | 14 | max_speed_kn | 33 | 30 kn | +10% | SEST replenishment | [Type 052D destroyer](https://en.wikipedia.org/w/index.php?title=Type_052D_destroyer&oldid=1373995821) |
| usn_ea-18g_2020 | 14 | ceiling_ft | 60000 | 50000 ft | +20% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| usn_ea-18g_2020 | 14 | empty_kg | 12701 | 15011 kg | -15% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| usn_ea-18g_2020 | 14 | thrust_ab_kn | 79.38 | 97.9 kN | -19% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| usn_ea-18g_2020 | 14 | thrust_kn | 52.8 | 62.3 kN | -15% | SEST growler-ngj-malice | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| wp_ss_kilo | 11 | displacement_t | 3040 | 3950 t | -23% | base game | [Kilo-class submarine](https://en.wikipedia.org/w/index.php?title=Kilo-class_submarine&oldid=1387892924) |
| wp_ss_kilo | 11 | max_speed_kn | 18 | 20 kn | -10% | base game | [Kilo-class submarine](https://en.wikipedia.org/w/index.php?title=Kilo-class_submarine&oldid=1387892924) |
| plan_type_054a_p3 | 9 | max_speed_kn | 30 | 27 kn | +11% | SEST replenishment | [Type 054A frigate](https://en.wikipedia.org/w/index.php?title=Type_054A_frigate&oldid=1371367801) |
| dk_mh-60r | 8 | ceiling_ft | 19000 | 12000 ft | +58% | SEST allied-fixes | [Sikorsky SH-60 Seahawk](https://en.wikipedia.org/w/index.php?title=Sikorsky_SH-60_Seahawk&oldid=1389438732) |
| dk_mh-60r | 8 | max_speed_kn | 180 | 146 kn | +23% | SEST allied-fixes | [Sikorsky SH-60 Seahawk](https://en.wikipedia.org/w/index.php?title=Sikorsky_SH-60_Seahawk&oldid=1389438732) |
| plan_type_052d_p1 | 8 | max_speed_kn | 33 | 30 kn | +10% | SEST replenishment | [Type 052D destroyer](https://en.wikipedia.org/w/index.php?title=Type_052D_destroyer&oldid=1373995821) |
| plan_type_052d_p2_1 | 8 | max_speed_kn | 33 | 30 kn | +10% | SEST replenishment | [Type 052D destroyer](https://en.wikipedia.org/w/index.php?title=Type_052D_destroyer&oldid=1373995821) |
| plan_type_054a_p4 | 8 | max_speed_kn | 30 | 27 kn | +11% | SEST replenishment | [Type 054A frigate](https://en.wikipedia.org/w/index.php?title=Type_054A_frigate&oldid=1371367801) |
| plan_type_055_2020 | 8 | max_speed_kn | 35 | 30 kn | +17% | SEST replenishment | [Type 055 destroyer](https://en.wikipedia.org/w/index.php?title=Type_055_destroyer&oldid=1389984142) |
| usn_hh-60h | 8 | ceiling_ft | 20000 | 12000 ft | +67% | mod 3737267013 | [Sikorsky SH-60 Seahawk](https://en.wikipedia.org/w/index.php?title=Sikorsky_SH-60_Seahawk&oldid=1389438732) |
| jasdf_f-35b | 7 | ceiling_ft | 65000 | 50000 ft | +30% | mod 3695809489 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| jasdf_f-35b | 7 | empty_kg | 14650 | 13290 kg | +10% | mod 3695809489 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| jasdf_f-35b | 7 | fuel_kg | 6125 | 8278 kg | -26% | mod 3695809489 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| jasdf_f-35b | 7 | max_speed_kn | 640 | 700 kn | -9% | mod 3695809489 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| jasdf_f-35b | 7 | range_km | 1667 | 2778 km | -40% | mod 3695809489 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| plaaf_j-16d | 7 | ceiling_ft | 65616 | 56759 ft | +16% | mod 3812111085 | [Shenyang J-16](https://en.wikipedia.org/w/index.php?title=Shenyang_J-16&oldid=1389302649) |
| plaf_j16d | 7 | ceiling_ft | 65000 | 56759 ft | +15% | mod 3506979898 | [Shenyang J-16](https://en.wikipedia.org/w/index.php?title=Shenyang_J-16&oldid=1389302649) |
| plaf_j16d | 7 | empty_kg | 13000 | 18700 kg | -30% | mod 3506979898 | [Shenyang J-16](https://en.wikipedia.org/w/index.php?title=Shenyang_J-16&oldid=1389302649) |
| plaf_j16d | 7 | thrust_ab_kn | 185 | 135 kN | +37% | mod 3506979898 | [Shenyang J-16](https://en.wikipedia.org/w/index.php?title=Shenyang_J-16&oldid=1389302649) |
| raaf_ea-18g_2026 | 7 | ceiling_ft | 60000 | 50000 ft | +20% | mod 3820759806 | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| raaf_ea-18g_2026 | 7 | empty_kg | 12701 | 15011 kg | -15% | mod 3820759806 | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| raaf_ea-18g_2026 | 7 | thrust_ab_kn | 79.38 | 97.9 kN | -19% | mod 3820759806 | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| raaf_ea-18g_2026 | 7 | thrust_kn | 52.8 | 62.3 kN | -15% | mod 3820759806 | [Boeing EA-18G Growler](https://en.wikipedia.org/w/index.php?title=Boeing_EA-18G_Growler&oldid=1383225529) |
| raaf_fa-18f | 7 | thrust_kn | 52 | 62.3 kN | -17% | SEST allied-fixes | [Boeing F/A-18E/F Super Hornet](https://en.wikipedia.org/w/index.php?title=Boeing_F%2FA-18E%2FF_Super_Hornet&oldid=1391775188) |
| raaf_p8 | 7 | empty_kg | 46606 | 62730 kg | -26% | mod 3820759806 | [Boeing P-8 Poseidon](https://en.wikipedia.org/w/index.php?title=Boeing_P-8_Poseidon&oldid=1390762897) |
| raaf_p8 | 7 | empty_plus_fuel_kg | 111606 | 85820 kg | +30% | mod 3820759806 | [Boeing P-8 Poseidon](https://en.wikipedia.org/w/index.php?title=Boeing_P-8_Poseidon&oldid=1390762897) |
| rok_f35a | 7 | ceiling_ft | 66000 | 50000 ft | +32% | mod 3789208859 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| rok_f35a | 7 | empty_kg | 15686 | 13290 kg | +18% | mod 3789208859 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| rok_f35a | 7 | max_speed_kn | 601 | 700 kn | -14% | mod 3789208859 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |
| rok_f35a | 7 | span_m | 13.1 | 10.67 m | +23% | mod 3789208859 | [Lockheed Martin F-35 Lightning II](https://en.wikipedia.org/w/index.php?title=Lockheed_Martin_F-35_Lightning_II&oldid=1392031423) |

## Doubtful matches: 1 units

Two or more size figures more than 40% away from the article: most likely the search found another ship or aircraft. Their rows are flagged `check mapping` in UNIT-REFERENCES.csv; match them by hand in units.tsv before reading their figures.

* wp_ssbn_typhoon: Akula-class submarine
