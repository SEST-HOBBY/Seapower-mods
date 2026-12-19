namespace Sest.UiFixes
{
    internal static class DiagnosticModules
    {
        // Timing hooks only. Each entry is { assembly name, reviewed hash, ... }:
        // the other authors' mods from data/author-images.json (AuthorImages.cs),
        // and SEST's own Menu Background and Runtime Fixes.
        internal static readonly string[][] Known = Build();

        static string[][] Build()
        {
            var rows = new System.Collections.Generic.List<string[]>(AuthorImages.Every);
            rows.Add(new[] { "SEST.MenuBackground", "f55378b840e55ee9ee5f371727bc2e8d602347a4f0fc91c1fd557115037805df" });
            rows.Add(new[] { "SEST.RuntimeFixes", BuildPins.RuntimeSha256 });
            rows.Sort((a, b) => string.CompareOrdinal(a[0], b[0]));
            return rows.ToArray();
        }
    }
}
