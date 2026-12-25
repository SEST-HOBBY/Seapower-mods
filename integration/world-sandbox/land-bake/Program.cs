// Bakes land_cells.bin, land_raster.bin and land_borders.bin for a Dynamic
// Campaign Mod campaign with the mod's own LandBaker.BakeCampaign, the way its
// Campaign Editor does on save. See README.md.
// usage: land-bake <DynamicCampaignMod.dll> <campaign.json> <lowres.raw> <world folder> <out folder>
//        land-bake --hash <DynamicCampaignMod.dll> <campaign.json>
using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class Program
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    private static int Main(string[] args)
    {
        bool hashOnly = args.Length == 3 && args[0] == "--hash";
        if (!hashOnly && args.Length < 5)
        {
            Console.Error.WriteLine("usage: land-bake <DynamicCampaignMod.dll> <campaign.json> <lowres.raw> <world folder> <out folder>");
            Console.Error.WriteLine("       land-bake --hash <DynamicCampaignMod.dll> <campaign.json>");
            return 2;
        }
        int at = hashOnly ? 1 : 0;
        string dll = Path.GetFullPath(args[at]), campaign = Path.GetFullPath(args[at + 1]);
        Assembly dcm = Assembly.LoadFrom(dll);
        Type T(string n) => dcm.GetType(n, true);
        Type defT = T("DynamicCampaignMod.Core.Data.CampaignDefinition");
        Type mapT = T("DynamicCampaignMod.Core.Sim.LandMap");
        Type bakerT = T("DynamicCampaignMod.Core.Sim.LandBaker");
        Type sectorT = T("DynamicCampaignMod.Core.Sim.SectorMap");

        MethodInfo load = defT.GetMethods(Any).First(m => m.IsStatic && m.ReturnType == defT && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string) && m.Name != "FromText");
        object def = load.Invoke(null, new object[] { campaign });
        string wanted = (string)mapT.GetMethod("CampaignInputsHash", Any).Invoke(null, new[] { def });
        if (hashOnly)
        {
            Console.WriteLine(wanted);
            return 0;
        }
        string raw = Path.GetFullPath(args[2]), world = Path.GetFullPath(args[3]), outDir = Path.GetFullPath(args[4]);
        // EditorApi.Save: LandBaker.BakeCampaign(definition, LandBaker.LandHeights(definition,
        // heightmap), SectorMap.HeightmapHashOf(heightmap), world folder, campaign folder).
        object heights = bakerT.GetMethod("LandHeights", Any).Invoke(null, new[] { def, raw });
        string heightHash = (string)sectorT.GetMethod("HeightmapHashOf", Any).Invoke(null, new object[] { raw });
        Directory.CreateDirectory(outDir);
        object baker = bakerT.GetMethod("BakeCampaign", Any).Invoke(null, new[] { def, heights, heightHash, world, outDir });
        object map = bakerT.GetMembers(Any).Where(m => m.Name == "Map").Select(m => m is PropertyInfo p ? p.GetValue(baker) : ((FieldInfo)m).GetValue(baker)).First();
        Console.WriteLine(mapT.GetMethod("Summary", Any).Invoke(map, null));
        Console.WriteLine("campaign hash " + wanted + ", heightmap hash " + heightHash);
        return 0;
    }
}
