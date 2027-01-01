// UnityEngine.CoreModule for CatalogGuardTests: the two calls CatalogGuard makes.
using System.Collections.Generic;
namespace UnityEngine
{
    public static class Debug
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Log(object o) { Lines.Add("" + o); }
        public static void LogWarning(object o) { Lines.Add("WARNING " + o); }
    }
}
