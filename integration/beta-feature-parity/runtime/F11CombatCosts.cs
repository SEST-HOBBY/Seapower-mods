using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Security.Cryptography;
using Input = UnityEngine.Input;
using KeyCode = UnityEngine.KeyCode;

namespace Sest.RuntimeFixes;

internal static class F11CombatCosts
{

	private static bool attached;

	private static bool stopped;

	private static bool menuShown;

	private static bool wasLive;

	private static double nextAttach;

	private static double nextCapture;

	private static double nextLines;

	private static FieldInfo ready;

	private static FieldInfo visible;
	private static FieldInfo visibility;

	private static FieldInfo missionActive;

	private static FieldInfo mission;

	private static FieldInfo toggle;

	private static PropertyInfo missionPath;

	private static MethodInfo keyDown;


	private static CampaignCosts.CostView view;

	private static string campaignScope;

	private static double Now => (double)Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

	private static FieldInfo Field(Type type, string name, Type expected = null)
	{
		FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
		if (field == null || (expected != null && field.FieldType != expected))
		{
			throw new MissingFieldException(type.FullName, name);
		}
		return field;
	}

	internal static void Install(Assembly native, string historyPath)
	{
		CampaignCosts.BindMenu(native);
		CombatHistory.Open(historyPath);
        WorldOperations.Install(Path.Combine(Path.GetDirectoryName(historyPath), "world-service-v1.txt"));
		// Beta moved this value from a field to a property. Bind the exact
		// inspected getter instead of weakening the native-build guard.
		missionPath = BindMissionPath(native);
		MethodInfo target = Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void));
		MethodInfo target2 = Api.Method(Api.Type(native, "SeaPower.GameMain"), "OnDestroy", typeof(void));
		try
		{
			Api.Postfix(target, typeof(F11CombatCosts), "Poll", "io.github.sest-hobby.f11-cost-bootstrap");
			Api.Hooks(target2, typeof(F11CombatCosts), "BeforeDestroy", null, "io.github.sest-hobby.f11-cost-bootstrap");
			AppDomain.CurrentDomain.AssemblyLoad += TrackerLoaded;
		}
		catch
		{
			stopped = true;
			throw;
		}
		// AssemblyLoad only flags the tracker (TrackerLoaded); Poll and the
		// details shortcut run on GameMain.Update, where Noesis work is safe.
		try
		{
			Api.Postfix(target, typeof(F11CombatCosts), "PollDetails", "io.github.sest-hobby.cost-details");
		}
		catch (Exception error)
		{
			Api.LogFailure("Cost details shortcut unavailable", error);
		}
		// GameMain.Update runs only once a mission has been loaded, so a player who
		// went from the main menu straight to a campaign map had no F11 there. The
		// menus' own update attaches the same parts before any mission.
		try
		{
			Api.Postfix(Api.Method(Api.Type(native, "SeapowerUI.ViewModels.MenuSystemViewModel"), "Update", typeof(void)),
				typeof(F11CombatCosts), "PollMenus", "io.github.sest-hobby.f11-cost-menus");
		}
		catch (Exception error)
		{
			Api.LogFailure("F11 on campaign maps waits for the first mission", error);
		}
		Api.Log("F11 campaign panel awaiting the enabled Combat Cost Tracker");
	}

	internal static PropertyInfo BindMissionPath(Assembly native)
	{
		var property = Api.Type(native, "SeaPower.Globals").GetProperty("currentMissionFilePath", Api.All);
		if (property == null || property.PropertyType != typeof(string) ||
		    property.GetGetMethod(true) == null || !property.GetGetMethod(true).IsStatic)
			throw new MissingMemberException("beta Globals.currentMissionFilePath property");
		return property;
	}

	// AssemblyLoad can run on a worker thread. Only signal here. Running
	// Poll inline can re-enter campaign UI and Harmony while a DLL is loading.
	private static int trackerPending;

	private static void TrackerLoaded(object sender, AssemblyLoadEventArgs args)
	{
		if (IsTrackerName(args.LoadedAssembly.GetName().Name))
			Interlocked.Exchange(ref trackerPending, 1);
	}

	// The author ships the tracker on its own (assembly CombatCosts) and, from
	// 26 Dec 2026, inside the Anchorchain Expansion Pack (CombatCosts.ACPack).
	internal static bool IsTrackerName(string name) =>
		name != null && name.StartsWith("CombatCosts", StringComparison.OrdinalIgnoreCase);

	// Both trackers can be on at once, and each would answer F11 with its own
	// panel. MNO uses one: a tracker whose plugin started before one that only
	// loaded, then the image later in the reviewed list (the newer version).
	// -1 when none is reviewed. Pure, so the tests can call it.
	internal static int ChooseTracker(string[] hashes, bool[] started, string[] reviewed)
	{
		int best = -1, bestRank = -1;
		for (int i = 0; i < hashes.Length; i++)
		{
			int listed = Array.IndexOf(reviewed, hashes[i]);
			if (listed < 0) continue;
			int rank = listed + (started[i] ? reviewed.Length : 0);
			if (rank > bestRank) { best = i; bestRank = rank; }
		}
		return best;
	}

	private static bool Started(Assembly tracker)
	{
		var field = tracker.GetType("WeaponCostsMod.Plugin", throwOnError: false)?.GetField("started", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
		return field != null && field.FieldType == typeof(bool) && (bool)field.GetValue(null);
	}

	private static Assembly bound;
	private static readonly System.Collections.Generic.HashSet<Assembly> aside = new System.Collections.Generic.HashSet<Assembly>();

	// A second reviewed tracker neither polls F11 nor draws. Its files, its
	// settings and the game are untouched; an unreviewed one is left alone.
	private static void StandAside(Assembly tracker, string hash)
	{
		if (!aside.Add(tracker)) return;
		if (!AuthorFit.FitsFile("CombatCosts", "F11 campaign costs", AnchorChain.BetaAssemblyPolicy.OriginalLocation(tracker), hash))
		{
			Api.Log("A second Combat Cost Tracker " + hash + " is not reviewed and keeps its own F11 panel; untick one of the two in the Mod Manager.");
			return;
		}
		Type type = Api.Type(tracker, "WeaponCostsMod.Overlay");
		Api.Hooks(Api.Method(type, "Update", typeof(void)), typeof(F11CombatCosts), "Quiet", null, "io.github.sest-hobby.second-cost-tracker");
		Api.Hooks(Api.Method(type, "OnGUI", typeof(void)), typeof(F11CombatCosts), "Quiet", null, "io.github.sest-hobby.second-cost-tracker");
		Api.Log("Two Combat Cost Trackers are on: " + tracker.GetName().Name + " " + tracker.GetName().Version + " stands aside, one F11 window remains.");
	}

	internal static bool Quiet() => false;

	internal static void PollMenus()
	{
		WorldOperations.Poll();
		AttachTracker();
	}

	internal static void Poll()
	{
        WorldOperations.Poll();
        CoordinatedStrikeRefinements.Poll();
		AttachTracker();
	}

	private static void AttachTracker()
	{
		if (stopped) return;
		// Once attached, only a tracker that loads later needs a look.
		if (Volatile.Read(ref trackerPending) == 0 && (attached || Now < nextAttach))
		{
			return;
		}
		Interlocked.Exchange(ref trackerPending, 0);
		// The tracker's AssemblyLoad flag (TrackerLoaded) brings the next scan
		// forward; the timed rescan is only the fallback for a renamed image,
		// so it need not walk every loaded assembly each second.
		nextAttach = Now + 5.0;
		try
		{
			var found = new System.Collections.Generic.List<Assembly>();
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
				if (assembly.GetType("WeaponCostsMod.Overlay", throwOnError: false) != null) found.Add(assembly);
			if (found.Count == 0)
			{
				OwnKey(true, "no Combat Cost Tracker is on");
				return;
			}
			var hashes = new string[found.Count];
			var started = new bool[found.Count];
			for (int i = 0; i < hashes.Length; i++)
			{
				hashes[i] = Api.FileSha256Hex(AnchorChain.BetaAssemblyPolicy.OriginalLocation(found[i]));
				started[i] = Started(found[i]);
			}
			if (!attached)
			{
				// A tracker newer than this MNO counts as known when the code MNO
				// touches in it is unchanged (AuthorFit.cs); it ranks as the newest.
				var known = new System.Collections.Generic.List<string>(AuthorImages.CombatCosts);
				for (int i = 0; i < hashes.Length; i++)
					if (!known.Contains(hashes[i]) && AuthorFit.FitsFile("CombatCosts", "F11 campaign costs", AnchorChain.BetaAssemblyPolicy.OriginalLocation(found[i]), hashes[i]))
						known.Add(hashes[i]);
				int choice = ChooseTracker(hashes, started, known.ToArray());
				if (choice < 0)
				{
					// A tracker version MNO has not seen: MNO's window needs nothing
					// from it but the price lists, so F11 is MNO's and the tracker's
					// panel stays closed. Where that cannot be done, the tracker
					// keeps F11 and MNO's window has Shift+F11.
					stopped = true;
					AppDomain.CurrentDomain.AssemblyLoad -= TrackerLoaded;
					string which = "Combat Cost Tracker " + string.Join(", ", hashes) + " is a version MNO does not know";
					bool ours = true;
					foreach (Assembly tracker in found) ours &= Hush(tracker);
					OwnKey(ours, which);
					return;
				}
				bound = found[choice];
				if (detailsShown) { DismissDetails(); NativeCombatSurface.Close(); }
				Bind(bound);
				Type type = Api.Type(bound, "WeaponCostsMod.Overlay");
				Api.Postfix(Api.Method(type, "Update", typeof(void)), typeof(F11CombatCosts), "AfterUpdate", "io.github.sest-hobby.cumulative-combat-costs");
				Api.Hooks(Api.Method(type, "OnGUI", typeof(void)), typeof(F11CombatCosts), "BeforeGUI", null, "io.github.sest-hobby.cumulative-combat-costs");
				Api.Log("F11 campaign combat costs installed: compact mission panel with a Details switch to the full window, and complete scrollable campaign history");
			}
			for (int i = 0; i < hashes.Length; i++)
			{
				if (found[i] == bound) continue;
				try { StandAside(found[i], hashes[i]); }
				catch (Exception error) { Api.LogFailure("The second Combat Cost Tracker keeps its own F11 panel", error); }
			}
		}
		catch (Exception error)
		{
			AppDomain.CurrentDomain.AssemblyLoad -= TrackerLoaded;
			stopped = true;
			attached = false;
			Api.LogFailure("F11 campaign totals not installed; original tracker retained", error);
		}
	}

	// MNO's window without a tracker it knows: it reads MNO's own game and
	// debrief records and the price lists, and calls nothing in a tracker.
	private static volatile bool detailsAvailable;
	private static bool detailsShown, detailsLive;
	// ownKey: plain F11 is this window's. hushed: a tracker of an unknown
	// version is kept from drawing and from answering F11.
	private static bool ownKey;
	private static bool hushed;
	private static bool ownFailed;
	private static double nextOwnCapture;

	private static void OwnKey(bool ours, string why)
	{
		if (ownFailed || (detailsAvailable && ownKey == ours)) return;
		NativeCombatSurface.Bind();
		ownKey = ours;
		hushed = ours;
		detailsAvailable = true;
		Api.Log(why + "; " + (ours ? "F11 opens MNO's own cost window" : "it keeps F11, and Shift+F11 opens MNO's own cost window"));
	}

	// Only the two calls Unity makes on every panel of this kind are held back,
	// by name and shape; false leaves the tracker as it is.
	internal static bool Hush(Assembly tracker)
	{
		try
		{
			Type type = Api.Type(tracker, "WeaponCostsMod.Overlay");
			MethodBase update = Api.Method(type, "Update", typeof(void)), draw = Api.Method(type, "OnGUI", typeof(void));
			Api.Hooks(update, typeof(F11CombatCosts), nameof(Unhushed), null, "io.github.sest-hobby.unknown-cost-tracker");
			Api.Hooks(draw, typeof(F11CombatCosts), nameof(Unhushed), null, "io.github.sest-hobby.unknown-cost-tracker");
			return true;
		}
		catch (Exception error)
		{
			Api.LogFailure("the Combat Cost Tracker keeps its own panel", error);
			return false;
		}
	}

	// False skips the tracker's method. When MNO's window fails, the tracker is back at once.
	internal static bool Unhushed() => !hushed;

	private static double refreshDetails;
	private static int detailsScene;
	private static CampaignCosts.CostView details;
	// One price catalogue per visit of the details window. A build reads eight
	// merged catalogue files, hundreds of milliseconds on a large mod list, and
	// the UI cache only covers tracker builds it has inspected. Closing the
	// window drops the catalogue, so opening it again reads the files afresh.
	private static CombatPrices detailsPrices;
	// Constants, so the view model sees the same string object at every refresh.
	private const string LiveDetailsSubtitle = "Current mission | Shift+F11 closes | Drag the title bar to move";
	private const string CampaignDetailsSubtitle = "Campaign | Shift+F11 closes | Drag the title bar to move";
	private const string LiveOwnSubtitle = "Current mission | F11 closes | Drag the title bar to move";
	private const string CampaignOwnSubtitle = "Campaign | F11 closes | Drag the title bar to move";
	private static readonly Action DismissDetails = () => { detailsShown = false; details = null; detailsPrices = null; };

	internal static bool DetailsChord(bool shift, bool ctrl, bool alt, bool own) => shift != own && !ctrl && !alt;

	internal static void PollDetails()
	{
		if (!detailsAvailable || attached) return;
		try
		{
			if (NoesisTeardown.InProgress || WorldOperations.StrategicActive)
			{
				DismissDetails();
				return;
			}
			bool pressed = Input.GetKeyDown(KeyCode.F11) && DetailsChord(
				Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
				Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
				Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt), ownKey);
			// The tracker's own update records the battle when MNO is bound to it.
			if (ownKey && Now >= nextOwnCapture)
			{
				nextOwnCapture = Now + 0.5;
				Record(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "mission");
			}
			if (!pressed && !detailsShown) return;
			var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
			if (detailsShown && (pressed || activeScene.handle != detailsScene))
			{
				DismissDetails();
				NativeCombatSurface.Close();
				return;
			}
			double now = Now;
			if (!detailsShown || now >= refreshDetails)
			{
				string scene = activeScene.name;
				bool live = scene == "mission";
				if (!live && (!ContactWindowBridge.IsReturnScene(scene) || !CampaignCosts.TaskForceMenuAvailable()))
				{
					if (detailsShown) NativeCombatSurface.Close();
					DismissDetails();
					return;
				}
				if (!NativeCombatSurface.EnsureReady(live)) return;
				detailsLive = live;
				detailsScene = activeScene.handle;
				if (detailsPrices == null) detailsPrices = CampaignCosts.Catalogue();
				CombatGameRecord current = live ? CampaignCosts.CaptureLive("Current mission") : null;
				details = live ? CampaignSoFar.Added(CampaignCosts.PricedLiveView(current, detailsPrices), current, detailsPrices)
					: CampaignCosts.PricedCampaignView(CampaignCosts.SavedGames(), detailsPrices);
				if (details.Subtitle == null) details.Subtitle = ownKey ? (live ? LiveOwnSubtitle : CampaignOwnSubtitle) : live ? LiveDetailsSubtitle : CampaignDetailsSubtitle;
				detailsShown = true;
				refreshDetails = now + (live ? 0.5 : 2.0);
			}
			NativeCombatSurface.Tick(detailsLive, true, details, detailsLive ? "details-live" : "details-campaign", DismissDetails, now, compactScope: ownKey && detailsLive);
		}
		catch (Exception error)
		{
			detailsAvailable = false;
			ownFailed = true;
			hushed = false;
			DismissDetails();
			Api.LogFailure("MNO's own cost window disabled; a tracker keeps its own panel", error);
			try { NativeCombatSurface.Close(); } catch (Exception closeError) { Api.LogFailure("Cost details cleanup", closeError); }
		}
	}

	private static void Record(bool live)
	{
		CombatGameRecord capture = null;
		if (live)
		{
			string path = missionPath == null ? null : (string)missionPath.GetValue(null, null);
			capture = CampaignCosts.CaptureLive(MissionName(path));
		}
		// The player's side is a new object in every battle, so it tells battles apart.
		CombatHistory.Observe(capture?.Context, capture?.Context == null ? null : capture);
	}

	internal static string MissionName(string path)
	{
		string name = string.IsNullOrWhiteSpace(path) ? "Game" : Path.GetFileNameWithoutExtension(path);
		return name.Length > 256 ? name.Substring(0, 256) : name;
	}

	internal static void BeforeDestroy()
	{
		NativeCombatSurface.Close();
		if (CombatHistory.CurrentId != null)
		{
			try
			{
				CombatHistory.Refresh(CampaignCosts.CaptureLive("Game"));
			}
			catch (Exception error)
			{
				Api.LogFailure("final game cost refresh unavailable", error);
			}
			CombatHistory.Finish();
		}
	}

	internal static void Bind(Assembly tracker)
	{
		Type type = Api.Type(tracker, "WeaponCostsMod.Overlay");
		ready = Field(type, "ready", typeof(bool));
		visibility = Field(type, "visibility");
		visible = Field(visibility.FieldType, "Expanded", typeof(bool));
		missionActive = Field(type, "missionActive", typeof(bool));
		mission = Field(type, "mission");
		toggle = Field(type, "toggle");
		Type type2 = Api.FindType("UnityEngine.Input");
		Type type3 = Api.FindType("UnityEngine.KeyCode");
		keyDown = Api.Method(type2, "GetKeyDown", typeof(bool), type3);
		NativeCombatSurface.Bind();
		attached = true;
		stopped = false;
		menuShown = false;
		wasLive = false;
		nextLines = (nextCapture = 0.0);
		view = null;
		campaignScope = null;
	}

	private static bool Modified() =>
		Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
		Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ||
		Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

	internal static void AfterUpdate(object __instance)
	{
        WorldOperations.Poll();
        if (WorldOperations.StrategicActive) return;
		if (!attached || stopped || !(bool)ready.GetValue(__instance))
		{
			return;
		}
		try
		{
			bool flag = (bool)missionActive.GetValue(__instance);
			if (!NativeCombatSurface.EnsureReady(flag))
			{
				return;
			}
			if (flag != wasLive)
			{
				menuShown = false;
				wasLive = flag;
				nextLines = 0.0;
				view = null;
				NativeCombatSurface.Close();
			}
			if (!flag && (bool)keyDown.Invoke(null, new object[1] { toggle.GetValue(__instance) }) && !Modified() && CampaignCosts.TaskForceMenuAvailable())
			{
				menuShown = !menuShown;
				nextLines = 0.0;
			}
			if (Now >= nextCapture)
			{
				nextCapture = Now + 0.5;
				string text2 = MissionName((!(missionPath == null)) ? ((string)missionPath.GetValue(null, null)) : null);
				CombatHistory.Observe((!flag) ? null : mission.GetValue(__instance), (!flag) ? null : CampaignCosts.CaptureLive(text2));
			}
			SyncWindow(__instance, flag);
		}
		catch (Exception error)
		{
			NativeCombatSurface.Close();
			stopped = true;
			Api.LogFailure("native cost window unavailable; original tracker retained", error);
		}
	}

	// The tracker counts a mission as running while it still loads and while it
	// closes, when MNO's window cannot be drawn: its own panel then showed for a
	// moment (owner, 29 Dec 2026). It stays hidden for as long as F11 is MNO's,
	// and returns only when MNO's window has failed.
	internal static bool BeforeGUI() => !attached || stopped || NativeCombatSurface.Failed;

	private static void SyncWindow(object owner, bool live)
	{
		bool flag = (live ? ((bool)visible.GetValue(visibility.GetValue(owner))) : (menuShown && CampaignCosts.TaskForceMenuAvailable()));
		string text = (live ? "live" : ((!flag) ? campaignScope : CampaignCosts.CurrentSource()));
		if (text != campaignScope)
		{
			campaignScope = text;
			view = null;
			nextLines = 0.0;
		}
		if (flag && (view == null || Now >= nextLines))
		{
			view = ((!live) ? CampaignCosts.CampaignView(CampaignCosts.SavedGames()) : CampaignCosts.LiveView(CampaignCosts.CaptureLive("Current mission")));
			nextLines = Now + ((!live) ? 2.0 : 0.5);
		}
		// A mission opens as the compact panel in MNO's wording; its Details
		// button opens the full window. The campaign history is always full.
		NativeCombatSurface.Tick(live, flag, view, text, flag ? OnClosed(owner, live) : null, Now, compactScope: live);
	}

	// Keep the captured owner out of the per-frame closed-window path.
	private static Action OnClosed(object owner, bool live)
	{
		return delegate
		{
			if (live)
			{
				visible.SetValue(visibility.GetValue(owner), false);
			}
			else
			{
				menuShown = false;
			}
		};
	}
}
