GCO: Northern Flank 2028 and GCO: Northern Sea Route 2028, as last built
(MNO 1.2 world, 22 Dec 2026).

Both campaigns left MNO in the update after 1.2.3: GCO is the one dynamic
campaign, and their Arctic bases and forces are part of it
(integration/world-sandbox/arctic_theatre.py). Nothing here ships.

The SEST runtime still recognises the two campaign ids (GcoCampaigns.cs), so
the runtime tests that load a regional cut through Dynamic Campaign Mod's own
Load (WorldClimateTests, WorldRussianNavyTests) read these copies. When the
runtime drops the ids, drop these files and those test cases with them.
