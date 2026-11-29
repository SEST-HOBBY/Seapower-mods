// Test probe, the control: a public Anchor Chain entry with a BepInEx backup
// entry in another class. Keel drops the backup, so MNO leaves it Unchanged.
using AnchorChain;
using BepInEx;

namespace ProbeExportedAc
{
    [ACPlugin("probe.exported-ac", "Probe exported AC", "1.0.0", new string[0], new string[0])]
    public class Mod : IAnchorChainMod { public void TriggerEntryPoint() { } }

    [BepInPlugin("probe.exported-ac.bep", "Probe exported AC backup", "1.0.0")]
    public class Backup : BaseUnityPlugin { }
}
