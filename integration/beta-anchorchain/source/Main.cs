using System.Diagnostics.CodeAnalysis;
using BepInEx;
using SeaPower;
using System.Reflection;
using System.Threading;

namespace AnchorChain;


[BepInPlugin("io.github.seapower_modders.anchorchain", "AnchorChain", "1.1.0")]
public class AnchorChainLoader : BaseUnityPlugin, Preloader.IPluginLoader
{
	private static Dictionary<string, HashSet<ACPlugin>> _postLoadsCache = new();
	// Both R.A.T.S. items ship the same registered dependency. Bind this
	// exact shared image once, before either client's exported types are read.
	internal static IEnumerable<(string Path, bool Shared)> OrderSharedRigging(IEnumerable<string> paths) {
		var images = paths.ToList();
		var copies = images.Where(IsReviewedRigging).ToList();
		if (copies.Count != 0) yield return (copies[0], true);
		foreach (string path in images)
			if (!copies.Contains(path)) yield return (path, false);
	}
	private static bool IsReviewedRigging(string path) {
		if (!String.Equals(Path.GetFileName(path), "SeaPowerRigging.dll", StringComparison.OrdinalIgnoreCase))
			return false;
		try {
			// 1.0.1 (478fcaa8) and the copy Pop-Out Windows 2.0.1 bundles (bfb6e90c):
			// the same IL, rebuilt with a shorter informational version.
			string hash = BetaAssemblyPolicy.Hash(path);
			return hash == "478fcaa84845ec072be27a7d5cc20cf9f10ffd351b5561907ed98cafa5b36a6b"
				|| hash == "bfb6e90cc35904ec200f943ef8144895697f48348a0e312673986997a95231ef";
		}
		catch (IOException) { return false; }
		catch (UnauthorizedAccessException) { return false; }
	}

	// A list, so "first in Mod Manager order" is a contract, not HashSet insertion order.
	private static List<DirectoryInfo> _allDirectories = new();
	private static string _configPath = string.Empty;
	// A BepInEx fallback must never invoke plugins twice in one process.
	// 0 = not yet attempted; 1 = entered (including failure). One-shot by design.
	private static int _startOnce;
	private static readonly HashSet<string> ReservedSectionKeys = ["AnchorChain.State", "AnchorChain.ResetValues"];

	public void LoadPlugins()
	{
		if (Interlocked.CompareExchange(ref _startOnce, 1, 0) != 0) {
			Logger.LogWarning("Anchor Chain already attempted to load; ignoring repeated entry.");
			return;
		}
		try {
			LoadPluginsCore();
		} catch (Exception ex) {
			Logger.LogError($"Anchor Chain loader aborted safely: {ex}");
		}
	}

	private void LoadPluginsCore()
	{
		Dictionary<string, (ACPlugin, IAnchorChainMod)> recognizedPlugins = new();
		IniHandler userIni = new();
		IniHandler defaultIni = new();

		var rows = FileManager.Instance.Directories.Select(dir => (Directory: dir.DirectoryInfo, dir.IsChecked)).ToList();
		// As Anchor Chain 1.2.0 LoadPlugins IL_0036-IL_009a: no Anchor Chain mods when Anchor Chain itself is not ticked.
		if (!rows.Any(row => row.IsChecked && row.Directory?.Name == "3380210757")) {
			Logger.LogError("Anchor Chain setup failed: Anchor Chain (Workshop 3380210757) is not ticked in Mod Manager, so no Anchor Chain mods load, as with Anchor Chain 1.2.0.");
			return;
		}
		if (!Setup(rows)) {
			Logger.LogError($"Anchor Chain setup failed, aborting load.");
			return;
		}

		// First pass, registering plugin classes, configs, dependencies, and plugins to preload
		var files = _allDirectories.SelectMany(dir => Directory.GetFiles(dir.FullName, "*.dll", SearchOption.AllDirectories));
		// R16: one assembly name loads once, from its first copy in Mod Manager order.
		var duplicates = new BetaAssemblyPolicy.DuplicateGate();
		// R16: hash-pinned BepInEx-only Workshop plugins, started after the Anchor Chain plugins.
		var workshopBepIn = new List<(WorkshopBepInPlugin Pin, Type Type)>();
		// Taken before the scan: assemblies BepInEx or another loader loaded, not this loop's own.
		var loadedBefore = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToList();
		foreach (var image in OrderSharedRigging(files)) {
			string asmPath = image.Path;
			bool reserved = false;
			try {
				string prepared = BetaAssemblyPolicy.Prepare(asmPath, typeof(ObjectBase).Assembly.Location,
					Path.Combine(BepInEx.Paths.ConfigPath, "SEST-BetaAnchorChain"),
					message => Logger.LogWarning("[Beta compatibility] " + message));
				if (prepared == null) continue;
				if (!duplicates.Admit(asmPath, prepared, message => Logger.LogWarning("[Beta compatibility] " + message))) continue;
				// A copy of this assembly that BepInEx or another loader already loaded is the one copy.
				string loadedElsewhere = BetaAssemblyPolicy.DuplicateGate.LoadedElsewhere(asmPath, prepared, loadedBefore);
				if (loadedElsewhere != null) { Logger.LogWarning("[Beta compatibility] " + loadedElsewhere); continue; }
				reserved = true;
				// A nested loader's adapted companions load first, so its own by-name lookup finds them.
				foreach (string companion in BetaAssemblyPolicy.CompanionPreloads(asmPath))
					Logger.LogInfo("Preloaded companion " + Assembly.LoadFrom(companion).FullName + " for " + Path.GetFileName(asmPath));
				Assembly loaded = image.Shared ? Assembly.LoadFrom(prepared) : Assembly.LoadFile(prepared);
				reserved = false;
				Logger.LogInfo("Loaded assembly " + loaded.FullName);
				var pin = BetaAssemblyPolicy.WorkshopBepInFor(BetaAssemblyPolicy.Hash(asmPath));
				if (pin != null) {
					workshopBepIn.Add((pin, loaded.GetType(pin.TypeName, true)));
					Logger.LogInfo("Admitted Workshop BepInEx plugin " + pin.Name + " " + pin.Version + " (" + pin.Guid + ", Workshop " + pin.WorkshopId + ")"
						+ (pin.KeelStarterMarker ? "; its dependency on " + BetaAssemblyPolicy.KeelStubGuid + " (R.A.T.S. Keel's starter) is met by SEST's loader, which starts it; Keel is not used" : ""));
					continue;
				}

				foreach (Type plugin in (from x in loaded.GetExportedTypes() where x.GetInterfaces().Contains(typeof(IAnchorChainMod)) select x))
				{
					// All valid plugins should be annotated with ACPlugin
					ACPlugin pluginData = (ACPlugin)Attribute.GetCustomAttribute(plugin, typeof(ACPlugin));
					if (pluginData is null) continue;

					ACConfig configData = (ACConfig)Attribute.GetCustomAttribute(plugin, typeof(ACConfig));

					if (configData is not null && !LoadConfigs(pluginData, configData, userIni, defaultIni)) continue;

					// Set dependencies and incompatibilities
					pluginData.Dependencies =
						new(Attribute.GetCustomAttributes(plugin, typeof(ACDependency)).Cast<ACDependency>() ?? []);
					pluginData.Incompatibilities =
						new(Attribute.GetCustomAttributes(plugin, typeof(ACIncompatibility)).Cast<ACIncompatibility>() ?? []);

					// Ensure all preloads and postloads are dependencies
					pluginData.Dependencies.UnionWith(pluginData.Before.Select(x => new ACDependency(x, null, null)));
					pluginData.Dependencies.UnionWith(pluginData.After.Select(x => new ACDependency(x, null, null)));

					if (!recognizedPlugins.TryAdd(pluginData.GUID, (pluginData, (IAnchorChainMod)Activator.CreateInstance(plugin)))) {
						Logger.LogWarning($"Attempted to load a duplicate plugin: {pluginData.Name} ({pluginData.GUID})");
					}
				}
			}
			catch (Exception ex) {
				if (reserved) duplicates.Release(asmPath);
				Logger.LogWarning("Error loading assembly at path " + asmPath + ": " + ex);
			}
		}

		// Ensure all dependencies are met, and remove plugins missing dependencies
		RemoveUnmet(recognizedPlugins, message => Logger.LogWarning(message));

		// Cast all preloads to postloads and postloads to preloads
		foreach ((ACPlugin pluginData, IAnchorChainMod _) in recognizedPlugins.Values) {
			foreach (string plugin in pluginData.Before) {
				recognizedPlugins[plugin].Item1.After.Add(pluginData.GUID);
			}

			foreach (string plugin in pluginData.After) {
				recognizedPlugins[plugin].Item1.Before.Add(pluginData.GUID);
			}
		}

		// Screen for circular post loads
		bool circularLoad = false;
		foreach ((ACPlugin pluginData, IAnchorChainMod _) in recognizedPlugins.Values) {
			HashSet<ACPlugin> postLoads = FindAllPostLoads(pluginData, recognizedPlugins, new());
			if (postLoads.Contains(pluginData)) {
				Logger.LogError($"Aborting chainload; circular load order chain detected: {postLoads}");
				circularLoad = true;
			}
		}
		if (!circularLoad)
			RunPending(recognizedPlugins, message => Logger.LogInfo(message), message => Logger.LogError(message));
		// The pinned BepInEx plugins do not depend on the Anchor Chain graph, so a
		// cycle there does not hold them; a runner failure must not hide the Anchor Chain result.
		try {
			WorkshopBepInRunner.Start(workshopBepIn, message => Logger.LogInfo(message), message => Logger.LogError(message));
		} catch (Exception ex) {
			Logger.LogError("Workshop BepInEx plugins not started: " + ex.GetType().Name + ": " + ex.Message + ". Unit data retained.");
		}
		if (circularLoad) { return; }

		Logger.LogInfo($"Loaded AnchorChain V{((BepInPlugin)Attribute.GetCustomAttribute(typeof(AnchorChainLoader), typeof(BepInPlugin))).Version}!");
	}


	// Kept separate so the dependency and incompatibility screen can be exercised without Unity.
	// A plugin is removed only when a dependency is missing or mis-versioned, or a mod it names as incompatible is present.
	internal static void RemoveUnmet(Dictionary<string, (ACPlugin, IAnchorChainMod)> recognizedPlugins, Action<string> logWarning)
	{
		while (true) {
			HashSet<ACPlugin> toRemove = new();

			foreach ((ACPlugin pluginData, IAnchorChainMod _) in recognizedPlugins.Values) {
				foreach (ACDependency dependency in pluginData.Dependencies) {
					if (!recognizedPlugins.ContainsKey(dependency.GUID)) {
						logWarning($"Skipping mod \"{pluginData.Name}\" ({pluginData.GUID}); missing dependency \"{dependency.GUID}\"");
						toRemove.Add(pluginData);
						break;
					}
					if (!dependency.Contains(recognizedPlugins[dependency.GUID].Item1.Version)) {
						logWarning($"Skipping mod \"{pluginData.Name}\" ({pluginData.GUID}); mis-versioned dependency \"{dependency.GUID}\"");
						toRemove.Add(pluginData);
						break;
					}
				}

				foreach (ACIncompatibility incompatibility in pluginData.Incompatibilities) {
					if (recognizedPlugins.ContainsKey(incompatibility.GUID)) {
						logWarning($"Skipping mod \"{pluginData.Name}\" ({pluginData.GUID}); detected incompatible mod \"{incompatibility.GUID}\"");
						toRemove.Add(pluginData);
						break;
					}
				}
			}

			if (toRemove.Count == 0) {
				break;
			}

			foreach (ACPlugin pluginData in toRemove) {
				recognizedPlugins.Remove(pluginData.GUID);
			}
		}
	}


	// Kept separate so failures and dependency ordering can be exercised without Unity.
	internal static void RunPending(Dictionary<string, (ACPlugin, IAnchorChainMod)> recognizedPlugins,
		Action<string> logInfo, Action<string> logError)
	{
		// Get first "level" of plugins with no preloads
		HashSet<string> currentLevel = (from x in recognizedPlugins.Values where x.Item1.After.Count == 0 select x.Item1.GUID).ToHashSet() ?? new();
		HashSet<string> alreadyLoaded = new();
		HashSet<string> failedPlugins = new();
		int levelBudget = recognizedPlugins.Count + 1;

		while (true) {
			if (currentLevel.Count == 0) { break; }
			if (--levelBudget < 0) {
				logError("Aborting chainload: bounded progress budget exhausted.");
				break;
			}

			bool loadedOne = false;
			HashSet<string> toLoad = new();
			foreach (string guid in currentLevel) {
				(ACPlugin pluginData, IAnchorChainMod plugin) = recognizedPlugins[guid];
				if (pluginData.After.IsSubsetOf(alreadyLoaded)) {
					try {
						plugin.TriggerEntryPoint();
						logInfo($"Loaded plugin {pluginData.Name} ({pluginData.GUID})");
						toLoad.UnionWith(pluginData.Before);
						alreadyLoaded.Add(pluginData.GUID);
						loadedOne = true;
					}
					catch (Exception e) {
						// No retries in this process. A plugin can apply Harmony patches
						// before throwing, so invoking it again is unsafe.
						failedPlugins.Add(guid);
						logError($"Error loading plugin {pluginData.Name} ({pluginData.GUID}); skipped for this run: {e}");
					}
				}
			}

			currentLevel.UnionWith(toLoad);
			currentLevel.RemoveWhere(x => alreadyLoaded.Contains(x) || failedPlugins.Contains(x));

			if (!loadedOne && currentLevel.Count != 0) {
				logError($"Aborting chainload; no further progress possible: loaded={alreadyLoaded.Count}, failed={failedPlugins.Count}, pending={currentLevel.Count}");
				break;
			}
		}

	}


	private bool Setup(List<(DirectoryInfo Directory, bool IsChecked)> rows)
	{
		// As Anchor Chain 1.2.0: code loads only from Mod Manager folders that are ticked and present.
		List<DirectoryInfo> selected = SelectedDirectories(rows);
		foreach (DirectoryInfo dir in selected) {
			if (!_allDirectories.Contains(dir)) _allDirectories.Add(dir);
		}
		Logger.LogInfo($"Scanning {selected.Count} of {rows.Count} Mod Manager folders; not ticked or absent: "
			+ String.Join(", ", rows.Where(row => !selected.Contains(row.Directory)).Select(row => row.Directory?.Name)));

		_configPath = Path.Join(Globals._streamingAssetsPath.FullName, "ACConfigs");

		if (!Directory.Exists(_configPath)) {
			try {
				Directory.CreateDirectory(_configPath);
			} catch (Exception ex) {
				Logger.LogError($"Failed to create ACConfigs: {ex}");
				return false;
			}
		}

		return true;
	}


	// Anchor Chain 1.2.0 get_SelectedDirectories: SearchDirectory.IsChecked && DirectoryInfo.Exists, in Mod Manager order.
	internal static List<DirectoryInfo> SelectedDirectories(IEnumerable<(DirectoryInfo Directory, bool IsChecked)> rows) =>
		rows.Where(row => row.IsChecked && row.Directory is { Exists: true }).Select(row => row.Directory).ToList();


	private HashSet<ACPlugin> FindAllPostLoads(ACPlugin plugin, Dictionary<string, (ACPlugin, IAnchorChainMod)> recognizedPlugins, HashSet<ACPlugin> prev)
	{
		if (_postLoadsCache.TryGetValue(plugin.GUID, out HashSet<ACPlugin> cachedPostLoads)) {
			return cachedPostLoads;
		}

		if (!prev.Add(plugin)) { return [plugin]; }

		HashSet<ACPlugin> allPostLoads = new();

		foreach (string guid in plugin.After) {
			allPostLoads.UnionWith(FindAllPostLoads(recognizedPlugins[guid].Item1, recognizedPlugins, prev));
		}

		_postLoadsCache[plugin.GUID] = allPostLoads;
		return allPostLoads;
	}


	private bool LoadConfigs(ACPlugin pluginData, ACConfig configData, IniHandler userIni, IniHandler defaultIni)
	{
		string userPath = FindFile(pluginData.GUID + "_user.ini");
		string defaultPath = FindFile(pluginData.GUID + ".ini");

		// Any config-using plugin must have a default config
		if (defaultPath is null) {
			Logger.LogWarning($"Required reference config file missing: {pluginData.Name} ({pluginData.GUID})");
			return false;
		}

		// Make sure user config exists
		if (userPath is null) {
			userPath = Path.Join(_configPath, pluginData.GUID + "_user.ini");
			Logger.LogInfo($"Writing local config file: {pluginData.Name} ({pluginData.GUID})");

			try {
				File.Copy(defaultPath, userPath, true);
			} catch (Exception ex) {
				Logger.LogError($"Failed to create local config file: {pluginData.Name} ({pluginData.GUID}) | {ex.Message}");
				if (configData.Required) {
					return false;
				}
				Logger.LogInfo($"Failed to load config file: {pluginData.Name} ({pluginData.GUID})");
				return true;
			}
		}

		// Open now-ensured configs
		userIni.open(userPath);
		defaultIni.open(defaultPath);

		// Ensure config validity
		foreach ((string sectionName, Dictionary<string, string> section) in defaultIni.Data) {
			if (ReservedSectionKeys.Contains(sectionName)) continue;

			if (!userIni.doesSectionExist(sectionName)) {
				userIni.AddSection(sectionName, new());
				Logger.LogInfo($"Plugin config missing section: {pluginData.Name} ({pluginData.GUID})");
			}

			foreach (string key in section.Keys) {
				if (!userIni.doesKeyExist(sectionName, key)) {
					userIni.writeValue(sectionName, key, section[key]);
					Logger.LogInfo($"Plugin config missing key: {pluginData.Name} ({pluginData.GUID})");
				}
			}
		}

		// Process any config commands
		if (!defaultIni.readValue("AnchorChain.State", "hasReset", false)) {
			if (defaultIni.doesSectionExist("AnchorChain.ResetValues")) {
				foreach ((string section, string keys) in defaultIni.GetSectionKeyValues("AnchorChain.ResetValues")) {
					foreach (string key in keys.Split(",")) {
						userIni.writeValue(section, key, defaultIni.readValue(section, key, ""));
					}
				}
			}
			defaultIni.writeValue("AnchorChain.State", "hasReset", true);
		}

		// Save all config changes to disk
		userIni.saveFile(true);
		defaultIni.saveFile(true);

		return true;
	}


	public static string FindFile(string fileName) => FindIn(_allDirectories, _configPath, fileName);


	// As 1.2.0 FindFile: ticked folders first, then ACConfigs, which Mod Manager lists unticked but holds the user configs.
	internal static string FindIn(IEnumerable<DirectoryInfo> directories, string configPath, string fileName) =>
		directories.Select(dir => Path.Join(dir.FullName, fileName)).Append(Path.Join(configPath, fileName)).FirstOrDefault(File.Exists);
}


[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class ACPlugin([NotNull] string guid, string name, string version, string[] before = null, string[] after = null)
	: Attribute, IEquatable<ACPlugin>, IEquatable<string>
{
	[NotNull] public string GUID { get; } = guid;
	[NotNull] public string Name { get; } = name ?? "";
	[NotNull] public Version Version { get; } = new(version ?? "1.0");
	[NotNull] public HashSet<string> Before { get; } = before is null ? [] : [..before];
	[NotNull] public HashSet<string> After { get; } = after is null ? [] : [..after];
	[NotNull] public HashSet<ACDependency> Dependencies { get; internal set; } = new();
	[NotNull] public HashSet<ACIncompatibility> Incompatibilities { get; internal set;  } = new();


	public bool Equals(ACPlugin other) => other is not null && GUID == other.GUID;


	public bool Equals(string other) => other is not null && GUID == other;


	public override int GetHashCode() => GUID.GetHashCode();
}


[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public class ACDependency([NotNull] string guid, string min, string max) : Attribute
{
	public string GUID { get; } = guid;
	public Version MinVersion { get; } = min is null ? null : new Version(min);
	public Version MaxVersion { get; } = max is null ? null : new Version(max);


	public bool Contains([NotNull] Version version) =>
		(MinVersion is null || version >= MinVersion) && (MaxVersion is null || version <= MaxVersion);
}


[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public class ACIncompatibility([NotNull] string guid) : Attribute
{
	public string GUID { get; } = guid;
}


[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class ACConfig(bool required = true) : Attribute
{
	public bool Required { get; } = required;
}


public interface IAnchorChainMod
{
	public void TriggerEntryPoint();
}
