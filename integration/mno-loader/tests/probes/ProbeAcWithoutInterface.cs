// Test probe: the [ACPlugin] class does not implement IAnchorChainMod, so Keel
// has no Anchor Chain entry and starts the BepInEx entry. MNO's allow-list
// must keep it out.
using AnchorChain;
using BepInEx;

namespace ProbeAcWithoutInterface
{
    [ACPlugin("probe.no-interface", "Probe AC without interface", "1.0.0", new string[0], new string[0])]
    public class NotAMod { }

    [BepInPlugin("probe.no-interface.bep", "Probe AC without interface backup", "1.0.0")]
    public class Visible : BaseUnityPlugin { }
}
