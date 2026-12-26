using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The words and the decision of LoaderCheck.cs, without the game.
internal static class LoaderCheckRules
{
    internal const string LoaderId = "io.github.sest-hobby.mno-loader";
    internal const string Header = "MNO: some mods started without their fixes";
    private const int Named = 4;

    // An image MNO Loader made: Keel keeps them in BepInEx/cache/<Keel's folder>/<compat pack id>/...
    internal static bool FromLoader(string location) =>
        (location ?? "").Split('/', '\\').Contains(LoaderId, StringComparer.OrdinalIgnoreCase);

    // MNO Loader's own table, "<source SHA-256> <what it is>" a line, down to
    // the images it never lets start as published on a reviewed game build:
    // those it adapts and those it holds. A pin alone starts as published.
    internal static HashSet<string> NeverAsPublished(IEnumerable<string> roles)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (string line in roles ?? Enumerable.Empty<string>())
        {
            int space = (line ?? "").IndexOf(' ');
            if (space != 64) continue;
            foreach (string role in line.Substring(space + 1).Split(new[] { "; " }, StringSplitOptions.None))
                if (role.StartsWith("adapter ", StringComparison.Ordinal) || role.StartsWith("adapted companion ", StringComparison.Ordinal) || role.StartsWith("hold: ", StringComparison.Ordinal))
                    set.Add(line.Substring(0, space));
        }
        return set;
    }

    internal static string Message(IReadOnlyList<string> mods)
    {
        var names = mods.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        string list = string.Join(", ", names.Take(Named)) + (names.Count > Named ? " and " + (names.Count - Named) + " more" : "");
        return "MNO Loader did not finish during this game start. " + (names.Count == 1 ? "One mod runs" : names.Count + " mods run")
            + " without the changes this version of the game needs: " + list + ".\n\nClose the game and start it again. Playing on may give errors or missing features.";
    }
}
