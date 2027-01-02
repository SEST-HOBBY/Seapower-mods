using System;
using System.IO;
using System.Reflection;
using AnchorChain;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// MNO Ground War: the land war's pace and the ground missions of Global Command
// Operations, as a plugin of its own beside SEST Runtime Fixes, whose score
// record, F11 window and logs it uses. Nothing here acts in a battle or in any
// other campaign.
//
// Switches in sest_runtime.ini, [Runtime], all 1 when they are missing:
//   GroundWar=0          the plugin does nothing
//   GroundPace=0         Dynamic Campaign Mod's own pace, supply and crossings
//   GroundVehicles=0     Dynamic Campaign Mod's own vehicles in battles ashore
//   GroundMissions=0     no troops by road, rail and air, no page on F11
//   GroundMap=0          no roads on the campaign's globe
//   GroundGates=0        straits, canals and satellite stations give their holder nothing
//   GroundBattles=0      the commanders settle every battle for a place
//   GroundDivisions=0    a division goes where it was bought for, and nowhere else
[ACPlugin("io.github.sest-hobby.ground-war", "MNO Ground War", Plugin.Version, null, new[] { "io.github.sest-hobby.runtime-fixes" })]
public sealed class Plugin : IAnchorChainMod
{
    internal const string Version = "1.1.0";

    public void TriggerEntryPoint()
    {
        try
        {
            string pack = Directory.GetParent(typeof(Plugin).Assembly.Location).Parent.FullName;
            string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "usersettings.ini");
            if (!Policy.PackEnabled(File.ReadAllLines(settings), new DirectoryInfo(pack).Name)) return; // the Runtime says so in the log
            string[] lines = File.ReadAllLines(Path.Combine(pack, "plugins", "sest_runtime.ini"));
            bool Wanted(string option) => Policy.TextOption(lines, option, "1") == "1";
            if (!Wanted("GroundWar")) { Api.Log("MNO Ground War " + Version + " is switched off (GroundWar=0)"); return; }
            // The Runtime's own classes are used, so only the Runtime this was built with will do.
            if (Api.FileSha256Hex(BetaAssemblyPolicy.OriginalLocation(typeof(Api).Assembly)) != BuildPins.RuntimeSha256) { Api.Log("MNO Ground War " + Version + " not started: it belongs to another SEST Runtime Fixes. Update both, or let Steam check the Workshop files."); return; }
            if (!Wanted("WorldScore")) { Api.Log("MNO Ground War " + Version + " needs WorldScore=1, which keeps its record with the saved game"); return; }
            Assembly game = Api.FindType("SeaPower.ObjectBase").Assembly;
            Api.Log("MNO Ground War " + Version);
            if (Wanted("GroundPace")) WorldPace.Start(game);
            if (Wanted("GroundVehicles")) WorldBattalions.Start(game);
            if (!Wanted("GroundMissions")) return;
            WorldGround.WantGates = Wanted("GroundGates");
            WorldGround.Commanders = Policy.TextOption(lines, "GroundCommanders", "1");
            WorldGround.Trains = Wanted("GroundCommandersRail");
            WorldGround.Start(game);
            if (Wanted("GroundBattles")) WorldAttack.Start(game);
            if (Wanted("GroundDivisions")) WorldDivisions.Start(game);
            GroundPage.Add();
            if (Wanted("GroundMap")) Map(game);
        }
        catch (Exception ex) { Api.LogFailure("MNO Ground War not started; the campaign is as it was", ex); }
    }

    // By itself: on a build of the game without the globe its types are missing.
    private static void Map(Assembly game)
    {
        try { GroundMap.Start(game); } catch (Exception ex) { GroundMap.Stop(ex); }
    }
}
