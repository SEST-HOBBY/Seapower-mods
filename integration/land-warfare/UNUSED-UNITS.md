# Land units used nowhere, and why

Written 2 January 2027 from `tools/audit_unit_use.py`: 282 of the 487 land units that the
mods of the standard list show in 2028 are in no GCO base, battery list, battalion or mission. They stay in the
mission editor. The groups are sorted by rule and by hand; the years in "out of service" are
general knowledge, not looked up one by one.

## 56: Airfield or harbour: DCM only accepts the game's own airfield models, and GCO's bases already have one; missions place theirs

`airbase_raaf_amberley`, `airbase_raaf_butterworth`, `airbase_raaf_gingin`, `airbase_raaf_learmonth`, `airbase_raaf_pearce`, `airbase_raaf_richmond`, `airbase_raaf_townsville`, `airbase_raaf_woomera`, `airfield_us_large`, `airfield_wp`, `bra_airbase_anapolis`, `bra_airbase_canoas`, `china_large_airbase`, `china_large_airbase_6thgen`, `china_small_airbase`, `dronesquad705_1`, `iaf_small_base`, `nv_pt_boats_docks`, `nv_pt_boats_docks_small`, `plaaf_airlift_airbase`, `raaf_small_base`, `raaf_small_base_late`, `ran_pt_boats_docks`, `ran_pt_boats_docks_small`, `ran_small_base`, `ran_small_base_late`, `roc_ab_rcay`, `roc_ab_rcbs`, `roc_ab_rcdi`, `roc_ab_rcfg`, `roc_ab_rcfn`, `roc_ab_rcfs`, `roc_ab_rcgm`, `roc_ab_rchk`, `roc_ab_rcku`, `roc_ab_rckw`, `roc_ab_rclg`, `roc_ab_rclm`, `roc_ab_rcmq`, `roc_ab_rcnn`, `roc_ab_rcpo`, `roc_ab_rcqc`, `roc_ab_rcsp`, `roc_ab_rcsq`, `roc_ab_rcss`, `roc_ab_rcxy`, `roc_ab_rcyu`, `roc_airbase_large`, `roc_airbase_medium`, `roc_airbase_small`, `se_airbase_jas_39`, `tdk_airbase`, `usa_airbase`, `usa_airbase_6thgen`, `wp_airbase_57`, `wp_tu160air`

## 51: Radar, command post or supply vehicle of a site that is used complete

`china_hq15_radar`, `fr_samp-t_radar`, `jp_chusam_aesa_705`, `jp_chusam_aesafixed_705`, `pla_hq-16_fcr`, `pla_hq-64_search_radar`, `pla_hq-7b_radar`, `pla_ht-233_radar`, `pla_lcq-776_radar`, `pla_llq-120_radar`, `pla_llq-305_radar`, `pla_llq-780_radar`, `pla_slc-14_radar`, `pla_ylc-18_radar`, `pla_ylc-xx_radar`, `roc_radar_leshan`, `roc_radar_mpq112x`, `roc_radar_tk3_pesa`, `roc_sam_mim23_fcr`, `roc_sam_mim23_radar`, `roc_supply_tk3`, `skr_kmsam_aesa_705`, `skr_kmsam_aesafixed_705`, `skr_kmsam_command_705`, `swe_giraffe1x_mtv`, `swe_giraffe4a`, `swe_giraffe8a`, `swe_mpq65`, `swe_ps90`, `swe_rbs90_lvstribv2081`, `swe_unde23`, `usa_an_mpq-53_radar`, `usa_mim_104_radar_53`, `usa_mim_104_radar_65`, `usa_mim_104_radar_65a`, `usa_slamraam_radar`, `usa_slm_tads_hmmwv`, `wp_1l269_kra`, `wp_3k60`, `wp_91n6_bigbird`, `wp_96l6`, `wp_96l6e`, `wp_bigbird_maz`, `wp_bigbird_mzkt`, `wp_m3-radar`, `wp_mzkt_96l6`, `wp_mzkt_gravestone`, `wp_newa_fcr`, `wp_provotnik`, `wp_r-330zh`, `wp_tin_shield`

## 40: Launcher that needs a separate radar: the complete site is used instead

`china_hq15_launcher`, `fr_samp-t_ng_tel`, `fr_samp-t_tel`, `jp_chusam_launcher_705`, `jp_chusam_launcherfixed_705`, `pla_hq-16a_tel`, `pla_hq-16b_tel`, `pla_hq-19_tel`, `pla_hq-22a_tel`, `pla_hq-64_tel`, `pla_hq-9_tel`, `pla_hq-9b_tel`, `pla_hq-9c_tel`, `roc_sam_mim23_launcher`, `roc_sam_tk3`, `ru_vityaz-mr_tel`, `ru_vityaz-sr_tel`, `skr_kmsam_launcherfixed_705`, `swe_lvs103a`, `usa_mim_104a_tel`, `usa_mim_104b_tel`, `usa_mim_104c_tel`, `usa_mim_104d_gem_tel`, `usa_mim_104e_gem_c_tel`, `usa_mim_104e_gem_t_tel`, `usa_mim_104f_cri_tel`, `usa_mim_104f_mse_tel`, `usa_pac-1_launcher`, `usa_pac-2_1990_launcher`, `usa_pac-2_2000_launcher`, `usa_slamraam_launcher`, `usa_slm_tel_hmmwv`, `wp_5p85te2`, `wp_5p85te2_s400`, `wp_baz_tel`, `wp_bukslave`, `wp_newa`, `wp_sa-21_48n6e3_tel`, `wp_sa-21_9m96e2_tel`, `wp_sa-21_9m96e_tel`

## 32: Older, smaller or second version of a system that is used

`china_yj12_launcher`, `fr_apc_vab_milan`, `fr_apc_vab_top+milan`, `fr_apc_vab_ultima+milan`, `fr_apc_vab_ultima+minimi`, `fr_samp-t`, `jp_12ssmhtfixed`, `jp_88ssm74`, `jp_88ssm74fixed`, `pla_hq-11_tel`, `pla_hq-17_tel`, `pla_hq-7b_tel`, `pla_sam_site_hq-16a`, `pla_sam_site_hq-9`, `pla_sam_site_hq_15`, `swe_lvs103_battery`, `swe_lvs103b`, `swe_rbs70_bolide`, `swe_rbs70_mk1`, `swe_rbs70_mk2`, `swe_rbs70_ng_bolide`, `usa_harpoon_launcher_rgm84c`, `usa_harpoon_launcher_rgm84d`, `usa_sam_site_pac-1_small`, `wp_9k38_launcher`, `wp_sa-17_launcher`, `wp_sa-27_launcher`, `wp_sam_site_s-300ps`, `wp_sam_site_sa-17_small`, `wp_sam_site_sa-27_small`, `wp_sam_site_sa-5_modernized`, `wp_sam_site_sa_21`

## 22: Out of service by 2028 in the armies of GCO

`adf_bofors`, `brd_spaa_flarakpz_1`, `pla_td_ptz-89`, `rn_mbt_mk5-1`, `roc_aaa_m42`, `roc_mbt_m41`, `roc_mbt_m41d`, `roc_spaag_m163`, `skr_km900_705`, `swe_lvakan48`, `swe_lvakan48d`, `swe_pbv302`, `swe_rb17_eldenhet`, `usa_m125a1_705`, `usa_mbt_m41`, `usa_spaa_adats`, `usa_spaa_m247`, `wp_apc_btr50pk`, `wp_apc_ot62_poland`, `wp_mbt_t-55amd-1`, `wp_spaa_mt-lb_2m-3`, `wp_spaa_mt-lb_s-60`

## 17: Another version of a vehicle that is used

`brd_spaa_gepard`, `ch_apc_m113`, `ei_aaa_sidam`, `fr_arv_amx10_shielding`, `fr_vbl_m2`, `fr_vbl_recon`, `fr_vlfs`, `it_spaa_otomatic`, `pla_ld-2000`, `swe_asrad_r_bolide`, `swe_elde23`, `swe_mshorad_mtv`, `swe_rbs90_eldenhet`, `swe_tridon57`, `wp_s-500_77n6_tel`, `wp_spaa_mt-lb_zu-23`, `wp_td_2s25`

## 16: Building, rig or target: nothing in GCO or a battalion can use it

`all_sosus`, `ammo_bunker`, `bunker_2`, `civ_spar_rig_2helos`, `genericnuclear`, `govu`, `nv_headquarters`, `oil_refinery`, `omega_trench`, `skr_kmsam_commandfixed_705`, `sov_field_command_post`, `tbunkertrench`, `ugc`, `us_missile`, `usa_lrf_boc`, `wp_sattelite_center`

## 14: Strategic, nuclear or Cold War launcher, or a second version of one that is used; not for a base's defence

`pla_df-41_tel`, `ru_rs28_sarmat_silo`, `usa_dark_eagle_battery`, `usa_dark_eagle_tel`, `usa_tempest_launcher`, `usa_tempest_site`, `usa_tomahawk_launcher`, `usa_typhon_tel`, `usaf_icbm_silo`, `wp_icbm_silo`, `wp_iskander_m_nuke`, `wp_rk-55tel`, `wp_rs26`, `wp_ss-27_tel`

## 13: Long-range strike missile or rocket: not a base's own defence, and too far a reach for a battle a few miles across

`pla_cj-100_tel`, `pla_cj-10_tel`, `pla_df-10a_tel`, `pla_df-15_tel`, `pla_df-21d_tel`, `roc_asc_hf2e`, `usa_agm-188a_container_launcher`, `usa_agm-189a_container_launcher`, `usa_mlrs_m270a2`, `wp_geran1_site`, `wp_iskander`, `wp_iskander_m_clu`, `wp_uragan-1m`

## 12: Militia pickup: no army of GCO's 44 nations fields it; for a mission about irregular forces

`civ_car_pickup_1983_aa-8`, `civ_car_pickup_1983_assault_rn`, `civ_car_pickup_1983_assault_us`, `civ_car_pickup_1983_assault_wp`, `civ_car_pickup_1983_bmp-1`, `civ_car_pickup_1983_bmp-2`, `civ_car_pickup_1983_fim-92`, `civ_car_pickup_1983_m2`, `civ_car_pickup_1983_m224`, `civ_car_pickup_1983_medic`, `civ_car_pickup_1983_sa-7`, `civ_car_pickup_1983_tow`

## 8: Truck, jeep or infantry group without a weapon that counts in a battle

`jp_hmv_705`, `jp_hmvcv_705`, `jp_hmvrec_705`, `roc_car_hemtt`, `roc_car_hmmwv`, `roc_car_hmmwv_m2`, `roc_car_m923`, `wp_infantry_squad_rpg7`

## 1: Ukrainian: Ukraine is not a nation of GCO

`wp_neptune_site`
