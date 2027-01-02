using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using AnchorChain;

// The ground war is a project and a plugin of its own (integration/ground-war).
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("MNO.GroundWar")]

namespace Sest.RuntimeFixes;

[ACPlugin("io.github.sest-hobby.runtime-fixes", "SEST Runtime Fixes Beta", RuntimeFixesMod.Version, null, null)]
public sealed class RuntimeFixesMod : IAnchorChainMod
{
	internal const string Version = "1.39.0";

	public void TriggerEntryPoint()
	{
		// 1.13: one line with the start's time and its longest steps
		// (StartupClock.cs), whatever way the start ends (finally below).
		StartupClock.Begin();
		try
		{
			Assembly assembly = Api.FindType("SeaPower.ObjectBase").Assembly;
			string text = Api.FileSha256Hex(assembly.Location);
			string fullName = Directory.GetParent(typeof(RuntimeFixesMod).Assembly.Location).Parent.FullName;
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "usersettings.ini");
			string[] lines = File.ReadAllLines(Path.Combine(fullName, "plugins", "sest_runtime.ini"));
			// 1.18, default on: the Mod Manager offers MNO's load order as a
			// profile (LoadOrderOffer.cs, LoadOrderOfferRules.cs). Before the
			// check below, because a new subscriber's mods are not in
			// usersettings.ini until they press Accept. LoadOrderOffer=0: off.
			LoadOrderOffer.Start(assembly, Policy.TextOption(lines, "LoadOrderOffer", "1") == "1", fullName, path);
			if (!Policy.PackEnabled(File.ReadAllLines(path), new DirectoryInfo(fullName).Name))
			{
				Api.Log("inactive: owning pack is not enabled in usersettings.ini; restart after enabling it");
				return;
			}
			// The reviewed builds are data/game-builds.json (GameBuilds.cs). On
			// any other build every feature still starts, each behind its own
			// try/catch below and Keel's checks, so a game update no longer
			// switches MNO off; RequireReviewedBuild=1 restores the old stop.
			if (!GameBuilds.IsReviewed(text))
			{
				if (Policy.TextOption(lines, "RequireReviewedBuild", "0") == "1")
				{
					Api.Log("inactive: game build " + GameBuilds.Name(text) + " is not reviewed and RequireReviewedBuild=1");
					return;
				}
				Api.Log("game build " + GameBuilds.Name(text) + " is not in MNO's reviewed list (" + string.Join(", ", GameBuilds.ReviewedVersions)
					+ "); every feature starts behind its own guard. Report what fails.");
			}
			else
			{
				Api.Log("game build " + GameBuilds.Name(text) + " (reviewed)");
			}
			// 1.19, default on: a message on the main menu when MNO Loader did
			// not finish at this start (LoaderCheck.cs). LoaderCheck=0: off.
			LoaderCheck.Start(assembly, Policy.TextOption(lines, "LoaderCheck", "1") == "1", GameBuilds.IsReviewed(text));
			// Default on (owner, 27 Dec 2026: "across the board, the scroll wheel
			// doesn't really work inside a menu or a screen"): a list that has
			// nothing to scroll hands the wheel to the page around it, and a
			// notch goes MenuWheelStep times as far (MenuWheel.cs,
			// MenuWheelRules.cs). MenuWheel=0 keeps the game's own wheel.
			MenuWheel.Start(Policy.TextOption(lines, "MenuWheel", "1") == "1", Policy.TextOption(lines, "MenuWheelStep", "2"));
            try { MapPreferences.Install(assembly); } catch (Exception e) { Api.LogFailure("map preferences inactive", e); }
			// Beta only: both default to on when the pack's options file predates them.
			if (Policy.TextOption(lines, "ModifierRegistry", "1") == "1")
			{
				try
				{
					ModifierRegistry.Install(assembly, fullName);
				}
				catch (Exception error9)
				{
					Api.LogFailure("modifier file check not installed", error9);
				}
			}
			if (Policy.TextOption(lines, "HideVersionWatermark", "1") == "1")
			{
				try
				{
					VersionWatermark.Install(assembly);
				}
				catch (Exception error10)
				{
					Api.LogFailure("version watermark not hidden", error10);
				}
			}
			if (Policy.OptionEnabled(lines, "TowedSensorGuard"))
			{
				try
				{
					TowedSensorGuard.Install(assembly);
				}
				catch (Exception error)
				{
					Api.LogFailure("towed sensor correction not installed", error);
				}
			}
			if (Policy.OptionEnabled(lines, "TerrainClearance"))
			{
				try
				{
					TerrainClearance.Install(assembly);
				}
				catch (Exception error2)
				{
					Api.LogFailure("terrain correction not installed", error2);
				}
			}
			if (Policy.OptionEnabled(lines, "TaskForceDebrief"))
			{
				try
				{
					TaskForceDebrief.Install(assembly);
				}
				catch (Exception error3)
				{
					Api.LogFailure("debrief correction not installed", error3);
				}
			}
			if (Policy.OptionEnabled(lines, "PreparationMap"))
			{
				try
				{
					PreparationMap.Install(assembly);
				}
				catch (Exception error4)
				{
					Api.LogFailure("preparation map refresh not installed", error4);
				}
			}
			if (Policy.OptionEnabled(lines, "CampaignCombatCosts"))
			{
				try
				{
					CampaignCosts.Install(assembly);
				}
				catch (Exception error5)
				{
					Api.LogFailure("campaign combat costs not installed", error5);
				}
			}
			if (Policy.OptionEnabled(lines, "CombatCostInventories"))
			{
				try
				{
					CampaignInventory.Install(assembly);
				}
				catch (Exception error6)
				{
					Api.LogFailure("combat cost inventory capture not installed", error6);
				}
			}
			// Beta only, default on: MissionAwards=0 in [Runtime] turns the
			// runtime mission ribbons off; native awards are unaffected.
			if (Policy.TextOption(lines, "MissionAwards", "1") == "1")
			{
				try
				{
					MissionAwards.Install(assembly);
				}
				catch (Exception error11)
				{
					Api.LogFailure("runtime mission awards not installed", error11);
				}
			}
			// Default on: CampaignIntel=0 in [Runtime] leaves the Task Force Mode
			// Situation screen as each campaign's roster file writes it. Reviewed
			// game builds only: it rebuilds the screen's rows with the game's own
			// record constructor, so on any other build it stays off and the
			// roster's Hide tags keep the unknown ships and boats unknown.
			if (Policy.TextOption(lines, "CampaignIntel", "1") == "1")
			{
				if (!GameBuilds.IsReviewed(text))
				{
					Api.Log("campaign intel off: game build " + GameBuilds.Name(text) + " is not reviewed; the Situation screen keeps the roster's Hide tags");
				}
				else
				{
					try
					{
						CampaignIntel.Install(assembly);
					}
					catch (Exception errorIntel)
					{
						Api.LogFailure("campaign intel not installed", errorIntel);
					}
				}
			}
			// Default on: a Dynamic Campaign Mod version newer than this MNO keeps
			// every GCO feature whose code in it is unchanged (DcmFit.cs).
			// DcmNewVersions=0 in [Runtime] switches them all off until MNO has
			// reviewed the version, as before 1.2.7. Set before any of them binds.
			DcmFit.Enabled = Policy.TextOption(lines, "DcmNewVersions", "1") == "1";
			// The same for the other authors' mods MNO adds to (AuthorFit.cs,
			// data/author-contracts.json): Pop-Out Windows, Group Manager, Contact
			// Log, Combat Cost Tracker and the others. AuthorNewVersions=0 keeps
			// MNO's add-on to a mod off on every version MNO has not reviewed.
			AuthorFit.Enabled = Policy.TextOption(lines, "AuthorNewVersions", "1") == "1";
			// Beta only, default on: WorldSideChoice=0 in [Runtime] leaves
			// Global Command Operations' start page as Dynamic Campaign Mod
			// draws it (Blue only for Theatre Commander). Binds DCM on its own.
			if (Policy.TextOption(lines, "WorldSideChoice", "1") == "1")
			{
				// Default on: WorldNationSides=0 in [Runtime] leaves out the
				// nation list below that choice (WorldSidesRules.cs).
				WorldSideChoice.Nations = Policy.TextOption(lines, "WorldNationSides", "1") == "1";
				// Default on: WorldAllSaves=0 leaves the first page with the saves
				// of the sides it stands on (WorldSavedGames.cs).
				WorldSavedGames.Wanted = Policy.TextOption(lines, "WorldAllSaves", "1") == "1";
				WorldSideChoice.Start(assembly);
			}
			// Default on: WorldStartPages=0 in [Runtime] leaves Dynamic Campaign
			// Mod 1.0.7's start window as it is: a fixed theatre picture in
			// section 1 and strengths and flaws by name only in section 2
			// (WorldStartPages.cs). Binds DCM on its own.
			if (Policy.TextOption(lines, "WorldStartPages", "1") == "1")
			{
				WorldStartPages.Start(assembly);
			}
			// Default on: WorldUnitLists=0 in [Runtime] leaves the unit lists of
			// Global Command Operations as Dynamic Campaign Mod shows them: the
			// start page by price only, the Shipyard without a YEAR heading, and
			// no year where a unit's author gives none (WorldUnitLists.cs).
			if (Policy.TextOption(lines, "WorldUnitLists", "1") == "1")
			{
				WorldUnitLists.Start(assembly);
			}
			// Default on: WorldHullPrices=0 in [Runtime] leaves the ship prices of
			// Global Command Operations as Dynamic Campaign Mod works them out:
			// most modern hulls at 1 point (WorldHullPrices.cs).
			if (Policy.TextOption(lines, "WorldHullPrices", "1") == "1") WorldHullPrices.Start(assembly);
			// Default on: WorldFixedFleet=0 in [Runtime] takes the FLEET choice off
			// the start page of Global Command Operations. With the choice taken
			// for a new game, no warship is built during the war and every ship
			// the enemy sends out is one he began with (WorldFixedFleet.cs,
			// FleetLedgerRules.cs). A game saved with it keeps it while this is on.
			// FixedFleetSmallCraftTons: craft below this displacement are still built, 0 to 20000.
			if (Policy.TextOption(lines, "WorldFixedFleet", "1") == "1")
			{
				if (int.TryParse(Policy.TextOption(lines, "FixedFleetSmallCraftTons", "1000"), out int craft)) WorldFixedFleet.SmallCraftTonnes = Math.Max(0, Math.Min(20000, craft));
				WorldFixedFleet.Start(assembly);
			}
			// Default on: WorldBaseAccess=0 in [Runtime] leaves every port and field of
			// the side open from the first day in Global Command Operations. With it a
			// Career begun at an air base, a naval base or in a submarine has its
			// allies' bases closed until it has done a job for the country that owns
			// them (WorldBaseAccess.cs, rules in BaseAccessRules.cs).
			if (Policy.TextOption(lines, "WorldBaseAccess", "1") == "1") WorldBaseAccess.Start(assembly);
			// Default on: WorldTutorial=0 in [Runtime] leaves out GCO's lessons,
			// the "Tutorial" row on its first page (WorldTutorial.cs). Binds DCM on its own.
			if (Policy.TextOption(lines, "WorldTutorial", "1") == "1") WorldTutorial.Start(assembly);
			// Beta only, default on: WorldStartChart=0 in [Runtime] leaves the
			// Career start chart of Global Command Operations as Dynamic
			// Campaign Mod draws it, base names printed over each other where
			// bases lie close (WorldStartChart.cs). Binds DCM on its own.
			if (Policy.TextOption(lines, "WorldStartChart", "1") == "1")
			{
				WorldStartChart.Start(assembly);
			}
			// Beta only, default on: WorldRestation=0 in [Runtime] leaves out
			// "Fly Out", the restationing of a Global Command Operations Career
			// to another start zone after the campaign has begun
			// (WorldRestation.cs). WorldRestationDays (default 3, 0 = no wait)
			// is the campaign time between two moves; WorldRestationOrders=0
			// (default 1) leaves out the zone's opening order. Binds DCM on its
			// own; on any fault DCM's own Career posts stay, with one log line.
			if (Policy.TextOption(lines, "WorldRestation", "1") == "1")
			{
				string days = Policy.TextOption(lines, "WorldRestationDays", "3");
				if (!double.TryParse(days, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double waitDays) || waitDays < 0 || waitDays > 365)
				{
					Api.Log("GCO restationing: [Runtime] WorldRestationDays=" + days + " is not a number of days from 0 to 365; 3 used");
					waitDays = 3;
				}
				WorldRestation.Start(assembly, waitDays, Policy.TextOption(lines, "WorldRestationOrders", "1") == "1");
			}
			// Beta only, default on: WorldBattleCommand=0 in [Runtime] leaves the
			// friendly forces outside the player's own command to Dynamic Campaign
			// Mod's AI in a Global Command Operations battle. On, they are his to
			// command but for those on a planned task (WorldBattleCommand.cs).
			// Binds DCM on its own; on any fault DCM's own marks stay, with one
			// log line.
			if (Policy.TextOption(lines, "WorldBattleCommand", "1") == "1")
			{
				WorldBattleCommand.Start(assembly);
			}
			// Beta only, default on: WorldCommanderBook=0 in [Runtime] leaves
			// Dynamic Campaign Mod's CommanderBook.Fallback empty, so a campaign
			// from another mod (Global Command Operations) keeps DCM's built-in
			// book: one generic navy, no traits, no portraits. On, the field
			// names DCM's own folder. Independent of every other switch; binds
			// DCM on its own, never throws and logs one line either way.
			WorldCommanderBook.Start(assembly, Policy.TextOption(lines, "WorldCommanderBook", "1") == "1");
			// Beta only, default on (owner, 29 Nov 2026): WorldRussianNavy=0 in
			// [Runtime] leaves Russian commanders with the navy Dynamic Campaign
			// Mod picks when its book has none for Russia (the side's first, the
			// PLA Navy in GCO). On, they use DCM's own Soviet navy
			// (WorldRussianNavy.cs). Independent of every other switch; binds DCM
			// on its own, never throws and logs one line either way.
			WorldRussianNavy.Start(assembly, Policy.TextOption(lines, "WorldRussianNavy", "1") == "1");
			// Beta only, default on: WorldCableTap=0 in [Runtime] leaves Dynamic
			// Campaign Mod's cable-tap recon order with the one cable a campaign.json
			// names. On, a campaign with sest-cable-taps.json beside it offers the
			// player the enemy's cable for the side taken (Global Command Operations:
			// Blue or Red; WorldCableTap.cs). Binds DCM on its own, never throws.
			WorldCableTap.Start(assembly, Policy.TextOption(lines, "WorldCableTap", "1") == "1");
			// Default on: WorldScore=0 in [Runtime] leaves out the campaign score
			// of Global Command Operations and what neutral countries think of
			// each side (WorldScore.cs, shown with F11). Binds DCM on its own,
			// never throws into it.
			if (Policy.TextOption(lines, "WorldScore", "1") == "1") WorldScore.Start(assembly);
			// Default on: WorldNeutralsJoin=0 in [Runtime] keeps neutral countries
			// out of a Global Command Operations war with the player's own sides;
			// on, one that stays a side's partner joins it (WorldNeutrals.cs, needs
			// WorldScore). Always started: a save in which one has joined opens
			// only through it. Binds DCM on its own, never throws into it.
			WorldNeutrals.On = Policy.TextOption(lines, "WorldNeutralsJoin", "1") == "1";
			// WorldNeutralsJoinAt: the opinion it needs, 10 to 100.
			if (int.TryParse(Policy.TextOption(lines, "WorldNeutralsJoinAt", "75"), out int joinAt)) CampaignScore.JoinAt = Math.Max(10, Math.Min(100, joinAt));
			WorldNeutrals.Start(assembly);
			// Default on: SaveUnitRenames=0 in [Runtime] leaves a Dynamic Campaign
			// Mod save from before a mod renamed a unit refused, as DCM does. On, its
			// old names are read as the new ones (SaveUnitRenames.cs); pairs written
			// there (old>new, commas between) are added to the list. Binds DCM on its
			// own, never throws into it.
			SaveUnitRenames.Start(assembly, Policy.TextOption(lines, "SaveUnitRenames", "1"), Policy.TextOption(lines, "UnitRenameGuard", "1"));
			// Default on: WorldNuclear=0 in [Runtime] lets the nuclear missiles
			// of a Global Command Operations campaign be fired as Dynamic
			// Campaign Mod fires any land-attack missile, from the first day. On,
			// they are locked until the war escalates, and then devastate, cost
			// and are answered (WorldNuclear.cs). Needs WorldScore for release;
			// without it they stay locked. Binds DCM on its own.
			// Default on: NuclearRelease=0 keeps them locked for good, on both
			// sides: a campaign without nuclear strikes.
			NuclearRules.Never = Policy.TextOption(lines, "NuclearRelease", "1") == "0";
			// Default on: WorldLandMissiles=0 leaves nuclear missiles there to
			// the submarines, without silos and launchers ashore (LandMissiles.cs).
			WorldNuclear.LandSites = Policy.TextOption(lines, "WorldLandMissiles", "1") == "1";
			// Default 4, the admiral with the whole theatre: the rank (0 to 5)
			// from which a Career commander may order the first use of nuclear
			// weapons; 9 = never (NuclearAuthority.cs).
			if (int.TryParse(Policy.TextOption(lines, "NuclearFirstUseRank", "4"), out int firstUse)) NuclearRules.FirstUseRank = firstUse;
			// Default on: WorldMissileSiteStrikes=0 leaves the missile sites
			// ashore out of every strike menu, and out of the enemy's aim
			// (MissileSiteStrikes.cs).
			MissileSiteStrikes.Wanted = Policy.TextOption(lines, "WorldMissileSiteStrikes", "1") == "1";
			// Default on: WorldBuilderNuclear=0 leaves the nuclear missiles of the
			// Construction Extension's silos and launchers to that add-on's own
			// rules, outside the lock and the costs (BuilderNuclear.cs).
			BuilderNuclear.Wanted = Policy.TextOption(lines, "WorldBuilderNuclear", "1") == "1";
			if (Policy.TextOption(lines, "WorldNuclear", "1") == "1") WorldNuclear.Start(assembly);
			// Default on: WorldSpace=0 in [Runtime] leaves GCO with Dynamic
			// Campaign Mod's one KH-11 a side (WorldSpace.cs, SpaceRules.cs).
			// Needs WorldScore, which keeps its record. Binds DCM on its own.
			// WorldSpaceStations=0 leaves the ground stations out of every
			// strike; SpaceWeapons=0 keeps satellites from being shot down;
			// SpaceNuclearBurst=0 takes out the nuclear burst in orbit.
			// WorldSpaceEnemyLooks (default 1; 0 = as before): in campaigns begun from now on
			// the enemy has to find the player's ships; F11, Campaign changes it.
			WorldSpace.Stations = Policy.TextOption(lines, "WorldSpaceStations", "1") == "1";
			WorldSpace.EnemyHunts = Policy.TextOption(lines, "WorldSpaceEnemyLooks", "1") == "1";
			// SpaceChinaLooks: China's radar satellites, and as many with a
			// camera (default 24; 12 = as in MNO 1.2.25).
			if (int.TryParse(Policy.TextOption(lines, "SpaceChinaLooks", "24"), out int china)) SpaceWar.China = china;
			SpaceWar.Never = Policy.TextOption(lines, "SpaceWeapons", "1") == "0";
			SpaceWar.NoBurst = Policy.TextOption(lines, "SpaceNuclearBurst", "1") == "0";
			if (Policy.TextOption(lines, "WorldSpace", "1") == "1") WorldSpace.Start(assembly);
			// Default on: SpaceView=0 in [Runtime] leaves the satellites on GCO's
			// map as Dynamic Campaign Mod draws them, flat tracks on the ground
			// (SpaceView.cs, SpaceViewRules.cs).
			if (Policy.TextOption(lines, "SpaceView", "1") == "1") SpaceView.Start(assembly);
			// Default on: WorldCalm=0 in [Runtime] takes the row "Pace" off GCO's
			// first page and the choices off F11, Campaign: every contact stops
			// the clock, as in Dynamic Campaign Mod (WorldCalm.cs, CalmRules.cs).
			// WorldCalmChosen=1 (default 0) has the row say "Calm" from the start.
			// Needs WorldScore, which keeps its record.
			WorldCalm.Chosen = WorldCalm.Usual = Policy.TextOption(lines, "WorldCalmChosen", "0") == "1";
			if (Policy.TextOption(lines, "WorldCalm", "1") == "1") WorldCalm.Start(assembly);
			// Default on: WorldZones=0 in [Runtime] takes the action zones off F11,
			// Situation (WorldZones.cs, ZoneRules.cs). Needs WorldCalm, whose page
			// shows them, and WorldScore, which keeps their record.
			if (Policy.TextOption(lines, "WorldZones", "1") == "1") WorldZones.Start(assembly);
			// Default on: WorldRulesFixed=0 in [Runtime] leaves the eight settings
			// that change GCO's war open for the whole campaign, and not for its
			// first three days only (WorldRules.cs).
			WorldRules.On = Policy.TextOption(lines, "WorldRulesFixed", "1") == "1";
			// Default on: WorldSkip=0 in [Runtime] takes "Forward a day" and "Go
			// on" off Dynamic Campaign Mod's fast-forward menu in GCO (WorldSkip.cs).
			if (Policy.TextOption(lines, "WorldSkip", "1") == "1") WorldSkip.Start(assembly);
			// Default on: WorldWeek=0 in [Runtime] takes "Forward a week" and its
			// standing orders off that menu (WorldWeek.cs). It needs WorldSkip and WorldScore.
			if (Policy.TextOption(lines, "WorldWeek", "1") == "1") WorldWeek.Start(assembly);
			// Default on: WorldBattleShapes=0 leaves GCO's battles as large as
			// Dynamic Campaign Mod makes them, and without an aim of their own,
			// also where a campaign has "Compact" (WorldBattleSize.cs).
			if (Policy.TextOption(lines, "WorldBattleShapes", "1") == "1") WorldBattleSize.Start(assembly);
			// Default on: NuclearBlast=0 in [Runtime] leaves a nuclear round's
			// damage the same all over its radius (NuclearBlast.cs).
			if (Policy.TextOption(lines, "NuclearBlast", "1") == "1")
			{
				try { NuclearBlast.Install(assembly); }
				catch (Exception errorBlast) { Api.LogFailure("Nuclear blast not installed; the game's own rule applies", errorBlast); }
			}
			// Default on: WorldLand=0 in [Runtime] leaves Dynamic Campaign Mod's
			// land grid with the sides it was baked with, also in a war with the
			// player's own Red and Blue; SeaLaneMemo=0 leaves its sea lane look-up
			// as it is, only slower (WorldLand.cs). WorldSites=0 leaves the
			// Construction Extension's starting sites as its author places them
			// (WorldSites.cs). Binds DCM on its own, never throws into it.
			WorldSites.On = Policy.TextOption(lines, "WorldSites", "1") == "1";
			WorldLand.Memo = Policy.TextOption(lines, "SeaLaneMemo", "1") == "1";
			if (Policy.TextOption(lines, "WorldLand", "1") == "1") WorldLand.Start(assembly);
			// Default on: WorldPlanning=0 in [Runtime] leaves the computer's planning
			// rounds in GCO looking for group patterns GCO does not have, which
			// holds the map every half hour of campaign time (WorldPlanning.cs).
			if (Policy.TextOption(lines, "WorldPlanning", "1") == "1") WorldPlanning.Start(assembly);
			// Default on: WorldLift=0 in [Runtime] leaves a Global Command
			// Operations campaign with Dynamic Campaign Mod's own airlift, which
			// finds an airfield for two of its depots only, and its choice of
			// ships for the computer's landings (WorldLift.cs). Transports a depot
			// already has stay in the save. Binds DCM on its own, never throws.
			if (Policy.TextOption(lines, "WorldLift", "1") == "1") WorldLift.Start(assembly);
			// Default on: WorldTransports=0 in [Runtime] leaves that campaign's
			// airlift one aircraft type per nation and DCM's 15 t a load
			// (WorldAirlifters.cs, AirliftTypes.cs), and its divisions the ships
			// of a supply convoy (WorldSealift.cs). Depots already equipped keep
			// the aircraft they have. Each binds DCM on its own, never throws.
			if (Policy.TextOption(lines, "WorldTransports", "1") == "1")
			{
				WorldAirlifters.Start(assembly);
				WorldSealift.Start(assembly);
			}
			// Default on: WorldLandWar=0 in [Runtime] leaves the land war of Global
			// Command Operations as Dynamic Campaign Mod runs it: named
			// reinforcements begin to arrive in the first hour, the next free
			// division is DCM's choice, American ones embark at Bahrain, and F11
			// has no Land war page (WorldLandWar.cs). The choice is kept with the
			// score (WorldScore). Binds DCM on its own, never throws into it.
			if (Policy.TextOption(lines, "WorldLandWar", "1") == "1") WorldLandWar.Start(assembly);
			// Default on: GroundForcesWindows=0 in [Runtime] leaves the windows of
			// Expanded Ground Forces as that add-on makes them on Dynamic Campaign
			// Mod 1.0.7, without the Shipyard's Request button (GroundOrderLine.cs).
			// Acts only on the add-on's own additions, never throws.
			// The same switch keeps what DCM and the add-on say about a division asked
			// for in a Career (GroundRequests.cs).
			if (Policy.TextOption(lines, "GroundForcesWindows", "1") == "1")
			{
				GroundOrderLine.Start(assembly);
				GroundRequests.Start(assembly);
			}
			// Default on: BaseDamage=0 in [Runtime] leaves Dynamic Campaign Mod's
			// battle report and campaign map as they are: a runway put out in a
			// battle the player fought is told only under the report's Details, and
			// the map says nothing of a struck base (BaseDamage.cs). Any DCM
			// campaign; view only; binds DCM on its own, never throws into it.
			if (Policy.TextOption(lines, "BaseDamage", "1") == "1") BaseDamage.Start(assembly);
			// Default on: BaseList=0 in [Runtime] leaves out the BASES button of
			// Dynamic Campaign Mod's bottom bar with its list and search, and a
			// base on the map opens only by a quick double-click (BaseList.cs).
			// Any DCM campaign; view only; binds DCM on its own.
			if (Policy.TextOption(lines, "BaseList", "1") == "1") BaseList.Start(assembly);
			// Default on: PalletStrikes=0 in [Runtime] leaves Dynamic Campaign Mod
			// reading a missile pallet (Rapid Dragon and MNO's own) as one missile
			// at the 85 knots it sinks at. On, its strikes fly and count the
			// missiles inside (PalletStrikes.cs). Any DCM campaign; binds DCM on
			// its own, never throws into it.
			if (Policy.TextOption(lines, "PalletStrikes", "1") == "1") PalletStrikes.Start(assembly);
			// Default on: StealthStrikes=0 in [Runtime] leaves Dynamic Campaign Mod's
			// SAM sites hitting a stealth aircraft as easily as any other in strikes
			// on the campaign map (StealthStrikes.cs), StrikeWording=0 its reports
			// saying "before they launched" (StrikeWording.cs). Any DCM campaign;
			// each binds DCM on its own, never throws into it.
			if (Policy.TextOption(lines, "StealthStrikes", "1") == "1") StealthStrikes.Start(assembly);
			if (Policy.TextOption(lines, "StrikeWording", "1") == "1") StrikeWording.Start(assembly);
			// Default on: MedalsEarned=0 in [Runtime] leaves Dynamic Campaign Mod's
			// medals in MNO's campaigns as easy to get as elsewhere (Medals.cs).
			if (Policy.TextOption(lines, "MedalsEarned", "1") == "1") Medals.Start(assembly);
			// Default on: WorldPress=0 in [Runtime] leaves GCO without a newspaper and
			// with DCM's own memos and words (WorldPress.cs).
			if (Policy.TextOption(lines, "WorldPress", "1") == "1") WorldPress.Start(assembly);
			// Default on: FlightStores=0 in [Runtime] leaves Dynamic Campaign Mod
			// giving an aircraft its whole loadout again in every battle, though
			// its flight has fired on the campaign map or in a battle before. On,
			// it comes in with what the flight has left (FlightStores.cs). Any DCM
			// campaign; binds DCM on its own, never throws into it.
			if (Policy.TextOption(lines, "FlightStores", "1") == "1") FlightStores.Start(assembly);
			// Default on: SalvosFlyOn=0 in [Runtime] leaves missiles on the
			// campaign map where they were while the player fights a battle, as
			// Dynamic Campaign Mod's clock does. On, they fly on by the time the
			// battle took (SalvosFlyOn.cs). Binds DCM on its own, never throws.
			if (Policy.TextOption(lines, "SalvosFlyOn", "1") == "1") SalvosFlyOn.Start(assembly);
			// Default on: WorldMovesOn=0 in [Runtime] leaves Dynamic Campaign Mod's
			// clock, ships and aircraft waiting while the player fights a battle.
			// On, its clock runs on by the time the battle took before the
			// campaign map comes back (WorldMovesOn.cs). Binds DCM on its own.
			if (Policy.TextOption(lines, "WorldMovesOn", "1") == "1") WorldMovesOn.Start(assembly);
			// Default on: BattleSalvos=0 in [Runtime] leaves a strike's missiles on
			// the campaign map while a battle is fought where they pass, as Dynamic
			// Campaign Mod has it. On, those that cross within BattleSalvosNm of the
			// battle's centre fly through it as the game's own missiles, at most
			// BattleSalvosMax of them, and the strike on the campaign map is cut by
			// what the battle did to it (BattleSalvos.cs). Binds DCM on its own.
			if (Policy.TextOption(lines, "BattleSalvos", "1") == "1")
			{
				if (int.TryParse(Policy.TextOption(lines, "BattleSalvosNm", "120"), out int salvoNm)) BattleSalvos.RadiusNm = Math.Max(20, Math.Min(400, salvoNm));
				if (int.TryParse(Policy.TextOption(lines, "BattleSalvosMax", "36"), out int salvoMax)) BattleSalvos.Limit = Math.Max(1, Math.Min(200, salvoMax));
				BattleSalvos.Start(assembly);
			}
			// Default on: SteadyHelm=0 in [Runtime] leaves a ship without a waypoint
			// circling with its rudder over after it dodged another ship, as in the
			// game (SteadyHelm.cs).
			if (Policy.TextOption(lines, "SteadyHelm", "1") == "1") SteadyHelm.Start(assembly);
			// Default on: DecoyRounds=0 in [Runtime] leaves Dynamic Campaign Mod
			// giving a decoy (MALD) the warhead of an ordinary missile in the
			// battles it settles itself (DecoyRounds.cs).
			if (Policy.TextOption(lines, "DecoyRounds", "1") == "1") DecoyRounds.Start(assembly);
			// Default on: PilotRestCrewedOnly=0 in [Runtime] leaves Dynamic Campaign
			// Mod's "The pilots are worn out" memo as DCM sends it, for any squadron.
			// On, a squadron whose main aircraft type is uncrewed gets none
			// (PilotRest.cs; the type's id, name and type line decide,
			// UncrewedRules.cs). UncrewedAircraft and CrewedAircraft name unit ids
			// the rule gets wrong. Any DCM campaign; binds DCM on its own, never
			// throws.
			PilotRest.Start(assembly, Policy.TextOption(lines, "PilotRestCrewedOnly", "1") == "1",
				Policy.TextOption(lines, "UncrewedAircraft", ""), Policy.TextOption(lines, "CrewedAircraft", ""));
			// Beta only, default on: WorldCommanders=0 in [Runtime] shows this
			// pack's campaigns Dynamic Campaign Mod's commander book exactly as
			// DCM gives it. On, the book DCM attaches to a campaign of this pack
			// leaves out the DCM portraits gco_commanders/manifest.json lists
			// (while each is still the reviewed picture), adds SEST's own, and
			// gives the traits and navies it names new words; DCM's own campaigns
			// and files are untouched (WorldCommanders.cs). Binds DCM on its own,
			// never throws and logs one line either way. Another campaign mod's
			// portraits the manifest lists under "external" (Pacific 2027) are
			// added only with their own switch at 1 (WorldCommandersPacific2027,
			// off when absent) and while that mod is loaded, read in place.
			WorldCommanders.Option = option => Policy.TextOption(lines, option, "0");
			WorldCommanders.Start(assembly, Policy.TextOption(lines, "WorldCommanders", "1") == "1", fullName);
			// Default on: WorldCommanderName=0 in [Runtime] keeps DCM's picker
			// rule (a new face keeps the name). On, in GCO's campaigns a new
			// face draws a new name while the name box still holds the drawn
			// one, as DCM already does for a new navy (WorldCommanderName.cs).
			WorldCommanderName.Start(assembly, Policy.TextOption(lines, "WorldCommanderName", "1") == "1");
			// Beta only, default on: WorldBattleBriefing=0 in [Runtime] leaves every
			// battle Dynamic Campaign Mod generates with DCM's own text-only
			// briefing. On, a Global Command Operations battle opens with a
			// credited photograph above DCM's order and a drawn chart beside it,
			// from the pack's gco_briefing folder (WorldBattleBriefing.cs).
			// WorldBattleBriefingChart=drawn (default) | symbols (the game's own
			// symbol map) | off (photo card only). Independent of every other
			// switch; binds DCM on its own, never throws, and on any fault the
			// battle keeps DCM's briefing with one log line.
			WorldBattleBriefing.Start(assembly, Policy.TextOption(lines, "WorldBattleBriefing", "1") == "1", fullName,
				Policy.TextOption(lines, "WorldBattleBriefingChart", "drawn"));
			// Beta only, default on: WorldStorms=0 in [Runtime] keeps Dynamic
			// Campaign Mod's weather exactly as it is; a campaign gets placed
			// storms only when its folder holds sest-weather.json. Independent of
			// the combat-cost options below: it binds DCM on its own and never
			// throws. WorldStormsDiagnostics=1 (default off) logs the binding,
			// the sidecar, each storm once per campaign hour and each contact's
			// battle [Environment]. WorldStormsMapLayer=0 (default 1) leaves out the
			// "Weather" entry in the tactical map's Layers menu that draws the
			// campaign's storms in a Dynamic Campaign Mod battle. LocalWeatherView=0
			// (default 1) leaves out the local battle weather: in a Dynamic
			// Campaign Mod battle, sea state, wind, rain, thunder, snow and fog
			// follow the camera over the battle's time (LocalWeatherView.cs);
			// installed here, before the CumulativeCombatCosts return below,
			// like the storms. LocalWeatherAllBattles=0 (default 1) limits it to
			// campaigns with placed storms; LocalWeatherAircraft=0 (default 1)
			// drops the aircraft altitude holds; LocalWeatherAirSeaMaxM (default
			// 1500) is the height above which an aircraft view holds the sea;
			// LocalWeatherClouds=1 (default 0) lets clouds follow too;
			// LocalWeatherFollow=centre (default view) samples the battle centre.
			// Beta only, default on: WorldClimate=0 in [Runtime] keeps Dynamic
			// Campaign Mod's two weather theatres as they are. On, a campaign
			// whose folder holds sest-climate.json (Global Command Operations)
			// gets a world theatre: DCM's Pacific and Atlantic regions plus the
			// file's other seas, monsoons and cyclone basins (WorldClimate.cs).
			// Independent of WorldStorms; binds DCM on its own and never throws.
			// WorldClimateDiagnostics=1 (default off) logs the binding.
			if (Policy.TextOption(lines, "WorldClimate", "1") == "1")
				WorldClimate.Start(assembly, Policy.TextOption(lines, "WorldClimateDiagnostics", "0") == "1");
			if (Policy.TextOption(lines, "WorldStorms", "1") == "1")
			{
				var localWeather = LocalWeatherOptions.Parse((name, fallback) => Policy.TextOption(lines, name, fallback));
				foreach (string bad in localWeather.Bad) Api.Log("world storms local weather: [Runtime] " + bad);
				LocalWeatherView.Configure(localWeather);
				WorldStorms.Start(assembly, Policy.TextOption(lines, "WorldStormsDiagnostics", "0") == "1",
					Policy.TextOption(lines, "WorldStormsMapLayer", "1") == "1",
					Policy.TextOption(lines, "LocalWeatherView", "1") == "1");
			}
			// Beta only, default on: SeaIce=0 in [Runtime] keeps battles as before.
			// Seasonal sea ice from the weather branch's climatology in any battle
			// (sonar ambient noise, ship speed by ice class, submarines held under
			// heavy ice, a visible ice sheet). Each part has its own switch
			// (SeaIceNoise, SeaIceShips, SeaIceSubmarines, SeaIceSheet, SeaIceMapLayer) and fails
			// closed with one log line; SeaIceDiagnostics=1 (default off) logs the
			// ice at the selected unit, speed caps, submarine holds and the sheet's
			// chunk counts and build cost. Independent of the combat-cost options.
			if (Policy.TextOption(lines, "SeaIce", "1") == "1")
			{
				try
				{
					SeaIceBattle.Install(assembly, lines);
					if (Policy.TextOption(lines, "SeaIceSheet", "1") == "1")
					{
						SeaIceSheet.Install(lines);
					}
					// SeaIceMapLayer=0 (default 1) leaves out the "Sea ice" entry in
					// the tactical map's Layers menu (edge and heavy-pack lines, pack
					// fill, hover readout; SeaIceMap.cs). Fails closed on its own.
					if (Policy.TextOption(lines, "SeaIceMapLayer", "1") == "1")
					{
						SeaIceMap.Install(assembly, lines);
					}
				}
				catch (Exception error12)
				{
					Api.LogFailure("sea ice not installed; battles keep the native ice", error12);
				}
			}
			// Beta only, default OFF: IceShelves=1 / Icebergs=1 in [Runtime] turn on
			// Antarctic ice-shelf cliffs (ships and submarines kept out, with a stand-off)
			// and icebergs from the weather branch's climatology (IceFeaturesBattle.cs).
			// Install never throws; each part fails closed with one log line, and with
			// neither switch set it binds nothing. IceFeaturesDiagnostics=1 logs.
			IceFeaturesBattle.Install(assembly, lines);
			// Beta only, default on: CampaignIce=0 in [Runtime] keeps Dynamic
			// Campaign Mod's campaign map and movement as they are. Sea ice on
			// the campaign globe (on every weather layer, and alone with the
			// weather layer off), "Ice 72 % (heavy pack)" in the map readout,
			// and surface groups slowed by the ice at their position
			// (CampaignIce.cs); CampaignIceMap=0 / CampaignIceMovement=0 leave
			// one part out, CampaignIceDiagnostics=1 (default off) logs. Binds
			// a reviewed DCM image (data/dcm-images.json) lazily on its own and fails closed with one
			// line; independent of SeaIce and of the combat-cost options.
			if (Policy.TextOption(lines, "CampaignIce", "1") == "1")
			{
				CampaignIce.Start(assembly, lines);
			}
			// 1.27, default on: WorldWeatherMap=0 in [Runtime] leaves Dynamic
			// Campaign Mod's weather panel with its own six pictures. On, a
			// seventh, "Satellite", shows cloud, rain by its rate, snow and
			// night in one image (WorldWeatherMap.cs). Binds DCM on its own,
			// never throws. WorldWeatherMapDiagnostics=1 logs every picture.
			WorldWeatherMap.Start(assembly, lines);
			// 1.9, default on: Metoc=0 in [Runtime] leaves out the METOC forecast.
			// On, every mission gets one forecast, from the best source it has:
			// Dynamic Campaign Mod's weather model in a DCM battle, else a cached
			// real-world file from LocalLow\...\SEST\live-weather (made offline by
			// tools/fetch_live_weather.py; the game never goes online),
			// else the mission's own timed weather triggers, else persistence. It
			// is issued as a METOC entry in the game's Intel screen when it
			// changes significantly. MetocIntel=1 (default) puts the forecasts
			// that have a source in the Intel screen, all adds the persistence
			// one of a mission without any, 0 keeps them out (the log, Tacview
			// and other mods through MnoMetoc still get them). LiveWeather=1
			// (default) applies a covering live file only to missions without
			// scripted weather and outside DCM battles; force applies it to
			// scripted missions too; 0 ignores live files (Metoc*.cs).
			// WeatherGrids=1 (default) plays a gridded weather data set from
			// LocalLow\...\SEST\weather-grids in the missions a live file would
			// play in, and in its place: the weather then differs from place to
			// place and changes through the data's hours, for the view, the
			// sensors and the forecast (WeatherGrids.cs; needs MissionWeather=1);
			// 0 ignores the files.
			if (Policy.TextOption(lines, "Metoc", "1") == "1")
			{
				MetocService.Start(assembly, Policy.TextOption(lines, "LiveWeather", "1"),
					Policy.TextOption(lines, "MetocIntel", "1"), fullName, Policy.TextOption(lines, "WeatherGrids", "1"));
			}
			// 1.2, default on: MissionWeather=0 in [Runtime] keeps every
			// mission's one map-wide weather. On, in missions that are not
			// Dynamic Campaign Mod battles, the mission's timed weather moves
			// across the map as fronts, showers, thunderstorms and fog banks
			// drift with the wind (the day's weather from DCM's model with MNO's
			// world climate), the weather follows the view, METOC forecasts the
			// fronts where you look, and visual, IR and radar checks see the
			// weather along each line (a ship behind a squall, an aircraft in a
			// storm's cloud). MissionWeatherMapLayer=0 leaves out the tactical
			// map's "Mission weather" layer (showers, storms, fog banks, fronts).
			// MissionWeatherDiagnostics=1 logs the view, the sensors and the map
			// every 30 s (MissionWeather.cs, ZoneSensors.cs, MissionWeatherMap.cs).
			// BattleZoneSensors=1 (default): in Dynamic Campaign Mod battles the
			// same sensor checks read DCM's weather where each one happens
			// instead of the weather under the camera (BattleZones.cs); 0 keeps
			// the one weather for every sensor there.
			// PlacedWeather=1 (default): weather a mission's author draws in the
			// mission editor plays in the mission: a map symbol labelled "WX ..."
			// (a circle, oval, rectangle, polygon or line) is a rain area, a
			// storm, fog, snow or an area of scattered showers that moves as its
			// label says, and "WX detailed", "WX historical" and "WX single"
			// switch the mission's weather (PlacedWeatherRules.cs); 0 ignores them.
			// MissionStorms=1 (default): on a day whose weather has a tropical
			// cyclone or a deep low about, one may cross the map while the
			// mission is played, with its winds, seas, rain and cloud, its track
			// on the tactical map and in METOC's forecast (MissionStormRules.cs);
			// 0 leaves out all but the ones an author placed ("WX typhoon").
			if (Policy.TextOption(lines, "MissionWeather", "1") == "1")
			{
				MissionWeather.StormsWanted = Policy.TextOption(lines, "MissionStorms", "1") == "1";
				MissionWeather.Start(assembly, Policy.TextOption(lines, "MissionWeatherDiagnostics", "0") == "1", fullName,
					Policy.TextOption(lines, "MissionWeatherMapLayer", "1") == "1", Policy.TextOption(lines, "BattleZoneSensors", "1") == "1",
					Policy.TextOption(lines, "PlacedWeather", "1") == "1");
			}
			// Default on: InfraredSeekerWeather=0 in [Runtime] leaves every
			// infrared missile seeker locking at its clear-air range in any
			// weather, as the game has it. On, the lock range falls with the
			// rain, snow, fog and cloud on the line from the seeker to its target
			// (the weather along that line where a zoned weather runs, the map's
			// one weather elsewhere). Needs the beta build's seeker code; on the
			// default build it logs one line and stays out.
			// SonarWeatherNoise=0 leaves the sea's noise as the game computes it
			// (one sea state for every sonar; rain adds nothing). On, rain adds
			// to the sea's noise at each sonar's and homing torpedo's own
			// frequency, never more than environment.ini's RainNoise, and each
			// hears the sea state where it is (SensorWeather.cs).
			SensorWeather.Install(Policy.TextOption(lines, "InfraredSeekerWeather", "1") == "1", Policy.TextOption(lines, "SonarWeatherNoise", "1") == "1");
			// 1.9, default on: TacviewMetadata=0 in [Runtime] leaves the game's
			// own Tacview recording exactly as it writes it. On (only when the
			// player has Tacview turned on in the game's options), the .acmi file
			// and real-time feed also carry the mission title, briefing, recorder
			// name and the METOC forecast, and weather changes as bookmarks
			// (TacviewBridge.cs).
			if (Policy.TextOption(lines, "TacviewMetadata", "1") == "1")
			{
				TacviewBridge.Start(assembly, Version);
			}
			AircraftFaultProbe.Install();
			// 1.9, default on: PatchCensus=0 in [Runtime] skips the patch report.
			// On, 20 s into the first mission it writes every Harmony patch in
			// the game (owner, kind, priority, assembly) to
			// LocalLow\...\SEST\patch-census.txt and logs one summary line, so a
			// clash between mods can be read on a player's PC (PatchCensus.cs).
			if (Policy.TextOption(lines, "PatchCensus", "1") == "1")
			{
				PatchCensus.Start(assembly, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
					"AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST"));
			}
			// 1.10, default on (owner, 18 Dec 2026): MissionEndChoice=0 in
			// [Runtime] keeps the game's own mission ending. On, a mission whose
			// objectives are decided stays open: its closing message is the
			// game's Outro message (Continue playing / Exit mission), the result
			// stays as it was, kills and losses keep counting toward the score,
			// a friendly, neutral or civilian unit destroyed by the player's
			// forces after that point loses the mission, a time limit still ends
			// it, and the pause menu's Exit reads End Mission (MissionEndChoice.cs,
			// MissionEndRules.cs). Every mission, DCM battles included; binds the
			// game on its own and fails closed with one log line.
			MissionEndChoice.Start(assembly, Policy.TextOption(lines, "MissionEndChoice", "1") == "1");
			// 1.27, default on (owner, 27 Dec 2026): BaseAlerts=0 in [Runtime] turns
			// off the line when a base is destroyed, in every mission and its reports
			// (BaseAlerts.cs, BaseAlertRules.cs). Binds the game on its own.
			BaseAlerts.Start(assembly, Policy.TextOption(lines, "BaseAlerts", "1") == "1");
			// 1.19, default on (owner, 25 Dec 2026): AirfieldPreparation=0 in
			// [Runtime] leaves a campaign mission's planning screen as the game
			// makes it. On, the aircraft a mission gives the player's airfields
			// can be loaded and readied there (AirfieldPreparation.cs,
			// AirfieldPreparationRules.cs). Binds the game on its own.
			AirfieldPreparation.Start(assembly, Policy.TextOption(lines, "AirfieldPreparation", "1") == "1");
			// UNREP handoff (on in MNO 1.2, where [CT] UNREP is a Required Item):
			// while AGM-114's [CT] UNREP (3817593145) is running, a ship it fits
			// out as a supplier loads with its supply sections only; MNO's extra
			// supply keys are left out (UnrepHandoff.cs). UnrepHandoff=0 keeps MNO's.
			UnrepHandoff.Start(assembly, Policy.TextOption(lines, "UnrepHandoff", "1"), Policy.TextOption(lines, "UnrepHandoffShips", ""), path, fullName);
			// 1.11, default on (owner, 19 Dec 2026): the game's ini writer
			// rewrote a key containing the old value, losing scenario high
			// scores; IniSaveFix rewrites the value only (IniSaveFix.cs,
			// IniSaveRules.cs). IniSaveFix=0 keeps the game's own writer.
			IniSaveFix.Start(assembly, Policy.TextOption(lines, "IniSaveFix", "1") == "1");
			// Default on (owner, 25 Dec 2026: work on the stuttering): a terrain
			// file is no longer looked for in every mod folder each time, which
			// R.A.T.S. Topographic Map asks for on every frame (TerrainLookup.cs).
			// TerrainLookup=0 keeps the game's own search.
			TerrainLookup.Start(assembly, Policy.TextOption(lines, "TerrainLookup", "1") == "1");
			// Default on (owner, 26 Dec 2026: "stuttering alot with multiple
			// assets"): missile range answers are reused for like shots and for
			// the same target (RangeMemo.cs, RangeMemoRules.cs). RangeMemo=0 =
			// every one worked out; the time it takes is logged either way.
			RangeMemo.Start(Policy.TextOption(lines, "RangeMemo", "1") == "1");
			// Default on (owner, 30 Dec 2026: a battle at half speed): the J-15, J-16
			// and CV16/CV17 mods no longer repeat a search that finds nothing and a
			// log line every frame, nor the Z-20 add-on its search of the whole
			// scene every second; the AC-130's guns no longer search every plugin for
			// a mod that is not there at the first altitude order (ModRepeats.cs). ModRepeats=0 leaves them be.
			ModRepeats.Start(assembly, Policy.TextOption(lines, "ModRepeats", "1") == "1");
			// Default on (the same battle): missiles, bombs and torpedoes that
			// nobody has fired are called once in 32 steps (IdleWeapons.cs).
			// IdleWeapons=0 = each on every step. Never throws.
			IdleWeapons.Start(Policy.TextOption(lines, "IdleWeapons", "1") == "1");
			// Default on (30 Dec 2026, play test of 1.2.19): a patch of another mod
			// that names something this game version does not have, and so throws
			// on every call, is taken out (BrokenPatches.cs). BrokenPatches=0 leaves
			// every patch in. Never throws.
			BrokenPatches.Start(assembly, Policy.TextOption(lines, "BrokenPatches", "1") == "1");
			// Default on (the same battle, "each second is about 2 real seconds"): a slow frame at normal speed may make
			// two steps, so that the clock keeps up (ClockCatchUp.cs).
			// ClockCatchUp=0 = as the game has it. Never throws.
			ClockCatchUp.Start(assembly, Policy.TextOption(lines, "ClockCatchUp", "2"));
			// Default on (owner, 2 Jan 2027: "Smooth the gameplay through high time
			// warp"): slow frames from 4x to 10x make fewer, longer steps, none
			// longer than the game's own at 20x (WarpSteps.cs), and the unit
			// classes a contact can be are worked out once for each signature
			// (ContactClasses.cs). 0 = as the game has them. Neither throws.
			WarpSteps.Start(assembly, Policy.TextOption(lines, "WarpSteps", "1") == "1");
			ContactClasses.Start(assembly, Policy.TextOption(lines, "ContactClasses", "1") == "1");
			// Default on (owner, 19 Dec 2026: "MNO's own modern network"): modern
			// missiles with a link in flight follow the live contacts of their
			// side (MissileNetwork.cs, MissileNetworkRules.cs). NetworkGuidance=0
			// = guided as the game has it, and no hook goes in. Never throws.
			MissileNetwork.Start(assembly, Policy.TextOption(lines, "NetworkGuidance", "1") == "1");
			// Default on (owner, 26 Dec 2026: the map does not show the Dardanelles
			// or Istanbul's passage; 27 Dec: "a lot of the other major shipping
			// canals are not there or able to be traversed"): the straits and the
			// canals opened as the game unpacks their terrain tiles (Straits.cs,
			// StraitsData.g.cs). TurkishStraits=0 and ShippingCanals=0 keep the
			// game's heights there. Never throws.
			bool straits = Policy.TextOption(lines, "TurkishStraits", "1") == "1", canals = Policy.TextOption(lines, "ShippingCanals", "1") == "1";
			Straits.Start(assembly, straits, canals);
			// and Dynamic Campaign Mod's ship routes on that water (StraitsRoutes.cs),
			// over the map's edge, and round a canal too small for a ship or in
			// an enemy's waters (CanalRoutes.cs; CanalLimits=0 lets every ship through).
			StraitsRoutes.Start(assembly, straits, canals, Policy.TextOption(lines, "CanalLimits", "1") == "1");
			// Default on (owner, 27 Dec 2026: "MNO sets the turns through Suez, Panama
			// and the others for you in battles"): CanalWaypoints.cs, CanalWaypointsRules.cs.
			// CanalWaypoints=0 = every waypoint is the player's. Never throws.
			CanalWaypoints.Start(assembly, Policy.TextOption(lines, "CanalWaypoints", "1") == "1", straits, canals);
			// Default on (owner, 25 Dec 2026: an F-15EX's folded wheel stood out
			// of its bay): the MQ-25 Stingray mod puts its wheel and nose gear
			// scripts on every aircraft with parts of those names; now on the
			// Stingray only (StingrayWheels.cs). StingrayWheelsOnly=0 leaves
			// that mod as it is. Binds the mod on its own, never throws.
			StingrayWheels.Start(assembly, Policy.TextOption(lines, "StingrayWheelsOnly", "1") == "1");
			// An option, default off (owner, 25 Dec 2026): the B-21 Raider's position
			// lights and beacons stay dark (RaiderLights.cs). B21LightsOff=0 = the
			// lights as its author made them, and no hook goes in. Never throws.
			RaiderLights.Start(assembly, Policy.TextOption(lines, "B21LightsOff", "0") == "1");
			// 1.12, default on (owner card, 19 Dec 2026: "Merge every mod's
			// loadouts"): an aircraft offers every load any ticked mod lists
			// for it, not only the highest mod's list (LoadoutMerge.cs,
			// LoadoutMergeRules.cs). LoadoutMerge=0 keeps the game's rule.
			LoadoutMerge.Start(assembly, Policy.TextOption(lines, "LoadoutMerge", "1") == "1");
			// Default on (owner, 1 Jan 2027: saved and swappable loadouts for
			// ships and aircraft, in GCO, the campaigns, scenarios and the
			// mission editor). LauncherShare=0 leaves launchers of one kind
			// under several names apart, as the game has them (LauncherShare.cs);
			// SavedLoadouts=0 takes the saved ship loadouts out of the stores
			// editors (SavedLoadouts.cs); OwnAircraftLoadouts=0 takes the
			// player's own aircraft loadouts out (OwnAirLoads.cs). Each binds on
			// its own and never throws.
			if (Policy.TextOption(lines, "LauncherShare", "1") == "1") LauncherShare.Start(assembly);
			if (Policy.TextOption(lines, "SavedLoadouts", "1") == "1") SavedLoadouts.Start();
			if (Policy.TextOption(lines, "OwnAircraftLoadouts", "1") == "1")
			{
				OwnAirLoads.Start(assembly);
				// OwnLoadoutsForCommanders=0: GCO's commanders leave them alone (OwnAirLoadsStaff.cs).
				if (Policy.TextOption(lines, "OwnLoadoutsForCommanders", "1") == "1") OwnAirLoadsStaff.Start(assembly);
			}
			// Off until it has been seen in the game (owner, 2 Jan 2027: "mix and
			// match a loadout" in the Encyclopedia): "Build a loadout" on the main
			// menu's Encyclopedia, on the aircraft itself (EncyclopediaLoads.cs).
			// Needs OwnAircraftLoadouts. Never throws.
			if (Policy.TextOption(lines, "EncyclopediaLoadouts", "0") == "1") EncyclopediaLoads.Start(assembly);
			// Default on (owner, 19 Dec 2026: the topo overlay the same in the
			// campaign's task force planner and in battle): R.A.T.S. Topographic
			// Map also draws on the planning maps (campaign Task Force map, DCM's
			// campaign map, Instant Action setup) through its own mission session
			// (TopoCampaignMap.cs, TopoCampaignRules.cs), and since 23 Dec 2026 on
			// the mission editor's globe, where its own flat drawing no longer
			// fits (owner: "glitchy when zoomed out on the globe").
			// TopoCampaignMap=0 keeps it to battles and its own editor drawing.
			TopoCampaignMap.Start(assembly, Policy.TextOption(lines, "TopoCampaignMap", "1") == "1");
			// Default on (owner's play test of 23 Dec 2026, a GCO battle: "ui
			// overlapping"; Topographic Map's depth box lay on MNO's storm
			// text). MNO's map layers now share one box beside the cursor
			// (MapCursorNotes.cs, MapCursorRules.cs); with this on that box
			// stands clear of R.A.T.S. Topographic Map's cursor height box,
			// and on the campaign map Dynamic Campaign Mod's weather readout
			// does too (MapReadouts.cs). MapReadoutsApart=0: MNO's box stands
			// above the cursor whatever else shows, DCM's readout where it is.
			MapReadouts.Start(assembly, Policy.TextOption(lines, "MapReadoutsApart", "1") == "1");
			// Default on (owner, 1 Jan 2027: "open The citation button doesn't
			// appear to work"): a citation opened from Dynamic Campaign Mod's
			// Service Record comes up over it, not behind it (CitationFront.cs).
			// CitationInFront=0 leaves it out. Never throws.
			CitationFront.Start(assembly, Policy.TextOption(lines, "CitationInFront", "1") == "1");
			// Default on (owner card, 19 Dec 2026: "Self-maintaining base
			// first"): MNO's unit rules (integration/unit-rules/rules.json)
			// reach every unit as the game reads it, including mods MNO has
			// never seen, and only add keys a unit leaves unset (UnitRules.cs,
			// UnitRulesRules.cs). UnitRules=0 leaves the build-time patches only.
			UnitRules.Start(assembly, Policy.TextOption(lines, "UnitRules", "1") == "1");
			// Default on (owner, 31 Dec 2026: protection against every mod's
			// updates): a unit MNO ships as a whole copy of its author's file
			// gives way to the author's file once that has changed, with MNO's
			// own changes put on top (StaleCopies.cs). StaleCopies=0 keeps
			// MNO's copies as built.
			StaleCopies.Start(assembly, Policy.TextOption(lines, "StaleCopies", "1") == "1");
			// Default on (owner, 19 Dec 2026: in the mission editor "I want to
			// see all of these bases, locations, strategic points across the
			// globe, not just nicely shown in Europe. And the default time is
			// modern day"): a new mission starts today instead of in 1985, and
			// the editor's map also shows the game's other lists of places and
			// MNO's own (EditorDefaults.cs, EditorDefaultsRules.cs).
			// EditorModernDate=0 and EditorWorldPlaces=0 leave the editor as
			// the game ships it.
			EditorDefaults.Start(assembly, Policy.TextOption(lines, "EditorModernDate", "1"),
				Policy.TextOption(lines, "EditorWorldPlaces", "1"), fullName);
			// Default on (owner, 19 Dec 2026: the mission editor "fully capable
			// of fully integrated custom-built dynamically created Scenarios",
			// with every add-on's units and no list to keep by hand; card of
			// 23 Dec 2026: the next update carries features too). A unit with
			// DynamicGenerationMnoForce in its Campaign Values is drawn afresh
			// at every mission start from the units loaded (GeneratedForces.cs,
			// GeneratedForcesRules.cs). GeneratedForces=0 leaves each mission
			// the list written into it.
			GeneratedForces.Start(assembly, Policy.TextOption(lines, "GeneratedForces", "1") == "1");
			// Default on (owner's play test of 23 Dec 2026: the editor opens on
			// the whole globe with the names of 1,262 places in a heap): a
			// place is shown from the zoom at which its name has room, the
			// rest as the map is zoomed in (EditorPlaceZoom.cs,
			// EditorPlaceZoomRules.cs). EditorPlacesByZoom=added thins only
			// the places MNO adds, 0 shows every place at every zoom.
			EditorPlaceZoom.Start(assembly, Policy.TextOption(lines, "EditorPlacesByZoom", "1"));
			// Default on (owner, 27 Dec 2026: in the mission editor "you cannot
			// seem to turn the weather overlay on or customize it. Especially
			// can't see the world's ice state, which I imagine would dynamically
			// change based on what date you put in"): the editor's globe shows
			// the world's sea ice and weather for the mission's date, and a
			// small panel switches both, steps the time and places weather
			// (EditorWeatherMap.cs, EditorMapRules.cs). 0 leaves the editor's map alone.
			EditorWeatherMap.Start(assembly, Policy.TextOption(lines, "EditorWeatherMap", "1") == "1");
			// Default on (owner, 27 Dec 2026: "the last trace of the other F-47,
			// which still shows in the editor's air base hangar list"): the
			// editor's menu of aircraft for a hangar leaves out what is hidden
			// from the editor (EditorHangarList.cs). 0 = the game's own list.
			EditorHangarList.Start(assembly, Policy.TextOption(lines, "EditorHangarList", "1") == "1");
			// Default on (owner, 27 Dec 2026: "canal and upgraded world map for
			// everything like the bases in mission editor etc."): the canals, and
			// the editor's bases, places and MNO's sea names, on the planning maps,
			// the editor's, GCO's and the battle's (WorldPlaces.cs,
			// WorldPlacesRules.cs). WorldPlaces=canals draws the canals only, 0 nothing.
			WorldPlaces.Start(assembly, Policy.TextOption(lines, "WorldPlaces", "1"), fullName, straits, canals);
			// Default on (owner, 27 Dec 2026: "in house refined iterations of some
			// code mods"): MNO's own contacts window, strike planner and tactical
			// map layers (MnoTools.cs). 1 stands aside while the author's mod of
			// the same kind runs, 2 runs beside it, 0 is off.
			MnoTools.Start(assembly, (name, fallback) => Policy.TextOption(lines, name, fallback));
			// Default on (owner, 1 Jan 2027): missiles leave the pallet they are
			// dropped in although the Euromod Expansion Pack, whose plugin did
			// that, is missing from Steam, and PalletTargets=1 shares them out
			// over several targets (PalletRelease.cs). 0 = the game alone.
			if (Policy.TextOption(lines, "PalletRelease", "1") == "1") PalletRelease.Start(assembly, Policy.TextOption(lines, "PalletTargets", "1") != "0");
			// Default on (owner, 27 Dec 2026: "can we make this encyclopedia link
			// open potentially the HTML for the gallery so that I can go onto the
			// second screen while we're planning?"): the campaign's Encyclopedia
			// entry, a button on the menus before a battle and Ctrl+F1 open the MNO
			// Gallery in the browser (GalleryLink.cs). GalleryLink=0 leaves it out.
			GalleryLink.Start(assembly, (name, fallback) => Policy.TextOption(lines, name, fallback), fullName);
			// Default on (owner, 2 Jan 2027: "The idea of GCO having its own menu
			// button at the home screen"): GCO CAMPAIGN under the main menu's
			// CAMPAIGNS opens GCO's first page (GcoMenu.cs). GcoMenuButton=0 leaves
			// the menu as it is. Never throws.
			GcoMenu.Start(assembly, Policy.TextOption(lines, "GcoMenuButton", "1") == "1");
			// LOADOUTS on the main menu: the player's own aircraft loadouts and saved
			// ship loadouts without a mission (LoadoutsPage.cs). After the two it
			// shows. LoadoutsMenuButton=0 leaves the menu as it is.
			LoadoutsPage.Start(assembly, Policy.TextOption(lines, "LoadoutsMenuButton", "1") == "1");
			// Default on (owner, 2 Jan 2027: "for main menu label the encyclopedia as
			// loadout editor or something alike"). After every part that looks for
			// that entry. EncyclopediaMenuLabel=0 keeps the game's word.
			EncyclopediaLoads.Label(assembly, Policy.TextOption(lines, "EncyclopediaMenuLabel", "1") == "1");
			// Default on (owner, 30 Dec 2026: "Maybe add the custom portraits to
			// the task force campaigns"): the commander of a Task Force campaign
			// gets one of MNO's painted faces of their navy in the game's Service
			// Record window, to choose before the commander is confirmed and to
			// change after (TaskForcePortrait.cs). TaskForcePortraits=0 leaves the
			// window as the game makes it. Never throws.
			TaskForcePortrait.Start(assembly, Policy.TextOption(lines, "TaskForcePortraits", "1") == "1", fullName);
			// Default on (owner, 31 Dec 2026: "a pack for loading screens that will
			// follow the nation selected"): while a mission loads, the loading
			// screen shows a photograph of the player's nation from the MNO Gallery
			// (NationLoading.cs). NationLoadingScreens=0 leaves every loading screen
			// to the game's own draw. Never throws.
			NationLoading.Start(assembly, Policy.TextOption(lines, "NationLoadingScreens", "1") == "1", fullName);
			// Default on (owner, 28 Dec 2026: "games seemed to freeze loading into
			// the encyclodedia"): a window popped out with R.A.T.S. Pop-Out Windows
			// gets no larger than its monitor (PopOutSizeLimit.cs). The tactical
			// map and Pop-Out's picture made each other larger, up to 16384 x 16384.
			// PopOutSizeLimit=0 leaves the size to Pop-Out.
			PopOutSizeLimit.Start(assembly, Policy.TextOption(lines, "PopOutSizeLimit", "1") == "1");
			if (!Policy.OptionEnabled(lines, "CumulativeCombatCosts"))
			{
				return;
			}
			// Beta only. The 1.4.1 monitor route stayed off from 15 Nov (Unity drew no
			// IMGUI on the Pop-Out monitor). With Pop-Out Windows 2.0.1 and later the
			// F8 panel floats in a Noesis window of its own and is drawn through a
			// texture, so the button is on by default; StrikePopOut=0 in [Runtime]
			// removes it and StrikePopOutFlip=1 turns the picture over if a graphics
			// setup shows it upside down. ContactsPopOut=0 does the same for the
			// Contacts window's 'Pop out' button and its saved pop-out choice.
			CoordinatedStrikeRefinements.PopOutEnabled = Policy.TextOption(lines, "StrikePopOut", "1") == "1";
			StrikePopOut.Flip = Policy.TextOption(lines, "StrikePopOutFlip", "0") == "1";
			ContactWindowBridge.PopOutEnabled = Policy.TextOption(lines, "ContactsPopOut", "1") == "1";
			// From 0.9.3-261216 Contact Log's Contacts button covers its neighbour
			// on the unit panel; ContactsBarSlot=0 keeps Contact Log's placement.
			ContactBarSlot.Enabled = Policy.TextOption(lines, "ContactsBarSlot", "1") == "1";
			try
			{
				ContactWindowBridge.InstallHostPoll(assembly);
			}
			catch (Exception error)
			{
				Api.LogFailure("Independent Contacts startup unavailable", error);
			}
			try
			{
				F11CombatCosts.Install(assembly, Path.Combine(Path.GetDirectoryName(path), "SEST", "combat-history-v1.txt"));
			}
			catch (Exception error7)
			{
				Api.LogFailure("F11 cumulative combat costs not installed", error7);
			}
		}
		catch (Exception error8)
		{
			Api.LogFailure("inactive", error8);
		}
		finally
		{
			string took = StartupClock.End();
			if (took != null)
			{
				Api.Log(took);
			}
		}
	}
}
