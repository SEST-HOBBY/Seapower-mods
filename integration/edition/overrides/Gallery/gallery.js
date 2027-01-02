(function(){
'use strict';
const D = window.CATALOGUE;
const S = window.MNO_SPECS || null;
const $ = s => document.querySelector(s);
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));

if (!D) {
  $('#content').innerHTML = '<div class="empty">catalogue.js was not found in this folder. Open gallery.html inside your MNO Gallery folder next to catalogue.js and encyclopedia.js.</div>';
  return;
}

// ============================================================================
// CORE INDEXES + LIVE .INI UNIT RECONCILIATION (Fixes F-15EX / F-15E etc.)
// ============================================================================
const byId = Object.fromEntries(D.assets.map(a => [a.asset_id, a]));
const titleStatus = s => String(s || '').replaceAll('_', ' ');
const modToken = m => m.id;
const entryMods = e => e.providers || [e.winning_source];
const mappedByAsset = Object.fromEntries(D.assets.map(a => [a.asset_id, []]));
for (const entry of [...(D.entries || []), ...(D.systems || [])]) {
  mappedByAsset[entry.asset_id]?.push(entry);
}

const ENC = ((window.ENCYCLOPEDIA && window.ENCYCLOPEDIA.units) || []).filter(u => byId[u.asset_id]);
const encByUnit = Object.fromEntries(ENC.map(u => [u.unit_id.toLowerCase(), u]));
const encByAsset = {};
for (const u of ENC) (encByAsset[u.asset_id] = encByAsset[u.asset_id] || []).push(u);
const encOf = e => encByUnit[String(e.unit_id).toLowerCase()];

const unitToAsset = {};
for (const u of ENC) unitToAsset[u.unit_id.toLowerCase()] = u.asset_id;
for (const e of (D.entries || [])) {
  const uid = String(e.unit_id || '').toLowerCase();
  if (uid && e.asset_id && !unitToAsset[uid]) unitToAsset[uid] = e.asset_id;
}

// Reconcile live specs.js units (e.g. usaf_f-15ex, usaf_f-15e, B-52J, etc.) that
// are in the game/campaigns even if they were missed in the Oct 5 encyclopedia.js snapshot.
const normKey = s => String(s || '').toLowerCase().replace(/[^a-z0-9]/g, '');
const liveUnitsByAsset = {};

function folderMatchesCategory(folder, category) {
  if (!folder) return true;
  if (category === 'Weapons & ammunition') return folder === 'ammunition';
  if (category === 'Aircraft & helicopters') return folder === 'aircraft';
  if (category === 'Ships') return folder === 'vessels';
  if (category === 'Submarines') return folder === 'submarines' || folder === 'vessels';
  if (category === 'Land units' || category === 'Bases & installations') return folder === 'land_units';
  return true;
}

if (S && S.units) {
  // Build lookup of normalized asset keys -> asset
  const assetMatchers = D.assets.map(a => {
    const cleanId = normKey(a.asset_id.replace(/_(raaf|usn|usaf|raf|paf|rok|spain|italy|france|germany|author)$/i, ''));
    return {asset: a, fullNorm: normKey(a.asset_id), baseNorm: cleanId};
  });

  // 1. Seed from existing encyclopedia + catalogue mappings
  for (const [uid, aid] of Object.entries(unitToAsset)) {
    const rec = S.units[uid];
    if (rec) {
      (liveUnitsByAsset[aid] = liveUnitsByAsset[aid] || {})[uid] = rec;
    }
  }

  // 2. Match unlinked live .ini units (like usaf_f-15ex -> f15ex, usaf_f-15e -> f15e)
  for (const [uid, rec] of Object.entries(S.units)) {
    if (unitToAsset[uid]) continue;
    // Strip common faction prefix before matching
    const stripped = uid.replace(/^(usaf|usn|usmc|usa|raaf|ran|adf|rnzaf|rnzn|plaaf|plan|pla|plaf|wp|rfn|ru|sov|rn|raf|uk|fr|fra|ger|brd|de|ita|mm|am|ae|spa|rnn|nl|knm|hdms|swe|jmsdf|jasdf|jgsdf|jp|js|ko|rok|paf|pns|ins|phl|pn|tha|idn|bra|ch|ir|iaf|ukr|pol|tuaf|nato|eu|civ|\x73est)[_-]/, '');
    const uNorm = normKey(stripped);
    if (uNorm.length < 3) continue;

    let bestMatch = null;
    let bestLen = 0;
    for (const m of assetMatchers) {
      if (!folderMatchesCategory(rec.folder, m.asset.category)) continue;
      if (m.baseNorm.length < 3) continue;
      if (uNorm === m.fullNorm || uNorm === m.baseNorm || uNorm.startsWith(m.baseNorm)) {
        // Avoid matching f15 against f150 or f1 against f15
        const nextChar = uNorm.slice(m.baseNorm.length, m.baseNorm.length + 1);
        if (nextChar && /\d/.test(nextChar) && /\d$/.test(m.baseNorm)) continue;
        if (m.baseNorm.length > bestLen) {
          bestLen = m.baseNorm.length;
          bestMatch = m.asset.asset_id;
        }
      }
    }
    if (bestMatch) {
      unitToAsset[uid] = bestMatch;
      (liveUnitsByAsset[bestMatch] = liveUnitsByAsset[bestMatch] || {})[uid] = rec;
    }
  }
}

function getAllUnitsForAsset(assetId) {
  const byUid = new Map();
  for (const u of (encByAsset[assetId] || [])) {
    const uid = u.unit_id.toLowerCase();
    const srec = S && S.units ? S.units[uid] : null;
    byUid.set(uid, {
      unit_id: u.unit_id,
      label: u.label || srec?.name || u.unit_id,
      badge: matchText(u),
      sourceTag: 'Encyclopedia',
      isLive: Boolean(srec),
      inCampaign: Boolean(srec?.in_campaign),
      mod: u.mod,
      unitType: srec?.unit_type || '',
      role: srec?.role || '',
      tfPoints: srec?.tf_points ?? null,
      gcoPoints: srec?.gco_points ?? null
    });
  }
  for (const [uid, srec] of Object.entries(liveUnitsByAsset[assetId] || {})) {
    if (!byUid.has(uid)) {
      byUid.set(uid, {
        unit_id: uid,
        label: srec.name || uid,
        badge: srec.in_campaign ? 'Live MNO · Campaign' : 'Live MNO .ini',
        sourceTag: 'Live .ini',
        isLive: true,
        inCampaign: Boolean(srec.in_campaign),
        mod: srec.provider === 'MNO' ? 'Modern Naval Operations' : (srec.provider || 'MNO'),
        unitType: srec.unit_type || '',
        role: srec.role || '',
        tfPoints: srec?.tf_points ?? null,
        gcoPoints: srec?.gco_points ?? null
      });
    }
  }
  for (const e of (mappedByAsset[assetId] || [])) {
    const uid = String(e.unit_id || '').toLowerCase();
    if (!uid || byUid.has(uid)) continue;
    const srec = S && S.units ? S.units[uid] : null;
    byUid.set(uid, {
      unit_id: e.unit_id,
      label: e.label || srec?.name || e.unit_id,
      badge: e.is_winning_copy ? 'Loaded in game' : titleStatus(e.mapping_status),
      sourceTag: 'Indexed',
      isLive: Boolean(srec || e.is_winning_copy),
      inCampaign: Boolean(srec?.in_campaign),
      mod: e.mod_title || '—',
      unitType: srec?.unit_type || '',
      role: srec?.role || '',
      tfPoints: srec?.tf_points ?? null,
      gcoPoints: srec?.gco_points ?? null
    });
  }
  return [...byUid.values()].sort((a, b) => (b.inCampaign ? 1 : 0) - (a.inCampaign ? 1 : 0) || (b.isLive ? 1 : 0) - (a.isLive ? 1 : 0) || a.label.localeCompare(b.label));
}

// ============================================================================
// GRANULAR IN-GAME SUBCATEGORY / ROLE CLASSIFIER
// (Fighters, Strike Fighters, Bombers, Drones / Unmanned, EW, AEW&C, MPA, etc.)
// ============================================================================
function inferSubcategory(asset, liveSpec, units) {
  const cat = asset.category;
  // Match primarily on asset_id + label + engine role/unit_type (avoid reference_note false positives like "buddy tanker")
  const core = [
    asset.asset_id,
    asset.label,
    liveSpec?.role,
    liveSpec?.unit_type
  ].join(' ').toLowerCase();

  if (cat === 'Aircraft & helicopters') {
    if (/\b(uav|ucav|drone|reaper|triton|orlan\d*|forpost|camcopter|s-?100|vsr-?700|yfq-?\d+|fq-?44|fury|rq-?\d+[a-z]?|mq-?\d+[a-z]?|bayraktar|shahed|wing loong|ch-?4\b|ch-?5\b|gj-?11|balloon|unmanned)\b/.test(core)) {
      return 'Drones / Unmanned';
    }
    if (/\b(helicopter|heli|seahawk|apache|viper|cobra|venom|stallion|sea knight|osprey|valor|wildcat|merlin|lynx|nh-?90|tiger|cougar|super puma|panther|gazelle|super frelon|alouette|sea king|marine one|ab-?212|seasprite|hind|halo|helix|wessex|caracal|surion|ecureuil|caïman|caiman|z-?9|z-?18|z-?20|z-?21|ka-?27|ka-?28|ka-?31|mi-?8|mi-?24[a-z]?|mi-?26|mh-?60[a-z]?|sh-?60[a-z]?|uh-?60[a-z]?|hh-?60[a-z]?|ah-?64[a-z]?|ah-?1[a-z]?|uh-?1[a-z]?|ch-?46|ch-?53[a-z]?|mv-?22[a-z]?|v-?22[a-z]?|v-?280|sh-?3[a-z]?|sh-?2[a-z]?|vh-?3[a-z]?|hh-?3|uh-?15|s-?70[a-z0-9-]*|as-?350|as-?332|as-?532|as-?565|sa-?342|sa-?321|h-?225|ec-?725)\b/.test(core)) {
      return 'Helicopters & Tiltrotors';
    }
    if (/\b(growler|prowler|ea-?18[a-z]?|ea-?6[a-z]?|ea-?23|j-?16d|j-?15d|tornado ecr|ec-?2|rc-?2|awacs|aew|wedgetail|hawkeye|sentry|globaleye|mainstay|kj-?500|kj-?600|kj-?2000|kj-?3000|e-?2[cd]?|e-?3[a-z]?|e-?7a?|a-?50u?|rivet joint|rc-?135|ep-?3[a-z]?|es-?3[a-z]?|u-?2\b|tu-?214r|rf-?8|recon|elint|sigint|y-?9|y-?8)\b/.test(core)) {
      return 'AEW&C, ISR & EW';
    }
    if (/\b(poseidon|orion|atlantique|atlantic|atl2|nimrod|viking|tracker|gannet|alize|alizé|p-?8a?|p-?3[a-z]*|s-?3[a-z]?|s-?2\b|il-?38|maritime patrol|mpa)\b/.test(core)) {
      return 'Maritime Patrol (MPA)';
    }
    if (/\b(tanker|stratotanker|extender|pegasus|mrtt|husky|kc-?\d+[a-z]?|cc-?330|yy-?20|il-?78|atlas|a400m|y-?20|il-?76|c-?130|airbus a3\d\d|a320|a330|a380|cessna|c340|winjeel|t-?28|transport|airliner)\b/.test(core)) {
      return 'Tankers & Transports';
    }
    if (/\b(b-?1b?|b-?2\b|b-?21|b-?52[ghj]?|tu-?160|tu-?95[a-z]*|tu-?22[a-z0-9]*|tu-?16|h-?6[knj]?|fb-?23|canberra|bomber|ac-?130[a-z]?|gunship|a-?10[ac]?|su-?25|buccaneer|etendard|étendard|jh-?7a?|su-?24|tornado ids|a-?4[gk]?|af-?1|f-?117|nighthawk|harrier|av-?8[a-z+]*)\b/.test(core)) {
      return 'Bombers & Attack';
    }
    if (/\b(f-?35[abc]?|f-?15ex|f-?15e|f\/?a-?18[a-z]?|ef-?18[a-z]?|f-?16[a-z]?|f-?2a|rafale|typhoon|ef-?2000|gripen|jas-?\s*39|j-?16\b|j-?10[a-z]*|jf-?17|kf-?21|fa-?50[a-z]*|t-?50[a-z]*|su-?30|su-?34|mig-?29k|mig-?29m2?|mig-?35|mirage 2000d|mirage f1|f-?4e|strike fighter|multirole)\b/.test(core)) {
      return 'Strike Fighters / Multirole';
    }
    return 'Fighters & Interceptors';
  }

  if (cat === 'Ships') {
    if (/\b(usv|unmanned surface|saronic|corsair asv|drone boat)\b/.test(core)) return 'Unmanned Surface (USV)';
    if (/\b(carrier|cvn|cvl|cv-|lhd|lha|lph|lpd|lsd|lsh|amphibious|edar|landing|ford|nimitz|enterprise|kitty hawk|forrestal|america|charles de gaulle|fujian|liaoning|kuznetsov|canberra|juan carlos|mistral|dokdo|wasp|tarawa|hyuga|hyūga|izumo|kaga|garibaldi|ocean|centaur|clemenceau|principe|dedalo|chakri|invincible|tobruk|tarlac|galicia|ivan rogov|alligator|ropucha)\b/.test(core)) return 'Carriers & Amphibious';
    if (/\b(cruiser|battleship|cgn|cg-|bb-|kirov|slava|ticonderoga|iowa|california|virginia|sverdlov|kara|kresta|kynda|moskva)\b/.test(core)) return 'Cruisers & Capital Ships';
    if (/\b(destroyer|ddg|ddh|dd-|burke|zumwalt|spruance|hobart|perth|daring|type 45|type 055|type 052|type 051|horizon|doria|atago|maya|kongo|kongō|asahi|akizuki|sejong|jeongjo|gwanggaeto|chungmugong|zeven|kolkata|visakhapatnam|sovremenny|udaloy|kashin|kanin|skory|audace|durand)\b/.test(core)) return 'Destroyers (DDG / DD)';
    if (/\b(frigate|corvette|ffg|ffh|ffm|ff-|fsg|fdi|fremm|mogami|anzac|adelaide|perry|type 23|type 22|type 054|type 053|type 056|brandenburg|sachsen|baden|f123|f124|f125|k130|braunschweig|huitfeldt|karel doorman|aquitaine|lafayette|bergamini|ppa|lupo|maestrale|alpino|bazan|gorshkov|grigorovich|steregushchiy|gremyashchiy|nanuchka|krivak|petya|grisha|visby|skjold|incheon|daegu|ulsan|pohang|jose rizal|del pilar|miguel malvar|tamandare|naresuan|chao phraya|alvand|freedom|lcs)\b/.test(core)) return 'Frigates & Corvettes';
    if (/\b(replenishment|oiler|tanker|supply|cargo|ammunition ship|tender|tug|aoe|aor|t-ao|t-ake|t-akr|kaiser|lewis|sacramento|kilauea|algol|mashu|tide|pashin|boris chilikin|type 901|type 903|don-class)\b/.test(core)) return 'Auxiliaries & Logistics';
    if (/\b(bulk|container|freighter|trawler|fishing|roro|civilian|merchant|narco|go-fast)\b/.test(core)) return 'Merchant & Civilian';
    return 'Patrol & Missile Boats';
  }

  if (cat === 'Submarines') {
    if (/\b(uuv|unmanned underwater|orca|drone sub)\b/.test(core)) return 'Unmanned Underwater (UUV)';
    if (/\b(ssbn|ballistic|ohio|vanguard|typhoon|delta|borei|jin|type 094|benjamin franklin|james madison|george washington|triomphant)\b/.test(core)) return 'Ballistic Missile (SSBN)';
    if (/\b(ssgn|yasen|oscar|echo|vpm)\b/.test(core)) return 'Guided Missile (SSGN)';
    if (/\b(ssn|virginia|seawolf|los angeles|akula|sierra|alfa|rubis|han|type 091|type 093|unryu)\b/.test(core)) return 'Nuclear Attack (SSN)';
    return 'Conventional / AIP (SSK)';
  }

  if (cat === 'Weapons & ammunition') {
    // Check SAMs before AAMs so ESSM / Sea Sparrow don't match "sparrow"
    if (/\b(essm|sea\s*sparrow|seasparrow|sm-?2|sm-?3|sm-?6|rim-?\d+|ram\b|terrier|aster|seawolf|sea\s*wolf|aspide|mistral|stinger|starstreak|hawk|camm|patriot|s-?300|s-?400|hq-|9m|48n6|40n6|sam\b)/.test(core)) return 'Surface-to-Air (SAM)';
    if (/\b(harm|aargm|shrike|standard_arm|kh-?31p|yj-?91|anti-radiation|sead)\b/.test(core)) return 'Anti-Radiation (SEAD / ARM)';
    if (/\b(aim-|amraam|sidewinder|sparrow|phoenix|meteor|iris|mica|super530|python|derby|aam-|pl-?10|pl-?12|pl-?15|pl-?17|r-?27|r-?73|r-?77|r-?60|jatm)\b/.test(core)) return 'Air-to-Air Missiles (AAM)';
    if (/\b(harpoon|lrasm|nsm|jsm|exocet|otomat|marte|rbs15|sea skua|sea venom|penguin|brahmos|slam|storm shadow|scalp|taurus|agm-?86|arrw|asmp|kh-?22|kh-?31|asm-?2|yj-|cj-?10|tomahawk|kalibr|onyx|zircon|prsm)\b/.test(core)) return 'Anti-Ship & Cruise Missiles';
    if (/\b(torpedo|mk46|mk48|mk50|mk54|mk44|mk14|mu90|sting ray|stingray|a244|yu-|65-76)\b/.test(core)) return 'Torpedoes & ASW';
    if (/\b(jdam|paveway|jsow|stormbreaker|gbu-|mop|spice|mk82|mk83|mk84|walleye|agm-?130|maverick|hellfire|brimstone|martlet|tow|jagm|bomb|rocket)\b/.test(core)) return 'Guided Bombs & Tactical';
    return 'Decoys, Pods & Countermeasures';
  }

  if (cat === 'Land units') {
    if (/\b(sam|patriot|s-?300|s-?350|s-?400|s-?500|buk|tor|hq-|samp|thaad|adats|gepard|tunguska|shilka|bofors|spaa|david|crotale|newa)\b/.test(core)) return 'SAM & Air Defense';
    if (/\b(bal|bastion|neptune|type-?12|iskander|scud|topol|df-|cj-?10|phl-03|m270|caesar|pzh|k9|2s19|2s43|d-20|howitzer|artillery|coastal)\b/.test(core)) return 'Coastal Missiles & Artillery';
    return 'Armor, Vehicles & Ground';
  }

  if (cat === 'Sensors & equipment') return 'Radars, Sonars & EW';
  if (cat === 'Bases & installations') return 'Airbases, Ports & Nodes';
  return cat;
}

const exactCount = ENC.filter(u => u.match === 'exact').length;
const usedPhotos = Object.keys(encByAsset).length;
const indexDate = new Date(D.summary.compiled + 'T00:00:00').toLocaleDateString('en-GB', {day:'numeric', month:'long', year:'numeric'});
const indexMods = D.summary.installed_mods;
const matchText = u => u.match === 'exact' ? 'Exact-type photo' : 'Class photo';

// Precompute subcategory + unified unit list for every photo asset
const assetMeta = {};
for (const a of D.assets) {
  const units = getAllUnitsForAsset(a.asset_id);
  const spec = getSpecsForAsset(a.asset_id);
  const subcat = inferSubcategory(a, spec, units);
  assetMeta[a.asset_id] = {units, spec, subcat};
}

// ============================================================================
// CURATED AUTHORITATIVE REFERENCE LINKS
// ============================================================================
const CURATED_REFS = {
  harpoon: [{label:'CSIS Missile Threat · Harpoon', url:'https://missilethreat.csis.org/missile/harpoon/'},{label:'Designation-Systems · AGM-84', url:'https://www.designation-systems.net/dusrm/m-84.html'}],
  lrasm: [{label:'CSIS Missile Threat · LRASM', url:'https://missilethreat.csis.org/missile/lrasm/'},{label:'NAVAIR · AGM-158C', url:'https://www.navair.navy.mil/product/Long-Range-Anti-Ship-Missile-LRASM'}],
  nsm: [{label:'CSIS Missile Threat · NSM', url:'https://missilethreat.csis.org/missile/nsm/'},{label:'Kongsberg · NSM', url:'https://www.kongsberg.com/kda/what-we-do/defence-and-security/strike-missiles/nsm-naval-strike-missile/'}],
  harm: [{label:'NAVAIR · AARGM / HARM', url:'https://www.navair.navy.mil/product/AGM-88E-AARGM'},{label:'Designation-Systems · AGM-88', url:'https://www.designation-systems.net/dusrm/m-88.html'}],
  amraam: [{label:'USAF Fact Sheet · AIM-120', url:'https://www.af.mil/About-Us/Fact-Sheets/Display/Article/104576/aim-120-amraam/'},{label:'Designation-Systems · AIM-120', url:'https://www.designation-systems.net/dusrm/m-120.html'}],
  sidewinder: [{label:'NAVAIR · AIM-9X Sidewinder', url:'https://www.navair.navy.mil/product/AIM-9X-Sidewinder'},{label:'Designation-Systems · AIM-9', url:'https://www.designation-systems.net/dusrm/m-9.html'}],
  sm6: [{label:'CSIS Missile Threat · SM-6', url:'https://missilethreat.csis.org/defsys/sm-6/'},{label:'Designation-Systems · RIM-174', url:'https://www.designation-systems.net/dusrm/m-174.html'}],
  sm2: [{label:'Designation-Systems · RIM-66/67', url:'https://www.designation-systems.net/dusrm/m-66.html'}],
  essm: [{label:'Designation-Systems · RIM-162', url:'https://www.designation-systems.net/dusrm/m-162.html'}],
  ram: [{label:'Designation-Systems · RIM-116', url:'https://www.designation-systems.net/dusrm/m-116.html'}],
  jsow: [{label:'NAVAIR · AGM-154 JSOW', url:'https://www.navair.navy.mil/product/Joint-Standoff-Weapon-JSOW'},{label:'Designation-Systems · AGM-154', url:'https://www.designation-systems.net/dusrm/m-154.html'}],
  stormshadow: [{label:'CSIS Missile Threat · Storm Shadow', url:'https://missilethreat.csis.org/missile/apache-ap/'},{label:'MBDA · Storm Shadow / SCALP', url:'https://www.mbda-systems.com/product/storm-shadow-scalp/'}],
  meteor: [{label:'MBDA · Meteor BVRAAM', url:'https://www.mbda-systems.com/product/meteor/'}],
  exocet: [{label:'CSIS Missile Threat · Exocet', url:'https://missilethreat.csis.org/missile/exocet/'},{label:'MBDA · Exocet Family', url:'https://www.mbda-systems.com/product/exocet-mm40-block3/'}],
  aster: [{label:'MBDA · Aster 15 & 30', url:'https://www.mbda-systems.com/product/aster-15-30/'}],
  brahmos: [{label:'CSIS Missile Threat · BrahMos', url:'https://missilethreat.csis.org/missile/brahmos/'}],
  kh31: [{label:'CSIS Missile Threat · Kh-31', url:'https://missilethreat.csis.org/missile/kh-31/'}],
  kh22: [{label:'CSIS Missile Threat · Kh-22', url:'https://missilethreat.csis.org/missile/kh-22/'}],
  patriot: [{label:'CSIS Missile Threat · Patriot', url:'https://missilethreat.csis.org/defsys/patriot/'}],
  s400: [{label:'CSIS Missile Threat · S-400', url:'https://missilethreat.csis.org/defsys/s-400-triumf/'}],
  s300: [{label:'CSIS Missile Threat · S-300', url:'https://missilethreat.csis.org/defsys/s-300/'}],
  thaad: [{label:'CSIS Missile Threat · THAAD', url:'https://missilethreat.csis.org/defsys/thaad/'}],
  iskander: [{label:'CSIS Missile Threat · SS-26 Iskander', url:'https://missilethreat.csis.org/missile/ss-26-2/'}],
  f15ex: [{label:'USAF Fact Sheet · F-15EX Eagle II', url:'https://www.af.mil/About-Us/Fact-Sheets/Display/Article/2762705/f-15ex-eagle-ii/'}],
  f15e: [{label:'USAF Fact Sheet · F-15E Strike Eagle', url:'https://www.af.mil/About-Us/Fact-Sheets/Display/Article/104499/f-15e-strike-eagle/'}],
  f35a_raaf: [{label:'RAAF · F-35A Lightning II', url:'https://www.airforce.gov.au/aircraft/f-35a-lightning-ii'}],
  e7_raaf: [{label:'RAAF · E-7A Wedgetail', url:'https://www.airforce.gov.au/aircraft/e-7a-wedgetail'}],
  a330_mrtt: [{label:'RAAF · KC-30A MRTT', url:'https://www.airforce.gov.au/aircraft/kc-30a-multi-role-tanker-transport'}],
  hobart: [{label:'Royal Australian Navy · Hobart Class', url:'https://www.navy.gov.au/fleet/ships-boats-craft/ddg'}],
  collins: [{label:'Royal Australian Navy · Collins Class', url:'https://www.navy.gov.au/fleet/ships-boats-craft/ssg'}],
  arleigh_burke: [{label:'US Navy Fact File · DDG-51 Class', url:'https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169871/destroyers-ddg/'}],
  virginia_ssn: [{label:'US Navy Fact File · Virginia SSN', url:'https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169558/attack-submarines-ssn/'}],
  ford: [{label:'US Navy Fact File · Aircraft Carriers', url:'https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169795/aircraft-carriers-cvn/'}],
  type45: [{label:'Royal Navy · Type 45 Destroyer', url:'https://www.royalnavy.mod.uk/equipment/ships/daring-class'}]
};

function getAuthoritativeLinks(asset) {
  const links = [];
  const curated = CURATED_REFS[asset.asset_id] || [];
  for (const c of curated) links.push({...c, primary: true});

  const cleanQuery = asset.label.replace(/—.*$/, '').replace(/\b(family|reference|class|demonstrator|prototype)\b/gi, '').trim();
  const q = encodeURIComponent(cleanQuery);

  if (asset.category === 'Weapons & ammunition') {
    if (!curated.some(c => c.url.includes('missilethreat.csis.org'))) {
      links.push({label:'CSIS Missile Threat Search', url:`https://missilethreat.csis.org/?s=${q}`});
    }
    links.push({label:'Wikipedia Technical Entry', url:`https://en.wikipedia.org/w/index.php?search=${q}`});
  } else if (asset.category === 'Ships' || asset.category === 'Submarines') {
    links.push({label:'USNI / Seaforces Search', url:`https://www.google.com/search?q=site%3Aseaforces.org+OR+site%3Anaval-technology.com+${q}`});
    links.push({label:'Wikipedia Class Entry', url:`https://en.wikipedia.org/w/index.php?search=${q}`});
  } else if (asset.category === 'Aircraft & helicopters') {
    links.push({label:'Wikipedia Airframe Entry', url:`https://en.wikipedia.org/w/index.php?search=${q}`});
    links.push({label:'GlobalSecurity / FAS Lookup', url:`https://www.google.com/search?q=site%3Aglobalsecurity.org+OR+site%3Afas.org+${q}`});
  } else {
    links.push({label:'Wikipedia Technical Entry', url:`https://en.wikipedia.org/w/index.php?search=${q}`});
  }
  if (asset.source_page) links.push({label:'Wikimedia Source & Licence', url:asset.source_page});
  return links.slice(0, 4);
}

// ============================================================================
// BUILT-IN MNO 1.2 ENGINEERING AUDIT DATASET
// ============================================================================
const BUILTIN_WEAPONS = [
  {id:'usn_agm_88g', asset:'harm', name:'AGM-88G AARGM-ER', role:'SEAD / ARM', faction:'USN / RAAF', range_real:145, range_raw:296, speed_mach:3.2, speed_kn:2115, speed_raw_kn:3775, warhead_kg:68, power_real:22, seeker:'MMW + Passive ARM / HOJ', tactics:'High-Mach SEAD/DEAD; locks onto radiating SAM radars and switches to active MMW if the emitter shuts down.', note:'300 km pasted into nmi field (296 nmi); 3,775 kn = Mach 6.58 outlier corrected to Mach 3.0–3.5.'},
  {id:'usn_aim-260a', asset:'amraam', name:'AIM-260A JATM', role:'BVR AAM', faction:'USAF / USN', range_real:125, range_raw:315, speed_mach:4.5, speed_kn:2975, speed_raw_kn:3000, warhead_kg:23, power_real:12, seeker:'Active AESA + Datalink', tactics:'Long-range counter-AEW&C / BVR interceptor; sized for F-22 and F-35 internal bays.', note:'Bounded by F-22/F-35 internal weapons bay volume (~200–260 km realistic envelope).'},
  {id:'usn_rim-174c', asset:'sm6', name:'RIM-174C SM-6 / AIM-174B', role:'Naval SAM / VLRAAM', faction:'USN / RAN', range_real:190, range_raw:741, speed_mach:3.5, speed_kn:2315, speed_raw_kn:2300, warhead_kg:64, power_real:21, seeker:'Active Dual-Mode ERAM', tactics:'Over-the-horizon fleet air defense & secondary high-speed anti-surface capability; pairs with AEW&C/CEC tracks.', note:'741 km (400 nmi) pasted directly into nmi field; Block IA realistic surface-launched envelope 180–200 nmi.'},
  {id:'usn_agm_188', asset:'lrasm', name:'AGM-158C LRASM', role:'Anti-Ship / Cruise', faction:'USN / RAAF', range_real:250, range_raw:250, speed_mach:0.85, speed_kn:560, speed_raw_kn:560, warhead_kg:454, power_real:59, seeker:'Passive RF + IIR Autonomous', tactics:'Stealthy sea-skimmer; passive ESM tracks emitting warships and terminal IIR ignores chaff.', note:'Low-observable subsonic sea-skimmer with autonomous passive RF emitter correlation and terminal pop-up.'},
  {id:'ru_kh-31pd', asset:'kh31', name:'Kh-31PD Krypton', role:'SEAD / ARM', faction:'VKS / PLAN', range_real:120, range_raw:157, speed_mach:3.1, speed_kn:2050, speed_raw_kn:2050, warhead_kg:110, power_real:28, seeker:'Broadband Passive ARM', tactics:'Ramjet-powered supersonic ARM; compresses defender reaction windows against active Aegis/SAM radars.', note:'Ramjet-powered supersonic ARM; Kh-31AD (65–86 nmi) had 160 km pasted as 157 nmi.'},
  {id:'ru_kh-31ad', asset:'kh31', name:'Kh-31AD Krypton', role:'Anti-Ship / Cruise', faction:'VKS / PLAN', range_real:75, range_raw:157, speed_mach:3.1, speed_kn:2050, speed_raw_kn:2050, warhead_kg:110, power_real:28, seeker:'Active Radar', tactics:'Supersonic sea-skimming anti-ship variant; short CIWS/RAM engagement window once past the radar horizon.', note:'160 km Kh-31AD range pasted into nmi field (1.852× km-as-nmi trap).'},
  {id:'eu_meteor', asset:'meteor', name:'MBDA Meteor BVRAAM', role:'BVR AAM', faction:'NATO / EU', range_real:108, range_raw:108, speed_mach:4.0, speed_kn:2640, speed_raw_kn:2640, warhead_kg:20, power_real:12, seeker:'Active Radar + 2-Way DL', tactics:'Throttleable ramjet sustains high endgame Mach, producing a large No-Escape Zone (NEZ) against maneuvering fighters.', note:'Throttleable solid-fuel ramjet sustains terminal energy for an expanded No-Escape Zone (NEZ).'},
  {id:'eu_stormshadow', asset:'stormshadow', name:'Storm Shadow / SCALP-EG', role:'Anti-Ship / Cruise', faction:'RAF / FAF', range_real:300, range_raw:300, speed_mach:0.85, speed_kn:560, speed_raw_kn:560, warhead_kg:450, power_real:58, seeker:'INS/GPS + TERPROM + IIR', tactics:'Deep-strike standoff cruise missile with BROACH tandem warhead for hardened bunkers, airbases, and ports.', note:'BROACH tandem penetrating warhead; low-altitude terrain-hugging cruise profile.'},
  {id:'plan_yj-8a', asset:'harpoon', name:'YJ-8A (C-801)', role:'Anti-Ship / Cruise', faction:'PLAN', range_real:22.7, range_raw:70, speed_mach:0.9, speed_kn:590, speed_raw_kn:590, warhead_kg:165, power_real:35, seeker:'Active Radar', tactics:'Subsonic coastal/surface sea-skimmer; best employed in coordinated salvos to saturate point defense.', note:'Real 42 km range inflated 3.09× to 70 nmi in upstream config.'},
  {id:'rfn_9m317m', asset:'sm2', name:'9M317M Shtil-1', role:'Naval SAM / VLRAAM', faction:'Russian Navy', range_real:22, range_raw:50, speed_mach:4.5, speed_kn:2970, speed_raw_kn:2970, warhead_kg:62, power_real:21, seeker:'Semi-Active / Active', tactics:'Medium-range VLS fleet air defense; limited by surface radar horizon against sea-skimming threats.', note:'50 km Shtil-1 range pasted as 50 nmi; realistic naval horizon envelope 17–27 nmi.'},
  {id:'usa_agm-179', asset:'hellfire', name:'AGM-179 JAGM-MR', role:'Guided Bombs / Tactical', faction:'USN / USMC', range_real:8.6, range_raw:16, speed_mach:1.3, speed_kn:860, speed_raw_kn:860, warhead_kg:9, power_real:8, seeker:'Tri-Mode SAL + MMW + NIR', tactics:'Helicopter/UAV precision anti-FAC and anti-armor munition; fire-and-forget MMW penetrates smoke/weather.', note:'16 km JAGM-MR range pasted as 16 nmi (4.3 nmi base / 8.6 nmi MR).'},
  {id:'usn_rim_116c', asset:'ram', name:'RIM-116C RAM Blk 2', role:'Naval SAM / VLRAAM', faction:'USN / NATO', range_real:6.8, range_raw:14, speed_mach:2.5, speed_kn:1650, speed_raw_kn:1650, warhead_kg:11.3, power_real:9, seeker:'Passive RF + Dual-Mode IR', tactics:'Inner-layer CIWS missile; passive RF homes on inbound ASM seekers with IR terminal handover.', note:'14 km Block 2 range pasted as 14 nmi; realistic 5.4–8.1 nmi.'},
  {id:'usn_agm-154', asset:'jsow', name:'AGM-154C JSOW', role:'Guided Bombs / Tactical', faction:'USN / RAAF', range_real:70, range_raw:70, speed_mach:0.75, speed_kn:495, speed_raw_kn:495, warhead_kg:225, power_real:41, seeker:'INS/GPS + IIR', tactics:'Unpowered glide weapon; release altitude dictates standoff range (~70 nmi at 40,000 ft vs ~12 nmi low-level).', note:'High-altitude standoff glide bomb (~70 nmi at 40,000 ft; ~12 nmi low-altitude release).'},
  {id:'no_nsm', asset:'nsm', name:'Naval Strike Missile (NSM)', role:'Anti-Ship / Cruise', faction:'NATO / USN / RAN', range_real:100, range_raw:100, speed_mach:0.93, speed_kn:615, speed_raw_kn:615, warhead_kg:125, power_real:30, seeker:'Autonomous IIR ATR', tactics:'Passive IIR seeker emits zero RF warning; low-RCS composite body executes high-G terminal weave.', note:'Composite low-RCS airframe performing high-G terminal evasive sea-skimming maneuvers.'}
];

const BUILTIN_CRAFT_AUDIT = [
  {unit_id:'plaaf_j-20a', asset:'j20', name:'Chengdu J-20A Mighty Dragon', field:'EmptyMass / MaxFuel', current:'19,000 / 7,000 kg', realistic:'19,000–19,400 / 11,000–11,500 kg', basis:'Breguet combat radius (~1,050 nmi) & 0.36–0.37 internal fuel fraction.'},
  {unit_id:'plan_j-35', asset:'j35', name:'Shenyang J-35 (PLAN Carrier)', field:'Ceiling / MaxFuel / AB', current:'65,616 ft / 8,000 kg / 117 kN', realistic:'50,000–52,500 ft / 7,200–7,500 kg / 87–105 kN', basis:'Carrier medium twin-engine stealth fighter scaling (~840 nmi radius).'},
  {unit_id:'plan_kj-600', asset:'kj600', name:'Xi\'an KJ-600 AEW&C', field:'EmptyMass / Ceiling', current:'18,234 kg / 34,700 ft', realistic:'18,200–19,000 kg / 34,700 ft', basis:'Held 25,401 kg proposal was 56,000 lb MTOW, not empty mass.'},
  {unit_id:'am_tornado_ids', asset:'tornado', name:'Panavia Tornado IDS / ECR', field:'MaxFuel', current:'4,800 kg', realistic:'4,660 kg (std) / 5,100 kg (fin)', basis:'5,842 L Jet A-1 internal capacity; rejects inflated 6,350 kg proposal.'},
  {unit_id:'paf_jf-17_blk_i', asset:'jf17', name:'CAC/PAC JF-17 Block I–III', field:'EmptyMass / MaxFuel', current:'6,411 / 2,449 kg', realistic:'6,411–6,586 / 2,270–2,449 kg', basis:'Rejects 7,965 kg empty-mass proposal.'},
  {unit_id:'usaf_e-3g', asset:'e3', name:'Boeing E-3A/D/G Sentry', field:'Ceiling', current:'Build dropout (29,000 ft)', realistic:'41,000–42,000 ft', basis:'707-320B service ceiling vs "Above 29,000 ft" floor misread.'},
  {unit_id:'wp_su-25', asset:'su25', name:'Sukhoi Su-25 / S-2 Tracker', field:'CruiseAlt / Ceiling', current:'30,000 ft / Dropped', realistic:'10,000–15,000 / 22,000–23,000 ft', basis:'Fixes build dropout caused by generic 30,000 ft template cruise altitude.'},
  {unit_id:'usn_p8', asset:'p8a', name:'Boeing P-8A Poseidon', field:'MaxSpeedAtSeaLevel', current:'High-alt KTAS pasted at SL', realistic:'~350–380 KIAS SL / M0.82', basis:'Prevents sea-level overspeed from 490 KTAS cruise speed pasted into SL field.'}
];

const AUDIT_BY_ASSET = {};
for (const w of BUILTIN_WEAPONS) {
  (AUDIT_BY_ASSET[w.asset] = AUDIT_BY_ASSET[w.asset] || []).push({
    title: w.name, field: 'MaxLaunchRange / Speed',
    current: `${w.range_raw} nmi${w.speed_raw_kn ? ' · ' + w.speed_raw_kn + ' kn' : ''}`,
    realistic: `${w.range_real} nmi · M${w.speed_mach}`,
    basis: w.note, weapon: w
  });
}
for (const c of BUILTIN_CRAFT_AUDIT) {
  (AUDIT_BY_ASSET[c.asset] = AUDIT_BY_ASSET[c.asset] || []).push({
    title: c.name, field: c.field, current: c.current, realistic: c.realistic, basis: c.basis
  });
}

const CHAPTER_META = {
  'Weapons & ammunition': {short:'Weapons & Ordnance', color:'#9e2a2b', code:'CH I'},
  'Aircraft & helicopters': {short:'Combat Aviation & Drones', color:'#1e4d6b', code:'CH II'},
  'Ships': {short:'Surface Fleet', color:'#163f35', code:'CH III'},
  'Submarines': {short:'Subsurface', color:'#263842', code:'CH IV'},
  'Land units': {short:'Land & Coastal A2/AD', color:'#4e5d2f', code:'CH V'},
  'Sensors & equipment': {short:'Sensors & EW', color:'#a45c17', code:'CH VI'},
  'Bases & installations': {short:'Bases & Nodes', color:'#4b5056', code:'CH VII'}
};

const FACTION_PREFIXES = {
  usn:'USN', usaf:'USAF', usmc:'USMC', usa:'US Army',
  raaf:'RAAF', ran:'RAN', adf:'ADF', aus:'Australia', rnzaf:'RNZAF', rnzn:'RNZN',
  plaaf:'PLAAF', plan:'PLAN', pla:'PLA', plaf:'PLAAF',
  wp:'Russia / WP', rfn:'Russian Navy', ru:'Russia', sov:'USSR',
  rn:'Royal Navy', raf:'RAF', uk:'UK', raac:'British Army',
  fr:'France', fra:'France', ger:'Germany', brd:'Germany', de:'Germany', bw:'Germany',
  ita:'Italy', mm:'Marina Militare', am:'Aeronautica Mil.', it:'Italy',
  ae:'Spain', spa:'Spain', sp:'Spain',
  rnn:'Netherlands', nl:'Netherlands', knm:'Norway', hdms:'Denmark', dk:'Denmark', swe:'Sweden', se:'Sweden', fi:'Finland',
  jmsdf:'JMSDF', jasdf:'JASDF', jgsdf:'JGSDF', jp:'Japan', js:'JMSDF',
  ko:'ROKN', rok:'ROK', kr:'ROK',
  paf:'PAF', pns:'Pakistan Navy', ins:'Indian Navy', in:'India', ind:'India',
  phl:'Philippines', pn:'Philippine Navy', ph:'Philippines', tha:'Thailand', thai:'Thailand', idn:'Indonesia',
  bra:'Brazil', br:'Brazil', ch:'Chile', ir:'Iran', iaf:'IAF', ukr:'Ukraine', pol:'Poland', tuaf:'Turkey', tur:'Turkey',
  civ:'Civilian', nato:'NATO', eu:'Europe', exp:'Export', '\x73est':'MNO Custom'
};

function inferFactions(units) {
  const found = new Set();
  for (const u of units) {
    const prefix = String(u.unit_id || '').toLowerCase().split(/[_-]/)[0];
    if (FACTION_PREFIXES[prefix]) found.add(FACTION_PREFIXES[prefix]);
  }
  return [...found].slice(0, 5);
}

function getSpecsForAsset(assetId) {
  if (!S || !S.units) return null;
  const candidates = new Set([
    ...(encByAsset[assetId] || []).map(u => u.unit_id.toLowerCase()),
    ...Object.keys(liveUnitsByAsset[assetId] || {}),
    ...(mappedByAsset[assetId] || []).map(e => String(e.unit_id || '').toLowerCase())
  ]);
  let best = null;
  for (const uid of candidates) {
    const rec = S.units[uid];
    if (!rec) continue;
    const score = (rec.sensors?.length || 0) + (rec.weapons?.length || 0) + (rec.carried_by?.length || 0) + (rec.max_range_nmi != null ? 3 : 0) + (rec.in_campaign ? 2 : 0) + (rec.tf_points != null ? 2 : 0) + (rec.gco_points != null ? 1 : 0);
    if (!best || score > best._score) best = {...rec, _uid: uid, _score: score};
  }
  return best;
}

function formatUsd(n) {
  if (n == null || isNaN(n)) return '—';
  if (n >= 1e9) return '$' + (n / 1e9).toFixed(2) + 'B';
  if (n >= 1e6) return '$' + (n / 1e6).toFixed(1) + 'M';
  if (n >= 1e3) return '$' + Math.round(n / 1e3) + 'k';
  return '$' + Math.round(n);
}

function formatDurationSec(sec) {
  if (!isFinite(sec) || sec <= 0) return '—';
  const m = Math.floor(sec / 60);
  const s = Math.round(sec % 60);
  return m > 0 ? `${m}m ${String(s).padStart(2, '0')}s` : `${s}s`;
}

// ============================================================================
// PRIMARY UTILITY DESCRIPTIONS BY IN-GAME ROLE
// ============================================================================
const ROLE_UTILITY = {
  'Fighters & Interceptors': 'Air superiority, fleet CAP, and high-speed BVR interception of hostile fighters, bombers, and AEW&C.',
  'Strike Fighters / Multirole': 'Swing-role fleet air defense, maritime anti-ship strike, and precision standoff ground attack.',
  'Bombers & Attack': 'Long-range standoff cruise-missile salvos, maritime saturation raids, and heavy strike against hardened bases.',
  'AEW&C, ISR & EW': 'Over-the-horizon airborne radar surveillance, sea-skimmer early warning, standoff radar jamming (OECM), and passive ELINT/SEAD targeting.',
  'Maritime Patrol (MPA)': 'Wide-area ocean search, sonobuoy barrier deployment, subsurface submarine hunting, and standoff anti-ship strike.',
  'Tankers & Transports': 'Air-to-air refueling to extend strike/CAP combat radius and strategic logistics airlift.',
  'Helicopters & Tiltrotors': 'Organic shipboard ASW (dipping sonar/sonobuoys), over-the-horizon surface scouting, and light anti-FAC strike.',
  'Drones / Unmanned': 'Persistent ISR, forward targeting relay, decoy/EW escort, or expendable attritable strike without risking aircrew.',
  'Carriers & Amphibious': 'Mobile airbase projecting embarked fixed-wing/rotary air wings, amphibious assault, and task-force command.',
  'Cruisers & Capital Ships': 'High-capacity area air-defense command flagship, ballistic/fleet missile defense, and heavy strike salvo platform.',
  'Destroyers (DDG / DD)': 'Multi-mission fleet escort providing layered AAW, ASW, and VLS anti-ship/land-attack firepower.',
  'Frigates & Corvettes': 'ASW/convoy escort, littoral patrol, and regional anti-surface/local air-defense screening.',
  'Patrol & Missile Boats': 'Fast littoral ambush, coastal choke-point denial, and asymmetric anti-ship missile raids.',
  'Auxiliaries & Logistics': 'Underway replenishment (UNREP/RAS) of fuel, VLS cells, and flight-deck munitions to sustain task forces at sea.',
  'Merchant & Civilian': 'Commercial shipping, strategic sea-lane convoys, and neutral/civilian traffic requiring positive visual ID.',
  'Unmanned Surface (USV)': 'Low-profile autonomous surface scouting, attritable swarm strike, and littoral harassment.',
  'Nuclear Attack (SSN)': 'High-speed covert ASW barrier, anti-surface ambush, and stealthy intelligence gathering.',
  'Guided Missile (SSGN)': 'Submerged heavy cruise-missile battery capable of surprise anti-ship and land-attack saturation salvos.',
  'Ballistic Missile (SSBN)': 'Strategic nuclear deterrent patrol operating deep within protected ocean bastions.',
  'Conventional / AIP (SSK)': 'Ultra-quiet shallow-water chokepoint ambush and littoral anti-ship/ASW denial.',
  'Unmanned Underwater (UUV)': 'Long-endurance autonomous seabed reconnaissance, mine countermeasures, and covert acoustic sensing.',
  'Air-to-Air Missiles (AAM)': 'Beyond-visual-range (BVR) or close-in dogfight interception of hostile aircraft and cruise missiles.',
  'Anti-Radiation (SEAD / ARM)': 'Homes on active enemy radar emissions to blind SAM sites and surface combatants.',
  'Anti-Ship & Cruise Missiles': 'Standoff maritime strike and deep land-attack against defended warships and coastal infrastructure.',
  'Surface-to-Air (SAM)': 'Layered shipboard or land-based interception of aircraft, sea-skimmers, and ballistic threats.',
  'Torpedoes & ASW': 'Acoustic/wake-homing subsurface kill weapon against submarines and surface hulls.',
  'Guided Bombs & Tactical': 'Precision standoff glide or short-range tactical strike against surface, coastal, and ground targets.',
  'Decoys, Pods & Countermeasures': 'Radar/IR decoys, targeting pods, and electronic countermeasures to degrade enemy kill chains.',
  'SAM & Air Defense': 'Fixed or mobile land-based air-defense umbrella denying airspace over bases and coastal approaches.',
  'Coastal Missiles & Artillery': 'Shore-based anti-ship missile batteries (A2/AD) and long-range fire support covering sea approaches.',
  'Armor, Vehicles & Ground': 'Ground combat vehicles, tactical units, and mobile support elements in coastal/amphibious operations.',
  'Radars, Sonars & EW': 'Dedicated surveillance, fire-control, and electronic warfare sensor nodes.',
  'Airbases, Ports & Nodes': 'Strategic theatre airfields, naval logistics bases, and key infrastructure objectives.'
};

// ============================================================================
// TACTICAL BRIEF & AUTHORITATIVE REFERENCES CARD
// ============================================================================
function renderTacticalBriefCard(asset, liveSpec, audits, subcat) {
  const links = getAuthoritativeLinks(asset);
  const wAudit = audits.length && audits[0].weapon ? audits[0].weapon : null;

  const facts = [];
  let noteText = '';

  if (asset.category === 'Weapons & ammunition') {
    const rng = liveSpec?.max_range_nmi ?? wAudit?.range_real ?? null;
    const spdKn = liveSpec?.max_speed_kn ?? wAudit?.speed_kn ?? (liveSpec?.mach_limit ? Math.round(liveSpec.mach_limit * 661.5) : null);
    facts.push(['Primary Utility', subcat || 'Ordnance']);
    if (rng && spdKn) {
      const tofSec = (rng / spdKn) * 3600;
      facts.push(['Max-Range Flight Time', formatDurationSec(tofSec)]);
      facts.push(['Transit Rate', `${(spdKn / 60).toFixed(1)} nmi / min`]);
    }
    if (liveSpec?.hoj) facts.push(['ECM Response', 'Home-on-Jam (HOJ)']);
    else if (liveSpec?.seeker || wAudit?.seeker) facts.push(['Terminal Seeker', liveSpec?.seeker || wAudit?.seeker]);
    noteText = wAudit?.tactics || ROLE_UTILITY[subcat] || 'Tactical flight-time figures are derived directly from live MNO .ini range and velocity values.';
  } else {
    facts.push(['Primary Utility', subcat || asset.category]);
    if (liveSpec?.ceiling_ft) {
      const losHorizon = Math.round(1.23 * Math.sqrt(liveSpec.ceiling_ft));
      facts.push(['Radar Horizon at Ceiling', `~${losHorizon} nmi (vs SL)`]);
    }
    if (liveSpec?.reloadable_at_sea) facts.push(['At-Sea Logistics', 'Launcher reloads without a magazine']);
    if (liveSpec?.unit_type) facts.push(['Engine Class', liveSpec.unit_type]);
    noteText = ROLE_UTILITY[subcat] || 'Operational role and real-world technical references for this Sea Power platform.';
  }

  return `
    <div class="brief-box">
      <div class="brief-head">
        <strong>Main Utility &amp; Authoritative Sources</strong>
        <span>${esc(liveSpec?._uid || asset.asset_id)}</span>
      </div>
      ${facts.length ? `<div class="brief-facts">${facts.slice(0, 4).map(([k, v]) => `<div class="brief-fact"><small>${esc(k)}</small><b>${esc(v)}</b></div>`).join('')}</div>` : ''}
      ${noteText ? `<p class="brief-note">${esc(noteText)}</p>` : ''}
      <div class="auth-links">
        ${links.map(l => `<a class="auth-link ${l.primary ? 'primary' : ''}" href="${esc(l.url)}" target="_blank" rel="noopener">${esc(l.label)} ↗</a>`).join('')}
      </div>
    </div>`;
}

// ============================================================================
// HEADER STATS & DROPDOWNS
// ============================================================================
if (S) {
  const badge = $('#specsStatus');
  badge.classList.add('live');
  badge.innerHTML = `<span class="dot"></span><span>Live .ini</span>`;
} else {
  $('#specsStatus').innerHTML = `<span class="dot"></span><span>Photo Edition</span>`;
}

const sCountTop = S ? Object.keys(S.sensors || {}).length : 0;
const uCountTop = S ? Object.keys(S.units || {}).length : D.entries.length;
const topStats = [
  [D.assets.length, 'Photos'],
  [exactCount, 'Exact'],
  [uCountTop, 'Units'],
  ...(sCountTop ? [[sCountTop, 'Sensors']] : [[ENC.length - exactCount, 'Class']])
];
$('#stats').innerHTML = topStats.map(([n, l]) => `<div class="stat"><strong>${n.toLocaleString()}</strong><span>${l}</span></div>`).join('');
if ($('#explain')) $('#explain').textContent = '';

const categories = [...new Set([...D.assets, ...D.entries, ...ENC].map(x => x.category))].sort();
$('#category').innerHTML += categories.map(x => `<option>${esc(x)}</option>`).join('');
const modTitles = new Map((D.mods || []).map(m => [modToken(m), m.title]));
for (const u of ENC) if (u.mod_id && !modTitles.has(u.mod_id)) modTitles.set(u.mod_id, u.mod);
$('#mod').innerHTML += [...modTitles].sort((a, b) => a[1].localeCompare(b[1])).map(([id, t]) => `<option value="${esc(id)}">${esc(t)}</option>`).join('');

function refreshSubcatDropdown(cat) {
  const curVal = $('#subcat').value;
  const pool = D.assets.filter(a => !cat || a.category === cat);
  const subCounts = {};
  for (const a of pool) {
    const sc = assetMeta[a.asset_id].subcat;
    subCounts[sc] = (subCounts[sc] || 0) + 1;
  }
  const subs = Object.keys(subCounts).sort();
  $('#subcat').innerHTML = '<option value="">All roles / types</option>' +
    subs.map(sc => `<option value="${esc(sc)}">${esc(sc)} (${subCounts[sc]})</option>`).join('');
  if (subs.includes(curVal)) $('#subcat').value = curVal;
  else $('#subcat').value = '';
}
refreshSubcatDropdown('');

// ============================================================================
// STATE & FILTERS
// ============================================================================
let view = 'book';
let page = 0;
let spreadIndex = 0;
let wsSubtab = 'sensors';
let wsTypeFilter = 'ALL';
let envFaction = 'ALL';
let envDomain = 'Anti-Ship / Cruise';
let envChartMode = 'bars'; // 'bars' | 'scatter'
let envSort = 'range';     // 'range' | 'mach'
let envQuery = '';
const size = 48;

const input = () => ({
  q: $('#search').value.toLowerCase().trim(),
  cat: $('#category').value,
  subcat: $('#subcat').value,
  mod: $('#mod').value,
  status: (view === 'mods' || view === 'systems' || view === 'envelopes' || view === 'weapons_sensors' || view === 'loadouts') ? '' : $('#status').value
});

function entryFilter(e, f) {
  const enc = encOf(e);
  const aid = enc?.asset_id || e.asset_id;
  if (f.status === 'quality' && !['P1', 'P2'].includes(byId[aid]?.quality_review?.priority)) return false;
  if (f.cat && e.category !== f.cat) return false;
  if (f.subcat && aid && assetMeta[aid]?.subcat !== f.subcat) return false;
  if (f.subcat && !aid) return false;
  if (f.mod && !entryMods(e).includes(f.mod)) return false;
  if (f.q && ![e.label, e.unit_id, e.mod_title, e.category, e.mapping_status, aid ? assetMeta[aid]?.subcat : ''].join(' ').toLowerCase().includes(f.q)) return false;
  if (f.status === 'encyclopedia' && !enc) return false;
  if ((f.status === 'exact' || f.status === 'class') && enc?.match !== f.status) return false;
  if (f.status === 'mapped' && !e.asset_id && !enc) return false;
  if (f.status === 'missing' && (e.asset_id || enc || e.mapping_status === 'non_gallery_config')) return false;
  if (f.status === 'future' && !/concept|upgrade|prototype/.test(e.mapping_status)) return false;
  if (f.status === 'context' && !/context|system_reference|weapon_reference/.test(e.mapping_status)) return false;
  return true;
}

function encFilter(u, f) {
  const a = byId[u.asset_id];
  if (f.status === 'quality' && !['P1', 'P2'].includes(a.quality_review?.priority)) return false;
  if (f.cat && u.category !== f.cat) return false;
  if (f.subcat && assetMeta[u.asset_id]?.subcat !== f.subcat) return false;
  if (f.mod && u.mod_id !== f.mod) return false;
  if (f.q && ![u.label, u.unit_id, u.mod, a.label, a.creator, assetMeta[u.asset_id]?.subcat].join(' ').toLowerCase().includes(f.q)) return false;
  if ((f.status === 'exact' || f.status === 'class') && u.match !== f.status) return false;
  if (f.status === 'missing' || f.status === 'future' || f.status === 'context') return false;
  return true;
}

function photoFilter(a, f) {
  const meta = assetMeta[a.asset_id];
  if (f.status === 'quality' && !['P1', 'P2'].includes(a.quality_review?.priority)) return false;
  const entries = mappedByAsset[a.asset_id] || [], enc = encByAsset[a.asset_id] || [];
  if (f.cat && a.category !== f.cat) return false;
  if (f.subcat && meta.subcat !== f.subcat) return false;
  if (f.mod && !entries.some(e => entryMods(e).includes(f.mod)) && !enc.some(u => u.mod_id === f.mod)) return false;
  if (f.q && ![a.label, a.asset_id, a.creator, a.license, meta.subcat, ...meta.units.map(u => u.unit_id + ' ' + u.label + ' ' + u.mod)].join(' ').toLowerCase().includes(f.q)) return false;
  if (f.status === 'missing') return false;
  if (f.status === 'encyclopedia' && !enc.length && !meta.units.some(u => u.isLive)) return false;
  if ((f.status === 'exact' || f.status === 'class') && !enc.some(u => u.match === f.status)) return false;
  if (f.status === 'future' && !entries.some(e => /concept|upgrade|prototype/.test(e.mapping_status)) && a.reference_type !== 'prototype_reference') return false;
  if (f.status === 'context' && !entries.some(e => /context|system_reference|weapon_reference/.test(e.mapping_status))) return false;
  return true;
}

// ============================================================================
// MODALS
// ============================================================================
function setModalHeader(title, subtitle) {
  $('#modalTitle').textContent = title || '';
  const subEl = $('#modalSub');
  if (subEl) {
    subEl.textContent = subtitle || '';
    subEl.classList.toggle('hide', !subtitle);
  }
}

function cleanDisplayString(raw) {
  return String(raw || '')
    .replace(/\\r\\n|\\n|\\r/g, '\n')
    .replace(/<br\s*\/?>/gi, '\n')
    .replace(/<[^>]+>/g, '')
    .trim();
}

function splitDisplayTitle(id, rawName) {
  const full = cleanDisplayString(rawName);
  if (!full) return {title: id, sub: ''};

  // 1. Split on explicit newline / pipe / em-dash / en-dash / " - " / ": " / "; "
  const sepMatch = full.match(/^(.+?)\s*(?:\r?\n|\||—|–|\s-\s|:\s|;\s)\s*(.+)$/s);
  if (sepMatch && sepMatch[1].trim().length >= 2) {
    return {title: sepMatch[1].trim(), sub: sepMatch[2].trim().replace(/\s*\n+\s*/g, ' · ')};
  }

  // 2. Split off parenthetical detail, e.g. "AIM-424 MALICE (Modular Air-Launched ...)"
  const parenMatch = full.match(/^([^(]+?)\s*\((.+)\)\s*(.*)$/s);
  if (parenMatch && parenMatch[1].trim().length >= 2) {
    const tail = [parenMatch[2].trim(), parenMatch[3].trim()].filter(Boolean).join(' ');
    return {title: parenMatch[1].trim(), sub: tail};
  }

  // 3. Split designation + acronym followed by prose (e.g. "AIM-424 MALICE Air-to-Air ...")
  const desigProse = full.match(/^([A-Z]{1,5}[-\s]?\d{1,4}[A-Z0-9/-]*(?:\s+[A-Z0-9-]{2,14})?)\s+([A-Z][a-z].{12,})$/);
  if (desigProse) {
    return {title: desigProse[1].trim(), sub: desigProse[2].trim()};
  }

  // 4. If still long (> 34 chars), put concise short designation in title and full string below
  if (full.length > 34) {
    const shortT = shortWeaponLabel(id, full);
    if (shortT && shortT !== full) return {title: shortT, sub: full};
  }

  return {title: full, sub: ''};
}

function openPhoto(id, entryId) {
  const a = byId[id]; if (!a) return;
  const e = entryId ? [...D.entries, ...D.systems].find(x => x.entry_id === entryId) : null;
  setModalHeader(e?.label || a.label, '');
  const meta = assetMeta[id];
  const variants = mappedByAsset[id] || [], enc = encByAsset[id] || [];
  $('#modalContent').innerHTML = `
    <img class="hero" src="${esc(a.file)}" alt="${esc(a.label)}">
    <div class="detail">
      <span class="tag">${esc(a.category)} · ${esc(meta.subcat)} · ${a.width} × ${a.height}</span>
      ${e ? `<p><code>${esc(e.unit_id)}</code> · ${esc(titleStatus(e.mapping_status))}</p><p><strong>Mapping:</strong> ${esc(e.mapping_note)}</p>` : ''}
      <p><strong>Screening:</strong> photo quality ${esc(a.quality_review?.quality_grade)} · subject visibility ${esc(a.quality_review?.subject_visibility_grade)} · ${esc(a.quality_review?.priority)}.</p>
      <p>${esc(a.quality_review?.reason)}</p>
      <p><strong>Reference:</strong> ${esc(a.reference_note)}</p>
      <p><strong>Source caption:</strong> ${esc(a.photo_description)}</p>
      <p><strong>Creator:</strong> ${esc(a.creator)}</p>
      <p><strong>Licence:</strong> ${esc(a.license)} · <strong>Photo date:</strong> ${esc(a.photo_date || 'See source')}</p>
      <div class="links">
        <a href="${esc(a.file)}" target="_blank" rel="noopener">Open clean image</a>
        <a href="${esc(a.source_page)}" target="_blank" rel="noopener">Source &amp; licence record</a>
        <a href="${esc(a.license_url || a.source_page)}" target="_blank" rel="noopener">Licence terms</a>
      </div>
      <p class="source">${esc(a.credit_line)}<br>${esc(a.modifications)}</p>
      <h3>In-game units linked to this plate (${meta.units.length})</h3>
      <div class="variants">${meta.units.length ? meta.units.map(u => `<div class="variant"><strong>${esc(u.label)}</strong> · ${esc(u.badge)}<br><code>${esc(u.unit_id)}</code><br><span class="source">${esc(u.mod)}</span></div>`).join('') : 'No unit linked yet.'}</div>
    </div>`;
  $('#detail').showModal();
}

function openSensorModal(sensorId) {
  const rec = S && S.sensors && (S.sensors[sensorId] || S.sensors[String(sensorId).toLowerCase()]);
  if (!rec) return;
  const sParts = splitDisplayTitle(sensorId, rec.name);
  setModalHeader(`Sensor · ${sParts.title}`, sParts.sub);
  const carriers = rec.mounted_on || [];
  $('#modalContent').innerHTML = `<div class="detail">
    <div class="spread-subtitle">
      <span class="pill-tag warn">${esc(rec.sensor_type || 'Sensor System')}</span>
      ${rec.role ? `<span class="pill-tag">${esc(rec.role)}</span>` : ''}
      ${rec.provider ? `<span class="pill-tag faction">${esc(rec.provider)}</span>` : ''}
    </div>
    <div class="spec-grid">
      <div class="spec-box"><small>Sensor ID</small><strong>${esc(sensorId)}</strong><span>sensors.ini / systems</span></div>
      <div class="spec-box"><small>Max Range</small><strong>${rec.max_range_nmi != null ? rec.max_range_nmi + ' nmi' : '—'}</strong><span>${rec.max_range_nmi != null ? Math.round(rec.max_range_nmi * 1.852) + ' km' : 'Not specified'}</span></div>
      <div class="spec-box"><small>Fire-Control / Channels</small><strong>${rec.channels != null ? rec.channels : '—'}</strong><span>${rec.band || 'Band n/a'}</span></div>
      <div class="spec-box"><small>Detects</small><strong>${esc((rec.detects || []).join(', ') || 'General')}</strong><span>Target classes</span></div>
      <div class="spec-box"><small>ECM / Jamming</small><strong>${rec.jamming != null ? rec.jamming : (rec.is_ecm ? 'Yes' : '—')}</strong><span>Electronic warfare</span></div>
      <div class="spec-box"><small>Mounted Platforms</small><strong>${carriers.length}</strong><span>Active in load order</span></div>
    </div>
    <h3>Mounted on ${carriers.length} platform${carriers.length === 1 ? '' : 's'}</h3>
    <div class="chip-list">${carriers.length ? carriers.map(uid => `<button class="chip" data-jump-unit="${esc(uid)}">${esc(uid)}</button>`).join('') : '<span class="source">No platform references indexed.</span>'}</div>
  </div>`;
  bindModalUnitJumps();
  $('#detail').showModal();
}

function shortWeaponLabel(wid, fullName) {
  const raw = cleanDisplayString(fullName).split(/\n|\||—|–|\s-\s|:\s/)[0].trim();
  if (raw) {
    // Strip parenthetical explanations first
    const noParen = raw.replace(/\s*\([^)]*\)/g, '').trim();
    if (noParen.length <= 20) return noParen;
    // Match standard military designations like AGM-158C, AIM-120D, RIM-174C, GBU-53/B, Kh-31PD, Mk 48, PL-15E, 9M317M, R-77M, YJ-18A
    const desig = noParen.match(/^([A-Z]{1,4}[-\s]?\d{1,4}[A-Z0-9/-]*(?:\s+(?:Blk|Block|Mod)\s*[A-Z0-9]+)?)/i);
    if (desig && desig[1].length >= 3 && desig[1].length <= 20) return desig[1].trim();
    // Otherwise take first 2 words capped at 20 chars
    const words = noParen.split(/\s+/).slice(0, 2).join(' ');
    return words.length <= 20 ? words : words.slice(0, 19) + '…';
  }
  return String(wid || '').replace(/^(usaf|usn|usmc|usa|raaf|ran|adf|rnzaf|rnzn|plaaf|plan|pla|plaf|wp|rfn|ru|sov|rn|raf|uk|fr|fra|ger|brd|de|ita|mm|am|ae|spa|rnn|nl|knm|hdms|swe|jmsdf|jasdf|jgsdf|jp|js|ko|rok|paf|pns|ins|phl|pn|tha|idn|bra|ch|ir|iaf|ukr|pol|tuaf|nato|eu|civ|\x73est)[_-]/i, '');
}

function dedupeWeaponList(wids) {
  const map = new Map();
  for (const wid of (wids || [])) {
    const wr = S && S.units && S.units[wid];
    const parts = splitDisplayTitle(wid, wr?.name);
    const shortDisp = shortWeaponLabel(wid, wr?.name);
    const rng = wr && wr.max_range_nmi != null ? wr.max_range_nmi : -1;
    const dedupeKey = `${normKey(parts.title || shortDisp)}|${rng}`;
    const score = (wr?.name ? 3 : 0) + (wr?.seeker ? 2 : 0) + (wr?.power != null ? 1 : 0) + (wr?.cost_usd != null ? 1 : 0);
    const prev = map.get(dedupeKey);
    if (!prev || score > prev._score) {
      map.set(dedupeKey, {
        wid,
        full: cleanDisplayString(wr?.name || wid),
        title: parts.title || shortDisp,
        sub: parts.sub || '',
        shortDisp,
        rng,
        spd: wr?.mach_limit != null ? `M${wr.mach_limit}` : (wr?.max_speed_kn != null ? `${wr.max_speed_kn} kn` : '—'),
        seeker: wr?.seeker || '—',
        _score: score
      });
    }
  }
  return [...map.values()].sort((a, b) => b.rng - a.rng || a.shortDisp.localeCompare(b.shortDisp));
}

function openLoadoutsModal(platformLabel, loadouts, weapons) {
  setModalHeader(`Loadouts & Armament · ${platformLabel}`, '');
  const weapRows = dedupeWeaponList(weapons);

  $('#modalContent').innerHTML = `<div class="detail">
    ${(loadouts && loadouts.length) ? `
      <h3>Available Mission Loadout Presets (${loadouts.length})</h3>
      <div class="chip-list">${loadouts.map(lo => `<span class="chip">${esc(lo)}</span>`).join('')}</div>
    ` : ''}
    <h3>Mounted Ordnance &amp; Munitions (${weapRows.length})</h3>
    <div class="tablewrap">
      <table class="data-table">
        <thead><tr><th>Weapon</th><th>ID</th><th>Range</th><th>Speed</th><th>Guidance</th></tr></thead>
        <tbody>
          ${weapRows.length ? weapRows.map(w => `<tr>
            <td>
              <button class="chip weapon" data-modal-open-weapon="${esc(w.wid)}">${esc(w.title)}</button>
              ${w.sub ? `<div class="weap-sub">${esc(w.sub)}</div>` : ''}
            </td>
            <td class="code">${esc(w.wid)}</td>
            <td class="code"><strong>${w.rng >= 0 ? esc(w.rng + ' nmi') : '—'}</strong></td>
            <td class="code">${esc(w.spd)}</td>
            <td>${esc(w.seeker)}</td>
          </tr>`).join('') : '<tr><td colspan="5" class="source">No individual ammunition records linked.</td></tr>'}
        </tbody>
      </table>
    </div>
  </div>`;
  document.querySelectorAll('#modalContent [data-modal-open-weapon]').forEach(b => b.onclick = () => openWeaponModal(b.dataset.modalOpenWeapon));
  $('#detail').showModal();
}

function openWeaponModal(weaponId) {
  const rec = S && S.units && (S.units[weaponId] || S.units[String(weaponId).toLowerCase()]);
  if (!rec) {
    if (unitToAsset[weaponId.toLowerCase()]) { jumpToBookAsset(unitToAsset[weaponId.toLowerCase()]); return; }
    return;
  }
  const wParts = splitDisplayTitle(weaponId, rec.name);
  setModalHeader(`Weapon · ${wParts.title}`, wParts.sub);
  const carriers = rec.carried_by || [];
  const assetId = unitToAsset[weaponId.toLowerCase()];
  const tofSec = (rec.max_range_nmi && rec.max_speed_kn) ? (rec.max_range_nmi / rec.max_speed_kn) * 3600 : null;
  $('#modalContent').innerHTML = `<div class="detail">
    <div class="spread-subtitle">
      <span class="pill-tag audit">${esc(rec.seeker || 'Ordnance / Munition')}</span>
      ${rec.flight_profile ? `<span class="pill-tag">${esc(rec.flight_profile)}</span>` : ''}
      ${rec.hoj ? `<span class="pill-tag warn">HOJ Capable</span>` : ''}
      ${rec.provider ? `<span class="pill-tag faction">${esc(rec.provider)}</span>` : ''}
    </div>
    <div class="spec-grid">
      <div class="spec-box"><small>Max Launch Range</small><strong>${rec.max_range_nmi != null ? rec.max_range_nmi + ' nmi' : '—'}</strong><span>${rec.min_range_nmi != null ? 'Min: ' + rec.min_range_nmi + ' nmi' : (rec.max_range_nmi != null ? Math.round(rec.max_range_nmi * 1.852) + ' km' : '—')}</span></div>
      <div class="spec-box"><small>Max Velocity</small><strong>${rec.mach_limit != null ? 'Mach ' + rec.mach_limit : '—'}</strong><span>${rec.max_speed_kn != null ? rec.max_speed_kn + ' kn' : '—'}</span></div>
      <div class="spec-box"><small>Flight Time (Max Rng)</small><strong>${tofSec ? formatDurationSec(tofSec) : '—'}</strong><span>${rec.power != null ? 'Power = ' + rec.power : '—'}</span></div>
      <div class="spec-box"><small>Guidance / Seeker</small><strong>${esc(rec.seeker || '—')}</strong><span>${rec.hoj ? 'HOJ capable' : 'Standard'}</span></div>
      <div class="spec-box"><small>F11 Unit Cost</small><strong>${formatUsd(rec.cost_usd)}</strong><span>${esc(rec.cost_year || 'Combat Cost Tracker')}</span></div>
      <div class="spec-box"><small>Platforms Carrying</small><strong>${carriers.length}</strong><span>Active in load order</span></div>
    </div>
    <div class="links">
      ${assetId ? `<button class="btn primary" data-jump-asset="${esc(assetId)}">Open Full Compendium Spread →</button>` : ''}
      <a class="auth-link" href="https://missilethreat.csis.org/?s=${encodeURIComponent(rec.name || weaponId)}" target="_blank" rel="noopener">CSIS Missile Threat ↗</a>
      <a class="auth-link" href="https://en.wikipedia.org/w/index.php?search=${encodeURIComponent(rec.name || weaponId)}" target="_blank" rel="noopener">Wikipedia ↗</a>
    </div>
    <p class="source">Unit ID: <code>${esc(weaponId)}</code></p>
    <h3>Carried by ${carriers.length} platform${carriers.length === 1 ? '' : 's'}</h3>
    <div class="chip-list">${carriers.length ? carriers.map(uid => `<button class="chip" data-jump-unit="${esc(uid)}">${esc(uid)}</button>`).join('') : '<span class="source">No platform references indexed.</span>'}</div>
  </div>`;
  bindModalUnitJumps();
  $('#detail').showModal();
}

function bindModalUnitJumps() {
  document.querySelectorAll('#modalContent [data-jump-unit]').forEach(b => b.onclick = () => { $('#detail').close(); jumpToUnitId(b.dataset.jumpUnit); });
  document.querySelectorAll('#modalContent [data-jump-asset]').forEach(b => b.onclick = () => { $('#detail').close(); jumpToBookAsset(b.dataset.jumpAsset); });
}

function jumpToBookAsset(assetId) {
  view = 'book';
  document.querySelectorAll('nav.mainnav button').forEach(b => b.classList.toggle('active', b.dataset.view === 'book'));
  $('#status').disabled = false;
  $('#category').value = '';
  refreshSubcatDropdown('');
  $('#mod').value = '';
  $('#search').value = '';
  $('#status').value = '';
  const idx = D.assets.findIndex(a => a.asset_id === assetId);
  spreadIndex = idx >= 0 ? idx : 0;
  history.replaceState(null, '', '#asset=' + encodeURIComponent(assetId));
  render();
  window.scrollTo({top: 200, behavior: 'smooth'});
}

function jumpToUnitId(uid) {
  const aid = unitToAsset[String(uid).toLowerCase()];
  if (aid) {
    jumpToBookAsset(aid);
  } else {
    view = 'units';
    document.querySelectorAll('nav.mainnav button').forEach(b => b.classList.toggle('active', b.dataset.view === 'units'));
    $('#search').value = uid;
    $('#category').value = '';
    refreshSubcatDropdown('');
    $('#mod').value = '';
    $('#status').value = '';
    render();
  }
}

// The figures of a unit: [name, value, second line, bar in % or null], six at most.
function specCards(a, liveSpec, tableRows, audits, enc, subcat) {
  if (liveSpec) {
    const cards = [];
    if (liveSpec.max_range_nmi != null) {
      const km = Math.round(liveSpec.max_range_nmi * 1.852);
      cards.push(['Max Launch Range', `${liveSpec.max_range_nmi} nmi`, liveSpec.min_range_nmi != null ? `Min ${liveSpec.min_range_nmi} nmi · ${km} km` : `${km.toLocaleString()} km`, Math.min(100, Math.round((liveSpec.max_range_nmi / 350) * 100))]);
    }
    if (liveSpec.max_speed_kn != null || liveSpec.mach_limit != null) {
      const spd = liveSpec.mach_limit ? `Mach ${liveSpec.mach_limit}` : `${liveSpec.max_speed_kn} kn`;
      cards.push(['Max Speed', spd, liveSpec.max_speed_kn ? `${liveSpec.max_speed_kn} kn` : 'Flight envelope', Math.min(100, Math.round(((liveSpec.mach_limit || 1.2) / 5) * 100))]);
    }
    if (liveSpec.power != null) {
      const wKg = Math.round(Math.pow(liveSpec.power / 2.43, 1 / 0.521));
      cards.push(['Warhead / Power', `P = ${liveSpec.power}`, `~${wKg.toLocaleString()} kg TNT eq.`, Math.min(100, Math.round((liveSpec.power / 80) * 100))]);
    }
    if (liveSpec.ceiling_ft != null) {
      cards.push(['Service Ceiling', `${Number(liveSpec.ceiling_ft).toLocaleString()} ft`, `${Math.round(liveSpec.ceiling_ft * 0.3048).toLocaleString()} m`, Math.min(100, Math.round((liveSpec.ceiling_ft / 65000) * 100))]);
    }
    if (liveSpec.empty_mass_kg != null) {
      cards.push(['Empty Mass', `${Number(liveSpec.empty_mass_kg).toLocaleString()} kg`, liveSpec.max_fuel_kg ? `Fuel: ${Number(liveSpec.max_fuel_kg).toLocaleString()} kg` : 'Airframe/Hull', null]);
    } else if (liveSpec.displacement_t != null) {
      cards.push(['Displacement', `${Number(liveSpec.displacement_t).toLocaleString()} t`, 'Hull', null]);
    }
    const tfVal = liveSpec.tf_points ?? tableRows.find(r => r.tfPoints != null)?.tfPoints ?? null;
    const gcoVal = liveSpec.gco_points ?? tableRows.find(r => r.gcoPoints != null)?.gcoPoints ?? null;
    if (tfVal != null || gcoVal != null) {
      const span = (lo, hi) => hi != null && hi !== lo ? `${lo.toLocaleString()}–${hi.toLocaleString()}` : lo.toLocaleString();
      const mainPts = tfVal != null ? `${span(tfVal, liveSpec.tf_points_max)} pts` : `${span(gcoVal, liveSpec.gco_points_max)} cr`;
      const subPts = (tfVal != null && gcoVal != null) ? `Task Force · GCO: ${span(gcoVal, liveSpec.gco_points_max)} cr` : (tfVal != null ? 'Task Force Mode roster' : 'GCO / Dynamic Campaign');
      cards.push(['Task Force Points', mainPts, subPts, null]);
    }
    if (liveSpec.cost_usd != null) {
      cards.push(['F11 Unit Cost', formatUsd(liveSpec.cost_usd), liveSpec.cost_year ? `USD (${liveSpec.cost_year})` : 'Combat Cost Tracker', null]);
    }
    if (liveSpec.seeker) {
      cards.push(['Guidance / Seeker', liveSpec.seeker, liveSpec.hoj ? 'HOJ capable' : (liveSpec.flight_profile || a.category), null]);
    }
    if (liveSpec.reloadable_at_sea) {
      cards.push(['At-Sea Resupply', 'Reloadable launcher', 'ReloadableWithoutMagazine', null]);
    }
    return cards.slice(0, 6);
  } else if (audits.length && audits[0].weapon) {
    const w = audits[0].weapon;
    const cards = [
      ['Audited Range', `${w.range_real} nmi`, `${Math.round(w.range_real * 1.852)} km (Raw: ${w.range_raw} nmi)`, Math.min(100, Math.round((w.range_real / 300) * 100))],
      ['Max Speed', `Mach ${w.speed_mach}`, `${w.speed_kn} kn · ${w.role}`, Math.min(100, Math.round((w.speed_mach / 5) * 100))],
      ['Warhead / Power', `${w.warhead_kg} kg`, `MNO Power ≈ ${w.power_real}`, Math.min(100, Math.round((w.power_real / 65) * 100))],
      ['Guidance', w.seeker, w.faction, null],
      ['MNO Units', `${tableRows.length} linked`, `${enc.length} encyclopedia`, null],
      ['Photo Grade', `${a.quality_review?.quality_grade || '—'} / ${a.quality_review?.subject_visibility_grade || '—'}`, a.license, null]
    ];
    return cards;
  } else {
    const liveCount = tableRows.filter(u => u.isLive).length;
    const modSet = new Set(tableRows.map(u => u.mod).filter(Boolean));
    const cards = [
      ['In-Game Units', `${tableRows.length}`, liveCount ? `${liveCount} live in load order` : 'Archive reference', null],
      ['Unit Role', subcat, a.category, null],
      ['Contributing Mods', `${modSet.size}`, [...modSet].slice(0, 1).join('') || 'MNO / Base', null],
      ['Photo Quality', `Grade ${a.quality_review?.quality_grade || '—'}`, `Visibility ${a.quality_review?.subject_visibility_grade || '—'} · ${a.quality_review?.priority || 'P4'}`, null],
      ['Resolution', `${a.width} × ${a.height}`, a.format || 'JPEG', null],
      ['Licence', a.license, a.photo_date ? String(a.photo_date).slice(0, 10) : 'Verified archive', null]
    ];
    return cards;
  }
}

// ============================================================================
// LOADOUTS: THE AUTHOR'S (specs.js) AND THE PLAYER'S OWN (my-loadouts.js)
// The game writes my-loadouts.js beside this page each time it opens the
// gallery. Without that file there are only the authors' loadouts.
// ============================================================================
let MINE = [];
const picked = {};          // asset id -> key of the loadout chosen for its sheet

function readMine() {
  const raw = window.MNO_MY_LOADOUTS && Array.isArray(window.MNO_MY_LOADOUTS.loadouts) ? window.MNO_MY_LOADOUTS.loadouts : [];
  MINE = raw.filter(l => l && l.unit && l.name && Array.isArray(l.stores)).map((l, i) => ({
    key: 'mine' + i, mine: true, unit: String(l.unit).toLowerCase(), name: String(l.name), 
    stores: l.stores.filter(x => Array.isArray(x) && x[1] > 0).map(([wid, count, name]) => ({wid: String(wid).toLowerCase(), count, name}))
  }));
}

function fetchMine(done) {
  const tag = document.createElement('script');
  tag.src = 'my-loadouts.js?' + Date.now();
  const end = () => { tag.remove(); readMine(); if (done) done(); };
  tag.onload = end;
  tag.onerror = end;
  document.head.appendChild(tag);
}

function stockLoadouts(spec) {
  return ((spec && spec.fits) || []).map((fit, i) => ({
    key: 'stock' + i, mine: false, unit: spec._uid, name: spec.loadouts[i],
    stores: Object.entries(fit || {}).map(([wid, count]) => ({wid, count}))
  })).filter(l => l.stores.length);
}

const mineFor = units => {
  const ids = new Set(units.map(u => String(u.unit_id).toLowerCase()));
  return MINE.filter(l => ids.has(l.unit));
};
const unitName = uid => cleanDisplayString(S?.units?.[uid]?.name || encByUnit[uid]?.label || uid).split('\n')[0];

// Its stores as table rows: like rounds on different racks count together,
// the longest reach first, tanks and pods last.
function storeRows(loadout) {
  const rows = new Map();
  for (const {wid, count, name} of loadout.stores) {
    const rec = S?.units?.[wid];
    const title = splitDisplayTitle(wid, rec?.name || name).title;
    const rng = rec?.max_range_nmi ?? -1;
    const key = normKey(title) + '|' + rng;
    const row = rows.get(key);
    if (row) row.count += count;
    else rows.set(key, {wid, title, count, rng, spd: speedOf(rec), seeker: rec?.seeker || '—'});
  }
  return [...rows.values()].sort((a, b) => b.rng - a.rng || a.title.localeCompare(b.title));
}
const speedOf = rec => rec?.mach_limit != null ? `M${rec.mach_limit}` : (rec?.max_speed_kn != null ? `${rec.max_speed_kn} kn` : '—');
const storeLine = loadout => storeRows(loadout).map(r => `${r.count}× ${r.title}`).join(', ');

// The loadouts a unit's page offers, and the one chosen: the player's newest
// own one until another is picked.
function loadoutChoice(assetId, units, spec) {
  const own = mineFor(units), stock = stockLoadouts(spec);
  const key = picked[assetId] ?? (own.length ? own[own.length - 1].key : '');
  return {own, stock, chosen: [...own, ...stock].find(l => l.key === key) || null};
}

function loadoutPickerHtml({own, stock, chosen}) {
  if (!own.length && !stock.length) return '';
  const option = l => `<option value="${l.key}"${chosen === l ? ' selected' : ''}>${esc(l.name)}</option>`;
  return `
    <div class="loadout-pick">
      <label for="sheetLoadout">Loadout on the PDF</label>
      <select id="sheetLoadout">
        <option value="">All loadouts, in short</option>
        ${own.length ? `<optgroup label="Your loadouts">${own.map(option).join('')}</optgroup>` : ''}
        ${stock.length ? `<optgroup label="Loadouts of the unit">${stock.map(option).join('')}</optgroup>` : ''}
      </select>
    </div>
    ${chosen ? `<p class="loadout-line">${chosen.mine ? '<span class="src-badge live">Yours</span> ' : ''}${esc(storeLine(chosen) || 'Nothing aboard')}</p>` : ''}`;
}

// ============================================================================
// THE PRINTED SHEET: ONE UNIT ON ONE PAGE
// Made when it is printed, in paper sizes, and measured: smaller type first,
// then shorter lists (with a line that says how many are left out), until it
// fits. 257 x 186 mm is inside the margins of both A4 and US Letter.
// ============================================================================
const SHEET_TYPE = [9, 8.5, 8, 7.5];                       // points
const SHEET_ROWS = [                                       // longest lists first
  {weapons: 24, sensors: 14, loadouts: 14, units: 8},
  {weapons: 18, sensors: 10, loadouts: 12, units: 5},
  {weapons: 14, sensors: 8, loadouts: 8, units: 3},
  {weapons: 10, sensors: 6, loadouts: 5, units: 2},
  {weapons: 7, sensors: 4, loadouts: 3, units: 1}
];
const FOLDER_CATEGORY = {aircraft: 'Aircraft & helicopters', vessels: 'Ships', submarines: 'Submarines', land_units: 'Land units', ammunition: 'Weapons & ammunition'};

// What goes on the sheet. asset may be null: a unit without a photograph.
function sheetModel(asset, loadout) {
  const own = loadout && loadout.mine && S?.units?.[loadout.unit];
  const meta = asset ? assetMeta[asset.asset_id] : null;
  const spec = own ? {...own, _uid: loadout.unit} : (meta?.spec || null);
  const category = asset?.category || FOLDER_CATEGORY[spec?.folder] || '';
  const units = meta ? meta.units : [{unit_id: loadout.unit, label: unitName(loadout.unit), mod: spec?.provider === 'MNO' ? 'Modern Naval Operations' : (modTitles.get(spec?.provider) || ''), isLive: true}];
  const audits = asset ? (AUDIT_BY_ASSET[asset.asset_id] || []) : [];
  const enc = asset ? (encByAsset[asset.asset_id] || []) : [];
  return {
    asset, loadout, spec, units,
    title: asset?.label || unitName(loadout.unit),
    subcat: meta?.subcat || category,
    color: CHAPTER_META[category]?.color || '#163f35',
    cards: asset || spec ? specCards(asset || {category}, spec, units, audits, enc, meta?.subcat || category) : [],
    loadouts: loadoutChoice(asset?.asset_id, units, spec)
  };
}

function sheetHtml(m, rows) {
  const {asset, loadout, spec} = m;
  const more = (all, n, what) => all.length > n ? `<p class="s-more">and ${all.length - n} more ${what}</p>` : '';
  const weaponTable = (list, counted) => `<table><thead><tr>${counted ? '<th class="num">No.</th>' : ''}<th>Weapon or store</th><th class="num">Range</th><th class="num">Speed</th><th>Guidance</th></tr></thead><tbody>
    ${list.map(w => `<tr>${counted ? `<td class="num"><b>${w.count}</b></td>` : ''}<td><b>${esc(w.title)}</b></td><td class="num">${w.rng >= 0 ? esc(w.rng) + ' nmi' : '—'}</td><td class="num">${esc(w.spd)}</td><td>${esc(w.seeker)}</td></tr>`).join('')}</tbody></table>`;

  const aboard = loadout ? storeRows(loadout) : [];
  // A ship's guns and torpedoes are not in a saved loadout, which is its missile cells.
  const held = new Set(aboard.map(w => normKey(w.title)));
  const weapons = loadout && spec?.folder === 'aircraft' ? [] : dedupeWeaponList(spec?.weapons || []).filter(w => !held.has(normKey(w.title)));
  const others = [...m.loadouts.own, ...m.loadouts.stock].filter(l => l.key !== loadout?.key);
  const sensors = (spec?.sensors || []).map(sid => ({sid, rec: S?.sensors?.[sid]})).sort((x, y) => (y.rec?.max_range_nmi ?? -1) - (x.rec?.max_range_nmi ?? -1));
  const carriers = spec?.carried_by || [];
  const shownUnits = loadout?.mine ? [...m.units].sort((x, y) => (String(y.unit_id).toLowerCase() === loadout.unit) - (String(x.unit_id).toLowerCase() === loadout.unit)) : m.units;
  const maker = String(asset?.creator || 'see source');
  const credit = maker.length > 160 ? maker.slice(0, 150) + '… (in full in PHOTO_CREDITS.txt)' : maker;
  // As wide as its column (108 mm), and no taller than the picture then is.
  const photoHeight = asset ? Math.min(100, Math.round(108 * (asset.height || 2) / (asset.width || 3))) : 0;

  return `
    <div class="s-head">
      <div><h1>${esc(m.title)}</h1><p>${[...inferFactions(m.units), m.subcat].filter(Boolean).map(esc).join(' · ')}</p></div>
      <div class="s-brand"><b>MNO Encyclopedia</b><br>Modern Naval Operations for Sea Power</div>
    </div>
    <div class="s-cols">
      <div class="s-col">
        ${asset ? `<div class="s-photo" style="min-height:${Math.min(45, photoHeight)}mm;max-height:${photoHeight}mm"><img src="${esc(asset.file)}" alt=""></div>
        <p class="s-credit">Photo: ${esc(credit)} · ${esc(asset.license)}</p>` : ''}
        ${ROLE_UTILITY[m.subcat] ? `<p class="s-role">${esc(ROLE_UTILITY[m.subcat])}</p>` : ''}
        ${sensors.length ? `<h2>Sensors</h2><table><thead><tr><th>Sensor</th><th>Type</th><th class="num">Range</th></tr></thead><tbody>
          ${sensors.slice(0, rows.sensors).map(({sid, rec}) => `<tr><td><b>${esc(splitDisplayTitle(sid, rec?.name).title)}</b></td><td>${esc(rec?.sensor_type || '—')}</td><td class="num">${rec?.max_range_nmi != null ? esc(rec.max_range_nmi) + ' nmi' : '—'}</td></tr>`).join('')}
        </tbody></table>${more(sensors, rows.sensors, 'sensors')}` : ''}
      </div>
      <div class="s-col">
        <div class="s-cards">${m.cards.map(([k, v, sub]) => `<div><small>${esc(k)}</small><b>${esc(v)}</b>${sub !== v ? `<span>${esc(sub)}</span>` : ''}</div>`).join('')}</div>
        ${loadout ? `
          <div class="s-loadout">
            <h2>${loadout.mine ? 'My loadout' : 'Loadout'}: ${esc(loadout.name)}</h2>
            ${loadout.mine ? `<p>For ${esc(unitName(loadout.unit))}</p>` : ''}
            ${aboard.length ? weaponTable(aboard.slice(0, rows.weapons), true) + more(aboard, rows.weapons, 'weapons and stores') : '<p>Nothing aboard.</p>'}
          </div>` : ''}
        ${weapons.length ? `<h2>${loadout ? 'Other weapons it can carry' : 'Weapons it can carry'}</h2>${weaponTable(weapons.slice(0, rows.weapons), false)}${more(weapons, rows.weapons, 'weapons and stores')}` : ''}
        ${others.length ? `<h2>${loadout ? 'Other loadouts' : 'Loadouts'}</h2><ul class="s-list">
          ${others.slice(0, rows.loadouts).map(l => `<li><b>${esc(l.name)}</b>${l.mine ? ' (mine)' : ''}: ${esc(storeLine(l))}</li>`).join('')}</ul>${more(others, rows.loadouts, 'loadouts')}`
          : (!loadout && spec?.loadouts?.length > 1 ? `<h2>Loadouts</h2><p>${spec.loadouts.map(esc).join(' · ')}</p>` : '')}
        ${carriers.length ? `<h2>Carried by</h2><p>${[...new Set(carriers.map(unitName))].slice(0, rows.weapons * 2).map(esc).join(' · ')}</p>` : ''}
        ${m.units.length ? `<h2>In the game</h2><ul class="s-list">
          ${shownUnits.slice(0, rows.units).map(u => `<li><b>${esc(cleanDisplayString(u.label).split('\n')[0])}</b> <code>${esc(u.unit_id)}</code>${u.mod ? ' · ' + esc(modTitles.get(u.mod) || (/^\d+$/.test(u.mod) ? 'Workshop ' + u.mod : u.mod)) : ''}</li>`).join('')}</ul>${more(m.units, rows.units, 'units')}` : ''}
      </div>
    </div>
    <p class="s-foot">${spec ? 'Figures as the game reads them from the unit files of this MNO version.' : 'Reference record.'} ${asset ? 'Source of the photo: ' + esc(asset.source_page) : ''}</p>`;
}

function buildSheet(model) {
  const sheet = $('#sheet');
  sheet.style.setProperty('--ch-color', model.color);
  document.body.classList.add('sheet-on');
  const fits = () => sheet.scrollHeight <= sheet.clientHeight + 1 && [...sheet.querySelectorAll('.s-col')].every(c => c.scrollHeight <= c.clientHeight + 1 && c.scrollWidth <= c.clientWidth + 1);
  for (const rows of SHEET_ROWS) {
    sheet.innerHTML = sheetHtml(model, rows);
    for (const pt of SHEET_TYPE) {
      sheet.style.fontSize = pt + 'pt';
      if (fits()) return true;
    }
  }
  return false;
}

function clearSheet() {
  document.body.classList.remove('sheet-on');
  $('#sheet').innerHTML = '';
  if (pageTitle) { document.title = pageTitle; pageTitle = ''; }
}

let pageTitle = '';         // the page's own title while the sheet's names the PDF
let current = null;         // () => the model of the unit on show in the Compendium

async function printSheet(model) {
  buildSheet(model);
  await Promise.all([...document.querySelectorAll('#sheet img')].map(i => i.decode().catch(() => {})));
  if (!pageTitle) pageTitle = document.title;
  document.title = ['MNO', model.title, model.loadout?.name].filter(Boolean).join(' - ');
  window.print();
}

// Ctrl+P on a unit's page gives the same sheet as the button.
window.addEventListener('beforeprint', () => {
  if (!document.body.classList.contains('sheet-on') && view === 'book' && current) buildSheet(current());
});
window.addEventListener('afterprint', clearSheet);

// ============================================================================
// YOUR LOADOUTS
// ============================================================================
function renderMineView(f) {
  const list = MINE.filter(l => !f.q || [l.name, l.unit, unitName(l.unit), storeLine(l)].join(' ').toLowerCase().includes(f.q));
  $('#count').textContent = `${list.length} of your loadouts`;
  $('#content').innerHTML = !MINE.length ? `<div class="empty"><strong>No loadouts of your own here yet.</strong><br>
      Aircraft: press "Own…" beside the loadout list of a flight deck or of the mission editor. Ships: use "Save this as" in the stores editor.<br>
      Then open the gallery from the game (Ctrl+F1 or its MNO Gallery button), and they are listed here.</div>`
    : !list.length ? '<div class="empty">None of your loadouts match the search.</div>'
    : '<div class="grid">' + list.map(l => {
      const a = byId[unitToAsset[l.unit]];
      return `<article class="card">
        ${a ? `<button class="photo" data-mine-open="${l.key}" aria-label="Open ${esc(unitName(l.unit))}"><img loading="lazy" src="${esc(a.file)}" alt="${esc(a.label)}"></button>` : '<div class="missing">No photo of this unit yet</div>'}
        <div class="body">
          <span class="tag">${esc(a ? assetMeta[a.asset_id].subcat : 'Your loadout')}</span>
          <h2>${esc(l.name)}</h2>
          <div class="id">${esc(unitName(l.unit))}</div>
          <p>${esc(storeLine(l) || 'Nothing aboard')}</p>
          <div class="card-actions">
            <button class="open" data-mine-print="${l.key}">Print / PDF</button>
            ${a ? `<button class="open secondary" data-mine-open="${l.key}">Open Spread</button>` : ''}
          </div>
        </div>
      </article>`;
    }).join('') + '</div>';
  const of = key => MINE.find(l => l.key === key);
  document.querySelectorAll('[data-mine-print]').forEach(b => b.onclick = () => { const l = of(b.dataset.minePrint); printSheet(sheetModel(byId[unitToAsset[l.unit]] || null, l)); });
  document.querySelectorAll('[data-mine-open]').forEach(b => b.onclick = () => {
    const l = of(b.dataset.mineOpen), aid = unitToAsset[l.unit];
    picked[aid] = l.key;
    jumpToBookAsset(aid);
  });
}

// ============================================================================
// COMPENDIUM (DOUBLE-PAGE SPREAD) RENDERER
// ============================================================================
function renderBookView(list, f) {
  const catCounts = {};
  for (const a of D.assets) catCounts[a.category] = (catCounts[a.category] || 0) + 1;
  const chOrder = Object.keys(CHAPTER_META).filter(c => catCounts[c]);

  const chapterBar = `<div class="chapter-bar">
    <button class="chapter-pill ${!f.cat ? 'active' : ''}" data-ch="">All Chapters <small>(${D.assets.length})</small></button>
    ${chOrder.map(c => {
      const m = CHAPTER_META[c];
      return `<button class="chapter-pill ${f.cat === c ? 'active' : ''}" data-ch="${esc(c)}"><span class="swatch" style="background:${m.color}"></span>${esc(m.short)} <small>(${catCounts[c]})</small></button>`;
    }).join('')}
  </div>`;

  // Role / Subtype pill bar — only shown once a specific chapter is selected (keeps All Chapters clean & unambiguous)
  let subcatBar = '';
  if (f.cat) {
    const subPool = D.assets.filter(a => a.category === f.cat);
    const subCounts = {};
    for (const a of subPool) {
      const sc = assetMeta[a.asset_id].subcat;
      subCounts[sc] = (subCounts[sc] || 0) + 1;
    }
    const subKeys = Object.keys(subCounts).sort((x, y) => subCounts[y] - subCounts[x] || x.localeCompare(y));
    if (subKeys.length > 1) {
      subcatBar = `<div class="subcat-bar">
        <button class="subcat-pill ${!f.subcat ? 'active' : ''}" data-sub="">All ${esc(CHAPTER_META[f.cat]?.short || f.cat)} <small>(${subPool.length})</small></button>
        ${subKeys.map(sc => `<button class="subcat-pill ${f.subcat === sc ? 'active' : ''}" data-sub="${esc(sc)}">${esc(sc)} <small>(${subCounts[sc]})</small></button>`).join('')}
      </div>`;
    }
  }

  if (!list.length) {
    current = null;
    $('#content').innerHTML = chapterBar + subcatBar + '<div class="empty">No plates match these filters. Clear the search box or pick another chapter/role.</div>';
    bindChapterAndSubPills();
    return;
  }

  spreadIndex = Math.max(0, Math.min(spreadIndex, list.length - 1));
  const a = list[spreadIndex];
  const meta = assetMeta[a.asset_id];
  const ch = CHAPTER_META[a.category] || {short: a.category, color: '#163f35', code: 'REF'};
  const enc = encByAsset[a.asset_id] || [];
  const tableRows = meta.units;
  const factions = inferFactions(tableRows);
  const audits = AUDIT_BY_ASSET[a.asset_id] || [];
  const liveSpec = meta.spec;
  const exactInEnc = enc.some(u => u.match === 'exact');
  const primaryUnit = enc[0] || null; // Only the profile index guarantees a local PNG.

  const specCardsHtml = specCards(a, liveSpec, tableRows, audits, enc, meta.subcat).map(([k, v, sub, pct]) => `
      <div class="spec-box">
        <small>${esc(k)}</small>
        <strong>${esc(v)}</strong>
        <span>${esc(sub)}</span>
        ${pct != null ? `<div class="spec-bar"><i style="width:${pct}%"></i></div>` : ''}
      </div>`).join('');

  const auditHtml = audits.length ? audits.map(au => `
    <div class="audit-banner">
      <strong>MNO 1.2 Engineering Audit · ${esc(au.title)}</strong><br>
      <span>${esc(au.field)}:</span> Current <code>${esc(au.current)}</code> → Realistic <code>${esc(au.realistic)}</code><br>
      <span class="source">${esc(au.basis)}</span>
    </div>`).join('') : '';

  let sensorsHtml = '';
  if (liveSpec && liveSpec.sensors?.length) {
    const sensorList = liveSpec.sensors.map(sid => {
      const sr = S && S.sensors && S.sensors[sid];
      return {sid, rng: sr && sr.max_range_nmi != null ? sr.max_range_nmi : -1};
    }).sort((x, y) => y.rng - x.rng || x.sid.localeCompare(y.sid));
    const maxSensRng = sensorList[0] ? sensorList[0].rng : -1;
    sensorsHtml = `
      <div class="section-label"><span>In-Game Sensor Suite</span><span>${liveSpec.sensors.length} mounted</span></div>
      <div class="chip-list">${sensorList.slice(0, 16).map(({sid, rng}) => {
        const tag = rng >= 0 ? `${sid} · ${rng} nmi` : sid;
        const isLongest = maxSensRng > 0 && rng === maxSensRng;
        return `<button class="chip sensor${isLongest ? ' primary-range' : ''}" data-open-sensor="${esc(sid)}">${isLongest ? '<strong>' + esc(tag) + '</strong>' : esc(tag)}</button>`;
      }).join('')}</div>`;
  }

  const choice = loadoutChoice(a.asset_id, tableRows, liveSpec);
  current = () => sheetModel(a, loadoutChoice(a.asset_id, tableRows, liveSpec).chosen);

  let employmentHtml = '';
  if (liveSpec && (liveSpec.weapons?.length || liveSpec.loadouts?.length)) {
    const weaponList = dedupeWeaponList(liveSpec.weapons || []);
    const maxWeapRng = weaponList[0] ? weaponList[0].rng : -1;
    const shownWeapons = weaponList.slice(0, 14);
    const hiddenCount = weaponList.length - shownWeapons.length;
    employmentHtml = `
      <div class="section-label"><span>In-Game Armament &amp; Loadouts</span><span>${weaponList.length} weapon${weaponList.length === 1 ? '' : 's'}${liveSpec.loadouts?.length ? ` · ${liveSpec.loadouts.length} loadouts` : ''}</span></div>
      <div class="chip-list">
        ${shownWeapons.map(({wid, full, shortDisp, rng}) => {
          const tag = rng >= 0 ? `${shortDisp} · ${rng} nmi` : shortDisp;
          const isLongest = maxWeapRng > 0 && rng === maxWeapRng;
          return `<button class="chip weapon${isLongest ? ' primary-range' : ''}" data-open-weapon="${esc(wid)}" title="${esc(full)} (${esc(wid)})">${isLongest ? '<strong>' + esc(tag) + '</strong>' : esc(tag)}</button>`;
        }).join('')}
        ${(hiddenCount > 0 || (liveSpec.loadouts && liveSpec.loadouts.length)) ? `<button class="chip" id="openLoadoutsBtn">${hiddenCount > 0 ? `+${hiddenCount} more` : ''}${hiddenCount > 0 && liveSpec.loadouts?.length ? ' · ' : ''}${liveSpec.loadouts?.length ? `${liveSpec.loadouts.length} loadouts` : ''} ↗</button>` : ''}
      </div>`;
  } else if (liveSpec && liveSpec.carried_by?.length) {
    employmentHtml = `
      <div class="section-label"><span>Employed By Platforms in MNO</span><span>${liveSpec.carried_by.length} platforms</span></div>
      <div class="chip-list">${liveSpec.carried_by.slice(0, 18).map(uid => `<button class="chip" data-jump-unit="${esc(uid)}">${esc(uid)}</button>`).join('')}</div>`;
  }

  const winStart = Math.max(0, spreadIndex - 8);
  const winEnd = Math.min(list.length, winStart + 18);
  const filmHtml = list.slice(winStart, winEnd).map((item, offset) => {
    const idx = winStart + offset;
    return `<button class="thumb-btn ${idx === spreadIndex ? 'active' : ''}" data-spread="${idx}" title="${esc(item.label)}">
      <img loading="lazy" src="${esc(item.file)}" alt="${esc(item.label)}">
      <span>${esc(item.label)}</span>
    </button>`;
  }).join('');

  $('#content').innerHTML = `
    ${chapterBar}
    ${subcatBar}
    <div class="spread-controls">
      <div class="spread-nav-group">
        <button class="btn" id="prevSpread" ${spreadIndex === 0 ? 'disabled' : ''}>← Previous Spread</button>
        <span class="spread-counter">PLATE ${String(spreadIndex + 1).padStart(3, '0')} / ${String(list.length).padStart(3, '0')}</span>
        <button class="btn primary" id="nextSpread" ${spreadIndex >= list.length - 1 ? 'disabled' : ''}>Next Spread →</button>
      </div>

    </div>

    <article class="book-spread" id="bookSpread" style="--ch-color:${ch.color}">
      <section class="spread-page spread-left">
        <div class="chapter-ribbon">
          <span class="ch-label">${esc(ch.code)} · ${esc(meta.subcat)}</span>
          <span class="plate-no">ASSET ${esc(a.asset_id.toUpperCase())}</span>
        </div>

        <div class="plate-stage" id="plateZoom" data-photo="${esc(a.asset_id)}" role="button" tabindex="0" aria-label="Zoom ${esc(a.label)}">
          <img src="${esc(a.file)}" alt="${esc(a.label)}">
          <span class="plate-badge">${enc.length ? (exactInEnc ? 'EXACT-TYPE PLATE' : 'CLASS REFERENCE') : (tableRows.length ? 'LIVE MNO UNIT' : 'ARCHIVE PLATE')}</span>
          <span class="plate-zoom-hint">Tap to inspect full plate &amp; licence</span>
        </div>

        ${primaryUnit ? `
        <div class="profile-strip-wrap" id="stripWrap">
          <div class="profile-strip-label">
            <span>IN-GAME RECOGNITION PROFILE</span>
            <span>ui/profiles/${esc(primaryUnit.unit_id)}.png</span>
          </div>
          <img src="../ui/profiles/${esc(primaryUnit.unit_id)}.png" alt="${esc(a.label)} profile" onerror="document.getElementById('stripWrap').classList.add('hide')">
        </div>` : ''}

        <div class="caption-block">
          ${a.photo_description ? `<p><strong>Archival Caption:</strong> ${esc(a.photo_description)}</p>` : ''}
          ${a.reference_note ? `<div class="ref-limit"><strong>Reference Scope:</strong> ${esc(a.reference_note)}</div>` : ''}
        </div>

        <div class="credit-footer">
          <span><strong>Credit:</strong> ${esc(a.creator || 'See source')} · ${esc(a.license)}</span>
          <span><a href="${esc(a.source_page)}" target="_blank" rel="noopener">Source record ↗</a></span>
        </div>
      </section>

      <section class="spread-page spread-right">
        <div class="chapter-ribbon">
          <span class="ch-label">IN-GAME TECHNICAL DOSSIER</span>
          <span class="plate-no">PAGE ${spreadIndex * 2 + 2}</span>
        </div>

        <h2 class="spread-title">${esc(a.label)}</h2>
        <div class="spread-subtitle">
          ${factions.map(fn => `<span class="pill-tag faction">${esc(fn)}</span>`).join('')}
          <span class="pill-tag role">${esc(meta.subcat)}</span>
          ${liveSpec?.unit_type ? `<span class="pill-tag">Engine: ${esc(liveSpec.unit_type)}</span>` : ''}
          ${audits.length ? '<span class="pill-tag audit">MNO 1.2 Audited</span>' : ''}
          ${a.reference_type === 'prototype_reference' ? '<span class="pill-tag warn">Prototype / Demonstrator</span>' : ''}
        </div>

        <div class="spec-grid">${specCardsHtml}</div>
        ${auditHtml}
        ${renderTacticalBriefCard(a, liveSpec, audits, meta.subcat)}
        ${sensorsHtml}
        ${employmentHtml}
        ${loadoutPickerHtml(choice)}

        <div class="section-label">
          <span>In-Game Units, Variants &amp; Campaign Entries</span>
          <span>${tableRows.length} unit${tableRows.length === 1 ? '' : 's'}</span>
        </div>
        <div class="variant-table-wrap">
          <table class="variant-table">
            <thead><tr><th>Designation</th><th>Unit ID</th><th>TF / GCO Pts</th><th>Status</th><th>Winning Mod</th></tr></thead>
            <tbody>
              ${tableRows.length ? tableRows.map(r => {
                const ptsCell = r.tfPoints != null
                  ? `<strong>${r.tfPoints.toLocaleString()}</strong>${r.gcoPoints != null ? `<br><span class="source">GCO ${r.gcoPoints.toLocaleString()}</span>` : ''}`
                  : (r.gcoPoints != null ? `<span class="source">GCO ${r.gcoPoints.toLocaleString()}</span>` : '—');
                return `<tr>
                  <td><strong>${esc(r.label)}</strong>${r.inCampaign ? '<span class="src-badge camp">Campaign</span>' : ''}</td>
                  <td><code>${esc(r.unit_id)}</code></td>
                  <td class="code">${ptsCell}</td>
                  <td><span class="src-badge ${r.isLive ? 'live' : ''}">${esc(r.badge)}</span>${r.unitType ? `<br><span class="source">${esc(r.unitType)}</span>` : ''}</td>
                  <td>${esc(r.mod || '—')}</td>
                </tr>`;
              }).join('') : '<tr><td colspan="5" class="source">No matching unit ID found in this build. Rebuild specs.js after a mod export to refresh live unit links.</td></tr>'}
            </tbody>
          </table>
        </div>
      </section>
    </article>

    <div class="filmstrip" aria-label="Chapter quick navigator">${filmHtml}</div>
  `;

  bindChapterAndSubPills();
  $('#prevSpread').onclick = () => { if (spreadIndex > 0) { spreadIndex--; render(); } };
  $('#nextSpread').onclick = () => { if (spreadIndex < list.length - 1) { spreadIndex++; render(); } };
  $('#plateZoom').onclick = () => openPhoto(a.asset_id);
  document.querySelectorAll('[data-spread]').forEach(b => b.onclick = () => { spreadIndex = Number(b.dataset.spread); render(); });
  document.querySelectorAll('[data-open-sensor]').forEach(b => b.onclick = () => openSensorModal(b.dataset.openSensor));
  document.querySelectorAll('[data-open-weapon]').forEach(b => b.onclick = () => openWeaponModal(b.dataset.openWeapon));
  const pick = $('#sheetLoadout');
  if (pick) pick.onchange = () => { picked[a.asset_id] = pick.value; render(); $('#sheetLoadout')?.focus(); };
  const loBtn = $('#openLoadoutsBtn');
  if (loBtn && liveSpec) loBtn.onclick = () => openLoadoutsModal(a.label, liveSpec.loadouts || [], liveSpec.weapons || []);
  document.querySelectorAll('[data-jump-unit]').forEach(b => b.onclick = () => jumpToUnitId(b.dataset.jumpUnit));

  const spreadEl = $('#bookSpread');
  let touchX = null;
  spreadEl.addEventListener('touchstart', e => { if (e.touches.length === 1) touchX = e.touches[0].clientX; }, {passive: true});
  spreadEl.addEventListener('touchend', e => {
    if (touchX == null) return;
    const dx = e.changedTouches[0].clientX - touchX;
    touchX = null;
    if (Math.abs(dx) > 55) {
      if (dx < 0 && spreadIndex < list.length - 1) { spreadIndex++; render(); }
      else if (dx > 0 && spreadIndex > 0) { spreadIndex--; render(); }
    }
  }, {passive: true});
}

function bindChapterAndSubPills() {
  document.querySelectorAll('[data-ch]').forEach(b => b.onclick = () => {
    $('#category').value = b.dataset.ch;
    refreshSubcatDropdown(b.dataset.ch);
    spreadIndex = 0; page = 0;
    render();
  });
  document.querySelectorAll('[data-sub]').forEach(b => b.onclick = () => {
    const val = b.dataset.sub;
    if (val && !$('#category').value) {
      // If clicking a quick air/drone role from All Chapters, ensure dropdown has it
      refreshSubcatDropdown('');
    }
    $('#subcat').value = val;
    spreadIndex = 0; page = 0;
    render();
  });
}

// ============================================================================
// WEAPONS & SENSORS DEEP-DIVE DIRECTORY
// ============================================================================
function renderWeaponsSensorsView(f) {
  const hasLiveSensors = S && S.sensors && Object.keys(S.sensors).length > 0;
  const hasLiveWeapons = S && S.units && Object.values(S.units).some(u => u.folder === 'ammunition');

  const topToggle = `
    <div class="spread-controls">
      <div class="toggle-group">
        <button class="toggle-btn ${wsSubtab === 'sensors' ? 'active' : ''}" data-wssub="sensors">Sensors, Radars, Sonar &amp; EW (${hasLiveSensors ? Object.keys(S.sensors).length.toLocaleString() : '0 live'})</button>
        <button class="toggle-btn ${wsSubtab === 'weapons' ? 'active' : ''}" data-wssub="weapons">In-Game Weapons &amp; Guidance (${hasLiveWeapons ? Object.values(S.units).filter(u => u.folder === 'ammunition').length.toLocaleString() : BUILTIN_WEAPONS.length + ' audited'})</button>
      </div>
      <div class="toggle-group" id="wsFilterGroup"></div>
    </div>`;

  if (wsSubtab === 'sensors') {
    if (!hasLiveSensors) {
      $('#content').innerHTML = topToggle + `<div class="empty">
        <strong>Live sensor telemetry not generated yet.</strong><br><br>
        Run <code>python tools\\build_encyclopedia_specs.py</code> from your <code>Seapower-mods</code> repo to generate <code>specs.js</code> with all live sensors.
      </div>`;
      bindWsToggles();
      return;
    }
    const allSensors = Object.entries(S.sensors).map(([id, rec]) => ({id, ...rec}));
    const types = ['ALL', ...new Set(allSensors.map(s => s.sensor_type || 'Other'))].sort();
    const filtered = allSensors.filter(s => {
      if (wsTypeFilter !== 'ALL' && (s.sensor_type || 'Other') !== wsTypeFilter) return false;
      if (f.q && ![s.id, s.name, s.sensor_type, s.role, s.band, ...(s.mounted_on || [])].join(' ').toLowerCase().includes(f.q)) return false;
      return true;
    }).sort((a, b) => (b.mounted_on?.length || 0) - (a.mounted_on?.length || 0));

    const pages = Math.max(1, Math.ceil(filtered.length / size));
    page = Math.min(page, pages - 1);
    const slice = filtered.slice(page * size, (page + 1) * size);
    $('#count').textContent = `${filtered.length.toLocaleString()} live in-game sensor systems · page ${page + 1} of ${pages}`;

    $('#content').innerHTML = topToggle + (slice.length ? `<div class="sys-grid">${slice.map(s => `
      <article class="sys-card">
        <div class="sys-card-head">
          <div>
            <span class="tag">${esc(s.sensor_type || 'Sensor')}${s.band ? ' · ' + esc(s.band) : ''}</span>
            <h3>${esc(s.name || s.id)}</h3>
            <div class="id">${esc(s.id)}</div>
          </div>
          <span class="pill-tag faction">${esc(s.provider || 'MNO')}</span>
        </div>
        <div class="sys-kv">
          <div><small>Max Range</small><strong>${s.max_range_nmi != null ? s.max_range_nmi + ' nmi' : '—'}</strong></div>
          <div><small>FCR Channels</small><strong>${s.channels != null ? s.channels : '—'}</strong></div>
          <div><small>Detects</small><strong>${esc((s.detects || []).join(', ') || s.role || '—')}</strong></div>
          <div><small>Platforms</small><strong>${(s.mounted_on || []).length} units</strong></div>
        </div>
        ${(s.mounted_on || []).length ? `<div class="chip-list">${s.mounted_on.slice(0, 6).map(u => `<button class="chip" data-jump-unit="${esc(u)}">${esc(u)}</button>`).join('')}${s.mounted_on.length > 6 ? `<button class="chip sensor" data-open-sensor="${esc(s.id)}">+${s.mounted_on.length - 6} more</button>` : ''}</div>` : ''}
      </article>`).join('')}</div>` : '<div class="empty">No sensors match your search.</div>');

    $('#wsFilterGroup').innerHTML = types.slice(0, 8).map(t => `<button class="toggle-btn ${wsTypeFilter === t ? 'active' : ''}" data-wstype="${esc(t)}">${esc(t)}</button>`).join('');
    $('#paging').innerHTML = `<button class="btn" id="prev" ${page === 0 ? 'disabled' : ''}>Previous</button><span class="spread-counter">${page + 1} / ${pages}</span><button class="btn" id="next" ${page === pages - 1 ? 'disabled' : ''}>Next</button>`;
    $('#prev').onclick = () => { page--; render(); window.scrollTo({top: 240, behavior: 'smooth'}); };
    $('#next').onclick = () => { page++; render(); window.scrollTo({top: 240, behavior: 'smooth'}); };
  } else {
    const allWeapons = hasLiveWeapons
      ? Object.entries(S.units).filter(([, r]) => r.folder === 'ammunition').map(([id, r]) => ({id, ...r}))
      : BUILTIN_WEAPONS.map(w => ({id: w.id, name: w.name, max_range_nmi: w.range_real, mach_limit: w.speed_mach, max_speed_kn: w.speed_kn, power: w.power_real, seeker: w.seeker, flight_profile: w.role, provider: w.faction, carried_by: []}));

    const filtered = allWeapons.filter(w => {
      if (f.q && ![w.id, w.name, w.seeker, w.flight_profile, w.provider, ...(w.carried_by || [])].join(' ').toLowerCase().includes(f.q)) return false;
      return true;
    }).sort((a, b) => (b.carried_by?.length || 0) - (a.carried_by?.length || 0) || (b.max_range_nmi || 0) - (a.max_range_nmi || 0));

    const pages = Math.max(1, Math.ceil(filtered.length / size));
    page = Math.min(page, pages - 1);
    const slice = filtered.slice(page * size, (page + 1) * size);
    $('#count').textContent = `${filtered.length.toLocaleString()} in-game weapon definitions · page ${page + 1} of ${pages}`;

    $('#content').innerHTML = topToggle + (slice.length ? `<div class="sys-grid">${slice.map(w => `
      <article class="sys-card">
        <div class="sys-card-head">
          <div>
            <span class="tag">${esc(w.seeker || 'Munition')}${w.hoj ? ' · HOJ' : ''}</span>
            <h3>${esc(w.name || w.id)}</h3>
            <div class="id">${esc(w.id)}</div>
          </div>
          <span class="pill-tag faction">${esc(w.provider || 'MNO')}</span>
        </div>
        <div class="sys-kv">
          <div><small>Range</small><strong>${w.max_range_nmi != null ? w.max_range_nmi + ' nmi' : '—'}</strong></div>
          <div><small>Speed</small><strong>${w.mach_limit != null ? 'M' + w.mach_limit : (w.max_speed_kn != null ? w.max_speed_kn + ' kn' : '—')}</strong></div>
          <div><small>Power / Warhead</small><strong>${w.power != null ? 'P=' + w.power : '—'}</strong></div>
          <div><small>F11 Cost</small><strong>${formatUsd(w.cost_usd)}</strong></div>
        </div>
        ${(w.carried_by || []).length ? `<div class="chip-list">${w.carried_by.slice(0, 6).map(u => `<button class="chip" data-jump-unit="${esc(u)}">${esc(u)}</button>`).join('')}${w.carried_by.length > 6 ? `<button class="chip weapon" data-open-weapon="${esc(w.id)}">+${w.carried_by.length - 6} more</button>` : ''}</div>` : ''}
      </article>`).join('')}</div>` : '<div class="empty">No weapons match your search.</div>');

    $('#paging').innerHTML = `<button class="btn" id="prev" ${page === 0 ? 'disabled' : ''}>Previous</button><span class="spread-counter">${page + 1} / ${pages}</span><button class="btn" id="next" ${page === pages - 1 ? 'disabled' : ''}>Next</button>`;
    $('#prev').onclick = () => { page--; render(); window.scrollTo({top: 240, behavior: 'smooth'}); };
    $('#next').onclick = () => { page++; render(); window.scrollTo({top: 240, behavior: 'smooth'}); };
  }

  bindWsToggles();
  document.querySelectorAll('[data-open-sensor]').forEach(b => b.onclick = () => openSensorModal(b.dataset.openSensor));
  document.querySelectorAll('[data-open-weapon]').forEach(b => b.onclick = () => openWeaponModal(b.dataset.openWeapon));
  document.querySelectorAll('[data-jump-unit]').forEach(b => b.onclick = () => jumpToUnitId(b.dataset.jumpUnit));
}

function bindWsToggles() {
  document.querySelectorAll('[data-wssub]').forEach(b => b.onclick = () => { wsSubtab = b.dataset.wssub; wsTypeFilter = 'ALL'; page = 0; render(); });
  document.querySelectorAll('[data-wstype]').forEach(b => b.onclick = () => { wsTypeFilter = b.dataset.wstype; page = 0; render(); });
}

// ============================================================================
// WEAPON RANGES — CLEAN LIVE SPECS.JS RANGE EXPLORER
// ============================================================================
const FACTION_BLOC_COLORS = {
  'USN / RAN': '#4da3d9',
  'PLAN / PLAAF': '#e05252',
  'Russia / WP': '#e8963e',
  'NATO / EU': '#4ec9a0',
  'Other': '#a685e2'
};

function classifyWeaponFaction(id, provider) {
  const prefix = String(id || '').toLowerCase().split(/[_-]/)[0];
  const blob = `${prefix} ${String(provider || '').toLowerCase()}`;
  if (/^(usn|usaf|usmc|usa|raaf|ran|adf|aus|rnzaf|rnzn)$/.test(prefix)) return 'USN / RAN';
  if (/^(plan|plaaf|pla|plaf|china|cn)$/.test(prefix) || /\b(fujian|type003|china|pla)\b/.test(blob)) return 'PLAN / PLAAF';
  if (/^(ru|rfn|wp|sov|su|vks|ussr)$/.test(prefix) || /\b(redfor|russian|soviet)\b/.test(blob)) return 'Russia / WP';
  if (/^(rn|raf|uk|fr|fra|ger|de|brd|ita|mm|am|ae|spa|sp|rnn|nl|knm|no|hdms|dk|swe|se|fi|eu|nato|mbda|pol|tuaf|tur|gre|leo)$/.test(prefix) || /\b(euromod|royal navy|french|italian)\b/.test(blob)) return 'NATO / EU';
  return 'Other';
}

function classifyWeaponDomain(id, rec) {
  // ICBMs, SLBMs and IRBMs (2,000+ nmi) would flatten every tactical bar on the chart.
  if ((rec.max_range_nmi || 0) >= 2000) return 'Strategic / Ballistic';
  const blob = `${id} ${rec.name || ''} ${rec.seeker || ''} ${rec.flight_profile || ''} ${rec.role || ''}`.toLowerCase();
  if (/\b(torp|mk46|mk48|mk50|mk54|mk44|mu90|stingray|a244|a184|yu-|65-76|53-65|shkval|asroc|rum-139|milas|malafon|subroc|type97|ugst)\b/.test(blob)) return 'Torpedoes & ASW';
  if (/\b(harm|aargm|agm-88|agm_88|shrike|kh-31p|kh31p|yj-91|anti-radiation|sead|arm\b|ld-10|mar-1)\b/.test(blob)) return 'SEAD / ARM';
  if (/\b(aim-|amraam|sidewinder|sparrow|phoenix|meteor|iris|mica|super530|python|derby|pl-10|pl-12|pl-15|pl-17|pl-21|r-27|r-73|r-77|r-37|r-60|jatm|aam-|malice|424|astra|bvraam)\b/.test(blob)) return 'BVR AAM';
  if (/\b(rim-|sm-2|sm2|sm-3|sm3|sm-6|sm6|essm|sea sparrow|seasparrow|ram\b|aster|seawolf|camm|sea ceptor|aspide|patriot|mim-|s-300|s-400|s-500|hq-|hhq-|9m3|9m8|9m9|48n6|40n6|sam\b|barak|shtil|buk|tor\b|buk-|mistral|stinger)\b/.test(blob)) return 'Fleet SAM';
  if (/\b(gbu-|jdam|paveway|jsow|agm-154|stormbreaker|sdb|mk82|mk83|mk84|kab-|fab-|ofab|hellfire|agm-114|agm-179|jagm|brimstone|maverick|agm-65|glide|bomb|rocket|hydra|apkws|ls-6|spice)\b/.test(blob)) return 'Guided Bombs';
  if (/\b(harpoon|agm-84|rgm-84|ugm-84|lrasm|agm-158|jassm|nsm|jsm|exocet|mm40|am39|sm39|otomat|rbs15|marte|penguin|brahmos|storm shadow|scalp|taurus|tomahawk|bgm-109|rgm-109|ugm-109|kalibr|3m14|3m54|onyx|p-800|zircon|3m22|kh-22|kh-32|kh-35|kh-31a|kh-59|kh-101|yj-|cj-10|df-21|df-26|asm-|ssm-|prsm|neptune|bal\b|bastion|cruise|anti-ship|ashm)\b/.test(blob)) return 'Anti-Ship / Cruise';
  if ((rec.max_range_nmi || 0) >= 30) return 'Anti-Ship / Cruise';
  return 'Guided Bombs';
}

let _liveWeaponsCache = null;

function getLiveWeaponsCatalog() {
  if (_liveWeaponsCache) return _liveWeaponsCache;
  const map = new Map();
  if (S && S.units) {
    for (const [wid, rec] of Object.entries(S.units)) {
      if (rec.folder !== 'ammunition') continue;
      const rng = rec.max_range_nmi;
      if (rng == null || rng <= 0) continue;
      // Exclude gun shells, countermeasures, drop tanks, and pods from missile range comparison
      if (rec.ammo_kind && !['missile', 'torpedo', 'bomb', 'rocket'].includes(rec.ammo_kind)) continue;
      if (/cal_\d|30mm|25mm|23mm|20mm|35mm|40mm|57mm|76mm|100mm|127mm|130mm|pgu-|chaff|flare|decoy|smoke|tank_|pod_|pyl_|dummy|shell|bullet/i.test(wid)) continue;
      const parts = splitDisplayTitle(wid, rec.name);
      const shortDisp = shortWeaponLabel(wid, rec.name);
      const mach = rec.mach_limit != null ? rec.mach_limit : (rec.max_speed_kn ? +(rec.max_speed_kn / 661.5).toFixed(2) : null);
      const speedKn = rec.max_speed_kn != null ? rec.max_speed_kn : (mach ? Math.round(mach * 661.5) : null);
      const faction = classifyWeaponFaction(wid, rec.provider);
      const domain = classifyWeaponDomain(wid, rec);
      const dedupeKey = `${normKey(parts.title || shortDisp)}|${Math.round(rng)}|${faction}`;
      const score = (rec.cost_usd ? 4 : 0) + (rec.name ? 3 : 0) + (rec.carried_by?.length || 0) + (speedKn ? 2 : 0);
      const prev = map.get(dedupeKey);
      if (!prev || score > prev._score) {
        map.set(dedupeKey, {
          id: wid,
          name: parts.title || shortDisp,
          fullName: cleanDisplayString(rec.name || wid),
          short: shortDisp,
          range: rng,
          mach: mach || 0.85,
          speedKn: speedKn || 560,
          power: rec.power ?? 20,
          seeker: rec.seeker || '—',
          hoj: Boolean(rec.hoj),
          costUsd: rec.cost_usd ?? null,
          faction,
          domain,
          carriers: rec.carried_by?.length || 0,
          _score: score
        });
      }
    }
  }
  if (!map.size) {
    for (const w of BUILTIN_WEAPONS) {
      map.set(w.id, {
        id: w.id, name: w.name, fullName: w.name, short: shortWeaponLabel(w.id, w.name),
        range: w.range_real, mach: w.speed_mach, speedKn: w.speed_kn, power: w.power_real,
        seeker: w.seeker, hoj: /hoj/i.test(w.seeker), costUsd: null,
        faction: classifyWeaponFaction(w.id, w.faction),
        domain: w.role === 'Naval SAM / VLRAAM' ? 'Fleet SAM' : (w.role === 'Guided Bombs / Tactical' ? 'Guided Bombs' : w.role),
        carriers: 1, _score: 10
      });
    }
  }
  _liveWeaponsCache = [...map.values()].sort((a, b) => b.range - a.range || b.carriers - a.carriers);
  return _liveWeaponsCache;
}

function renderEnvelopesView() {
  const allWeaps = getLiveWeaponsCatalog();
  const factions = ['ALL', 'USN / RAN', 'PLAN / PLAAF', 'Russia / WP', 'NATO / EU', 'Other'];
  const domains = ['ALL', 'Anti-Ship / Cruise', 'Fleet SAM', 'BVR AAM', 'SEAD / ARM', 'Torpedoes & ASW', 'Guided Bombs', 'Strategic / Ballistic'];
  const qLow = envQuery.toLowerCase().trim();

  const filteredWeaps = allWeaps.filter(w => {
    if (envFaction !== 'ALL' && w.faction !== envFaction) return false;
    if (envDomain !== 'ALL' && w.domain !== envDomain) return false;
    if (qLow && !`${w.id} ${w.name} ${w.fullName} ${w.seeker} ${w.faction} ${w.domain}`.toLowerCase().includes(qLow)) return false;
    return true;
  }).sort((a, b) => envSort === 'mach' ? (b.mach - a.mach || b.range - a.range) : (b.range - a.range || b.mach - a.mach));

  let chartSvgHtml = '';
  if (!filteredWeaps.length) {
    chartSvgHtml = '<div class="empty">No live weapons match this filter.</div>';
  } else if (envChartMode === 'bars') {
    const topBars = filteredWeaps.slice(0, 26);
    const maxVal = envSort === 'mach'
      ? Math.max(2, Math.ceil(Math.max(...topBars.map(w => w.mach))))
      : Math.max(25, ...topBars.map(w => w.range));
    const rowH = 32, svgH = 44 + topBars.length * rowH, leftPad = 210, rightPad = 155, chartW = 515;
    const step = envSort === 'mach'
      ? (maxVal > 6 ? 2 : 1)
      : (() => { const raw = maxVal / 8, mag = Math.pow(10, Math.floor(Math.log10(raw))); return [1, 2, 5, 10].map(m => m * mag).find(v => v >= raw); })();
    const ticks = [];
    for (let t = 0; t <= maxVal * 1.02; t += step) ticks.push(t);
    const scaleX = v => leftPad + Math.round((v / maxVal) * chartW);

    const rows = topBars.map((w, i) => {
      const y = 32 + i * rowH;
      const val = envSort === 'mach' ? w.mach : w.range;
      const bw = Math.max(5, Math.round((val / maxVal) * chartW));
      const col = FACTION_BLOC_COLORS[w.faction] || '#a685e2';
      const rightLabel = envSort === 'mach'
        ? `M${w.mach} · ${w.range} nmi`
        : `${w.range} nmi · M${w.mach}`;
      return `<g data-open-weapon="${esc(w.id)}" style="cursor:pointer">
        <line x1="${leftPad}" y1="${y + rowH - 2}" x2="${leftPad + chartW}" y2="${y + rowH - 2}" stroke="#17232e" stroke-width="1"/>
        <text x="${leftPad - 12}" y="${y + 14}" text-anchor="end" fill="#e6eef4" font-size="11.5" font-weight="600" font-family="system-ui,sans-serif">${esc(w.short)}</text>
        <text x="${leftPad - 12}" y="${y + 25}" text-anchor="end" fill="#7f96a9" font-size="9" font-family="ui-monospace,monospace">${esc(w.faction)}${w.carriers ? ` · ${w.carriers} plat.` : ''}</text>
        <rect x="${leftPad}" y="${y + 6}" width="${bw}" height="15" rx="3" fill="${col}" fill-opacity="0.88"/>
        <text x="${leftPad + bw + 9}" y="${y + 17}" fill="#d6e6f0" font-size="10.5" font-family="ui-monospace,monospace">${esc(rightLabel)}</text>
      </g>`;
    }).join('');

    chartSvgHtml = `<div class="svg-stage">
      <svg viewBox="0 0 ${leftPad + chartW + rightPad} ${svgH}" role="img" aria-label="Live weapon range comparison">
        ${ticks.map(t => `<line x1="${scaleX(t)}" y1="22" x2="${scaleX(t)}" y2="${svgH - 8}" stroke="#1c2c3a" stroke-width="1"/>
          <text x="${scaleX(t)}" y="14" text-anchor="middle" fill="#89a8b8" font-size="9.5" font-family="ui-monospace,monospace">${envSort === 'mach' ? 'M' + t : t + ' nmi'}</text>`).join('')}
        ${rows}
      </svg>
    </div>`;
  } else {
    const plotList = filteredWeaps.slice(0, 120);
    // Use 95th percentile cap so a single extreme outlier doesn't squash all other weapons
    const sortedR = plotList.map(w => w.range).sort((a, b) => a - b);
    const p95R = sortedR[Math.min(sortedR.length - 1, Math.floor(sortedR.length * 0.95))] || 300;
    const maxR = Math.max(50, Math.ceil(Math.min(1200, p95R * 1.15) / 50) * 50);
    const maxM = Math.max(4, Math.min(10, Math.ceil(Math.max(...plotList.map(w => Math.min(w.mach, 9.5))))));
    const W = 880, H = 370, padL = 56, padR = 26, padT = 22, padB = 40;
    const pW = W - padL - padR, pH = H - padT - padB;
    const sx = r => padL + (Math.min(r, maxR) / maxR) * pW;
    const sy = m => padT + pH - (Math.min(m, maxM) / maxM) * pH;

    const xSteps = maxR <= 200 ? 50 : (maxR <= 500 ? 100 : 200);
    const xTicks = [];
    for (let x = 0; x <= maxR; x += xSteps) xTicks.push(x);
    const yTicks = [];
    for (let y = 0; y <= maxM; y += (maxM > 6 ? 2 : 1)) yTicks.push(y);

    const labelIds = new Set(
      [...plotList].sort((a, b) => (b.carriers * 2 + b.range * 0.05) - (a.carriers * 2 + a.range * 0.05)).slice(0, 10).map(w => w.id)
    );

    const dots = plotList.map(w => {
      const cx = sx(w.range).toFixed(1);
      const cy = sy(w.mach).toFixed(1);
      const r = Math.max(4.5, Math.min(10, 4 + Math.sqrt(Math.max(1, w.power || 15)) * 0.7)).toFixed(1);
      const col = FACTION_BLOC_COLORS[w.faction] || '#a685e2';
      const lbl = labelIds.has(w.id)
        ? `<text x="${(+cx + +r + 4).toFixed(1)}" y="${(+cy + 3).toFixed(1)}" fill="#d8e6ef" font-size="9.5" font-family="ui-monospace,monospace" pointer-events="none">${esc(w.short)}</text>`
        : '';
      return `<g class="plot-dot" data-open-weapon="${esc(w.id)}" data-tip-name="${esc(w.name)}" data-tip-meta="${esc(`${w.faction} · ${w.domain} · ${w.range} nmi · M${w.mach}`)}" style="cursor:pointer">
        <circle cx="${cx}" cy="${cy}" r="${r}" fill="${col}" fill-opacity="0.76" stroke="#ffffff" stroke-opacity="0.5" stroke-width="1"/>
        ${lbl}
      </g>`;
    }).join('');

    chartSvgHtml = `<div class="plot-wrap">
      <div class="plot-tip" id="plotTip"></div>
      <div class="svg-stage">
        <svg viewBox="0 0 ${W} ${H}" role="img" aria-label="Live Range vs Mach scatter plot">
          ${xTicks.map(t => `<line x1="${sx(t)}" y1="${padT}" x2="${sx(t)}" y2="${H - padB}" stroke="#1c2c3a" stroke-width="1"/>
            <text x="${sx(t)}" y="${H - padB + 16}" text-anchor="middle" fill="#89a8b8" font-size="10" font-family="ui-monospace,monospace">${t} nmi</text>`).join('')}
          ${yTicks.map(t => `<line x1="${padL}" y1="${sy(t)}" x2="${W - padR}" y2="${sy(t)}" stroke="#1c2c3a" stroke-width="1"/>
            <text x="${padL - 8}" y="${sy(t) + 3}" text-anchor="end" fill="#89a8b8" font-size="10" font-family="ui-monospace,monospace">M${t}</text>`).join('')}
          <line x1="${padL}" y1="${sy(1)}" x2="${W - padR}" y2="${sy(1)}" stroke="#4da3d9" stroke-opacity="0.35" stroke-dasharray="4,4"/>
          <text x="${W - padR - 4}" y="${sy(1) - 4}" text-anchor="end" fill="#6b9db8" font-size="9" font-family="ui-monospace,monospace">Mach 1</text>
          <text x="${padL + pW / 2}" y="${H - 6}" text-anchor="middle" fill="#8fa3b5" font-size="10" font-weight="600">MAX LAUNCH RANGE (nmi) · click any weapon to inspect</text>
          ${dots}
        </svg>
      </div>
    </div>`;
  }

  $('#content').innerHTML = `
    <section class="infographic-card">
      <div class="infographic-head">
        <div>
          <div class="eyebrow" style="color:var(--link)">LIVE LOAD-ORDER MUNITIONS · ${filteredWeaps.length.toLocaleString()} MATCHING</div>
          <h2>Weapon Range Comparison</h2>
        </div>
        <div class="toggle-group">
          <button class="toggle-btn ${envChartMode === 'bars' ? 'active' : ''}" data-cmode="bars">Range Bars</button>
          <button class="toggle-btn ${envChartMode === 'scatter' ? 'active' : ''}" data-cmode="scatter">Range vs. Mach</button>
          ${envChartMode === 'bars' ? `
            <button class="toggle-btn ${envSort === 'range' ? 'active' : ''}" data-esort="range">Sort: Range</button>
            <button class="toggle-btn ${envSort === 'mach' ? 'active' : ''}" data-esort="mach">Sort: Mach</button>
          ` : ''}
        </div>
      </div>

      <div class="filter-row">
        <div class="toggle-group">
          ${domains.map(dm => `<button class="toggle-btn ${envDomain === dm ? 'active' : ''}" data-edom="${esc(dm)}">${esc(dm)}</button>`).join('')}
        </div>
        <input type="search" class="explorer-search" id="envSearch" value="${esc(envQuery)}" placeholder="Filter weapons…">
      </div>
      <div class="filter-row" style="margin-bottom:14px">
        <div class="toggle-group">
          ${factions.map(fn => `<button class="toggle-btn ${envFaction === fn ? 'active' : ''}" data-efac="${esc(fn)}">${fn !== 'ALL' ? `<span class="faction-dot" style="background:${FACTION_BLOC_COLORS[fn]}"></span>` : ''}${esc(fn)}</button>`).join('')}
        </div>
        <span class="source">Click any bar or dot to inspect full weapon specs</span>
      </div>
      ${chartSvgHtml}
    </section>
  `;

  document.querySelectorAll('[data-efac]').forEach(b => b.onclick = () => { envFaction = b.dataset.efac; renderEnvelopesView(); });
  document.querySelectorAll('[data-edom]').forEach(b => b.onclick = () => { envDomain = b.dataset.edom; renderEnvelopesView(); });
  document.querySelectorAll('[data-cmode]').forEach(b => b.onclick = () => { envChartMode = b.dataset.cmode; renderEnvelopesView(); });
  document.querySelectorAll('[data-esort]').forEach(b => b.onclick = () => { envSort = b.dataset.esort; renderEnvelopesView(); });
  $('#envSearch').oninput = e => {
    envQuery = e.target.value;
    renderEnvelopesView();
    const el = $('#envSearch');
    if (el) { el.focus(); el.setSelectionRange(el.value.length, el.value.length); }
  };
  document.querySelectorAll('[data-open-weapon]').forEach(el => el.onclick = () => openWeaponModal(el.dataset.openWeapon));

  const tip = $('#plotTip');
  if (tip) {
    document.querySelectorAll('.plot-dot').forEach(dot => {
      dot.addEventListener('mouseenter', () => {
        tip.innerHTML = `<strong>${esc(dot.dataset.tipName)}</strong><br><span style="color:#a7bfd1">${esc(dot.dataset.tipMeta)}</span>`;
        tip.style.display = 'block';
      });
      dot.addEventListener('mousemove', e => {
        let wrap = dot.parentElement;
        while (wrap && !wrap.classList.contains('plot-wrap')) wrap = wrap.parentElement;
        const rect = wrap.getBoundingClientRect();
        tip.style.left = Math.min(rect.width - 250, Math.max(8, e.clientX - rect.left + 12)) + 'px';
        tip.style.top = Math.max(8, e.clientY - rect.top - 52) + 'px';
      });
      dot.addEventListener('mouseleave', () => { tip.style.display = 'none'; });
    });
  }
}

// ============================================================================
// MAIN RENDER DISPATCHER
// ============================================================================
function render() {
  const f = input();
  $('#toolbar').classList.toggle('hide', view === 'envelopes');
  $('#printSpread').classList.toggle('hide', view !== 'book');
  $('#copyLink').classList.toggle('hide', view !== 'book');
  $('#paging').innerHTML = '';

  const notes = {
    book: '',
    weapons_sensors: '',
    envelopes: '',
    photos: '',
    encyclopedia: '',
    units: `${indexMods} Workshop mods + MNO (indexed ${indexDate}).`,
    mods: `${indexMods} Workshop mods + MNO.`,
    systems: 'Exported weapon-mount and sensor sections.'
  };
  const vn = $('#viewnote');
  vn.textContent = notes[view] || '';
  vn.classList.toggle('hide', !notes[view]);

  if (view === 'envelopes') {
    $('#count').textContent = `${getLiveWeaponsCatalog().length.toLocaleString()} live weapons indexed`;
    renderEnvelopesView();
    return;
  }
  if (view === 'weapons_sensors') {
    renderWeaponsSensorsView(f);
    return;
  }
  if (view === 'loadouts') {
    renderMineView(f);
    return;
  }

  let list = [];
  if (view === 'book' || view === 'photos') list = D.assets.filter(a => photoFilter(a, f));
  if (view === 'encyclopedia') list = ENC.filter(u => encFilter(u, f));
  if (view === 'units') list = D.entries.filter(e => entryFilter(e, f));
  if (view === 'systems') list = D.systems.filter(e => entryFilter(e, f));
  if (view === 'mods') list = D.mods.filter(m => (!f.mod || modToken(m) === f.mod) && (!f.q || [m.title, m.id].join(' ').toLowerCase().includes(f.q)) && (!f.cat || m.categories[f.cat]));

  if (view === 'book') {
    $('#count').textContent = `${list.length.toLocaleString()} illustrated spreads`;
    renderBookView(list, f);
    return;
  }

  const pages = Math.max(1, Math.ceil(list.length / size));
  page = Math.min(page, pages - 1);
  const slice = list.slice(page * size, (page + 1) * size);
  $('#count').textContent = `${list.length.toLocaleString()} ${view === 'photos' ? 'photographs' : view === 'encyclopedia' ? 'units' : view === 'mods' ? 'collection mods' : 'records'} · page ${page + 1} of ${pages}`;

  if (!slice.length) {
    $('#content').innerHTML = '<div class="empty">No records match these filters.</div>';
  } else if (view === 'photos') {
    $('#content').innerHTML = '<div class="grid">' + slice.map(a => {
      const m = assetMeta[a.asset_id];
      return `<article class="card">
        <button class="photo" data-photo="${esc(a.asset_id)}" aria-label="View ${esc(a.label)}"><img loading="lazy" src="${esc(a.file)}" alt="${esc(a.label)}"></button>
        <div class="body">
          <span class="tag">${esc(m.subcat)}</span>
          <h2>${esc(a.label)}</h2>
          <p class="enc">${m.units.length ? `<strong>${m.units.length} in-game unit${m.units.length === 1 ? '' : 's'} linked</strong>` : 'Archive reference'}</p>
          <div class="badges"><span>Quality ${esc(a.quality_review?.quality_grade)} · ${esc(a.quality_review?.priority)}</span><span>${esc(a.license)}</span></div>
          <p>${esc(a.reference_note)}</p>
          <div class="card-actions">
            <button class="open" data-book="${esc(a.asset_id)}">Open Spread</button>
            <button class="open secondary" data-photo="${esc(a.asset_id)}">Photo &amp; credit</button>
          </div>
        </div>
      </article>`;
    }).join('') + '</div>';
  } else if (view === 'encyclopedia') {
    $('#content').innerHTML = '<div class="grid">' + slice.map(u => {
      const a = byId[u.asset_id];
      const m = assetMeta[u.asset_id];
      return `<article class="card">
        <button class="photo stripbox" data-photo="${esc(u.asset_id)}" aria-label="View ${esc(u.label)}"><img class="strip" loading="lazy" src="../ui/profiles/${esc(u.unit_id)}.png" data-fallback="${esc(a.file)}" alt="${esc(u.label)} encyclopedia picture"></button>
        <div class="body">
          <span class="tag">${esc(m.subcat)}</span>
          <h2>${esc(u.label)}</h2>
          <div class="id">${esc(u.unit_id)}</div>
          <p class="enc"><strong>${esc(matchText(u))}</strong> · ${esc(a.label)}</p>
          <p>${esc(u.mod)}</p>
          <p class="source">${esc(a.creator)} · ${esc(a.license)}</p>
          <div class="card-actions">
            <button class="open" data-book="${esc(u.asset_id)}">Open Spread</button>
            <button class="open secondary" data-photo="${esc(u.asset_id)}">Photo &amp; credit</button>
          </div>
        </div>
      </article>`;
    }).join('') + '</div>';
  } else if (view === 'units') {
    $('#content').innerHTML = '<div class="grid">' + slice.map(e => {
      const enc = encOf(e), pid = enc ? enc.asset_id : e.asset_id, img = enc ? byId[enc.asset_id].file : e.image_file;
      return `<article class="card">
        ${pid ? `<button class="photo" data-photo="${esc(pid)}" data-entry="${esc(e.entry_id)}" aria-label="View ${esc(e.label)}"><img loading="lazy" src="${esc(img)}" alt="${esc(byId[pid]?.label || e.label)}"></button>` : `<div class="missing">${e.mapping_status === 'photo_gap' ? 'Photo still needed' : 'Configuration / equipment record'}</div>`}
        <div class="body">
          <span class="tag">${esc(pid ? assetMeta[pid].subcat : e.category)}</span>
          <h2>${esc(e.label)}</h2>
          <div class="id">${esc(e.unit_id)}</div>
          ${enc ? `<p class="enc"><strong>In the encyclopedia:</strong> ${esc(matchText(enc))}</p>` : ''}
          <p><strong>${esc(titleStatus(e.mapping_status))}</strong> · ${esc(e.mod_title)}</p>
          ${e.is_winning_copy ? '<p><strong>Loaded in game</strong></p>' : `<p>Overridden: the game loads ${esc(e.winning_source)}</p>`}
          ${pid ? `<div class="card-actions"><button class="open" data-book="${esc(pid)}">Open Spread</button><button class="open secondary" data-photo="${esc(pid)}" data-entry="${esc(e.entry_id)}">Inspect</button></div>` : ''}
        </div>
      </article>`;
    }).join('') + '</div>';
  } else if (view === 'mods') {
    $('#content').innerHTML = '<div class="grid">' + slice.map(m => `<article class="card"><div class="body">
      <span class="tag">Workshop ${esc(m.id === 'MNO' ? '3849057685' : m.id)}</span>
      <h2>${esc(m.title)}</h2>
      <div class="countbar"><i style="width:${m.definition_count ? Math.round(100 * m.photo_mapped_definitions / m.definition_count) : 0}%"></i></div>
      <p><strong>${m.photo_mapped_definitions} / ${m.definition_count}</strong> supplied definitions with photo references</p>
      <p>${m.winning_definition_count} winning copies · ${m.system_count} system sections</p>
      <p>${esc(Object.entries(m.categories).map(([k, n]) => k + ': ' + n).join(' · '))}</p>
      <div class="card-actions">
        <button class="open" data-mod="${esc(modToken(m))}">Browse entries</button>
        <a class="btn" href="${esc(m.url)}" target="_blank" rel="noopener">Workshop ↗</a>
      </div>
    </div></article>`).join('') + '</div>';
  } else {
    $('#content').innerHTML = '<div class="tablewrap"><table class="data-table"><thead><tr><th>Hardware reference</th><th>System ID</th><th>Type</th><th>Source mod</th><th>Image status</th></tr></thead><tbody>' +
      slice.map(e => `<tr><td>${e.asset_id ? `<button class="photo" style="width:100px;height:68px" data-photo="${esc(e.asset_id)}" data-entry="${esc(e.entry_id)}"><img loading="lazy" src="${esc(e.image_file)}" alt="${esc(byId[e.asset_id]?.label || '')}"></button>` : '—'}</td><td class="code">${esc(e.unit_id)}</td><td>${esc(e.system_type)}</td><td>${esc(e.mod_title)}</td><td>${esc(e.mapping_note)}</td></tr>`).join('') +
      '</tbody></table></div>';
  }

  document.querySelectorAll('img[data-fallback]').forEach(img => img.addEventListener('error', () => { img.src = img.dataset.fallback; }, {once: true}));
  $('#paging').innerHTML = `<button class="btn" id="prev" ${page === 0 ? 'disabled' : ''}>Previous</button><span class="spread-counter">${page + 1} / ${pages}</span><button class="btn" id="next" ${page === pages - 1 ? 'disabled' : ''}>Next</button>`;
  $('#prev').onclick = () => { page--; render(); window.scrollTo({top: 260, behavior: 'smooth'}); };
  $('#next').onclick = () => { page++; render(); window.scrollTo({top: 260, behavior: 'smooth'}); };
  document.querySelectorAll('[data-photo]').forEach(b => b.onclick = () => openPhoto(b.dataset.photo, b.dataset.entry));
  document.querySelectorAll('[data-book]').forEach(b => b.onclick = () => jumpToBookAsset(b.dataset.book));
  document.querySelectorAll('[data-mod]').forEach(b => b.onclick = () => { $('#mod').value = b.dataset.mod; $('#search').value = ''; setView('units'); });
}

function setView(v) {
  view = v;
  page = 0;
  document.querySelectorAll('nav.mainnav button').forEach(b => b.classList.toggle('active', b.dataset.view === v));
  $('#status').disabled = v === 'mods' || v === 'systems' || v === 'envelopes' || v === 'weapons_sensors' || v === 'loadouts';
  render();
}

function handleHashRoute() {
  const hash = window.location.hash.replace(/^#/, '');
  if (!hash) return false;
  const params = new URLSearchParams(hash);
  if (params.get('asset') && byId[params.get('asset')]) { jumpToBookAsset(params.get('asset')); return true; }
  if (params.get('unit')) { jumpToUnitId(params.get('unit')); return true; }
  if (params.get('sensor')) { setView('weapons_sensors'); openSensorModal(params.get('sensor')); return true; }
  if (params.get('weapon')) { setView('weapons_sensors'); wsSubtab = 'weapons'; render(); openWeaponModal(params.get('weapon')); return true; }
  return false;
}

document.querySelectorAll('nav.mainnav button').forEach(b => b.onclick = () => setView(b.dataset.view));
$('#category').addEventListener('change', () => {
  refreshSubcatDropdown($('#category').value);
  page = 0; spreadIndex = 0;
  render();
});
for (const name of ['search', 'subcat', 'mod', 'status']) {
  $('#' + name).addEventListener(name === 'search' ? 'input' : 'change', () => { page = 0; spreadIndex = 0; render(); });
}
$('#reset').onclick = () => {
  for (const s of ['search', 'category', 'subcat', 'mod', 'status']) $('#' + s).value = '';
  refreshSubcatDropdown('');
  page = 0; spreadIndex = 0;
  render();
};
$('#printSpread').onclick = () => { if (current) printSheet(current()); };
// The game writes the file again when it brings this page to the front.
const sameMine = () => JSON.stringify(MINE);
window.addEventListener('focus', () => { const was = sameMine(); fetchMine(() => { if (sameMine() !== was && ['book', 'loadouts'].includes(view) && !$('#detail').open && !document.body.classList.contains('sheet-on')) render(); }); });
$('#copyLink').onclick = () => {
  const list = D.assets.filter(a => photoFilter(a, input()));
  const cur = list[spreadIndex];
  if (!cur) return;
  const url = location.href.split('#')[0] + '#asset=' + encodeURIComponent(cur.asset_id);
  navigator.clipboard?.writeText(url);
  $('#copyLink').textContent = 'Copied Link ✓';
  setTimeout(() => { $('#copyLink').textContent = 'Copy Link'; }, 1400);
};
$('#close').onclick = () => $('#detail').close();
$('#detail').addEventListener('click', e => { if (e.target === $('#detail')) $('#detail').close(); });
window.addEventListener('hashchange', handleHashRoute);

document.addEventListener('keydown', e => {
  if (view !== 'book' || $('#detail').open || ['INPUT', 'SELECT', 'TEXTAREA'].includes(document.activeElement?.tagName)) return;
  if (e.key === 'ArrowLeft') { const b = $('#prevSpread'); if (b && !b.disabled) b.click(); }
  if (e.key === 'ArrowRight') { const b = $('#nextSpread'); if (b && !b.disabled) b.click(); }
});


// Theme toggle (Dark mode default; persists in localStorage)
(function initTheme(){
  const btn = $('#themeToggle');
  if (!btn) return;
  const apply = mode => {
    if (mode === 'light') {
      document.documentElement.setAttribute('data-theme', 'light');
      btn.textContent = '☾ Dark';
    } else {
      document.documentElement.removeAttribute('data-theme');
      btn.textContent = '☀ Light';
    }
  };
  let saved = 'dark';
  try { saved = localStorage.getItem('mno_gallery_theme') || 'dark'; } catch {}
  apply(saved);
  btn.onclick = () => {
    const next = document.documentElement.getAttribute('data-theme') === 'light' ? 'dark' : 'light';
    apply(next);
    try { localStorage.setItem('mno_gallery_theme', next); } catch {}
  };
})();

try {
  if (!handleHashRoute()) render();
  fetchMine(() => { if (MINE.length && ['book', 'loadouts'].includes(view) && !document.body.classList.contains('sheet-on')) render(); });
} catch (err) {
  console.error(err);
  const c = document.querySelector('#content');
  if (c) c.innerHTML = '<div class="empty"><strong>Gallery script error:</strong><br><code>' + esc(err && err.stack || err) + '</code></div>';
}
})();
