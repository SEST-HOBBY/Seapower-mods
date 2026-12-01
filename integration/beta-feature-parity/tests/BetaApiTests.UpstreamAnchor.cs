using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnchorChain;
using Mono.Cecil;

// Capture review, 30 November 2026. Compare metadata without running the
// upstream loader or its Keel bridge. The bounded fork retains its own identity.
static partial class BetaApiTests
{
    static IEnumerable<string> PublicAnchorSurface(TypeDefinition type)
    {
        yield return "base " + (type.BaseType?.FullName ?? "");
        foreach (var item in type.Interfaces) yield return "interface " + item.InterfaceType.FullName;
        foreach (var item in type.Methods.Where(m => m.IsPublic))
            yield return "method " + item.FullName + " " + item.Attributes;
        foreach (var item in type.Fields.Where(f => f.IsPublic))
            yield return "field " + item.FullName + " " + item.Attributes;
        foreach (var item in type.Properties.Where(p => p.GetMethod?.IsPublic == true || p.SetMethod?.IsPublic == true))
            yield return "property " + item.FullName;
        foreach (var item in type.Events.Where(e => e.AddMethod?.IsPublic == true || e.RemoveMethod?.IsPublic == true))
            yield return "event " + item.FullName;
    }

    static void R6_UpstreamAnchor132(R6Context context)
    {
        string path = Path.Combine(context.Workshop, "3380210757/AnchorChain.dll");
        Check(ShaOf(path) == "5e5724b511d747fbaaf4002de6ce2a60562d86b80ba84ce52fe469daa8ce5e31",
            "Upstream Anchor Chain is the reviewed 30 November 1.3.2 image");
        using var upstream = ModuleDefinition.ReadModule(path);
        using var fork = ModuleDefinition.ReadModule(typeof(BetaAssemblyPolicy).Assembly.Location);
        Check(upstream.Assembly.Name.Version == new Version(1, 3, 2, 0) &&
            fork.Assembly.Name.Version == new Version(1, 1, 0, 0),
            "The updated external reference does not change the bounded fork identity");
        var publicTypes = Types(upstream.Types).Where(t => t.IsPublic || t.IsNestedPublic).ToArray();
        Check(publicTypes.Length == 6, "The reviewed upstream image exposes six public types");
        foreach (var type in publicTypes) {
            var own = Types(fork.Types).SingleOrDefault(t => t.FullName == type.FullName);
            Check(own != null && new HashSet<string>(PublicAnchorSurface(type)).SetEquals(PublicAnchorSurface(own)),
                "Bounded fork preserves the public contract of " + type.FullName);
        }
        var lines = PrepareLogged(context, path, out string prepared);
        Check(prepared == null && lines.Count == 0,
            "Upstream Anchor Chain remains an unstarted BepInEx image; its Keel bridge is not imported");
    }
}
