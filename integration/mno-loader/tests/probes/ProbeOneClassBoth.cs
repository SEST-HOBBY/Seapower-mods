// Test probe: one public class carries both attributes. Keel makes it a
// BepInEx entry, so MNO's allow-list must keep it out.
using AnchorChain;
using BepInEx;

namespace ProbeOneClassBoth
{
    [ACPlugin("probe.both", "Probe both", "1.0.0", new string[0], new string[0])]
    [BepInPlugin("probe.both.bep", "Probe both backup", "1.0.0")]
    public class Both : BaseUnityPlugin, IAnchorChainMod { public void TriggerEntryPoint() { } }
}
