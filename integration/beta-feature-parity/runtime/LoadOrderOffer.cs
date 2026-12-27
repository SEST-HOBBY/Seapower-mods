using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Sest.RuntimeFixes;

// 1.18 (25 Dec 2026: a new player could not follow the usersettings.ini
// steps): the Mod Manager lists "MNO recommended order" under Mod Profiles by
// itself, with nothing to paste. Load, then Accept, as for any profile.
//
// Listing it writes nothing. Only Load on that one entry writes, through the
// game's own ini class and exactly as SaveLoadOrderProfile does it: the
// section [LoadOrderProfile_MNO recommended order], fresh from LOAD-ORDER.txt
// each time, so it is never an older MNO's list. The game then applies it.
// The mods in use, the player's own profiles and every other setting are the
// game's and the player's to change. Delete removes the section; the entry
// stays on offer while MNO is installed.
//
// The list also says what each line is. MNO's entry shows the installed version
// ("MNO recommended order (1.2.14)"). A saved MNO profile that does not know
// mods which joined MNO later says so ("MNO 1.2 (outdated: switches off 12
// mods)"): Load switches off every mod a profile does not name (owner, 27 Dec
// 2026: two MNO profiles in the panel and no way to tell the old one). Only the
// text shown changes: nothing is renamed, removed or refused, and Load, Save
// and Delete get the real name back. Save under MNO's own name goes to "My MNO
// order", because the next Load of MNO's entry would write over it.
//
// Started before the pack's own on/off check: on the first start after
// subscribing no mod is in usersettings.ini yet, which is when it is needed.
internal static class LoadOrderOffer
{
	internal const string HarmonyId = "io.github.sest-hobby.load-order-offer";

	internal static MethodInfo Names, Apply, Keep, Delete, Open, RemoveSection, Write, Save;

	private static readonly Dictionary<string, string> shown = new Dictionary<string, string>(StringComparer.Ordinal);

	private static List<string> ids;

	private static string version = "", settings, mods;

	private static bool failed;

	internal static void Bind(Assembly game)
	{
		Type manager = Api.Type(game, "SeaPower.FileManager");
		Type directories = Api.Type(game, "SeaPower.SearchDirectory");
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		Names = Api.Method(manager, "GetLoadOrderProfileNames", typeof(List<string>));
		Delete = Api.Method(manager, "DeleteLoadOrderProfile", typeof(void), typeof(string));
		Apply = null;
		Keep = null;
		foreach (MethodInfo method in manager.GetMethods(Api.All))
		{
			ParameterInfo[] parameters = method.GetParameters();
			if (parameters.Length != 2 || parameters[0].ParameterType != typeof(string)
				|| !parameters[1].ParameterType.IsGenericType || parameters[1].ParameterType.GetGenericArguments()[0] != directories)
			{
				continue;
			}
			if (method.Name == "ApplyLoadOrderProfile" && method.ReturnType == typeof(bool))
			{
				Apply = method;
			}
			if (method.Name == "SaveLoadOrderProfile" && method.ReturnType == typeof(void))
			{
				Keep = method;
			}
		}
		if (Apply == null || Keep == null)
		{
			throw new MissingMethodException("SeaPower.FileManager." + (Apply == null ? "Apply" : "Save") + "LoadOrderProfile(string, directories)");
		}
		Open = Api.Method(Api.Type(game, "SeaPower.Utils"), "openPersistentIniFile", ini, typeof(string), typeof(string), typeof(bool), typeof(bool));
		RemoveSection = Api.Method(ini, "RemoveSection", typeof(void), typeof(string));
		Write = Api.Method(ini, "writeValue", typeof(void), typeof(string), typeof(string), typeof(string));
		Save = Api.Method(ini, "saveFile", typeof(void), typeof(bool));
	}

	internal static void Start(Assembly game, bool enabled, string packFolder, string settingsFile)
	{
		if (!enabled)
		{
			Api.Log("load order entry in the Mod Manager off (LoadOrderOffer=0)");
			return;
		}
		try
		{
			ids = LoadOrderOfferRules.Read(File.ReadAllLines(Path.Combine(packFolder, "LOAD-ORDER.txt")));
			version = LoadOrderOfferRules.Version(File.ReadAllLines(Path.Combine(packFolder, "_info.ini")));
			settings = settingsFile;
			mods = Directory.GetParent(packFolder)?.FullName;
			Bind(game);
			// The list last: without the three others its lines would do nothing.
			Api.Hooks(Apply, typeof(LoadOrderOffer), "BeforeApply", null, HarmonyId);
			Api.Hooks(Keep, typeof(LoadOrderOffer), "BeforeSave", null, HarmonyId);
			Api.Hooks(Delete, typeof(LoadOrderOffer), "BeforeDelete", null, HarmonyId);
			Api.Hooks(Names, typeof(LoadOrderOffer), null, "AfterNames", HarmonyId);
			Api.Log("load order entry in the Mod Manager installed: \"" + LoadOrderOfferRules.Name + "\" " + version + ", " + ids.Count + " mods");
		}
		catch (Exception error)
		{
			Api.LogFailure("load order entry in the Mod Manager not installed; LOAD-ORDER.txt has the list to paste", error);
		}
	}

	private static void AfterNames(ref List<string> __result)
	{
		Dictionary<string, LoadOrderOfferRules.Saved> saved = null;
		try
		{
			// The file itself, as the game just read it: it does not cache here.
			saved = File.Exists(settings) ? LoadOrderOfferRules.Profiles(File.ReadAllLines(settings)) : null;
		}
		catch (Exception error)
		{
			if (!failed)
			{
				failed = true;
				Api.LogFailure("saved profiles not compared with MNO's list; their names are shown as they are", error);
			}
		}
		__result = LoadOrderOfferRules.Offered(__result, version, name => Left(saved, name), shown);
	}

	private static int Left(Dictionary<string, LoadOrderOfferRules.Saved> saved, string name)
	{
		LoadOrderOfferRules.Saved profile;
		if (saved == null || !saved.TryGetValue(name, out profile))
		{
			return 0;
		}
		int left = LoadOrderOfferRules.Left(profile, ids, id => Directory.Exists(Path.Combine(mods, id)));
		if (left > 0)
		{
			Api.Log("saved profile \"" + name + "\" is older than MNO " + version + ": Load would switch off " + left + " mods of its list");
		}
		return left;
	}

	private static void BeforeSave(ref string __0)
	{
		__0 = LoadOrderOfferRules.SaveAs(__0, shown);
	}

	private static void BeforeDelete(ref string __0)
	{
		__0 = LoadOrderOfferRules.Real(__0, shown);
	}

	private static void BeforeApply(ref string __0)
	{
		__0 = LoadOrderOfferRules.Real(__0, shown);
		if (!LoadOrderOfferRules.IsOffer(__0))
		{
			return;
		}
		try
		{
			object file = Open.Invoke(null, new object[4] { "", "usersettings.ini", true, false });
			if (file == null)
			{
				Api.Log("load order entry: the game could not open usersettings.ini");
				return;
			}
			string section = LoadOrderOfferRules.SectionPrefix + LoadOrderOfferRules.Name;
			RemoveSection.Invoke(file, new object[1] { section });
			foreach (KeyValuePair<string, string> row in LoadOrderOfferRules.Section(ids))
			{
				Write.Invoke(file, new object[3] { section, row.Key, row.Value });
			}
			Save.Invoke(file, new object[1] { false });
			Api.Log("load order entry: " + ids.Count + " mods handed to the Mod Manager; Accept there keeps them");
		}
		catch (Exception error)
		{
			Api.LogFailure("load order entry not written", error);
		}
	}
}
