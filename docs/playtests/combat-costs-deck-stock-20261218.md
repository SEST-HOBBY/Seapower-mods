# Lost flight-deck stock in the F11 combat costs (Runtime 1.10.1): PC test, 18 Dec 2026

Owner report after Southern Watch 05 on 0.9.3-261216b: some enemy items "weren't costed
properly" in the combat costs window.

## What it was

Nothing was unpriced. The Runtime logs `combat costs: <kind> <ref>: no ... price` for any
unpriced item and that run had none; a static sweep of every unit and round that MNO's
missions, campaigns and the GCO field reference (3,539) found none either. The enemy
"+ ?" sat on "Stores lost with destroyed units":

- A ship's flight-deck stock (Sovremenny, Type 071) is a points pool (`_currentAmmo`) plus
  counts per SupplyCategory (`_accountableAmmunition`), not named rounds, so it had no price.
- A helicopter lost aboard its sunk ship is registered through
  `Taskforce.RegisterNotLaunchedVehicle`, so the inventory capture missed it (aircraft
  captured 4 of 5).

## Fix (b9d0199c)

`DeckStockRules.cs` (pure) and `DeckStock.cs` (game-bound): a category count becomes that
many rounds of the category the air group loads; the points pool becomes the air group's
average points mix, rounded; pending launches count their loadout exactly. Recorded as
`deck/<round>`, shown as "<round> (deck stock, est.)". Aircraft lost aboard count as
destroyed aircraft with no stores of their own. A pool that cannot be matched to any
round of the air group still shows "+ ?".

## PC test (22:46 to 22:52 UTC)

Game 0.9.3-261216b, Keel, MNO 1.1.1 from the Workshop with Runtime 1.10.1 swapped in
(SEST.RuntimeFixes 37f995a7, SEST.ContactsFix f3d705d3, SEST.IdentifyDataPaths 121b05bc,
sest_runtime.ini unchanged). Southern Watch 05 test copy with Deadline 1500 s.

- Log: "combat inventory: a lost ship's flight deck stock is priced as its air group's own
  rounds (estimate); aircraft lost aboard count with no stores of their own". No unpriced
  or failure lines.
- Sovremenny, Type 071 and Peykaap sunk. F11 enemy "Stores lost with destroyed units:
  $64,432,478.6" with no "+ ?". Deck rows: wp_umgt-1 x4, wp_at-1 x5, wp_s-5 x133,
  wp_plab-100 x4, wp_rgb-nm1 x60, wp_fab-250 x2 (all "(deck stock, est.)").
- Published 1.1.1 files put back afterwards (5,601 OK); the four test records were taken
  out of LocalLow SEST/combat-history-v1.txt (pre-test hash reproduced).
- Not tested on the default branch 261116.
