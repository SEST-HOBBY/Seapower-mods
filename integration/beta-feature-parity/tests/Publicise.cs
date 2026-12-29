using System.Linq;
using Mono.Cecil;

// Publicise <in.dll> <out.dll> <folder with what it refers to>: a copy with every type and member public, to
// compile a stand-in against Dynamic Campaign Mod's internal types. Only the
// compiler reads the copy; the tests run on the mod's own file.
static class Publicise
{
    static void Main(string[] args)
    {
        var folders = new DefaultAssemblyResolver();
        folders.AddSearchDirectory(args[2]);
        var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = folders });
        foreach (var t in module.GetTypes().ToList())
        {
            if (t.IsNested) t.IsNestedPublic = true; else t.IsPublic = true;
            foreach (var m in t.Methods) m.IsPublic = true;
            foreach (var f in t.Fields.Where(f => t.Events.All(e => e.Name != f.Name))) f.IsPublic = true;
        }
        module.Write(args[1]);
    }
}
