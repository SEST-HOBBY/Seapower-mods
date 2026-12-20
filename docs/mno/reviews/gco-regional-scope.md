# Standard GCO regional scope for 1.2.1

Both Standard and DCM Land use the same worldwide campaign. A new career gets all ten new facilities and four extra civilian lanes. Both northern campaigns keep their own routes. No third-party extension is required for regional coverage.

The 18 November regional watch registry is preserved in docs/handoff/inputs/regional-watch-20261118.json. All 26 distinct referenced bases resolve. The old map limits are historical. Its 26 zones, 12 gates and six corridor families are planning records. They contain no detection polygons. The route sketches in regional-traffic.json use DCM's weighted civilian traffic model. They do not generate naval convoys or claim real-world commercial schedules.

- South America gains traffic off Brazil toward southern Africa and around Cape Horn from Patagonia. Existing Brazilian and Chilean bases remain.
- Africa gains Cape and Mozambique Channel traffic and labels for the channel and Gulf of Guinea. No South African or Argentine coalition has been assigned.
- Southern Ocean coverage adds Drake Passage, Scotia Sea and Southern Ocean labels. The map extends to 79 degrees south. Research, rescue and station logistics remain future civilian work pending live testing. No armed stations, fake shipments or polar crossing alerts.
- Southern access adds two port anchors, two generic airfields and Tasman shipping. The coordinate references live in southern-access.json.

## Release checks

Run the regional builder and tools.tests.test_regional_watch and tools.tests.test_southern_access. Confirm the default world has 206 bases, 328 forces, 59 patrols and 15 lanes. Test a fresh US career with a sortie from port and a timed encounter separately. Inspect native terrain and traffic, return to the map, save and reload. Compare game time over 30 real seconds at 1x and 5x. Repeat with Land only after the standard baseline passes.

## Release integration

Iquique, Port Said, Le Port and Hobart are supply ports. Natal and Roland Garros use generic airfield models. Casey and McMurdo are reference labels only. F11 Overview checks the last 128 messages while open and displays up to four recent friendly contact, supply or intelligence dispatches. Admiralty remains responsible for triggering, scoring and resolving rescue and supply tasks. No automated zone detection or polar missions are claimed.
