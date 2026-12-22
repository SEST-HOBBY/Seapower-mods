"""The story screens: the tasking that opens the campaign, the pages between
the missions and the signal that closes it. The builder takes EVENTS[0] as
the prologue and EVENTS[-1] as the epilogue and hangs the rest before the
mission each names in `before`.

Task Group 331, its commander, every named merchant, trawler and coastguard
ship, the sinking of KV Barentshav and the 2028 operations of every real
ship class and base here are fiction. Northwood is the real NATO Maritime
Command and Royal Navy headquarters; Banak, Andoya and Evenes are real
Norwegian air stations. Svalbard's status is the real one: the 1920 treaty
forbids naval bases and fortifications there.
"""

EVENTS = [
    dict(file="00_tasking", form="signal",
         title="The Bear Gap\\n12 October 2028",
         sub="Tasking signal from Northwood",
         header=[("FROM:", "COMMANDER TASK FORCE 331, NORTHWOOD"),
                 ("TO:", "COMMANDER TASK GROUP 331.1"),
                 ("DTG:", "122200Z OCT 28"), ("PREC:", "FLASH"),
                 ("SUBJ:", "LOSS OF KV BARENTSHAV - BARRIER PATROL")],
         body=[
             "1. KV BARENTSHAV WAS TORPEDOED AT 121540Z, 40 NM SOUTH OF BEAR ISLAND, "
             "INSIDE THE ZONE RUSSIA DECLARED CLOSED ON THE NINTH. 31 SURVIVORS.", "",
             "2. NO UNITED STATES SHIP IS AVAILABLE NORTH OF THE GAP. THE SECOND "
             "FLEET'S READY FORCES SAILED FOR THE PACIFIC IN SEPTEMBER.", "",
             "3. TASK GROUP 331.1 WILL HOLD THE LINE NORTH CAPE - BEAR ISLAND. FIND "
             "AND SINK THE SUBMARINE. RUSSIAN SURFACE SHIPS AND AIRCRAFT ARE NOT TO "
             "BE ENGAGED UNLESS THEY FIRE.", "",
             "4. ONE TANKER IS ALLOCATED. THE GROUP REARMS FROM HER AND FROM NOWHERE "
             "ELSE NORTH OF BODO.", "",
             "ACKNOWLEDGE."],
         note_label="COMMANDER'S NOTE",
         note="Every Northern Fleet boat bound for the Atlantic crosses this line. "
              "So does everything we send the other way."),

    dict(file="01_cable", before="Cable Ground",
         title="The cable\\n20 October 2028",
         sub="Svalbard loses one of its two links to the mainland",
         dateline="20 OCTOBER 2028  |  LONGYEARBYEN",
         headline="SVALBARD CABLE CUT AS RUSSIAN 'RESEARCH' SHIP WORKS OFFSHORE",
         body=[
             "One of the two undersea cables that carry Svalbard's communications to the "
             "mainland stopped working on Thursday night. The operator says the fault is "
             "in deep water west of Isfjorden and that a repair ship has sailed from "
             "Tromso.",
             "A Russian research vessel has been working over the cable route for a week,"
             " with two trawlers in company that have not been seen to fish. Norway's "
             "foreign ministry said the 1920 treaty gives no state the right to interfere "
             "with the islands' links.",
             "A Danish frigate and a Dutch destroyer joined the NATO task group south of "
             "Bear Island on Wednesday."]),

    dict(file="02_coast", before="The Coast Road", form="signal",
         title="The reinforcement\\n27 October 2028",
         sub="Signal from Northwood",
         header=[("FROM:", "COMMANDER TASK FORCE 331, NORTHWOOD"),
                 ("TO:", "COMMANDER TASK GROUP 331.1"),
                 ("DTG:", "271800Z OCT 28"), ("PREC:", "IMMEDIATE"),
                 ("SUBJ:", "REINFORCEMENT CONVOY - FINNMARK")],
         body=[
             "1. THREE SHIPS WITH THE EQUIPMENT OF A BRIGADE FOR FINNMARK SAIL FROM "
             "TROMSO FOR HAMMERFEST ON THE TWENTY-EIGHTH BY THE OUTER LEAD.", "",
             "2. A SUBMARINE WAS HEARD OFF SOROYA ON THE TWENTY-SIXTH. NAVAL AVIATION "
             "FLEW AN ANTI-SHIP PROFILE AGAINST THE COAST ON THE TWENTY-FIFTH AND "
             "TURNED AWAY AT 100 NM.", "",
             "3. BRING THE CONVOY IN. YOUR TANKER WILL MEET YOU OFF TROMSO BEFORE "
             "YOU SAIL.", "",
             "ACKNOWLEDGE."],
         note_label="COMMANDER'S NOTE",
         note="If the aircraft come this time they will not turn away. Typhoons are "
              "at Evenes and Banak from today."),

    dict(file="03_trail", before="Under the Gap", form="intsum",
         title="The boat nobody heard\\n3 November 2028",
         sub="Intelligence summary",
         org="Commander Task Force 331, Northwood", ref="INTSUM 28-044",
         date="3 November 2028", subject="Yasen-M sailing from Zapadnaya Litsa",
         marking="SECRET  //  REL NATO",
         body=[
             "1. A Yasen-M class submarine left Zapadnaya Litsa on the night of the "
             "first. She has not been heard since she dived.",
             "2. Assess she is bound for the Atlantic by the western side of the gap, "
             "under the convoy route, and that an intelligence ship ahead of her is "
             "reporting the group's position.",
             "3. HMS ANSON is on the line. She will be detached to trail the boat "
             "through the gap and classify her, unseen.",
             "4. A submarine that has been trailed through the gap can be found again "
             "south of it. One that has not cannot."],
         note="Anson fires nothing. What she brings back is the boat's signature."),

    dict(file="04_bastion", before="The Bastion's Edge", form="signal",
         title="They are coming out\\n10 November 2028",
         sub="Signal from Northwood",
         header=[("FROM:", "COMMANDER TASK FORCE 331, NORTHWOOD"),
                 ("TO:", "COMMANDER TASK GROUP 331.1"),
                 ("DTG:", "100400Z NOV 28"), ("PREC:", "FLASH"),
                 ("SUBJ:", "NORTHERN FLEET SURFACE GROUP")],
         body=[
             "1. A SURFACE ACTION GROUP SAILED FROM SEVEROMORSK AT 092100Z: TWO "
             "GORSHKOV-CLASS FRIGATES, ONE UDALOY, ONE SOVREMENNY. COURSE WEST.", "",
             "2. RUSSIA HAS ANNOUNCED THAT NATO WARSHIPS EAST OF 24 EAST WILL BE "
             "'REMOVED'.", "",
             "3. YOUR TANKER IS WITH YOU. REARM. HOLD THE LINE. IF THE GROUP FIRES, "
             "SINK IT.", "",
             "ACKNOWLEDGE."],
         note_label="COMMANDER'S NOTE",
         note="They have the range on us with Zircon and Oniks. We have the "
              "Poseidons, the Typhoons and the dark."),

    dict(file="05_north_cape", before="North Cape",
         title="The long night\\n17 November 2028",
         sub="The sun will not rise at the North Cape again until January",
         dateline="17 NOVEMBER 2028  |  HAMMERFEST",
         headline="RUSSIAN BATTLECRUISER SAILS AS POLAR NIGHT BEGINS",
         body=[
             "The battlecruiser Admiral Nakhimov left the Kola Inlet on Thursday with a "
             "destroyer and two frigates, Norwegian officials said. It is the first time "
             "she has been to sea since the fighting south of Bear Island began.",
             "The NATO task group that has held the gap for five weeks is north of the "
             "North Cape. Its tanker left Tromso on Wednesday.",
             "In December 1943 a British force sank the battleship Scharnhorst in the "
             "same water, in the same darkness."]),

    dict(file="99_line_held", form="signal",
         title="The line held\\n21 November 2028",
         sub="Signal from Northwood",
         header=[("FROM:", "COMMANDER TASK FORCE 331, NORTHWOOD"),
                 ("TO:", "COMMANDER TASK GROUP 331.1"),
                 ("DTG:", "210900Z NOV 28"), ("PREC:", "PRIORITY"),
                 ("SUBJ:", "CEASEFIRE - NORTHERN WATERS")],
         body=[
             "1. A CEASEFIRE IN NORTHERN WATERS TOOK EFFECT AT 210600Z. RUSSIA HAS "
             "WITHDRAWN ITS NAVIGATION ZONE WEST OF 32 EAST.", "",
             "2. THE REPAIR SHIP IS BACK OVER THE SVALBARD CABLE. THE FIRST CONVOY "
             "FOR HAMMERFEST WITHOUT AN ESCORT SAILED THIS MORNING.", "",
             "3. TASK GROUP 331.1 WILL REMAIN ON THE LINE UNTIL RELIEVED. REPORT THE "
             "STATE OF THE SHIPS BY 1200.", "",
             "WELL DONE."],
         note_label="COMMANDER'S NOTE",
         note="We held it with one tanker and no carrier. That goes in the report."),
]
