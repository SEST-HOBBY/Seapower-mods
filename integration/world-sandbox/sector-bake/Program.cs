// Bakes sectors.bin for a Dynamic Campaign Mod campaign with the mod's own
// SectorMap.Bake, the way its Campaign Editor does on save. See README.md.
// usage: sector-bake <DynamicCampaignMod.dll> <campaign.json> <lowres.raw> <out folder> [tool hash]
using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class Program
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    private static int Main(string[] args)
    {
        if (args.Length < 4)
        {
            Console.Error.WriteLine("usage: sector-bake <DynamicCampaignMod.dll> <campaign.json> <lowres.raw> <out folder> [tool hash]");
            return 2;
        }
        string dll = Path.GetFullPath(args[0]), campaign = Path.GetFullPath(args[1]), raw = Path.GetFullPath(args[2]), outDir = Path.GetFullPath(args[3]);
        Assembly dcm = Assembly.LoadFrom(dll);
        Type T(string n) => dcm.GetType(n, true);
        Type defT = T("DynamicCampaignMod.Core.Data.CampaignDefinition");
        Type mapT = T("DynamicCampaignMod.Core.Sim.SectorMap");
        Type heightT = T("DynamicCampaignMod.Core.Geo.Heightmap");
        Type editorT = T("DynamicCampaignMod.Core.Editor.EditorApi");

        MethodInfo load = defT.GetMethods(Any).First(m => m.IsStatic && m.ReturnType == defT && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string) && m.Name != "FromText");
        object def = load.Invoke(null, new object[] { campaign });
        object bounds = defT.GetField("bounds", Any).GetValue(def);
        object straits = defT.GetField("straits", Any).GetValue(def);
        object heights = heightT.GetMethod("Load", Any, null, new[] { bounds.GetType(), typeof(string) }, null).Invoke(null, new[] { bounds, raw });
        heights = heightT.GetMethod("Carve", Any).Invoke(heights, new[] { straits });
        object map = mapT.GetMethod("Bake", Any).Invoke(null, new[] { def, heights });
        string heightHash = (string)mapT.GetMethod("HeightmapHashOf", Any).Invoke(null, new object[] { raw });
        mapT.GetField("HeightmapHash", Any).SetValue(map, heightHash);
        // The two constants the Campaign Editor writes on save (EditorApi).
        mapT.GetField("ToolHash", Any).SetValue(map, args.Length > 4 ? args[4] : "e12854ceab6e9f3b");
        int rules = (int)mapT.GetField("RulesVersion", Any).GetRawConstantValue();
        mapT.GetField("Note", Any).SetValue(map, "SectorBake rules " + rules);
        Directory.CreateDirectory(outDir);
        mapT.GetMethod("Write", Any).Invoke(map, new object[] { outDir });
        Console.WriteLine(mapT.GetMethod("Summary", Any).Invoke(map, null));
        Console.WriteLine("campaign hash " + mapT.GetField("CampaignHash", Any).GetValue(map) + ", heightmap hash " + heightHash);
        return 0;
    }
}
