// Test probe: the Anchor Chain class is internal, so Keel skips it and starts
// the public BepInEx entry instead. MNO's allow-list must keep it out.
using AnchorChain;
using BepInEx;

namespace ProbeInternalAc
{
    [ACPlugin("probe.internal-ac", "Probe internal AC", "1.0.0", new string[0], new string[0])]
    internal class Hidden : IAnchorChainMod { public void TriggerEntryPoint() { } }

    [BepInPlugin("probe.internal-ac.bep", "Probe internal AC backup", "1.0.0")]
    public class Visible : BaseUnityPlugin { }
}
