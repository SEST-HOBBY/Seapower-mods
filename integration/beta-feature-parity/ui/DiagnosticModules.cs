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
            rows.Add(new[] { "SEST.MenuBackground", "9dfd561db256aaa2455ff0039783b46cfbaf113b641c97f0815121d3a4502515" });
            rows.Add(new[] { "SEST.RuntimeFixes", BuildPins.RuntimeSha256 });
            rows.Sort((a, b) => string.CompareOrdinal(a[0], b[0]));
            return rows.ToArray();
        }
    }
}
