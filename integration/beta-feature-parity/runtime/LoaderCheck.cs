using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using DelegateCommand = SeaPower.DelegateCommand;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// Tells the player when MNO Loader did not finish. R.A.T.S. Keel gives a
// compat pack 30 seconds for each DLL and drops the whole pack for that start
// when one answer is late (25 Dec 2026, twice on the owner's PC): every mod
// MNO Loader adapts then starts as published, some fail, and only Keel's
// report says so. A restart cures it, so the main menu says that once.
//
// Looked at once, on the main menu, some seconds after this plugin started, so
// all mods are in: MNO Loader is loaded, the game build is one it adapts for,
// no loaded mod comes from its cache, and at least one loaded mod's file is one
// it never lets start as published. In a normal start the third test ends it
// at once; only otherwise are the loaded files hashed, off the main thread.
// Reads only. [Runtime] LoaderCheck=0 leaves it out.
internal static class LoaderCheck
{
    private const string HarmonyId = "io.github.sest-hobby.loader-check";
    private const double Wait = 15;
    private static double due;
    private static bool looked, done;
    private static Task<List<string>> look;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static void Start(Assembly game, bool on, bool reviewedBuild)
    {
        if (!on || !reviewedBuild) return;
        try
        {
            Bind(game);
            due = Now + Wait;
            Api.Postfix(Api.Method(Api.Type(game, "SeapowerUI.ViewModels.MenuSystemViewModel"), "Update", typeof(void)), typeof(LoaderCheck), nameof(Tick), HarmonyId);
        }
        catch (Exception e) { Api.LogFailure("MNO Loader check not installed", e); }
    }

    private static Type messageBox;

    internal static void Bind(Assembly game)
    {
        // Internal in the game, so made and filled by name, as ui/WorldBattleFlow.cs does.
        messageBox = Api.Type(game, "SeapowerUI.ViewModels.MessageBoxViewModel");
        foreach (string name in new[] { "Header", "Message", "MessageBoxType", "AcknowledgeCommandLabel", "AcknowledgeCommand" })
            if (messageBox.GetProperty(name, Api.All)?.GetSetMethod(true) == null) throw new MissingMemberException("MessageBoxViewModel." + name);
    }

    // Main thread, once a frame while the menus are up.
    internal static void Tick()
    {
        if (done || Now < due) return;
        try
        {
            if (!looked)
            {
                looked = true;
                var loaded = AppDomain.CurrentDomain.GetAssemblies();
                var roles = Roles(loaded);
                if (roles == null) { done = true; return; }   // not installed, or Keel did not run it: Keel asks about that itself
                var files = loaded.Select(PatchCensus.LocationOf).Where(p => p.Length > 0).ToList();
                if (files.Any(LoaderCheckRules.FromLoader)) { done = true; Api.Log("MNO Loader check: its fixed copies are in use"); return; }
                look = Task.Factory.StartNew(() => Unfixed(files, roles), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                return;
            }
            if (look == null || !look.IsCompleted) return;
            var mods = look.Result;
            if (mods.Count == 0) { done = true; return; }
            if (!Show(LoaderCheckRules.Message(mods))) return;
            done = true;
            Api.Log("MNO Loader check: it did not finish at this start; as published: " + string.Join(", ", mods) + ". The player was asked to restart the game");
        }
        catch (Exception e) { done = true; Api.LogFailure("MNO Loader check stopped", e); }
    }

    // MNO Loader's table from the copy Keel loaded, or null.
    internal static HashSet<string> Roles(IEnumerable<Assembly> loaded)
    {
        var preparer = loaded.FirstOrDefault(a => a.GetName().Name == "MNO.Preparer")?.GetType("MNO.Loader.Preparer", false);
        return preparer?.GetMethod("ClaimRoles", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null)?.Invoke(null, null) is string[] roles
            ? LoaderCheckRules.NeverAsPublished(roles) : null;
    }

    internal static List<string> Unfixed(IEnumerable<string> files, HashSet<string> never)
    {
        var found = new List<string>();
        foreach (string file in files)
        {
            try { if (File.Exists(file) && never.Contains(Api.FileSha256Hex(file))) found.Add(Path.GetFileNameWithoutExtension(file)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return found;
    }

    // The game's own message box on the main menu, as its key binding notice.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Show(string message)
    {
        var menu = MainMenuView.Instance;
        if (menu == null) return false;
        object box = Activator.CreateInstance(messageBox, true);
        void Set(string name, object value) => messageBox.GetProperty(name, Api.All).GetSetMethod(true).Invoke(box, new[] { value });
        Set("MessageBoxType", MessageBoxType.Warning);
        Set("Header", LoaderCheckRules.Header);
        Set("Message", message);
        Set("AcknowledgeCommandLabel", "OK");
        Set("AcknowledgeCommand", new DelegateCommand(_ => WindowHostCommands.CloseWindowCommand.Execute(box, menu)));
        WindowHostCommands.OpenWindowCommand.Execute(box, menu);
        return true;
    }
}
