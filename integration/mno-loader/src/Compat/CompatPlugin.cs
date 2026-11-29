// A small BepInEx plugin entry, so the SEST mods can declare a hard
// dependency on MNO Compat (io.github.sest-hobby.mno-compat). Keel then keeps
// them out with a reason when the MNO Loader folder is switched off. It does
// nothing when it starts.
using BepInEx;

namespace MNO.Compat;

[BepInPlugin(CompatInfo.Guid, CompatInfo.Name, CompatInfo.Version)]
public sealed class CompatPlugin : BaseUnityPlugin
{
}

public static class CompatInfo
{
    public const string Guid = "io.github.sest-hobby.mno-compat";
    public const string Name = "MNO Compat";
    public const string Version = "1.0.0";
}
