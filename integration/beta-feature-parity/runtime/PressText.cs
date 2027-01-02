namespace Sest.RuntimeFixes;

// The newspapers of Global Command Operations, in the form Dynamic Campaign Mod
// reads (its events/newspapers.json): MNO's own papers and words, set in 2028 and
// written so that they fit whichever nations stand on a side. The picture groups,
// kinds of ships and press names of places stay DCM's. WorldPress.cs puts them in.
internal static class PressText
{
    internal const string BluePaper = "The Allied Watch", RedPaper = "Fleet and Shore";

    internal const string Json = """
{
 "newsPacing": {"perDay": 1, "goodGapDays": 3},
 "papers": [
  {"name": "The Allied Watch", "motto": "News for those who serve and those who wait", "voice": "wire", "dateLine": "{weekday}, {month} {day}, {year} | No. {n} | Print edition, free to all units", "dateFormat": "MMMM d", "hqCity": "ALLIED HEADQUARTERS",
   "words": {"ourForces": "Allied forces", "enemyForces": "enemy forces", "navy": "Allied navies", "chief": "Chief of Naval Operations", "neutral": "the Red Cross", "logistics": "Fleet logistics office"}},
  {"name": "Fleet and Shore", "motto": "The newspaper of the armed forces", "subline": "Issued daily to ships, bases and garrisons", "mastheadColour": "#7A1F1A", "voice": "communique", "dateLine": "{weekday}, {day} {month} {year} · No. {n} ({total})", "dateFormat": "d MMMM", "hqCity": "JOINT HEADQUARTERS", "totalStart": 3200,
   "words": {"fleet": "joint fleet", "Slogan": "In the face of every threat", "chief": "Main Naval Staff", "neutral": "the Red Cross", "logistics": "Fleet supply directorate"}}
 ],
 "navies": {
  "US": {"name": "U.S. Navy", "prefix": "USS"}, "UK": {"name": "Royal Navy", "prefix": "HMS"}, "Japan": {"name": "Japan Maritime Self-Defense Force", "prefix": "JS"}, "Australia": {"name": "Royal Australian Navy", "prefix": "HMAS"},
  "Canada": {"name": "Royal Canadian Navy", "prefix": "HMCS"}, "NewZealand": {"name": "Royal New Zealand Navy", "prefix": "HMNZS"}, "India": {"name": "Indian Navy", "prefix": "INS"}, "Singapore": {"name": "Republic of Singapore Navy", "prefix": "RSS"},
  "Germany": {"name": "German Navy"}, "France": {"name": "French Navy"}, "Italy": {"name": "Italian Navy"}, "Spain": {"name": "Spanish Navy"}, "Netherlands": {"name": "Royal Netherlands Navy", "prefix": "HNLMS"}, "Norway": {"name": "Royal Norwegian Navy", "prefix": "HNoMS"}, "Denmark": {"name": "Royal Danish Navy", "prefix": "HDMS"}, "Sweden": {"name": "Swedish Navy", "prefix": "HSwMS"},
  "South_Korea": {"name": "Republic of Korea Navy", "prefix": "ROKS"}, "RoC": {"name": "Republic of China Navy", "prefix": "ROCS"}, "Russia": {"name": "Russian Navy"}, "China": {"name": "Chinese Navy"}, "North_Korea": {"name": "North Korean Navy"}, "Iran": {"name": "Iranian Navy"}
 },
 "stories": [
  {"id": "war_breaks_out", "title": "War breaks out", "news": "always", "maxPerWar": 1, "pictures": ["navy/ours", "carrier/ours", "air/ours"], "versions": [
   {"voice": "wire", "headline": "WAR", "deck": "Fighting at sea and in the air on several oceans", "standfirst": "Every ship and squadron is on a war footing. Little is known yet about the first hours.", "fileCaption": "{ourForces} before the outbreak. File photo.",
    "body": ["{HQCITY}, {date}. The war that governments spent the year trying to avoid has begun. {ourForces} were in action at sea and in the air today, a spokesperson confirmed, and every ship fit to sail has been ordered out of harbour.",
     "The spokesperson would not say where the first shots were fired, or what was lost. Satellite services and undersea cables were reported disturbed in several regions, and airlines turned back flights over the affected seas.",
     "\"What we know for certain we will tell you. What we only think we know, we will not,\" the spokesperson said.",
     "Shipping companies were told to hold their vessels in port or to sail only in convoy. Families of those serving are asked not to post the movements of ships and units.",
     "What the war means for shipping: page 2."]},
   {"voice": "communique", "headline": "WE ARE DEFENDING OURSELVES", "deck": "Statement of the joint headquarters", "standfirst": "The armed forces have been ordered to answer the attack.", "fileCaption": "Crews at their stations. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: today our forces were attacked and have answered with fire. The warnings given to the other side over many months were not heeded.",
     "The ships of the {fleet} are at sea. Air defence and coastal missile units are at full readiness. Reserves are reporting as planned.",
     "Citizens are asked to keep calm, to follow the instructions of the authorities and to pass on no pictures of troop movements. {Slogan}, the armed forces will do what they were raised to do."]}]},
  {"id": "enemy_capital_ship_sunk", "title": "An enemy capital ship is sunk", "news": "good", "maxPerWar": 2, "weight": 20, "pictures": ["navy/enemy"], "versions": [
   {"voice": "wire", "headline": "{ENEMYADJ} {KINDSHORT} SUNK", "deck": "{class} class ship lost in the {sea}", "standfirst": "Imagery backs the claim, officials say. The other side has not commented.", "photo": "{photo}", "caption": "{A} {enemyAdj} {kind} of the {class} class. File photo.", "fileCaption": "{A} {enemyAdj} warship. File photo.",
    "body": ["{HQCITY}, {date}. {ourForces} have sunk {a} {enemyAdj} {kind} of the {class} class in the {sea}, officials said on the {dayOrdinal} day of the war.",
     "The ship was hit several times, burned and went down, according to the account given here. Satellite pictures taken afterwards were said to show an oil slick and life rafts. This newspaper could not check them independently.",
     "It is the {sunkOrdinal} major warship the other side is known to have lost. Nothing was said about our own losses in the action; next of kin are told first.",
     "\"Nobody is celebrating. There were hundreds of people aboard,\" an officer said.",
     "The ship and her class: page 2."]},
   {"voice": "communique", "headline": "ENEMY {KINDSHORT} DESTROYED", "deck": "A heavy blow in the {sea}", "standfirst": "{Sailors} have sunk a major warship of the enemy.", "photo": "{photo}", "caption": "An enemy {kind} of the {class} class. Archive picture.", "fileCaption": "Enemy warships. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: on the {dayOrdinal} day of the fighting {sailors} found and destroyed in the {sea} an enemy {kind} of the {class} class.",
     "It is the {sunkOrdinal} major warship the enemy has lost. The units that took part have been named in orders and their crews will be decorated.",
     "The enemy came into waters he had been warned to leave. The fleet continues its task."]}]},
  {"id": "our_capital_ship_lost", "title": "A capital ship of ours is lost", "news": "bad", "weight": 20, "pictures": ["navy/ours", "burning ship/ours"], "versions": [
   {"voice": "wire", "headline": "{KINDSHORT} {SHIP} LOST", "deck": "Search for survivors goes on in the {sea}", "standfirst": "The {shipNavy} confirms the loss. How many were saved is not yet known.", "photo": "{photo}", "caption": "The {ship}. File photo.", "classPhoto": "{classPhoto}", "classCaption": "A ship of the same class as the {ship}. File photo.", "fileCaption": "Ships of the {shipNavy}. File photo.",
    "body": ["{HQCITY}, {date}. The {classKind} {shipFull} has been sunk by {enemyForces} in the {sea}, the {shipNavy} said on the {dayOrdinal} day of the war.",
     "Ships and helicopters are searching for the crew, by night with infrared cameras. A number of survivors has been picked up; how many, the navy would not say before the families have been told.",
     "\"She was hit, her people fought the fires for hours, and then they had to leave her,\" a spokesperson said.",
     "The {ship} is the {lostOrdinal} major Allied warship lost since the war began. A telephone line for relatives is open day and night.",
     "The {ship} and her crew: page 2."]},
   {"voice": "communique", "headline": "THE {SHIP} FOUGHT TO THE END", "deck": "The fleet honours her crew", "standfirst": "The ship was lost in battle with a stronger enemy.", "photo": "{photo}", "caption": "The {kind} {ship}. Archive picture.", "classPhoto": "{classPhoto}", "classCaption": "A {kind} of the same class as the {ship}. Archive picture.", "fileCaption": "Ships of the {fleet}. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: on the {dayOrdinal} day of the fighting the {kind} {ship} was lost in battle in the {sea}.",
     "Her crew kept her guns and missiles in action until the last. Ships and aircraft are bringing in the survivors. The families of the crew are being looked after.",
     "Her place in the line has been taken. The {fleet} continues its task."]}]},
  {"id": "our_base_falls", "title": "A key base of ours falls", "news": "bad", "weight": 50, "pictures": ["fire and ruins/ours", "armour/enemy"], "versions": [
   {"voice": "wire", "headline": "{BASE} FALLS", "deck": "Enemy troops hold the base", "standfirst": "Contact with the garrison has been lost.", "fileCaption": "Fighting ashore. File photo.",
    "body": ["{HQCITY}, {date}. {base}, one of the principal bases of {ourForces} in the {sea}, is in the hands of {enemyForces}. Headquarters confirmed the loss on the {dayOrdinal} day of the war.",
     "The last message from the garrison came in this morning. What has become of the people there is not known. Equipment that could not be flown out was destroyed, officials said.",
     "It is the {basesLostOrdinal} principal base lost since the war began. Ships and aircraft that used it have been sent elsewhere, which means longer flights and fewer of them.",
     "\"It hurts us, and we intend to go back,\" a spokesperson said.",
     "A map of the area: page 2."]},
   {"voice": "communique", "headline": "HEAVY FIGHTING AT {BASE}", "deck": "The garrison has been withdrawn", "standfirst": "The defenders held out as long as they could be supplied.", "fileCaption": "Fighting ashore. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: on the {dayOrdinal} day of the fighting our troops left {base} after hard fighting.",
     "Stores and installations were made useless to the enemy. He paid a high price for the place.",
     "{Slogan}, the {fleet} keeps its strength and continues its task in the {sea}. What was given up will be taken back."]}]},
  {"id": "landing_takes_base", "title": "Our landing takes a key base", "news": "good", "weight": 50, "pictures": ["landing/ours", "infantry/ours"], "versions": [
   {"voice": "wire", "headline": "ALLIES TAKE {BASE}", "deck": "Landing force holds the base", "standfirst": "Organized resistance has ended, headquarters says.", "fileCaption": "Allied troops. File photo.",
    "body": ["{HQCITY}, {date}. {ourForces} have landed at {base} and taken the base from its {enemyAdj} garrison, headquarters said on the {dayOrdinal} day of the war.",
     "Drones and helicopters went in first, then the landing craft. By evening the runway and the quays were in Allied hands and engineers were clearing mines.",
     "It is the {basesTakenOrdinal} enemy base captured since the war began. Casualties on both sides were not given.",
     "\"Getting there was the plan. Staying there is the work,\" an officer with the force said.",
     "How the landing went, hour by hour: page 2."]},
   {"voice": "communique", "headline": "{BASE} IS OURS", "deck": "Landing from the sea succeeds", "standfirst": "Troops put ashore by the {fleet} have taken the base.", "fileCaption": "The landing force. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: on the {dayOrdinal} day of the fighting troops landed by the {fleet} took {base}. The enemy garrison has ceased resistance.",
     "Ships, aircraft and troops worked together as they had trained to. Order has been restored in the area and the population is being supplied.",
     "{Slogan}, those who took part have shown what they can do. Decorations will follow."]}]},
  {"id": "capital_city_falls", "title": "A capital city is lost", "news": "bad", "weight": 8, "pictures": ["armour/enemy", "infantry/enemy", "fire and ruins/ours"], "versions": [
   {"voice": "wire", "headline": "{CITY} FALLS", "deck": "Enemy troops in the capital", "standfirst": "The government has moved. Fighting goes on outside the city.", "fileCaption": "The war on land. File photo.",
    "body": ["{HQCITY}, {date}. {city} has fallen. {enemyForces} entered the centre of the capital on the {dayOrdinal} day of the war, Allied officials said, and Allied troops have drawn back to positions outside it.",
     "The government left the city earlier and is working from another place. Mobile networks in the capital are down, and people who stayed behind could not be reached.",
     "It is the {citiesLostOrdinal} Allied capital lost since the war began. {navy} said operations at sea continue as before.",
     "\"There is nothing good to say about today,\" a spokesperson said. \"There will be other days.\"",
     "What is known about the city: page 2."]},
   {"voice": "communique", "headline": "NEW POSITIONS NEAR {CITY}", "deck": "The city has been given up", "standfirst": "Our troops continue the fight on better ground.", "fileCaption": "Fighting on land. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: on the {dayOrdinal} day of the fighting our troops left {city} to spare the population and took up prepared positions.",
     "The enemy has gained ruins and a long supply line. Fresh units are on their way to the front.",
     "At sea the {fleet} keeps up its attacks on the routes that feed his army."]}]},
  {"id": "capital_city_taken", "title": "An enemy capital is taken", "news": "good", "weight": 8, "pictures": ["armour/ours", "infantry/ours", "fire and ruins/ours"], "versions": [
   {"voice": "wire", "headline": "ALLIED TROOPS IN {CITY}", "deck": "Enemy capital taken", "standfirst": "Organized resistance in the city has ended, officials say.", "fileCaption": "The war on land. File photo.",
    "body": ["{HQCITY}, {date}. {ourForces} are in control of {city}, officials said on the {dayOrdinal} day of the war. It is the {citiesTakenOrdinal} enemy capital taken.",
     "Troops moved in from several sides and met less resistance than expected. Engineers are working on water and electricity, and aid convoys have been asked for.",
     "There was no comment from the {enemyAdj} side. {navy} pointed out that the sea lanes still have to be kept open and that the war is not over.",
     "\"Being here is one thing. Being welcome is another,\" an officer in the city said.",
     "Pictures from the city: page 2."]},
   {"voice": "communique", "headline": "{CITY} TAKEN", "deck": "The enemy capital is in our hands", "standfirst": "Resistance in the city has ended.", "fileCaption": "The advance on land. Archive picture.",
    "body": ["{HQCITY}, {date}. The joint headquarters announces: on the {dayOrdinal} day of the fighting our troops took {city}. The enemy's losses are heavy.",
     "Military police keep order in the city. Shops and hospitals are open.",
     "The {fleet} congratulates the troops on land. Its attacks on the enemy's sea routes prepared this success, and they go on."]}]}
 ]
}
""";
}
