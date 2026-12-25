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
// Started before the pack's own on/off check: on the first start after
// subscribing no mod is in usersettings.ini yet, which is when it is needed.
internal static class LoadOrderOffer
{
	internal const string HarmonyId = "io.github.sest-hobby.load-order-offer";

	internal static MethodInfo Names, Apply, Open, RemoveSection, Write, Save;

	private static List<string> ids;

	internal static void Bind(Assembly game)
	{
		Type manager = Api.Type(game, "SeaPower.FileManager");
		Type directories = Api.Type(game, "SeaPower.SearchDirectory");
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		Names = Api.Method(manager, "GetLoadOrderProfileNames", typeof(List<string>));
		Apply = null;
		foreach (MethodInfo method in manager.GetMethods(Api.All))
		{
			ParameterInfo[] parameters = method.GetParameters();
			if (method.Name == "ApplyLoadOrderProfile" && method.ReturnType == typeof(bool) && parameters.Length == 2 && parameters[0].ParameterType == typeof(string)
				&& parameters[1].ParameterType.IsGenericType && parameters[1].ParameterType.GetGenericArguments()[0] == directories)
			{
				Apply = method;
			}
		}
		if (Apply == null)
		{
			throw new MissingMethodException("SeaPower.FileManager.ApplyLoadOrderProfile(string, directories)");
		}
		Open = Api.Method(Api.Type(game, "SeaPower.Utils"), "openPersistentIniFile", ini, typeof(string), typeof(string), typeof(bool), typeof(bool));
		RemoveSection = Api.Method(ini, "RemoveSection", typeof(void), typeof(string));
		Write = Api.Method(ini, "writeValue", typeof(void), typeof(string), typeof(string), typeof(string));
		Save = Api.Method(ini, "saveFile", typeof(void), typeof(bool));
	}

	internal static void Start(Assembly game, bool enabled, string packFolder)
	{
		if (!enabled)
		{
			Api.Log("load order entry in the Mod Manager off (LoadOrderOffer=0)");
			return;
		}
		try
		{
			ids = LoadOrderOfferRules.Read(File.ReadAllLines(Path.Combine(packFolder, "LOAD-ORDER.txt")));
			Bind(game);
			// Load first: without it the entry would do nothing.
			Api.Hooks(Apply, typeof(LoadOrderOffer), "BeforeApply", null, HarmonyId);
			Api.Hooks(Names, typeof(LoadOrderOffer), null, "AfterNames", HarmonyId);
			Api.Log("load order entry in the Mod Manager installed: \"" + LoadOrderOfferRules.Name + "\", " + ids.Count + " mods");
		}
		catch (Exception error)
		{
			Api.LogFailure("load order entry in the Mod Manager not installed; LOAD-ORDER.txt has the list to paste", error);
		}
	}

	private static void AfterNames(ref List<string> __result)
	{
		__result = LoadOrderOfferRules.Offered(__result);
	}

	private static void BeforeApply(object[] __args)
	{
		if (!LoadOrderOfferRules.IsOffer(__args[0] as string))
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
