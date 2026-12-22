# SEST Aerial Refuelling

Realistic air-to-air refuelling data for MNO. The owner asked on 19 Dec 2026 for realism, with receivers
coming up to the tanker to refuel.

Sea Power 0.9.3 (build 261216) already flies the procedure: receivers wait in echelon on the tanker's wing,
move to pre-contact 15 m astern, close at walking pace, connect, take fuel at the tanker's rate, then slide
out and re-form on the other wing, and break away if the tanker is threatened. What made it look and play
wrong in MNO was the data the mods supply. This pack fixes that data; it changes no game code.

Write-up (how real refuelling works, how the game models it, the audit, the plan):
https://claude.ai/artifact/Tpbb31Wg4NSg1fyKLqg2vq

## What it changes

- **Tankers** (`tankers.py`): the KC-46A (boom, WARP pods), KC-10A Extender, KC-135, every A330 MRTT and
  KC-30A, the A400M tankers, KC-130J/T, Il-78, YY-20A and Y-20B, MQ-25A and the Super Hornet buddy store.
  - transfer rates and speed bands from published figures;
  - hose exits and basket positions taken from the pods and stowed baskets the models carry, so hoses
    leave the pods and the receiver plugs in where the basket is drawn;
  - boom contact points from the measured boom of each model, lowered to the game's 30 degrees;
  - fuel to give from the tanker's own tanks with a reserve to get home, instead of nothing (KC-46,
    KC-10A), 13 t (MRTTs, A400Ms) or a spare tank stacked on top of a full load (KC-135, Il-78, YY-20A).
- **Moving booms**: the game animates a boom only on a submodel named `Boom` (telescoping
  `Boom_Extension`). The MRTT, KC-46, KC-10A and KC-135 mods name theirs otherwise, so the stub points the
  submodel list at a `Boom` copy of the author's own section. Booms modelled sloping up get an empty
  `Boom_Axis` child at the measured tip, because the game swings a boom along its farthest child.
- **Receivers** (`receivers.tsv`): about 100 aircraft that carry a probe or receptacle but could not
  receive (F-16 exports, F-15E SE, B-52, B-2, F-117, E-3, RC-135, P-8A, A-10, F-2, KC-10A, KC-46A,
  AC-130J, Su-30/33/35/57, Su-24M, MiG-31K, MiG-35, Tu-95, Tu-160, A-50, J-15, J-16, J-20A, S-3, Super
  Etendard, Tornado, F-8 family...); the ROK F-35A and KF-21 moved from drogue to boom; KC-130J/T and the
  KC-135A/E no longer listed as receivers.
- **Receive cap**: boom receivers lighter than 30 t empty take at most 14 kg/s (about 1,800 lb/min), so a
  fighter's top-up takes minutes as it does in service rather than seconds. `FIGHTER_RECEIVE_CAP = None`
  in `build_pack.py` switches it off.

`REVIEW.md` lists every value with what it replaces, who set that, why and the source, plus what was looked
at and left alone for want of evidence.

## How

One `#!extend` stub per aircraft in `SEST_Aerial_Refuelling/aircraft_overwrite/`, setting only the keys
being changed. The game reads every extend before the unit file and the first value of a key wins
(`integration/common/effective_ini.py`), so no author file is copied. A key another SEST pack's extend
already sets is left out and listed in REVIEW.md.

Positions are model-local (1 unit = 67.2 m; x right, y up, z forward). Pod and basket positions are read
from the unit's own submodels at build time; boom tips and the KC-130 pod tails were measured from the OBJ
models in the Workshop folders on 19 Dec 2026 (`tankers.py` has the numbers).

    python3 integration/aerial-refuelling/build_pack.py     # or tools/build_all.py
    python3 -m unittest tools.tests.test_aerial_refuelling

The guard test reads every tanker and receiver as the game assembles it, including this pack, and fails
when a tanker loses its fuel, a system, a rate, its hose points or its moving boom, when a listed receiver
stops receiving, or when a boom fighter has no receive cap.

## Before release

PC test on game 261216b and 261116: a KC-46 refuelling F-16s on the boom, an MRTT refuelling F/A-18s and
Rafales on the pods, a KC-130J refuelling Hornets. Watch the join, pre-contact, contact, the boom moving and
telescoping, the baskets behind the pods, and the reform. Then check Player.log for submodel errors.
