using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using AnchorChain;
using HarmonyLib;
using Noesis;
using UnityEngine;

namespace Sest.UiFixes
{
    [ACPlugin("io.github.sest-hobby.contacts-input-fix", "SEST UI Follow-up Beta", "1.6.1", null, new[] { "io.github.sest-hobby.runtime-fixes" })]
    public sealed class ContactsFix : IAnchorChainMod
    {
        internal const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        const string RuntimeHash = BuildPins.RuntimeSha256;
        // Noesis.NoesisGUI.dll as reviewed. The game's own Seapower-Scripts
        // builds are data/game-builds.json (GameBuilds.cs).
        static readonly string[] NativeHashes = {
            "9945900638b4502ea7aea3686614edfbc8d6f6b686dfa105250342522ed5527d",
            // the default version, 0.9.3-261116: only NoesisMediaPlayer's constructor differs
            "c5f13e31230b3bda9abc5df656b8956a6e5bc8d58cdcacfeadb2e004d2774082"
        };
        static bool installed;
        static PropertyInfo mainKey;

        internal static Type Find(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name, false)).FirstOrDefault(t => t != null)
                ?? throw new MissingMemberException(name);
        }
        internal static void Require(Assembly a, string expected) { RequireAny(a, expected); }

        // 3.x (20 Dec 2026): each file is hashed once a session. This plugin
        // read Seapower-Scripts (12 MB) and Dynamic Campaign Mod (14 MB) again
        // after SEST Runtime Fixes had hashed both; once the runtime image is
        // verified (TriggerEntryPoint), its own per-session cache
        // (Sest.RuntimeFixes.Api.FileSha256Hex) answers instead, keyed on the
        // full path and re-read when a file's size or write time changes.
        // Until then a local cache with the same rule does. Same hashes, same
        // exceptions for a missing file.
        static Func<string, string> runtimeSha;
        static readonly Dictionary<string, KeyValuePair<string, string>> hashes = new Dictionary<string, KeyValuePair<string, string>>(StringComparer.OrdinalIgnoreCase);
        internal static string Sha256(string path)
        {
            var shared = runtimeSha;
            if (shared != null) return shared(path);
            string full = System.IO.Path.GetFullPath(path);
            var info = new FileInfo(full);
            string stamp = info.Exists ? info.Length + ":" + info.LastWriteTimeUtc.Ticks : null;
            lock (hashes)
                if (stamp != null && hashes.TryGetValue(full, out var known) && known.Key == stamp) return known.Value;
            string sha;
            using (var stream = File.OpenRead(full))
            using (var hasher = SHA256.Create())
                sha = BitConverter.ToString(hasher.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            if (stamp != null) lock (hashes) hashes[full] = new KeyValuePair<string, string>(stamp, sha);
            return sha;
        }
        static void ShareRuntimeHashes(Assembly runtime)
        {
            var api = runtime.GetType("Sest.RuntimeFixes.Api", false)?.GetMethod("FileSha256Hex", All, null, new[] { typeof(string) }, null);
            if (api != null && api.IsStatic && api.ReturnType == typeof(string))
                runtimeSha = (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), api);
            var fit = runtime.GetType("Sest.RuntimeFixes.AuthorFit", false)?.GetMethod("FitsFile", All, null, new[] { typeof(string), typeof(string), typeof(string), typeof(string) }, null);
            if (fit != null && fit.IsStatic && fit.ReturnType == typeof(bool))
                runtimeFit = (Func<string, string, string, string, bool>)Delegate.CreateDelegate(typeof(Func<string, string, string, string, bool>), fit);
        }
        // Runtime's AuthorFit.FitsFile(mod, feature, path, sha): whether a feature
        // may run on an image of another author's mod that is not on the list.
        static Func<string, string, string, string, bool> runtimeFit;
        // A listed image, or one the Runtime finds unchanged in the code the
        // feature touches (data/author-contracts.json). Returns the file's hash.
        internal static string RequireFit(Assembly a, string mod, string feature, params string[] expected)
        {
            string path = BetaAssemblyPolicy.OriginalLocation(a), actual = Sha256(path);
            if (Array.IndexOf(expected, actual) >= 0) return actual;
            var fit = runtimeFit;
            if (fit == null || !fit(mod, feature, path, actual)) throw new InvalidOperationException("Uninspected assembly: " + a.GetName().Name);
            return actual;
        }
        internal static bool Fits(Assembly a, string mod, string feature, params string[] expected)
        {
            try { RequireFit(a, mod, feature, expected); return true; }
            catch (InvalidOperationException) { return false; }
        }
        internal static string RequireAny(Assembly a, params string[] expected)
        {
            string actual = Sha256(BetaAssemblyPolicy.OriginalLocation(a));
            if (Array.IndexOf(expected, actual) < 0) throw new InvalidOperationException("Uninspected assembly: " + a.GetName().Name);
            return actual;
        }
        internal static void Log(string text) { Debug.Log("[SEST UI Follow-up] " + text); }

        public void TriggerEntryPoint()
        {
            if (installed) return;
            var start = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var pack = Directory.GetParent(typeof(ContactsFix).Assembly.Location).Parent.FullName;
                var settings = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "Triassic Games", "Sea Power", "usersettings.ini");
                var runtime = Find("Sest.RuntimeFixes.Policy");
                Require(runtime.Assembly, RuntimeHash);
                ShareRuntimeHashes(runtime.Assembly);
                var enabled = runtime.GetMethod("PackEnabled", All);
                if (!(bool)enabled.Invoke(null, new object[] { File.ReadAllLines(settings), new DirectoryInfo(pack).Name }))
                { Log("inactive: owning pack is disabled"); return; }
                string game = Sha256(BetaAssemblyPolicy.OriginalLocation(typeof(SeaPower.ObjectBase).Assembly));
                if (!GameBuilds.IsReviewed(game))
                    Log("game build " + GameBuilds.Name(game) + " is not in MNO's reviewed list; the UI fixes start behind their own guards");
                RequireAny(typeof(Noesis.GUI).Assembly, NativeHashes);
                installed = true;
            }
            catch (Exception error)
            {
                while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
                Log("inactive; original behavior retained: " + error.GetType().Name + ": " + error.Message);
            }
            if (installed)
            {
                // Each part has its own rollback boundary, the Contact Log one
                // too: that mod left the Required Items in MNO 1.2.14, and the
                // others do not need it.
                // 3.x: one line with each module's start time (Keel's report
                // gave 961 ms for the whole plugin on 19 Dec 2026).
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var took = new List<string> { "checks " + start.ElapsedMilliseconds + " ms" };
                void Timed(string name, Action install)
                {
                    long before = clock.ElapsedMilliseconds;
                    install();
                    took.Add(name + " " + (clock.ElapsedMilliseconds - before) + " ms");
                }
                if (HasContactLog)
                {
                    Timed("Contacts input fix", InstallInputFix);
                    Timed("Contacts surface", ContactsSurfaceFix.Install);
                }
                else Log("Contact Log is not loaded: its own fixes are left out, every other part starts.");
                Timed("formation UI", FormationUiMode.Install);
                Timed("MNO formation layout", FormationBoard.Install);
                Timed("see-through windows", WindowFade.Install);
                Timed("performance", PerformanceReview.Install);
                Timed("refinements", UiRefinements.Install);
                Timed("terrain cleanup", TerrainCleanup.Install);
                Timed("cost catalogues", CostCatalogueCache.Install);
                Timed("stutter observations", StutterDiagnostics.Install);
                Timed("battle profile", BattleProfile.Install);
                Timed("chain timing", ChainTimingProbe.Install);
                Log("UI start took " + (start.ElapsedMilliseconds) + " ms: " + string.Join(", ", took) + ".");
            }
        }

        // Contact Log is optional. Everything that changes it, or makes room
        // for its F9 key, asks here first.
        internal static bool HasContactLog
        {
            get { return AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("ContactLog.ContactLogBehaviour", false) != null); }
        }

        static void InstallInputFix()
        {
            var harmony = new Harmony("io.github.sest-hobby.contacts-input-fix");
            try
            {
                var behaviour = Find("ContactLog.ContactLogBehaviour");
                RequireFit(behaviour.Assembly, "ContactLog", "Contacts keys", AuthorImages.ContactLog);
                var shortcut = Find("BepInEx.Configuration.KeyboardShortcut");
                mainKey = shortcut.GetProperty("MainKey", All);
                if (mainKey == null) throw new MissingMemberException("KeyboardShortcut.MainKey");
                var matches = behaviour.GetMethod("Matches", All, null,
                    new[] { shortcut, typeof(Event) }, null);
                if (matches == null || !matches.IsStatic || matches.ReturnType != typeof(bool))
                    throw new MissingMethodException("Inspected ContactLogBehaviour.Matches");
                var tick = Find("Sest.RuntimeFixes.ContactWindowBridge").GetMethod("AfterTick", All);
                if (tick == null) throw new MissingMethodException("ContactWindowBridge.AfterTick");
                harmony.Patch(matches, prefix: new HarmonyMethod(typeof(ContactsFix), nameof(BeforeMatches)));
                harmony.Patch(tick, transpiler: new HarmonyMethod(typeof(ContactsFix), nameof(LogicalParents)));
                Log("1.6.0 beta input fix installed; full Runtime 1.8.0 paired; Contacts time-control behavior retained.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
                Log("Contacts input fix inactive; Contact Log's own behavior retained: " + error.GetType().Name + ": " + error.Message);
            }
        }

        public static bool BeforeMatches(object __0, Event __1, ref bool __result)
        {
            int key = Convert.ToInt32(mainKey.GetValue(__0, null));
            if (key != 0 && __1 != null && InputPolicy.MayMatch(key, (int)__1.type)) return true;
            __result = false;
            return false;
        }

        // Contact Log builds its controls in the logical tree. Its tab buttons
        // need not have the same immediate parent in the rendered visual tree.
        // Keep the original SEST movement/placement logic and change only these lookups.
        public static DependencyObject UiParent(DependencyObject child)
        {
            var element = child as FrameworkElement;
            return element != null && element.Parent != null ? element.Parent : VisualTreeHelper.GetParent(child);
        }

        public static IEnumerable<CodeInstruction> LogicalParents(IEnumerable<CodeInstruction> input)
        {
            var original = typeof(VisualTreeHelper).GetMethod("GetParent", new[] { typeof(DependencyObject) });
            var replacement = typeof(ContactsFix).GetMethod(nameof(UiParent));
            var result = input.ToList();
            int count = 0;
            foreach (var code in result)
            {
                if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt) && Equals(code.operand, original))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = replacement;
                    count++;
                }
            }
            if (count != 3) throw new InvalidOperationException("Contacts parent audit mismatch: " + count);
            return result;
        }
    }
}
